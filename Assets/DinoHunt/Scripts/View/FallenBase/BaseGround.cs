using System.Collections.Generic;
using DinoHunt.Arena;
using UnityEngine;
using UnityEngine.Rendering;

namespace DinoHunt.View
{
    /// <summary>The sea's surface, and the stains and tracks lying on the land.</summary>
    public static class BaseGround
    {
        public static void Sea(Transform parent, bool high)
        {
            float fine = high ? 0.75f : 1.5f;
            List<float> xs = Steps(FallenBaseMap.Middle, 100f, fine * 1.5f, 700f), right = new List<float>();
            foreach (float x in xs) right.Add(x);
            for (int i = xs.Count - 1; i > 0; i--) right.Insert(0, FallenBaseMap.Width - xs[i]);
            List<float> ys = Steps(65.5f, 45f, fine, 1400f);

            var p = new List<Vector3>();
            var c = new List<Color>();
            var t = new List<int>();
            foreach (float y in ys)
                foreach (float x in right)
                {
                    p.Add(FallenBaseMap.ToWorld(x, y, FallenBaseMap.SeaLevel));
                    float depth = FallenBaseMap.SeaLevel - BaseTerrain.Height(x, y);
                    c.Add(new Color(Mathf.Clamp01(depth / 8f), 0f, 0f, 1f));
                }
            int w = right.Count;
            for (int j = 0; j + 1 < ys.Count; j++)
                for (int i = 0; i + 1 < w; i++)
                {
                    int a = j * w + i;
                    if (c[a].r + c[a + 1].r + c[a + w].r + c[a + w + 1].r <= 0f && ys[j] < 72f && j + 2 < ys.Count && c[a + w * 2].r <= 0f) continue; // dry land
                    t.AddRange(new[] { a, a + w, a + 1, a + 1, a + w, a + w + 1 });
                }
            var mesh = new Mesh { name = "Sea", indexFormat = p.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(p);
            mesh.SetColors(c);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds();
            MeshKit.Show(mesh, parent, BaseMaterials.Make("FallenBase/BaseSea"), ShadowCastingMode.Off);
        }

        /// <summary>Even steps for a while, then growing ones out to the horizon.</summary>
        private static List<float> Steps(float from, float even, float step, float end)
        {
            var list = new List<float>();
            float at = from;
            while (at < end)
            {
                list.Add(at);
                if (at > from + even) step *= 1.35f;
                at += step;
            }
            list.Add(end);
            return list;
        }

        // ---- stains ----

        private sealed class Stains
        {
            public readonly List<Vector3> P = new List<Vector3>();
            public readonly List<Vector2> U = new List<Vector2>();
            public readonly List<Color> C = new List<Color>();
            public readonly List<int> T = new List<int>();

            public void Point(float x, float y, float u, float v, Color c)
            {
                P.Add(FallenBaseMap.ToWorld(x, y, BaseTerrain.Height(x, y) + 0.025f));
                U.Add(new Vector2(u, v));
                C.Add(c);
            }

            public void Blot(Vector2 centre, float width, float depth, float yaw, Color c)
            {
                const int N = 10;
                for (int half = 0; half < 2; half++)
                {
                    int first = P.Count;
                    float cos = Mathf.Cos(yaw), sin = Mathf.Sin(yaw);
                    for (int j = 0; j <= N; j++)
                        for (int i = 0; i <= N; i++)
                        {
                            float u = i * 2f / N - 1f, v = j * 2f / N - 1f, a = u * width, b = v * depth;
                            float x = centre.x + a * cos - b * sin, y = centre.y + a * sin + b * cos;
                            Point(half == 0 ? x : FallenBaseMap.Width - x, y, u, v, c);
                        }
                    Stitch(first, N + 1, N + 1);
                }
            }

            public void Trail(Vector2[] line, float width, Color c)
            {
                for (int half = 0; half < 2; half++)
                {
                    int first = P.Count, rows = 0;
                    const int Per = 12;
                    for (int s = 0; s + 1 < line.Length; s++)
                        for (int k = 0; k <= Per; k++)
                        {
                            if (k == Per && s + 2 < line.Length) continue;
                            Vector2 before = line[Mathf.Max(0, s - 1)], a = line[s], b = line[s + 1], after = line[Mathf.Min(line.Length - 1, s + 2)];
                            float t = k / (float)Per;
                            Vector2 p = Curve(before, a, b, after, t), d = (Curve(before, a, b, after, t + 0.02f) - p).normalized, n = new Vector2(-d.y, d.x);
                            float along = (s + t) / (line.Length - 1f), end = Mathf.Abs(along * 2f - 1f);
                            for (int i = 0; i <= 2; i++)
                            {
                                Vector2 q = p + n * (i - 1) * width;
                                Point(half == 0 ? q.x : FallenBaseMap.Width - q.x, q.y, i - 1, Mathf.Max(0f, end - 0.85f) / 0.15f, c);
                            }
                            rows++;
                        }
                    Stitch(first, rows, 3);
                }
            }

            private static Vector2 Curve(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float t) =>
                0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t * t + (3f * b - a - 3f * c + d) * t * t * t);

            private void Stitch(int first, int rows, int columns)
            {
                for (int j = 0; j + 1 < rows; j++)
                    for (int i = 0; i + 1 < columns; i++)
                    {
                        int a = first + j * columns + i, b = a + columns;
                        bool up = Vector3.Cross(P[b] - P[a], P[a + 1] - P[a]).y > 0f;
                        T.AddRange(up ? new[] { a, b, a + 1, a + 1, b, b + 1 } : new[] { a, a + 1, b, a + 1, b + 1, b });
                    }
            }
        }

        private static Vector2 At(float x, float y) => new Vector2(x, y);

        public static void Marks(Transform parent)
        {
            var s = new Stains();
            Color soot = new Color(0.10f, 0.09f, 0.085f, 0.95f), oil = new Color(0.16f, 0.15f, 0.15f, 0.85f);
            Color dragged = new Color(0.5f, 0.42f, 0.36f, 0.75f), blood = new Color(0.42f, 0.13f, 0.09f, 0.8f), tyre = new Color(0.35f, 0.35f, 0.35f, 0.7f);

            foreach (Vector4 b in new[] { new Vector4(66f, 39.5f, 6.5f, 4.5f), new Vector4(55f, 46f, 7f, 4.5f), new Vector4(30f, 47.5f, 5.5f, 3.4f), new Vector4(71f, 47f, 4f, 3f), new Vector4(40f, 50f, 2.6f, 2.2f), new Vector4(60f, 28f, 3.4f, 3f), new Vector4(47f, 35.5f, 3f, 2f) })
                s.Blot(At(b.x, b.y), b.z, b.w, b.x, soot);
            foreach (Vector4 b in new[] { new Vector4(33f, 39.8f, 3.6f, 2.2f), new Vector4(52f, 20.5f, 1.8f, 1.2f), new Vector4(62f, 14f, 1.4f, 1.7f), new Vector4(20f, 46f, 1.5f, 1f) })
                s.Blot(At(b.x, b.y), b.z, b.w, b.y, oil);

            // Something heavy was dragged towards the nest, more than once. The trails give out inside the crater.
            s.Trail(new[] { At(47f, 40.4f), At(56f, 41.9f), At(64f, 42.2f), At(72f, 44.2f), At(79f, 43.6f) }, 0.36f, dragged);
            s.Trail(new[] { At(64f, 65f), At(69f, 62.4f), At(75.5f, 58.4f), At(80f, 53f), At(84.5f, 50.4f) }, 0.32f, dragged);
            s.Trail(new[] { At(51f, 13f), At(56f, 16f), At(62f, 19f), At(69f, 19.4f), At(76f, 24f), At(80.5f, 33f) }, 0.3f, dragged);
            s.Trail(new[] { At(74f, 44.1f), At(77f, 43.8f), At(79.6f, 43.4f) }, 0.2f, blood);
            s.Blot(At(51f, 12.8f), 1.1f, 0.8f, 0.4f, blood);
            s.Blot(At(69f, 42.6f), 0.8f, 0.5f, 0f, blood);
            foreach (float o in new[] { -0.95f, 0.95f })
                s.Trail(new[] { At(8f, 41f + o), At(18f, 40.6f + o), At(23f, 45.5f + o), At(26.5f, 48f + o) }, 0.16f, tyre);

            // Claw marks: three grooves side by side, by the lairs and the doors.
            foreach (Vector3 c in new[] { new Vector3(76.6f, 42f, 0.5f), new Vector3(79f, 50f, 1.4f), new Vector3(68.4f, 19.8f, 0f), new Vector3(43.6f, 20.5f, 0.3f), new Vector3(52f, 34f, 1.5f), new Vector3(60f, 26f, 0.8f), new Vector3(50f, 15.6f, 1.2f), new Vector3(40.6f, 14f, 0f), new Vector3(83.6f, 39f, 0.9f), new Vector3(74f, 45f, 0.1f) })
                for (int k = -1; k <= 1; k++)
                {
                    Vector2 d = At(Mathf.Cos(c.z), Mathf.Sin(c.z)), n = At(-d.y, d.x), m = At(c.x, c.y) + n * k * 0.17f;
                    s.Trail(new[] { m - d * (0.65f - 0.12f * Mathf.Abs(k)), m + n * 0.05f, m + d * (0.6f - 0.1f * Mathf.Abs(k)) + n * 0.14f }, 0.045f, new Color(0.06f, 0.05f, 0.045f, 1f));
                }

            var mesh = new Mesh { name = "Marks" };
            mesh.SetVertices(s.P);
            mesh.SetUVs(0, s.U);
            mesh.SetColors(s.C);
            mesh.SetTriangles(s.T, 0);
            mesh.RecalculateBounds();
            MeshKit.Show(mesh, parent, BaseMaterials.Make("FallenBase/BaseDecal"), ShadowCastingMode.Off);
        }
    }
}
