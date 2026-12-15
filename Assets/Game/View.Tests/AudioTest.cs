using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using AgeOfVillages.Sim;
using AgeOfVillages.View;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AgeOfVillages.View.Tests
{
    public class AudioTest
    {
        // As in MatchSceneSmokeTest: let the project's startup sign-in log before the scene test's log scope starts.
        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        static int SoundCount { get { return Enum.GetValues(typeof(Sound)).Length; } }

        [Test]
        public void EverySoundIsAudibleNotClippingAndOfASaneLength()
        {
            var t = AudioTuning.Load();
            var table = new StringBuilder("sound peak rms seconds\n");
            for (int i = 0; i < SoundCount; i++)
            {
                var s = (Sound)i;
                var x = Synth.Make(s, t.sampleRate);
                var st = ClipStats.Of(x, t.sampleRate);
                table.AppendFormat("{0} {1:0.000} {2:0.000} {3:0.00}\n", s, st.Peak, st.Rms, st.Seconds);
                Assert.IsTrue(st.Finite, s + " has no NaN or infinite samples");
                Assert.LessOrEqual(st.Peak, 0.75f, s + " leaves headroom");
                Assert.GreaterOrEqual(st.Peak, 0.3f, s + " is not silent");
                Assert.GreaterOrEqual(st.Rms, 0.03f, s + " has energy");
                if (Synth.IsBed(s)) Assert.That(st.Seconds, Is.InRange(8f, 60f), s + " loops over seconds");
                else
                {
                    Assert.That(st.Seconds, Is.InRange(0.03f, 4f), s + " is a one-shot");
                    Assert.Less(Mathf.Abs(x[0]), 0.02f, s + " starts without a click");
                    Assert.Less(Mathf.Abs(x[x.Length - 1]), 0.02f, s + " ends without a click");
                }
                var clip = AudioClip.Create(s.ToString(), x.Length, 1, t.sampleRate, false);
                Assert.IsTrue(clip.SetData(x, 0), s + " loads into an AudioClip");
                UnityEngine.Object.DestroyImmediate(clip);
                Assert.Greater(t.For(s).gain, 0f, s + " has a gain in audio.json");
                Assert.LessOrEqual(t.For(s).gain, 0.6f, s + " stays conservative");
            }
            TestContext.WriteLine(table.ToString());
        }

        [Test]
        public void EveryAttackerTowerAndAbilityMapsToASound()
        {
            var t = AudioTuning.Load();
            foreach (var s in t.sounds) Assert.IsTrue(Enum.TryParse(s.id, out Sound _), "audio.json sound " + s.id);
            foreach (var list in new[] { t.weapons, t.towers, t.abilities })
                foreach (var m in list) Assert.IsTrue(Enum.TryParse(m.sound, out Sound _), "audio.json maps " + m.id + " to " + m.sound);
            Assert.AreEqual(SoundCount - 2, t.sounds.Count, "every one-shot has its own line in audio.json");

            var d = DefsLoader.Load();
            var events = new AudioEvents(t);
            foreach (var u in d.units) Assert.IsTrue(t.Weapon(u.id, out _), "unit " + u.id + " has a weapon sound");
            foreach (var h in d.heroes)
            {
                Assert.IsTrue(t.Weapon(h.unit.id, out _), "hero " + h.id + " has a weapon sound");
                Assert.IsTrue(t.Ability(h.ability.kind, out _), "ability " + h.ability.kind + " has a cast sound");
            }
            foreach (var u in d.lane.campUnits) Assert.IsTrue(t.Weapon(u.id, out _), "monster " + u.id + " has a sound");
            foreach (var b in d.buildings) if (b.towerDamage > 0) Assert.IsTrue(t.Tower(b.id, out _), "tower " + b.id + " has a shot");
            // Units added later still sound: by their stats.
            Assert.AreEqual(Sound.ShotRifle, events.WeaponOf(new UnitDef { id = "new", range = 5000 }));
            Assert.AreEqual(Sound.Melee, events.WeaponOf(new UnitDef { id = "new", range = 1000 }));
        }

        [Test]
        public void DistanceAndZoomQuietenTheWorld()
        {
            var l = new ListenerTuning();
            var pose = new ListenerPose { Focus = Vector3.zero, Height = 24f, Right = Vector3.right };
            float near = SoundDirector.Attenuation(Vector3.zero, pose, l, out _);
            float mid = SoundDirector.Attenuation(new Vector3(15f, 0f, 0f), pose, l, out float pan);
            float far = SoundDirector.Attenuation(new Vector3(80f, 0f, 0f), pose, l, out _);
            Assert.Greater(near, mid); Assert.Greater(mid, 0f); Assert.AreEqual(0f, far);
            Assert.Greater(pan, 0f, "a sound to the right pans right");
            pose.Height = l.maxHeight;
            Assert.Less(SoundDirector.Attenuation(Vector3.zero, pose, l, out _), near, "zoomed out is quieter");
        }

        /// <summary>
        /// A Badlands 5v5 with bots on both sides: every sound the sim's events ask for goes through the director as if
        /// played right under the camera (the loudest case), and the samples are mixed offline with the beds. The voice
        /// caps hold every tick and the mixed peak stays under full scale.
        /// </summary>
        [Test]
        public void AFiveVersusFiveFightStaysWithinTheVoiceLimitsAndDoesNotClip()
        {
            var t = AudioTuning.Load();
            var d = DefsLoader.Load();
            int n = SoundCount, rate = t.sampleRate;
            var samples = new float[n][];
            var peaks = new float[n];
            var secs = new float[n];
            for (int i = 0; i < n; i++)
            {
                samples[i] = Synth.Make((Sound)i, rate);
                var st = ClipStats.Of(samples[i], rate);
                peaks[i] = st.Peak; secs[i] = st.Seconds;
            }
            var director = new SoundDirector(t, peaks, secs);
            Assert.Less(director.BedAmp, t.mixBudget * 0.5f, "the beds leave room for the game");

            var session = new MatchSession(MapLayout.Badlands, 3, 5, 0, d) { BotPlaysHuman = true };
            var events = new AudioEvents(t);
            events.Reset(session.Match, 0);
            var list = new List<AudioEvent>();
            var requested = new int[n];
            var played = new int[n];
            var pose = new ListenerPose { Everywhere = true };

            int ring = rate * 8;
            var mix = new float[ring];
            long done = 0;
            float mixPeak = 0f, worstUsed = 0f;
            int worstVoices = 0, busiestTick = 0;
            var music = samples[(int)Sound.Music];
            var wind = samples[(int)Sound.Wind];

            const int ticks = 3600;
            for (int tick = 1; tick <= ticks && session.Match.State.Winner == Winner.None; tick++)
            {
                session.Step();
                double now = tick * 0.1;
                long upto = (long)(now * rate);
                for (long i = done; i < upto; i++)
                {
                    int r = (int)(i % ring);
                    float v = mix[r] + music[i % music.Length] * t.musicGain + wind[i % wind.Length] * t.windGain;
                    mixPeak = Mathf.Max(mixPeak, Mathf.Abs(v));
                    mix[r] = 0f;
                }
                done = upto;

                list.Clear();
                events.Collect(session.Match, list);
                busiestTick = Math.Max(busiestTick, list.Count);
                for (int e = 0; e < list.Count; e++)
                {
                    requested[(int)list[e].Sound]++;
                    if (!director.Plan(list[e], now, pose, tick * 64 + e, out var pv)) continue;
                    played[(int)pv.Sound]++;
                    var src = samples[(int)pv.Sound];
                    long at = (long)((now + pv.Delay) * rate);
                    for (int j = 0; ; j++)
                    {
                        double sj = j * pv.Pitch;
                        int k = (int)sj;
                        if (k + 1 >= src.Length) break;
                        float s = src[k] + (src[k + 1] - src[k]) * (float)(sj - k);
                        mix[(int)((at + j) % ring)] += s * pv.Volume;
                    }
                }
                worstVoices = Math.Max(worstVoices, director.Limiter.ActiveCount(now));
                worstUsed = Mathf.Max(worstUsed, director.Limiter.Used(now));
                for (int s = 0; s < n; s++)
                    Assert.LessOrEqual(director.Limiter.ActiveOf(s, now), t.For((Sound)s).maxVoices, (Sound)s + " voices at tick " + tick);
            }

            var report = new StringBuilder();
            report.AppendFormat("ticks {0}, busiest tick {1} events, most voices {2}/{3}, most budget {4:0.000}/{5:0.000} (+beds {6:0.000}), mixed peak {7:0.000}\n",
                session.Match.State.Tick, busiestTick, worstVoices, t.maxVoices, worstUsed, director.Limiter.Budget, director.BedAmp, mixPeak);
            for (int s = 0; s < n; s++) if (requested[s] > 0) report.AppendFormat("{0} {1}/{2}\n", (Sound)s, played[s], requested[s]);
            TestContext.WriteLine(report.ToString());

            int shots = requested[(int)Sound.ShotPistol] + requested[(int)Sound.ShotRifle] + requested[(int)Sound.ShotShotgun] + requested[(int)Sound.ShotZap] + requested[(int)Sound.Melee];
            Assert.Greater(shots, 500, "there was a real fight");
            Assert.AreEqual(director.Limiter.Budget, worstUsed, 0.01f, "the fight filled the budget, so the limiter was tested");
            Assert.Greater(requested[(int)Sound.HeroDeath], 0, "heroes died");
            Assert.LessOrEqual(worstVoices, t.maxVoices);
            Assert.LessOrEqual(worstUsed, director.Limiter.Budget + 1e-4f);
            Assert.Less(mixPeak, 0.95f, "the mix stays under full scale");
        }

        [UnityTest]
        public IEnumerator TheMatchPlaysSoundWithoutErrors()
        {
            float before = PlayerPrefs.GetFloat(MatchAudio.MasterKey, -1f);
            int mutedBefore = PlayerPrefs.GetInt(MatchAudio.MutedKey, -1);
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = UnityEngine.Object.FindAnyObjectByType<MatchRunner>();
            var audio = runner.GetComponent<MatchAudio>();
            Assert.IsNotNull(audio, "the audio attaches itself to the match");

            // Frame time with the audio on, then off (the same stretch of match, so a rough comparison).
            float on = 0f, off = 0f;
            const int frames = 90;
            for (int i = 0; i < frames; i++) { yield return null; on += Time.unscaledDeltaTime; }
            for (int i = 0; i < 60 && audio.Started == 0; i++) { runner.DebugFastForward(30); yield return null; }
            Assert.Greater(audio.Started, 0, "the fight made sounds");
            audio.enabled = false;
            for (int i = 0; i < frames; i++) { yield return null; off += Time.unscaledDeltaTime; }
            audio.enabled = true;
            TestContext.WriteLine(string.Format("synth {0:0} ms at load; audio's own work {1:0.000} ms/frame; frame {2:0.00} ms with audio, {3:0.00} ms without; voices {4} started, {5} refused; silent device: {6}",
                audio.SynthMs, audio.AverageFrameMs, on / frames * 1000f, off / frames * 1000f, audio.Started, audio.Refused, audio.Silent));

            audio.SetMaster(0.5f);
            Assert.AreEqual(0.5f, PlayerPrefs.GetFloat(MatchAudio.MasterKey), 1e-4f);
            audio.SetMuted(true);
            Assert.AreEqual(0f, AudioListener.volume);
            audio.SetMuted(false);
            Assert.AreEqual(0.5f, AudioListener.volume, 1e-4f);
            audio.PlayGlobal(Sound.UiClick);
            yield return null;
            LogAssert.NoUnexpectedReceived();

            if (before < 0f) PlayerPrefs.DeleteKey(MatchAudio.MasterKey); else PlayerPrefs.SetFloat(MatchAudio.MasterKey, before);
            if (mutedBefore < 0) PlayerPrefs.DeleteKey(MatchAudio.MutedKey); else PlayerPrefs.SetInt(MatchAudio.MutedKey, mutedBefore);
        }
    }
}
