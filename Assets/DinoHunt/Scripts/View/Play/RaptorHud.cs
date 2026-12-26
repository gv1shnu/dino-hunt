using DinoHunt.Core;
using DinoHunt.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace DinoHunt.View
{
    /// <summary>
    /// What a raptor sees on the glass: health, when it can bite and leap again, the eggs left in the nest, the
    /// pack, and what its nose tells it. It never shows a word of the soldiers' radio.
    /// </summary>
    public sealed class RaptorHud : PersonHud
    {
        private static readonly Color Green = new Color(0.72f, 0.86f, 0.42f), Ready = new Color(0.72f, 0.86f, 0.42f, 0.95f), Waiting = new Color(1f, 1f, 1f, 0.45f);
        private static readonly Color Blood = new Color(1f, 0.36f, 0.30f), BlueOne = new Color(0.55f, 0.76f, 1f), RedOne = new Color(1f, 0.60f, 0.54f);
        private const float PlainlyThere = 9f; // units: no need to smell one that is right in front
        private const float SeesFor = 90f; // units: how far off a soldier in plain view is pointed out

        private Raptor _me;
        private Text _nest;
        private Image _bite, _leap;
        private Text _biteWord, _leapWord;
        private Image[] _jaws;

        public static RaptorHud Show(Camera camera, Match match, Raptor me, MatchNarrator narrator, GameSounds sounds)
        {
            var hud = MenuUi.CreateCanvas("PlayerHud").gameObject.AddComponent<RaptorHud>();
            hud._me = me;
            hud.Begin(camera, match, narrator, sounds);
            return hud;
        }

        protected override void Build()
        {
            MakeTags(40, Color.white);
            _nest = Words(BottomLeft, Vector2.zero, new Vector2(150f, 40f), 16, Green, TextAnchor.MiddleCenter);
            MakeAim();
            _jaws = new Image[2];
            for (int i = 0; i < 2; i++) // the reach of the jaws, above and below
            {
                RectTransform bar = MenuUi.Box(_aim, "Jaw", MenuUi.Middle, new Vector2(0f, i == 0 ? 14f : -14f), new Vector2(26f, 2.4f), Color.white);
                _jaws[i] = bar.GetComponent<Image>();
            }

            MakeHealth();
            RectTransform right = MenuUi.Box(_vitals, "Moves", BottomRight, new Vector2(-64f, 22f), new Vector2(250f, 58f), Dim);
            (_bite, _biteWord) = Meter(right, 13f, "BITE");
            (_leap, _leapWord) = Meter(right, -13f, "LEAP");

            RectTransform top = MakeScore(440f, 22f);
            MenuUi.Label(top, "Goal", new Vector2(0f, -top.sizeDelta.y * 0.5f + 14f), new Vector2(420f, 20f), "Stop the eggs getting home: keep more than any team takes", 15, Green);
            MakeWords();
        }

        private static (Image, Text) Meter(RectTransform panel, float y, string word)
        {
            Text t = MenuUi.Label(panel, word, new Vector2(-82f, y), new Vector2(64f, 22f), word, 15, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            RectTransform back = MenuUi.Box(panel, word + " bar", MenuUi.Middle, new Vector2(34f, y), new Vector2(150f, 9f), new Color(1f, 1f, 1f, 0.14f));
            return (MenuUi.Box(back, "Fill", new Vector2(0f, 0.5f), Vector2.zero, new Vector2(150f, 9f), Ready).GetComponent<Image>(), t);
        }

        private static void Fill(Image bar, Text word, float left, float whole)
        {
            bool ready = left <= 0f;
            bar.rectTransform.sizeDelta = new Vector2(150f * (1f - Mathf.Clamp01(left / whole)), 9f);
            bar.color = ready ? Ready : Waiting;
            word.color = ready ? Color.white : Soft;
        }

        /// <param name="watching">The raptor being watched after death, or null.</param>
        public void Refresh(bool alive, Raptor watching)
        {
            float unit = Screen.height / 720f;
            MatchConfig rules = _sim.Config;
            _aim.gameObject.SetActive(alive);
            _vitals.gameObject.SetActive(alive);
            if (alive)
            {
                ShowHealth(_me.Health, _me.MaxHealth, 0.6f * _me.MaxHealth, 0.3f * _me.MaxHealth);
                float unsteady = _me.LeapLeft > 0f ? _me.LeapLeft : _me.StumbleLeft;
                Fill(_bite, _biteWord, Mathf.Max(_me.AttackCooldown, unsteady), Mathf.Max(rules.raptorAttackInterval, _me.StumbleLeft));
                Fill(_leap, _leapWord, Mathf.Max(_me.LeapCooldown, unsteady), rules.raptorPlayer.leapInterval);
                Color c = _me.AttackCooldown > 0f || unsteady > 0f ? Waiting : _sim.PreyInJaws ? Gold : new Color(1f, 1f, 1f, 0.75f);
                foreach (Image jaw in _jaws) jaw.color = c;
            }

            int inNest = 0, raptors = 0;
            foreach (Egg e in _sim.Eggs) if (e.State == EggState.InNest) inNest++;
            foreach (Raptor r in _sim.Raptors) if (r.IsAlive) raptors++;
            _score.text = $"<color=#FFD159>{inNest}</color> EGG{(inNest == 1 ? "" : "S")} IN THE NEST     <color=#B8DB6B>{raptors}</color> RAPTOR{(raptors == 1 ? "" : "S")}";
            ShowMatch();
            ShowPack(watching);
            ShowPrompt(alive, watching);
            ShowWorld(alive, unit);
            ShowHarm(_me.Position, _me.IsAlive && _me.Health < 0.3f * _me.MaxHealth);
        }

        private void ShowPack(Raptor watching)
        {
            _words.Clear();
            foreach (Raptor r in _sim.Raptors)
            {
                string name = r == _me ? "You" : NameOf(r);
                if (!r.IsAlive) _words.Append("<color=#6E706E>").Append(name).Append("  down</color>\n");
                else _words.Append(r == watching ? "> " : "").Append(name).Append("  <color=#9FB09F>").Append(Mathf.CeilToInt(r.Health)).Append("</color>\n");
            }
            Put(_squad, _words);
        }

        private static string NameOf(Raptor r) => "Raptor " + (r.Id + 1);

        private void ShowPrompt(bool alive, Raptor watching)
        {
            string taught = alive ? Lesson?.Say(_sim.Clock.Time) : null;
            string text = "";
            if (_narrator.MatchOver) text = "";
            else if (!alive) text = watching != null ? FallenPrompt(NameOf(watching), "the next raptor") : AnyLeft() ? "" : "The pack is down\n<size=16><color=#C8CCC8>the round is played out quickly</color></size>";
            else if (_me.StumbleLeft > 0f) text = "Missed. Finding your feet";
            else if (_sim.RoomToRoam(_me) < 1f) text = "The pack does not leave the nest's ground";
            else if (_me.LeapLeft > 0f) text = "";
            else if (_sim.PreyInJaws) text = _me.AttackCooldown <= 0f ? "<b>Left mouse</b>   bite" : "";
            else if (_me.Noticed < 1f) text = "Stalking, hard to see";
            else if (!_me.Committed && _sim.PreyAhead(_me) != null) text = "<b>Shift</b>   charge   <size=14><color=#C8CCC8>they will hear it.  C to stalk closer</color></size>";
            else if (Lesson != null && !Lesson.Finished) text = taught;
            else if (_quietFor > 1.5f && !Scented())
                text = _sim.Clock.Time < 16.0 ? "Soldiers are on their way from both camps\n<size=16><color=#C8CCC8>find a place to wait for them. Hold C to stay hard to see</color></size>"
                    : NestHasEggs() ? "Nobody near\n<size=16><color=#C8CCC8>they will be back for the eggs. Wait where they must pass</color></size>"
                    : "The nest is empty\n<size=16><color=#C8CCC8>any egg that does not reach a camp counts for the raptors</color></size>";
            ShowPrompt(text, alive ? 215f : 60f);
        }

        private float _quietFor;

        private bool NestHasEggs()
        {
            foreach (Egg e in _sim.Eggs) if (e.State == EggState.InNest) return true;
            return false;
        }

        private bool Scented()
        {
            foreach (Egg e in _sim.Eggs) if (_sim.SmellsEgg(_me, e, out _)) return true;
            foreach (Agent a in _sim.Agents) if (_sim.SmellsBlood(_me, a)) return true;
            return false;
        }

        private bool AnyLeft()
        {
            foreach (Raptor r in _sim.Raptors) if (r.IsAlive) return true;
            return false;
        }

        /// <summary>Soldiers in plain view, blood and stolen eggs by their smell, and the way back to the nest.</summary>
        private void ShowWorld(bool alive, float unit)
        {
            int n = 0;
            if (alive && _sim.IsRunning)
            {
                foreach (Egg e in _sim.Eggs)
                {
                    if (!_sim.SmellsEgg(_me, e, out Vector3 at)) continue;
                    string what = e.State == EggState.Carried ? "THIEF" : "EGG";
                    n = Scent(n, at, $"{what}  {Metres(at)}", Gold, unit);
                }
                _quietFor += Time.deltaTime;
                foreach (Agent a in _sim.Agents)
                {
                    if (!a.IsAlive || a.CarriedEgg != null && _sim.SmellsEgg(_me, a.CarriedEgg, out _)) continue;
                    if (_sim.SmellsBlood(_me, a) && (a.Position - _me.Position).sqrMagnitude > PlainlyThere * PlainlyThere) n = Scent(n, a.Position, $"BLOOD  {Metres(a.Position)}", Blood, unit);
                    else if (_sim.InPlainView(_me, a, SeesFor))
                    {
                        Vector3 on = _camera.WorldToScreenPoint(_points.Eye(a.Position) + Vector3.up * 1f);
                        if (on.z < 1f) continue;
                        _quietFor = 0f;
                        Color c = a.Team == Team.Blue ? BlueOne : RedOne; c.a = Mathf.Lerp(0.95f, 0.5f, on.z / SeesFor);
                        Tag(n++, new Vector2(on.x / unit, on.y / unit), "v", c, false);
                    }
                }
            }
            HideTagsFrom(n);

            float far = Vector3.Distance(_points.Nest, _me.Position);
            _nest.enabled = alive && _sim.IsRunning && far > _points.NestRadius + 4f;
            if (!_nest.enabled) return;
            Mark(_nest, _points.Eye(_points.Nest) + Vector3.up * 2f, unit);
            _nest.text = $"NEST\n<size=14>{Metres(_points.Nest)}</size>";
        }

        private string Metres(Vector3 place) => Mathf.RoundToInt(Vector3.Distance(place, _me.Position) / 2f) + " m";

        /// <summary>A smell goes round corners: it is marked through walls, and at the edge of the view when it is behind.</summary>
        private int Scent(int n, Vector3 place, string text, Color color, float unit)
        {
            Vector3 on = _camera.WorldToScreenPoint(_points.Eye(place) + Vector3.up * 1f);
            float w = Screen.width / unit;
            var at = new Vector2(on.x / unit, on.y / unit);
            if (on.z < 0.5f) // behind: at the side it is nearer to
                at = new Vector2(_camera.transform.InverseTransformPoint(place).x >= 0f ? w : 0f, 330f);
            at.x = Mathf.Clamp(at.x, 80f, w - 80f);
            at.y = Mathf.Clamp(at.y, 120f, 540f); // under the score and the line of news
            Tag(n, at, text, color);
            return n + 1;
        }
    }
}
