using System.Collections.Generic;
using DinoHunt.Core;
using DinoHunt.Logging;
using NUnit.Framework;

namespace DinoHunt.Tests
{
    public class MatchSeedTests
    {
        [Test]
        public void FromTime_GivesDifferentReadableSeeds_ForNeighbouringTimes()
        {
            var seen = new HashSet<ulong>();
            for (long t = 0; t < 1000; t++)
            {
                ulong seed = MatchSeed.FromTime(639_000_000_000_000_000 + t);
                Assert.GreaterOrEqual(seed, 1UL);
                Assert.LessOrEqual(seed, MatchSeed.Max);
                seen.Add(seed);
            }
            Assert.Greater(seen.Count, 990, "matches started moments apart should not share a seed");
        }

        [Test]
        public void MatchLog_RecordsTheSeedExactly()
        {
            var sink = new InMemoryEventSink();
            new Simulation(new MatchConfig { seed = MatchSeed.Max }, sink: sink).Start();
            StringAssert.Contains("\"seed\":" + MatchSeed.Max, sink.Lines[0]);
        }
    }
}
