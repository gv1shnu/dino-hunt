using System;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace DinoHunt.View
{
    /// <summary>
    /// Inspector description of an art model for one unit type (soldier or raptor). Leaving
    /// <see cref="prefab"/> empty keeps the greybox capsule, so the project runs with no art imported.
    /// </summary>
    [Serializable]
    public sealed class UnitModelSlot
    {
        [Tooltip("Rigged model prefab (e.g. a Quaternius FBX). Empty = greybox capsule.")]
        public GameObject prefab;

        [Tooltip("Uniform scale applied to the model instance. Tune until it matches the capsule's footprint.")]
        public float scale = 1f;

        [Tooltip("Extra yaw (degrees) for models whose forward isn't +Z.")]
        public float yawOffset;

        [Tooltip("How far above its soles the model's origin lies, before scaling.")]
        public float lift;

        [Tooltip("Looping idle clip.")]
        public AnimationClip idle;

        [Tooltip("Looping run/walk clip.")]
        public AnimationClip move;

        [Tooltip("One-shot action clip (raptor bite / soldier shoot). Optional.")]
        public AnimationClip action;

        [Tooltip("Looping slow, low walk, used below running speed. Optional: without it the move clip covers every speed.")]
        public AnimationClip stalk;

        [Tooltip("Looping pace between the stalk and the run. Optional: without it those two are mixed.")]
        public AnimationClip trot;

        [Tooltip("One-shot leap at the end of a charge. Optional.")]
        public AnimationClip lunge;

        [Tooltip("One-shot fall; the last pose is held. Optional: without it the dead vanish at once.")]
        public AnimationClip death;

        [Tooltip("Seconds into the action clip to start from, so its moment of contact falls close to the strike.")]
        public float actionFrom;

        [Tooltip("The part of the lunge clip to play, in seconds. To 0 = until its end.")]
        public float lungeFrom, lungeTo;

        [Tooltip("World speed (units/s) at which the stalk clip plays at 1x.")]
        public float stalkClipSpeed = 3f;

        [Tooltip("World speed (units/s) at which the trot clip plays at 1x.")]
        public float trotClipSpeed = 4f;

        [Tooltip("World speed (units/s) at which the move clip plays at 1x. Faster/slower movement speeds the clip up/down.")]
        public float moveClipSpeed = 6f;

        [Tooltip("Only material slots whose name contains this text get the team tint (e.g. the uniform). Empty = tint every slot.")]
        public string tintMaterialFilter = "";

        [Tooltip("Child objects to hide by exact name (e.g. the spare weapons a character pack bundles on the hand bone).")]
        public string[] hideNodes = Array.Empty<string>();

        public bool HasModel => prefab != null;
    }

    /// <summary>
    /// Runtime driver for an instantiated art model: strips physics, applies a team tint, and blends
    /// idle, stalk, trot and move by speed, with one-shots (action, lunge, death) on top, in a tiny
    /// PlayableGraph (no AnimatorController asset needed).
    /// Pure presentation — reads positions the view already has and never touches the Simulation.
    /// </summary>
    public sealed class UnitModel : MonoBehaviour
    {
        private const float BlendRate = 8f, Ease = 0.12f;
        private static readonly int GltfBaseColor = Shader.PropertyToID("baseColorFactor");

        private UnitModelSlot _slot;
        private float _clipSpeed, _stalkSpeed, _trotSpeed;
        private PlayableGraph _graph;
        private AnimationMixerPlayable _mixer;
        private AnimationClipPlayable _idle, _move, _stalk, _trot;
        private readonly AnimationClipPlayable[] _once = new AnimationClipPlayable[3]; // action, lunge, death
        private int _playing = -1;
        private float _playingTime, _playingWeight;
        private bool _biteNext;
        private float _moveWeight, _stride;
        private Vector3 _lastPos;
        private float _speed;

        public static UnitModel Spawn(UnitModelSlot slot, Transform parent, Color? tint, float size = 1f)
        {
            var go = Instantiate(slot.prefab, parent, false);
            go.name = "Model";
            go.transform.localPosition = Vector3.up * (slot.lift * slot.scale);
            go.transform.localRotation = Quaternion.Euler(0f, slot.yawOffset, 0f);
            go.transform.localScale = Vector3.one * slot.scale;

            // Visualization only: imported models often carry colliders, which would block the
            // line-of-sight raycasts and leak non-determinism into the sim.
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
            foreach (var rb in go.GetComponentsInChildren<Rigidbody>(true)) Destroy(rb);

            if (slot.hideNodes != null && slot.hideNodes.Length > 0)
                foreach (var t in go.GetComponentsInChildren<Transform>(true))
                    if (Array.IndexOf(slot.hideNodes, t.name) >= 0) t.gameObject.SetActive(false);

            // A leap or a fall carries the body out of the box it was measured in, and it would vanish at the screen's edge.
            foreach (var skin in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Bounds box = skin.localBounds;
                box.Expand(box.size.magnitude * 0.5f);
                skin.localBounds = box;
            }

            if (tint.HasValue) ApplyTint(go, tint.Value, slot.tintMaterialFilter);

            var model = go.AddComponent<UnitModel>();
            model._clipSpeed = slot.moveClipSpeed * size; // smaller legs cover less ground per stride
            model._stalkSpeed = slot.stalkClipSpeed * size;
            model._trotSpeed = slot.trotClipSpeed * size;
            model.Init(slot);
            return model;
        }

        private static void ApplyTint(GameObject go, Color tint, string filter)
        {
            var block = new MaterialPropertyBlock();
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null) continue;
                    if (!string.IsNullOrEmpty(filter) &&
                        m.name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;

                    // Multiply the slot's own color by the tint so texture detail survives.
                    // glTFast shaders name their albedo "baseColorFactor"; URP/Standard use _BaseColor/_Color.
                    Color baseColor = m.HasProperty(GltfBaseColor) ? m.GetColor(GltfBaseColor)
                                    : m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor")
                                    : m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;
                    Color c = string.IsNullOrEmpty(filter) ? baseColor * tint : tint;
                    c.a = baseColor.a;

                    r.GetPropertyBlock(block, i);
                    block.SetColor(GltfBaseColor, c);
                    block.SetColor("_BaseColor", c);
                    block.SetColor("_Color", c);
                    r.SetPropertyBlock(block, i);
                }
            }
        }

        private void Init(UnitModelSlot slot)
        {
            _slot = slot;
            _lastPos = transform.position;
            if (slot.idle == null && slot.move == null) return;

            var animator = GetComponentInChildren<Animator>();
            if (animator == null) animator = gameObject.AddComponent<Animator>();
            animator.applyRootMotion = false; // the sim owns position

            _graph = PlayableGraph.Create($"{name}_Anim");
            _graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            _mixer = AnimationMixerPlayable.Create(_graph, 7);
            _idle = Connect(slot.idle, 0, 1f);
            _move = Connect(slot.move, 1, 0f);
            _stalk = Connect(slot.stalk, 2, 0f);
            _once[0] = Connect(slot.action, 3, 0f);
            _once[1] = Connect(slot.lunge, 4, 0f);
            _once[2] = Connect(slot.death, 5, 0f);
            _trot = Connect(slot.trot, 6, 0f);

            var output = AnimationPlayableOutput.Create(_graph, "Anim", animator);
            output.SetSourcePlayable(_mixer);
            // Desync identical units so a squad doesn't run in lockstep.
            _stride = UnityEngine.Random.value;
            if (_stalk.IsValid() && _move.IsValid())
            {
                _stalk.SetSpeed(0);
                _move.SetSpeed(0);
                if (_trot.IsValid()) _trot.SetSpeed(0);
            }
            else if (_move.IsValid() && slot.move.length > 0f)
                _move.SetTime(UnityEngine.Random.value * slot.move.length);
            _graph.Play();
        }

        private AnimationClipPlayable Connect(AnimationClip clip, int input, float weight)
        {
            if (clip == null) return default;
            var p = AnimationClipPlayable.Create(_graph, clip);
            _graph.Connect(p, 0, _mixer, input);
            _mixer.SetInputWeight(input, weight);
            return p;
        }

        /// <summary>Play the one-shot action clip (bite/shoot) over the locomotion blend. In the middle of a leap it waits for the landing.</summary>
        public void TriggerAction()
        {
            if (_playing == 1) _biteNext = true;
            else PlayOnce(0);
        }

        /// <summary>Leap at the prey. Nothing happens for a model without that clip.</summary>
        public void TriggerLunge() => PlayOnce(1);

        /// <summary>Fall and stay down. False when the model has no such clip, so the caller can remove it instead.</summary>
        public bool Die()
        {
            if (!_once[2].IsValid()) return false;
            PlayOnce(2);
            return true;
        }

        private void PlayOnce(int clip)
        {
            if (!_once[clip].IsValid() || _playing == 2) return;
            if (_playing >= 0) _mixer.SetInputWeight(3 + _playing, 0f);
            _playing = clip;
            _playingTime = 0f;
            _biteNext = false;
            _once[clip].SetTime(From(clip));
        }

        private float From(int clip) => clip == 0 ? _slot.actionFrom : clip == 1 ? _slot.lungeFrom : 0f;

        private void LateUpdate()
        {
            if (!_graph.IsValid()) return;

            float dt = Time.deltaTime;
            if (dt > 0f)
            {
                Vector3 delta = transform.position - _lastPos;
                delta.y = 0f;
                _speed = Mathf.Lerp(_speed, delta.magnitude / dt, 1f - Mathf.Exp(-BlendRate * dt));
            }
            _lastPos = transform.position;

            float slowest = _stalk.IsValid() ? _stalkSpeed : _clipSpeed;
            float targetMove = _move.IsValid() ? Mathf.Clamp01(_speed / (slowest * 0.3f)) : 0f;
            if (!_idle.IsValid()) targetMove = 1f;
            _moveWeight = Mathf.MoveTowards(_moveWeight, targetMove, dt * BlendRate * 0.5f);
            // How much of each pace: only ever two neighbours at a time, and all of it in one at that pace's own speed.
            float walk = _stalk.IsValid() ? 1f - Mathf.InverseLerp(_stalkSpeed, _trot.IsValid() ? _trotSpeed : _clipSpeed, _speed) : 0f;
            float run = !_stalk.IsValid() ? 1f : _trot.IsValid() ? Mathf.InverseLerp(_trotSpeed, _clipSpeed, _speed) : 1f - walk;
            float trot = 1f - walk - run;
            if (_stalk.IsValid() && _move.IsValid())
            {
                // The gaits keep step: one place in the stride for all of them, moved on by the ground
                // covered. So a pace between a stalk and a run is a true mixture, and the feet do not slide.
                float walkLength = _slot.stalk.length, runLength = _slot.move.length, trotLength = _trot.IsValid() ? _slot.trot.length : 0f;
                float stride = _stalkSpeed * walkLength * walk + _trotSpeed * trotLength * trot + _clipSpeed * runLength * run;
                _stride = Mathf.Repeat(_stride + _speed * dt / Mathf.Max(0.01f, stride), 1f);
                _stalk.SetTime(_stride * walkLength);
                _move.SetTime(_stride * runLength);
                if (_trot.IsValid()) _trot.SetTime(_stride * trotLength);
            }
            else if (_move.IsValid()) _move.SetSpeed(StrideRate(_clipSpeed));

            if (_playing >= 0)
            {
                _playingTime += dt;
                float length = (_playing == 1 && _slot.lungeTo > 0f ? _slot.lungeTo : _once[_playing].GetAnimationClip().length) - From(_playing);
                // Ease in/out over a short window so a one-shot doesn't pop. The dead hold their last pose.
                float left = _playing == 2 ? Ease : length - _playingTime;
                _playingWeight = Mathf.Clamp01(Mathf.Min(_playingTime, left) / Ease);
                if (_playing == 2 && _playingTime >= length)
                {
                    _once[2].SetTime(length - 0.001f);
                    _once[2].SetSpeed(0);
                }
                _mixer.SetInputWeight(3 + _playing, _playingWeight);
                if (_biteNext && left <= Ease) PlayOnce(0);
                else if (left <= 0f) _playing = -1;
            }

            float loco = 1f - (_playing >= 0 ? _playingWeight : 0f);
            _mixer.SetInputWeight(0, loco * (1f - _moveWeight));
            _mixer.SetInputWeight(1, loco * _moveWeight * run);
            _mixer.SetInputWeight(2, loco * _moveWeight * walk);
            _mixer.SetInputWeight(6, loco * _moveWeight * trot);
        }

        /// <summary>How fast to play a walking clip so the feet keep up with the ground.</summary>
        private float StrideRate(float clipSpeed) => Mathf.Clamp(_speed / Mathf.Max(0.01f, clipSpeed), 0.5f, 2f);

        private void OnDestroy()
        {
            if (_graph.IsValid()) _graph.Destroy();
        }
    }
}
