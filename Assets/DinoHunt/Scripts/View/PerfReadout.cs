using Unity.Profiling;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DinoHunt.View
{
    /// <summary>F3 shows frame rate and draw calls, and writes them to the log every five seconds.</summary>
    public sealed class PerfReadout : MonoBehaviour
    {
        private const float Window = 5f;
        private ProfilerRecorder _draws, _passes, _triangles;
        private bool _shown;
        private float _elapsed, _worst;
        private int _frames;
        private string _text = "measuring";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create() => DontDestroyOnLoad(new GameObject("PerfReadout").AddComponent<PerfReadout>().gameObject);

        private void OnEnable()
        {
            _draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            _passes = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            _triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
        }

        private void OnDisable()
        {
            _draws.Dispose();
            _passes.Dispose();
            _triangles.Dispose();
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.f3Key.wasPressedThisFrame)
            {
                _shown = !_shown;
                _elapsed = _worst = 0f;
                _frames = 0;
                _text = "measuring";
            }
            if (!_shown) return;

            _elapsed += Time.unscaledDeltaTime;
            _worst = Mathf.Max(_worst, Time.unscaledDeltaTime);
            _frames++;
            if (_elapsed < Window) return;
            _text = $"{_frames / _elapsed:0} fps, slowest frame {_worst * 1000f:0} ms, {_draws.LastValue} draws, {_passes.LastValue} passes, {_triangles.LastValue / 1000} k triangles, " +
                    $"{Screen.width}x{Screen.height}, {QualitySettings.names[QualitySettings.GetQualityLevel()]}";
            Debug.Log("[DinoHunt] " + _text);
            _elapsed = _worst = 0f;
            _frames = 0;
        }

        private void OnGUI()
        {
            if (!_shown) return;
            GuiScale.Apply();
            GUI.Label(new Rect(12f, 8f, 900f, 24f), _text);
        }
    }
}
