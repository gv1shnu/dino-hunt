using System;
using DinoHunt.Batch;
using DinoHunt.Core;
using UnityEngine;
using UnityEngine.UI;

namespace DinoHunt.View
{
    /// <summary>
    /// The pause between two rounds: who took the round, the eggs, what the raptors did, the best soldier, and
    /// how long until everyone is back. It counts down by itself; there is nothing to press.
    /// </summary>
    public sealed class RoundBreak : MonoBehaviour
    {
        public const float Seconds = 6f;

        public static readonly Color Blue = new Color(0.55f, 0.76f, 1f), Red = new Color(1f, 0.60f, 0.54f), Raptors = new Color(0.72f, 0.86f, 0.42f);
        private static readonly Color Soft = new Color(0.78f, 0.80f, 0.78f);

        private float _left = Seconds;
        private Text _next;
        private Action _done;

        public static void Show(Match match, RoundResult round, Func<string, string> nameOf, string yourDeeds, Action done)
        {
            Canvas canvas = MenuUi.CreateCanvas("RoundBreak");
            canvas.sortingOrder = 4; // over the player's view, under the pause menu
            canvas.GetComponent<GraphicRaycaster>().enabled = false;
            var it = canvas.gameObject.AddComponent<RoundBreak>();
            it._done = done;

            RectTransform panel = MenuUi.Box(canvas.transform, "Panel", MenuUi.Middle, Vector2.zero, new Vector2(600f, 350f), new Color(0.06f, 0.07f, 0.09f, 0.94f));
            MatchResult r = round.Stats;
            Row(panel, 146f, $"ROUND {round.Number} OF {match.Rounds}", 16, Soft);
            Row(panel, 108f, Title(r.Winner), 34, ColorOf(r.Winner), FontStyle.Bold);
            int kept = match.Config.eggCount - r.BlueEggs - r.RedEggs;
            bool nest = match.Config.raptorCount > 0;
            Row(panel, 52f, Score(r.BlueEggs, r.RedEggs) + (nest ? $"    <color=#B8DB6B>RAPTORS {kept}</color>" : ""), 28, Color.white, FontStyle.Bold);
            Row(panel, 24f, nest ? "eggs brought home, and eggs the raptors kept. The most takes the round" : "eggs brought home. The most takes the round", 16, Soft);
            Row(panel, -14f, RoundsWon(match), 20, Color.white);
            Row(panel, -52f, WhatRaptorsDid(r, match.Config.raptorCount), 16, Raptors);
            if (yourDeeds != null) Row(panel, -110f, yourDeeds, 16, Color.white);
            Row(panel, -82f, round.Best == null ? "" : "Best soldier: " + Describe(round.Best, nameOf), 16, Color.white);
            it._next = Row(panel, -138f, "", 17, Soft);
        }

        private static Text Row(RectTransform panel, float y, string text, int size, Color color, FontStyle style = FontStyle.Normal)
        {
            Text t = MenuUi.Label(panel, "Row", new Vector2(0f, y), new Vector2(580f, size + 14f), text, size, color, style: style);
            t.supportRichText = true;
            return t;
        }

        public static string Score(int blue, int red) => $"<color=#8CC2FF>BLUE {blue}</color>  -  <color=#FF998A>{red} RED</color>";

        /// <summary>The state of the match in one line.</summary>
        public static string RoundsWon(Match match) =>
            $"Rounds won    <color=#8CC2FF>Blue {match.RoundsWonBy("blue")}</color>   <color=#FF998A>Red {match.RoundsWonBy("red")}</color>" +
            (match.Config.raptorCount > 0 ? $"   <color=#B8DB6B>Raptors {match.RoundsWonBy("raptors")}</color>" : "");

        private static string Title(string winner)
        {
            switch (winner)
            {
                case "blue": return "BLUE TAKES THE ROUND";
                case "red": return "RED TAKES THE ROUND";
                case "raptors": return "THE RAPTORS KEEP THE NEST";
                default: return "NOBODY TAKES THE ROUND";
            }
        }

        private static Color ColorOf(string winner) => winner == "blue" ? Blue : winner == "red" ? Red : winner == "raptors" ? Raptors : Color.white;

        private static string WhatRaptorsDid(MatchResult r, int raptors)
        {
            if (raptors == 0) return "";
            int caught = 0;
            foreach (AgentStats a in r.Agents) caught += a.DeathByRaptor;
            return $"Raptors: brought down {caught} soldier{(caught == 1 ? "" : "s")}, lost {r.RaptorsKilled} of {raptors}";
        }

        /// <summary>What a person did as a raptor.</summary>
        public static string Deeds(int bites, int kills) =>
            $"You: {bites} bite{(bites == 1 ? "" : "s")}, brought down {kills} soldier{(kills == 1 ? "" : "s")}";

        private static string Describe(AgentStats a, Func<string, string> nameOf)
        {
            var did = new System.Collections.Generic.List<string>();
            if (a.EggsDelivered > 0) did.Add($"{a.EggsDelivered} egg{(a.EggsDelivered == 1 ? "" : "s")} home");
            if (a.Kills > 0) did.Add($"{a.Kills} rival{(a.Kills == 1 ? "" : "s")} down");
            if (a.RaptorsDowned > 0) did.Add($"{a.RaptorsDowned} raptor{(a.RaptorsDowned == 1 ? "" : "s")} down");
            if (did.Count == 0) did.Add($"{a.DamageDealt:F0} damage");
            return $"<color=#{(a.Team == "red" ? "FF998A" : "8CC2FF")}>{nameOf(a.Id)}</color>, {string.Join(", ", did)}";
        }

        private void Update()
        {
            _left -= Time.deltaTime;
            _next.text = $"Everyone is back in {Mathf.Max(1, Mathf.CeilToInt(_left))}.  The camps change over.";
            if (_left > 0f) return;
            Destroy(gameObject);
            _done();
        }
    }
}
