using System;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The core game's own effects: its machines and beasts, and what the Prospector, the Sapper and Sawbones fight with.
    /// Same rules as the rest of <see cref="Synth"/>.
    /// </summary>
    public static partial class Synth
    {
        /// <summary>Null for a sound whose recipe is elsewhere.</summary>
        static float[] MakeCore(Sound s, int rate, ref Rng r, float k)
        {
            switch (s)
            {
                case Sound.Cannon: return Cannon(rate, ref r, k);
                case Sound.Stick: return Stick(rate, ref r, k);
                case Sound.Vial: return Vial(rate, ref r, k);
                case Sound.PickBlow: return PickBlow(rate, ref r, k);
                case Sound.Paws: return Paws(rate, ref r, k);
                case Sound.Wings: return Wings(rate, ref r, k);
                case Sound.Airship: return Airship(rate, ref r, k);
                case Sound.Wreck: return Wreck(rate, ref r, k);
                default: return null;
            }
        }

        // ---------------- What they fight with ----------------

        /// <summary>The field gun: a deep boom with its echo, the carriage jumping back, the ball striking earth.</summary>
        static float[] Cannon(int rate, ref Rng rng, float k)
        {
            var x = Gunshot(rate, ref rng, 0.9f, 0.03f, 58f * (1f + 0.05f * k), 0.14f, 2400f, 0.3f, 0.3f + 0.04f * k, 0.3f);
            Roar(x, 0f, 0.8f, rate, ref rng, 420f * (1f + 0.05f * k), 1.6f); // the boom rolls on after the crack
            Hollow(x, 0.1f, rate, 170f, 0.05f, 0.3f);
            Iron(x, 0.12f, rate, 620f, 0.05f, 0.15f);
            Add(x, Thud(rate, ref rng, 0.4f, 1.1f), (int)(0.32f * rate), 0.6f);
            return x;
        }

        /// <summary>The Sapper's stick: the fuse fizzes through the air and goes off where it lands, 0.45 s on (as UnitViews.Fire draws it).</summary>
        static float[] Stick(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 1.15f);
            Sweep(x, 0f, 0.46f, rate, ref rng, 3000f, 4000f, 1.2f, 0.2f);
            Add(x, Gunshot(rate, ref rng, 0.65f, 0.012f, 80f * (1f + 0.06f * k), 0.09f, 1700f, 0.13f, 0f, 0f), (int)(0.45f * rate), 1f);
            for (int c = 0; c < 3; c++) Add(x, Knock(rate, ref rng, 0.08f, rng.Range(1f, 2f)), (int)(rng.Range(0.62f, 0.95f) * rate), 0.13f);
            return x;
        }

        /// <summary>Glass breaking: the crack, then shards, most of them at once and a few late.</summary>
        static void Shatter(float[] x, float at, int shards, int rate, ref Rng rng, float gain)
        {
            Crack(x, at, rate, ref rng, 0.5f * gain);
            for (int c = 0; c < shards; c++)
                Glass(x, at + 0.32f * rng.Unit() * rng.Unit(), rate, rng.Range(2000f, 4400f), rng.Range(0.02f, 0.05f), gain * rng.Range(0.35f, 0.9f));
        }

        /// <summary>The doctor's bottle: through the air, and to pieces where it lands, 0.38 s on.</summary>
        static float[] Vial(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 0.95f);
            Sweep(x, 0.02f, 0.36f, rate, ref rng, 500f, 900f * (1f + 0.1f * k), 1f, 0.2f);
            Shatter(x, 0.38f, 9, rate, ref rng, 1f);
            Splash(x, 0.4f, rate, ref rng, 0.25f);
            return x;
        }

        /// <summary>The Prospector's pickaxe: swung down from the shoulder, and the iron point bites.</summary>
        static float[] PickBlow(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 0.4f);
            Sweep(x, 0f, 0.11f, rate, ref rng, 500f, 1300f * (1f + 0.08f * k), 1.1f, 0.5f);
            Iron(x, 0.08f, rate, 980f * (1f + 0.07f * k), 0.03f, 0.5f);
            Add(x, Thump(rate, ref rng, 0.25f, 88f * (1f + 0.08f * k), 0.05f, 1300f), (int)(0.08f * rate), 1f);
            return x;
        }

        // ---------------- How they move and fall ----------------

        /// <summary>Four soft pads at a trot, the claws just touching.</summary>
        static float[] Paws(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 0.55f);
            float[] at = { 0.005f, 0.11f, 0.28f, 0.39f };
            for (int p = 0; p < at.Length; p++)
            {
                Add(x, Thump(rate, ref rng, 0.1f, (135f + 8f * p) * (1f + 0.1f * k), 0.014f, 500f), (int)(at[p] * rate), p % 2 == 0 ? 0.6f : 0.5f);
                Crunch(x, (int)(at[p] * rate), rate, ref rng, 620f * (1f + 0.1f * k), 0.9f);
            }
            return x;
        }

        /// <summary>Two slow beats of great wings: the air pressed down, then drawn back.</summary>
        static float[] Wings(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 1.3f);
            for (int b = 0; b < 2; b++)
            {
                float at = 0.6f * b;
                Sweep(x, at, 0.3f, rate, ref rng, 260f, 520f * (1f + 0.1f * k), 0.8f, 1f);
                Sweep(x, at + 0.28f, 0.34f, rate, ref rng, 620f * (1f + 0.1f * k), 380f, 0.9f, 0.45f);
            }
            return x;
        }

        /// <summary>An airship overhead: a small engine's quick soft puffs under the hum of the airscrew.</summary>
        static float[] Airship(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 1.6f);
            var steam = OnePole.Of(600f, rate);
            var screw = Svf.Of(400f * (1f + 0.05f * k), 3f, rate);
            float every = 0.078f * (1f - 0.05f * k);
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate, w = rng.Next();
                float puff = Dsp.Ahr(t % every, 0.004f, 0f, 0.018f);
                screw.Run(w);
                x[i] = (steam.Low(w) * 1.7f * puff + (float)Math.Sin(TwoPi * 58f * t) * 0.18f + screw.Bp * 0.3f * (0.7f + 0.3f * (float)Math.Sin(TwoPi * 6.5f * t))) * Dsp.Bump(t, 1.6f);
            }
            return x;
        }

        /// <summary>A machine breaks: plates and boards, steam let go, and one wheel rattling to rest.</summary>
        static float[] Wreck(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 1.3f);
            Add(x, Thud(rate, ref rng, 0.5f, 0.9f + 0.06f * k), 0, 1.1f);
            for (int c = 0; c < 6; c++) Iron(x, 0.003f + 0.08f * c + 0.03f * rng.Unit(), rate, rng.Range(380f, 900f), 0.05f, 0.45f - 0.05f * c);
            for (int c = 0; c < 4; c++) Add(x, Knock(rate, ref rng, 0.15f, rng.Range(0.7f, 1.3f)), (int)(rng.Range(0.02f, 0.4f) * rate), 0.45f);
            Sweep(x, 0.1f, 0.8f, rate, ref rng, 2800f, 1500f, 0.7f, 0.25f);
            float at = 0.62f, gap = 0.15f;
            for (int c = 0; c < 7; c++) { Hollow(x, at, rate, 420f * (1f + 0.05f * k), 0.02f, 0.32f - 0.03f * c); at += gap; gap *= 0.8f; }
            return x;
        }
    }
}
