using System.Collections.Generic;
using DinoHunt.Arena;
using UnityEngine;
using UnityEngine.Rendering;

namespace DinoHunt.View
{
    /// <summary>
    /// Grass over the base and the jungle beyond its fence. Every blade and leaf is a small solid shape in
    /// one mesh per tile; the shader bends them. Tall grass grows only off the lanes, so it hides raptors
    /// without swallowing soldiers. The AI's sight ignores it, on both sides alike.
    /// </summary>
    public static class BaseFoliageField
    {
        private sealed class Leaves
        {
            private sealed class Tile
            {
                public readonly List<Vector3> P = new List<Vector3>();
                public readonly List<Vector3> N = new List<Vector3>();
                public readonly List<Color32> C = new List<Color32>();
                public readonly List<Vector2> U = new List<Vector2>();
                public readonly List<Vector2> Card = new List<Vector2>();
                public readonly List<int> T = new List<int>();
            }

            private readonly Dictionary<Vector2Int, Tile> _tiles = new Dictionary<Vector2Int, Tile>();
            private readonly float _size;
            private Tile _tile;
            private Vector3 _root;
            private float _rhythm;
            private bool _flip;

            public Leaves(float size) { _size = size; }

            public void Root(Vector3 root, float rhythm, bool flip)
            {
                _root = root;
                _rhythm = rhythm;
                _flip = flip;
                float x = flip ? FallenBaseMap.Width - root.x : root.x;
                var key = new Vector2Int(Mathf.FloorToInt(x / _size), Mathf.FloorToInt(root.z / _size));
                if (!_tiles.TryGetValue(key, out _tile)) _tiles[key] = _tile = new Tile();
            }

            private int Point(Vector3 p, Vector3 n, Color c, float sway) => Point(p, n, c, sway, new Vector2(0f, -1f));

            private int Point(Vector3 p, Vector3 n, Color c, float sway, Vector2 card)
            {
                float above = Mathf.Max(0f, p.y - _root.y);
                if (_flip) { p.x = FallenBaseMap.Width - p.x; n.x = -n.x; }
                _tile.P.Add(FallenBaseMap.ToWorld(p.x, p.z, p.y));
                _tile.N.Add(n);
                c.a = sway;
                _tile.C.Add(c);
                _tile.U.Add(new Vector2(_rhythm, above * FallenBaseMap.UnitsPerMetre + 0.4f));
                _tile.Card.Add(card);
                return _tile.P.Count - 1;
            }

            /// <summary>A tapering blade that bows over: dark at the foot, pale at the tip.</summary>
            public void Blade(Vector3 foot, Vector3 tip, Vector3 side, float width, Color low, Color high, float sway)
            {
                Vector3 bend = Vector3.Lerp(foot, tip, 0.55f) + Vector3.up * (tip.y - foot.y) * 0.13f;
                Vector3 n = Vector3.Cross(side, tip - foot).normalized;
                Color mid = Color.Lerp(low, high, 0.5f);
                int a = Point(foot - side * width, n, low, 0f), b = Point(foot + side * width, n, low, 0f);
                int c = Point(bend - side * width * 0.75f, n, mid, sway * 0.5f), d = Point(bend + side * width * 0.75f, n, mid, sway * 0.5f);
                int e = Point(tip, n, high, sway);
                _tile.T.AddRange(new[] { a, c, b, b, c, d, c, e, d });
            }

            /// <summary>A pointed leaf folded along its middle.</summary>
            public void Leaf(Vector3 stem, Vector3 tip, Vector3 side, float width, Color c, float sway)
            {
                Vector3 mid = Vector3.Lerp(stem, tip, 0.45f), along = (tip - stem).normalized, n = Vector3.Cross(side, along).normalized;
                Vector3 droop = -n * width * 0.25f;
                int a = Point(stem, n, c * 0.6f, sway * 0.6f), b = Point(mid - side * width + droop, n - side * 0.4f, c * 0.9f, sway * 0.8f);
                int d = Point(mid + side * width + droop, n + side * 0.4f, c * 0.9f, sway * 0.8f), e = Point(tip, n, c * 1.2f, sway);
                _tile.T.AddRange(new[] { a, b, e, a, e, d });
            }

            /// <summary>A twig with leaves down both sides. The shader cuts them out of this folded, drooping card.</summary>
            public void Spray(Vector3 stem, Vector3 tip, Vector3 side, float width, Color c, float sway)
            {
                Vector3 along = tip - stem, n = Vector3.Cross(side, along).normalized;
                if (n.y < 0f) n = -n;
                var at = new int[3, 3];
                for (int i = 0; i < 3; i++)
                    for (int k = 0; k < 3; k++)
                    {
                        float t = i * 0.5f, u = k - 1f;
                        Vector3 p = stem + along * t + side * (u * width) + n * (width * (0.35f * (1f - t) * t * 4f - 0.3f * Mathf.Abs(u))) + Vector3.down * (along.magnitude * 0.18f * t * t);
                        at[i, k] = Point(p, (n + side * u * 0.45f).normalized, c * (0.75f + 0.45f * t), sway * (0.5f + 0.5f * t), new Vector2(u, t));
                    }
                for (int i = 0; i < 2; i++)
                    for (int k = 0; k < 2; k++)
                        _tile.T.AddRange(new[] { at[i, k], at[i + 1, k], at[i, k + 1], at[i, k + 1], at[i + 1, k], at[i + 1, k + 1] });
            }

            public void Finish(string name, Transform parent, Material material, ShadowCastingMode shadows, float hideBeyond)
            {
                var root = new GameObject(name).transform;
                root.SetParent(parent, false);
                foreach (KeyValuePair<Vector2Int, Tile> pair in _tiles)
                {
                    Tile t = pair.Value;
                    var mesh = new Mesh { name = $"{name} {pair.Key.x} {pair.Key.y}" };
                    if (t.P.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                    mesh.SetVertices(t.P);
                    mesh.SetNormals(t.N);
                    mesh.SetColors(t.C);
                    mesh.SetUVs(0, t.U);
                    mesh.SetUVs(1, t.Card);
                    mesh.SetTriangles(t.T, 0);
                    mesh.RecalculateBounds();
                    Bounds b = mesh.bounds;
                    b.Expand(3f); // room to swing
                    mesh.bounds = b;
                    MeshKit.Show(mesh, root, material, shadows);
                }
                if (hideBeyond > 0f) root.gameObject.AddComponent<HideFarTiles>().Distance = hideBeyond;
            }
        }

        public static void Build(Transform parent, List<ArenaBox> boxes, bool high)
        {
            Grass(parent, boxes, high);
            Jungle(parent, high);
        }

        // ---- grass ----

        private static void Grass(Transform parent, List<ArenaBox> boxes, bool high)
        {
            float reach = high ? 260f : 84f; // units
            var random = new System.Random(77);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);

            var solid = new List<ArenaBox>();
            foreach (ArenaBox b in boxes)
                if (!b.IsOverhead && b.Kind != ArenaBoxKind.Barrier && b.Center.x <= 0f) solid.Add(b);

            var leaves = new Leaves(15f);
            int tufts = high ? 30000 : 9000;
            for (int i = 0; i < tufts; i++)
            {
                float x = R(0.4f, FallenBaseMap.Middle), y = R(5.2f, 67f);
                float tall = GrassHeight(x, y);
                if (tall <= 0f) continue;
                Vector3 world = FallenBaseMap.ToWorld(x, y);
                bool inside = false;
                foreach (ArenaBox b in solid)
                    if (b.DistanceXZ(world) < 0.15f) { inside = true; break; }
                if (inside) continue;

                var foot = new Vector3(x, BaseTerrain.Height(x, y) - 0.03f, y);
                bool dune = y > 61f;
                float dry = Mathf.PerlinNoise(x * 0.09f + 40f, y * 0.09f);
                Color low = dune ? new Color(0.10f, 0.09f, 0.045f) : Color.Lerp(new Color(0.018f, 0.030f, 0.010f), new Color(0.05f, 0.042f, 0.018f), dry);
                Color tip = dune ? new Color(0.36f, 0.31f, 0.17f) : Color.Lerp(new Color(0.11f, 0.17f, 0.045f), new Color(0.30f, 0.25f, 0.11f), dry);
                int blades = high ? 7 : 5;
                float rhythm = R(0f, 1f), bulk = high ? 1f : 1.5f; // fewer, wider blades on the web
                for (int k = 0; k < blades; k++)
                {
                    float a = R(0f, 6.283f), spread = R(0f, 0.22f), h = tall * R(0.6f, 1.15f), lean = h * R(0.1f, 0.45f);
                    var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Vector3 from = foot + dir * spread, to = from + dir * lean + Vector3.up * h;
                    float turn = R(0f, 6.283f), sway = Mathf.Clamp01(h * 0.55f);
                    var side = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn));
                    float width = Mathf.Lerp(0.008f, 0.017f, h) * bulk, shade = R(0.75f, 1.2f);
                    foreach (bool flip in new[] { false, true })
                    {
                        leaves.Root(foot, rhythm, flip);
                        leaves.Blade(from, to, side, width, low * shade, tip * shade, sway);
                    }
                }
            }
            Material m = BaseMaterials.Make("FallenBase/BaseFoliage");
            m.SetFloat("_FadeStart", reach * 0.75f);
            m.SetFloat("_FadeEnd", reach);
            leaves.Finish("Grass", parent, m, high ? ShadowCastingMode.On : ShadowCastingMode.Off, reach + 24f);
        }

        /// <summary>How high grass stands at a spot, metres. 0 = none.</summary>
        private static float GrassHeight(float x, float y)
        {
            if (BaseTerrain.IsFloor(x, y)) return 0f;
            float clump = Mathf.PerlinNoise(x * 0.17f + 11f, y * 0.17f + 5f), fine = Mathf.PerlinNoise(x * 0.8f, y * 0.8f + 70f);
            if (BaseTerrain.KindAt(x, y) == SurfaceKind.Asphalt) return fine > 0.72f && clump > 0.5f ? 0.16f : 0f; // through the cracks
            if (Vector2.Distance(new Vector2(x, y), FallenBaseMap.Nest) < FallenBaseMap.CraterRadius + 1.2f + clump * 3f) return 0f;
            if (y < 62f && FallenBaseMap.HeightAt(x, y) < -0.12f) return 0f;
            if (y > 61f) return clump > 0.52f && fine > 0.35f ? Mathf.Lerp(0.75f, 0.3f, (y - 61f) / 6f) : 0f;
            if (clump + (fine - 0.5f) * 0.4f < 0.3f) return 0f;

            float lane = Mathf.Clamp01((LaneDistance(x, y) - 1.6f) / 1.8f);
            float camp = Mathf.Clamp01((x - 19f) / 3f);
            float thick = Mathf.Clamp01((clump - 0.44f) * 5f);
            return Mathf.Lerp(0.22f + 0.2f * fine, 1.35f, thick * lane * camp);
        }

        private static Vector3[][] _lanes;

        private static float LaneDistance(float x, float y)
        {
            _lanes ??= FallenBaseMap.MakePoints().Lanes;
            var p = new Vector2(x, y);
            float best = 99f;
            foreach (Vector3[] lane in _lanes)
                for (int i = 1; i < lane.Length; i++)
                {
                    Vector2 a = FallenBaseMap.ToPlan(lane[i - 1]), ab = FallenBaseMap.ToPlan(lane[i]) - a;
                    best = Mathf.Min(best, Vector2.Distance(p, a + ab * Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude)));
                }
            return best;
        }

        // ---- jungle ----

        private static void Jungle(Transform parent, bool high)
        {
            var random = new System.Random(909);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            var leaves = new Leaves(40f);
            var trunks = new MeshKit(40f);
            var bark = new Skin(SurfaceKind.Concrete, 0.055f, 0.045f, 0.035f);

            // A wall of undergrowth just outside the wire, then trees that get taller further in.
            int bushes = high ? 520 : 240, trees = high ? 150 : 90;
            for (int i = 0; i < bushes; i++)
            {
                Vector2 p = Outside(R, 0.8f, 9f);
                Bush(p, R(1.6f, 4.2f), high ? 26 : 16);
            }
            for (int i = 0; i < trees; i++)
            {
                Vector2 p = Outside(R, 3f, 40f);
                float deep = Mathf.Clamp01(Mathf.Max(FallenBaseMap.FenceY - p.y, -p.x) / 30f);
                if (R(0f, 1f) < 0.35f) Palm(p, R(6f, 10f)); else Tree(p, R(8f, 12f) + deep * 7f);
            }

            void Bush(Vector2 p, float size, int count)
            {
                var foot = new Vector3(p.x, BaseTerrain.Height(p.x, p.y), p.y);
                Color c = Color.Lerp(new Color(0.020f, 0.040f, 0.014f), new Color(0.055f, 0.075f, 0.022f), R(0f, 1f));
                float rhythm = R(0f, 1f);
                for (int k = 0; k < count; k++)
                {
                    float a = R(0f, 6.283f), up = R(0.35f, 1f);
                    var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Vector3 stem = foot + dir * R(0f, size * 0.3f) + Vector3.up * size * R(0f, 0.45f);
                    Vector3 tip = stem + (dir * R(0.5f, 1f) + Vector3.up * up) * size * 0.5f;
                    Both(foot, rhythm, () => leaves.Spray(stem, tip, Vector3.Cross(dir, Vector3.up), size * R(0.13f, 0.2f), c * R(0.7f, 1.3f), 0.35f));
                }
            }

            void Tree(Vector2 p, float height)
            {
                var foot = new Vector3(p.x, BaseTerrain.Height(p.x, p.y) - 0.2f, p.y);
                Vector3 top = foot + new Vector3(R(-1f, 1f), height, R(-1f, 1f));
                trunks.Tube(foot, Vector3.Lerp(foot, top, 0.5f), 0.34f, 0.22f, 7, bark, false);
                trunks.Tube(Vector3.Lerp(foot, top, 0.5f), top, 0.22f, 0.08f, 7, bark, false);
                Color c = Color.Lerp(new Color(0.014f, 0.030f, 0.012f), new Color(0.045f, 0.060f, 0.020f), R(0f, 1f));
                float rhythm = R(0f, 1f), crown = height * R(0.24f, 0.33f);
                int clusters = high ? 7 : 4, count = high ? 34 : 22;
                for (int k = 0; k < clusters; k++)
                {
                    Vector3 centre = Vector3.Lerp(foot, top, R(0.62f, 1f)) + new Vector3(R(-1f, 1f), R(-0.2f, 0.3f), R(-1f, 1f)) * crown * 0.8f;
                    trunks.Tube(Vector3.Lerp(foot, top, 0.6f), centre, 0.09f, 0.03f, 5, bark, false);
                    for (int m = 0; m < count; m++)
                    {
                        Vector3 d = new Vector3(R(-1f, 1f), R(-0.5f, 1f), R(-1f, 1f)).normalized;
                        Vector3 stem = centre + Vector3.Scale(d, new Vector3(crown, crown * 0.6f, crown)) * R(0.25f, 0.8f);
                        Vector3 tip = stem + (d + Vector3.down * 0.25f).normalized * R(1.3f, 2.3f);
                        Both(foot, rhythm + k * 0.13f, () => leaves.Spray(stem, tip, Vector3.Cross(d, Vector3.up).normalized, R(0.5f, 0.85f), c * R(0.6f, 1.35f) * (0.7f + 0.5f * Mathf.Max(0f, d.y)), 0.5f));
                    }
                }
            }

            void Palm(Vector2 p, float height)
            {
                var foot = new Vector3(p.x, BaseTerrain.Height(p.x, p.y) - 0.2f, p.y);
                Vector3 lean = new Vector3(R(-1.4f, 1.4f), 0f, R(-1.4f, 0.6f)), at = foot;
                for (int k = 1; k <= 4; k++)
                {
                    float t = k / 4f;
                    Vector3 next = foot + Vector3.up * height * t + lean * t * t;
                    trunks.Tube(at, next, Mathf.Lerp(0.22f, 0.13f, t - 0.25f), Mathf.Lerp(0.22f, 0.13f, t), 7, bark.Shade(1.2f), false);
                    at = next;
                }
                Color c = new Color(0.035f, 0.055f, 0.018f) * R(0.8f, 1.3f);
                float rhythm = R(0f, 1f), turn = R(0f, 6f);
                for (int f = 0; f < 11; f++)
                {
                    float a = turn + f * 0.571f, length = R(2.4f, 3.4f), rise = R(-0.1f, 0.5f);
                    var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Vector3 across = Vector3.Cross(dir, Vector3.up);
                    Vector3 Along(float t) => at + dir * length * t + Vector3.up * (rise * t * 2f - 1.9f * t * t);
                    int leaflets = high ? 9 : 6;
                    for (int k = 1; k <= leaflets; k++)
                    {
                        float t = k / (float)leaflets, l = Mathf.Sin(Mathf.Min(1f, t * 1.15f + 0.12f) * Mathf.PI) * 0.75f + 0.12f;
                        foreach (float s in new[] { -1f, 1f })
                        {
                            Vector3 stem = Along(t - 0.06f), tip = stem + (across * s * 0.9f + dir * 0.6f + Vector3.down * 0.35f) * l;
                            Both(foot, rhythm, () => leaves.Leaf(stem, tip, dir, 0.09f + 0.03f * l, c * R(0.75f, 1.25f), 0.35f + 0.4f * t));
                        }
                    }
                }
            }

            void Both(Vector3 foot, float rhythm, System.Action add)
            {
                foreach (bool flip in new[] { false, true })
                {
                    leaves.Root(foot, rhythm, flip);
                    add();
                }
            }

            leaves.Finish("Jungle", parent, BaseMaterials.Make("FallenBase/BaseFoliage"), high ? ShadowCastingMode.On : ShadowCastingMode.Off, 0f);
            trunks.Finish("Trunks", parent, BaseMaterials.Surface, high ? ShadowCastingMode.On : ShadowCastingMode.Off);
        }

        /// <summary>A spot beyond the fence: behind the inland side, or past the end of the runway.</summary>
        private static Vector2 Outside(System.Func<float, float, float> random, float near, float far)
        {
            float away = near + (far - near) * Mathf.Pow(random(0f, 1f), 1.4f);
            return random(0f, 1f) < 0.66f
                ? new Vector2(random(-14f, FallenBaseMap.Middle), FallenBaseMap.FenceY - away)
                : new Vector2(-away, random(0f, 60f));
        }
    }

    /// <summary>Switches off tiles of grass whose blades have already shrunk away.</summary>
    public sealed class HideFarTiles : MonoBehaviour
    {
        public float Distance;
        private Renderer[] _tiles;
        private int _next;

        private void Start() => _tiles = GetComponentsInChildren<Renderer>();

        private void LateUpdate()
        {
            Camera eye = Camera.main;
            if (eye == null || _tiles.Length == 0) return;
            Vector3 p = eye.transform.position;
            int count = Mathf.Min(_tiles.Length, _tiles.Length / 8 + 1); // all of them every eighth of a second or so
            for (int i = 0; i < count; i++)
            {
                _next = (_next + 1) % _tiles.Length;
                Bounds b = _tiles[_next].bounds;
                b.Expand(new Vector3(0f, 1000f, 0f)); // on the ground plan only
                _tiles[_next].enabled = b.SqrDistance(p) < Distance * Distance;
            }
        }
    }
}
