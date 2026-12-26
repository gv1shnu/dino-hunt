using System;
using UnityEngine;

namespace DinoHunt.Core
{
    /// <summary>
    /// The three counts a player picks before a match, and the only place their limits live.
    ///
    /// Pure data and arithmetic: no UI, no storage, no Unity subsystems, so the setup screen, the
    /// tests and any future lobby all agree on what a legal match is. MatchConfig itself stays
    /// unrestricted on purpose — batch experiments are free to run counts the menu does not offer.
    /// </summary>
    public readonly struct MatchSetup : IEquatable<MatchSetup>
    {
        public const int DefaultCount = 5;

        // One soldier each is the smallest match with two sides. The base pad is 38 units deep and
        // teammates spawn 3 apart, so 10 is the largest round team that lines up with room to spare.
        public const int MinSoldiersPerTeam = 1;
        public const int MaxSoldiersPerTeam = 10;

        // Zero eggs would leave nothing to steal. Eggs sit in a ring in the nest; past 15 they touch.
        public const int MinEggs = 1;
        public const int MaxEggs = 15;

        // Zero raptors is a legal two-team match. Raptors ring the nest edge; past 8 the bodies overlap.
        public const int MinRaptors = 0;
        public const int MaxRaptors = 8;

        public readonly int SoldiersPerTeam;
        public readonly int Eggs;
        public readonly int Raptors;

        /// <summary>Out-of-range counts are pulled to the nearest limit, so an instance is always legal.</summary>
        public MatchSetup(int soldiersPerTeam, int eggs, int raptors)
        {
            SoldiersPerTeam = Mathf.Clamp(soldiersPerTeam, MinSoldiersPerTeam, MaxSoldiersPerTeam);
            Eggs = Mathf.Clamp(eggs, MinEggs, MaxEggs);
            Raptors = Mathf.Clamp(raptors, MinRaptors, MaxRaptors);
        }

        public static MatchSetup Default => new MatchSetup(DefaultCount, DefaultCount, DefaultCount);

        /// <summary>A copy of <paramref name="config"/> with these counts. The original is left alone.</summary>
        public MatchConfig ApplyTo(MatchConfig config)
        {
            MatchConfig copy = config.Clone();
            copy.teamSize = SoldiersPerTeam;
            copy.eggCount = Eggs;
            copy.raptorCount = Raptors;
            return copy;
        }

        public bool Equals(MatchSetup other) =>
            SoldiersPerTeam == other.SoldiersPerTeam && Eggs == other.Eggs && Raptors == other.Raptors;

        public override bool Equals(object obj) => obj is MatchSetup other && Equals(other);
        public override int GetHashCode() => (SoldiersPerTeam * 397 ^ Eggs) * 397 ^ Raptors;
        public override string ToString() => $"{SoldiersPerTeam} soldiers per team, {Eggs} eggs, {Raptors} raptors";
    }
}
