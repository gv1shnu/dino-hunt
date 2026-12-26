using System;
using DinoHunt.Sim;
using UnityEngine;

namespace DinoHunt.Core
{
    /// <summary>
    /// Every number behind the soldier a person plays, in one place. The AI soldiers do not use any of it:
    /// they keep MatchConfig.rifle and sidearm, whose shots always hit, and the balance measured with those.
    ///
    /// Where the rules differ: a person aims for themselves, hits by zone, has recoil and spread, reloads
    /// and picks up eggs by hand, and holds only the pistol while carrying one. An AI soldier hits whatever it
    /// sees within range for a fixed small amount, and may fire its rifle with an egg in its arms.
    /// </summary>
    [Serializable]
    public sealed class PlayerConfig
    {
        [Tooltip("Five body shots kill a soldier, one to the head does.")]
        public WeaponSpec rifle = new WeaponSpec
        {
            name = "rifle", damage = 24f, range = 300f, fireInterval = 0.11f, magazineSize = 30, reloadTime = 2.2f, startingReserve = 90
        };

        [Tooltip("One shot for each press. The only weapon while carrying an egg.")]
        public WeaponSpec pistol = new WeaponSpec
        {
            name = "sidearm", damage = 22f, range = 200f, fireInterval = 0.16f, magazineSize = 12, reloadTime = 1.4f, startingReserve = 0, infinite = true
        };

        [Header("Hit zones: damage times this")]
        public float soldierHead = 4.2f;
        public float soldierLegs = 0.8f;
        public float raptorHead = 2f;
        public float raptorLegs = 0.7f;

        [Header("Spread, in degrees off the crosshair at most")]
        public float spreadStanding = 0.12f;
        public float spreadQuiet = 0.9f;
        public float spreadRunning = 3.4f;
        [Tooltip("Added by each shot of a burst, up to the limit.")]
        public float spreadPerShot = 0.14f;
        public float spreadBurstLimit = 1.3f;
        [Tooltip("Seconds from a full run until the shots go straight again.")]
        public float settleSeconds = 0.16f;

        [Header("Recoil, in degrees. The view climbs with it, so the crosshair always tells the truth")]
        public float recoilUp = 0.62f;
        public float recoilSide = 0.34f;
        public float recoilLimit = 7f;
        [Tooltip("How fast it settles once the trigger is released, per second.")]
        public float recoilRecovery = 9f;

        [Header("Body")]
        [Tooltip("Speed of the quiet walk, times the running speed.")]
        public float quietSpeed = 0.45f;
        [Tooltip("How near an egg must lie to be picked up, in units.")]
        public float eggReach = 5f;
    }
}
