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
    // What a player who picks a people for the first time is told of its mechanic: the links of a spot and of a building, the
    // ground a Grove may stand on, the cards of the Gallery and Bargain buttons, an offer in the log, an enemy's bargain said
    // and shown, both peoples named. Pictures as CoreHudTest's (AOV_HOUSERULES_SHOTS).
    public class PeoplesClearViewTest
    {
        MatchRunner runner;
        HudController hud;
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

        IEnumerator Start(string mine, string theirs = "human")
        {
            MatchLaunch.StartSkirmish(new SkirmishSetup { Layout = MapLayout.Badlands, Seed = 3, PlayerRace = mine, RivalRace = theirs, HouseRules = "stream" });
            yield return null;
            yield return SimWait.SceneStarted();
            runner = Object.FindAnyObjectByType<MatchRunner>(); hud = Object.FindAnyObjectByType<HudController>(); rig = Object.FindAnyObjectByType<RtsCamera>();
            placement = Object.FindAnyObjectByType<PlacementController>();
            s = runner.Match.State; d = runner.Match.Defs; me = runner.HumanPlayer;
            s.HouseRules.BoardPick[me] = BuildBoard.Rules(d).builds.FindIndex(b => b.race == mine);
            s.Tech.Players[me].HallTier = 3;
            s.Players[me].Wood = s.Players[me].Gold = s.Players[me].Food = 5000000;
#if UNITY_EDITOR
            UnityEditor.PlayModeWindow.SetCustomRenderingResolution(1366, 768, "peoples"); // the pointer stands where the screen has it
#endif
            yield return Frames(2);
        }

        static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        IEnumerator Shot(string name) { return CoreHudTest.Shot(hud.GetComponent<UIDocument>(), "clear-" + name, 1366, 768); }

        Building Stand(string id, int x, int y)
        {
            int def = DefIndex.Building(d, id);
            var bd = d.buildings[def];
            var b = new Building { Id = s.NextEntityId++, Owner = me, Def = def, Origin = new TilePos(x, y), Hp = bd.hp, Complete = true, BuildProgress = bd.buildTicks, Workers = bd.workers };
            s.Buildings.Add(b);
            s.Occupancy.Set(b, bd);
            Sim.Stream.Placed(s, d, b);
            return b;
        }

        bool Free(TilePos at, int w, int h)
        {
            for (int y = at.Y; y < at.Y + h; y++) for (int x = at.X; x < at.X + w; x++)
                if (!Placement.InZone(s, d, me, new TilePos(x, y)) || !Placement.Walkable(s, x, y) || s.Map.At(x, y) == Sim.Terrain.Forest) return false;
            return true;
        }

        // The place on the map nearest this tile that will do.
        TilePos Nearest(TilePos to, System.Predicate<TilePos> will)
        {
            for (int r = 0; r < 60; r++)
                for (int y = to.Y - r; y <= to.Y + r; y++)
                    for (int x = to.X - r; x <= to.X + r; x++)
                        if ((Mathf.Abs(x - to.X) == r || Mathf.Abs(y - to.Y) == r) && will(new TilePos(x, y))) return new TilePos(x, y);
            Assert.Fail("no such place");
            return to;
        }

        IEnumerator Place(string id, TilePos at)
        {
            placement.Cancel();
            int def = DefIndex.Building(d, id);
            placement.Begin(def);
            var mouse = Mouse.current ?? InputSystem.AddDevice<Mouse>();
            if (!mouse.enabled) InputSystem.EnableDevice(mouse);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = Camera.main.WorldToScreenPoint(new Vector3(at.X + d.buildings[def].width * 0.5f, 0f, at.Y + d.buildings[def].height * 0.5f)) });
            yield return Frames(6);
            Assert.AreEqual(PlacementResult.Ok, placement.Result, id);
        }

        IEnumerator Hover(string name)
        {
            var e = hud.Root.Q(name);
            Assert.IsTrue(HudOverlapTest.Shown(e), name);
            using (var enter = PointerEnterEvent.GetPooled()) { enter.target = e; e.SendEvent(enter); }
            for (float until = Time.realtimeSinceStartup + 1f; !HoverCard.Open && Time.realtimeSinceStartup < until;) yield return null;
        }

        void Soldiers(int owner, string id, int n, Vec2i at)
        {
            for (int i = 0; i < n; i++)
                WaveSystem.Field(s, d, owner, 0, DefIndex.Unit(d, id), 0, 1, new TilePos(at.X / Geo.Tile, at.Y / Geo.Tile), 0, 0, 0).Pos = new Vec2i(at.X, at.Y + (i - n / 2) * 900);
        }

        [UnityTest, Timeout(400000)]
        public IEnumerator AnAncientElfSeesWhatASpotAndABuildingLinkWith()
        {
            yield return Start("ancient_elf");
            var o = Nearest(s.Map.TownHalls[me], t => Free(t, 10, 8));
            Stand("sheriff", o.X + 2, o.Y + 2);
            Stand("smithy", o.X + 6, o.Y + 2);
            yield return SimWait.Ticks(runner, 5);
            rig.LookAt(new Vector3(o.X + 5f, 0f, o.Y + 4f), 17f);
            yield return Frames(40);
            var between = new TilePos(o.X + 4, o.Y + 5); // a tile off both: no neighbour, two links
            yield return Place("range", between);
            yield return Shot("ancient-placing");
            string spot = placement.Note;
            yield return Place("house", between);
            yield return Shot("ancient-house");
            string house = placement.Note;
            placement.Cancel();
            var range = Stand("range", between.X, between.Y);
            yield return SimWait.Ticks(runner, 5);
            placement.Select(range.Id);
            yield return Frames(30);
            yield return Shot("ancient-card");
            StringAssert.Contains("Links with 2 buildings", spot);
            StringAssert.DoesNotContain("No neighbour here", spot);
            StringAssert.Contains("Never links", house);
            StringAssert.Contains("Links with 2 buildings", hud.Root.Q<Label>("info-modifiers").text);
        }

        [UnityTest, Timeout(400000)]
        public IEnumerator AnElfSeesWhereAGroveMayStandAndHowFarItHeals()
        {
            yield return Start("elf");
            int grove = DefIndex.Building(d, "grove");
            var trail = new TilePos(30, 30); // on the middle trail, before our own town
            rig.LookAt(new Vector3(trail.X, 0f, trail.Y), 26f);
            yield return Frames(40);
            yield return Place("grove", Nearest(trail, t => Placement.Validate(s, d, me, grove, t) == PlacementResult.Ok));
            yield return Frames(30); // the ground where it may stand is worked out over a few frames
            yield return Shot("elf-grove");
            Assert.IsTrue(runner.GetComponent<OverlayView>().RangeRingShown);
            StringAssert.Contains("heal inside the ring", placement.Note);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator AGalleryExplainsItselfAndComesUpBesideTheRailway()
        {
            yield return Start("glacian");
            runner.DebugBotPlaysHuman = true;
            runner.DebugFastForward(2500);
            runner.DebugBotPlaysHuman = false;
            yield return SimWait.Ticks(runner, 2);
            yield return Hover(DeepRacesHud.GalleryName);
            yield return Shot("glacian-hover");
            string card = HoverCard.Open ? HoverCard.Shown.AllText() : "";
            HoverCard.Hide();
            runner.Enqueue(new SendAll { Player = me, Lane = 1 });
            for (int i = 0; i < 2000 && !StreamGlacians.CanOpen(s, d, me, 1); i++) runner.DebugFastForward(1);
            runner.Enqueue(new OpenGallery { Player = me, Lane = 1 });
            yield return SimWait.Ticks(runner, 3);
            var side = StreamGlacians.Of(s, d, me);
            var mouth = s.Buildings.First(b => b.Id == side.Mouth);
            for (int i = 0; i < 900 && side.Under.Count < 3; i++) runner.DebugFastForward(1);
            for (int i = 0; i < 300 && side.Under.Count > 0; i++) runner.DebugFastForward(1);
            runner.DebugFastForward(5);
            rig.LookAt(WorldSpace.FromMilli(Geo.TileCenter(mouth.Origin)), 14f);
            yield return Frames(30);
            yield return Shot("glacian-up");
            StringAssert.Contains(d.houseRules.stream.deep.gallery.cardText, card);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator AnOfferIsSaidAndTheButtonExplainsIt()
        {
            yield return Start("hag");
            runner.DebugFastForward(d.houseRules.stream.deep.covens.firstTick - s.Tick + 2);
            yield return SimWait.Ticks(runner, 6);
            yield return Shot("hag-offer");
            bool said = EventFeed.Shows("0:bargain");
            yield return Hover(DeepRacesHud.ButtonName);
            yield return Shot("hag-hover");
            string card = HoverCard.Open ? HoverCard.Shown.AllText() : "";
            HoverCard.Hide();
            Assert.IsTrue(said, "in the log, whatever tip came just before");
            Assert.IsFalse(DeepRacesHud.Open, "and nothing opened by itself");
            StringAssert.Contains(d.houseRules.stream.deep.covens.cardText, card);
        }

        [UnityTest, Timeout(400000)]
        public IEnumerator AnEnemysBargainIsSaidAndShownAndTheScoreboardNamesThePeoples()
        {
            yield return Start("human", "hag");
            var at = Geo.TileCenter(new TilePos(30, 30));
            Soldiers(me, "deputy", 4, at);
            Soldiers(1 - me, "deputy", 3, new Vec2i(at.X + 6000, at.Y));
            Soldiers(1 - me, "gunslinger", 3, new Vec2i(at.X + 8000, at.Y));
            var bargains = d.houseRules.stream.deep.covens.bargains;
            StreamHags.Of(s, d, 1 - me).OfferA = bargains.FindIndex(b => b.damagePercent > 0);
            runner.Enqueue(new StrikeBargain { Player = 1 - me, Place = 0 });
            rig.LookAt(WorldSpace.FromMilli(new Vec2i(at.X + 3000, at.Y)), 14f);
            yield return SimWait.Ticks(runner, 8);
            yield return Shot("enemy-bargain");
            string news = EventFeed.Current.TextOf(0) + EventFeed.Current.TextOf(1);
            hud.State.ForceScoreboard = true;
            yield return Frames(20);
            yield return Shot("scoreboard");
            hud.State.ForceScoreboard = false;
            StringAssert.Contains(bargains.Find(b => b.damagePercent > 0).foe, news);
            var sides = hud.Root.Q("scoreboard").Query<Label>(className: "scoreboard__side-text").ToList();
            StringAssert.Contains("Humans", sides[0].text);
            StringAssert.Contains(d.races.races.Find(r => r.id == "hag").name, sides[1].text);
        }
    }
}
