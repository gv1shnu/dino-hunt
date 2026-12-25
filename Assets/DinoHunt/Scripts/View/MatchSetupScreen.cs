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
            RectTransform panel = MenuUi.Box(transform, "Panel", MenuUi.Middle, Vector2.zero, new Vector2(520f, 540f), PanelColor);

            MenuUi.Label(panel, "Title", new Vector2(0f, 230f), new Vector2(480f, 40f), "MATCH SETUP", 30, Color.white, style: FontStyle.Bold);
            MenuUi.Label(panel, "Subtitle", new Vector2(0f, 197f), new Vector2(480f, 24f),
                "Blue and Red soldiers raid one raptor family's nest", 15, Muted);

            MenuUi.Label(panel, "Map", new Vector2(-120f, 143f), new Vector2(220f, 26f), "Map", 20, Color.white, TextAnchor.MiddleLeft);
            _mapName = MenuUi.Button(panel, "MapButton", MenuUi.Middle, new Vector2(133f, 143f), new Vector2(172f, 46f), "", 18, NextMap)
                .GetComponentInChildren<Text>();

            _soldiers = AddStepper(panel, 78f, "Soldiers per team", MatchSetup.MinSoldiersPerTeam, MatchSetup.MaxSoldiersPerTeam,
                step => new MatchSetup(_setup.SoldiersPerTeam + step, _setup.Eggs, _setup.Raptors));
            _eggs = AddStepper(panel, 18f, "Eggs", MatchSetup.MinEggs, MatchSetup.MaxEggs,
                step => new MatchSetup(_setup.SoldiersPerTeam, _setup.Eggs + step, _setup.Raptors));
            _raptors = AddStepper(panel, -42f, "Raptors", MatchSetup.MinRaptors, MatchSetup.MaxRaptors,
                step => new MatchSetup(_setup.SoldiersPerTeam, _setup.Eggs, _setup.Raptors + step));

            Button start = MenuUi.Button(panel, "StartButton", MenuUi.Middle, new Vector2(0f, -140f), new Vector2(260f, 56f),
                "START MATCH", 22, StartMatch, StartColor);
            MenuUi.Button(panel, "WalkButton", MenuUi.Middle, new Vector2(0f, -210f), new Vector2(260f, 42f), "WALK THE MAP", 16, WalkMap);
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
            _mapName.text = _map == ArenaMap.FallenBase ? "Fallen base" : "Random arena";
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
