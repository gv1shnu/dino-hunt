using System.Collections.Generic;
using DinoHunt.Arena;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DinoHunt.View
{
    /// <summary>
    /// Light and weather of the fallen base: a low sun in a gap under storm cloud, haze, rain, lamps and
    /// colour grading. The sun stands straight over the sea so it blinds neither team more than the other.
    /// Puts the scene's own settings back when the map goes away.
    /// </summary>
    public sealed class BaseLook : MonoBehaviour
    {
        /// <summary>The PC quality level. The web build runs on the lower one and gets fewer extras. By name:
        /// a build leaves out the levels its platform does not use, so there the numbers are not the editor's.</summary>
        public static bool High => QualitySettings.names[QualitySettings.GetQualityLevel()] == "PC";

        private const float SunHeight = 17f; // degrees over the horizon
        private static readonly Color Glow = new Color(1.05f, 0.47f, 0.17f), Haze = new Color(0.088f, 0.099f, 0.112f);
        private static Vector3 ToSun => new Vector3(0f, Mathf.Sin(SunHeight * Mathf.Deg2Rad), Mathf.Cos(SunHeight * Mathf.Deg2Rad));

        private AmbientMode _ambientMode;
        private Color _sky, _equator, _ground, _fogColor;
        private float _fogDensity;
        private FogMode _fogMode;
        private bool _fog;
        private Material _skybox;
        private DefaultReflectionMode _reflectionMode;
        private Texture _reflection;
        private Cubemap _cube;

        public static void Build(Transform parent)
        {
            var go = new GameObject("Look");
            go.transform.SetParent(parent, false);
            go.AddComponent<BaseLook>().Apply();
        }

        private void Apply()
        {
            _ambientMode = RenderSettings.ambientMode;
            _sky = RenderSettings.ambientSkyColor;
            _equator = RenderSettings.ambientEquatorColor;
            _ground = RenderSettings.ambientGroundColor;
            _fog = RenderSettings.fog;
            _fogColor = RenderSettings.fogColor;
            _fogDensity = RenderSettings.fogDensity;
            _fogMode = RenderSettings.fogMode;
            _skybox = RenderSettings.skybox;
            _reflectionMode = RenderSettings.defaultReflectionMode;
            _reflection = RenderSettings.customReflectionTexture;

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.transform.SetParent(transform, false);
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.71f, 0.46f);
            sun.intensity = 3.0f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.94f;
            sun.transform.rotation = Quaternion.LookRotation(-ToSun);
            RenderSettings.sun = sun;

            Shader.SetGlobalVector("_BaseSunDirection", ToSun);
            Shader.SetGlobalVector("_BaseGlow", Glow);
            Shader.SetGlobalVector("_BaseHaze", Haze);
            Shader.SetGlobalFloat("_BaseWetness", 0.8f);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.50f, 0.57f, 0.66f);
            RenderSettings.ambientEquatorColor = new Color(0.46f, 0.46f, 0.47f);
            RenderSettings.ambientGroundColor = new Color(0.24f, 0.21f, 0.19f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0042f;
            RenderSettings.fogColor = Haze.gamma;
            RenderSettings.skybox = BaseMaterials.Make("FallenBase/BaseSky");
            _cube = SkyCube();
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = _cube;

            var volume = new GameObject("Grading").AddComponent<Volume>();
            volume.transform.SetParent(transform, false);
            volume.isGlobal = true;
            volume.sharedProfile = Resources.Load<VolumeProfile>("FallenBase/BaseGrading");

            Lamps();
            Rain();
        }

        private void OnDisable()
        {
            RenderSettings.ambientMode = _ambientMode;
            RenderSettings.ambientSkyColor = _sky;
            RenderSettings.ambientEquatorColor = _equator;
            RenderSettings.ambientGroundColor = _ground;
            RenderSettings.fog = _fog;
            RenderSettings.fogColor = _fogColor;
            RenderSettings.fogDensity = _fogDensity;
            RenderSettings.fogMode = _fogMode;
            RenderSettings.skybox = _skybox;
            RenderSettings.defaultReflectionMode = _reflectionMode;
            RenderSettings.customReflectionTexture = _reflection;
        }

        private void OnDestroy() { if (_cube != null) Destroy(_cube); }

        /// <summary>Show the sky and grading, or not, on a camera.</summary>
        public static void SetUp(Camera camera, bool on)
        {
            UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = on;
            data.antialiasing = on ? (High ? AntialiasingMode.SubpixelMorphologicalAntiAliasing : AntialiasingMode.FastApproximateAntialiasing) : AntialiasingMode.None;
        }

        /// <summary>The sky a direction looks into; the same sum as SkyGradient in BaseCommon.hlsl.</summary>
        private static Color SkyAt(Vector3 d)
        {
            float up = Mathf.Clamp01(d.y);
            var flat = new Vector2(d.x, d.z).normalized;
            float side = Mathf.Clamp01(flat.y * 0.5f + 0.5f);
            Color c = Color.Lerp(Haze, new Color(0.05f, 0.058f, 0.068f), 1f - Mathf.Exp(-up * 4.5f));
            c += Glow * (Mathf.Exp(-Mathf.Abs(d.y - 0.035f) * 11f) * Mathf.Pow(side, 5f) * 0.75f + Mathf.Pow(Mathf.Max(0f, Vector3.Dot(d, ToSun)), 24f) * 0.35f);
            if (d.y < 0f) c = Color.Lerp(c, new Color(0.03f, 0.028f, 0.025f), Mathf.Clamp01(-d.y * 4f));
            return c;
        }

        private static Cubemap SkyCube()
        {
            const int Size = 32;
            var cube = new Cubemap(Size, TextureFormat.RGBAHalf, true) { name = "Sky reflection" };
            var pixels = new Color[Size * Size];
            for (int f = 0; f < 6; f++)
            {
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                    {
                        float u = (x + 0.5f) / Size * 2f - 1f, v = 1f - (y + 0.5f) / Size * 2f;
                        Vector3 d = f == 0 ? new Vector3(1f, v, -u) : f == 1 ? new Vector3(-1f, v, u) : f == 2 ? new Vector3(u, 1f, -v)
                                  : f == 3 ? new Vector3(u, -1f, v) : f == 4 ? new Vector3(u, v, 1f) : new Vector3(-u, v, -1f);
                        pixels[y * Size + x] = SkyAt(d.normalized);
                    }
                cube.SetPixels(pixels, (CubemapFace)f);
            }
            cube.Apply(true);
            cube.filterMode = FilterMode.Trilinear;
            return cube;
        }

        private void Lamps()
        {
            int i = 0;
            foreach (Vector3 p in BaseScenery.Lamps)
                foreach (bool red in new[] { false, true })
                {
                    float x = red ? FallenBaseMap.Width - p.x : p.x;
                    var lamp = new GameObject("Lamp").AddComponent<Light>();
                    lamp.transform.SetParent(transform, false);
                    lamp.transform.position = FallenBaseMap.ToWorld(x, p.z, p.y - 0.2f);
                    lamp.type = LightType.Point;
                    lamp.color = new Color(1f, 0.62f, 0.30f);
                    lamp.range = p.y > 4f ? 30f : 16f;
                    lamp.intensity = p.y > 4f ? 36f : 11f;
                    lamp.shadows = LightShadows.None;
                    lamp.gameObject.AddComponent<LampFlicker>().Seed = 3 * (i / 2) + 1; // twins flicker alike
                    i++;
                }
        }

        private void Rain()
        {
            var roofs = new Vector4[8];
            List<Rect> areas = BaseDaylight.Roofs();
            for (int i = 0; i < roofs.Length && i < areas.Count; i++)
            {
                Vector3 a = FallenBaseMap.ToWorld(areas[i].xMin, areas[i].yMin), b = FallenBaseMap.ToWorld(areas[i].xMax, areas[i].yMax);
                roofs[i] = new Vector4(a.x, a.z, b.x, b.z);
            }
            Shader.SetGlobalVectorArray("_BaseRoofs", roofs);

            int drops = High ? 2600 : 900;
            var random = new System.Random(5);
            var p = new Vector3[drops * 4];
            var uv = new Vector2[drops * 4];
            var t = new int[drops * 6];
            for (int i = 0; i < drops; i++)
            {
                var seed = new Vector3((float)random.NextDouble(), (float)random.NextDouble(), (float)random.NextDouble());
                for (int k = 0; k < 4; k++)
                {
                    p[i * 4 + k] = seed;
                    uv[i * 4 + k] = new Vector2(k == 0 || k == 3 ? -1f : 1f, k < 2 ? 0f : 1f);
                }
                int v = i * 4, n = i * 6;
                t[n] = v; t[n + 1] = v + 1; t[n + 2] = v + 2; t[n + 3] = v; t[n + 4] = v + 2; t[n + 5] = v + 3;
            }
            var mesh = new Mesh { name = "Rain", vertices = p, uv = uv, triangles = t, bounds = new Bounds(Vector3.zero, Vector3.one * 10000f) };
            MeshKit.Show(mesh, transform, BaseMaterials.Make("FallenBase/BaseRain"), ShadowCastingMode.Off);
        }
    }

    /// <summary>A tired bulb: mostly on, sometimes stuttering, now and then out for a moment.</summary>
    public sealed class LampFlicker : MonoBehaviour
    {
        public int Seed;
        private Light _light;
        private float _full;

        private void Start()
        {
            _light = GetComponent<Light>();
            _full = _light.intensity;
        }

        private void Update()
        {
            float t = Time.time + Seed * 13.7f;
            float mood = Mathf.PerlinNoise(t * 0.35f, Seed), jitter = Mathf.PerlinNoise(t * 17f, Seed + 50f);
            float level = 0.88f + 0.12f * jitter;
            if (mood > 0.62f) level *= jitter > 0.5f ? 1f : 0.25f;
            if (mood > 0.78f) level *= 0.08f;
            _light.intensity = _full * level;
        }
    }
}
