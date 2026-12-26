using System.Collections.Generic;
using System.Linq;
using DinoHunt.Arena;
using DinoHunt.Batch;
using DinoHunt.Core;
using DinoHunt.Logging;
using DinoHunt.Sim;
using DinoHunt.View;
using NUnit.Framework;
using UnityEngine;

namespace DinoHunt.Tests
{
    /// <summary>The rules for the raptor a person plays. See Simulation.RaptorPlayer.cs and RaptorPlayerConfig.</summary>
    public class RaptorPlayerTests
    {
        private const PlayerKeys None = PlayerKeys.None, Bite = PlayerKeys.Fire, Stalk = PlayerKeys.Quiet, Charge = PlayerKeys.Charge, Leap = PlayerKeys.Leap;

        /// <summary>One raptor at a nest in the open, looking along +x. Soldiers stand where the test puts them.</summary>
        private sealed class Den
        {
            public readonly InMemoryEventSink Sink = new InMemoryEventSink();
            public readonly Simulation Sim;
            public readonly PlayerBrain Brain;
            public readonly List<RaptorMove> Did = new List<RaptorMove>();
            public Raptor Me => Sim.PlayedRaptor;
            public Agent Prey => Sim.Agents[0];

            private sealed class Statues : IAgentBrain
            {
                public Decision Decide(Agent agent, WorldView world) => new Decision { Type = ActionType.Hold, Destination = agent.Position, Intent = "holding" };
            }

            public Den(MatchConfig config, float preyAt = 200f)
            {
                var points = new ArenaPoints { Nest = Vector3.zero, BlueBase = new Vector3(-250f, 0f, 0f), RedBase = new Vector3(250f, 0f, 0f), EyeHeight = 3.3f };
                Brain = PlayerBrain.ForRaptor(new Statues());
                Sim = new Simulation(config, points, null, new AnalyticLineOfSight(new List<ArenaBox>()), Sink, brain: Brain);
                Sim.PlayedRaptorDid += (move, prey) => Did.Add(move);
                Sim.Start();
                Me.Position = Vector3.zero;
                Prey.Position = new Vector3(preyAt, 0f, 0f);
                Do(Vector2.zero, None);
            }

            public void Do(Vector2 move, PlayerKeys keys, int ticks = 1, float yaw = 90f)
            {
                Brain.Command = PlayerCommand.From(move, yaw, 0f, keys);
                for (int i = 0; i < ticks; i++) Sim.Step();
            }

            public float RunFor(PlayerKeys keys, int ticks)
            {
                float from = Me.Position.x;
                Do(Vector2.up, keys, ticks);
                return (Me.Position.x - from) / (ticks * Sim.Config.fixedDeltaTime);
            }
        }

        private static MatchConfig Lone(int soldiers = 1) => new MatchConfig { seed = 5, teamSize = soldiers, raptorCount = 1, eggCount = 1, radioEnabled = false };

        [Test]
        public void Speeds_AreThoseOfThePack_AndAChargeNeedsPrey()
        {
            var d = new Den(Lone());
            Assert.AreEqual(d.Sim.Config.raptorSpeed, d.RunFor(None, 60), 0.05f);
            Assert.AreEqual(d.Sim.Config.raptorSpeed * d.Sim.Config.raptorPlayer.stalkSpeed, d.RunFor(Stalk, 60), 0.05f);
            Assert.AreEqual(d.Sim.Config.raptorSpeed, d.RunFor(Charge, 60), 0.05f, "nobody to charge at");
            Assert.AreEqual(0, d.Sink.Count("raptor_screech"));

            d.Prey.Position = d.Me.Position + Vector3.right * 40f;
            Assert.AreEqual(d.Sim.Config.raptorChargeSpeed, d.RunFor(Charge, 60), 0.05f);
            Assert.AreEqual(1, d.Sink.Count("raptor_screech"), "a charge is never silent");
        }

        [Test]
        public void HealthAndBite_AreThoseOfThePack()
        {
            var d = new Den(Lone(), 3f);
            Assert.AreEqual(d.Sim.Config.raptorHealth, d.Me.Health);
            float before = d.Prey.Health;
            d.Do(Vector2.zero, Bite);
            Assert.AreEqual(before - d.Sim.Config.clawDamage, d.Prey.Health, 0.01f);
            int interval = Mathf.RoundToInt(d.Sim.Config.raptorAttackInterval / d.Sim.Config.fixedDeltaTime);
            d.Do(Vector2.zero, Bite, interval - 2);
            Assert.AreEqual(1, d.Did.Count(m => m == RaptorMove.Bite), "not before the jaws are ready again");
            d.Do(Vector2.zero, Bite, 4);
            Assert.AreEqual(2, d.Did.Count(m => m == RaptorMove.Bite));
        }

        [Test]
        public void Bite_HasToBeAimed()
        {
            var d = new Den(Lone(), 3f);
            d.Do(Vector2.zero, Bite, 1, 270f);
            Assert.AreEqual(d.Prey.MaxHealth, d.Prey.Health, "it stands behind");
            CollectionAssert.AreEqual(new[] { RaptorMove.Snap }, d.Did);
        }

        [Test]
        public void Leap_CatchesOnePersonAhead_AndBitesOnce()
        {
            var d = new Den(Lone(), 12f);
            d.Do(Vector2.zero, Leap);
            d.Do(Vector2.zero, None, 60);
            CollectionAssert.AreEqual(new[] { RaptorMove.Leap, RaptorMove.Catch }, d.Did);
            Assert.AreEqual(d.Prey.MaxHealth - d.Sim.Config.clawDamage, d.Prey.Health, 0.01f);
            Assert.AreEqual(0f, d.Me.StumbleLeft);
            StringAssert.Contains("\"caught\":\"blue_0\"", d.Sink.Lines.Single(l => l.Contains("\"raptor_leap\"")));
        }

        [Test]
        public void Leap_ThatMisses_CostsItsFeet()
        {
            var d = new Den(Lone(), 12f);
            d.Do(Vector2.zero, Leap, 1, 40f); // well to the left
            d.Do(Vector2.up, Charge | Bite, 40, 90f); // cannot turn in the air, nor bite or run right after
            CollectionAssert.AreEqual(new[] { RaptorMove.Leap, RaptorMove.Stumble }, d.Did);
            Assert.Greater(d.Me.StumbleLeft, 0f);
            Assert.AreEqual(d.Prey.MaxHealth, d.Prey.Health);

            float slow = d.RunFor(Charge, 10);
            Assert.AreEqual(d.Sim.Config.raptorSpeed * d.Sim.Config.raptorPlayer.stumbleSpeed, slow, 0.05f);
            d.Do(Vector2.zero, None, 120);
            d.Do(Vector2.zero, Leap);
            Assert.AreEqual(1, d.Did.Count(m => m == RaptorMove.Leap), "the legs need longer than that");
            d.Do(Vector2.zero, None, 90);
            d.Do(Vector2.zero, Leap);
            Assert.AreEqual(2, d.Did.Count(m => m == RaptorMove.Leap));
        }

        [Test]
        public void Stalking_IsSeenFromNearerOnly_AndOnlyByThoseWhoLook()
        {
            foreach (var (away, stalks, seen) in new[] { (60f, false, true), (60f, true, false), (25f, true, true) })
            {
                MatchConfig c = Lone();
                c.agentSightRange = 80f;
                var d = new Den(c, away);
                d.Prey.Facing = Vector3.left;
                d.Do(Vector2.zero, stalks ? Stalk : None, 5);
                var world = new WorldView(d.Sim.Agents, d.Sim.Raptors, d.Sim.Eggs, new ArenaPoints { EyeHeight = 3.3f }, new AnalyticLineOfSight(new List<ArenaBox>()), c.agentSightRange, c.agentFovDegrees);
                Assert.AreEqual(seen, world.NearestRaptor(d.Prey, out _) != null, $"{away} units, stalking {stalks}");
            }
        }

        [Test]
        public void Roar_ChangesNothingButTheLogOfKeys()
        {
            string Play(PlayerKeys key)
            {
                var d = new Den(Lone(), 30f);
                for (int i = 0; i < 6; i++) { d.Do(Vector2.up, key, 5); d.Do(Vector2.up, None, 25); }
                return string.Join("\n", d.Sink.Lines.Where(l => !l.Contains("player_input"))) + d.Me.Position + d.Prey.Health;
            }
            Assert.AreEqual(Play(None), Play(PlayerKeys.Roar));
        }

        [Test]
        public void NeverLeavesTheGroundOfThePack()
        {
            var d = new Den(Lone());
            for (int i = 0; i < 12; i++) { d.Do(Vector2.up, Leap, 60); d.Do(Vector2.up, None, 60); }
            Assert.AreEqual(d.Sim.Config.raptorLeashDistance, d.Me.Position.magnitude, 0.1f);
            Assert.AreEqual(0f, d.Sim.RoomToRoam(d.Me), 0.1f);
        }

        [Test]
        public void NeverStandsInsideASoldier()
        {
            var d = new Den(Lone(), 8f);
            d.Prey.Health = d.Prey.MaxHealth = 1000f;
            d.Do(Vector2.up, Charge, 120);
            Assert.AreEqual(d.Sim.Config.raptorPlayer.bodyRoom, Vector3.Distance(d.Me.Position, d.Prey.Position), 0.2f);
        }

        [Test]
        public void Nose_FindsTheWoundedAndTheStolenEgg()
        {
            var d = new Den(Lone(), 35f);
            Assert.IsFalse(d.Sim.SmellsBlood(d.Me, d.Prey));
            d.Prey.Health = 40f;
            Assert.IsTrue(d.Sim.SmellsBlood(d.Me, d.Prey));

            Egg egg = d.Sim.Eggs[0];
            Assert.IsFalse(d.Sim.SmellsEgg(d.Me, egg, out _), "still in the nest");
            egg.State = EggState.Carried; egg.Carrier = d.Prey; d.Prey.CarriedEgg = egg;
            Assert.IsTrue(d.Sim.SmellsEgg(d.Me, egg, out Vector3 at));
            Assert.AreEqual(d.Prey.Position, at);
            d.Prey.Position = Vector3.right * 90f;
            Assert.IsFalse(d.Sim.SmellsEgg(d.Me, egg, out _), "gone from the nest's ground");
        }

        [Test]
        public void KillingAThief_PutsTheEggBack()
        {
            var d = new Den(Lone(), 3f);
            Egg egg = d.Sim.Eggs[0];
            egg.State = EggState.Carried; egg.Carrier = d.Prey; d.Prey.CarriedEgg = egg;
            d.Prey.Health = 10f;
            d.Do(Vector2.zero, Bite);
            Assert.IsFalse(d.Prey.IsAlive);
            Assert.AreEqual(EggState.InNest, egg.State);
        }

        [Test]
        public void Replay_OfARaptorsMatch_IsTheSameMatch()
        {
            var config = new MatchConfig { seed = 4242, teamSize = 3, raptorCount = 3, eggCount = 3, rounds = 3 };
            var brains = new Dictionary<int, PlayerBrain>();
            var log = new InMemoryEventSink();
            void Press(Match m)
            {
                Simulation sim = m.Sim;
                Raptor me = sim.PlayedRaptor;
                int t = (int)sim.Clock.Tick;
                Agent near = sim.Agents.Where(a => a.IsAlive).OrderBy(a => (a.Position - me.Position).sqrMagnitude).FirstOrDefault();
                if (near == null) return;
                Vector3 to = near.Position - me.Position;
                PlayerKeys keys = (t / 200 % 2 == 0 ? Stalk : Charge) | (t % 3 == 0 && to.magnitude < 5f ? Bite : None) | (t % 90 == 0 ? Leap : None) | (t % 400 == 0 ? PlayerKeys.Roar : None) | (t % 60 < 30 ? PlayerKeys.TakeOver : None);
                brains[m.Round].Command = PlayerCommand.From(Vector2.up, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 0f, keys);
            }
            Match first = MatchRunner.RunMatch(config, new ArenaLayout { map = ArenaMap.FallenBase }, log, round => brains[round] = PlayerBrain.ForRaptor(), Press);

            var again = new InMemoryEventSink();
            Match second = MatchReplay.Read(log.Lines).Run(again);
            Assert.Greater(log.Count("raptor_leap"), 0);
            Assert.Greater(log.Count("player_joined"), 3, "at least one fell and went on as another");
            CollectionAssert.AreEqual(log.Lines, again.Lines);
            Assert.AreEqual(first.Winner, second.Winner);
        }

        [Test]
        public void Side_IsRemembered()
        {
            bool had = PlayerPrefs.HasKey(MatchSetupPrefs.TeamKey);
            PlayerSide before = MatchSetupPrefs.LoadSide();
            try
            {
                foreach (PlayerSide side in new[] { PlayerSide.Raptors, PlayerSide.Red, PlayerSide.Blue })
                {
                    MatchSetupPrefs.SaveSide(side);
                    Assert.AreEqual(side, MatchSetupPrefs.LoadSide());
                }
            }
            finally
            {
                if (had) MatchSetupPrefs.SaveSide(before); else PlayerPrefs.DeleteKey(MatchSetupPrefs.TeamKey);
            }
        }
    }
}
