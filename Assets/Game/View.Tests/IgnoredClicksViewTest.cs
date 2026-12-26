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
            CineSettings.ForceAuto = null;
            typeof(SkirmishSetup).GetProperty("Last").SetValue(null, null);
            typeof(MatchLaunch).GetProperty("Guided").SetValue(null, false);
        }

        IEnumerator CoreGame()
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
            Assert.AreEqual(new Vector2Int(W, H), new Vector2Int(Screen.width, Screen.height));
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
            var top = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32); var ground = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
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
            var t = new Texture2D(W, H, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, W, H), 0, 0);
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
            Assert.IsTrue(placement.Active && placement.Def == house, "a second press keeps the house in hand");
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
            // The hall is brought down to there: its own ground takes no house.
            for (float north = 2f; north < 30f && !found; north += 1f)
            {
                rig.LookAt(HallAt(me) + Vector3.forward * north, 18f);
                yield return Frames(3);
                yield return MouseAt(new Vector2(W * 0.5f, H - bar / perPixel + 6f));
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

        // Piece 1 (25 Dec): several in a row with one press of the button, every refusal said at the pointer, good ground lit, one label.
        [UnityTest, Timeout(600000)]
        public IEnumerator PlacingABuilding()
        {
            yield return CoreGame();
            var m = runner.Match; var d = m.Defs;
            var why = hud.Root.Q<Label>("placement-reason");
            string Says() { return why.ClassListContains("hidden") ? "" : why.text; }
            int house = DefIndex.Building(d, "house");
            Vector3 Middle(TilePos o, int def) { return WorldSpace.FootprintCenter(o, d.buildings[def].width, d.buildings[def].height); }
            IEnumerator Over(TilePos o, int def) { yield return MouseAt(Camera.main.WorldToScreenPoint(Middle(o, def))); yield return Frames(3); }
            int Houses() { return s.Buildings.Count(b => b.Owner == me && b.Def == house); }

            // Three houses, one press, with Shift held.
            keys.MakeCurrent();
            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.LeftShift));
            rig.LookAt(HallAt(me) + new Vector3(0f, 0f, -1f), 22f);
            yield return Frames(40);
            Press(hud.Root.Q<Button>("build-house"));
            yield return Frames(2);
            int before = Houses(); // sites count from the order on
            var stood = new System.Collections.Generic.List<TilePos>();
            var hall = s.Map.TownHalls[me];
            for (int y = hall.Y + 7; y > hall.Y - 8 && stood.Count < 3; y--)
                for (int x = hall.X - 8; x < hall.X + 9 && stood.Count < 3; x++)
                {
                    var o = new TilePos(x, y);
                    if (Placement.Validate(s, d, me, house, o) != PlacementResult.Ok) continue;
                    yield return Over(o, house);
                    if (!placement.HasSpot || placement.Result != PlacementResult.Ok || placement.Origin.X != x || placement.Origin.Y != y) continue;
                    if (stood.Count == 0) yield return Shot("piece1-house-in-hand");
                    yield return Click(Camera.main.WorldToScreenPoint(Middle(o, house)));
                    StringAssert.StartsWith("Placed.", Says());
                    yield return SimWait.Ticks(runner, 3);
                    yield return Frames(3);
                    StringAssert.StartsWith("Placed.", Says(), "its own new site is no refusal");
                    if (stood.Count == 1) yield return Shot("piece1-placed");
                    stood.Add(o);
                }
            Assert.AreEqual(3, stood.Count);
            Assert.AreEqual(before + 3, Houses(), "three houses with one press of the button");
            Assert.IsTrue(placement.Active, "still in hand");
            InputSystem.QueueStateEvent(keys, new KeyboardState());

            // On a building, outside the town, without the money.
            yield return Over(hall, house);
            Assert.AreEqual("Too close to the " + d.buildings[DefIndex.Building(d, "townhall")].name, Says());
            yield return Shot("piece1-too-close");
            rig.LookAt(HallAt(me) + new Vector3(16f, 0f, 0f), 26f);
            yield return Frames(40);
            bool outside = false;
            for (int x = 8; x < 40 && !outside; x++) { yield return Over(new TilePos(hall.X + x, hall.Y + 1), house); outside = placement.Result == PlacementResult.OutOfZone; }
            Assert.IsTrue(outside); StringAssert.StartsWith("Outside your town", Says());
            yield return Shot("piece1-outside");
            yield return Click(new Vector2(W * 0.5f, H * 0.6f), MouseButton.Right);
            Assert.IsFalse(placement.Active);

            // The three camps: their ground is lit and good.
            var view = runner.GetComponent<NeighbourView>();
            foreach (var id in new[] { "homestead", "lumbercamp", "mine" })
            {
                int camp = DefIndex.Building(d, id);
                float t0 = Time.realtimeSinceStartup;
                placement.Begin(camp);
                yield return Frames(3);
                Assert.Greater(view.GoodGround.Count, 3, id + ": lit ground");
                var near = view.GoodGround.OrderBy(t => (WorldSpace.TileCenter(t) - HallAt(me)).sqrMagnitude).First();
                rig.LookAt(WorldSpace.TileCenter(near), 22f);
                yield return Frames(40);
                TilePos spot = default; bool ok = false;
                foreach (var t in view.GoodGround.OrderBy(t => (WorldSpace.TileCenter(t) - HallAt(me)).sqrMagnitude).Take(60).ToList())
                    if (Placement.Validate(s, d, me, camp, t) == PlacementResult.Ok) { spot = t; ok = true; break; }
                Assert.IsTrue(ok, id + ": a camp may stand on its lit ground");
                yield return Over(spot, camp);
                StringAssert.StartsWith("Good spot", Says(), id);
                Assert.AreEqual("", hud.GetComponent<HudController>().Root.Q("land-hover").ClassListContains("hidden") ? "" : "a second label", id);
                yield return Shot("piece1-" + id);
                yield return Over(hall, camp);
                Debug.Log("piece 1: " + id + " on the hall: \"" + Says() + "\", " + view.GoodGround.Count + " lit tiles");
                Assert.AreNotEqual("", Says());
                if (id == "homestead") { rig.LookAt(HallAt(me), 22f); yield return Frames(40); yield return Over(new TilePos(hall.X - 5, hall.Y), camp); yield return Shot("piece1-homestead-wrong"); }
            }
            placement.Cancel();
            yield return null;
            Assert.AreEqual(0, view.GoodGround.Count, "dark again");
        }

        // Finding 12: the building was placed, so it was no longer in hand, and the Esc meant for it paused the match.
        [UnityTest, Timeout(300000)]
        public IEnumerator OneEscIsLetGoWhenTheThingHasClosedByItself()
        {
            yield return CoreGame();
            int house = DefIndex.Building(runner.Match.Defs, "house");
            var spot = MatchSceneSmokeTest.FindValidSpot(runner.Match, me, house);
            var middle = WorldSpace.FootprintCenter(spot, runner.Match.Defs.buildings[house].width, runner.Match.Defs.buildings[house].height);
            rig.LookAt(middle, 18f);
            Press(hud.Root.Q<Button>("build-house"));
            yield return Frames(2);
            yield return Click(Camera.main.WorldToScreenPoint(middle));
            Assert.IsFalse(placement.Active, "one click places one building and is done");
            yield return PressEscape();
            Assert.IsFalse(placement.Active);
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
