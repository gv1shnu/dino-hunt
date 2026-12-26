using System;
using UnityEngine;

namespace DinoHunt.Core
{
    /// <summary>
    /// What a player picks before a match: the counts, the rounds and how well the AI shoots, and the only place their limits live.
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

        /// <summary>One, three or five rounds, so that a match can always have a last one that matters.</summary>
        public const int MinRounds = 1;
        public const int MaxRounds = 5;
        public const int DefaultRounds = 3;

        public readonly int SoldiersPerTeam;
        public readonly int Eggs;
        public readonly int Raptors;
        public readonly int Rounds;
        public readonly AimLevel Aim;

        /// <summary>Out-of-range counts are pulled to the nearest limit, so an instance is always legal.</summary>
        public MatchSetup(int soldiersPerTeam, int eggs, int raptors, int rounds = DefaultRounds, AimLevel aim = AimLevel.Normal)
        {
            SoldiersPerTeam = Mathf.Clamp(soldiersPerTeam, MinSoldiersPerTeam, MaxSoldiersPerTeam);
            Eggs = Mathf.Clamp(eggs, MinEggs, MaxEggs);
            Raptors = Mathf.Clamp(raptors, MinRaptors, MaxRaptors);
            Rounds = Mathf.Clamp(rounds, MinRounds, MaxRounds) / 2 * 2 + 1; // an even number becomes the next odd one
            Aim = (AimLevel)Mathf.Clamp((int)aim, (int)AimLevel.Easy, (int)AimLevel.Hard);
        }

        public static MatchSetup Default => new MatchSetup(DefaultCount, DefaultCount, DefaultCount);

        /// <summary>The match that teaches the game: one round, small teams, few raptors and enough eggs for a slow start.</summary>
        public static MatchSetup FirstMatch => new MatchSetup(3, 7, 3, 1, AimLevel.Easy);

        /// <summary>A copy of <paramref name="config"/> with these choices. The original is left alone.</summary>
        public MatchConfig ApplyTo(MatchConfig config, bool withPerson = false)
        {
            MatchConfig copy = config.Clone();
            copy.teamSize = SoldiersPerTeam;
            copy.eggCount = Eggs;
            copy.raptorCount = Raptors;
            copy.rounds = Rounds;
            // With a person in it, a level makes only their opponents better or worse. See ChallengeConfig.
            copy.aim = AimSkill.For(withPerson ? AimLevel.Normal : Aim);
            copy.challenge = withPerson ? ChallengeConfig.For(Aim) : new ChallengeConfig();
            return copy;
        }

        public bool Equals(MatchSetup other) =>
            SoldiersPerTeam == other.SoldiersPerTeam && Eggs == other.Eggs && Raptors == other.Raptors
            && Rounds == other.Rounds && Aim == other.Aim;

        public override bool Equals(object obj) => obj is MatchSetup other && Equals(other);
        public override int GetHashCode() => (((SoldiersPerTeam * 397 ^ Eggs) * 397 ^ Raptors) * 397 ^ Rounds) * 397 ^ (int)Aim;
        public override string ToString() => $"{SoldiersPerTeam} soldiers per team, {Eggs} eggs, {Raptors} raptors, {Rounds} rounds, {Aim} aim";
    }
}
