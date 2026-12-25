using UnityEngine;

namespace DinoHunt.View
{
    /// <summary>
    /// The one texture behind every surface of the fallen base, made in code at startup. Four tiling
    /// channels: broad blotches, fine grain, a crack network, and vertical streaks.
    /// </summary>
    public static class SurfaceNoise
    {
        private const int Size = 256;
        private static Texture2D _texture, _slopes;

        public static Texture2D Texture => _texture != null ? _texture : _texture = Make();

        /// <summary>How the broad blotches (rg) and the grain (ba) rise along x and y, for lighting.</summary>
        public static Texture2D Slopes { get { if (_slopes == null) _texture = Make(); return _slopes; } }

        private static Texture2D Make()
        {
            var pixels = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float u = x / (float)Size, v = y / (float)Size;
                    float broad = 0.5f * Value(u, v, 6, 1) + 0.27f * Value(u, v, 13, 2) + 0.15f * Value(u, v, 29, 3) + 0.08f * Value(u, v, 61, 4);
                    float grain = 0.4f * Value(u, v, 64, 5) + 0.6f * Hash(x, y, 6);
                    float warpU = u + 0.03f * Value(u, v, 9, 8), warpV = v + 0.03f * Value(u, v, 9, 9);
                    float crack = 1f - Mathf.Clamp01(CellEdge(warpU, warpV, 7) * 9f);
                    float streak = 0.6f * Value(u, v, 48, 10, 4) + 0.4f * Value(u, v, 110, 11, 7);
                    pixels[y * Size + x] = new Color(Contrast(broad), grain, crack, Contrast(streak));
                }

            var slopes = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    Color32 l = pixels[y * Size + (x + Size - 1) % Size], r = pixels[y * Size + (x + 1) % Size];
                    Color32 d = pixels[(y + Size - 1) % Size * Size + x], u = pixels[(y + 1) % Size * Size + x];
                    slopes[y * Size + x] = new Color(0.5f + (r.r - l.r) / 90f, 0.5f + (u.r - d.r) / 90f, 0.5f + (r.g - l.g) / 700f, 0.5f + (u.g - d.g) / 700f);
                }
            _slopes = Upload("SurfaceSlopes", slopes);
            return Upload("SurfaceNoise", pixels);
        }

        private static Texture2D Upload(string name, Color32[] pixels)
        {
            var t = new Texture2D(Size, Size, TextureFormat.RGBA32, true, true)
            {
                name = name, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4
            };
            t.SetPixels32(pixels);
            t.Apply(true, true);
            return t;
        }

        private static float Contrast(float v) => Mathf.Clamp01((v - 0.5f) * 1.7f + 0.5f);

        private static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
            }
        }

        /// <summary>Smooth random values on a grid that wraps at the texture's edge.</summary>
        private static float Value(float u, float v, int cells, int seed, int cellsV = 0)
        {
            if (cellsV == 0) cellsV = cells;
            float x = u * cells, y = v * cellsV;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float At(int i, int j) => Hash((i % cells + cells) % cells, (j % cellsV + cellsV) % cellsV, seed);
            return Mathf.Lerp(Mathf.Lerp(At(x0, y0), At(x0 + 1, y0), fx), Mathf.Lerp(At(x0, y0 + 1), At(x0 + 1, y0 + 1), fx), fy);
        }

        /// <summary>Distance to the border between the two nearest random points: thin, connected lines.</summary>
        private static float CellEdge(float u, float v, int cells)
        {
            float x = u * cells, y = v * cells, first = 9f, second = 9f;
            int cx = Mathf.FloorToInt(x), cy = Mathf.FloorToInt(y);
            for (int j = -1; j <= 1; j++)
                for (int i = -1; i <= 1; i++)
                {
                    int gx = cx + i, gy = cy + j, wx = (gx % cells + cells) % cells, wy = (gy % cells + cells) % cells;
                    float dx = gx + Hash(wx, wy, 21) - x, dy = gy + Hash(wx, wy, 22) - y;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d < first) { second = first; first = d; }
                    else if (d < second) second = d;
                }
            return second - first;
        }
    }
}
