using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DinoHunt.View
{
    /// <summary>
    /// Walk the map at eye level with nothing else going on: WASD or arrows to move, mouse to look,
    /// Shift to walk quietly, Esc for the way back. Walking works at once; the mouse is captured on the
    /// first click, because browsers allow it no earlier. Moves at soldier speed, so walking a lane takes as
    /// long as it does in a match. Never runs together with one.
    /// </summary>
    public sealed class FirstPersonWalk : MonoBehaviour
    {
        private const float LookSensitivity = 0.1f; // degrees per pixel
        private const float QuietFactor = 0.45f;

        private CharacterController _body;
        private Func<Vector3, float> _ground;
        private float _eyeHeight, _speed, _yaw, _pitch, _bob;
        private GameObject _pauseMenu, _hint;
        private bool _captured;
        private float _settled; // when the jump that comes with capturing the mouse is over

        /// <summary>Take over a camera. Sizes and speed are world units; ground is the drawn height, null = flat.
        /// captureNow only after a click: a browser refuses the mouse before that, yet Unity reports it as captured.</summary>
        public static FirstPersonWalk Begin(Camera camera, Vector3 start, Vector3 lookAt, float eyeHeight, float radius, float speed,
                                            Func<Vector3, float> ground, bool captureNow, Action onLeave)
        {
            foreach (var other in camera.GetComponents<MonoBehaviour>())
                if (other is SpectatorCamera || other is FreeCameraController) other.enabled = false;

            var body = new GameObject("Walker").AddComponent<CharacterController>();
            body.height = eyeHeight * 1.1f;
            body.radius = radius;
            body.center = Vector3.up * (body.height * 0.5f + body.skinWidth);
            body.stepOffset = 0.3f;
            body.transform.position = start;

            var walk = camera.gameObject.AddComponent<FirstPersonWalk>();
            walk._body = body;
            walk._ground = ground;
            walk._eyeHeight = eyeHeight;
            walk._speed = speed;
            walk._yaw = Quaternion.LookRotation(lookAt - start).eulerAngles.y;
            camera.orthographic = false;
            camera.fieldOfView = 68f;
            camera.nearClipPlane = 0.12f;
            walk.BuildMenu(onLeave);
            walk._pauseMenu.SetActive(false);
            if (captureNow) walk.Capture(true);
            return walk;
        }

        private void BuildMenu(Action onLeave)
        {
            Canvas canvas = MenuUi.CreateCanvas("WalkMenu");
            _pauseMenu = canvas.gameObject;
            RectTransform panel = MenuUi.Box(canvas.transform, "Panel", MenuUi.Middle, Vector2.zero, new Vector2(420f, 230f), new Color(0.06f, 0.07f, 0.09f, 0.92f));
            _hint = MenuUi.Box(MenuUi.CreateCanvas("WalkHint").transform, "Hint", MenuUi.BottomMiddle, new Vector2(0f, 34f), new Vector2(620f, 48f), new Color(0.05f, 0.06f, 0.08f, 0.72f)).gameObject;
            MenuUi.Label(_hint.transform, "Text", Vector2.zero, new Vector2(610f, 40f), "WASD to walk   |   click, then move the mouse to look   |   Esc for the menu", 17, Color.white);

            MenuUi.Label(panel, "Help", new Vector2(0f, 72f), new Vector2(390f, 60f), "WASD to walk, mouse to look\nShift to walk quietly, Esc for this menu", 16, Color.white);
            MenuUi.Button(panel, "KeepWalking", MenuUi.Middle, new Vector2(0f, 5f), new Vector2(240f, 46f), "WALK", 18, () => Capture(true));
            MenuUi.Button(panel, "BackToSetupButton", MenuUi.Middle, new Vector2(0f, -58f), new Vector2(240f, 46f), "BACK TO SETUP", 18, () =>
            {
                Capture(false);
                onLeave();
            });
        }

        private void Capture(bool on)
        {
            Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !on;
            _captured = false;
            _settled = Time.unscaledTime + 0.15f;
            _pauseMenu.SetActive(!on);
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            Mouse mouse = Mouse.current;
            bool locked = Cursor.lockState == CursorLockMode.Locked, paused = _pauseMenu.activeSelf;
            // A browser gives the mouse back on Esc by itself, so follow the lock as well as the key.
            if (kb.escapeKey.wasPressedThisFrame || _captured && !locked) Capture(false);
            else if (!paused && !locked && mouse != null && mouse.leftButton.wasPressedThisFrame) Capture(true);
            _captured = locked && !_pauseMenu.activeSelf;
            if (_captured && _hint.activeSelf) _hint.SetActive(false);

            // Without the lock, dragging still looks around.
            if (!_pauseMenu.activeSelf && mouse != null && Time.unscaledTime > _settled && (_captured || mouse.leftButton.isPressed))
            {
                Vector2 look = Vector2.ClampMagnitude(mouse.delta.ReadValue(), 200f) * LookSensitivity;
                _yaw += look.x;
                _pitch = Mathf.Clamp(_pitch - look.y, -85f, 85f);
            }

            float x = Axis(kb.dKey.isPressed || kb.rightArrowKey.isPressed, kb.aKey.isPressed || kb.leftArrowKey.isPressed);
            float z = Axis(kb.wKey.isPressed || kb.upArrowKey.isPressed, kb.sKey.isPressed || kb.downArrowKey.isPressed);
            Vector3 move = _pauseMenu.activeSelf ? Vector3.zero : Quaternion.Euler(0f, _yaw, 0f) * Vector3.ClampMagnitude(new Vector3(x, 0f, z), 1f);
            float speed = _speed * (kb.leftShiftKey.isPressed ? QuietFactor : 1f);
            _body.SimpleMove(move * speed);

            Vector3 feet = _body.transform.position;
            _bob += new Vector2(_body.velocity.x, _body.velocity.z).magnitude * Time.deltaTime;
            float bob = Mathf.Sin(_bob * 1.4f) * _eyeHeight * 0.012f;
            float height = (_ground != null ? _ground(feet) : 0f) + _eyeHeight + bob;
            Vector3 eye = transform.position;
            // Ease over kerbs and trench lips instead of snapping to them.
            float y = Mathf.Abs(eye.y - height) > _eyeHeight * 2f ? height : Mathf.Lerp(eye.y, height, 1f - Mathf.Exp(-14f * Time.deltaTime));
            transform.SetPositionAndRotation(new Vector3(feet.x, y, feet.z), Quaternion.Euler(_pitch, _yaw, 0f));
        }

        private static float Axis(bool plus, bool minus) => (plus ? 1f : 0f) - (minus ? 1f : 0f);

        private void OnDestroy()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }
}
