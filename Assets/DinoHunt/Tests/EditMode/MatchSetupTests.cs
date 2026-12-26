using System.Collections.Generic;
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
    public class MatchSetupTests
    {
        // Soldiers per team, eggs, raptors: the default, each count at its edges, and every edge at once.
        private static readonly int[][] Counts =
        {
            new[] { 5, 5, 5 },
            new[] { 1, 5, 5 },
            new[] { 5, 5, 0 },
            new[] { 5, 1, 5 },
            new[] { 1, 1, 0 },
            new[] { 1, 1, MatchSetup.MaxRaptors },
            new[] { 1, MatchSetup.MaxEggs, 0 },
            new[] { MatchSetup.MaxSoldiersPerTeam, 1, 0 },
            new[] { MatchSetup.MaxSoldiersPerTeam, MatchSetup.MaxEggs, MatchSetup.MaxRaptors },
        };

        private static MatchConfig ConfigFor(int[] c, ulong seed = 1) =>
            new MatchSetup(c[0], c[1], c[2]).ApplyTo(new MatchConfig { seed = seed });

        [Test]
        public void Default_IsFiveFiveFive_AndMatchesMatchConfig()
        {
            MatchSetup d = MatchSetup.Default;
            Assert.AreEqual(new MatchSetup(5, 5, 5), d);

            var config = new MatchConfig();
            Assert.AreEqual(new MatchSetup(config.teamSize, config.eggCount, config.raptorCount), d);
        }

        [Test]
        public void OutOfRangeCounts_ArePulledToTheNearestLimit()
        {
            var low = new MatchSetup(0, 0, -1);
            Assert.AreEqual(1, low.SoldiersPerTeam);
            Assert.AreEqual(1, low.Eggs);
            Assert.AreEqual(0, low.Raptors);

            var high = new MatchSetup(int.MaxValue, int.MaxValue, int.MaxValue);
            Assert.AreEqual(MatchSetup.MaxSoldiersPerTeam, high.SoldiersPerTeam);
            Assert.AreEqual(MatchSetup.MaxEggs, high.Eggs);
            Assert.AreEqual(MatchSetup.MaxRaptors, high.Raptors);
        }

        [Test]
        public void ApplyTo_ChangesOnlyTheCounts_AndNotTheOriginal()
        {
            var original = new MatchConfig { seed = 77, matchTimerSeconds = 123f };
            MatchConfig applied = new MatchSetup(2, 3, 4).ApplyTo(original);

            Assert.AreEqual(2, applied.teamSize);
            Assert.AreEqual(3, applied.eggCount);
            Assert.AreEqual(4, applied.raptorCount);
            Assert.AreEqual(77UL, applied.seed);
            Assert.AreEqual(123f, applied.matchTimerSeconds);
            Assert.AreEqual(5, original.teamSize, "the caller's config must not change");
        }

        [Test]
        public void Prefs_RememberTheLastChoice_AndRepairBadValues()
        {
            string[] keys = { MatchSetupPrefs.SoldiersKey, MatchSetupPrefs.EggsKey, MatchSetupPrefs.RaptorsKey, MatchSetupPrefs.RoundsKey, MatchSetupPrefs.AimKey };
            var saved = new Dictionary<string, int>(); // the developer's own last choice, put back below
            foreach (string k in keys)
                if (PlayerPrefs.HasKey(k)) saved[k] = PlayerPrefs.GetInt(k);

            try
            {
                foreach (string k in keys) PlayerPrefs.DeleteKey(k);
                Assert.AreEqual(new MatchSetup(5, 5, 5, 3, AimLevel.Easy), MatchSetupPrefs.Load(), "nothing saved yet: a first match is an easy one");

                var choice = new MatchSetup(3, 7, 0, 5, AimLevel.Hard);
                MatchSetupPrefs.Save(choice);
                Assert.AreEqual(choice, MatchSetupPrefs.Load());

                PlayerPrefs.SetInt(MatchSetupPrefs.SoldiersKey, 9999);
                Assert.AreEqual(MatchSetup.MaxSoldiersPerTeam, MatchSetupPrefs.Load().SoldiersPerTeam);
            }
            finally
            {
                foreach (string k in keys)
                    if (saved.TryGetValue(k, out int v)) PlayerPrefs.SetInt(k, v);
                    else PlayerPrefs.DeleteKey(k);
                PlayerPrefs.Save();
            }
        }

        [TestCaseSource(nameof(Counts))]
        public void Spawns_AreCountedAndInsideTheirZones(int soldiers, int eggs, int raptors)
        {
            var layout = new ArenaLayout();
            ArenaPoints points = ArenaGeometry.MakePoints(layout);
            var sim = new Simulation(ConfigFor(new[] { soldiers, eggs, raptors }), points);

            Assert.AreEqual(soldiers * 2, sim.Agents.Count);
            Assert.AreEqual(eggs, sim.Eggs.Count);
            Assert.AreEqual(raptors, sim.Raptors.Count);

            const float bodyRadius = 1.5f; // half of agentSeparation
            foreach (Agent a in sim.Agents)
            {
                Vector3 fromBase = a.Position - (a.Team == Team.Blue ? points.BlueBase : points.RedBase);
                Assert.LessOrEqual(Mathf.Abs(fromBase.x) + bodyRadius, layout.baseSize.x * 0.5f, $"{a.Team} {a.Id} x");
                Assert.LessOrEqual(Mathf.Abs(fromBase.z) + bodyRadius, layout.baseSize.y * 0.5f, $"{a.Team} {a.Id} z");
            }
            foreach (Egg e in sim.Eggs)
                Assert.LessOrEqual((e.Position - points.Nest).magnitude, points.NestRadius, $"egg {e.Id}");
            foreach (Raptor r in sim.Raptors)
                Assert.IsTrue(System.Array.Exists(points.RaptorHides, h => h.Position == r.Position), $"raptor {r.Id} waits in a lair");
        }

        [TestCaseSource(nameof(Counts))]
        public void Match_EndsAndIsReproducible(int soldiers, int eggs, int raptors)
        {
            for (ulong seed = 1; seed <= 3; seed++)
            {
                var counts = new[] { soldiers, eggs, raptors };
                var first = new InMemoryEventSink();
                var second = new InMemoryEventSink();
                MatchResult r = MatchRunner.Run(ConfigFor(counts, seed), new ArenaLayout(), captureSink: first);
                MatchRunner.Run(ConfigFor(counts, seed), new ArenaLayout(), captureSink: second);

                Assert.IsNotNull(r.EndReason, $"seed {seed} never ended");
                Assert.LessOrEqual(r.DurationSeconds, new MatchConfig().matchTimerSeconds + 1f, $"seed {seed}");
                Assert.LessOrEqual(r.BlueEggs + r.RedEggs, eggs, $"seed {seed}");
                CollectionAssert.AreEqual(first.Lines, second.Lines, $"seed {seed} was not reproducible");
                TestContext.WriteLine($"{soldiers}v{soldiers} eggs {eggs} raptors {raptors} seed {seed}: " +
                                      $"{r.EndReason}, winner {r.Winner ?? "draw"}, {r.DurationSeconds:F0}s, eggs {r.BlueEggs}-{r.RedEggs}");
            }
        }
    }
}
