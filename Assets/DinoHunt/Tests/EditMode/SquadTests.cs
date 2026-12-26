using System.Collections.Generic;
using DinoHunt.Arena;
using DinoHunt.Batch;
using DinoHunt.Core;
using DinoHunt.Logging;
using DinoHunt.Sim;
using NUnit.Framework;
using UnityEngine;

namespace DinoHunt.Tests
{
    /// <summary>The AI teammates of a person: orders, covering an egg, and warnings that only come from somebody who sees the thing.</summary>
    public sealed class SquadTests
    {
        private sealed class StraightPathfinder : IPathfinder
        {
            public bool TryFindPath(Vector3 start, Vector3 end, List<Vector3> cornersOut)
            {
                cornersOut.Clear();
                cornersOut.Add(start);
                cornersOut.Add(end);
                return true;
            }
        }

        private sealed class Sight : ILineOfSight
        {
            public bool On = true;
            public bool CanSee(Vector3 from, Vector3 to) => On;
        }

        private InMemoryEventSink _sink;
        private PlayerBrain _person;
        private Sight _sight;

        /// <summary>A person of Blue with three teammates on open ground, and Red far away.</summary>
        private Simulation Field(int raptors = 0, MatchConfig config = null)
        {
            var points = new ArenaPoints { Nest = Vector3.zero, BlueBase = new Vector3(-150f, 0f, 0f), RedBase = new Vector3(900f, 0f, 0f), NestRadius = 8f, DeliveryRadius = 12f };
            config ??= new MatchConfig();
            config.seed = 3; config.teamSize = 4; config.raptorCount = raptors;
            _sink = new InMemoryEventSink();
            _sight = new Sight();
            _person = new PlayerBrain(PlayerBrain.IdFor(Team.Blue, 4));
            var sim = new Simulation(config, points, new StraightPathfinder(), _sight, _sink, brain: _person);
            sim.Start();
            return sim;
        }

        private static void Step(Simulation sim, float seconds)
        {
            for (int i = 0; i < seconds * 60f && sim.IsRunning; i++) sim.Step();
        }

        private void Press(Simulation sim, PlayerKeys key, float yaw = 90f)
        {
            _person.Command = PlayerCommand.From(Vector2.zero, yaw, 0f, key);
            sim.Step();
            _person.Command = PlayerCommand.From(Vector2.zero, yaw, 0f, PlayerKeys.None);
            sim.Step();
        }

        private Agent Me(Simulation sim) => sim.Agents[_person.AgentId];

        private List<Agent> Mates(Simulation sim)
        {
            var mates = new List<Agent>();
            foreach (Agent a in sim.Agents) if (a.Team == Team.Blue && a != Me(sim)) mates.Add(a);
            return mates;
        }

        private bool Said(string kind)
        {
            foreach (string line in _sink.Lines) if (line.Contains("\"radio_callout\"") && line.Contains("\"" + kind + "\"")) return true;
            return false;
        }

        [Test]
        public void Follow_BringsEveryoneAlong_AndTheSameKeyLetsThemGo()
        {
            Simulation sim = Field();
            Press(sim, PlayerKeys.Follow);
            Assert.AreEqual(SquadOrder.Follow, sim.Order);
            Assert.IsTrue(Said("will_follow"), "somebody answers");
            _person.Command = PlayerCommand.From(new Vector2(0f, 1f), 0f, 0f, PlayerKeys.None); // away from the nest
            Step(sim, 8f);
            foreach (Agent mate in Mates(sim)) Assert.Less(Vector3.Distance(mate.Position, Me(sim).Position), 22f, mate.Name);
            Press(sim, PlayerKeys.Follow);
            Assert.AreEqual(SquadOrder.None, sim.Order);
            Step(sim, 8f);
            Assert.IsTrue(Mates(sim).Exists(m => Vector3.Distance(m.Position, Me(sim).Position) > 40f), "off to the eggs again");
        }

        [Test]
        public void Hold_KeepsThemWhereTheOrderWasGiven_WhenThePersonLeaves()
        {
            Simulation sim = Field();
            Vector3 spot = Me(sim).Position;
            Press(sim, PlayerKeys.HoldHere);
            _person.Command = PlayerCommand.From(new Vector2(0f, 1f), 90f, 0f, PlayerKeys.None);
            Step(sim, 8f);
            Assert.Greater(Vector3.Distance(Me(sim).Position, spot), 60f);
            foreach (Agent mate in Mates(sim)) Assert.Less(Vector3.Distance(mate.Position, spot), 16f, mate.Name);
        }

        [Test]
        public void GetAnEgg_SendsSome_AndIsOverWhenTheyHaveOne()
        {
            Simulation sim = Field();
            Press(sim, PlayerKeys.GetEgg);
            Assert.AreEqual(SquadOrder.GetEgg, sim.Order);
            for (int i = 0; i < 3600 && sim.Order == SquadOrder.GetEgg; i++) sim.Step();
            Assert.AreEqual(SquadOrder.None, sim.Order);
            Assert.IsTrue(Mates(sim).Exists(m => m.CarriedEgg != null));
        }

        [Test]
        public void SomebodyWithAnEgg_IsNotCalledAwayFromBringingItHome()
        {
            Simulation sim = Field();
            Agent mate = Mates(sim)[0];
            mate.Position = new Vector3(-60f, 0f, 0f);
            mate.CarriedEgg = sim.Eggs[0];
            sim.Eggs[0].State = EggState.Carried;
            sim.Eggs[0].Carrier = mate;
            Me(sim).Position = new Vector3(-20f, 0f, 40f);
            Press(sim, PlayerKeys.Follow);
            Step(sim, 3f);
            Assert.Less(mate.Position.x, -70f, "on its way to the camp");
        }

        [Test]
        public void WhoeverPlays_IsCovered_WithAnEggInTheirArms()
        {
            Simulation sim = Field();
            Agent me = Me(sim);
            me.Position = new Vector3(-70f, 0f, 0f);
            foreach (Agent mate in Mates(sim)) mate.Position = new Vector3(-100f, 0f, 10f);
            me.CarriedEgg = sim.Eggs[0];
            sim.Eggs[0].State = EggState.Carried;
            sim.Eggs[0].Carrier = me;
            Step(sim, 5f);
            string where = "";
            foreach (Agent mate in Mates(sim)) where += $"{mate.Position - me.Position} {mate.Intent}; ";
            int near = 0;
            foreach (Agent mate in Mates(sim)) if (mate.Intent == "covering the egg" && Vector3.Distance(mate.Position, me.Position) < 16f) near++;
            Assert.AreEqual(sim.Config.squad.guards, near, where);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void AWarning_ComesOnlyFromSomebodyWhoSeesTheRaptor(bool sees)
        {
            var config = new MatchConfig { raptorSpeed = 0f, raptorChargeSpeed = 0f };
            Simulation sim = Field(1, config);
            Agent me = Me(sim), mate = Mates(sim)[0];
            me.Position = new Vector3(-28f, 0f, 0f);
            foreach (Agent m in Mates(sim)) m.Position = new Vector3(-140f, 0f, 200f);
            mate.Position = new Vector3(-83f, 0f, 0f); // on its way to the nest, with the raptor in front of it
            sim.Raptors[0].Position = new Vector3(-53f, 0f, 0f); // the person looks the other way
            _sight.On = sees;
            _person.Command = PlayerCommand.From(Vector2.zero, 90f, 0f, PlayerKeys.None);
            Step(sim, 0.2f);
            Assert.AreEqual(sees, Said("raptor_behind"));
        }

        [Test]
        public void WithoutARadio_NobodyHearsAnOrder()
        {
            Simulation sim = Field(0, new MatchConfig { radioEnabled = false });
            Press(sim, PlayerKeys.Follow);
            Assert.AreEqual(SquadOrder.None, sim.Order);
        }

        [Test]
        public void AMatchWithOrders_PlaysTheSameFromItsLog()
        {
            List<string> Play(Dictionary<int, PlayerCommand> script)
            {
                ArenaLayout layout = ArenaGeometry.Resolve(new ArenaLayout { map = ArenaMap.FallenBase }, 5);
                var boxes = new List<ArenaBox>(ArenaGeometry.Build(layout, 5, buildingPaletteSize: 4));
                var config = new MatchConfig { seed = 5, teamSize = 5, raptorCount = 5 };
                var sink = new InMemoryEventSink();
                var person = new PlayerBrain(PlayerBrain.IdFor(Team.Blue, 5)) { Script = script };
                var sim = new Simulation(config, ArenaGeometry.MakePoints(layout), new GridPathfinder(boxes, layout), new AnalyticLineOfSight(boxes), sink, brain: person);
                sim.Start();
                for (int i = 0; i < 3000 && sim.IsRunning; i++)
                {
                    if (script == null)
                    {
                        PlayerKeys key = i == 60 ? PlayerKeys.Follow : i == 900 ? PlayerKeys.HoldHere : i == 1500 ? PlayerKeys.GetEgg : PlayerKeys.None;
                        person.Command = PlayerCommand.From(new Vector2(0f, i % 400 < 300 ? 1f : 0f), 90f + 20f * (i / 200 % 3 - 1), 0f, key);
                    }
                    sim.Step();
                }
                return sink.Lines;
            }
            List<string> first = Play(null);
            CollectionAssert.AreEqual(first, Play(PlayerInputLog.Read(first)));
        }
    }
}
