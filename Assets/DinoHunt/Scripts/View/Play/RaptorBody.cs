using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DinoHunt.View
{
    /// <summary>
    /// What a person playing a raptor sees of itself: the snout below the eyes and the two clawed hands, cut out
    /// of the same model everyone else sees and moved by hand rather than by its clips. Like the soldier's arms
    /// it is drawn small and close to the camera, so walls do not cut into it.
    /// </summary>
    public sealed class RaptorBody : MonoBehaviour
    {
        private const float Closeness = 0.3f;

        // Lengths of the model, whose nose points along -Z. The eyes look out from here.
        private static readonly Vector3 Eyes = new Vector3(0.017f, 0.300f, -0.385f);
        private static readonly string[] HeadBones = { "head", "jaw" }, LeftBones = { "forearm.L", "hand.L" }, RightBones = { "forearm.R", "hand.R" };

        /// <summary>One piece of the model that moves by itself: its first bone, and how that one rests.</summary>
        private sealed class Part
        {
            public Transform Bone;
            public Vector3 Place;
            public Quaternion Turn;
        }

        private readonly List<Mesh> _cut = new List<Mesh>();
        private Part _head, _left, _right, _jaw, _leftHand, _rightHand;
        private float _open, _biting = 9f, _swipe = 9f, _reach, _walked, _bob, _roar, _wide = 1f;
        private Vector2 _sway;
        private Quaternion _jawRest;
        private float _size; // of the whole model, in units for one length of it

        public static RaptorBody Attach(Transform camera, UnitModelSlot slot, float size)
        {
            var body = new GameObject("Raptor body").AddComponent<RaptorBody>();
            body.transform.SetParent(camera, false);
            Quaternion turn = Quaternion.Euler(0f, slot.yawOffset, 0f);
            float scale = slot.scale * size * Closeness;

            GameObject model = Instantiate(slot.prefab, body.transform, false);
            model.transform.localRotation = turn;
            model.transform.localScale = Vector3.one * scale;
            model.transform.localPosition = -(turn * (Eyes * scale));
            foreach (Animator a in model.GetComponentsInChildren<Animator>(true)) a.enabled = false;

            var skins = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var bones = new Dictionary<string, Transform>();
            foreach (SkinnedMeshRenderer s in skins) foreach (Transform b in s.bones) bones[b.name] = b;
            foreach (SkinnedMeshRenderer s in skins) body.Cut(s);

            Part At(string name) => new Part { Bone = bones[name], Place = body.transform.InverseTransformPoint(bones[name].position), Turn = Quaternion.Inverse(body.transform.rotation) * bones[name].rotation };
            body._head = At("head"); body._jaw = At("jaw");
            body._left = At("forearm.L"); body._leftHand = At("hand.L");
            body._right = At("forearm.R"); body._rightHand = At("hand.R");
            body._jawRest = bones["jaw"].localRotation;
            body._size = slot.scale * size;
            body.Pose(0f, Vector2.zero, 0f, false, false, false);
            return body;
        }

        /// <summary>Keep only the faces that belong to the head or to an arm, each hanging from its own first bone.</summary>
        private void Cut(SkinnedMeshRenderer skin)
        {
            var part = new int[skin.bones.Length]; // 0 = left out
            var first = new int[4];
            for (int i = 0; i < part.Length; i++)
            {
                string name = skin.bones[i].name;
                part[i] = System.Array.IndexOf(HeadBones, name) >= 0 ? 1 : System.Array.IndexOf(LeftBones, name) >= 0 ? 2 : System.Array.IndexOf(RightBones, name) >= 0 ? 3 : 0;
                if (name == "head") first[1] = i;
                if (name == "forearm.L") first[2] = i;
                if (name == "forearm.R") first[3] = i;
            }

            Mesh mesh = Instantiate(skin.sharedMesh);
            mesh.name = "First person " + skin.name;
            BoneWeight[] weights = mesh.boneWeights;
            var of = new int[weights.Length];
            for (int i = 0; i < weights.Length; i++)
            {
                BoneWeight w = weights[i];
                int p = of[i] = part[w.boneIndex0];
                if (p == 0) continue;
                if (part[w.boneIndex1] != p) w.boneIndex1 = first[p];
                if (part[w.boneIndex2] != p) w.boneIndex2 = first[p];
                if (part[w.boneIndex3] != p) w.boneIndex3 = first[p];
                weights[i] = w;
            }
            mesh.boneWeights = weights;
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                int[] all = mesh.GetTriangles(s);
                var keep = new List<int>();
                for (int t = 0; t < all.Length; t += 3)
                    if (of[all[t]] != 0 && of[all[t]] == of[all[t + 1]] && of[all[t]] == of[all[t + 2]]) { keep.Add(all[t]); keep.Add(all[t + 1]); keep.Add(all[t + 2]); }
                mesh.SetTriangles(keep, s);
            }
            _cut.Add(mesh);
            skin.sharedMesh = mesh;
            skin.localBounds = new Bounds(Vector3.zero, Vector3.one * 50f); // always before the camera
            skin.shadowCastingMode = ShadowCastingMode.Off;
        }

        // ---- what it does ----

        /// <summary>Jaws wide open and shut again.</summary>
        public void Bite() => _biting = 0f;

        /// <summary>Both hands rake forwards and down.</summary>
        public void Swipe() => _swipe = 0f;

        public void Roar() => _roar = 1.3f;

        /// <param name="look">Mouse movement of this frame.</param>
        /// <param name="pace">0 standing .. 1 at full charge.</param>
        public void Pose(float dt, Vector2 look, float pace, bool stalking, bool charging, bool leaping, float fieldOfView = 80f)
        {
            _wide = Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad) / Mathf.Tan(40f * Mathf.Deg2Rad);
            _walked += dt * Mathf.Lerp(5f, 17f, pace) * (pace > 0.02f ? 1f : 0f);
            _bob = Mathf.Lerp(_bob, Mathf.Min(1f, pace * 1.6f), 1f - Mathf.Exp(-8f * dt));
            _sway = Vector2.Lerp(_sway, Vector2.ClampMagnitude(look * 0.05f, 1f), 1f - Mathf.Exp(-10f * dt));
            _reach = Mathf.MoveTowards(_reach, leaping ? 1f : charging ? 0.45f : stalking ? 0.1f : 0f, dt * 6f);
            _biting += dt; _swipe += dt; _roar -= dt;

            // The jaws: open wide in a tenth of a second, snap, and hang a little open when it runs.
            float bite = _biting < 0.10f ? _biting / 0.10f : _biting < 0.17f ? 1f - (_biting - 0.10f) / 0.07f : 0f;
            float want = Mathf.Max(bite * 34f, leaping ? 30f : 0f, _roar > 0f ? 30f + Mathf.Sin(_roar * 60f) * 2f : 0f, charging ? 9f + Mathf.Sin(_walked) * 3f : 2f + Mathf.Sin(Time.time * 1.7f));
            _open = Mathf.Lerp(_open, want, 1f - Mathf.Exp(-45f * dt));

            float step = Mathf.Sin(_walked), lift = Mathf.Abs(Mathf.Cos(_walked));
            float lunge = _biting < 0.22f ? Mathf.Sin(_biting / 0.22f * Mathf.PI) : 0f;
            Vector3 nod = new Vector3(-_sway.x * 0.012f, -0.030f - 0.010f * lift * _bob, 0.010f + 0.028f * lunge);
            Set(_head, nod, Quaternion.Euler(4f + _sway.y * 3f - _open * 0.35f + 2f * step * _bob, _sway.x * 5f, _sway.x * -4f));
            _jaw.Bone.localRotation = _jawRest;
            _jaw.Bone.rotation = Quaternion.AngleAxis(_open, transform.right) * _jaw.Bone.rotation;

            float rake = _swipe < 0.32f ? Mathf.Sin(_swipe / 0.32f * Mathf.PI) : 0f;
            Arm(_left, _leftHand, -1f, step, rake);
            Arm(_right, _rightHand, 1f, -step, rake);
        }

        /// <summary>The elbow, where the arm is cut off, stays below the edge of the view however far the hand reaches.</summary>
        private void Arm(Part fore, Part hand, float side, float step, float rake)
        {
            Vector3 at = ArmPlace + new Vector3(0f, 0.004f * step * _bob + 0.008f * _reach + 0.012f * rake, 0.008f * step * _bob + 0.022f * _reach + 0.030f * rake);
            at.y *= _wide; // a wider view shows more at its lower edge
            at.x = side * (at.x - 0.022f * rake);
            float up = 5f * step * _bob + 16f * _reach + 20f * rake;
            Quaternion inward = transform.rotation * Quaternion.Euler(0f, side * (-8f - 14f * rake), side * 12f);
            fore.Bone.SetPositionAndRotation(transform.TransformPoint(at * (Closeness * _size)), inward * Quaternion.Euler(-36f - up * 0.8f, 0f, 0f) * fore.Turn);
            hand.Bone.rotation = inward * Quaternion.Euler(-10f - up * 0.6f + 30f * rake, 0f, 0f) * hand.Turn;
        }

        private static readonly Vector3 ArmPlace = new Vector3(0.090f, -0.090f, 0.034f); // lengths of the model, from the eyes

        private void Set(Part part, Vector3 off, Quaternion turn)
        {
            float full = Closeness * _size;
            part.Bone.SetPositionAndRotation(transform.TransformPoint(turn * part.Place + off * full), transform.rotation * turn * part.Turn);
        }

        private void OnDestroy()
        {
            foreach (Mesh m in _cut) Destroy(m);
        }
    }
}
