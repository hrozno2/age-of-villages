using System.Collections;
using System.Collections.Generic;
using System.IO;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // The front end: main menu -> map picker -> team screen -> match; Continue with and without a save; settings that
    // persist; the tutorial walked step by step; and no overlaps at 1920 x 1080 and 1366 x 768. Screenshots come from a
    // built player run with -menuShots <folder> (MenuShots.cs): batch-mode panel captures garble their text.
    public class MenuFlowTest
    {
        readonly Dictionary<string, string> savedPrefs = new Dictionary<string, string>();

        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
            Keep(MatchAudio.MasterKey); Keep(MatchAudio.MutedKey); Keep(GameSettings.EdgePanKey); Keep(GameSettings.TutorialOfferedKey);
            Keep(GameSettings.QualityKey);
        }

        [TearDown]
        public void PutPrefsBack()
        {
            foreach (var kv in savedPrefs)
            {
                if (kv.Value == null) PlayerPrefs.DeleteKey(kv.Key);
                else if (kv.Key == MatchAudio.MasterKey) PlayerPrefs.SetFloat(kv.Key, float.Parse(kv.Value, System.Globalization.CultureInfo.InvariantCulture));
                else PlayerPrefs.SetInt(kv.Key, int.Parse(kv.Value));
            }
            savedPrefs.Clear();
            if (settings != null) { settings.targetTexture = null; settings.clearColor = false; }
            settings = null;
        }

        void Keep(string key)
        {
            if (!PlayerPrefs.HasKey(key)) { savedPrefs[key] = null; return; }
            savedPrefs[key] = key == MatchAudio.MasterKey
                ? PlayerPrefs.GetFloat(key).ToString(System.Globalization.CultureInfo.InvariantCulture)
                : PlayerPrefs.GetInt(key).ToString();
        }

        static void ClearSaves()
        {
            foreach (var s in SaveSlots.All) if (File.Exists(SaveSlots.PathOf(s))) File.Delete(SaveSlots.PathOf(s));
        }

        static IEnumerator OpenMenu()
        {
            yield return SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return null;
            yield return null;
        }

        static IEnumerator WaitForMatch(float seconds = 30f)
        {
            float giveUp = Time.realtimeSinceStartup + seconds;
            MatchRunner runner = null;
            while (Time.realtimeSinceStartup < giveUp)
            {
                runner = Object.FindAnyObjectByType<MatchRunner>();
                if (runner != null && SceneManager.GetActiveScene().name == MatchLaunch.MatchSceneName) break;
                yield return null;
            }
            Assert.IsNotNull(runner, "the match scene opened");
            yield return null;
        }

        [UnityTest]
        public IEnumerator NewGamePicksAMapShowsThePosseAndStartsTheMatch()
        {
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            yield return OpenMenu();
            var menu = Object.FindAnyObjectByType<MainMenu>();
            Assert.IsNotNull(menu, "the first scene is the main menu");
            var shot = Object.FindAnyObjectByType<MenuShot>();
            Assert.IsNotNull(shot);
            Assert.GreaterOrEqual(shot.Heroes.Count, 1, "a hero stands in the shot");

            menu.NewGame();
            Assert.AreEqual(MainMenu.Screen.Maps, menu.Showing);
            var root = menu.GetComponent<UIDocument>().rootVisualElement;
            Assert.IsNotNull(root.Q("map-Badlands"));
            Assert.IsNotNull(root.Q("map-OneLane"));
            Assert.IsNotNull(root.Q("map-ThreeLanes"));
            menu.PickMap(MapLayout.Badlands);
            menu.ShowTeam();
            Assert.AreEqual(MainMenu.Screen.Team, menu.Showing);
            var grid = root.Q("team-grid");
            Assert.AreEqual(5, grid.childCount, "five heroes on Badlands");
            for (int i = 0; i < 5; i++) Assert.IsNotEmpty(root.Q<Label>("hero-tip-" + i).text, "every hero has a town tip");
            Assert.IsNotEmpty(root.Q<Label>("team-enemy-line").text);

            menu.ShowMaps();
            menu.PickMap(MapLayout.OneLane);
            menu.ShowTeam();
            Assert.AreEqual(1, root.Q("team-grid").childCount, "one hero a side on One Lane");
            int seed = menu.Seed;
            menu.StartMatch();
            yield return WaitForMatch();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            Assert.AreEqual(MapLayout.OneLane, runner.Layout);
            Assert.AreEqual(seed, runner.Seed);
            yield return SimWait.Ticks(runner, 3);
            Assert.IsFalse(Object.FindAnyObjectByType<TutorialOverlay>().Active, "no tutorial in a plain match");
            yield return TextPixels.AssertDrawsOnScreen("at the end of NewGamePicksAMapShowsThePosseAndStartsTheMatch");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator ContinueIsOffWithoutASaveAndResumesTheNewestOne()
        {
            ClearSaves();
            yield return OpenMenu();
            var menu = Object.FindAnyObjectByType<MainMenu>();
            var root = menu.GetComponent<UIDocument>().rootVisualElement;
            Assert.IsFalse(root.Q<Button>("menu-continue").enabledSelf, "Continue is off with no save");
            StringAssert.Contains("No saved match", root.Q<Label>("menu-continue-reason").text);

            // A broken quick save is listed as such and does not crash the menu.
            Directory.CreateDirectory(SaveSlots.Folder);
            File.WriteAllText(SaveSlots.PathOf(SaveSlots.Quick), "not a save");
            menu.ShowLoad();
            var broken = root.Q<Button>("menu-load-" + SaveSlots.Quick);
            Assert.IsFalse(broken.enabledSelf);
            StringAssert.Contains("no longer loads", broken.text);
            menu.ShowTitle();
            Assert.IsFalse(root.Q<Button>("menu-continue").enabledSelf, "a broken save is not continued");
            StringAssert.Contains("can't be read", root.Q<Label>("menu-continue-reason").text);

            // Play a little, quit to the menu (autosaves), Continue.
            yield return MatchScene.Load();
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            runner.DebugFastForward(200);
            yield return SimWait.Ticks(runner, 2);
            runner.Paused = true;
            int tick = runner.Match.State.Tick;
            ulong sum = runner.Match.Checksum();
            MatchLaunch.ToMenu();
            yield return null;
            yield return null;
            Assert.IsTrue(File.Exists(SaveSlots.PathOf(SaveSlots.Auto)), "quitting to the menu autosaved");

            menu = Object.FindAnyObjectByType<MainMenu>();
            root = menu.GetComponent<UIDocument>().rootVisualElement;
            Assert.IsTrue(root.Q<Button>("menu-continue").enabledSelf, "Continue is on with a save");
            menu.ContinueSave();
            yield return WaitForMatch();
            runner = Object.FindAnyObjectByType<MatchRunner>();
            var card = Object.FindAnyObjectByType<LoadingCard>();
            Assert.IsNotNull(card);
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (runner.IsLoading && Time.realtimeSinceStartup < giveUp) yield return null;
            yield return null;
            Assert.IsFalse(card.Failed);
            Assert.AreEqual(tick, runner.Match.State.Tick);
            Assert.AreEqual(sum, runner.Match.Checksum());
            Assert.IsFalse(card.Shown, "the card goes once the match is back");
            ClearSaves();
            yield return TextPixels.AssertDrawsOnScreen("at the end of ContinueIsOffWithoutASaveAndResumesTheNewestOne");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator SettingsPersistIntoTheMatch()
        {
            yield return OpenMenu();
            var menu = Object.FindAnyObjectByType<MainMenu>();
            var root = menu.GetComponent<UIDocument>().rootVisualElement;
            menu.ShowSettings();
            Assert.IsNotNull(root.Q("settings-volume"));
            GameSettings.SetMaster(0.3f);
            GameSettings.SetEdgePan(false);
            GameSettings.SetMuted(false);
            menu.ShowSettings();
            Assert.AreEqual("30%", root.Q<Label>("settings-volume-value").text);
            Assert.AreEqual("Off", root.Q<Button>("settings-edgepan-toggle").text);

            yield return MatchScene.Load();
            yield return SimWait.SceneStarted();
            Assert.IsFalse(Object.FindAnyObjectByType<RtsCamera>().EdgePan, "edge scroll stays off in the match");
            var audio = Object.FindAnyObjectByType<MatchAudio>();
            Assert.AreEqual(0.3f, audio.Master, 1e-4f, "the match plays at the stored volume");

            // The pause menu has the same settings.
            var screen = Object.FindAnyObjectByType<EndScreen>();
            screen.OpenMenu();
            yield return null;
            var hudRoot = Object.FindAnyObjectByType<HudController>().Root;
            Assert.IsNotNull(hudRoot.Q<Button>("pause-settings"));
            Assert.IsNotNull(hudRoot.Q<Button>("pause-quit"));
            screen.Resume();
            yield return TextPixels.AssertDrawsOnScreen("at the end of SettingsPersistIntoTheMatch");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator TheTutorialWalksEveryStepAndTheMatchGoesOn()
        {
            yield return OpenMenu();
            var menu = Object.FindAnyObjectByType<MainMenu>();
            menu.StartTutorial();
            yield return WaitForMatch();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            yield return SimWait.Ticks(runner, 2);
            Assert.AreEqual(MapLayout.Badlands, runner.Layout);
            Assert.AreEqual(MatchLaunch.TutorialSeed, runner.Seed);
            var tut = Object.FindAnyObjectByType<TutorialOverlay>();
            Assert.IsTrue(tut.Active, "the tutorial is running");
            var hud = Object.FindAnyObjectByType<HudController>();
            Assert.IsNotNull(hud.Root.Q("tutorial-skip-all"), "Skip tutorial is on the card");
            var m = runner.Match;
            int guard = 0;
            while (tut.Active && guard++ < 20)
            {
                yield return null; yield return null;
                string id = tut.StepId;
                switch (id)
                {
                    case "intro":
                    case "market":
                    case "boons":
                    case "calls": // glue round
                    case "yours":
                        tut.Advance();
                        break;
                    case "build":
                        int house = DefIndex.Building(m.Defs, "house");
                        runner.Enqueue(new PlaceBuilding { Player = 0, Def = house, Origin = MatchSceneSmokeTest.FindValidSpot(m, 0, house) });
                        break;
                    case "staff":
                        runner.Enqueue(new AutoWorkers { Player = 0, BuildingId = m.State.Buildings[0].Id });
                        break;
                    case "wave":
                        runner.DebugFastForward(m.State.Players[0].WaveCountdown + 2);
                        break;
                    case "hero":
                        var panel = Object.FindAnyObjectByType<HeroPanel>();
                        panel.Select(panel.Slot == 1 ? 2 : 1);
                        break;
                    case "shop":
                        runner.Enqueue(new QueueCraft { Player = 0, Item = 0 });
                        break;
                    case "keys":
                        hud.State.ForceScoreboard = true;
                        break;
                    default:
                        Assert.Fail("unexpected step " + id);
                        break;
                }
                string before = id;
                float giveUp = Time.realtimeSinceStartup + 10f;
                while (tut.Active && tut.StepId == before && Time.realtimeSinceStartup < giveUp) yield return null;
                Assert.AreNotEqual(before, tut.StepId, "doing the thing ends step " + before);
                hud.State.ForceScoreboard = false;
            }
            Assert.IsTrue(tut.Finished);
            CollectionAssert.AreEqual(new[] { "intro", "build", "staff", "market", "wave", "hero", "shop", "boons", "calls", "keys", "yours" }, tut.ShownSteps);
            Assert.IsNull(hud.Root.Q("tutorial-layer"), "the overlay is gone");
            int t0 = runner.Match.State.Tick;
            yield return SimWait.Ticks(runner, 3);
            Assert.Greater(runner.Match.State.Tick, t0, "the match simply goes on");
            yield return TextPixels.AssertDrawsOnScreen("at the end of TheTutorialWalksEveryStepAndTheMatchGoesOn");
            LogAssert.NoUnexpectedReceived();
        }

        // ---------------- Layout ----------------

        PanelSettings settings;

        [UnityTest]
        public IEnumerator NothingOverlapsOnAnyMenuScreenAtEitherSize()
        {
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 0);
            var problems = new List<string>();
            for (int variant = 0; variant < 2; variant++)
            {
                MenuShot.ForcedSeed = 1000 + variant * 7919;
                yield return OpenMenu();
                var menu = Object.FindAnyObjectByType<MainMenu>();
                var doc = menu.GetComponent<UIDocument>();
                settings = doc.panelSettings;
                var root = doc.rootVisualElement;
                foreach (var size in new[] { new Vector2Int(1920, 1080), new Vector2Int(1366, 768) })
                {
                    var rt = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32);
                    settings.targetTexture = rt;
                    settings.clearColor = true;
                    settings.colorClearValue = new Color(0, 0, 0, 0);
                    for (int screen = 0; screen < (variant == 0 ? 6 : 1); screen++)
                    {
                        string name;
                        switch (screen)
                        {
                            case 0: menu.ShowTitle(); name = "title"; break;
                            case 1: menu.ShowLoad(); name = "load"; break;
                            case 2: menu.ShowSettings(); name = "settings"; break;
                            case 3: menu.NewGame(); name = "tutorial-offer"; break;
                            case 4: menu.ShowMaps(); name = "maps"; break;
                            default: menu.PickMap(MapLayout.Badlands); menu.ShowTeam(); name = "team"; break;
                        }
                        for (int f = 0; f < 4; f++) yield return null;
                        Check(root, name + " at " + size.x, problems);
                        if (System.Environment.GetEnvironmentVariable("AOV_HUD_SHOTS") == "1")
                        {
                            // The capture first, then a check that text draws at all: a capture without text is never written.
                            var png = Shoot(rt);
                            yield return TextPixels.AssertDraws(doc, "in the menu shot " + name + " at " + size.x);
                            Write(png, name + "-v" + variant + "-" + size.x);
                        }
                    }
                    settings.targetTexture = null;
                    yield return null;
                    rt.Release(); Object.Destroy(rt);
                }
            }
            settings = null;
            Assert.IsEmpty(problems, string.Join("\n", problems));
            yield return TextPixels.AssertDraws(Object.FindAnyObjectByType<MainMenu>().GetComponent<UIDocument>(), "after every menu screen");
            LogAssert.NoUnexpectedReceived();
        }

        // wiring: with AOV_HUD_SHOTS=1 each screen, the menu's camera under the UI, goes to docs/superpowers/mockups/menu/.
        static byte[] Shoot(RenderTexture ui)
        {
            int w = ui.width, h = ui.height;
            var cam = Camera.main;
            var world = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            if (cam != null) { var before = cam.targetTexture; cam.targetTexture = world; cam.Render(); cam.targetTexture = before; }
            var a = ReadBack(world, w, h);
            var b = ReadBack(ui, w, h);
            var pa = a.GetPixels32(); var pb = b.GetPixels32();
            for (int i = 0; i < pa.Length; i++)
            {
                float k = pb[i].a / 255f;
                pa[i] = new Color32((byte)Mathf.Clamp(pb[i].r + pa[i].r * (1f - k), 0, 255), (byte)Mathf.Clamp(pb[i].g + pa[i].g * (1f - k), 0, 255),
                    (byte)Mathf.Clamp(pb[i].b + pa[i].b * (1f - k), 0, 255), 255);
            }
            a.SetPixels32(pa); a.Apply();
            var png = a.EncodeToPNG();
            Object.Destroy(a); Object.Destroy(b); world.Release(); Object.Destroy(world);
            return png;
        }

        static void Write(byte[] png, string name)
        {
            var folder = System.IO.Path.Combine(Application.dataPath, "..", "docs", "superpowers", "mockups", "menu");
            System.IO.Directory.CreateDirectory(folder);
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, "wired-" + name + ".png"), png);
        }

        static Texture2D ReadBack(RenderTexture rt, int w, int h)
        {
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            t.Apply();
            RenderTexture.active = prev;
            return t;
        }

        static bool Shown(VisualElement e)
        {
            for (var p = e; p != null; p = p.parent)
                if (p.resolvedStyle.display == DisplayStyle.None) return false;
            return e.worldBound.width >= 1f && e.worldBound.height >= 1f;
        }

        // The shown top-level parts (side panel, centre card, caption) do not overlap and stay on screen; nothing inside a
        // card spills out of it; buttons and cards in one row do not overlap each other.
        static void Check(VisualElement root, string where, List<string> problems)
        {
            var menu = root.Q("menu");
            var screen = root.panel.visualTree.layout;
            var tops = new List<VisualElement>();
            foreach (var n in new[] { "menu-side", "menu-caption" })
            {
                var e = menu.Q(n);
                if (e != null && Shown(e) && !(e is Label l && string.IsNullOrEmpty(l.text))) tops.Add(e);
            }
            var center = menu.Q("menu-center");
            VisualElement card = null;
            if (Shown(center)) { card = center.childCount > 0 ? center[0] : null; if (card != null) tops.Add(card); }
            foreach (var e in tops)
            {
                var r = e.worldBound;
                if (r.xMin < -0.5f || r.yMin < -0.5f || r.xMax > screen.width + 0.5f || r.yMax > screen.height + 0.5f)
                    problems.Add(where + ": " + e.name + " " + r + " leaves the screen " + screen.size);
                Spill(e, r, where, problems);
            }
            for (int i = 0; i < tops.Count; i++)
                for (int j = i + 1; j < tops.Count; j++)
                    if (tops[i].worldBound.Overlaps(tops[j].worldBound))
                        problems.Add(where + ": " + tops[i].name + " overlaps " + tops[j].name);
            Siblings(menu, where, problems);
        }

        static void Spill(VisualElement e, Rect region, string where, List<string> problems)
        {
            foreach (var c in e.Children())
            {
                if (!Shown(c) || c.ClassListContains("map-card__ribbon")) continue;
                var r = c.worldBound;
                if (r.xMin < region.xMin - 1f || r.yMin < region.yMin - 1f || r.xMax > region.xMax + 1f || r.yMax > region.yMax + 1f)
                    problems.Add(where + ": " + Name(c) + " " + r + " spills out of " + region);
                if (!c.ClassListContains("portrait")) Spill(c, region, where, problems);
            }
        }

        static void Siblings(VisualElement e, string where, List<string> problems)
        {
            var kids = new List<VisualElement>();
            foreach (var c in e.Children())
                if (Shown(c) && (c is Button || c.ClassListContains("hero-card") || c.ClassListContains("map-card"))) kids.Add(c);
            for (int i = 0; i < kids.Count; i++)
                for (int j = i + 1; j < kids.Count; j++)
                {
                    var a = kids[i].worldBound; var b = kids[j].worldBound;
                    var sa = new Rect(a.x + 0.5f, a.y + 0.5f, a.width - 1f, a.height - 1f);
                    if (sa.Overlaps(new Rect(b.x + 0.5f, b.y + 0.5f, b.width - 1f, b.height - 1f)))
                        problems.Add(where + ": " + Name(kids[i]) + " overlaps " + Name(kids[j]));
                }
            foreach (var c in e.Children()) if (Shown(c)) Siblings(c, where, problems);
        }

        static string Name(VisualElement e)
        {
            return (string.IsNullOrEmpty(e.name) ? e.GetType().Name : e.name) + (e is TextElement t ? " \"" + t.text + "\"" : "");
        }
    }
}
