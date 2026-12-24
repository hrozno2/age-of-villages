using System;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The second batch of effects: the hero wells, gates and walls, work at the resource points, alarms, shopping, the
    /// heroes' own abilities, one voice per monster, the map's events, and the wooden interface. Same rules as the rest of
    /// <see cref="Synth"/>: pure code, deterministic, nothing spoken, and everything rings out to nothing at its end.
    /// </summary>
    public static partial class Synth
    {
        static float[] MakeWorld(Sound s, int v, int rate, ref Rng r, float k)
        {
            switch (s)
            {
                case Sound.WellWash: return Wash(rate, ref r, k);
                case Sound.WellBottle: return Bottle(rate, ref r, k);
                case Sound.WellDrink: return Drink(rate, ref r, k);
                case Sound.WellBell: return TownClock(rate, ref r, k);
                case Sound.WellHorse: return Harness(rate, ref r, k);
                case Sound.WellPowder: return Cartridges(rate, ref r, k);
                case Sound.WellWater: return Trickle(rate, ref r, k);
                case Sound.GateBuilt: return Gate(rate, ref r, k);
                case Sound.WallPiece: return Stake(rate, ref r, k);
                case Sound.Breach: return Breach(rate, ref r, k);
                case Sound.Raised: return RaisedUp(rate, ref r, new[] { 659.26f, 880f }, 1.5f, k);
                case Sound.HallTier: return RaisedUp(rate, ref r, new[] { 440f, 554.37f, 659.26f, 880f }, 2.6f, k);
                case Sound.Research: return Paper(rate, ref r, k);
                case Sound.Chop: return Chop(rate, ref r, k);
                case Sound.TreeFall: return TreeFall(rate, ref r, k);
                case Sound.Pick: return Pick(rate, ref r, k);
                case Sound.Harvest: return Scythe(rate, ref r, k);
                case Sound.Shortage: return Barrel(rate, ref r, k);
                case Sound.TowerAlert: return WatchBell(rate, ref r, k);
                case Sound.PowerSpike: return Spike(rate, ref r, v, k);
                case Sound.Purchase: return Till(rate, ref r, v, k);
                case Sound.Crafted: return Anvil(rate, ref r, k);
                case Sound.PathPicked: return Page(rate, ref r, k);
                case Sound.Lasso: return Rope(rate, ref r, k);
                case Sound.Whip: return Whip(rate, ref r, k);
                case Sound.Sabre: return Sabre(rate, ref r, k);
                case Sound.Keg: return Keg(rate, ref r, k);
                case Sound.Surgery: return Surgery(rate, ref r, k);
                case Sound.Coyote: return Growl(rate, ref r, 0.36f, 155f * (1f + 0.08f * k), 900f, 2100f, 31f, 1.9f);
                case Sound.Grizzly: return Growl(rate, ref r, 0.95f, 62f * (1f + 0.07f * k), 340f, 900f, 24f, 0.7f);
                case Sound.LanternEye: return Hiss(rate, ref r, k);
                case Sound.Mudjaw: return Jaws(rate, ref r, k);
                case Sound.Hollowback: return Stomp(rate, ref r, k);
                case Sound.ObjectiveWon: return Call(rate, new[] { 196f, 246.94f, 293.66f, 392f }, 0.22f, 2f, k);
                case Sound.ObjectiveLost: return Call(rate, new[] { 220f, 174.61f, 146.83f }, 0.38f, 2f, k);
                case Sound.TeamCall: return Call(rate, new[] { 293.66f, 392f }, 0.16f, 0.95f, k);
                case Sound.PointTaken: return Flag(rate, ref r, k);
                case Sound.MapWarning: return DrumRoll(rate, ref r, k);
                case Sound.Flood: return Flood(rate, ref r, k);
                case Sound.Rockslide: return Rocks(rate, ref r, k);
                case Sound.Stampede: return Herd(rate, ref r, k);
                case Sound.IceCrack: return Ice(rate, ref r, k);
                case Sound.LavaBurst: return Lava(rate, ref r, k);
                case Sound.MarshLight: return Marsh(rate, ref r, k);
                case Sound.SwitchLever: return Lever(rate, ref r, k);
                case Sound.Drums: return Drums(rate, ref r, k);
                case Sound.ThunderFar: return FarThunder(rate, ref r, k);
                case Sound.GhostRise: return GhostRise(rate, ref r, k);
                case Sound.GhostStrike: return GhostStrike(rate, ref r, k);
                case Sound.GhostDie: return GhostDie(rate, ref r, k);
                case Sound.FlyerRise: return FlyerRise(rate, ref r, k);
                case Sound.FlyerStrike: return FlyerStrike(rate, ref r, k);
                case Sound.FlyerDie: return FlyerDie(rate, ref r, k);
                default: throw new ArgumentOutOfRangeException(nameof(s));
            }
        }

        // ---------------- Pieces the recipes share ----------------

        /// <summary>
        /// Damped partials struck at a moment: iron, glass, brass, a hollow log, by their ratios and ring. A short noise
        /// contact excites resonant filters (one per partial, each a little detuned), so every strike has a real
        /// attack, its own colour and a natural decay rather than clean sine pings.
        /// </summary>
        static void Strike(float[] x, float at, int rate, float hz, float tau, float gain, params float[] ratios)
        {
            var rng = new Rng((int)(hz * 31f) + (int)(at * 9973f) + ratios.Length * 131);
            Resonate(x, at, rate, ref rng, hz, tau, gain, 0.0007f, 7000f, 0.18f, 0f, ratios, null);
        }

        /// <summary>
        /// A noise-excited modal body: a short raised-cosine burst of filtered noise (the contact: burst seconds long,
        /// bright Hz) drives one resonant band-pass per ratio (Q from the ring time, random detune of about 1%), with
        /// the contact itself mixed in by click. beat (Hz) adds the slow beating of a cast bell's split partials.
        /// gains (null: 1/(1+0.8m)) weight the partials; the n-th partial rings tau/(1+0.7n). Fades out over 7 tau.
        /// </summary>
        static void Resonate(float[] x, float at, int rate, ref Rng rng, float hz, float tau, float gain, float burst, float bright,
                             float click, float beat, float[] ratios, float[] gains)
        {
            int a = (int)(at * rate), n = (int)(tau * 7f * rate), nb = Math.Max(4, (int)(burst * rate));
            int m = ratios.Length;
            var bank = new Svf[m]; var scale = new float[m]; var bph = new float[m]; var bhz = new float[m];
            for (int j = 0; j < m; j++)
            {
                float f = Math.Min(hz * ratios[j] * (1f + rng.Range(-0.01f, 0.01f)), rate * 0.42f);
                float q = (float)Math.PI * f * tau / (1f + j * 0.7f);
                bank[j] = Svf.Of(f, Math.Max(0.7f, q), rate);
                float g = gains != null ? gains[j] : 1f / (1f + j * 0.8f);
                scale[j] = g * rate / (TwoPi * f) / (nb * 0.5f);
                bph[j] = rng.Unit() * TwoPi; bhz[j] = beat * rng.Range(0.6f, 1.4f);
            }
            var tone = OnePole.Of(bright, rate); var air = OnePole.Of(1500f, rate);
            for (int i = 0; i < n && a + i < x.Length; i++)
            {
                if (a + i < 0) continue;
                float e = 0f;
                if (i < nb) e = tone.Low(1f + 0.6f * rng.Next()) * 0.5f * (1f - (float)Math.Cos(TwoPi * i / nb));
                float v = 0f, t = i / (float)rate;
                for (int j = 0; j < m; j++)
                {
                    bank[j].Run(e);
                    float b = beat > 0f ? 1f + 0.22f * (float)Math.Sin(TwoPi * bhz[j] * t + bph[j]) : 1f;
                    v += bank[j].Bp * scale[j] * b;
                }
                float c = i < nb * 3 ? air.High(rng.Next()) * click * Env(t, burst + 0.0008f) : 0f;
                x[a + i] += (v + c) * gain * (1f - i / (float)n);
            }
        }

        static void Iron(float[] x, float at, int rate, float hz, float tau, float gain) { Strike(x, at, rate, hz, tau, gain, 1f, 2.32f, 3.85f); }
        static void Glass(float[] x, float at, int rate, float hz, float tau, float gain) { Strike(x, at, rate, hz, tau, gain, 1f, 1.83f); }
        static void Hollow(float[] x, float at, int rate, float hz, float tau, float gain) { Strike(x, at, rate, hz, tau, gain, 1f, 1.74f, 2.87f, 4.5f); }

        /// <summary>Band-passed noise that swells and falls between two pitches: cloth, air, water, sliding wood.</summary>
        static void Sweep(float[] x, float at, float len, int rate, ref Rng rng, float from, float to, float q, float gain)
        {
            int a = (int)(at * rate), n = (int)(len * rate);
            var bp = Svf.Of(from, q, rate);
            for (int i = 0; i < n && a + i < x.Length; i++)
            {
                float u = i / (float)n;
                if (i % 32 == 0) bp.Set(from + (to - from) * u, q, rate);
                bp.Run(rng.Next());
                x[a + i] += bp.Bp * (float)Math.Sin(Math.PI * u) * gain;
            }
        }

        /// <summary>One bubble or drop: a short chirp.</summary>
        static void Chirp(float[] x, float at, float len, int rate, float from, float to, float gain)
        {
            int a = (int)(at * rate), n = (int)(len * rate);
            float phase = 0f;
            for (int i = 0; i < n && a + i < x.Length; i++)
            {
                float u = i / (float)n;
                phase += TwoPi * (from + (to - from) * u) / rate;
                x[a + i] += (float)Math.Sin(phase) * (float)Math.Sin(Math.PI * u) * gain;
            }
        }

        static void Drops(float[] x, float from, float to, int count, int rate, ref Rng rng, float lowHz, float highHz, float gain)
        {
            for (int b = 0; b < count; b++)
            {
                float f = rng.Range(lowHz, highHz);
                Chirp(x, rng.Range(from, to), rng.Range(0.018f, 0.05f), rate, f, f * rng.Range(1.4f, 2f), gain * rng.Range(0.3f, 1f));
            }
        }

        static void Splash(float[] x, float at, int rate, ref Rng rng, float gain)
        {
            int a = (int)(at * rate), n = Math.Min(x.Length - a, (int)(0.9f * rate));
            var bp = Svf.Of(1800f, 0.6f, rate);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                if (i % 32 == 0) bp.Set(600f + 1900f * Env(t, 0.12f), 0.6f, rate);
                bp.Run(rng.Next());
                x[a + i] += (bp.Bp + bp.Lp * 0.4f) * Dsp.Ahr(t, 0.015f, 0.03f, 0.14f) * gain * (1f - i / (float)n);
            }
        }

        /// <summary>Low-passed noise under an envelope: earth, wind, a roar.</summary>
        static void Roar(float[] x, float at, float len, int rate, ref Rng rng, float hz, float gain)
        {
            int a = (int)(at * rate), n = (int)(len * rate);
            float lp = 0f, lp2 = 0f, c = Lp(hz, rate);
            for (int i = 0; i < n && a + i < x.Length; i++)
            {
                lp += (rng.Next() - lp) * c; lp2 += (lp - lp2) * c;
                x[a + i] += lp2 * gain * (float)Math.Sin(Math.PI * i / n);
            }
        }

        // ---------------- The wells ----------------

        /// <summary>The bathhouse: a bucket tipped over, a second splash, and water running off.</summary>
        static float[] Wash(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 1.6f);
            Splash(x, 0.01f, rate, ref rng, 1f);
            Splash(x, 0.42f + 0.05f * k, rate, ref rng, 0.6f);
            Drops(x, 0.15f, 1.5f, 34, rate, ref rng, 500f, 1300f, 0.16f);
            return x;
        }

        /// <summary>The apothecary hands a bottle over: glass on glass, set down on the counter.</summary>
        static float[] Bottle(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 0.8f);
            float f = 1750f * (1f + 0.06f * k);
            Glass(x, 0.005f, rate, f, 0.09f, 1f);
            Glass(x, 0.11f + 0.01f * k, rate, f * 1.19f, 0.07f, 0.7f);
            Glass(x, 0.19f, rate, f * 0.94f, 0.08f, 0.45f);
            Add(x, Knock(rate, ref rng, 0.12f, 1.1f), (int)(0.36f * rate), 0.8f);
            return x;
        }

        /// <summary>A hero drinks: the cork comes out, the bottle glugs three times.</summary>
        static float[] Drink(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 0.95f);
            Chirp(x, 0.005f, 0.035f, rate, 420f, 1050f, 1f);
            Sweep(x, 0.01f, 0.05f, rate, ref rng, 1500f, 700f, 0.8f, 0.6f);
            for (int g = 0; g < 3; g++)
            {
                float at = 0.2f + g * (0.17f + 0.01f * k), f = (300f - 22f * g) * (1f + 0.06f * k);
                Chirp(x, at, 0.07f, rate, f, f * 1.7f, 0.7f);
                Chirp(x, at + 0.05f, 0.05f, rate, f * 1.5f, f * 2.3f, 0.3f);
            }
            return x;
        }

        /// <summary>The clock tower: the works catch, then two strokes, high and low.</summary>
        static float[] TownClock(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 2.9f);
            for (int c = 0; c < 3; c++) Add(x, Knock(rate, ref rng, 0.05f, 2.2f + 0.2f * c), (int)((0.005f + c * 0.055f) * rate), 0.25f);
            float p = 1f + 0.004f * k;
            Add(x, Bell(rate, 523.25f * p, 1.9f), (int)(0.2f * rate), 1f);
            Add(x, Bell(rate, 392f * p, 2.1f), (int)(0.78f * rate), 1f);
            return x;
        }

        /// <summary>The livery: harness brass, a saddle thrown on, the horse stamping and blowing through its nose.</summary>
        static float[] Harness(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 1.25f);
            for (int j = 0; j < 5; j++) Iron(x, 0.01f + j * 0.06f + rng.Unit() * 0.03f, rate, rng.Range(1900f, 2600f), 0.035f, 0.16f);
            Add(x, Thud(rate, ref rng, 0.25f, 1.6f), (int)(0.16f * rate), 0.7f);
            float[] stamp = { 0.36f, 0.5f, 0.86f, 0.97f };
            foreach (var at in stamp) Add(x, Knock(rate, ref rng, 0.1f, 0.5f + 0.05f * k + 0.05f * rng.Unit()), (int)(at * rate), 0.8f);
            // The snort: breath fluttering through the nostrils.
            int a = (int)(0.56f * rate), n = (int)(0.3f * rate);
            var bp = Svf.Of(650f, 0.9f, rate);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                bp.Run(rng.Next());
                x[a + i] += bp.Bp * Dsp.Ahr(t, 0.02f, 0.06f, 0.07f) * (0.6f + 0.4f * (float)Math.Sin(TwoPi * 27f * t)) * 0.9f * (1f - i / (float)n);
            }
            return x;
        }

        /// <summary>The powder house: a handful of brass cartridges, then the lever worked once.</summary>
        static float[] Cartridges(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 0.95f);
            for (int c = 0; c < 9; c++) Iron(x, 0.005f + 0.4f * (float)Math.Pow(rng.Unit(), 1.3), rate, rng.Range(1500f, 2300f) * (1f + 0.05f * k), 0.028f, rng.Range(0.25f, 0.55f));
            Add(x, Knock(rate, ref rng, 0.08f, 2.1f), (int)(0.56f * rate), 0.9f);
            Iron(x, 0.56f, rate, 1150f, 0.04f, 0.4f);
            Add(x, Knock(rate, ref rng, 0.1f, 1.6f), (int)(0.7f * rate), 1f);
            Iron(x, 0.7f, rate, 860f, 0.05f, 0.45f);
            return x;
        }

        /// <summary>The water wagon: the tap runs into a tin cup.</summary>
        static float[] Trickle(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 1.05f);
            Sweep(x, 0.02f, 0.75f, rate, ref rng, 900f, 1700f * (1f + 0.1f * k), 0.9f, 0.5f);
            Drops(x, 0.02f, 0.72f, 40, rate, ref rng, 650f, 1500f, 0.4f);
            Iron(x, 0.8f, rate, 1350f * (1f + 0.05f * k), 0.05f, 0.55f);
            return x;
        }

        // ---------------- Walls, gates and levels ----------------

        /// <summary>A gate swung home: two heavy leaves meeting, the bar dropped, the iron latch.</summary>
        static float[] Gate(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 1.2f);
            Sweep(x, 0f, 0.3f, rate, ref rng, 260f, 520f, 0.9f, 0.5f);
            Hollow(x, 0.26f, rate, 150f * (1f + 0.06f * k), 0.09f, 1f);
            Add(x, Thud(rate, ref rng, 0.35f, 0.9f), (int)(0.26f * rate), 0.9f);
            Hollow(x, 0.56f, rate, 235f * (1f + 0.06f * k), 0.06f, 0.8f);
            Iron(x, 0.74f, rate, 540f * (1f + 0.04f * k), 0.07f, 0.45f);
            return x;
        }

        static float[] Stake(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 0.35f);
            Hollow(x, 0.002f, rate, 215f * (1f + 0.1f * k), 0.045f, 1f);
            Add(x, Thud(rate, ref rng, 0.25f, 1.3f), 0, 0.55f);
            return x;
        }

        /// <summary>The wall gives: posts snap one after another and the timber comes down.</summary>
        static float[] Breach(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 1.7f);
            for (int c = 0; c < 6; c++) Add(x, Knock(rate, ref rng, 0.16f, rng.Range(0.8f, 1.9f)), (int)((0.005f + c * 0.045f + 0.02f * rng.Unit()) * rate), 1f - c * 0.08f);
            Add(x, Crash(rate, ref rng, 1.4f, 0.95f + 0.1f * k), (int)(0.22f * rate), 1f);
            return x;
        }

        /// <summary>A building raised a level (or the hall a tier): two blows, then bells stepping up.</summary>
        static float[] RaisedUp(int rate, ref Rng rng, float[] notes, float dur, float k)
        {
            var x = Buf(rate, dur);
            Add(x, Knock(rate, ref rng, 0.2f, 0.85f + 0.05f * k), 0, 0.9f);
            Add(x, Knock(rate, ref rng, 0.2f, 1f + 0.05f * k), (int)(0.14f * rate), 1f);
            float at = 0.3f;
            for (int n = 0; n < notes.Length; n++) { Add(x, Bell(rate, notes[n], dur - at - 0.01f), (int)(at * rate), 0.5f); at += 0.15f; }
            return x;
        }

        /// <summary>Research done: a paper unrolled, a stamp, the desk bell.</summary>
        static float[] Paper(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 1.3f);
            Rustle(x, 0.01f, 0.3f, rate, ref rng, 0.9f);
            Add(x, Knock(rate, ref rng, 0.15f, 0.75f + 0.06f * k), (int)(0.36f * rate), 0.9f);
            Add(x, Bell(rate, 987.77f, 0.72f), (int)(0.55f * rate), 0.45f);
            return x;
        }

        static void Rustle(float[] x, float at, float len, int rate, ref Rng rng, float gain)
        {
            int a = (int)(at * rate), n = (int)(len * rate);
            var bp = Svf.Of(2300f, 0.7f, rate);
            float grain = 0f, want = 0f;
            for (int i = 0; i < n && a + i < x.Length; i++)
            {
                if (i % (rate / 110) == 0) want = (float)Math.Pow(rng.Unit(), 2.5);
                grain += (want - grain) * 0.01f;
                bp.Run(rng.Next());
                x[a + i] += bp.Bp * grain * (float)Math.Sin(Math.PI * i / n) * gain;
            }
        }

        // ---------------- Work ----------------

        static float[] Chop(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 0.32f);
            Hollow(x, 0.002f, rate, 265f * (1f + 0.09f * k), 0.04f, 1f);
            Sweep(x, 0f, 0.045f, rate, ref rng, 2400f, 1100f, 0.7f, 1.1f); // the bite
            Add(x, Knock(rate, ref rng, 0.06f, 2.2f + 0.2f * k), (int)(0.1f * rate), 0.15f); // a chip
            return x;
        }

        /// <summary>A tree felled: the trunk cracks, faster and faster, the crown rushes down, the ground takes it.</summary>
        static float[] TreeFall(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 2.3f);
            float at = 0.01f, gap = 0.2f;
            for (int c = 0; c < 8; c++) { Add(x, Knock(rate, ref rng, 0.1f, rng.Range(1.1f, 2f)), (int)(at * rate), 0.35f + 0.06f * c); at += gap; gap *= 0.72f; }
            Sweep(x, 0.45f, 0.85f, rate, ref rng, 700f, 2300f, 0.5f, 0.75f);
            Hollow(x, 1.26f, rate, 92f * (1f + 0.06f * k), 0.1f, 0.9f);
            Add(x, Thud(rate, ref rng, 0.6f, 0.75f), (int)(1.25f * rate), 1.4f);
            Rustle(x, 1.3f, 0.9f, rate, ref rng, 0.6f);
            return x;
        }

        static float[] Pick(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 0.42f);
            Iron(x, 0.002f, rate, 1250f * (1f + 0.07f * k), 0.035f, 0.8f);
            Add(x, Thud(rate, ref rng, 0.15f, 2f), 0, 0.5f);
            for (int c = 0; c < 4; c++) Add(x, Knock(rate, ref rng, 0.05f, rng.Range(1.6f, 2.8f)), (int)(rng.Range(0.08f, 0.32f) * rate), 0.16f);
            return x;
        }

        static float[] Scythe(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 0.75f);
            Sweep(x, 0f, 0.24f, rate, ref rng, 1500f, 2700f * (1f + 0.08f * k), 0.9f, 1f);
            Sweep(x, 0.4f, 0.26f, rate, ref rng, 1400f, 2500f * (1f + 0.08f * k), 0.9f, 0.85f);
            return x;
        }

        // ---------------- Alarms, shopping, heroes ----------------

        /// <summary>The stores are empty: a hollow barrel knocked twice, lower the second time.</summary>
        static float[] Barrel(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 1f);
            float f = 205f * (1f + 0.03f * k);
            Hollow(x, 0.005f, rate, f, 0.1f, 1f);
            Hollow(x, 0.24f, rate, f, 0.1f, 0.8f);
            Hollow(x, 0.5f, rate, f * 0.75f, 0.13f, 1f);
            Dsp.Reverb(x, rate, 0.7f, 0.5f, 0.2f);
            return x;
        }

        /// <summary>The watch bell: a tower is losing. Two quick pairs, lower and rounder than the town's triangle.</summary>
        static float[] WatchBell(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 1.7f);
            float[] at = { 0.005f, 0.15f, 0.48f, 0.63f };
            for (int n = 0; n < at.Length; n++) Add(x, Bell(rate, 739.99f * (1f + 0.01f * k), 1f), (int)(at[n] * rate), n % 2 == 0 ? 1f : 0.8f);
            return x;
        }

        /// <summary>The batch is handed out: a drum, a broad guitar chord, coins settling on top.</summary>
        static float[] Spike(int rate, ref Rng rng, int v, float k)
        {
            var x = Buf(rate, 2f);
            float[] notes = { 146.83f, 220f, 293.66f, 369.99f, 440f };
            for (int n = 0; n < notes.Length; n++) Dsp.Pluck(x, (int)((0.02f + n * 0.028f) * rate), rate, notes[n] * (1f + 0.002f * k), 1.8f, 0.7f, 0.6f, 1.8f, 0.18f, ref rng);
            Dsp.Reverb(x, rate, 0.9f, 0.4f, 0.22f);
            Add(x, Thud(rate, ref rng, 0.5f, 0.9f), 0, 0.8f);
            Add(x, Coins(rate, ref rng, v), (int)(0.22f * rate), 0.12f);
            return x;
        }

        /// <summary>Something bought: the till's drawer, its small bell, two coins.</summary>
        static float[] Till(int rate, ref Rng rng, int v, float k)
        {
            var x = Buf(rate, 0.85f);
            Sweep(x, 0f, 0.09f, rate, ref rng, 700f, 1200f, 0.8f, 0.6f);
            Add(x, Knock(rate, ref rng, 0.12f, 0.9f + 0.05f * k), (int)(0.07f * rate), 1f);
            Strike(x, 0.09f, rate, 1567.98f, 0.09f, 0.35f, 1f, 2.76f);
            Add(x, Coins(rate, ref rng, v), (int)(0.2f * rate), 0.28f);
            return x;
        }

        static float[] Anvil(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 0.9f);
            float f = 940f * (1f + 0.05f * k);
            Iron(x, 0.003f, rate, f, 0.1f, 0.8f);
            Iron(x, 0.2f, rate, f, 0.09f, 0.45f);
            Iron(x, 0.29f, rate, f * 1.01f, 0.1f, 0.9f);
            Add(x, Thud(rate, ref rng, 0.15f, 1.8f), 0, 0.4f);
            return x;
        }

        static float[] Page(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 1.2f);
            Rustle(x, 0f, 0.28f, rate, ref rng, 0.5f);
            float[] notes = { 293.66f, 369.99f, 440f };
            for (int n = 0; n < notes.Length; n++) Dsp.Pluck(x, (int)((0.2f + 0.022f * n + 0.004f * rng.Unit()) * rate), rate, notes[n] * (1f + 0.003f * k), 0.95f - 0.02f * n, 0.9f, 0.55f, 1.1f, 0.2f, ref rng);
            return x;
        }

        /// <summary>The lasso: the loop swung round three times, let go, and the rope pulled taut.</summary>
        static float[] Rope(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 1f);
            for (int c = 0; c < 3; c++) Sweep(x, c * 0.14f, 0.17f, rate, ref rng, 420f + 110f * c, 900f + 160f * c, 1.3f, 0.6f + 0.15f * c);
            Sweep(x, 0.42f, 0.2f, rate, ref rng, 900f, 2000f * (1f + 0.08f * k), 1.1f, 0.9f);
            Crack(x, 0.6f, rate, ref rng, 0.45f);
            Dsp.Pluck(x, (int)(0.6f * rate), rate, 98f * (1f + 0.05f * k), 0.35f, 0.9f, 0.4f, 0.3f, 0.12f, ref rng);
            return x;
        }

        /// <summary>A leather crack: a burst a few milliseconds long.</summary>
        static void Crack(float[] x, float at, int rate, ref Rng rng, float gain)
        {
            int a = (int)(at * rate), n = (int)(0.06f * rate);
            var bp = Svf.Of(1900f, 0.6f, rate);
            for (int i = 0; i < n && a + i < x.Length; i++)
            {
                float t = i / (float)rate;
                bp.Run(rng.Next());
                x[a + i] += bp.Bp * 2.2f * gain * Math.Min(1f, t / 0.0008f) * Env(t, 0.007f) * (1f - i / (float)n);
            }
        }

        static float[] Whip(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 0.34f);
            Sweep(x, 0f, 0.13f, rate, ref rng, 600f, 1900f * (1f + 0.1f * k), 1.2f, 0.55f);
            Crack(x, 0.12f, rate, ref rng, 1f);
            Add(x, Thump(rate, ref rng, 0.16f, 130f * (1f + 0.08f * k), 0.03f, 1400f), (int)(0.125f * rate), 0.6f);
            return x;
        }

        /// <summary>A rider's sabre: the cut through the air, then steel.</summary>
        static float[] Sabre(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 0.5f);
            Sweep(x, 0f, 0.12f, rate, ref rng, 1100f, 2600f * (1f + 0.08f * k), 1f, 0.7f);
            Iron(x, 0.085f, rate, 1480f * (1f + 0.07f * k), 0.05f, 0.45f);
            Add(x, Thump(rate, ref rng, 0.2f, 120f * (1f + 0.08f * k), 0.035f, 1500f), (int)(0.085f * rate), 0.8f);
            return x;
        }

        /// <summary>The powder keg: deeper and longer than a stick of dynamite, and timber comes down with it.</summary>
        static float[] Keg(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 2.8f);
            Hollow(x, 0.005f, rate, 170f, 0.05f, 0.35f);
            Hollow(x, 0.14f, rate, 155f, 0.05f, 0.3f);
            Add(x, Dynamite(rate, ref rng, k), (int)(0.12f * rate), 1f);
            Add(x, Crash(rate, ref rng, 2.2f, 1.5f), (int)(0.42f * rate), 0.6f);
            return x;
        }

        /// <summary>Field surgery: the tin tray, linen torn, and the same warm swell as a hymn but one held fifth.</summary>
        static float[] Surgery(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 1.6f);
            Iron(x, 0.005f, rate, 1750f, 0.05f, 0.4f);
            Iron(x, 0.12f, rate, 2050f, 0.04f, 0.3f);
            Rustle(x, 0.22f, 0.26f, rate, ref rng, 1.4f);
            float p = 1f + 0.02f * k;
            for (int i = (int)(0.42f * rate); i < x.Length; i++)
            {
                float t = i / (float)rate - 0.42f;
                float env = Math.Min(1f, t / 0.25f) * (t < 0.6f ? 1f : Env(t - 0.6f, 0.13f));
                x[i] += (float)(Math.Sin(TwoPi * 220f * p * t) + 0.8 * Math.Sin(TwoPi * 330f * p * t) + 0.35 * Math.Sin(TwoPi * 440f * p * t)) * 0.3f * env;
            }
            return x;
        }

        // ---------------- Monsters ----------------

        /// <summary>An animal's growl through a throat (two resonances, a rough flutter), ending in a snap of the jaws.</summary>
        static float[] Growl(int rate, ref Rng rng, float dur, float hz, float throat, float mouth, float rough, float jaw)
        {
            var x = Buf(rate, dur + 0.12f);
            var a = Svf.Of(throat, 2.2f, rate); var b = Svf.Of(mouth, 2f, rate); var tame = OnePole.Of(2600f, rate);
            float phase = 0f, shake = 0f, want = 0f;
            int n = (int)(dur * rate);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate, u = i / (float)n;
                if (i % (rate / 90) == 0) want = rng.Next();
                shake += (want - shake) * 0.02f;
                float f = hz * (1f + 0.18f * (float)Math.Sin(Math.PI * u) + 0.06f * shake);
                phase = Dsp.Wrap(phase + f / rate);
                float src = Dsp.Saw(phase, f / rate) * 0.7f + rng.Next() * 0.45f;
                a.Run(src); b.Run(src);
                float flutter = 0.62f + 0.38f * (float)Math.Sin(TwoPi * rough * t + shake);
                x[i] = tame.Low(a.Bp + b.Bp * 0.45f) * flutter * (float)Math.Pow(Math.Sin(Math.PI * Math.Min(1f, u * 0.97f + 0.03f)), 0.7);
            }
            Add(x, Knock(rate, ref rng, 0.1f, jaw), (int)(dur * 0.72f * rate), 0.8f);
            return x;
        }

        static float[] Hiss(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 0.55f);
            Sweep(x, 0f, 0.3f, rate, ref rng, 2900f, 1500f * (1f + 0.1f * k), 0.9f, 0.9f);
            Chirp(x, 0.02f, 0.28f, rate, 620f * (1f + 0.06f * k), 380f, 0.22f);
            Add(x, Knock(rate, ref rng, 0.08f, 2.4f), (int)(0.27f * rate), 0.6f);
            Add(x, Knock(rate, ref rng, 0.08f, 1.9f), (int)(0.31f * rate), 0.5f);
            return x;
        }

        static float[] Jaws(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 0.95f);
            Hollow(x, 0.004f, rate, 190f * (1f + 0.08f * k), 0.05f, 1f);
            Add(x, Thump(rate, ref rng, 0.3f, 72f, 0.07f, 1000f), 0, 1f);
            Splash(x, 0.05f, rate, ref rng, 0.7f);
            Drops(x, 0.15f, 0.8f, 12, rate, ref rng, 220f, 480f, 0.3f);
            return x;
        }

        static float[] Stomp(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 1.1f);
            Add(x, Thud(rate, ref rng, 0.7f, 0.7f + 0.05f * k), 0, 1.4f);
            Hollow(x, 0.01f, rate, 112f * (1f + 0.07f * k), 0.11f, 0.9f);
            for (int c = 0; c < 7; c++) Add(x, Knock(rate, ref rng, 0.06f, rng.Range(1.1f, 2.4f)), (int)(rng.Range(0.12f, 0.75f) * rate), 0.16f * (1f - c / 9f));
            return x;
        }

        // ---------------- The world ----------------

        /// <summary>A bugle-like call of several notes on the same brass as the wave horn, each note joined to the next.</summary>
        static float[] Call(int rate, float[] notes, float step, float dur, float k)
        {
            var x = Buf(rate, dur);
            var rng = new Rng((int)(notes[0] * 13f) + notes.Length);
            var breath = Svf.Of(1300f, 0.9f, rate);
            float phase = 0f, lp = 0f, lp2 = 0f, f = notes[0], lip = 0f, want = 0f;
            float end = step * notes.Length + 0.35f * (dur - step * notes.Length);
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate;
                int n = Math.Min(notes.Length - 1, (int)(t / step));
                f += (notes[n] * (1f + 0.004f * k) - f) * 0.003f;
                float vib = 1f + (n == notes.Length - 1 ? 0.006f * (float)Math.Sin(TwoPi * 5f * t) : 0f);
                if (i % (rate / 25) == 0) want = rng.Next();
                lip += (want - lip) * 0.002f;
                phase = Dsp.Wrap(phase + f * vib * (1f + 0.003f * lip) / rate);
                breath.Run(rng.Next());
                float into = n < notes.Length - 1 ? t - n * step : t - (notes.Length - 1) * step;
                float tongue = 1f - 0.55f * Env(into, 0.025f);
                float env = Math.Min(1f, t / 0.04f) * tongue * (t < end ? 1f : Env(t - end, (dur - end) * 0.16f));
                lp += (Dsp.Saw(phase, f / rate) - lp) * Lp(500f + 1000f * env, rate);
                lp2 += (lp - lp2) * Lp(2300f, rate);
                x[i] = (lp2 + breath.Bp * 0.07f * (0.5f + tongue)) * env;
            }
            return x;
        }

        /// <summary>A point changes hands: the rope block, the flag running up and snapping in the wind, a small bell.</summary>
        static float[] Flag(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 1.4f);
            for (int c = 0; c < 4; c++) Add(x, Knock(rate, ref rng, 0.06f, 1.5f + 0.15f * c), (int)((0.005f + 0.07f * c) * rate), 0.4f);
            for (int c = 0; c < 4; c++) Sweep(x, 0.3f + c * 0.15f, 0.11f, rate, ref rng, 1100f, 450f, 0.7f, 0.9f - 0.15f * c);
            Add(x, Bell(rate, 587.33f * (1f + 0.003f * k), 1f), (int)(0.36f * rate), 0.55f);
            return x;
        }

        /// <summary>Something is coming: a low roll that grows, and two slow strokes.</summary>
        static float[] DrumRoll(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 2.4f);
            for (int h = 0; h < 18; h++) Add(x, Thump(rate, ref rng, 0.3f, 92f * (1f + 0.04f * rng.Next()), 0.07f, 700f), (int)((0.005f + h * 0.075f) * rate), 0.15f + 0.45f * h / 18f);
            Add(x, Thud(rate, ref rng, 0.7f, 0.9f), (int)(1.4f * rate), 1.4f);
            Add(x, Thump(rate, ref rng, 0.7f, 70f * (1f + 0.04f * k), 0.16f, 600f), (int)(1.4f * rate), 1.2f);
            Roar(x, 0.2f, 2f, rate, ref rng, 260f, 1.2f);
            return x;
        }

        static float[] Flood(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 3.2f);
            Roar(x, 0f, 3.2f, rate, ref rng, 520f * (1f + 0.08f * k), 3f);
            Sweep(x, 0.1f, 3f, rate, ref rng, 700f, 1500f, 0.5f, 0.45f);
            Drops(x, 0.3f, 2.8f, 60, rate, ref rng, 280f, 900f, 0.2f);
            return x;
        }

        static float[] Rocks(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 2.8f);
            Roar(x, 0f, 2.6f, rate, ref rng, 200f, 5f);
            for (int c = 0; c < 26; c++)
            {
                float at = rng.Range(0.05f, 2.3f), size = rng.Unit();
                Add(x, Knock(rate, ref rng, 0.12f, 0.28f + 0.9f * size + 0.04f * k), (int)(at * rate), (0.75f - 0.45f * size) * (float)Math.Sin(Math.PI * (at + 0.25f) / 2.8f));
            }
            return x;
        }

        static float[] Herd(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 2.8f);
            Roar(x, 0f, 2.8f, rate, ref rng, 170f, 4.5f);
            for (int c = 0; c < 64; c++)
            {
                float at = rng.Range(0.02f, 2.6f);
                Add(x, Knock(rate, ref rng, 0.08f, rng.Range(0.38f, 0.75f) * (1f + 0.04f * k)), (int)(at * rate), rng.Range(0.2f, 0.55f) * (float)Math.Sin(Math.PI * at / 2.7f));
            }
            return x;
        }

        /// <summary>Lake ice letting go: a crack, then the falling pings that run away under the sheet.</summary>
        static float[] Ice(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 1.6f);
            float[] at = { 0.004f, 0.16f, 0.27f };
            for (int c = 0; c < at.Length; c++)
            {
                Crack(x, at[c], rate, ref rng, 0.9f - 0.2f * c);
                Add(x, Thud(rate, ref rng, 0.4f, 1.2f), (int)(at[c] * rate), 0.7f - 0.15f * c);
            }
            for (int c = 0; c < 4; c++) Chirp(x, 0.3f + c * 0.2f + 0.05f * rng.Unit(), 0.16f, rate, 1700f * (1f + 0.08f * k) - 150f * c, 420f, 0.3f - 0.05f * c);
            Dsp.Reverb(x, rate, 1.1f, 0.4f, 0.3f);
            return x;
        }

        static float[] Lava(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 1.9f);
            Chirp(x, 0.005f, 0.2f, rate, 75f, 190f * (1f + 0.07f * k), 1f);
            Roar(x, 0.08f, 1.6f, rate, ref rng, 480f, 3.4f);
            for (int c = 0; c < 6; c++) Chirp(x, rng.Range(0.3f, 1.4f), 0.09f, rate, 110f, 260f, 0.35f);
            Sweep(x, 0.1f, 1.4f, rate, ref rng, 2400f, 900f, 0.6f, 0.16f); // it hisses where it lands
            return x;
        }

        /// <summary>A marsh light: a wet finger round a glass rim (rubbed noise in three narrow, drifting bands), breathing.</summary>
        static float[] Marsh(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 1.9f);
            float[] f = { 440f, 466.16f, 659.26f };
            var bands = new Svf[f.Length];
            for (int m = 0; m < f.Length; m++) bands[m] = Svf.Of(f[m], 60f, rate);
            float drift = 0f, want = 0f;
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate, v = 0f, w = rng.Next();
                if (i % (rate / 20) == 0) want = rng.Next();
                drift += (want - drift) * 0.0008f;
                for (int m = 0; m < f.Length; m++)
                {
                    if (i % 64 == 0) bands[m].Set(f[m] * (1f + 0.01f * k) * (1f + 0.004f * drift * (m + 1)), 60f, rate);
                    bands[m].Run(w);
                    float sine = (float)Math.Sin(TwoPi * f[m] * (1f + 0.01f * k) * t);
                    v += (bands[m].Bp * 0.5f + sine * 0.35f) * (0.6f + 0.4f * (float)Math.Sin(TwoPi * (2.1f + 0.7f * m) * t)) / (1f + 0.4f * m);
                }
                x[i] = v * (float)Math.Pow(Math.Sin(Math.PI * t / 1.9f), 1.5);
            }
            return x;
        }

        static float[] Lever(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 0.95f);
            for (int c = 0; c < 4; c++) Iron(x, 0.005f + 0.075f * c, rate, 1350f, 0.018f, 0.35f);
            Iron(x, 0.36f, rate, 420f * (1f + 0.05f * k), 0.09f, 1f);
            Add(x, Thud(rate, ref rng, 0.3f, 1.2f), (int)(0.36f * rate), 0.9f);
            return x;
        }

        /// <summary>The Ruckus: drums, a plank and a frying pan, all at once and on the beat.</summary>
        static float[] Drums(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 2f);
            for (int b = 0; b < 12; b++)
            {
                float at = 0.005f + b * 0.14f;
                bool big = b % 4 == 0 || b % 4 == 3;
                Add(x, Thump(rate, ref rng, 0.28f, (big ? 82f : 120f) * (1f + 0.05f * k), big ? 0.09f : 0.05f, 900f), (int)(at * rate), big ? 1f : 0.55f);
                if (b % 2 == 0) Hollow(x, at, rate, 330f, 0.03f, 0.35f);
                if (b % 4 == 2) Iron(x, at, rate, 780f, 0.06f, 0.4f);
            }
            return x;
        }

        static float[] FarThunder(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 3.6f);
            Roar(x, 0f, 1.9f, rate, ref rng, 130f * (1f + 0.1f * k), 6f);
            Roar(x, 0.8f, 1.5f, rate, ref rng, 190f, 3f);
            Roar(x, 1.5f, 2.1f, rate, ref rng, 100f, 5f);
            return x;
        }

        // ---------------- The interface, in wood ----------------

        /// <summary>A fingertip on a board: pitch by the board's size.</summary>
        static void Tap(float[] x, float at, int rate, ref Rng rng, float hz, float tau, float gain)
        {
            // A soft fingertip (a 2-3 ms contact) on a small board: the board's modes, a breath of felt noise.
            Resonate(x, at, rate, ref rng, hz, tau, gain, rng.Range(0.002f, 0.003f), 3200f, 0.35f * Math.Min(1f, tau / 0.022f), 0f, WoodModes, WoodGains);
        }

        static readonly float[] WoodModes = { 1f, 1.72f, 2.9f, 4.4f }, WoodGains = { 1f, 0.5f, 0.26f, 0.1f };

        static float[] WoodTap(int rate, ref Rng rng, float hz, float tau)
        {
            var x = Buf(rate, tau * 7f + 0.01f);
            Tap(x, 0.001f, rate, ref rng, hz, tau, 1f);
            return x;
        }

        /// <summary>A drawer or a board: pulled out it ends in a light tap, pushed home in a lower, firmer one.</summary>
        static float[] Drawer(int rate, ref Rng rng, bool open, float k)
        {
            var x = Buf(rate, 0.3f);
            Sweep(x, 0f, 0.13f, rate, ref rng, open ? 480f : 900f, open ? 950f : 420f, 0.9f, 0.5f);
            Tap(x, 0.1f, rate, ref rng, (open ? 520f : 300f) * (1f + 0.04f * k), open ? 0.016f : 0.024f, 1f);
            return x;
        }

        /// <summary>Not possible: two dull knocks on a shut box.</summary>
        static float[] ShutBox(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 0.34f);
            Tap(x, 0.002f, rate, ref rng, 190f * (1f + 0.03f * k), 0.028f, 1f);
            Tap(x, 0.12f, rate, ref rng, 165f * (1f + 0.03f * k), 0.03f, 0.95f);
            return x;
        }
    }
}
