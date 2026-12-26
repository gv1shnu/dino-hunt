using System.Collections.Generic;
using DinoHunt.Batch;
using DinoHunt.Core;
using UnityEngine;

namespace DinoHunt.View
{
    /// <summary>
    /// End-of-match scoreboard: who won, and the per-agent numbers behind it.
    ///
    /// The columns are chosen to indict as much as to praise. Points measure egg work, kills measure
    /// combat, and they are reported side by side and never summed — so an agent with an excellent
    /// K/D and zero deliveries reads as having had a *bad* match, which in a normal shooter would top
    /// the board (GDD §10.2).
    ///
    /// Deaths are split by cause because that split is a personality fingerprint: a high raptor-death
    /// ratio means an agent living too close to the nest.
    /// </summary>
    public sealed class ScoreboardOverlay : MonoBehaviour
    {
        private Match _match;
        private MatchResult _totals;
        private GUIStyle _title, _header, _row, _sub;

        private System.Func<string, string> _nameOf;
        private string _side, _yourDeeds;

        /// <param name="nameOf">Turns an id from the log into a name to show.</param>
        /// <param name="side">The side a person is on, as the log names it, or null.</param>
        public void Init(Match match, System.Func<string, string> nameOf, string side)
        {
            _side = side;
            _match = match;
            _nameOf = nameOf;
        }

        /// <summary>What a person who played a raptor did in all rounds.</summary>
        public void SetDeeds(string text) => _yourDeeds = text;

        private void EnsureStyles()
        {
            if (_title != null) return;

            _title = new GUIStyle
            {
                fontSize = 30,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Color.white }
            };
            _sub = new GUIStyle
            {
                fontSize = 15,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.75f, 0.75f, 0.72f) }
            };
            _header = new GUIStyle
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                normal = { textColor = new Color(0.70f, 0.70f, 0.68f) }
            };
            _row = new GUIStyle
            {
                fontSize = 15,
                alignment = TextAnchor.MiddleLeft,
                normal = { textColor = Color.white }
            };
        }

        private void OnGUI()
        {
            if (_match == null || !_match.Over) return;
            MatchResult r = _totals ?? (_totals = _match.Totals()); // of all rounds together
            bool single = _match.Rounds == 1;

            EnsureStyles();
            GuiScale.Apply();

            const float w = 900f, rowHeight = 21f;
            float h = Mathf.Max(420f, (single ? 170f : 220f) + r.Agents.Count * rowHeight); // grows for bigger teams
            var panel = new Rect((GuiScale.Width - w) * 0.5f, (GuiScale.Height - h) * 0.5f, w, h);

            var prev = GUI.color;
            GUI.color = new Color(0.06f, 0.07f, 0.09f).linear; // IMGUI draws it brighter than it says
            GUI.DrawTexture(panel, Texture2D.whiteTexture);
            GUI.color = prev;

            // ---- winner ----
            _title.normal.textColor = WinnerColor(_match.Winner);
            GUI.Label(new Rect(panel.x, panel.y + 14f, w, 36f), WinnerText(_match.Winner) + YourPart(), _title);
            GUI.Label(new Rect(panel.x, panel.y + 50f, w, 20f),
                Why() + $"    ·    eggs  Blue {r.BlueEggs}, Red {r.RedEggs}" + (_match.Config.raptorCount > 0 ? $", raptors {_match.KeptEggs}" : "") + $"    ·    {r.DurationSeconds / 60f:F1} minutes", _sub);
            float y = panel.y + 88f;
            if (!single)
            {
                GUI.Label(new Rect(panel.x, panel.y + 74f, w, 20f), RoundByRound(), _sub);
                y += 24f;
            }

            // ---- table ----
            float x = panel.x + 24f;
            DrawRow(x, y, "SOLDIER", "TEAM", "EGGS HOME", "STOLEN", "RIVALS DOWN", "RAPTORS DOWN", "SHOT DOWN", "BITTEN DOWN", _header);
            y += 20f;

            GUI.color = new Color(1f, 1f, 1f, 0.15f);
            GUI.DrawTexture(new Rect(x, y, w - 48f, 1f), Texture2D.whiteTexture);
            GUI.color = prev;
            y += 6f;

            var ordered = new List<AgentStats>(r.Agents);
            // Eggs delivered first, then kills — the ordering states the priority.
            ordered.Sort((a, b) =>
            {
                int d = b.EggsDelivered.CompareTo(a.EggsDelivered);
                return d != 0 ? d : b.Kills.CompareTo(a.Kills);
            });

            foreach (var a in ordered)
            {
                _row.normal.textColor = a.Team == "red"
                    ? new Color(1f, 0.60f, 0.55f)
                    : new Color(0.62f, 0.80f, 1f);
                bool fell = single && !a.Survived;
                if (fell) _row.normal.textColor = Color.Lerp(_row.normal.textColor, new Color(0.3f, 0.3f, 0.3f), 0.45f); // the dead read dimmer

                DrawRow(x, y, _nameOf(a.Id) + (fell ? " †" : ""), a.Team,
                        a.EggsDelivered.ToString(), a.EggsStolen.ToString(), a.Kills.ToString(), a.RaptorsDowned.ToString(),
                        a.DeathByEnemy.ToString(), a.DeathByRaptor.ToString(), _row);
                y += rowHeight;
            }

            if (_yourDeeds != null) GUI.Label(new Rect(panel.x, panel.y + h - 32f, w, 20f), _yourDeeds, _sub);
        }

        private string YourPart() => _side == null || _match.Winner == null ? "" : _match.Winner == _side ? ".  VICTORY" : ".  YOU LOSE";

        private string Why()
        {
            if (_match.Winner == null) return "level on rounds and on eggs";
            switch (_match.DecidedBy)
            {
                case "round": return _match.Winner == "raptors" ? "kept the most eggs" : "brought home the most eggs";
                case "eggs": return "level on rounds, so the most eggs decide";
                default: return "won the most rounds";
            }
        }

        private string RoundByRound()
        {
            var parts = new List<string>();
            foreach (RoundResult r in _match.Results)
            {
                string who = r.Stats.Winner == null ? "nobody" : char.ToUpperInvariant(r.Stats.Winner[0]) + r.Stats.Winner.Substring(1);
                parts.Add($"Round {r.Number}: {who} ({r.Stats.BlueEggs}-{r.Stats.RedEggs}, {_match.Config.eggCount - r.Stats.BlueEggs - r.Stats.RedEggs} kept)");
            }
            return string.Join("    ·    ", parts);
        }

        private static readonly float[] Columns = { 0f, 120f, 190f, 295f, 380f, 500f, 640f, 745f };

        private static void DrawRow(float x, float y, string a, string b, string c, string d, string e, string f, string g, string h, GUIStyle s)
        {
            string[] cells = { a, b, c, d, e, f, g, h };
            for (int i = 0; i < cells.Length; i++) GUI.Label(new Rect(x + Columns[i], y, 140f, 22f), cells[i], s);
        }

        private static string WinnerText(string winner)
        {
            switch (winner)
            {
                case "blue": return "BLUE WINS";
                case "red": return "RED WINS";
                case "raptors": return "THE RAPTORS WIN";
                default: return "DRAW";
            }
        }

        private static Color WinnerColor(string winner)
        {
            switch (winner)
            {
                case "blue": return new Color(0.50f, 0.75f, 1f);
                case "red": return new Color(1f, 0.52f, 0.46f);
                case "raptors": return new Color(0.72f, 0.86f, 0.42f);
                default: return new Color(0.85f, 0.85f, 0.82f);
            }
        }
    }
}
