using System;
using DinoHunt.Arena;
using DinoHunt.Core;
using DinoHunt.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DinoHunt.View
{
    /// <summary>
    /// A person as a soldier: turns keys and mouse into the command the simulation carries out, and shows the
    /// match through that soldier's eyes. After death it follows the teammates still alive. It holds no rules;
    /// those are in Simulation.Player.cs.
    /// </summary>
    public sealed class PlayerView : PersonView
    {
        private Agent _me;
        private MatchNarrator _narrator;
        private PlayerArms _arms;
        private PlayerHud _hud;

        private Vector2 _recoil;
        private float _walked, _strode, _beat;
        private bool _reloading;
        private float _lastReload;
        private int _health;
        private float _hurtAt = -99f;
        private const float HeartSeconds = 9f;

        // After death
        private Agent _watched;

        public override bool Ready => _me != null;
        public override bool Alive => _me.IsAlive;

        /// <summary>Once for a match. Call Enter for each round.</summary>
        public static PlayerView Begin(Camera camera, SoldierSlot soldier, bool blue, Func<Raptor, Vector3> raptorPlace, Action onLeave)
        {
            var view = camera.gameObject.AddComponent<PlayerView>();
            view.TakeCamera(camera, 68f, raptorPlace);
            view._arms = PlayerArms.Attach(camera.transform, soldier, blue);
            view.BuildMenu("WASD to run, Shift to walk and aim steadily\nLeft mouse button to shoot, R to reload\nE to pick up an egg, G to drop it\n1 follow me, 2 hold here, 3 get an egg: again to let them go on\nEsc for this menu. The match waits.",
                "WASD run  |  Shift walk  |  mouse shoot  |  R reload  |  E egg  |  G drop  |  1 follow  2 hold  3 get egg  |  Esc menu", onLeave);
            return view;
        }

        /// <summary>Take over the soldier of a new round, with everything from the last one forgotten.</summary>
        public override void Enter(Match match, PlayerBrain brain, MatchNarrator narrator)
        {
            Unhook();
            _narrator = narrator;
            StartOver(match, brain, match.Sim.Agents[brain.AgentId].Position, match.Sim.Agents[brain.AgentId].Facing);
            Become(match.Sim.Agents[brain.AgentId]);
            _sim.PlayerFired += OnFired;
            _sim.Hurt += OnHurt;
            _sim.ShotFired += OnShotNearby;
            _sim.TookOver += OnTookOver;

            if (Teaches) _hud.Lesson = _lesson = MakeLesson();
            TakeMouse();
            string team = _me.Team == Team.Blue ? "YOU ARE ON THE BLUE TEAM" : "YOU ARE ON THE RED TEAM";
            _hud.Announce(match.Round == 1 ? team : match.Round == match.Rounds ? "LAST ROUND" : "ROUND " + match.Round, Color.white, 4f);
        }

        private void Become(Agent soldier)
        {
            _me = soldier;
            _health = Mathf.CeilToInt(_me.Health);
            _recoil = Vector2.zero;
            _strode = _beat = 0f;
            _reloading = false;
            _hurtAt = -99f;
            _watched = null;
            if (_hud != null) Destroy(_hud.gameObject);
            _hud = PlayerHud.Show(_camera, _match, _me, _narrator, _sounds);
            _hud.Lesson = _lesson;
        }

        private Lesson _lesson;
        private bool _hitSomething;

        private Lesson MakeLesson()
        {
            Vector3 start = _me.Position;
            _hitSomething = false;
            return new Lesson("An egg is home. The side with the most eggs when time is up wins\n<size=16><color=#C8CCC8>the rivals are coming for the rest. Go back for another one</color></size>")
                .Add("Look with the mouse and run with <b>W A S D</b>", () => (_me.Position - start).magnitude > 12f)
                .Add("Press <b>1</b> and your team stays with you", () => _sim.Order == SquadOrder.Follow)
                .Add("Run to the NEST marker. The eggs are there", () => Vector3.Distance(_me.Position, _points.Nest) < 70f)
                .Add("Raptors guard the eggs. Hold the <b>left mouse button</b> to shoot one", () => _hitSomething)
                .Add("Walk up to an egg and press <b>E</b>", () => _me.CarriedEgg != null)
                .Add("Pick up an egg again and take it home", BroughtHome);
        }

        private bool BroughtHome()
        {
            bool had = _carried != null;
            Egg was = _carried;
            _carried = _me.CarriedEgg;
            return had && _carried == null && was.State == EggState.Delivered;
        }

        private Egg _carried;

        private void OnTookOver()
        {
            StartOver(_match, _brain, _sim.Player.Position, _sim.Player.Facing);
            Become(_sim.Player);
            _hud.Announce("YOU ARE NOW " + _me.Name.ToUpperInvariant(), Color.white, 2.5f);
            TellBodyChanged();
        }

        // ---- into the simulation ----

        /// <summary>Right before each tick: hand over what the person is doing.</summary>
        public override void BeforeStep()
        {
            _was = _is;
            Keyboard kb = Keyboard.current;
            if (kb == null || !_sim.IsRunning) return;
            if (!_me.IsAlive) { ChooseBody(); return; }

            PlayerKeys keys = _pressed;
            _pressed = PlayerKeys.None;
            if (_captured && Mouse.current != null && Mouse.current.leftButton.isPressed) keys |= PlayerKeys.Fire;
            if (kb.leftShiftKey.isPressed) keys |= PlayerKeys.Quiet;
            _brain.Command = PlayerCommand.From(Way(kb), _yaw, _pitch, keys);
        }

        public override void AfterStep()
        {
            _is = _me.Position;
            if (_is == _was || !_me.IsAlive) return;
            _strode += Vector3.Distance(_is, _was);
            if (_strode < (_brain.Command.Has(PlayerKeys.Quiet) ? 2.6f : 4.2f)) return;
            _strode = 0f;
            _sounds.Play(Sound.Step, _brain.Command.Has(PlayerKeys.Quiet) ? 0.08f : 0.3f, UnityEngine.Random.Range(0.85f, 1.15f));
        }

        // ---- out of the simulation ----

        private void OnFired(PlayerShot shot)
        {
            _hitSomething |= shot.Soldier != null || shot.Raptor != null;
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
            bool killed = shot.Raptor != null ? !shot.Raptor.IsAlive : shot.Soldier.Health <= dealt;
            _hud.Hit(head, killed);
            _sounds.Play(killed ? Sound.Kill : head ? Sound.HeadHit : Sound.Hit, 0.5f);
            if (killed) _hud.Announce(shot.Raptor != null ? "RAPTOR DOWN" : head ? "HEADSHOT" : "ENEMY DOWN", new Color(1f, 0.82f, 0.35f), 1.6f);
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

        protected override void ReadKeys(Keyboard kb, Mouse mouse)
        {
            if (_captured && mouse.leftButton.wasPressedThisFrame) _pressed |= PlayerKeys.Fire;
            if (kb.rKey.wasPressedThisFrame) _pressed |= PlayerKeys.Reload;
            if (kb.eKey.wasPressedThisFrame) _pressed |= PlayerKeys.Use;
            if (kb.gKey.wasPressedThisFrame) _pressed |= PlayerKeys.Drop;
            if (kb.digit1Key.wasPressedThisFrame) _pressed |= PlayerKeys.Follow;
            if (kb.digit2Key.wasPressedThisFrame) _pressed |= PlayerKeys.HoldHere;
            if (kb.digit3Key.wasPressedThisFrame) _pressed |= PlayerKeys.GetEgg;
        }

        protected override void Show(float dt)
        {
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

        // ---- after death ----

        private void SeeAsWatcher(float dt)
        {
            if (_diedAt < 0f) _arms.gameObject.SetActive(false);
            if (LieDown(_me.Position, 1.7f, _hud)) return; // above the nest's sticks

            if (_watched != _sim.WatchedSoldier)
            {
                _watched = _sim.WatchedSoldier;
                if (_watched != null) LookAlong(_watched.Facing);
            }

            // Over the right shoulder. With nobody left, round the nest.
            if (_watched != null) Orbit(dt, _points.Eye(_watched.Position) + Vector3.up * 0.5f, new Vector3(1.4f, 0.5f, -6.5f), _watched.Facing);
            else Orbit(dt, _points.Eye(_points.Nest) + Vector3.up * 0.5f, new Vector3(0f, 8f, -34f), null);
        }

        protected override bool ChargesAtMe(Raptor r) => r.Committed && r.Target == _me && _me.IsAlive;

        protected override void Unhook()
        {
            if (_sim == null) return;
            _sim.PlayerFired -= OnFired;
            _sim.Hurt -= OnHurt;
            _sim.ShotFired -= OnShotNearby;
            _sim.TookOver -= OnTookOver;
        }
    }
}
