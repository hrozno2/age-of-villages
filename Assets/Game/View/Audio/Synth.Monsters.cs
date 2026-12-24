using System;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The cries of the core game's two great monsters: rising, striking, dying. The Red Ghost has a camel's rolling
    /// bellow, far too deep, with the wind in it and its dead rider's bones and tack knocking; the Tombstone Flyer a
    /// reptile's hoarse scream and wings of leather. Same rules as the rest of <see cref="Synth"/>.
    /// </summary>
    public static partial class Synth
    {
        /// <summary>
        /// A great beast's voice: from one pitch up to the top (peak: how far through) and down to the last, through a
        /// mouth that opens with it (throat and mouth: its two resonances, in Hz). It breaks into the octave below now
        /// and then and is cut up by a flutter (Hz: slow a camel's gargle, fast a rattle in the throat); air is how much
        /// of it is breath, and how hoarse it is.
        /// </summary>
        static void Bellow(float[] x, float at, float len, int rate, ref Rng rng, float from, float top, float to, float peak,
                           float throat, float mouth, float flutter, float air, float gain)
        {
            int a = (int)(at * rate), n = (int)(len * rate);
            var low = Svf.Of(throat, 2.2f, rate); var high = Svf.Of(mouth, 2f, rate); var tame = OnePole.Of(mouth * 1.8f, rate); var grit = OnePole.Of(450f, rate);
            float phase = 0f, under = 0f, beat = 0f, shake = 0f, want = 0f, broke = 0f;
            for (int i = 0; i < n && a + i < x.Length; i++)
            {
                float t = i / (float)rate, u = i / (float)n;
                float open = u < peak ? (float)Math.Sin(Math.PI * 0.5 * u / peak) : (float)Math.Cos(Math.PI * 0.5 * (u - peak) / (1f - peak));
                if (i % (rate / 60) == 0) want = rng.Next();
                shake += (want - shake) * 0.004f;
                broke += ((want > 0.25f ? 1f : 0f) - broke) * 0.002f;
                if (i % 32 == 0) { low.Set(throat * (0.8f + 0.35f * open), 2.2f, rate); high.Set(mouth * (0.7f + 0.45f * open), 2f, rate); }
                float hz = ((u < peak ? from : to) * (1f - open) + top * open) * (1f + 0.1f * shake + 1.5f * air * grit.Low(rng.Next()));
                phase = Dsp.Wrap(phase + hz / rate); under = Dsp.Wrap(under + 0.5f * hz / rate);
                beat += TwoPi * flutter * (1f + 0.5f * shake) / rate;
                float src = Dsp.Saw(phase, Math.Max(1f, hz) / rate) * 0.6f + Dsp.Saw(under, Math.Max(1f, 0.5f * hz) / rate) * 0.8f * broke + rng.Next() * air;
                low.Run(src); high.Run(src);
                float env = Math.Min(1f, t / 0.05f) * (float)Math.Pow(1f - u, 0.45) * (0.55f + 0.45f * open) * (0.7f + 0.3f * (float)Math.Sin(beat));
                x[a + i] += Dsp.Soft(2.2f * tame.Low(low.Bp + high.Bp)) * env * gain;
            }
        }

        /// <summary>The dead rider's bones and buckles, shaken: a few dry knocks and a clink among them.</summary>
        static void Bones(float[] x, float from, float to, int count, int rate, ref Rng rng, float gain)
        {
            for (int c = 0; c < count; c++)
            {
                float at = from + (to - from) * (c + rng.Unit()) / count, g = gain * rng.Range(0.5f, 1f);
                if (c % 3 == 2) Iron(x, at, rate, rng.Range(1700f, 2300f), 0.04f, g * 0.5f);
                else Add(x, Knock(rate, ref rng, 0.06f, rng.Range(2f, 3.2f)), (int)(at * rate), g);
            }
        }

        static float[] GhostRise(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 3.1f);
            Bellow(x, 0.01f, 2f, rate, ref rng, 66f, 112f * (1f + 0.06f * k), 58f, 0.42f, 420f, 1250f, 10.5f + k, 0.3f, 1f);
            Sweep(x, 0.2f, 1.4f, rate, ref rng, 420f, 860f, 7f, 0.35f);
            Sweep(x, 1.1f, 1.5f, rate, ref rng, 820f, 380f, 7f, 0.35f);
            Bones(x, 1.1f, 2.2f, 7, rate, ref rng, 0.35f);
            Dsp.Reverb(x, rate, 1.3f, 0.45f, 0.3f);
            return x;
        }

        static float[] GhostStrike(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 0.8f);
            Bellow(x, 0.002f, 0.5f, rate, ref rng, 92f, 128f * (1f + 0.07f * k), 70f, 0.3f, 440f, 1300f, 14f, 0.4f, 1f);
            Add(x, Thud(rate, ref rng, 0.5f, 1f + 0.06f * k), (int)(0.13f * rate), 0.6f);
            Bones(x, 0.14f, 0.5f, 3, rate, ref rng, 0.35f);
            return x;
        }

        // It groans, comes down after 0.63 s (as long as its figure takes to fall over), and the wind goes out of it.
        static float[] GhostDie(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 3.2f);
            Bellow(x, 0.01f, 1.7f, rate, ref rng, 98f, 124f * (1f + 0.05f * k), 38f, 0.14f, 420f, 1200f, 9f + k, 0.4f, 1f);
            Add(x, Thud(rate, ref rng, 0.7f, 0.9f), (int)(0.63f * rate), 0.9f);
            Roar(x, 0.6f, 0.9f, rate, ref rng, 420f, 1.6f);
            Bones(x, 0.64f, 1.7f, 9, rate, ref rng, 0.45f);
            Sweep(x, 1.2f, 1.6f, rate, ref rng, 760f, 280f, 7f, 0.45f);
            Dsp.Reverb(x, rate, 1.3f, 0.45f, 0.3f);
            return x;
        }

        /// <summary>One beat of a leather wing: the air it moves, then the skin slapping taut.</summary>
        static void Wing(float[] x, float at, int rate, ref Rng rng, float gain)
        {
            Roar(x, at, 0.34f, rate, ref rng, 260f, 3f * gain);
            Sweep(x, at + 0.13f, 0.12f, rate, ref rng, 1100f, 420f, 0.8f, 0.9f * gain);
        }

        // Its scream is two voices at once, the second far below: what makes it the scream of something big.
        static void Scream(float[] x, float at, float len, int rate, ref Rng rng, float from, float top, float to, float peak, float rattle, float gain)
        {
            Bellow(x, at, len, rate, ref rng, from, top, to, peak, 1250f, 2700f, rattle, 0.7f, gain);
            Bellow(x, at, len, rate, ref rng, from * 0.25f, top * 0.25f, to * 0.25f, peak, 480f, 1300f, rattle, 0.5f, 0.6f * gain);
        }

        static float[] FlyerRise(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 2.7f);
            Wing(x, 0.01f, rate, ref rng, 0.8f);
            Wing(x, 0.52f, rate, ref rng, 0.8f);
            Scream(x, 0.72f, 1.35f, rate, ref rng, 400f, 800f * (1f + 0.06f * k), 280f, 0.35f, 27f + 2f * k, 1f);
            Wing(x, 1.9f, rate, ref rng, 0.5f);
            Dsp.Reverb(x, rate, 1.3f, 0.45f, 0.3f);
            return x;
        }

        static float[] FlyerStrike(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 0.5f);
            Scream(x, 0.002f, 0.34f, rate, ref rng, 540f, 720f * (1f + 0.07f * k), 340f, 0.3f, 33f, 0.9f);
            Crack(x, 0.27f, rate, ref rng, 0.7f); // the jaws snap
            Add(x, Knock(rate, ref rng, 0.08f, 1.9f), (int)(0.271f * rate), 0.45f);
            return x;
        }

        // It screams as it drops, hits the ground after 0.55 s (UnitView.CrashTime), and breathes out.
        static float[] FlyerDie(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 2.6f);
            Scream(x, 0.005f, 0.85f, rate, ref rng, 660f, 840f * (1f + 0.06f * k), 200f, 0.12f, 25f, 1f);
            Add(x, Thud(rate, ref rng, 0.6f, 1f), (int)(0.55f * rate), 0.9f);
            Wing(x, 0.55f, rate, ref rng, 0.9f);
            Roar(x, 0.5f, 0.9f, rate, ref rng, 520f, 1.4f);
            Sweep(x, 1.2f, 0.9f, rate, ref rng, 1900f, 800f, 0.8f, 0.3f);
            Dsp.Reverb(x, rate, 1.3f, 0.45f, 0.25f);
            return x;
        }
    }
}
