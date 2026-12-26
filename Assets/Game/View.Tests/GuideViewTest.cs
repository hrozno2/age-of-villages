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

            // The goals of the first two chapters, met in the match's own state or by hand; the bot builds.
            runner.DebugBotPlaysHuman = true;
            Click(hud.Root.Q<Button>("lesson-show-3"));
            for (int i = 0; i < 1500 && list.Chapter == 0; i++)
            {
                if (i % 50 == 0) Click(hud.Root.Q<Button>("trail-all-1"));
                runner.DebugFastForward(10); yield return null;
            }
            Assert.AreEqual(1, list.Chapter, "the first chapter is done and the next one opens");
            for (int i = 0; i < 3000 && !list.Choosing; i++)
            {
                if (i == 1) hud.State.SetHero(true);
                if (i == 5) hud.State.SetHero(false);
                if (i == 10) Click(hud.Root.Q<Button>("lesson-show-4"));
                if (i == 20) { Object.FindAnyObjectByType<PlacementController>().Select(0); InfoMode.Asked = true; }
                runner.DebugFastForward(10); yield return null;
                if (list.Met(1, 1)) continue;
                Beside(runner, "smithy"); // the bot need not look for this one
            }
            Assert.IsTrue(list.Choosing, "after the basics the player picks");
            Assert.IsTrue(runner.Paused, "and the match waits");
            yield return null;
            Assert.IsTrue(Shown(hud.Root.Q(LessonHud.ChoiceName)));
            yield return Shot(doc, "guide-choice", 1366, 768);
            Click(hud.Root.Q<Button>("lesson-alone"));
            for (int f = 0; f < 4; f++) yield return null;
            Assert.IsFalse(runner.Paused || Shown(hud.Root.Q(LessonHud.PanelName)), "alone: no list, and the match runs");
            int tick = s.Tick;
            for (int i = 0; i < 60; i++) { runner.DebugFastForward(20); yield return null; Assert.IsNull(GuideHud.Now, "and no tips"); }
            Assert.Greater(s.Tick, tick + 1000, "the match runs on");
        }

        // One of these against a friend, once it can be paid.
        static void Beside(MatchRunner runner, string id)
        {
            var s = runner.Match.State; var d = runner.Match.Defs; int me = runner.HumanPlayer, def = DefIndex.Building(d, id);
            if (s.Tick % 100 != 0) return;
            var sites = new StreamNeighbours.Sites();
            sites.Prepare(s, d, me, def);
            var links = new System.Collections.Generic.List<NeighbourLink>();
            var hall = s.Map.TownHalls[me];
            for (int y = hall.Y - 20; y <= hall.Y + 20; y++)
                for (int x = hall.X - 20; x <= hall.X + 20; x++)
                {
                    links.Clear();
                    sites.At(x, y, links);
                    if (links.Count == 0 || Placement.Validate(s, d, me, def, new TilePos(x, y)) != PlacementResult.Ok) continue;
                    runner.Enqueue(new PlaceBuilding { Player = me, Def = def, Origin = new TilePos(x, y) });
                    return;
                }
        }
    }
}
