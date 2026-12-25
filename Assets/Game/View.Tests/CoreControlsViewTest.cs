using System.Collections;
using System.Collections.Generic;
using System.IO;
using Stream = AgeOfVillages.Sim.Stream;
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
    // The core game's orders for many buildings: a box dragged over the town selects them and one click levels them all;
    // the strip's trail sets every soldier building's; a double click takes all of one kind; the town board shows them
    // all. Pictures go to AOV_HOUSERULES_SHOTS (or ~/.cache/age-of-villages/houserules-shots).
    public class CoreControlsViewTest
    {
        static readonly string[] SetupKeys = { SkirmishSetup.WeatherKey, SkirmishSetup.WeatherForKey, SkirmishSetup.RaceKey, SkirmishSetup.RivalRaceKey };
        readonly Dictionary<string, string> kept = new Dictionary<string, string>();
        bool inputChanged;
        InputSettings.BackgroundBehavior keptBackground;
        InputSettings.EditorInputBehaviorInPlayMode keptEditor;

        [SetUp]
        public void ForgetSetupPicks()
        {
            kept.Clear();
            foreach (var key in SetupKeys) { if (PlayerPrefs.HasKey(key)) kept[key] = PlayerPrefs.GetString(key); PlayerPrefs.DeleteKey(key); }
        }

        [TearDown]
        public void PutThingsBack()
        {
            foreach (var key in SetupKeys)
                if (kept.TryGetValue(key, out string was)) PlayerPrefs.SetString(key, was); else PlayerPrefs.DeleteKey(key);
            typeof(SkirmishSetup).GetProperty("Last").SetValue(null, null);
            StreamBoard.SetOpen(false);
            if (inputChanged)
            {
                InputSystem.settings.backgroundBehavior = keptBackground;
                InputSystem.settings.editorInputBehaviorInPlayMode = keptEditor;
                inputChanged = false;
            }
        }

        static string Folder
        {
            get
            {
                var f = System.Environment.GetEnvironmentVariable("AOV_HOUSERULES_SHOTS");
                return !string.IsNullOrEmpty(f) ? f : Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), ".cache/age-of-villages/houserules-shots");
            }
        }

        Mouse TheMouse()
        {
            if (!inputChanged)
            {
                var s = InputSystem.settings;
                keptBackground = s.backgroundBehavior; keptEditor = s.editorInputBehaviorInPlayMode;
                s.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                s.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                inputChanged = true;
            }
            var mouse = Mouse.current ?? InputSystem.AddDevice<Mouse>();
            if (!mouse.enabled) InputSystem.EnableDevice(mouse);
            return mouse;
        }

        static IEnumerator MouseAt(Mouse mouse, Vector2 at, bool down)
        {
            InputSystem.QueueStateEvent(mouse, new MouseState { position = at, buttons = (ushort)(down ? 1 : 0) });
            yield return null; yield return null;
        }

        static void Press(Button b) { using (var e = NavigationSubmitEvent.GetPooled()) { e.target = b; b.SendEvent(e); } }

        static bool Shown(VisualElement e)
        {
            for (var p = e; p != null; p = p.hierarchy.parent) if (p.resolvedStyle.display == DisplayStyle.None) return false;
            return e.worldBound.width > 0;
        }

        [UnityTest, Timeout(400000)]
        public IEnumerator ABoxOverTheTownLevelsThemAllAndOneTrailSetsEverySoldierBuilding()
        {
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return null; yield return null;
            var menu = Object.FindAnyObjectByType<MainMenu>();
            menu.NewGame();
            yield return null;
            menu.PickMap(MapLayout.Badlands);
            yield return null; yield return null;
            menu.StartMatch();
            MatchRunner runner = null;
            float giveUp = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < giveUp && (runner == null || runner.Match == null)) { yield return null; runner = Object.FindAnyObjectByType<MatchRunner>(); }
            var s = runner.Match.State; var d = runner.Match.Defs; int me = runner.HumanPlayer;
            var hud = Object.FindAnyObjectByType<HudController>();
            var hudDoc = hud.GetComponent<UIDocument>();
            var rig = Object.FindAnyObjectByType<RtsCamera>();
            var placement = Object.FindAnyObjectByType<PlacementController>();
            yield return SimWait.Ticks(runner, 3);
            Assert.IsTrue(Shown(hud.Root.Q(StreamControls.StripName)), "the trail strip is on from the start");

            runner.DebugBotPlaysHuman = true;
            runner.DebugFastForward(6000);
            runner.DebugBotPlaysHuman = false;
            yield return SimWait.Ticks(runner, 3);
            var soldiers = StreamOrders.SoldierBuildings(s, me);
            Debug.Log("core controls: soldier buildings " + soldiers.Count);
            Assert.GreaterOrEqual(soldiers.Count, 2, "the town has a few soldier buildings by now");
            s.Tech.Players[me].HallTier = TownTech.MaxTier(d);
            s.Players[me].Wood = s.Players[me].Gold = 900000000;

            // One trail for all of them, from the strip.
            var north = hud.Root.Q<Button>("trail-all-0");
            Assert.IsTrue(Shown(north));
            Press(north);
            yield return SimWait.Ticks(runner, 3);
            foreach (int id in soldiers) Assert.AreEqual(0, Stream.LaneOf(s, id), "every soldier building down the north trail");
            Press(hud.Root.Q<Button>("trail-all-3"));
            yield return SimWait.Ticks(runner, 3);
            foreach (int id in soldiers) Assert.AreEqual(Lanes.Count(s.Map), Stream.LaneOf(s, id), "or all split");
            yield return null;
            Assert.IsTrue(hud.Root.Q<Button>("trail-all-3").ClassListContains("current"), "the strip marks what they are all set to");

            // A box dragged over the soldier buildings with the mouse selects them.
            var cam = Camera.main;
            var first = s.Buildings.First(b => b.Id == soldiers[0]);
            rig.LookAt(WorldSpace.FromMilli(Geo.TileCenter(s.Map.TownHalls[me])), 34f);
            for (int f = 0; f < 6; f++) yield return null;
            var points = soldiers.Select(id => s.Buildings.First(b => b.Id == id)).Select(b => cam.WorldToScreenPoint(WorldSpace.FootprintCenter(b.Origin, d.buildings[b.Def].width, d.buildings[b.Def].height))).ToList();
            var inside = new List<int>();
            for (int i = 0; i < soldiers.Count; i++)
                if (points[i].z > 0 && points[i].x > 0 && points[i].y > 0 && points[i].x < Screen.width && points[i].y < Screen.height && !placement.IsOverUi(points[i])) inside.Add(i);
            Assert.GreaterOrEqual(inside.Count, 2, "two soldier buildings in view: " + string.Join(" ", points));
            var from = new Vector2(inside.Min(i => points[i].x) - 6f, inside.Min(i => points[i].y) - 6f);
            var to = new Vector2(inside.Max(i => points[i].x) + 6f, inside.Max(i => points[i].y) + 6f);
            Debug.Log("core controls: box " + from + " to " + to + " on a screen of " + Screen.width + "x" + Screen.height + ", over the HUD " + placement.IsOverUi(from) + "/" + placement.IsOverUi(to));
            var mouse = TheMouse();
            yield return MouseAt(mouse, from, false);
            yield return MouseAt(mouse, from, true);
            yield return MouseAt(mouse, Vector2.Lerp(from, to, 0.5f), true);
            Assert.IsTrue(placement.Boxing, "the box is being drawn");
            yield return MouseAt(mouse, to, true);
            yield return MouseAt(mouse, to, false);
            foreach (int i in inside) CollectionAssert.Contains(placement.Group, soldiers[i], "the box took every soldier building in it");
            var group = placement.Group.ToList();
            Assert.GreaterOrEqual(group.Count, 2);
            for (int f = 0; f < 10; f++) yield return null;
            var card = hud.Root.Q(StreamControls.GroupName);
            string chain = "";
            for (var e = card; e != null; e = e.hierarchy.parent) chain += (e.name ?? "?") + "[" + e.resolvedStyle.display + " " + string.Join(".", e.GetClasses()) + "] ";
            Debug.Log("core controls: group " + placement.Group.Count + " selected " + placement.SelectedBuildingId + " card " + card.worldBound + " chain " + chain);
            Assert.IsTrue(Shown(card), "the card is for the group");
            StringAssert.Contains(group.Count + " buildings", hud.Root.Q<Label>("group-title").text);

            // One click: the next level for every one of them.
            var ready = group.Where(id => TownTech.CheckLevel(s, d, me, id) == TechResult.Ok).ToList();
            Assert.GreaterOrEqual(ready.Count, 2, "rich enough and a big enough hall to level them");
            yield return Shot(hudDoc, "core-group", 1366, 768);
            var levelAll = hud.Root.Q<Button>("group-level-all");
            Assert.IsTrue(levelAll.enabledSelf);
            Press(levelAll);
            yield return SimWait.Ticks(runner, 3);
            foreach (int id in ready)
            {
                var e = TownTech.Entry(s, id);
                Assert.IsTrue(e != null && (e.Job == TechJob.Level || e.Level > 1), "building " + id + " is levelling");
            }
            // The group's own trail.
            Press(hud.Root.Q<Button>("group-trail-2"));
            yield return SimWait.Ticks(runner, 3);
            foreach (int id in group) if (Stream.LaneOf(s, id) >= 0) Assert.AreEqual(2, Stream.LaneOf(s, id));

            // A double click on one: all of that kind.
            placement.SelectKind(first.Id);
            int kind = s.Buildings.Count(b => b.Owner == me && b.Def == first.Def && b.Hp > 0);
            if (kind > 1) Assert.AreEqual(kind, placement.Group.Count, "every one of its kind");
            placement.Select(0);

            // The town board: every soldier building in one window.
            StreamBoard.SetOpen(true);
            for (int f = 0; f < 12; f++) yield return null;
            var board = hud.Root.Q(StreamBoard.WindowName);
            Assert.IsTrue(Shown(board));
            foreach (int id in soldiers) Assert.IsNotNull(hud.Root.Q("board-row-" + id), "a row for building " + id);
            var rowTrail = hud.Root.Q<Button>("board-trail-" + soldiers[0] + "-1");
            Press(rowTrail);
            yield return SimWait.Ticks(runner, 3);
            Assert.AreEqual(1, Stream.LaneOf(s, soldiers[0]), "the board's trail button sets that one");
            for (int f = 0; f < 10; f++) yield return null;
            yield return Shot(hudDoc, "core-board", 1366, 768);
            yield return Shot(hudDoc, "core-board", 1920, 1080);
            Press(hud.Root.Q<Button>("board-tab-upgrades"));
            for (int f = 0; f < 12; f++) yield return null;
            Assert.IsTrue(Shown(hud.Root.Q("board-upgrades")));
            yield return Shot(hudDoc, "core-board-upgrades", 1366, 768);
            StreamBoard.SetOpen(false);
        }

        // Veins and herds never run out, and a tree gives a camp four times what it holds: the card by the pointer, over the
        // place itself and with its camp about to be built there, names no amount and no minutes.
        [UnityTest, Timeout(300000)]
        public IEnumerator TheCardByThePointerPromisesOnlyWhatTheGroundGives()
        {
            MatchLaunch.StartSkirmish(new SkirmishSetup { Layout = MapLayout.Badlands, Seed = 3, HouseRules = "stream" });
            yield return null;
            yield return SimWait.SceneStarted();
            var m = Object.FindAnyObjectByType<MatchRunner>().Match;
            var s = m.State; var d = m.Defs;
            var hud = Object.FindAnyObjectByType<HudController>();
            var placement = Object.FindAnyObjectByType<PlacementController>();
            var mouse = TheMouse();
            var card = hud.Root.Q("land-hover");
            foreach (var (kind, there, building) in new[]
            {
                (Resource.Gold, "^Gold vein: never runs out$", "^Good spot. Room for 3 here$"),
                (Resource.Food, "^Herds and berries: never run out$", "^Good spot. Room for 3 here$"),
                (Resource.Wood, "^[1-9][0-9]*% of the wood here is left\nRight-click: your builder cuts here$", "^(Trees are in the way|Good spot|Only a few trees here)$"),
            })
            {
                Assert.IsTrue(ActionShotsTest.Nearest(s.Map, kind, TownLookViewTest.HallCentre(m, 0), out var at));
                if (kind == Resource.Wood)
                    at = WorldSpace.TileCenter(Enumerable.Range(0, s.Map.Tiles.Length).Select(i => new TilePos(i % s.Map.Width, i / s.Map.Width))
                        .Where(t => Land.WoodAt(s, t.X, t.Y) > 0).OrderBy(t => (WorldSpace.TileCenter(t) - at).sqrMagnitude).First());
                Object.FindAnyObjectByType<RtsCamera>().LookAt(at, 18f);
                yield return null; yield return null;
                yield return MouseAt(mouse, Camera.main.WorldToScreenPoint(at), false);
                yield return new WaitForSecondsRealtime(0.4f);
                Assert.IsTrue(Shown(card), kind + ": the card shows");
                StringAssert.IsMatch(there, card.Q<Label>().text);
                yield return Shot(hud.GetComponent<UIDocument>(), "pointer-" + kind, Screen.width, Screen.height);
                placement.Begin(Enumerable.Range(0, d.buildings.Count).First(b => Gathering.CampResource(d, b) == kind && Stream.Offered(s, d, b)));
                yield return new WaitForSecondsRealtime(0.4f);
                Assert.IsFalse(Shown(card), kind + ": one label by the pointer, not two");
                StringAssert.IsMatch(building, hud.Root.Q<Label>("placement-reason").text);
                yield return Shot(hud.GetComponent<UIDocument>(), "pointer-camp-" + kind, Screen.width, Screen.height);
                placement.Cancel();
            }
        }

        // The panel over the world at this size.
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
            Object.Destroy(under); ground.Release(); Object.Destroy(ground);
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(Path.Combine(Folder, name + "-" + w + "x" + h + ".png"), top.EncodeToPNG());
            Object.Destroy(top);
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
    }
}
