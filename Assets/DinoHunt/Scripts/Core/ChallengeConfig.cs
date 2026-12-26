using System;
using UnityEngine;

namespace DinoHunt.Core
{
    /// <summary>
    /// How hard a match is for the person who plays in it. Only opponents change, never the person's own side.
    /// The numbers multiply the chance of a shot to hit, or the harm a bite does. A match of AI only never looks at them.
    /// </summary>
    [Serializable]
    public sealed class ChallengeConfig
    {
        [Tooltip("The person is a soldier: how much of a bullet gets through what the soldiers of the other team wear. The person's own bullets always do.")]
        public float vests = 1f;

        [Tooltip("The person is a raptor: how much of a bite or a bullet gets through what all soldiers wear.")]
        public float padding = 1f;

        [Tooltip("The person is a soldier: how well the soldiers of the other team shoot.")]
        public float rivals = 1f;

        [Tooltip("The person is a soldier: how well the soldiers of the other team shoot at raptors.")]
        public float rivalsAtRaptors = 1f;

        [Tooltip("The person is a soldier: how hard raptors bite their teammates.")]
        public float bites = 1f;

        [Tooltip("The person is a soldier: how hard raptors bite the other team.")]
        public float bitesAtRivals = 1f;

        [Tooltip("The person is a raptor: how well soldiers shoot at the rest of the pack.")]
        public float atPack = 1f;

        [Tooltip("The person is a raptor: how well soldiers shoot at that one.")]
        public float atPlayedRaptor = 1f;

        [Tooltip("The person is a soldier: how well the other team shoots at them. Low: whoever plays is meant to be in the fight, not first out of it.")]
        public float atPerson = 1f;

        [Tooltip("The person is a soldier: how hard raptors bite them.")]
        public float biteAtPerson = 1f;

        [Tooltip("The person is a soldier: how much of rivals is left in the first of several rounds, while they find their feet.")]
        public float firstRound = 1f;

        [Tooltip("The person is a soldier: rivals wait for a carrier only after this many seconds of a round.")]
        public float ambushesAfter = 0f;

        [Tooltip("The person is a soldier: the other team stays in its camp for this many seconds of a round, unless somebody comes to it.")]
        public float rivalsSetOutAfter = 0f;

        [Tooltip("The person is a soldier: seconds in a round with five eggs, with the camps as far from the nest as on the fallen base. What is still out then stays with the raptors. 0: the match timer.")]
        public float clock = 0f;
        [Tooltip("The same when the person is a raptor. Longer: this clock is on their side.")]
        public float clockAsRaptor = 0f;
        [Tooltip("Seconds more for every egg above five, and less for every one below.")]
        public float clockPerEgg = 8f;

        public ChallengeConfig Clone() => (ChallengeConfig)MemberwiseClone();

        /// <summary>A person's very first match: time to try everything, and nobody who is hard to beat.</summary>
        public static ChallengeConfig ForFirstMatch() => new ChallengeConfig
        {
            clock = 180f, clockAsRaptor = 180f, rivals = 1f, rivalsSetOutAfter = 45f, ambushesAfter = 1000f,
            atPerson = 0.2f, vests = 0.6f, biteAtPerson = 0.12f, bites = 0.6f, atPack = 0.7f, atPlayedRaptor = 0.2f
        };

        /// <summary>
        /// Measured with simulated players of average skill, who win about two thirds of their matches on Easy, a little over
        /// a third on Normal (there are three sides) and a quarter on Hard. The raptors win about a fifth on Normal,
        /// which is what the short clock is for: time is on their side. A raptor player lives about a minute.
        /// </summary>
        public static ChallengeConfig For(AimLevel level)
        {
            switch (level)
            {
                case AimLevel.Easy: return new ChallengeConfig { clock = 105f, rivals = 2.0f, firstRound = 0.6f, ambushesAfter = 45f, atPerson = 0.3f, vests = 0.45f, biteAtPerson = 0.2f, clockAsRaptor = 150f, padding = 0.83f, atPlayedRaptor = 0.3f };
                case AimLevel.Hard: return new ChallengeConfig { clock = 75f, rivals = 3.4f, atPerson = 0.6f, vests = 0.3f, biteAtPerson = 0.4f, clockAsRaptor = 150f, padding = 0.57f, atPlayedRaptor = 0.3f };
                default: return new ChallengeConfig { clock = 75f, rivals = 2.2f, atPerson = 0.4f, vests = 0.4f, biteAtPerson = 0.3f, clockAsRaptor = 150f, padding = 0.67f, atPlayedRaptor = 0.3f };
            }
        }
    }
}
