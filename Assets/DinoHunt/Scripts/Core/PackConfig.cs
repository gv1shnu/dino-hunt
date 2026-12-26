using System;
using UnityEngine;

namespace DinoHunt.Core
{
    /// <summary>How the AI raptors hunt together. A raptor acts only on what it senses itself or what a packmate in earshot does.</summary>
    [Serializable]
    public sealed class PackConfig
    {
        [Tooltip("Off: every raptor picks its prey and its moment alone, as before.")]
        public bool enabled = true;

        [Header("Choosing prey")]
        [Tooltip("How far a raptor hears a packmate that has found something.")]
        public float callRange = 60f;
        [Tooltip("What an egg in its arms adds to how tempting a soldier is. One unit of distance to the nearest mate is worth 1.")]
        public float eggWeight = 60f;
        [Tooltip("Farther than this from its mates, a soldier is simply alone.")]
        public float aloneAt = 40f;
        [Tooltip("What each unit between raptor and prey takes away.")]
        public float farWeight = 0.6f;
        [Tooltip("How many hunt the same soldier before the rest look for another.")]
        public int huntersPerPrey = 3;

        [Header("Closing in")]
        [Tooltip("How far from its prey the raptor stands that lets itself be seen.")]
        public float showDistance = 27f;
        [Tooltip("How far ahead of its prey, on its way home, the raptor waits that cuts it off.")]
        public float cutOffAhead = 24f;
        [Tooltip("Longest stalk of prey that carries an egg: it would be gone.")]
        public float carrierStalkSeconds = 1.5f;

        [Header("Taking turns")]
        [Tooltip("How many charge at the same time.")]
        public int chargersAtOnce = 3;
        [Tooltip("Shortest time from one charge to the next, in seconds.")]
        public float betweenCharges = 1.1f;
        [Tooltip("After a kill the pack holds back this long, give or take half, unless an egg is being taken.")]
        public float calmSeconds = 4f;

        [Header("Backing off")]
        [Tooltip("Health lost within a few seconds that turns a raptor away, unless it is almost on its prey.")]
        public float backOffHurt = 45f;
        public float backOffSeconds = 3.5f;
        [Tooltip("Seconds before it can be turned away again.")]
        public float backOffEvery = 9f;

        [Header("Bringing eggs back")]
        [Tooltip("A raptor that comes upon an egg somebody dropped drags it back to the nest.")]
        public bool bringsEggsBack = true;
        [Tooltip("How fast, as a share of its usual pace.")]
        public float dragSpeed = 0.6f;

        [Header("Waiting")]
        [Tooltip("Seconds in one lair before it slips to another, give or take half.")]
        public float lairSeconds = 18f;

        public PackConfig Clone() => (PackConfig)MemberwiseClone();
    }
}
