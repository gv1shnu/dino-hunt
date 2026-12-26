using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace DinoHunt.View
{
    /// <summary>Every movement in the soldier's file, by the name it has there.</summary>
    public enum SoldierClip
    {
        Idle, Walk, Jog, Run, RunBack, RunLeft, RunRight, DeathBack, DeathFront, PickUp, // the whole body
        Aim, AimUp, AimDown, EggIdle, EggRun, Reload,                              // from the waist up
        Fire, EggFire, Hurt                                                        // added on top of the others
    }

    /// <summary>The soldier's art. Without a prefab a greybox capsule stands in, so the project runs with no art imported.</summary>
    [Serializable]
    public sealed class SoldierSlot
    {
        public GameObject prefab;

        [Tooltip("The forearms cut out around the weapons, for a person's own hands.")]
        public GameObject arms;

        public Material blue, red;

        [Tooltip("One for each SoldierClip, in that order.")]
        public AnimationClip[] clips = Array.Empty<AnimationClip>();

        public bool HasModel => prefab != null;
    }

    /// <summary>
    /// One soldier as others see it. The legs go the way it moves and the upper body does what its hands do:
    /// carry the rifle, aim it, change the magazine, or hold an egg and a pistol. Reads what it is told and
    /// never touches the simulation.
    /// </summary>
    public sealed class SoldierModel : MonoBehaviour
    {
        // Metres one full stride covers, measured where the clips were made: a planted foot stays where it is.
        private const float WalkStride = 2.2f * 22f / 30f, JogStride = 4f * 20f / 30f, RunStride = 5.5f * 20f / 30f, OtherStride = 4f * 18f / 30f;
        // Two paces mixed make the feet slide, so each has its own speeds and only the narrow gaps between are mixed.
        private const float WalkTo = 3f, JogFrom = 3.5f, JogTo = 4.5f, RunFrom = 5f;
        private const float FarOff = 0.075f; // share of the screen's height below which the light mesh does
        private const int Whole = (int)SoldierClip.PickUp + 1, Upper = (int)SoldierClip.Reload + 1 - Whole;
        private static readonly string[] Waist = { "Spine", "Chest", "UpperChest" };

        private SoldierSlot _slot;
        private PlayableGraph _graph;
        private AnimationLayerMixerPlayable _layers;
        private AnimationMixerPlayable _whole, _upper;
        private AnimationClipPlayable[] _clips;
        private readonly float[] _weights = new float[Whole], _hands = new float[Upper];
        private readonly float[] _played = { 9f, 9f, 9f }; // seconds since each added clip began

        private Transform _rifle, _pistol, _slide, _magazine, _rifleFlash, _pistolFlash, _gunBone, _magBone, _slingBone, _muzzle, _egg, _eggUp, _eggFront;
        private readonly Transform[] _waist = new Transform[3];
        private float _metre; // world units
        private Vector3 _lastPlace;
        private Vector3 _pace; // metres a second
        private float _stride, _moving, _turn, _aiming, _holding, _reloading, _pickedUp = 9f, _flash, _diedFor = -1f;
        private bool _hadEgg, _slung;
        private SoldierClip _death;

        /// <summary>What it does with its hands. Set every frame by whoever knows.</summary>
        public Vector3? AimAt { get; set; }
        public bool HasEgg { get; set; }
        /// <summary>0 to 1 through a change of magazine, below 0 when there is none.</summary>
        public float Reloading { get; set; } = -1f;

        /// <summary>Where shots leave from.</summary>
        public Vector3 Muzzle => (_slung ? _pistolFlash : _rifleFlash).position;

        /// <summary>What lies in its arm. The model keeps it there.</summary>
        public Transform Egg { get; set; }

        /// <summary>unitsPerMetre is the size to draw it at; parent has its own scale, which counts as well.</summary>
        public static SoldierModel Spawn(SoldierSlot slot, Transform parent, bool blue, float unitsPerMetre, float brightness = 1f)
        {
            GameObject go = Instantiate(slot.prefab, parent, false);
            go.name = "Model";
            go.transform.localScale = Vector3.one * unitsPerMetre;
            var model = go.AddComponent<SoldierModel>();
            model._slot = slot;
            model._metre = go.transform.lossyScale.y;
            model.Dress(blue ? slot.blue : slot.red, brightness);
            model.TakeUpArms();
            model.StartMoving();
            return model;
        }

        private void Dress(Material uniform, float brightness)
        {
            var bright = new MaterialPropertyBlock();
            bright.SetColor("_BaseColor", uniform.GetColor("_BaseColor") * brightness);
            Renderer near = null, far = null;
            foreach (SkinnedMeshRenderer skin in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                skin.sharedMaterial = uniform;
                skin.quality = SkinQuality.Bone4;
                if (brightness != 1f) skin.SetPropertyBlock(bright);
                Bounds box = skin.localBounds; // a fall carries the body out of the box it was measured in
                box.Expand(box.size.magnitude * 0.6f);
                skin.localBounds = box;
                if (skin.name == "SoldierFar") far = skin; else near = skin;
            }
            if (near == null || far == null) return;
            var group = gameObject.AddComponent<LODGroup>();
            group.SetLODs(new[] { new LOD(FarOff, new[] { near }), new LOD(0f, new[] { far }) });
            group.RecalculateBounds();
        }

        private Transform Bone(string name)
        {
            foreach (Transform t in GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            throw new InvalidOperationException("The soldier's file has no bone " + name);
        }

        /// <summary>Put the rifle, the pistol and the magazine on their bones, which mark a point, a way forward and a way up.</summary>
        private void TakeUpArms()
        {
            for (int i = 0; i < _waist.Length; i++) _waist[i] = Bone(Waist[i]);
            _gunBone = Bone("Gun"); _magBone = Bone("Mag"); _slingBone = Bone("Sling"); _muzzle = Bone("GunMuzzle");
            _egg = Bone("Egg"); _eggUp = Bone("EggUp"); _eggFront = Bone("EggFront");
            Vector3 at = _gunBone.position;
            Quaternion along = Quaternion.LookRotation(_muzzle.position - at, Bone("GunUp").position - at);

            Transform Hang(string name, Transform bone)
            {
                var t = new GameObject(name).transform;
                t.SetPositionAndRotation(at, along);
                t.localScale = Vector3.one * _metre;
                t.SetParent(bone, true);
                return t;
            }
            _rifle = Hang("Rifle", _gunBone);
            GunShapes.WorldPart("RifleBody", _rifle, GunShapes.Rifle);
            _rifleFlash = GunShapes.WorldPart("RifleFlash", _rifle, GunShapes.Flash, false);
            _rifleFlash.localPosition = GunShapes.RifleMuzzle;
            _magazine = Hang("Magazine", _magBone);
            GunShapes.WorldPart("RifleMagazine", _magazine, GunShapes.Magazine);
            _pistol = Hang("Pistol", _gunBone);
            GunShapes.WorldPart("PistolBody", _pistol, GunShapes.Pistol);
            _slide = GunShapes.WorldPart("PistolSlide", _pistol, GunShapes.Slide);
            _pistolFlash = GunShapes.WorldPart("PistolFlash", _pistol, GunShapes.Flash, false);
            _pistolFlash.localPosition = GunShapes.PistolMuzzle;
            _pistolFlash.localScale = Vector3.one * 0.7f;
            _rifleFlash.gameObject.SetActive(false);
            _pistolFlash.gameObject.SetActive(false);
            _gunPlace = _rifle.localPosition; _gunTurn = _rifle.localRotation;
            _magPlace = _magazine.localPosition; _magTurn = _magazine.localRotation;
            _onBack = Quaternion.Inverse(_slingBone.rotation) * Quaternion.LookRotation(transform.rotation * new Vector3(-0.5f, -1f, 0f), transform.rotation * Vector3.back);
            _hangsAt = _slingBone.InverseTransformPoint(_slingBone.position + transform.rotation * new Vector3(0.03f, 0.10f, 0f) * _metre);
            Sling(false);
        }

        private Vector3 _gunPlace, _magPlace, _hangsAt;
        private Quaternion _gunTurn, _magTurn, _onBack;

        /// <summary>The rifle goes on the back while an egg is in the arm, and the pistol comes out.</summary>
        private void Sling(bool slung)
        {
            _slung = slung;
            _rifle.SetParent(slung ? _slingBone : _gunBone, true);
            _rifle.localPosition = slung ? _hangsAt : _gunPlace;
            _rifle.localRotation = slung ? _onBack : _gunTurn;
            _magazine.SetParent(slung ? _rifle : _magBone, true);
            _magazine.localPosition = slung ? Vector3.zero : _magPlace;
            _magazine.localRotation = slung ? Quaternion.identity : _magTurn;
            _pistol.gameObject.SetActive(slung);
        }

        private void StartMoving()
        {
            _lastPlace = transform.position;
            _stride = UnityEngine.Random.value; // a squad does not run in step
            var animator = GetComponentInChildren<Animator>();
            if (animator == null) animator = gameObject.AddComponent<Animator>();
            animator.applyRootMotion = false; // the simulation owns the place
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate; // the waist is turned on from where the clips leave it

            var hands = new AvatarMask();
            var all = new List<Transform>(animator.GetComponentsInChildren<Transform>(true));
            hands.transformCount = all.Count;
            for (int i = 0; i < all.Count; i++)
            {
                hands.SetTransformPath(i, PathOf(all[i], animator.transform));
                hands.SetTransformActive(i, all[i].IsChildOf(_waist[0]));
            }

            _graph = PlayableGraph.Create("Soldier");
            _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            _layers = AnimationLayerMixerPlayable.Create(_graph, 5);
            _whole = AnimationMixerPlayable.Create(_graph, Whole);
            _upper = AnimationMixerPlayable.Create(_graph, Upper);
            _clips = new AnimationClipPlayable[_slot.clips.Length];
            for (int i = 0; i < _clips.Length; i++)
            {
                _clips[i] = AnimationClipPlayable.Create(_graph, _slot.clips[i]);
                _clips[i].SetApplyFootIK(false);
                _clips[i].SetSpeed(0); // told the time every frame
                if (i < Whole) _graph.Connect(_clips[i], 0, _whole, i);
                else if (i < Whole + Upper) _graph.Connect(_clips[i], 0, _upper, i - Whole);
            }
            _graph.Connect(_whole, 0, _layers, 0);
            _graph.Connect(_upper, 0, _layers, 1);
            _layers.SetLayerMaskFromAvatarMask(1, hands);
            for (int i = 0; i < 3; i++)
            {
                _graph.Connect(_clips[(int)SoldierClip.Fire + i], 0, _layers, 2 + i);
                _layers.SetLayerAdditive((uint)(2 + i), true);
                _layers.SetLayerMaskFromAvatarMask((uint)(2 + i), hands);
            }
            _layers.SetInputWeight(0, 1f);
            _whole.SetInputWeight(0, 1f);
            _weights[0] = 1f;
            var output = AnimationPlayableOutput.Create(_graph, "Soldier", animator);
            output.SetSourcePlayable(_layers);
            _graph.Play();
        }

        private static string PathOf(Transform t, Transform root)
        {
            string path = "";
            for (; t != root; t = t.parent) path = path.Length == 0 ? t.name : t.name + "/" + path;
            return path;
        }

        public void Fire()
        {
            _played[_slung ? 1 : 0] = 0f;
            _flash = 0.045f;
            Transform flash = _slung ? _pistolFlash : _rifleFlash;
            flash.localRotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.value * 360f);
        }

        public void Hurt() => _played[2] = 0f;

        /// <summary>Fall and stay down: on its face when it was running forward, or on its back.</summary>
        public void Die()
        {
            if (_diedFor >= 0f) return;
            _diedFor = 0f;
            Vector3 ahead = transform.parent.InverseTransformDirection(_pace);
            _death = ahead.z > 2.5f || ahead.sqrMagnitude < 1f && UnityEngine.Random.value < 0.4f ? SoldierClip.DeathFront : SoldierClip.DeathBack;
        }

        private float Length(SoldierClip clip) => _slot.clips[(int)clip].length;
        private void At(SoldierClip clip, float seconds) => _clips[(int)clip].SetTime(seconds);

        private void LateUpdate()
        {
            if (!_graph.IsValid()) return;
            float dt = Time.deltaTime;
            if (dt > 0f)
            {
                Vector3 step = (transform.position - _lastPlace) / _metre; step.y = 0f;
                if (step.magnitude > 3f) step = Vector3.zero; // put somewhere else, not run there
                _pace = Vector3.Lerp(_pace, step / dt, 1f - Mathf.Exp(-12f * dt));
                _lastPlace = transform.position;
                Move(dt, step.magnitude);
                UseHands(dt);
            }
            _graph.Evaluate(0f); // here rather than by itself, so that the feet are where the body has just gone
            if (_diedFor < 0f) TurnWaist();
            if (Egg != null && HasEgg)
                Egg.SetPositionAndRotation(_egg.position, Quaternion.LookRotation(_eggFront.position - _egg.position, _eggUp.position - _egg.position));
            _flash -= dt;
            _rifleFlash.gameObject.SetActive(!_slung && _flash > 0f);
            _pistolFlash.gameObject.SetActive(_slung && _flash > 0f);
            _slide.localPosition = Vector3.back * (0.032f * Mathf.Clamp01(1f - _played[1] / 0.09f));
        }

        private readonly float[] _want = new float[Whole];

        /// <summary>The legs: which way it goes, how fast, and one place in the stride for all of it.</summary>
        private void Move(float dt, float step)
        {
            Vector3 ahead = transform.parent.InverseTransformDirection(_pace);
            float speed = _pace.magnitude, way = Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg, off = Mathf.Abs(way);
            Array.Clear(_want, 0, _want.Length);
            float turn = 0f;
            if (_diedFor >= 0f)
            {
                _diedFor += dt;
                _want[(int)_death] = 1f;
                At(_death, Mathf.Min(_diedFor, Length(_death) - 0.001f));
            }
            else if (_moving > 0f || speed > 0.25f)
            {
                // Whichever of the four ways is nearest, with the hips turned for the rest of the angle.
                SoldierClip main = off < 60f ? SoldierClip.Run : off > 120f ? SoldierClip.RunBack : way < 0f ? SoldierClip.RunLeft : SoldierClip.RunRight;
                turn = off < 60f ? way : off > 120f ? way - Mathf.Sign(way) * 180f : way - Mathf.Sign(way) * 90f;
                bool forward = main == SoldierClip.Run;
                float jog = forward ? Mathf.InverseLerp(WalkTo, JogFrom, speed) : 1f, run = forward ? Mathf.InverseLerp(JogTo, RunFrom, speed) : 1f;
                _want[(int)main] = run;
                _want[(int)SoldierClip.Jog] += jog * (1f - run);
                _want[(int)SoldierClip.Walk] += 1f - jog;
            }
            _moving = Mathf.MoveTowards(_moving, speed > 0.25f && _diedFor < 0f ? Mathf.Clamp01(speed / 0.7f) : 0f, dt * 6f);
            _turn = Mathf.MoveTowardsAngle(_turn, speed > 0.4f ? turn : 0f, dt * 360f);
            transform.localRotation = Quaternion.Euler(0f, _turn, 0f);

            _pickedUp += dt;
            bool stoops = _pickedUp < Length(SoldierClip.PickUp) && _diedFor < 0f;
            float stay = 1f - _moving;
            if (_diedFor < 0f)
            {
                for (int i = 0; i < Whole; i++) _want[i] *= _moving;
                float bend = stoops ? Mathf.Clamp01(Mathf.Min(_pickedUp, Length(SoldierClip.PickUp) - _pickedUp) / 0.12f) : 0f;
                _want[(int)SoldierClip.PickUp] = stay * bend;
                _want[(int)SoldierClip.Idle] = stay * (1f - bend);
            }
            if (stoops) At(SoldierClip.PickUp, _pickedUp);

            float sum = 0f, blend = 1f - Mathf.Exp(-(_diedFor >= 0f ? 22f : 14f) * dt);
            for (int i = 0; i < Whole; i++) sum += _weights[i] = Mathf.Lerp(_weights[i], _want[i], blend);
            for (int i = 0; i < Whole; i++) _whole.SetInputWeight(i, _weights[i] /= sum);

            float w = _weights[(int)SoldierClip.Walk], j = _weights[(int)SoldierClip.Jog], r = _weights[(int)SoldierClip.Run];
            float o = _weights[(int)SoldierClip.RunBack] + _weights[(int)SoldierClip.RunLeft] + _weights[(int)SoldierClip.RunRight];
            float reach = w + j + r + o < 0.01f ? RunStride : (w * WalkStride + j * JogStride + r * RunStride + o * OtherStride) / (w + j + r + o);
            _stride = Mathf.Repeat(_stride + step / reach, 1f);
            for (SoldierClip c = SoldierClip.Walk; c <= SoldierClip.RunRight; c++) At(c, _stride * Length(c));
            At(SoldierClip.EggRun, _stride * Length(SoldierClip.EggRun));
            At(SoldierClip.Idle, Mathf.Repeat(Time.time + _seed, Length(SoldierClip.Idle)));
            At(SoldierClip.Aim, Mathf.Repeat(Time.time + _seed, Length(SoldierClip.Aim)));
            At(SoldierClip.EggIdle, Mathf.Repeat(Time.time + _seed, Length(SoldierClip.EggIdle)));
        }

        private float _seed, _pitch;
        private void Awake() => _seed = UnityEngine.Random.value * 4f;

        /// <summary>The upper body: over the running clips' own way of carrying the rifle comes aiming, reloading or the egg.</summary>
        private void UseHands(float dt)
        {
            if (HasEgg && !_hadEgg) _pickedUp = 0f;
            if (HasEgg != _hadEgg) { _hadEgg = HasEgg; Sling(HasEgg); }
            bool dead = _diedFor >= 0f, change = Reloading >= 0f && !HasEgg && !dead;
            _holding = Mathf.MoveTowards(_holding, HasEgg && !dead ? 1f : 0f, dt / 0.2f);
            _reloading = Mathf.MoveTowards(_reloading, change ? 1f : 0f, dt / 0.15f);
            _aiming = Mathf.MoveTowards(_aiming, AimAt.HasValue && !dead ? 1f : 0f, dt / 0.22f);
            if (change) At(SoldierClip.Reload, Mathf.Clamp01(Reloading) * (Length(SoldierClip.Reload) - 0.001f));

            float steep = 0f;
            if (AimAt.HasValue)
            {
                Vector3 to = AimAt.Value - _gunBone.position;
                steep = Mathf.Clamp(Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg, -50f, 50f);
            }
            _pitch = Mathf.Lerp(_pitch, steep, 1f - Mathf.Exp(-12f * dt));

            // PickUp lies in the other mixer; while it plays, that one shows through.
            float stoop = _pickedUp < Length(SoldierClip.PickUp) ? Mathf.Clamp01((Length(SoldierClip.PickUp) - _pickedUp) / 0.2f) * (1f - _moving) : 0f;
            float egg = _holding, load = (1f - egg) * _reloading, aim = (1f - egg - load) * Smooth(_aiming), all = egg + load + aim;
            float up = Mathf.Clamp(_pitch / 35f, -1f, 1f);
            Array.Clear(_hands, 0, Upper);
            _hands[(int)SoldierClip.EggIdle - Whole] = egg * (1f - _moving);
            _hands[(int)SoldierClip.EggRun - Whole] = egg * _moving;
            _hands[(int)SoldierClip.Reload - Whole] = load;
            _hands[(int)SoldierClip.Aim - Whole] = aim * (1f - Mathf.Abs(up));
            _hands[(int)SoldierClip.AimUp - Whole] = aim * Mathf.Max(0f, up);
            _hands[(int)SoldierClip.AimDown - Whole] = aim * Mathf.Max(0f, -up);
            for (int i = 0; i < Upper; i++) _upper.SetInputWeight(i, all > 0.001f ? _hands[i] / all : i == 0 ? 1f : 0f);
            _layers.SetInputWeight(1, Mathf.Clamp01(all) * (1f - stoop));

            for (int i = 0; i < 3; i++)
            {
                SoldierClip clip = SoldierClip.Fire + i;
                _played[i] += dt;
                bool on = _played[i] < Length(clip) && !dead;
                _layers.SetInputWeight(2 + i, on ? 1f : 0f);
                if (on) At(clip, _played[i]);
            }
        }

        /// <summary>
        /// Legs that run aslant would take the chest with them. Turn it back, and then the last few degrees until
        /// the barrel points where it should.
        /// </summary>
        private void TurnWaist()
        {
            Quaternion back = Quaternion.AngleAxis(-_turn / 3f, Vector3.up);
            foreach (Transform b in _waist) b.rotation = back * b.rotation;
            float sure = Mathf.Max(Smooth(_aiming), _holding) * (1f - _reloading) * Mathf.Clamp01((_pickedUp - Length(SoldierClip.PickUp)) / 0.2f);
            if (sure <= 0f) return;
            Vector3 aim = Quaternion.AngleAxis(-_pitch, transform.parent.right) * transform.parent.forward;
            for (int i = 0; i < _waist.Length; i++)
            {
                Quaternion rest = Quaternion.FromToRotation(_muzzle.position - _gunBone.position, aim);
                rest.ToAngleAxis(out float angle, out Vector3 axis);
                if (angle < 0.01f || angle > 90f) return;
                _waist[i].rotation = Quaternion.AngleAxis(angle * sure / (_waist.Length - i), axis) * _waist[i].rotation;
            }
        }

        private static float Smooth(float t) => t * t * (3f - 2f * t);

        private void OnDestroy()
        {
            if (_graph.IsValid()) _graph.Destroy();
        }
    }
}
