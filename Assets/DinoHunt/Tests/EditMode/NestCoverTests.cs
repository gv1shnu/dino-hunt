using System.Collections.Generic;
using DinoHunt.Arena;
using DinoHunt.Batch;
using DinoHunt.Core;
using DinoHunt.Logging;
using DinoHunt.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;

namespace DinoHunt.Tests
{
    /// <summary>The low walls around the nest, and the raptors that hide, stalk and charge from them.</summary>
    public class NestCoverTests
    {
        // The raptor model measured from its position, at the scale used in the arena scene.
        private const float RaptorNose = 9.6f, RaptorTail = 13.8f, RaptorHalfWidth = 2.4f, RaptorHeight = 11.1f;
        private const float NavClearance = 4f; // Bootstrap.navClearance

        private sealed class NeverSee : ILineOfSight
        {
            public bool CanSee(Vector3 from, Vector3 to) => false;
        }

        private sealed class AlwaysSee : ILineOfSight
        {
            public bool CanSee(Vector3 from, Vector3 to) => true;
        }

        private sealed class Arena
        {
            public ArenaLayout Layout;
            public List<ArenaBox> Boxes;
            public ArenaPoints Points;
        }

        private static Arena Build(ulong seed)
        {
            ArenaLayout layout = ArenaGeometry.Resolve(new ArenaLayout(), seed);
            return new Arena
            {
                Layout = layout,
                Boxes = new List<ArenaBox>(ArenaGeometry.Build(layout, seed, buildingPaletteSize: 4)),
                Points = ArenaGeometry.MakePoints(layout)
            };
        }

        /// <summary>Distance on the ground from a point to a block's footprint; 0 inside it.</summary>
        private static float Gap(Vector3 p, ArenaBox b)
        {
            float dx = Mathf.Max(0f, Mathf.Abs(p.x - b.Center.x) - b.Size.x * 0.5f);
            float dz = Mathf.Max(0f, Mathf.Abs(p.z - b.Center.z) - b.Size.z * 0.5f);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private static float SmallestGap(Vector3 p, List<ArenaBox> boxes)
        {
            float min = float.PositiveInfinity;
            foreach (var b in boxes) min = Mathf.Min(min, Gap(p, b));
            return min;
        }

        /// <summary>Smallest gap between any block and a raptor's whole body, nose to tail tip.</summary>
        private static float BodyGap(Vector3 position, Vector3 facing, List<ArenaBox> boxes)
        {
            float min = float.PositiveInfinity;
            for (float d = -RaptorTail; d <= RaptorNose; d += 0.5f) min = Mathf.Min(min, SmallestGap(position + facing * d, boxes));
            return min - RaptorHalfWidth;
        }

        private static List<ArenaBox> Ring(Arena a) => a.Boxes.FindAll(b => b.Kind == ArenaBoxKind.NestCover);

        // ---- the walls ----

        [Test]
        public void Ring_IsMirrored_SoNeitherTeamIsFavoured()
        {
            for (ulong seed = 1; seed <= 20; seed++)
            {
                Arena a = Build(seed);
                var ring = Ring(a);
                Assert.AreEqual(8, ring.Count);
                foreach (var b in ring)
                {
                    Assert.IsTrue(ring.Exists(o => o.Size == b.Size && o.Center == new Vector3(-b.Center.x, b.Center.y, b.Center.z)), "left/right");
                    Assert.IsTrue(ring.Exists(o => o.Size == b.Size && o.Center == new Vector3(b.Center.x, b.Center.y, -b.Center.z)), "top/bottom");
                }
                foreach (var h in a.Points.RaptorHides)
                    Assert.IsTrue(System.Array.Exists(a.Points.RaptorHides, o => o.Position == new Vector3(-h.Position.x, 0f, h.Position.z)), "lairs left/right");
                foreach (var p in a.Points.StalkPoints)
                    Assert.IsTrue(System.Array.Exists(a.Points.StalkPoints, o => o.Position == new Vector3(-p.Position.x, 0f, p.Position.z)), "stalk points left/right");
            }
        }

        [Test]
        public void NoBlock_TouchesALair_AStalkPoint_OrTheEggs()
        {
            for (ulong seed = 1; seed <= 100; seed++)
            {
                Arena a = Build(seed);
                Assert.IsNotEmpty(a.Points.RaptorHides);
                foreach (var h in a.Points.RaptorHides)
                    Assert.Greater(BodyGap(h.Position, h.Facing, a.Boxes), 0f, $"lair, seed {seed}");
                foreach (var p in a.Points.StalkPoints)
                    Assert.Greater(BodyGap(p.Position, p.Facing, a.Boxes), 0f, $"stalk point, seed {seed}");
                Assert.Greater(SmallestGap(a.Points.Nest, a.Boxes), a.Points.NestRadius + NavClearance, $"eggs, seed {seed}");
            }
        }

        [Test]
        public void Ring_IsTallEnoughToHideARaptor()
        {
            foreach (var b in Ring(Build(1))) Assert.Greater(b.Size.y, RaptorHeight);
        }

        [Test]
        public void Ring_LeavesWalkableGapsOnEverySide()
        {
            for (ulong seed = 1; seed <= 100; seed++)
            {
                Arena a = Build(seed);
                var ring = Ring(a);
                for (int i = 0; i < ring.Count; i++)
                    foreach (var o in a.Boxes)
                    {
                        if (o.Center == ring[i].Center) continue;
                        float dx = Mathf.Max(0f, Mathf.Abs(o.Center.x - ring[i].Center.x) - (o.Size.x + ring[i].Size.x) * 0.5f);
                        float dz = Mathf.Max(0f, Mathf.Abs(o.Center.z - ring[i].Center.z) - (o.Size.z + ring[i].Size.z) * 0.5f);
                        Assert.Greater(Mathf.Sqrt(dx * dx + dz * dz), NavClearance * 2f, $"gap beside a nest wall, seed {seed}");
                    }
            }
        }

        // ---- getting there ----

        private static List<Vector3> Destinations(Arena a)
        {
            var to = new List<Vector3> { a.Points.Nest };
            foreach (var h in a.Points.RaptorHides) to.Add(h.Position);
            foreach (var p in a.Points.StalkPoints) to.Add(p.Position);
            return to;
        }

        [Test]
        public void Grid_ReachesNestAndEveryLair_FromBothBases()
        {
            var path = new List<Vector3>();
            for (ulong seed = 1; seed <= 20; seed++)
            {
                Arena a = Build(seed);
                var grid = new GridPathfinder(a.Boxes, a.Layout);
                foreach (var from in new[] { a.Points.BlueBase, a.Points.RedBase })
                    foreach (var to in Destinations(a))
                    {
                        Assert.IsTrue(grid.TryFindPath(from, to, path));
                        Assert.AreEqual(to, path[path.Count - 1]);
                        // The grid answers "no route" with a straight line, so walk it: no step may be inside a block.
                        for (int i = 1; i < path.Count; i++)
                            for (int s = 0; s <= 40; s++)
                                Assert.Greater(SmallestGap(Vector3.Lerp(path[i - 1], path[i], s / 40f), a.Boxes), 0f, $"route through a block, seed {seed}, to {to}");
                    }
            }
        }

        [Test]
        public void Grid_NeverFallsBackToAStraightLineThroughABlock()
        {
            var path = new List<Vector3>();
            for (ulong seed = 1; seed <= 100; seed++)
            {
                Arena a = Build(seed);
                var grid = new GridPathfinder(a.Boxes, a.Layout);
                var rng = new DeterministicRandom(seed);
                for (int trip = 0; trip < 20; trip++)
                {
                    Vector3 from = OpenGround(a, ref rng), to = OpenGround(a, ref rng);
                    Assert.IsTrue(grid.TryFindPath(from, to, path));
                    for (int i = 1; i < path.Count; i++)
                    {
                        int steps = Mathf.CeilToInt(Vector3.Distance(path[i - 1], path[i]));
                        for (int s = 0; s <= steps; s++)
                            Assert.Greater(SmallestGap(Vector3.Lerp(path[i - 1], path[i], s / (float)Mathf.Max(1, steps)), a.Boxes), 0f, $"seed {seed}: route from {from} to {to} goes through a block");
                    }
                }
            }
        }

        /// <summary>A random spot on the field with room for a unit to stand.</summary>
        private static Vector3 OpenGround(Arena a, ref DeterministicRandom rng)
        {
            while (true)
            {
                float hx = ArenaGeometry.HalfX(a.Layout), hz = ArenaGeometry.HalfZ(a.Layout);
                var p = new Vector3(rng.NextFloat(-hx, hx), 0f, rng.NextFloat(-hz, hz));
                if (SmallestGap(p, a.Boxes) > NavClearance + 2f) return p;
            }
        }

        [Test]
        public void SimulatedSoldiers_NeverWalkThroughABlock()
        {
            for (ulong seed = 1; seed <= 12; seed++)
            {
                Arena a = Build(seed);
                var sim = new Simulation(new MatchConfig { seed = seed }, a.Points, new GridPathfinder(a.Boxes, a.Layout), new AnalyticLineOfSight(a.Boxes));
                sim.Start();
                for (int t = 0; t < 60 * 240 && sim.IsRunning; t++)
                {
                    sim.Step();
                    foreach (Agent s in sim.Agents)
                        if (s.IsAlive) Assert.Greater(SmallestGap(s.Position, a.Boxes), 0f, $"seed {seed}: agent {s.Id} is inside a block at {s.Position}, {s.Intent}");
                }
            }
        }

        [Test]
        public void NavMesh_ReachesNestAndEveryLair_FromBothBases()
        {
            for (ulong seed = 1; seed <= 5; seed++)
            {
                Arena a = Build(seed);
                using (var nav = new BakedNavMesh(a))
                {
                    var filter = new NavMeshQueryFilter { agentTypeID = nav.AgentType, areaMask = NavMesh.AllAreas };
                    var path = new NavMeshPath();
                    foreach (var from in new[] { a.Points.BlueBase, a.Points.RedBase })
                        foreach (var to in Destinations(a))
                        {
                            Assert.IsTrue(NavMesh.SamplePosition(from, out var s, 2f, filter), "base is on the mesh");
                            Assert.IsTrue(NavMesh.SamplePosition(to, out var e, 1f, filter), $"{to} is on the mesh, seed {seed}");
                            Assert.IsTrue(NavMesh.CalculatePath(s.position, e.position, filter, path));
                            Assert.AreEqual(NavMeshPathStatus.PathComplete, path.status, $"to {to}, seed {seed}");
                        }
                }
            }
        }

        /// <summary>The same bake settings the game uses, straight from the block list.</summary>
        private sealed class BakedNavMesh : System.IDisposable
        {
            public readonly int AgentType;
            private NavMeshDataInstance _instance;

            public BakedNavMesh(Arena a)
            {
                var settings = NavMesh.GetSettingsByIndex(0); // a copy: CreateSettings would edit the project's settings file
                settings.agentRadius = NavClearance;
                settings.agentHeight = 2f;
                settings.agentClimb = 0.75f;
                settings.agentSlope = 45f;
                AgentType = settings.agentTypeID;

                float span = (ArenaGeometry.Extent(a.Layout) + ArenaGeometry.GroundMargin) * 2f; // as ArenaBuilder.BuildGround
                var size = new Vector3(span, 1f, span);
                var sources = new List<NavMeshBuildSource> { Box(new Vector3(0f, -0.5f, 0f), size) };
                foreach (var b in a.Boxes) sources.Add(Box(b.Center, b.Size));
                var data = NavMeshBuilder.BuildNavMeshData(settings, sources, new Bounds(Vector3.zero, size + Vector3.up * 200f), Vector3.zero, Quaternion.identity);
                _instance = NavMesh.AddNavMeshData(data);
            }

            private static NavMeshBuildSource Box(Vector3 center, Vector3 size) => new NavMeshBuildSource
            {
                shape = NavMeshBuildSourceShape.Box,
                size = size,
                transform = Matrix4x4.Translate(center)
            };

            public void Dispose()
            {
                _instance.Remove();
            }
        }

        // ---- whole matches ----

        [Test]
        public void Raptors_NeverStepInsideABlock_WithEitherPathfinder()
        {
            // Now and then one team wipes out the other before anyone reaches the nest, so ask for
            // hunts in most matches rather than in every one.
            int gridHunts = 0, navHunts = 0;
            for (ulong seed = 1; seed <= 6; seed++)
            {
                Arena a = Build(seed);
                if (RaptorsHuntWithoutEnteringBlocks(a, seed, new GridPathfinder(a.Boxes, a.Layout), "grid")) gridHunts++;
                using (var nav = new BakedNavMesh(a))
                    if (RaptorsHuntWithoutEnteringBlocks(a, seed, new NavMeshPathfinder(NavClearance * 2f, nav.AgentType), "NavMesh")) navHunts++;
            }
            Assert.GreaterOrEqual(gridHunts, 4, "grid");
            Assert.GreaterOrEqual(navHunts, 4, "NavMesh");
        }

        private static bool RaptorsHuntWithoutEnteringBlocks(Arena a, ulong seed, IPathfinder pathfinder, string name)
        {
            var sim = new Simulation(new MatchConfig { seed = seed }, a.Points, pathfinder, new AnalyticLineOfSight(a.Boxes), new InMemoryEventSink());
            sim.Start();
            bool hunted = false;
            var before = new Vector3[sim.Raptors.Count];
            for (int i = 0; i < 60 * 240 && sim.IsRunning; i++)
            {
                for (int k = 0; k < before.Length; k++) before[k] = sim.Raptors[k].Position;
                sim.Step();
                foreach (var r in sim.Raptors)
                {
                    if (!r.IsAlive) continue;
                    hunted |= r.State == RaptorState.Hunting;
                    Assert.Greater(SmallestGap(r.Position, a.Boxes), 0f, $"{name}: {r.LogId} is inside a block at {r.Position}, seed {seed}");
                    bool lyingInWait = r.State == RaptorState.Idle || (r.Target != null && !r.Committed);
                    if (lyingInWait && r.Position == before[r.Id])
                        Assert.Greater(BodyGap(r.Position, r.Facing, a.Boxes), 0f, $"{name}: {r.LogId} pokes through a block at {r.Position}, seed {seed}");
                }
            }
            return hunted;
        }

        [Test]
        public void SameSeed_GivesTheSameMatch()
        {
            foreach (ulong seed in new ulong[] { 1, 7, 42 })
            {
                var first = new InMemoryEventSink();
                var second = new InMemoryEventSink();
                MatchRunner.Run(new MatchConfig { seed = seed }, new ArenaLayout(), captureSink: first);
                MatchRunner.Run(new MatchConfig { seed = seed }, new ArenaLayout(), captureSink: second);
                Assert.Greater(first.Count("raptor_aggro"), 0);
                CollectionAssert.AreEqual(first.Lines, second.Lines);
            }
        }

        // ---- behaviour ----

        /// <summary>One blue agent that stands still where it is put, one raptor, open ground.</summary>
        private static Simulation Duel(ILineOfSight los, Vector3 agentAt, MatchConfig config, out InMemoryEventSink sink)
        {
            Arena a = Build(1);
            a.Points.BlueBase = agentAt;
            sink = new InMemoryEventSink();
            config.seed = 1; config.teamSize = 1; config.raptorCount = 1; config.eggCount = 0; config.agentSpeed = 0f;
            var sim = new Simulation(config, a.Points, new GridPathfinder(Ring(a), a.Layout), los, sink, brain: new StubBrain());
            sim.Start();
            return sim;
        }

        [Test]
        public void IdleRaptors_WaitInSeparateLairs()
        {
            Arena a = Build(3);
            var sim = new Simulation(new MatchConfig { seed = 3, raptorCount = 8 }, a.Points, new GridPathfinder(a.Boxes, a.Layout), new NeverSee(), new InMemoryEventSink(), brain: new StubBrain());
            sim.Start();
            var taken = new HashSet<Vector3>();
            foreach (var r in sim.Raptors)
            {
                Assert.IsTrue(System.Array.Exists(a.Points.RaptorHides, h => h.Position == r.Position), "spawns in a lair");
                Assert.IsTrue(taken.Add(r.Position), "no two raptors share one while there is room");
                Assert.AreEqual(RaptorState.Idle, r.State);
            }
        }

        [Test]
        public void ALoneRaptor_WaitsOnEitherSideAboutEqually()
        {
            int left = 0;
            const int matches = 400;
            for (ulong seed = 1; seed <= matches; seed++)
            {
                Arena a = Build(1);
                var sim = new Simulation(new MatchConfig { seed = seed, raptorCount = 1 }, a.Points, null, new NeverSee(), new InMemoryEventSink(), brain: new StubBrain());
                sim.Start();
                if (sim.Raptors[0].Position.x < 0f) left++;
            }
            Assert.That(left, Is.InRange(160, 240), "4 standard deviations either side of an even split");
        }

        [Test]
        public void HuntingRaptor_StalksToCoverFirst_ThenChargesFaster()
        {
            // It has to see its prey to hunt it, and nobody shoots at it: a raptor that is hurt turns away.
            var config = new MatchConfig { packCommitDelay = 3f, packCommitJitter = 0f };
            config.pack.backOffHurt = float.PositiveInfinity;
            var sim = Duel(new AlwaysSee(), new Vector3(-20f, 0f, 0f), config, out var sink);
            var raptor = sim.Raptors[0];
            raptor.Position = new Vector3(20f, 0f, 0f);

            float stalkSpeed = 0f, chargeSpeed = 0f;
            bool stalked = false;
            for (int i = 0; i < 1200 && sim.IsRunning; i++)
            {
                Vector3 before = raptor.Position;
                sim.Step();
                float speed = (raptor.Position - before).magnitude / config.fixedDeltaTime;
                if (raptor.Target == null) continue;
                if (raptor.Committed) chargeSpeed = Mathf.Max(chargeSpeed, speed);
                else
                {
                    stalkSpeed = Mathf.Max(stalkSpeed, speed);
                    stalked |= raptor.StalkIndex >= 0;
                }
            }

            Assert.IsTrue(stalked, "it should pick cover before it commits");
            Assert.AreEqual(config.raptorSpeed, stalkSpeed, 0.1f);
            Assert.AreEqual(config.raptorChargeSpeed, chargeSpeed, 0.1f);
            Assert.Greater(config.raptorChargeSpeed, config.agentSpeed);
        }

        [Test]
        public void StalkingRaptor_PicksCoverItsPreyCannotSee()
        {
            Arena a = Build(1);
            var los = new AnalyticLineOfSight(Ring(a));
            var prey = new Vector3(-24f, 0f, 0f);
            var sim = Duel(los, prey, new MatchConfig { packCommitDelay = 30f, packCommitJitter = 0f, raptorPounceRange = 0f }, out _);
            var raptor = sim.Raptors[0];
            for (int i = 0; i < 600 && raptor.StalkIndex < 0; i++) sim.Step();

            Assert.GreaterOrEqual(raptor.StalkIndex, 0, "it should start stalking");
            Vector3 eye = Vector3.up * 2f;
            Assert.IsFalse(los.CanSee(raptor.Target.Position + eye, a.Points.StalkPoints[raptor.StalkIndex].Position + eye));
        }

        [Test]
        public void ArenaWithoutNestCover_KeepsTheOldIdleRaptors()
        {
            ArenaLayout layout = ArenaGeometry.Resolve(new ArenaLayout { nestCoverDistance = 0f }, 1);
            var points = ArenaGeometry.MakePoints(layout);
            Assert.IsEmpty(points.RaptorHides);
            Assert.IsEmpty(points.StalkPoints);
            Assert.IsFalse(new List<ArenaBox>(ArenaGeometry.Build(layout, 1, buildingPaletteSize: 4)).Exists(b => b.Kind == ArenaBoxKind.NestCover));
        }
    }
}
