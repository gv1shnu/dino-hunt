using System;
using System.Collections.Generic;
using DinoHunt.Arena;
using DinoHunt.Core;
using DinoHunt.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DinoHunt.View
{
    /// <summary>
    /// A person in the match: turns keys and mouse into the command the simulation carries out, and shows the
    /// match through that soldier's eyes. After death it follows the teammates still alive. It holds no rules;
    /// those are in Simulation.Player.cs.
    /// </summary>
    public sealed class PlayerView : MonoBehaviour
    {
        private const float LookSensitivity = 0.075f; // degrees per pixel
        private const float Falling = 2.6f;           // seconds on the ground before watching the others

        private Camera _camera;
        private Match _match;
        private Simulation _sim;
        private PlayerBrain _brain;
        private Agent _me;
        private ArenaPoints _points;
        private MatchNarrator _narrator;
        private GameSounds _sounds;
        private PlayerArms _arms;
        private PlayerHud _hud;
        private GameObject _pauseMenu, _hint;
        private Func<Raptor, Vector3> _raptorPlace;

        private float _yaw, _pitch, _eyeY, _settled;
        private bool _captured;
        private PlayerKeys _pressed; // since the last tick, so a quick tap is never missed
        private Vector3 _was, _is;
        private Vector2 _recoil, _look;
        private Vector3 _knock, _knockSpeed; // pitch, yaw, roll in degrees
        private float _walked, _strode, _beat;
        private bool _reloading;
        private float _lastReload;
        private int _health;
        private readonly Dictionary<Raptor, float> _warned = new Dictionary<Raptor, float>(), _trod = new Dictionary<Raptor, float>();

        private readonly Dictionary<Raptor, Vector3> _seen = new Dictionary<Raptor, Vector3>();

        // After death
        private float _diedAt = -1f, _hurtAt = -99f;
        private const float HeartSeconds = 9f;
        private Vector3 _fellFrom;
        private Agent _watched;
        private float _watchedDied, _orbitYaw, _orbitPitch = 12f, _lastLooked = -9f;

        private bool _menuAfterBreak; // the player let go of the mouse between rounds

        /// <summary>In a round, rather than only just made.</summary>
        public bool Ready => _me != null;
        public bool Alive => _me.IsAlive;

        /// <summary>Where the player stands, between two ticks of the simulation.</summary>
        public Vector3 Place => Vector3.Lerp(_was, _is, Blend);

        /// <summary>How far the picture is between the last tick but one and the last.</summary>
        public static float Blend => Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);

        /// <summary>Once for a match. Call Enter for each round.</summary>
        public static PlayerView Begin(Camera camera, Color team, Func<Raptor, Vector3> raptorPlace, Action onLeave)
        {
            foreach (var other in camera.GetComponents<MonoBehaviour>())
                if (other is SpectatorCamera || other is FreeCameraController) other.enabled = false;

            var view = camera.gameObject.AddComponent<PlayerView>();
            view._camera = camera;
            view._raptorPlace = raptorPlace;
            view._sounds = GameSounds.Create(camera);
            view._arms = PlayerArms.Attach(camera.transform, team);
            camera.orthographic = false;
            camera.fieldOfView = 68f;
            camera.nearClipPlane = 0.12f;

            view.BuildMenu(onLeave);
            return view;
        }

        /// <summary>Take over the soldier of a new round, with everything from the last one forgotten.</summary>
        public void Enter(Match match, PlayerBrain brain, MatchNarrator narrator)
        {
            Unhook();
            _match = match;
            _sim = match.Sim;
            _points = match.Points;
            _brain = brain;
            _narrator = narrator;
            _me = _sim.Agents[brain.AgentId];
            _was = _is = _me.Position;
            _yaw = Quaternion.LookRotation(_me.Facing).eulerAngles.y;
            _pitch = 0f;
            _eyeY = _points.Eye(_is).y;
            _health = Mathf.CeilToInt(_me.Health);
            _recoil = _look = Vector2.zero;
            _knock = _knockSpeed = Vector3.zero;
            _pressed = PlayerKeys.None;
            _strode = _beat = 0f;
            _reloading = false;
            _diedAt = -1f;
            _hurtAt = _lastLooked = -99f;
            _orbitPitch = 12f;
            _watched = null;
            _warned.Clear();
            _trod.Clear();
            _seen.Clear();

            if (_hud != null) Destroy(_hud.gameObject);
            _hud = PlayerHud.Show(_camera, match, _me, narrator, _sounds);
            _sim.PlayerFired += OnFired;
            _sim.Hurt += OnHurt;
            _sim.ShotFired += OnShotNearby;

            Capture(!_menuAfterBreak); // the click on the setup screen allows it, and between rounds it was never given back
            _menuAfterBreak = false;
            string team = _me.Team == Team.Blue ? "YOU ARE ON THE BLUE TEAM" : "YOU ARE ON THE RED TEAM";
            _hud.Announce(match.Round == 1 ? team : match.Round == match.Rounds ? "LAST ROUND" : "ROUND " + match.Round, Color.white, 4f);
        }

        private void BuildMenu(Action onLeave)
        {
            Canvas canvas = MenuUi.CreateCanvas("PauseMenu");
            canvas.sortingOrder = 5;
            _pauseMenu = canvas.gameObject;
            RectTransform panel = MenuUi.Box(canvas.transform, "Panel", MenuUi.Middle, Vector2.zero, new Vector2(460f, 300f), new Color(0.06f, 0.07f, 0.09f, 0.94f));
            MenuUi.Label(panel, "Help", new Vector2(0f, 72f), new Vector2(430f, 130f),
                "WASD to run, Shift to walk and aim steadily\nLeft mouse button to shoot, R to reload\nE to pick up an egg, G to drop it\nEsc for this menu. The match waits.", 16, Color.white);
            MenuUi.Button(panel, "Resume", MenuUi.Middle, new Vector2(0f, -32f), new Vector2(260f, 48f), "KEEP PLAYING", 18, () => Capture(true));
            MenuUi.Button(panel, "BackToSetupButton", MenuUi.Middle, new Vector2(0f, -98f), new Vector2(260f, 48f), "BACK TO SETUP", 18, () =>
            {
                Capture(false);
                Time.timeScale = 1f;
                onLeave();
            });

            _hint = MenuUi.Box(MenuUi.CreateCanvas("PlayHint").transform, "Hint", MenuUi.BottomMiddle, new Vector2(0f, 96f), new Vector2(760f, 40f), new Color(0.05f, 0.06f, 0.08f, 0.72f)).gameObject;
            MenuUi.Label(_hint.transform, "Text", Vector2.zero, new Vector2(750f, 36f), "WASD run   |   Shift walk   |   mouse aim and shoot   |   R reload   |   E egg   |   G drop   |   Esc menu", 15, Color.white);
        }

        private void Capture(bool on)
        {
            Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !on;
            _captured = false;
            _settled = Time.unscaledTime + 0.15f;
            _pauseMenu.SetActive(!on && _sim.IsRunning);
            Time.timeScale = _pauseMenu.activeSelf ? 0f : 1f;
            AudioListener.pause = _pauseMenu.activeSelf;
        }

        /// <summary>Another window or tab came to the front: stop and be quiet until the player is back.</summary>
        private void OnApplicationFocus(bool focused)
        {
            if (focused || !Ready) return;
            if (!_sim.IsRunning) _menuAfterBreak = !_match.Over;
            else if (!_pauseMenu.activeSelf) Capture(false);
        }

        // ---- into the simulation ----

        /// <summary>Right before each tick: hand over what the person is doing.</summary>
        public void BeforeStep()
        {
            _was = _is;
            Keyboard kb = Keyboard.current;
            if (kb == null || !_me.IsAlive || !_sim.IsRunning) return;

            PlayerKeys keys = _pressed;
            _pressed = PlayerKeys.None;
            if (_captured && Mouse.current != null && Mouse.current.leftButton.isPressed) keys |= PlayerKeys.Fire;
            if (kb.leftShiftKey.isPressed) keys |= PlayerKeys.Quiet;
            var move = new Vector2(Axis(kb.dKey.isPressed || kb.rightArrowKey.isPressed, kb.aKey.isPressed || kb.leftArrowKey.isPressed),
                                   Axis(kb.wKey.isPressed || kb.upArrowKey.isPressed, kb.sKey.isPressed || kb.downArrowKey.isPressed));
            _brain.Command = PlayerCommand.From(Vector2.ClampMagnitude(move, 1f), _yaw, _pitch, keys);
        }

        public void AfterStep()
        {
            _is = _me.Position;
            if (_is == _was || !_me.IsAlive) return;
            _strode += Vector3.Distance(_is, _was);
            if (_strode < (_brain.Command.Has(PlayerKeys.Quiet) ? 2.6f : 4.2f)) return;
            _strode = 0f;
            _sounds.Play(Sound.Step, _brain.Command.Has(PlayerKeys.Quiet) ? 0.08f : 0.3f, UnityEngine.Random.Range(0.85f, 1.15f));
        }

        private static float Axis(bool plus, bool minus) => (plus ? 1f : 0f) - (minus ? 1f : 0f);

        // ---- out of the simulation ----

        private void OnFired(PlayerShot shot)
        {
            bool pistol = ReferenceEquals(shot.Weapon, _sim.Config.player.pistol);
            _arms.Fire();
            _sounds.Play(pistol ? Sound.Pistol : Sound.Rifle, 0.55f, UnityEngine.Random.Range(0.96f, 1.04f));
            _knockSpeed += new Vector3(-9f, UnityEngine.Random.Range(-5f, 5f), UnityEngine.Random.Range(-14f, 14f));
            BulletFx.Spawn(_arms.Muzzle, shot.To, 700f, 0.045f);
            BitsFx.Spawn(_arms.Muzzle - transform.forward * 0.5f, transform.right + transform.up * 0.4f, BitsFx.Brass, 1, 0.035f, 5f);

            Vector3 back = (shot.From - shot.To).normalized;
            if (shot.Soldier == null && shot.Raptor == null)
            {
                if (shot.Stopped) BitsFx.Spawn(shot.To + back * 0.1f, back + Vector3.up * 0.4f, BitsFx.Grit, 7, 0.05f, 6f);
                return;
            }
            BitsFx.Spawn(shot.To, back, BitsFx.Blood, 9, 0.06f, 5f);
            bool head = shot.Zone == HitZone.Head;
            // A soldier falls at the end of the tick, a raptor at once.
            PlayerConfig rules = _sim.Config.player;
            float dealt = shot.Weapon.damage * (head ? rules.soldierHead : shot.Zone == HitZone.Legs ? rules.soldierLegs : 1f);
            bool killed = shot.Raptor != null ? !shot.Raptor.IsAlive : shot.Soldier.Health - dealt <= 0f;
            _hud.Hit(head, killed);
            _sounds.Play(killed ? Sound.Kill : head ? Sound.HeadHit : Sound.Hit, 0.5f);
            if (killed) _hud.Announce(shot.Raptor != null ? "RAPTOR DOWN" : head ? "HEADSHOT" : "ENEMY DOWN", new Color(1f, 0.82f, 0.35f), 1.6f);
        }

        /// <summary>An AI soldier fired. Everyone in earshot hears that.</summary>
        private void OnShotNearby(Vector3 from, Vector3 to)
        {
            Vector3 at = _points.Eye(from);
            bool near = (at - transform.position).sqrMagnitude < 60f * 60f;
            _sounds.PlayAt(near ? Sound.Rifle : Sound.FarShot, at, near ? 0.6f : 0.75f, UnityEngine.Random.Range(0.92f, 1.06f), near ? 14f : 26f);
        }

        private void OnHurt(Agent victim, Vector3 from, Raptor raptor)
        {
            if (raptor != null && victim != _me) _sounds.PlayAt(Sound.Bite, _points.Eye(raptor.Position), 0.8f);
            if (victim != _me) return;

            _hurtAt = Time.time;
            _hud.Hurt(from, raptor != null ? 0.8f : 0.22f);
            Vector3 side = transform.InverseTransformDirection(from - _me.Position).normalized;
            if (raptor == null)
            {
                _sounds.Play(Sound.Hurt, 0.5f, UnityEngine.Random.Range(0.9f, 1.1f));
                _knockSpeed += new Vector3(-26f, side.x * -20f, side.x * 34f);
                return;
            }
            // Struck by claws: the head is thrown aside and back.
            _hud.Clawed();
            _sounds.Play(Sound.Bite, 1f);
            _sounds.Play(Sound.Roar, 0.9f, UnityEngine.Random.Range(0.94f, 1.06f));
            float way = Mathf.Abs(side.x) > 0.2f ? -Mathf.Sign(side.x) : UnityEngine.Random.value < 0.5f ? -1f : 1f;
            _knockSpeed += new Vector3(-190f, way * 230f, way * 330f);
        }

        // ---- every frame ----

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null || !Ready) return;
            Mouse mouse = Mouse.current;

            if (!_sim.IsRunning && !_match.Over) // between rounds: keep the mouse, unless the player takes it back
            {
                if (kb.escapeKey.wasPressedThisFrame || _captured && Cursor.lockState != CursorLockMode.Locked) _menuAfterBreak = true;
                _hint.SetActive(false);
                _look = Vector2.zero;
                return;
            }
            if (!_sim.IsRunning)
            {
                if (Cursor.lockState == CursorLockMode.Locked || _pauseMenu.activeSelf) Capture(false);
                _hint.SetActive(false);
                _captured = false;
                return;
            }

            bool locked = Cursor.lockState == CursorLockMode.Locked, paused = _pauseMenu.activeSelf;
            // A browser gives the mouse back on Esc by itself, so follow the lock as well as the key.
            if (!paused && (kb.escapeKey.wasPressedThisFrame || _captured && !locked)) { Capture(false); return; }
            if (!paused && !locked && mouse != null && mouse.leftButton.wasPressedThisFrame) Capture(true);
            _captured = locked && !_pauseMenu.activeSelf;
            if (_hint.activeSelf && Time.timeSinceLevelLoad > 1f && _sim.Clock.Time > 9.0) _hint.SetActive(false);
            if (paused) return;

            _look = Vector2.zero;
            if (_captured && mouse != null && Time.unscaledTime > _settled)
                _look = Vector2.ClampMagnitude(mouse.delta.ReadValue(), 400f) * LookSensitivity;

            if (_me.IsAlive)
            {
                _yaw += _look.x;
                _pitch = Mathf.Clamp(_pitch - _look.y, -85f, 85f);
                if (_captured && mouse.leftButton.wasPressedThisFrame) _pressed |= PlayerKeys.Fire;
                if (kb.rKey.wasPressedThisFrame) _pressed |= PlayerKeys.Reload;
                if (kb.eKey.wasPressedThisFrame) _pressed |= PlayerKeys.Use;
                if (kb.gKey.wasPressedThisFrame) _pressed |= PlayerKeys.Drop;
            }
            else if (_captured && mouse.leftButton.wasPressedThisFrame && Time.time - _diedAt > Falling) NextMate();
        }

        private void LateUpdate()
        {
            if (!Ready) return;
            float dt = Time.deltaTime;
            for (float left = dt; left > 0f; left -= 0.004f) // the head comes back upright by itself
            {
                float h = Mathf.Min(left, 0.004f);
                _knockSpeed += (_knock * -170f - _knockSpeed * 15f) * h;
                _knock += _knockSpeed * h;
            }

            AudioListener.volume = Mathf.MoveTowards(AudioListener.volume, _sim.IsRunning ? 1f : 0f, dt / 1.5f); // the end screen is silent

            if (_me.IsAlive) SeeAsSoldier(dt);
            else SeeAsWatcher(dt);
            HearRaptors(dt);
            _arms.gameObject.SetActive(_me.IsAlive && _sim.IsRunning);
            _hud.Refresh(_me.IsAlive && _sim.IsRunning, _me.IsAlive || Time.time - _diedAt < Falling ? null : _watched, _sim.Spread);
        }

        private void SeeAsSoldier(float dt)
        {
            Vector3 place = Place;
            float speed = (_is - _was).magnitude / Time.fixedDeltaTime, pace = Mathf.Clamp01(speed / _me.Speed);
            _walked += speed * dt;
            float bob = Mathf.Sin(_walked * 1.5f) * 0.045f * pace;
            _eyeY = Mathf.Lerp(_eyeY, _points.Eye(place).y, 1f - Mathf.Exp(-16f * dt)); // ease over kerbs and trench lips
            _recoil = Vector2.Lerp(_recoil, _sim.Recoil, 1f - Mathf.Exp(-45f * dt));
            transform.SetPositionAndRotation(new Vector3(place.x, _eyeY + bob, place.z),
                Quaternion.Euler(_pitch - _recoil.y + _knock.x, _yaw + _recoil.x + _knock.y, _knock.z + _look.x * -0.05f));

            WeaponState w = _me.Weapon;
            _arms.Hold(_me.CarriedEgg != null);
            float reload = w.IsReloading ? 1f - w.ReloadTimer / w.Active.reloadTime : -1f;
            ReloadSounds(reload);
            Vector2 plan = FallenBaseMap.ToPlan(transform.position);
            float sky = _points.GroundHeight == null ? 1f : BaseDaylight.At(new Vector3(plan.x, transform.position.y / FallenBaseMap.UnitsPerMetre, plan.y));
            _arms.Pose(dt, _look / LookSensitivity, pace, reload, sky);

            int health = Mathf.CeilToInt(_me.Health);
            if (health > _health) { _sounds.Play(Sound.Delivered, 0.4f); _hud.Announce("EGG DELIVERED", new Color(0.65f, 1f, 0.6f)); }
            _health = health;
            _beat -= dt;
            float sinceHurt = Time.time - _hurtAt; // the heart pounds after a bad hit and calms down again
            if (_sim.IsRunning && _me.Health < 35f && sinceHurt < HeartSeconds && _beat <= 0f)
            {
                _beat = 0.95f;
                _sounds.Play(Sound.HeartBeat, 0.5f * (1f - sinceHurt / HeartSeconds));
            }
        }

        private void ReloadSounds(float reload)
        {
            bool Passed(float mark) => _lastReload < mark && reload >= mark;
            if (reload >= 0f)
            {
                if (!_reloading) _lastReload = -1f;
                if (Passed(0.24f)) _sounds.Play(Sound.MagazineOut, 0.5f);
                if (Passed(0.68f)) _sounds.Play(Sound.MagazineIn, 0.6f);
                if (Passed(0.88f)) _sounds.Play(Sound.Bolt, 0.5f);
                _lastReload = reload;
            }
            _reloading = reload >= 0f;
        }

        /// <summary>Heavy feet on the ground, and the scream of one that has begun its charge at the player.</summary>
        private void HearRaptors(float dt)
        {
            if (!_sim.IsRunning) return;
            foreach (Raptor r in _sim.Raptors)
            {
                if (!r.IsAlive) continue;
                Vector3 at = _raptorPlace(r);
                float far = Vector3.Distance(at, transform.position);
                _seen.TryGetValue(r, out Vector3 before);
                _seen[r] = r.Position;
                float speed = (r.Position - before).sqrMagnitude < 1e-6f ? 0f : r.Committed ? 1f : 0.45f;
                _trod.TryGetValue(r, out float trod);
                trod += speed * dt / 0.27f;
                if (trod > 1f)
                {
                    trod = 0f;
                    if (far < 60f) _sounds.PlayAt(Sound.HeavyStep, at, r.Committed ? 0.6f : 0.2f, UnityEngine.Random.Range(0.85f, 1.1f), 9f);
                    if (far < 26f && r.Committed) _knockSpeed += new Vector3((26f - far) * 1.6f, 0f, 0f); // the ground shakes
                }
                _trod[r] = trod;

                _warned.TryGetValue(r, out float until);
                bool charging = r.Committed && r.Target == _me && _me.IsAlive;
                if (charging && Time.time > until) _sounds.PlayAt(Sound.Screech, at + Vector3.up * 4f, 1f, UnityEngine.Random.Range(0.9f, 1.08f), 26f);
                if (charging) _warned[r] = Time.time + 5f;
            }
        }

        // ---- after death ----

        private void SeeAsWatcher(float dt)
        {
            if (_diedAt < 0f)
            {
                _diedAt = Time.time;
                _fellFrom = transform.position;
                _orbitYaw = _yaw;
                _arms.gameObject.SetActive(false);
                _hud.Announce("YOU ARE DOWN", new Color(1f, 0.42f, 0.3f), Falling);
            }
            float t = Time.time - _diedAt;
            if (t < Falling)
            {
                float fall = Mathf.SmoothStep(0f, 1f, t / 0.7f);
                Vector3 ground = _fellFrom; ground.y = _points.Eye(_me.Position).y - _points.EyeHeight + 1.7f; // above the nest's sticks
                transform.SetPositionAndRotation(Vector3.Lerp(_fellFrom, ground, fall * fall),
                    Quaternion.Euler(Mathf.Lerp(_pitch, -14f, fall) + _knock.x, _yaw + _knock.y, 68f * fall + _knock.z));
                _hud.Darken(Mathf.SmoothStep(0f, 1f, (t - Falling + 0.8f) / 0.7f));
                return;
            }
            _hud.Darken(Mathf.Clamp01(1f - (t - Falling) / 0.5f));

            if (_watched == null || !_watched.IsAlive && Time.time - _watchedDied > 1.6f) NextMate();
            if (_watched != null && _watched.IsAlive) _watchedDied = Time.time;

            if (_look != Vector2.zero) _lastLooked = Time.time;
            _orbitYaw += _look.x;
            _orbitPitch = Mathf.Clamp(_orbitPitch - _look.y, -15f, 60f);
            if (_watched != null && Time.time - _lastLooked > 2.5f) // left alone, look where they look
                _orbitYaw = Mathf.LerpAngle(_orbitYaw, Quaternion.LookRotation(_watched.Facing).eulerAngles.y, 1f - Mathf.Exp(-2.5f * dt));

            // Over the right shoulder, pulled in when a wall is in the way. With nobody left, round the nest.
            Vector3 head = (_watched != null ? _points.Eye(_watched.Position) : _points.Eye(_points.Nest)) + Vector3.up * 0.5f;
            Quaternion turn = Quaternion.Euler(_orbitPitch, _orbitYaw, 0f);
            Vector3 away = turn * (_watched != null ? new Vector3(1.4f, 0.5f, -6.5f) : new Vector3(0f, 8f, -34f));
            float room = Physics.Raycast(head, away.normalized, out RaycastHit wall, away.magnitude + 0.4f) ? Mathf.Max(0.5f, wall.distance - 0.4f) : away.magnitude;
            Vector3 to = head + away.normalized * room;
            to.y = Mathf.Max(to.y, _points.Eye(new Vector3(to.x, 0f, to.z)).y - _points.EyeHeight + 0.5f);
            bool jump = (transform.position - to).sqrMagnitude > 400f;
            transform.SetPositionAndRotation(jump ? to : Vector3.Lerp(transform.position, to, 1f - Mathf.Exp(-14f * dt)), turn);
        }

        private void NextMate()
        {
            int from = _watched != null ? _watched.Id : _me.Id, n = _sim.Agents.Count;
            for (int i = 1; i <= n; i++)
            {
                Agent a = _sim.Agents[(from + i) % n];
                if (a.Team != _me.Team || !a.IsAlive) continue;
                _watched = a;
                _watchedDied = Time.time;
                _lastLooked = -9f;
                _orbitYaw = Quaternion.LookRotation(a.Facing).eulerAngles.y;
                return;
            }
            _watched = null;
        }

        private void OnDestroy()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            AudioListener.volume = 1f;
            Unhook();
        }

        private void Unhook()
        {
            if (_sim == null) return;
            _sim.PlayerFired -= OnFired;
            _sim.Hurt -= OnHurt;
            _sim.ShotFired -= OnShotNearby;
        }
    }
}
