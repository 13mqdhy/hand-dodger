using System.Collections;
using UnityEngine;

namespace HandDodger
{
    public enum Sfx
    {
        Laser, Hit, ExplosionSmall, ExplosionBig, Pickup, ShieldOn, ShieldBreak,
        Nova, NovaReady, Start, PlayerHit, GameOver, Warning
    }

    /// <summary>
    /// Plays all sound. Every effect and the music are synthesised in code at startup, so the
    /// project needs no audio files at all.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        AudioClip[] clips;
        float[] baseVolume;
        AudioSource[] pool;
        int next;
        AudioSource music, shieldHum, engine;
        float musicTarget = 0.30f;
        float shieldTarget;
        float engineTarget;
        bool muted;

        public void Build()
        {
            int count = System.Enum.GetValues(typeof(Sfx)).Length;
            clips = new AudioClip[count];
            baseVolume = new float[count];
            Register(Sfx.Laser, Synth.Laser(), 0.20f);
            Register(Sfx.Hit, Synth.Hit(), 0.32f);
            Register(Sfx.ExplosionSmall, Synth.Explosion(0.50f, 95f, 1.0f), 0.50f);
            Register(Sfx.ExplosionBig, Synth.Explosion(1.00f, 70f, 1.3f), 0.80f);
            Register(Sfx.Pickup, Synth.Pickup(), 0.55f);
            Register(Sfx.ShieldOn, Synth.ShieldOn(), 0.45f);
            Register(Sfx.ShieldBreak, Synth.ShieldBreak(), 0.65f);
            Register(Sfx.Nova, Synth.Nova(), 0.95f);
            Register(Sfx.NovaReady, Synth.NovaReady(), 0.55f);
            Register(Sfx.Start, Synth.Start(), 0.65f);
            Register(Sfx.PlayerHit, Synth.PlayerHit(), 0.90f);
            Register(Sfx.GameOver, Synth.GameOver(), 0.75f);
            Register(Sfx.Warning, Synth.Warning(), 0.55f);

            pool = new AudioSource[14];
            for (int i = 0; i < pool.Length; i++) pool[i] = NewSource("Sfx" + i, false);

            shieldHum = NewSource("ShieldHum", true);
            shieldHum.clip = Synth.ShieldHum();
            shieldHum.volume = 0f;
            shieldHum.Play();

            engine = NewSource("Engine", true);
            engine.clip = Synth.EngineHum();
            engine.volume = 0f;
            engine.Play();

            music = NewSource("Music", true);
            music.volume = 0f;
            StartCoroutine(BuildMusic());
        }

        void Register(Sfx s, float[] data, float volume)
        {
            clips[(int)s] = Synth.ToClip(s.ToString(), data);
            baseVolume[(int)s] = volume;
        }

        AudioSource NewSource(string name, bool loop)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            AudioSource src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = 0f;
            return src;
        }

        IEnumerator BuildMusic()
        {
            float[] data = null;
            yield return StartCoroutine(Synth.MusicAsync(d => data = d));
            if (data == null) yield break;
            music.clip = Synth.ToClip("Music", data);
            music.Play();
        }

        public void Play(Sfx s, float volumeScale = 1f, float pitchVariation = 0.05f)
        {
            if (muted || pool == null) return;
            AudioSource src = pool[next];
            next = (next + 1) % pool.Length;
            src.clip = clips[(int)s];
            src.volume = baseVolume[(int)s] * volumeScale;
            src.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
            src.Play();
        }

        public void SetShieldHum(bool on)
        {
            shieldTarget = on ? 0.22f : 0f;
        }

        /// <summary>0..1 engine intensity (also nudges the music tempo up as the game speeds up).</summary>
        public void SetIntensity(float engine01, float difficulty01)
        {
            engineTarget = engine01 * 0.16f;
            if (music != null) music.pitch = 1f + 0.10f * difficulty01;
            if (engine != null) engine.pitch = 0.85f + 0.5f * engine01;
        }

        public void SetMusicVolume(float v)
        {
            musicTarget = v;
        }

        public void ToggleMute()
        {
            muted = !muted;
            AudioListener.volume = muted ? 0f : 1f;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (music != null) music.volume = Mathf.MoveTowards(music.volume, musicTarget, dt * 0.4f);
            if (shieldHum != null) shieldHum.volume = Mathf.MoveTowards(shieldHum.volume, shieldTarget, dt * 1.5f);
            if (engine != null) engine.volume = Mathf.MoveTowards(engine.volume, engineTarget, dt * 0.3f);
        }
    }

    /// <summary>Tiny software synthesiser: every sound in the game is made from sines, noise and envelopes.</summary>
    public static class Synth
    {
        public const int SR = 44100;
        const float TwoPi = 6.2831853f;
        static readonly System.Random rng = new System.Random(1234);

        static float Noise() { return (float)(rng.NextDouble() * 2.0 - 1.0); }

        public static AudioClip ToClip(string name, float[] data)
        {
            AudioClip c = AudioClip.Create(name, data.Length, 1, SR, false);
            c.SetData(data, 0);
            return c;
        }

        static float Clip(float v) { return Mathf.Clamp(v, -1f, 1f); }

        public static float[] Laser()
        {
            int n = (int)(SR * 0.20f);
            float[] d = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR, k = i / (float)n;
                float f = 1600f * Mathf.Pow(0.14f, k);
                phase += TwoPi * f / SR;
                float s = Mathf.Sin(phase) + 0.45f * Mathf.Sin(phase * 2.01f) + 0.18f * Mathf.Sin(phase * 3.02f);
                float env = (1f - k) * (1f - k) * Mathf.Min(1f, t / 0.003f);
                d[i] = s * env * 0.32f;
            }
            return d;
        }

        public static float[] Hit()
        {
            int n = (int)(SR * 0.16f);
            float[] d = new float[n];
            float phase = 0f, lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float k = i / (float)n;
                phase += TwoPi * Mathf.Lerp(420f, 120f, k) / SR;
                lp += 0.5f * (Noise() - lp);
                float env = Mathf.Exp(-6f * k);
                d[i] = (Mathf.Sin(phase) * 0.5f + lp * 0.7f) * env * 0.7f;
            }
            return d;
        }

        public static float[] Explosion(float seconds, float thumpFreq, float noiseGain)
        {
            int n = (int)(SR * seconds);
            float[] d = new float[n];
            float phase = 0f, lp = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float k = i / (float)n;
                float a = Mathf.Lerp(0.40f, 0.015f, Mathf.Sqrt(k));
                lp += a * (Noise() - lp);
                lp2 += a * (lp - lp2);
                phase += TwoPi * Mathf.Lerp(thumpFreq, 24f, k) / SR;
                float env = Mathf.Exp(-4.2f * k) * Mathf.Min(1f, i / 120f);
                d[i] = Clip((lp2 * 6.5f * noiseGain + Mathf.Sin(phase) * 0.8f) * env);
            }
            return d;
        }

        public static float[] Pickup()
        {
            float[] notes = { 659.25f, 830.61f, 987.77f, 1318.5f };
            float noteLen = 0.07f;
            int n = (int)(SR * (noteLen * notes.Length + 0.25f));
            float[] d = new float[n];
            for (int j = 0; j < notes.Length; j++)
            {
                int start = (int)(SR * noteLen * j);
                int len = (int)(SR * 0.30f);
                for (int i = 0; i < len && start + i < n; i++)
                {
                    float t = i / (float)SR;
                    float env = Mathf.Exp(-t * 9f) * Mathf.Min(1f, t / 0.004f);
                    float s = Mathf.Sin(TwoPi * notes[j] * t) + 0.35f * Mathf.Sin(TwoPi * notes[j] * 2f * t);
                    d[start + i] += s * env * 0.28f;
                }
            }
            return d;
        }

        public static float[] ShieldOn()
        {
            int n = (int)(SR * 0.32f);
            float[] d = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float k = i / (float)n;
                phase += TwoPi * Mathf.Lerp(180f, 820f, k * k) / SR;
                float env = Mathf.Sin(k * Mathf.PI) * 0.9f + 0.1f * (1f - k);
                d[i] = (Mathf.Sin(phase) * 0.6f + Mathf.Sin(phase * 1.5f) * 0.25f) * env * 0.5f;
            }
            return d;
        }

        public static float[] ShieldBreak()
        {
            int n = (int)(SR * 0.55f);
            float[] d = new float[n];
            float phase = 0f, lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float k = i / (float)n;
                phase += TwoPi * Mathf.Lerp(900f, 70f, Mathf.Sqrt(k)) / SR;
                lp += 0.35f * (Noise() - lp);
                float saw = (phase / TwoPi % 1f) * 2f - 1f;
                float env = Mathf.Exp(-3.5f * k);
                d[i] = (saw * 0.35f + lp * 0.6f) * env;
            }
            return d;
        }

        public static float[] Nova()
        {
            float swell = 0.45f;
            int n = (int)(SR * 2.2f);
            float[] d = new float[n];
            float phase = 0f, lp = 0f, lp2 = 0f, phase2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR;
                float s = 0f;
                if (t < swell)
                {
                    float k = t / swell;
                    phase += TwoPi * Mathf.Lerp(70f, 1100f, k * k) / SR;
                    lp += 0.25f * (Noise() - lp);
                    s = (Mathf.Sin(phase) * 0.45f + lp * 0.35f) * k;
                }
                else
                {
                    float k = (t - swell) / (2.2f - swell);
                    float a = Mathf.Lerp(0.35f, 0.01f, Mathf.Sqrt(k));
                    lp += a * (Noise() - lp);
                    lp2 += a * (lp - lp2);
                    phase2 += TwoPi * Mathf.Lerp(62f, 20f, k) / SR;
                    float env = Mathf.Exp(-2.4f * k);
                    s = (lp2 * 8f + Mathf.Sin(phase2) * 0.9f) * env;
                }
                d[i] = Clip(s);
            }
            return d;
        }

        public static float[] NovaReady()
        {
            int n = (int)(SR * 0.55f);
            float[] d = new float[n];
            float[] notes = { 880f, 1318.5f };
            for (int j = 0; j < 2; j++)
            {
                int start = (int)(SR * 0.12f * j);
                for (int i = 0; start + i < n; i++)
                {
                    float t = i / (float)SR;
                    float env = Mathf.Exp(-t * 6f) * Mathf.Min(1f, t / 0.005f);
                    d[start + i] += Mathf.Sin(TwoPi * notes[j] * t) * env * 0.3f;
                }
            }
            return d;
        }

        public static float[] Start()
        {
            float[] notes = { 440f, 554.37f, 659.25f, 880f };
            int n = (int)(SR * 1.1f);
            float[] d = new float[n];
            for (int j = 0; j < notes.Length; j++)
            {
                int start = (int)(SR * 0.09f * j);
                for (int i = 0; start + i < n; i++)
                {
                    float t = i / (float)SR;
                    float env = Mathf.Exp(-t * 4.2f) * Mathf.Min(1f, t / 0.006f);
                    float p = TwoPi * notes[j] * t;
                    d[start + i] += (Mathf.Sin(p) + 0.4f * Mathf.Sin(p * 2f) + 0.2f * Mathf.Sin(p * 3f)) * env * 0.17f;
                }
            }
            return d;
        }

        public static float[] PlayerHit()
        {
            int n = (int)(SR * 0.7f);
            float[] d = new float[n];
            float phase = 0f, lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float k = i / (float)n;
                phase += TwoPi * Mathf.Lerp(320f, 38f, Mathf.Sqrt(k)) / SR;
                lp += 0.30f * (Noise() - lp);
                float env = Mathf.Exp(-3.6f * k) * Mathf.Min(1f, i / 80f);
                float sq = Mathf.Sin(phase) > 0f ? 1f : -1f;
                d[i] = Clip((sq * 0.28f + lp * 0.9f + Mathf.Sin(phase * 0.5f) * 0.6f) * env);
            }
            return d;
        }

        public static float[] GameOver()
        {
            float[] notes = { 392f, 329.63f, 261.63f, 196f };
            int n = (int)(SR * 2.2f);
            float[] d = new float[n];
            for (int j = 0; j < notes.Length; j++)
            {
                int start = (int)(SR * 0.28f * j);
                for (int i = 0; start + i < n; i++)
                {
                    float t = i / (float)SR;
                    float env = Mathf.Exp(-t * 2.3f) * Mathf.Min(1f, t / 0.01f);
                    float p = TwoPi * notes[j] * t;
                    d[start + i] += (Mathf.Sin(p) + 0.5f * Mathf.Sin(p * 2f) + 0.25f * Mathf.Sin(p * 3f)) * env * 0.16f;
                }
            }
            return d;
        }

        public static float[] Warning()
        {
            int n = (int)(SR * 0.62f);
            float[] d = new float[n];
            for (int b = 0; b < 2; b++)
            {
                int start = (int)(SR * 0.28f * b);
                int len = (int)(SR * 0.16f);
                for (int i = 0; i < len && start + i < n; i++)
                {
                    float t = i / (float)SR;
                    float env = Mathf.Min(1f, t / 0.004f) * Mathf.Min(1f, (len - i) / (SR * 0.02f));
                    float sq = Mathf.Sin(TwoPi * 880f * t) > 0f ? 1f : -1f;
                    d[start + i] = (sq * 0.5f + Mathf.Sin(TwoPi * 880f * t) * 0.5f) * env * 0.3f;
                }
            }
            return d;
        }

        // loops: only whole-number frequencies so they repeat seamlessly every second
        public static AudioClip ShieldHum()
        {
            float[] d = new float[SR];
            for (int i = 0; i < SR; i++)
            {
                float t = i / (float)SR;
                float trem = 0.75f + 0.25f * Mathf.Sin(TwoPi * 6f * t);
                d[i] = (0.5f * Mathf.Sin(TwoPi * 110f * t) * trem + 0.25f * Mathf.Sin(TwoPi * 220f * t) + 0.15f * Mathf.Sin(TwoPi * 331f * t)) * 0.7f;
            }
            return ToClip("ShieldHum", d);
        }

        public static AudioClip EngineHum()
        {
            float[] d = new float[SR];
            for (int i = 0; i < SR; i++)
            {
                float t = i / (float)SR;
                d[i] = 0.5f * Mathf.Sin(TwoPi * 55f * t) + 0.35f * Mathf.Sin(TwoPi * 82f * t)
                     + 0.22f * Mathf.Sin(TwoPi * 110f * t) + 0.10f * Mathf.Sin(TwoPi * 165f * t + Mathf.Sin(TwoPi * 3f * t));
                d[i] *= 0.6f;
            }
            return ToClip("EngineHum", d);
        }

        // ------------------------------------------------------------------ music
        /// <summary>
        /// A 19-second synthwave loop in A minor (Am - F - C - G): pad, plucked arpeggio, bass, kick, hats, echo.
        /// Generated one bar per frame so the game never hitches.
        /// </summary>
        public static IEnumerator MusicAsync(System.Action<float[]> done)
        {
            const float bpm = 104f;
            float stepSec = 60f / bpm / 2f;                   // one eighth note
            int stepSamples = Mathf.RoundToInt(stepSec * SR);
            const int stepsPerBar = 8, bars = 8;
            int barSamples = stepSamples * stepsPerBar;
            int N = barSamples * bars;
            float[] buf = new float[N];

            float[][] chords =
            {
                new[] { 220f, 261.63f, 329.63f },   // Am
                new[] { 174.61f, 220f, 261.63f },   // F
                new[] { 261.63f, 329.63f, 392f },   // C
                new[] { 196f, 246.94f, 293.66f },   // G
            };
            float[] roots = { 55f, 43.65f, 65.41f, 49f };
            int[] arp = { 0, 1, 2, 1, 2, 1, 0, 1 };
            bool[] bass = { true, false, false, true, false, false, true, false };

            for (int bar = 0; bar < bars; bar++)
            {
                int c = bar / 2;
                int barStart = bar * barSamples;
                for (int t = 0; t < chords[c].Length; t++)
                    AddPad(buf, barStart, barSamples + stepSamples, chords[c][t], 0.030f);

                for (int s = 0; s < stepsPerBar; s++)
                {
                    int st = barStart + s * stepSamples;
                    AddPluck(buf, st, (int)(stepSamples * 1.8f), chords[c][arp[s]] * 2f, 0.055f);
                    if (s == 4 || s == 7) AddPluck(buf, st, (int)(stepSamples * 1.5f), chords[c][2] * 4f, 0.020f);
                    if (bass[s]) AddBass(buf, st, stepSamples * 2, roots[c], 0.17f);
                    if (s == 0 || s == 4) AddKick(buf, st, 0.30f);
                    if (s % 2 == 1) AddHat(buf, st, 0.040f);
                }
                yield return null;
            }

            // echo (wraps around so the loop stays seamless)
            int delay = stepSamples * 3;
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < N; i++)
                    buf[i] += 0.34f * buf[(i + N - delay) % N];

            float peak = 0.0001f;
            for (int i = 0; i < N; i++) peak = Mathf.Max(peak, Mathf.Abs(buf[i]));
            float scale = 0.85f / peak;
            for (int i = 0; i < N; i++) buf[i] *= scale;
            done(buf);
        }

        static void AddPad(float[] buf, int start, int len, float f, float gain)
        {
            int N = buf.Length;
            float fade = SR * 0.35f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SR;
                float env = Mathf.Min(1f, i / fade) * Mathf.Min(1f, (len - i) / fade);
                float s = Mathf.Sin(TwoPi * f * t) + 0.6f * Mathf.Sin(TwoPi * f * 1.005f * t) + 0.3f * Mathf.Sin(TwoPi * f * 0.5f * t);
                buf[(start + i) % N] += s * env * gain;
            }
        }

        static void AddPluck(float[] buf, int start, int len, float f, float gain)
        {
            int N = buf.Length;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SR;
                float p = TwoPi * f * t;
                float env = Mathf.Exp(-t * 7.5f) * Mathf.Min(1f, t / 0.004f);
                float s = Mathf.Sin(p) + 0.5f * Mathf.Sin(2f * p) + 0.25f * Mathf.Sin(3f * p);
                buf[(start + i) % N] += s * env * gain;
            }
        }

        static void AddBass(float[] buf, int start, int len, float f, float gain)
        {
            int N = buf.Length;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SR;
                float p = TwoPi * f * t;
                float env = Mathf.Exp(-t * 2.8f) * Mathf.Min(1f, t / 0.01f);
                buf[(start + i) % N] += (Mathf.Sin(p) + 0.4f * Mathf.Sin(2f * p) + 0.15f * Mathf.Sin(3f * p)) * env * gain;
            }
        }

        static void AddKick(float[] buf, int start, float gain)
        {
            int N = buf.Length;
            int len = (int)(SR * 0.28f);
            float phase = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SR;
                phase += TwoPi * (45f + 120f * Mathf.Exp(-t * 20f)) / SR;
                buf[(start + i) % N] += Mathf.Sin(phase) * Mathf.Exp(-t * 10f) * gain;
            }
        }

        static void AddHat(float[] buf, int start, float gain)
        {
            int N = buf.Length;
            int len = (int)(SR * 0.05f);
            float prev = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SR;
                float n = Noise();
                float hp = n - prev;
                prev = n;
                buf[(start + i) % N] += hp * Mathf.Exp(-t * 70f) * gain;
            }
        }
    }
}
