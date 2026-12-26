using System.Collections.Generic;
using DinoHunt.Batch;
using DinoHunt.Logging;
using DinoHunt.Sim;

namespace DinoHunt.Core
{
    /// <summary>How one round of a match went.</summary>
    public sealed class RoundResult
    {
        public int Number; // from 1
        public bool Swapped;
        public MatchResult Stats;
        public AgentStats Best; // null when nobody did anything worth naming
    }

    /// <summary>
    /// A match: one or more rounds on the same map. Each round is a Simulation of its own, with everyone back,
    /// a full nest and a seed made from the match's seed, so the match's seed alone still decides everything.
    ///
    /// Who wins a round: the side with the most eggs, where a team's are those it brought home and the raptors'
    /// are those that never got home. Who wins the match: the side that won the most rounds, and with equal
    /// rounds, the one of those with the most eggs in all rounds together. If that is equal too it is a draw.
    ///
    /// The camps change over after every round, and the seed tosses the coin for who starts where, so an
    /// advantage of one side of the map cancels out. The host runs the rounds and decides how long to pause
    /// between them; nothing here waits.
    /// </summary>
    public sealed class Match
    {
        public readonly MatchConfig Config;
        public readonly int Rounds;
        public readonly List<RoundResult> Results = new List<RoundResult>();

        /// <summary>The round being played, from 1. 0 = not started.</summary>
        public int Round { get; private set; }

        /// <summary>The round being played, or the last one played.</summary>
        public Simulation Sim { get; private set; }

        /// <summary>The map as this round uses it: the camps may be changed over.</summary>
        public ArenaPoints Points { get; private set; }
        public bool Swapped { get; private set; }
        public bool Over { get; private set; }

        public int BlueEggs { get; private set; }
        public int RedEggs { get; private set; }

        /// <summary>Eggs that did not get home, which count for the raptors. 0 in a match without raptors.</summary>
        public int KeptEggs { get; private set; }

        /// <summary>Once over: "blue", "red", "raptors", or null for a draw.</summary>
        public string Winner { get; private set; }

        /// <summary>Once over: what decided it, "rounds", "eggs", "round" (the only one) or "nothing".</summary>
        public string DecidedBy { get; private set; }

        private readonly ArenaPoints _points;
        private readonly IPathfinder _path;
        private readonly ILineOfSight _los;
        private readonly IEventSink _sink, _snapshots;
        private readonly string _id;
        private readonly JsonLine _j = new JsonLine();
        private readonly Lines _round = new Lines(), _all = new Lines();
        private double _played; // seconds in the rounds before this one

        /// <param name="settings">Everything needed to play the match again, for the log. See MatchReplay.</param>
        /// <param name="version">Of the game, for the log: another version may play the same match differently.</param>
        public Match(MatchConfig config, ArenaPoints points, IPathfinder path, ILineOfSight los, IEventSink sink = null,
                     IEventSink snapshots = null, string settings = "", string version = "")
        {
            Config = config;
            Rounds = config.rounds < 1 ? 1 : config.rounds;
            _points = points;
            _path = path;
            _los = los;
            _sink = sink ?? new NullEventSink();
            _snapshots = snapshots;
            _id = "m_" + config.seed;
            JsonLine open = Head("match_open");
            if (version.Length > 0) open.Str("version", version);
            _sink.Write(open.Int("seed", (long)config.seed).Int("rounds", Rounds).Str("settings", settings).End());
        }

        private JsonLine Head(string type) => _j.Begin().Num("t", _played).Str("match", _id).Str("type", type);

        /// <summary>Round 1 uses the match's own seed. The rest are drawn from it, nine digits long like any seed.</summary>
        public static ulong SeedFor(ulong matchSeed, int round)
        {
            if (round <= 1) return matchSeed;
            var rng = new DeterministicRandom(matchSeed ^ 0x526F756E6473UL);
            ulong seed = 0;
            for (int i = 1; i < round; i++) seed = rng.NextULong() % MatchSeed.Max + 1;
            return seed;
        }

        /// <summary>Set up the next round. The host starts and steps <see cref="Sim"/>, and calls EndRound when it stops running.</summary>
        /// <param name="brain">Who decides for the soldiers, and who plays a raptor. Null = the usual AI.</param>
        public Simulation NextRound(IAgentBrain brain = null, IEventSink watcher = null)
        {
            Round++;
            bool coin = Rounds > 1 && new DeterministicRandom(Config.seed ^ 0x43616D7073UL).NextBool();
            Swapped = coin ^ (Round % 2 == 0);
            Points = Swapped ? _points.Swapped() : _points;

            MatchConfig config = Config.Clone();
            config.seed = SeedFor(Config.seed, Round);
            if (Round == 1 && Rounds > 1) config.challenge.rivals *= config.challenge.firstRound;
            _round.Clear();
            var player = brain as PlayerBrain;
            JsonLine start = Head("round_start").Int("round", Round).Int("seed", (long)config.seed).Bool("camps_swapped", Swapped)
                .Int("player", player?.AgentId ?? -1);
            if (player != null && player.PlaysRaptor) start.Bool("plays_raptor", true);
            _sink.Write(start.End());
            Sim = new Simulation(config, Points, _path, _los, new MultiSink(_sink, _round, watcher), _snapshots, brain,
                Rounds > 1 ? _id + "_r" + Round : _id);
            return Sim;
        }

        /// <summary>The round is over: count it, and if it was the last one, settle the match.</summary>
        public RoundResult EndRound()
        {
            MatchResult stats = MatchStats.Derive(_round.Kept, Sim.Config.seed, (int)Sim.Clock.Tick);
            stats.DurationSeconds = (float)Sim.Clock.Time;
            int kept = Config.raptorCount > 0 ? Config.eggCount - stats.BlueEggs - stats.RedEggs : 0;
            stats.Winner = RoundGoesTo(stats.BlueEggs, stats.RedEggs, kept);
            KeptEggs += kept;
            var result = new RoundResult { Number = Round, Swapped = Swapped, Stats = stats, Best = BestOf(stats) };
            Results.Add(result);
            _all.Kept.AddRange(_round.Kept);
            BlueEggs += stats.BlueEggs;
            RedEggs += stats.RedEggs;
            _played += Sim.Clock.Time;

            JsonLine line = Head("round_end").Int("round", Round).Str("winner", stats.Winner ?? "draw").Str("reason", stats.EndReason)
                .Int("blue_eggs", stats.BlueEggs).Int("red_eggs", stats.RedEggs).Int("raptors_killed", stats.RaptorsKilled);
            if (result.Best != null) line.Str("best", result.Best.Id);
            _sink.Write(line.End());

            if (Round >= Rounds) Settle();
            return result;
        }

        public int RoundsWonBy(string side)
        {
            int n = 0;
            foreach (RoundResult r in Results) if (r.Stats.Winner == side) n++;
            return n;
        }

        /// <summary>Every soldier's numbers over all rounds so far, derived from the log like those of one round.</summary>
        public MatchResult Totals()
        {
            MatchResult all = MatchStats.Derive(_all.Kept, Config.seed, 0);
            all.DurationSeconds = (float)_played;
            all.Winner = Winner;
            return all;
        }

        private void Settle()
        {
            Over = true;
            int blue = RoundsWonBy("blue"), red = RoundsWonBy("red");
            if (Rounds == 1) { Winner = Results[0].Stats.Winner; DecidedBy = "round"; }
            else { Winner = Decide(BlueEggs, RedEggs, KeptEggs, blue, red, RoundsWonBy("raptors"), out string by); DecidedBy = by; }

            _sink.Write(Head("match_result").Str("winner", Winner ?? "draw").Str("decided_by", DecidedBy)
                .Int("blue_eggs", BlueEggs).Int("red_eggs", RedEggs).Int("kept_eggs", KeptEggs).Int("blue_rounds", blue).Int("red_rounds", red)
                .Int("raptor_rounds", RoundsWonBy("raptors")).End());
        }

        private static readonly string[] Sides = { "blue", "red", "raptors" };

        /// <summary>The side with the most eggs, or null when two are level at the top.</summary>
        public static string RoundGoesTo(int blue, int red, int kept) => Most(blue, red, kept);

        /// <summary>The rule for a match of several rounds, as described above.</summary>
        public static string Decide(int blueEggs, int redEggs, int keptEggs, int blueRounds, int redRounds, int raptorRounds, out string by)
        {
            by = "rounds";
            int most = System.Math.Max(blueRounds, System.Math.Max(redRounds, raptorRounds));
            string winner = Most(blueRounds, redRounds, raptorRounds);
            if (winner != null) return winner;
            by = "eggs"; // only those level on rounds are still in it
            winner = Most(blueRounds == most ? blueEggs : -1, redRounds == most ? redEggs : -1, raptorRounds == most ? keptEggs : -1);
            if (winner == null) by = "nothing";
            return winner;
        }

        private static string Most(params int[] n)
        {
            int best = 0, level = 1;
            for (int i = 1; i < n.Length; i++)
            {
                if (n[i] == n[best]) level++;
                else if (n[i] > n[best]) { best = i; level = 1; }
            }
            return level == 1 ? Sides[best] : null;
        }

        /// <summary>Eggs brought home first, then soldiers and raptors put down, then damage.</summary>
        private static AgentStats BestOf(MatchResult r)
        {
            AgentStats best = null;
            foreach (AgentStats a in r.Agents)
            {
                if (a.EggsDelivered + a.Kills + a.RaptorsDowned == 0 && a.DamageDealt <= 0f) continue;
                if (best == null || Better(a, best)) best = a;
            }
            return best;
        }

        private static bool Better(AgentStats a, AgentStats b)
        {
            if (a.EggsDelivered != b.EggsDelivered) return a.EggsDelivered > b.EggsDelivered;
            int x = a.Kills + a.RaptorsDowned, y = b.Kills + b.RaptorsDowned;
            return x != y ? x > y : a.DamageDealt > b.DamageDealt;
        }

        /// <summary>Lines kept for the numbers. What a person's hands did is by far the most of the log and counts for none of them.</summary>
        private sealed class Lines : IEventSink
        {
            public readonly List<string> Kept = new List<string>();
            public void Clear() => Kept.Clear();
            public void Write(string line) { if (JsonRead.Type(line) != "player_input") Kept.Add(line); }
        }
    }
}
