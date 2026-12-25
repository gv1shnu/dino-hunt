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
            ("runway", 22f, 44.5f, 90f, 43f, 1.5f),
            ("crater", 76.5f, 45f, 90f, 45f, 0.2f),
            ("trench", 41.5f, 59.6f, 50f, 57.3f, 0f),
            ("beach", 24f, 67f, 75f, 73f, 1.5f),
            ("shipwreck", 76.8f, 74f, 100f, 74f, 1.0f),
            ("shipwreck-outside", 66f, 69f, 90f, 74f, 2.5f),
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
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = BaseLight.SkyColor;
            camera.farClipPlane = 1500f;
            camera.nearClipPlane = 0.12f;
            camera.fieldOfView = 68f;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;

            foreach (var s in Spots)
            {
                Vector3 eye = FallenBaseMap.ToWorld(s.x, s.y, FallenBaseMap.HeightAt(s.x, s.y) + 1.65f);
                camera.transform.position = eye;
                camera.transform.LookAt(FallenBaseMap.ToWorld(s.atX, s.atY, s.atHeight));
                Shoot(camera, Path.Combine(folder, s.name + ".png"));
            }

            camera.transform.position = FallenBaseMap.ToWorld(90f, -28f, 78f);
            camera.transform.LookAt(FallenBaseMap.ToWorld(90f, 45f, 0f));
            camera.fieldOfView = 58f;
            Shoot(camera, Path.Combine(folder, "above.png"));
            Debug.Log("[DinoHunt] Map pictures saved to " + Path.GetFullPath(folder));
        }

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
