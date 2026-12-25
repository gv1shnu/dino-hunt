using System;
using DinoHunt.Arena;
using DinoHunt.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DinoHunt.View
{
    /// <summary>
    /// Shown before a match: the map, soldiers per team, eggs, raptors, and a Start button. It only edits a
    /// MatchSetup and hands it back — limits live in MatchSetup and the simulation never sees this.
    /// </summary>
    public sealed class MatchSetupScreen : MonoBehaviour
    {
        private static readonly Color PanelColor = new Color(0.06f, 0.07f, 0.09f);
        private static readonly Color Muted = new Color(0.75f, 0.75f, 0.72f);
        private static readonly Color StartColor = new Color(0.27f, 0.47f, 0.20f);

        private MatchSetup _setup;
        private Action<MatchSetup> _onStart;
        private Action<MatchSetup> _onWalk;
        private Action<ArenaMap> _onMap;
        private ArenaMap _map;
        private Text _mapName;
        private Stepper _soldiers, _eggs, _raptors;

        public static MatchSetupScreen Show(MatchSetup initial, ArenaMap map, Action<MatchSetup> onStart,
                                            Action<ArenaMap> onMap, Action<MatchSetup> onWalk)
        {
            var screen = MenuUi.CreateCanvas("MatchSetupScreen").gameObject.AddComponent<MatchSetupScreen>();
            screen._setup = initial;
            screen._map = map;
            screen._onStart = onStart;
            screen._onMap = onMap;
            screen._onWalk = onWalk;
            screen.BuildUi();
            screen.Refresh();
            return screen;
        }

        private void BuildUi()
        {
            // To the left, so the map shows beside it.
            RectTransform panel = MenuUi.Box(transform, "Panel", new Vector2(0f, 0.5f), new Vector2(40f, 0f), new Vector2(520f, 640f), PanelColor);

            _mapName = MenuUi.Label(panel, "MapName", new Vector2(0f, 272f), new Vector2(480f, 56f), "", 44, Color.white, style: FontStyle.Bold);
            MenuUi.Label(panel, "Subtitle", new Vector2(0f, 230f), new Vector2(480f, 24f),
                "Blue and Red soldiers raid one raptor family's nest", 15, Muted);
            MenuUi.Button(panel, "WalkButton", MenuUi.Middle, new Vector2(0f, 176f), new Vector2(440f, 62f), "WALK THE MAP", 26, WalkMap, StartColor);
            MenuUi.Button(panel, "MapButton", MenuUi.Middle, new Vector2(0f, 118f), new Vector2(440f, 34f), "Other map", 15, NextMap);

            _soldiers = AddStepper(panel, 52f, "Soldiers per team", MatchSetup.MinSoldiersPerTeam, MatchSetup.MaxSoldiersPerTeam,
                step => new MatchSetup(_setup.SoldiersPerTeam + step, _setup.Eggs, _setup.Raptors));
            _eggs = AddStepper(panel, -8f, "Eggs", MatchSetup.MinEggs, MatchSetup.MaxEggs,
                step => new MatchSetup(_setup.SoldiersPerTeam, _setup.Eggs + step, _setup.Raptors));
            _raptors = AddStepper(panel, -68f, "Raptors", MatchSetup.MinRaptors, MatchSetup.MaxRaptors,
                step => new MatchSetup(_setup.SoldiersPerTeam, _setup.Eggs, _setup.Raptors + step));

            Button start = MenuUi.Button(panel, "StartButton", MenuUi.Middle, new Vector2(0f, -170f), new Vector2(440f, 56f),
                "WATCH AN AI MATCH", 20, StartMatch);
            MenuUi.Label(panel, "MatchNote", new Vector2(0f, -218f), new Vector2(480f, 24f), "Seen from above for now. The counts are for matches.", 13, Muted);
            EventSystem.current.SetSelectedGameObject(start.gameObject); // Enter starts straight away
        }

        private Stepper AddStepper(RectTransform panel, float y, string label, int min, int max, Func<int, MatchSetup> stepped)
        {
            MenuUi.Label(panel, label, new Vector2(-120f, y + 8f), new Vector2(220f, 26f), label, 20, Color.white, TextAnchor.MiddleLeft);
            MenuUi.Label(panel, label + " limits", new Vector2(-120f, y - 14f), new Vector2(220f, 18f), $"{min} to {max}", 13, Muted, TextAnchor.MiddleLeft);

            var s = new Stepper { Min = min, Max = max };
            s.Less = MenuUi.Button(panel, label + " less", MenuUi.Middle, new Vector2(70f, y), new Vector2(46f, 46f), "-", 26, () => Change(stepped(-1)));
            s.Value = MenuUi.Label(panel, label + " value", new Vector2(133f, y), new Vector2(70f, 46f), "", 28, Color.white, style: FontStyle.Bold);
            s.More = MenuUi.Button(panel, label + " more", MenuUi.Middle, new Vector2(196f, y), new Vector2(46f, 46f), "+", 26, () => Change(stepped(1)));
            return s;
        }

        private void Change(MatchSetup next)
        {
            _setup = next;
            Refresh();
        }

        private void Refresh()
        {
            _mapName.text = _map == ArenaMap.FallenBase ? "FALLEN BASE" : "RANDOM ARENA";
            _soldiers.Show(_setup.SoldiersPerTeam);
            _eggs.Show(_setup.Eggs);
            _raptors.Show(_setup.Raptors);
        }

        private void NextMap()
        {
            _map = _map == ArenaMap.Random ? ArenaMap.FallenBase : ArenaMap.Random;
            Refresh();
            _onMap(_map);
        }

        private void WalkMap()
        {
            Destroy(gameObject);
            _onWalk(_setup);
        }

        private void StartMatch()
        {
            Destroy(gameObject);
            _onStart(_setup);
        }

        /// <summary>One "- value +" row. The button that would leave the allowed range is greyed out.</summary>
        private sealed class Stepper
        {
            public int Min, Max;
            public Button Less, More;
            public Text Value;

            public void Show(int value)
            {
                Value.text = value.ToString();
                Less.interactable = value > Min;
                More.interactable = value < Max;
            }
        }
    }
}
