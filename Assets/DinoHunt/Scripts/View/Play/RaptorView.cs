using System;
using DinoHunt.Core;
using DinoHunt.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DinoHunt.View
{
    /// <summary>
    /// A person as one raptor of the family: low to the ground, a wide view past the own snout and claws. After
    /// death it follows the rest of the pack. The rules are in Simulation.RaptorPlayer.cs. The roar is only here:
    /// it is logged as a key like any other, but no soldier and no raptor takes notice of it.
    /// </summary>
    public sealed class RaptorView : PersonView
    {
        private const float WideView = 80f, ChargeView = 92f, LeapView = 98f;
        private const float RunHeight = 3.1f, StalkHeight = 2.2f, ChargeHeight = 2.7f; // of the eyes, in units; a soldier's are at 3.3
        private const float RoarEvery = 4f;

        private Raptor _me;
        private RaptorBody _body;
        private RaptorHud _hud;
        private float _height, _walked, _strode, _roared = -99f, _air;

        // After death
        private Raptor _watched;
        private MatchNarrator _narrator;

        public override bool Ready => _me != null;
        public override bool Alive => _me.IsAlive;

        /// <summary>Once for a match. Call Enter for each round.</summary>
        public static RaptorView Begin(Camera camera, UnitModelSlot model, float size, Func<Raptor, Vector3> raptorPlace, Action onLeave)
        {
            var view = camera.gameObject.AddComponent<RaptorView>();
            view.TakeCamera(camera, WideView, raptorPlace);
            if (model.HasModel) view._body = RaptorBody.Attach(camera.transform, model, size);
            view.BuildMenu("WASD to run, hold C to stalk unseen\nHold Shift to charge at prey ahead\nSpace to leap, left mouse button to bite, R to roar\nEsc for this menu. The match waits.",
                "WASD run   |   C stalk   |   Shift charge   |   Space leap   |   left mouse bite   |   R roar   |   Esc menu", onLeave);
            return view;
        }

        public override void Enter(Match match, PlayerBrain brain, MatchNarrator narrator)
        {
            Unhook();
            _narrator = narrator;
            StartOver(match, brain, match.Sim.PlayedRaptor.Position, match.Sim.PlayedRaptor.Facing);
            Become(match.Sim.PlayedRaptor);
            _sim.PlayedRaptorDid += OnDid;
            _sim.RaptorHurt += OnHurt;
            _sim.Hurt += OnSoldierHurt;
            _sim.ShotFired += OnShotNearby;
            _sim.TookOver += OnTookOver;

            if (Teaches) _hud.Lesson = _lesson = MakeLesson();
            TakeMouse();
            _hud.Announce(match.Round == 1 ? "YOU ARE A RAPTOR. STOP THE EGGS GETTING HOME" : match.Round == match.Rounds ? "LAST ROUND" : "ROUND " + match.Round, Color.white, 5f);
        }

        private void Become(Raptor raptor)
        {
            _me = raptor;
            _height = RunHeight;
            _strode = 0f;
            _watched = null;
            if (_hud != null) Destroy(_hud.gameObject);
            _hud = RaptorHud.Show(_camera, _match, _me, _narrator, _sounds);
            _hud.Lesson = _lesson;
        }

        private Lesson _lesson;
        private bool _charged, _bit;

        private Lesson MakeLesson()
        {
            Vector3 start = _me.Position;
            _charged = _bit = false;
            return new Lesson("")
                .Add("Look with the mouse and run with <b>W A S D</b>", () => (_me.Position - start).magnitude > 12f)
                .Add("Hold <b>C</b> to stalk. You are hard to see then", () => _me.Noticed < 1f)
                .Add("Soldiers are coming for the eggs. Go and meet one", () => _sim.PreyAhead(_me) != null)
                .Add("Look at a soldier and hold <b>Shift</b> to charge", () => _charged)
                .Add("<b>Left mouse button</b> bites. <b>Space</b> leaps the last few metres", () => _bit);
        }

        private void OnTookOver()
        {
            StartOver(_match, _brain, _sim.PlayedRaptor.Position, _sim.PlayedRaptor.Facing);
            Become(_sim.PlayedRaptor);
            _hud.Announce("YOU ARE NOW RAPTOR " + (_me.Id + 1), Color.white, 2.5f);
            TellBodyChanged();
        }

        // ---- into the simulation ----

        public override void BeforeStep()
        {
            _was = _is;
            Keyboard kb = Keyboard.current;
            if (kb == null || !_sim.IsRunning) return;
            if (!_me.IsAlive) { ChooseBody(); return; }

            PlayerKeys keys = _pressed;
            _pressed = PlayerKeys.None;
            if (_captured && Mouse.current != null && Mouse.current.leftButton.isPressed) keys |= PlayerKeys.Fire;
            if (kb.cKey.isPressed) keys |= PlayerKeys.Quiet;
            if (kb.leftShiftKey.isPressed) keys |= PlayerKeys.Charge;
            _brain.Command = PlayerCommand.From(Way(kb), _yaw, _pitch, keys);
        }

        public override void AfterStep()
        {
            _is = _me.Position;
            if (_is == _was || !_me.IsAlive || _me.LeapLeft > 0f) return;
            _strode += Vector3.Distance(_is, _was);
            bool stalks = Stalks;
            if (_strode < (_me.Committed ? 6.5f : stalks ? 3f : 4f)) return;
            _strode = 0f;
            _sounds.Play(Sound.HeavyStep, _me.Committed ? 0.4f : stalks ? 0.05f : 0.18f, UnityEngine.Random.Range(0.9f, 1.15f));
            if (_me.Committed) _knockSpeed += new Vector3(22f, 0f, UnityEngine.Random.Range(-12f, 12f));
        }

        private bool Stalks => _me.Noticed < 1f;

        // ---- out of the simulation ----

        private void OnDid(RaptorMove move, Agent prey)
        {
            _charged |= move == RaptorMove.Charge;
            _bit |= move == RaptorMove.Bite || move == RaptorMove.Catch;
            switch (move)
            {
                case RaptorMove.Leap:
                    _sounds.Play(Sound.Screech, 0.6f, 0.72f);
                    _body?.Swipe();
                    _knockSpeed += new Vector3(-70f, 0f, 0f);
                    break;
                case RaptorMove.Charge:
                    _sounds.Play(Sound.Screech, 0.7f, UnityEngine.Random.Range(0.95f, 1.05f));
                    break;
                case RaptorMove.Snap:
                    _body?.Bite();
                    _sounds.Play(Sound.Bite, 0.18f, 1.5f);
                    break;
                case RaptorMove.Stumble:
                    _sounds.Play(Sound.HeavyStep, 0.9f, 0.8f);
                    _knockSpeed += new Vector3(190f, UnityEngine.Random.Range(-60f, 60f), UnityEngine.Random.value < 0.5f ? 200f : -200f);
                    break;
                default: // teeth in somebody
                {
                    bool killed = prey.Health <= _sim.BiteAt(prey); // the bite is only about to be dealt
                    _body?.Bite();
                    _body?.Swipe();
                    _sounds.Play(Sound.Bite, 0.9f, UnityEngine.Random.Range(0.94f, 1.06f));
                    _knockSpeed += new Vector3(70f, 0f, UnityEngine.Random.value < 0.5f ? 90f : -90f);
                    Vector3 at = _points.Eye(prey.Position) + Vector3.down * 0.6f;
                    BitsFx.Spawn(at, (at - transform.position).normalized + Vector3.up * 0.5f, BitsFx.Blood, 14, 0.08f, 6f);
                    _hud.Hit(move == RaptorMove.Catch, killed);
                    if (killed) _hud.Announce(prey.CarriedEgg != null ? "THIEF DOWN, THE EGG IS SAFE" : "SOLDIER DOWN", new Color(1f, 0.82f, 0.35f), 1.8f);
                    else if (move == RaptorMove.Catch) _hud.Announce("CAUGHT", new Color(1f, 0.82f, 0.35f), 0.9f);
                    break;
                }
            }
        }

        private void OnHurt(Raptor victim, Vector3 from)
        {
            if (victim != _me) return;
            _hud.Hurt(from, 0.07f, 0.55f); // many small hits must not blind it
            _sounds.Play(Sound.Hurt, 0.35f, UnityEngine.Random.Range(0.75f, 0.9f));
            _knockSpeed += new Vector3(-9f, 0f, UnityEngine.Random.Range(-14f, 14f));
        }

        private void OnSoldierHurt(Agent victim, Vector3 from, Raptor raptor)
        {
            if (raptor != null && raptor != _me) _sounds.PlayAt(Sound.Bite, _points.Eye(raptor.Position), 0.8f);
        }

        // ---- every frame ----

        protected override void ReadKeys(Keyboard kb, Mouse mouse)
        {
            if (_captured && mouse.leftButton.wasPressedThisFrame) _pressed |= PlayerKeys.Fire;
            if (kb.spaceKey.wasPressedThisFrame || _captured && mouse.rightButton.wasPressedThisFrame) _pressed |= PlayerKeys.Leap;
            if (!kb.rKey.wasPressedThisFrame || Time.time - _roared < RoarEvery) return;
            _roared = Time.time;
            _pressed |= PlayerKeys.Roar;
            _body?.Roar();
            _sounds.Play(Sound.Roar, 0.9f, UnityEngine.Random.Range(0.95f, 1.05f));
        }

        protected override bool ChargesAtMe(Raptor r) => false; // they are family

        protected override void Show(float dt)
        {
            bool playing = _me.IsAlive && _sim.IsRunning;
            if (_me.IsAlive) SeeAsRaptor(dt);
            else SeeAsWatcher(dt);
            HearRaptors(dt);
            if (_body != null) _body.gameObject.SetActive(playing);
            _hud.Refresh(playing, _me.IsAlive || Time.time - _diedAt < Falling ? null : _watched);
        }

        private void SeeAsRaptor(float dt)
        {
            Vector3 place = Place;
            float speed = (_is - _was).magnitude / Time.fixedDeltaTime, pace = Mathf.Clamp01(speed / _sim.Config.raptorChargeSpeed);
            bool leaps = _me.LeapLeft > 0f, charges = _me.Committed && !leaps;
            float flown = leaps ? 1f - _me.LeapLeft / _sim.Config.raptorPlayer.leapSeconds : 0f;
            _air = Mathf.Lerp(_air, leaps ? Mathf.Sin(flown * Mathf.PI) * 1.5f : 0f, 1f - Mathf.Exp(-22f * dt));

            float stumble = _me.StumbleLeft / _sim.Config.raptorPlayer.stumbleSeconds;
            float height = Stalks ? StalkHeight : charges ? ChargeHeight : RunHeight;
            _height = Mathf.Lerp(_height, height - stumble * 1.3f, 1f - Mathf.Exp(-9f * dt));
            _walked += speed * dt;
            float bob = Mathf.Sin(_walked * (charges ? 0.95f : 1.4f)) * (charges ? 0.16f : 0.07f) * Mathf.Clamp01(speed / 6f) * (Stalks ? 0.4f : 1f);
            float ground = _points.Eye(place).y - _points.EyeHeight;
            _eyeY = Mathf.Lerp(_eyeY, ground, 1f - Mathf.Exp(-16f * dt)); // ease over kerbs and trench lips

            float roar = Time.time - _roared, shake = roar < 1.2f ? Mathf.Sin(roar / 1.2f * Mathf.PI) : 0f;
            transform.SetPositionAndRotation(new Vector3(place.x, _eyeY + _height + bob + _air, place.z),
                Quaternion.Euler(_pitch + _knock.x - shake * 3f, _yaw + _knock.y + shake * Mathf.Sin(Time.time * 71f) * 0.7f,
                    _knock.z + _look.x * -0.07f + shake * Mathf.Sin(Time.time * 57f)));
            float view = leaps ? LeapView : charges ? ChargeView : WideView;
            _camera.fieldOfView = Mathf.Lerp(_camera.fieldOfView, view, 1f - Mathf.Exp(-7f * dt));
            _body?.Pose(dt, _look / LookSensitivity, pace, Stalks, charges, leaps, _camera.fieldOfView);
        }

        // ---- after death ----

        private void SeeAsWatcher(float dt)
        {
            _camera.fieldOfView = Mathf.Lerp(_camera.fieldOfView, 68f, 1f - Mathf.Exp(-3f * dt));
            if (LieDown(_me.Position, 1.7f, _hud, 5f)) return;

            if (_watched != _sim.WatchedRaptor)
            {
                _watched = _sim.WatchedRaptor;
                if (_watched != null) LookAlong(_watched.Facing);
            }
            if (_watched != null) Orbit(dt, _points.Eye(_watched.Position) + Vector3.up * 1.6f, new Vector3(0f, 1.5f, -13f), _watched.Facing);
            else Orbit(dt, _points.Eye(_points.Nest) + Vector3.up * 0.5f, new Vector3(0f, 8f, -34f), null);
        }

        protected override void Unhook()
        {
            if (_sim == null) return;
            _sim.PlayedRaptorDid -= OnDid;
            _sim.RaptorHurt -= OnHurt;
            _sim.Hurt -= OnSoldierHurt;
            _sim.ShotFired -= OnShotNearby;
            _sim.TookOver -= OnTookOver;
        }
    }
}
