using System.Collections.Generic;
using System.Text;
using DinoHunt.Core;
using DinoHunt.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace DinoHunt.View
{
    /// <summary>
    /// What the player sees on the glass: crosshair, health, ammunition, eggs, teammates and their radio,
    /// and what a hit or a claw does to the view. It knows only what the player's own side knows.
    /// </summary>
    public sealed class PlayerHud : MonoBehaviour
    {
        private const int RadioLines = 5;
        private const float RadioStays = 8f;
        private static readonly Color Dim = new Color(0.05f, 0.06f, 0.08f, 0.62f), Soft = new Color(0.80f, 0.82f, 0.80f), Warn = new Color(1f, 0.42f, 0.30f), Gold = new Color(1f, 0.82f, 0.35f);
        private static readonly Vector2 BottomLeft = Vector2.zero, BottomRight = new Vector2(1f, 0f), TopMiddle = new Vector2(0.5f, 1f);

        private Match _match;
        private int _blueBefore, _redBefore; // eggs from the rounds before this one
        private Text _all;                   // the score of the whole match, when it has several rounds
        private Simulation _sim;
        private Agent _me;
        private ArenaPoints _points;
        private MatchNarrator _narrator;
        private GameSounds _sounds;
        private Camera _camera;
        private RectTransform _root, _aim, _healthFill, _hurtFrom, _vitals;
        private readonly RectTransform[] _bars = new RectTransform[4];
        private readonly Image[] _marker = new Image[4];
        private Text _health, _ammo, _weapon, _score, _clock, _squad, _radio, _prompt, _banner, _target;
        private Image _vignette, _claws, _black;
        private readonly List<(string Text, float At)> _said = new List<(string, float)>();
        private readonly List<Text> _tags = new List<Text>();
        private readonly StringBuilder _words = new StringBuilder();
        private float _markerFor, _bannerFor, _hurt, _hurtFor, _clawed, _dark;
        private Vector3 _hurtPlace;
        private Texture2D _vignetteArt, _clawArt;
        private Color _teamColor;

        public static PlayerHud Show(Camera camera, Match match, Agent me, MatchNarrator narrator, GameSounds sounds)
        {
            var hud = MenuUi.CreateCanvas("PlayerHud").gameObject.AddComponent<PlayerHud>();
            hud.GetComponent<GraphicRaycaster>().enabled = false;
            hud._camera = camera;
            hud._match = match;
            hud._blueBefore = match.BlueEggs;
            hud._redBefore = match.RedEggs;
            hud._sim = match.Sim;
            hud._me = me;
            hud._points = match.Points;
            hud._narrator = narrator;
            hud._sounds = sounds;
            hud._teamColor = me.Team == Team.Blue ? new Color(0.55f, 0.76f, 1f) : new Color(1f, 0.60f, 0.54f);
            hud.Build();
            narrator.Said += hud.OnRadio;
            return hud;
        }

        private void Build()
        {
            _root = (RectTransform)transform;
            _vignetteArt = Art(128, (x, y) =>
            {
                float d = new Vector2(x * 2f - 1f, y * 2f - 1f).magnitude;
                return Mathf.SmoothStep(0f, 1f, (d - 0.55f) / 0.8f);
            });
            _clawArt = Art(256, Claws);
            _black = Cover("Black", null, Color.clear);
            _vignette = Cover("Vignette", _vignetteArt, Color.clear);
            _claws = Cover("Claws", _clawArt, Color.clear);

            for (int i = 0; i < 24; i++)
            {
                Text tag = Words(BottomLeft, Vector2.zero, new Vector2(150f, 20f), 13, _teamColor, TextAnchor.MiddleCenter);
                tag.gameObject.SetActive(false);
                _tags.Add(tag);
            }
            _target = Words(BottomLeft, Vector2.zero, new Vector2(150f, 40f), 14, Gold, TextAnchor.MiddleCenter);

            _aim = new GameObject("Aim").AddComponent<RectTransform>();
            _aim.SetParent(transform, false);
            for (int i = 0; i < 4; i++)
            {
                _bars[i] = MenuUi.Box(_aim, "Bar", MenuUi.Middle, Vector2.zero, i < 2 ? new Vector2(8f, 2f) : new Vector2(2f, 8f), new Color(0.75f, 1f, 0.82f, 0.95f));
                RectTransform m = MenuUi.Box(_aim, "Hit", MenuUi.Middle, new Vector2(i % 2 == 0 ? 11f : -11f, i < 2 ? 11f : -11f), new Vector2(11f, 2.4f), Color.white);
                m.localRotation = Quaternion.Euler(0f, 0f, i == 0 || i == 3 ? 45f : -45f);
                _marker[i] = m.GetComponent<Image>();
                _marker[i].enabled = false;
            }
            MenuUi.Box(_aim, "Dot", MenuUi.Middle, Vector2.zero, new Vector2(2f, 2f), new Color(0.75f, 1f, 0.82f, 0.95f));
            _hurtFrom = new GameObject("Hurt from").AddComponent<RectTransform>();
            _hurtFrom.SetParent(transform, false);
            MenuUi.Box(_hurtFrom, "Mark", MenuUi.Middle, new Vector2(0f, 96f), new Vector2(64f, 7f), new Color(1f, 0.22f, 0.15f, 0.9f));
            _hurtFrom.gameObject.SetActive(false);

            _vitals = new GameObject("Vitals").AddComponent<RectTransform>();
            _vitals.SetParent(transform, false);
            _vitals.anchorMin = Vector2.zero; _vitals.anchorMax = Vector2.one; _vitals.offsetMin = _vitals.offsetMax = Vector2.zero;
            RectTransform left = MenuUi.Box(_vitals, "Health", BottomLeft, new Vector2(24f, 22f), new Vector2(250f, 58f), Dim);
            _health = Fit(MenuUi.Label(left, "Value", new Vector2(-82f, 4f), new Vector2(80f, 46f), "100", 34, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold));
            RectTransform back = MenuUi.Box(left, "Bar", MenuUi.Middle, new Vector2(40f, 0f), new Vector2(150f, 10f), new Color(1f, 1f, 1f, 0.16f));
            _healthFill = MenuUi.Box(back, "Fill", new Vector2(0f, 0.5f), Vector2.zero, new Vector2(150f, 10f), Color.white);
            RectTransform right = MenuUi.Box(_vitals, "Ammo", BottomRight, new Vector2(-64f, 22f), new Vector2(220f, 58f), Dim);
            _ammo = Fit(MenuUi.Label(right, "Rounds", new Vector2(24f, 6f), new Vector2(160f, 40f), "", 32, Color.white, TextAnchor.MiddleRight, FontStyle.Bold));
            _weapon = MenuUi.Label(right, "Weapon", new Vector2(-62f, -14f), new Vector2(84f, 22f), "", 13, Soft, TextAnchor.MiddleLeft);

            RectTransform top = MenuUi.Box(transform, "Score", TopMiddle, new Vector2(0f, -12f), new Vector2(330f, _match.Rounds == 1 ? 58f : 80f), Dim);
            float up = _match.Rounds == 1 ? 0f : 11f;
            _score = Fit(MenuUi.Label(top, "Eggs", new Vector2(0f, 9f + up), new Vector2(320f, 34f), "", 25, Color.white, style: FontStyle.Bold));
            _clock = MenuUi.Label(top, "Clock", new Vector2(0f, -17f + up), new Vector2(320f, 20f), "", 13, Soft);
            if (_match.Rounds > 1)
            {
                _all = MenuUi.Label(top, "Match", new Vector2(0f, -26f), new Vector2(320f, 20f), "", 13, Soft);
                _all.supportRichText = true;
            }

            _squad = Words(new Vector2(0f, 1f), new Vector2(24f, -14f), new Vector2(240f, 260f), 14, Soft, TextAnchor.UpperLeft);
            _radio = Words(BottomLeft, new Vector2(24f, 96f), new Vector2(400f, 130f), 15, _teamColor, TextAnchor.LowerLeft);
            _prompt = Words(MenuUi.BottomMiddle, new Vector2(0f, 150f), new Vector2(640f, 50f), 17, Color.white, TextAnchor.MiddleCenter);
            _banner = Words(TopMiddle, new Vector2(0f, -96f), new Vector2(800f, 44f), 28, Color.white, TextAnchor.MiddleCenter);
            _banner.fontStyle = FontStyle.Bold;
        }

        private static Text Fit(Text t) { t.horizontalOverflow = HorizontalWrapMode.Overflow; return t; }

        private Text Words(Vector2 anchor, Vector2 at, Vector2 size, int fontSize, Color color, TextAnchor align)
        {
            Text t = MenuUi.Label(transform, "Words", Vector2.zero, size, "", fontSize, color, align);
            RectTransform r = t.rectTransform;
            r.anchorMin = r.anchorMax = r.pivot = anchor;
            r.anchoredPosition = at;
            t.supportRichText = true;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            var shade = t.gameObject.AddComponent<Shadow>();
            shade.effectColor = new Color(0f, 0f, 0f, 0.8f);
            return t;
        }

        private Image Cover(string name, Texture2D art, Color color)
        {
            RectTransform box = MenuUi.Box(transform, name, MenuUi.Middle, Vector2.zero, Vector2.zero, color);
            box.anchorMin = Vector2.zero; box.anchorMax = Vector2.one; box.offsetMin = box.offsetMax = Vector2.zero;
            var image = box.GetComponent<Image>();
            image.raycastTarget = false;
            image.enabled = false;
            if (art != null) image.sprite = Sprite.Create(art, new Rect(0f, 0f, art.width, art.height), Vector2.one * 0.5f);
            return image;
        }

        private static Texture2D Art(int size, System.Func<float, float, float> alpha)
        {
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha((x + 0.5f) / size, (y + 0.5f) / size)));
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            t.SetPixels32(pixels);
            t.Apply(false, true);
            return t;
        }

        /// <summary>Four ragged gashes from the upper right to the lower left.</summary>
        private static float Claws(float x, float y)
        {
            float best = 0f;
            for (int i = 0; i < 4; i++)
            {
                float along = (x + y) * 0.5f, start = 0.10f + i % 2 * 0.07f, end = 0.93f - i * 0.05f;
                float bend = 0.05f * Mathf.Sin(along * 4f + i * 0.6f);
                float off = (x - y) * 0.7f - (-0.30f + i * 0.19f) - bend + (Mathf.PerlinNoise(along * 26f, i * 9f) - 0.5f) * 0.018f;
                float t = Mathf.InverseLerp(start, end, along);
                float wide = 0.026f * Mathf.Pow(Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI), 0.6f) * (0.55f + 0.75f * t);
                if (t > 0f && t < 1f && wide > 0f) best = Mathf.Max(best, Mathf.Clamp01((wide - Mathf.Abs(off)) / 0.006f));
            }
            return best;
        }

        // ---- things that happen ----

        private void OnRadio(Team team, string message)
        {
            if (team != _me.Team) return; // the rivals' radio is theirs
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

        public void Hit(bool head, bool killed)
        {
            _markerFor = killed ? 0.35f : 0.16f;
            foreach (Image m in _marker) m.color = killed ? new Color(1f, 0.25f, 0.18f) : head ? Gold : Color.white;
        }

        public void Hurt(Vector3 from, float strength)
        {
            _hurt = Mathf.Min(1f, _hurt + strength);
            _hurtFor = 1.1f;
            _hurtPlace = from;
        }

        /// <summary>Claws across the view.</summary>
        public void Clawed()
        {
            _clawed = 1.5f;
            _claws.rectTransform.localScale = new Vector3(Random.value < 0.5f ? 1f : -1f, 1f, 1f) * Random.Range(1f, 1.15f);
            _claws.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(-9f, 9f));
        }

        public void Announce(string text, Color color, float seconds = 3f)
        {
            _banner.text = text;
            _banner.color = color;
            _bannerFor = seconds;
        }

        /// <summary>Close the eyes, from 0 open to 1 black.</summary>
        public void Darken(float amount) => _dark = amount;

        // ---- every frame ----

        /// <param name="watching">The teammate being watched after death, or null.</param>
        public void Refresh(bool alive, Agent watching, float spread)
        {
            float dt = Time.deltaTime, unit = Screen.height / 720f;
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
            _markerFor -= dt;
            foreach (Image m in _marker) m.enabled = _markerFor > 0f;

            _score.text = $"<color=#8CC2FF>BLUE  {_narrator.BlueEggs}</color>   -   <color=#FF998A>{_narrator.RedEggs}  RED</color>";
            if (_all != null) _all.text = "Match  " + RoundBreak.Score(_blueBefore + _narrator.BlueEggs, _redBefore + _narrator.RedEggs);
            int left = 0;
            foreach (Egg e in _sim.Eggs) if (e.State != EggState.Delivered) left++;
            int seconds = Mathf.Max(0, Mathf.CeilToInt(_sim.Config.matchTimerSeconds - (float)_sim.Clock.Time));
            string round = _match.Rounds == 1 ? "" : $"Round {_match.Round} of {_match.Rounds}    ";
            _clock.text = $"{round}{seconds / 60}:{seconds % 60:00}    {left} egg{(left == 1 ? "" : "s")} still out";
            ShowSquad(watching);
            ShowRadio();
            ShowPrompt(alive, watching);
            ShowPlaces(alive, watching, unit);
            ShowHarm(dt);

            _bannerFor -= dt;
            _banner.enabled = _bannerFor > 0f && !_narrator.MatchOver;
        }

        private void ShowVitals()
        {
            int health = Mathf.CeilToInt(_me.Health);
            Color c = health > 60 ? Color.white : health > 30 ? Gold : Warn;
            _health.text = health.ToString();
            _health.color = c;
            _healthFill.sizeDelta = new Vector2(150f * _me.Health / _me.MaxHealth, 10f);
            _healthFill.GetComponent<Image>().color = c;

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

        private static void Put(Text label, StringBuilder words)
        {
            string s = words.ToString();
            if (label.text != s) label.text = s;
        }

        private Vector3 Home => _me.Team == Team.Blue ? _points.BlueBase : _points.RedBase;

        private void ShowPrompt(bool alive, Agent watching)
        {
            string text = "";
            if (_narrator.MatchOver) text = ""; // the round is
            else if (!alive) text = watching != null ? $"Watching {watching.Name}\n<size=14><color=#C8CCC8>click for the next teammate, mouse to look around</color></size>" : AnyMate() ? "" : "Your team is down";
            else if (_me.CarriedEgg != null)
            {
                bool home = (_me.Position - Home).sqrMagnitude <= _points.DeliveryRadius * _points.DeliveryRadius;
                text = home ? $"Handing the egg in   {Mathf.Max(0f, _sim.Config.deliverySeconds - _me.DeliveryTimer):0.0}" : "Take the egg home   <size=14><color=#C8CCC8>G to drop it</color></size>";
            }
            else if (_sim.EggInReach(_me) != null) text = "<b>E</b>   pick up the egg";
            else if (!_me.Weapon.IsReloading && _me.Weapon.RifleMag <= 6 && _me.Weapon.RifleReserve > 0) text = "<b>R</b>   reload";
            if (_prompt.text != text) _prompt.text = text;
            _prompt.rectTransform.anchoredPosition = new Vector2(0f, alive ? 215f : 60f); // clear of the gun, or of the one watched
        }

        private bool AnyMate()
        {
            foreach (Agent a in _sim.Agents)
                if (a.Team == _me.Team && a.IsAlive) return true;
            return false;
        }

        /// <summary>Names over teammates, and the place to go.</summary>
        private void ShowPlaces(bool alive, Agent watching, float unit)
        {
            int n = 0;
            foreach (Agent a in _sim.Agents)
            {
                if (a.Team != _me.Team || a == _me || a == watching || !a.IsAlive || n >= _tags.Count) continue;
                Vector3 head = _points.Eye(a.Position) + Vector3.up * 1.1f, on = _camera.WorldToScreenPoint(head);
                if (on.z < 1f) continue;
                Text tag = _tags[n++];
                tag.gameObject.SetActive(true);
                var at0 = new Vector2(on.x / unit - 75f, on.y / unit);
                for (int i = 0; i < n - 1; i++) // two in a row must both be readable
                {
                    Vector2 other = _tags[i].rectTransform.anchoredPosition;
                    if (Mathf.Abs(other.x - at0.x) < 60f && Mathf.Abs(other.y - at0.y) < 15f) at0.y = other.y + 15f;
                }
                tag.rectTransform.anchoredPosition = at0;
                string name = a.CarriedEgg != null ? a.Name + " (egg)" : a.Name;
                if (tag.text != name) tag.text = name;
                Color c = _teamColor; c.a = Mathf.Lerp(1f, 0.45f, on.z / 160f);
                tag.color = c;
            }
            for (; n < _tags.Count; n++) if (_tags[n].gameObject.activeSelf) _tags[n].gameObject.SetActive(false);

            bool show = alive && _sim.IsRunning, carrying = _me.CarriedEgg != null;
            Vector3 goal = carrying ? Home : _points.Nest;
            float far = Vector3.Distance(goal, _me.Position);
            show &= far > (carrying ? _points.DeliveryRadius : _points.NestRadius) + 4f;
            _target.enabled = show;
            if (!show) return;
            Vector3 local = _camera.transform.InverseTransformPoint(_points.Eye(goal) + Vector3.up * 2f);
            float half = Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad), w = Screen.width / unit;
            Vector2 at = local.z > 0.5f ? new Vector2(local.x / local.z / half * 360f, local.y / local.z / half * 360f) : new Vector2(local.x >= 0f ? 9999f : -9999f, 0f);
            at.x = Mathf.Clamp(at.x, -w * 0.5f + 70f, w * 0.5f - 70f);
            at.y = Mathf.Clamp(at.y + 30f, 60f, 220f); // clear of the crosshair
            _target.rectTransform.anchoredPosition = new Vector2(at.x + w * 0.5f - 75f, at.y + 360f);
            _target.text = $"{(carrying ? "HOME" : "NEST")}\n<size=12>{Mathf.RoundToInt(far / 2f)} m</size>";
        }

        private void ShowHarm(float dt)
        {
            _hurt = Mathf.MoveTowards(_hurt, 0f, dt * 0.9f);
            _hurtFor -= dt;
            _clawed -= dt;
            bool low = _me.IsAlive && _me.Health < 35f;
            float red = Mathf.Max(_hurt * 0.85f, low ? 0.28f + 0.10f * Mathf.Sin(Time.time * 5f) : 0f);
            Tint(_vignette, new Color(0.55f, 0.01f, 0.01f, red));
            Tint(_claws, new Color(0.42f, 0.005f, 0.005f, Mathf.Clamp01(_clawed / 0.9f) * 0.95f));
            Tint(_black, new Color(0f, 0f, 0f, _dark));

            _hurtFrom.gameObject.SetActive(_hurtFor > 0f);
            if (_hurtFor <= 0f) return;
            Vector3 d = _camera.transform.InverseTransformDirection(_hurtPlace - _me.Position);
            _hurtFrom.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg);
        }

        private static void Tint(Image image, Color color)
        {
            image.enabled = color.a > 0.004f;
            image.color = color;
        }

        private void OnDestroy()
        {
            if (_narrator != null) _narrator.Said -= OnRadio;
            Destroy(_vignetteArt);
            Destroy(_clawArt);
        }
    }
}
