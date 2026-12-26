using System.Collections.Generic;
using DinoHunt.Core;
using DinoHunt.Logging;
using DinoHunt.Sim;
using NUnit.Framework;
using UnityEngine;

namespace DinoHunt.Tests
{
    public class CombatTests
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

        // Force fighting: max aggression, no greed, so the Utility AI always chooses Engage.
        private static Personality Aggressive => new Personality
        {
            aggression = 1f, greed = 0f, caution = 0f, teamplay = 0f, patience = 0f
        };

        // Bases close together so the two agents are inside weapon range at spawn and engage immediately.
        private static ArenaPoints ClosePoints() => new ArenaPoints
        {
            Nest = Vector3.zero,
            BlueBase = new Vector3(-5f, 0f, 0f),
            RedBase = new Vector3(5f, 0f, 0f)
        };

        private static Simulation NewCombatSim(MatchConfig config, out InMemoryEventSink sink)
        {
            sink = new InMemoryEventSink();
            return new Simulation(config, ClosePoints(), new StraightPathfinder(), new AlwaysVisibleLineOfSight(), sink);
        }

        [Test]
        public void MatchStartAndSpawns_AreLogged()
        {
            var sim = NewCombatSim(new MatchConfig { aim = AimSkill.Perfect, rallyRadius = 0f, carefulRadius = 0f, raptorCount = 0, eggCount = 0, personality = Aggressive, perAgentPersonalities = false,seed = 1, teamSize = 1 }, out var sink);
            sim.Start();
            Assert.AreEqual(1, sink.Count("match_start"));
            Assert.AreEqual(2, sink.Count("spawn"));
        }

        [Test]
        public void Engaging_ProducesShotsAndDamage()
        {
            var sim = NewCombatSim(new MatchConfig { aim = AimSkill.Perfect, rallyRadius = 0f, carefulRadius = 0f, raptorCount = 0, eggCount = 0, personality = Aggressive, perAgentPersonalities = false,seed = 1, teamSize = 1 }, out var sink);
            sim.Start();
            for (int i = 0; i < 60; i++) sim.Step();

            Assert.Greater(sink.Count("shot_fired"), 0, "agents in range with LOS should fire");
            Assert.Greater(sink.Count("damage"), 0, "shots should land (perfect aim)");
        }

        [Test]
        public void CombatRunsToDeath_AndMatchEnds()
        {
            var sim = NewCombatSim(new MatchConfig { aim = AimSkill.Perfect, rallyRadius = 0f, carefulRadius = 0f, raptorCount = 0, eggCount = 0, personality = Aggressive, perAgentPersonalities = false,seed = 1, teamSize = 1 }, out var sink);
            sim.Start();
            for (int i = 0; i < 6000 && sim.IsRunning; i++) sim.Step();

            Assert.IsFalse(sim.IsRunning, "match should end once a team is wiped");
            Assert.Greater(sink.Count("death"), 0);
            Assert.AreEqual(1, sink.Count("match_end"));
        }

        // Every soldier shoots the first living enemy, always, so a 1v1 trades shots tick for tick.
        private sealed class ShootOnSightBrain : IAgentBrain
        {
            public Decision Decide(Agent agent, WorldView world)
            {
                foreach (var other in world.Agents)
                    if (other.IsAlive && other.Team != agent.Team)
                        return new Decision { Type = ActionType.Engage, TargetEnemy = other, Destination = other.Position, Intent = "shooting" };
                return new Decision { Type = ActionType.Hold, Destination = agent.Position, Intent = "holding" };
            }
        }

        private static InMemoryEventSink RunDoubleKill(int raptorCount)
        {
            var sink = new InMemoryEventSink();
            var points = ClosePoints();
            points.Nest = new Vector3(0f, 0f, 500f); // raptors stay far from the shootout
            var config = new MatchConfig { aim = AimSkill.Perfect, rallyRadius = 0f, carefulRadius = 0f, seed = 1, teamSize = 1, eggCount = 1, raptorCount = raptorCount };
            config.rifle.damage = config.agentHealth; // one shot each, fired on the same tick
            var sim = new Simulation(config, points, new StraightPathfinder(), new AlwaysVisibleLineOfSight(), sink, brain: new ShootOnSightBrain());
            sim.Start();
            for (int i = 0; i < 60 && sim.IsRunning; i++) sim.Step();

            Assert.IsFalse(sim.IsRunning, "both teams are dead, so the match is over");
            Assert.AreEqual(2, sink.Count("death"));
            Assert.AreEqual(1, sink.Count("match_end"));
            string end = sink.Lines[sink.Lines.Count - 1];
            Assert.AreEqual("match_end", JsonRead.Type(end), "both deaths must be logged before the match ends");
            Assert.AreEqual("mutual_elimination", JsonRead.Field(end, "reason"));
            return sink;
        }

        [Test]
        public void DoubleKill_WithNoRaptorAlive_IsADraw()
        {
            var sink = RunDoubleKill(raptorCount: 0);
            Assert.IsNull(JsonRead.Field(sink.Lines[sink.Lines.Count - 1], "winner"), "nobody is left standing");
        }

        [Test]
        public void DoubleKill_WithARaptorAlive_IsWonByTheRaptors()
        {
            var sink = RunDoubleKill(raptorCount: 1);
            Assert.AreEqual("raptors", JsonRead.Field(sink.Lines[sink.Lines.Count - 1], "winner"));
        }

        [Test]
        public void SingleSurvivor_WithNoRaptorAlive_StillWins()
        {
            var sink = new InMemoryEventSink();
            var config = new MatchConfig { aim = AimSkill.Perfect, rallyRadius = 0f, carefulRadius = 0f, seed = 1, teamSize = 1, eggCount = 1, raptorCount = 0 };
            config.rifle.damage = config.agentHealth * 0.5f;
            var sim = new Simulation(config, ClosePoints(), new StraightPathfinder(), new AlwaysVisibleLineOfSight(), sink, brain: new ShootOnSightBrain());
            sim.Start();
            sim.Agents[1].Health = 1f; // red falls to the first shot, blue survives it
            for (int i = 0; i < 60 && sim.IsRunning; i++) sim.Step();

            string end = sink.Lines[sink.Lines.Count - 1];
            Assert.AreEqual("team_wipe", JsonRead.Field(end, "reason"));
            Assert.AreEqual("blue", JsonRead.Field(end, "winner"));
        }

        [Test]
        public void RifleDepletes_ThenFallsBackToInfiniteSidearm()
        {
            // Tiny rifle pool, unkillable agents (huge HP) so we can observe the weapon switch.
            var config = new MatchConfig
            {
                aim = AimSkill.Perfect, rallyRadius = 0f, carefulRadius = 0f, seed = 1,
                teamSize = 1,
                raptorCount = 0,
                eggCount = 0,
                personality = Aggressive, perAgentPersonalities = false,
                agentHealth = 100000f,
                rifle = new WeaponSpec { name = "rifle", damage = 1f, range = 45f, fireInterval = 0.05f, magazineSize = 2, reloadTime = 0.2f, startingReserve = 2 },
                sidearm = new WeaponSpec { name = "sidearm", damage = 1f, range = 45f, fireInterval = 0.05f, magazineSize = 0, reloadTime = 0f, startingReserve = 0, infinite = true }
            };
            var sim = NewCombatSim(config, out var sink);
            sim.Start();
            for (int i = 0; i < 400; i++) sim.Step();

            int sidearmShots = 0;
            foreach (var line in sink.Lines)
                if (line.Contains("\"type\":\"shot_fired\"") && line.Contains("\"weapon\":\"sidearm\"")) sidearmShots++;

            Assert.Greater(sidearmShots, 0, "once the 4-round rifle pool is spent, the infinite sidearm should take over");
        }

        [Test]
        public void SameSeed_ProducesIdenticalEventStream()
        {
            var a = NewCombatSim(new MatchConfig { aim = AimSkill.Perfect, rallyRadius = 0f, carefulRadius = 0f, raptorCount = 0, eggCount = 0, personality = Aggressive, perAgentPersonalities = false,seed = 777, teamSize = 2 }, out var sinkA);
            var b = NewCombatSim(new MatchConfig { aim = AimSkill.Perfect, rallyRadius = 0f, carefulRadius = 0f, raptorCount = 0, eggCount = 0, personality = Aggressive, perAgentPersonalities = false,seed = 777, teamSize = 2 }, out var sinkB);
            a.Start();
            b.Start();
            for (int i = 0; i < 4000 && (a.IsRunning || b.IsRunning); i++) { a.Step(); b.Step(); }

            Assert.AreEqual(sinkA.Lines.Count, sinkB.Lines.Count, "same seed must yield the same number of events");
            for (int i = 0; i < sinkA.Lines.Count; i++)
                Assert.AreEqual(sinkA.Lines[i], sinkB.Lines[i], $"event stream diverged at line {i}");
        }
    }
}
