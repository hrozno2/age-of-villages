using System;

namespace AgeOfVillages.View
{
    /// <summary>The score's instruments (see <see cref="Score"/>).</summary>
    public enum Instrument : byte { Guitar, Banjo, Chug, Bass, Reed, Whistle, Bell, Horn, Drum, Snare, Brush }

    /// <summary>
    /// The band, synthesised: a fingerpicked steel guitar and a banjo (Karplus-Strong strings with a body resonance),
    /// palm-muted chugs, a plucked bass, a harmonica-like reed (detuned band-limited saws and breath through a formant), a
    /// whistled lead with breath and gliding pitch, a church bell, a brass horn, a low drum, a snare and a brush.
    /// Each note is added into a part's buffer. Pure C#, deterministic.
    /// </summary>
    public static class Instruments
    {
        const float TwoPi = Dsp.TwoPi;

        /// <summary>Adds one note: start sample, Hz (ignored by drums), held seconds, velocity 0..1, the previous pitch (for glides).</summary>
        public static void Note(Instrument ins, float[] into, int at, int rate, float hz, float held, float vel, float prevHz, ref Rng rng)
        {
            switch (ins)
            {
                case Instrument.Guitar: Dsp.Pluck(into, at, rate, hz, held + 1.6f, vel, 0.45f + 0.25f * vel, 2.6f, 0.13f, ref rng, 0.5f); break;
                case Instrument.Banjo: Dsp.Pluck(into, at, rate, hz, held + 0.9f, vel, 0.85f, 0.9f, 0.08f, ref rng, 0.35f); break;
                case Instrument.Chug: Dsp.Pluck(into, at, rate, hz, Math.Min(held, 0.25f), vel, 0.25f, 0.14f, 0.2f, ref rng, 0.6f); break;
                case Instrument.Bass: Dsp.Pluck(into, at, rate, hz, held + 0.8f, vel, 0.2f, 1.5f, 0.25f, ref rng, 0.55f); break;
                case Instrument.Reed: Reed(into, at, rate, hz, held, vel, ref rng); break;
                case Instrument.Whistle: Whistle(into, at, rate, hz, held, vel, prevHz, ref rng); break;
                case Instrument.Bell: Dsp.Add(into, Synth.Bell(rate, hz, Math.Max(2.5f, held)), at, vel * 0.5f); break;
                case Instrument.Horn: Horn(into, at, rate, hz, held, vel); break;
                case Instrument.Drum: Drum(into, at, rate, vel, ref rng); break;
                case Instrument.Snare: Snare(into, at, rate, vel, ref rng); break;
                case Instrument.Brush: Brush(into, at, rate, vel, ref rng); break;
            }
        }

        /// <summary>True for instruments that hold a note for its written length (the others ring on by themselves).</summary>
        public static bool Sustains(Instrument ins) { return ins == Instrument.Reed || ins == Instrument.Whistle || ins == Instrument.Horn; }

        static void Reed(float[] x, int at, int rate, float hz, float held, float vel, ref Rng rng)
        {
            float rel = 0.12f, dur = held + rel;
            int n = (int)(dur * rate);
            float p1 = rng.Unit(), p2 = rng.Unit();
            var formant = Svf.Of(1300f, 1.4f, rate);
            var body = OnePole.Of(3200f, rate);
            var breath = Svf.Of(1800f, 1.2f, rate);
            for (int i = 0; i < n; i++)
            {
                int j = at + i;
                if (j < 0) continue;
                if (j >= x.Length) break;
                float t = i / (float)rate;
                float vib = 1f + 0.004f * (float)Math.Sin(TwoPi * 5.2f * t) * Math.Min(1f, t / 0.35f);
                // A little scoop up into the note, as a player bends in.
                float scoop = 1f - 0.012f * Dsp.Env(t, 0.04f);
                float f1 = hz * vib * scoop, f2 = f1 * 1.0035f;
                p1 = Dsp.Wrap(p1 + f1 / rate); p2 = Dsp.Wrap(p2 + f2 / rate);
                breath.Run(rng.Next());
                float src = Dsp.Saw(p1, f1 / rate) * 0.8f + Dsp.Saw(p2, f2 / rate) * 0.65f + breath.Bp * 0.5f;
                formant.Run(src);
                float env = Math.Min(1f, t / 0.07f) * (t < held ? 1f : Dsp.Env(t - held, rel * 0.4f));
                float swell = 0.75f + 0.25f * Math.Min(1f, t / 0.3f);
                x[j] += (body.Low(formant.Bp * 0.8f + src * 0.12f) + breath.Bp * 0.1f) * env * swell * vel * 0.5f;
            }
        }

        static void Whistle(float[] x, int at, int rate, float hz, float held, float vel, float prevHz, ref Rng rng)
        {
            float rel = 0.15f, dur = held + rel;
            int n = (int)(dur * rate);
            float phase = rng.Unit();
            var breath = Svf.Of(hz * 2f, 3f, rate);
            float from = prevHz > 0f && Math.Abs(prevHz / hz - 1f) < 0.5f ? prevHz : hz;
            for (int i = 0; i < n; i++)
            {
                int j = at + i;
                if (j < 0) continue;
                if (j >= x.Length) break;
                float t = i / (float)rate;
                float glide = Dsp.Env(t, 0.03f);
                float vib = 1f + 0.006f * (float)Math.Sin(TwoPi * 5.6f * t) * Math.Min(1f, Math.Max(0f, t - 0.15f) / 0.3f);
                float f = (hz + (from - hz) * glide) * vib;
                phase = Dsp.Wrap(phase + f / rate);
                breath.Run(rng.Next());
                float tone = (float)Math.Sin(TwoPi * phase) + 0.04f * (float)Math.Sin(2f * TwoPi * phase);
                float env = Math.Min(1f, t / 0.04f) * (t < held ? 1f : Dsp.Env(t - held, rel * 0.4f));
                x[j] += (tone + breath.Bp * 0.12f) * env * vel * 0.42f;
            }
        }

        static void Horn(float[] x, int at, int rate, float hz, float held, float vel)
        {
            float rel = 0.15f, dur = held + rel;
            int n = (int)(dur * rate);
            float phase = 0f, lp = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                int j = at + i;
                if (j < 0) continue;
                if (j >= x.Length) break;
                float t = i / (float)rate;
                float f = hz * (1f + 0.004f * (float)Math.Sin(TwoPi * 4.8f * t));
                phase = Dsp.Wrap(phase + f / rate);
                float env = Math.Min(1f, t / 0.05f) * (t < held ? 1f : Dsp.Env(t - held, rel * 0.4f));
                lp += (Dsp.Saw(phase, f / rate) - lp) * Dsp.Lp(300f + 1500f * env * vel, rate);
                lp2 += (lp - lp2) * Dsp.Lp(2400f, rate);
                x[j] += lp2 * env * vel * 0.55f;
            }
        }

        /// <summary>A low frame drum: a falling sine body and a felt-soft click.</summary>
        static void Drum(float[] x, int at, int rate, float vel, ref Rng rng)
        {
            int n = (int)(0.6f * rate);
            float phase = 0f;
            var lp = OnePole.Of(1200f, rate);
            for (int i = 0; i < n; i++)
            {
                int j = at + i;
                if (j < 0) continue;
                if (j >= x.Length) break;
                float t = i / (float)rate;
                phase += TwoPi * (52f + 60f * Dsp.Env(t, 0.03f)) / rate;
                float end = Math.Min(1f, (n - i) / (0.25f * rate)); // rings out to nothing: cut off short it clicked
                x[j] += ((float)Math.Sin(phase) * Dsp.Env(t, 0.22f) + lp.Low(rng.Next()) * 0.4f * Dsp.Env(t, 0.008f)) * vel * 0.9f * end;
            }
        }

        static void Snare(float[] x, int at, int rate, float vel, ref Rng rng)
        {
            int n = (int)(0.25f * rate);
            var bp = Svf.Of(1900f, 0.8f, rate);
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                int j = at + i;
                if (j < 0) continue;
                if (j >= x.Length) break;
                float t = i / (float)rate;
                bp.Run(rng.Next());
                phase += TwoPi * 185f / rate;
                x[j] += (bp.Bp * 0.9f * Dsp.Env(t, 0.06f) + (float)Math.Sin(phase) * 0.4f * Dsp.Env(t, 0.03f)) * vel * 0.5f;
            }
        }

        /// <summary>A brush on a drum skin: soft, short, dark enough not to hiss.</summary>
        static void Brush(float[] x, int at, int rate, float vel, ref Rng rng)
        {
            int n = (int)(0.12f * rate);
            var bp = Svf.Of(3200f, 0.7f, rate);
            for (int i = 0; i < n; i++)
            {
                int j = at + i;
                if (j < 0) continue;
                if (j >= x.Length) break;
                float t = i / (float)rate;
                bp.Run(rng.Next());
                x[j] += bp.Bp * Dsp.Ahr(t, 0.01f, 0.01f, 0.03f) * vel * 0.25f;
            }
        }
    }
}
