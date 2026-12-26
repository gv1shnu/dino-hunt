using System.Linq;
using DinoHunt.View;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DinoHunt.Editor
{
    /// <summary>
    /// One-click wiring of the models into the Arena scene's Bootstrap: picks the clips by name and
    /// scales the raptor to roughly the footprint of the greybox capsule it replaces. Re-runnable after re-importing art.
    /// The models are our own; <see cref="RaptorImport"/> and <see cref="SoldierImport"/> set up their files.
    /// </summary>
    public static class ArtSetup
    {
        private const string ScenePath = "Assets/DinoHunt/Scenes/Arena.unity";
        public const string SoldierPath = "Assets/DinoHunt/Art/Soldier/Soldier.fbx";
        public const string RaptorPath = "Assets/DinoHunt/Art/Raptor/Raptor.fbx";
        public const string TrotPath = "Assets/DinoHunt/Art/Raptor/RaptorTrot.fbx"; // the same bones, and only this movement

        // Ground the feet cover at normal playback, in metres a second on a raptor 5 m long: 0.30 of its length in
        // the 40 frames of a stalking stride, 0.925 in the 16 of a running one. UnitModel mixes them for paces between.
        private const float RaptorLengthMetres = 5f, StalkSpeed = 0.30f * 5f * 30f / 40f, RunSpeed = 0.925f * 5f * 30f / 16f, TrotSpeed = 0.587f * 5f * 30f / 22f;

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
            float raptorScale = so.FindProperty("raptorVisualScale").floatValue;

            SoldierImport.MakeMaterials();
            WireSoldier(so.FindProperty("soldierModel"));

            // Raptors are long rather than tall: match their nose-to-tail length to ~2.2x the capsule scale.
            float length = raptorScale * 2.2f;
            SerializedProperty raptor = so.FindProperty("raptorModel");
            float perMetre = length / RaptorLengthMetres;
            RaptorImport.MakeMaterials();
            Fill(raptor, RaptorPath, idle: "Idle", move: "Run", action: "Bite",
                 targetLength: length, moveClipSpeed: RunSpeed * perMetre);
            var clips = AssetDatabase.LoadAllAssetsAtPath(RaptorPath).OfType<AnimationClip>().ToArray();
            raptor.FindPropertyRelative("stalk").objectReferenceValue = FindClip(clips, "Stalk");
            raptor.FindPropertyRelative("stalkClipSpeed").floatValue = StalkSpeed * perMetre;
            raptor.FindPropertyRelative("trot").objectReferenceValue = FindClip(AssetDatabase.LoadAllAssetsAtPath(TrotPath).OfType<AnimationClip>().ToArray(), "Trot");
            raptor.FindPropertyRelative("trotClipSpeed").floatValue = TrotSpeed * perMetre;
            raptor.FindPropertyRelative("lunge").objectReferenceValue = FindClip(clips, "Lunge");
            raptor.FindPropertyRelative("death").objectReferenceValue = FindClip(clips, "Death");
            raptor.FindPropertyRelative("yawOffset").floatValue = 180f;    // the file looks down -Z
            raptor.FindPropertyRelative("lift").floatValue = 0.326f;       // its origin is in the belly, this far above the soles
            raptor.FindPropertyRelative("actionFrom").floatValue = 0.2f;   // jaws shut 0.17 s after the strike lands
            raptor.FindPropertyRelative("lungeFrom").floatValue = 0.6f;    // just before take-off: the run-up is the charge itself
            raptor.FindPropertyRelative("lungeTo").floatValue = 1.3f;      // just after landing

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[DinoHunt] Art models wired into Bootstrap.");
        }

        private static void Fill(SerializedProperty slot, string path, string idle, string move, string action,
                                 float targetLength, float moveClipSpeed)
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

            var size = MeasureBounds(prefab);
            float scale = targetLength / Mathf.Max(0.001f, Mathf.Max(size.x, size.z));
            slot.FindPropertyRelative("scale").floatValue = scale;
            Debug.Log($"[DinoHunt] {path}: bounds={size} scale={scale:F2} clips={clips.Length}");
        }

        private static void WireSoldier(SerializedProperty slot)
        {
            slot.FindPropertyRelative("prefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(SoldierPath);
            slot.FindPropertyRelative("arms").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(SoldierImport.ArmsPath);
            slot.FindPropertyRelative("blue").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(SoldierImport.Folder + "SoldierBlue.mat");
            slot.FindPropertyRelative("red").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(SoldierImport.Folder + "SoldierRed.mat");
            var found = AssetDatabase.LoadAllAssetsAtPath(SoldierPath).OfType<AnimationClip>().ToArray();
            string[] names = System.Enum.GetNames(typeof(SoldierClip));
            SerializedProperty clips = slot.FindPropertyRelative("clips");
            clips.arraySize = names.Length;
            for (int i = 0; i < names.Length; i++) clips.GetArrayElementAtIndex(i).objectReferenceValue = FindClip(found, names[i]);
        }

        private static AnimationClip FindClip(AnimationClip[] clips, string name)
        {
            // Unity keeps hidden preview copies beside them, which no build contains.
            clips = clips.Where(c => !c.name.StartsWith("__preview__")).ToArray();
            var clip = clips.FirstOrDefault(c => c.name == name);
            if (clip == null) Debug.LogWarning($"[DinoHunt] Clip '{name}' not found. Available: {string.Join(", ", clips.Select(c => c.name))}");
            return clip;
        }

        private static Vector3 MeasureBounds(GameObject prefab)
        {
            var go = Object.Instantiate(prefab);
            try
            {
                Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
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

        // The leap carries the hips this far forward between these two moments. The simulation moves the
        // raptor, so the clip must not do it as well. Lengths of the model, seconds.
        private const float LungeTravel = 1.38f, TakeOff = 20f / 30f, Landing = 35f / 30f;

        /// <summary>One material for each name in the file. Only the skin has textures; the rest has no texture coordinates.</summary>
        public static void MakeMaterials()
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(ArtSetup.RaptorPath);
            Remap(importer, "RaptorSkin", Color.white, 0.18f, true);
            Remap(importer, "Mouth", new Color(0.44f, 0.14f, 0.13f), 0.75f, false);
            Remap(importer, "Teeth", new Color(0.87f, 0.81f, 0.68f), 0.7f, false);
            Remap(importer, "Claw", new Color(0.14f, 0.13f, 0.13f), 0.7f, false);
            AssetDatabase.SaveAssets();
            importer.SaveAndReimport();
        }

        private static void Remap(ModelImporter importer, string name, Color color, float smoothness, bool textured)
        {
            string path = $"{Folder}{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            if (textured)
            {
                m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "raptor_color.png"));
                m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "raptor_normal.png"));
                m.EnableKeyword("_NORMALMAP");
            }
            EditorUtility.SetDirty(m);
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), name), m);
        }

        private static bool Ours(string path) => path == ArtSetup.RaptorPath || path == ArtSetup.TrotPath;

        private void OnPreprocessModel()
        {
            if (!Ours(assetPath)) return;
            var importer = (ModelImporter)assetImporter;
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importCameras = importer.importLights = false;
            importer.isReadable = true; // RaptorBody cuts the head and the arms out of it
        }

        private void OnPreprocessAnimation()
        {
            if (!Ours(assetPath)) return;
            var importer = (ModelImporter)assetImporter;
            ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
            foreach (ModelImporterClipAnimation clip in clips)
            {
                clip.name = clip.name.Substring(clip.name.LastIndexOf('|') + 1);
                clip.loopTime = clip.name == "Idle" || clip.name == "Stalk" || clip.name == "Trot" || clip.name == "Run";
            }
            importer.clipAnimations = clips;
        }

        /// <summary>Take the forward travel out of the leap and leave the rest of the hips' movement as it is.</summary>
        private void OnPostprocessAnimation(GameObject root, AnimationClip clip)
        {
            if (assetPath != ArtSetup.RaptorPath || clip.name != "Lunge") return;
            foreach (EditorCurveBinding b in AnimationUtility.GetCurveBindings(clip))
            {
                if (!b.path.EndsWith("/hips") || !b.propertyName.StartsWith("m_LocalPosition")) continue;
                AnimationCurve was = AnimationUtility.GetEditorCurve(clip, b);
                float travel = was.Evaluate(clip.length) - was.Evaluate(0f);
                if (Mathf.Abs(travel) < LungeTravel * 0.5f) continue; // sideways or up
                var still = new AnimationCurve();
                for (int frame = 0; frame <= Mathf.RoundToInt(clip.length * 30f); frame++)
                {
                    float t = frame / 30f;
                    still.AddKey(t, was.Evaluate(t) - Mathf.Sign(travel) * LungeTravel * Mathf.InverseLerp(TakeOff, Landing, t));
                }
                AnimationUtility.SetEditorCurve(clip, b, still);
            }
        }

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder)) return;
            var importer = (TextureImporter)assetImporter;
            if (assetPath.EndsWith("_normal.png")) importer.textureType = TextureImporterType.NormalMap;
            importer.maxTextureSize = 2048;
            TextureImporterPlatformSettings web = importer.GetPlatformTextureSettings("WebGL"); // a quarter of the download
            web.overridden = true;
            web.maxTextureSize = 1024;
            importer.SetPlatformTextureSettings(web);
        }
    }

    /// <summary>Imports our soldier the way the game needs it.</summary>
    public sealed class SoldierImport : AssetPostprocessor
    {
        public const string Folder = "Assets/DinoHunt/Art/Soldier/", ArmsPath = Folder + "SoldierArms.fbx";

        /// <summary>One uniform for each team: the same soldier in blue cloth or red.</summary>
        public static void MakeMaterials()
        {
            Make("SoldierBlue", "soldier_blue.png");
            Make("SoldierRed", "soldier_red.png");
            AssetDatabase.SaveAssets();
        }

        private static void Make(string name, string picture)
        {
            string path = $"{Folder}{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetFloat("_Smoothness", 0.22f);
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + picture));
            m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "soldier_normal.png"));
            m.EnableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(m);
        }

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Folder)) return;
            var importer = (ModelImporter)assetImporter;
            importer.importCameras = importer.importLights = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None; // the team decides
            if (assetPath == ArmsPath)
            {
                importer.animationType = ModelImporterAnimationType.None;
                importer.isReadable = true; // PlayerArms gives it what the weapons' shader needs
                return;
            }
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.resampleCurves = true;
        }

        private void OnPreprocessAnimation()
        {
            if (assetPath != ArtSetup.SoldierPath) return;
            var importer = (ModelImporter)assetImporter;
            ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
            foreach (ModelImporterClipAnimation clip in clips)
            {
                clip.name = clip.name.Substring(clip.name.LastIndexOf('|') + 1);
                clip.loopTime = clip.name.EndsWith("Idle") || clip.name == "Aim" || clip.name == "Walk" || clip.name == "Jog" || clip.name.Contains("Run");
                clip.hasAdditiveReferencePose = clip.name.EndsWith("Fire") || clip.name == "Hurt"; // laid over whatever else it does
                clip.additiveReferencePoseFrame = clip.firstFrame;
            }
            importer.clipAnimations = clips;
        }

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder)) return;
            var importer = (TextureImporter)assetImporter;
            if (assetPath.EndsWith("_normal.png")) importer.textureType = TextureImporterType.NormalMap;
            importer.maxTextureSize = 2048;
            TextureImporterPlatformSettings web = importer.GetPlatformTextureSettings("WebGL");
            web.overridden = true;
            web.maxTextureSize = 1024;
            importer.SetPlatformTextureSettings(web);
        }
    }
}
