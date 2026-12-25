using System.Collections.Generic;
using DinoHunt.Arena;
using UnityEngine;

namespace DinoHunt.View
{
    /// <summary>
    /// Puts the fallen base on screen. Two separate things live here: plain box colliders taken straight
    /// from the map data, which paths and sightlines use, and the scenery, which has no colliders at all.
    /// Dressing the level can therefore never change how a match plays.
    /// </summary>
    public static class FallenBaseView
    {
        public static void Build(Transform root, List<ArenaBox> boxes)
        {
            BuildCollision(root, boxes);
            BuildScenery(root, boxes);
        }

        private static void BuildCollision(Transform root, List<ArenaBox> boxes)
        {
            var parent = new GameObject("Collision").transform;
            parent.SetParent(root, false);

            var floor = new GameObject("Floor").AddComponent<BoxCollider>();
            floor.transform.SetParent(parent, false);
            floor.size = new Vector3(FallenBaseMap.HalfX * 2f + 20f, 1f, FallenBaseMap.HalfZ * 2f + 20f);
            floor.center = Vector3.down * 0.5f;

            foreach (ArenaBox b in boxes)
            {
                var go = new GameObject(b.Tag);
                go.transform.SetParent(parent, false);
                go.transform.SetPositionAndRotation(b.Center, Quaternion.Euler(0f, b.Yaw, 0f));
                go.AddComponent<BoxCollider>().size = b.Size;
            }
        }

        private static void BuildScenery(Transform root, List<ArenaBox> boxes)
        {
            var scenery = new GameObject("Scenery").transform;
            scenery.SetParent(root, false);
            Material surface = BaseMaterials.Surface;

            BaseTerrain.Build(scenery, surface);

            var kit = new MeshKit { Mirror = false }; // the data already holds both halves
            foreach (ArenaBox b in boxes)
            {
                if (b.Kind == ArenaBoxKind.Barrier && b.Tag == "sea") continue;
                Vector2 p = FallenBaseMap.ToPlan(b.Center);
                kit.At = MeshKit.Place(p.x, p.y, b.Center.y / FallenBaseMap.UnitsPerMetre, b.Yaw);
                kit.Box(Vector3.zero, b.Size / FallenBaseMap.UnitsPerMetre, BlockSkin(b.Tag));
            }
            kit.Finish("Blocks", scenery, surface);

            var sea = new MeshKit { Mirror = false };
            sea.Quad(new Vector3(-400f, FallenBaseMap.SeaLevel, 66f), new Vector3(-400f, FallenBaseMap.SeaLevel, 900f),
                new Vector3(580f, FallenBaseMap.SeaLevel, 900f), new Vector3(580f, FallenBaseMap.SeaLevel, 66f), new Skin(SurfaceKind.Plain, 0.05f, 0.11f, 0.14f, 0.85f));
            sea.Finish("Sea", scenery, surface);

            BaseLight.Build(scenery);
        }

        private static Skin BlockSkin(string tag)
        {
            if (tag.StartsWith("hangar") || tag.StartsWith("fence")) return new Skin(SurfaceKind.Corrugated, 0.26f, 0.28f, 0.26f, 0.35f);
            if (tag.StartsWith("hull") || tag == "bulkhead" || tag == "landing craft") return new Skin(SurfaceKind.Steel, 0.24f, 0.13f, 0.09f, 0.3f);
            if (tag == "tank" || tag == "truck") return new Skin(SurfaceKind.Steel, 0.13f, 0.16f, 0.09f, 0.3f);
            if (tag.StartsWith("plane")) return new Skin(SurfaceKind.Steel, 0.38f, 0.40f, 0.42f, 0.45f);
            if (tag == "sandbags" || tag == "tent") return new Skin(SurfaceKind.Cloth, 0.28f, 0.24f, 0.15f);
            if (tag == "parapet" || tag == "crates" || tag == "bunk" || tag == "cargo") return new Skin(SurfaceKind.Planks, 0.24f, 0.17f, 0.10f);
            return new Skin(SurfaceKind.Concrete, 0.34f, 0.33f, 0.31f);
        }
    }

    /// <summary>The materials made from the project's own shaders. In a Resources folder so builds keep them.</summary>
    public static class BaseMaterials
    {
        private static Material _surface;
        public static Material Surface => _surface != null ? _surface : _surface = Make("FallenBase/BaseSurface");

        public static Material Make(string shaderPath)
        {
            var m = new Material(Resources.Load<Shader>(shaderPath)) { name = shaderPath };
            m.SetTexture("_NoiseTex", SurfaceNoise.Texture);
            return m;
        }
    }

    /// <summary>Sun, sky light and haze for the fallen base.</summary>
    public static class BaseLight
    {
        public static void Build(Transform parent)
        {
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.transform.SetParent(parent, false);
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.86f, 0.7f);
            sun.intensity = 2.2f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(28f, 205f, 0f); // over the sea, off to one side

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.42f, 0.47f, 0.55f);
            RenderSettings.ambientEquatorColor = new Color(0.36f, 0.36f, 0.36f);
            RenderSettings.ambientGroundColor = new Color(0.16f, 0.14f, 0.12f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0035f;
            RenderSettings.fogColor = SkyColor;
        }

        public static readonly Color SkyColor = new Color(0.46f, 0.50f, 0.54f);
    }
}
