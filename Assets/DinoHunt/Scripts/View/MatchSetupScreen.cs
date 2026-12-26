using System;
using DinoHunt.Arena;
using DinoHunt.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DinoHunt.View
{
    /// <summary>
    /// Shown before a match: the side to play on, the counts, the rounds, how hard the opponents are, the map, and two ways to only look on. It only edits a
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
        private Action<MatchSetup, PlayerSide, bool> _onPlay; // true: the match that teaches the game
        private Text _playWords, _otherWords;
        private PlayerSide _side;
        private readonly Image[] _sides = new Image[3];
        private Text _keys;
        private Action<ArenaMap> _onMap;
        private ArenaMap _map;
        private Text _mapName;
        private Stepper _soldiers, _eggs, _raptors, _rounds, _aim;

        public static MatchSetupScreen Show(MatchSetup initial, ArenaMap map, PlayerSide side, Action<MatchSetup, PlayerSide, bool> onPlay, Action<MatchSetup> onStart,
                                            Action<ArenaMap> onMap, Action<MatchSetup> onWalk)
        {
            var screen = MenuUi.CreateCanvas("MatchSetupScreen").gameObject.AddComponent<MatchSetupScreen>();
            screen._setup = initial;
            screen._map = map;
            screen._side = side;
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
                "Most eggs wins a round: brought home, or kept by the raptors", 16, Muted);
            Button play = MenuUi.Button(panel, "PlayButton", MenuUi.Middle, new Vector2(0f, 184f), new Vector2(440f, 58f), "", 26, () => Play(!MatchSetupPrefs.Knows(_side)), StartColor);
            _playWords = play.GetComponentInChildren<Text>();
            AddSide(panel, "BlueTeamButton", -149f, "BLUE TEAM", new Color(0.16f, 0.32f, 0.62f), PlayerSide.Blue);
            AddSide(panel, "RedTeamButton", 0f, "RED TEAM", new Color(0.60f, 0.20f, 0.18f), PlayerSide.Red);
            AddSide(panel, "RaptorsButton", 149f, "RAPTORS", new Color(0.33f, 0.40f, 0.14f), PlayerSide.Raptors);

            _soldiers = AddStepper(panel, 78f, "Soldiers per team", $"{MatchSetup.MinSoldiersPerTeam} to {MatchSetup.MaxSoldiersPerTeam}", step => With(soldiers: step));
            _eggs = AddStepper(panel, 34f, "Eggs", $"{MatchSetup.MinEggs} to {MatchSetup.MaxEggs}, new every round", step => With(eggs: step));
            _raptors = AddStepper(panel, -10f, "Raptors", $"{MatchSetup.MinRaptors} to {MatchSetup.MaxRaptors}", step => With(raptors: step));
            _rounds = AddStepper(panel, -54f, "Rounds", "1, 3 or 5; win the most rounds", step => With(rounds: step * 2));
            _aim = AddStepper(panel, -98f, "Difficulty", "your opponents only", step => With(aim: step));

            MenuUi.Button(panel, "MapButton", MenuUi.Middle, new Vector2(0f, -146f), new Vector2(440f, 34f), "Other map", 15, NextMap);
            MenuUi.Button(panel, "WalkButton", MenuUi.Middle, new Vector2(0f, -194f), new Vector2(140f, 42f), "WALK THE MAP", 14, WalkMap);
            MenuUi.Button(panel, "StartButton", MenuUi.Middle, new Vector2(150f, -194f), new Vector2(140f, 42f), "WATCH THE AI", 14, StartMatch);
            _otherWords = MenuUi.Button(panel, "LearnButton", MenuUi.Middle, new Vector2(-150f, -194f), new Vector2(140f, 42f), "", 14, () => Play(MatchSetupPrefs.Knows(_side)))
                .GetComponentInChildren<Text>();
            MenuUi.Version(transform, new Vector2(1f, 0f), new Vector2(-16f, 10f));
            if (Application.platform != RuntimePlatform.WebGLPlayer) // a web page is closed by its tab
                MenuUi.Button(transform, "QuitButton", new Vector2(1f, 1f), new Vector2(-24f, -24f), new Vector2(110f, 38f), "QUIT", 16, Application.Quit);
            _keys = MenuUi.Label(panel, "Keys", new Vector2(0f, -258f), new Vector2(480f, 66f),
                "", 15, Muted);
            EventSystem.current.SetSelectedGameObject(play.gameObject); // Enter starts straight away
        }

        /// <summary>One side to choose, in a frame that lights up when it is the chosen one.</summary>
        private void AddSide(RectTransform panel, string name, float x, string text, Color color, PlayerSide side)
        {
            _sides[(int)side] = MenuUi.Box(panel, name + " frame", MenuUi.Middle, new Vector2(x, 126f), new Vector2(148f, 44f), Color.white).GetComponent<Image>();
            MenuUi.Button(panel, name, MenuUi.Middle, new Vector2(x, 126f), new Vector2(140f, 36f), text, 16, () =>
            {
                _side = side;
                Refresh();
            }, color);
        }

        private Stepper AddStepper(RectTransform panel, float y, string label, string about, Func<int, MatchSetup> stepped)
        {
            MenuUi.Label(panel, label, new Vector2(-120f, y + 8f), new Vector2(220f, 24f), label, 18, Color.white, TextAnchor.MiddleLeft);
            MenuUi.Label(panel, label + " limits", new Vector2(-120f, y - 11f), new Vector2(220f, 20f), about, 14, Muted, TextAnchor.MiddleLeft);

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
            bool raptor = _side == PlayerSide.Raptors;
            if (raptor && _setup.Raptors == 0) _setup = With(raptors: 1); // the player's own
            bool knows = MatchSetupPrefs.Knows(_side);
            _playWords.text = knows ? "PLAY" : raptor ? "PLAY YOUR FIRST HUNT" : "PLAY YOUR FIRST MATCH";
            _otherWords.text = knows ? "LEARN TO PLAY" : "SKIP THE LESSON";
            for (int i = 0; i < _sides.Length; i++) _sides[i].enabled = i == (int)_side;
            _keys.text = raptor
                ? "WASD to run, C to stalk, Shift to charge, Space to leap\nLeft mouse button to bite, R to roar\nStop the eggs getting home."
                : "WASD to run, Shift to walk, mouse to aim and shoot\nR to reload, E to pick up an egg, G to drop it\n1, 2, 3 to give your team orders. Bring the eggs home before time runs out.";
            _soldiers.Show(_setup.SoldiersPerTeam, MatchSetup.MinSoldiersPerTeam, MatchSetup.MaxSoldiersPerTeam);
            _eggs.Show(_setup.Eggs, MatchSetup.MinEggs, MatchSetup.MaxEggs);
            _raptors.Show(_setup.Raptors, raptor ? 1 : MatchSetup.MinRaptors, MatchSetup.MaxRaptors);
            _rounds.Show(_setup.Rounds, MatchSetup.MinRounds, MatchSetup.MaxRounds);
            _aim.Show((int)_setup.Aim, (int)AimLevel.Easy, (int)AimLevel.Hard, _setup.Aim.ToString());
        }

        private void NextMap()
        {
            _map = _map == ArenaMap.Random ? ArenaMap.FallenBase : ArenaMap.Random;
            Refresh();
            _onMap(_map);
        }

        private void Play(bool learn)
        {
            Destroy(gameObject);
            _onPlay(_setup, _side, learn);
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
