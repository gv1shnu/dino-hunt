using System;
using System.Collections.Generic;
using DinoHunt.Arena;
using UnityEngine;
using UnityEngine.Rendering;

namespace DinoHunt.View
{
    /// <summary>Matches the branches in BaseSurface.shader.</summary>
    public enum SurfaceKind { Plain = 0, Concrete = 1, Corrugated = 2, Earth = 3, Asphalt = 4, Steel = 5, Planks = 6, Cloth = 7, Glow = 9, Pictured = 10 }

    /// <summary>What a face is made of: colour (linear), kind of surface, and gloss.</summary>
    public struct Skin
    {
        public Color Color;
        public SurfaceKind Kind;
        public float Gloss;

        public Skin(SurfaceKind kind, float r, float g, float b, float gloss = 0.15f)
        {
            Kind = kind;
            Color = new Color(r, g, b);
            Gloss = gloss;
        }

        public Skin Shade(float factor) { Skin s = this; s.Color = Color * factor; return s; }
    }

    /// <summary>
    /// Builds the scenery's meshes from simple shapes. Sizes are metres on the map's plan (x, height, y);
    /// the result is in world units. Faces are gathered into tiles of the map, one mesh each, so the
    /// whole level is a few dozen draw calls and off-screen parts are skipped. Purely visual: no colliders.
    /// </summary>
    public sealed class MeshKit
    {
        private sealed class Tile
        {
            public readonly List<Vector3> Positions = new List<Vector3>();
            public readonly List<Vector3> Normals = new List<Vector3>();
            public readonly List<Color32> Colors = new List<Color32>();
            public readonly List<Vector2> Uvs = new List<Vector2>();
            public readonly List<Vector2> Surfaces = new List<Vector2>();
            public readonly List<int> Triangles = new List<int>();
        }

        private readonly Dictionary<Vector2Int, Tile> _tiles = new Dictionary<Vector2Int, Tile>();
        private readonly float _tileSize;

        public MeshKit(float tileSize = 30f) { _tileSize = tileSize; }

        /// <summary>Placement applied to everything added next: local metres to plan metres.</summary>
        public Matrix4x4 At = Matrix4x4.identity;

        /// <summary>Also add the mirror image about the middle of the map, so both teams see the same.</summary>
        public bool Mirror = true;

        /// <summary>How much daylight a spot gets, 0..1, stored in every corner's alpha. Null = open air.</summary>
        public Func<Vector3, float> SkyAt;

        /// <summary>Longest edge of a flat face before it is split, so daylight can fade across a wall. 0 = never.</summary>
        public float Detail;

        public static Matrix4x4 Place(float x, float y, float height = 0f, float yaw = 0f, float pitch = 0f, float roll = 0f) =>
            Matrix4x4.TRS(new Vector3(x, height, y), Quaternion.Euler(pitch, yaw, roll), Vector3.one);

        // ---- faces ----

        /// <summary>A flat face through four corners, anticlockwise as seen from its front. u runs a to b.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Skin skin)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-10f) n = Vector3.Cross(c - a, d - a);
            if (n.sqrMagnitude < 1e-10f) return;
            Curved(a, b, c, d, n, n, n, n, skin);
        }

        /// <summary>The same face visible from both sides, a finger thick.</summary>
        public void Sheet(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Skin skin)
        {
            Vector3 n = Vector3.Cross(b - a, c - a).normalized * 0.01f;
            Quad(a + n, b + n, c + n, d + n, skin);
            Quad(b - n, a - n, d - n, c - n, skin);
        }

        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Skin skin) => Quad(a, b, c, c, skin);

        /// <summary>A quad shaded with the normals given. The winding follows the normals.</summary>
        public void Curved(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 na, Vector3 nb, Vector3 nc, Vector3 nd, Skin skin)
        {
            float w = Vector3.Distance(a, b), h = Vector3.Distance(b, c);
            int nu = Detail > 0f ? Mathf.Max(1, Mathf.CeilToInt(w / Detail)) : 1, nv = Detail > 0f ? Mathf.Max(1, Mathf.CeilToInt(h / Detail)) : 1;
            if (nu == 1 && nv == 1) { Emit(a, b, c, d, na, nb, nc, nd, Vector2.zero, new Vector2(w, h), skin); return; }

            Vector3 P(float u, float v) => Vector3.Lerp(Vector3.Lerp(a, b, u), Vector3.Lerp(d, c, u), v);
            Vector3 N(float u, float v) => Vector3.Lerp(Vector3.Lerp(na, nb, u), Vector3.Lerp(nd, nc, u), v);
            for (int j = 0; j < nv; j++)
                for (int i = 0; i < nu; i++)
                {
                    float u0 = i / (float)nu, u1 = (i + 1f) / nu, v0 = j / (float)nv, v1 = (j + 1f) / nv;
                    Emit(P(u0, v0), P(u1, v0), P(u1, v1), P(u0, v1), N(u0, v0), N(u1, v0), N(u1, v1), N(u0, v1),
                        new Vector2(u0 * w, v0 * h), new Vector2(u1 * w, v1 * h), skin);
                }
        }

        private void Emit(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 na, Vector3 nb, Vector3 nc, Vector3 nd, Vector2 uv0, Vector2 uv1, Skin skin)
        {
            a = At.MultiplyPoint3x4(a); b = At.MultiplyPoint3x4(b); c = At.MultiplyPoint3x4(c); d = At.MultiplyPoint3x4(d);
            na = At.MultiplyVector(na); nb = At.MultiplyVector(nb); nc = At.MultiplyVector(nc); nd = At.MultiplyVector(nd);
            Add(a, b, c, d, na, nb, nc, nd, uv0, uv1, skin);
            if (Mirror) Add(Flip(a), Flip(b), Flip(c), Flip(d), Turn(na), Turn(nb), Turn(nc), Turn(nd), uv0, uv1, skin);
        }

        private static Vector3 Flip(Vector3 p) => new Vector3(FallenBaseMap.Width - p.x, p.y, p.z);
        private static Vector3 Turn(Vector3 n) => new Vector3(-n.x, n.y, n.z);

        private void Add(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 na, Vector3 nb, Vector3 nc, Vector3 nd, Vector2 uv0, Vector2 uv1, Skin skin)
        {
            Vector3 middle = (a + b + c + d) * 0.25f;
            var key = new Vector2Int(Mathf.FloorToInt(middle.x / _tileSize), Mathf.FloorToInt(middle.z / _tileSize));
            if (!_tiles.TryGetValue(key, out Tile t)) _tiles[key] = t = new Tile();

            int i = t.Positions.Count;
            Corner(t, a, na, middle, uv0, skin);
            Corner(t, b, nb, middle, new Vector2(uv1.x, uv0.y), skin);
            Corner(t, c, nc, middle, uv1, skin);
            Corner(t, d, nd, middle, new Vector2(uv0.x, uv1.y), skin);

            Vector3 face = Vector3.Cross(b - a, c - a) + Vector3.Cross(c - a, d - a);
            bool front = Vector3.Dot(face, na + nb + nc + nd) >= 0f;
            t.Triangles.Add(i); t.Triangles.Add(i + (front ? 1 : 2)); t.Triangles.Add(i + (front ? 2 : 1));
            if (c == d) return;
            t.Triangles.Add(i); t.Triangles.Add(i + (front ? 2 : 3)); t.Triangles.Add(i + (front ? 3 : 2));
        }

        private void Corner(Tile t, Vector3 p, Vector3 n, Vector3 middle, Vector2 uv, Skin skin)
        {
            n.Normalize();
            float sky = SkyAt == null ? 1f : SkyAt(p + n * 0.2f + (middle - p) * 0.05f);
            t.Positions.Add(FallenBaseMap.ToWorld(p.x, p.z, p.y));
            t.Normals.Add(n);
            t.Colors.Add(new Color(skin.Color.r, skin.Color.g, skin.Color.b, sky));
            t.Uvs.Add(uv);
            t.Surfaces.Add(new Vector2((int)skin.Kind, skin.Gloss));
        }

        // ---- shapes ----

        /// <summary>A box by its centre and size.</summary>
        public void Box(Vector3 centre, Vector3 size, Skin skin)
        {
            Vector3 h = size * 0.5f;
            Vector3 P(float x, float y, float z) => centre + new Vector3(x * h.x, y * h.y, z * h.z);
            Quad(P(1, -1, -1), P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), skin);
            Quad(P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), skin);
            Quad(P(-1, -1, -1), P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), skin);
            Quad(P(1, -1, 1), P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), skin);
            Quad(P(1, 1, -1), P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), skin);
            Quad(P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1), skin);
        }

        /// <summary>A box from its lowest corner.</summary>
        public void Block(float x, float height, float y, float w, float h, float d, Skin skin) =>
            Box(new Vector3(x + w * 0.5f, height + h * 0.5f, y + d * 0.5f), new Vector3(w, h, d), skin);

        /// <summary>A square bar between two points.</summary>
        public void Beam(Vector3 from, Vector3 to, float thickness, Skin skin) => Tube(from, to, thickness * 0.7f, thickness * 0.7f, 4, skin, true, true);

        /// <summary>A round bar, pipe or cone from one point to another.</summary>
        public void Tube(Vector3 from, Vector3 to, float r0, float r1, int sides, Skin skin, bool caps = true, bool flat = false)
        {
            Vector3 axis = (to - from).normalized;
            Vector3 u = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized, v = Vector3.Cross(axis, u);
            float shift = flat ? 0.5f : 0f;
            for (int i = 0; i < sides; i++)
            {
                Vector3 d0 = Round(u, v, i + shift, sides), d1 = Round(u, v, i + 1 + shift, sides), mid = d0 + d1;
                if (flat) Curved(from + d0 * r0, from + d1 * r0, to + d1 * r1, to + d0 * r1, mid, mid, mid, mid, skin);
                else Curved(from + d0 * r0, from + d1 * r0, to + d1 * r1, to + d0 * r1, d0, d1, d1, d0, skin);
                if (!caps) continue;
                Curved(from, from + d0 * r0, from + d1 * r0, from + d1 * r0, -axis, -axis, -axis, -axis, skin);
                Curved(to, to + d0 * r1, to + d1 * r1, to + d1 * r1, axis, axis, axis, axis, skin);
            }
        }

        private static Vector3 Round(Vector3 u, Vector3 v, float i, int sides)
        {
            float a = i * Mathf.PI * 2f / sides;
            return u * Mathf.Cos(a) + v * Mathf.Sin(a);
        }

        /// <summary>A convex outline in (x, height) pushed from y0 to y1.</summary>
        public void Prism(Vector2[] outline, float y0, float y1, Skin skin)
        {
            Vector2 centre = Vector2.zero;
            foreach (Vector2 p in outline) centre += p / outline.Length;
            for (int i = 0; i < outline.Length; i++)
            {
                Vector2 p = outline[i], q = outline[(i + 1) % outline.Length], edge = q - p;
                var n = new Vector3(edge.y, -edge.x, 0f);
                if (Vector2.Dot(new Vector2(n.x, n.y), p - centre) < 0f) n = -n;
                var a = new Vector3(p.x, p.y, y0); var b = new Vector3(q.x, q.y, y0);
                var c = new Vector3(q.x, q.y, y1); var d = new Vector3(p.x, p.y, y1);
                Curved(a, b, c, d, n, n, n, n, skin);
                Curved(new Vector3(centre.x, centre.y, y0), a, b, b, Vector3.back, Vector3.back, Vector3.back, Vector3.back, skin);
                Curved(new Vector3(centre.x, centre.y, y1), d, c, c, Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward, skin);
            }
        }

        /// <summary>One ring of a <see cref="Loft"/>: centre, and half its height and width.</summary>
        public struct Ring
        {
            public Vector3 Centre;
            public float Up, Side;
            public Ring(float x, float height, float up, float side) { Centre = new Vector3(x, height, 0f); Up = up; Side = side; }
        }

        /// <summary>
        /// A skin stretched over rings along x: a fuselage, a funnel, a gun barrel. Panels the filter turns
        /// down are left out, and with an inside skin the hollow behind them shows.
        /// </summary>
        public void Loft(Ring[] rings, int sides, Skin outside, Skin? inside = null, Func<int, int, bool> keep = null)
        {
            Vector3 Dir(int s) { float a = s * Mathf.PI * 2f / sides; return new Vector3(0f, Mathf.Sin(a), Mathf.Cos(a)); }
            for (int r = 0; r + 1 < rings.Length; r++)
                for (int s = 0; s < sides; s++)
                {
                    if (keep != null && !keep(r, s)) continue;
                    Vector3 P(Ring g, Vector3 d) => g.Centre + new Vector3(0f, d.y * g.Up, d.z * g.Side);
                    Vector3 d0 = Dir(s), d1 = Dir(s + 1);
                    Vector3 a = P(rings[r], d0), b = P(rings[r + 1], d0), c = P(rings[r + 1], d1), e = P(rings[r], d1);
                    Curved(a, b, c, e, d0, d0, d1, d1, outside);
                    if (inside.HasValue)
                    {
                        Vector3 i0 = d0 * 0.06f, i1 = d1 * 0.06f;
                        Curved(a - i0, b - i0, c - i1, e - i1, -d0, -d0, -d1, -d1, inside.Value);
                    }
                }
        }

        /// <summary>A lump with an uneven surface: boulder, sandbag, heap. Seeded, so both teams get the same one.</summary>
        public void Lump(Vector3 centre, Vector3 radii, float rough, int seed, Skin skin, int around = 9, int up = 5, bool facets = true)
        {
            var points = new Vector3[around + 1, up + 1];
            for (int j = 0; j <= up; j++)
                for (int i = 0; i <= around; i++)
                {
                    float a = i % around * Mathf.PI * 2f / around, e = (j / (float)up - 0.5f) * Mathf.PI;
                    var d = new Vector3(Mathf.Cos(a) * Mathf.Cos(e), Mathf.Sin(e), Mathf.Sin(a) * Mathf.Cos(e));
                    float k = 1f + rough * (Mathf.PerlinNoise(d.x * 1.3f + seed * 7.1f, d.z * 1.3f + d.y * 1.7f + seed * 3.3f) * 2f - 1f);
                    points[i, j] = Vector3.Scale(d, radii) * k;
                }
            for (int j = 0; j < up; j++)
                for (int i = 0; i < around; i++)
                {
                    Vector3 a = points[i, j], b = points[i + 1, j], c = points[i + 1, j + 1], d = points[i, j + 1];
                    Vector3 mid = a + b + c + d;
                    Vector3 n = Vector3.Cross(c - a, d - b);
                    if (Vector3.Dot(n, mid) < 0f) n = -n;
                    if (facets) Curved(centre + a, centre + b, centre + c, centre + d, n, n, n, n, skin);
                    else Curved(centre + a, centre + b, centre + c, centre + d, Out(a, radii), Out(b, radii), Out(c, radii), Out(d, radii), skin);
                }
        }

        private static Vector3 Out(Vector3 p, Vector3 radii) => new Vector3(p.x / (radii.x * radii.x), p.y / (radii.y * radii.y), p.z / (radii.z * radii.z));

        /// <summary>Turn what was gathered into scene objects under one parent.</summary>
        public Transform Finish(string name, Transform parent, Material material, ShadowCastingMode shadows = ShadowCastingMode.On)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            foreach (KeyValuePair<Vector2Int, Tile> pair in _tiles)
            {
                Tile t = pair.Value;
                var mesh = new Mesh { name = $"{name} {pair.Key.x} {pair.Key.y}" };
                if (t.Positions.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(t.Positions);
                mesh.SetNormals(t.Normals);
                mesh.SetColors(t.Colors);
                mesh.SetUVs(0, t.Uvs);
                mesh.SetUVs(1, t.Surfaces);
                mesh.SetTriangles(t.Triangles, 0);
                Show(mesh, root, material, shadows);
            }
            _tiles.Clear();
            return root;
        }

        public static MeshRenderer Show(Mesh mesh, Transform parent, Material material, ShadowCastingMode shadows)
        {
            mesh.UploadMeshData(true);
            var go = new GameObject(mesh.name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = shadows;
            go.AddComponent<OwnsMesh>().Mesh = mesh;
            return renderer;
        }
    }

    /// <summary>Frees a mesh made in code together with the object showing it; Unity would keep it forever.</summary>
    public sealed class OwnsMesh : MonoBehaviour
    {
        public Mesh Mesh;
        private void OnDestroy() { if (Mesh != null) Destroy(Mesh); }
    }
}
