using System.Collections.Generic;
using UnityEngine;

namespace ForestEscape
{
    /// <summary>
    /// All sounds are synthesized at startup, so the game has audio without any sound assets.
    /// To use real sounds later, drop AudioClips into the overrides list with the same ids.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager I { get; private set; }

        [System.Serializable]
        public class ClipOverride { public string id; public AudioClip clip; }
        [Tooltip("Optional: replace a generated sound (ids: click, pickup, chime, wrong, success, gate, notify, step, whoosh, hurt, music, ambience)")]
        public List<ClipOverride> overrides = new List<ClipOverride>();

        const int SR = 22050;
        readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        AudioSource _sfx, _music, _amb;
        System.Random _rng = new System.Random(7);

        void Awake()
        {
            I = this;
            _sfx = gameObject.AddComponent<AudioSource>();
            _sfx.playOnAwake = false;
            _music = gameObject.AddComponent<AudioSource>();
            _music.loop = true; _music.playOnAwake = false;
            _amb = gameObject.AddComponent<AudioSource>();
            _amb.loop = true; _amb.playOnAwake = false;
            _sfx.ignoreListenerPause = true;

            Build();
            foreach (var o in overrides) if (o != null && o.clip != null && !string.IsNullOrEmpty(o.id)) _clips[o.id] = o.clip;
            RefreshVolumes();
        }

        public void RefreshVolumes()
        {
            if (_sfx == null) return;
            _sfx.volume = SettingsData.Sfx;
            _music.volume = SettingsData.Music * 0.45f;
            _amb.volume = SettingsData.Sfx * 0.55f;
        }

        public void PlaySfx(string id, float volume = 1f, float pitch = 1f)
        {
            if (_sfx == null || !_clips.TryGetValue(id, out var c)) return;
            if (Mathf.Approximately(pitch, 1f)) { _sfx.PlayOneShot(c, volume); return; }
            // pitched one-shot on a temporary source
            var go = new GameObject("sfx_" + id);
            go.transform.SetParent(transform);
            var s = go.AddComponent<AudioSource>();
            s.clip = c; s.pitch = pitch; s.volume = volume * SettingsData.Sfx; s.ignoreListenerPause = true;
            s.Play();
            Destroy(go, c.length / Mathf.Max(0.1f, pitch) + 0.1f);
        }

        public void PlayMusic()
        {
            if (_clips.TryGetValue("music", out var c) && _music.clip != c) { _music.clip = c; _music.Play(); }
            else if (!_music.isPlaying && _music.clip != null) _music.Play();
        }

        public void PlayAmbience()
        {
            if (_clips.TryGetValue("ambience", out var c) && _amb.clip != c) { _amb.clip = c; _amb.Play(); }
            PlayMusic();
        }

        // ------------------------------------------------------------------ synthesis
        float Rand() => (float)_rng.NextDouble() * 2f - 1f;

        static float Bell(float t, float f, float decay)
        {
            float a = Mathf.Min(1f, t * 400f);
            float w = 2f * Mathf.PI * f * t;
            return a * Mathf.Exp(-t * decay) * (Mathf.Sin(w) + 0.45f * Mathf.Sin(w * 2.01f) * Mathf.Exp(-t * 2f) + 0.2f * Mathf.Sin(w * 3.02f) * Mathf.Exp(-t * 4f));
        }

        AudioClip Clip(string id, float[] d)
        {
            float peak = 0.0001f;
            for (int i = 0; i < d.Length; i++) peak = Mathf.Max(peak, Mathf.Abs(d[i]));
            float g = 0.85f / peak;
            for (int i = 0; i < d.Length; i++) d[i] *= g;
            var c = AudioClip.Create(id, d.Length, 1, SR, false);
            c.SetData(d, 0);
            _clips[id] = c;
            return c;
        }

        void Build()
        {
            float[] d;
            int n;

            // click
            n = (int)(0.06f * SR); d = new float[n];
            for (int i = 0; i < n; i++) { float t = i / (float)SR; d[i] = Mathf.Sin(2 * Mathf.PI * 1800 * t) * Mathf.Exp(-t * 70f); }
            Clip("click", d);

            // chime (base tone, pitched per guardian)
            n = (int)(1.6f * SR); d = new float[n];
            for (int i = 0; i < n; i++) { float t = i / (float)SR; d[i] = Bell(t, 660f, 2.6f) + 0.3f * Bell(t, 990f, 3.5f); }
            Clip("chime", d);

            // pickup: rising sparkle arpeggio
            n = (int)(0.9f * SR); d = new float[n];
            float[] notes = { 1046.5f, 1318.5f, 1568f, 2093f };
            for (int k = 0; k < notes.Length; k++)
            {
                int off = (int)(k * 0.07f * SR);
                for (int i = off; i < n; i++) { float t = (i - off) / (float)SR; d[i] += 0.6f * Bell(t, notes[k], 6f); }
            }
            Clip("pickup", d);

            // notify: two soft notes
            n = (int)(0.6f * SR); d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR;
                d[i] = 0.5f * Bell(t, 784f, 7f) + (t > 0.12f ? 0.5f * Bell(t - 0.12f, 1175f, 7f) : 0f);
            }
            Clip("notify", d);

            // wrong: low dissonant buzz
            n = (int)(0.7f * SR); d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR;
                float saw1 = 2f * ((t * 98f) % 1f) - 1f, saw2 = 2f * ((t * 104f) % 1f) - 1f;
                d[i] = (saw1 + saw2) * 0.5f * Mathf.Exp(-t * 4f) * Mathf.Min(1f, t * 200f);
            }
            LowPass(d, 0.15f);
            Clip("wrong", d);

            // hurt: thump
            n = (int)(0.4f * SR); d = new float[n];
            for (int i = 0; i < n; i++) { float t = i / (float)SR; d[i] = Mathf.Sin(2 * Mathf.PI * (90f - 60f * t) * t) * Mathf.Exp(-t * 9f) + 0.3f * Rand() * Mathf.Exp(-t * 30f); }
            Clip("hurt", d);

            // step: short crunchy noise
            n = (int)(0.14f * SR); d = new float[n];
            for (int i = 0; i < n; i++) { float t = i / (float)SR; d[i] = Rand() * Mathf.Exp(-t * 38f) * Mathf.Min(1f, t * 600f); }
            LowPass(d, 0.25f);
            Clip("step", d);

            // whoosh: noise swell
            n = (int)(1.3f * SR); d = new float[n];
            for (int i = 0; i < n; i++) { float t = i / (float)SR; d[i] = Rand() * Mathf.Sin(Mathf.PI * t / 1.3f); }
            LowPass(d, 0.08f);
            Clip("whoosh", d);

            // gate: deep rumble + rising magic tone
            n = (int)(2.8f * SR); d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR;
                float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 2.8f));
                d[i] = Rand() * env * 0.8f;
            }
            LowPass(d, 0.03f);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR;
                float f = 220f + 440f * (t / 2.8f);
                d[i] += 0.25f * Mathf.Sin(2 * Mathf.PI * f * t) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 2.8f));
            }
            Clip("gate", d);

            // success: shimmering major arpeggio
            n = (int)(3f * SR); d = new float[n];
            float[] arp = { 523.25f, 659.25f, 783.99f, 1046.5f, 1318.5f, 1568f };
            for (int k = 0; k < arp.Length; k++)
            {
                int off = (int)(k * 0.12f * SR);
                for (int i = off; i < n; i++) { float t = (i - off) / (float)SR; d[i] += 0.5f * Bell(t, arp[k], 1.6f); }
            }
            Clip("success", d);

            BuildAmbience();
            BuildMusic();
        }

        void LowPass(float[] d, float a)
        {
            float y = 0f;
            for (int i = 0; i < d.Length; i++) { y += a * (d[i] - y); d[i] = y; }
        }

        void BuildAmbience()
        {
            int n = 20 * SR;
            var d = new float[n];
            // wind: brown-ish noise with slow swells
            float y = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR;
                y += 0.02f * (Rand() - y);
                float swell = 0.55f + 0.45f * Mathf.Sin(2 * Mathf.PI * t / 20f) * Mathf.Sin(2 * Mathf.PI * t / 6.6f);
                d[i] = y * 2.2f * swell;
            }
            // birds: short chirps at random times
            for (int b = 0; b < 14; b++)
            {
                int start = _rng.Next(0, n - SR);
                float f0 = 2600f + (float)_rng.NextDouble() * 1800f;
                int chirps = 2 + _rng.Next(0, 3);
                for (int c = 0; c < chirps; c++)
                {
                    int off = start + (int)(c * 0.13f * SR);
                    int len = (int)(0.09f * SR);
                    for (int i = 0; i < len && off + i < n; i++)
                    {
                        float t = i / (float)SR;
                        float f = f0 + 1400f * t / 0.09f;
                        d[off + i] += 0.08f * Mathf.Sin(2 * Mathf.PI * f * t) * Mathf.Sin(Mathf.PI * t / 0.09f);
                    }
                }
            }
            // seamless loop crossfade
            int xf = SR / 2;
            for (int i = 0; i < xf; i++) { float k = i / (float)xf; d[i] = d[i] * k + d[n - xf + i] * (1 - k); }
            System.Array.Resize(ref d, n - xf);
            Clip("ambience", d);
        }

        void BuildMusic()
        {
            // slow, mysterious pad: Am - F - C - G, 6 s per chord
            float[][] chords =
            {
                new[] { 220f, 261.63f, 329.63f, 440f },
                new[] { 174.61f, 220f, 261.63f, 349.23f },
                new[] { 130.81f, 196f, 261.63f, 329.63f },
                new[] { 196f, 246.94f, 293.66f, 392f },
            };
            float chordLen = 6f;
            int n = (int)(chordLen * chords.Length * SR);
            var d = new float[n];
            for (int c = 0; c < chords.Length; c++)
            {
                int off = (int)(c * chordLen * SR);
                int len = (int)((chordLen + 1.5f) * SR);
                for (int i = 0; i < len; i++)
                {
                    int idx = (off + i) % n;
                    float t = i / (float)SR;
                    float env = Mathf.Clamp01(t / 2f) * Mathf.Clamp01((chordLen + 1.5f - t) / 2.5f);
                    float s = 0f;
                    foreach (var f in chords[c])
                    {
                        float w = 2 * Mathf.PI * f * t;
                        s += Mathf.Sin(w) + 0.25f * Mathf.Sin(w * 2.003f) + 0.12f * Mathf.Sin(w * 0.5f);
                    }
                    float lfo = 0.85f + 0.15f * Mathf.Sin(2 * Mathf.PI * 0.2f * t + c);
                    d[idx] += s * env * lfo * 0.12f;
                }
            }
            // a few distant bell notes
            float[] bells = { 880f, 1046.5f, 783.99f, 659.25f, 987.77f };
            for (int k = 0; k < 8; k++)
            {
                int off = (int)((1.5f + k * 2.9f) * SR) % n;
                float f = bells[k % bells.Length];
                for (int i = 0; i < 3 * SR; i++) d[(off + i) % n] += 0.12f * Bell(i / (float)SR, f, 1.4f);
            }
            LowPass(d, 0.35f);
            Clip("music", d);
        }
    }
}
