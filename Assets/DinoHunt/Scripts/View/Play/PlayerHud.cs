using System.Collections.Generic;
using System.Text;
using DinoHunt.Core;
using DinoHunt.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace DinoHunt.View
{
    /// <summary>
    /// What a soldier sees on the glass: crosshair, health, ammunition, eggs, teammates and their radio. It
    /// knows only what the player's own side knows.
    /// </summary>
    public sealed class PlayerHud : PersonHud
    {
        private const int RadioLines = 5;
        private const float RadioStays = 8f;

        private Agent _me;
        private readonly RectTransform[] _bars = new RectTransform[4];
        private Text _ammo, _weapon, _radio, _target;
        private readonly List<(string Text, float At)> _said = new List<(string, float)>();
        private Color _teamColor;

        public static PlayerHud Show(Camera camera, Match match, Agent me, MatchNarrator narrator, GameSounds sounds)
        {
            var hud = MenuUi.CreateCanvas("PlayerHud").gameObject.AddComponent<PlayerHud>();
            hud._me = me;
            hud._teamColor = me.Team == Team.Blue ? new Color(0.55f, 0.76f, 1f) : new Color(1f, 0.60f, 0.54f);
            hud.Begin(camera, match, narrator, sounds);
            narrator.Said += hud.OnRadio;
            return hud;
        }

        protected override void Build()
        {
            MakeTags(24, _teamColor);
            _target = Words(BottomLeft, Vector2.zero, new Vector2(150f, 40f), 16, Gold, TextAnchor.MiddleCenter);
            MakeAim();
            var green = new Color(0.75f, 1f, 0.82f, 0.95f);
            for (int i = 0; i < 4; i++)
                _bars[i] = MenuUi.Box(_aim, "Bar", MenuUi.Middle, Vector2.zero, i < 2 ? new Vector2(8f, 2f) : new Vector2(2f, 8f), green);
            MenuUi.Box(_aim, "Dot", MenuUi.Middle, Vector2.zero, new Vector2(2f, 2f), green);

            MakeHealth();
            RectTransform right = MenuUi.Box(_vitals, "Ammo", BottomRight, new Vector2(-64f, 22f), new Vector2(220f, 58f), Dim);
            _ammo = Fit(MenuUi.Label(right, "Rounds", new Vector2(24f, 6f), new Vector2(160f, 40f), "", 32, Color.white, TextAnchor.MiddleRight, FontStyle.Bold));
            _weapon = MenuUi.Label(right, "Weapon", new Vector2(-62f, -14f), new Vector2(96f, 22f), "", 15, Soft, TextAnchor.MiddleLeft);

            RectTransform top = MakeScore(440f, 22f);
            string rival = _me.Team == Team.Blue ? "Red" : "Blue", goal = _sim.Raptors.Count > 0 ? $"Bring home more eggs than {rival}, and than the raptors keep" : $"Bring home more eggs than {rival}";
            MenuUi.Label(top, "Goal", new Vector2(0f, -top.sizeDelta.y * 0.5f + 14f), new Vector2(430f, 20f), goal, 15, Gold);
            _radio = Words(BottomLeft, new Vector2(24f, 96f), new Vector2(400f, 130f), 16, _teamColor, TextAnchor.LowerLeft);
            MakeWords();
        }

        // ---- things that happen ----

        private void OnRadio(Team team, string message)
        {
            if (team != _me.Team) return; // the rivals' radio is theirs
            if (message.StartsWith((_me.Team == Team.Blue ? "blue_" : "red_") + _me.Id + ":", System.StringComparison.Ordinal)) return; // you know what you just did
            foreach (Agent a in _sim.Agents) // names instead of numbers; the player's own calls are "You"
            {
                string id = (a.Team == Team.Blue ? "blue_" : "red_") + a.Id;
                int at = message.IndexOf(id, System.StringComparison.Ordinal);
                if (at < 0 || at + id.Length < message.Length && char.IsDigit(message[at + id.Length])) continue;
                message = message.Replace(id, a == _me ? "You" : a.Team == _me.Team ? a.Name : a.Team == Team.Blue ? "a Blue soldier" : "a Red soldier");
            }
            _said.Add((message.Replace("\u2014", "-").Replace("You is down", "You are down"), Time.time)); // the browser build's font has no long dash
            if (_said.Count > RadioLines) _said.RemoveAt(0);
            _sounds.Play(Sound.Radio, 0.25f);
        }

        // ---- every frame ----

        /// <param name="watching">The teammate being watched after death, or null.</param>
        public void Refresh(bool alive, Agent watching, float spread)
        {
            float unit = Screen.height / 720f;
            _aim.gameObject.SetActive(alive);
            _vitals.gameObject.SetActive(alive);
            if (alive)
            {
                float gap = 3f + Mathf.Tan(spread * Mathf.Deg2Rad) / Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * 360f + 4f;
                _bars[0].anchoredPosition = new Vector2(gap, 0f);
                _bars[1].anchoredPosition = new Vector2(-gap, 0f);
                _bars[2].anchoredPosition = new Vector2(0f, gap);
                _bars[3].anchoredPosition = new Vector2(0f, -gap);
                ShowVitals();
            }
            _score.text = $"<color=#8CC2FF>BLUE  {_narrator.BlueEggs}</color>   -   <color=#FF998A>{_narrator.RedEggs}  RED</color>";
            ShowMatch();
            ShowSquad(watching);
            ShowRadio();
            ShowPrompt(alive, watching);
            ShowPlaces(alive, watching, unit);
            ShowHarm(_me.Position, _me.IsAlive && _me.Health < 35f);
        }

        private void ShowVitals()
        {
            ShowHealth(_me.Health, _me.MaxHealth, 60f, 30f);
            WeaponState w = _me.Weapon;
            bool pistol = ReferenceEquals(w.Active, _sim.Config.player.pistol);
            _ammo.text = pistol ? w.SidearmMag.ToString() : $"{w.RifleMag} <size=18><color=#B5B8B5>{w.RifleReserve}</color></size>";
            _ammo.color = w.ActiveMag <= w.Active.magazineSize / 5 ? Warn : Color.white;
            _weapon.text = w.IsReloading ? "RELOADING" : pistol ? "PISTOL" : "RIFLE";
        }

        private void ShowSquad(Agent watching)
        {
            _words.Clear();
            foreach (Agent a in _sim.Agents)
            {
                if (a.Team != _me.Team) continue;
                string name = a == _me ? "You" : a.Name;
                if (!a.IsAlive) _words.Append("<color=#6E706E>").Append(name).Append("  down</color>\n");
                else
                {
                    _words.Append(a == watching ? "> " : "").Append(name).Append("  <color=#9FB09F>").Append(Mathf.CeilToInt(a.Health)).Append("</color>");
                    if (a.CarriedEgg != null) _words.Append("  <color=#FFD159>egg</color>");
                    _words.Append('\n');
                }
            }
            if (_me.IsAlive && _sim.Order != SquadOrder.None)
                _words.Append("<color=#FFD159>").Append(_sim.Order == SquadOrder.Follow ? "following you" : _sim.Order == SquadOrder.Hold ? "holding their ground" : "getting an egg").Append("</color>\n");
            Put(_squad, _words);
        }

        private void ShowRadio()
        {
            _said.RemoveAll(s => Time.time - s.At > RadioStays);
            _words.Clear();
            foreach ((string text, float at) in _said)
            {
                int alpha = Mathf.RoundToInt(255f * Mathf.Clamp01((RadioStays - (Time.time - at)) / 1.5f));
                _words.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(_teamColor)).Append((alpha / 16 * 16).ToString("X2")).Append('>').Append(text).Append("</color>\n");
            }
            Put(_radio, _words);
        }

        private Vector3 Home => _me.Team == Team.Blue ? _points.BlueBase : _points.RedBase;

        private string _taught;

        private void ShowPrompt(bool alive, Agent watching)
        {
            if (alive && Lesson != null) _taught = Lesson.Say(_sim.Clock.Time);
            string text = "";
            if (_narrator.MatchOver) text = ""; // the round is
            else if (!alive) text = watching != null ? FallenPrompt(watching.Name, "the next teammate") : AnyMate() ? "" : "Your team is down\n<size=16><color=#C8CCC8>the round is played out quickly</color></size>";
            else if (_me.CarriedEgg != null)
            {
                _broughtOne = true;
                bool home = (_me.Position - Home).sqrMagnitude <= _points.DeliveryRadius * _points.DeliveryRadius;
                text = home ? $"Handing the egg in   {Mathf.Max(0f, _sim.Config.deliverySeconds - _me.DeliveryTimer):0.0}" : "Take the egg home   <size=14><color=#C8CCC8>G to drop it</color></size>";
            }
            else if (_sim.EggInReach(_me) != null) text = "<b>E</b>   pick up the egg";
            else if (!_me.Weapon.IsReloading && _me.Weapon.RifleMag <= 6 && _me.Weapon.RifleReserve > 0) text = "<b>R</b>   reload";
            else text = NextThingToDo();
            ShowPrompt(text, alive ? 215f : 60f); // clear of the gun, or of the one watched
        }

        private bool _broughtOne; // has carried an egg, and so knows how

        /// <summary>For somebody new: one thing at a time, in the first round only. Later only that time is running out.</summary>
        private string NextThingToDo()
        {
            double now = _sim.Clock.Time;
            if (_sim.IsRunning && _sim.TimeLimit - now < 15.0) return "Eggs still out when time is up go to the raptors";
            if (Lesson != null) return _taught;
            if (_match.Round > 1 || now < 9.0 || _broughtOne) return ""; // the keys are on screen until then
            if (Vector3.Distance(_me.Position, _points.Nest) < _points.NestRadius * 2.5f) return "Walk up to an egg and press <b>E</b>";
            if (now < 17.0) return "The eggs are at the NEST marker. Raptors guard them";
            return now < 25.0 && _sim.Order == SquadOrder.None && AnyMate(true) ? "Press <b>1</b> and a teammate stays with you" : "";
        }

        private bool AnyMate(bool other = false)
        {
            foreach (Agent a in _sim.Agents)
                if (a.Team == _me.Team && a.IsAlive && !(other && a == _me)) return true;
            return false;
        }

        /// <summary>Names over teammates, and the place to go.</summary>
        private void ShowPlaces(bool alive, Agent watching, float unit)
        {
            int n = 0;
            foreach (Agent a in _sim.Agents)
            {
                if (a.Team != _me.Team || a == _me || a == watching || !a.IsAlive) continue;
                Vector3 head = _points.Eye(a.Position) + Vector3.up * 1.1f, on = _camera.WorldToScreenPoint(head);
                if (on.z < 1f) continue;
                Color c = _teamColor; c.a = Mathf.Lerp(1f, 0.45f, on.z / 160f);
                Tag(n++, new Vector2(on.x / unit, on.y / unit), a.CarriedEgg != null ? a.Name + " (egg)" : a.Name, c);
            }
            HideTagsFrom(n);

            bool show = alive && _sim.IsRunning, carrying = _me.CarriedEgg != null;
            Vector3 goal = carrying ? Home : _points.Nest;
            float far = Vector3.Distance(goal, _me.Position);
            show &= far > (carrying ? _points.DeliveryRadius : _points.NestRadius) + 4f;
            _target.enabled = show;
            if (!show) return;
            Mark(_target, _points.Eye(goal) + Vector3.up * 2f, unit);
            _target.text = $"{(carrying ? "HOME" : "NEST")}\n<size=14>{Mathf.RoundToInt(far / 2f)} m</size>";
        }

        protected override void OnDestroy()
        {
            if (_narrator != null) _narrator.Said -= OnRadio;
            base.OnDestroy();
        }
    }
}
