using System;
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
using UnityEngine.AI;
using Object = UnityEngine.Object;

namespace DinoHunt.Tests
{
    public class FallenBaseTests
    {
        private static readonly ArenaLayout Layout = new ArenaLayout { map = ArenaMap.FallenBase };
        private static List<ArenaBox> Boxes() => ArenaGeometry.Build(Layout, 1, 1);
        private static Vector3 Flip(Vector3 p) => new Vector3(-p.x, p.y, p.z);

        [Test]
        public void EveryBlock_HasItsMirrorImage()
        {
            List<ArenaBox> boxes = Boxes();
            foreach (ArenaBox b in boxes)
                Assert.IsTrue(boxes.Any(o => o.Tag == b.Tag && (o.Center - Flip(b.Center)).magnitude < 0.01f && (o.Size - b.Size).magnitude < 0.01f
                                             && Mathf.Abs(Mathf.DeltaAngle(o.Yaw * 2f, -b.Yaw * 2f)) < 0.1f), $"{b.Tag} at {b.Center}");
        }

        [Test]
        public void TheLand_IsTheSameOnBothSides()
        {
            for (float y = 0f; y <= 90f; y += 1.7f)
                for (float x = 0f; x <= 90f; x += 1.3f)
                    Assert.AreEqual(FallenBaseMap.HeightAt(x, y), FallenBaseMap.HeightAt(180f - x, y), 1e-3f);
        }

        [Test]
        public void AllThreeLanes_ReachTheNest_AtEqualLengthForBothTeams([Values(false, true)] bool navMesh)
        {
            WithPathfinder(navMesh, path =>
            {
                ArenaPoints p = ArenaGeometry.MakePoints(Layout);
                Assert.AreEqual(3, p.Lanes.Length);
                for (int lane = 0; lane < p.Lanes.Length; lane++)
                {
                    float blue = LaneLength(path, p, lane, false), red = LaneLength(path, p, lane, true);
                    TestContext.WriteLine($"{FallenBaseMap.LaneNames[lane]}: blue {blue / 2f:0.0} m, red {red / 2f:0.0} m");
                    Assert.AreEqual(blue, red, blue * 0.01f);
                }
            });
        }

        [Test]
        public void EveryRoomAndLair_CanBeReached([Values(false, true)] bool navMesh)
        {
            var spots = new List<Vector3>();
            foreach (Rect r in new[] { FallenBaseMap.Barracks1, FallenBaseMap.Barracks2, FallenBaseMap.Hangar, FallenBaseMap.Ship })
                spots.Add(FallenBaseMap.ToWorld(r.center.x, r.center.y));
            spots.Add(FallenBaseMap.ToWorld(FallenBaseMap.Tower.center.x, 18f));
            spots.Add(FallenBaseMap.ToWorld(50f, 12f)); // the hangar's back room
            spots.AddRange(spots.ToArray().Select(Flip));
            ArenaPoints p = ArenaGeometry.MakePoints(Layout);
            spots.AddRange(p.RaptorHides.Concat(p.StalkPoints).Select(h => h.Position));

            WithPathfinder(navMesh, path =>
            {
                foreach (Vector3 spot in spots) Walk(path, p.BlueBase, spot);
            });
        }

        [Test]
        public void FullMatches_KeepEveryoneOutOfTheWalls_AndRepeatExactly([Values(3ul, 11ul)] ulong seed)
        {
            List<ArenaBox> boxes = Boxes().Where(b => !b.IsOverhead).ToList();
            List<string> Play()
            {
                var sink = new InMemoryEventSink();
                var sim = new Simulation(new MatchConfig { seed = seed }, ArenaGeometry.MakePoints(Layout), new GridPathfinder(boxes, Layout), new AnalyticLineOfSight(Boxes()), sink);
                sim.Start();
                for (int t = 0; sim.IsRunning && t < 60 * 600; t++)
                {
                    sim.Step();
                    if (t % 5 != 0) continue;
                    foreach (Agent a in sim.Agents) if (a.IsAlive) AssertOutside(boxes, a.Position);
                    foreach (Raptor r in sim.Raptors) if (r.IsAlive) AssertOutside(boxes, r.Position);
                }
                return sink.Lines.ToList();
            }

            CollectionAssert.AreEqual(Play(), Play());
        }

        [Test]
        public void Scenery_HasNoColliders_SoItCannotChangeAMatch()
        {
            var arena = new ArenaBuilder(Layout);
            arena.Build(1);
            try
            {
                Transform scenery = arena.Root.Find("Scenery");
                Assert.IsNotNull(scenery);
                Assert.IsEmpty(scenery.GetComponentsInChildren<Collider>());
                Assert.AreEqual(Boxes().Count + 1, arena.Root.Find("Collision").GetComponentsInChildren<BoxCollider>().Length);
            }
            finally
            {
                Object.DestroyImmediate(arena.Root.gameObject);
                RenderSettings.fog = false;
            }
        }

        [Test]
        public void MapChoice_IsRemembered()
        {
            bool had = PlayerPrefs.HasKey(MatchSetupPrefs.MapKey);
            ArenaMap before = MatchSetupPrefs.LoadMap();
            try
            {
                MatchSetupPrefs.SaveMap(ArenaMap.Random);
                Assert.AreEqual(ArenaMap.Random, MatchSetupPrefs.LoadMap());
                PlayerPrefs.DeleteKey(MatchSetupPrefs.MapKey);
                Assert.AreEqual(ArenaMap.FallenBase, MatchSetupPrefs.LoadMap(), "the fallen base is the usual map");
            }
            finally
            {
                if (had) MatchSetupPrefs.SaveMap(before); else PlayerPrefs.DeleteKey(MatchSetupPrefs.MapKey);
            }
        }

        private static void AssertOutside(List<ArenaBox> boxes, Vector3 p)
        {
            foreach (ArenaBox b in boxes)
                if (b.DistanceXZ(p) <= 0f) Assert.Fail($"{p} is inside {b.Tag} at {b.Center}");
        }

        private static float LaneLength(IPathfinder path, ArenaPoints p, int lane, bool red)
        {
            Vector3 at = red ? p.RedBase : p.BlueBase;
            float total = 0f;
            foreach (Vector3 w in p.Lanes[lane].Append(p.Nest))
            {
                Vector3 next = red ? Flip(w) : w;
                total += Walk(path, at, next);
                at = next;
            }
            return total;
        }

        private static float Walk(IPathfinder path, Vector3 from, Vector3 to)
        {
            var corners = new List<Vector3>();
            Assert.IsTrue(path.TryFindPath(from, to, corners), $"no way from {from} to {to}");
            Vector3 end = corners[corners.Count - 1];
            end.y = to.y;
            Assert.Less(Vector3.Distance(end, to), 1.6f, $"the way from {from} stops short of {to}");
            float length = 0f;
            for (int i = 1; i < corners.Count; i++) length += Vector3.Distance(corners[i - 1], corners[i]);
            return length;
        }

        private static void WithPathfinder(bool navMesh, Action<IPathfinder> check)
        {
            List<ArenaBox> boxes = Boxes();
            if (!navMesh) { check(new GridPathfinder(boxes, Layout)); return; }

            var sources = new List<NavMeshBuildSource>();
            void Add(Vector3 centre, Vector3 size, float yaw) => sources.Add(new NavMeshBuildSource
            {
                shape = NavMeshBuildSourceShape.Box, size = size, transform = Matrix4x4.TRS(centre, Quaternion.Euler(0f, yaw, 0f), Vector3.one)
            });
            var span = new Vector3(FallenBaseMap.HalfX * 2f + 20f, 1f, FallenBaseMap.HalfZ * 2f + 20f);
            Add(Vector3.down * 0.5f, span, 0f);
            foreach (ArenaBox b in boxes) Add(b.Center, b.Size, b.Yaw);

            NavMeshBuildSettings s = NavMesh.GetSettingsByIndex(0);
            s.agentRadius = FallenBaseMap.Clearance;
            s.agentHeight = ArenaBox.Headroom;
            s.agentClimb = 0.75f;
            NavMeshDataInstance baked = NavMesh.AddNavMeshData(NavMeshBuilder.BuildNavMeshData(s, sources, new Bounds(Vector3.zero, span + Vector3.up * 100f), Vector3.zero, Quaternion.identity));
            try { check(new NavMeshPathfinder(FallenBaseMap.Clearance * 2f, s.agentTypeID)); }
            finally { baked.Remove(); }
        }
    }
}
