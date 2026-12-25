using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // The tutorial: the menu's Tutorial starts one ordinary core-game match on Badlands against the easiest town; the
    // deputy's tips come one at a time when the match gives a reason, Esc
    // opens the pause menu, and "Skip all tips" leaves a normal match running. With AOV_GUIDE_SHOTS=<folder> (or by
    // default ~/.cache/age-of-villages/guide-shots) the tips are written as PNGs.
    public class GuideViewTest
    {
        KeptPrefs kept;

        [SetUp]
        public void Keep() { kept = new KeptPrefs(GameSettings.TutorialOfferedKey); }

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

        // Runs the match on in small steps, a frame between, until the tip is on screen.
        static IEnumerator Until(MatchRunner runner, string tip, int most)
        {
            for (int i = 0; i < most && GuideHud.Now != tip; i += 5)
            {
                runner.DebugFastForward(5);
                yield return null; yield return null;
            }
            Assert.AreEqual(tip, GuideHud.Now, "the tip comes; shown so far: " + string.Join(", ", GuideHud.History));
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator TheTutorialIsOneMatchWhoseTipsComeInTurnAndCanAllBeSkipped()
        {
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return null; yield return null;
            var menu = Object.FindAnyObjectByType<MainMenu>();
            var entry = menu.GetComponent<UIDocument>().rootVisualElement.Q<Button>("menu-tutorial");
            Assert.IsNotNull(entry, "the title has its Tutorial");
            Click(entry);
            MatchRunner runner = null;
            float giveUp = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < giveUp && (runner == null || runner.Match == null)) { yield return null; runner = Object.FindAnyObjectByType<MatchRunner>(); }
            Assert.IsNotNull(runner, "the Tutorial starts a match");
            Assert.IsTrue(MatchLaunch.Guided);
            Assert.IsNull(runner.Mission, "not an old lesson");
            Assert.AreEqual("stream", runner.Session.HouseRules, "the core game");
            Assert.AreEqual(MapLayout.Badlands, runner.Layout);
            Assert.AreEqual(BotLevels.NewPlayer, runner.Session.BotLevel, "the easiest opponent");
            var s = runner.Match.State; var d = runner.Match.Defs; int me = runner.HumanPlayer;
            var hud = Object.FindAnyObjectByType<HudController>();
            var doc = hud.GetComponent<UIDocument>();
            var end = Object.FindAnyObjectByType<EndScreen>();
            var guide = hud.Root.Q(GuideHud.PanelName);
            Assert.IsNotNull(guide);

            yield return Until(runner, "welcome", 200);
            for (int f = 0; f < 4; f++) yield return null;
            // The core screen (owner, 23 Dec): the tip is a line in the one message list, with its buttons on it.
            Assert.IsFalse(Shown(guide), "no box of its own at the top right");
            Assert.IsTrue(Shown(hud.Root.Q<Button>("guide-next")), "the deputy's tip shows, with its Got it");
            bool tipListed = false;
            for (int i = 0; i < EventFeed.Current.Count; i++) tipListed |= EventFeed.Current.TextOf(i).StartsWith(TrainingOverlay.Speaker);
            Assert.IsTrue(tipListed, "the tip is in the list");
            Assert.IsTrue(Shown(hud.Root.Q(StreamControls.StripName)) && Shown(hud.Root.Q("build-tab-defence")) && Shown(hud.Root.Q("build-tab-support")), "every panel is there from the start");
            Assert.Greater(hud.Root.Q("event-feed").Query<Label>(className: "news__text").ToList().Max(l => l.worldBound.width), 180f, "a tip's words take the list's width, its buttons stand under them");
            yield return Shot(doc, "guide-welcome", 1366, 768);

            // Esc opens the pause menu over the tutorial, and closes it again (an old bug of the lessons).
            yield return PressEscape();
            Assert.IsTrue(end.MenuOpen, "Esc opens the pause menu during the tutorial");
            Assert.IsTrue(runner.Paused);
            yield return PressEscape();
            Assert.IsFalse(end.MenuOpen);
            Assert.IsFalse(runner.Paused);

            // The first tip is the build (owner, 24 Dec): the Build button glows, the board waits for a click, and a click on
            // the button opens it. Picking a build answers the tip.
            bool buildSaid = false;
            for (int i = 0; i < EventFeed.Current.Count; i++) buildSaid |= EventFeed.Current.TextOf(i).StartsWith(TrainingOverlay.Speaker) && EventFeed.Current.TextOf(i).Contains("Pick your play style");
            Assert.IsTrue(buildSaid, "the first tip asks for the build");
            var buildButton = hud.Root.Q<Button>(BuildBoardHud.ButtonName);
            Assert.IsTrue(Shown(buildButton), "the Build button is there from the start");
            Assert.IsTrue(buildButton.ClassListContains(BuildBoardHud.ReadyClass), "and glows");
            Assert.IsFalse(BuildBoardHud.Open, "the board waits to be opened");
            Click(buildButton);
            for (int f = 0; f < 3; f++) yield return null;
            Assert.IsTrue(BuildBoardHud.Open, "a click on the button opens the board");
            Assert.IsTrue(Shown(hud.Root.Q(BuildBoardHud.WindowName)));
            yield return Shot(doc, "guide-build", 1366, 768);
            Click(hud.Root.Q<Button>("build-board-build-0"));
            for (int i = 0; i < 20 && GuideHud.Now == "welcome"; i++) { runner.DebugFastForward(2); yield return null; }
            Assert.AreEqual(0, BuildBoard.BuildOf(s, me), "the build is picked");
            Assert.AreNotEqual("welcome", GuideHud.Now, "picking it answers the tip");
            Assert.IsFalse(buildButton.ClassListContains(BuildBoardHud.ReadyClass), "the glow is off");
            BuildBoardHud.SetOpen(false);

            // The first choice made, the next tip comes at once, before any soldier building stands.
            yield return Until(runner, "economy", 10);
            yield return Shot(doc, "guide-economy", 1366, 768);

            // One tip skipped; the next comes when the free soldier building stands, 45 s later at the earliest (owner: few tips).
            int closed = s.Tick;
            Click(hud.Root.Q<Button>("guide-next"));
            yield return null;
            Assert.IsNull(GuideHud.Now, "Got it closes the tip");
            HudOverlapTest.Put(runner.Match, "sheriff"); // direct test write: it stands already
            yield return Until(runner, "trails", 1000);
            Assert.GreaterOrEqual(s.Tick - closed, GuideHud.GapTicks);
            for (int f = 0; f < 4; f++) yield return null;
            yield return Shot(doc, "guide-trails", 1366, 768);
            CollectionAssert.AreEqual(new[] { "welcome", "economy", "trails" }, GuideHud.History.GetRange(0, 3), "the first three tips in turn");

            // "Show me" on the tip about levels opens the board with its one button for all, not one building. The tips between are passed over.
            const BindingFlags inner = BindingFlags.Instance | BindingFlags.NonPublic;
            var deputy = ((IHudPart[])typeof(HudController).GetField("parts", inner).GetValue(hud)).OfType<GuideHud>().Single();
            var tips = (List<GuideTip>)typeof(GuideHud).GetField("tips", inner).GetValue(deputy);
            var passed = (HashSet<string>)typeof(GuideHud).GetField("seen", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            foreach (var t in tips) if (t.id != "upgrades") passed.Add(t.id);
            s.Tech.Players[me].HallTier = 2; s.Players[me].Wood = s.Players[me].Gold = 1000000; // direct test writes
            Click(hud.Root.Q<Button>("guide-next"));
            yield return Until(runner, "upgrades", 1000);
            for (int f = 0; f < 4; f++) yield return null;
            Click(hud.Root.Q<Button>("guide-show"));
            Assert.IsTrue(StreamBoard.Open);
            StreamBoard.SetOpen(false);

            // All skipped: every panel shows, no tip comes again, and the match plays on as a normal one.
            Click(hud.Root.Q<Button>("guide-skip-all"));
            for (int f = 0; f < 4; f++) yield return null;
            Assert.IsTrue(GuideHud.Skipped);
            Assert.IsFalse(Shown(guide));
            var left = hud.Root.Q<Button>("guide-next");
            Assert.IsTrue(left == null || !Shown(left), "the answered tip keeps its words, not its buttons");
            Assert.IsFalse(Shown(hud.Root.Q("team-calls")), "no hero calls in the core game (owner, 23 Dec)");
            int seen = GuideHud.History.Count, tick = s.Tick;
            runner.DebugBotPlaysHuman = true;
            for (int i = 0; i < 60; i++) { runner.DebugFastForward(20); yield return null; Assert.IsNull(GuideHud.Now, "no tip after Skip all"); }
            runner.DebugBotPlaysHuman = false;
            yield return SimWait.Ticks(runner, 3);
            Assert.AreEqual(seen, GuideHud.History.Count);
            Assert.Greater(s.Tick, tick + 1000, "the match runs on");
            Assert.AreEqual(Winner.None, s.Winner, "still being played");
            Assert.IsFalse(Shown(guide));
            Debug.Log("guide test: tips shown " + string.Join(", ", GuideHud.History) + ", tick " + s.Tick);
        }
    }
}
