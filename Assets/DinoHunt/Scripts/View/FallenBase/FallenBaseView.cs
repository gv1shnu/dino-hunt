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
            bool high = BaseLook.High;

            BaseTerrain.Build(scenery, surface);
            BaseScenery.Build(scenery, boxes, surface);
            BaseScenery.FenceWire(scenery, BaseMaterials.Make("FallenBase/BaseWire"));
            BaseFoliageField.Build(scenery, boxes, high);
            BaseGround.Marks(scenery);
            BaseGround.Sea(scenery, high);
            BaseLook.Build(scenery);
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
            if (m.HasProperty("_NoiseTex")) m.SetTexture("_NoiseTex", SurfaceNoise.Texture);
            if (m.HasProperty("_SlopeTex")) m.SetTexture("_SlopeTex", SurfaceNoise.Slopes);
            return m;
        }
    }
}
