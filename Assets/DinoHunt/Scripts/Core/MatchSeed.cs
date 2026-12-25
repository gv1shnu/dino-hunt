namespace DinoHunt.Core
{
    /// <summary>
    /// Picks the seed for a played match. This is the one place a clock may influence a match, and
    /// it does so before the match exists: from then on the seed alone decides everything. Tests and
    /// batch runs never call this — they set MatchConfig.seed themselves.
    /// </summary>
    public static class MatchSeed
    {
        /// <summary>Nine digits: easy to read off a log and type back in, and exact in any JSON reader.</summary>
        public const ulong Max = 999_999_999;

        /// <summary>A seed from 1 to <see cref="Max"/>, scrambled so neighbouring times give unrelated seeds.</summary>
        public static ulong FromTime(long ticks) => new DeterministicRandom((ulong)ticks).NextULong() % Max + 1;
    }
}
