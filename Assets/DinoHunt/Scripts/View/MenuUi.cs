using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace DinoHunt.View
{
    /// <summary>
    /// Small helpers for building clickable menus in code. The read-only overlays use IMGUI, but the
    /// project runs on the Input System package alone, and IMGUI receives no clicks there. Anything
    /// the player presses therefore has to be uGUI.
    /// </summary>
    public static class MenuUi
    {
        private static readonly Color ButtonColor = new Color(0.20f, 0.24f, 0.31f);

        private static Font _font;
        private static Font Font => _font != null ? _font : _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        /// <summary>A full-screen canvas on the same 720-unit-tall layout as <see cref="GuiScale"/>.</summary>
        public static Canvas CreateCanvas(string name)
        {
            EnsureEventSystem();

            var go = new GameObject(name);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 1f; // height only

            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        /// <summary>A coloured box. Position is measured from the parent's anchor point, +Y up.</summary>
        public static RectTransform Box(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, Color color)
        {
            var image = new GameObject(name).AddComponent<Image>();
            image.color = color;
            Place(image.rectTransform, parent, anchor, position, size);
            return image.rectTransform;
        }

        public static Text Label(Transform parent, string name, Vector2 position, Vector2 size, string text,
                                 int fontSize, Color color, TextAnchor alignment = TextAnchor.MiddleCenter, FontStyle style = FontStyle.Normal)
        {
            var label = new GameObject(name).AddComponent<Text>();
            label.font = Font;
            label.text = text;
            label.fontSize = fontSize;
            label.fontStyle = style;
            label.color = color;
            label.alignment = alignment;
            label.raycastTarget = false;
            Place(label.rectTransform, parent, Middle, position, size);
            return label;
        }

        public static Button Button(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size,
                                    string text, int fontSize, UnityAction onClick, Color? color = null)
        {
            RectTransform box = Box(parent, name, anchor, position, size, Color.white);
            var button = box.gameObject.AddComponent<Button>();

            Color c = color ?? ButtonColor;
            button.colors = new ColorBlock
            {
                normalColor = c,
                highlightedColor = Color.Lerp(c, Color.white, 0.18f),
                selectedColor = Color.Lerp(c, Color.white, 0.18f),
                pressedColor = Color.Lerp(c, Color.black, 0.25f),
                disabledColor = new Color(c.r, c.g, c.b, 0.3f),
                colorMultiplier = 1f,
                fadeDuration = 0.08f
            };
            button.onClick.AddListener(onClick);
            Label(box, "Label", Vector2.zero, size, text, fontSize, Color.white, style: FontStyle.Bold);
            return button;
        }

        /// <summary>The version of the game, small, in a corner.</summary>
        public static void Version(Transform parent, Vector2 corner, Vector2 position)
        {
            Text t = Label(parent, "Version", Vector2.zero, new Vector2(120f, 20f), "v" + Application.version, 14, new Color(1f, 1f, 1f, 0.6f),
                corner.x < 0.5f ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight);
            Place(t.rectTransform, parent, corner, position, t.rectTransform.sizeDelta);
        }

        public static readonly Vector2 Middle = new Vector2(0.5f, 0.5f);
        public static readonly Vector2 BottomMiddle = new Vector2(0.5f, 0f);

        private static void Place(RectTransform rect, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<InputSystemUIInputModule>();
        }
    }
}
