using System;
using DinoHunt.Sim;
using UnityEngine;

namespace DinoHunt.Core
{
    /// <summary>What the raptor a person plays has just done. For the view only.</summary>
    public enum RaptorMove { Bite, Snap, Leap, Catch, Stumble, Charge }

    /// <summary>
    /// The raptor a person plays. It takes the place of the AI's choices for that one raptor, so a match of AI
    /// raptors never runs a line of this. Same body, same senses and same ground as the rest of the pack.
    /// </summary>
    public sealed partial class Simulation
    {
        /// <summary>The raptor a person plays, or null. Known from the start.</summary>
        public Raptor PlayedRaptor { get; private set; }

        /// <summary>View-only hooks. Nothing in the simulation depends on them.</summary>
        public event Action<RaptorMove, Agent> PlayedRaptorDid;

        /// <summary>A raptor was shot, and from where.</summary>
        public event Action<Raptor, Vector3> RaptorHurt;

        /// <summary>What the person did as a raptor this round, in every body they had.</summary>
        public int PersonBites { get; private set; }
        public int PersonKills { get; private set; }

        private Raptor _raptorJoined;
        private Vector3 _leapWay;

        /// <summary>The person gets the raptor whose lair is nearest the nest: that one is sure to be able to guard it.</summary>
        private void GiveRaptorTo(PlayerBrain player)
        {
            if (player == null || !player.PlaysRaptor) return;
            foreach (Raptor r in _raptors)
                if (PlayedRaptor == null || (r.Position - _points.Nest).sqrMagnitude < (PlayedRaptor.Position - _points.Nest).sqrMagnitude - 0.01f)
                    PlayedRaptor = r;
        }

        private void StepPlayedRaptor(Raptor r, PlayerCommand command)
        {
            RaptorPlayerConfig rules = Config.raptorPlayer;
            if (_raptorJoined != r)
            {
                _raptorJoined = r;
                Log.PlayerJoined(r.LogId, "raptors");
            }
            PlayerCommand before = _command;
            if (!command.Equals(before)) Log.PlayerInput(r.LogId, command);
            _command = command;
            bool Pressed(PlayerKeys key) => command.Has(key) && !before.Has(key);

            float dt = Config.fixedDeltaTime;
            Quaternion heading = Quaternion.Euler(0f, command.Yaw * 0.01f, 0f);
            r.Facing = heading * Vector3.forward;
            r.LeapCooldown = Mathf.Max(0f, r.LeapCooldown - dt);
            r.StumbleLeft = Mathf.Max(0f, r.StumbleLeft - dt);
            r.Noticed = 1f;

            if (r.LeapLeft > 0f)
            {
                FlyOn(r, dt);
                return;
            }

            bool steady = r.StumbleLeft <= 0f;
            if (steady && r.LeapCooldown <= 0f && r.AttackCooldown <= 0f && Pressed(PlayerKeys.Leap))
            {
                r.LeapLeft = rules.leapSeconds;
                r.LeapCooldown = rules.leapInterval;
                r.Committed = true;
                _leapWay = r.Facing;
                PlayedRaptorDid?.Invoke(RaptorMove.Leap, null);
                FlyOn(r, dt);
                return;
            }

            // The rush needs prey, as it does for the rest of the pack, and it starts with the same scream.
            bool charging = steady && command.Has(PlayerKeys.Charge) && command.Ahead > 0;
            if (charging && r.Target == null)
            {
                r.Target = PreyAhead(r);
                if (r.Target != null)
                {
                    r.LostSightTimer = 0f;
                    ScreamAt(r, r.Target);
                    PlayedRaptorDid?.Invoke(RaptorMove.Charge, r.Target);
                }
            }
            charging &= r.Target != null;
            bool stalking = steady && !charging && command.Has(PlayerKeys.Quiet);
            if (stalking) r.Noticed = rules.stalkNoticed;
            r.Committed = charging;
            r.State = charging ? RaptorState.Hunting : RaptorState.Idle;

            float speed = charging ? Config.raptorChargeSpeed : Config.raptorSpeed * (!steady ? rules.stumbleSpeed : stalking ? rules.stalkSpeed : 1f);
            Vector3 wish = Vector3.ClampMagnitude(new Vector3(command.Strafe, 0f, command.Ahead) * 0.01f, 1f);
            r.Position = OnItsLeash(r, AlongWalls(r.Position, heading * wish * (speed * dt)));
            KeepRoom(r);

            if (!steady || r.AttackCooldown > 0f || !command.Has(PlayerKeys.Fire)) return;
            Agent prey = InJaws(r, rules.biteReach, rules.biteAngle);
            if (prey != null) Bite(r, prey, RaptorMove.Bite);
            else if (Pressed(PlayerKeys.Fire))
            {
                r.AttackCooldown = rules.snapSeconds;
                PlayedRaptorDid?.Invoke(RaptorMove.Snap, null);
            }
        }

        /// <summary>Step back from the nearest soldier it has come too close to.</summary>
        private void KeepRoom(Raptor r)
        {
            float room = Config.raptorPlayer.bodyRoom;
            Agent near = InJaws(r, room, 180f);
            if (near == null) return;
            Vector3 away = r.Position - near.Position; away.y = 0f;
            float gap = away.magnitude;
            Vector3 way = gap > 0.01f ? away / gap : -r.Facing;
            r.Position = OnItsLeash(r, AlongWalls(r.Position, way * Mathf.Min(room - gap, Config.raptorChargeSpeed * Config.fixedDeltaTime)));
        }

        /// <summary>In the air: straight on, until it lands on somebody, on a wall or on nothing.</summary>
        private void FlyOn(Raptor r, float dt)
        {
            RaptorPlayerConfig rules = Config.raptorPlayer;
            r.LeapLeft -= dt;
            Vector3 to = r.Position + _leapWay * (rules.leapSpeed * dt);
            var ground = _pathfinder as IGroundCheck;
            bool blocked = ground != null && !ground.IsClear(r.Position, to);
            if (!blocked) r.Position = OnItsLeash(r, to);

            Agent prey = InJaws(r, rules.leapCatch, 180f);
            if (prey == null && !blocked && r.LeapLeft > 0f) return;

            r.LeapLeft = 0f;
            r.Committed = false;
            Log.RaptorLeap(r, prey);
            if (prey != null)
            {
                Bite(r, prey, RaptorMove.Catch);
                return;
            }
            r.StumbleLeft = rules.stumbleSeconds;
            PlayedRaptorDid?.Invoke(RaptorMove.Stumble, null);
        }

        private void Bite(Raptor r, Agent prey, RaptorMove move)
        {
            r.AttackCooldown = Config.raptorAttackInterval;
            PlayedRaptorDid?.Invoke(move, prey);
            Hurt?.Invoke(prey, r.Position, r);
            ApplyDamage(prey, BiteAt(prey), r.LogId, "raptor", "claw");
            PersonBites++;
            if (!prey.IsAlive) PersonKills++;
        }

        /// <summary>The nearest soldier within reach, near enough to straight ahead, and not behind a wall.</summary>
        private Agent InJaws(Raptor r, float reach, float angle)
        {
            Agent best = null;
            float nearest = reach, ahead = Mathf.Cos(angle * Mathf.Deg2Rad);
            foreach (Agent a in _agents)
            {
                if (!a.IsAlive) continue;
                Vector3 to = a.Position - r.Position; to.y = 0f;
                float far = to.magnitude;
                if (far > nearest || far > 1.2f && Vector3.Dot(to / far, r.Facing) < ahead) continue; // one underfoot is in every direction
                if (!_los.CanSee(_points.Eye(r.Position), _points.Eye(a.Position))) continue;
                nearest = far;
                best = a;
            }
            return best;
        }

        /// <summary>Whom a charge would be at: sensed and in reach by the pack's own rules, and the nearest to where the person looks.</summary>
        public Agent PreyAhead(Raptor r)
        {
            Agent best = null;
            float bestScore = 0.5f; // no more than 60 degrees to the side
            foreach (Agent a in _agents)
            {
                if (!a.IsAlive || !WithinReach(r, a) || !CanRaptorSense(r, a)) continue;
                float score = Vector3.Dot(Flatten(a.Position - r.Position), r.Facing);
                if (score > bestScore) { bestScore = score; best = a; }
            }
            return best;
        }

        /// <summary>Whether a bite now would land.</summary>
        public bool PreyInJaws => PlayedRaptor != null && InJaws(PlayedRaptor, Config.raptorPlayer.biteReach, Config.raptorPlayer.biteAngle) != null;

        /// <summary>Nothing between the raptor and the soldier. For the view only.</summary>
        public bool InPlainView(Raptor r, Agent a, float within) =>
            (a.Position - r.Position).sqrMagnitude <= within * within && _los.CanSee(_points.Eye(r.Position), _points.Eye(a.Position));

        // ---- what its nose tells the person ----

        /// <summary>A wounded soldier, by the same rule that lets the pack smell blood from further off.</summary>
        public bool SmellsBlood(Raptor r, Agent a)
        {
            float far = Config.raptorScentRadius * Config.raptorWoundedScentMultiplier;
            return a.IsAlive && a.Health < a.MaxHealth * 0.5f && (a.Position - r.Position).sqrMagnitude <= far * far;
        }

        /// <summary>A stolen egg, for as long as it is on ground the raptor can reach.</summary>
        public bool SmellsEgg(Raptor r, Egg egg, out Vector3 place)
        {
            place = egg.State == EggState.Carried ? egg.Carrier.Position : egg.Position;
            if (egg.State != EggState.Carried && egg.State != EggState.Dropped) return false;
            Vector3 d = place - Territory(r); d.y = 0f;
            return d.magnitude <= Config.raptorLeashDistance + Config.raptorPlayer.biteReach;
        }

        /// <summary>How near the raptor is to the end of the ground its pack keeps to, in units.</summary>
        public float RoomToRoam(Raptor r)
        {
            Vector3 d = r.Position - Territory(r); d.y = 0f;
            return Config.raptorLeashDistance - d.magnitude;
        }
    }
}
