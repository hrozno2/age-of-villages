using System;

namespace AgeOfVillages.View
{
    /// <summary>Xorshift noise, the same for the same seed (so every clip is deterministic).</summary>
    public struct Rng
    {
        uint s;
        public Rng(int seed) { s = (uint)seed * 2654435761u + 0x9E3779B9u; if (s == 0) s = 1; }
        /// <summary>-1..1.</summary>
        public float Next()
        {
            s ^= s << 13; s ^= s >> 17; s ^= s << 5;
            return (s & 0xFFFFFF) / (float)0x7FFFFF - 1f;
        }
        /// <summary>0..1.</summary>
        public float Unit() { return (Next() + 1f) * 0.5f; }
        public float Range(float a, float b) { return a + (b - a) * Unit(); }
    }

    /// <summary>One-pole low-pass (and the high-pass left over), by cutoff in Hz.</summary>
    public struct OnePole
    {
        public float A, Z;
        public static OnePole Of(float hz, int rate) { return new OnePole { A = Dsp.Lp(hz, rate) }; }
        public void Set(float hz, int rate) { A = Dsp.Lp(hz, rate); }
        public float Low(float x) { Z += (x - Z) * A; return Z; }
        public float High(float x) { Z += (x - Z) * A; return x - Z; }
    }

    /// <summary>A state-variable filter (Simper's trapezoidal form): stable at any cutoff, low / band / high outputs.</summary>
    public struct Svf
    {
        float g, k, a1, a2, a3, ic1, ic2;
        public float Lp, Bp, Hp;

        public static Svf Of(float hz, float q, int rate) { var f = new Svf(); f.Set(hz, q, rate); return f; }

        public void Set(float hz, float q, int rate)
        {
            hz = Math.Max(10f, Math.Min(hz, rate * 0.45f));
            g = (float)Math.Tan(Math.PI * hz / rate);
            k = 1f / Math.Max(0.05f, q);
            a1 = 1f / (1f + g * (g + k)); a2 = g * a1; a3 = g * a2;
        }

        public void Run(float x)
        {
            float v3 = x - ic2;
            float v1 = a1 * ic1 + a2 * v3;
            float v2 = ic2 + a2 * ic1 + a3 * v3;
            ic1 = 2f * v1 - ic1; ic2 = 2f * v2 - ic2;
            Lp = v2; Bp = v1; Hp = x - k * v1 - v2;
        }
    }

    /// <summary>
    /// The synth toolkit: oscillators, envelopes, a Karplus-Strong string, a small Schroeder reverb, a feedback delay,
    /// DC blocking, fades, loop folding and normalising. Pure C#, no UnityEngine; every clip is made once (at load or
    /// lazily, on a worker thread) and cached, never per frame.
    /// </summary>
    public static class Dsp
    {
        public const float TwoPi = (float)(Math.PI * 2);

        public static float[] Buf(int rate, float seconds) { return new float[Math.Max(1, (int)(rate * seconds))]; }

        /// <summary>One-pole low-pass coefficient for a cutoff in Hz.</summary>
        public static float Lp(float hz, int rate) { return 1f - (float)Math.Exp(-TwoPi * hz / rate); }

        /// <summary>exp(-t / tau).</summary>
        public static float Env(float t, float tau) { return t <= 0f ? 1f : (float)Math.Exp(-t / tau); }

        /// <summary>Attack (linear), hold, then exponential release; 0 before 0.</summary>
        public static float Ahr(float t, float attack, float hold, float release)
        {
            if (t < 0f) return 0f;
            if (t < attack) return t / attack;
            if (t < attack + hold) return 1f;
            return (float)Math.Exp(-(t - attack - hold) / release);
        }

        /// <summary>A half-sine window 0..1..0 over len.</summary>
        public static float Bump(float t, float len) { return t <= 0f || t >= len ? 0f : (float)Math.Sin(Math.PI * t / len); }

        /// <summary>Midi note number to Hz.</summary>
        public static float Hz(float midi) { return 440f * (float)Math.Pow(2.0, (midi - 69f) / 12f); }

        // ---- Oscillators (phase in cycles, 0..1) ----

        static float Blep(float t, float dt)
        {
            if (t < dt) { t /= dt; return t + t - t * t - 1f; }
            if (t > 1f - dt) { t = (t - 1f) / dt; return t * t + t + t + 1f; }
            return 0f;
        }

        /// <summary>A band-limited saw (polyBLEP), -1..1.</summary>
        public static float Saw(float phase, float dt) { return 2f * phase - 1f - Blep(phase, dt); }

        /// <summary>A band-limited pulse of width pw (polyBLEP), about -1..1.</summary>
        public static float Pulse(float phase, float dt, float pw)
        {
            float p2 = phase + pw; if (p2 >= 1f) p2 -= 1f;
            return Saw(phase, dt) - Saw(p2, dt);
        }

        public static float Tri(float phase) { return phase < 0.5f ? 4f * phase - 1f : 3f - 4f * phase; }

        public static float Wrap(float p) { return p - (float)Math.Floor(p); }

        // ---- Buffers ----

        public static void Add(float[] into, float[] what, int at, float gain)
        {
            for (int i = 0; i < what.Length; i++)
            {
                int j = at + i;
                if (j < 0) continue;
                if (j >= into.Length) break;
                into[j] += what[i] * gain;
            }
        }

        public static float[] Normalize(float[] x, float peak)
        {
            float m = 0f;
            for (int i = 0; i < x.Length; i++) m = Math.Max(m, Math.Abs(x[i]));
            if (m <= 1e-9f) return x;
            float k = peak / m;
            for (int i = 0; i < x.Length; i++) x[i] *= k;
            return x;
        }

        public static void Scale(float[] x, float k) { for (int i = 0; i < x.Length; i++) x[i] *= k; }

        /// <summary>Linear fade in and out (seconds), so a one-shot neither starts nor ends with a click.</summary>
        public static void Fade(float[] x, int rate, float inSec, float outSec)
        {
            int a = Math.Min(x.Length, (int)(inSec * rate)), b = Math.Min(x.Length, (int)(outSec * rate));
            for (int i = 0; i < a; i++) x[i] *= i / (float)a;
            for (int i = 0; i < b; i++) x[x.Length - 1 - i] *= i / (float)b;
        }

        /// <summary>A gentle 20 Hz high-pass in place, so no clip carries a DC offset.</summary>
        public static void DcBlock(float[] x, int rate, float hz = 20f)
        {
            float r = 1f - TwoPi * hz / rate, px = 0f, py = 0f;
            for (int i = 0; i < x.Length; i++) { float y = x[i] - px + r * py; px = x[i]; py = y; x[i] = y; }
        }

        /// <summary>Soft saturation (tanh-like) for drive; unity gain for small signals.</summary>
        public static float Soft(float x) { return x / (1f + Math.Abs(x)); }

        /// <summary>
        /// A rendered piece longer than its loop folded onto the loop: the tail past the end is added back at the
        /// start, so the loop plays seamlessly (the sum of repeats of a continuous signal is continuous).
        /// </summary>
        public static float[] Fold(float[] x, int loop)
        {
            var y = new float[loop];
            for (int i = 0; i < x.Length; i++) y[i % loop] += x[i];
            return y;
        }

        /// <summary>The first loop samples of x with the next cross samples faded into the start (for noise beds).</summary>
        public static float[] CrossLoop(float[] x, int loop, int cross)
        {
            var y = new float[loop];
            for (int i = 0; i < loop; i++) y[i] = x[i];
            for (int i = 0; i < cross && loop + i < x.Length; i++)
            {
                // Equal power: the bed's noise is uncorrelated across the seam.
                float k = i / (float)cross;
                y[i] = x[i] * (float)Math.Sin(k * Math.PI * 0.5) + x[loop + i] * (float)Math.Cos(k * Math.PI * 0.5);
            }
            return y;
        }

        // ---- Plucked string ----

        const float StringHighHz = 2200f, StringHighSeconds = 0.55f;

        /// <summary>The one-pole coefficient that takes 60 dB off StringHighHz in the given seconds, acting once per period.</summary>
        static float StringLoss(float hz, int rate, float seconds)
        {
            double g = Math.Pow(0.001, 1.0 / Math.Max(1.0, hz * seconds)), g2 = g * g;
            double a = 1.0 - g2, b = 1.0 - g2 * Math.Cos(TwoPi * StringHighHz / rate);
            return a < 1e-9 ? 0f : (float)Math.Min(0.9, (b - Math.Sqrt(Math.Max(0.0, b * b - a * a))) / a);
        }

        /// <summary>
        /// A plucked string (Karplus-Strong) added into the buffer at a sample offset. bright 0..1 shapes the pick's
        /// noise, decay is the seconds to fall by 60 dB (the same for every pitch), pick 0..0.5 the pick position (a
        /// comb on the excitation), stretch 0..1 more of the next sample in the loop's averaging (darker as it rings).
        /// The averaging alone damps a low string far too little (it acts once per period), which left a metallic buzz
        /// ringing for seconds; a second loss in the loop makes the overtones around <see cref="StringHighHz"/> fall by
        /// 60 dB in about <see cref="StringHighSeconds"/> whatever the pitch.
        /// </summary>
        public static void Pluck(float[] into, int at, int rate, float hz, float seconds, float gain, float bright, float decay, float pick, ref Rng rng, float stretch = 0.5f)
        {
            // The loop averages the oldest sample with the one after it, which shortens the loop by stretch samples.
            float loss = StringLoss(hz, rate, Math.Min(StringHighSeconds * (0.5f + bright), decay));
            float period = rate / hz + stretch - loss / (1f - loss);
            int n = Math.Max(2, (int)period);
            float frac = period - n;
            var line = new float[n + 1];
            var lp = OnePole.Of(400f + 9000f * bright * bright, rate);
            // The string starts as it is pulled, a corner at the pick (so the note itself always leads), plus the pick's scrape.
            float corner = Math.Max(0.05f, Math.Min(0.5f, pick));
            for (int i = 0; i < n; i++)
            {
                float u = i / (float)n;
                line[i] = 0.9f * ((u < corner ? u / corner : (1f - u) / (1f - corner)) * 2f - 1f) + lp.Low(rng.Next()) * (0.15f + 0.45f * bright);
            }
            int pk = (int)(pick * n);
            if (pk > 0) { var copy = (float[])line.Clone(); for (int i = 0; i < n; i++) line[i] = copy[i] - copy[(i + pk) % n] * 0.8f; }
            // Remove the excitation's mean so the string carries no DC.
            float mean = 0f; for (int i = 0; i < n; i++) mean += line[i]; mean /= n;
            float top = 1e-6f; for (int i = 0; i < n; i++) { line[i] -= mean; top = Math.Max(top, Math.Abs(line[i])); }
            // A soft pick pulls less far: the level follows the brightness, the same at every pitch.
            for (int i = 0; i < n; i++) line[i] *= (0.35f + 0.6f * bright) / top;
            float damp = (float)Math.Pow(0.001, 1.0 / Math.Max(1.0, hz * decay));
            // First-order allpass for the fractional part of the period, so high notes stay in tune.
            float c = (1f - frac) / (1f + frac), apX = 0f, apY = 0f;
            int len = (int)(seconds * rate), idx = 0, rel = Math.Min(len, rate / 50);
            float s1 = 1f - stretch, held = 0f;
            for (int i = 0; i < len; i++)
            {
                int j = at + i;
                if (j >= into.Length) break;
                int nx = idx + 1 == n ? 0 : idx + 1;
                float v = line[idx];
                float avg = (v * s1 + line[nx] * stretch) * damp;
                held = avg * (1f - loss) + held * loss;
                float ap = c * held + apX - c * apY; apX = held; apY = ap;
                line[idx] = ap;
                idx = nx;
                float fade = i > len - rel ? (len - i) / (float)rel : 1f;
                if (j >= 0) into[j] += v * gain * fade;
            }
        }

        // ---- Space ----

        /// <summary>A small mono Schroeder reverb (four damped combs, two allpasses) mixed in place (or, keepDry false, replacing the input with the wet signal: a send).</summary>
        public static void Reverb(float[] x, int rate, float size, float damping, float wet, bool keepDry = true)
        {
            float k = rate / 44100f * size;
            int[] combLen = { (int)(1116 * k), (int)(1188 * k), (int)(1277 * k), (int)(1356 * k) };
            int[] apLen = { (int)(556 * k), (int)(441 * k) };
            var combs = new float[4][];
            var cIdx = new int[4];
            var cLp = new float[4];
            for (int c = 0; c < 4; c++) combs[c] = new float[Math.Max(1, combLen[c])];
            var aps = new float[2][];
            var aIdx = new int[2];
            for (int a = 0; a < 2; a++) aps[a] = new float[Math.Max(1, apLen[a])];
            const float fb = 0.8f;
            for (int i = 0; i < x.Length; i++)
            {
                float input = x[i] * 0.25f, sum = 0f;
                for (int c = 0; c < 4; c++)
                {
                    var buf = combs[c];
                    float o = buf[cIdx[c]];
                    cLp[c] = o * (1f - damping) + cLp[c] * damping;
                    buf[cIdx[c]] = input + cLp[c] * fb;
                    if (++cIdx[c] >= buf.Length) cIdx[c] = 0;
                    sum += o;
                }
                for (int a = 0; a < 2; a++)
                {
                    var buf = aps[a];
                    float b = buf[aIdx[a]];
                    float o = -sum + b;
                    buf[aIdx[a]] = sum + b * 0.5f;
                    if (++aIdx[a] >= buf.Length) aIdx[a] = 0;
                    sum = o;
                }
                x[i] = (keepDry ? x[i] : 0f) + sum * wet;
            }
        }

        /// <summary>A feedback delay with a darkening low-pass in the loop, mixed in place.</summary>
        public static void Delay(float[] x, int rate, float seconds, float feedback, float cutoff, float wet)
        {
            int d = Math.Max(1, (int)(seconds * rate));
            var line = new float[d];
            var lp = OnePole.Of(cutoff, rate);
            int idx = 0;
            for (int i = 0; i < x.Length; i++)
            {
                float o = line[idx];
                line[idx] = x[i] + lp.Low(o) * feedback;
                if (++idx >= d) idx = 0;
                x[i] += o * wet;
            }
        }
    }
}
