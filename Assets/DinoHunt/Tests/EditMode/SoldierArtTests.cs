using System;
using System.Collections.Generic;
using System.Linq;
using DinoHunt.View;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DinoHunt.Tests
{
    /// <summary>The soldier's file has every movement the game asks for, and its feet stand still on the ground.</summary>
    public sealed class SoldierArtTests
    {
        private const string Path = "Assets/DinoHunt/Art/Soldier/Soldier.fbx";
        private readonly Dictionary<string, AnimationClip> _clips = new Dictionary<string, AnimationClip>();
        private GameObject _soldier;

        [SetUp]
        public void SetUp()
        {
            foreach (AnimationClip c in AssetDatabase.LoadAllAssetsAtPath(Path).OfType<AnimationClip>())
                if (!c.name.StartsWith("__preview__")) _clips[c.name] = c;
            _soldier = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Path));
        }

        [TearDown]
        public void TearDown() => UnityEngine.Object.DestroyImmediate(_soldier);

        [Test]
        public void EveryMovement_IsInTheFile()
        {
            foreach (string name in Enum.GetNames(typeof(SoldierClip))) Assert.IsTrue(_clips.ContainsKey(name), name + " is missing");
        }

        [TestCase("Walk", 2.2f, 0f, 1f)]
        [TestCase("Jog", 4f, 0f, 1f)]
        [TestCase("Run", 5.5f, 0f, 1f)]
        [TestCase("RunBack", 4f, 0f, -1f)]
        [TestCase("RunLeft", 4f, -1f, 0f)]
        [TestCase("RunRight", 4f, 1f, 0f)]
        public void APlantedFoot_StaysWhereItIs(string name, float speed, float right, float ahead)
        {
            Transform toe = _soldier.GetComponentsInChildren<Transform>().First(t => t.name == "LeftToes");
            AnimationClip clip = _clips[name];
            const int Steps = 120;
            var places = new Vector3[Steps];
            for (int i = 0; i < Steps; i++)
            {
                float t = clip.length * i / Steps;
                clip.SampleAnimation(_soldier, t);
                places[i] = toe.position + new Vector3(right, 0f, ahead) * (speed * t);
            }
            // The clips begin as the left foot comes down. It stands for at least a fifth of the stride.
            float slid = 0f;
            for (int i = 4; i < Steps / 5; i++)
                slid = Mathf.Max(slid, new Vector2(places[i].x - places[4].x, places[i].z - places[4].z).magnitude);
            Assert.Less(slid, 0.012f, "metres slid while planted");
        }

        [Test]
        public void TheLeftHand_StaysOnTheRifle()
        {
            Transform Bone(string n) => _soldier.GetComponentsInChildren<Transform>().First(t => t.name == n);
            foreach (string name in new[] { "Aim", "AimUp", "Run", "Walk", "Idle" })
            {
                _clips[name].SampleAnimation(_soldier, _clips[name].length * 0.4f);
                Vector3 gun = Bone("Gun").position, along = (Bone("GunMuzzle").position - gun).normalized, hand = Bone("LeftMiddleProximal").position;
                float off = Vector3.Cross(hand - gun, along).magnitude;
                Assert.Less(off, 0.12f, name + ": metres between the fingers and the barrel's line");
            }
        }
    }
}
