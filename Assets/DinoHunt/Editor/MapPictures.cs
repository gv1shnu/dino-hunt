using System.Collections.Generic;
using System.IO;
using DinoHunt.Arena;
using DinoHunt.View;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DinoHunt.Editor
{
    /// <summary>
    /// Saves pictures of the fallen base from fixed spots at eye level, plus one from above, so changes to
    /// the level can be compared side by side. From the menu, or in batch mode (without -nographics) with
    /// -executeMethod DinoHunt.Editor.MapPictures.Save -pictures some/folder.
    /// </summary>
    public static class MapPictures
    {
        // Name, where the eyes are, what they look at. Plan metres.
        private static readonly (string name, float x, float y, float atX, float atY, float atHeight)[] Spots =
        {
            ("camp", 6.5f, 44f, 40f, 45f, 1.8f),
            ("hangar", 47.5f, 21.5f, 66f, 17f, 2.0f),
            ("hangar-stores", 56.2f, 22f, 50.5f, 9.5f, 1.8f),
            ("hangar-hoist", 53.5f, 18.5f, 62.5f, 11f, 3f),
            ("runway", 22f, 44.5f, 90f, 43f, 1.5f),
            ("crater", 76.5f, 45f, 90f, 45f, 0.2f),
            ("nest", 82.6f, 41.4f, 90f, 45f, -1.2f),
            ("jungle", 12f, 14f, 6f, 4f, 3f),
            ("trench", 41.5f, 59.6f, 50f, 57.3f, 0f),
            ("beach", 24f, 67f, 75f, 73f, 1.5f),
            ("shipwreck", 76.8f, 74f, 100f, 74f, 1.0f),
            ("shipwreck-outside", 66f, 69f, 90f, 74f, 2.5f),
            ("shipwreck-side", 70.5f, 63.6f, 81f, 69.5f, 2f),
            ("barracks", 25.2f, 15.6f, 38f, 13f, 1.4f),
            ("tower", 74f, 26f, 88f, 13f, 6f),
        };

        [MenuItem("DinoHunt/Save Fallen Base Pictures")]
        public static void Save()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            int at = System.Array.IndexOf(args, "-pictures");
            string folder = at >= 0 ? args[at + 1] : Path.Combine("Logs", "MapPictures");
            Directory.CreateDirectory(folder);

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var arena = new ArenaBuilder(new ArenaLayout { map = ArenaMap.FallenBase });
            arena.Build(1);

            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.farClipPlane = 3000f;
            camera.nearClipPlane = 0.12f;
            camera.fieldOfView = 68f;
            BaseLook.SetUp(camera, true);

            foreach (var s in Spots)
            {
                Vector3 eye = FallenBaseMap.ToWorld(s.x, s.y, FallenBaseMap.HeightAt(s.x, s.y) + 1.65f);
                camera.transform.position = eye;
                camera.transform.LookAt(FallenBaseMap.ToWorld(s.atX, s.atY, s.atHeight));
                Shoot(camera, Path.Combine(folder, s.name + ".png"));
            }

            // Can you make out a soldier at 40 m, and miss a raptor in the grass?
            Stand("Character_Soldier", 27.5f, 41.8f, 200f, 1.8f, new Color(0.25f, 0.5f, 1f));
            Stand("Character_Soldier", 38f, 42.4f, 250f, 1.8f, new Color(1f, 0.3f, 0.28f));
            Stand("Character_Soldier", 58f, 41.5f, 250f, 1.8f, new Color(0.25f, 0.5f, 1f));
            Stand("Raptor/Raptor", 33f, 35.4f, 80f, 1.85f, null);
            Stand("Raptor/Raptor", 60f, 14f, 20f, 1.85f, null);
            camera.transform.position = FallenBaseMap.ToWorld(18f, 42.4f, 1.65f);
            camera.transform.LookAt(FallenBaseMap.ToWorld(60f, 40f, 1.4f));
            Shoot(camera, Path.Combine(folder, "distances.png"));
            camera.transform.position = FallenBaseMap.ToWorld(47.5f, 21.5f, 1.65f);
            camera.transform.LookAt(FallenBaseMap.ToWorld(60f, 15f, 1.4f));
            Shoot(camera, Path.Combine(folder, "raptor-in-hangar.png"));

            camera.transform.position = FallenBaseMap.ToWorld(90f, -28f, 78f);
            camera.transform.LookAt(FallenBaseMap.ToWorld(90f, 45f, 0f));
            camera.fieldOfView = 58f;
            float haze = RenderSettings.fogDensity;
            RenderSettings.fogDensity = haze * 0.3f; // it is a plan, not a view anyone has
            Shoot(camera, Path.Combine(folder, "above.png"));
            RenderSettings.fogDensity = haze;
            Debug.Log("[DinoHunt] Map pictures saved to " + Path.GetFullPath(folder));
        }

        /// <summary>Put a unit's model on the ground, scaled to a height in metres.</summary>
        private static void Stand(string model, float x, float y, float yaw, float height, Color? tint)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/DinoHunt/Art/" + model + (model.StartsWith("Raptor") ? ".fbx" : ".glb"));
            var go = Object.Instantiate(asset, FallenBaseMap.ToWorld(x, y, FallenBaseMap.HeightAt(x, y)), Quaternion.Euler(0f, yaw, 0f));
            foreach (Transform t in go.GetComponentsInChildren<Transform>())
                if (System.Array.IndexOf(Weapons, t.name) >= 0) t.gameObject.SetActive(false);
            if (model.StartsWith("Raptor")) // 5 m long; its origin is in its belly
            {
                go.transform.localScale *= 5f * FallenBaseMap.UnitsPerMetre / 1.04f;
                go.transform.position += Vector3.up * (0.326f * go.transform.localScale.y);
                return;
            }
            var bounds = new Bounds(go.transform.position, Vector3.zero);
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
            {
                bounds.Encapsulate(r.bounds);
                if (!tint.HasValue) continue;
                for (int i = 0; i < r.sharedMaterials.Length; i++)
                {
                    if (!r.sharedMaterials[i].name.Contains("Character_Main")) continue;
                    var block = new MaterialPropertyBlock();
                    block.SetColor("baseColorFactor", tint.Value);
                    r.SetPropertyBlock(block, i);
                }
            }
            go.transform.localScale *= height * FallenBaseMap.UnitsPerMetre / bounds.max.y;
        }

        private static readonly string[] Weapons = { "Revolver", "Sniper", "Revolver_Small", "Pistol", "SMG", "GrenadeLauncher", "ShortCannon", "Shotgun", "Sniper_2", "RocketLauncher", "Shovel", "Knife_1", "Knife_2" };

        private static void Shoot(Camera camera, string path)
        {
            var target = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            RenderPipeline.SubmitRenderRequest(camera, request); // twice: effects that need a first frame settle
            RenderPipeline.SubmitRenderRequest(camera, request);

            RenderTexture.active = target;
            var picture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            picture.Apply();
            File.WriteAllBytes(path, picture.EncodeToPNG());
            RenderTexture.active = null;
            Object.DestroyImmediate(picture);
            Object.DestroyImmediate(target);
        }
    }
}
