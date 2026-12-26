using System.Collections.Generic;
using DinoHunt.Core;
using DinoHunt.Arena;
using DinoHunt.Batch;
using DinoHunt.Logging;
using DinoHunt.Sim;
using NUnit.Framework;
using UnityEngine;

namespace DinoHunt.Tests
{
    /// <summary>The AI raptors as a pack: whom they pick, whose turn it is, when they turn away, and that they know no more than they sense.</summary>
    public sealed class PackTests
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
            public bool On;
            public bool CanSee(Vector3 from, Vector3 to) => On;
        }

        /// <summary>Shoots at the raptor and nothing else.</summary>
        private sealed class RaptorShooter : IAgentBrain
        {
            public Raptor Raptor;
            public Decision Decide(Agent agent, WorldView world) =>
                Raptor == null ? new StubBrain().Decide(agent, world) : new Decision { Type = ActionType.HuntRaptor, TargetRaptor = Raptor, Destination = agent.Position, Intent = "shoot it" };
        }

        /// <summary>Red stands far out of the raptors' reach.</summary>
        private static List<Agent> Blue(Simulation sim)
        {
            var blue = new List<Agent>();
            foreach (Agent a in sim.Agents) if (a.Team == Team.Blue) blue.Add(a);
            return blue;
        }

        /// <summary>Soldiers that stand where they are put, on open ground.</summary>
        private static Simulation Field(bool sight, int soldiers, int raptors, MatchConfig config, IAgentBrain brain = null)
        {
            var points = new ArenaPoints { Nest = Vector3.zero, BlueBase = new Vector3(-200f, 0f, 0f), RedBase = new Vector3(300f, 0f, 0f), NestRadius = 8f, DeliveryRadius = 12f };
            config.seed = 1; config.teamSize = soldiers; config.raptorCount = raptors; config.agentSpeed = 0f;
            var sim = new Simulation(config, points, new StraightPathfinder(), new Sight { On = sight }, new InMemoryEventSink(), brain: brain ?? new StubBrain());
            sim.Start();
            return sim;
        }

        private static void Step(Simulation sim, int ticks)
        {
            for (int i = 0; i < ticks && sim.IsRunning; i++) sim.Step();
        }

        [Test]
        public void ASoldierNobodySeesOrSmells_IsNotHunted_EvenBesideTheNest()
        {
            var config = new MatchConfig();
            Simulation sim = Field(false, 1, 1, config);
            sim.Raptors[0].Position = new Vector3(0f, 0f, -2f);
            Blue(sim)[0].Position = new Vector3(0f, 0f, config.raptorScentRadius + 1f);
            Assert.Less(config.raptorScentRadius + 1f, config.raptorAggroRadius, "it is close to the nest");
            Step(sim, 30);
            Assert.IsNull(sim.Raptors[0].Target);
        }

        [Test]
        public void APackmateInEarshot_IsCalledOver_AndOneFartherOffIsNot()
        {
            var config = new MatchConfig();
            config.pack.callRange = 30f;
            Simulation sim = Field(false, 1, 3, config);
            Blue(sim)[0].Position = new Vector3(5f, 0f, 0f);
            sim.Raptors[0].Position = new Vector3(5f, 0f, config.raptorScentRadius - 1f);
            sim.Raptors[1].Position = sim.Raptors[0].Position + new Vector3(0f, 0f, 25f);
            sim.Raptors[2].Position = sim.Raptors[0].Position + new Vector3(0f, 0f, 45f);
            Step(sim, 7);
            Assert.AreSame(Blue(sim)[0], sim.Raptors[0].Target, "it smells the soldier itself");
            Assert.AreSame(Blue(sim)[0], sim.Raptors[1].Target, "it hears the first");
            Assert.IsNull(sim.Raptors[2].Target, "too far off to hear");
        }

        [Test]
        public void TheOneAlone_IsPicked_BeforeTwoTogether()
        {
            Simulation sim = Field(true, 3, 1, new MatchConfig());
            List<Agent> soldiers = Blue(sim);
            sim.Raptors[0].Position = Vector3.zero;
            soldiers[0].Position = new Vector3(20f, 0f, 0f);
            soldiers[1].Position = new Vector3(20f, 0f, 3f);
            soldiers[2].Position = new Vector3(-24f, 0f, 0f);
            Step(sim, 7);
            Assert.AreSame(soldiers[2], sim.Raptors[0].Target);
        }

        [Test]
        public void ARaptorThatIsShot_TurnsAway_AndComesBack()
        {
            var config = new MatchConfig { packCommitDelay = 60f, packCommitJitter = 0f, raptorHealth = 5000f };
            var brain = new RaptorShooter();
            Simulation sim = Field(true, 2, 1, config, brain);
            List<Agent> soldiers = Blue(sim);
            brain.Raptor = sim.Raptors[0];
            Raptor r = sim.Raptors[0];
            r.Position = new Vector3(0f, 0f, 0f);
            soldiers[0].Position = new Vector3(-24f, 0f, 0f);
            soldiers[1].Position = new Vector3(-24f, 0f, 3f);
            for (int i = 0; i < 1200 && r.BackOffUntil < sim.Clock.Time; i++) sim.Step();
            Assert.Greater(r.BackOffUntil, sim.Clock.Time, "two rifles should turn it away");
            Assert.IsNull(r.Target);
            float before = Vector3.Distance(r.Position, soldiers[0].Position);
            Step(sim, 90);
            Assert.Greater(Vector3.Distance(r.Position, soldiers[0].Position), before, "away from the guns");
            brain.Raptor = null; // they stop
            for (int i = 0; i < 600 && r.Target == null; i++) sim.Step();
            Assert.IsNotNull(r.Target, "it does not give up");
        }

        [Test]
        public void ThePack_ChargesInTurns()
        {
            for (ulong seed = 1; seed <= 6; seed++)
            {
                var config = new MatchConfig { seed = seed, teamSize = 5, raptorCount = 5 };
                ArenaLayout layout = ArenaGeometry.Resolve(new ArenaLayout(), seed);
                var boxes = new List<ArenaBox>(ArenaGeometry.Build(layout, seed, buildingPaletteSize: 4));
                var sim = new Simulation(config, ArenaGeometry.MakePoints(layout), new GridPathfinder(boxes, layout), new AnalyticLineOfSight(boxes), new InMemoryEventSink(), brain: new StubBrain());
                sim.Start();
                var charging = new bool[sim.Raptors.Count];
                double last = double.NegativeInfinity;
                for (int i = 0; i < 6000 && sim.IsRunning; i++)
                {
                    sim.Step();
                    for (int k = 0; k < charging.Length; k++)
                    {
                        Raptor r = sim.Raptors[k];
                        bool now = r.IsAlive && r.Target != null && r.Committed;
                        // Prey that walks into a raptor is not waited for; 11 leaves room for the step it has just made.
                        if (now && !charging[k])
                        {
                            if (Vector3.Distance(r.Position, r.Target.Position) > 11f)
                                Assert.GreaterOrEqual(sim.Clock.Time - last, config.pack.betweenCharges - 0.05, $"seed {seed}, raptor {k}");
                            last = sim.Clock.Time;
                        }
                        charging[k] = now;
                    }
                }
            }
        }

        [Test]
        public void TheSameSeed_IsTheSameHunt()
        {
            string Hunt()
            {
                var config = new MatchConfig { teamSize = 4, raptorCount = 5 };
                ArenaLayout layout = ArenaGeometry.Resolve(new ArenaLayout(), 9);
                var boxes = new List<ArenaBox>(ArenaGeometry.Build(layout, 9, buildingPaletteSize: 4));
                config.seed = 9;
                var sink = new InMemoryEventSink();
                var sim = new Simulation(config, ArenaGeometry.MakePoints(layout), new GridPathfinder(boxes, layout), new AnalyticLineOfSight(boxes), sink, brain: new StubBrain());
                sim.Start();
                Step(sim, 6000);
                Assert.Greater(sink.Count("raptor_aggro"), 0, "there should be a hunt to compare");
                return string.Join("\n", sink.Lines);
            }
            Assert.AreEqual(Hunt(), Hunt());
        }
    }
}
