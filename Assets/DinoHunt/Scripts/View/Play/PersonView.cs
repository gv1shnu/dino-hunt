using System;
using System.Collections.Generic;
using DinoHunt.Core;
using DinoHunt.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DinoHunt.View
{
    /// <summary>
    /// What every person in a match shares, soldier or raptor: the mouse and the pause menu, the head that is
    /// thrown about, the sound of the world around it, and falling and watching the others after death.
    /// </summary>
    public abstract class PersonView : MonoBehaviour
    {
        protected const float LookSensitivity = 0.075f; // degrees per pixel
        protected const float Falling = 2.6f;         // seconds on the ground before watching the others

        protected Camera _camera;
        protected Match _match;
        protected Simulation _sim;
        protected PlayerBrain _brain;
        protected ArenaPoints _points;
        protected GameSounds _sounds;
        private GameObject _pauseMenu, _hint;
        private Func<Raptor, Vector3> _raptorPlace;

        protected float _yaw, _pitch, _eyeY;
        private float _settled;
        protected bool _captured;
        protected PlayerKeys _pressed; // since the last tick, so a quick tap is never missed
        protected Vector3 _was, _is;
        protected Vector2 _look;
        protected Vector3 _knock, _knockSpeed; // pitch, yaw, roll in degrees
        private readonly Dictionary<Raptor, float> _warned = new Dictionary<Raptor, float>(), _trod = new Dictionary<Raptor, float>();
        private readonly Dictionary<Raptor, Vector3> _seen = new Dictionary<Raptor, Vector3>();

        // After death
        protected float _diedAt = -1f;
        private Vector3 _fellFrom, _landed;
        private float _orbitYaw, _orbitPitch = 12f, _lastLooked = -9f;

        private bool _menuAfterBreak; // the player let go of the mouse between rounds

        /// <summary>In a round, rather than only just made.</summary>
        public abstract bool Ready { get; }
        public abstract bool Alive { get; }

        /// <summary>Where the player stands, between two ticks of the simulation.</summary>
        public Vector3 Place => Vector3.Lerp(_was, _is, Blend);

        /// <summary>How far the picture is between the last tick but one and the last.</summary>
        public static float Blend => Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);

        /// <summary>The person goes on as a mate: the one they were, and the one they are now, by id.</summary>
        public event Action BodyChanged;
        protected void TellBodyChanged() => BodyChanged?.Invoke();

        /// <summary>Take over the one the person plays in a new round.</summary>
        public abstract void Enter(Match match, PlayerBrain brain, MatchNarrator narrator);
        public abstract void BeforeStep();
        public abstract void AfterStep();

        /// <summary>Keys and buttons of this frame, for one that is alive.</summary>
        protected abstract void ReadKeys(Keyboard kb, Mouse mouse);

        /// <summary>Place the camera and bring everything on the glass up to date.</summary>
        protected abstract void Show(float dt);
        protected abstract void Unhook();

        /// <summary>Whether that raptor has begun its rush at the person.</summary>
        protected abstract bool ChargesAtMe(Raptor r);

        protected void TakeCamera(Camera camera, float fieldOfView, Func<Raptor, Vector3> raptorPlace)
        {
            foreach (var other in camera.GetComponents<MonoBehaviour>())
                if (other is SpectatorCamera || other is FreeCameraController) other.enabled = false;
            _camera = camera;
            _raptorPlace = raptorPlace;
            _sounds = GameSounds.Create(camera);
            camera.orthographic = false;
            camera.fieldOfView = fieldOfView;
            camera.nearClipPlane = 0.12f;
        }

        /// <summary>Forget everything of the round before.</summary>
        protected void StartOver(Match match, PlayerBrain brain, Vector3 place, Vector3 facing)
        {
            _match = match;
            _sim = match.Sim;
            _points = match.Points;
            _brain = brain;
            _was = _is = place;
            _yaw = Quaternion.LookRotation(facing).eulerAngles.y;
            _pitch = 0f;
            _eyeY = _points.Eye(_is).y;
            _look = Vector2.zero;
            _knock = _knockSpeed = Vector3.zero;
            _pressed = PlayerKeys.None;
            _diedAt = -1f;
            _lastLooked = -99f;
            _orbitPitch = 12f;
            _warned.Clear();
            _trod.Clear();
            _seen.Clear();
        }

        /// <summary>Ready to play: the mouse is the person's, unless they took it back between the rounds.</summary>
        protected void TakeMouse()
        {
            Capture(!_menuAfterBreak); // the click on the setup screen allows it, and between rounds it was never given back
            _menuAfterBreak = false;
        }

        /// <summary>This is the match that teaches the game.</summary>
        public bool Teaches { protected get; set; }

        protected void BuildMenu(string help, string hint, Action onLeave)
        {
            Canvas canvas = MenuUi.CreateCanvas("PauseMenu");
            canvas.sortingOrder = 5;
            _pauseMenu = canvas.gameObject;
            RectTransform panel = MenuUi.Box(canvas.transform, "Panel", MenuUi.Middle, Vector2.zero, new Vector2(460f, 300f), new Color(0.06f, 0.07f, 0.09f, 0.94f));
            MenuUi.Label(panel, "Help", new Vector2(0f, 72f), new Vector2(430f, 130f),
                help, 16, Color.white);
            MenuUi.Version(panel, new Vector2(1f, 0f), new Vector2(-12f, 6f));
            MenuUi.Button(panel, "Resume", MenuUi.Middle, new Vector2(0f, -32f), new Vector2(260f, 48f), "KEEP PLAYING", 18, () => Capture(true));
            MenuUi.Button(panel, "BackToSetupButton", MenuUi.Middle, new Vector2(0f, -98f), new Vector2(260f, 48f), "BACK TO SETUP", 18, () =>
            {
                Capture(false);
                Time.timeScale = 1f;
                onLeave();
            });

            _hint = MenuUi.Box(MenuUi.CreateCanvas("PlayHint").transform, "Hint", MenuUi.BottomMiddle, new Vector2(0f, 96f), new Vector2(760f, 40f), new Color(0.05f, 0.06f, 0.08f, 0.72f)).gameObject;
            MenuUi.Label(_hint.transform, "Text", Vector2.zero, new Vector2(750f, 36f), hint, 15, Color.white);
        }

        protected void Capture(bool on)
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

        /// <summary>The way the keys point, no longer than 1.</summary>
        protected static Vector2 Way(Keyboard kb) => Vector2.ClampMagnitude(new Vector2(
            Axis(kb.dKey.isPressed || kb.rightArrowKey.isPressed, kb.aKey.isPressed || kb.leftArrowKey.isPressed),
            Axis(kb.wKey.isPressed || kb.upArrowKey.isPressed, kb.sKey.isPressed || kb.downArrowKey.isPressed)), 1f);

        private static float Axis(bool plus, bool minus) => (plus ? 1f : 0f) - (minus ? 1f : 0f);

        /// <summary>An AI soldier fired. Everyone in earshot hears that.</summary>
        protected void OnShotNearby(Vector3 from, Vector3 to)
        {
            Vector3 at = _points.Eye(from);
            bool near = (at - transform.position).sqrMagnitude < 60f * 60f;
            _sounds.PlayAt(near ? Sound.Rifle : Sound.FarShot, at, near ? 0.6f : 0.45f, UnityEngine.Random.Range(0.92f, 1.06f), near ? 14f : 26f);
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
            if (_hint.activeSelf && (Teaches || Time.timeSinceLevelLoad > 1f && _sim.Clock.Time > 9.0)) _hint.SetActive(false);
            if (paused) return;

            _look = Vector2.zero;
            if (_captured && mouse != null && Time.unscaledTime > _settled)
                _look = Vector2.ClampMagnitude(mouse.delta.ReadValue(), 400f) * LookSensitivity;

            if (Alive)
            {
                _yaw += _look.x;
                _pitch = Mathf.Clamp(_pitch - _look.y, -85f, 85f);
                ReadKeys(kb, mouse);
            }
            else if (Time.time - _diedAt > Falling)
            {
                if (_captured && mouse.leftButton.wasPressedThisFrame) _pressed |= PlayerKeys.Next;
                if (kb.eKey.wasPressedThisFrame) _pressed |= PlayerKeys.TakeOver;
            }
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
            Show(dt);
        }

        /// <summary>Heavy feet on the ground, and the scream of one that has begun its charge at the player.</summary>
        protected void HearRaptors(float dt)
        {
            if (!_sim.IsRunning) return;
            foreach (Raptor r in _sim.Raptors)
            {
                if (!r.IsAlive || r == _sim.PlayedRaptor) continue;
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
                bool charging = ChargesAtMe(r);
                if (charging && Time.time > until) _sounds.PlayAt(Sound.Screech, at + Vector3.up * 4f, 1f, UnityEngine.Random.Range(0.9f, 1.08f), 26f);
                if (charging) _warned[r] = Time.time + 5f;
            }
        }

        // ---- after death ----

        /// <summary>One who has fallen can only choose whom to look at and go on as. The simulation says when.</summary>
        protected void ChooseBody()
        {
            _brain.Command = PlayerCommand.From(Vector2.zero, _yaw, 0f, _pressed & (PlayerKeys.Next | PlayerKeys.TakeOver));
            _pressed = PlayerKeys.None;
        }

        /// <summary>Fall to the ground and lie there. False once it is time to watch the others.</summary>
        /// <param name="back">How far it is thrown backwards, in units.</param>
        protected bool LieDown(Vector3 body, float height, PersonHud hud, float back = 0f)
        {
            if (_diedAt < 0f)
            {
                _diedAt = Time.time;
                _fellFrom = transform.position;
                Vector3 behind = Quaternion.Euler(0f, _yaw, 0f) * Vector3.back; // away from whoever it had its teeth in
                _landed = _fellFrom + behind * (Physics.Raycast(_fellFrom, behind, out RaycastHit wall, back + 0.5f) ? Mathf.Max(0f, wall.distance - 0.5f) : back);
                _orbitYaw = _yaw;
                hud.Announce("YOU ARE DOWN", new Color(1f, 0.42f, 0.3f), Falling);
            }
            float t = Time.time - _diedAt;
            if (t < Falling)
            {
                float fall = Mathf.SmoothStep(0f, 1f, t / 0.7f);
                Vector3 ground = _landed; ground.y = _points.Eye(body).y - _points.EyeHeight + height;
                transform.SetPositionAndRotation(Vector3.Lerp(_fellFrom, ground, fall * fall),
                    Quaternion.Euler(Mathf.Lerp(_pitch, -14f, fall) + _knock.x, _yaw + _knock.y, 68f * fall + _knock.z));
                hud.Darken(Mathf.SmoothStep(0f, 1f, (t - Falling + 0.8f) / 0.7f));
                return true;
            }
            hud.Darken(Mathf.Clamp01(1f - (t - Falling) / 0.5f));
            return false;
        }

        /// <summary>Behind somebody, pulled in when a wall is in the way.</summary>
        /// <param name="facing">Where they look. The camera follows it when the mouse is left alone.</param>
        protected void Orbit(float dt, Vector3 head, Vector3 from, Vector3? facing)
        {
            if (_look != Vector2.zero) _lastLooked = Time.time;
            _orbitYaw += _look.x;
            _orbitPitch = Mathf.Clamp(_orbitPitch - _look.y, -15f, 60f);
            if (facing.HasValue && Time.time - _lastLooked > 2.5f)
                _orbitYaw = Mathf.LerpAngle(_orbitYaw, Quaternion.LookRotation(facing.Value).eulerAngles.y, 1f - Mathf.Exp(-2.5f * dt));

            Quaternion turn = Quaternion.Euler(_orbitPitch, _orbitYaw, 0f);
            Vector3 away = turn * from;
            float room = Physics.Raycast(head, away.normalized, out RaycastHit wall, away.magnitude + 0.4f) ? Mathf.Max(0.5f, wall.distance - 0.4f) : away.magnitude;
            Vector3 to = head + away.normalized * room;
            to.y = Mathf.Max(to.y, _points.Eye(new Vector3(to.x, 0f, to.z)).y - _points.EyeHeight + 0.5f);
            bool jump = (transform.position - to).sqrMagnitude > 400f;
            transform.SetPositionAndRotation(jump ? to : Vector3.Lerp(transform.position, to, 1f - Mathf.Exp(-14f * dt)), turn);
        }

        protected void LookAlong(Vector3 facing)
        {
            _lastLooked = -9f;
            _orbitYaw = Quaternion.LookRotation(facing).eulerAngles.y;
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
    }
}
