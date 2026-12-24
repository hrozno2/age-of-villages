using System;
using System.Collections.Generic;

namespace AgeOfVillages.View
{
    /// <summary>The looping ambience beds: a wind per kind of map, the positional loops (a campfire, river water, surf, lava) and the weathers.</summary>
    public enum Bed : byte { WindDesert, WindCanyon, WindPlains, Campfire, River, WindSnow, WindPrairie, Swamp, Shore, LavaField, Rain, Blizzard, Dust, Heat }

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

        static readonly string[] Ids = { "amb.wind.desert", "amb.wind.canyon", "amb.wind.plains", "amb.campfire", "amb.river",
            "amb.wind.snow", "amb.wind.prairie", "amb.swamp", "amb.shore", "amb.lava", "amb.rain", "amb.blizzard", "amb.dust", "amb.heat" };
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
            float seconds = b == Bed.Campfire ? 10f : b == Bed.River ? 11f : b == Bed.LavaField || b == Bed.Rain ? 10f : 14f;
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
                case Bed.WindSnow: Wind(x, rate, seconds, ref rng, 170f, 260f, 1500f, 0.03f); break;
                case Bed.WindPrairie: Wind(x, rate, seconds, ref rng, 210f, 420f, 1600f, 0f); Grass(x, rate, seconds, ref rng, 2600f, 0.1f); break;
                case Bed.Swamp: Wind(x, rate, seconds, ref rng, 130f, 180f, 500f, 0.02f); Crickets(x, rate, ref rng); break;
                case Bed.Shore: Surf(x, rate, seconds, ref rng); break;
                case Bed.LavaField: LavaField(x, rate, ref rng); break;
                case Bed.Rain: Rain(x, rate, ref rng); break;
                case Bed.Blizzard: Wind(x, rate, seconds, ref rng, 380f, 900f, 1050f, 0.07f); Grass(x, rate, seconds, ref rng, 3200f, 0.07f); break;
                case Bed.Dust: Wind(x, rate, seconds, ref rng, 330f, 620f, 2400f, 0.015f); Grass(x, rate, seconds, ref rng, 3600f, 0.12f); break;
                case Bed.Heat: Heat(x, rate, seconds, ref rng); break;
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

        /// <summary>Dry grass, driven snow or grit: high noise that follows the gusts.</summary>
        static void Grass(float[] x, int rate, float seconds, ref Rng rng, float hz, float gain)
        {
            var bp = Svf.Of(hz, 0.6f, rate);
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate;
                float gust = 0.5f + 0.3f * (float)Math.Sin(TwoPi * 2f * t / seconds) + 0.2f * (float)Math.Sin(TwoPi * 7f * t / seconds + 2f);
                bp.Run(rng.Next());
                x[i] += bp.Bp * gain * gust * gust;
            }
        }

        /// <summary>A night swamp's insects: three far-off callers, each with its own pitch and pace, soft; and water dripping.</summary>
        static void Crickets(float[] x, int rate, ref Rng rng)
        {
            float[] hz = { 2650f, 3050f, 3380f }, every = { 0.83f, 1.21f, 1.67f }, level = { 0.05f, 0.04f, 0.03f };
            for (int c = 0; c < hz.Length; c++)
                for (float at = 0.2f * c; at < x.Length / (float)rate - 0.4f; at += every[c] * rng.Range(0.85f, 1.2f))
                    for (int p = 0; p < 4; p++)
                    {
                        int a = (int)((at + p * 0.045f) * rate), n = (int)(0.034f * rate);
                        for (int i = 0; i < n && a + i < x.Length; i++) x[a + i] += (float)(Math.Sin(TwoPi * hz[c] * i / rate) * Math.Pow(Math.Sin(Math.PI * i / n), 2)) * level[c];
                    }
            Bubbles(x, rate, ref rng, 0.7f, 420f, 900f, 0.1f);
        }

        static void Bubbles(float[] x, int rate, ref Rng rng, float perSecond, float low, float high, float gain)
        {
            int count = (int)(x.Length / (float)rate * perSecond);
            for (int b = 0; b < count; b++)
            {
                int n = (int)(rng.Range(0.03f, 0.08f) * rate), at = (int)(rng.Unit() * (x.Length - n));
                float f = rng.Range(low, high), g = gain * rng.Range(0.3f, 1f), phase = 0f;
                for (int i = 0; i < n; i++)
                {
                    float u = i / (float)n;
                    phase += TwoPi * f * (1f + 0.7f * u) / rate;
                    x[at + i] += (float)Math.Sin(phase) * (float)Math.Sin(Math.PI * u) * g;
                }
            }
        }

        /// <summary>Surf: two waves a loop, each gathering, breaking and drawing back over the shingle.</summary>
        static void Surf(float[] x, int rate, float seconds, ref Rng rng)
        {
            float lp = 0f, lp2 = 0f, period = seconds / 2f;
            var hiss = Svf.Of(2200f, 0.5f, rate);
            for (int i = 0; i < x.Length; i++)
            {
                float u = (i / (float)rate % period) / period, w = rng.Next();
                // 0 at the turn of the loop, so the seam falls in the quiet between two waves.
                float wave = u < 0.4f ? (float)Math.Pow(Math.Sin(Math.PI * 0.5 * u / 0.4), 2) : (float)Math.Pow(Math.Cos(Math.PI * 0.5 * (u - 0.4) / 0.6), 2);
                float back = Dsp.Bump(u - 0.4f, 0.55f);
                lp += (w - lp) * Dsp.Lp(260f + 600f * wave, rate); lp2 += (lp - lp2) * Dsp.Lp(900f, rate);
                hiss.Run(w);
                x[i] = lp2 * (0.35f + 1.1f * wave) + hiss.Bp * (0.05f * wave + 0.09f * back);
            }
        }

        /// <summary>A lava field: a deep rumble, slow heavy bubbles, a little crackle where it cools.</summary>
        static void LavaField(float[] x, int rate, ref Rng rng)
        {
            float lp = 0f, lp2 = 0f;
            var crackle = OnePole.Of(2400f, rate);
            for (int i = 0; i < x.Length; i++)
            {
                lp += (rng.Next() - lp) * Dsp.Lp(190f, rate); lp2 += (lp - lp2) * Dsp.Lp(150f, rate);
                x[i] = lp2 * 3f + crackle.Low(rng.Unit() > 0.9992f ? rng.Next() : 0f) * 1.2f;
            }
            Bubbles(x, rate, ref rng, 2.4f, 85f, 190f, 0.45f);
        }

        /// <summary>Steady rain: a soft wash, and single drops near by.</summary>
        static void Rain(float[] x, int rate, ref Rng rng)
        {
            var wash = Svf.Of(1500f, 0.45f, rate); var soft = OnePole.Of(3200f, rate);
            for (int i = 0; i < x.Length; i++) { wash.Run(rng.Next()); x[i] = soft.Low(wash.Bp) * 0.5f + wash.Lp * 0.12f; }
            Bubbles(x, rate, ref rng, 30f, 900f, 1900f, 0.07f);
        }

        /// <summary>A heat wave: the air hums low, and far-off cicadas swell and fade over it.</summary>
        static void Heat(float[] x, int rate, float seconds, ref Rng rng)
        {
            var hum = Svf.Of(190f, 2.5f, rate); var song = Svf.Of(2900f, 5f, rate);
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate;
                float swell = 0.65f + 0.35f * (float)Math.Sin(TwoPi * 2f * t / seconds), rise = 0.5f + 0.5f * (float)Math.Sin(TwoPi * 3f * t / seconds + 2f);
                hum.Run(rng.Next()); song.Run(rng.Next());
                x[i] = hum.Bp * 1.2f * swell + song.Bp * 0.2f * rise * rise * (0.6f + 0.4f * (float)Math.Sin(TwoPi * 38f * t));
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
