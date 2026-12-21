using System;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using AgeOfVillages.View;
using NUnit.Framework;
using UnityEngine;

namespace AgeOfVillages.View.Tests
{
    /// <summary>
    /// The owner heard "an annoying chip tunes vibe" in some effects. Chip sound is square and pulse waves, clean sine
    /// pings switched on and off, and stepped arpeggios. These checks keep it out: the synth toolkit has no square,
    /// pulse or triangle oscillator and no recipe calls one, and the rebuilt effects (the interface, coins, bells,
    /// rewards, the alarm triangle, hammering, a hero's fall) open with a real contact (broadband noise in their first
    /// few milliseconds), not a pure tone.
    /// </summary>
    public class AudioNaturalTest
    {
        [Test]
        public void NoSoundUsesASquareOrPulseOscillator()
        {
            foreach (var name in new[] { "Pulse", "Square", "Tri", "Triangle" })
                Assert.IsNull(typeof(Dsp).GetMethod(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static), "Dsp has no " + name + " oscillator");

            string dir = Path.Combine(Application.dataPath, "Game", "View", "Audio");
            Assert.IsTrue(Directory.Exists(dir), dir);
            var call = new Regex(@"(?<![\w.])(Dsp\.)?(Pulse|Square|SquareWave|PulseWave)\s*\(");
            int files = 0;
            foreach (var f in Directory.GetFiles(dir, "*.cs"))
            {
                files++;
                string src = File.ReadAllText(f).Replace("Monitor.Pulse", "Monitor_Pulse");
                var m = call.Match(src);
                Assert.IsFalse(m.Success, Path.GetFileName(f) + " calls a chip oscillator: " + (m.Success ? m.Value : ""));
            }
            Assert.Greater(files, 5, "found the audio sources");
        }

        static readonly Sound[] Rebuilt =
        {
            Sound.UiHover, Sound.UiClick, Sound.UiError, Sound.ChatBlip, Sound.Coins, Sound.LevelUp, Sound.HeroRespawn,
            Sound.AttackAlert, Sound.HeroDeath, Sound.Hammer, Sound.BuildingPlaced, Sound.ImpactWood, Sound.Horse,
        };

        [Test]
        public void RebuiltEffectsOpenWithANoisyContactNotAPureTone()
        {
            int rate = AudioTuning.Load().sampleRate;
            var report = new System.Text.StringBuilder();
            foreach (var s in Rebuilt)
                for (int v = 0; v < Synth.Variants(s); v++)
                {
                    var x = Synth.Make(s, v, rate);
                    float flat = OnsetFlatness(x, rate);
                    report.AppendFormat("{0}.{1} onset flatness {2:0.000}\n", Synth.Id(s), v, flat);
                    Assert.Greater(flat, 0.02f, Synth.Id(s) + "." + v + " starts with a contact (noise), not a clean sine");
                }
            TestContext.WriteLine(report.ToString());
        }

        /// <summary>
        /// Spectral flatness (geometric over arithmetic mean power, 1-12 kHz) of a 256-sample Hann window placed just
        /// before the clip first reaches a tenth of its peak: near 0 for a pure tone, well above for a noisy strike.
        /// </summary>
        static float OnsetFlatness(float[] x, int rate)
        {
            int win = Math.Max(1, rate / 1000); float max = 0f;
            for (int i = 0; i < x.Length; i++) max = Math.Max(max, Math.Abs(x[i]));
            int onset = 0;
            for (int b = 0; b * win < x.Length; b++)
            {
                float m = 0f;
                for (int i = b * win; i < (b + 1) * win && i < x.Length; i++) m = Math.Max(m, Math.Abs(x[i]));
                if (m > max * 0.1f) { onset = b; break; }
            }
            const int N = 256;
            int start = Math.Max(0, onset * win - 48);
            var w = new double[N];
            for (int i = 0; i < N; i++) w[i] = (start + i < x.Length ? x[start + i] : 0.0) * (0.5 - 0.5 * Math.Cos(2 * Math.PI * i / (N - 1)));
            int k0 = 1000 * N / rate, k1 = Math.Min(N / 2, 12000 * N / rate);
            double tot = 0, logs = 0; int n = 0;
            for (int k = Math.Max(1, k0); k < k1; k++)
            {
                double re = 0, im = 0;
                for (int i = 0; i < N; i++) { double a = -2 * Math.PI * k * i / N; re += w[i] * Math.Cos(a); im += w[i] * Math.Sin(a); }
                double p = re * re + im * im + 1e-14;
                tot += p; logs += Math.Log(p); n++;
            }
            return n == 0 ? 0f : (float)(Math.Exp(logs / n) / (tot / n));
        }
    }
}
