using System;
using UnityEngine;

namespace DinoHunt.Core
{
    /// <summary>How the AI teammates of a person play with them. A match without a person never looks at this.</summary>
    [Serializable]
    public sealed class SquadConfig
    {
        [Tooltip("Off: teammates play as if the person were one of the AI.")]
        public bool enabled = true;

        [Header("Without an order")]
        [Tooltip("How many keep close to the person. The rest go their own way.")]
        public int buddies = 1;
        [Tooltip("How far from the person a buddy may get before it falls in again.")]
        public float stayWithin = 28f;
        [Tooltip("How many cover the person on the way home with an egg.")]
        public int guards = 2;

        [Tooltip("This near the nest it takes an egg of its own before it covers anybody.")]
        public float ownEggWithin = 35f;

        [Header("In formation")]
        [Tooltip("How near its place counts as there.")]
        public float placeRadius = 2.5f;
        [Tooltip("How far it may be pushed off its place before it moves again.")]
        public float looseRadius = 6f;
        [Tooltip("How far from the spot they hold around it.")]
        public float holdSpread = 7f;

        [Header("Fetching an egg")]
        [Tooltip("How many go when told to get an egg.")]
        public int fetchers = 2;

        [Header("Warnings")]
        [Tooltip("How near the person a raptor or a rival has to be for a teammate who sees it to call out.")]
        public float warnRange = 40f;
        [Tooltip("Seconds until the same kind of warning comes again.")]
        public float warnEvery = 5f;

        public SquadConfig Clone() => (SquadConfig)MemberwiseClone();
    }
}
