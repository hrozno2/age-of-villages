using System;

namespace AgeOfVillages.View
{
    /// <summary>Every sound the match plays. All are synthesised by <see cref="Synth"/> at load.</summary>
    public enum Sound : byte
    {
        ShotPistol, ShotRifle, ShotShotgun, ShotZap, Melee, Claw,
        TowerShot, TowerGatling, TowerZap, ImpactWood, UnitDown,
        HeroDeath, HeroRespawn, LevelUp,
        AbilityBurst, AbilityHymn, AbilityChain, AbilityStun, AbilityAmbush,
        BuildingPlaced, BuildingFinished, BuildingDestroyed, TowerFell,
        WaveHorn, ThunderbirdCry, Thunder, HighNoonBell, Sundown, UiClick,
        Wind, Music,
        // wiring
        TrainWhistle, TrainRumble, WinSting, LoseSting, ChatBlip,
    }

    /// <summary>Peak, RMS and length of a generated clip (mono samples).</summary>
    public struct ClipStats
    {
        public float Peak, Rms, Seconds;
        public bool Finite;

        public static ClipStats Of(float[] x, int rate)
        {
            double sum = 0; float peak = 0; bool finite = true;
            for (int i = 0; i < x.Length; i++)
            {
                float v = x[i];
                if (float.IsNaN(v) || float.IsInfinity(v)) { finite = false; continue; }
                float a = Math.Abs(v);
                if (a > peak) peak = a;
                sum += v * (double)v;
            }
            return new ClipStats { Peak = peak, Rms = x.Length > 0 ? (float)Math.Sqrt(sum / x.Length) : 0f, Seconds = x.Length / (float)rate, Finite = finite };
        }
    }

    /// <summary>
    /// Builds every sound from code: filtered noise, damped sines, Karplus-Strong plucks and inharmonic bells. Pure C#
    /// (no UnityEngine), deterministic (seeded noise), so tests can measure the samples. One-shots are normalised to
    /// <see cref="OneShotPeak"/>, the beds to <see cref="BedPeak"/>; loudness in the game is set by the gains in audio.json.
    /// </summary>
    public static class Synth
    {
        public const float OneShotPeak = 0.7f;
        public const float BedPeak = 0.5f;
        const float TwoPi = (float)(Math.PI * 2);

        public static float[] Make(Sound s, int rate)
        {
            float[] x;
            switch (s)
            {
                case Sound.ShotPistol: x = Gunshot(rate, 11, 0.45f, 0.006f, 150f, 0.05f, 4200f, 0.09f, 0f); break;
                case Sound.ShotRifle: x = Gunshot(rate, 12, 0.8f, 0.004f, 95f, 0.07f, 6000f, 0.16f, 0.21f); break;
                case Sound.ShotShotgun: x = Gunshot(rate, 13, 0.6f, 0.012f, 70f, 0.09f, 2600f, 0.12f, 0.17f); break;
                case Sound.ShotZap: x = Zap(rate, 14, 0.35f, 120f, 0f); break;
                case Sound.Melee: x = Thump(rate, 15, 0.22f, 95f, 0.045f, 1600f); break;
                case Sound.Claw: x = Claw(rate, 16); break;
                case Sound.TowerShot: x = Gunshot(rate, 17, 0.9f, 0.005f, 62f, 0.11f, 4500f, 0.2f, 0.26f); break;
                case Sound.TowerGatling: x = Gunshot(rate, 18, 0.16f, 0.003f, 180f, 0.02f, 5000f, 0.03f, 0f); break;
                case Sound.TowerZap: x = Zap(rate, 19, 0.45f, 90f, 0f); break;
                case Sound.ImpactWood: x = Knock(rate, 20, 0.2f, 1f); break;
                case Sound.UnitDown: x = Thud(rate, 21, 0.4f); break;
                case Sound.HeroDeath: x = HeroDeath(rate); break;
                case Sound.HeroRespawn: x = Arpeggio(rate, 22, new[] { 146.83f, 220f, 293.66f }, 0.13f, 1.1f); break;
                case Sound.LevelUp: x = Arpeggio(rate, 23, new[] { 293.66f, 440f }, 0.1f, 0.75f); break;
                case Sound.AbilityBurst: x = Burst(rate); break;
                case Sound.AbilityHymn: x = Hymn(rate); break;
                case Sound.AbilityChain: x = Zap(rate, 24, 0.7f, 110f, 1.6f); break;
                case Sound.AbilityStun: x = Stun(rate); break;
                case Sound.AbilityAmbush: x = Ambush(rate); break;
                case Sound.BuildingPlaced: x = Hammer(rate, 25, 2, false); break;
                case Sound.BuildingFinished: x = Hammer(rate, 26, 3, true); break;
                case Sound.BuildingDestroyed: x = Crash(rate, 27, 1.6f, 1f); break;
                case Sound.TowerFell: x = Crash(rate, 28, 2.2f, 1.6f); break;
                case Sound.WaveHorn: x = Horn(rate); break;
                case Sound.ThunderbirdCry: x = Cry(rate); break;
                case Sound.Thunder: x = Thunder(rate); break;
                case Sound.HighNoonBell: x = Bell(rate, 330f, 3f); break;
                case Sound.Sundown: x = SundownSting(rate); break;
                case Sound.UiClick: x = Click(rate); break;
                case Sound.TrainWhistle: x = Whistle(rate); break;
                case Sound.TrainRumble: x = Rumble(rate); break;
                case Sound.WinSting: x = Sting(rate, 140, new[] { 196f, 246.94f, 293.66f, 392f }); break;
                case Sound.LoseSting: x = Sting(rate, 150, new[] { 220f, 174.61f, 146.83f, 110f }); break;
                case Sound.ChatBlip: x = Blip(rate); break;
                case Sound.Wind: return Normalize(Wind(rate, 12f), BedPeak);
                case Sound.Music: return Normalize(Music(rate), BedPeak);
                default: throw new ArgumentOutOfRangeException(nameof(s));
            }
            Fade(x, rate, 0.001f, 0.012f);
            return Normalize(x, OneShotPeak);
        }

        public static bool IsBed(Sound s) { return s == Sound.Wind || s == Sound.Music; }

        // ---------------- Primitives ----------------

        /// <summary>Xorshift noise in -1..1, the same for the same seed.</summary>
        struct Rng
        {
            uint s;
            public Rng(int seed) { s = (uint)seed * 2654435761u + 0x9E3779B9u; if (s == 0) s = 1; }
            public float Next()
            {
                s ^= s << 13; s ^= s >> 17; s ^= s << 5;
                return (s & 0xFFFFFF) / (float)0x7FFFFF - 1f;
            }
            public float Unit() { return (Next() + 1f) * 0.5f; }
        }

        static float[] Buf(int rate, float seconds) { return new float[Math.Max(1, (int)(rate * seconds))]; }

        /// <summary>One-pole low-pass coefficient for a cutoff in Hz.</summary>
        static float Lp(float hz, int rate) { return 1f - (float)Math.Exp(-TwoPi * hz / rate); }

        static float Env(float t, float tau) { return (float)Math.Exp(-t / tau); }

        public static float[] Normalize(float[] x, float peak)
        {
            float m = 0f;
            for (int i = 0; i < x.Length; i++) m = Math.Max(m, Math.Abs(x[i]));
            if (m <= 1e-9f) return x;
            float k = peak / m;
            for (int i = 0; i < x.Length; i++) x[i] *= k;
            return x;
        }

        static void Fade(float[] x, int rate, float inSec, float outSec)
        {
            int a = Math.Min(x.Length, (int)(inSec * rate)), b = Math.Min(x.Length, (int)(outSec * rate));
            for (int i = 0; i < a; i++) x[i] *= i / (float)a;
            for (int i = 0; i < b; i++) x[x.Length - 1 - i] *= i / (float)b;
        }

        static void Add(float[] into, float[] what, int at, float gain)
        {
            for (int i = 0; i < what.Length && at + i < into.Length; i++) if (at + i >= 0) into[at + i] += what[i] * gain;
        }

        /// <summary>A plucked string (Karplus-Strong), added into the buffer at a sample offset.</summary>
        static void Pluck(float[] into, int at, int rate, float hz, float seconds, float gain, float damp, ref Rng rng)
        {
            int n = Math.Max(2, (int)(rate / hz));
            var line = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++) { lp += (rng.Next() - lp) * 0.5f; line[i] = lp; }
            int len = (int)(seconds * rate), idx = 0;
            for (int i = 0; i < len && at + i < into.Length; i++)
            {
                int j = (idx + 1) % n;
                float v = line[idx];
                line[idx] = (v + line[j]) * 0.5f * damp;
                idx = j;
                float fade = i > len - 400 ? (len - i) / 400f : 1f;
                if (at + i >= 0) into[at + i] += v * gain * fade;
            }
        }

        // ---------------- Sounds ----------------

        /// <summary>A gunshot: a filtered noise crack, a falling low body, a noise tail, and an optional canyon echo.</summary>
        static float[] Gunshot(int rate, int seed, float dur, float crackTau, float bodyHz, float bodyTau, float cutoff, float tailTau, float echoAt)
        {
            var x = Buf(rate, dur);
            var rng = new Rng(seed);
            float a = Lp(cutoff, rate), b = Lp(cutoff * 0.25f, rate), lp1 = 0f, lp2 = 0f, phase = 0f;
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate;
                float n = rng.Next();
                lp1 += (n - lp1) * a;
                lp2 += (n - lp2) * b;
                float hz = bodyHz * (1f + 1.5f * Env(t, 0.01f));
                phase += TwoPi * hz / rate;
                x[i] = lp1 * 1.0f * Env(t, crackTau) + (float)Math.Sin(phase) * 0.8f * Env(t, bodyTau) + lp2 * 0.5f * Env(t, tailTau);
            }
            if (echoAt > 0f)
            {
                int d = (int)(echoAt * rate);
                var echo = new float[x.Length];
                float e = 0f, k = Lp(1500f, rate);
                for (int i = 0; i + d < x.Length; i++) { e += (x[i] - e) * k; echo[i + d] = e * 0.3f; }
                for (int i = 0; i < x.Length; i++) x[i] += echo[i];
            }
            return x;
        }

        /// <summary>An electric zap: a gated buzz with hissing sparks; sweep raises the buzz over its length.</summary>
        static float[] Zap(int rate, int seed, float dur, float hz, float sweep)
        {
            var x = Buf(rate, dur);
            var rng = new Rng(seed);
            float phase = 0f, hp = 0f, prev = 0f, gate = 1f;
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate, u = t / dur;
                if (i % (rate / 60) == 0) gate = rng.Unit() > 0.3f ? 1f : 0.25f;
                phase += TwoPi * hz * (1f + sweep * u) / rate;
                float buzz = Math.Sign(Math.Sin(phase)) * 0.5f + (float)Math.Sin(phase * 3f) * 0.3f;
                float n = rng.Next();
                hp = 0.9f * (hp + n - prev); prev = n;
                float env = Math.Min(1f, t / 0.004f) * Env(t, dur * 0.35f);
                x[i] = (buzz * 0.55f * gate + hp * 0.6f * (rng.Unit() > 0.7f ? 1f : 0.2f)) * env;
            }
            return x;
        }

        /// <summary>A body blow: a falling low sine with a muffled click.</summary>
        static float[] Thump(int rate, int seed, float dur, float hz, float tau, float cutoff)
        {
            var x = Buf(rate, dur);
            var rng = new Rng(seed);
            float phase = 0f, lp = 0f, a = Lp(cutoff, rate);
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate;
                phase += TwoPi * hz * (0.55f + 0.45f * Env(t, 0.03f)) / rate;
                lp += (rng.Next() - lp) * a;
                x[i] = (float)Math.Sin(phase) * Env(t, tau) + lp * 0.7f * Env(t, 0.012f);
            }
            return x;
        }

        static float[] Claw(int rate, int seed)
        {
            var x = Buf(rate, 0.35f);
            var rng = new Rng(seed);
            float lp = 0f, phase = 0f;
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate;
                float cut = 800f + 2500f * (float)Math.Sin(Math.PI * Math.Min(1f, t / 0.2f));
                lp += (rng.Next() - lp) * Lp(cut, rate);
                phase += TwoPi * 72f / rate;
                float saw = (phase / TwoPi) % 1f * 2f - 1f;
                float growl = saw * (0.6f + 0.4f * (float)Math.Sin(TwoPi * 23f * t));
                x[i] = lp * Env(t, 0.06f) * Math.Min(1f, t / 0.01f) + growl * 0.35f * Env(t, 0.12f);
            }
            return x;
        }

        /// <summary>A wooden knock: a few damped modes and a click.</summary>
        static float[] Knock(int rate, int seed, float dur, float pitch)
        {
            var x = Buf(rate, dur);
            var rng = new Rng(seed);
            float[] f = { 310f, 540f, 890f, 1420f };
            float[] g = { 1f, 0.6f, 0.35f, 0.2f };
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate, v = 0f;
                for (int k = 0; k < f.Length; k++) v += g[k] * (float)Math.Sin(TwoPi * f[k] * pitch * t) * Env(t, 0.05f / (1 + k * 0.5f));
                x[i] = v + rng.Next() * 0.4f * Env(t, 0.003f);
            }
            return x;
        }

        static float[] Thud(int rate, int seed, float dur)
        {
            var x = Buf(rate, dur);
            var rng = new Rng(seed);
            float lp = 0f, a = Lp(600f, rate), phase = 0f;
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate;
                lp += (rng.Next() - lp) * a;
                phase += TwoPi * 60f / rate;
                x[i] = (float)Math.Sin(phase) * Env(t, 0.06f) + lp * 1.2f * Env(t, 0.12f) * Math.Min(1f, t / 0.005f);
            }
            return x;
        }

        static float[] HeroDeath(int rate)
        {
            var x = Buf(rate, 1.3f);
            float phase = 0f;
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate;
                float hz = 392f * (float)Math.Pow(0.5, Math.Min(1.0, t / 0.9)) * (1f + 0.012f * (float)Math.Sin(TwoPi * 5.5f * t));
                phase += TwoPi * hz / rate;
                float tone = (float)(Math.Sin(phase) + 0.4 * Math.Sin(phase * 2) + 0.2 * Math.Sin(phase * 3));
                float env = Math.Min(1f, t / 0.05f) * (t < 0.8f ? 1f : Env(t - 0.8f, 0.15f));
                x[i] = tone * env * 0.6f;
            }
            var thud = Thud(rate, 40, 0.5f);
            Add(x, thud, (int)(0.05f * rate), 0.8f);
            return x;
        }

        static float[] Arpeggio(int rate, int seed, float[] notes, float step, float dur)
        {
            var x = Buf(rate, dur);
            var rng = new Rng(seed);
            for (int n = 0; n < notes.Length; n++)
                Pluck(x, (int)(n * step * rate), rate, notes[n], dur - n * step, 1f, 0.996f, ref rng);
            return x;
        }

        static float[] Burst(int rate)
        {
            var x = Buf(rate, 0.75f);
            for (int k = 0; k < 3; k++) Add(x, Gunshot(rate, 50 + k, 0.4f, 0.006f, 150f + k * 12f, 0.05f, 4200f, 0.08f, 0f), (int)(k * 0.085f * rate), 1f - k * 0.1f);
            return x;
        }

        /// <summary>A soft reed-organ swell on a minor triad.</summary>
        static float[] Hymn(int rate)
        {
            var x = Buf(rate, 1.5f);
            float[] f = { 220f, 261.63f, 329.63f };
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate, v = 0f;
                for (int k = 0; k < f.Length; k++)
                {
                    float p = TwoPi * f[k] * t * (1f + 0.002f * (float)Math.Sin(TwoPi * 4.5f * t + k));
                    v += (float)(Math.Sin(p) + 0.3 * Math.Sin(2 * p) + 0.12 * Math.Sin(3 * p));
                }
                float env = Math.Min(1f, t / 0.3f) * (t < 1.0f ? 1f : Env(t - 1.0f, 0.18f));
                x[i] = v * env;
            }
            return x;
        }

        static float[] Stun(int rate)
        {
            var x = Thump(rate, 60, 1.0f, 70f, 0.08f, 900f);
            float[] f = { 523f, 1307f, 2110f, 2870f };
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate, v = 0f;
                for (int k = 0; k < f.Length; k++) v += (float)Math.Sin(TwoPi * f[k] * t) * Env(t, 0.35f / (1 + k)) / (1 + k);
                x[i] += v * 0.5f;
            }
            return x;
        }

        static float[] Ambush(int rate)
        {
            var x = Buf(rate, 0.6f);
            var rng = new Rng(70);
            float lp = 0f;
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate;
                float cut = 300f + 3000f * (float)Math.Sin(Math.PI * Math.Min(1f, t / 0.35f));
                lp += (rng.Next() - lp) * Lp(cut, rate);
                x[i] = lp * (float)Math.Sin(Math.PI * Math.Min(1f, t / 0.35f)) * 0.9f;
            }
            // The click of a hammer drawn back.
            Add(x, Knock(rate, 71, 0.05f, 4f), (int)(0.38f * rate), 0.6f);
            Add(x, Knock(rate, 72, 0.05f, 5f), (int)(0.45f * rate), 0.5f);
            return x;
        }

        static float[] Hammer(int rate, int seed, int knocks, bool ding)
        {
            var x = Buf(rate, ding ? 1.1f : 0.45f);
            for (int k = 0; k < knocks; k++) Add(x, Knock(rate, seed + k, 0.2f, 1f + 0.06f * k), (int)(k * 0.15f * rate), 1f);
            if (ding) Add(x, Bell(rate, 880f, 0.6f), (int)(knocks * 0.15f * rate), 0.35f);
            return x;
        }

        /// <summary>Timber crashing down: a rumble, a noise roar and splintering cracks.</summary>
        static float[] Crash(int rate, int seed, float dur, float size)
        {
            var x = Buf(rate, dur);
            var rng = new Rng(seed);
            float lp = 0f, a = Lp(700f / size, rate), phase = 0f;
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate;
                lp += (rng.Next() - lp) * a;
                phase += TwoPi * (48f / size) / rate;
                x[i] = lp * 2.2f * Env(t, 0.45f * size) * Math.Min(1f, t / 0.02f) + (float)Math.Sin(phase) * 0.6f * Env(t, 0.35f * size);
            }
            for (int k = 0; k < 7; k++)
                Add(x, Knock(rate, seed * 10 + k, 0.15f, 0.7f + rng.Unit() * 0.8f), (int)(rng.Unit() * 0.6f * dur * rate), 0.5f * (1f - k / 9f));
            return x;
        }

        /// <summary>A brass-like horn call: a filtered saw that rises a fourth.</summary>
        static float[] Horn(int rate)
        {
            var x = Buf(rate, 1.7f);
            float phase = 0f, lp = 0f;
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate;
                float hz = (t < 0.55f ? 146.83f : 196f) * (1f + 0.006f * (float)Math.Sin(TwoPi * 5f * t));
                phase += hz / rate;
                float saw = (phase % 1f) * 2f - 1f;
                float env = Math.Min(1f, t / 0.12f) * (t < 1.3f ? 1f : Env(t - 1.3f, 0.12f));
                lp += (saw - lp) * Lp(500f + 900f * env, rate);
                x[i] = lp * env;
            }
            return x;
        }

        /// <summary>A great bird's screech: a falling, warbling FM tone with breath.</summary>
        static float[] Cry(int rate)
        {
            var x = Buf(rate, 1.1f);
            var rng = new Rng(80);
            float phase = 0f, mod = 0f, lp = 0f;
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate;
                float hz = 1700f - 800f * Math.Min(1f, t / 0.9f) + 60f * (float)Math.Sin(TwoPi * 9f * t);
                mod += TwoPi * hz * 0.5f / rate;
                phase += TwoPi * hz / rate + 0.9f * (float)Math.Sin(mod) * TwoPi * 40f / rate;
                lp += (rng.Next() - lp) * Lp(3000f, rate);
                float env = Math.Min(1f, t / 0.06f) * (t < 0.7f ? 1f : Env(t - 0.7f, 0.12f));
                x[i] = ((float)Math.Sin(phase) * 0.8f + lp * 0.3f) * env;
            }
            return x;
        }

        static float[] Thunder(int rate)
        {
            var x = Buf(rate, 3.2f);
            var rng = new Rng(90);
            float lp = 0f, lp2 = 0f, hp = 0f, prev = 0f, a = Lp(220f, rate), b = Lp(90f, rate), wob = 1f;
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate;
                float n = rng.Next();
                hp = 0.95f * (hp + n - prev); prev = n;
                lp += (n - lp) * a;
                lp2 += (lp - lp2) * b;
                if (i % (rate / 12) == 0) wob = 0.5f + rng.Unit();
                float rumble = (lp * 3f + lp2 * 6f) * wob * Env(t, 1.1f) * Math.Min(1f, t / 0.08f);
                x[i] = hp * 0.7f * Env(t, 0.03f) + rumble;
            }
            return x;
        }

        /// <summary>A bell: inharmonic partials with their own decays.</summary>
        static float[] Bell(int rate, float hz, float dur)
        {
            var x = Buf(rate, dur);
            float[] r = { 0.5f, 1f, 1.19f, 1.56f, 2f, 2.66f, 3.01f };
            float[] g = { 0.5f, 1f, 0.6f, 0.45f, 0.35f, 0.22f, 0.15f };
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate, v = 0f;
                for (int k = 0; k < r.Length; k++) v += g[k] * (float)Math.Sin(TwoPi * hz * r[k] * t) * Env(t, dur * 0.35f / (1 + k * 0.4f));
                x[i] = v * Math.Min(1f, t / 0.002f);
            }
            return x;
        }

        static float[] SundownSting(int rate)
        {
            var x = Buf(rate, 3.6f);
            var rng = new Rng(100);
            float[] notes = { 293.66f, 220f, 174.61f, 146.83f };
            for (int n = 0; n < notes.Length; n++) Pluck(x, (int)(n * 0.45f * rate), rate, notes[n], 3.6f - n * 0.45f, 1f, 0.997f, ref rng);
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate;
                float drone = (float)(Math.Sin(TwoPi * 73.42f * t) + 0.5 * Math.Sin(TwoPi * 110f * t));
                x[i] += drone * 0.25f * Math.Min(1f, t / 0.8f) * Env(Math.Max(0f, t - 2f), 0.5f);
            }
            return x;
        }

        // wiring: a steam whistle, two reedy chords (the second a little lower), breath on top.
        static float[] Whistle(int rate)
        {
            var x = Buf(rate, 1.6f);
            var rng = new Rng(160);
            float[] chord = { 523.25f, 622.25f, 783.99f };
            float lp = 0f;
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate;
                float bend = t < 0.7f ? 1f : 0.94f;
                float env = Math.Min(1f, t / 0.05f) * (t < 0.62f ? 1f : t < 0.72f ? 0.35f : 1f) * (t < 1.35f ? 1f : Env(t - 1.35f, 0.08f));
                float v = 0f;
                for (int k = 0; k < chord.Length; k++) v += (float)Math.Sin(TwoPi * chord[k] * bend * t + 0.3f * Math.Sin(TwoPi * 6f * t));
                lp += (rng.Next() - lp) * Lp(3000f, rate);
                x[i] = (v * 0.3f + lp * 0.35f) * env;
            }
            return x;
        }

        // wiring: a train going by: low rolling noise with a chuff on every beat and the clack of rail joints.
        static float[] Rumble(int rate)
        {
            var x = Buf(rate, 3.2f);
            var rng = new Rng(170);
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate;
                lp += (rng.Next() - lp) * Lp(140f, rate);
                lp2 += (rng.Next() - lp2) * Lp(1400f, rate);
                float chuff = Env(t % 0.36f, 0.06f);
                float clack = Env((t + 0.1f) % 0.8f, 0.012f);
                float swell = (float)Math.Sin(Math.PI * Math.Min(1f, t / 3.2f));
                x[i] = (lp * 3f + lp2 * 0.5f * chuff + rng.Next() * 0.35f * clack) * swell;
            }
            return x;
        }

        // wiring: the end of a match: four plucks rising (a win) or falling (a loss) over a low drone.
        static float[] Sting(int rate, int seed, float[] notes)
        {
            var x = Buf(rate, 3f);
            var rng = new Rng(seed);
            for (int n = 0; n < notes.Length; n++) Pluck(x, (int)(n * 0.32f * rate), rate, notes[n], 3f - n * 0.32f, 1f, 0.997f, ref rng);
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate;
                x[i] += (float)Math.Sin(TwoPi * notes[0] * 0.5f * t) * 0.2f * Math.Min(1f, t / 0.5f) * Env(Math.Max(0f, t - 1.8f), 0.4f);
            }
            return x;
        }

        // wiring: a soft two-note tick for a hero's chat line.
        static float[] Blip(int rate)
        {
            var x = Buf(rate, 0.16f);
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate;
                float hz = t < 0.06f ? 880f : 1174.66f;
                x[i] = (float)Math.Sin(TwoPi * hz * t) * Env(t < 0.06f ? t : t - 0.06f, 0.025f);
            }
            return x;
        }

        static float[] Click(int rate)
        {
            var x = Buf(rate, 0.05f);
            var rng = new Rng(110);
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate;
                x[i] = (float)Math.Sin(TwoPi * 1900f * t) * Env(t, 0.006f) + rng.Next() * 0.3f * Env(t, 0.0015f);
            }
            return x;
        }

        /// <summary>A seamless loop of soft wind: noise through a slowly moving low-pass, with gusts.</summary>
        static float[] Wind(int rate, float seconds)
        {
            int loop = (int)(seconds * rate), cross = rate / 2;
            var x = new float[loop + cross];
            var rng = new Rng(120);
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate;
                // Whole cycles over the loop, so the gusts line up when it wraps.
                float gust = 0.55f + 0.25f * (float)Math.Sin(TwoPi * 2f * t / seconds) + 0.2f * (float)Math.Sin(TwoPi * 5f * t / seconds + 1f);
                lp += (rng.Next() - lp) * Lp(250f + 450f * gust, rate);
                lp2 += (lp - lp2) * Lp(900f, rate);
                x[i] = lp2 * gust;
            }
            var y = new float[loop];
            for (int i = 0; i < loop; i++) y[i] = x[i];
            for (int i = 0; i < cross; i++)
            {
                float k = i / (float)cross;
                y[i] = x[i] * k + x[loop + i] * (1f - k);
            }
            return y;
        }

        /// <summary>
        /// A sparse, low-key bed: plucked notes on a slow minor-pentatonic random walk over a plain chord cycle, with
        /// a bass pluck on the bar and an echo. Written from a fixed seed; it loops seamlessly (the tail wraps to the start).
        /// </summary>
        static float[] Music(int rate)
        {
            const float beat = 60f / 72f;
            const int bars = 12;
            float barSec = beat * 4f;
            int loop = (int)(bars * barSec * rate);
            var x = new float[loop + rate * 4];
            var rng = new Rng(130);
            // D minor pentatonic, two octaves.
            float[] scale = { 146.83f, 174.61f, 196f, 220f, 261.63f, 293.66f, 349.23f, 392f, 440f, 523.25f };
            float[] roots = { 73.42f, 73.42f, 65.41f, 73.42f, 110f, 73.42f, 98f, 73.42f, 87.31f, 65.41f, 110f, 73.42f };
            int pos = 5;
            for (int bar = 0; bar < bars; bar++)
            {
                int barAt = (int)(bar * barSec * rate);
                Pluck(x, barAt, rate, roots[bar], barSec * 1.2f, 0.9f, 0.998f, ref rng);
                if (rng.Unit() > 0.5f) Pluck(x, barAt + (int)(2 * beat * rate), rate, roots[bar] * 1.5f, barSec * 0.7f, 0.5f, 0.997f, ref rng);
                for (int e = 0; e < 8; e++)
                {
                    // Sparse: about a third of the eighth notes, fewer on the off-beats.
                    float chance = e % 2 == 0 ? 0.38f : 0.16f;
                    if (rng.Unit() > chance) continue;
                    int stepDir = rng.Unit() > 0.5f ? 1 : -1;
                    if (rng.Unit() > 0.7f) stepDir *= 2;
                    pos = Math.Max(0, Math.Min(scale.Length - 1, pos + stepDir));
                    int at = barAt + (int)(e * beat * 0.5f * rate + rng.Unit() * 0.012f * rate);
                    Pluck(x, at, rate, scale[pos], 1.6f, 0.55f, 0.996f, ref rng);
                }
            }
            // A soft echo, three-eighths of a beat... dotted, slightly darker.
            int d = (int)(beat * 0.75f * rate);
            float lp = 0f, k = Lp(1800f, rate);
            for (int i = d; i < x.Length; i++) { lp += (x[i - d] - lp) * k; x[i] += lp * 0.28f; }
            var y = new float[loop];
            for (int i = 0; i < x.Length; i++) y[i % loop] += x[i];
            return y;
        }
    }
}
