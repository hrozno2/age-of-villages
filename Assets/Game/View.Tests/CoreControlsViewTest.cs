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
            s.Players[me].Wood = s.Players[me].Gold = s.Players[me].Stone = 900000000;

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
            var stood = Vector3.positiveInfinity; // until the camera has come to rest
            for (int f = 0; f < 300 && (cam.transform.position - stood).sqrMagnitude > 1e-6f; f++) { stood = cam.transform.position; yield return null; yield return null; }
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
            foreach (int i in inside) if (s.Buildings.Any(b => b.Id == soldiers[i] && b.Hp > 0)) CollectionAssert.Contains(placement.Group, soldiers[i], "the box took every soldier building in it");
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

            // The town board: a card for every kind of building, in the bar's four tabs.
            StreamBoard.SetOpen(true);
            for (int f = 0; f < 12; f++) yield return null;
            var board = hud.Root.Q(StreamBoard.WindowName);
            Assert.IsTrue(Shown(board));
            var seen = new List<string>();
            foreach (var tab in new[] { "town", "economy", "military", "support" })
            {
                Press(hud.Root.Q<Button>("board-tab-" + tab));
                for (int f = 0; f < 12; f++) yield return null;
                seen.AddRange(board.Query(className: "tb-card").ToList().Where(Shown).Select(e => e.name));
                yield return Shot(hudDoc, "core-board-" + tab, 1366, 768);
                yield return Shot(hudDoc, "core-board-" + tab, 1920, 1080);
            }
            foreach (var b in s.Buildings)
                if (b.Owner == me && b.Hp > 0 && b.Complete && d.buildings[b.Def].laneTier == 0 && !Walls.IsPieceDef(s, b.Def))
                    CollectionAssert.Contains(seen, "board-card-" + d.buildings[b.Def].id, "every kind that stands has its card");
            CollectionAssert.AllItemsAreUnique(seen);

            Press(hud.Root.Q<Button>("board-tab-military"));
            for (int f = 0; f < 12; f++) yield return null;
            var one = s.Buildings.Find(b => b.Id == soldiers[0]);
            string kindId = d.buildings[one.Def].id;
            Press(hud.Root.Q<Button>("board-trail-" + kindId + "-1"));
            yield return SimWait.Ticks(runner, 3);
            foreach (var b in s.Buildings) if (b.Owner == me && b.Hp > 0 && b.Def == one.Def && Stream.LaneOf(s, b.Id) >= 0) Assert.AreEqual(1, Stream.LaneOf(s, b.Id), "the card's trail button sets every one of the kind");

            // Repairs: nothing on a sound building's card, a button on a damaged one's.
            foreach (var b in s.Buildings) if (b.Owner == me && b.Complete) b.Hp = TownTech.MaxHp(s, d, b); // direct test write
            yield return SimWait.Ticks(runner, 7);
            Assert.IsFalse(Shown(hud.Root.Q("board-repair-" + kindId)), "nothing to repair");
            one.Hp /= 2;
            yield return SimWait.Ticks(runner, 7);
            Assert.IsTrue(Shown(hud.Root.Q("board-repair-" + kindId)));
            yield return Shot(hudDoc, "core-board-repair", 1366, 768);
            Press(hud.Root.Q<Button>("board-repair-all"));
            yield return SimWait.Ticks(runner, 3);
            Assert.AreEqual(TownTech.MaxHp(s, d, one), one.Hp, "made whole");

            // The pointer on a card lights its buildings up on the map.
            StreamBoardHover(hud.Root.Q("board-card-" + kindId), true);
            for (int f = 0; f < 4; f++) yield return null;
            Assert.AreEqual(s.Buildings.Count(b => b.Owner == me && b.Hp > 0 && b.Complete && b.Def == one.Def), runner.GetComponent<OverlayView>().Lit.Count);
            yield return Shot(hudDoc, "core-board-lit", 1366, 768);
            StreamBoardHover(hud.Root.Q("board-card-" + kindId), false);
            Assert.AreEqual(0, runner.GetComponent<OverlayView>().Lit.Count);
            StreamBoard.SetOpen(false);

            // Demolish: the button, then the building.
            Press(hud.Root.Q<Button>(DemolishTool.ButtonName));
            for (int f = 0; f < 3; f++) yield return null;
            Assert.IsTrue(placement.Demolishing);
            Assert.IsTrue(Shown(hud.Root.Q(DemolishTool.HintName)));
            yield return Shot(hudDoc, "core-demolish", 1366, 768);
            Assert.IsFalse(DemolishActions.TearDown(runner, s, d, me, s.Buildings.Find(b => b.Owner == me && d.buildings[b.Def].id == Placement.TownHallId).Id), "the hall stays");
            Assert.IsTrue(DemolishActions.TearDown(runner, s, d, me, one.Id));
            yield return SimWait.Ticks(runner, 3);
            Assert.IsTrue(Demolition.TearingDown(s, one.Id));
            Press(hud.Root.Q<Button>(DemolishTool.ButtonName));
            Assert.IsFalse(placement.Demolishing);
        }

        static void StreamBoardHover(VisualElement card, bool on)
        {
            if (on) using (var e = PointerEnterEvent.GetPooled()) { e.target = card; card.SendEvent(e); }
            else using (var e = PointerLeaveEvent.GetPooled()) { e.target = card; card.SendEvent(e); }
        }

        // Watchtowers are chosen for one after the other; leaving keeps the rest for later.
        [UnityTest, Timeout(300000)]
        public IEnumerator ChoosingUpgradesGoesFromTowerToTowerAndGoesOnLater()
        {
            MatchLaunch.StartSkirmish(new SkirmishSetup { Layout = MapLayout.Badlands, Seed = 3, HouseRules = "stream" });
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("Match");
            for (int f = 0; f < 5; f++) yield return null;
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var hud = Object.FindAnyObjectByType<HudController>();
            var hudDoc = hud.GetComponent<UIDocument>();
            var s = runner.Match.State; var d = runner.Match.Defs; int me = runner.HumanPlayer;
            s.Players[me].Wood = s.Players[me].Gold = s.Players[me].Stone = 5000000; // direct test writes: rich, a grown hall
            s.Tech.Players[me].HallTier = 2;
            int tower = DefIndex.Building(d, "watchtower");
            var hall = s.Map.TownHalls[me];
            var ids = new List<int>();
            for (int r = 5; r < 24 && ids.Count < 3; r++)
                for (int x = -r; x <= r && ids.Count < 3; x += r)
                    for (int y = -r; y <= r && ids.Count < 3; y += r)
                    {
                        var at = new TilePos(hall.X + x, hall.Y + y);
                        if (Placement.Validate(s, d, me, tower, at) != PlacementResult.Ok) continue;
                        runner.Enqueue(new PlaceBuilding { Player = me, Def = tower, Origin = at });
                        yield return SimWait.Ticks(runner, 2);
                        var b = s.Buildings.Last(z => z.Owner == me && z.Def == tower);
                        b.BuildProgress = d.buildings[tower].buildTicks - 1;
                        for (int i = 0; i < 40 && !b.Complete; i++) yield return SimWait.Ticks(runner, 5);
                        Assert.IsTrue(b.Complete);
                        ids.Add(b.Id);
                    }
            Assert.AreEqual(3, ids.Count, "three towers");
            StreamBoard.SetOpen(true);
            yield return SimWait.Ticks(runner, 7);
            Press(hud.Root.Q<Button>("board-choose-watchtower"));
            yield return SimWait.Ticks(runner, 7);
            var panel = hud.Root.Q(UpgradeWalk.PanelName);
            Assert.IsTrue(Shown(panel)); Assert.IsFalse(StreamBoard.Open, "the board makes room for the tower");
            StringAssert.Contains("3 left", hud.Root.Q<Label>("upgrade-walk-title").text);
            var light = runner.GetComponent<OverlayView>().Lit;
            int first = light.Single();
            for (int f = 0; f < 40; f++) yield return null;
            yield return Shot(hudDoc, "core-choose", 1366, 768);
            Press(hud.Root.Q<Button>("upgrade-walk-gatlingtower"));
            yield return SimWait.Ticks(runner, 7);
            Assert.AreEqual(TechJob.Upgrade, TownTech.Entry(s, first).Job);
            Assert.AreNotEqual(first, light.Single(), "on to the next one");
            StringAssert.Contains("2 left", hud.Root.Q<Label>("upgrade-walk-title").text);
            Assert.IsTrue(StreamBoard.CloseOnEscape(), "Esc leaves it");
            Assert.IsFalse(Shown(panel));
            Assert.AreEqual(0, light.Count);
            StreamBoard.SetOpen(true);
            yield return SimWait.Ticks(runner, 7);
            Press(hud.Root.Q<Button>("board-choose-watchtower"));
            yield return SimWait.Ticks(runner, 7);
            StringAssert.Contains("2 left", hud.Root.Q<Label>("upgrade-walk-title").text, "it goes on with those still left");
            StreamBoard.CloseOnEscape();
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
                (Resource.Gold, "^Gold vein: [0-9]+ of [0-9]+ left$", "^Good spot. Room for 3 here$"),
                (Resource.Food, "^Field: [0-9]+ of [0-9]+ left$", "^Good spot. Room for 3 here$"),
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
            foreach (var view in Object.FindObjectsByType<OverlayView>(FindObjectsInactive.Exclude)) view.SendMessage("LateUpdate"); // what it draws for one frame only (lit buildings)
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
