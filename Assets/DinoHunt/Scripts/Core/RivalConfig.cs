using System;
using UnityEngine;

namespace DinoHunt.Core
{
    /// <summary>How the soldiers of the other team fight a person's team. A match without a person never looks at this.</summary>
    [Serializable]
    public sealed class RivalConfig
    {
        [Tooltip("Off: rivals fight as in a match of AI only.")]
        public bool enabled = true;

        [Header("Going round")]
        [Tooltip("While a mate keeps an enemy busy, another goes round to its side, for at most this long.")]
        public float flankSeconds = 5f;
        [Tooltip("Closer than this there is no time for it.")]
        public float flankFrom = 26f;
        [Tooltip("Seconds before the same soldier does it again.")]
        public float flankEvery = 12f;

        [Header("Waiting for a carrier")]
        [Tooltip("How many slip off to wait on the way to the other camp when an egg was seen going there.")]
        public int ambushers = 1;
        public float ambushSeconds = 22f;
        [Tooltip("How far from the camp, as a share of its distance to the nest.")]
        public float ambushAt = 0.35f;

        [Header("Falling back")]
        [Tooltip("Friends to foes at which it stops fighting and falls back on a mate.")]
        public float fallBackAt = 0.5f;
        public float fallBackSeconds = 5f;

        public RivalConfig Clone() => (RivalConfig)MemberwiseClone();
    }
}
