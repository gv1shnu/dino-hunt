using System;
using DinoHunt.Arena;
using UnityEngine;

namespace DinoHunt.View
{
    /// <summary>Tanks, trucks, the broken transport plane, the landing craft and the ship.</summary>
    public static partial class BaseScenery
    {
        private static Vector2 P(float x, float h) => new Vector2(x, h);

        // ---- tank: fills 7 x 3.4 x 2.4 ----

        private static void Tank(bool burnt)
        {
            Skin paint = burnt ? Burnt : Olive;
            foreach (float side in new[] { -1f, 1f })
            {
                float y0 = side < 0f ? -1.7f : 1.1f, y1 = y0 + 0.6f;
                _kit.Prism(new[] { P(-3.4f, 0.55f), P(-2.7f, 0f), P(2.6f, 0f), P(3.4f, 0.55f), P(3.3f, 0.95f), P(2.8f, 1.1f), P(-2.9f, 1.1f), P(-3.35f, 0.95f) }, y0 + 0.06f, y1 - 0.06f, Rubber);
                for (float x = -2.55f; x < 2.6f; x += 0.17f) // track links stand proud, top and bottom
                {
                    _kit.Block(x, 1.08f, y0, 0.11f, 0.045f, 0.6f, Iron);
                    _kit.Block(x, 0f, y0, 0.11f, 0.03f, 0.6f, Iron);
                }
                float outer = side < 0f ? y0 + 0.02f : y1 - 0.02f;
                for (int i = 0; i < 6; i++)
                    Wheel(V(-2.3f + i * 0.92f, 0.42f, outer), side, 0.4f, paint);
                Wheel(V(3f, 0.62f, outer), side, 0.3f, paint);
                Wheel(V(-3f, 0.62f, outer), side, 0.3f, paint);
                _kit.Block(-3.3f, 1.16f, y0, 6.5f, 0.05f, 0.6f, paint.Shade(0.9f)); // track guard
                _kit.Block(-2.6f + R(0f, 0.5f), 1.2f, y0 + 0.08f, 1.1f, 0.3f, 0.42f, paint.Shade(0.85f));
                _kit.Block(0.6f, 1.2f, y0 + 0.08f, 0.8f, 0.24f, 0.42f, OldWood);
            }
            _kit.Prism(new[] { P(-3.2f, 0.75f), P(-2.8f, 0.4f), P(2.5f, 0.4f), P(3.35f, 0.85f), P(2.2f, 1.5f), P(-3f, 1.5f) }, -1.1f, 1.1f, paint);
            for (int i = 0; i < 5; i++) _kit.Block(-2.85f + i * 0.24f, 1.5f, -0.8f, 0.12f, 0.05f, 1.6f, Iron); // engine grille

            Matrix4x4 keep = _kit.At;
            _kit.At = keep * MeshKit.Place(0.1f, 0f, 1.5f, burnt ? 14f : -8f, 0f, burnt ? -3f : 0f);
            Loop(new[] { P(-1.5f, -0.75f), P(-0.9f, -1.15f), P(0.7f, -1.1f), P(1.35f, -0.55f), P(1.35f, 0.55f), P(0.7f, 1.1f), P(-0.9f, 1.15f), P(-1.5f, 0.75f) }, 0f, 0.78f, 0.78f, paint);
            _kit.Tube(V(-0.45f, 0.76f, 0.45f), V(-0.45f, 0.95f, 0.45f), 0.36f, 0.33f, 12, paint.Shade(0.8f));
            _kit.Box(V(1.4f, 0.4f, 0f), V(0.5f, 0.55f, 0.8f), paint.Shade(0.9f));
            Vector3 muzzle = V(4.4f, burnt ? 0.15f : 0.75f, 0f);
            _kit.Tube(V(1.5f, 0.4f, 0f), muzzle, 0.11f, 0.075f, 10, paint);
            _kit.Tube(Vector3.Lerp(V(1.5f, 0.4f, 0f), muzzle, 0.93f), muzzle + V(0.08f, 0f, 0f), 0.12f, 0.12f, 10, Burnt);
            _kit.Tube(V(-1.1f, 0.7f, -0.7f), V(-1.3f, 2f, -0.8f), 0.012f, 0.006f, 4, Iron, false);
            _kit.At = keep;
        }

        private static void Wheel(Vector3 centre, float side, float radius, Skin paint)
        {
            Vector3 o = V(0f, 0f, side);
            _kit.Tube(centre - o * 0.05f, centre + o * 0.03f, radius, radius, 14, Rubber);
            _kit.Tube(centre, centre + o * 0.05f, radius * 0.72f, radius * 0.66f, 12, paint);
            _kit.Tube(centre, centre + o * 0.09f, radius * 0.24f, radius * 0.18f, 8, Iron);
        }

        /// <summary>A convex plan outline (x, y) between two heights, its top drawn in towards the middle.</summary>
        private static void Loop(Vector2[] plan, float low, float high, float topScale, Skin skin)
        {
            for (int i = 0; i < plan.Length; i++)
            {
                Vector2 a = plan[i], b = plan[(i + 1) % plan.Length];
                Vector3 p = V(a.x, low, a.y), q = V(b.x, low, b.y), r = V(b.x * topScale, high, b.y * topScale), s = V(a.x * topScale, high, a.y * topScale);
                Vector3 n = Vector3.Cross(q - p, s - p);
                if (Vector3.Dot(n, V(a.x + b.x, 0f, a.y + b.y)) < 0f) n = -n;
                _kit.Curved(p, q, r, s, n, n, n, n, skin);
                _kit.Curved(V(0f, high, 0f), s, r, r, Vector3.up, Vector3.up, Vector3.up, Vector3.up, skin);
            }
        }

        // ---- truck: fills 7 x 2.5 x 2.8 ----

        private static void Truck()
        {
            _kit.Block(-3.4f, 0.75f, -0.5f, 6.7f, 0.2f, 1f, Iron);
            foreach (float x in new[] { 2.3f, -1.1f, -2.4f })
                foreach (float side in new[] { -1f, 1f })
                {
                    Vector3 c = V(x, 0.52f, side * 1.05f), o = V(0f, 0f, side);
                    _kit.Tube(c - o * 0.17f, c + o * 0.17f, 0.52f, 0.52f, 16, Rubber);
                    _kit.Tube(c + o * 0.12f, c + o * 0.19f, 0.26f, 0.22f, 10, Olive);
                }
            // Bonnet, mudguards and cab.
            _kit.Prism(new[] { P(1.6f, 0.9f), P(3.4f, 0.9f), P(3.4f, 1.55f), P(1.6f, 1.75f) }, -0.62f, 0.62f, Olive);
            _kit.Prism(new[] { P(1.5f, 0.95f), P(1.7f, 1.18f), P(2.9f, 1.18f), P(3.3f, 0.8f), P(1.5f, 0.8f) }, -1.22f, 1.22f, Olive.Shade(0.85f));
            for (int i = 0; i < 6; i++) _kit.Block(3.4f, 0.98f, -0.5f + i * 0.18f, 0.04f, 0.5f, 0.06f, Iron);
            _kit.Prism(new[] { P(0.1f, 0.9f), P(1.65f, 0.9f), P(1.65f, 1.75f), P(1.35f, 2.5f), P(0.1f, 2.5f) }, -1.12f, 1.12f, Olive);
            _kit.Quad(V(1.66f, 1.8f, 0.95f), V(1.66f, 1.8f, -0.95f), V(1.4f, 2.4f, -0.95f), V(1.4f, 2.4f, 0.95f), Glass);
            foreach (float side in new[] { -1f, 1f })
                _kit.Box(V(0.75f, 2.05f, side * 1.12f), V(0.95f, 0.55f, 0.03f), Glass);
            // Bed with slatted sides, hoops and what is left of the cover.
            _kit.Block(-3.5f, 0.98f, -1.22f, 3.45f, 0.12f, 2.44f, OldWood);
            foreach (float side in new[] { -1.22f, 1.14f })
                for (int i = 0; i < 3; i++) _kit.Block(-3.5f, 1.15f + i * 0.24f, side, 3.45f, 0.18f, 0.08f, OldWood);
            const int Hoops = 4;
            Vector3 Hoop(int i, float a) => V(-3.45f + i * 1.12f, 1.8f + Mathf.Sin(a) * 1f, Mathf.Cos(a) * 1.18f);
            for (int i = 0; i < Hoops; i++)
                for (int k = 0; k < 6; k++)
                {
                    float a = k * Mathf.PI / 6f, b = a + Mathf.PI / 6f;
                    _kit.Tube(Hoop(i, a), Hoop(i, b), 0.025f, 0.025f, 5, Iron, false);
                    if (i + 1 < Hoops && !(i == 1 && k > 2)) _kit.Sheet(Hoop(i, a), Hoop(i + 1, a), Hoop(i + 1, b), Hoop(i, b), Canvas.Shade(R(0.8f, 1f)));
                }
        }

        // ---- plane: nose and tail 6.5 m each, 3.5 m apart ----

        private static void Plane()
        {
            const float Y = 45.7f;
            Skin inside = new Skin(SurfaceKind.Steel, 0.14f, 0.15f, 0.10f, 0.2f);
            _kit.At = MeshKit.Place(0f, Y);

            // Nose, lying on its belly. The break shows the ribs.
            var nose = new[]
            {
                new MeshKit.Ring(46.7f, 1.15f, 0.15f, 0.15f), new MeshKit.Ring(47f, 1.2f, 0.7f, 0.7f), new MeshKit.Ring(47.7f, 1.35f, 1.15f, 1.1f),
                new MeshKit.Ring(48.7f, 1.55f, 1.5f, 1.42f), new MeshKit.Ring(50f, 1.62f, 1.6f, 1.5f), new MeshKit.Ring(51.2f, 1.62f, 1.6f, 1.5f),
                new MeshKit.Ring(52.4f, 1.62f, 1.6f, 1.5f), new MeshKit.Ring(53.5f, 1.62f, 1.6f, 1.5f)
            };
            _kit.Loft(nose, 18, Aluminium, inside, (r, s) => r < 6 || !(s > 1 && s < 6 || s == 13));
            foreach (float s in new[] { -1f, 1f })
            {
                // Cockpit glass, laid on the skin.
                _kit.Quad(V(47.72f, 2.0f, s * 0.95f), V(48.65f, 2.45f, s * 1.18f), V(48.7f, 2.95f, s * 0.55f), V(47.75f, 2.42f, s * 0.5f), Glass);
                _kit.Quad(V(48.65f, 2.45f, s * 1.18f), V(47.72f, 2.0f, s * 0.95f), V(47.75f, 2.42f, s * 0.5f), V(48.7f, 2.95f, s * 0.55f), Glass);
                for (int i = 0; i < 3; i++) Porthole(V(50.2f + i * 1.1f, 1.95f, s * 1.47f), s);
            }
            Ribs(53.45f, 1.62f, 1.55f, 1.45f);

            // Tail, tipped a little to one side.
            _kit.At = MeshKit.Place(0f, Y) * Matrix4x4.TRS(V(59.7f, 0f, 0f), Quaternion.Euler(4f, 0f, 0f), Vector3.one) * Matrix4x4.Translate(V(-59.7f, 0f, 0f));
            var tail = new[]
            {
                new MeshKit.Ring(56.5f, 1.62f, 1.6f, 1.5f), new MeshKit.Ring(57.6f, 1.62f, 1.6f, 1.5f), new MeshKit.Ring(58.8f, 1.68f, 1.5f, 1.4f),
                new MeshKit.Ring(60.2f, 1.85f, 1.2f, 1.1f), new MeshKit.Ring(61.8f, 2.1f, 0.75f, 0.65f), new MeshKit.Ring(63f, 2.3f, 0.2f, 0.18f)
            };
            _kit.Loft(tail, 18, Aluminium, inside, (r, s) => r > 0 || !(s > 2 && s < 8 || s == 11 || s == 15));
            Ribs(56.6f, 1.62f, 1.55f, 1.45f);
            _kit.Prism(new[] { P(59.6f, 2.8f), P(62.9f, 2.5f), P(63f, 5.4f), P(61.9f, 5.6f) }, -0.09f, 0.09f, Aluminium);
            _kit.Prism(new[] { P(62.93f, 2.6f), P(63.5f, 2.9f), P(63.45f, 5.1f), P(63.03f, 5.35f) }, -0.06f, 0.06f, Aluminium.Shade(0.75f));
            foreach (float s in new[] { -1f, 1f })
                Slab(V(60.6f, 2.4f, 0f), V(62.9f, 2.4f, 0f), V(62.8f, 2.55f, s * 3.2f), V(61.6f, 2.55f, s * 3.2f), 0.14f, Aluminium.Shade(0.9f));
            foreach (float s in new[] { -1f, 1f }) Porthole(V(57.4f, 1.95f, s * 1.47f), s);
            _kit.Block(56.6f, 0f, -1.3f, 6f, 0.5f, 2.6f, Stone); // earth it ploughed up
            _kit.At = Matrix4x4.identity;

            // The wing, torn off with its engine, lies towards the trench: 2.6 x 4.6 x 1.2.
            Slab(V(54.2f, 0.75f, 48.1f), V(56.8f, 0.75f, 48.1f), V(56.5f, 0.95f, 52.6f), V(54.6f, 0.95f, 52.6f), 0.42f, Aluminium);
            _kit.Block(54.4f, 0f, 48.1f, 2.2f, 0.62f, 4.3f, Stone);
            _kit.Tube(V(56.9f, 0.62f, 50.1f), V(54.2f, 0.62f, 50.1f), 0.5f, 0.58f, 14, Burnt);
            _kit.Tube(V(54.25f, 0.62f, 50.1f), V(53.85f, 0.62f, 50.1f), 0.2f, 0.06f, 10, Iron);
            for (int i = 0; i < 3; i++)
            {
                float a = i * 2.09f + 0.4f;
                Vector3 hub = V(54.1f, 0.62f, 50.1f), tip = hub + V(i == 0 ? 0.5f : -0.05f, Mathf.Max(-0.55f, Mathf.Sin(a) * 1.1f), Mathf.Cos(a) * 1.1f);
                Bar(hub, tip, V(0.7f, 0f, 0f).normalized, Vector3.Cross(tip - hub, Vector3.right).normalized, 0.2f, 0.03f, Iron);
            }
            // Loose sheets, flat on the runway.
            for (int i = 0; i < 12; i++)
            {
                _kit.At = MeshKit.Place(R(52f, 60f), R(40.6f, 51.5f), 0.03f, R(0f, 360f), R(-3f, 3f), R(-3f, 3f));
                float s = R(0.15f, 0.55f);
                _kit.Sheet(V(-s, 0f, -s * 0.6f), V(-s * 0.7f, 0.01f, s), V(s, 0.02f, s * 0.7f), V(s * 0.8f, 0f, -s), Aluminium.Shade(R(0.5f, 0.9f)));
            }
            _kit.At = Matrix4x4.identity;
        }

        private static void Porthole(Vector3 c, float side) => _kit.Tube(c - V(0f, 0f, side * 0.05f), c + V(0f, 0f, side * 0.02f), 0.2f, 0.18f, 10, Glass);

        private static void Ribs(float x, float height, float up, float side)
        {
            const int N = 18;
            for (int i = 0; i < N; i++)
            {
                float a = i * Mathf.PI * 2f / N, b = (i + 1) * Mathf.PI * 2f / N;
                _kit.Beam(V(x, height + Mathf.Sin(a) * up, Mathf.Cos(a) * side), V(x, height + Mathf.Sin(b) * up, Mathf.Cos(b) * side), 0.07f, Iron);
                if (i % 3 == 0) _kit.Beam(V(x, height + Mathf.Sin(a) * up, Mathf.Cos(a) * side), V(x + (x < 55f ? 1f : -1f) * R(0.1f, 0.5f), height + Mathf.Sin(a) * up, Mathf.Cos(a) * side), 0.04f, Iron);
            }
            _kit.Block(x - (x < 55f ? 5f : 0f), height - 0.75f, -side * 0.85f, 5f, 0.06f, side * 1.7f, OldWood); // cabin floor
        }

        /// <summary>A thick flat plate from the four corners of its middle plane.</summary>
        private static void Slab(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float thickness, Skin skin)
        {
            Vector3 u = Vector3.up * thickness * 0.5f, mid = (a + b + c + d) * 0.25f;
            _kit.Curved(a + u, b + u, c + u, d + u, Vector3.up, Vector3.up, Vector3.up, Vector3.up, skin);
            _kit.Curved(a - u, b - u, c - u, d - u, Vector3.down, Vector3.down, Vector3.down, Vector3.down, skin);
            void Side(Vector3 p, Vector3 q)
            {
                Vector3 n = Vector3.Cross(q - p, Vector3.up);
                if (Vector3.Dot(n, (p + q) * 0.5f - mid) < 0f) n = -n;
                _kit.Curved(p - u, q - u, q + u, p + u, n, n, n, n, skin);
            }
            Side(a, b); Side(b, c); Side(c, d); Side(d, a);
        }

        // ---- landing craft: fills 8 x 3.4 x 2.2 ----

        private static void LandingCraft(Vector3 s)
        {
            float x = s.x * 0.5f, z = s.z * 0.5f;
            Skin paint = new Skin(SurfaceKind.Steel, 0.13f, 0.15f, 0.15f, 0.3f);
            foreach (float side in new[] { -1f, 1f })
            {
                float y0 = side < 0f ? -z : z - 0.16f;
                _kit.Prism(new[] { P(-x, -0.8f), P(x - 0.9f, -0.8f), P(x, 0.4f), P(x, s.y), P(-x, s.y - 0.35f) }, y0, y0 + 0.16f, paint);
                for (float r = -x + 0.6f; r < x - 0.4f; r += 0.9f) _kit.Block(r, -0.6f, side < 0f ? -z - 0.05f : z, 0.08f, 2.4f, 0.05f, Iron);
                _kit.Tube(V(-x, s.y - 0.33f, side * z), V(x, s.y + 0.02f, side * z), 0.06f, 0.06f, 6, Rubber);
            }
            _kit.Block(-x, -0.8f, -z, 0.16f, s.y + 0.4f, s.z, paint);
            _kit.Block(-x, -0.8f, -z, s.x - 0.9f, 0.9f, s.z, paint.Shade(0.6f));
            _kit.Quad(V(x - 0.05f, 0.1f, -z), V(x - 0.05f, 0.1f, z), V(x + 0.05f, s.y + 0.1f, z), V(x + 0.05f, s.y + 0.1f, -z), paint.Shade(0.8f)); // bow ramp, shut
            _kit.Quad(V(x - 0.1f, 0.1f, z), V(x - 0.1f, 0.1f, -z), V(x, s.y + 0.1f, -z), V(x, s.y + 0.1f, z), paint.Shade(0.8f));
            for (int i = 0; i < 4; i++) _kit.Block(x + 0.02f, 0.4f + i * 0.45f, -z + 0.1f, 0.06f, 0.08f, s.z - 0.2f, Iron);
            _kit.Block(-x + 0.2f, 0.1f, -0.75f, 1.5f, s.y + 0.1f, 1.5f, paint.Shade(0.85f)); // wheelhouse
            _kit.Box(V(-x + 1.72f, s.y - 0.25f, 0f), V(0.03f, 0.4f, 1.1f), Glass);
        }

        // ---- the ship ----

        /// <summary>The hull's open end: frames, two decks in section, and plating ripped to ribbons.</summary>
        private static void TornPlate(Vector3 s)
        {
            const int Strips = 6;
            float w = s.z / Strips;
            for (int i = 0; i < Strips; i++)
            {
                float y = -s.z * 0.5f + i * w, top = R(2.9f, s.y - 0.3f), curl = R(0.05f, 0.7f);
                Skin plate = HullPlate.Shade(R(0.8f, 1.3f));
                _kit.Block(-0.06f - R(0f, 0.1f), 0f, y, 0.1f, top, w + 0.01f, plate);
                _kit.Sheet(V(-0.1f, top, y), V(-0.1f, top, y + w), V(-0.1f - curl, top + R(0.3f, 0.8f), y + w * 0.8f), V(-0.1f - curl * 0.8f, top + R(0.2f, 0.6f), y + w * 0.25f), plate);
            }
            foreach (float y in new[] { -s.z * 0.5f + 0.1f, 0f, s.z * 0.5f - 0.1f })
                _kit.Block(-0.12f, 0f, y - 0.09f, 0.34f, s.y + 0.1f, 0.18f, HullInside.Shade(1.3f));
            foreach (float h in new[] { 1.9f, 3.7f }) _kit.Block(-0.5f, h, -s.z * 0.5f, 0.8f, 0.09f, s.z, HullInside.Shade(1.2f)); // edges of decks
            for (int i = 0; i < 4; i++)
            {
                Vector3 a = V(-0.3f, R(2f, 4.2f), R(-0.45f, 0.45f) * s.z);
                _kit.Tube(a, a + V(-R(0.3f, 0.7f), R(-0.9f, 0.1f), R(-0.2f, 0.2f)), 0.035f, 0.035f, 6, Iron, false);
            }
        }

        /// <summary>The front of the ship broke away and lies in the surf, beyond where anyone can wade.</summary>
        private static void LostBow()
        {
            _kit.Mirror = false;
            _kit.At = Matrix4x4.TRS(V(64f, -2.2f, 97f), Quaternion.Euler(0f, 152f, 0f) * Quaternion.Euler(-13f, 0f, 9f), Vector3.one);
            const int Frames = 9, Rows = 6;
            Vector3 Hull(int f, int r, float side)
            {
                float t = f / (Frames - 1f), h = r / (Rows - 1f);
                float beam = 4.9f * Mathf.Sqrt(Mathf.Max(0f, 1f - t * t * (1.15f - 0.35f * h))) * Mathf.Lerp(0.28f, 1f, Mathf.Sqrt(h));
                return V(t * (13f + 2.6f * h), h * (7.4f + 1.5f * t * t), side * (f == Frames - 1 ? 0.04f : beam));
            }
            foreach (float side in new[] { -1f, 1f })
                for (int f = 0; f + 1 < Frames; f++)
                    for (int r = 0; r + 1 < Rows; r++)
                    {
                        if (f == 0 && Chance(0.45f)) continue;
                        Skin plate = r < 2 ? new Skin(SurfaceKind.Steel, 0.15f, 0.05f, 0.035f, 0.3f) : HullPlate.Shade(R(0.9f, 1.25f));
                        _kit.Sheet(Hull(f, r, side), Hull(f + 1, r, side), Hull(f + 1, r + 1, side), Hull(f, r + 1, side), plate);
                    }
            for (int f = 0; f + 1 < Frames; f++)
            {
                _kit.Sheet(Hull(f, 4, -1f) + V(0f, 0.7f, 0f), Hull(f + 1, 4, -1f) + V(0f, 0.7f, 0f), Hull(f + 1, 4, 1f) + V(0f, 0.7f, 0f), Hull(f, 4, 1f) + V(0f, 0.7f, 0f), HullPlate.Shade(0.8f));
                foreach (float side in new[] { -1f, 1f }) _kit.Beam(Hull(f, 5, side), Hull(f + 1, 5, side), 0.12f, Iron);
            }
            foreach (float side in new[] { -1f, 1f })
            {
                _kit.Tube(Hull(6, 4, side) + V(0f, 0f, side * 0.15f), Hull(6, 4, side) + V(0.1f, -1.6f, side * 0.25f), 0.12f, 0.16f, 8, Iron); // anchors
                for (int r = 0; r + 1 < Rows; r++) _kit.Beam(Hull(0, r, side), Hull(0, r + 1, side), 0.2f, HullInside);
            }
            _kit.Tube(V(4f, 6.5f, 0f), V(2.6f, 15f, 1f), 0.18f, 0.07f, 8, Iron);
            _kit.Tube(V(2.9f, 12.6f, -1.6f), V(3f, 12.8f, 3f), 0.05f, 0.05f, 6, Iron);
            _kit.At = Matrix4x4.identity;
            _kit.Mirror = true;
        }

        private static readonly float[] HullRows = { -1.2f, -0.5f, 0.1f, 0.7f, 1.4f, 2.4f, 3.4f, 4.5f, 5.3f, 6f };

        /// <summary>How far the ship's side swells beyond its wall at a height.</summary>
        private static float HullOut(float h) =>
            h < 1.4f ? 0.03f + 0.39f * Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow((1.4f - h) / 2.6f, 2f)))
                     : 0.42f + 0.5f * Mathf.Sin(Mathf.Clamp01((h - 1.4f) / 3.6f) * Mathf.PI * 0.5f) - 0.12f * Mathf.Clamp01(h - 5f);

        /// <summary>Cuts a stretch of the ship's side short where a hole leads through it. False when nothing is left.</summary>
        private static bool BesideHole(bool sea, ref float x0, ref float x1)
        {
            float from = sea ? 79f : 80.5f, to = sea ? 81.5f : 83.5f;
            if (x0 < from) x1 = Mathf.Min(x1, from);
            else x0 = Mathf.Max(x0, to);
            return x1 - x0 > 0.05f;
        }

        private static void Shipwreck()
        {
            Rect r = FallenBaseMap.Ship;
            const float Top = 4.5f, Rail = 6f;
            float mid = FallenBaseMap.Middle;

            // The side of a real hull: rounded in at the bilge, fullest at the deck, drawn in a little to the rail. Up to head
            // height it swells no further than the strip along the wall that nobody can walk in.
            foreach (bool sea in new[] { false, true })
            {
                float y = sea ? r.yMax : r.yMin, out_ = sea ? 1f : -1f;
                for (float x = r.xMin; x < mid - 0.01f; x += 1.5f)
                {
                    bool gap = sea ? x > 78.5f && x < 81f : x > 80f && x < 83f, torn = x < 77f;
                    float shade = R(0.88f, 1.12f);
                    for (int k = 0; k + 1 < HullRows.Length; k++)
                    {
                        float h0 = HullRows[k], h1 = HullRows[k + 1];
                        float x0 = x, x1 = x + 1.5f;
                        if (h0 < 2.4f && !BesideHole(sea, ref x0, ref x1) || h0 >= 2.4f && Chance(gap ? 0.5f : torn ? 0.45f : h0 >= Top ? 0.18f : 0.05f)) continue;
                        Vector3 P(float at, float h) => V(at, h, y + out_ * HullOut(h));
                        Vector3 N(float h) => V(0f, -(HullOut(h + 0.1f) - HullOut(h - 0.1f)) * 5f, out_);
                        // Below the old waterline the paint was red.
                        Skin plate = h1 < 1.5f ? new Skin(SurfaceKind.Steel, 0.15f * shade, 0.055f * shade, 0.038f * shade, 0.3f) : HullPlate.Shade(shade * R(0.92f, 1.1f));
                        Vector3 a = P(x0, h0), b = P(x1, h0), c = P(x1, h1), d = P(x0, h1);
                        _kit.Curved(a, b, c, d, N(h0), N(h0), N(h1), N(h1), plate);
                        Vector3 thick = V(0f, 0f, -out_ * 0.03f);
                        _kit.Curved(a + thick, b + thick, c + thick, d + thick, -N(h0), -N(h0), -N(h1), -N(h1), HullInside);
                    }
                    if (gap) continue;
                    // A frame every plate, curving in under the deck, all above head height.
                    _kit.Block(x, -0.8f, sea ? y - 0.62f : y + 0.4f, 0.14f, Top + 0.8f, 0.22f, HullInside);
                    Vector3 from = V(x + 0.07f, 2.75f, y - out_ * 0.6f);
                    for (int k = 1; k <= 4; k++)
                    {
                        float angle = k / 4f * Mathf.PI * 0.5f;
                        Vector3 to = V(x + 0.07f, 2.75f + Mathf.Sin(angle) * 1.65f, y - out_ * (0.6f + (1f - Mathf.Cos(angle)) * 1.5f));
                        _kit.Beam(from, to, 0.13f, HullInside.Shade(1.2f));
                        from = to;
                    }
                }
                foreach (float h in new[] { 1.5f, Top }) // the rubbing strakes
                    for (float x = r.xMin; x < mid - 0.01f; x += 1.5f)
                    {
                        float x0 = x, x1 = x + 1.5f, z = y + out_ * (HullOut(h) + 0.02f);
                        if (h > 2.4f || BesideHole(sea, ref x0, ref x1)) _kit.Beam(V(x0, h, z), V(x1, h, z), 0.08f, HullPlate.Shade(0.7f));
                    }
                _kit.Tube(V(r.xMin + 2f, Rail, y + out_ * HullOut(Rail)), V(mid, Rail, y + out_ * HullOut(Rail)), 0.07f, 0.07f, 6, Iron);
                // The section where she broke in two: ragged plating from the wall out to the curve of her side,
                // a frame along the curve, and the turn of the bilge inside.
                for (int k = 0; k + 1 < HullRows.Length - 1; k++)
                {
                    float h0 = HullRows[k], h1 = HullRows[k + 1], x = r.xMin - 0.06f;
                    _kit.Sheet(V(x, h0, y - out_ * 0.3f), V(x, h0, y + out_ * HullOut(h0)), V(x, h1, y + out_ * HullOut(h1)), V(x, h1, y - out_ * R(0.2f, 0.4f)), HullPlate.Shade(R(0.9f, 1.2f)));
                }
                for (float x = r.xMin + 0.02f; x < 85f; x += 1.5f)
                {
                    float x0 = x, x1 = x + 1.5f;
                    if (!BesideHole(sea, ref x0, ref x1)) continue;
                    for (int k = 0; k < 4; k++)
                    {
                        float a0 = k / 4f * Mathf.PI * 0.5f, a1 = (k + 1f) / 4f * Mathf.PI * 0.5f;
                        Vector3 B(float a) => V(x0, 1.5f - Mathf.Sin(a) * 1.9f, y - out_ * (0.86f - Mathf.Cos(a) * 0.4f));
                        _kit.Beam(B(a0), B(a1), 0.12f, HullInside.Shade(1.2f));
                        if (x < 83.4f) _kit.Curved(B(a0), B(a0) + V(x1 - x0, 0f, 0f), B(a1) + V(x1 - x0, 0f, 0f), B(a1), V(0f, Mathf.Sin(a0), -out_ * Mathf.Cos(a0)), V(0f, Mathf.Sin(a0), -out_ * Mathf.Cos(a0)), V(0f, Mathf.Sin(a1), -out_ * Mathf.Cos(a1)), V(0f, Mathf.Sin(a1), -out_ * Mathf.Cos(a1)), HullInside.Shade(1.1f));
                    }
                }
                for (int k = 0; k + 1 < HullRows.Length - 1; k++)
                    _kit.Beam(V(r.xMin, HullRows[k], y + out_ * (HullOut(HullRows[k]) - 0.08f)), V(r.xMin, HullRows[k + 1], y + out_ * (HullOut(HullRows[k + 1]) - 0.08f)), 0.17f, HullInside.Shade(1.3f));
            }

            // Deck beams, and what is left of the deck: light falls in through the gaps.
            for (float x = r.xMin; x <= mid; x += 1.5f)
            {
                _kit.Block(x, Top - 0.1f, r.yMin, 0.14f, 0.24f, r.height, HullInside);
                for (int j = 0; j < 5; j++)
                    if (x > r.xMin + 1f && x < mid - 0.1f && !Chance(x < 82f ? 0.65f : 0.35f))
                        _kit.Block(x, Top + 0.14f, r.yMin + j * r.height / 5f, 1.5f, 0.05f, r.height / 5f, HullPlate.Shade(R(0.7f, 1f)));
            }

            // The torn end: bent frames and hanging plates, clear of the way in.
            foreach (float y in new[] { r.yMin + 0.2f, r.yMin + 2.6f, r.yMax - 0.4f, r.yMax - 2.6f })
            {
                float bend = R(-0.5f, 0.5f);
                Vector3 a = V(r.xMin, 2.9f, y), b = V(r.xMin - R(0.4f, 0.9f), 4.2f, y + bend), c = V(b.x - R(0.1f, 0.8f), R(5f, 6.2f), y + bend * 1.8f);
                _kit.Beam(a, b, 0.14f, HullInside);
                _kit.Beam(b, c, 0.12f, HullInside);
                _kit.Sheet(a, V(a.x, 2.9f, y + 0.9f), V(b.x, 4.2f, y + bend + 0.9f), b, HullPlate);
            }

            // Bridge, funnel and mast stand off-centre, high above the fighting. The ship has only one.
            _kit.Mirror = false;
            _kit.At = Matrix4x4.TRS(V(96f, Top + 0.1f, 74f), Quaternion.Euler(4f, 0f, -3f), Vector3.one);
            Skin white = new Skin(SurfaceKind.Steel, 0.30f, 0.30f, 0.27f, 0.3f);
            _kit.Block(-3.2f, 0f, -3.4f, 6.4f, 2.6f, 6.8f, white);
            _kit.Block(-2.4f, 2.6f, -2.8f, 5f, 2.4f, 5.6f, white.Shade(0.9f));
            _kit.Block(-3f, 5f, -4.2f, 5.8f, 0.15f, 8.4f, white.Shade(0.7f));
            for (int i = 0; i < 5; i++) _kit.Box(V(-2.42f, 4.1f, -2f + i), V(0.05f, 0.8f, 0.75f), Glass);
            for (int i = 0; i < 4; i++) foreach (float s in new[] { -3.42f, 3.42f }) _kit.Tube(V(-2.3f + i * 1.5f, 1.5f, s * 0.99f), V(-2.3f + i * 1.5f, 1.5f, s * 1.005f), 0.24f, 0.24f, 10, Glass);
            _kit.Tube(V(1.2f, 5f, 0f), V(1.7f, 10f, 0f), 1.15f, 1.05f, 18, new Skin(SurfaceKind.Steel, 0.16f, 0.05f, 0.035f, 0.3f));
            _kit.Tube(V(1.6f, 9.2f, 0f), V(1.72f, 10.1f, 0f), 1.1f, 1.08f, 18, Burnt, false);
            _kit.Tube(V(-2f, 5f, 0f), V(-3.4f, 13f, 0.8f), 0.14f, 0.06f, 8, Iron);
            _kit.Tube(V(-3f, 10.4f, -1.4f), V(-3.05f, 10.6f, 2.7f), 0.05f, 0.05f, 6, Iron);
            _kit.Tube(V(-3.4f, 13f, 0.8f), V(-17f, 1.6f, 3f), 0.015f, 0.015f, 3, Iron, false);
            _kit.Tube(V(-3.4f, 13f, 0.8f), V(1.7f, 9.8f, 0f), 0.015f, 0.015f, 3, Iron, false);
            _kit.At = Matrix4x4.identity;
            _kit.Mirror = true;
        }
    }
}
