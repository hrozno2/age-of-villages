using System.Collections;
using System.IO;
using System.Linq;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // The tutorial: the menu's Tutorial lists the first match and the advanced lessons; the first match is an ordinary
    // core-game match on Badlands against the easiest town with a list of goals that tick themselves, Esc opens the pause
    // menu, and after the basics the player goes on with the list or alone. With AOV_GUIDE_SHOTS=<folder> (or by
    // default ~/.cache/age-of-villages/guide-shots) the tips are written as PNGs.
    public class GuideViewTest
    {
        KeptPrefs kept;

        [SetUp]
        public void Keep() { kept = new KeptPrefs(GameSettings.TutorialOfferedKey, MatchAudio.MutedKey); PlayerPrefs.SetInt(MatchAudio.MutedKey, 1); AudioListener.volume = 0f; } // silent: the owner may be at the Mac

        [TearDown]
        public void PutBack()
        {
            kept.Dispose();
            typeof(SkirmishSetup).GetProperty("Last").SetValue(null, null);
            typeof(MatchLaunch).GetProperty("Guided").SetValue(null, false);
            MatchRunner.StartLayout = null; MatchRunner.StartSeed = null; MatchRunner.PinComps = null;
        }

        static string Folder
        {
            get
            {
                var f = System.Environment.GetEnvironmentVariable("AOV_GUIDE_SHOTS");
                return !string.IsNullOrEmpty(f) ? f : Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), ".cache/age-of-villages/guide-shots");
            }
        }

        static void Click(Button b)
        {
            using (var e = NavigationSubmitEvent.GetPooled()) { e.target = b; b.SendEvent(e); }
        }

        static bool Shown(VisualElement e)
        {
            for (var p = e; p != null; p = p.hierarchy.parent)
                if (p.resolvedStyle.display == DisplayStyle.None || p.resolvedStyle.visibility == Visibility.Hidden) return false;
            return true;
        }

        // The HUD over the world at this size.
        static IEnumerator Shot(UIDocument doc, string name, int w, int h)
        {
            var settings = doc.panelSettings;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            settings.targetTexture = rt; settings.clearColor = true; settings.colorClearValue = new Color(0f, 0f, 0f, 0f);
            for (int f = 0; f < 6; f++) yield return null;
            var lit = LessonHud.Current != null && LessonHud.Current.Guide != null ? LessonHud.Current.Guide.Lit : null;
            var scroll = lit != null ? lit.GetFirstAncestorOfType<ScrollView>() : null;
            if (scroll != null) Assert.IsTrue(scroll.contentViewport.worldBound.Contains(lit.worldBound.center), name + ": the lit button is in sight");
            var top = Read(rt, w, h);
            var cam = Camera.main;
            var ground = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var before = cam.targetTexture;
            cam.targetTexture = ground; cam.Render(); cam.targetTexture = before;
            var under = Read(ground, w, h);
            var a = under.GetPixels32(); var b = top.GetPixels32();
            for (int i = 0; i < a.Length; i++)
            {
                float k = 1f - b[i].a / 255f;
                b[i] = new Color32((byte)Mathf.Min(255f, b[i].r + a[i].r * k), (byte)Mathf.Min(255f, b[i].g + a[i].g * k), (byte)Mathf.Min(255f, b[i].b + a[i].b * k), 255);
            }
            top.SetPixels32(b); top.Apply();
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(Path.Combine(Folder, name + "-" + w + "x" + h + ".png"), top.EncodeToPNG());
            Object.Destroy(top); Object.Destroy(under); ground.Release(); Object.Destroy(ground);
            settings.targetTexture = null; settings.clearColor = false;
            yield return null;
            rt.Release(); Object.Destroy(rt);
        }

        static Texture2D Read(RenderTexture rt, int w, int h)
        {
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            t.Apply();
            RenderTexture.active = prev;
            return t;
        }

        // The real key, as TrainingViewTest presses it.
        static IEnumerator PressEscape()
        {
            var set = InputSystem.settings;
            var editor = set.editorInputBehaviorInPlayMode; var background = set.backgroundBehavior;
            set.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            set.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            bool ran = Application.runInBackground; Application.runInBackground = true;
            var keys = InputSystem.AddDevice<Keyboard>("Test keyboard");
            if (!keys.enabled) InputSystem.EnableDevice(keys);
            keys.MakeCurrent();
            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.Escape));
            bool arrived = false;
            for (int i = 0; i < 5 && !arrived; i++) { yield return null; arrived = keys.escapeKey.isPressed; }
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            for (int f = 0; f < 3; f++) yield return null;
            InputSystem.RemoveDevice(keys);
            Application.runInBackground = ran;
            set.editorInputBehaviorInPlayMode = editor; set.backgroundBehavior = background;
            Assert.IsTrue(arrived, "the key press reached the game");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator TheTutorialIsOneMatchWithAListOfGoalsAndAChoiceAfterTheBasics()
        {
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return null; yield return null;
            var menu = Object.FindAnyObjectByType<MainMenu>();
            var entry = menu.GetComponent<UIDocument>().rootVisualElement.Q<Button>("menu-tutorial");
            Assert.IsNotNull(entry, "the title has its Tutorial");
            Click(entry);
            yield return null; yield return null;
            var page = menu.GetComponent<UIDocument>().rootVisualElement;
            Assert.AreEqual(6, Lessons.All.Count(l => l.id != Lessons.First && page.Q<Button>("lesson-" + l.id) != null), "a lesson for each people");
            Click(page.Q<Button>("lesson-" + Lessons.First));
            MatchRunner runner = null;
            float giveUp = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < giveUp && (runner == null || runner.Match == null)) { yield return null; runner = Object.FindAnyObjectByType<MatchRunner>(); }
            Assert.IsNotNull(runner, "the Tutorial starts a match");
            Assert.IsTrue(MatchLaunch.Guided);
            Assert.IsNull(runner.Mission, "not an old lesson");
            Assert.AreEqual("stream", runner.Session.HouseRules, "the core game");
            Assert.AreEqual(MapLayout.Badlands, runner.Layout);
            Assert.AreEqual(BotLevels.Easy, runner.Session.BotLevel, "the easiest opponent");
            var s = runner.Match.State; var d = runner.Match.Defs; int me = runner.HumanPlayer;
            var hud = Object.FindAnyObjectByType<HudController>();
            var doc = hud.GetComponent<UIDocument>();
            var end = Object.FindAnyObjectByType<EndScreen>();
            for (int f = 0; f < 4; f++) yield return null;
            var list = LessonHud.Current;
            Assert.IsTrue(Shown(hud.Root.Q(LessonHud.PanelName)), "the list is there from the start");
            Assert.IsTrue(Shown(hud.Root.Q(StreamControls.StripName)) && Shown(hud.Root.Q("build-tab-support")), "and every panel of the game");
            yield return Shot(doc, "guide-start", 1366, 768);

            // Esc opens the pause menu over the tutorial, and closes it again (an old bug of the lessons).
            yield return PressEscape();
            Assert.IsTrue(end.MenuOpen, "Esc opens the pause menu during the tutorial");
            Assert.IsTrue(runner.Paused);
            yield return PressEscape();
            Assert.IsFalse(end.MenuOpen);
            Assert.IsFalse(runner.Paused);

            // The round i: the match waits while a page is open.
            Click(hud.Root.Q<Button>(InfoMode.ButtonName));
            yield return null;
            Assert.IsTrue(InfoMode.On && runner.Paused, "it waits for the click");
            yield return PressEscape();
            Assert.IsFalse(InfoMode.On || runner.Paused || end.MenuOpen, "Esc ends it and nothing else");

            // The basics, done only by what the guide shows: its building on its spot, its lit button.
            string was = "";
            var steps = new System.Collections.Generic.HashSet<LessonGoal>();
            for (int i = 0; i < 9000 && !list.Choosing; i++)
            {
                var g = list.Now;
                string lit = g != null && list.Guide.Def < 0 && list.Guide.Lit != null ? " " + list.Guide.Lit.name : "", key = list.Chapter + " " + (g != null ? g.title : "done") + lit;
                if (key != was)
                {
                    was = key;
                    for (int f = 0; f < 3; f++) yield return null;
                    Debug.Log("[guide] " + s.Tick / 600 + ":" + (s.Tick / 10 % 60).ToString("00") + " " + key + (list.Guide.HasSpot ? " -> " + d.buildings[list.Guide.Def].id + " at " + list.Guide.Spot.X + "," + list.Guide.Spot.Y : ""));
                    if (g != null && LessonGuide.Waits(s, d, me, g).Length == 0 && (list.Guide.Def >= 0 || !string.IsNullOrEmpty(g.point))) Assert.IsTrue(Shown(hud.Root.Q("lesson-glow")), key + ": a button is lit");
                    yield return Shot(doc, "step-" + list.Chapter + "-" + (g != null ? (g.title + lit).Replace(' ', '-').Replace(",", "").Replace("'", "") : "done"), 1366, 768);
                }
                if (g == null) { for (float until = Time.realtimeSinceStartup + 6f; list.Now == null && !list.Choosing && Time.realtimeSinceStartup < until;) yield return null; continue; } // the breath between two chapters
                steps.Add(g);
                if (i % 5 == 0) Do(runner, hud, list, g);
                runner.DebugFastForward(10); yield return null;
                Assert.AreEqual(Winner.None, s.Winner, "the match still runs");
            }
            Assert.IsTrue(list.Choosing, "after the basics the player picks");
            foreach (var g in Lessons.Find(Lessons.First).chapters.Take(5).SelectMany(c => c.goals)) Assert.IsTrue(steps.Contains(g), g.title + ": shown before it is ticked off");
            Assert.IsTrue(runner.Paused, "and the match waits");
            yield return null;
            Assert.IsTrue(Shown(hud.Root.Q(LessonHud.ChoiceName)));
            yield return Shot(doc, "guide-choice", 1366, 768);
            // The two chapters after the choice: every building they ask for has a spot in the town as it stands.
            foreach (var g in Lessons.Find(Lessons.First).chapters.Skip(5).SelectMany(c => c.goals))
            {
                list.Guide.Point(g, false);
                Debug.Log("[guide] later: " + g.title + (list.Guide.HasSpot ? " -> " + d.buildings[list.Guide.Def].id + " at " + list.Guide.Spot.X + "," + list.Guide.Spot.Y : "") + " " + LessonGuide.Waits(s, d, me, g));
                if (list.Guide.Def >= 0) Assert.IsTrue(list.Guide.HasSpot, g.title + ": a spot");
            }
            list.Guide.Clear();
            Click(hud.Root.Q<Button>("lesson-alone"));
            for (int f = 0; f < 4; f++) yield return null;
            Assert.IsFalse(runner.Paused || Shown(hud.Root.Q(LessonHud.PanelName)), "alone: no list, and the match runs");
            int tick = s.Tick;
            for (int i = 0; i < 60; i++) { runner.DebugFastForward(20); yield return null; Assert.IsNull(GuideHud.Now, "and no tips"); }
            Assert.Greater(s.Tick, tick + 1000, "the match runs on");
        }

        // What a player does who follows the light and nothing else.
        static void Do(MatchRunner runner, HudController hud, LessonHud list, LessonGoal g)
        {
            var s = runner.Match.State; var d = runner.Match.Defs; int me = runner.HumanPlayer;
            if (LessonGuide.Waits(s, d, me, g).Length > 0) return;
            if (list.Guide.Lit != null && list.Guide.Lit.name == "board-close") { Click(list.Guide.Lit as Button); return; }
            if (list.Guide.Def >= 0)
            {
                Assert.IsTrue(list.Guide.HasSpot, g.title + ": the guide has a spot");
                runner.Enqueue(new PlaceBuilding { Player = me, Def = list.Guide.Def, Origin = list.Guide.Spot });
                return;
            }
            switch (g.kind)
            {
                case "look": Click(hud.Root.Q<Button>("lesson-show-5")); break;
                case "trail": Click(hud.Root.Q<Button>("trail-all-1")); break;
                case "hero": hud.State.SetHero(true); break;
                case "shop": hud.State.SetHero(false); Object.FindAnyObjectByType<PlacementController>().Select(ShopSystem.BuildingOf(s, me).Id); break;
                case "info": Object.FindAnyObjectByType<PlacementController>().Select(0); InfoMode.Asked = true; break;
                case "perk":
                    if (list.Guide.Lit != null && list.Guide.Lit.name == BuildBoardHud.WindowName) Click(hud.Root.Q<Button>("build-board-town-0-0"));
                    else Click(list.Guide.Lit as Button);
                    break;
                case "brew":
                    if (list.Guide.Lit.name == "tool-shop") Object.FindAnyObjectByType<PlacementController>().Select(ShopSystem.BuildingOf(s, me).Id);
                    else Click(list.Guide.Lit as Button);
                    break;
                case "gear": Click(list.Guide.Lit as Button); break;
                case "priority": case "hall": case "level": case "repair": Click(list.Guide.Lit as Button); break; // the board, its tab, then the button
            }
        }
    }
}
