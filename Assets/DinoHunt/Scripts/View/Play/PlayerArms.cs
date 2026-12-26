using System;
using DinoHunt.Arena;
using UnityEngine;
using UnityEngine.Rendering;

namespace DinoHunt.View
{
    /// <summary>
    /// The player's own arms with the rifle, or with a pistol in one hand and the egg under the other arm.
    /// The weapons are built from simple shapes, the arms are cut out of the soldier everyone else sees, and
    /// both are moved in code. Only drawn: the simulation decides when a shot or a
    /// reload happens and this shows it.
    /// </summary>
    public sealed class PlayerArms : MonoBehaviour
    {
        // Held a little smaller and nearer than life, which looks the same through the eye but keeps the
        // muzzle inside the room the player stands in.
        private const float Closeness = 0.6f;

        private const float WallReach = 2.6f; // units from the eye at which a wall begins to crowd the gun

        private Material _material;
        private Transform _rifle, _pistol, _magazine, _slide, _leftHand, _eggArm, _rifleFlash, _pistolFlash;
        private Light _light;
        private bool _onlyPistol, _drawn;
        private float _raise, _flash, _kick, _kickSpeed, _bob, _pace, _slideBack;
        private Vector2 _sway;
        private float _crowded;

        public static PlayerArms Attach(Transform camera, SoldierSlot soldier, bool blue)
        {
            var arms = new GameObject("Player arms").AddComponent<PlayerArms>();
            arms.transform.SetParent(camera, false);
            arms.transform.localScale = Vector3.one * (Closeness * FallenBaseMap.UnitsPerMetre);
            arms._material = BaseMaterials.Make("FallenBase/BaseSurface");
            arms._material.SetFloat("_Carried", 1f);
            if (soldier.HasModel) arms._material.SetTexture("_SkinTex", (blue ? soldier.blue : soldier.red).GetTexture("_BaseMap"));
            arms.Build(soldier.arms);
            return arms;
        }

        /// <summary>Where shots seem to leave from, in the world.</summary>
        public Vector3 Muzzle => (_onlyPistol ? _pistolFlash : _rifleFlash).position;

        private Transform Part(string name, Transform parent, Action<MeshKit> build) =>
            GunShapes.Part(name, parent, _material, ShadowCastingMode.Off, build);

        /// <summary>One arm of the soldier, cut out where it holds a weapon, on that weapon's own middle.</summary>
        private Transform Arm(GameObject arms, string name, Transform parent)
        {
            var part = new GameObject(name).transform;
            part.SetParent(parent, false);
            if (arms == null) return part;
            foreach (MeshFilter source in arms.GetComponentsInChildren<MeshFilter>(true))
            {
                if (source.name != name) continue;
                Mesh mesh = Instantiate(source.sharedMesh);
                var colors = new Color[mesh.vertexCount];
                var surfaces = new Vector2[mesh.vertexCount];
                for (int i = 0; i < colors.Length; i++) { colors[i] = Color.white; surfaces[i] = new Vector2((int)SurfaceKind.Pictured, 0.2f); }
                mesh.colors = colors;
                mesh.uv2 = surfaces;
                Transform shape = MeshKit.Show(mesh, part, _material, ShadowCastingMode.Off).transform;
                shape.localRotation = Quaternion.Euler(0f, 90f, 0f) * source.transform.localRotation; // the file has the barrel along -x
                shape.localScale = source.transform.localScale;
            }
            return part;
        }

        /// <summary>An egg to lie in the world, one unit across and 1.4 long, upright. The caller sizes and turns it.</summary>
        public static Transform WorldEgg(Transform parent)
        {
            var kit = new MeshKit(1000f) { Mirror = false, At = GunShapes.Origin };
            GunShapes.EggShape(kit, 0.25f, 0.35f);
            return kit.Finish("Egg", parent, BaseMaterials.Surface);
        }

        private void Build(GameObject arms)
        {
            _rifle = new GameObject("Rifle").transform;
            _rifle.SetParent(transform, false);
            Part("Body", _rifle, GunShapes.Rifle);
            _magazine = Part("Magazine", _rifle, GunShapes.Magazine);
            Arm(arms, "RifleRight", _rifle);
            _leftHand = Arm(arms, "RifleLeft", _rifle);
            _rifleFlash = Flash(_rifle, GunShapes.RifleMuzzle, 1f);

            _pistol = new GameObject("Pistol").transform;
            _pistol.SetParent(transform, false);
            Part("Body", _pistol, GunShapes.Pistol);
            _slide = Part("Slide", _pistol, GunShapes.Slide);
            Arm(arms, "PistolRight", _pistol);
            _pistolFlash = Flash(_pistol, GunShapes.PistolMuzzle, 0.7f);

            _eggArm = new GameObject("Egg under the arm").transform;
            _eggArm.SetParent(transform, false);
            var held = new GameObject("Held").transform;
            held.SetParent(_eggArm, false);
            held.localPosition = new Vector3(-0.190f, -0.205f, 0.450f);
            Part("Egg", held, k => GunShapes.EggShape(k, 0.110f, 0.154f));
            Arm(arms, "EggLeft", held).localRotation = Quaternion.Euler(0f, 180f, 0f); // the file has the egg's front towards the holder

            _light = new GameObject("Muzzle light").AddComponent<Light>();
            _light.transform.SetParent(transform, false);
            _light.type = LightType.Point;
            _light.color = new Color(1f, 0.72f, 0.38f);
            _light.range = 16f;
            _light.enabled = false;
            Hold(false);
        }

        private Transform Flash(Transform gun, Vector3 at, float size)
        {
            Transform flash = Part("Flash", gun, GunShapes.Flash);
            flash.localPosition = at;
            flash.localScale = Vector3.one * size;
            flash.gameObject.SetActive(false);
            return flash;
        }

        // ---- what happens ----

        /// <summary>Swap between the rifle in both hands and the pistol beside an egg.</summary>
        public void Hold(bool egg)
        {
            if (_drawn && _onlyPistol == egg) return;
            _drawn = true;
            _onlyPistol = egg;
            _raise = 0f;
            _rifle.gameObject.SetActive(!egg);
            _pistol.gameObject.SetActive(egg);
            _eggArm.gameObject.SetActive(egg);
        }

        public void Fire()
        {
            _flash = 0.04f;
            _kickSpeed += _onlyPistol ? 11f : 7.5f;
            _slideBack = 1f;
            Transform flash = _onlyPistol ? _pistolFlash : _rifleFlash;
            flash.localRotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.value * 360f);
            flash.localScale = Vector3.one * ((_onlyPistol ? 0.7f : 1f) * UnityEngine.Random.Range(0.75f, 1.2f));
        }

        /// <summary>Once a frame. reload runs 0..1, or below 0 when there is none; daylight 0..1 where the player stands.</summary>
        public void Pose(float dt, Vector2 look, float pace, float reload, float daylight)
        {
            _material.SetFloat("_Sky", Mathf.Lerp(_material.GetFloat("_Sky"), daylight, 1f - Mathf.Exp(-6f * dt)));

            _flash -= dt;
            _rifleFlash.gameObject.SetActive(!_onlyPistol && _flash > 0f);
            _pistolFlash.gameObject.SetActive(_onlyPistol && _flash > 0f);
            _light.enabled = _flash > 0f;
            _light.intensity = 2.2f;
            _light.transform.position = Muzzle;

            _raise = Mathf.MoveTowards(_raise, 1f, dt / 0.4f);
            _pace = Mathf.Lerp(_pace, pace, 1f - Mathf.Exp(-9f * dt));
            _bob += dt * (5f + 6.5f * _pace);
            _sway = Vector2.Lerp(_sway, Vector2.ClampMagnitude(look * -0.0022f, 0.03f), 1f - Mathf.Exp(-12f * dt));
            // A stiff spring: thrown back by the shot, home again before the next one but one.
            for (float left = dt; left > 0f; left -= 0.004f)
            {
                float h = Mathf.Min(left, 0.004f);
                _kickSpeed += (-900f * _kick - 42f * _kickSpeed) * h;
                _kick += _kickSpeed * h;
            }
            _slideBack = Mathf.MoveTowards(_slideBack, 0f, dt / 0.09f);

            // Close to a wall the gun is drawn in and pointed down, as one would.
            Transform eye = transform.parent;
            float room = Physics.Raycast(eye.position, eye.forward, out RaycastHit wall, WallReach) ? wall.distance : WallReach;
            _crowded = Mathf.Lerp(_crowded, 1f - Mathf.Clamp01((room - 0.6f) / (WallReach - 0.6f)), 1f - Mathf.Exp(-12f * dt));

            float low = 1f - Smooth(_raise), breath = Mathf.Sin(Time.time * 1.5f) * 0.0016f;
            var step = new Vector3(Mathf.Sin(_bob) * 0.013f, -Mathf.Abs(Mathf.Cos(_bob)) * 0.015f, 0f) * _pace;
            Vector3 drift = new Vector3(_sway.x, _sway.y + breath, 0f) + step;
            Quaternion lean = Quaternion.Euler(-_sway.y * 160f, _sway.x * 160f, -_sway.x * 220f + step.x * 90f);

            float tipped = reload < 0f ? 0f : Smooth(reload / 0.14f) * (1f - Smooth((reload - 0.84f) / 0.16f));
            Transform gun = _onlyPistol ? _pistol : _rifle;
            Vector3 rest = _onlyPistol ? new Vector3(0.115f, -0.150f, 0.420f) : new Vector3(0.165f, -0.205f, 0.440f);
            gun.localPosition = rest + drift + new Vector3((_onlyPistol ? -0.030f : -0.045f) * tipped, -0.34f * low + (_onlyPistol ? -0.10f : 0.075f) * tipped + _kick * 0.05f - 0.05f * _crowded, -_kick * 0.30f - 0.11f * _crowded);
            gun.localRotation = lean * Quaternion.Euler(38f * low + 13f * _crowded - _kick * (_onlyPistol ? 70f : 22f) - 16f * tipped, -2.5f - 8f * tipped, (_onlyPistol ? -30f : -26f) * tipped);
            _slide.localPosition = Vector3.back * (0.032f * _slideBack);
            _eggArm.localPosition = drift * 0.7f + Vector3.down * (0.3f * low);
            _eggArm.localRotation = Quaternion.Slerp(Quaternion.identity, lean, 0.6f);

            // The left hand lets go, takes the magazine down out of sight and comes back with a full one.
            float u = _onlyPistol ? -1f : reload;
            float reach = Smooth((u - 0.10f) / 0.14f) * (1f - Smooth((u - 0.76f) / 0.12f));
            float pulled = Smooth((u - 0.26f) / 0.14f) * (1f - Smooth((u - 0.52f) / 0.18f));
            var away = new Vector3(-0.10f, -0.34f, -0.06f);
            _magazine.localPosition = away * pulled;
            _magazine.localRotation = Quaternion.Euler(0f, 0f, -18f * pulled);
            _leftHand.localPosition = new Vector3(0.004f, -0.135f, -0.205f) * reach + away * pulled;
            _leftHand.localRotation = Quaternion.Euler(-10f * reach, 0f, -8f * reach);
        }

        private static float Smooth(float t) => Mathf.SmoothStep(0f, 1f, t);

        private void OnDestroy()
        {
            if (_material != null) Destroy(_material);
        }
    }
}
