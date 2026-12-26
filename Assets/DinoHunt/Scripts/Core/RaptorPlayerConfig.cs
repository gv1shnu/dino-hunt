using System;
using UnityEngine;

namespace DinoHunt.Core
{
    /// <summary>
    /// Every number behind the raptor a person plays that the AI raptors do not have. Whatever they share is
    /// read from MatchConfig and is the same for both: health, both speeds, the damage of a bite and the time
    /// between bites, when prey can be sensed, how long it is remembered, and the ground a raptor keeps to.
    ///
    /// Where the rules differ: a person aims bites and leaps, may miss, and can go unseen by stalking. An AI
    /// raptor bites whatever is in reach, and its leap is only the look of the last steps of its charge.
    /// </summary>
    [Serializable]
    public sealed class RaptorPlayerConfig
    {
        [Header("Stalk")]
        [Tooltip("Speed while stalking, times MatchConfig.raptorSpeed.")]
        public float stalkSpeed = 0.6f;
        [Tooltip("How far off soldiers notice a stalking raptor, times how far they see. In the open and in front of them, as always.")]
        public float stalkNoticed = 0.4f;

        [Header("Bite")]
        [Tooltip("Reach, in units. A little over the AI's 3.5: a person has to aim, and the prey runs.")]
        public float biteReach = 4.6f;
        [Tooltip("How far off the middle of the view prey may be, in degrees.")]
        public float biteAngle = 42f;
        [Tooltip("Seconds lost by snapping at nothing.")]
        public float snapSeconds = 0.5f;

        [Header("Body")]
        [Tooltip("It stops this near a soldier, in units, so its head is never inside theirs. The AI's stop within bite reach.")]
        public float bodyRoom = 3f;

        [Header("Leap: straight ahead, with no turning in the air")]
        public float leapSpeed = 36f;
        [Tooltip("Longest time in the air. Times the speed, that is how far a leap goes.")]
        public float leapSeconds = 0.42f;
        [Tooltip("Whoever comes this near the raptor in the air is caught, and bitten once.")]
        public float leapCatch = 3.4f;
        [Tooltip("Seconds from one leap to the next.")]
        public float leapInterval = 4f;

        [Header("The price of a leap that misses")]
        [Tooltip("Seconds of finding its feet: no bite, no charge, no leap.")]
        public float stumbleSeconds = 1.2f;
        [Tooltip("Speed meanwhile, times MatchConfig.raptorSpeed.")]
        public float stumbleSpeed = 0.3f;
    }
}
