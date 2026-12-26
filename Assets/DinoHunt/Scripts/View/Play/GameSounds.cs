using System;
using DinoHunt.Core;
using UnityEngine;

namespace DinoHunt.View
{
    public enum Sound
    {
        Rifle, Pistol, FarShot, MagazineOut, MagazineIn, Bolt, Empty, Step, HeavyStep, Roar, Screech, Bite, Hurt,
        Hit, HeadHit, Kill, Radio, PickUp, Delivered, HeartBeat, Wind
    }

    /// <summary>
    /// Every sound of the game, computed when a match starts: noise and tones through a few filters. There
    /// are no recordings. Sounds in the world come from where they happen; the player's own are played plain.
    /// </summary>
    public sealed class GameSounds : MonoBehaviour
    {
        private const int Rate = 24000, Voices = 14;

        // Many sounds at once must stay under full scale, or they crackle.
        private const float Mix = 0.42f;
        private const int OwnVoices = 5; // each with a pitch of its own, so that a step does not bend a roar
        private readonly AudioSource[] _own = new AudioSource[OwnVoices];
        private int _nextOwn;

        private readonly AudioClip[] _clips = new AudioClip[Enum.GetValues(typeof(Sound)).Length];
        private readonly AudioSource[] _voices = new AudioSource[Voices];
        private AudioSource _wind;
        private int _next;

        public static GameSounds Create(Camera camera)
        {
            if (FindAnyObjectByType<AudioListener>() == null) camera.gameObject.AddComponent<AudioListener>();
            var sounds = new GameObject("Sounds").AddComponent<GameSounds>();
            sounds.Build();
            return sounds;
        }

        public void Play(Sound sound, float volume = 1f, float pitch = 1f)
        {
            AudioSource own = _own[_nextOwn];
            _nextOwn = (_nextOwn + 1) % OwnVoices;
            own.pitch = pitch;
            own.PlayOneShot(_clips[(int)sound], volume * Mix);
        }

        /// <summary>From a place in the world. reach = the distance at which it begins to fade, in units.</summary>
        public void PlayAt(Sound sound, Vector3 place, float volume = 1f, float pitch = 1f, float reach = 14f)
        {
            AudioSource v = _voices[_next];
            _next = (_next + 1) % Voices;
            v.transform.position = place;
            v.clip = _clips[(int)sound];
            v.volume = volume * Mix;
            v.pitch = pitch;
            v.minDistance = reach;
            v.Play();
        }

        private void Build()
        {
            foreach (Sound s in Enum.GetValues(typeof(Sound)))
            {
                float[] data = SoundMaker.Make(s, Rate);
                _clips[(int)s] = AudioClip.Create(s.ToString(), data.Length, 1, Rate, false);
                _clips[(int)s].SetData(data, 0);
            }

            for (int i = 0; i < OwnVoices; i++)
            {
                _own[i] = gameObject.AddComponent<AudioSource>();
                _own[i].playOnAwake = false;
            }
            for (int i = 0; i < Voices; i++)
            {
                AudioSource v = _voices[i] = new GameObject("Voice").AddComponent<AudioSource>();
                v.transform.SetParent(transform, false);
                v.playOnAwake = false;
                v.spatialBlend = 1f;
                v.dopplerLevel = 0f;
                v.rolloffMode = AudioRolloffMode.Logarithmic;
                v.maxDistance = 500f;
            }
            _wind = gameObject.AddComponent<AudioSource>();
            _wind.clip = _clips[(int)Sound.Wind];
            _wind.loop = true;
            _wind.volume = 0.16f * Mix;
            _wind.Play();
        }

        private void OnDestroy()
        {
            foreach (AudioClip clip in _clips) if (clip != null) Destroy(clip);
        }
    }

    /// <summary>The arithmetic behind <see cref="GameSounds"/>. The same samples every time.</summary>
    public static class SoundMaker
    {
        private const float Tau = Mathf.PI * 2f;

        public static float[] Make(Sound sound, int rate)
        {
            var rng = new DeterministicRandom(77UL + (ulong)sound);
            float Noise() => rng.NextFloat(-1f, 1f);
            float Fall(float t, float seconds) => t < 0f ? 0f : Mathf.Exp(-t / seconds);
            Low low = new Low(rate), low2 = new Low(rate);
            Band a = new Band(rate), b = new Band(rate), c = new Band(rate), d = new Band(rate);
            float phase = 0f, phase2 = 0f, wobble = 0f;

            switch (sound)
            {
                case Sound.Rifle:
                    return Fill(rate, 0.75f, 0.95f, t =>
                    {
                        phase += Mathf.Lerp(48f, 190f, Fall(t, 0.022f)) / rate;
                        float crack = low.Run(Noise(), 900f + 9000f * Fall(t, 0.03f)) * Fall(t, 0.045f) * 2.4f;
                        float body = Mathf.Sin(Tau * phase) * Fall(t, 0.07f) * 1.5f;
                        float tail = low2.Run(Noise(), 300f + 1100f * Fall(t, 0.12f)) * Fall(t, 0.17f) * 0.9f;
                        return Hard((crack + body + tail) * 1.5f);
                    });
                case Sound.Pistol:
                    return Fill(rate, 0.5f, 0.9f, t =>
                    {
                        phase += Mathf.Lerp(80f, 330f, Fall(t, 0.014f)) / rate;
                        return Hard((low.Run(Noise(), 1500f + 9000f * Fall(t, 0.02f)) * Fall(t, 0.03f) * 2.5f + Mathf.Sin(Tau * phase) * Fall(t, 0.04f) * 1.2f
                                   + low2.Run(Noise(), 900f) * Fall(t, 0.1f) * 0.7f) * 1.4f);
                    });
                case Sound.FarShot:
                    return Fill(rate, 0.9f, 0.85f, t =>
                    {
                        phase += Mathf.Lerp(42f, 120f, Fall(t, 0.03f)) / rate;
                        return Hard((low.Run(Noise(), 500f + 2600f * Fall(t, 0.04f)) * Fall(t, 0.06f) * 2.4f + Mathf.Sin(Tau * phase) * Fall(t, 0.09f)
                                   + low2.Run(Noise(), 420f) * Fall(t - 0.05f, 0.26f) * 1.1f) * 1.3f);
                    });
                case Sound.MagazineOut: return Fill(rate, 0.22f, 0.5f, t => Click(t, 0f, 1700f) + Click(t, 0.05f, 900f) * 0.7f + a.Run(Noise(), 2600f, 2f) * Fall(t, 0.06f) * 0.35f);
                case Sound.MagazineIn: return Fill(rate, 0.24f, 0.6f, t => Click(t, 0f, 650f) * 1.2f + Click(t, 0.035f, 1500f) + low.Run(Noise(), 700f) * Fall(t, 0.03f));
                case Sound.Bolt: return Fill(rate, 0.3f, 0.6f, t => Click(t, 0f, 2100f) + Click(t, 0.11f, 1200f) * 1.3f + a.Run(Noise(), 3100f, 3f) * (t < 0.11f ? 0.25f : 0.5f * Fall(t - 0.11f, 0.03f)));
                case Sound.Empty: return Fill(rate, 0.08f, 0.4f, t => Click(t, 0f, 2500f));
                case Sound.Step: return Fill(rate, 0.16f, 0.5f, t => low.Run(Noise(), 420f) * Fall(t, 0.03f) * 2.2f + a.Run(Noise(), 2300f, 1.2f) * Fall(t - 0.015f, 0.025f) * 0.3f);
                case Sound.HeavyStep:
                    return Fill(rate, 0.45f, 0.9f, t =>
                    {
                        phase += Mathf.Lerp(34f, 78f, Fall(t, 0.05f)) / rate;
                        return Hard(Mathf.Sin(Tau * phase) * Fall(t, 0.1f) * 1.6f + low.Run(Noise(), 260f) * Fall(t, 0.07f) * 1.6f + a.Run(Noise(), 1400f, 1f) * Fall(t - 0.02f, 0.04f) * 0.25f);
                    });

                case Sound.Roar:
                    // A rough throat: a low buzzing voice that sags in pitch, broken up thirty times a second, breath over it,
                    // and three resonances that open as the jaws do.
                    return Fill(rate, 1.7f, 1f, t =>
                    {
                        float open = Mathf.SmoothStep(0f, 1f, t / 0.18f) * (1f - Mathf.SmoothStep(0f, 1f, (t - 1.0f) / 0.7f));
                        wobble = wobble * 0.997f + Noise() * 0.06f;
                        float f = (74f + 78f * Mathf.Exp(-Mathf.Pow((t - 0.28f) / 0.3f, 2f))) * (1f + wobble * 0.16f);
                        phase += f / rate; phase2 += f * 1.51f / rate;
                        float buzz = (Saw(phase) + 0.6f * Saw(phase2)) * (0.62f + 0.38f * Mathf.Sin(Tau * 29f * t + wobble * 5f));
                        float source = buzz + Noise() * (0.35f + 0.35f * open);
                        float throat = a.Run(source, 260f + 330f * open, 3.2f) * 1.5f + b.Run(source, 820f + 520f * open, 4f) * 1.05f + c.Run(source, 2350f + 300f * open, 4f) * 0.5f;
                        return Hard(throat * 2.6f + low.Run(source, 130f) * 1.1f) * open;
                    });
                case Sound.Screech:
                    return Fill(rate, 1.05f, 0.95f, t =>
                    {
                        float open = Mathf.SmoothStep(0f, 1f, t / 0.05f) * (1f - Mathf.SmoothStep(0f, 1f, (t - 0.55f) / 0.5f));
                        wobble = wobble * 0.99f + Noise() * 0.1f;
                        float f = (620f + 980f * Mathf.Exp(-Mathf.Pow((t - 0.22f) / 0.2f, 2f))) * (1f + 0.07f * Mathf.Sin(Tau * 63f * t) + wobble * 0.05f);
                        phase += f / rate; phase2 += f * 0.5f / rate;
                        float source = Saw(phase) * 0.7f + Saw(phase2) * 0.5f + Noise() * 0.5f;
                        return Hard((a.Run(source, 1350f, 2.2f) + b.Run(source, 2900f, 3f) * 0.8f + c.Run(source, 620f, 2f) * 0.5f) * 2.2f) * open;
                    });
                case Sound.Bite:
                    return Fill(rate, 0.5f, 1f, t =>
                    {
                        phase += Mathf.Lerp(40f, 130f, Fall(t, 0.04f)) / rate;
                        float tear = b.Run(Noise(), 900f + 2400f * t, 1.6f) * Fall(Mathf.Abs(t - 0.09f), 0.06f) * 1.6f;
                        float crunch = low.Run(Noise(), 1500f) * (Mathf.Repeat(t * 47f, 1f) < 0.4f ? 1f : 0.3f) * Fall(t - 0.02f, 0.09f) * 1.6f;
                        return Hard(Mathf.Sin(Tau * phase) * Fall(t, 0.09f) * 1.6f + tear + crunch);
                    });
                case Sound.Hurt:
                    return Fill(rate, 0.25f, 0.8f, t => { phase += Mathf.Lerp(60f, 170f, Fall(t, 0.03f)) / rate; return Hard(Mathf.Sin(Tau * phase) * Fall(t, 0.06f) * 1.5f + low.Run(Noise(), 900f) * Fall(t, 0.02f)); });
                case Sound.Hit: return Fill(rate, 0.07f, 0.5f, t => Mathf.Sin(Tau * 1250f * t) * Fall(t, 0.014f) + low.Run(Noise(), 5000f) * Fall(t, 0.006f));
                case Sound.HeadHit: return Fill(rate, 0.22f, 0.55f, t => (Mathf.Sin(Tau * 2350f * t) + 0.6f * Mathf.Sin(Tau * 3710f * t)) * Fall(t, 0.045f));
                case Sound.Kill: return Fill(rate, 0.34f, 0.5f, t => Mathf.Sin(Tau * 880f * t) * Fall(t, 0.06f) + Mathf.Sin(Tau * 1320f * t) * Fall(t - 0.08f, 0.08f));
                case Sound.Radio: return Fill(rate, 0.16f, 0.35f, t => a.Run(Noise(), 1700f, 3f) * (t < 0.12f ? 0.6f : 0.1f) + Mathf.Sin(Tau * 1480f * t) * (t < 0.04f ? 0.5f : 0f));
                case Sound.PickUp: return Fill(rate, 0.3f, 0.5f, t => low.Run(Noise(), 800f) * Fall(t, 0.05f) + Mathf.Sin(Tau * 520f * t) * Fall(t - 0.04f, 0.07f) * 0.6f);
                case Sound.Delivered: return Fill(rate, 0.9f, 0.5f, t => Bell(t, 523f) + Bell(t - 0.11f, 659f) + Bell(t - 0.22f, 784f));
                case Sound.HeartBeat: return Fill(rate, 0.5f, 0.8f, t => Mathf.Sin(Tau * 52f * t) * Fall(t, 0.05f) + Mathf.Sin(Tau * 46f * t) * Fall(t - 0.19f, 0.06f) * 0.8f);
                default: // wind, joined end to start
                {
                    int length = rate * 6, blend = rate;
                    var raw = new float[length + blend];
                    for (int i = 0; i < raw.Length; i++)
                    {
                        float t = i / (float)rate, gust = 0.6f + 0.4f * Mathf.Sin(Tau * t / 6f) * Mathf.Sin(Tau * t / 3f + 1f);
                        raw[i] = low.Run(Noise(), 260f + 240f * gust) * gust + a.Run(Noise(), 480f + 200f * gust, 6f) * 0.25f * gust;
                    }
                    var loop = new float[length];
                    for (int i = 0; i < length; i++)
                        loop[i] = i < blend ? Mathf.Lerp(raw[length + i], raw[i], i / (float)blend) : raw[i];
                    return Level(loop, 0.8f);
                }
            }

            float Click(float t, float at, float pitch) => t < at ? 0f : (Mathf.Sin(Tau * pitch * (t - at)) * 0.7f + Mathf.Sin(Tau * pitch * 2.7f * (t - at)) * 0.4f) * Fall(t - at, 0.012f) + d.Run(Noise(), pitch * 1.6f, 2f) * Fall(t - at, 0.01f);
            float Bell(float t, float pitch) => (Mathf.Sin(Tau * pitch * t) + 0.3f * Mathf.Sin(Tau * pitch * 2f * t)) * Fall(t, 0.2f);
        }

        private static float Hard(float x) => (float)Math.Tanh(x);
        private static float Saw(float phase) => 2f * Mathf.Repeat(phase, 1f) - 1f;

        private static float[] Fill(int rate, float seconds, float level, Func<float, float> at)
        {
            var data = new float[(int)(rate * seconds)];
            int fade = rate / 100;
            for (int i = 0; i < data.Length; i++) data[i] = at(i / (float)rate) * Mathf.Min(1f, (data.Length - 1 - i) / (float)fade);
            return Level(data, level);
        }

        private static float[] Level(float[] data, float level)
        {
            float top = 1e-6f;
            foreach (float x in data) top = Mathf.Max(top, Mathf.Abs(x));
            for (int i = 0; i < data.Length; i++) data[i] *= level / top;
            return data;
        }

        /// <summary>Lets the slow part of a signal through.</summary>
        private sealed class Low
        {
            private readonly float _rate;
            private float _a, _b;
            public Low(float rate) { _rate = rate; }

            public float Run(float x, float cutoff)
            {
                float k = 1f - Mathf.Exp(-Tau * Mathf.Min(cutoff, _rate * 0.45f) / _rate);
                _a += (x - _a) * k;
                return _b += (_a - _b) * k;
            }
        }

        /// <summary>Lets a band round one pitch through, narrower with a higher q.</summary>
        private sealed class Band
        {
            private readonly float _rate;
            private float _low, _band;
            public Band(float rate) { _rate = rate; }

            public float Run(float x, float pitch, float q)
            {
                float f = 2f * Mathf.Sin(Mathf.PI * Mathf.Min(pitch, _rate / 6.5f) / _rate);
                _low += f * _band;
                _band += f * (x - _low - _band / q);
                return _band;
            }
        }
    }
}
