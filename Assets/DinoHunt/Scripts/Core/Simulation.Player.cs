using System;
using DinoHunt.Sim;
using UnityEngine;

namespace DinoHunt.Core
{
    /// <summary>What became of a shot the player aimed. For the view only.</summary>
    public readonly struct PlayerShot
    {
        public readonly Vector3 From, To;
        public readonly Agent Soldier;  // hit, or null
        public readonly Raptor Raptor;  // hit, or null
        public readonly HitZone Zone;
        public readonly bool Stopped;   // by anything at all, rather than flying off
        public readonly WeaponSpec Weapon;

        public PlayerShot(Vector3 from, Vector3 to, Agent soldier, Raptor raptor, HitZone zone, bool stopped, WeaponSpec weapon)
        {
            From = from; To = to; Soldier = soldier; Raptor = raptor; Zone = zone; Stopped = stopped; Weapon = weapon;
        }
    }

    /// <summary>
    /// The soldier a person plays. Reached only through an ActionType.Manual decision, so a match of AI
    /// soldiers never runs a line of this. Same clock, same seed, same rules for everyone else.
    /// </summary>
    public sealed partial class Simulation
    {
        /// <summary>The soldier a person has taken over, or null.</summary>
        public Agent Player { get; private set; }

        /// <summary>How far the gun has climbed off the point aimed at, in degrees: x to the right, y up.</summary>
        public Vector2 Recoil { get; private set; }

        /// <summary>The most a shot fired now would stray from the crosshair, in degrees.</summary>
        public float Spread => Player == null ? 0f : MovingSpread() + _burst;

        /// <summary>What stops the player's shots. Set it when the sightline test cannot tell how far a shot flies.</summary>
        public IShotWalls ShotWalls;

        /// <summary>View-only hooks. Nothing in the simulation depends on them.</summary>
        public event Action<PlayerShot> PlayerFired;

        /// <summary>A soldier was hit: who, from where, and by which raptor (null = a bullet).</summary>
        public event Action<Agent, Vector3, Raptor> Hurt;

        private const float DrawTime = 0.45f; // seconds until a weapon just taken in hand can fire
        private PlayerCommand _command;
        private float _pace;  // 0 standing .. 1 running, easing off after a stop
        private float _burst; // spread piled up by shots in a row
        private int _shotsInRow;

        private void StepPlayer(Agent agent, PlayerCommand command)
        {
            PlayerConfig rules = Config.player;
            if (Player != agent)
            {
                Player = agent;
                agent.Weapon = new WeaponState(rules.rifle, rules.pistol);
                Log.PlayerJoined(AgentId(agent), TeamName(agent));
            }

            PlayerCommand before = _command;
            if (!command.Equals(before)) Log.PlayerInput(AgentId(agent), command);
            _command = command;
            bool Pressed(PlayerKeys key) => command.Has(key) && !before.Has(key);

            HearOrders(agent, command, before);

            float dt = Config.fixedDeltaTime;
            Quaternion heading = Quaternion.Euler(0f, command.Yaw * 0.01f, 0f);
            agent.Facing = heading * Vector3.forward;
            agent.Path.Clear();
            agent.PathIndex = 0;

            float speed = agent.Speed * (agent.CarriedEgg != null ? Config.carrySpeedMultiplier : 1f) * (command.Has(PlayerKeys.Quiet) ? rules.quietSpeed : 1f);
            Vector3 wish = Vector3.ClampMagnitude(new Vector3(command.Strafe, 0f, command.Ahead) * 0.01f, 1f);
            Vector3 from = agent.Position;
            agent.Position = AlongWalls(from, heading * wish * (speed * dt));
            float pace = Mathf.Clamp01((agent.Position - from).magnitude / (agent.Speed * dt));
            _pace = Mathf.MoveTowards(_pace, pace, dt / rules.settleSeconds);

            if (Pressed(PlayerKeys.Drop) && agent.CarriedEgg != null) DropEgg(agent);
            else if (Pressed(PlayerKeys.Use) && agent.CarriedEgg == null) PickUpEgg(agent);
            if (agent.CarriedEgg != null) BankEgg(agent);

            agent.Weapon.Stow(agent.CarriedEgg != null, DrawTime);
            if (Pressed(PlayerKeys.Reload)) agent.Weapon.Reload();

            bool single = ReferenceEquals(agent.Weapon.Active, rules.pistol);
            WeaponSpec fired = Pressed(PlayerKeys.Fire) || command.Has(PlayerKeys.Fire) && !single ? agent.Weapon.Fire() : null;
            if (fired != null) Shoot(agent, fired, command);
            else if (agent.Weapon.Cooldown <= 0f || agent.Weapon.IsReloading) // between bursts
            {
                float keep = Mathf.Exp(-rules.recoilRecovery * dt);
                Recoil *= keep;
                _burst *= keep;
                if (Recoil.sqrMagnitude < 0.01f) _shotsInRow = 0;
            }
        }

        private float MovingSpread()
        {
            PlayerConfig rules = Config.player;
            return _pace <= rules.quietSpeed
                ? Mathf.Lerp(rules.spreadStanding, rules.spreadQuiet, _pace / rules.quietSpeed)
                : Mathf.Lerp(rules.spreadQuiet, rules.spreadRunning, Mathf.InverseLerp(rules.quietSpeed, 1f, _pace));
        }

        /// <summary>Straight ahead when that is free, or else along the wall that is in the way, more slowly the squarer it is met.</summary>
        private Vector3 AlongWalls(Vector3 from, Vector3 step)
        {
            if (step.sqrMagnitude < 1e-10f) return from;
            var ground = _pathfinder as IGroundCheck;
            for (int i = 0; i <= 10; i++)
            {
                float turn = (i + 1) / 2 * 16f * (i % 2 == 0 ? 1f : -1f);
                Vector3 to = from + Quaternion.Euler(0f, turn, 0f) * step * Mathf.Cos(turn * Mathf.Deg2Rad);
                if (ground != null && !ground.IsClear(from, to)) continue;
                return to;
            }
            return from;
        }

        private void PickUpEgg(Agent agent)
        {
            Egg egg = EggInReach(agent);
            if (egg != null) GrabEgg(agent, egg);
        }

        /// <summary>The egg a soldier could pick up from where it stands, or null.</summary>
        public Egg EggInReach(Agent agent)
        {
            Egg nest = NearestEgg(EggState.InNest, agent.Position, Config.player.eggReach);
            Egg loose = NearestEgg(EggState.Dropped, agent.Position, Config.player.eggReach);
            if (nest == null || loose == null) return nest ?? loose;
            return (loose.Position - agent.Position).sqrMagnitude <= (nest.Position - agent.Position).sqrMagnitude ? loose : nest;
        }

        private void Shoot(Agent agent, WeaponSpec weapon, PlayerCommand aim)
        {
            PlayerConfig rules = Config.player;
            // Even over the whole circle, from the soldier's own random stream.
            float stray = Spread * Mathf.Sqrt(agent.Rng.NextFloat(0f, 1f)), around = agent.Rng.NextFloat(0f, Mathf.PI * 2f);
            Vector3 dir = Quaternion.Euler(aim.Pitch * 0.01f - Recoil.y, aim.Yaw * 0.01f + Recoil.x, 0f)
                        * Quaternion.Euler(Mathf.Sin(around) * stray, Mathf.Cos(around) * stray, 0f) * Vector3.forward;
            Vector3 eye = _points.Eye(agent.Position);

            float reach = StopsAfter(eye, dir, weapon.range);
            bool stopped = reach < weapon.range;
            Agent soldier = null;
            Raptor raptor = null;
            HitZone zone = HitZone.None;
            foreach (Agent other in _agents)
            {
                if (!other.IsAlive || other.Team == agent.Team) continue; // teammates are never in the line of fire
                HitZone z = HitZones.Soldier(eye, dir, Feet(other.Position), other.Facing, ref reach);
                if (z != HitZone.None) { zone = z; soldier = other; }
            }
            foreach (Raptor other in _raptors)
            {
                if (!other.IsAlive) continue;
                HitZone z = HitZones.Raptor(eye, dir, Feet(HitZones.RaptorPlace(other.Position, agent.Position)), other.Facing, ref reach);
                if (z != HitZone.None) { zone = z; raptor = other; soldier = null; }
            }

            Log.PlayerShot(agent, weapon.name, soldier != null ? AgentId(soldier) : raptor?.LogId, zone);
            _lastGunfirePos = agent.Position; // the player's shots wake raptors like anyone's
            _lastGunfireTime = Clock.Time;
            if (soldier != null)
            {
                float times = zone == HitZone.Head ? rules.soldierHead : zone == HitZone.Legs ? rules.soldierLegs : 1f;
                _pendingDamage.Add(new PendingDamage
                {
                    Target = soldier, Amount = weapon.damage * times, AttackerId = AgentId(agent), Cause = "enemy", Weapon = weapon.name, Attacker = agent
                });
            }
            else if (raptor != null)
            {
                float times = zone == HitZone.Head ? rules.raptorHead : zone == HitZone.Legs ? rules.raptorLegs : 1f;
                ApplyRaptorDamage(raptor, weapon.damage * times, agent);
            }
            PlayerFired?.Invoke(new PlayerShot(eye, eye + dir * reach, soldier, raptor, zone, stopped || zone != HitZone.None, weapon));

            // The first shots climb, then the gun starts to wander from side to side: the same way every time, so it can be learnt.
            float sway = Mathf.Sin(_shotsInRow * 0.62f) * Mathf.Min(1f, _shotsInRow / 6f) * rules.recoilSide;
            Recoil = new Vector2(Recoil.x + sway, Mathf.Min(rules.recoilLimit, Recoil.y + rules.recoilUp * (_shotsInRow > 9 ? 0.35f : 1f)));
            _burst = Mathf.Min(rules.spreadBurstLimit, _burst + rules.spreadPerShot);
            _shotsInRow++;
        }

        private Vector3 Feet(Vector3 position) => _points.GroundHeight == null ? position : position + Vector3.up * _points.GroundHeight(position);

        /// <summary>Distance to the first wall or rise in the ground.</summary>
        private float StopsAfter(Vector3 eye, Vector3 dir, float range)
        {
            IShotWalls walls = ShotWalls ?? _los as IShotWalls;
            float free = walls != null ? walls.FreeDistance(eye, dir, range) : range;
            const float Stride = 1f;
            for (float t = Stride; t < free; t += Stride)
            {
                Vector3 p = eye + dir * t;
                if (p.y <= Feet(new Vector3(p.x, 0f, p.z)).y) return t;
            }
            return free;
        }
    }
}
