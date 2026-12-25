using System.Collections;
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
    // Good neighbours on the screen: the gold spots, names and sentences while placing, the plank paths between buildings
    // that stand, a building's card, and what the soldiers carry. Pictures as CoreHudTest's (AOV_HOUSERULES_SHOTS).
    public class NeighbourViewTest
    {
        MatchRunner runner;
        HudController hud;
        UIDocument doc;
        RtsCamera rig;
        PlacementController placement;
        MatchState s;
        GameDefs d;
        int me;
        InputSettings.BackgroundBehavior keptBackground;
        InputSettings.EditorInputBehaviorInPlayMode keptEditor;

        [SetUp]
        public void InputWithoutFocus()
        {
            var st = InputSystem.settings;
            keptBackground = st.backgroundBehavior; keptEditor = st.editorInputBehaviorInPlayMode;
            st.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            st.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        }

        [TearDown]
        public void PutThingsBack()
        {
            InputSystem.settings.backgroundBehavior = keptBackground; InputSystem.settings.editorInputBehaviorInPlayMode = keptEditor;
            typeof(SkirmishSetup).GetProperty("Last").SetValue(null, null);
        }

        Building Stand(string id, int x, int y, bool complete = true)
        {
            int def = DefIndex.Building(d, id);
            var bd = d.buildings[def];
            var b = new Building { Id = s.NextEntityId++, Owner = me, Def = def, Origin = new TilePos(x, y), Hp = bd.hp, Complete = complete, BuildProgress = complete ? bd.buildTicks : 0 };
            s.Buildings.Add(b);
            s.Occupancy.Set(b, bd);
            Sim.Stream.Placed(s, d, b);
            return b;
        }

        // The lowest corner of a free w x h field in the town.
        TilePos Field(int w, int h)
        {
            var hall = s.Map.TownHalls[me];
            for (int r = 4; r < 40; r++)
                for (int y = hall.Y - r; y <= hall.Y + r; y++)
                    for (int x = hall.X - r; x <= hall.X + r; x++)
                    {
                        bool free = true;
                        for (int j = 0; j < h && free; j++) for (int i = 0; i < w && free; i++) free = Placement.InZone(s, d, me, new TilePos(x + i, y + j)) && Placement.Walkable(s, x + i, y + j) && s.Map.At(x + i, y + j) != Sim.Terrain.Forest;
                        if (free) return new TilePos(x, y);
                    }
            Assert.Fail("no field");
            return default(TilePos);
        }

        IEnumerator PointAt(TilePos origin, string id)
        {
            var bd = d.buildings[DefIndex.Building(d, id)];
            var at = Camera.main.WorldToScreenPoint(new Vector3(origin.X + bd.width * 0.5f, 0f, origin.Y + bd.height * 0.5f));
            var mouse = Mouse.current ?? InputSystem.AddDevice<Mouse>();
            if (!mouse.enabled) InputSystem.EnableDevice(mouse);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = at });
            for (int f = 0; f < 5; f++) yield return null;
        }

        [UnityTest, Timeout(400000)]
        public IEnumerator PlacingShowsTheFriendsAndAStandingPairKeepsItsPath()
        {
            MatchLaunch.StartSkirmish(new SkirmishSetup { Layout = MapLayout.Badlands, Seed = 3, PlayerRace = "human", RivalRace = "human", HouseRules = "stream" });
            yield return null;
            yield return SimWait.SceneStarted();
            runner = Object.FindAnyObjectByType<MatchRunner>(); hud = Object.FindAnyObjectByType<HudController>(); rig = Object.FindAnyObjectByType<RtsCamera>();
            placement = Object.FindAnyObjectByType<PlacementController>();
            doc = hud.GetComponent<UIDocument>();
            s = runner.Match.State; d = runner.Match.Defs; me = runner.HumanPlayer;
            s.HouseRules.BoardPick[me] = 0;
            s.Tech.Players[me].HallTier = 3;
            foreach (var id in d.houseRules.stream.buildings) BuildBoard.OpenNow(s, d, me, id);
            s.Players[me].Wood = s.Players[me].Gold = s.Players[me].Food = 5000000;
#if UNITY_EDITOR
            UnityEditor.PlayModeWindow.SetCustomRenderingResolution(1366, 768, "neighbours"); // the labels stand where the screen has them
#endif
            yield return null; yield return null;
            Debug.Log("neighbours: screen " + Screen.width + "x" + Screen.height);
            var view = runner.GetComponent<NeighbourView>();
            Assert.IsNotNull(view);

            var o = Field(12, 8);
            var house = Stand("house", o.X, o.Y + 2);
            var office = Stand("sheriff", o.X + 4, o.Y + 2);
            Stand("house", o.X + 2, o.Y + 4);
            yield return SimWait.Ticks(runner, 5);
            var middle = new Vector3(o.X + 5f, 0f, o.Y + 4f);
            rig.LookAt(middle, 17f);
            for (int f = 0; f < 40; f++) yield return null;
            yield return CoreHudTest.Shot(doc, "neighbours-1-before", 1366, 768);

            // A Saloon between two Houses and the Office: three links, two names, two sentences.
            placement.Begin(DefIndex.Building(d, "saloon"));
            yield return PointAt(new TilePos(o.X + 2, o.Y + 2), "saloon");
            Assert.AreEqual(PlacementResult.Ok, placement.Result);
            Assert.AreEqual(3, placement.Links.Count);
            Assert.Greater(view.GoldTiles, 8, "gold tiles beside the friends");
            StringAssert.Contains("Saloon Row</b> x2", placement.Note);
            StringAssert.Contains("Last Call", placement.Note);
            Assert.AreEqual(3, hud.Root.Query<Label>(className: "synergy").ToList().Count(l => !l.ClassListContains("hidden")), "a name over each friend");
            yield return CoreHudTest.Shot(doc, "neighbours-2-placing", 1366, 768);
            yield return PointAt(new TilePos(o.X + 9, o.Y + 6), "saloon");
            Assert.AreEqual("No bonus here. That is fine.", placement.Note);
            yield return CoreHudTest.Shot(doc, "neighbours-3-none", 1366, 768);
            placement.Cancel();
            yield return null;
            Assert.AreEqual(0, view.GoldTiles);

            // The block built: the paths stay, and one half laid beside a site.
            var saloon = Stand("saloon", o.X + 2, o.Y + 2);
            Stand("smithy", o.X + 6, o.Y + 2);
            var range = Stand("range", o.X + 6, o.Y + 4);
            Stand("watchtower", o.X + 8, o.Y + 4);
            Stand("market", o.X + 2, o.Y);
            Stand("powderhouse", o.X + 6, o.Y + 6, false);
            foreach (var b in s.Buildings) if (b.Owner == me) b.Workers = d.buildings[b.Def].workers;
            yield return SimWait.Ticks(runner, 5);
            for (int f = 0; f < 40; f++) yield return null;
            Assert.GreaterOrEqual(view.Paths, 8);
            yield return CoreHudTest.Shot(doc, "neighbours-4-built", 1366, 768);
            rig.LookAt(middle, 9f);
            for (int f = 0; f < 40; f++) yield return null;
            yield return CoreHudTest.Shot(doc, "neighbours-5-close", 1366, 768);
            rig.LookAt(middle, 17f);
            placement.Select(office.Id);
            for (int f = 0; f < 20; f++) yield return null;
            var words = hud.Root.Q<Label>("info-modifiers");
            StringAssert.Contains("Smith's Yard", words.text);
            StringAssert.Contains("Last Call", words.text);
            Assert.IsTrue(HudOverlapTest.Shown(words), "the card says so");
            yield return CoreHudTest.Shot(doc, "neighbours-6-card", 1366, 768);

            placement.Select(saloon.Id);
            for (int f = 0; f < 20; f++) yield return null;
            StringAssert.Contains("Saloon Row</b> helps the House x2", words.text, "one line a pair");
            Assert.AreEqual(3, words.text.Split('\n').Length, words.text);
            yield return CoreHudTest.Shot(doc, "neighbours-6-card-saloon", 1366, 768);

            // The build menu's card, and soldiers with what they carry.
            var card = GameCards.ForBuilding(s, d, me, DefIndex.Building(d, "smithy"));
            StringAssert.Contains("Sheriff's Office", card.Beside);
            StringAssert.DoesNotContain("any", card.Beside, "a Smithy does not arm the Church or the Hawk House");
            StringAssert.Contains("any soldier building", GameCards.ForBuilding(s, d, me, DefIndex.Building(d, "railstation")).Beside);
            var button = hud.Root.Q("build-dock");
            HoverCard.Show(button, () => GameCards.ForBuilding(s, d, me, DefIndex.Building(d, "saloon")));
            for (int f = 0; f < 10; f++) yield return null;
            yield return CoreHudTest.Shot(doc, "neighbours-7-hover", 1366, 768);
            HoverCard.Hide();
            placement.Select(0);
            s.Tick += StreamPace.TicksToOpen(s, d); // soldiers come once the gates are open
            var armed = Sim.Stream.Field(s, d, range, 1, DefIndex.Unit(d, "gunslinger"));
            Assert.AreNotEqual(0, armed.Gifts);
            yield return SimWait.Ticks(runner, 3);
            var units = runner.GetComponent<UnitViews>();
            Assert.IsTrue(units.TryGetAny(armed.Id, out var figure));
            Assert.AreEqual(armed.Gifts, figure.Gifts);
            for (int i = 0; i < 4; i++) Sim.Stream.Field(s, d, i < 2 ? range : office, 1, DefIndex.Unit(d, i < 2 ? "gunslinger" : "deputy"));
            yield return SimWait.Ticks(runner, 8);
            rig.LookAt(WorldSpace.FromMilli(armed.Pos), 9f);
            for (int f = 0; f < 5; f++) yield return null;
            yield return CoreHudTest.Shot(doc, "neighbours-8-soldiers", 1366, 768);

            // The fullest spot: three friends round one Office, three short sentences by the pointer.
            o = Field(8, 8);
            Stand("smithy", o.X + 1, o.Y + 3); Stand("saloon", o.X + 5, o.Y + 3); Stand("house", o.X + 3, o.Y + 1);
            yield return SimWait.Ticks(runner, 3);
            rig.LookAt(new Vector3(o.X + 4f, 0f, o.Y + 4f), 17f);
            for (int f = 0; f < 40; f++) yield return null;
            placement.Begin(DefIndex.Building(d, "sheriff"));
            yield return PointAt(new TilePos(o.X + 3, o.Y + 3), "sheriff");
            Assert.AreEqual(PlacementResult.Ok, placement.Result);
            Assert.AreEqual(3, placement.Links.Count, placement.Note);
            Assert.AreEqual(3, placement.Note.Split('\n').Length, placement.Note);
            var badges = hud.Root.Query(className: "staff-marker").ToList().Where(e => HudOverlapTest.Shown(e)).ToList();
            Assert.Greater(badges.Count, 0, "nobody works in the new three");
            foreach (var name in hud.Root.Query<Label>(className: "synergy").ToList().Where(l => !l.ClassListContains("hidden")))
                Assert.IsFalse(badges.Exists(b => b.worldBound.Overlaps(name.worldBound)), "a badge covers " + name.text);
            yield return CoreHudTest.Shot(doc, "neighbours-9-three", 1366, 768);
        }
    }
}
