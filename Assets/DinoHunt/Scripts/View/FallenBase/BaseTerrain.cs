using System;
using System.Collections.Generic;
using DinoHunt.Arena;
using UnityEngine;
using UnityEngine.Rendering;

namespace DinoHunt.View
{
    /// <summary>
    /// The ground of the fallen base as meshes that follow FallenBaseMap.HeightAt: crater, trench, dunes
    /// and beach. Only for looking at; units walk on a flat collider and are drawn at this height.
    /// </summary>
    public static class BaseTerrain
    {
        private sealed class Part
        {
            public readonly Dictionary<int, int> Index = new Dictionary<int, int>();
            public readonly List<Vector3> Positions = new List<Vector3>();
            public readonly List<Vector3> Normals = new List<Vector3>();
            public readonly List<Color> Colors = new List<Color>();
            public readonly List<Vector2> Uvs = new List<Vector2>();
            public readonly List<Vector2> Surfaces = new List<Vector2>();
            public readonly List<int> Triangles = new List<int>();
        }

        public static void Build(Transform parent, Material material)
        {
            List<float> xs = Lines(-60f, 240f, (0f, 180f, 0.5f)), ys = Lines(-50f, 130f, (5f, 80f, 0.5f), (55.5f, 62f, 0.25f));
            var parts = new Dictionary<SurfaceKind, Part>();

            for (int j = 0; j + 1 < ys.Count; j++)
                for (int i = 0; i + 1 < xs.Count; i++)
                {
                    SurfaceKind kind = KindAt((xs[i] + xs[i + 1]) * 0.5f, (ys[j] + ys[j + 1]) * 0.5f);
                    if (!parts.TryGetValue(kind, out Part part)) parts[kind] = part = new Part();
                    int a = Vertex(part, kind, xs, ys, i, j), b = Vertex(part, kind, xs, ys, i, j + 1);
                    int c = Vertex(part, kind, xs, ys, i + 1, j + 1), d = Vertex(part, kind, xs, ys, i + 1, j);
                    // Split along the same diagonal on both halves of the map.
                    bool left = xs[i] < FallenBaseMap.Middle;
                    if (left) Add(part, a, b, c, a, c, d); else Add(part, a, b, d, b, c, d);
                }

            foreach (KeyValuePair<SurfaceKind, Part> pair in parts)
            {
                Part t = pair.Value;
                var mesh = new Mesh { name = "Ground " + pair.Key, indexFormat = t.Positions.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.SetVertices(t.Positions);
                mesh.SetNormals(t.Normals);
                mesh.SetColors(t.Colors);
                mesh.SetUVs(0, t.Uvs);
                mesh.SetUVs(1, t.Surfaces);
                mesh.SetTriangles(t.Triangles, 0);
                mesh.UploadMeshData(true);

                var go = new GameObject(mesh.name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = material;
                go.AddComponent<OwnsMesh>().Mesh = mesh;
            }
        }

        private static void Add(Part p, params int[] corners) => p.Triangles.AddRange(corners);

        /// <summary>Grid lines: every 5 metres, finer inside the ranges given, mirrored about their middle.</summary>
        private static List<float> Lines(float from, float to, params (float from, float to, float step)[] fine)
        {
            var set = new SortedSet<float>();
            for (float v = from; v <= to; v += 5f) set.Add(v);
            foreach (var f in fine)
                for (int k = 0; f.from + k * f.step <= f.to + 1e-3f; k++) set.Add(f.from + k * f.step);
            return new List<float>(set);
        }

        private static int Vertex(Part part, SurfaceKind kind, List<float> xs, List<float> ys, int i, int j)
        {
            int key = j * xs.Count + i;
            if (part.Index.TryGetValue(key, out int at)) return at;

            float x = xs[i], y = ys[j], h = Height(x, y);
            const float E = 0.25f;
            var normal = new Vector3(Height(x - E, y) - Height(x + E, y), 2f * E, Height(x, y - E) - Height(x, y + E)).normalized;
            Color c = ColorAt(kind, x, y);
            c.a = BaseDaylight.At(new Vector3(x, h + 0.1f, y));

            part.Positions.Add(FallenBaseMap.ToWorld(x, y, h));
            part.Normals.Add(normal);
            part.Colors.Add(c);
            part.Uvs.Add(new Vector2(x, y));
            part.Surfaces.Add(new Vector2((int)kind, kind == SurfaceKind.Concrete ? 0.3f : 0.12f));
            return part.Index[key] = part.Positions.Count - 1;
        }

        /// <summary>The map's height inside the play area; low hills and a seabed beyond it.</summary>
        public static float Height(float x, float y)
        {
            float cx = Mathf.Clamp(x, 0f, FallenBaseMap.Width), cy = Mathf.Clamp(y, FallenBaseMap.FenceY, FallenBaseMap.SeaLimitY);
            float h = FallenBaseMap.HeightAt(cx, cy);
            float inland = Mathf.Max(0f, FallenBaseMap.FenceY - y);
            float aside = Mathf.Max(0f, Mathf.Max(-x, x - FallenBaseMap.Width));
            float seaward = Mathf.Max(0f, y - FallenBaseMap.SeaLimitY);
            float land = 1f - Mathf.Clamp01((y - 55f) / 18f);
            h += (inland + aside * land) * 0.07f * (0.6f + 0.8f * Mathf.PerlinNoise(x * 0.05f + 9f, y * 0.05f + 4f));
            return h - seaward * 0.12f;
        }

        /// <summary>Under one of the base's roofs, where the ground is a concrete floor.</summary>
        public static bool IsFloor(float x, float y)
        {
            var p = new Vector2(x > FallenBaseMap.Middle ? FallenBaseMap.Width - x : x, y);
            return FallenBaseMap.Barracks1.Contains(p) || FallenBaseMap.Barracks2.Contains(p) || FallenBaseMap.Hangar.Contains(p) || FallenBaseMap.Tower.Contains(p);
        }

        private static float Noise(float x, float y, float scale) => Mathf.PerlinNoise(x * scale + 100f, y * scale + 100f);

        public static SurfaceKind KindAt(float x, float y)
        {
            if (IsFloor(x, y)) return SurfaceKind.Concrete;
            float mx = x > FallenBaseMap.Middle ? FallenBaseMap.Width - x : x;
            Rect r = FallenBaseMap.Runway;
            float ragged = (Noise(mx, y, 0.35f) - 0.5f) * 2.2f;
            bool onRunway = y > r.yMin + ragged * 0.4f && y < r.yMax + ragged * 0.4f && x > -30f && x < FallenBaseMap.Width + 30f;
            return onRunway && Vector2.Distance(new Vector2(mx, y), FallenBaseMap.Nest) > FallenBaseMap.CraterRadius + 0.6f + ragged ? SurfaceKind.Asphalt : SurfaceKind.Earth;
        }

        private static readonly Color Asphalt = new Color(0.115f, 0.12f, 0.125f), Mud = new Color(0.115f, 0.085f, 0.055f), Grass = new Color(0.085f, 0.105f, 0.04f);
        private static readonly Color Sand = new Color(0.42f, 0.34f, 0.22f), WetSand = new Color(0.17f, 0.135f, 0.09f), Scorched = new Color(0.062f, 0.053f, 0.045f);

        private static Color ColorAt(SurfaceKind kind, float x, float y)
        {
            float mx = x > FallenBaseMap.Middle ? FallenBaseMap.Width - x : x;
            float n = Noise(mx, y, 0.12f), fine = Noise(mx, y, 0.6f);
            if (kind == SurfaceKind.Concrete) return new Color(0.15f, 0.145f, 0.135f) * (0.8f + 0.4f * fine);
            float crater = 1f - Mathf.Clamp01((Vector2.Distance(new Vector2(mx, y), FallenBaseMap.Nest) - 14f - n * 6f) / 7f);
            if (kind == SurfaceKind.Asphalt) return Color.Lerp(Asphalt * (0.8f + 0.4f * n), Scorched, crater * 0.8f);

            Color land = Color.Lerp(Mud, Grass, Mathf.Clamp01((n - 0.32f) * 3f + (fine - 0.5f)));
            float beach = Mathf.Clamp01((y - 60.5f + (fine - 0.5f) * 3f) / 3.5f);
            Color shore = Color.Lerp(Sand * (0.85f + 0.3f * fine), WetSand, Mathf.Clamp01((y - 70.5f + n * 2f) / 3f));
            Color c = Color.Lerp(land, shore, beach);
            c = Color.Lerp(c, Color.Lerp(Mud, Scorched, 0.45f + 0.5f * fine), crater);
            float depth = Mathf.Clamp01((-FallenBaseMap.HeightAt(x, Mathf.Clamp(y, 5f, 62f)) - 0.5f) * 1.6f);
            return y < 62f && crater < 0.5f ? Color.Lerp(c, Mud * 0.75f, depth) : c;
        }
    }
}
