using DinoHunt.Arena;
using UnityEngine;

namespace DinoHunt.View
{
    /// <summary>The hangar, barracks, control tower and fence: everything above and around their walls.</summary>
    public static partial class BaseScenery
    {
        // ---- hangar ----

        private static Vector3 Arch(float t, float y, float inset = 0f)
        {
            Rect r = FallenBaseMap.Hangar;
            float a = Mathf.PI * (1f - t);
            return V(r.center.x + Mathf.Cos(a) * (r.width * 0.5f + 0.1f - inset), BaseDaylight.HangarWall + Mathf.Sin(a) * (BaseDaylight.HangarRise - inset), y);
        }

        private static void HangarShell()
        {
            Rect r = FallenBaseMap.Hangar;
            const int Across = 14, Along = 12;
            float bay = r.height / Along;

            for (int j = 0; j < Along; j++)
                for (int i = 0; i < Across; i++)
                {
                    float t0 = i / (float)Across, t1 = (i + 1f) / Across, y0 = r.yMin + j * bay, y1 = y0 + bay;
                    Vector3 mid = Arch((t0 + t1) * 0.5f, (y0 + y1) * 0.5f);
                    bool collapsed = mid.x > 61.5f && mid.z > 26f;
                    bool hole = Vector2.Distance(new Vector2(mid.x, mid.z), BaseDaylight.HangarHole) < 3.1f;
                    if (hole || collapsed || Chance(0.07f))
                    {
                        if (collapsed || !Chance(0.4f)) continue;
                        // A torn sheet hangs by its upper edge.
                        bool right = t0 >= 0.5f;
                        Vector3 h0 = Arch(right ? t0 : t1, y0), h1 = Arch(right ? t0 : t1, y1), drop = V((right ? 1f : -1f) * R(0.3f, 0.9f), -R(0.9f, 1.8f), 0f);
                        _kit.Sheet(h0, h1, h1 + drop * R(0.7f, 1f), h0 + drop, RoofTin.Shade(0.8f));
                        continue;
                    }
                    Vector3 a = Arch(t0, y0), b = Arch(t0, y1), c = Arch(t1, y1), d = Arch(t1, y0);
                    Vector3 n0 = (a - V(r.center.x, BaseDaylight.HangarWall - 6f, y0)).normalized, n1 = (d - V(r.center.x, BaseDaylight.HangarWall - 6f, y0)).normalized;
                    Skin tin = RoofTin.Shade(R(0.8f, 1.15f));
                    _kit.Curved(a, b, c, d, n0, n0, n1, n1, tin);
                    _kit.Curved(a - n0 * 0.05f, b - n0 * 0.05f, c - n1 * 0.05f, d - n1 * 0.05f, -n0, -n0, -n1, -n1, tin.Shade(0.8f));
                }

            // The gable ends above the walls.
            foreach (float y in new[] { r.yMin + 0.2f, r.yMax - 0.2f })
                for (int i = 0; i < Across; i++)
                {
                    Vector3 a = Arch(i / (float)Across, y), b = Arch((i + 1f) / Across, y);
                    if (y > r.center.y && a.x > 61f) continue; // fell down with the corner
                    _kit.Sheet(V(a.x, BaseDaylight.HangarWall, y), V(b.x, BaseDaylight.HangarWall, y), b, a, Tin.Shade(0.92f));
                }

            // Steel arches with a bottom chord and web, one every other bay.
            for (int j = 0; j <= Along; j += 2)
            {
                float y = r.yMin + j * bay + (j == 0 ? 0.35f : j == Along ? -0.35f : 0f);
                bool broken = y > 27f;
                int last = broken ? 9 : Across;
                for (int i = 0; i < last; i++)
                {
                    Vector3 a = Arch(i / (float)Across, y, 0.15f), b = Arch((i + 1f) / Across, y, 0.15f);
                    Vector3 c = Arch(i / (float)Across, y, 0.85f), d = Arch((i + 1f) / Across, y, 0.85f);
                    _kit.Beam(a, b, 0.11f, Iron);
                    _kit.Beam(c, d, 0.09f, Iron);
                    _kit.Beam(i % 2 == 0 ? a : c, i % 2 == 0 ? d : b, 0.05f, Iron);
                }
                foreach (float x in new[] { r.xMin + 0.55f, r.xMax - 0.55f })
                    if (!(x > r.center.x && (broken || y > 16.8f && y < 21.2f)) && !(x < r.center.x && y > 16.8f && y < 23.2f)) _kit.Block(x - 0.1f, 0f, y - 0.1f, 0.2f, BaseDaylight.HangarWall + 0.4f, 0.2f, Iron);
                if (broken) _kit.Beam(Arch(9f / Across, y, 0.4f), Arch(9f / Across, y, 0.4f) + V(2.6f, -3.2f, 0.4f), 0.11f, Iron); // snapped off
            }
            for (int k = 1; k < 7; k++) // purlins
                if (k != 5) _kit.Beam(Arch(k / 7f, r.yMin, 0.1f), Arch(k / 7f, r.yMax - (k > 4 ? 6f : 0f), 0.1f), 0.07f, Iron);

            // Sliding doors, pushed open flat against the outside walls, and their rails.
            Leaf(V(r.xMin - 0.12f, 0f, 13.6f), true, 3.3f);
            Leaf(V(r.xMin - 0.12f, 0f, 23.1f), true, 3.3f);
            Leaf(V(r.xMax + 0.06f, 0f, 12.5f), true, 4.3f);
            Leaf(V(54f, 0f, r.yMax + 0.06f), false, 4f);
            _kit.Block(r.xMin - 0.16f, 5.2f, 13.4f, 0.14f, 0.14f, 13.2f, Iron);
            _kit.Block(r.xMax + 0.02f, 5.2f, 12.3f, 0.14f, 0.14f, 9f, Iron);
            _kit.Block(47.3f, 5.2f, r.yMax + 0.02f, 11f, 0.14f, 0.14f, Iron);

            // Cables hang from the roof, out of reach.
            for (int i = 0; i < 9; i++)
            {
                Vector3 a = Arch(R(0.15f, 0.85f), R(10f, 25f), 0.9f);
                float end = R(3.2f, a.y - 1f);
                _kit.Tube(a, V(a.x + R(-0.3f, 0.3f), end, a.z + R(-0.3f, 0.3f)), 0.015f, 0.015f, 4, Rubber, false);
            }
            Vents(r.xMin - 0.03f, 9.5f, 12.5f, 5.8f);
        }

        private static void Leaf(Vector3 foot, bool alongY, float width)
        {
            Vector3 size = alongY ? V(0.07f, 5.1f, width) : V(width, 5.1f, 0.07f);
            _kit.Box(foot + V(size.x * 0.5f, size.y * 0.5f + 0.05f, size.z * 0.5f), size, Tin.Shade(0.75f));
            for (int i = 0; i < 3; i++)
            {
                Vector3 rail = foot + V(0f, 0.3f + i * 2.2f, 0f);
                _kit.Box(rail + V(size.x * 0.5f, 0f, size.z * 0.5f), alongY ? V(0.12f, 0.1f, width) : V(width, 0.1f, 0.12f), Iron);
            }
        }

        private static void Vents(float x, float from, float to, float height)
        {
            for (float y = from; y < to; y += 1.4f) _kit.Block(x - 0.04f, height, y, 0.06f, 0.6f, 0.9f, Iron);
        }

        // ---- barracks ----

        private static void BarracksRoof(Rect r, float[] southWindows, float[] northWindows)
        {
            const float Wall = BaseDaylight.BarracksWall, Rise = BaseDaylight.BarracksRise, Over = 0.45f;
            int panels = Mathf.RoundToInt(r.width / 1.5f);
            float w = (r.width + Over * 2f) / panels, half = r.height * 0.5f + Over, ridge = Wall + Rise;
            float eave = Wall - Rise * Over / (r.height * 0.5f) + 0.06f;

            foreach (float side in new[] { -1f, 1f })
                for (int i = 0; i < panels; i++)
                    for (int j = 0; j < 3; j++)
                    {
                        bool hole = r.yMin < 20f ? side < 0f && i >= 7 && i <= 8 && j < 2 : side < 0f && i >= 2 && i <= 3 && j > 0;
                        if (hole || Chance(0.06f)) continue;
                        float x0 = r.xMin - Over + i * w, x1 = x0 + w, t0 = j / 3f, t1 = (j + 1f) / 3f + 0.02f;
                        Vector3 P(float x, float t) => V(x, Mathf.Lerp(eave, ridge, t) + R(0f, 0.03f), r.center.y + side * half * (1f - t));
                        _kit.Sheet(P(x0, t0), P(x1, t0), P(x1, t1), P(x0, t1), RoofTin.Shade(R(0.8f, 1.2f)));
                    }
            _kit.Block(r.xMin - Over, ridge - 0.03f, r.center.y - 0.15f, r.width + Over * 2f, 0.08f, 0.3f, RoofTin.Shade(0.8f));

            for (float x = r.xMin + 0.2f; x < r.xMax; x += 2.43f) // rafters and ties
            {
                foreach (float side in new[] { -1f, 1f })
                    _kit.Beam(V(x, eave - 0.1f, r.center.y + side * half), V(x, ridge - 0.1f, r.center.y), 0.12f, OldWood);
                _kit.Block(x - 0.06f, Wall - 0.05f, r.yMin + 0.3f, 0.12f, 0.16f, r.height - 0.6f, OldWood);
                _kit.Beam(V(x, Wall, r.center.y), V(x, ridge - 0.1f, r.center.y), 0.1f, OldWood);
            }
            foreach (float x in new[] { r.xMin + 0.2f, r.xMax - 0.2f }) // gables
                _kit.Sheet(V(x, Wall, r.yMin), V(x, Wall, r.yMax), V(x, ridge - 0.08f, r.center.y), V(x, ridge - 0.08f, r.center.y), OldWood.Shade(1.2f));

            foreach (float x in southWindows) Window(x, r.yMin - 0.03f, -1f);
            foreach (float x in northWindows) Window(x, r.yMax + 0.03f, 1f);
            foreach (float y in new[] { r.yMin, r.yMax }) // footing
                _kit.Block(r.xMin - 0.05f, 0f, y - 0.05f, y > r.center.y ? 6.4f : r.width + 0.1f, 0.25f, 0.1f, Concrete.Shade(0.6f));
        }

        private static void Window(float x, float y, float outwards)
        {
            _kit.Box(V(x, 1.65f, y), V(1.15f, 0.95f, 0.05f), Glass);
            foreach (float s in new[] { -1f, 1f })
            {
                _kit.Box(V(x + s * 0.6f, 1.65f, y + outwards * 0.03f), V(0.09f, 1.1f, 0.1f), OldWood);
                _kit.Box(V(x, 1.65f + s * 0.52f, y + outwards * 0.03f), V(1.3f, 0.09f, 0.12f), OldWood);
            }
            _kit.Box(V(x, 1.65f, y + outwards * 0.03f), V(0.05f, 0.95f, 0.08f), OldWood);
            if (Chance(0.6f)) _kit.Beam(V(x - 0.62f, 1.35f + R(0f, 0.2f), y + outwards * 0.09f), V(x + 0.62f, 1.75f + R(0f, 0.25f), y + outwards * 0.09f), 0.12f, Wood);
        }

        // ---- control tower ----

        private static void TowerTop()
        {
            Rect r = FallenBaseMap.Tower;
            const float Wall = BaseDaylight.TowerWall, Cab = 11.2f, CabTop = 14.2f;
            float mid = FallenBaseMap.Middle;

            // Ground floor roof with a low wall round it. Only the left half is built, up to the middle.
            _kit.Block(r.xMin - 0.3f, Wall, r.yMin - 0.3f, r.width * 0.5f + 0.3f, 0.3f, r.height + 0.6f, Concrete);
            _kit.Block(r.xMin - 0.3f, Wall + 0.3f, r.yMin - 0.3f, 0.25f, 0.7f, r.height + 0.6f, Concrete.Shade(0.9f));
            _kit.Block(r.xMin - 0.3f, Wall + 0.3f, r.yMin - 0.3f, r.width * 0.5f + 0.3f, 0.7f, 0.25f, Concrete.Shade(0.9f));
            _kit.Block(r.xMin - 0.3f, Wall + 0.3f, r.yMax + 0.05f, 4.6f, 0.7f, 0.25f, Concrete.Shade(0.9f)); // broken off towards the middle
            foreach (float y in new[] { r.yMin - 0.04f, r.yMax + 0.04f })
                foreach (float x in new[] { 84.6f, 86.6f }) _kit.Box(V(x, 2f, y), V(1.3f, 0.9f, 0.06f), Glass);

            // The shaft, with slit windows up its seaward face.
            _kit.Block(88f, Wall, 11.5f, mid - 88f, Cab - Wall, 3.5f, Concrete);
            for (int i = 0; i < 3; i++) _kit.Box(V(mid - 0.35f, 5.8f + i * 1.9f, 15.02f), V(0.7f, 1.1f, 0.05f), Glass);

            // The cab: a floor that overhangs, walls to the hip, slanted glass, a flat roof.
            float cy = 13.25f;
            _kit.Block(mid - 4.1f, Cab - 0.3f, cy - 4.1f, 4.1f, 0.3f, 8.2f, Concrete.Shade(0.9f));
            Vector2[] ring = Octagon(3.3f), top = Octagon(3.75f), rail = Octagon(4f);
            for (int i = 0; i < 8; i++)
            {
                Vector2 a = ring[i], b = ring[(i + 1) % 8], c = top[(i + 1) % 8], d = top[i];
                if ((a.x + b.x) * 0.5f > 0.01f) continue; // the mirror adds the other side
                Vector3 At(Vector2 p, float h) => V(mid + p.x, h, cy + p.y);
                bool middle = Mathf.Abs(a.x + b.x) < 0.01f; // this pane straddles the middle and would be doubled
                if (middle) { if (a.x > b.x) { b.x = 0f; c.x = 0f; } else { a.x = 0f; d.x = 0f; } if (a.x > 0f) a.x = 0f; if (b.x > 0f) b.x = 0f; if (c.x > 0f) c.x = 0f; if (d.x > 0f) d.x = 0f; }

                _kit.Sheet(At(a, Cab), At(b, Cab), At(b, Cab + 1f), At(a, Cab + 1f), Plaster.Shade(0.8f));
                _kit.Beam(At(a, Cab + 1f), At(d, CabTop), 0.1f, Iron);
                _kit.Beam(At(a, Cab + 1f), At(b, Cab + 1f), 0.09f, Iron);
                _kit.Beam(At(d, CabTop), At(c, CabTop), 0.12f, Iron);
                for (int k = 0; k < 2; k++) // two panes, each whole, broken or gone
                {
                    float s0 = k * 0.5f, s1 = s0 + 0.5f;
                    Vector3 p0 = Vector3.Lerp(At(a, Cab + 1f), At(b, Cab + 1f), s0), p1 = Vector3.Lerp(At(a, Cab + 1f), At(b, Cab + 1f), s1);
                    Vector3 q0 = Vector3.Lerp(At(d, CabTop), At(c, CabTop), s0), q1 = Vector3.Lerp(At(d, CabTop), At(c, CabTop), s1);
                    if (k == 1) _kit.Beam(p0, q0, 0.06f, Iron);
                    float state = R(0f, 1f);
                    if (state < 0.3f) _kit.Sheet(p0, p1, q1, q0, Glass);
                    else if (state < 0.8f) // jagged pieces left in the frame
                    {
                        _kit.Sheet(p0, p1, Vector3.Lerp(p1, q1, R(0.2f, 0.5f)), Vector3.Lerp(p0, q0, R(0.05f, 0.3f)), Glass);
                        _kit.Sheet(q0, q1, Vector3.Lerp(q1, p1, R(0.05f, 0.3f)), Vector3.Lerp(q0, p0, R(0.1f, 0.6f)), Glass);
                    }
                }
                Vector2 ra = rail[i], rb = rail[(i + 1) % 8];
                if (middle) { if (ra.x > 0f) ra.x = 0f; if (rb.x > 0f) rb.x = 0f; }
                foreach (float h in new[] { 0.5f, 1f }) _kit.Tube(At(ra, Cab + h), At(rb, Cab + h), 0.025f, 0.025f, 5, Iron, false);
                _kit.Tube(At(ra, Cab), At(ra, Cab + 1f), 0.025f, 0.025f, 5, Iron, false);
            }
            _kit.Block(mid - 4f, CabTop, cy - 4f, 4f, 0.35f, 8f, Concrete.Shade(0.8f));

            _kit.Mirror = false; // aerials need no twin
            _kit.Tube(V(mid + 1.4f, CabTop, cy), V(mid + 1.4f, CabTop + 5.5f, cy), 0.06f, 0.02f, 6, Iron);
            _kit.Tube(V(mid + 0.6f, CabTop + 3.6f, cy), V(mid + 2.2f, CabTop + 3.8f, cy), 0.02f, 0.02f, 4, Iron);
            _kit.Tube(V(mid - 1.8f, CabTop, cy + 1f), V(mid - 2.9f, CabTop + 2.6f, cy + 1.4f), 0.05f, 0.02f, 6, Iron);
            _kit.Mirror = true;
        }

        private static Vector2[] Octagon(float reach)
        {
            float c = reach * 0.4142f;
            return new[]
            {
                new Vector2(-c, -reach), new Vector2(-reach, -c), new Vector2(-reach, c), new Vector2(-c, reach),
                new Vector2(c, reach), new Vector2(reach, c), new Vector2(reach, -c), new Vector2(c, -reach)
            };
        }

        // ---- the fence ----

        private static void FencePosts()
        {
            const float Y = FallenBaseMap.FenceY - 0.2f, X = -0.2f;
            for (float x = 0f; x <= FallenBaseMap.Middle; x += 3f) Post(V(x, 0f, Y), V(0f, 0f, -1f));
            for (float y = FallenBaseMap.FenceY + 3f; y <= FallenBaseMap.SeaLimitY; y += 3f) Post(V(X, BaseTerrain.Height(X, y), y), V(-1f, 0f, 0f));
            foreach (float h in new[] { 0.05f, 2.45f }) _kit.Tube(V(0f, h, Y), V(FallenBaseMap.Middle, h, Y), 0.025f, 0.025f, 5, Iron, false);
            for (int i = 0; i < 3; i++) // barbed wire on the slanted arms
            {
                float h = 2.6f + i * 0.13f, o = 0.1f + i * 0.13f;
                _kit.Tube(V(0f, h, Y - o), V(FallenBaseMap.Middle, h, Y - o), 0.008f, 0.008f, 3, Iron, false);
                _kit.Tube(V(X - o, h, Y), V(X - o, h, 64f), 0.008f, 0.008f, 3, Iron, false);
            }
        }

        private static void Post(Vector3 foot, Vector3 outwards)
        {
            _kit.Tube(foot, foot + V(0f, 2.5f, 0f), 0.05f, 0.05f, 7, Concrete.Shade(0.7f), false);
            _kit.Tube(foot + V(0f, 2.5f, 0f), foot + V(0f, 2.95f, 0f) + outwards * 0.42f, 0.03f, 0.025f, 5, Iron);
        }

        /// <summary>The chain-link itself. A separate mesh, because its shader is see-through.</summary>
        public static void FenceWire(Transform parent, Material wire)
        {
            var kit = new MeshKit(60f);
            const float Y = FallenBaseMap.FenceY - 0.2f, X = -0.2f;
            for (float x = 0f; x < FallenBaseMap.Middle; x += 6f)
                kit.Quad(V(x, 0.03f, Y), V(x + 6f, 0.03f, Y), V(x + 6f, 2.45f, Y), V(x, 2.45f, Y), Iron);
            for (float y = FallenBaseMap.FenceY; y < FallenBaseMap.SeaLimitY; y += 3f)
            {
                float a = BaseTerrain.Height(X, y), b = BaseTerrain.Height(X, y + 3f);
                kit.Quad(V(X, a, y), V(X, b, y + 3f), V(X, b + 2.45f, y + 3f), V(X, a + 2.45f, y), Iron);
            }
            kit.Finish("Fence wire", parent, wire, UnityEngine.Rendering.ShadowCastingMode.Off);
        }
    }
}
