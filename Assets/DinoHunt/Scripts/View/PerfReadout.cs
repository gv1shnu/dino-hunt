using System;
using System.Collections;
using DinoHunt.Arena;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DinoHunt.View
{
    /// <summary>F3 shows frame rate and draw calls, and writes them to the log every five seconds.
    /// Started with ?perftour in the web address, or -perftour, it also looks at the fallen base from fixed spots in turn.</summary>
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
            _draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Standard Draw Calls Count");
            _passes = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            _triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
        }

        // x, y, height of the eye and of what it looks at, in metres on the map plan
        private static readonly (string Name, Vector3 Eye, Vector3 At)[] Tour =
        {
            ("camp", new Vector3(6.5f, 44f, 1.65f), new Vector3(40f, 45f, 1.8f)),
            ("hangar", new Vector3(47.5f, 21.5f, 1.65f), new Vector3(66f, 17f, 2f)),
            ("runway", new Vector3(22f, 44.5f, 1.65f), new Vector3(90f, 43f, 1.5f)),
            ("crater", new Vector3(76.5f, 45f, 1.65f), new Vector3(90f, 45f, 0.2f)),
            ("trench", new Vector3(41.5f, 59.6f, 0.2f), new Vector3(50f, 57.3f, 0f)),
            ("beach", new Vector3(24f, 67f, 1.65f), new Vector3(75f, 73f, 1.5f)),
            ("shipwreck", new Vector3(76.8f, 74f, 1.65f), new Vector3(100f, 74f, 1f)),
            ("across the base", new Vector3(6f, 6f, 1.65f), new Vector3(120f, 55f, 1f)),
        };

        private string _place = "";

        private IEnumerator Start()
        {
            if (!Application.absoluteURL.Contains("?perftour") && Array.IndexOf(Environment.GetCommandLineArgs(), "-perftour") < 0) yield break;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            yield return new WaitForSecondsRealtime(3f);
            var eye = Camera.main.GetComponent<SpectatorCamera>();
            foreach (var spot in Tour)
            {
                Vector3 from = FallenBaseMap.ToWorld(spot.Eye.x, spot.Eye.y, spot.Eye.z);
                eye.HoldView(new Pose(from, Quaternion.LookRotation(FallenBaseMap.ToWorld(spot.At.x, spot.At.y, spot.At.z) - from)));
                yield return new WaitForSecondsRealtime(1f);
                _place = spot.Name + ": ";
                Restart(true);
                yield return new WaitForSecondsRealtime(Window + 0.3f);
            }
            Debug.Log("[DinoHunt] perftour done");
            if (Application.platform != RuntimePlatform.WebGLPlayer) Application.Quit();
        }

        private void Restart(bool show)
        {
            _shown = show;
            _elapsed = _worst = 0f;
            _frames = 0;
            _text = "measuring";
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
                Restart(!_shown);
            if (!_shown) return;

            _elapsed += Time.unscaledDeltaTime;
            _worst = Mathf.Max(_worst, Time.unscaledDeltaTime);
            _frames++;
            if (_elapsed < Window) return;
            _text = _place + $"{_frames / _elapsed:0} fps, slowest frame {_worst * 1000f:0} ms, {_draws.LastValue} draws, {_passes.LastValue} passes, {_triangles.LastValue / 1000} k triangles, " +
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
