using System.Collections.Generic;
using DinoHunt.Arena;
using UnityEngine;
using UnityEngine.Rendering;

namespace DinoHunt.View
{
    /// <summary>Matches the branches in BaseSurface.shader.</summary>
    public enum SurfaceKind { Plain = 0, Concrete = 1, Corrugated = 2, Earth = 3, Asphalt = 4, Steel = 5, Planks = 6, Cloth = 7, Glow = 9 }

    /// <summary>What a face is made of: colour, kind of surface, gloss, and how open it is to the sky.</summary>
    public struct Skin
    {
        public Color Color;
        public SurfaceKind Kind;
        public float Gloss, Sky;

        public Skin(SurfaceKind kind, float r, float g, float b, float gloss = 0.15f, float sky = 1f)
        {
            Kind = kind;
            Color = new Color(r, g, b);
            Gloss = gloss;
            Sky = sky;
        }

        public Skin Shade(float factor) { Skin s = this; s.Color = Color * factor; return s; }
        public Skin Indoors(float sky = 0.12f) { Skin s = this; s.Sky = sky; return s; }
    }

    /// <summary>
    /// Builds the scenery's meshes from simple shapes. Sizes are metres on the map's plan (x, height, y);
    /// the result is in world units. Faces are gathered into tiles of the map, one mesh each, so the
    /// whole level is a few dozen draw calls and off-screen parts are skipped. Purely visual: no colliders.
    /// </summary>
    public sealed class MeshKit
    {
        private const float TileSize = 30f;

        private sealed class Tile
        {
            public readonly List<Vector3> Positions = new List<Vector3>();
            public readonly List<Vector3> Normals = new List<Vector3>();
            public readonly List<Color> Colors = new List<Color>();
            public readonly List<Vector2> Uvs = new List<Vector2>();
            public readonly List<Vector2> Surfaces = new List<Vector2>();
            public readonly List<int> Triangles = new List<int>();
        }

        private readonly Dictionary<Vector2Int, Tile> _tiles = new Dictionary<Vector2Int, Tile>();

        /// <summary>Placement applied to everything added next: local metres to plan metres.</summary>
        public Matrix4x4 At = Matrix4x4.identity;

        /// <summary>Also add the mirror image about the middle of the map, so both teams see the same.</summary>
        public bool Mirror = true;

        public static Matrix4x4 Place(float x, float y, float height = 0f, float yaw = 0f, float pitch = 0f, float roll = 0f) =>
            Matrix4x4.TRS(new Vector3(x, height, y), Quaternion.Euler(pitch, yaw, roll), Vector3.one);

        /// <summary>A flat face through four corners, clockwise as seen from its front. u runs a to b.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Skin skin)
        {
            a = At.MultiplyPoint3x4(a); b = At.MultiplyPoint3x4(b); c = At.MultiplyPoint3x4(c); d = At.MultiplyPoint3x4(d);
            float w = Vector3.Distance(a, b), h = Vector3.Distance(b, c);
            Emit(a, b, c, d, w, h, skin);
            if (Mirror) Emit(Flip(b), Flip(a), Flip(d), Flip(c), w, h, skin);
        }

        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Skin skin) => Quad(a, b, c, c, skin);

        private static Vector3 Flip(Vector3 p) => new Vector3(FallenBaseMap.Width - p.x, p.y, p.z);

        private void Emit(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float w, float h, Skin skin)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-10f) n = Vector3.Cross(c - a, d - a);
            if (n.sqrMagnitude < 1e-10f) return;
            Smooth(a, b, c, d, n, n, n, n, new Vector2(w, h), skin);
        }

        /// <summary>A quad with its own normals, already in plan metres. For round shapes and terrain.</summary>
        private void Smooth(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 na, Vector3 nb, Vector3 nc, Vector3 nd, Vector2 size, Skin skin)
        {
            Tile t = TileAt((a + c) * 0.5f);
            int i = t.Positions.Count;
            Corner(t, a, na, new Vector2(0f, 0f), skin);
            Corner(t, b, nb, new Vector2(size.x, 0f), skin);
            Corner(t, c, nc, size, skin);
            Corner(t, d, nd, new Vector2(0f, size.y), skin);
            t.Triangles.Add(i); t.Triangles.Add(i + 1); t.Triangles.Add(i + 2);
            t.Triangles.Add(i); t.Triangles.Add(i + 2); t.Triangles.Add(i + 3);
        }

        private static void Corner(Tile t, Vector3 p, Vector3 n, Vector2 uv, Skin skin)
        {
            t.Positions.Add(FallenBaseMap.ToWorld(p.x, p.z, p.y));
            t.Normals.Add(n.normalized);
            t.Colors.Add(new Color(skin.Color.r, skin.Color.g, skin.Color.b, skin.Sky));
            t.Uvs.Add(uv);
            t.Surfaces.Add(new Vector2((int)skin.Kind, skin.Gloss));
        }

        private Tile TileAt(Vector3 p)
        {
            var key = new Vector2Int(Mathf.FloorToInt(p.x / TileSize), Mathf.FloorToInt(p.z / TileSize));
            if (!_tiles.TryGetValue(key, out Tile t)) _tiles[key] = t = new Tile();
            return t;
        }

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

        /// <summary>A round bar, pipe or cone from one point to another.</summary>
        public void Tube(Vector3 from, Vector3 to, float r0, float r1, int sides, Skin skin, bool caps = true)
        {
            Vector3 axis = (to - from).normalized;
            Vector3 u = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized, v = Vector3.Cross(axis, u);
            for (int i = 0; i < sides; i++)
            {
                Vector3 d0 = Round(u, v, i, sides), d1 = Round(u, v, i + 1, sides);
                Curved(from + d1 * r0, to + d1 * r1, to + d0 * r1, from + d0 * r0, d1, d1, d0, d0, skin);
                if (!caps) continue;
                Triangle(from, from + d1 * r0, from + d0 * r0, skin);
                Triangle(to, to + d0 * r1, to + d1 * r1, skin);
            }
        }

        private static Vector3 Round(Vector3 u, Vector3 v, int i, int sides)
        {
            float a = i * Mathf.PI * 2f / sides;
            return u * Mathf.Cos(a) + v * Mathf.Sin(a);
        }

        /// <summary>A quad shaded with the normals given, in local metres.</summary>
        public void Curved(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 na, Vector3 nb, Vector3 nc, Vector3 nd, Skin skin)
        {
            var size = new Vector2(Vector3.Distance(a, b), Vector3.Distance(b, c));
            a = At.MultiplyPoint3x4(a); b = At.MultiplyPoint3x4(b); c = At.MultiplyPoint3x4(c); d = At.MultiplyPoint3x4(d);
            na = At.MultiplyVector(na); nb = At.MultiplyVector(nb); nc = At.MultiplyVector(nc); nd = At.MultiplyVector(nd);
            Smooth(a, b, c, d, na, nb, nc, nd, size, skin);
            if (Mirror) Smooth(Flip(d), Flip(c), Flip(b), Flip(a), Turn(nd), Turn(nc), Turn(nb), Turn(na), size, skin);
        }

        private static Vector3 Turn(Vector3 n) => new Vector3(-n.x, n.y, n.z);

        /// <summary>Turn what was gathered into scene objects under one parent.</summary>
        public Transform Finish(string name, Transform parent, Material material, ShadowCastingMode shadows = ShadowCastingMode.On)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            foreach (KeyValuePair<Vector2Int, Tile> pair in _tiles)
            {
                Tile t = pair.Value;
                var mesh = new Mesh { name = $"{name} {pair.Key}" };
                if (t.Positions.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(t.Positions);
                mesh.SetNormals(t.Normals);
                mesh.SetColors(t.Colors);
                mesh.SetUVs(0, t.Uvs);
                mesh.SetUVs(1, t.Surfaces);
                mesh.SetTriangles(t.Triangles, 0);
                mesh.UploadMeshData(true);

                var go = new GameObject(mesh.name);
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = shadows;
                go.AddComponent<OwnsMesh>().Mesh = mesh;
            }
            return root;
        }
    }

    /// <summary>Frees a mesh made in code together with the object showing it; Unity would keep it forever.</summary>
    public sealed class OwnsMesh : MonoBehaviour
    {
        public Mesh Mesh;
        private void OnDestroy() { if (Mesh != null) Destroy(Mesh); }
    }
}
