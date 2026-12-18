using System;
using System.Collections.Generic;

namespace AgeOfVillages.View
{
    /// <summary>The looping ambience beds: a wind per kind of map, and the positional loops (a campfire, river water).</summary>
    public enum Bed : byte { WindDesert, WindCanyon, WindPlains, Campfire, River }

    /// <summary>
    /// Synthesises the ambience loops: each is rendered a little longer than its loop and the overlap faded into the
    /// start (equal power), with every slow modulation a whole number of cycles over the loop, so it wraps seamlessly.
    /// Pure C#, deterministic, normalised to <see cref="BedPeak"/>.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class Beds
    {
        public const float BedPeak = 0.5f;
        const float TwoPi = Dsp.TwoPi;

        static readonly string[] Ids = { "amb.wind.desert", "amb.wind.canyon", "amb.wind.plains", "amb.campfire", "amb.river" };
        public static int Count { get { return Ids.Length; } }
        public static string Id(Bed b) { return Ids[(int)b]; }

        static Dictionary<string, Bed> byId;
        public static bool TryParse(string id, out Bed b)
        {
            if (byId == null)
            {
                var d = new Dictionary<string, Bed>(Ids.Length);
                for (int i = 0; i < Ids.Length; i++) d[Ids[i]] = (Bed)i;
                byId = d;
            }
            b = default;
            return id != null && byId.TryGetValue(id, out b);
        }

        public static float[] Make(Bed b, int rate)
        {
            float seconds = b == Bed.Campfire ? 10f : b == Bed.River ? 11f : 14f;
            int loop = (int)(seconds * rate), cross = rate;
            var x = new float[loop + cross];
            var rng = new Rng(500 + (int)b * 131);
            switch (b)
            {
                case Bed.WindDesert: Wind(x, rate, seconds, ref rng, 260f, 520f, 2800f, 0.05f); break;
                case Bed.WindCanyon: Wind(x, rate, seconds, ref rng, 140f, 300f, 900f, 0.12f); break;
                case Bed.WindPlains: Wind(x, rate, seconds, ref rng, 200f, 360f, 1600f, 0.0f); break;
                case Bed.Campfire: Campfire(x, rate, ref rng); break;
                case Bed.River: River(x, rate, ref rng); break;
            }
            Dsp.DcBlock(x, rate);
            var y = Dsp.CrossLoop(x, loop, cross);
            return Dsp.Normalize(y, BedPeak);
        }

        /// <summary>
        /// Wind: noise through a slowly moving low-pass, gusting; a resonant band (a whistle through rocks or a canyon's
        /// hollow) sweeps with the gusts. Modulations are whole cycles over the loop.
        /// </summary>
        static void Wind(float[] x, int rate, float seconds, ref Rng rng, float low, float span, float whistleHz, float whistle)
        {
            float lp = 0f, lp2 = 0f;
            var band = new Svf();
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate;
                float gust = 0.55f + 0.25f * (float)Math.Sin(TwoPi * 2f * t / seconds) + 0.2f * (float)Math.Sin(TwoPi * 5f * t / seconds + 1f);
                float w = rng.Next();
                lp += (w - lp) * Dsp.Lp(low + span * gust, rate);
                lp2 += (lp - lp2) * Dsp.Lp(900f, rate);
                if (i % 32 == 0) band.Set(whistleHz * (0.8f + 0.4f * gust), 6f, rate);
                band.Run(w);
                x[i] = lp2 * gust + band.Bp * whistle * gust * gust;
            }
        }

        /// <summary>A campfire: a soft low roar, a bed of tiny crackles, and now and then a pop or a log settling.</summary>
        static void Campfire(float[] x, int rate, ref Rng rng)
        {
            float lp = 0f, lp2 = 0f;
            var crackle = OnePole.Of(3000f, rate);
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate;
                float w = rng.Next();
                lp += (w - lp) * Dsp.Lp(240f, rate);
                lp2 += (lp - lp2) * Dsp.Lp(90f, rate);
                float c = rng.Unit() > 0.9985f ? rng.Next() : 0f;
                x[i] = lp * 0.9f + lp2 * 1.6f + crackle.Low(c) * 2.2f;
            }
            for (int p = 0; p < 14; p++)
            {
                int at = (int)(rng.Unit() * (x.Length - rate / 10));
                var pop = OnePole.Of(rng.Range(1200f, 2600f), rate);
                float g = rng.Range(0.2f, 0.5f);
                for (int i = 0; i < rate / 40; i++) x[at + i] += pop.Low(rng.Next()) * g * 3f * Dsp.Env(i / (float)rate, 0.003f);
            }
        }

        /// <summary>River water: a brown-noise rush, a brighter babble, and many small bubbles chirping upward.</summary>
        static void River(float[] x, int rate, ref Rng rng)
        {
            float brown = 0f, lp = 0f;
            var babble = Svf.Of(900f, 0.7f, rate);
            for (int i = 0; i < x.Length; i++)
            {
                float w = rng.Next();
                brown = brown * 0.995f + w * 0.05f;
                lp += (brown - lp) * Dsp.Lp(500f, rate);
                babble.Run(w);
                float t = i / (float)rate;
                float swell = 0.8f + 0.2f * (float)Math.Sin(TwoPi * 3f * t / 11f);
                x[i] = lp * 2.4f + babble.Bp * 0.12f * swell;
            }
            int bubbles = (int)(x.Length / (float)rate * 22f);
            for (int b = 0; b < bubbles; b++)
            {
                int at = (int)(rng.Unit() * (x.Length - rate / 10));
                float f0 = rng.Range(500f, 1400f), len = rng.Range(0.015f, 0.05f), g = rng.Range(0.02f, 0.08f);
                float phase = 0f;
                int n = (int)(len * rate);
                for (int i = 0; i < n; i++)
                {
                    float u = i / (float)n;
                    phase += TwoPi * f0 * (1f + 0.8f * u) / rate;
                    x[at + i] += (float)Math.Sin(phase) * (float)Math.Sin(Math.PI * u) * g;
                }
            }
        }
    }
}
