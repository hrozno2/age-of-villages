using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using AgeOfVillages.Sim;
using AgeOfVillages.Sim.Campaign;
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
    /// The lessons on screen: the list, every step of every mission at 1366 x 768 and 1920 x 1080 (nothing untaught is
    /// visible, no text under 13 px, the deputy's card covers neither the ground nor the panel it talks about), and the
    /// campaign's chapters, which never write the campaign's save. The player's own progress and settings stay as they were.
    /// </summary>
    public partial class TrainingViewTest
    {
        static readonly Vector2Int[] Sizes = { new Vector2Int(1366, 768), new Vector2Int(1920, 1080), new Vector2Int(3440, 1440) };

        readonly List<string> problems = new List<string>();
        KeptPrefs kept;
        string savesBefore, savesHere, prefixBefore;
        PanelSettings settings;
        RenderTexture into;

        [UnitySetUp]
        public IEnumerator KeepThePlayersOwn()
        {
            yield return null;
            kept = new KeptPrefs(CampaignUnlocks.LongWinterKey, GameSettings.TutorialOfferedKey);
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            prefixBefore = TrainingProgress.Prefix;
            TrainingProgress.Prefix = "test.training.";
            savesBefore = SaveSlots.RootOverride;
            savesHere = Path.Combine(Application.temporaryCachePath, "training-view-test");
            Directory.CreateDirectory(savesHere);
            SaveSlots.RootOverride = savesHere;
            problems.Clear();
        }

        [TearDown]
        public void PutThePlayersOwnBack()
        {
            if (settings != null) { settings.targetTexture = null; settings.clearColor = false; }
            if (into != null) { into.Release(); Object.Destroy(into); }
            settings = null; into = null;
            foreach (var m in TrainingLoader.Load(DefsLoader.Load()).missions) PlayerPrefs.DeleteKey("test.training.done." + m.id);
            foreach (var c in CampaignScreen.LoadLessons().Chapters) PlayerPrefs.DeleteKey("test.training.done.campaign." + c.Id);
            TrainingProgress.Prefix = prefixBefore;
            SaveSlots.RootOverride = savesBefore;
            if (Directory.Exists(savesHere)) Directory.Delete(savesHere, true);
            CampaignBattle.Clear(); CampaignBattle.ReturnToCampaign = false;
            kept.Dispose();
        }

        static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        static IEnumerator OpenMenu()
        {
            yield return SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return Frames(2);
        }

        static IEnumerator WaitForMatch()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (Time.realtimeSinceStartup < giveUp && (Object.FindAnyObjectByType<MatchRunner>() == null || SceneManager.GetActiveScene().name != MatchLaunch.MatchSceneName)) yield return null;
            Assert.IsNotNull(Object.FindAnyObjectByType<MatchRunner>(), "the lesson opened");
            yield return Frames(3);
        }

        static void Click(VisualElement root, string name)
        {
            var b = root.Q<Button>(name);
            Assert.IsNotNull(b, name + " is there");
            using (var e = NavigationSubmitEvent.GetPooled()) { e.target = b; b.SendEvent(e); }
        }

        static bool Shown(VisualElement e)
        {
            for (var p = e; p != null; p = p.parent)
                if (p.resolvedStyle.display == DisplayStyle.None || p.resolvedStyle.visibility == Visibility.Hidden || p.resolvedStyle.opacity < 0.05f) return false;
            return e.worldBound.width >= 2f && e.worldBound.height >= 2f;
        }

        static bool Within(VisualElement e, HashSet<string> names)
        {
            for (var p = e; p != null; p = p.parent) if (!string.IsNullOrEmpty(p.name) && names.Contains(p.name)) return true;
            return false;
        }

        IEnumerator Size(UIDocument doc, Vector2Int size)
        {
            if (settings != null) settings.targetTexture = null;
            if (into != null) { into.Release(); Object.Destroy(into); }
            settings = doc.panelSettings;
            into = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32);
            settings.targetTexture = into;
            settings.clearColor = true;
            settings.colorClearValue = new Color(0f, 0f, 0f, 0f);
            yield return Frames(3);
        }

        // Text on screen at its real size in pixels.
        void TextIsBigEnough(VisualElement root, float pixels, string at)
        {
            foreach (var t in root.Query<TextElement>().ToList())
                if (!string.IsNullOrEmpty(t.text) && Shown(t) && t.resolvedStyle.fontSize < 12.9f) problems.Add(t.name + " '" + t.text + "' is " + t.resolvedStyle.fontSize + " px" + at);
        }

        static readonly string[] Missions = { "hero", "soldiers", "workers", "items", "defence", "builds" };

        // The real key. A test window is never in front, so for the press the keyboard goes to the game all the same.
        static IEnumerator PressEscape()
        {
            var set = InputSystem.settings;
            var editor = set.editorInputBehaviorInPlayMode; var background = set.backgroundBehavior;
            set.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            set.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            bool ran = Application.runInBackground; Application.runInBackground = true;
            var keys = InputSystem.AddDevice<Keyboard>("Test keyboard"); // the real one is switched off without focus
            if (!keys.enabled) InputSystem.EnableDevice(keys);
            keys.MakeCurrent();
            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.Escape));
            bool arrived = false;
            for (int i = 0; i < 5 && !arrived; i++) { yield return null; arrived = keys.escapeKey.isPressed; }
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            yield return Frames(3);
            InputSystem.RemoveDevice(keys);
            Application.runInBackground = ran;
            set.editorInputBehaviorInPlayMode = editor; set.backgroundBehavior = background;
            Assert.IsTrue(arrived, "the key press reached the game (else this test says nothing about Esc)");
        }

        /// <summary>One press of Esc in any step opens the pause menu over the lesson, and its buttons take the clicks.</summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator EscOpensThePauseMenuOverTheLesson([Values("hero", "builds")] string mission)
        {
            yield return OpenMenu();
            MatchLaunch.StartMission(mission);
            yield return WaitForMatch();
            var hud = Object.FindAnyObjectByType<HudController>();
            var end = Object.FindAnyObjectByType<EndScreen>();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            yield return Size(hud.GetComponent<UIDocument>(), Sizes[0]);
            yield return Frames(20);
            var layer = hud.Root.Q("training-layer");
            Assert.IsTrue(Shown(layer), "the lesson shows");
            yield return PressEscape(); // the real key: other readers of Esc have their say too
            Assert.IsTrue(end.MenuOpen, "one Esc opens the menu, whatever the lesson has open");
            Assert.IsFalse(Shown(layer), "the lesson steps aside");
            foreach (var b in hud.Root.Q("pause-menu").Query<Button>().ToList())
            {
                if (!Shown(b)) continue;
                var hit = hud.Root.panel.Pick(b.worldBound.center);
                Assert.IsTrue(hit == b || b.Contains(hit), "nothing lies over " + b.name + " but " + (hit == null ? "nothing takes the click" : hit.name));
            }
            yield return PressEscape();
            Assert.IsFalse(end.MenuOpen);
            Assert.IsFalse(runner.Paused);
            Assert.IsTrue(Shown(layer), "the lesson is back");
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator EveryStepShowsOnlyWhatWasTaught([ValueSource(nameof(Missions))] string mission)
        {
            var begin = typeof(TrainingSystem).GetMethod("Begin", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(begin);
            yield return OpenMenu();
            MatchLaunch.StartMission(mission);
            yield return WaitForMatch();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var hud = Object.FindAnyObjectByType<HudController>();
            var lesson = Object.FindAnyObjectByType<TrainingOverlay>();
            var m = runner.Match;
            Assert.IsTrue(lesson.Active);
            int steps = TrainingSystem.MissionOf(m.State, m.Defs).steps.Count;
            for (int k = 0; k < steps; k++)
            {
                if (k > 0) begin.Invoke(null, new object[] { m.State, m.Defs, k });
                yield return Frames(3);
                var step = TrainingSystem.StepOf(m.State, m.Defs);
                Assert.AreEqual(step.id, lesson.StepId);
                foreach (var size in Sizes)
                {
                    yield return Size(hud.GetComponent<UIDocument>(), size);
                    string at = " at " + mission + "." + step.id + " " + size.x + "x" + size.y;
                    var screen = hud.Root.panel.visualTree.layout;
                    var card = hud.Root.Q("training-card");
                    if (!Shown(card)) { problems.Add("no card" + at); continue; }
                    var c = card.worldBound;
                    if (c.xMin < 0 || c.yMin < 0 || c.xMax > screen.width || c.yMax > screen.height) problems.Add("the card " + c + " leaves the screen" + at);
                    var taught = TrainingHud.Shown(m.State, m.Defs);
                    foreach (var n in new[] { "training-layer", "selection-panel" }) taught.Add(n);
                    foreach (var b in hud.Root.Query<Button>().ToList())
                        if (Shown(b) && !Within(b, taught)) problems.Add("untaught button " + b.name + " '" + b.text + "'" + at);
                    foreach (var n in new[] { "wave-timer", "board-open", "hero-panel", "board-panel" })
                    {
                        var e = hud.Root.Q(n);
                        if (e != null && Shown(e) && e.worldBound.Overlaps(new Rect(c.x + 2, c.y + 2, c.width - 4, c.height - 4))) problems.Add("the card covers " + n + at);
                    }
                    // A panel that is shown has something in it (the small map was an empty frame).
                    foreach (var n in new[] { "minimap", "board-panel", "shop-panel", "hero-panel", "wave-timer" })
                    {
                        var e = hud.Root.Q(n);
                        if (e != null && Shown(e) && e.childCount > 0 && !e.Children().Any(Shown)) problems.Add("empty panel " + n + at);
                    }
                    // A taught build button shows what it builds and what it costs, not an empty frame.
                    foreach (var b in hud.Root.Query<Button>(className: "build-button").ToList())
                        if (Shown(b) && !b.Query<Label>().ToList().Any(l => !string.IsNullOrEmpty(l.text) && Shown(l))) problems.Add("empty button " + b.name + at);
                    foreach (var r in hud.Root.Query(className: "region").ToList())
                        if (Shown(r) && r.worldBound.Overlaps(new Rect(c.x + 2, c.y + 2, c.width - 4, c.height - 4)) && Visible(r)) problems.Add("the card covers " + r.name + at);
                    TextIsBigEnough(hud.Root, size.y, at);
                    // What the step is about is on the ground in view, and not under the card.
                    yield return new WaitForSecondsRealtime(0.75f);
                    var term = TrainingTerm.Parse((step.world ?? "").Split(';')[0]);
                    if (term.Word == "ground" || term.Word == "ghost")
                    {
                        int i = term.Word == "ghost" ? 1 : 0;
                        var view = Camera.main.WorldToViewportPoint(new Vector3(term.Int(i) + 0.5f, 0f, term.Int(i + 1) + 0.5f));
                        var spot = new Vector2(view.x * screen.width, (1f - view.y) * screen.height);
                        if (view.x < 0 || view.x > 1 || view.y < 0 || view.y > 1) problems.Add("the spot is off screen " + view + at);
                        else if (c.Contains(spot)) problems.Add("the card covers the spot" + at);
                    }
                }
                settings.targetTexture = null;
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
            LogAssert.NoUnexpectedReceived();
            yield return OpenMenu();
        }

        // A region box is only in the way when it draws something of its own.
        static bool Visible(VisualElement r)
        {
            foreach (var t in r.Query<TextElement>().ToList()) if (Shown(t) && !string.IsNullOrEmpty(t.text)) return true;
            return false;
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TheListOpensALessonWhoseMenuHasNoSaveAndWhoseEndMarksIt()
        {
            yield return OpenMenu();
            var menu = Object.FindAnyObjectByType<MainMenu>();
            menu.ShowLessons();
            yield return Frames(2);
            var root = menu.GetComponent<UIDocument>().rootVisualElement;
            foreach (var m in TrainingProgress.Missions(DefsLoader.Load())) Assert.IsNotNull(root.Q<Button>("lesson-" + m.id), m.id);
            Assert.IsNull(root.Q<Button>("lesson-powers"), "a slot is not shown");
            Click(root, "lesson-hero");
            yield return WaitForMatch();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var hud = Object.FindAnyObjectByType<HudController>();
            var lesson = Object.FindAnyObjectByType<TrainingOverlay>();
            Assert.IsTrue(runner.Held, "the clock waits while something new is shown");
            int tick = runner.Match.State.Tick;
            yield return Frames(20);
            Assert.AreEqual(tick, runner.Match.State.Tick);
            runner.Session.Enqueue(new SetHeroFocus { Player = 0, Hero = 0, Focus = HeroFocus.Push });
            yield return Frames(2);
            Assert.IsFalse(runner.Held);
            var sound = AudioEngine.Instance;
            float giveUp = Time.realtimeSinceStartup + 60f;
            while (!sound.Ready && Time.realtimeSinceStartup < giveUp) yield return null;
            runner.Match.State.Training.Done = true;
            yield return Frames(4);
            Assert.IsTrue(lesson.DoneShown);
            Assert.AreEqual(1, sound.Director.Limiter.ActiveOf((int)Sound.LessonDone, Time.realtimeSinceStartupAsDouble), "it ends with a sound of its own");
            Assert.IsTrue(TrainingProgress.Done("hero"));
            Assert.IsNotNull(hud.Root.Q<Button>("training-next"));
            Assert.IsEmpty(Directory.GetFiles(savesHere), "a lesson writes no save");
            yield return OpenMenu();
        }

        // ---------------- The campaign's chapters ----------------

        [UnityTest, Timeout(180000)]
        public IEnumerator TheChaptersShowOnlyWhatTheyTaughtAndNeverTouchTheCampaignsSave()
        {
            yield return OpenMenu();
            var menu = Object.FindAnyObjectByType<MainMenu>();
            menu.ShowCampaign();
            var screen = (CampaignScreen)menu.Campaign;
            yield return Frames(2);
            var root = menu.GetComponent<UIDocument>().rootVisualElement;
            Assert.IsNotNull(root.Q<Button>("campaign-learn"), "the ropes are offered");
            Click(root, "campaign-learn");
            yield return Frames(2);
            Assert.AreEqual(CampaignScreen.View.Chapters, screen.Showing);

            foreach (var chapter in CampaignScreen.LoadLessons().Chapters)
            {
                screen.StartChapter(chapter.Id);
                yield return Frames(3);
                Assert.AreEqual(chapter.Id, screen.Lesson.Chapter.Id);
                foreach (var size in Sizes)
                {
                    yield return Size(menu.GetComponent<UIDocument>(), size);
                    string at = " at " + chapter.Id + " " + size.x + "x" + size.y;
                    Gate(root, screen, "campaign-end-turn", "end-turn", at); Gate(root, screen, "campaign-leaders", "leaders", at); Gate(root, screen, "campaign-supplies", "supplies", at);
                    Gate(root, screen, "campaign-gold", "gold", at); Gate(root, screen, "campaign-food", "food", at); Gate(root, screen, "campaign-trail", "trail", at);
                    Gate(root, screen, "campaign-journal", "journal", at);
                    var card = root.Q("campaign-lesson-card");
                    if (!Shown(card)) { problems.Add("no line" + at); continue; }
                    var c = card.worldBound;
                    var all = root.panel.visualTree.layout;
                    if (c.xMin < 0 || c.yMin < 0 || c.xMax > all.width || c.yMax > all.height) problems.Add("the line leaves the screen" + at);
                    foreach (var t in screen.Lesson.Defs.Map.Territories)
                    {
                        var marker = root.Q("campaign-marker-" + t.Id);
                        if (marker != null && marker.worldBound.Overlaps(c)) problems.Add("the line covers " + t.Id + at);
                    }
                    foreach (var b in root.Query<Button>().ToList())
                        if (Shown(b) && !Inside(b, card) && b.worldBound.Overlaps(c)) problems.Add("the line covers the button " + b.name + at);
                    TextIsBigEnough(root, size.y, at);
                    if (size.x == 1366) Picture("chapter-" + chapter.Id);
                }
                settings.targetTexture = null;
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
            Assert.IsFalse(CampaignSaveSystem.HasSave, "no chapter writes the campaign's save");

            // The light lies round the region the line names, once the screen has kept its size for a moment.
            screen.StartChapter("ready");
            yield return Size(menu.GetComponent<UIDocument>(), Sizes[0]);
            yield return new WaitForSecondsRealtime(3f);
            var light = root.Q("campaign-lesson-glow");
            Assert.IsTrue(Shown(light), "Gull Rock is lit");
            Picture("chapter-ready-lit");
            foreach (var part in new[] { root.Q("campaign-marker-gull").worldBound, root.Q("campaign-name-gull").worldBound })
                Assert.IsTrue(light.worldBound.Contains(part.min) && light.worldBound.Contains(part.max), "the light lies round Gull Rock and its name");
            Assert.Less(light.worldBound.width, 160f, "and round nothing else");
            settings.targetTexture = null;

            // A whole step by its real buttons: the ride on the railhead land of chapter 2, after the first pay day.
            screen.StartChapter("living");
            yield return Frames(2);
            Click(root, "campaign-end-turn");
            yield return Frames(2);
            Assert.IsTrue(screen.Lesson.Shown, "the land paid");
            screen.NextLessonStep();
            yield return Frames(2);
            screen.SelectRegion(screen.Lesson.Defs.Map.Territory("kettle"));
            yield return Frames(2);
            Click(root, "campaign-attack");
            yield return Frames(2);
            Assert.IsNull(root.Q<Button>("campaign-fight"), "only what chapter one has shown");
            Click(root, "campaign-settle");
            yield return Frames(2);
            Assert.IsTrue(screen.Lesson.Shown, "the hill was taken");
            Assert.IsFalse(CampaignSaveSystem.HasSave);

            // Straight to the race: the real campaign starts as it always did.
            screen.ShowChapters();
            yield return Frames(2);
            Click(root, "campaign-chapters-race");
            yield return Frames(2);
            screen.StartNew("compact", 5);
            yield return Frames(2);
            Assert.IsNull(screen.Lesson);
            Assert.Greater(screen.Game.TerritoryCount, 20);
            Assert.IsTrue(CampaignSaveSystem.HasSave);
            menu.ShowTitle();
            LogAssert.NoUnexpectedReceived();
        }

        static bool Inside(VisualElement e, VisualElement box)
        {
            for (var p = e; p != null; p = p.parent) if (p == box) return true;
            return false;
        }

        void Gate(VisualElement root, CampaignScreen screen, string name, string word, string at)
        {
            var e = root.Q(name);
            if (e != null && Shown(e) && !screen.Lesson.Unlocked(word)) problems.Add("untaught " + name + at);
        }
    }
}
