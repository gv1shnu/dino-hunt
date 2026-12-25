using System.Linq;
using DinoHunt.View;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DinoHunt.Editor
{
    /// <summary>
    /// One-click wiring of the models into the Arena scene's Bootstrap: picks the clips by name and
    /// auto-scales each model so it occupies roughly the same footprint as the greybox capsule it
    /// replaces. Re-runnable after re-importing art.
    /// Our own raptor goes in as <see cref="OwnRaptorPath"/> with its two textures beside it; once that file has
    /// every clip it takes the place of the borrowed Quaternius one (CC0, via poly.pizza).
    /// </summary>
    public static class ArtSetup
    {
        private const string ScenePath = "Assets/DinoHunt/Scenes/Arena.unity";
        private const string SoldierPath = "Assets/DinoHunt/Art/Character_Soldier.glb";
        private const string RaptorPath = "Assets/DinoHunt/Art/Velociraptor.glb";

        public const string OwnRaptorPath = "Assets/DinoHunt/Art/Raptor/Raptor.fbx";
        private const string OwnRaptorTexture = "Assets/DinoHunt/Art/Raptor/raptor_color.png";
        private const string OwnRaptorNormals = "Assets/DinoHunt/Art/Raptor/raptor_normal.png";
        private static readonly string[] OwnRaptorClips = { "Idle", "Stalk", "Run", "Bite", "Lunge", "Death" };

        // Ground the feet cover at normal playback, in metres a second on a raptor 5 m long: 0.30 of its length in
        // the 40 frames of a stalking stride, 0.925 in the 16 of a running one. UnitModel mixes them for paces between.
        private const float RaptorLengthMetres = 5f, OwnStalkSpeed = 0.30f * 5f * 30f / 40f, OwnRunSpeed = 0.925f * 5f * 30f / 16f;

        [MenuItem("DinoHunt/Setup Art Models")]
        public static void Run()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var bootstrap = Object.FindAnyObjectByType<Bootstrap>();
            if (bootstrap == null)
            {
                Debug.LogError("[DinoHunt] No Bootstrap in Arena scene; run DinoHunt/Setup Arena Scene first.");
                return;
            }

            var so = new SerializedObject(bootstrap);
            float agentScale = so.FindProperty("agentVisualScale").floatValue;
            float raptorScale = so.FindProperty("raptorVisualScale").floatValue;

            // Capsule primitive is 2 units tall at scale 1, so the agent capsule stands 2*scale high.
            Fill(so.FindProperty("soldierModel"), SoldierPath,
                 idle: "Idle", move: "Run_Gun", action: "Idle_Shoot",
                 targetHeight: agentScale * 2f, targetLength: 0f, moveClipSpeed: 20f, tintFilter: "Character_Main");

            // Raptors are long rather than tall: match their nose-to-tail length to ~2.2x the capsule scale.
            float length = raptorScale * 2.2f;
            SerializedProperty raptor = so.FindProperty("raptorModel");
            if (OwnRaptorReady())
            {
                float perMetre = length / RaptorLengthMetres;
                Fill(raptor, OwnRaptorPath, idle: "Idle", move: "Run", action: "Bite",
                     targetHeight: 0f, targetLength: length, moveClipSpeed: OwnRunSpeed * perMetre, tintFilter: "");
                FillExtras(raptor, OwnRaptorPath, "Stalk", OwnStalkSpeed * perMetre, "Lunge", "Death");
                raptor.FindPropertyRelative("material").objectReferenceValue = MakeRaptorMaterial("Raptor", 0.35f);
                raptor.FindPropertyRelative("detailMaterial").objectReferenceValue = MakeRaptorMaterial("RaptorDetails", 0.75f); // claws, teeth, mouth
            }
            else
            {
                Fill(raptor, RaptorPath,
                     idle: "Velociraptor_Idle", move: "Velociraptor_Run", action: "Velociraptor_Attack",
                     targetHeight: 0f, targetLength: length, moveClipSpeed: 30f, tintFilter: "");
                FillExtras(raptor, RaptorPath, "Velociraptor_Walk", 14f, null, "Velociraptor_Death");
                raptor.FindPropertyRelative("material").objectReferenceValue = null;
                raptor.FindPropertyRelative("detailMaterial").objectReferenceValue = null;
            }

            // The soldier FBX bundles every weapon in the kit on its hand bone; keep only the AK.
            SetStrings(so.FindProperty("soldierModel").FindPropertyRelative("hideNodes"),
                       "Revolver", "Sniper", "Revolver_Small", "Pistol", "SMG", "GrenadeLauncher", "ShortCannon",
                       "Shotgun", "Sniper_2", "RocketLauncher", "Shovel", "Knife_1", "Knife_2");

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[DinoHunt] Art models wired into Bootstrap.");
        }

        /// <summary>True once our raptor is there with all its clips. Says what is missing otherwise.</summary>
        private static bool OwnRaptorReady()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(OwnRaptorPath) == null) return false;
            var clips = AssetDatabase.LoadAllAssetsAtPath(OwnRaptorPath).OfType<AnimationClip>().ToArray();
            string[] missing = OwnRaptorClips.Where(n => FindClip(clips, n) == null).ToArray();
            if (missing.Length == 0) return true;
            Debug.LogError($"[DinoHunt] {OwnRaptorPath} lacks {string.Join(", ", missing)}; keeping the old raptor.");
            return false;
        }

        private static void FillExtras(SerializedProperty slot, string path, string stalk, float stalkSpeed, string lunge, string death)
        {
            var clips = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().ToArray();
            slot.FindPropertyRelative("stalk").objectReferenceValue = FindClip(clips, stalk);
            slot.FindPropertyRelative("stalkClipSpeed").floatValue = stalkSpeed;
            slot.FindPropertyRelative("lunge").objectReferenceValue = lunge == null ? null : FindClip(clips, lunge);
            slot.FindPropertyRelative("death").objectReferenceValue = FindClip(clips, death);
        }

        private static Material MakeRaptorMaterial(string name, float smoothness)
        {
            string path = $"Assets/DinoHunt/Art/Raptor/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(OwnRaptorTexture));
            m.SetFloat("_Smoothness", smoothness);
            var normals = AssetDatabase.LoadAssetAtPath<Texture2D>(OwnRaptorNormals);
            m.SetTexture("_BumpMap", normals);
            if (normals != null) m.EnableKeyword("_NORMALMAP"); else m.DisableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();
            return m;
        }

        private static void Fill(SerializedProperty slot, string path, string idle, string move, string action,
                                 float targetHeight, float targetLength, float moveClipSpeed, string tintFilter)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                Debug.LogError($"[DinoHunt] Missing model at {path}");
                return;
            }

            var clips = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().ToArray();
            slot.FindPropertyRelative("prefab").objectReferenceValue = prefab;
            slot.FindPropertyRelative("idle").objectReferenceValue = FindClip(clips, idle);
            slot.FindPropertyRelative("move").objectReferenceValue = FindClip(clips, move);
            slot.FindPropertyRelative("action").objectReferenceValue = FindClip(clips, action);
            slot.FindPropertyRelative("moveClipSpeed").floatValue = moveClipSpeed;
            slot.FindPropertyRelative("tintMaterialFilter").stringValue = tintFilter;

            var size = MeasureBounds(prefab);
            float scale = targetHeight > 0f ? targetHeight / Mathf.Max(0.001f, size.y)
                                            : targetLength / Mathf.Max(0.001f, Mathf.Max(size.x, size.z));
            slot.FindPropertyRelative("scale").floatValue = scale;
            Debug.Log($"[DinoHunt] {path}: bounds={size} scale={scale:F2} clips={clips.Length}");
        }

        private static void SetStrings(SerializedProperty array, params string[] values)
        {
            array.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) array.GetArrayElementAtIndex(i).stringValue = values[i];
        }

        private static AnimationClip FindClip(AnimationClip[] clips, string name)
        {
            // glTF clip names carry the armature prefix, e.g. "CharacterArmature|Idle".
            var clip = clips.FirstOrDefault(c => c.name == name || c.name.EndsWith("|" + name));
            if (clip == null) Debug.LogWarning($"[DinoHunt] Clip '{name}' not found. Available: {string.Join(", ", clips.Select(c => c.name))}");
            return clip;
        }

        private static Vector3 MeasureBounds(GameObject prefab)
        {
            var go = Object.Instantiate(prefab);
            try
            {
                // Skinned body only — bundled props (spare weapons) would inflate the size.
                Renderer[] renderers = go.GetComponentsInChildren<SkinnedMeshRenderer>();
                if (renderers.Length == 0) renderers = go.GetComponentsInChildren<Renderer>();
                if (renderers.Length == 0) return Vector3.one;
                var b = renderers[0].bounds;
                foreach (var r in renderers) b.Encapsulate(r.bounds);
                return b.size;
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }

    /// <summary>Imports our raptor the way the game needs it, so nothing has to be set by hand.</summary>
    public sealed class RaptorImport : AssetPostprocessor
    {
        private const string Folder = "Assets/DinoHunt/Art/Raptor/";

        private void OnPreprocessModel()
        {
            if (assetPath != ArtSetup.OwnRaptorPath) return;
            var importer = (ModelImporter)assetImporter;
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importCameras = importer.importLights = false;
        }

        private void OnPreprocessAnimation()
        {
            if (assetPath != ArtSetup.OwnRaptorPath) return;
            var importer = (ModelImporter)assetImporter;
            ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
            foreach (ModelImporterClipAnimation clip in clips)
            {
                clip.name = clip.name.Substring(clip.name.LastIndexOf('|') + 1);
                clip.loopTime = clip.name == "Idle" || clip.name == "Stalk" || clip.name == "Run";
            }
            importer.clipAnimations = clips;
        }

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder)) return;
            var importer = (TextureImporter)assetImporter;
            if (assetPath.EndsWith("_normal.png")) importer.textureType = TextureImporterType.NormalMap;
            importer.maxTextureSize = 2048;
        }
    }
}
