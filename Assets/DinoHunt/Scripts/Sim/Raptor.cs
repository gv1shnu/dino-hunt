using System.Collections.Generic;
using DinoHunt.Core;
using UnityEngine;

namespace DinoHunt.Sim
{
    public enum RaptorState { Idle, Hunting, Returning }

    /// <summary>What a raptor does in a hunt of the pack, until it charges.</summary>
    public enum PackRole { Circle, Show, CutOff }

    /// <summary>
    /// A raptor: neutral hostile, team-blind, leashed to the nest. Scripted in M5 (chase / leash /
    /// return home; no pack behavior yet). Deterministic — driven by fixed timestep and the same
    /// line-of-sight seam agents use.
    /// </summary>
    public sealed class Raptor
    {
        public readonly int Id;

        public Vector3 Position;
        public Vector3 Facing = Vector3.forward;
        public float Health;
        public float MaxHealth;
        public bool IsAlive;

        public RaptorState State;
        public Agent Target;
        public float AttackCooldown;
        public float LostSightTimer;

        /// <summary>Most recent agent to damage this raptor, and when (sim time). Feeds the low-priority
        /// "whoever last hurt it" target rule (GDD §8.3 #4) — shooting a raptor tugs its aggro toward you.</summary>
        public Agent LastAttacker;
        public double LastAttackerTime = double.NegativeInfinity;

        /// <summary>
        /// Approach arc claimed on the current hunt, in radians around the prey. Pack members claim
        /// distinct arcs so they enclose rather than queue up behind one another (GDD §8.5).
        /// </summary>
        public float ApproachAngle;

        /// <summary>Sim time this raptor commits from stalking to the final rush. Staggered per raptor.</summary>
        public double CommitTime = double.NegativeInfinity;

        /// <summary>True once this raptor has stopped circling and charged.</summary>
        public bool Committed;

        // Only a raptor a person plays leaps, stumbles or stalks unseen. See Simulation.RaptorPlayer.cs.

        /// <summary>Seconds left of the leap it is in, of its stumble after a missed one, and until it may leap again.</summary>
        public float LeapLeft, StumbleLeft, LeapCooldown;

        /// <summary>How far off soldiers notice it, as a share of how far they see. 1 = like anything else.</summary>
        public float Noticed = 1f;

        /// <summary>This raptor's lair index in ArenaPoints.RaptorHides, or -1 when the arena has none.</summary>
        public int HideIndex = -1;

        /// <summary>Stalk point it is heading for on this hunt (index into ArenaPoints.StalkPoints), or -1.</summary>
        public int StalkIndex = -1;

        /// <summary>Sim time the current hunt began, and when it next reconsiders which cover to use.</summary>
        public double HuntStartTime;
        public double NextStalkCheck;

        // Hunting as a pack. See Simulation.Pack.cs.

        public PackRole Role;
        public Vector3 StalkTo, BackOffTo;

        /// <summary>Until when it keeps away after being shot, and from when it may be turned away again.</summary>
        public double BackOffUntil = double.NegativeInfinity, NextBackOff = double.NegativeInfinity;

        /// <summary>A dropped egg it drags back to the nest, or null. A soldier can still snatch it.</summary>
        public Egg Drags;

        public float HurtLately;
        public double HurtSince = double.NegativeInfinity;

        /// <summary>When it next thinks about better prey, and about another lair.</summary>
        public double NextChoice, NextLair;

        /// <summary>Current movement goal and the pathfinder corners leading to it. Raptors route
        /// around cover like agents do instead of walking straight through it.</summary>
        public Vector3 Destination;
        public readonly List<Vector3> Path = new List<Vector3>();
        public int PathIndex;
        public bool HasPath => PathIndex < Path.Count;

        /// <summary>Independent deterministic stream, forked from the match seed at spawn.</summary>
        public DeterministicRandom Rng;

        public Raptor(int id, Vector3 spawn, float health, DeterministicRandom rng = default)
        {
            Id = id;
            Position = spawn;
            Health = health;
            MaxHealth = health;
            IsAlive = true;
            State = RaptorState.Idle;
            Rng = rng;
        }

        public string LogId => "raptor_" + Id;
    }
}
