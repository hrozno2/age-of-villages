using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AgeOfVillages.Sim;
using AgeOfVillages.View.Cine;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    /// <summary>
    /// The music and the mix as a player meets them: when a song plays and which, one sound for one click, the volumes, the
    /// small sign for the sound keys, and that a new sound device takes nothing away. Nothing is ever heard: the sound is off.
    /// </summary>
    public class MusicMixTest
    {
        static readonly string[] Volumes = { "settings-music", "settings-effects", "settings-voices" };
        KeptPrefs kept;

        [SetUp]
        public void SetUp()
        {
            kept = new KeptPrefs(MatchAudio.MasterKey, MatchAudio.MutedKey, SoundSettings.MusicKey, SoundSettings.FxKey, SoundSettings.AmbienceKey, SoundSettings.UiKey, "audio.voice", GameSettings.TutorialOfferedKey);
            foreach (var k in new[] { MatchAudio.MasterKey, MatchAudio.MutedKey, SoundSettings.MusicKey, SoundSettings.FxKey, SoundSettings.AmbienceKey, SoundSettings.UiKey, "audio.voice" }) PlayerPrefs.DeleteKey(k);
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            GameSettings.SetMuted(true); // nothing is heard; what plays, and how loud, is read from the sources
            SoundSettings.Reload();
        }

        [TearDown]
        public void TearDown()
        {
            CineSettings.ForceAuto = null;
            Time.timeScale = 1f;
            kept.Dispose();
            SoundSettings.Reload();
            GameSettings.ApplyVolume();
        }

        // ---------------- What the match tells the music ----------------

        static MatchSession Session()
        {
            var ses = new MatchSession(MapLayout.Badlands, 5, 5, 0, DefsLoader.Load(), objective: null, houseRules: "stream");
            for (int i = 0; i < 100; i++) ses.Step();
            return ses;
        }

        [Test]
        public void HighNoonRingsOnceAndNotEveryMinuteAfterIt()
        {
            var ses = Session();
            var m = ses.Match;
            var ev = new AudioEvents(AudioTuning.Load());
            ev.Reset(m, 0);
            var heard = new List<AudioEvent>();
            int bells = 0, cues = 0, noon = LaneSystem.HighNoonStart(m.State, m.Defs);
            for (int minute = 0; minute < 6; minute++)
            {
                m.State.Tick = noon + minute * 600 - 2;
                for (int i = 0; i < 4; i++)
                {
                    ses.Step();
                    heard.Clear();
                    ev.Collect(m, heard);
                    bells += heard.Count(e => e.Sound == Sound.HighNoonBell);
                    if (ev.HighNoonNow) cues++;
                }
            }
            Assert.AreEqual(1, bells, "the bell in six minutes");
            Assert.AreEqual(1, cues, "the fanfare, which stops the music");
        }

        [Test]
        public void ShootingAtMonstersIsNoFightForTheMusic()
        {
            var ses = Session();
            var m = ses.Match;
            var s = m.State;
            while (s.Tick < 1200 && !s.Units.Exists(u => u.Owner == Camps.Neutral)) ses.Step();
            var ev = new AudioEvents(AudioTuning.Load());
            var ours = HeroSystem.HeroUnit(s, s.Heroes.First(h => h.Owner == 0 && HeroSystem.HeroUnit(s, h) != null));
            var theirs = HeroSystem.HeroUnit(s, s.Heroes.First(h => h.Owner == 1 && HeroSystem.HeroUnit(s, h) != null));
            var monster = s.Units.First(u => u.Owner == Camps.Neutral);
            float Blows(Unit by, Unit at)
            {
                ev.Reset(m, 0);
                by.TargetEntityId = at.Id;
                for (int i = 0; i < 20; i++) { by.Cooldown = i % 2 == 0 ? 0 : 10; ev.Collect(m, new List<AudioEvent>()); }
                return ev.Combat;
            }
            Assert.Less(Blows(ours, monster), 0.5f, "ten blows on a monster");
            Assert.Greater(Blows(ours, theirs), 5f, "ten blows on an enemy hero");
            Assert.Greater(Blows(theirs, ours), 5f, "ten blows on our hero");
        }

        [Test]
        public void ADrawIsNoDefeat()
        {
            var ses = Session();
            var ev = new AudioEvents(AudioTuning.Load());
            ev.Reset(ses.Match, 0);
            ses.Match.State.Winner = Winner.Draw;
            ev.Collect(ses.Match, new List<AudioEvent>());
            Assert.AreNotEqual(0, ev.EndedNow, "the match is over");
            Assert.AreNotEqual(-1, ev.EndedNow, "but not lost");
        }

        // ---------------- The songs ----------------

        [Test]
        public void EverySongHasARestAfterItAndACalmSongAFightBrokeOffGoesOn()
        {
            var music = new MatchMusic(new MusicTuning { rise = 3f, fall = 7f, fade = 2f, rest = 35f, fightOver = 0.2f, fightFrom = new[] { 0f, 52f } }, new[] { 100f, 60f }, new[] { 70f, 107f });
            void Run(float seconds, float fight) { for (int i = 0; i < seconds * 10f; i++) music.Step(0.1f, fight, false); }
            music.Begin();
            Run(20f, 0f);
            Assert.AreEqual(1f, music.Calm.Level, 1e-3f, "a calm song opens the match");
            Run(10f, 0.9f);
            Assert.AreEqual(0f, music.Fight.Level, "a skirmish is no fight");
            Run(4f, 1f);
            Assert.AreEqual(1f, music.Fight.Level, 1e-3f, "the fight has its song");
            Assert.AreEqual(0f, music.Calm.Level, "alone");
            float broken = music.Calm.At;
            Run(8f, 0.1f);
            Assert.AreEqual(0f, music.Fight.Level, "the fight is over");
            Run(20f, 0.1f);
            Assert.AreEqual(0f, music.Calm.Level + music.Fight.Level, "a rest");
            Run(12f, 0.1f);
            Assert.AreEqual(0, music.Calm.Song, "then the calm song again");
            Assert.AreEqual(1f, music.Calm.Level, 1e-3f);
            Assert.Greater(music.Calm.At, broken, "from where the fight broke it off");
            Run(100f - music.Calm.At + 20f, 0f);
            Assert.AreEqual(0f, music.Calm.Level, "a song that is over is followed by a rest");
            Run(20f, 0f);
            Assert.AreEqual(1, music.Calm.Song, "and then by the next one");
            Assert.AreEqual(1f, music.Calm.Level, 1e-3f);
            Run(40f, 1f);
            Assert.AreEqual(1f, music.Fight.Level, 1e-3f);
            Assert.AreEqual(1, music.Fight.Song, "the next fight has the other song");
            Assert.AreEqual(92f, music.Fight.At, 0.5f, "which begins where it is a fight song");
            Run(20f, 1f);
            Assert.AreEqual(0f, music.Calm.Level + music.Fight.Level, "and even in a long fight a rest follows");
        }

        [Test]
        public void AMatchWithoutSongsIsJustQuiet()
        {
            var music = new MatchMusic(new MusicTuning(), new float[0], new float[0]);
            music.Begin();
            for (int i = 0; i < 2000; i++) music.Step(0.1f, i % 600 < 300 ? 1f : 0f, i % 900 > 800);
            Assert.AreEqual(0f, music.Calm.Level + music.Fight.Level);
        }

        [Test]
        public void TheLastStepOfTheMixLiftsItAndNothingClips()
        {
            var quiet = new[] { 0.01f, -0.02f, 0.03f, 0f };
            Assert.AreEqual(1f, Loudness.Lift(quiet, 2, 5f, 1f), "nothing to hold down");
            Assert.That(quiet, Is.EqualTo(new[] { 0.05f, -0.1f, 0.15f, 0f }).Within(1e-6f));
            var loud = Enumerable.Range(0, 20000).Select(i => Mathf.Sin(i * 0.05f)).ToArray();
            float held = Loudness.Lift(loud, 2, 5f, 1f);
            Assert.LessOrEqual(loud.Max(v => Mathf.Abs(v)), 0.8901f, "a mix five times too loud stays under full scale");
            Assert.Less(held, 0.5f);
            Assert.AreEqual(1f, Loudness.Lift(new float[44100], 2, 5f, held), 1e-3f, "half a second later all of the lift is back");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator ACalmSongIsFollowedByARestAndAFightSongIsLoudFromItsStart()
        {
            yield return InAMatch();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var engine = AudioEngine.Instance;
            var wrong = new List<string>();
            runner.Paused = true; // the fight level is the test's now

            yield return Until(() => Song("town") != null, 10f);
            var calm = Song("town");
            Assert.IsNotNull(calm, "a calm song opens the match");
            calm.time = calm.clip.length - 4f;
            yield return Wait(7f);
            if (Song("") != null) wrong.Add("after a calm song " + Song("").clip.name + " plays at once, without a rest");

            for (int i = 0; i < 2; i++)
            {
                engine.BeginMatch();
                engine.SetIntensity(1f);
                yield return Until(() => Song("fight") != null, 10f);
                var song = Song("fight");
                Assert.IsNotNull(song, "a fight has its song");
                if (song.clip.name == "fight2" && song.time < 45f) wrong.Add("fight2 starts at second " + song.time.ToString("0") + ", and is soft until second 50");
                yield return Wait(3.5f);
                Assert.IsNull(Song("town"), "no calm song under it");
                engine.SetIntensity(0f);
                yield return Until(() => Song("fight") == null, 12f);
            }
            Assert.IsEmpty(wrong, string.Join("; ", wrong));
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator TheEndScreenHasQuietMusic([Values(Winner.Draw, Winner.Player0)] Winner winner)
        {
            yield return InAMatch();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            runner.Match.State.Winner = winner;
            typeof(MatchRunner).GetMethod("StepOnce", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(runner, new object[] { false });
            yield return Until(() => Playing("victory") != null || Playing("defeat") != null, winner == Winner.Draw ? 2f : 60f); // the piece may still have to be made
            Assert.IsNull(Playing("defeat"), "no defeat song when nobody lost");
            Assert.AreEqual(winner == Winner.Player0, Playing("victory") != null, "the piece for a win, only for a win");
            if (winner == Winner.Player0) Playing("victory").time = Playing("victory").clip.length - 0.5f;
            yield return Until(() => Song("title") != null && Song("title").volume > 0.03f, 8f);
            Assert.IsNotNull(Song("title"), "music while the player reads the end screen");
        }

        // ---------------- A new sound device ----------------

        // What Unity does when headphones are plugged in, by its own switch for it.
        [UnityTest, Timeout(240000)]
        public IEnumerator ANewSoundDeviceTakesNothingAway()
        {
            yield return InAMatch();
            var engine = AudioEngine.Instance;
            yield return Until(() => Playing("amb.wind") != null && Song("town") != null, 60f);
            Assert.IsTrue(Playing("amb.wind") != null && HasSound(Playing("amb.wind").clip), "the wind blows before");
            yield return Wait(4f);
            float at = Song("town").time, since = Time.realtimeSinceStartup;
            // Twice in a moment, as a wireless headset does it: the second comes while the clips are being made again.
            AudioSettings.Reset(AudioSettings.GetConfiguration());
            yield return Wait(0.3f);
            AudioSettings.Reset(AudioSettings.GetConfiguration());
            yield return Wait(1f);
            yield return Until(() => Playing("amb.wind") != null && HasSound(Playing("amb.wind").clip) && Song("town") != null, 60f);
            Debug.Log("[music-mix] the wind blows again after " + (Time.realtimeSinceStartup - since).ToString("0.0") + " s");
            Assert.IsNotNull(Song("town"), "the song goes on");
            Assert.Greater(Song("town").time, at, "from where it was");
            Assert.IsNotNull(Playing("amb.wind"), "the wind blows on");
            Assert.IsTrue(HasSound(Playing("amb.wind").clip), "and can be heard");
            string click = Synth.Id(Sound.UiClick);
            yield return Until(() => { engine.Play(Sound.UiClick, true, Vector3.zero); return Playing(click) != null && HasSound(Playing(click).clip); }, 30f);
            Assert.IsNotNull(Playing(click), "a click still plays");
            Assert.IsTrue(HasSound(Playing(click).clip), "and can be heard");
            yield return Until(() => engine.Ready, 90f);
            Debug.Log("[music-mix] every effect is back after " + (Time.realtimeSinceStartup - since).ToString("0.0") + " s");
            Assert.IsTrue(engine.Ready, "every effect is back");
        }

        // ---------------- One sound for one thing ----------------

        [UnityTest, Timeout(180000)]
        public IEnumerator OneClickInTheMenuIsOneClick()
        {
            yield return InTheMenu();
            var engine = AudioEngine.Instance;
            var root = Object.FindAnyObjectByType<MainMenu>().GetComponent<UIDocument>().rootVisualElement;
            var wrong = new List<string>();
            var settings = root.Q<Button>("menu-settings");
            int clicks = 0;
            settings.RegisterCallback<ClickEvent>(_ => clicks++);

            int before = engine.Started;
            var move = new Event { type = EventType.MouseMove, mousePosition = settings.worldBound.center };
            using (var e = PointerMoveEvent.GetPooled(move)) { e.target = settings; settings.SendEvent(e); }
            yield return Wait(0.3f);
            Note(wrong, "the pointer over a button", engine.Started - before);

            // The settings open under the resting pointer, and so does the title again.
            before = engine.Started;
            Click(settings);
            yield return Wait(0.3f);
            Assert.AreEqual(1, clicks, "the test's click is a real one");
            Note(wrong, "a click", engine.Started - before);

            before = engine.Started;
            var back = root.Q<Button>("settings-back");
            Assert.IsNotNull(back, "the click opened the settings");
            Submit(back);
            yield return Wait(0.3f);
            Note(wrong, "Back with the Enter key", engine.Started - before);
            Assert.IsEmpty(wrong, string.Join("; ", wrong));
        }

        static void Note(List<string> wrong, string what, int fromTheMix)
        {
            int outside = OutsideTheMix().Count;
            if (fromTheMix + outside == 1) return;
            var now = AudioEngine.Instance.GetComponents<AudioSource>().Where(a => a.isPlaying && a.clip != null).Select(a => a.clip.name);
            wrong.Add(what + " makes " + fromTheMix + " sounds in the mix and " + outside + " beside it (now: " + string.Join(", ", now) + ")");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator TheFilmsBellIsTheMatchsOwn()
        {
            CineSettings.ForceAuto = false;
            yield return InAMatch();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var film = runner.GetComponent<CineDirector>();
            Assert.IsTrue(film.NearestPair(runner.Match.State, out int a, out int b, out _), "two heroes to stand off");
            film.StepOverride = 0.05f;
            Assert.IsTrue(film.PlayDuel(a, b));
            bool rang = false; var beside = new HashSet<string>();
            yield return Until(() => { rang |= Playing(Synth.Id(Sound.HighNoonBell)) != null; beside.UnionWith(OutsideTheMix()); return !film.Playing; }, 60f);
            film.StepOverride = 0f;
            Assert.IsEmpty(beside, "no sound beside the mix");
            Assert.IsTrue(rang, "the match's bell rings");
        }

        // ---------------- Volumes and signs ----------------

        [UnityTest, Timeout(180000)]
        public IEnumerator MusicEffectsAndVoicesEachHaveAVolumeThatIsKept()
        {
            yield return InTheMenu();
            var menu = Object.FindAnyObjectByType<MainMenu>();
            var doc = menu.GetComponent<UIDocument>();
            menu.ShowSettings();
            yield return null;
            yield return Shot(doc, "settings-menu");
            var wrong = new List<string>();
            foreach (var v in Volumes)
            {
                var value = doc.rootVisualElement.Q<Label>(v + "-value");
                if (value == null) { wrong.Add("the menu has no " + v); continue; }
                Submit(doc.rootVisualElement.Q<Button>(v + "-down"));
                Assert.AreEqual("70%", value.text, v);
            }

            yield return InAMatch();
            Object.FindAnyObjectByType<EndScreen>().OpenMenu();
            yield return null;
            doc = Object.FindAnyObjectByType<EndScreen>().GetComponent<UIDocument>();
            Submit(doc.rootVisualElement.Q<Button>("pause-settings"));
            yield return null;
            yield return Shot(doc, "settings-pause");
            foreach (var v in Volumes)
            {
                var value = doc.rootVisualElement.Q<Label>(v + "-value");
                if (value == null) wrong.Add("the pause menu has no " + v);
                else Assert.AreEqual("70%", value.text, v + " is remembered");
            }
            Assert.IsEmpty(wrong, string.Join("; ", wrong));

            // At once: the song that plays gets quieter with the row.
            yield return Until(() => Song("town") != null && Song("town").volume > 0.01f, 10f);
            yield return Wait(2.5f);
            float was = Song("town").volume;
            Submit(doc.rootVisualElement.Q<Button>("settings-music-down"));
            yield return null; yield return null;
            Assert.AreEqual(was * 6f / 7f, Song("town").volume, was * 0.02f, "the music follows its volume");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator TheSoundKeysShowASmallSign()
        {
            yield return InAMatch();
            GameSettings.SetMuted(false); // the engine's own sources are mute in a batch run
            var doc = Object.FindAnyObjectByType<HudController>().GetComponent<UIDocument>();
            var wrong = new List<string>();
            yield return Press(Key.M);
            Assert.IsTrue(GameSettings.Muted, "M switches the sound off");
            yield return Wait(3f);
            if (!Reads(doc.rootVisualElement, "Sound off")) wrong.Add("three seconds after M nothing says that the sound is off");
            yield return Shot(doc, "sound-off");
            yield return Press(Key.M);
            if (Reads(doc.rootVisualElement, "Sound off")) wrong.Add("the sign stays when the sound is on again");
            yield return Press(Key.Minus);
            if (!Reads(doc.rootVisualElement, "Volume " + Mathf.RoundToInt(GameSettings.Master * 100f) + "%")) wrong.Add("the - key says nothing");
            yield return Shot(doc, "volume");
            yield return Wait(3f);
            if (Reads(doc.rootVisualElement, "Volume ")) wrong.Add("the volume sign stays");
            Assert.IsEmpty(wrong, string.Join("; ", wrong));
        }

        // ---------------- Helpers ----------------

        static IEnumerator InAMatch()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            yield return Until(() => AudioEngine.Instance != null && AudioEngine.Instance.Ready, 90f);
            Assert.IsTrue(AudioEngine.Instance.Ready, "the effects are made");
        }

        static IEnumerator InTheMenu()
        {
            yield return SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return Until(() => AudioEngine.Instance != null && AudioEngine.Instance.Ready, 90f);
            yield return Wait(1f);
        }

        static IEnumerator Wait(float seconds) { yield return Until(() => false, seconds); }

        static IEnumerator Until(System.Func<bool> done, float seconds)
        {
            float giveUp = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        /// <summary>The source of the mix that plays a clip whose name starts so (null: none).</summary>
        static AudioSource Playing(string name)
        {
            foreach (var a in AudioEngine.Instance.GetComponents<AudioSource>()) if (a.isPlaying && a.clip != null && a.clip.name.StartsWith(name)) return a;
            return null;
        }

        /// <summary>The recorded song that sounds now, of this kind ("": any).</summary>
        static AudioSource Song(string kind)
        {
            foreach (var n in new[] { "town", "fight", "title" }) if (n.StartsWith(kind)) { var a = Playing(n); if (a != null && a.clip.name.Length < 7 && a.volume > 0f) return a; }
            return null;
        }

        static bool HasSound(AudioClip c)
        {
            var x = new float[Mathf.Min(c.samples, 44100) * c.channels];
            return c.GetData(x, 0) && x.Any(v => v != 0f);
        }

        /// <summary>What sounds now beside the game's one mix.</summary>
        static List<string> OutsideTheMix()
        {
            return Object.FindObjectsByType<AudioSource>().Where(a => a.isPlaying && a.gameObject != AudioEngine.Instance.gameObject).Select(a => a.gameObject.name).ToList();
        }

        static bool Reads(VisualElement root, string text)
        {
            return root.Query<Label>().ToList().Any(l => l.text.StartsWith(text) && Shown(l));
        }

        static bool Shown(VisualElement e)
        {
            for (var p = e; p != null; p = p.hierarchy.parent) if (p.resolvedStyle.display == DisplayStyle.None || p.resolvedStyle.visibility == Visibility.Hidden) return false;
            return true;
        }

        static void Submit(Button b) { using (var e = NavigationSubmitEvent.GetPooled()) { e.target = b; b.SendEvent(e); } }

        // Pointer events as the mouse sends them.
        static void Click(Button b)
        {
            var ev = new Event { type = EventType.MouseDown, mousePosition = b.worldBound.center, button = 0, clickCount = 1 };
            using (var e = PointerDownEvent.GetPooled(ev)) { e.target = b; b.SendEvent(e); }
            ev.type = EventType.MouseUp;
            using (var e = PointerUpEvent.GetPooled(ev)) { e.target = b; b.SendEvent(e); }
        }

        static IEnumerator Press(Key key)
        {
            // A batch run has no focused game view; let the keyboard through anyway.
            var set = InputSystem.settings;
            var editor = set.editorInputBehaviorInPlayMode; var background = set.backgroundBehavior;
            set.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            set.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            var keys = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
            if (!keys.enabled) InputSystem.EnableDevice(keys);
            InputSystem.QueueStateEvent(keys, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            yield return null; yield return null;
            set.editorInputBehaviorInPlayMode = editor; set.backgroundBehavior = background;
        }

        // The interface at the size of a small laptop, as a picture.
        static IEnumerator Shot(UIDocument doc, string name)
        {
            string folder = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), ".cache/age-of-villages/music-mix");
            Directory.CreateDirectory(folder);
            var settings = doc.panelSettings;
            var rt = new RenderTexture(1366, 768, 24, RenderTextureFormat.ARGB32);
            settings.targetTexture = rt; settings.clearColor = true; settings.colorClearValue = new Color(0.45f, 0.35f, 0.25f, 1f);
            yield return Wait(0.6f);
            var was = RenderTexture.active;
            RenderTexture.active = rt;
            var t = new Texture2D(1366, 768, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, 1366, 768), 0, 0);
            RenderTexture.active = was;
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), t.EncodeToPNG());
            Object.Destroy(t);
            settings.targetTexture = null; settings.clearColor = false;
            yield return null;
            rt.Release(); Object.Destroy(rt);
        }
    }
}
