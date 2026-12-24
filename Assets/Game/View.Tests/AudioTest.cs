using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using AgeOfVillages.Sim;
using AgeOfVillages.View;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AgeOfVillages.View.Tests
{
    /// <summary>
    /// Listens to the sound by numbers: every effect variant, ambience bed and music cue is generated and measured
    /// (peak, RMS, DC, clipped samples, spectral centroid, clicks at the ends, seams of loops); the trigger API ignores
    /// unknown ids; a 5v5 fight mixed offline stays inside the voice limits and under full scale; and in a late match
    /// the engine's own work per frame is timed and allocates nothing. With AOV_SOUND_SHOTS=&lt;folder&gt; every clip is
    /// also written as a WAV with a stats table beside it.
    /// </summary>
    public class AudioTest
    {
        // As in MatchSceneSmokeTest: one frame, so startup logs stay out of the scene test's own log scope.
        [UnitySetUp]
        public IEnumerator WaitForStartup()
        {
            yield return null;
        }

        static string ShotDir { get { var d = Environment.GetEnvironmentVariable("AOV_SOUND_SHOTS"); return string.IsNullOrEmpty(d) ? null : d; } }

        static void Keep(StringBuilder table, string id, float[] x, int rate)
        {
            var dir = ShotDir;
            if (dir != null) ClipStats.WriteWav(Path.Combine(dir, id + ".wav"), x, rate);
        }

        static void Table(StringBuilder table, string id, ClipStats s)
        {
            table.AppendFormat("{0,-26} peak {1:0.000} rms {2:0.000} dc {3:0.0000} clip {4} centroid {5,5:0} Hz {6:0.00} s seam {7:0.0000}/{8:0.0000}\n",
                id, s.Peak, s.Rms, s.Dc, s.Clipped, s.Centroid, s.Seconds, s.SeamJump, s.MeanStep);
        }

        static void Flush(StringBuilder table, string name)
        {
            TestContext.WriteLine(table.ToString());
            var dir = ShotDir;
            if (dir != null) File.WriteAllText(Path.Combine(dir, name + ".txt"), table.ToString());
        }

        [Test]
        public void EveryEffectVariantIsAudibleCleanAndNotHarsh()
        {
            var t = AudioTuning.Load();
            int rate = t.sampleRate;
            var table = new StringBuilder();
            for (int i = 0; i < Synth.Count; i++)
            {
                var s = (Sound)i;
                Assert.That(Synth.Variants(s), Is.InRange(3, 5), s + " has 3-5 variants");
                float[] first = null;
                for (int v = 0; v < Synth.Variants(s); v++)
                {
                    string id = Synth.Id(s) + "." + v;
                    var x = Synth.Make(s, v, rate);
                    var st = ClipStats.Of(x, rate);
                    Table(table, id, st);
                    Keep(table, id, x, rate);
                    Assert.IsTrue(st.Finite, id + " has no NaN or infinite samples");
                    Assert.That(st.Peak, Is.InRange(0.3f, 0.75f), id + " is audible and leaves headroom");
                    Assert.AreEqual(0, st.Clipped, id + " never clips");
                    Assert.GreaterOrEqual(st.Rms, 0.03f, id + " has energy");
                    Assert.Less(Mathf.Abs(st.Dc), 0.005f, id + " has no DC offset");
                    Assert.Less(st.Centroid, 5000f, id + " is not harsh");
                    Assert.That(st.Seconds, Is.InRange(0.03f, 4f), id + " is a one-shot");
                    Assert.Less(Mathf.Abs(st.First), 0.02f, id + " starts without a click");
                    Assert.Less(Mathf.Abs(st.Last), 0.02f, id + " ends without a click");
                    if (v == 0) first = x;
                    else
                    {
                        bool differs = x.Length != first.Length;
                        for (int k = 0; k < x.Length && !differs; k += 97) differs = Mathf.Abs(x[k] - first[k]) > 1e-4f;
                        Assert.IsTrue(differs, id + " differs from variant 0");
                    }
                    if (v == 0)
                    {
                        var clip = AudioClip.Create(id, x.Length, 1, rate, false);
                        Assert.IsTrue(clip.SetData(x, 0), id + " loads into an AudioClip");
                        UnityEngine.Object.DestroyImmediate(clip);
                    }
                }
                Assert.That(t.For(s).gain, Is.InRange(0.01f, 0.6f), s + " has a conservative gain in audio.json");
            }
            Flush(table, "effects");
        }

        [Test]
        public void EveryAmbienceBedLoopsSeamlessly()
        {
            int rate = AudioTuning.Load().sampleRate;
            var table = new StringBuilder();
            for (int i = 0; i < Beds.Count; i++)
            {
                var b = (Bed)i;
                var x = Beds.Make(b, rate);
                var st = ClipStats.Of(x, rate);
                Table(table, Beds.Id(b), st);
                Keep(table, Beds.Id(b), x, rate);
                Assert.IsTrue(st.Finite);
                Assert.LessOrEqual(st.Peak, Beds.BedPeak + 1e-4f, b + " peak");
                Assert.AreEqual(0, st.Clipped, b + " never clips");
                Assert.GreaterOrEqual(st.Rms, 0.03f, b + " has energy");
                Assert.Less(Mathf.Abs(st.Dc), 0.005f, b + " has no DC offset");
                Assert.That(st.Seconds, Is.InRange(8f, 30f), b + " loops over seconds");
                Assert.LessOrEqual(st.SeamJump, Mathf.Max(4f * st.MeanStep, 0.01f), b + " wraps without a click");
                Assert.Less(Mathf.Abs(st.HeadRms - st.TailRms), 0.5f * Mathf.Max(st.HeadRms, st.TailRms), b + " keeps its level across the seam");
            }
            Flush(table, "beds");
        }

        // The owner heard "a lot of strange noises" in the music: low strings buzzed for seconds (their overtones never
        // died away) and every drum hit and bell was cut off while still sounding, which clicked.
        [Test]
        public void StringsDoNotBuzzAndDrumsAndBellsRingOut()
        {
            const int rate = 44100;
            foreach (var ins in new[] { Instrument.Guitar, Instrument.Banjo, Instrument.Bass })
                foreach (int midi in new[] { 38, 45, 50, 57 })
                {
                    var x = new float[rate * 3]; var rng = new Rng(5);
                    float hz = Dsp.Hz(midi);
                    Instruments.Note(ins, x, 0, rate, hz, 1f, 0.8f, 0f, ref rng);
                    var later = new float[rate / 2]; Array.Copy(x, rate / 2, later, 0, later.Length);
                    Assert.Less(ClipStats.SpectralCentroid(later, rate), hz * 5f, ins + " " + midi + " half a second on is the note, not a buzz above it");
                    Assert.Less(ClipStats.Of(x, rate).Peak, 1f, ins + " " + midi + " level");
                }
            foreach (var c in new[] { (Instrument.Drum, 0.6f), (Instrument.Bell, 2.5f) })
            {
                var x = new float[rate * 3]; var rng = new Rng(5);
                Instruments.Note(c.Item1, x, 0, rate, 293.66f, 0.3f, 1f, 0f, ref rng);
                float last = 0f; int end = (int)(c.Item2 * rate);
                for (int i = end - 100; i < end; i++) last = Mathf.Max(last, Mathf.Abs(x[i]));
                Assert.Less(last, 0.002f, c.Item1 + " has rung out before it stops");
            }
        }

        [Test]
        public void EveryMusicCueRendersWithinBoundsAndTheLayersLoopInStep()
        {
            int rate = AudioTuning.Load().sampleRate;
            var table = new StringBuilder();
            var town = Score.Of(Cue.Town); var tension = Score.Of(Cue.Tension);
            Assert.AreEqual(town.Bpm, tension.Bpm, "the match layers share a tempo");
            Assert.AreEqual(town.Bars, tension.Bars, "and a length, so they cross-fade bar for bar");
            for (int i = 0; i < Score.Count; i++)
            {
                var c = (Cue)i;
                var p = Score.Of(c);
                foreach (var part in p.Parts)
                    Assert.LessOrEqual(Score.Steps(part.Pattern), p.Bars * 4 * part.StepsPerBeat, c + " " + part.Ins + " fits its bars");
                var x = Score.Render(c, rate);
                var st = ClipStats.Of(x, rate);
                Table(table, "music." + Score.Id(c), st);
                Keep(table, "music." + Score.Id(c), x, rate);
                Assert.IsTrue(st.Finite);
                Assert.That(st.Peak, Is.InRange(0.3f, 0.75f), c + " peak");
                Assert.AreEqual(0, st.Clipped, c + " never clips");
                Assert.GreaterOrEqual(st.Rms, 0.03f, c + " has energy");
                Assert.Less(Mathf.Abs(st.Dc), 0.005f, c + " has no DC offset");
                Assert.Less(st.Centroid, 3000f, c + " is warm, not shrill");
                if (p.Loop)
                {
                    Assert.AreEqual((int)Math.Round(p.Seconds * rate), x.Length, c + " is exactly its bars long");
                    Assert.LessOrEqual(st.SeamJump, Mathf.Max(4f * st.MeanStep, 0.01f), c + " wraps without a click");
                }
                else
                {
                    Assert.Less(Mathf.Abs(st.First), 0.02f, c + " starts clean");
                    Assert.Less(Mathf.Abs(st.Last), 0.02f, c + " ends clean");
                }
            }
            Flush(table, "music");
        }

        [Test]
        public void StringIdsRoundTripAndUnknownIdsAreIgnored()
        {
            var seen = new HashSet<string>();
            for (int i = 0; i < Synth.Count; i++)
            {
                var id = Synth.Id((Sound)i);
                Assert.IsTrue(seen.Add(id), "unique id " + id);
                Assert.IsTrue(Synth.TryParse(id, out var s) && s == (Sound)i, id);
                Assert.IsTrue(Sfx.Has(id));
            }
            for (int i = 0; i < Score.Count; i++) Assert.IsTrue(Music.Has(Score.Id((Cue)i)) && Score.TryParse(Score.Id((Cue)i), out var c) && c == (Cue)i);
            for (int i = 0; i < Beds.Count; i++) Assert.IsTrue(Ambience.Has(Beds.Id((Bed)i)));
            Assert.IsTrue(Music.Has("highNoon") && Music.Has("compact") && Music.Has("saints") && Music.Has("kin") && Music.Has("dominion"));
            Assert.IsFalse(Sfx.Has("nope") || Sfx.Has(null) || Music.Has("nope") || Ambience.Has("nope"));
            Assert.DoesNotThrow(() => { Sfx.Play("nope"); Sfx.PlayAt("nope", Vector3.zero); Sfx.Play((string)null); Music.Cue("nope"); Music.Cue((string)null); Ambience.SetWind("nope"); });
            Assert.AreEqual(-1, Ambience.AddEmitter("nope", Vector3.zero));
        }

        [Test]
        public void EveryAttackerTowerAndAbilityMapsToASound()
        {
            var t = AudioTuning.Load();
            foreach (var s in t.sounds) Assert.IsTrue(Synth.TryParse(s.id, out _), "audio.json sound " + s.id);
            foreach (var list in new[] { t.weapons, t.towers, t.abilities })
                foreach (var m in list) Assert.IsTrue(Synth.TryParse(m.sound, out _), "audio.json maps " + m.id + " to " + m.sound);
            Assert.AreEqual(Synth.Count, t.sounds.Count, "every effect has its own line in audio.json");
            foreach (var m in t.maps) Assert.IsTrue(Beds.TryParse(m.wind, out _) && Enum.TryParse(m.layout, out MapLayout _), "map wind " + m.layout);
            Assert.AreNotEqual(t.WindFor("OneLane"), t.WindFor("Badlands"), "maps sound different");
            foreach (var l in Enum.GetNames(typeof(MapLayout))) Assert.IsTrue(t.maps.Exists(m => m.layout == l), l + " has its own wind line");

            var d = DefsLoader.Load();
            foreach (var u in d.units) Assert.IsTrue(t.Weapon(u.id, out _), "unit " + u.id + " has a weapon sound");
            foreach (var h in d.heroes)
            {
                Assert.IsTrue(t.Weapon(h.unit.id, out _), "hero " + h.id + " has a weapon sound");
                Assert.IsTrue(t.Ability(h.ability.kind, out _), "ability " + h.ability.kind + " has a cast sound");
            }
            foreach (var u in d.lane.campUnits) Assert.IsTrue(t.Weapon(u.id, out _), "monster " + u.id + " has a sound");
            foreach (var b in d.buildings) if (b.towerDamage > 0) Assert.IsTrue(t.Tower(b.id, out _), "tower " + b.id + " has a shot");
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
        /// played right under the camera (the loudest case), and the samples (the chosen variants) are mixed offline with
        /// both music layers and the wind. The voice caps hold every tick and the mixed peak stays under full scale.
        /// </summary>
        [Test]
        public void AFiveVersusFiveFightStaysWithinTheVoiceLimitsAndDoesNotClip()
        {
            var t = AudioTuning.Load();
            var d = DefsLoader.Load();
            int n = Synth.Count, rate = t.sampleRate;
            var samples = new float[n][][];
            var peaks = new float[n];
            var secs = new float[n];
            for (int i = 0; i < n; i++)
            {
                samples[i] = new float[Synth.Variants((Sound)i)][];
                for (int v = 0; v < samples[i].Length; v++)
                {
                    samples[i][v] = Synth.Make((Sound)i, v, rate);
                    var st = ClipStats.Of(samples[i][v], rate);
                    peaks[i] = Mathf.Max(peaks[i], st.Peak); secs[i] = Mathf.Max(secs[i], st.Seconds);
                }
            }
            var director = new SoundDirector(t, peaks, secs, SoundDirector.BedsPeak(t));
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
            float mixPeak = 0f, worstUsed = 0f, worstCombat = 0f;
            int worstVoices = 0, busiestTick = 0;
            var town = Score.Render(Cue.Town, rate);
            var tension = Score.Render(Cue.Tension, rate);
            var wind = Beds.Make(Bed.WindDesert, rate);
            float musicGain = t.music.gain, under = t.music.townUnderTension;

            const int ticks = 3600;
            for (int tick = 1; tick <= ticks && session.Match.State.Winner == Winner.None; tick++)
            {
                session.Step();
                double now = tick * 0.1;
                long upto = (long)(now * rate);
                // The worst case for the beds: tension fully in, the town layer under it, the wind.
                for (long i = done; i < upto; i++)
                {
                    int r = (int)(i % ring);
                    float v = mix[r] + (tension[i % tension.Length] + town[i % town.Length] * under) * musicGain + wind[i % wind.Length] * t.ambience.windGain;
                    mixPeak = Mathf.Max(mixPeak, Mathf.Abs(v));
                    mix[r] = 0f;
                }
                done = upto;

                list.Clear();
                events.Collect(session.Match, list);
                worstCombat = Mathf.Max(worstCombat, events.Combat);
                busiestTick = Math.Max(busiestTick, list.Count);
                for (int e = 0; e < list.Count; e++)
                {
                    requested[(int)list[e].Sound]++;
                    if (!director.Plan(list[e], now, pose, tick * 64 + e, out var pv)) continue;
                    played[(int)pv.Sound]++;
                    var src = samples[(int)pv.Sound][pv.Variant];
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
            report.AppendFormat("ticks {0}, busiest tick {1} events, most voices {2}/{3}, most budget {4:0.000}/{5:0.000} (+beds {6:0.000}), mixed peak {7:0.000}, fight level peak {8:0.0}\n",
                session.Match.State.Tick, busiestTick, worstVoices, t.maxVoices, worstUsed, director.Limiter.Budget, director.BedAmp, mixPeak, worstCombat);
            for (int s = 0; s < n; s++) if (requested[s] > 0) report.AppendFormat("{0} {1}/{2}\n", Synth.Id((Sound)s), played[s], requested[s]);
            TestContext.WriteLine(report.ToString());

            int shots = requested[(int)Sound.ShotPistol] + requested[(int)Sound.ShotRifle] + requested[(int)Sound.ShotShotgun] + requested[(int)Sound.ShotZap] + requested[(int)Sound.Melee];
            Assert.Greater(shots, 500, "there was a real fight");
            Assert.AreEqual(director.Limiter.Budget, worstUsed, 0.01f, "the fight filled the budget, so the limiter was tested");
            Assert.Greater(requested[(int)Sound.HeroDeath], 0, "heroes died");
            Assert.Greater(requested[(int)Sound.Footsteps], 0, "units walked");
            Assert.Greater(worstCombat, t.music.tensionAt, "the heroes' fight brings the tension layer fully in");
            Assert.LessOrEqual(worstVoices, t.maxVoices);
            Assert.LessOrEqual(worstUsed, director.Limiter.Budget + 1e-4f);
            Assert.Less(mixPeak, 0.95f, "the mix stays under full scale");
        }

        static IEnumerator WaitReady(AudioEngine engine, params Cue[] cues)
        {
            foreach (var c in cues) engine.Prepare(c);
            float giveUp = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < giveUp)
            {
                bool all = engine.Ready;
                foreach (var c in cues) all &= engine.CueReady(c);
                if (all) yield break;
                yield return null;
            }
            Assert.Fail("the sound was made within a minute (worker synth so far " + engine.SynthMs + " ms, effects ready " + engine.Ready + ")");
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
            var engine = audio.Engine;
            Assert.IsNotNull(engine, "the engine is up");
            yield return WaitReady(engine, Cue.Town, Cue.Tension);
            engine.ResetStats();
            for (int i = 0; i < 60 && engine.Started == 0; i++) { runner.DebugFastForward(30); yield return null; }
            Assert.Greater(engine.Started, 0, "the fight made sounds");
            Assert.AreEqual("Match", engine.MusicMode);
            for (int i = 0; i < 30; i++) yield return null;
            Assert.Greater(engine.TownLevel, 0f, "the town layer plays");

            audio.SetMaster(0.5f);
            Assert.AreEqual(0.5f, PlayerPrefs.GetFloat(MatchAudio.MasterKey), 1e-4f);
            audio.SetMuted(true);
            Assert.AreEqual(0f, AudioListener.volume);
            audio.SetMuted(false);
            Assert.AreEqual(0.5f, AudioListener.volume, 1e-4f);
            int started = engine.Started;
            Sfx.Play("ui.click");
            Assert.AreEqual(started + 1, engine.Started, "a known id plays");
            Sfx.Play("no.such.sound"); Music.Cue("noSuchCue"); Ambience.SetWind("no.such.wind");
            Assert.AreEqual(started + 1, engine.Started, "unknown ids are ignored");
            yield return null;
            LogAssert.NoUnexpectedReceived();

            if (before < 0f) PlayerPrefs.DeleteKey(MatchAudio.MasterKey); else PlayerPrefs.SetFloat(MatchAudio.MasterKey, before);
            if (mutedBefore < 0) PlayerPrefs.DeleteKey(MatchAudio.MutedKey); else PlayerPrefs.SetInt(MatchAudio.MutedKey, mutedBefore);
        }

        // The town board, the play style, the bargains, a hero's and the town's window opened in silence (24 Dec).
        [UnityTest, Timeout(300000)]
        public IEnumerator EveryWindowOfTheCoreGameOpensAndClosesWithTheDrawer()
        {
            var last = typeof(SkirmishSetup).GetProperty("Last");
            last.SetValue(null, new SkirmishSetup { Layout = MapLayout.Badlands, PlayerRace = "hag", RivalRace = "human", HouseRules = "stream" });
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = UnityEngine.Object.FindAnyObjectByType<MatchRunner>();
            var hud = UnityEngine.Object.FindAnyObjectByType<HudController>();
            var engine = runner.GetComponent<MatchAudio>().Engine;
            yield return WaitReady(engine);
            yield return new WaitForSecondsRealtime(2.5f); // the engine looks for the windows once a second
            var silent = new List<string>();
            foreach (var (name, turn) in new (string, Action<bool>)[]
            {
                ("the town board", StreamBoard.SetOpen), ("the play style", BuildBoardHud.SetOpen), ("the bargains", on => DeepRacesHud.Toggle()),
                ("a hero", on => hud.State.SetHero(on)), ("the town", on => hud.State.SetTown(on)),
            })
                foreach (bool on in new[] { true, false })
                {
                    turn(on);
                    bool heard = false;
                    for (int f = 0; f < 20 && !heard; f++)
                    {
                        yield return null;
                        heard = engine.Director.Limiter.ActiveOf((int)(on ? Sound.UiOpen : Sound.UiClose), Time.realtimeSinceStartupAsDouble) > 0;
                    }
                    if (!heard) silent.Add(name + (on ? " opens" : " closes"));
                    yield return new WaitForSecondsRealtime(0.5f);
                }
            last.SetValue(null, null);
            Assert.IsEmpty(silent, string.Join(", ", silent));
        }

        /// <summary>
        /// The tension layer comes in with the fight, High noon holds the layers silent under its tolls, and a big moment
        /// ducks the music.
        /// </summary>
        [UnityTest]
        public IEnumerator TheMusicFollowsTheFightAndHighNoonHoldsItsSilence()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = UnityEngine.Object.FindAnyObjectByType<MatchRunner>();
            var engine = runner.GetComponent<MatchAudio>().Engine;
            yield return WaitReady(engine, Cue.Town, Cue.Tension, Cue.HighNoon);
            runner.Paused = true;
            yield return null;

            engine.SetIntensity(1f);
            float until = Time.realtimeSinceStartup + 4f;
            while (Time.realtimeSinceStartup < until) yield return null;
            Assert.Greater(engine.TensionLevel, 0.9f, "the tension layer is in");
            Assert.Less(engine.TownLevel, 0.6f, "the town layer steps back under it");

            Music.Cue("highNoon");
            until = Time.realtimeSinceStartup + 2f;
            while (Time.realtimeSinceStartup < until) yield return null;
            Assert.IsTrue(engine.InSilence, "the cue holds its silence");
            Assert.IsTrue(engine.StingPlaying, "the bells toll");
            Assert.Less(engine.TensionLevel + engine.TownLevel, 0.05f, "the layers are silent under it");

            engine.Duck(2f);
            until = Time.realtimeSinceStartup + 0.4f;
            while (Time.realtimeSinceStartup < until) yield return null;
            Assert.Less(engine.DuckLevel, 0.8f, "a big moment ducks the music");
            runner.Paused = false;
            LogAssert.NoUnexpectedReceived();
        }

        /// <summary>
        /// A late Badlands match: the engine's own main-thread work (planning and starting voices, music, ambience) is
        /// timed per frame over a busy stretch, and it allocates nothing.
        /// </summary>
        [UnityTest]
        public IEnumerator InALateMatchTheMixerIsCheapAndAllocatesNothing()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = UnityEngine.Object.FindAnyObjectByType<MatchRunner>();
            var audio = runner.GetComponent<MatchAudio>();
            var engine = audio.Engine;
            yield return WaitReady(engine, Cue.Town, Cue.Tension);
            // Late: about nine minutes in, then a few frames so every map and pool is warm.
            for (int i = 0; i < 18 && runner.Match.State.Winner == Winner.None; i++) { runner.DebugFastForward(300); yield return null; }
            runner.DebugFastForward(60);
            for (int i = 0; i < 10; i++) yield return null;

            engine.ResetStats();
            long eventsAlloc = audio.TickAllocatedBytes;
            int requested = audio.Requested, maxUnits = 0;
            const int frames = 240;
            for (int i = 0; i < frames && runner.Match.State.Winner == Winner.None; i++)
            {
                runner.DebugFastForward(2);
                maxUnits = Mathf.Max(maxUnits, runner.Match.State.Units.Count);
                yield return null;
            }
            long eventsAllocDuring = audio.TickAllocatedBytes - eventsAlloc;
            string line = string.Format("late match tick {0}, units up to {1}, events {2} over {3} frames; engine {4:0.0000} ms/frame, allocated {5} B; event diff {6:0.0000} ms/tick, allocated {7} B; voices started {8}, refused {9}; silent device: {10}; synth {11:0} ms on the worker",
                runner.Match.State.Tick, maxUnits, audio.Requested - requested, engine.Frames, engine.AverageFrameMs, engine.AllocatedBytes,
                audio.AverageTickMs, eventsAllocDuring, engine.Started, engine.Refused, engine.Silent, engine.SynthMs);
            TestContext.WriteLine(line);
            var dir = ShotDir;
            if (dir != null) File.WriteAllText(Path.Combine(dir, "late-match-cpu.txt"), line + "\n");
            long g0 = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
            var probe = new byte[4000];
            long g1 = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
            Assert.GreaterOrEqual(g1 - g0, probe.Length, "the allocation gauge sees allocations, so 0 below means none");
            Assert.Greater(audio.Requested - requested, 100, "the late match was busy");
            Assert.AreEqual(0, engine.AllocatedBytes, "the mixer allocates nothing per frame");
            Assert.Less(eventsAllocDuring, 4096, "the event diff allocates (next to) nothing");
            Assert.Less(engine.AverageFrameMs, 0.5f, "the mixer is cheap");
            LogAssert.NoUnexpectedReceived();
        }
    }
}
