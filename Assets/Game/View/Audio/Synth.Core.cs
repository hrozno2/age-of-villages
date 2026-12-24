using System;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The core game's own effects: its machines and beasts, what the Prospector, the Sapper and Sawbones fight with, the
    /// big moments, two hero powers, a waiting choice and a finished lesson. Same rules as the rest of <see cref="Synth"/>; a moment is one short sign, never a tune.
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
                case Sound.Turns: return Turns(rate, ref r, k);
                case Sound.Marches: return Marches(rate, ref r, k);
                case Sound.RelicTaken: return RelicTaken(rate, ref r, k);
                case Sound.RelicHome: return RelicHome(rate, ref r, k);
                case Sound.Jailed: return Jailed(rate, ref r, k);
                case Sound.JailBreak: return JailBreak(rate, ref r, k);
                case Sound.ItemFired: return ItemFired(rate, ref r, k);
                case Sound.BargainOffered: return Bargain(rate, ref r, 311.13f * (1f + 0.004f * k));
                case Sound.BargainDue: return Bargain(rate, ref r, 155.56f * (1f + 0.004f * k));
                case Sound.Whirl: return Whirl(rate, ref r, k);
                case Sound.Fumes: return Fumes(rate, ref r, k);
                case Sound.ChoiceWaits: return ChoiceWaits(rate, ref r, k);
                case Sound.LessonDone: return LessonDone(rate, ref r, k);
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

        // ---------------- The big moments ----------------

        /// <summary>A soldier changes sides: a short whistle that slides up into its second note.</summary>
        static float[] Turns(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 0.9f);
            float low = 880f * (1f + 0.02f * k), high = low * 4f / 3f;
            Instruments.Note(Instrument.Whistle, x, (int)(0.005f * rate), rate, low, 0.1f, 0.8f, low * 0.85f, ref rng);
            Instruments.Note(Instrument.Whistle, x, (int)(0.19f * rate), rate, high, 0.28f, 1f, low, ref rng);
            Dsp.Reverb(x, rate, 0.8f, 0.5f, 0.2f);
            return x;
        }

        /// <summary>A soldier gets up and marches again: cloth and leather, and three taps on a drum.</summary>
        static float[] Marches(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 0.8f);
            Rustle(x, 0f, 0.24f, rate, ref rng, 0.6f);
            for (int c = 0; c < 3; c++) Instruments.Note(Instrument.Snare, x, (int)((0.24f + 0.11f * (1f + 0.06f * k) * c) * rate), rate, 0f, 0f, c == 2 ? 1f : 0.6f, 0f, ref rng);
            return x;
        }

        static readonly float[] BowlModes = { 1f, 2.71f, 5.15f };

        /// <summary>A bronze bowl struck with felt: it beats slowly as it rings.</summary>
        static void Bowl(float[] x, float at, int rate, ref Rng rng, float hz, float gain) { Resonate(x, at, rate, ref rng, hz, 0.2f, gain, 0.003f, 2500f, 0.12f, 1.5f, BowlModes, null); }

        /// <summary>A relic is lifted: a breath of air, and one bowl.</summary>
        static float[] RelicTaken(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 1.5f);
            Sweep(x, 0f, 0.4f, rate, ref rng, 380f, 760f * (1f + 0.06f * k), 0.8f, 0.7f);
            Bowl(x, 0.3f, rate, ref rng, 293.66f * (1f + 0.004f * k), 1f);
            return x;
        }

        /// <summary>A relic is home: set down on wood, the bowl again, and a second one above it.</summary>
        static float[] RelicHome(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 1.6f);
            Hollow(x, 0.003f, rate, 180f, 0.06f, 0.6f);
            Bowl(x, 0.12f, rate, ref rng, 293.66f * (1f + 0.004f * k), 0.7f);
            Bowl(x, 0.42f, rate, ref rng, 440f * (1f + 0.004f * k), 1.3f);
            return x;
        }

        /// <summary>A hero goes to jail: the hinge, the iron door, the bolt.</summary>
        static float[] Jailed(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 0.85f);
            Sweep(x, 0f, 0.16f, rate, ref rng, 700f, 420f, 1.5f, 0.3f);
            Iron(x, 0.13f, rate, 330f * (1f + 0.04f * k), 0.11f, 1f);
            Add(x, Thud(rate, ref rng, 0.4f, 1f), (int)(0.13f * rate), 0.8f);
            for (int c = 0; c < 4; c++) Iron(x, 0.17f + 0.05f * c, rate, 900f + 130f * c, 0.03f, 0.2f - 0.04f * c); // the bars shiver
            Iron(x, 0.55f, rate, 760f * (1f + 0.04f * k), 0.03f, 0.55f);
            Add(x, Knock(rate, ref rng, 0.1f, 1.7f), (int)(0.55f * rate), 0.5f);
            return x;
        }

        /// <summary>A hero breaks out: the bolt snaps, the door flies open, the chain runs off.</summary>
        static float[] JailBreak(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 1.05f);
            Crack(x, 0.003f, rate, ref rng, 0.6f);
            Iron(x, 0.01f, rate, 520f * (1f + 0.05f * k), 0.06f, 0.7f);
            Iron(x, 0.24f, rate, 300f, 0.09f, 0.9f);
            Add(x, Thud(rate, ref rng, 0.4f, 1f), (int)(0.24f * rate), 0.9f);
            for (int c = 0; c < 9; c++) Iron(x, 0.42f + 0.06f * c + 0.02f * rng.Unit(), rate, rng.Range(1300f, 2000f), 0.025f, 0.6f - 0.05f * c);
            return x;
        }

        /// <summary>An item goes off by itself: its catch, its spring, one small bright ring.</summary>
        static float[] ItemFired(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 0.7f);
            Add(x, Knock(rate, ref rng, 0.06f, 2.6f), (int)(0.002f * rate), 0.5f);
            Sweep(x, 0.02f, 0.3f, rate, ref rng, 1500f, 2600f, 1f, 0.2f);
            Resonate(x, 0.04f, rate, ref rng, 1240f * (1f + 0.04f * k), 0.09f, 0.8f, 0.0008f, 6000f, 0.3f, 5f, RodModes, null);
            return x;
        }

        /// <summary>A bargain: two bowls that do not agree, and a whisper. Offered high; when it comes due, an octave lower.</summary>
        static float[] Bargain(int rate, ref Rng rng, float hz)
        {
            var x = Buf(rate, 1.4f);
            Bowl(x, 0.003f, rate, ref rng, hz, 1f);
            Bowl(x, 0.2f, rate, ref rng, hz * 1.414f, 0.6f);
            Sweep(x, 0.15f, 0.7f, rate, ref rng, 2600f, 1900f, 0.8f, 0.12f);
            return x;
        }

        // ---------------- Hero powers ----------------

        /// <summary>The Outlaw's Dust Devil: his coat whirls round, and both pistols go off as he turns.</summary>
        static float[] Whirl(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 1.2f);
            for (int c = 0; c < 5; c++) Sweep(x, 0.19f * c, 0.3f, rate, ref rng, 380f + 40f * c, (1100f + 60f * c) * (1f + 0.05f * k), 1.1f, 0.9f - 0.08f * c);
            Rustle(x, 0f, 1.2f, rate, ref rng, 0.9f);
            for (int c = 0; c < 4; c++) Add(x, Gunshot(rate, ref rng, 0.3f, 0.005f, 150f, 0.045f, 2600f, 0.07f, 0f, 0f), (int)((0.12f + 0.2f * c) * rate), 0.45f);
            return x;
        }

        /// <summary>The doctor's Bad Medicine: a crate of bottles comes down, and what was in them hisses and bubbles.</summary>
        static float[] Fumes(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 1.5f);
            Hollow(x, 0.003f, rate, 240f * (1f + 0.05f * k), 0.05f, 0.6f);
            Shatter(x, 0.01f, 14, rate, ref rng, 1f);
            Sweep(x, 0.1f, 1.35f, rate, ref rng, 2400f, 1100f * (1f + 0.08f * k), 0.7f, 0.35f);
            Drops(x, 0.2f, 1.3f, 16, rate, ref rng, 260f, 620f, 0.3f);
            return x;
        }

        // ---------------- A choice, a lesson ----------------

        /// <summary>A choice waits: two soft strings.</summary>
        static float[] ChoiceWaits(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 1.1f);
            Dsp.Pluck(x, (int)(0.003f * rate), rate, 293.66f * (1f + 0.003f * k), 1f, 0.6f, 0.4f, 1.2f, 0.22f, ref rng);
            Dsp.Pluck(x, (int)(0.028f * rate), rate, 440f * (1f + 0.003f * k), 1f, 0.45f, 0.4f, 1.2f, 0.22f, ref rng);
            Dsp.Reverb(x, rate, 0.8f, 0.5f, 0.15f);
            return x;
        }

        /// <summary>A lesson is done: two strummed chords, and the second is home.</summary>
        static float[] LessonDone(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 2.4f);
            float[] notes = { 110f, 220f, 277.18f, 329.63f, 146.83f, 220f, 293.66f, 369.99f };
            for (int n = 0; n < notes.Length; n++)
                Dsp.Pluck(x, (int)((0.003f + 0.03f * (n % 4) + 0.5f * (n / 4)) * rate), rate, notes[n] * (1f + 0.002f * k), n < 4 ? 0.5f : 1.7f, n < 4 ? 0.7f : 1f, 0.55f, 1.8f, 0.18f, ref rng);
            Dsp.Reverb(x, rate, 0.9f, 0.45f, 0.2f);
            return x;
        }
    }
}
