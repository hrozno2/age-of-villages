using System.Linq;
using NUnit.Framework;
using static AgeOfVillages.Sim.Tests.StreamPeoplesKit;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>The core game's Elves: Groves and their three builds.</summary>
    public class StreamElvesTests
    {
        static PlacementResult At(Match m, TilePos t, int player = 0) { return Placement.Validate(m.State, m.Defs, player, DefIndex.Building(m.Defs, "grove"), t); }

        [Test]
        public void TheElvesHaveTheirOwnThreeBuildsNoChurchAndNoOldTrait()
        {
            var m = New("elf");
            var offered = BuildBoard.Rules(m.Defs).builds.Where((b, i) => BuildBoard.Offers(m.State, m.Defs, 0, i)).Select(b => b.id).ToArray();
            CollectionAssert.AreEqual(new[] { "heartwood", "longshot", "windriders" }, offered);
            int church = DefIndex.Building(m.Defs, "church");
            foreach (var build in offered) { var e = New("elf"); Pick(e, build, 0, 0); Assert.IsFalse(Stream.Offered(e.State, e.Defs, church, 0), build); }
            Assert.AreEqual(100, RaceSystem.Xp(m.State, m.Defs, Teams.At(m.State, 0, 0), 100), "Long Memory is gone");
            Assert.IsFalse(Groves.Any(m.State), "nor do sawmills rest");
        }

        [Test]
        public void AGroveGoesByATrailOnItsOwnSideOnly()
        {
            var m = New("elf", "elf");
            var hall = m.State.Map.TownHalls[0];
            Assert.AreEqual(PlacementResult.Ok, At(m, Site(m, "grove")));
            Assert.AreEqual(PlacementResult.NeedsTrail, At(m, Site(m, "grove"), 1), "ours is not theirs");
            Assert.AreEqual(PlacementResult.NeedsTrail, At(m, new TilePos(hall.X, 1)), "far off any trail");
            Assert.AreEqual(PlacementResult.UnknownBuilding, At(New("human", "elf"), Site(m, "grove")), "Elves only");
        }

        [Test]
        public void ThreeGrovesAndMoreWithTheirOwnBuild()
        {
            var m = New("elf");
            Assert.AreEqual(3, StreamElves.Most(m.State, m.Defs, 0));
            for (int i = 0; i < 3; i++) Put(m, "grove");
            Assert.IsTrue(Stream.AtCap(m.State, m.Defs, 0, DefIndex.Building(m.Defs, "grove")));
            Pick(m, "heartwood");
            Assert.AreEqual(4, StreamElves.Most(m.State, m.Defs, 0));
            Put(m, "grove");
            Assert.AreEqual(4, m.State.HouseRules.GrovesPlanted[0]);
            m = New("elf");
            Pick(m, "heartwood", 1);
            Assert.AreEqual(6, StreamElves.Most(m.State, m.Defs, 0), "Deep Roots: two more");
        }

        [Test]
        public void SoldiersBesideAGroveHealAndTwoGrovesHealNoMore()
        {
            var m = New("elf");
            TestWorld.NoHeroes(m);
            var grove = Put(m, "grove");
            var at = StreamElves.Middle(m.Defs, grove.Def, grove.Origin);
            var near = Soldier(m, 0, "deputy", at);
            var foe = Soldier(m, 1, "deputy", at);
            var far = Soldier(m, 0, "deputy", new Vec2i(at.X + 8000, at.Y));
            foreach (var u in new[] { near, foe, far }) { u.MaxHp = 1000; u.Hp = 500; }
            while (m.State.Tick % 10 != 0) m.State.Tick++;
            StreamElves.Step(m.State, m.Defs);
            Assert.AreEqual(550, near.Hp, "5% a pulse");
            Assert.AreEqual(500, foe.Hp);
            Assert.AreEqual(500, far.Hp);
            Assert.AreEqual(50, m.State.HouseRules.GroveHealed[0]);
            Put(m, "grove");
            near.Pos = at; near.Hp = 500;
            while (m.State.Tick % 10 != 0) m.State.Tick++;
            StreamElves.Step(m.State, m.Defs);
            Assert.AreEqual(550, near.Hp);
        }

        [Test]
        public void AGroveGrowsByItselfWhileTheBuilderWorksElsewhere()
        {
            var m = New("elf");
            Send(m, new PlaceBuilding { Player = 0, Def = DefIndex.Building(m.Defs, "grove"), Origin = Site(m, "grove") });
            Assert.AreEqual(0, m.State.Builders[0].Queue.Count, "no work for the builder");
            var b = m.State.Buildings.Last(x => StreamElves.IsGrove(m.Defs, x.Def));
            int ticks = m.Defs.buildings[b.Def].buildTicks;
            Run(m, ticks / 2);
            Assert.IsFalse(b.Complete);
            Run(m, ticks / 2 + 10);
            Assert.IsTrue(b.Complete);
            Assert.AreEqual(TownTech.MaxHp(m.State, m.Defs, b), b.Hp);
        }

        [Test]
        public void EnemySoldiersThatPassFellAGrove()
        {
            var m = New("elf");
            TestWorld.NoHeroes(m);
            var grove = Put(m, "grove");
            var at = StreamElves.Middle(m.Defs, grove.Def, grove.Origin);
            grove.Hp = 30;
            for (int i = 0; i < 4; i++) Soldier(m, 1, "deputy", new Vec2i(at.X + 2500, at.Y));
            for (int i = 0; i < 300 && m.State.Buildings.Contains(grove); i++) m.Tick();
            Assert.IsFalse(m.State.Buildings.Contains(grove));
            Assert.AreEqual(1, m.State.HouseRules.GrovesFelled[0]);
        }

        [TestCase("heartwood", 0, "medic")]
        [TestCase("longshot", 0, "longrifle")]
        [TestCase("longshot", 1, "hawker")]
        [TestCase("windriders", 1, "rider")]
        public void EscortsWalkWithTheSquads(string build, int boom, string unit)
        {
            var m = New("elf");
            TestWorld.NoHeroes(m);
            Pick(m, build, -1, boom);
            Put(m, "sheriff");
            int size = BuildBoard.Rules(m.Defs).squadSize;
            for (int i = 0; i < 4000 && m.State.HouseRules.BoardSent[0] < size; i++) { m.Tick(); m.State.Units.RemoveAll(u => u.Owner == 1); }
            Assert.AreEqual(1, Alive(m, unit));
        }

        [Test]
        public void TheOtherOptionsDoWhatTheirCardsSay()
        {
            var m = New("elf");
            Pick(m, "heartwood", 0, 1);
            Assert.IsNotNull(BuildBoard.First(m.State, m.Defs, 0, o => o.revive), "Second Spring");
            var b = Put(m, "grove");
            b.Hp = 100;
            Run(m, 51);
            Assert.Greater(b.Hp, 100, "Living Walls mend a Grove too");

            m = New("elf");
            Pick(m, "longshot", 0);
            Assert.AreEqual(67, BuildBoard.Wait(m.State, m.Defs, 0, Unit(m, "longrifle"), 100), "Quick Hands");
            Put(m, "riflelodge");
            m = New("elf");
            Pick(m, "longshot", 1);
            Assert.IsTrue(BuildBoard.HuntsHeroes(m.State, m.Defs, Soldier(m, 0, "longrifle", Geo.TileCenter(m.State.Map.TownHalls[0]))), "Named Bullets");

            m = New("elf");
            Pick(m, "windriders", 0);
            Run(m, 901);
            Assert.GreaterOrEqual(m.State.HouseRules.Events.Count(e => e.Kind == HouseRuleEventKind.Stampede && e.Player == 0 && e.Gold == 6), 1, "Dawn Raid");
            m = New("elf");
            Pick(m, "windriders", 1, 0);
            Assert.IsTrue(BuildBoard.HuntsHeroes(m.State, m.Defs, Soldier(m, 0, "rider", Geo.TileCenter(m.State.Map.TownHalls[0]))), "Riders Hunt Heroes");
            Assert.IsTrue(Stream.Offered(m.State, m.Defs, DefIndex.Building(m.Defs, "skydock"), 0), "Leaf Sails");
        }

        [TestCase(MapLayout.Badlands)]
        [TestCase(MapLayout.BitterFlats)]
        public void BotsPlantGrovesThatHealSaveAndPlayOnTheSame(MapLayout layout)
        {
            var s = new MatchSession(layout, 3, 5, 0, TestWorld.LoadDefs(), races: new[] { "elf", "elf" }, houseRules: "stream") { BotPlaysHuman = true };
            var st = s.Match.State;
            for (int i = 0; i < 6000 && st.HouseRules.GroveHealed.Min() == 0; i++) s.Step();
            TestContext.Out.WriteLine(layout + ": " + Lanes.Count(st.Map) + " trails, planted " + string.Join(" and ", st.HouseRules.GrovesPlanted) + ", healing by tick " + st.Tick);
            Assert.Greater(st.HouseRules.GroveHealed.Min(), 0, "both towns' Groves have healed somebody");
            SavesAndPlaysOn(s);
        }
    }
}
