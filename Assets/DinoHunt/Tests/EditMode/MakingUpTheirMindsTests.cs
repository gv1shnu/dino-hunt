using System.Collections.Generic;
using System.Linq;
using DinoHunt.Arena;
using DinoHunt.Batch;
using DinoHunt.Core;
using DinoHunt.Logging;
using DinoHunt.Sim;
using NUnit.Framework;
using UnityEngine;

namespace DinoHunt.Tests
{
    /// <summary>
    /// Soldiers used to change their minds every tick: walking towards a raptor they saw it, turning away
    /// they forgot it. These hold the cures in place: a short memory for what was seen, a lean towards
    /// carrying on, fear that wears off, and looking for eggs nobody has reported.
    /// </summary>
    public class MakingUpTheirMindsTests
    {
        /// <summary>The normal brain, counting how often a soldier goes from one thing to another and back within a quarter of a second.</summary>
        private sealed class CountingBrain : IAgentBrain
        {
            private readonly IAgentBrain _brain = new UtilityBrain();
            private readonly Dictionary<Agent, List<(double At, ActionType Was)>> _changes = new Dictionary<Agent, List<(double, ActionType)>>();
            private long _ticks;
            private int _flips;
            private readonly Dictionary<string, int> _pairs = new Dictionary<string, int>();

            public string Worst => string.Join(", ", _pairs.OrderByDescending(p => p.Value).Take(3).Select(p => $"{p.Key} {p.Value}"));

            public double FlipsPerMinute => _flips / (_ticks / 3600.0);

            public Decision Decide(Agent a, WorldView w)
            {
                ActionType was = a.Doing;
                Decision d = _brain.Decide(a, w);
                _ticks++;
                if (!_changes.TryGetValue(a, out var changes)) _changes[a] = changes = new List<(double, ActionType)>();
                if (d.Type != was)
                {
                    if (changes.Any(c => w.Now - c.At < 0.25 && c.Was == d.Type))
                    {
                        _flips++;
                        string pair = $"{a.Team}{a.Id} {was}/{d.Type}";
                        _pairs[pair] = _pairs.TryGetValue(pair, out int n) ? n + 1 : 1;
                    }
                    changes.Add((w.Now, was));
                    changes.RemoveAll(c => w.Now - c.At >= 0.25);
                }
                return d;
            }
        }

        // The worst matches found before the cure, up to 260 flips a soldier-minute.
        [TestCase(ArenaMap.FallenBase, 19UL)]
        [TestCase(ArenaMap.FallenBase, 71UL)]
        [TestCase(ArenaMap.FallenBase, 143UL)]
        [TestCase(ArenaMap.FallenBase, 210UL)]
        [TestCase(ArenaMap.Random, 30UL)]
        [TestCase(ArenaMap.Random, 40UL)]
        [TestCase(ArenaMap.Random, 57UL)]
        public void Soldiers_DoNotFlipBackAndForth(ArenaMap map, ulong seed)
        {
            var brain = new CountingBrain();
            MatchRunner.Run(new MatchConfig { seed = seed }, new ArenaLayout { map = map }, brain: brain);
            TestContext.WriteLine($"{brain.FlipsPerMinute:0.0} flips a soldier-minute");
            Assert.Less(brain.FlipsPerMinute, 10.0, brain.Worst);
        }

        private sealed class Sight : ILineOfSight
        {
            public bool Open = true;
            public bool CanSee(Vector3 from, Vector3 to) => Open;
        }

        private static readonly ArenaPoints Points = new ArenaPoints
        {
            Nest = Vector3.zero, BlueBase = new Vector3(-50f, 0f, 0f), RedBase = new Vector3(50f, 0f, 0f)
        };

        private static Agent Soldier(int id, Team team, Vector3 at)
        {
            var weapon = new WeaponState(new WeaponSpec(), new WeaponSpec { name = "sidearm", magazineSize = 0, infinite = true, range = 45f });
            return new Agent(id, team, at, 7f, new DeterministicRandom((ulong)id), 100f, weapon);
        }

        [Test]
        public void ASoldier_RemembersARaptorForAMoment_AfterTurningAway()
        {
            Agent soldier = Soldier(0, Team.Blue, Vector3.zero);
            var raptor = new Raptor(0, new Vector3(0f, 0f, 20f), 100f);
            var world = new WorldView(new[] { soldier }, new[] { raptor }, new Egg[0], Points, new Sight(), 80f, 140f) { SightMemorySeconds = 1.5f };

            world.BeginTick(1.0);
            Assert.AreSame(raptor, world.NearestRaptor(soldier, out _));
            soldier.Facing = Vector3.back;
            world.BeginTick(2.0);
            Assert.AreSame(raptor, world.NearestRaptor(soldier, out _), "still in mind a second later");
            world.BeginTick(3.0);
            Assert.IsNull(world.NearestRaptor(soldier, out _), "forgotten after that");
        }

        [Test]
        public void ASoldier_NeverKnowsOfARaptorItHasNotSeen()
        {
            Agent soldier = Soldier(0, Team.Blue, Vector3.zero);
            var world = new WorldView(new[] { soldier }, new[] { new Raptor(0, new Vector3(0f, 0f, 20f), 100f) }, new Egg[0], Points,
                                      new Sight { Open = false }, 80f, 140f) { SightMemorySeconds = 1.5f };
            for (int i = 0; i < 10; i++)
            {
                world.BeginTick(i * 0.1);
                Assert.IsNull(world.NearestRaptor(soldier, out _));
            }
        }

        [Test]
        public void WithTheNestEmpty_ASoldierLooksForTheLostEgg_WithoutBeingToldWhereItIs()
        {
            Agent soldier = Soldier(0, Team.Blue, Points.BlueBase);
            var egg = new Egg(0, new Vector3(20f, 0f, 30f)) { State = EggState.Dropped };
            var world = new WorldView(new[] { soldier }, new Raptor[0], new[] { egg }, Points, new Sight { Open = false }, 80f, 140f);
            world.BeginTick(1.0);

            Decision d = new UtilityBrain().Decide(soldier, world);
            Assert.AreEqual(ActionType.Investigate, d.Type);
            Assert.Greater((d.Destination - egg.Position).magnitude, 1f, "it must not know where the egg lies");

            soldier.Position = d.Destination;
            world.BeginTick(2.0);
            Assert.Greater((world.NextPlaceToSearch(soldier) - d.Destination).magnitude, 1f, "it moves on to the next place");
        }

        [Test]
        public void ARaptor_LeavesPreyBeyondItsLeashAlone([Values(61f, 70f)] float distance)
        {
            // Holding still where the raptor can see it, but not get at it. It used to stand there and scream for ever.
            var config = new MatchConfig { seed = 1, teamSize = 1, raptorCount = 1, eggCount = 0, raptorSightRange = 200f, matchTimerSeconds = 60f };
            var points = new ArenaPoints { Nest = Vector3.zero, BlueBase = new Vector3(-distance, 0f, 0f), RedBase = new Vector3(400f, 0f, 0f), NestRadius = 8f };
            var sink = new InMemoryEventSink();
            var sim = new Simulation(config, points, null, new Sight(), sink, brain: new StandingStill());
            sim.Start();
            for (int i = 0; i < 1800 && sim.IsRunning; i++) sim.Step();

            bool canBeReached = distance <= config.raptorLeashDistance + config.clawRange;
            Assert.LessOrEqual(sink.Count("raptor_screech"), 3);
            Assert.AreEqual(canBeReached, sink.Count("raptor_aggro") > 0);
        }

        private sealed class StandingStill : IAgentBrain
        {
            public Decision Decide(Agent a, WorldView w) => new Decision { Type = ActionType.Hold, Destination = a.Position, Intent = "holding" };
        }
    }
}
