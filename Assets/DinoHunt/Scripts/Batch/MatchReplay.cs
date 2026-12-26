using System;
using System.Collections.Generic;
using System.Globalization;
using DinoHunt.Arena;
using DinoHunt.Core;
using DinoHunt.Logging;
using DinoHunt.Sim;

namespace DinoHunt.Batch
{
    /// <summary>
    /// Everything needed to play a logged match again, read from its log alone: the settings, the map, and what
    /// a person did in each round. Run it with the same way of finding paths as the original, named in Paths: a
    /// match played on screen walks on a NavMesh and a headless one on a grid, so one does not repeat the other.
    /// </summary>
    public sealed class MatchReplay
    {
        public readonly MatchConfig Config = new MatchConfig();
        public readonly ArenaLayout Layout = new ArenaLayout();

        /// <summary>"headless" or "navmesh".</summary>
        public string Paths = "";

        private readonly Dictionary<int, int> _player = new Dictionary<int, int>(); // by round
        private readonly Dictionary<int, Dictionary<int, PlayerCommand>> _commands = new Dictionary<int, Dictionary<int, PlayerCommand>>();

        private readonly HashSet<int> _raptorRounds = new HashSet<int>();

        /// <summary>The settings as the log's first line carries them.</summary>
        public static string Settings(MatchConfig config, ArenaLayout layout, string paths) =>
            "paths=" + paths + ";" + SettingsText.Write(config) + SettingsText.Write(layout, "map.");

        public static MatchReplay Read(IEnumerable<string> lines)
        {
            var replay = new MatchReplay();
            bool opened = false;
            int round = 0;
            var typed = new List<string>();
            foreach (string line in lines)
            {
                switch (JsonRead.Type(line))
                {
                    case "match_open":
                        string settings = JsonRead.Field(line, "settings");
                        SettingsText.Read(settings, replay.Config);
                        SettingsText.Read(settings, replay.Layout, "map.");
                        replay.Paths = settings.Substring(6, settings.IndexOf(';') - 6);
                        opened = true;
                        break;
                    case "round_start":
                        replay.Keep(round, typed);
                        round = int.Parse(JsonRead.Field(line, "round"), CultureInfo.InvariantCulture);
                        replay._player[round] = int.Parse(JsonRead.Field(line, "player"), CultureInfo.InvariantCulture);
                        if (line.Contains("\"plays_raptor\":true")) replay._raptorRounds.Add(round);
                        break;
                    case "player_input":
                        typed.Add(line);
                        break;
                }
            }
            if (!opened) throw new FormatException("not a match log: it has no match_open line");
            replay.Keep(round, typed);
            return replay;
        }

        private void Keep(int round, List<string> typed)
        {
            _commands[round] = PlayerInputLog.Read(typed);
            typed.Clear();
        }

        /// <summary>Who decides in a round: the usual AI, with the person's own commands for the soldier or raptor they played.</summary>
        public IAgentBrain BrainFor(int round) =>
            _raptorRounds.Contains(round) ? new PlayerBrain(-1) { Script = _commands[round] } :
            _player.TryGetValue(round, out int id) && id >= 0 ? new PlayerBrain(id) { Script = _commands[round] } : null;

        /// <summary>Play it again headless. Only repeats a match that was headless in the first place.</summary>
        public Match Run(IEventSink sink = null) => MatchRunner.RunMatch(Config, Layout, sink, BrainFor);
    }
}
