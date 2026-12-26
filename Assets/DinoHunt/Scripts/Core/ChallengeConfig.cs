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
        [Tooltip("The person is a soldier: how much of a bullet or a bite gets through what the soldiers of the other team wear. The person's own bullets always do.")]
        public float vests = 1f;

        [Tooltip("The person is a raptor: how much of a bite or a bullet gets through what all soldiers wear.")]
        public float padding = 1f;

        [Tooltip("The person is a soldier: how well the soldiers of the other team shoot.")]
        public float rivals = 1f;

        [Tooltip("The person is a soldier: how hard raptors bite everyone else, on both teams.")]
        public float bites = 1f;

        [Tooltip("The person is a raptor: how well soldiers shoot at the rest of the pack.")]
        public float atPack = 1f;

        [Tooltip("The person is a raptor: how well soldiers shoot at that one.")]
        public float atPlayedRaptor = 1f;

        [Tooltip("The person is a soldier: how well the other team shoots at them. Low: whoever plays is meant to be in the fight, not first out of it.")]
        public float atPerson = 1f;

        [Tooltip("The person is a soldier: how hard raptors bite them.")]
        public float biteAtPerson = 1f;

        public ChallengeConfig Clone() => (ChallengeConfig)MemberwiseClone();

        /// <summary>
        /// Measured with simulated players of average skill, who win about half their matches on Easy, a little over
        /// a third on Normal (there are three sides) and a quarter on Hard. A raptor player lives about a minute.
        /// </summary>
        public static ChallengeConfig For(AimLevel level)
        {
            switch (level)
            {
                case AimLevel.Easy: return new ChallengeConfig { rivals = 1.8f, atPerson = 0.35f, vests = 0.5f, bites = 1.5f, biteAtPerson = 0.25f, padding = 0.83f, atPlayedRaptor = 0.3f };
                case AimLevel.Hard: return new ChallengeConfig { rivals = 3.4f, atPerson = 0.6f, vests = 0.27f, bites = 1.5f, biteAtPerson = 0.4f, padding = 0.57f, atPlayedRaptor = 0.3f };
                default: return new ChallengeConfig { rivals = 2.5f, atPerson = 0.4f, vests = 0.35f, bites = 1.5f, biteAtPerson = 0.3f, padding = 0.67f, atPlayedRaptor = 0.3f };
            }
        }
    }
}
