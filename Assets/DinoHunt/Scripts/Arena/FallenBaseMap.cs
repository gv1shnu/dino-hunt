using System.Collections.Generic;
using DinoHunt.Sim;
using UnityEngine;

namespace DinoHunt.Arena
{
    /// <summary>
    /// The first hand-made map: a fallen military base with the open sea on one side. Pure data like
    /// ArenaGeometry, so a played match, a batch match and the walk-through all share one world.
    ///
    /// Written in metres on a plan 180 wide and 90 deep: x runs from the blue camp to the red one, y from
    /// the inland fence to the sea. Only the blue half is written down; every piece is mirrored about
    /// x = 90, so the two sides are equal by construction. A game unit is half a metre here, the scale at
    /// which the existing balance values make sense: soldiers run 5.5 m/s and see 40 m.
    ///
    /// Three lanes run camp to nest: through the buildings, along the open runway, and down the trench
    /// beside the beach.
    /// </summary>
    public static class FallenBaseMap
    {
        public const float UnitsPerMetre = 2f;
        public const float Width = 180f, Depth = 90f, Middle = Width * 0.5f;

        /// <summary>Half a metre either side of a unit's centre: a soldier's shoulders, through a two metre door.</summary>
        public const float Clearance = 1f;
        public const float GridCell = 1f;
        public const float HalfX = Middle * UnitsPerMetre, HalfZ = Depth * 0.5f * UnitsPerMetre;

        // ---- places other code needs, in metres ----

        public const float FenceY = 5f, ShoreY = 75f, SeaLimitY = 80f, SeaLevel = -0.55f;
        public const float CraterRadius = 16.5f, CraterDepth = 1.5f;
        public const float TrenchDepth = 1.4f, TrenchWidth = 2f, ParapetHeight = 0.5f;
        public static readonly Vector2 Nest = new Vector2(Middle, 45f);
        public static readonly Vector2 BlueDrop = new Vector2(11f, 45f);
        public static readonly Rect Camp = new Rect(3f, 33f, 16f, 24f);
        public static readonly Rect Barracks1 = new Rect(24f, 9f, 15f, 10f), Barracks2 = new Rect(24f, 22f, 15f, 10f);
        public static readonly Rect Hangar = new Rect(45f, 8f, 22f, 24f);
        public static readonly Rect Tower = new Rect(83f, 9f, 14f, 12f);
        public static readonly Rect Runway = new Rect(0f, 38f, 180f, 14f);
        /// <summary>Shifted a metre inland-left of the plan (76-106) so it centres on x = 90 like everything else.</summary>
        public static readonly Rect Ship = new Rect(75f, 69f, 30f, 10f);
        public static readonly Vector2[] Trench =
        {
            new Vector2(26f, 58f), new Vector2(40f, 60f), new Vector2(50f, 57f), new Vector2(66f, 60f), new Vector2(76f, 57f)
        };
        /// <summary>A pocket dug out of the trench's sea side, big enough for a raptor.</summary>
        public static readonly Rect Dugout = new Rect(46.6f, 56.6f, 6.8f, 3.4f);

        private const float WallThickness = 0.4f, DoorHeight = 2.3f, CraterWallHeight = 1.9f;
        private const float HangarHeight = 7f, BarracksHeight = 3f, TowerHeight = 4f, HullHeight = 4.5f;

        /// <summary>Plan metres to world units. The nest is the origin and the sea lies towards +Z.</summary>
        public static Vector3 ToWorld(float x, float y, float height = 0f) =>
            new Vector3((x - Nest.x) * UnitsPerMetre, height * UnitsPerMetre, (y - Nest.y) * UnitsPerMetre);

        public static Vector2 ToPlan(Vector3 world) =>
            new Vector2(world.x / UnitsPerMetre + Nest.x, world.z / UnitsPerMetre + Nest.y);

        // ---- waypoints ----

        public static ArenaPoints MakePoints() => new ArenaPoints
        {
            Nest = Vector3.zero,
            BlueBase = ToWorld(BlueDrop.x, BlueDrop.y),
            RedBase = ToWorld(Width - BlueDrop.x, BlueDrop.y),
            NestRadius = 8f * UnitsPerMetre,
            DeliveryRadius = 8f * UnitsPerMetre,
            EyeHeight = 1.65f * UnitsPerMetre,
            GroundHeight = GroundHeight,
            TightSpacing = 0.8f * UnitsPerMetre,
            SpawnSpacing = 1.4f * UnitsPerMetre,
            Lanes = Lanes(),
            RaptorHides = Mirrored(Lairs),
            StalkPoints = Mirrored(Lairs, StalkSpots)
        };

        /// <summary>Names match the order of <see cref="Lanes"/>.</summary>
        public static readonly string[] LaneNames = { "base", "runway", "trench" };

        private static Vector3[][] Lanes() => new[]
        {
            Way(21f, 20.5f, 42f, 20f, 56f, 20f, 70f, 19f, 78f, 28f, 80.5f, 35.5f), // ends in the crater, or a path may pick a longer gap
            Way(24f, 44f, 44f, 42.3f, 66f, 42.6f),
            Way(24.5f, 57.8f, 40f, 60f, 50f, 57.4f, 66f, 60f, 77.5f, 56.4f)
        };

        private static Vector3[] Way(params float[] xy)
        {
            var way = new Vector3[xy.Length / 2];
            for (int i = 0; i < way.Length; i++) way[i] = ToWorld(xy[i * 2], xy[i * 2 + 1]);
            return way;
        }

        // Plan position and the way the raptor faces, blue side only. The first three lie round the
        // crater, between its walls and the slabs on its rim; the rest are out on the other two lanes.
        private static readonly float[] Lairs =
        {
            RimX(157.5f), RimY(157.5f), 112.5f - 45f,
            RimX(202.5f), RimY(202.5f), 292.5f,
            RimX(247.5f), RimY(247.5f), 337.5f,
            51f, 12f, 0f,
            62f, 26.5f, 180f,
            50f, 58.6f, 0f
        };

        // More cover to creep between: inside the crater walls, in the hangar, the trench and the wreck.
        private static readonly float[] StalkSpots =
        {
            RimX(112.5f, 10.2f), RimY(112.5f, 10.2f), 22.5f,
            RimX(157.5f, 10.2f), RimY(157.5f, 10.2f), 67.5f,
            RimX(202.5f, 10.2f), RimY(202.5f, 10.2f), 292.5f,
            RimX(247.5f, 10.2f), RimY(247.5f, 10.2f), 337.5f,
            51f, 16f, 0f,
            59f, 22.4f, 0f,
            58f, 58.5f, 10.6f,
            71f, 58.5f, -16.7f,
            84f, 67.6f, 0f
        };

        private const float LairRadius = 14f;
        private static float RimX(float angle, float r = LairRadius) => Nest.x + Mathf.Cos(angle * Mathf.Deg2Rad) * r;
        private static float RimY(float angle, float r = LairRadius) => Nest.y + Mathf.Sin(angle * Mathf.Deg2Rad) * r;

        /// <summary>Triples of x, y, heading (degrees from +x towards the sea) for both halves of the map.</summary>
        private static RaptorHide[] Mirrored(params float[][] sets)
        {
            var spots = new List<RaptorHide>();
            foreach (float[] s in sets)
                for (int i = 0; i < s.Length; i += 3)
                {
                    float a = s[i + 2] * Mathf.Deg2Rad;
                    var facing = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    spots.Add(new RaptorHide(ToWorld(s[i], s[i + 1]), facing));
                    spots.Add(new RaptorHide(ToWorld(Width - s[i], s[i + 1]), new Vector3(-facing.x, 0f, facing.z)));
                }
            return spots.ToArray();
        }

        // ---- the ground ----

        /// <summary>Ground height in world units at a world position. Sightlines and drawing use it; movement is flat.</summary>
        public static float GroundHeight(Vector3 world)
        {
            Vector2 p = ToPlan(world);
            return HeightAt(p.x, p.y) * UnitsPerMetre;
        }

        /// <summary>Ground height in metres at a spot on the plan.</summary>
        public static float HeightAt(float x, float y)
        {
            if (x > Middle) x = Width - x;
            float h = 0f;

            float r = Vector2.Distance(new Vector2(x, y), Nest);
            if (r < CraterRadius) h = -CraterDepth * (1f - Smooth(r / CraterRadius)) + 0.35f * Smooth((r - 13f) / 3.5f);
            else if (r < CraterRadius + 4f) h = 0.35f * (1f - Smooth((r - CraterRadius) / 4f));

            // The beach slopes under the water and stays wadeable up to the limit.
            if (y > 63f) h -= 1.25f * Smooth((y - 63f) / 19f);

            return Mathf.Min(h, -TrenchDepth * TrenchCut(x, y));
        }

        private static float Smooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        /// <summary>1 on the trench floor, 0 on the ground beside it, in between on the ramps at its ends.</summary>
        private static float TrenchCut(float x, float y)
        {
            float best = float.PositiveInfinity;
            for (int i = 1; i < Trench.Length; i++) best = Mathf.Min(best, DistanceToSegment(new Vector2(x, y), Trench[i - 1], Trench[i]));
            float cut = 1f - Smooth((best - TrenchWidth * 0.5f) / 0.3f);

            float dx = Mathf.Max(Dugout.xMin - x, x - Dugout.xMax), dy = Mathf.Max(Dugout.yMin - y, y - Dugout.yMax);
            if (y > 57f) cut = Mathf.Max(cut, 1f - Smooth(Mathf.Max(dx, dy) / 0.3f));

            // Ramps: walk in at either end over four metres, and step out where the parapet is broken.
            float ramp = Mathf.Min(Smooth((x - Trench[0].x) / 4f), Smooth((Trench[Trench.Length - 1].x - x) / 4f));
            foreach (Vector2 gap in ParapetGaps) ramp = Mathf.Min(ramp, 0.35f + 0.65f * Smooth((Vector2.Distance(gap, new Vector2(x, y)) - 0.6f) / 2f));
            return cut * ramp;
        }

        private static readonly Vector2[] ParapetGaps =
        {
            Vector2.Lerp(Trench[1], Trench[2], 0.5f), Vector2.Lerp(Trench[2], Trench[3], 0.5f)
        };

        private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            return Vector2.Distance(p, a + ab * Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude));
        }

        // ---- everything solid ----

        /// <summary>Every block that stops movement or sight. The view dresses them by Tag but never adds to them.</summary>
        public static List<ArenaBox> Build()
        {
            var b = new Builder();
            Edges(b);
            CampCover(b);
            Buildings(b);
            RunwayWrecks(b);
            Crater(b);
            TrenchWalls(b);
            Beach(b);
            Shipwreck(b);
            return b.Boxes;
        }

        private static void Edges(Builder b)
        {
            b.Rect("fence", 0f, FenceY - 0.4f, Middle, 0.4f, 3f, ArenaBoxKind.Barrier);
            b.Rect("fence", -0.4f, FenceY - 0.4f, 0.4f, SeaLimitY + 0.8f - FenceY, 3f, ArenaBoxKind.Barrier);
            b.Rect("sea", 0f, SeaLimitY, Middle, 0.4f, 3f, ArenaBoxKind.Barrier); // wading stops here
        }

        private static void CampCover(Builder b)
        {
            b.Rect("tent", 4f, 33.5f, 6f, 3.4f, 2.6f);
            b.Rect("tent", 4f, 53.1f, 6f, 3.4f, 2.6f);
            b.Rect("sandbags", 18.2f, 33f, 0.8f, 5f, 1.1f);
            b.Rect("sandbags", 18.2f, 42f, 0.8f, 6f, 1.1f);
            b.Rect("sandbags", 18.2f, 53f, 0.8f, 4f, 1.1f);
            b.Rect("crates", 14f, 34f, 1.6f, 1.6f, 1.6f);
        }

        private static void Buildings(Builder b)
        {
            Rect r = Barracks1;
            b.WallAlongY("barracks", r.xMin, r.yMin, r.yMax, BarracksHeight, new Vector2(13f, 15f));
            b.WallAlongY("barracks", r.xMax - WallThickness, r.yMin, r.yMax, BarracksHeight, new Vector2(13f, 15f));
            b.WallAlongX("barracks", r.yMin, r.xMin, r.xMax, BarracksHeight);
            b.WallAlongX("barracks", r.yMax - WallThickness, r.xMin, r.xMax, BarracksHeight, new Vector2(30.5f, 32.5f));
            for (int i = 0; i < 4; i++) b.Rect("bunk", 25.6f + i * 3.4f, 9.6f, 2f, 0.9f, 1.7f);

            r = Barracks2;
            b.WallAlongY("barracks", r.xMin, r.yMin, r.yMax, BarracksHeight, new Vector2(26f, 28f));
            b.WallAlongY("barracks", r.xMax - WallThickness, r.yMin, r.yMax, BarracksHeight, new Vector2(26f, 28f));
            b.WallAlongX("barracks", r.yMin, r.xMin, r.xMax, BarracksHeight, new Vector2(35f, 37f));
            b.WallAlongX("barracks", r.yMax - WallThickness, r.xMin, r.xMax, BarracksHeight, new Vector2(33f, 35f));
            for (int i = 0; i < 2; i++) b.Rect("bunk", 25.6f + i * 3.4f, 30.4f, 2f, 0.9f, 1.7f);

            // The hangar: three doors and a collapsed corner that makes a fourth way out.
            r = Hangar;
            b.WallAlongY("hangar", r.xMin, r.yMin, r.yMax, HangarHeight, new Vector2(17f, 23f));
            b.WallAlongY("hangar", r.xMax - WallThickness, r.yMin, 27f, HangarHeight, new Vector2(17f, 21f));
            b.WallAlongX("hangar", r.yMin, r.xMin, r.xMax, HangarHeight);
            b.WallAlongX("hangar", r.yMax - WallThickness, r.xMin, 62f, HangarHeight, new Vector2(47.5f, 53.5f));
            b.WallAlongX("inner wall", 14.3f, 47.2f, 55f, BarracksHeight);
            b.WallAlongY("inner wall", 57.5f, r.yMin, 13f, BarracksHeight);
            b.Rect("rubble", 58.4f, 23.9f, 6f, 1f, 2f);
            b.Rect("rubble", 58f, 28.3f, 3.6f, 1.2f, 2.2f);
            b.Rect("crates", 47f, 25.5f, 2f, 2f, 2f);
            b.Rect("crates", 42f, 24.5f, 1.6f, 1.6f, 1.6f);
            b.Rect("crates", 72.5f, 13f, 2f, 2f, 2f);
            b.Rect("crates", 76f, 24f, 1.6f, 1.6f, 1.6f);

            r = Tower;
            b.WallAlongY("tower", r.xMin, r.yMin, r.yMax, TowerHeight, new Vector2(14f, 16f));
            b.WallAlongX("tower", r.yMin, r.xMin, Middle, TowerHeight);
            b.WallAlongX("tower", r.yMax - WallThickness, r.xMin, Middle, TowerHeight, new Vector2(Middle - 1.2f, Middle));
            b.Rect("tower core", 88f, 11.5f, 2f, 3.5f, TowerHeight);
        }

        private static void RunwayWrecks(Builder b)
        {
            b.Centred("tank", 33f, 39.5f, 7f, 3.4f, 2.4f);
            b.Centred("truck", 30f, 48f, 7f, 2.5f, 2.8f);
            b.Centred("tank", 66f, 39.2f, 7f, 3.4f, 2.4f);
            b.Rect("plane nose", 47f, 44.2f, 6.5f, 3f, 3.2f);
            b.Rect("plane tail", 56.5f, 44.2f, 6.5f, 3f, 3.2f);
            b.Rect("plane wing", 54.2f, 48f, 2.6f, 4.6f, 1.2f);
        }

        /// <summary>Eight walls inside the crater, and slabs on the rim behind the six lairs.</summary>
        private static void Crater(Builder b)
        {
            foreach (float angle in new[] { 112.5f, 157.5f, 202.5f, 247.5f })
                b.Turned("crater wall", RimX(angle, 11.5f), RimY(angle, 11.5f), 4.6f, 0.8f, CraterWallHeight, angle + 90f, CraterDepth);
            foreach (float angle in new[] { 157.5f, 202.5f, 247.5f })
                b.Turned("rim slab", RimX(angle, 16.4f), RimY(angle, 16.4f), 5.4f, 0.8f, CraterWallHeight, angle + 90f, 0.5f);
        }

        /// <summary>
        /// The trench sides reach from its floor to a low parapet, so whoever is inside is hidden from
        /// anyone who is not close to the edge, while people on either side see across.
        /// </summary>
        private static void TrenchWalls(Builder b)
        {
            const float Thickness = 0.4f, Side = (TrenchWidth + Thickness) * 0.5f;
            Vector2[] inland = Offset(Trench, -Side), sea = Offset(Trench, Side);

            for (int i = 1; i < Trench.Length; i++)
                Parapet(b, inland[i - 1], inland[i], Thickness, i == 2);

            Parapet(b, sea[0], sea[1], Thickness, false);
            // Detour round the dugout instead of following the bend.
            var d = Dugout;
            float half = Thickness * 0.5f;
            var into = Vector2.Lerp(sea[1], sea[2], Mathf.InverseLerp(sea[1].x, sea[2].x, d.xMin - half));
            var outOf = Vector2.Lerp(sea[2], sea[3], Mathf.InverseLerp(sea[2].x, sea[3].x, d.xMax + half));
            var far = new Vector2(d.xMin - half, d.yMax + half);
            var near = new Vector2(d.xMax + half, d.yMax + half);
            Parapet(b, sea[1], into, Thickness, false);
            Parapet(b, into, far, Thickness, false);
            Parapet(b, far, near, Thickness, false);
            Parapet(b, near, outOf, Thickness, false);
            Parapet(b, outOf, sea[3], Thickness, true);
            Parapet(b, sea[3], sea[4], Thickness, false);
        }

        private static void Parapet(Builder b, Vector2 from, Vector2 to, float thickness, bool gap)
        {
            if (!gap)
            {
                b.Between("parapet", from, to, thickness, ParapetHeight, TrenchDepth);
                return;
            }
            float half = 1.3f / Vector2.Distance(from, to);
            b.Between("parapet", from, Vector2.Lerp(from, to, 0.5f - half), thickness, ParapetHeight, TrenchDepth);
            b.Between("parapet", Vector2.Lerp(from, to, 0.5f + half), to, thickness, ParapetHeight, TrenchDepth);
        }

        /// <summary>The line moved sideways, with its corners mitred so neighbouring walls meet.</summary>
        private static Vector2[] Offset(Vector2[] line, float distance)
        {
            var moved = new Vector2[line.Length];
            for (int i = 0; i < line.Length; i++)
            {
                Vector2 before = i > 0 ? (line[i] - line[i - 1]).normalized : (line[1] - line[0]).normalized;
                Vector2 after = i < line.Length - 1 ? (line[i + 1] - line[i]).normalized : before;
                var n1 = new Vector2(-before.y, before.x);
                var n2 = new Vector2(-after.y, after.x);
                Vector2 mid = (n1 + n2).normalized;
                moved[i] = line[i] + mid * (distance / Vector2.Dot(mid, n1));
            }
            return moved;
        }

        private static void Beach(Builder b)
        {
            foreach (var p in new[] { new Vector2(28f, 66f), new Vector2(37f, 70f), new Vector2(46f, 66.5f), new Vector2(54f, 71f), new Vector2(65f, 66.5f), new Vector2(70f, 72f) })
                b.Centred("tank trap", p.x, p.y, 1.5f, 1.5f, 1.3f);
            b.Centred("rock", 22f, 70f, 3f, 2.4f, 2.3f);
            b.Centred("rock", 42f, 73f, 4f, 2.2f, 2.4f);
            b.Centred("rock", 59.5f, 67f, 2.6f, 3f, 2.2f);
            b.Centred("landing craft", 32f, 75f, 8f, 3.4f, 2.2f);
        }

        /// <summary>Both ends of the hull are torn open, with holes in its sides, so it is a way through.</summary>
        private static void Shipwreck(Builder b)
        {
            Rect r = Ship;
            b.Hull("hull", r.xMin, r.yMin, 80.5f, r.yMin + WallThickness, HullHeight);
            b.Hull("hull", 83.5f, r.yMin, Middle, r.yMin + WallThickness, HullHeight);
            b.Hull("hull", r.xMin, r.yMax - WallThickness, 79f, r.yMax, HullHeight);
            b.Hull("hull", 81.5f, r.yMax - WallThickness, Middle, r.yMax, HullHeight);
            b.Hull("hull", r.xMin, r.yMin, r.xMin + WallThickness, 72f, HullHeight);
            b.Hull("hull", r.xMin, 76f, r.xMin + WallThickness, r.yMax, HullHeight);
            b.Hull("bulkhead", 85f, r.yMin, 85.3f, 72.6f, HullHeight);
            b.Hull("bulkhead", 85f, 75.2f, 85.3f, r.yMax, HullHeight);
            b.Rect("cargo", 88.4f, 70f, 1.6f, 2f, 2f);
        }

        /// <summary>Collects boxes in plan metres and adds the mirror image of each.</summary>
        private sealed class Builder
        {
            public readonly List<ArenaBox> Boxes = new List<ArenaBox>(256);

            /// <summary>Corner, size and height. The bottom is where the box starts, below 0 for pits.</summary>
            public void Rect(string tag, float x, float y, float w, float d, float h, ArenaBoxKind kind = ArenaBoxKind.Prop, float bottom = 0f) =>
                Add(tag, x + w * 0.5f, y + d * 0.5f, w, d, bottom, h, 0f, kind);

            public void Centred(string tag, float x, float y, float w, float d, float h) =>
                Add(tag, x, y, w, d, 0f, h, 0f, ArenaBoxKind.Prop);

            /// <summary>Ship walls reach down into the sand, which dips below 0 there.</summary>
            public void Hull(string tag, float x0, float y0, float x1, float y1, float h) =>
                Rect(tag, x0, y0, x1 - x0, y1 - y0, h, ArenaBoxKind.Wall, -1.2f);

            /// <summary>A box whose length points at an angle measured from +x towards the sea.</summary>
            public void Turned(string tag, float x, float y, float length, float thickness, float h, float angle, float depth) =>
                Add(tag, x, y, length, thickness, -depth, h, -angle, ArenaBoxKind.NestCover);

            public void Between(string tag, Vector2 from, Vector2 to, float thickness, float h, float depth)
            {
                Vector2 d = to - from, mid = (from + to) * 0.5f;
                Add(tag, mid.x, mid.y, d.magnitude + thickness * 0.5f, thickness, -depth, h, -Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, ArenaBoxKind.Wall);
            }

            public void WallAlongX(string tag, float y, float x0, float x1, float h, params Vector2[] doors)
            {
                float at = x0;
                foreach (Vector2 door in doors)
                {
                    Rect(tag, at, y, door.x - at, WallThickness, h, ArenaBoxKind.Wall);
                    Rect(tag + " lintel", door.x, y, door.y - door.x, WallThickness, h, ArenaBoxKind.Wall, DoorHeight);
                    at = door.y;
                }
                if (x1 - at > 0.01f) Rect(tag, at, y, x1 - at, WallThickness, h, ArenaBoxKind.Wall);
            }

            public void WallAlongY(string tag, float x, float y0, float y1, float h, params Vector2[] doors)
            {
                float at = y0;
                foreach (Vector2 door in doors)
                {
                    Rect(tag, x, at, WallThickness, door.x - at, h, ArenaBoxKind.Wall);
                    Rect(tag + " lintel", x, door.x, WallThickness, door.y - door.x, h, ArenaBoxKind.Wall, DoorHeight);
                    at = door.y;
                }
                if (y1 - at > 0.01f) Rect(tag, x, at, WallThickness, y1 - at, h, ArenaBoxKind.Wall);
            }

            private void Add(string tag, float x, float y, float w, float d, float bottom, float top, float yaw, ArenaBoxKind kind)
            {
                var box = new ArenaBox
                {
                    Center = ToWorld(x, y, (bottom + top) * 0.5f),
                    Size = new Vector3(w, top - bottom, d) * UnitsPerMetre,
                    Yaw = yaw, Kind = kind, ColorIndex = -1, Tag = tag
                };
                Boxes.Add(box);
                box.Center.x = -box.Center.x;
                box.Yaw = -yaw;
                Boxes.Add(box);
            }
        }
    }
}
