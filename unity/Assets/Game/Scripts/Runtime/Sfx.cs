using System.Collections.Generic;
using UnityEngine;

namespace Ashfall
{
    /// <summary>Procedurally synthesized SFX (no audio assets needed). Pooled one-shot sources with pitch variance.</summary>
    public class Sfx : MonoBehaviour
    {
        public static Sfx I { get; private set; }
        const int Rate = 44100;
        readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        readonly List<AudioSource> _src = new List<AudioSource>();
        AudioSource _amb;
        int _next;
        readonly System.Random _pitch = new System.Random(37);
        readonly Dictionary<string, float> _lastPlay = new Dictionary<string, float>();
        bool _muted;
        public bool Muted
        {
            get => _muted;
            set
            {
                _muted = value;
                if (_amb) _amb.mute = value;
                if (value) foreach (var source in _src) source.Stop();
            }
        }

        void Awake()
        {
            I = this;
            gameObject.AddComponent<AudioListener>();
            for (int i = 0; i < 24; i++) { var s = gameObject.AddComponent<AudioSource>(); s.playOnAwake = false; _src.Add(s); }
            var r = new System.Random(1);
            _clips["shot"] = Make(0.18f, (t, n) => n(r) * Env(t, 0.002f, 0.12f) * 0.9f + Sine(t, 120) * Env(t, 0.001f, 0.06f) * 0.6f);
            _clips["mg"] = Make(0.09f, (t, n) => n(r) * Env(t, 0.001f, 0.06f) * 0.7f);
            _clips["shotgun"] = Make(0.26f, (t, n) => Lp(n(r), 0.16f) * Env(t, 0.002f, 0.22f) * 1.5f + Sine(t, 85 * (1 - t * 2f)) * Env(t, 0.001f, 0.1f) * 0.9f);
            _clips["arc"] = Make(0.22f, (t, n) => (Mathf.Sign(Mathf.Sin(t * Mathf.PI * 2 * (880 + Mathf.Sin(t * 140) * 320))) * 0.28f + n(r) * 0.35f) * Env(t, 0.002f, 0.18f));
            _clips["laser"] = Make(0.2f, (t, n) => (Sine(t, 420 + Mathf.Sin(t * 60) * 90) * 0.45f + Sine(t, 840) * 0.2f) * Env(t, 0.005f, 0.16f));
            _clips["hit"] = Make(0.16f, (t, n) => Lp(n(r), 0.25f) * Env(t, 0.001f, 0.1f) + Sine(t, 70 + 40 * (1 - t * 6)) * Env(t, 0.001f, 0.12f) * 0.8f);
            _clips["slash"] = Make(0.22f, (t, n) => n(r) * Env(t, 0.03f, 0.15f) * 0.5f * Mathf.Sin(t * 30));
            _clips["boom"] = Make(1.4f, (t, n) => Lp(n(r), 0.06f) * Env(t, 0.003f, 1.2f) * 2.2f + Sine(t, 45 * (1 - t * 0.4f)) * Env(t, 0.005f, 0.8f) * 1.2f);
            _clips["growl"] = Make(0.7f, (t, n) => Mathf.Sign(Mathf.Sin(t * Mathf.PI * 2 * (70 + Mathf.Sin(t * 20) * 12))) * 0.25f * Env(t, 0.08f, 0.5f) * (0.6f + Lp(n(r), 0.1f)));
            _clips["spit"] = Make(0.35f, (t, n) => Lp(n(r), 0.4f) * Env(t, 0.01f, 0.3f) * 0.6f + Sine(t, 300 - t * 600) * Env(t, 0.01f, 0.2f) * 0.3f);
            _clips["ult"] = Make(1.1f, (t, n) => (Sine(t, 110) + Sine(t, 165) * 0.6f + Sine(t, 220) * 0.4f) * Env(t, 0.01f, 1f) * 0.45f + Lp(n(r), 0.05f) * Env(t, 0.001f, 0.6f) * 0.8f);
            _clips["combo"] = Make(0.5f, (t, n) => (Sine(t, 523) * Gate(t, 0, 0.12f) + Sine(t, 659) * Gate(t, 0.1f, 0.24f) + Sine(t, 784) * Gate(t, 0.22f, 0.5f) + Sine(t, 1046) * Gate(t, 0.22f, 0.5f) * 0.4f) * 0.4f * Env(t, 0.005f, 0.45f));
            // Separate contours for immediate danger and successful evasion, even on small speakers.
            _clips["danger"] = Make(0.38f, (t, n) => Tone(t, 622, 0.095f) + Tone(t - 0.14f, 466, 0.15f));
            _clips["evade"] = Make(0.34f, (t, n) => Tone(t, 659, 0.11f) + Tone(t - 0.08f, 988, 0.16f));
            _clips["ready"] = Make(0.4f, (t, n) => Tone(t, 440, 0.3f) + Tone(t, 660, 0.22f));
            _clips["ui"] = Make(0.07f, (t, n) => Sine(t, 1400 - t * 6000) * Env(t, 0.001f, 0.05f) * 0.35f);
            _clips["win"] = Make(1.6f, (t, n) => (Sine(t, 220) * Gate(t, 0, 0.4f) + Sine(t, 277) * Gate(t, 0.25f, 0.7f) + Sine(t, 330) * Gate(t, 0.5f, 1.6f) + Sine(t, 440) * Gate(t, 0.5f, 1.6f) * 0.5f) * 0.35f * Env(t, 0.01f, 1.5f));
            _clips["lose"] = Make(1.6f, (t, n) => (Sine(t, 196) * Gate(t, 0, 0.5f) + Sine(t, 175) * Gate(t, 0.4f, 0.9f) + Sine(t, 147) * Gate(t, 0.8f, 1.6f)) * 0.35f * Env(t, 0.01f, 1.5f));
            _clips["amb"] = MakeLoop(6f, (t, n) => Lp(n(r), 0.015f) * 0.5f + Sine(t, 40) * 0.05f);

            _amb = gameObject.AddComponent<AudioSource>();
            _amb.clip = _clips["amb"]; _amb.loop = true; _amb.volume = 0.0f; _amb.mute = _muted; _amb.Play();
        }

        public void Ambience(float vol) => _amb.volume = vol;

        public void Play(string name, float vol = 1f, float pitchVar = 0.1f, float minGap = 0.03f)
        {
            if (_muted) return;
            if (!_clips.TryGetValue(name, out var c)) return;
            if (_lastPlay.TryGetValue(name, out var last) && Time.unscaledTime - last < minGap) return;
            _lastPlay[name] = Time.unscaledTime;
            var s = _src[_next]; _next = (_next + 1) % _src.Count;
            // Sound settings must not change the gameplay random sequence.
            s.pitch = 1f + ((float)_pitch.NextDouble() * 2f - 1f) * pitchVar;
            s.PlayOneShot(c, vol);
        }

        delegate float Gen(float t, System.Func<System.Random, float> noise);
        static float _lp;
        static float Lp(float x, float k) { _lp += (x - _lp) * k; return _lp * (1f / Mathf.Sqrt(k)) * 0.5f; }
        static float Tone(float t, float hz, float decay) =>
            t <= 0f ? 0f : (Sine(t, hz) + Sine(t, hz * 2) * 0.16f) * Env(t, 0.006f, decay) * 0.45f;
        static float Sine(float t, float f) => Mathf.Sin(t * f * Mathf.PI * 2);
        static float Env(float t, float a, float d) => t < a ? t / a : Mathf.Exp(-(t - a) / d * 3f);
        static float Gate(float t, float a, float b) => t >= a && t < b ? 1 : 0;

        static float[] MakeSamples(float len, Gen g)
        {
            int n = (int)(len * Rate);
            var data = new float[n];
            _lp = 0;
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(g(i / (float)Rate, rr => (float)(rr.NextDouble() * 2 - 1)), -1, 1);
            return data;
        }

        static AudioClip Make(float len, Gen g)
        {
            var data = MakeSamples(len, g);
            var c = AudioClip.Create("sfx", data.Length, 1, Rate, false);
            c.SetData(data, 0);
            return c;
        }

        static AudioClip MakeLoop(float len, Gen g)
        {
            var d = MakeSamples(len, g);
            int fade = Rate / 2;
            for (int i = 0; i < fade; i++) { float k = i / (float)fade; d[i] = d[i] * k + d[d.Length - fade + i] * (1 - k); }
            System.Array.Resize(ref d, d.Length - fade);
            var o = AudioClip.Create("loop", d.Length, 1, Rate, false); o.SetData(d, 0);
            return o;
        }
    }
}
