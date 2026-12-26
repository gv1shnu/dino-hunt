using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DinoHunt.Tests
{
    /// <summary>The raptor's three paces fit one another: the same bones, and feet that stand still on the ground.</summary>
    public sealed class RaptorArtTests
    {
        private const string Folder = "Assets/DinoHunt/Art/Raptor/";
        private GameObject _raptor;

        [SetUp]
        public void SetUp() => _raptor = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "Raptor.fbx"));

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_raptor);

        private static AnimationClip Clip(string file, string name) =>
            AssetDatabase.LoadAllAssetsAtPath(Folder + file).OfType<AnimationClip>().First(c => c.name == name);

        // Ground covered in one stride, in lengths of the model, as ArtSetup has it; and how much of the stride a foot surely stands.
        [TestCase("Raptor.fbx", "Stalk", 0.30f, 0.5f)]
        [TestCase("RaptorTrot.fbx", "Trot", 0.587f, 0.34f)]
        [TestCase("Raptor.fbx", "Run", 0.925f, 0.2f)]
        public void APlantedFoot_StaysWhereItIs(string file, string name, float stride, float stands)
        {
            AnimationClip clip = Clip(file, name);
            Assert.IsTrue(clip.isLooping, "goes round");
            Transform foot = _raptor.GetComponentsInChildren<Transform>().First(t => t.name == "toes.L");
            const int Steps = 120;
            float least = float.MaxValue, most = float.MinValue, low = float.MaxValue, high = float.MinValue;
            for (int i = 6; i < Steps * stands; i++)
            {
                float k = (float)i / Steps;
                clip.SampleAnimation(_raptor, clip.length * k);
                float along = foot.position.z - stride * k; // the file looks down -Z
                least = Mathf.Min(least, along);
                most = Mathf.Max(most, along);
                low = Mathf.Min(low, foot.position.y);
                high = Mathf.Max(high, foot.position.y);
            }
            Assert.Less(most - least, 0.012f, "slid along the ground");
            Assert.Less(high - low, 0.012f, "left the ground");
        }

        [Test]
        public void TheTrot_MovesTheRaptorsOwnBones()
        {
            Transform[] bones = _raptor.GetComponentsInChildren<Transform>();
            Vector3[] before = bones.Select(b => b.localPosition).ToArray();
            AnimationClip clip = Clip("RaptorTrot.fbx", "Trot");
            foreach (EditorCurveBinding b in AnimationUtility.GetCurveBindings(clip))
                if (b.path != "Keeps the rig one level down") // an empty object that never moves
                    Assert.IsNotNull(_raptor.transform.Find(b.path), b.path + " is not a bone of the raptor");
            clip.SampleAnimation(_raptor, clip.length * 0.3f);
            for (int i = 0; i < bones.Length; i++)
                if (bones[i].name != "hips") Assert.Less(Vector3.Distance(before[i], bones[i].localPosition), 0.003f, bones[i].name + " came loose");
        }
    }
}
