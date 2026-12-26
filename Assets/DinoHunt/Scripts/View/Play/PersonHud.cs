using System.Collections.Generic;
using System.Text;
using DinoHunt.Core;
using DinoHunt.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace DinoHunt.View
{
    /// <summary>
    /// What a soldier and a raptor have in common on the glass: health, the score, names and marks over things in
    /// the world, a line of news, and what a hit or a claw does to the view.
    /// </summary>
    public abstract class PersonHud : MonoBehaviour
    {
        protected static readonly Color Dim = new Color(0.05f, 0.06f, 0.08f, 0.62f), Soft = new Color(0.80f, 0.82f, 0.80f), Warn = new Color(1f, 0.42f, 0.30f), Gold = new Color(1f, 0.82f, 0.35f);
        protected static readonly Vector2 BottomLeft = Vector2.zero, BottomRight = new Vector2(1f, 0f), TopMiddle = new Vector2(0.5f, 1f);

        protected Match _match;
        private Text _all; // the rounds won, when the match has several
        protected Simulation _sim;
        protected ArenaPoints _points;
        protected MatchNarrator _narrator;
        protected GameSounds _sounds;
        protected Camera _camera;
        protected RectTransform _aim, _vitals;
        private RectTransform _healthFill, _hurtFrom;
        private readonly Image[] _marker = new Image[4];
        protected Text _score, _clock, _squad, _prompt;
        private Text _health, _banner;
        private Image _vignette, _claws, _black;
        private readonly List<Text> _tags = new List<Text>();
        protected readonly StringBuilder _words = new StringBuilder();
        private float _markerFor, _bannerFor, _hurt, _hurtFor, _clawed, _dark;
        private Vector3 _hurtPlace;
        private Texture2D _vignetteArt, _clawArt;

        /// <summary>In a first match, what is being taught. It goes on when the person goes on as another one.</summary>
        public Lesson Lesson;

        protected void Begin(Camera camera, Match match, MatchNarrator narrator, GameSounds sounds)
        {
            GetComponent<GraphicRaycaster>().enabled = false;
            _camera = camera;
            _match = match;
            _sim = match.Sim;
            _points = match.Points;
            _narrator = narrator;
            _sounds = sounds;

            _vignetteArt = Art(128, (x, y) =>
            {
                float d = new Vector2(x * 2f - 1f, y * 2f - 1f).magnitude;
                return Mathf.SmoothStep(0f, 1f, (d - 0.55f) / 0.8f);
            });
            _clawArt = Art(256, Claws);
            _black = Cover("Black", null, Color.clear);
            _vignette = Cover("Vignette", _vignetteArt, Color.clear);
            _claws = Cover("Claws", _clawArt, Color.clear);
            Build();
        }

        /// <summary>Put everything on the glass, from the back to the front.</summary>
        protected abstract void Build();

        // ---- the pieces ----

        protected void MakeTags(int count, Color color)
        {
            for (int i = 0; i < count; i++)
            {
                Text tag = Words(BottomLeft, Vector2.zero, new Vector2(150f, 20f), 15, color, TextAnchor.MiddleCenter);
                tag.gameObject.SetActive(false);
                _tags.Add(tag);
            }
        }

        /// <summary>The middle of the view: the mark of a hit, and where a blow came from.</summary>
        protected void MakeAim()
        {
            _aim = new GameObject("Aim").AddComponent<RectTransform>();
            _aim.SetParent(transform, false);
            for (int i = 0; i < 4; i++)
            {
                RectTransform m = MenuUi.Box(_aim, "Hit", MenuUi.Middle, new Vector2(i % 2 == 0 ? 11f : -11f, i < 2 ? 11f : -11f), new Vector2(11f, 2.4f), Color.white);
                m.localRotation = Quaternion.Euler(0f, 0f, i == 0 || i == 3 ? 45f : -45f);
                _marker[i] = m.GetComponent<Image>();
                _marker[i].enabled = false;
            }
            _hurtFrom = new GameObject("Hurt from").AddComponent<RectTransform>();
            _hurtFrom.SetParent(transform, false);
            MenuUi.Box(_hurtFrom, "Mark", MenuUi.Middle, new Vector2(0f, 96f), new Vector2(64f, 7f), new Color(1f, 0.22f, 0.15f, 0.9f));
            _hurtFrom.gameObject.SetActive(false);
        }

        protected void MakeHealth()
        {
            _vitals = new GameObject("Vitals").AddComponent<RectTransform>();
            _vitals.SetParent(transform, false);
            _vitals.anchorMin = Vector2.zero; _vitals.anchorMax = Vector2.one; _vitals.offsetMin = _vitals.offsetMax = Vector2.zero;
            RectTransform left = MenuUi.Box(_vitals, "Health", BottomLeft, new Vector2(24f, 22f), new Vector2(250f, 58f), Dim);
            _health = Fit(MenuUi.Label(left, "Value", new Vector2(-82f, 4f), new Vector2(80f, 46f), "100", 34, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold));
            RectTransform back = MenuUi.Box(left, "Bar", MenuUi.Middle, new Vector2(40f, 0f), new Vector2(150f, 10f), new Color(1f, 1f, 1f, 0.16f));
            _healthFill = MenuUi.Box(back, "Fill", new Vector2(0f, 0.5f), Vector2.zero, new Vector2(150f, 10f), Color.white);
        }

        /// <param name="extra">Room for more lines under the score.</param>
        protected RectTransform MakeScore(float width, float extra)
        {
            float up = extra * 0.5f + (_match.Rounds == 1 ? 0f : 11f);
            RectTransform top = MenuUi.Box(transform, "Score", TopMiddle, new Vector2(0f, -12f), new Vector2(width, 58f + 2f * up), Dim);
            _score = Fit(MenuUi.Label(top, "Eggs", new Vector2(0f, 9f + up), new Vector2(width - 10f, 34f), "", 25, Color.white, style: FontStyle.Bold));
            _clock = MenuUi.Label(top, "Clock", new Vector2(0f, -17f + up), new Vector2(width - 10f, 20f), "", 15, Soft);
            if (_match.Rounds > 1)
            {
                _all = MenuUi.Label(top, "Match", new Vector2(0f, -37f + up), new Vector2(width - 10f, 20f), "", 15, Soft);
                _all.supportRichText = true;
            }
            return top;
        }

        protected void MakeWords()
        {
            _squad = Words(new Vector2(0f, 1f), new Vector2(24f, -14f), new Vector2(240f, 260f), 16, Soft, TextAnchor.UpperLeft);
            _promptBack = MenuUi.Box(transform, "PromptBack", MenuUi.BottomMiddle, Vector2.zero, Vector2.zero, Dim);
            _prompt = Words(MenuUi.BottomMiddle, new Vector2(0f, 150f), new Vector2(640f, 50f), 19, Color.white, TextAnchor.MiddleCenter);
            _banner = Words(TopMiddle, new Vector2(0f, -106f), new Vector2(800f, 44f), 28, Color.white, TextAnchor.MiddleCenter);
            _banner.fontStyle = FontStyle.Bold;
        }

        /// <summary>The line in the middle, on a dark ground that is as wide as the words.</summary>
        protected void ShowPrompt(string text, float height)
        {
            if (_prompt.text != text)
            {
                _prompt.text = text;
                _promptBack.sizeDelta = text.Length == 0 ? Vector2.zero : new Vector2(_prompt.preferredWidth + 28f, _prompt.preferredHeight + 12f);
            }
            _prompt.rectTransform.anchoredPosition = new Vector2(0f, height);
            _promptBack.anchoredPosition = new Vector2(0f, height + (_prompt.rectTransform.sizeDelta.y - _promptBack.sizeDelta.y) * 0.5f);
        }

        private RectTransform _promptBack;

        protected static Text Fit(Text t) { t.horizontalOverflow = HorizontalWrapMode.Overflow; return t; }

        protected Text Words(Vector2 anchor, Vector2 at, Vector2 size, int fontSize, Color color, TextAnchor align)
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

        public void Hit(bool head, bool killed)
        {
            _markerFor = killed ? 0.35f : 0.16f;
            foreach (Image m in _marker) m.color = killed ? new Color(1f, 0.25f, 0.18f) : head ? Gold : Color.white;
        }

        /// <param name="most">How red the view may get from blows like this one.</param>
        public void Hurt(Vector3 from, float strength, float most = 1f)
        {
            _hurt = Mathf.Max(_hurt, Mathf.Min(most, _hurt + strength));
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

        protected void ShowHealth(float health, float most, float fair, float poor)
        {
            Color c = health > fair ? Color.white : health > poor ? Gold : Warn;
            _health.text = Mathf.CeilToInt(health).ToString();
            _health.color = c;
            _healthFill.sizeDelta = new Vector2(150f * health / most, 10f);
            _healthFill.GetComponent<Image>().color = c;
        }

        /// <summary>What a fallen person can do about it.</summary>
        protected string FallenPrompt(string watched, string another) => watched == null ? "" :
            $"{(_sim.CanTakeOver ? "<b>E</b>   go on as " : "Watching ")}{watched}\n<size=16><color=#C8CCC8>click for {another}, mouse to look around</color></size>";

        /// <summary>The score of the whole match, the round and the time left.</summary>
        protected void ShowMatch()
        {
            if (_all != null) _all.text = RoundBreak.RoundsWon(_match);
            int left = 0;
            foreach (Egg e in _sim.Eggs) if (e.State != EggState.Delivered) left++;
            int seconds = Mathf.Max(0, Mathf.CeilToInt(_sim.TimeLimit - (float)_sim.Clock.Time));
            string round = _match.Rounds == 1 ? "" : $"Round {_match.Round} of {_match.Rounds}    ";
            string time = $"{seconds / 60}:{seconds % 60:00}";
            if (seconds <= 20) time = $"<color=#FF6A55><b>{time}</b></color>"; // what is still out then stays out
            _clock.text = $"{round}{time}    {left} egg{(left == 1 ? "" : "s")} still out";
        }

        /// <summary>A name over something in the world. Two in a row must both be readable.</summary>
        protected void Tag(int n, Vector2 at, string text, Color color, bool apart = true)
        {
            if (n >= _tags.Count) return;
            Text tag = _tags[n];
            tag.gameObject.SetActive(true);
            at.x -= 75f;
            for (int i = 0; apart && i < n; i++)
            {
                Vector2 other = _tags[i].rectTransform.anchoredPosition;
                if (Mathf.Abs(other.x - at.x) < 60f && Mathf.Abs(other.y - at.y) < 15f) at.y = other.y + 15f;
            }
            tag.rectTransform.anchoredPosition = at;
            if (tag.text != text) tag.text = text;
            tag.color = color;
        }

        protected void HideTagsFrom(int n)
        {
            for (; n < _tags.Count; n++) if (_tags[n].gameObject.activeSelf) _tags[n].gameObject.SetActive(false);
        }

        /// <summary>Put a mark over a place, or at the edge of the view on the side the place is.</summary>
        protected void Mark(Text mark, Vector3 place, float unit)
        {
            Vector3 local = _camera.transform.InverseTransformPoint(place);
            float half = Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad), w = Screen.width / unit;
            Vector2 at = local.z > 0.5f ? new Vector2(local.x / local.z / half * 360f, local.y / local.z / half * 360f) : new Vector2(local.x >= 0f ? 9999f : -9999f, 0f);
            at.x = Mathf.Clamp(at.x, -w * 0.5f + 70f, w * 0.5f - 70f);
            at.y = Mathf.Clamp(at.y + 30f, 60f, 220f); // clear of the crosshair
            mark.rectTransform.anchoredPosition = new Vector2(at.x + w * 0.5f - 75f, at.y + 360f);
        }

        protected static void Put(Text label, StringBuilder words)
        {
            string s = words.ToString();
            if (label.text != s) label.text = s;
        }

        /// <summary>Blood, claws and darkness over the view, the mark of a hit, and the line of news.</summary>
        protected void ShowHarm(Vector3 me, bool low)
        {
            float dt = Time.deltaTime;
            _markerFor -= dt;
            foreach (Image m in _marker) m.enabled = _markerFor > 0f;
            _bannerFor -= dt;
            _banner.enabled = _bannerFor > 0f && !_narrator.MatchOver;
            _hurt = Mathf.MoveTowards(_hurt, 0f, dt * 0.9f);
            _hurtFor -= dt;
            _clawed -= dt;
            float red = Mathf.Max(_hurt * 0.85f, low ? 0.28f + 0.10f * Mathf.Sin(Time.time * 5f) : 0f);
            Tint(_vignette, new Color(0.55f, 0.01f, 0.01f, red));
            Tint(_claws, new Color(0.42f, 0.005f, 0.005f, Mathf.Clamp01(_clawed / 0.9f) * 0.95f));
            Tint(_black, new Color(0f, 0f, 0f, _dark));

            _hurtFrom.gameObject.SetActive(_hurtFor > 0f);
            if (_hurtFor <= 0f) return;
            Vector3 d = _camera.transform.InverseTransformDirection(_hurtPlace - me);
            _hurtFrom.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg);
        }

        private static void Tint(Image image, Color color)
        {
            image.enabled = color.a > 0.004f;
            image.color = color;
        }

        protected virtual void OnDestroy()
        {
            Destroy(_vignetteArt);
            Destroy(_clawArt);
        }
    }
}
