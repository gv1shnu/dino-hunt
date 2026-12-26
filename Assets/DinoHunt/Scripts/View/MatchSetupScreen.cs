using System;
using DinoHunt.Arena;
using DinoHunt.Core;
using DinoHunt.Sim;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DinoHunt.View
{
    /// <summary>
    /// Shown before a match: play as a soldier of either team, the counts, the rounds, how well the AI shoots, the map, and two ways to only look on. It only edits a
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
        private Action<MatchSetup, Team> _onPlay;
        private Team _team;
        private Image _blue, _red;
        private Action<ArenaMap> _onMap;
        private ArenaMap _map;
        private Text _mapName;
        private Stepper _soldiers, _eggs, _raptors, _rounds, _aim;

        public static MatchSetupScreen Show(MatchSetup initial, ArenaMap map, Team team, Action<MatchSetup, Team> onPlay, Action<MatchSetup> onStart,
                                            Action<ArenaMap> onMap, Action<MatchSetup> onWalk)
        {
            var screen = MenuUi.CreateCanvas("MatchSetupScreen").gameObject.AddComponent<MatchSetupScreen>();
            screen._setup = initial;
            screen._map = map;
            screen._team = team;
            screen._onPlay = onPlay;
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
            MenuUi.Label(panel, "Subtitle", new Vector2(0f, 234f), new Vector2(480f, 24f),
                "Blue and Red soldiers raid one raptor family's nest", 15, Muted);
            Button play = MenuUi.Button(panel, "PlayButton", MenuUi.Middle, new Vector2(0f, 184f), new Vector2(440f, 58f), "PLAY AS A SOLDIER", 26, Play, StartColor);
            _blue = AddTeam(panel, "BlueTeamButton", -112f, "BLUE TEAM", new Color(0.16f, 0.32f, 0.62f), Team.Blue);
            _red = AddTeam(panel, "RedTeamButton", 112f, "RED TEAM", new Color(0.60f, 0.20f, 0.18f), Team.Red);

            _soldiers = AddStepper(panel, 78f, "Soldiers per team", $"{MatchSetup.MinSoldiersPerTeam} to {MatchSetup.MaxSoldiersPerTeam}", step => With(soldiers: step));
            _eggs = AddStepper(panel, 34f, "Eggs", $"{MatchSetup.MinEggs} to {MatchSetup.MaxEggs}, new every round", step => With(eggs: step));
            _raptors = AddStepper(panel, -10f, "Raptors", $"{MatchSetup.MinRaptors} to {MatchSetup.MaxRaptors}", step => With(raptors: step));
            _rounds = AddStepper(panel, -54f, "Rounds", "1, 3 or 5; the most eggs wins", step => With(rounds: step * 2));
            _aim = AddStepper(panel, -98f, "AI aim", "of both teams", step => With(aim: step));

            MenuUi.Button(panel, "MapButton", MenuUi.Middle, new Vector2(0f, -146f), new Vector2(440f, 34f), "Other map", 15, NextMap);
            MenuUi.Button(panel, "WalkButton", MenuUi.Middle, new Vector2(-112f, -194f), new Vector2(216f, 42f), "WALK THE MAP", 16, WalkMap);
            MenuUi.Button(panel, "StartButton", MenuUi.Middle, new Vector2(112f, -194f), new Vector2(216f, 42f), "WATCH AN AI MATCH", 16, StartMatch);
            MenuUi.Label(panel, "Keys", new Vector2(0f, -258f), new Vector2(480f, 66f),
                "WASD to run, Shift to walk, mouse to aim and shoot\nR to reload, E to pick up an egg, G to drop it\nSteal eggs from the nest and bring them home.", 14, Muted);
            EventSystem.current.SetSelectedGameObject(play.gameObject); // Enter starts straight away
        }

        /// <summary>One side to choose. Returns the frame that lights up when it is the chosen one.</summary>
        private Image AddTeam(RectTransform panel, string name, float x, string text, Color color, Team team)
        {
            var frame = MenuUi.Box(panel, name + " frame", MenuUi.Middle, new Vector2(x, 126f), new Vector2(222f, 44f), Color.white).GetComponent<Image>();
            MenuUi.Button(panel, name, MenuUi.Middle, new Vector2(x, 126f), new Vector2(214f, 36f), text, 16, () =>
            {
                _team = team;
                Refresh();
            }, color);
            return frame;
        }

        private Stepper AddStepper(RectTransform panel, float y, string label, string about, Func<int, MatchSetup> stepped)
        {
            MenuUi.Label(panel, label, new Vector2(-120f, y + 8f), new Vector2(220f, 24f), label, 18, Color.white, TextAnchor.MiddleLeft);
            MenuUi.Label(panel, label + " limits", new Vector2(-120f, y - 11f), new Vector2(220f, 18f), about, 13, Muted, TextAnchor.MiddleLeft);

            var s = new Stepper();
            s.Less = MenuUi.Button(panel, label + " less", MenuUi.Middle, new Vector2(58f, y), new Vector2(38f, 38f), "-", 26, () => Change(stepped(-1)));
            s.Value = MenuUi.Label(panel, label + " value", new Vector2(129f, y), new Vector2(100f, 38f), "", 24, Color.white, style: FontStyle.Bold);
            s.More = MenuUi.Button(panel, label + " more", MenuUi.Middle, new Vector2(200f, y), new Vector2(38f, 38f), "+", 26, () => Change(stepped(1)));
            return s;
        }

        /// <summary>The setup with one choice moved on. The constructor keeps it legal.</summary>
        private MatchSetup With(int soldiers = 0, int eggs = 0, int raptors = 0, int rounds = 0, int aim = 0) => new MatchSetup(
            _setup.SoldiersPerTeam + soldiers, _setup.Eggs + eggs, _setup.Raptors + raptors, _setup.Rounds + rounds, _setup.Aim + aim);

        private void Change(MatchSetup next)
        {
            _setup = next;
            Refresh();
        }

        private void Refresh()
        {
            _mapName.text = _map == ArenaMap.FallenBase ? "FALLEN BASE" : "RANDOM ARENA";
            _blue.enabled = _team == Team.Blue;
            _red.enabled = _team == Team.Red;
            _soldiers.Show(_setup.SoldiersPerTeam, MatchSetup.MinSoldiersPerTeam, MatchSetup.MaxSoldiersPerTeam);
            _eggs.Show(_setup.Eggs, MatchSetup.MinEggs, MatchSetup.MaxEggs);
            _raptors.Show(_setup.Raptors, MatchSetup.MinRaptors, MatchSetup.MaxRaptors);
            _rounds.Show(_setup.Rounds, MatchSetup.MinRounds, MatchSetup.MaxRounds);
            _aim.Show((int)_setup.Aim, (int)AimLevel.Easy, (int)AimLevel.Hard, _setup.Aim.ToString());
        }

        private void NextMap()
        {
            _map = _map == ArenaMap.Random ? ArenaMap.FallenBase : ArenaMap.Random;
            Refresh();
            _onMap(_map);
        }

        private void Play()
        {
            Destroy(gameObject);
            _onPlay(_setup, _team);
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
            public Button Less, More;
            public Text Value;

            public void Show(int value, int min, int max, string text = null)
            {
                Value.text = text ?? value.ToString();
                Less.interactable = value > min;
                More.interactable = value < max;
            }
        }
    }
}
