using System;
using UnityEngine;

namespace DinoHunt.Sim
{
    /// <summary>A spot where a raptor lies in wait, and the way it faces while it does.</summary>
    public readonly struct RaptorHide
    {
        public readonly Vector3 Position;
        public readonly Vector3 Facing;

        public RaptorHide(Vector3 position, Vector3 facing)
        {
            Position = position;
            Facing = facing;
        }
    }

    /// <summary>
    /// The arena's key world positions as plain data, handed to the Simulation so it never
    /// has to know about the ArenaBuilder or anything visual. These are the waypoints the
    /// (stub) AI reasons about: the nest and each team's base.
    /// </summary>
    public sealed class ArenaPoints
    {
        public Vector3 Nest;
        public Vector3 BlueBase;
        public Vector3 RedBase;

        /// <summary>Radius of the nest (eggs spawn within it; agents grab when inside grab range of the center).</summary>
        public float NestRadius = 8f;

        /// <summary>Raptor lairs behind the nest cover. Empty = no cover, so raptors idle on the nest edge.</summary>
        public RaptorHide[] RaptorHides = new RaptorHide[0];

        /// <summary>Spots beside the nest cover that a hunting raptor moves between. Empty = it circles its prey in the open.</summary>
        public RaptorHide[] StalkPoints = new RaptorHide[0];

        /// <summary>Radius of each base's delivery zone. Stand inside your own for the delivery time to bank an egg.</summary>
        public float DeliveryRadius = 12f;

        /// <summary>Height of the eyes sightlines run between, above the ground a unit stands on.</summary>
        public float EyeHeight = 1.2f;

        /// <summary>Height of the ground at a spot, for sightlines and drawing only. Null = flat. Movement stays flat.</summary>
        public Func<Vector3, float> GroundHeight;

        /// <summary>
        /// Body spacing for a map with doors and trenches, where the config's open-field spacing would jam
        /// two soldiers in a doorway. It also turns on wall checks when units push past each other.
        /// 0 = an open map: use MatchConfig.agentSeparation as before.
        /// </summary>
        public float TightSpacing;

        /// <summary>
        /// Ways to the nest, each a list of waypoints from the camp on the left inwards; the other camp
        /// uses the mirror image. Every soldier picks one per trip. Empty = everyone takes the shortest way.
        /// </summary>
        public Vector3[][] Lanes = new Vector3[0][];

        /// <summary>Where the eyes of a unit standing at this spot are.</summary>
        public Vector3 Eye(Vector3 position) =>
            position + Vector3.up * (GroundHeight == null ? EyeHeight : EyeHeight + GroundHeight(position));

        /// <summary>The same map with the two camps changed over.</summary>
        public ArenaPoints Swapped()
        {
            var p = (ArenaPoints)MemberwiseClone();
            p.BlueBase = RedBase;
            p.RedBase = BlueBase;
            return p;
        }

        /// <summary>Lateral spacing between teammates spawned at the same base.</summary>
        public float SpawnSpacing = 3f;
    }
}
