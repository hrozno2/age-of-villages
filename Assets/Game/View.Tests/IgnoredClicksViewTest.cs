#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using AgeOfVillages.Sim;
using AgeOfVillages.View.Cine;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Button = UnityEngine.UIElements.Button;
using Key = UnityEngine.InputSystem.Key;
using MouseButton = UnityEngine.InputSystem.LowLevel.MouseButton;

namespace AgeOfVillages.View.Tests
{
    // What two new players clicked, pressed and missed in their first match (24 Dec), in the core game with the real mouse
    // and keys on a screen of 1366x768. Pictures: <name>-<AOV_SHOT_TAG or "after">.png in ~/.cache/age-of-villages/ignored-clicks.
    public class IgnoredClicksViewTest
    {
        const int W = 1366, H = 768;

        static readonly BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        static EditorWindow GameView { get { return EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")); } }
        int keptSize;
        InputSettings.BackgroundBehavior keptBackground;
        InputSettings.EditorInputBehaviorInPlayMode keptEditor;
        Mouse mouse;
        Keyboard keys;

        MatchRunner runner;
        MatchState s;
        int me;
        HudController hud;
        PlacementController placement;
        EndScreen end;
        RtsCamera rig;

        [OneTimeSetUp]
        public void TakeTheScreen()
        {
            keptSize = (int)GameView.GetType().GetProperty("selectedSizeIndex", Any).GetValue(GameView);
            NewPlayerSeat.SetScreenSize();
            var set = InputSystem.settings;
            keptBackground = set.backgroundBehavior; keptEditor = set.editorInputBehaviorInPlayMode;
            set.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            set.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            mouse = Mouse.current ?? InputSystem.AddDevice<Mouse>();
            if (!mouse.enabled) InputSystem.EnableDevice(mouse);
            keys = InputSystem.AddDevice<Keyboard>("Test keyboard");
            if (!keys.enabled) InputSystem.EnableDevice(keys);
        }

        [OneTimeTearDown]
        public void GiveTheScreenBack()
        {
            InputSystem.RemoveDevice(keys);
            InputSystem.settings.backgroundBehavior = keptBackground; InputSystem.settings.editorInputBehaviorInPlayMode = keptEditor;
            GameView.GetType().GetMethod("SizeSelectionCallback", Any).Invoke(GameView, new object[] { keptSize, null });
        }

        [TearDown]
        public void PutThingsBack()
        {
            NewPlayerSeat.SetScreenSize();
            CineSettings.ForceAuto = null;
            typeof(SkirmishSetup).GetProperty("Last").SetValue(null, null);
            typeof(MatchLaunch).GetProperty("Guided").SetValue(null, false);
        }

        IEnumerator CoreGame(int w = W, int h = H)
        {
            CineSettings.ForceAuto = false; // no opening scene
            typeof(SkirmishSetup).GetProperty("Last").SetValue(null, new SkirmishSetup { HouseRules = "stream" });
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            runner = Object.FindAnyObjectByType<MatchRunner>();
            s = runner.Match.State; me = runner.HumanPlayer;
            hud = Object.FindAnyObjectByType<HudController>();
            placement = Object.FindAnyObjectByType<PlacementController>();
            end = Object.FindAnyObjectByType<EndScreen>();
            rig = Object.FindAnyObjectByType<RtsCamera>();
            Assert.IsTrue(Sim.Stream.On(s), "the core game");
            Assert.AreEqual(new Vector2Int(w, h), new Vector2Int(Screen.width, Screen.height));
            s.Players[me].Wood = s.Players[me].Gold = 5000000;
            yield return Frames(3);
        }

        static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        // at: pixels from the bottom left, as the Input System counts.
        IEnumerator MouseAt(Vector2 at, MouseButton? down = null)
        {
            var state = new MouseState { position = at };
            InputSystem.QueueStateEvent(mouse, down.HasValue ? state.WithButton(down.Value) : state);
            yield return Frames(2);
        }

        IEnumerator Click(Vector2 at, MouseButton button = MouseButton.Left) { yield return MouseAt(at); yield return MouseAt(at, button); yield return MouseAt(at); }

        IEnumerator PressEscape()
        {
            keys.MakeCurrent();
            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.Escape));
            yield return Frames(2);
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            yield return Frames(2);
        }

        static void Press(Button b) { Assert.IsNotNull(b); using (var e = NavigationSubmitEvent.GetPooled()) { e.target = b; b.SendEvent(e); } }

        Building Hall(int player) { return s.Buildings.Find(b => b.Id == s.Occupancy.BuildingAt(s.Map.TownHalls[player])); }
        Vector3 HallAt(int player) { return WorldSpace.FootprintCenter(s.Map.TownHalls[player], 3, 3); }
        static float Apart(Vector3 a, Vector3 b) { return Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z)); }

        // World and HUD in one picture, from where the player looks.
        IEnumerator Shot(string name)
        {
            var settings = hud.GetComponent<UIDocument>().panelSettings;
            int w = Screen.width, h = Screen.height;
            var top = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32); var ground = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            settings.targetTexture = top; settings.clearColor = true; settings.colorClearValue = Color.clear;
            yield return Frames(3);
            var cam = Camera.main;
            cam.targetTexture = ground; cam.Render(); cam.targetTexture = null;
            var under = Read(ground); var over = Read(top);
            var a = under.GetPixels32(); var b = over.GetPixels32();
            for (int i = 0; i < a.Length; i++)
            {
                float k = 1f - b[i].a / 255f;
                b[i] = new Color32((byte)Mathf.Min(255f, b[i].r + a[i].r * k), (byte)Mathf.Min(255f, b[i].g + a[i].g * k), (byte)Mathf.Min(255f, b[i].b + a[i].b * k), 255);
            }
            over.SetPixels32(b);
            string folder = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), ".cache/age-of-villages/ignored-clicks");
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, name + "-" + (System.Environment.GetEnvironmentVariable("AOV_SHOT_TAG") ?? "after") + ".png"), over.EncodeToPNG());
            settings.targetTexture = null; settings.clearColor = false;
            Object.Destroy(under); Object.Destroy(over);
            top.Release(); ground.Release(); Object.Destroy(top); Object.Destroy(ground);
            yield return null;
        }

        static Texture2D Read(RenderTexture from)
        {
            var before = RenderTexture.active;
            RenderTexture.active = from;
            var t = new Texture2D(from.width, from.height, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, from.width, from.height), 0, 0);
            RenderTexture.active = before;
            return t;
        }

        // Finding 1: House pressed twice put the house away, and a click on taken ground did nothing at all.
        [UnityTest, Timeout(300000)]
        public IEnumerator TheSameButtonKeepsTheBuildingAndARefusedClickSaysWhyInFull()
        {
            yield return CoreGame();
            int house = DefIndex.Building(runner.Match.Defs, "house");
            var button = hud.Root.Q<Button>("build-house");
            Press(button); yield return null;
            Press(button); yield return null;
            Assert.IsTrue(placement.Active && placement.Def == house, "a double click is one press: the house stays in hand");
            yield return PressEscape();
            Assert.IsFalse(placement.Active, "Esc puts it away");
            Assert.IsFalse(end.MenuOpen, "and only that");
            Press(button); yield return null;

            // Ground that is refused, at the screen's left edge.
            rig.LookAt(HallAt(me), 18f);
            Vector2 at = default;
            bool found = false;
            for (int y = H - 60; y > H / 2 && !found; y -= 20)
            {
                at = new Vector2(40f, y);
                yield return MouseAt(at);
                found = placement.HasSpot && placement.Result != PlacementResult.Ok;
            }
            Assert.IsTrue(found, "refused ground at the left edge");
            yield return Frames(3);
            var why = hud.Root.Q<Label>(className: "reason");
            yield return Shot("reason-at-the-edge");
            Debug.Log("ignored clicks: \"" + why.text + "\" at " + why.worldBound);
            Assert.GreaterOrEqual(why.worldBound.xMin, 0f, why.text);
            int orders = runner.Session.Recorded.Count;
            yield return Click(at);
            Assert.IsTrue(placement.Active, "it stays in hand");
            Assert.AreEqual(orders, runner.Session.Recorded.Count, "no order went out");
            Assert.IsTrue(why.ClassListContains("refused"), "the click is answered by the reason");

            // Close over the bottom bar the words stand over the bar, not under it.
            float bar = hud.Root.Q("build-dock").worldBound.yMin, perPixel = hud.Root.worldBound.height / H;
            found = false;
            for (float x = 300f; x < 1000f && !found; x += 40f)
            {
                yield return MouseAt(new Vector2(x, H - bar / perPixel + 6f));
                found = placement.HasSpot && placement.Result != PlacementResult.Ok;
            }
            Assert.IsTrue(found, "refused ground just over the bar");
            yield return Frames(3);
            yield return Shot("reason-over-the-bar");
            Assert.Greater(why.worldBound.yMax, bar, "the words reach over the bar");
            Assert.LessOrEqual(why.worldBound.yMax, hud.Root.worldBound.yMax);
            Assert.Greater(why.parent.IndexOf(why), why.parent.IndexOf(hud.Root.Q("build-dock")), "drawn after it");

            yield return Click(new Vector2(W * 0.5f, H * 0.6f), MouseButton.Right);
            Assert.IsFalse(placement.Active, "a right-click puts it away");
        }

        int clicks;

        // One click as a hand makes it, counted.
        IEnumerator HandClick(Vector2 at, MouseButton button = MouseButton.Left) { clicks++; yield return Click(at, button); }

        Vector2 On(string button)
        {
            var c = hud.Root.Q<Button>(button).worldBound.center; var all = hud.Root.worldBound;
            return new Vector2(c.x / all.width * Screen.width, Screen.height - c.y / all.height * Screen.height);
        }

        int Mine(int def) { return s.Buildings.Count(b => b.Owner == me && b.Def == def); }

        // Free ground for this many of the building side by side, a gap of one tile between them, nobody near.
        Vector3[] Row(int def, int many)
        {
            var d = runner.Match.Defs; var bd = d.buildings[def]; var hall = s.Map.TownHalls[me];
            for (int r = 4; r < 16; r++)
                for (int y = hall.Y - r; y <= hall.Y + r; y++)
                    for (int x = hall.X - r; x <= hall.X + r; x++)
                    {
                        var all = Enumerable.Range(0, many).Select(i => new TilePos(x + i * (bd.width + 1), y)).ToArray();
                        if (all.Any(o => Placement.Validate(s, d, me, def, o) != PlacementResult.Ok)) continue;
                        var at = all.Select(o => WorldSpace.FootprintCenter(o, bd.width, bd.height)).ToArray();
                        if (s.Units.Any(u => at.Any(a => Apart(a, WorldSpace.FromMilli(u.Pos)) < 4f))) continue;
                        return at;
                    }
            Assert.Fail("no row of " + many + " " + bd.id);
            return null;
        }

        // "After placing one house I must press the button again for the next: clicking a lot." The button is pressed again
        // only when the house is gone, so the same test counts the clicks of a build without the change too.
        [UnityTest, Timeout(300000)]
        public IEnumerator ARowOfFourHousesTakesOnePressAndFourClicks()
        {
            yield return CoreGame();
            int house = DefIndex.Building(runner.Match.Defs, "house");
            var row = Row(house, 4);
            rig.LookAt((row[0] + row[3]) * 0.5f, 18f);
            yield return Frames(5);
            clicks = 0;
            int had = Mine(house);
            for (int i = 0; i < 4; i++)
            {
                if (!placement.Active) yield return HandClick(On("build-house"));
                yield return MouseAt(Camera.main.WorldToScreenPoint(row[i]));
                yield return Frames(3);
                if (i > 0) yield return Shot("row-" + i + "-next-in-hand");
                yield return HandClick(Camera.main.WorldToScreenPoint(row[i]));
                yield return SimWait.Ticks(runner, 3);
                Assert.AreEqual(had + i + 1, Mine(house), "house " + (i + 1) + " stands");
                yield return Shot("row-" + i + "-placed");
            }
            Debug.Log("fewer clicks: a row of four houses took " + clicks + " clicks");
            Assert.AreEqual(5, clicks);
            var words = hud.Root.Q<Label>("placement-reason");
            StringAssert.Contains("Right-click puts it away", words.text);

            yield return HandClick(Camera.main.WorldToScreenPoint(row[3]), MouseButton.Right);
            Assert.IsFalse(placement.Active, "a right-click puts it away");
            Assert.IsTrue(words.ClassListContains("hidden"));
            Assert.AreEqual(had + 4, Mine(house), "and takes nothing down");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TheHeldHouseIsPutAwayByWhateverIsNotAPlaceForIt()
        {
            yield return CoreGame();
            var d = runner.Match.Defs;
            int house = DefIndex.Building(d, "house");
            var row = Row(house, 7);
            rig.LookAt(row[3], 24f);
            yield return Frames(5);
            int next = 0, had = Mine(house);
            IEnumerator Place()
            {
                if (!placement.Active) yield return Click(On("build-house"));
                yield return Click(Camera.main.WorldToScreenPoint(row[next++]));
                yield return SimWait.Ticks(runner, 2);
                yield return new WaitForSecondsRealtime(0.5f);
                Assert.AreEqual(had + next, Mine(house));
                Assert.IsTrue(placement.Active, "the next one is in hand");
            }

            yield return Place();
            yield return PressEscape();
            Assert.IsFalse(placement.Active, "Esc"); Assert.IsFalse(end.MenuOpen);

            yield return Place();
            yield return Click(On("build-house"));
            Assert.IsFalse(placement.Active, "its button again");

            yield return Place();
            yield return Click(On("trail-all-0"));
            Assert.IsFalse(placement.Active, "another button");

            yield return Place();
            yield return Click(Camera.main.WorldToScreenPoint(row[0]));
            Assert.IsFalse(placement.Active, "a building that stands");
            Assert.AreEqual(house, s.Buildings.Find(b => b.Id == placement.SelectedBuildingId)?.Def, "which is picked by the same click");
            placement.Select(0);
            yield return Frames(10); // the build bar is back in the place of its card

            yield return Place();
            var hero = s.Units.Find(u => u.Owner == me && u.IsHero && u.Hp > 0);
            var stands = new Vec2i((int)(row[6].x * 1000), (int)(row[6].z * 1000));
            yield return MouseAt(Camera.main.WorldToScreenPoint(row[6]));
            for (int i = 0; i < 5; i++) { hero.Pos = stands; yield return SimWait.Ticks(runner, 1); } // kept on the spot, the match runs on
            yield return Shot("a-hero-under-the-pointer");
            hero.Pos = stands;
            yield return SimWait.Ticks(runner, 1);
            yield return Click(Camera.main.WorldToScreenPoint(row[6]));
            yield return SimWait.Ticks(runner, 3);
            Assert.IsFalse(placement.Active, "a hero"); Assert.AreEqual(had + next, Mine(house), "nothing is built on it");
        }

        // "I did not notice that a building still hung in my hand": for seven minutes.
        [UnityTest, Timeout(300000)]
        public IEnumerator AForgottenHouseLeavesTheHandByItself()
        {
            yield return CoreGame();
            int house = DefIndex.Building(runner.Match.Defs, "house");
            var row = Row(house, 2);
            rig.LookAt(row[0], 18f);
            yield return Frames(5);
            int had = Mine(house);

            // Taken in hand and never placed.
            yield return Click(On("build-house"));
            yield return MouseAt(Camera.main.WorldToScreenPoint(row[0]));
            yield return new WaitForSecondsRealtime(6f);
            Assert.IsTrue(placement.Active, "time enough to look for a place");
            yield return Click(Camera.main.WorldToScreenPoint(row[0]));
            yield return SimWait.Ticks(runner, 3);
            Assert.AreEqual(had + 1, Mine(house));

            // One was placed: the time counts from there.
            yield return MouseAt(Camera.main.WorldToScreenPoint(row[1]));
            yield return new WaitForSecondsRealtime(5f);
            Assert.IsTrue(placement.Active, "the next one is in hand");
            yield return Shot("forgotten-still-in-hand");
            yield return new WaitForSecondsRealtime(4f);
            Assert.IsFalse(placement.Active, "nine seconds after the last one");
            yield return Shot("forgotten-gone");
            yield return PressEscape();
            Assert.IsFalse(end.MenuOpen, "an Esc that comes late does not pause the match");
            yield return Click(Camera.main.WorldToScreenPoint(row[1]));
            yield return SimWait.Ticks(runner, 3);
            Assert.AreEqual(had + 1, Mine(house), "the click on free ground builds nothing");

            // Who still looks round for a place has not forgotten it.
            yield return Click(On("build-house"));
            yield return new WaitForSecondsRealtime(6f);
            rig.LookAt(row[1], 24f);
            yield return new WaitForSecondsRealtime(5f);
            Assert.IsTrue(placement.Active, "the view moved five seconds ago");
            yield return new WaitForSecondsRealtime(4f);
            Assert.IsFalse(placement.Active, "never placed, forgotten too");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator AClickOnTheHudEmptiesTheHandAndStillDoesItsJob()
        {
            yield return CoreGame();
            var d = runner.Match.Defs;
            int house = DefIndex.Building(d, "house");
            Building sheriff = null;
            yield return BuySectionTest.Build(runner, "sheriff", x => sheriff = x, x => x.Complete);
            var spot = Row(house, 1)[0];
            rig.LookAt(spot, 24f);
            yield return Frames(10);
            int had = Mine(house);

            // Nothing placed yet.
            int trail = Sim.Stream.LaneOf(s, sheriff.Id) == 0 ? 1 : 0;
            yield return Click(On("build-house"));
            Assert.AreEqual(house, placement.Def);
            yield return Click(On("trail-all-" + trail));
            Assert.IsFalse(placement.Active, "the trail control");
            yield return SimWait.Ticks(runner, 3);
            Assert.AreEqual(trail, Sim.Stream.LaneOf(s, sheriff.Id), "and the soldiers go there");

            yield return Click(On("build-house"));
            hud.State.SetHero(false);
            yield return Click(On("roster-tile-0"));
            Assert.IsFalse(placement.Active, "a face");
            Assert.IsTrue(hud.State.HeroOpen, "and the hero opens");
            hud.State.SetHero(false);
            yield return Frames(10);

            int tab = hud.BuildBar.Tab;
            yield return Click(On("build-house"));
            yield return Click(On("build-tab-support"));
            Assert.IsFalse(placement.Active, "a tab, nothing placed");
            Assert.AreNotEqual(tab, hud.BuildBar.Tab, "and it opens");
            hud.BuildBar.SelectTab(tab);
            yield return Frames(5);

            // The minimap only shows another place for it.
            yield return Click(On("build-house"));
            var map = hud.Root.Q("minimap-map").worldBound; var all = hud.Root.worldBound; var before = rig.Focus;
            yield return Click(new Vector2(map.center.x / all.width * Screen.width, Screen.height - map.center.y / all.height * Screen.height));
            Assert.AreEqual(house, placement.Def, "the minimap keeps it in hand");
            yield return Frames(20);
            Assert.Greater(Apart(before, rig.Focus), 2f, "and the view goes there");
            rig.LookAt(spot, 24f);
            yield return Frames(10);

            // One placed, the next in hand.
            yield return Click(Camera.main.WorldToScreenPoint(spot));
            yield return SimWait.Ticks(runner, 3);
            Assert.AreEqual(had + 1, Mine(house)); Assert.IsTrue(placement.Active);
            yield return Click(On("build-tab-support"));
            Assert.IsFalse(placement.Active, "a tab");
            Assert.AreNotEqual(tab, hud.BuildBar.Tab, "and it opens");
            yield return Shot("a-tab-empties-the-hand");

            // Another building's button changes what is in hand.
            hud.BuildBar.SelectTab(tab);
            yield return Frames(5);
            yield return Click(On("build-house"));
            var other = hud.BuildBar.Buttons.First(b => b.enabledSelf && b.name != "build-house" && b.worldBound.width > 0f && b.resolvedStyle.display != DisplayStyle.None);
            yield return Click(On(other.name));
            Assert.AreEqual(other.name, "build-" + d.buildings[placement.Def].id, "the other one instead of the House");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TheHeldHouseGoesWhenThePurseIsEmpty()
        {
            yield return CoreGame();
            var d = runner.Match.Defs;
            int house = DefIndex.Building(d, "house");
            var spot = Row(house, 1)[0];
            rig.LookAt(spot, 24f);
            yield return Frames(5);
            // Money for one, not for two.
            FactionSystem.BuildingCost(s, d, me, house, out int wood, out _);
            s.Players[me].Wood = wood * 1000 + 1000;
            yield return Click(On("build-house"));
            yield return Click(Camera.main.WorldToScreenPoint(spot));
            yield return SimWait.Ticks(runner, 3);
            var words = hud.Root.Q<Label>("placement-reason");
            Assert.IsFalse(placement.Active, "nothing left for another");
            Assert.AreEqual("Not enough wood for another House", words.text); Assert.IsFalse(words.ClassListContains("hidden"));
            yield return Shot("purse-empty");
            yield return new WaitForSecondsRealtime(3f);
            Assert.IsTrue(words.ClassListContains("hidden"), "said for a moment");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TheHeldSmithyGoesWithTheLastOneAllowed()
        {
            yield return CoreGame();
            var d = runner.Match.Defs;
            var words = hud.Root.Q<Label>("placement-reason");
            BuildBoard.OpenNow(s, d, me, "smithy");
            int smithy = DefIndex.Building(d, "smithy");
            var smithies = Row(smithy, 3);
            rig.LookAt(smithies[1], 24f);
            placement.Begin(smithy);
            yield return Frames(5);
            foreach (var at in smithies) { Assert.IsTrue(placement.Active); yield return Click(Camera.main.WorldToScreenPoint(at)); yield return SimWait.Ticks(runner, 3); }
            Assert.AreEqual(3, Mine(smithy));
            Assert.IsFalse(placement.Active, "three are the most");
            StringAssert.StartsWith("You have 3 of these already", words.text);
            yield return Shot("the-last-one");

            // A camp has a card of its own at the pointer: the words stand under it.
            int camp = DefIndex.Building(d, "lumbercamp");
            var from = MatchSceneSmokeTest.FindValidSpot(runner.Match, me, camp);
            Vector3 At(TilePos o) { return WorldSpace.FootprintCenter(o, d.buildings[camp].width, d.buildings[camp].height); }
            rig.LookAt(At(from), 24f);
            placement.Begin(camp);
            yield return Frames(5);
            yield return Click(Camera.main.WorldToScreenPoint(At(from)));
            yield return SimWait.Ticks(runner, 3);
            yield return MouseAt(Camera.main.WorldToScreenPoint(At(from) + Vector3.right * 5f));
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot("another-camp-in-hand");
            var card = hud.Root.Q("land-hover");
            Assert.IsTrue(placement.Active);
            if (!card.ClassListContains("hidden")) Assert.IsFalse(card.worldBound.Overlaps(words.worldBound), "the words keep clear of the camp's card");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TheHeldHouseFitsTheLargeScreenToo()
        {
            NewPlayerSeat.SetScreenSize(1920, 1080);
            yield return Frames(5);
            yield return CoreGame(1920, 1080);
            int house = DefIndex.Building(runner.Match.Defs, "house");
            var row = Row(house, 2);
            rig.LookAt(row[0], 18f);
            yield return Frames(5);
            yield return Click(On("build-house"));
            yield return Click(Camera.main.WorldToScreenPoint(row[0]));
            yield return SimWait.Ticks(runner, 3);
            yield return MouseAt(Camera.main.WorldToScreenPoint(row[1]));
            yield return Frames(3);
            yield return Shot("next-in-hand-1920");
            var words = hud.Root.Q<Label>("placement-reason");
            Assert.IsFalse(words.ClassListContains("hidden"));
            Assert.LessOrEqual(words.worldBound.xMax, hud.Root.worldBound.xMax);
        }

        // The match log counts the hand's work: two numbers a minute, nothing about what or where.
        [UnityTest, Timeout(300000)]
        public IEnumerator TheLogCountsClicksAndKeysOfEachMinute()
        {
            yield return CoreGame();
            string Last() { return File.ReadAllLines(runner.LogPath).Last(l => l.Contains("\"e\":\"snapshot\"")); }
            void ToTheMinute() { runner.DebugFastForward(MatchLog.SnapshotTicks - s.Tick % MatchLog.SnapshotTicks); }
            ToTheMinute();
            var free = new Vector2(W * 0.5f, H * 0.6f);
            yield return Click(free); yield return Click(free); yield return Click(free, MouseButton.Right);
            yield return PressEscape(); // the pause menu, and out of it
            yield return PressEscape();
            ToTheMinute();
            yield return new WaitForSecondsRealtime(3f); // the file is written every two seconds
            string line = Last();
            Debug.Log("fewer clicks: " + line);
            StringAssert.Contains("\"clicks\":3,\"keys\":2", line);
            ToTheMinute();
            yield return new WaitForSecondsRealtime(3f);
            StringAssert.Contains("\"clicks\":0,\"keys\":0", Last(), "since the last one only");
        }

        // Finding 12: the building was placed, so it was no longer in hand, and the Esc meant for it paused the match.
        [UnityTest, Timeout(300000)]
        public IEnumerator OneEscIsLetGoWhenTheThingHasClosedByItself()
        {
            yield return CoreGame();
            int sheriff = DefIndex.Building(runner.Match.Defs, "sheriff");
            var spot = MatchSceneSmokeTest.FindValidSpot(runner.Match, me, sheriff);
            var middle = WorldSpace.FootprintCenter(spot, runner.Match.Defs.buildings[sheriff].width, runner.Match.Defs.buildings[sheriff].height);
            rig.LookAt(middle, 18f);
            Press(hud.Root.Q<Button>("build-sheriff"));
            yield return Frames(2);
            yield return Click(Camera.main.WorldToScreenPoint(middle));
            Assert.IsFalse(placement.Active, "a soldier building is placed, and out of the hand: only the first one is free");
            yield return new WaitForSecondsRealtime(2f); // the two players' Esc came 1.2 and 2.1 seconds after the click
            yield return PressEscape();
            Assert.IsFalse(end.MenuOpen, "the Esc meant for the building does not pause the match");
            yield return PressEscape();
            Assert.IsTrue(end.MenuOpen, "the next Esc is the pause menu's again");
            yield return PressEscape();
            Assert.IsFalse(end.MenuOpen);

            // A building's card that goes because the building is gone.
            yield return SimWait.Ticks(runner, 3);
            var built = InfoCardControlsTest.BuildingAt(runner.Match, spot);
            Assert.IsNotNull(built);
            placement.Select(built.Id);
            yield return Frames(2);
            runner.Enqueue(new CancelBuilding { Player = me, BuildingId = built.Id });
            yield return SimWait.Ticks(runner, 2);
            Assert.AreEqual(0, placement.SelectedBuildingId, "its card closed by itself");
            yield return PressEscape();
            Assert.IsFalse(end.MenuOpen);
        }

        // Finding 2, "Demolish": the question was only in the title over the buttons.
        [UnityTest, Timeout(300000)]
        public IEnumerator DemolishAsksOnTheButtonItself()
        {
            yield return CoreGame();
            Building b = null;
            yield return BuySectionTest.Build(runner, "sheriff", x => b = x, x => x.Complete);
            rig.LookAt(WorldSpace.FootprintCenter(b.Origin, 3, 3), 18f);
            placement.Select(b.Id);
            yield return SimWait.Ticks(runner, 6);
            Press(hud.Root.Q<Button>(DemolishActions.DemolishName));
            yield return SimWait.Ticks(runner, 6);
            yield return Shot("demolish-asks");
            var word = hud.Root.Q<Button>(DemolishActions.DemolishName).Query<TextElement>().ToList().FirstOrDefault(t => t.text.Replace('\n', ' ') == "Click again");
            Assert.IsNotNull(word, "the button says what to do");
            float under = hud.Root.Q<Button>(DemolishActions.DemolishName).worldBound.width;
            Assert.LessOrEqual(word.MeasureTextSize(word.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x, under, "and keeps clear of the next button's price");
        }

        // Finding 11: at four minutes a film took the screen and the click under it.
        [UnityTest, Timeout(300000)]
        public IEnumerator TheFirstTrainIsACardInTheGuidedMatch()
        {
            yield return CoreGame();
            typeof(MatchLaunch).GetProperty("Guided").SetValue(null, true);
            CineSettings.ForceAuto = true;
            s.Lane.Train.NextRun = s.Tick + runner.Match.Defs.train.warningTicks;
            for (float give = Time.realtimeSinceStartup + 30f; s.Lane.Train.Phase != TrainPhase.Warning && Time.realtimeSinceStartup < give;) yield return null;
            Assert.AreEqual(TrainPhase.Warning, s.Lane.Train.Phase);
            yield return Frames(4);
            Assert.IsFalse(CineDirector.Current.Playing, "no film takes the screen");
            Assert.AreEqual(1, runner.GetComponent<MapEventView>().CardsOffered, "a Watch card instead");
        }

        Label Line(string words) { return hud.Root.Q("event-feed").Query<Label>(className: "news__text").ToList().FirstOrDefault(l => l.text.StartsWith(words)); }

        int Said(string words) { int n = 0; for (int i = 0; i < EventFeed.Current.Count; i++) if (EventFeed.Current.TextOf(i).StartsWith(words)) n++; return n; }

        // Finding 18: "I missed the moment, I did not even see the hall go down."
        [UnityTest, Timeout(300000)]
        public IEnumerator TheirTownHallIsNewsOnceAndItsFallIsSeen()
        {
            yield return CoreGame();
            const string Words = "Their Town Hall is under attack";
            rig.LookAt(HallAt(me), 18f);
            var hall = Hall(1 - me);
            hall.Hp -= 1000;
            yield return SimWait.Ticks(runner, 3);
            Assert.AreEqual(1, Said(Words), "the first hit is said");
            yield return Shot("their-hall-hit");
            Press(Line(Words).parent.Q<Button>(className: "news__do"));
            yield return null;
            Assert.Less(Apart(rig.Focus, HallAt(1 - me)), 2f, "Look goes there");
            rig.LookAt(HallAt(me), 18f);
            runner.DebugFastForward(AttackAlerts.QuietTicks + 5);
            hall.Hp -= 1000;
            yield return SimWait.Ticks(runner, 3);
            Assert.AreEqual(1, Said(Words), "once is enough");

            yield return Falls(1 - me, "Victory");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TheirOwnTownHallsFallIsSeenToo()
        {
            yield return CoreGame();
            rig.LookAt(HallAt(1 - me), 18f);
            yield return Falls(me, "Defeat");
        }

        IEnumerator Falls(int player, string title)
        {
            var screen = hud.Root.Q("end-screen");
            Hall(player).Hp = 0;
            for (float give = Time.realtimeSinceStartup + 10f; s.Winner == Winner.None && Time.realtimeSinceStartup < give;) yield return null;
            Assert.AreNotEqual(Winner.None, s.Winner);
            float fell = Time.realtimeSinceStartup;
            yield return null;
            Assert.AreEqual(DisplayStyle.None, screen.resolvedStyle.display, "the end screen waits");
            Assert.Less(Apart(rig.Focus, HallAt(player)), 2f, "the view is there");
            Assert.IsTrue(Object.FindObjectsByType<BuildingView>(FindObjectsInactive.Exclude).Any(v => v.Fallen && Apart(v.transform.position, HallAt(player)) < 2f), "and the hall is falling");
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Shot("hall-falls-" + title.ToLowerInvariant());
            Assert.AreEqual(0, Said("Tower"), "a Town Hall is no tower");
            while (screen.resolvedStyle.display == DisplayStyle.None && Time.realtimeSinceStartup < fell + 10f) yield return null;
            float after = Time.realtimeSinceStartup - fell;
            Debug.Log("ignored clicks: " + title + " after " + after + " s");
            Assert.That(after, Is.InRange(1.6f, 6f), "the hall is down before the end screen comes");
            Assert.AreEqual(title, hud.Root.Q<Label>("end-title").text);
        }

        // By-catch: four "Destroying assets is not permitted to avoid data loss" when the match was left (an error fails the test).
        [UnityTest]
        public IEnumerator TheRecordedMusicOutlivesTheSoundEngine()
        {
            var engine = AudioEngine.Ensure();
            yield return Frames(3);
            Object.Destroy(engine.gameObject);
            yield return Frames(2);
            LogAssert.NoUnexpectedReceived();
            AudioEngine.Ensure();
        }
    }
}
#endif
