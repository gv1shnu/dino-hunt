using System.Collections.Generic;
using DinoHunt.Arena;
using UnityEngine;

namespace DinoHunt.View
{
    /// <summary>
    /// Dresses the fallen base. Every block of the map data gets a model that fills the same space, so
    /// what looks solid is solid and what looks open is open; roofs, wires and wreckage above head height
    /// are added on top. Only the blue half is modelled and the kit mirrors it.
    /// </summary>
    public static partial class BaseScenery
    {
        private static readonly Skin Concrete = new Skin(SurfaceKind.Concrete, 0.27f, 0.265f, 0.25f);
        private static readonly Skin Plaster = new Skin(SurfaceKind.Concrete, 0.33f, 0.33f, 0.27f);
        private static readonly Skin Tin = new Skin(SurfaceKind.Corrugated, 0.20f, 0.23f, 0.22f, 0.4f);
        private static readonly Skin RoofTin = new Skin(SurfaceKind.Corrugated, 0.16f, 0.175f, 0.17f, 0.4f);
        private static readonly Skin Iron = new Skin(SurfaceKind.Steel, 0.09f, 0.085f, 0.08f, 0.35f);
        private static readonly Skin HullPlate = new Skin(SurfaceKind.Steel, 0.12f, 0.085f, 0.07f, 0.3f);
        private static readonly Skin HullInside = new Skin(SurfaceKind.Steel, 0.10f, 0.06f, 0.045f, 0.25f);
        private static readonly Skin Olive = new Skin(SurfaceKind.Steel, 0.085f, 0.10f, 0.05f, 0.3f);
        private static readonly Skin Burnt = new Skin(SurfaceKind.Steel, 0.045f, 0.04f, 0.037f, 0.2f);
        private static readonly Skin Rubber = new Skin(SurfaceKind.Plain, 0.018f, 0.018f, 0.018f, 0.2f);
        private static readonly Skin Aluminium = new Skin(SurfaceKind.Steel, 0.30f, 0.32f, 0.33f, 0.5f);
        private static readonly Skin Glass = new Skin(SurfaceKind.Plain, 0.02f, 0.03f, 0.032f, 0.93f);
        private static readonly Skin Wood = new Skin(SurfaceKind.Planks, 0.17f, 0.12f, 0.07f);
        private static readonly Skin OldWood = new Skin(SurfaceKind.Planks, 0.115f, 0.09f, 0.065f);
        private static readonly Skin Sack = new Skin(SurfaceKind.Cloth, 0.21f, 0.175f, 0.105f, 0.08f);
        private static readonly Skin Canvas = new Skin(SurfaceKind.Cloth, 0.12f, 0.135f, 0.075f, 0.1f);
        private static readonly Skin Stone = new Skin(SurfaceKind.Concrete, 0.13f, 0.125f, 0.115f, 0.2f);
        private static readonly Skin Bone = new Skin(SurfaceKind.Plain, 0.45f, 0.40f, 0.30f, 0.3f);
        private static readonly Skin Straw = new Skin(SurfaceKind.Plain, 0.17f, 0.12f, 0.055f, 0.1f);

        /// <summary>Where a flickering lamp hangs, plan metres.</summary>
        public static readonly Vector3[] Lamps =
        {
            new Vector3(52f, 5.6f, 21f), new Vector3(63f, 5.6f, 12.5f), new Vector3(31.5f, 2.7f, 14f), new Vector3(31.5f, 2.7f, 27f),
            new Vector3(50f, 0.35f, 59.7f), new Vector3(86.6f, 3.5f, 18.6f)
        };

        private static MeshKit _kit;
        private static System.Random _random;

        private static float R(float from, float to) => from + (float)_random.NextDouble() * (to - from);
        private static bool Chance(float p) => _random.NextDouble() < p;
        private static Vector3 V(float x, float height, float y) => new Vector3(x, height, y);

        public static void Build(Transform parent, List<ArenaBox> boxes, Material surface)
        {
            _kit = new MeshKit { SkyAt = BaseDaylight.At, Detail = 2.2f };
            _random = new System.Random(4711);

            foreach (ArenaBox b in boxes)
            {
                Vector2 p = FallenBaseMap.ToPlan(b.Center);
                if (p.x > FallenBaseMap.Middle) continue; // the mirror adds it
                Vector3 size = b.Size / FallenBaseMap.UnitsPerMetre;
                _kit.At = MeshKit.Place(p.x, p.y, b.Center.y / FallenBaseMap.UnitsPerMetre - size.y * 0.5f, b.Yaw);
                Dress(b.Tag, size, p);
            }

            _kit.At = Matrix4x4.identity;
            HangarShell();
            HangarStores();
            BarracksRoof(FallenBaseMap.Barracks1, new[] { 26.5f, 29f, 34.5f, 37f }, new[] { 27f, 30f, 33f, 36f });
            BarracksRoof(FallenBaseMap.Barracks2, new[] { 27f, 30f, 37.2f }, new[] { 27f, 30f });
            TowerTop();
            FencePosts();
            Shipwreck();
            LostBow();
            Plane();
            TrenchFloor();
            NestDebris();
            foreach (Vector3 lamp in Lamps) LampShade(lamp);
            _kit.At = Matrix4x4.identity;
            _kit.Finish("Structures", parent, surface);

            TeamColours(parent, surface, "Team colours", false);
            TeamColours(parent, surface, "Team colours swapped", true).gameObject.SetActive(false);
            _kit = null;
        }

        /// <summary>One block of the map. The kit stands at the middle of its foot; size is what to fill.</summary>
        private static void Dress(string tag, Vector3 size, Vector2 at)
        {
            switch (tag)
            {
                case "sea": case "fence": case "plane nose": case "plane tail": case "plane wing": break;
                case "tent": Tent(size); break;
                case "sandbags": Sandbags(size); break;
                case "crates": if (at.x > 41f && at.x < 44f || at.x > 75f) Barrels(size); else Crate(size); break;
                case "cargo": Crate(new Vector3(size.x, 1f, size.z)); break;
                case "bunk": Bunk(size); break;
                case "rubble": Rubble(size); if (size.x > 5f) DeadEngine(size); break;
                case "tank": Tank(at.x > 50f); break;
                case "truck": Truck(); break;
                case "crater wall": case "rim slab": BrokenSlab(size, tag == "rim slab"); break;
                case "parapet": Parapet(size); break;
                case "tank trap": TankTrap(); break;
                case "rock": Rock(size); break;
                case "landing craft": LandingCraft(size); break;
                case "hull": if (size.x < 1f && at.x < 76f) TornPlate(size); else Whole(size, HullInside); break;
                case "bulkhead": Whole(size, HullInside); break;
                case "hangar": case "hangar lintel": Whole(size, Tin); break;
                case "barracks": case "barracks lintel": Whole(size, Plaster); break;
                default: Whole(size, Concrete); break; // inner walls, tower
            }
        }

        private static void Whole(Vector3 size, Skin skin) => _kit.Box(V(0f, size.y * 0.5f, 0f), size, skin);

        // ---- camp and small things ----

        private static void Tent(Vector3 s)
        {
            float x = s.x * 0.5f, z = s.z * 0.5f;
            const float Eave = 1.15f;
            const int Bays = 4;
            for (int i = 0; i < Bays; i++)
            {
                // The canvas sags between its poles.
                float x0 = -x + s.x * i / Bays, x1 = x0 + s.x / Bays, mid = (x0 + x1) * 0.5f;
                foreach (float side in new[] { -1f, 1f })
                {
                    Vector3 r0 = V(x0, s.y, 0f), r1 = V(x1, s.y, 0f), rm = V(mid, s.y - 0.1f, 0f);
                    Vector3 e0 = V(x0, Eave, side * z), e1 = V(x1, Eave, side * z), em = V(mid, Eave - 0.07f, side * z * 0.97f);
                    _kit.Sheet(r0, rm, em, e0, Canvas);
                    _kit.Sheet(rm, r1, e1, em, Canvas);
                    _kit.Sheet(e0, em, V(mid, 0f, side * z), V(x0, 0f, side * z), Canvas.Shade(0.85f));
                    _kit.Sheet(em, e1, V(x1, 0f, side * z), V(mid, 0f, side * z), Canvas.Shade(0.85f));
                    _kit.Tube(V(x0, Eave, side * z), V(x0 - 0.1f, 0f, side * (z + 0.55f)), 0.012f, 0.012f, 3, OldWood, false);
                }
            }
            foreach (float end in new[] { -x, x })
            {
                foreach (float side in new[] { -1f, 1f })
                {
                    _kit.Sheet(V(end, s.y, 0f), V(end, Eave, side * z), V(end, 0f, side * z), V(end, 0f, side * 0.08f), Canvas.Shade(0.75f));
                }
                _kit.Tube(V(end, 0f, 0f), V(end, s.y + 0.12f, 0f), 0.05f, 0.05f, 6, OldWood);
            }
        }

        private static void Sandbags(Vector3 s)
        {
            bool alongX = s.x > s.z;
            float length = alongX ? s.x : s.z, depth = alongX ? s.z : s.x;
            const float BagLength = 0.62f, BagHeight = 0.2f;
            int rows = Mathf.RoundToInt(s.y / BagHeight), deep = Mathf.Max(1, Mathf.RoundToInt(depth / 0.38f));
            for (int row = 0; row < rows; row++)
                for (int k = 0; k < deep; k++)
                    for (float t = row % 2 == 0 ? 0f : BagLength * 0.5f; t < length - 0.1f; t += BagLength)
                    {
                        float w = Mathf.Min(BagLength, length - t), across = (k + 0.5f) / deep * depth - depth * 0.5f;
                        if (row == rows - 1 && Chance(0.12f)) continue;
                        Vector3 centre = alongX ? V(t + w * 0.5f - length * 0.5f, (row + 0.5f) * BagHeight, across) : V(across, (row + 0.5f) * BagHeight, t + w * 0.5f - length * 0.5f);
                        Vector3 radii = alongX ? V(w * 0.56f, BagHeight * 0.68f, depth / deep * 0.6f) : V(depth / deep * 0.6f, BagHeight * 0.68f, w * 0.56f);
                        _kit.Lump(centre, radii, 0.18f, _random.Next(100), Sack.Shade(R(0.75f, 1.1f)), 8, 4, false);
                    }
        }

        private static void Crate(Vector3 s)
        {
            Vector3 inner = s - Vector3.one * 0.08f;
            Skin wood = Wood.Shade(R(0.75f, 1.15f)), frame = OldWood.Shade(R(0.9f, 1.2f));
            _kit.Box(V(0f, s.y * 0.5f, 0f), inner, wood);
            const float T = 0.11f;
            float x = s.x * 0.5f - T * 0.5f, z = s.z * 0.5f - T * 0.5f, y = s.y - T * 0.5f;
            foreach (float a in new[] { -1f, 1f })
            {
                foreach (float b in new[] { -1f, 1f })
                {
                    _kit.Box(V(a * x, s.y * 0.5f, b * z), V(T, s.y, T), frame);
                    _kit.Box(V(0f, b < 0f ? T * 0.5f : y, a * z), V(s.x, T, T), frame);
                    _kit.Box(V(a * x, b < 0f ? T * 0.5f : y, 0f), V(T, T, s.z), frame);
                }
                _kit.Beam(V(-x, 0.1f, a * (z + 0.02f)), V(x, y, a * (z + 0.02f)), 0.09f, frame);
            }
        }

        private static void Barrels(Vector3 s)
        {
            _kit.Box(V(0f, 0.07f, 0f), V(s.x, 0.12f, s.z), OldWood);
            const float Radius = 0.36f, Height = 0.92f;
            for (int i = 0; i < 4; i++)
                Barrel(V((i % 2 - 0.5f) * 0.78f, 0.13f, (i / 2 - 0.5f) * 0.78f), Radius, Height, i == 2 ? new Skin(SurfaceKind.Steel, 0.22f, 0.07f, 0.03f, 0.35f) : Olive);
            // One lies on top, so the stack reaches as high as its block.
            Vector3 a = V(-0.45f, 0.13f + Height + 0.33f, 0.05f);
            _kit.Tube(a, a + V(Height, 0f, 0.08f), 0.33f, 0.33f, 20, Olive.Shade(0.8f));
        }

        private static void Barrel(Vector3 foot, float r, float h, Skin skin)
        {
            _kit.Tube(foot, foot + V(0f, h, 0f), r, r, 20, skin);
            foreach (float ring in new[] { 0.02f, 0.33f, 0.66f, 0.96f })
                _kit.Tube(foot + V(0f, h * ring, 0f), foot + V(0f, h * ring + 0.03f, 0f), r + 0.018f, r + 0.018f, 14, skin, false);
        }

        private static void Bunk(Vector3 s)
        {
            float x = s.x * 0.5f - 0.04f, z = s.z * 0.5f - 0.04f;
            foreach (float a in new[] { -x, x })
                foreach (float b in new[] { -z, z }) _kit.Tube(V(a, 0f, b), V(a, s.y, b), 0.03f, 0.03f, 6, Iron);
            foreach (float h in new[] { 0.45f, 1.35f })
            {
                _kit.Box(V(0f, h, 0f), V(s.x, 0.05f, s.z), Iron);
                Skin blanket = h < 1f || Chance(0.5f) ? new Skin(SurfaceKind.Cloth, 0.15f, 0.15f, 0.13f) : new Skin(SurfaceKind.Cloth, 0.10f, 0.12f, 0.07f);
                _kit.Lump(V(R(-0.03f, 0.03f), h + 0.1f, 0f), V(s.x * 0.52f, 0.13f, s.z * 0.52f), 0.25f, _random.Next(100), blanket, 12, 4, false);
            }
            _kit.Box(V(0f, 0.22f, 0f), V(s.x * 0.45f, 0.34f, s.z * 0.8f), Olive); // a locker underneath
        }

        private static void Rubble(Vector3 s)
        {
            for (int i = 0; i < 26; i++)
            {
                float h = Mathf.Pow((float)_random.NextDouble(), 0.7f);
                var size = V(R(0.5f, 1.5f), R(0.18f, 0.45f), R(0.4f, 0.9f));
                Matrix4x4 keep = _kit.At;
                _kit.At = keep * Matrix4x4.TRS(V(R(-0.5f, 0.5f) * (s.x - 1f), h * (s.y - 0.4f) + 0.1f, R(-0.5f, 0.5f) * (s.z - 0.4f)), Quaternion.Euler(R(-24f, 24f), R(0f, 180f), R(-24f, 24f)), Vector3.one);
                _kit.Box(Vector3.zero, size, Chance(0.7f) ? Concrete.Shade(R(0.7f, 1f)) : Tin.Shade(0.8f));
                _kit.At = keep;
            }
            _kit.Lump(Vector3.zero, V(s.x * 0.56f, s.y * 0.85f, s.z * 0.62f), 0.3f, 3, Stone, 12, 8);
            for (int i = 0; i < 5; i++)
            {
                Vector3 a = V(R(-0.4f, 0.4f) * s.x, s.y * 0.6f, 0f);
                _kit.Tube(a, a + V(R(-0.6f, 0.6f), R(0.4f, 1f), R(-0.3f, 0.3f)), 0.015f, 0.015f, 4, Iron, false);
            }
        }

        /// <summary>
        /// A wall snapped off at a slant and crumbled wide at the foot. Nowhere is it lower than its block, which
        /// would give away what stands behind it, and it only spreads into the strip nobody can walk in anyway.
        /// </summary>
        private static void BrokenSlab(Vector3 s, bool outer)
        {
            const int Pieces = 8;
            float ground = outer ? 0.5f : 1f, half = s.z * 0.5f, w = s.x / Pieces;
            float rise = R(0.55f, 0.85f), slant = Chance(0.5f) ? 1f : -1f;
            // Four points up each side of every section: the foot, the ground, halfway, the top.
            var p = new Vector3[Pieces + 1, 2, 4];
            for (int i = 0; i <= Pieces; i++)
            {
                float x = -s.x * 0.5f + i * w, along = slant > 0f ? i / (float)Pieces : 1f - i / (float)Pieces;
                float top = s.y + 0.03f + rise * Mathf.Pow(along, 1.6f) + R(0f, 0.16f);
                float end = i == 0 ? -1f : i == Pieces ? 1f : 0f;
                for (int side = 0; side < 2; side++)
                {
                    float z = side == 0 ? -1f : 1f, foot = half + R(0.2f, 0.36f), middle = half + R(0.02f, 0.14f);
                    p[i, side, 0] = V(x + end * 0.3f, 0f, z * (foot + 0.04f));
                    p[i, side, 1] = V(x + end * 0.26f, ground, z * foot);
                    p[i, side, 2] = V(x + end * 0.1f, Mathf.Lerp(ground, s.y, R(0.4f, 0.6f)), z * middle);
                    p[i, side, 3] = V(x, top + z * 0.05f, z * (half - R(0f, 0.06f)));
                }
            }
            for (int i = 0; i < Pieces; i++)
            {
                Skin face = Concrete.Shade(R(0.8f, 0.94f));
                for (int k = 0; k < 3; k++)
                {
                    _kit.Quad(p[i + 1, 0, k], p[i, 0, k], p[i, 0, k + 1], p[i + 1, 0, k + 1], face);
                    _kit.Quad(p[i, 1, k], p[i + 1, 1, k], p[i + 1, 1, k + 1], p[i, 1, k + 1], face);
                }
                _kit.Quad(p[i, 1, 3], p[i + 1, 1, 3], p[i + 1, 0, 3], p[i, 0, 3], Concrete.Shade(1.05f)); // the fresh break
                if (!Chance(0.6f)) continue;
                Vector3 bar = (p[i, 0, 3] + p[i + 1, 1, 3]) * 0.5f - V(0f, 0.05f, 0f), bend = bar + V(R(-0.15f, 0.15f), R(0.25f, 0.5f), R(-0.1f, 0.1f));
                _kit.Tube(bar, bend, 0.014f, 0.014f, 4, Iron, false);
                _kit.Tube(bend, bend + V(R(-0.3f, 0.3f), R(0f, 0.2f), R(-0.2f, 0.2f)), 0.014f, 0.014f, 4, Iron, false);
            }
            for (int k = 0; k < 3; k++)
            {
                _kit.Quad(p[0, 0, k], p[0, 1, k], p[0, 1, k + 1], p[0, 0, k + 1], Concrete.Shade(0.95f));
                _kit.Quad(p[Pieces, 1, k], p[Pieces, 0, k], p[Pieces, 0, k + 1], p[Pieces, 1, k + 1], Concrete.Shade(0.95f));
            }
            for (int i = 0; i < 16; i++) // what broke off lies at its foot
                _kit.Lump(V(R(-0.52f, 0.52f) * s.x, ground, (Chance(0.5f) ? 1f : -1f) * (half + R(0.12f, 0.42f))), V(R(0.1f, 0.3f), R(0.08f, 0.2f), R(0.1f, 0.22f)), 0.5f, i, Concrete.Shade(R(0.65f, 0.9f)), 6, 3);
        }

        private static void Rock(Vector3 s)
        {
            _kit.Lump(V(0f, s.y * 0.28f, 0f), V(s.x * 0.56f, s.y * 0.78f, s.z * 0.56f), 0.32f, 5 + (int)(s.x * 10f), Stone, 14, 8);
            for (int i = 0; i < 5; i++)
                _kit.Lump(V(R(-0.55f, 0.55f) * s.x, 0f, R(-0.55f, 0.55f) * s.z), Vector3.one * R(0.25f, 0.5f), 0.4f, i, Stone.Shade(0.9f), 7, 4);
        }

        private static void TankTrap()
        {
            const float L = 0.95f;
            Vector3 c = V(0f, 0.6f, 0f);
            foreach (Vector3 d in new[] { V(0.62f, 0.62f, 0.48f), V(-0.72f, 0.6f, 0.35f), V(0.1f, 0.6f, -0.8f) })
            {
                // An I-beam: a web and two flanges.
                Vector3 axis = d.normalized, side = Vector3.Cross(axis, Vector3.up).normalized, up = Vector3.Cross(side, axis);
                foreach (float f in new[] { -0.075f, 0.075f })
                    Bar(c - axis * L + up * f, c + axis * L + up * f, side, up, 0.15f, 0.022f, Iron);
                Bar(c - axis * L, c + axis * L, side, up, 0.022f, 0.15f, Iron);
            }
        }

        /// <summary>A flat bar between two points with its own width and thickness directions.</summary>
        private static void Bar(Vector3 a, Vector3 b, Vector3 side, Vector3 up, float width, float height, Skin skin)
        {
            Vector3 w = side * width * 0.5f, h = up * height * 0.5f;
            Vector3[] p = { a - w - h, a + w - h, a + w + h, a - w + h, b - w - h, b + w - h, b + w + h, b - w + h };
            _kit.Curved(p[0], p[1], p[5], p[4], -up, -up, -up, -up, skin);
            _kit.Curved(p[3], p[2], p[6], p[7], up, up, up, up, skin);
            _kit.Curved(p[0], p[3], p[7], p[4], -side, -side, -side, -side, skin);
            _kit.Curved(p[1], p[2], p[6], p[5], side, side, side, side, skin);
            Vector3 n = (b - a).normalized;
            _kit.Curved(p[0], p[1], p[2], p[3], -n, -n, -n, -n, skin);
            _kit.Curved(p[4], p[5], p[6], p[7], n, n, n, n, skin);
        }

        // ---- the trench ----

        private static void Parapet(Vector3 s)
        {
            const float Bags = 0.42f; // the top of the block is sandbags, the rest a plank wall
            float wall = s.y - Bags;
            _kit.Box(V(0f, wall * 0.5f, 0f), V(s.x, wall, s.z), OldWood);
            for (float x = -s.x * 0.5f + 0.4f; x < s.x * 0.5f; x += 1.6f)
                foreach (float side in new[] { -1f, 1f })
                    _kit.Tube(V(x, 0f, side * (s.z * 0.5f + 0.03f)), V(x, wall + 0.05f, side * (s.z * 0.5f + 0.03f)), 0.055f, 0.05f, 6, OldWood.Shade(0.8f));
            const float Bag = 0.6f;
            for (int row = 0; row < 2; row++)
                for (float x = -s.x * 0.5f + (row == 0 ? 0f : Bag * 0.5f); x < s.x * 0.5f - 0.1f; x += Bag)
                    _kit.Lump(V(x + Bag * 0.5f, wall + 0.1f + row * 0.19f, R(-0.03f, 0.03f)), V(Bag * 0.55f, 0.135f, 0.27f), 0.18f, _random.Next(100), Sack.Shade(R(0.7f, 1f)), 8, 4, false);
        }

        private static void TrenchFloor()
        {
            Vector2[] line = FallenBaseMap.Trench;
            for (int i = 1; i < line.Length; i++)
            {
                Vector2 a = line[i - 1], b = line[i], d = (b - a).normalized;
                float length = Vector2.Distance(a, b), yaw = -Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
                for (float t = 0.6f; t < length - 0.3f; t += 0.34f)
                {
                    if (Chance(0.12f)) continue;
                    Vector2 p = a + d * t;
                    _kit.At = MeshKit.Place(p.x, p.y, FallenBaseMap.HeightAt(p.x, p.y) + 0.05f, yaw + R(-4f, 4f), 0f, SlopeAt(p, d));
                    _kit.Box(Vector3.zero, V(0.24f, 0.035f, 1.15f), Wood.Shade(R(0.55f, 0.9f)));
                }
            }
        }

        private static float SlopeAt(Vector2 p, Vector2 d) =>
            Mathf.Atan2(FallenBaseMap.HeightAt(p.x + d.x * 0.2f, p.y + d.y * 0.2f) - FallenBaseMap.HeightAt(p.x - d.x * 0.2f, p.y - d.y * 0.2f), 0.4f) * Mathf.Rad2Deg;

        // ---- the nest ----

        /// <summary>
        /// Branches, bones and old shells round the clutch. All below the knee and nothing egg-shaped:
        /// the real eggs belong to the match.
        /// </summary>
        private static void NestDebris()
        {
            _kit.At = Matrix4x4.identity;
            Vector2 n = FallenBaseMap.Nest;
            float Floor(float a, float r) => FallenBaseMap.HeightAt(n.x + Mathf.Cos(a) * r, n.y + Mathf.Sin(a) * r);
            const float Ring = 4.7f; // the eggs lie in a circle 3.6 m from the middle
            for (int i = 0; i < 1150; i++) // torn branches, woven round the clutch
            {
                float a = R(0f, Mathf.PI * 2f), off = R(-0.8f, 0.8f), pile = 1f - Mathf.Abs(off) / 0.95f;
                float turn = a + Mathf.PI * 0.5f + R(-0.5f, 0.5f), l = R(0.4f, 1.25f);
                var c = V(n.x + Mathf.Cos(a) * (Ring + off), Floor(a, Ring + off) + R(0f, 0.6f) * Mathf.Max(0.08f, pile), n.y + Mathf.Sin(a) * (Ring + off));
                var d = V(Mathf.Cos(turn) * l, R(-0.14f, 0.18f), Mathf.Sin(turn) * l);
                _kit.Tube(c - d, c + d, R(0.016f, 0.05f), 0.01f, 4, i % 3 == 0 ? OldWood.Shade(1.3f) : i % 3 == 1 ? Straw.Shade(R(0.8f, 1.6f)) : Wood.Shade(R(0.6f, 1.1f)), false);
            }
            for (int i = 0; i < 20; i++) // mud packed between them
            {
                float a = i / 20f * Mathf.PI * 2f;
                _kit.Lump(V(n.x + Mathf.Cos(a) * Ring, Floor(a, Ring), n.y + Mathf.Sin(a) * Ring), V(1.05f, 0.32f, 0.8f), 0.35f, i, new Skin(SurfaceKind.Earth, 0.10f, 0.075f, 0.05f), 9, 4);
            }
            for (int i = 0; i < 420; i++) // straw trodden flat
            {
                float a = R(0f, 6.283f), r = Mathf.Sqrt(R(0f, 1f)) * 4.2f, turn = R(0f, 6.283f), l = R(0.15f, 0.45f);
                var c = V(n.x + Mathf.Cos(a) * r, Floor(a, r) + R(0.03f, 0.08f), n.y + Mathf.Sin(a) * r);
                var d = V(Mathf.Cos(turn) * l, R(-0.02f, 0.03f), Mathf.Sin(turn) * l);
                _kit.Tube(c - d, c + d, 0.012f, 0.006f, 3, Straw.Shade(R(0.7f, 1.7f)), false);
            }

            for (int i = 0; i < 7; i++) // bones lying about the crater
            {
                float a = R(0f, 6.28f), r = R(6f, 9f);
                Vector2 p = n + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                _kit.At = MeshKit.Place(p.x, p.y, FallenBaseMap.HeightAt(p.x, p.y) + 0.05f, R(0f, 360f));
                float l = R(0.25f, 0.5f);
                _kit.Tube(V(-l, 0f, 0f), V(l, 0f, 0f), 0.03f, 0.025f, 6, Bone);
                foreach (float e in new[] { -l, l }) _kit.Lump(V(e, 0f, 0f), V(0.05f, 0.045f, 0.06f), 0.2f, 2, Bone, 6, 4, false);
            }
            foreach (Vector2 p in new[] { new Vector2(84.5f, 41.2f), new Vector2(82.6f, 49.5f) }) // ribcages
            {
                _kit.At = MeshKit.Place(p.x, p.y, FallenBaseMap.HeightAt(p.x, p.y), R(0f, 360f));
                _kit.Tube(V(-0.7f, 0.05f, 0f), V(0.7f, 0.05f, 0f), 0.04f, 0.03f, 6, Bone);
                for (int k = 0; k < 6; k++)
                    foreach (float side in new[] { -1f, 1f })
                    {
                        float x = -0.6f + k * 0.22f, w = 0.26f - Mathf.Abs(k - 2.5f) * 0.03f;
                        Vector3 a = V(x, 0.05f, 0f), b = V(x + 0.03f, 0.22f, side * w), c = V(x + 0.06f, 0.38f, side * w * 0.55f);
                        _kit.Tube(a, b, 0.02f, 0.017f, 5, Bone, false);
                        _kit.Tube(b, c, 0.017f, 0.008f, 5, Bone, false);
                    }
            }
            for (int i = 0; i < 16; i++) // shell shards
            {
                float a = R(0f, 6.28f), r = R(0.6f, 3.4f);
                Vector2 p = n + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                _kit.At = MeshKit.Place(p.x, p.y, FallenBaseMap.HeightAt(p.x, p.y) + 0.05f, R(0f, 360f), R(-30f, 30f), R(-30f, 30f));
                float s = R(0.05f, 0.11f);
                _kit.Sheet(V(-s, 0f, -s), V(s, 0.02f, -s * 0.6f), V(s * 0.7f, 0.03f, s), V(-s * 0.8f, 0.01f, s * 0.6f), Bone.Shade(1.2f));
            }
            _kit.At = Matrix4x4.identity;
        }

        private static void LampShade(Vector3 p)
        {
            _kit.At = MeshKit.Place(p.x, p.z, p.y);
            bool lantern = p.y < 1f;
            if (!lantern) _kit.Tube(V(0f, 0.1f, 0f), V(0f, p.y > 4f ? 1.6f : 0.7f, 0f), 0.012f, 0.012f, 4, Iron, false);
            _kit.Tube(V(0f, 0.16f, 0f), V(0f, 0f, 0f), 0.06f, lantern ? 0.08f : 0.24f, 10, Iron, false);
            _kit.Lump(V(0f, -0.03f, 0f), Vector3.one * 0.055f, 0f, 1, new Skin(SurfaceKind.Glow, 1f, 0.62f, 0.25f), 8, 5, false);
        }

        // ---- whose camp is it ----

        /// <summary>Show the flags for the camps as they are, or for the teams having changed over.</summary>
        public static void ShowCamps(Transform root, bool swapped)
        {
            Transform scenery = root.Find("Scenery");
            if (scenery == null) return;
            scenery.Find("Team colours").gameObject.SetActive(!swapped);
            scenery.Find("Team colours swapped").gameObject.SetActive(swapped);
        }

        private static Transform TeamColours(Transform parent, Material surface, string name, bool swapped)
        {
            _kit = new MeshKit { Mirror = false, Detail = 0.4f };
            foreach (bool red in new[] { false, true })
            {
                var cloth = red != swapped ? new Skin(SurfaceKind.Cloth, 0.42f, 0.035f, 0.03f, 0.1f) : new Skin(SurfaceKind.Cloth, 0.03f, 0.11f, 0.42f, 0.1f);
                float Side(float x) => red ? FallenBaseMap.Width - x : x;
                foreach (float y in new[] { 38.3f, 52.7f }) // at the ends of the sandbag walls
                {
                    Vector3 foot = V(Side(18.6f), 0f, y);
                    _kit.Tube(foot, foot + V(0f, 6.5f, 0f), 0.05f, 0.035f, 7, Iron);
                    for (int i = 0; i < 6; i++) // the flag streams inland
                    {
                        float a = i / 6f, b = (i + 1) / 6f;
                        Vector3 F(float t, float h) => foot + V(Mathf.Sin(t * 5f) * 0.16f * t, 6.3f - h - t * 0.28f, -t * 1.9f);
                        _kit.Sheet(F(a, 0f), F(b, 0f), F(b, 1.1f), F(a, 1.1f), cloth.Shade(1f - 0.25f * (i % 2)));
                    }
                }
                foreach (float y in new[] { 35.2f, 54.8f }) // a painted band along each tent's roof
                    foreach (float s in new[] { -1f, 1f })
                        _kit.Sheet(V(Side(4.4f), 2.2f, y + s * 0.55f), V(Side(9.6f), 2.2f, y + s * 0.55f), V(Side(9.6f), 1.9f, y + s * 0.92f), V(Side(4.4f), 1.9f, y + s * 0.92f), cloth);
            }
            return _kit.Finish(name, parent, surface);
        }
    }
}
