using System.Collections.Generic;
using DinoHunt.Core;
using UnityEngine;

namespace DinoHunt.Sim
{
    public enum Team { Blue, Red }

    /// <summary>
    /// A single agent's simulation state. Pure data + its own deterministic RNG stream.
    /// No visual references — the render layer reads Position/Intent and never writes them.
    ///
    /// Movement is path-based: the sim asks a pathfinder for corner points and walks the
    /// agent along them at a fixed speed each step. NavMeshAgent is deliberately not used,
    /// so movement stays deterministic (GDD requirement).
    /// </summary>
    public sealed class Agent
    {
        public readonly int Id;
        public readonly Team Team;

        /// <summary>Display name. Named agents make the intent overlay and radio readable as characters rather than indices.</summary>
        public string Name;

        public Vector3 Position;
        public float Speed;

        /// <summary>Horizontal facing/aim direction (XZ, normalized). Drives the gun model and, later, perception.</summary>
        public Vector3 Facing = Vector3.forward;

        public float Health;
        public float MaxHealth;
        public bool IsAlive;
        public WeaponState Weapon;

        /// <summary>This agent's personality (weight vector). Drives UtilityBrain scoring.</summary>
        public Personality Personality;

        /// <summary>The egg this agent is carrying, or null. Carrying it slows movement and is a liability.</summary>
        public Egg CarriedEgg;

        /// <summary>Seconds spent standing in the delivery zone with an egg (resets when leaving / not carrying).</summary>
        public float DeliveryTimer;

        /// <summary>Human-readable current decision. The whole "legible minds" feature hangs off this.</summary>
        public string Intent;

        // Perception-edge bookkeeping (M7): tracks what this agent already called out over radio,
        // so callouts fire once on the rising edge of perception rather than every tick something
        // stays in view. Not used for scoring — purely to de-duplicate radio_callout events.
        public bool CalledOutEnemy;
        public bool CalledOutCarrier;
        public bool CalledOutRaptor;
        public int CalledOutDroppedEggId = -1;

        /// <summary>Previous tick's reload state, so "reloading" is called on the rising edge only.</summary>
        public bool WasReloading;

        // ---- radio memory: what teammates have TOLD this agent ----
        //
        // This is the whole point of the radio being the coordination mechanism (GDD §11.5). These
        // are snapshots of where something WAS when a teammate saw it, not live positions. They go
        // stale, and agents act on them anyway — which is exactly the dramatic irony the design is
        // built around (§7.6): confident action on information that is quietly already wrong.
        public Vector3 HeardEnemyPos;
        public double HeardEnemyAt = double.NegativeInfinity;

        public Vector3 HeardEggPos;
        public double HeardEggAt = double.NegativeInfinity;

        /// <summary>What it is doing now, as of its last decision. A brain leans towards carrying on with it.</summary>
        public ActionType Doing;

        /// <summary>It goes where the person of its team goes, now and as of the last tick. See Simulation.Squad.cs.</summary>
        public bool WithPerson, WasWithPerson;

        // Going round an enemy, waiting for a carrier and falling back. See Simulation.Rivals.cs.
        public Vector3 FlankTo, AmbushTo;
        public double FlankUntil, AmbushUntil, FallBackUntil;

        /// <summary>A raptor came close and has not been shaken off yet. It takes more distance to calm down than to take fright.</summary>
        public bool WaryOfRaptor;

        /// <summary>Seconds spent retreating since it was last hit. Fear wears off: nothing heals by waiting.</summary>
        public float RetreatedFor;

        // When each of the others was last actually seen, by place in the match's lists. See WorldView.Knows.
        public double[] SawAgentAt, SawRaptorAt;

        /// <summary>Places already looked at in the search for a lost egg, one bit each. See WorldView.NextPlaceToSearch.</summary>
        public ulong Searched;

        /// <summary>How fast it moved during the last tick, from 0 standing to 1 running. A runner is harder to hit.</summary>
        public float Pace;
        public Vector3 PlaceBefore;

        // What it is aiming at, for how long without a break, and when it last did. See Simulation.Aim.cs.
        public object AimedAt;
        public float AimedFor;
        public double AimedLast = double.NegativeInfinity;

        /// <summary>Seconds spent waiting for the team before this trip to the nest, and whether the wait is over.</summary>
        public float WaitedForTeam;
        public bool GoneIn;

        /// <summary>Which way to the nest this soldier takes on the current trip. -1 = the map has no lanes.</summary>
        public int Lane = -1;

        public Vector3 Destination;

        /// <summary>Current path corners (from the pathfinder) and the index of the next corner to reach.</summary>
        public readonly List<Vector3> Path = new List<Vector3>();
        public int PathIndex;

        /// <summary>Independent deterministic stream, forked from the match seed at spawn.</summary>
        public DeterministicRandom Rng;

        public bool HasPath => PathIndex < Path.Count;

        public Agent(int id, Team team, Vector3 spawn, float speed, DeterministicRandom rng, float health, WeaponState weapon)
        {
            Id = id;
            Team = team;
            Position = spawn;
            Speed = speed;
            Rng = rng;
            Health = health;
            MaxHealth = health;
            IsAlive = true;
            Weapon = weapon;
            Intent = "spawning";
            Destination = spawn;
            PlaceBefore = spawn;
        }
    }
}
