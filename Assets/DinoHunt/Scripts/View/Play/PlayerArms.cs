using System;
using DinoHunt.Arena;
using UnityEngine;
using UnityEngine.Rendering;

namespace DinoHunt.View
{
    /// <summary>
    /// The player's own arms with the rifle, or with a pistol in one hand and the egg under the other arm.
    /// Built from simple shapes and moved in code. Only drawn: the simulation decides when a shot or a
    /// reload happens and this shows it.
    /// </summary>
    public sealed class PlayerArms : MonoBehaviour
    {
        // Held a little smaller and nearer than life, which looks the same through the eye but keeps the
        // muzzle inside the room the player stands in.
        private const float Closeness = 0.6f;

        private const float WallReach = 2.6f; // units from the eye at which a wall begins to crowd the gun

        private static readonly Skin Metal = new Skin(SurfaceKind.Plain, 0.020f, 0.023f, 0.029f, 0.34f);
        private static readonly Skin Worn = new Skin(SurfaceKind.Plain, 0.085f, 0.088f, 0.092f, 0.5f);
        private static readonly Skin Polymer = new Skin(SurfaceKind.Plain, 0.034f, 0.037f, 0.042f, 0.3f);
        private static readonly Skin Tan = new Skin(SurfaceKind.Plain, 0.185f, 0.140f, 0.088f, 0.25f);
        private static readonly Skin Dark = new Skin(SurfaceKind.Plain, 0.010f, 0.010f, 0.011f, 0.1f);
        private static readonly Skin Glove = new Skin(SurfaceKind.Cloth, 0.050f, 0.046f, 0.040f, 0.2f);
        private static readonly Skin Knuckle = new Skin(SurfaceKind.Plain, 0.022f, 0.022f, 0.022f, 0.35f);
        private static readonly Skin Sleeve = new Skin(SurfaceKind.Cloth, 0.115f, 0.120f, 0.078f, 0.08f);

        private Material _material;
        private Transform _rifle, _pistol, _magazine, _slide, _leftHand, _eggArm, _rifleFlash, _pistolFlash;
        private Light _light;
        private bool _onlyPistol, _drawn;
        private float _raise, _flash, _kick, _kickSpeed, _bob, _pace, _slideBack;
        private Vector2 _sway;
        private float _crowded;

        public static PlayerArms Attach(Transform camera, Color team)
        {
            var arms = new GameObject("Player arms").AddComponent<PlayerArms>();
            arms.transform.SetParent(camera, false);
            arms.transform.localScale = Vector3.one * (Closeness * FallenBaseMap.UnitsPerMetre);
            arms._material = BaseMaterials.Make("FallenBase/BaseSurface");
            arms._material.SetFloat("_Carried", 1f);
            arms.Build(new Skin(SurfaceKind.Cloth, team.r * 0.55f, team.g * 0.55f, team.b * 0.55f, 0.1f));
            return arms;
        }

        /// <summary>Where shots seem to leave from, in the world.</summary>
        public Vector3 Muzzle => (_onlyPistol ? _pistolFlash : _rifleFlash).position;

        // ---- shapes: x forward, height up, y to the left, in metres from the pistol grip ----

        private Transform Part(string name, Transform parent, Action<MeshKit> build)
        {
            var part = new GameObject(name).transform;
            part.SetParent(parent, false);
            var kit = new MeshKit(1000f) { Mirror = false, At = Origin };
            build(kit);
            Transform mesh = kit.Finish("Shape", part, _material, ShadowCastingMode.Off);
            mesh.localRotation = Quaternion.Euler(0f, -90f, 0f);
            mesh.localScale = Vector3.one / FallenBaseMap.UnitsPerMetre;
            return part;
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

        private static void Limb(MeshKit k, Skin skin, float radius, params Vector3[] joints)
        {
            for (int i = 0; i + 1 < joints.Length; i++) k.Tube(joints[i], joints[i + 1], radius, radius, 10, skin, false);
            foreach (Vector3 j in joints) k.Lump(j, Vector3.one * radius, 0f, 1, skin, 10, 6, false);
        }

        /// <summary>A raptor egg standing on its end: a pale shell with darker spots lying on it.</summary>
        private static void EggShape(MeshKit k, float wide, float tall)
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

        /// <summary>An egg to lie in the world, one unit across and 1.4 long, upright. The caller sizes and turns it.</summary>
        public static Transform WorldEgg(Transform parent)
        {
            var kit = new MeshKit(1000f) { Mirror = false, At = Origin };
            EggShape(kit, 0.25f, 0.35f);
            return kit.Finish("Egg", parent, BaseMaterials.Surface);
        }

        private static Matrix4x4 Origin => Matrix4x4.Translate(new Vector3(FallenBaseMap.Nest.x, 0f, FallenBaseMap.Nest.y));

        private static void Forearm(MeshKit k, Skin band, Vector3 wrist, Vector3 elbow)
        {
            Vector3 along = elbow - wrist;
            k.Tube(wrist - along * 0.06f, wrist + along * 0.1f, 0.031f, 0.036f, 14, Glove);
            k.Tube(wrist + along * 0.08f, wrist + along * 0.13f, 0.042f, 0.043f, 14, Sleeve); // the cuff
            k.Tube(wrist + along * 0.13f, elbow, 0.040f, 0.062f, 14, Sleeve);
            k.Tube(wrist + along * 0.30f, wrist + along * 0.42f, 0.0475f, 0.0505f, 14, band);  // the team's colour
        }

        private static void RightHand(MeshKit k, Skin band)
        {
            k.Lump(new Vector3(-0.052f, -0.045f, -0.020f), new Vector3(0.040f, 0.050f, 0.026f), 0.05f, 3, Glove, 12, 8, false);
            for (int i = 0; i < 3; i++)
            {
                float h = -0.030f - i * 0.024f, x = -i * 0.007f;
                Limb(k, Glove, 0.0122f, new Vector3(-0.050f + x, h, -0.036f), new Vector3(-0.012f + x, h, -0.031f), new Vector3(-0.002f + x, h - 0.002f, 0.010f), new Vector3(-0.014f + x, h - 0.002f, 0.024f), new Vector3(-0.046f + x, h - 0.003f, 0.025f));
                k.Lump(new Vector3(-0.046f + x, h, -0.045f), new Vector3(0.015f, 0.010f, 0.007f), 0f, 1, Knuckle, 8, 4, false);
            }
            Limb(k, Glove, 0.0110f, new Vector3(-0.045f, -0.004f, -0.034f), new Vector3(0.002f, -0.006f, -0.027f), new Vector3(0.018f, -0.014f, -0.006f)); // on the trigger
            Limb(k, Glove, 0.0130f, new Vector3(-0.075f, -0.020f, -0.004f), new Vector3(-0.055f, 0.004f, 0.026f), new Vector3(-0.020f, 0.006f, 0.030f)); // the thumb
            Forearm(k, band, new Vector3(-0.092f, -0.066f, -0.026f), new Vector3(-0.330f, -0.230f, -0.120f));
        }

        private void Build(Skin band)
        {
            _rifle = new GameObject("Rifle").transform;
            _rifle.SetParent(transform, false);
            Part("Body", _rifle, k =>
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
            });
            _magazine = Part("Magazine", _rifle, k =>
            {
                float x = 0.066f, h = -0.030f, turn = 0f;
                for (int i = 0; i < 6; i++) // curving forward
                {
                    Vector2 down = new Vector2(Mathf.Sin(turn), -Mathf.Cos(turn)), front = new Vector2(Mathf.Cos(turn), Mathf.Sin(turn)) * 0.032f;
                    Vector2 a = new Vector2(x, h), b = a + down * 0.031f;
                    k.Prism(new[] { a - front, a + front, b + front, b - front }, -0.0125f, 0.0125f, i % 2 == 0 ? Polymer : Polymer.Shade(0.8f));
                    x = b.x - down.x * 0.003f; h = b.y - down.y * 0.003f; turn += 0.085f;
                }
            });
            Part("RightArm", _rifle, k => RightHand(k, band));
            _leftHand = Part("LeftArm", _rifle, k =>
            {
                k.Lump(new Vector3(0.285f, 0.018f, 0.014f), new Vector3(0.050f, 0.021f, 0.038f), 0.05f, 5, Glove, 12, 8, false);
                for (int i = 0; i < 4; i++)
                {
                    float x = 0.250f + i * 0.0235f;
                    Limb(k, Glove, 0.0115f, new Vector3(x, 0.016f, 0.006f), new Vector3(x + 0.004f, 0.022f, -0.032f), new Vector3(x + 0.006f, 0.052f, -0.042f), new Vector3(x + 0.006f, 0.077f, -0.036f));
                }
                Limb(k, Glove, 0.0130f, new Vector3(0.262f, 0.022f, 0.040f), new Vector3(0.290f, 0.050f, 0.044f), new Vector3(0.322f, 0.072f, 0.040f));
                Forearm(k, band, new Vector3(0.232f, 0.004f, 0.042f), new Vector3(-0.030f, -0.205f, 0.190f));
            });
            _rifleFlash = Flash(_rifle, new Vector3(0f, 0.062f, 0.615f), 1f);

            _pistol = new GameObject("Pistol").transform;
            _pistol.SetParent(transform, false);
            Part("Body", _pistol, k =>
            {
                k.Prism(Side(-0.098f, -0.108f, -0.052f, -0.114f, -0.012f, 0.004f, -0.074f, 0.004f), -0.0145f, 0.0145f, Polymer);
                k.Prism(Side(-0.074f, 0.002f, 0.108f, 0.006f, 0.108f, 0.024f, -0.078f, 0.024f), -0.0125f, 0.0125f, Polymer);
                k.Beam(new Vector3(-0.012f, -0.030f, 0f), new Vector3(0.032f, -0.030f, 0f), 0.006f, Polymer);
                k.Beam(new Vector3(0.032f, -0.030f, 0f), new Vector3(0.038f, 0.004f, 0f), 0.006f, Polymer);
                k.Beam(new Vector3(0.012f, -0.022f, 0f), new Vector3(0.008f, 0.004f, 0f), 0.006f, Dark);
            });
            _slide = Part("Slide", _pistol, k =>
            {
                k.Prism(Side(-0.082f, 0.024f, 0.116f, 0.024f, 0.116f, 0.044f, 0.110f, 0.052f, -0.078f, 0.052f, -0.082f, 0.048f), -0.0135f, 0.0135f, Metal);
                for (int i = 0; i < 6; i++) k.Box(new Vector3(-0.070f + i * 0.007f, 0.038f, 0f), new Vector3(0.003f, 0.020f, 0.0282f), Dark);
                k.Box(new Vector3(0.018f, 0.047f, -0.008f), new Vector3(0.040f, 0.012f, 0.012f), Dark);
                k.Box(new Vector3(-0.070f, 0.055f, 0.005f), new Vector3(0.008f, 0.006f, 0.005f), Dark);
                k.Box(new Vector3(-0.070f, 0.055f, -0.005f), new Vector3(0.008f, 0.006f, 0.005f), Dark);
                k.Box(new Vector3(0.104f, 0.055f, 0f), new Vector3(0.007f, 0.006f, 0.003f), new Skin(SurfaceKind.Plain, 0.7f, 0.7f, 0.65f));
                k.Tube(new Vector3(0.110f, 0.036f, 0f), new Vector3(0.1175f, 0.036f, 0f), 0.0065f, 0.0065f, 10, Dark);
            });
            Part("RightArm", _pistol, k => RightHand(k, band));
            _pistolFlash = Flash(_pistol, new Vector3(0f, 0.036f, 0.120f), 0.7f);

            _eggArm = Part("Egg under the arm", transform, k =>
            {
                var at = new Vector3(0.410f, -0.225f, 0.200f);
                k.At *= Matrix4x4.TRS(at, Quaternion.Euler(0f, 0f, -28f), Vector3.one);
                EggShape(k, 0.088f, 0.122f);
                k.At = Origin;
                k.Lump(new Vector3(0.440f, -0.318f, 0.170f), new Vector3(0.055f, 0.022f, 0.045f), 0.05f, 6, Glove, 12, 8, false);
                for (int i = 0; i < 4; i++)
                {
                    float y = 0.215f - i * 0.028f;
                    Limb(k, Glove, 0.0120f, new Vector3(0.470f, -0.318f, y), new Vector3(0.518f, -0.290f, y - 0.004f), new Vector3(0.536f, -0.245f, y - 0.006f), new Vector3(0.528f, -0.210f, y - 0.004f));
                }
                Limb(k, Glove, 0.0135f, new Vector3(0.430f, -0.310f, 0.130f), new Vector3(0.440f, -0.270f, 0.082f), new Vector3(0.450f, -0.225f, 0.068f));
                Forearm(k, band, new Vector3(0.395f, -0.330f, 0.190f), new Vector3(0.120f, -0.400f, 0.330f));
            });

            _light = new GameObject("Muzzle light").AddComponent<Light>();
            _light.transform.SetParent(transform, false);
            _light.type = LightType.Point;
            _light.color = new Color(1f, 0.72f, 0.38f);
            _light.range = 16f;
            _light.enabled = false;
            Hold(false);
        }

        private Transform Flash(Transform gun, Vector3 at, float size)
        {
            var glow = new Skin(SurfaceKind.Glow, 1f, 0.62f, 0.22f);
            Transform flash = Part("Flash", gun, k =>
            {
                k.Tube(Vector3.zero, new Vector3(0.150f, 0f, 0f), 0.020f, 0.001f, 7, glow, false);
                for (int i = 0; i < 5; i++)
                {
                    float a = i * Mathf.PI * 0.4f;
                    var tip = new Vector3(0.045f, Mathf.Sin(a) * 0.075f, Mathf.Cos(a) * 0.075f);
                    k.Tube(Vector3.zero, tip, 0.011f, 0.0005f, 5, glow, false);
                }
            });
            flash.localPosition = at;
            flash.localScale = Vector3.one * size;
            flash.gameObject.SetActive(false);
            return flash;
        }

        // ---- what happens ----

        /// <summary>Swap between the rifle in both hands and the pistol beside an egg.</summary>
        public void Hold(bool egg)
        {
            if (_drawn && _onlyPistol == egg) return;
            _drawn = true;
            _onlyPistol = egg;
            _raise = 0f;
            _rifle.gameObject.SetActive(!egg);
            _pistol.gameObject.SetActive(egg);
            _eggArm.gameObject.SetActive(egg);
        }

        public void Fire()
        {
            _flash = 0.04f;
            _kickSpeed += _onlyPistol ? 11f : 7.5f;
            _slideBack = 1f;
            Transform flash = _onlyPistol ? _pistolFlash : _rifleFlash;
            flash.localRotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.value * 360f);
            flash.localScale = Vector3.one * ((_onlyPistol ? 0.7f : 1f) * UnityEngine.Random.Range(0.75f, 1.2f));
        }

        /// <summary>Once a frame. reload runs 0..1, or below 0 when there is none; daylight 0..1 where the player stands.</summary>
        public void Pose(float dt, Vector2 look, float pace, float reload, float daylight)
        {
            _material.SetFloat("_Sky", Mathf.Lerp(_material.GetFloat("_Sky"), daylight, 1f - Mathf.Exp(-6f * dt)));

            _flash -= dt;
            _rifleFlash.gameObject.SetActive(!_onlyPistol && _flash > 0f);
            _pistolFlash.gameObject.SetActive(_onlyPistol && _flash > 0f);
            _light.enabled = _flash > 0f;
            _light.intensity = 2.2f;
            _light.transform.position = Muzzle;

            _raise = Mathf.MoveTowards(_raise, 1f, dt / 0.4f);
            _pace = Mathf.Lerp(_pace, pace, 1f - Mathf.Exp(-9f * dt));
            _bob += dt * (5f + 6.5f * _pace);
            _sway = Vector2.Lerp(_sway, Vector2.ClampMagnitude(look * -0.0022f, 0.03f), 1f - Mathf.Exp(-12f * dt));
            // A stiff spring: thrown back by the shot, home again before the next one but one.
            for (float left = dt; left > 0f; left -= 0.004f)
            {
                float h = Mathf.Min(left, 0.004f);
                _kickSpeed += (-900f * _kick - 42f * _kickSpeed) * h;
                _kick += _kickSpeed * h;
            }
            _slideBack = Mathf.MoveTowards(_slideBack, 0f, dt / 0.09f);

            // Close to a wall the gun is drawn in and pointed down, as one would.
            Transform eye = transform.parent;
            float room = Physics.Raycast(eye.position, eye.forward, out RaycastHit wall, WallReach) ? wall.distance : WallReach;
            _crowded = Mathf.Lerp(_crowded, 1f - Mathf.Clamp01((room - 0.6f) / (WallReach - 0.6f)), 1f - Mathf.Exp(-12f * dt));

            float low = 1f - Smooth(_raise), breath = Mathf.Sin(Time.time * 1.5f) * 0.0016f;
            var step = new Vector3(Mathf.Sin(_bob) * 0.013f, -Mathf.Abs(Mathf.Cos(_bob)) * 0.015f, 0f) * _pace;
            Vector3 drift = new Vector3(_sway.x, _sway.y + breath, 0f) + step;
            Quaternion lean = Quaternion.Euler(-_sway.y * 160f, _sway.x * 160f, -_sway.x * 220f + step.x * 90f);

            float tipped = reload < 0f ? 0f : Smooth(reload / 0.14f) * (1f - Smooth((reload - 0.84f) / 0.16f));
            Transform gun = _onlyPistol ? _pistol : _rifle;
            Vector3 rest = _onlyPistol ? new Vector3(0.115f, -0.150f, 0.420f) : new Vector3(0.165f, -0.205f, 0.440f);
            gun.localPosition = rest + drift + new Vector3((_onlyPistol ? -0.030f : -0.045f) * tipped, -0.34f * low + (_onlyPistol ? -0.10f : 0.075f) * tipped + _kick * 0.05f - 0.05f * _crowded, -_kick * 0.30f - 0.11f * _crowded);
            gun.localRotation = lean * Quaternion.Euler(38f * low + 13f * _crowded - _kick * (_onlyPistol ? 70f : 22f) - 16f * tipped, -2.5f - 8f * tipped, (_onlyPistol ? -30f : -26f) * tipped);
            _slide.localPosition = Vector3.back * (0.032f * _slideBack);
            _eggArm.localPosition = drift * 0.7f + Vector3.down * (0.3f * low);
            _eggArm.localRotation = Quaternion.Slerp(Quaternion.identity, lean, 0.6f);

            // The left hand lets go, takes the magazine down out of sight and comes back with a full one.
            float u = _onlyPistol ? -1f : reload;
            float reach = Smooth((u - 0.10f) / 0.14f) * (1f - Smooth((u - 0.76f) / 0.12f));
            float pulled = Smooth((u - 0.26f) / 0.14f) * (1f - Smooth((u - 0.52f) / 0.18f));
            var away = new Vector3(-0.10f, -0.34f, -0.06f);
            _magazine.localPosition = away * pulled;
            _magazine.localRotation = Quaternion.Euler(0f, 0f, -18f * pulled);
            _leftHand.localPosition = new Vector3(0.004f, -0.135f, -0.205f) * reach + away * pulled;
            _leftHand.localRotation = Quaternion.Euler(-10f * reach, 0f, -8f * reach);
        }

        private static float Smooth(float t) => Mathf.SmoothStep(0f, 1f, t);

        private void OnDestroy()
        {
            if (_material != null) Destroy(_material);
        }
    }
}
