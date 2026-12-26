using System;
using UnityEngine;

namespace DinoHunt.Core
{
    /// <summary>What a player picks on the setup screen. The numbers behind each level are in AimSkill.</summary>
    public enum AimLevel { Easy, Normal, Hard }

    /// <summary>
    /// How well the AI soldiers of both teams shoot. A shot is a roll from the shooter's own random stream:
    /// the chance grows while it keeps the same target in its sights, and shrinks with distance and when the
    /// target runs. So being seen from afar on the move is survivable, and standing in the open is not.
    /// </summary>
    [Serializable]
    public sealed class AimSkill
    {
        [Tooltip("Distance at which only half the shots hit a target standing still. 0 = every shot hits, the control for experiments.")]
        public float halfRange = 40f;

        [Tooltip("Part of the full chance the first shots at a new target have.")]
        public float firstShots = 0.35f;

        [Tooltip("Seconds of keeping the same target in its sights until the aim is at its best.")]
        public float settleSeconds = 2f;

        [Tooltip("Chance times this when the target runs flat out. A slow walk is in between.")]
        public float running = 0.55f;

        [Tooltip("Chance times this at a raptor, which is far bigger than a soldier.")]
        public float raptor = 1.6f;

        public AimSkill Clone() => (AimSkill)MemberwiseClone();

        public static AimSkill Perfect => new AimSkill { halfRange = 0f };

        public static AimSkill For(AimLevel level)
        {
            switch (level)
            {
                case AimLevel.Easy: return new AimSkill { halfRange = 30f, firstShots = 0.25f, settleSeconds = 3f, running = 0.5f };
                case AimLevel.Hard: return new AimSkill { halfRange = 70f, firstShots = 0.7f, settleSeconds = 1f, running = 0.8f };
                default: return new AimSkill();
            }
        }

        /// <summary>The chance that a shot hits, from 0 to 1.</summary>
        /// <param name="aimed">Seconds the target has been in the shooter's sights.</param>
        /// <param name="pace">How fast the target moves, from 0 standing to 1 running.</param>
        public float Chance(float distance, float aimed, float pace, bool atRaptor)
        {
            if (halfRange <= 0f) return 1f;
            float far = distance / halfRange;
            float settled = Mathf.Lerp(firstShots, 1f, settleSeconds <= 0f ? 1f : aimed / settleSeconds);
            float body = atRaptor ? raptor : Mathf.Lerp(1f, running, pace);
            return Mathf.Clamp01(settled * body / (1f + far * far));
        }
    }
}
