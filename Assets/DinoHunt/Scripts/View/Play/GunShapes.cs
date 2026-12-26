using System;
using System.Collections.Generic;
using DinoHunt.Arena;
using UnityEngine;
using UnityEngine.Rendering;

namespace DinoHunt.View
{
    /// <summary>
    /// The rifle, the pistol and the egg, built from simple shapes. The same ones lie in the player's own hands
    /// and in the hands of every soldier in the world. x runs along the barrel, height up and y to the left, in
    /// metres from the pistol grip.
    /// </summary>
    public static class GunShapes
    {
        private static readonly Skin Metal = new Skin(SurfaceKind.Plain, 0.020f, 0.023f, 0.029f, 0.34f);
        private static readonly Skin Worn = new Skin(SurfaceKind.Plain, 0.085f, 0.088f, 0.092f, 0.5f);
        private static readonly Skin Polymer = new Skin(SurfaceKind.Plain, 0.034f, 0.037f, 0.042f, 0.3f);
        private static readonly Skin Tan = new Skin(SurfaceKind.Plain, 0.185f, 0.140f, 0.088f, 0.25f);
        private static readonly Skin Dark = new Skin(SurfaceKind.Plain, 0.010f, 0.010f, 0.011f, 0.1f);

        public static readonly Vector3 RifleMuzzle = new Vector3(0f, 0.062f, 0.615f), PistolMuzzle = new Vector3(0f, 0.036f, 0.120f); // z forward

        /// <summary>The place MeshKit puts its middle.</summary>
        public static Matrix4x4 Origin => Matrix4x4.Translate(new Vector3(FallenBaseMap.Nest.x, 0f, FallenBaseMap.Nest.y));

        /// <summary>One moving piece, one unit to the metre, with the barrel along z.</summary>
        public static Transform Part(string name, Transform parent, Material material, ShadowCastingMode shadows, Action<MeshKit> build)
        {
            var part = new GameObject(name).transform;
            part.SetParent(parent, false);
            var kit = new MeshKit(1000f) { Mirror = false, At = Origin };
            build(kit);
            Transform mesh = kit.Finish("Shape", part, material, shadows);
            mesh.localRotation = Quaternion.Euler(0f, -90f, 0f);
            mesh.localScale = Vector3.one / FallenBaseMap.UnitsPerMetre;
            return part;
        }

        // Soldiers share one mesh for each piece, made the first time it is needed and kept.
        private static readonly Dictionary<string, Mesh> Shared = new Dictionary<string, Mesh>();

        /// <summary>A piece for a soldier in the world.</summary>
        public static Transform WorldPart(string name, Transform parent, Action<MeshKit> build, bool shadow = true)
        {
            ShadowCastingMode shadows = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            if (!Shared.TryGetValue(name, out Mesh mesh) || mesh == null)
            {
                Transform first = Part(name, parent, BaseMaterials.Surface, shadows, build);
                var owner = first.GetComponentInChildren<OwnsMesh>();
                Shared[name] = owner.Mesh;
                owner.Mesh = null;
                return first;
            }
            var part = new GameObject(name).transform;
            part.SetParent(parent, false);
            var shape = new GameObject("Shape").transform;
            shape.SetParent(part, false);
            shape.localRotation = Quaternion.Euler(0f, -90f, 0f);
            shape.localScale = Vector3.one / FallenBaseMap.UnitsPerMetre;
            shape.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = shape.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = BaseMaterials.Surface;
            renderer.shadowCastingMode = shadows;
            return part;
        }

        /// <summary>The rifle without its magazine.</summary>
        public static void Rifle(MeshKit k)
        {
            Machined(k, Side(-0.140f, 0.037f, 0.160f, 0.037f, 0.160f, 0.080f, 0.145f, 0.094f, -0.125f, 0.094f, -0.140f, 0.080f), 0.0205f, 0.0075f, Metal);
            Machined(k, Side(-0.130f, 0.000f, 0.030f, -0.004f, 0.030f, 0.034f, -0.140f, 0.034f), 0.0175f, 0.004f, Polymer);
            Machined(k, Side(0.026f, -0.048f, 0.104f, -0.048f, 0.114f, 0.034f, 0.026f, 0.034f), 0.0190f, 0.004f, Polymer);
            Machined(k, Side(-0.098f, -0.112f, -0.052f, -0.118f, -0.014f, 0.002f, -0.070f, 0.002f), 0.0155f, 0.005f, Polymer);
            k.Beam(new Vector3(-0.018f, -0.034f, 0f), new Vector3(0.030f, -0.034f, 0f), 0.006f, Metal);
            k.Beam(new Vector3(-0.018f, -0.034f, 0f), new Vector3(-0.022f, 0f, 0f), 0.006f, Metal);
            k.Beam(new Vector3(0.012f, -0.022f, 0f), new Vector3(0.008f, 0.002f, 0f), 0.006f, Dark);
            k.Box(new Vector3(0.052f, 0.066f, -0.0212f), new Vector3(0.076f, 0.022f, 0.002f), Dark); // where the cases come out
            k.Box(new Vector3(-0.128f, 0.087f, 0f), new Vector3(0.018f, 0.008f, 0.052f), Dark); // charging handle
            foreach (float x in new[] { -0.118f, -0.030f, 0.018f, 0.098f }) // pins through the body
                k.Tube(new Vector3(x, 0.022f, -0.0195f), new Vector3(x, 0.022f, 0.0195f), 0.0042f, 0.0042f, 10, Worn);
            k.Tube(new Vector3(-0.062f, 0.016f, 0.017f), new Vector3(-0.062f, 0.016f, 0.0215f), 0.0065f, 0.0065f, 12, Dark); // safety lever
            k.Beam(new Vector3(-0.062f, 0.016f, 0.021f), new Vector3(-0.038f, 0.020f, 0.021f), 0.005f, Worn);
            k.Box(new Vector3(0.012f, 0.050f, 0.0205f), new Vector3(0.012f, 0.022f, 0.004f), Dark); // bolt catch
            k.Box(new Vector3(0.075f, 0.058f, 0.0203f), new Vector3(0.100f, 0.003f, 0.0015f), Dark); // a milled groove
            k.Box(new Vector3(-0.070f, 0.058f, 0.0203f), new Vector3(0.080f, 0.003f, 0.0015f), Dark);
            // Hand guard with its cooling slots, and the rail along the top.
            k.Loft(new[] { new MeshKit.Ring(0.160f, 0.062f, 0.031f, 0.027f), new MeshKit.Ring(0.170f, 0.062f, 0.033f, 0.029f), new MeshKit.Ring(0.415f, 0.062f, 0.029f, 0.026f), new MeshKit.Ring(0.424f, 0.062f, 0.022f, 0.020f) }, 8, Tan);
            for (int i = 0; i < 5; i++)
                foreach (float side in new[] { -0.0265f, 0.0265f })
                    k.Box(new Vector3(0.200f + i * 0.044f, 0.062f, side), new Vector3(0.028f, 0.009f, 0.004f), Dark);
            k.Box(new Vector3(0.140f, 0.098f, 0f), new Vector3(0.520f, 0.008f, 0.019f), Metal);
            for (int i = 0; i < 26; i++) k.Box(new Vector3(-0.110f + i * 0.020f, 0.104f, 0f), new Vector3(0.010f, 0.005f, 0.021f), Metal);
            k.Tube(new Vector3(0.420f, 0.062f, 0f), new Vector3(0.560f, 0.062f, 0f), 0.0090f, 0.0085f, 12, Metal);
            k.Tube(new Vector3(0.548f, 0.062f, 0f), new Vector3(0.612f, 0.062f, 0f), 0.0135f, 0.0135f, 12, Metal);
            k.Tube(new Vector3(0.6121f, 0.062f, 0f), new Vector3(0.6125f, 0.062f, 0f), 0.0070f, 0.0070f, 10, Dark);
            for (int i = 0; i < 3; i++) k.Box(new Vector3(0.566f + i * 0.015f, 0.0745f, 0f), new Vector3(0.007f, 0.004f, 0.014f), Dark);
            k.Beam(new Vector3(0.395f, 0.106f, 0f), new Vector3(0.395f, 0.140f, 0f), 0.005f, Metal);
            // Sight: a short open tube on a low mount, with a small red dot.
            Machined(k, Side(-0.032f, 0.105f, 0.036f, 0.105f, 0.028f, 0.121f, -0.024f, 0.121f), 0.0125f, 0.003f, Polymer);
            k.Loft(new[] { new MeshKit.Ring(-0.030f, 0.136f, 0.0195f, 0.0195f), new MeshKit.Ring(-0.022f, 0.136f, 0.0195f, 0.0195f), new MeshKit.Ring(-0.0215f, 0.136f, 0.0178f, 0.0178f), new MeshKit.Ring(0.0215f, 0.136f, 0.0178f, 0.0178f), new MeshKit.Ring(0.022f, 0.136f, 0.0195f, 0.0195f), new MeshKit.Ring(0.034f, 0.136f, 0.0195f, 0.0195f) }, 20, Polymer);
            k.Loft(new[] { new MeshKit.Ring(-0.030f, 0.136f, 0.0195f, 0.0195f), new MeshKit.Ring(-0.0301f, 0.136f, 0.0160f, 0.0160f) }, 20, Worn);
            for (int i = 0; i < 20; i++) // the inside of the tube
            {
                Vector3 d0 = Round(i), d1 = Round(i + 1), back = new Vector3(-0.030f, 0.136f, 0f), front = new Vector3(0.034f, 0.136f, 0f);
                k.Curved(back + d0 * 0.016f, front + d0 * 0.016f, front + d1 * 0.016f, back + d1 * 0.016f, -d0, -d0, -d1, -d1, Dark);
            }
            k.Tube(new Vector3(0.002f, 0.136f, -0.0170f), new Vector3(0.002f, 0.136f, -0.0270f), 0.0070f, 0.0070f, 12, Dark);
            k.Box(new Vector3(0.004f, 0.136f, 0f), new Vector3(0.001f, 0.0022f, 0.0022f), new Skin(SurfaceKind.Glow, 0.9f, 0.04f, 0.02f));
            // Stock.
            k.Tube(new Vector3(-0.140f, 0.062f, 0f), new Vector3(-0.300f, 0.062f, 0f), 0.0155f, 0.0155f, 12, Metal);
            Machined(k, Side(-0.360f, -0.058f, -0.336f, -0.062f, -0.205f, 0.026f, -0.205f, 0.078f, -0.360f, 0.084f), 0.0175f, 0.006f, Tan);
            k.Box(new Vector3(-0.366f, 0.012f, 0f), new Vector3(0.014f, 0.140f, 0.036f), Dark);
        }

        /// <summary>The magazine where it sits in the rifle.</summary>
        public static void Magazine(MeshKit k)
        {
            float x = 0.066f, h = -0.030f, turn = 0f;
            for (int i = 0; i < 6; i++) // curving forward
            {
                Vector2 down = new Vector2(Mathf.Sin(turn), -Mathf.Cos(turn)), front = new Vector2(Mathf.Cos(turn), Mathf.Sin(turn)) * 0.032f;
                Vector2 a = new Vector2(x, h), b = a + down * 0.031f;
                k.Prism(new[] { a - front, a + front, b + front, b - front }, -0.0125f, 0.0125f, i % 2 == 0 ? Polymer : Polymer.Shade(0.8f));
                x = b.x - down.x * 0.003f; h = b.y - down.y * 0.003f; turn += 0.085f;
            }
        }

        /// <summary>The pistol without its slide.</summary>
        public static void Pistol(MeshKit k)
        {
            k.Prism(Side(-0.098f, -0.108f, -0.052f, -0.114f, -0.012f, 0.004f, -0.074f, 0.004f), -0.0145f, 0.0145f, Polymer);
            k.Prism(Side(-0.074f, 0.002f, 0.108f, 0.006f, 0.108f, 0.024f, -0.078f, 0.024f), -0.0125f, 0.0125f, Polymer);
            k.Beam(new Vector3(-0.012f, -0.030f, 0f), new Vector3(0.032f, -0.030f, 0f), 0.006f, Polymer);
            k.Beam(new Vector3(0.032f, -0.030f, 0f), new Vector3(0.038f, 0.004f, 0f), 0.006f, Polymer);
            k.Beam(new Vector3(0.012f, -0.022f, 0f), new Vector3(0.008f, 0.004f, 0f), 0.006f, Dark);
        }

        /// <summary>What flies back over the pistol at each shot.</summary>
        public static void Slide(MeshKit k)
        {
            k.Prism(Side(-0.082f, 0.024f, 0.116f, 0.024f, 0.116f, 0.044f, 0.110f, 0.052f, -0.078f, 0.052f, -0.082f, 0.048f), -0.0135f, 0.0135f, Metal);
            for (int i = 0; i < 6; i++) k.Box(new Vector3(-0.070f + i * 0.007f, 0.038f, 0f), new Vector3(0.003f, 0.020f, 0.0282f), Dark);
            k.Box(new Vector3(0.018f, 0.047f, -0.008f), new Vector3(0.040f, 0.012f, 0.012f), Dark);
            k.Box(new Vector3(-0.070f, 0.055f, 0.005f), new Vector3(0.008f, 0.006f, 0.005f), Dark);
            k.Box(new Vector3(-0.070f, 0.055f, -0.005f), new Vector3(0.008f, 0.006f, 0.005f), Dark);
            k.Box(new Vector3(0.104f, 0.055f, 0f), new Vector3(0.007f, 0.006f, 0.003f), new Skin(SurfaceKind.Plain, 0.7f, 0.7f, 0.65f));
            k.Tube(new Vector3(0.110f, 0.036f, 0f), new Vector3(0.1175f, 0.036f, 0f), 0.0065f, 0.0065f, 10, Dark);
        }

        /// <summary>The flame at a muzzle, for one frame or two.</summary>
        public static void Flash(MeshKit k)
        {
            var glow = new Skin(SurfaceKind.Glow, 1f, 0.62f, 0.22f);
            k.Tube(Vector3.zero, new Vector3(0.150f, 0f, 0f), 0.020f, 0.001f, 7, glow, false);
            for (int i = 0; i < 5; i++)
            {
                float a = i * Mathf.PI * 0.4f;
                var tip = new Vector3(0.045f, Mathf.Sin(a) * 0.075f, Mathf.Cos(a) * 0.075f);
                k.Tube(Vector3.zero, tip, 0.011f, 0.0005f, 5, glow, false);
            }
        }

        /// <summary>A raptor egg standing on its end: a pale shell with darker spots lying on it.</summary>
        public static void EggShape(MeshKit k, float wide, float tall)
        {
            var shell = new Skin(SurfaceKind.Plain, 0.50f, 0.44f, 0.32f, 0.3f);
            k.Lump(Vector3.zero, new Vector3(wide, tall, wide), 0f, 1, shell, 26, 16, false);
            for (int i = 0; i < 46; i++)
            {
                float around = i * 2.4f, up = 1f - (i + 0.5f) / 23f, out1 = Mathf.Sqrt(1f - up * up);
                var on = new Vector3(Mathf.Cos(around) * out1 * wide, up * tall, Mathf.Sin(around) * out1 * wide);
                float size = wide * (0.07f + i * 7 % 5 * 0.035f);
                k.Lump(on * (1f - (size - wide * 0.02f) / on.magnitude), Vector3.one * size, 0.1f, i, shell.Shade(0.38f), 9, 6, false); // only its cap shows
            }
        }

        private static Vector2[] Side(params float[] xh)
        {
            var points = new Vector2[xh.Length / 2];
            for (int i = 0; i < points.Length; i++) points[i] = new Vector2(xh[i * 2], xh[i * 2 + 1]);
            return points;
        }

        /// <summary>A prism with its long edges cut off at a slant, so they catch the light like machined metal.</summary>
        private static void Machined(MeshKit k, Vector2[] outline, float half, float cut, Skin skin)
        {
            Vector2 centre = Vector2.zero, reach = Vector2.zero;
            foreach (Vector2 p in outline) centre += p / outline.Length;
            foreach (Vector2 p in outline) reach = Vector2.Max(reach, new Vector2(Mathf.Abs(p.x - centre.x), Mathf.Abs(p.y - centre.y)));
            var shrink = new Vector2(1f - cut / reach.x, 1f - cut / reach.y);
            var face = new Vector2[outline.Length];
            for (int i = 0; i < face.Length; i++) face[i] = centre + Vector2.Scale(outline[i] - centre, shrink);

            k.Prism(outline, -(half - cut), half - cut, skin);
            k.Prism(face, -half, half, skin);
            for (int i = 0; i < face.Length; i++)
            {
                int next = (i + 1) % face.Length;
                Vector2 edge = outline[next] - outline[i], outward = new Vector2(edge.y, -edge.x).normalized;
                if (Vector2.Dot(outward, outline[i] - centre) < 0f) outward = -outward;
                foreach (float side in new[] { -1f, 1f })
                {
                    Vector3 At(Vector2 p, float y) => new Vector3(p.x, p.y, y * side);
                    Vector3 n = new Vector3(outward.x, outward.y, side).normalized;
                    k.Curved(At(outline[i], half - cut), At(outline[next], half - cut), At(face[next], half), At(face[i], half), n, n, n, n, skin);
                }
            }
        }

        private static Vector3 Round(int step) => new Vector3(0f, Mathf.Sin(step * Mathf.PI * 0.1f), Mathf.Cos(step * Mathf.PI * 0.1f));
    }
}
