using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using static AgeOfVillages.Sim.Tests.StreamPeoplesKit;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>The core game's Orcs: the Ruckus and their three builds.</summary>
    public class StreamOrcsTests
    {
        static void Fill(Match m) { m.State.Peoples.Ruckus.Meter[0] = 100000; m.Tick(); }

        [Test]
        public void TheOrcsHaveTheirOwnThreeBuildsAndNoTrait()
        {
            var m = New("orc");
            var offered = BuildBoard.Rules(m.Defs).builds.Where((b, i) => BuildBoard.Offers(m.State, m.Defs, 0, i)).Select(b => b.id).ToArray();
            CollectionAssert.AreEqual(new[] { "brawlpit", "scrapyard", "wildhunt" }, offered);
            var errors = new List<string>();
            HouseRules.Validate(m.Defs, errors);
            CollectionAssert.IsEmpty(errors);
            var at = Geo.TileCenter(m.State.Map.TownHalls[0]);
            Assert.AreEqual(Soldier(m, 1, "deputy", at).MaxHp, Soldier(m, 0, "deputy", at).MaxHp, "the old Thick Hide is gone");
        }

        [Test]
        public void BlowsFillTheMeterAndQuietDrainsIt()
        {
            var m = New("orc");
            TestWorld.NoHeroes(m);
            Run(m, 5);
            Assert.AreEqual(0, m.State.Peoples.Ruckus.Meter[0]);
            var at = Geo.TileCenter(m.State.Map.Lanes[1].Waypoints[1]);
            for (int i = 0; i < 6; i++) { Soldier(m, 0, "deputy", at); Soldier(m, 1, "deputy", new Vec2i(at.X + 900, at.Y)); }
            Run(m, 30);
            int meter = m.State.Peoples.Ruckus.Meter[0];
            Assert.Greater(meter, 0, "a fight fills it");
            Assert.IsFalse(RuckusSystem.Has(m.State, 1), "only the orcs have it");
            m.State.Units.Clear();
            Run(m, 30);
            Assert.Less(m.State.Peoples.Ruckus.Meter[0], meter);
        }

        [Test]
        public void ARoarSendsTwiceAsFastRunsOutAndNeverFeedsItself()
        {
            var m = New("orc");
            Assert.AreEqual(36, StreamRaces.Wait(m.State, m.Defs, 0, 0, 36));
            Fill(m);
            Assert.IsTrue(RuckusSystem.Roaring(m.State, 0));
            Assert.AreEqual(18, StreamRaces.Wait(m.State, m.Defs, 0, 0, 36));
            Assert.AreEqual(36, StreamRaces.Wait(m.State, m.Defs, 1, 0, 36));
            var at = Geo.TileCenter(m.State.Map.Lanes[1].Waypoints[1]);
            for (int i = 0; i < 6; i++) { Soldier(m, 0, "deputy", at); Soldier(m, 1, "deputy", new Vec2i(at.X + 900, at.Y)); }
            int ticks = m.Defs.houseRules.stream.ruckus.roarTicks;
            Run(m, ticks - 5);
            Assert.IsTrue(RuckusSystem.Roaring(m.State, 0), "still on");
            Run(m, 6);
            Assert.IsFalse(RuckusSystem.Roaring(m.State, 0), "it runs out on time, in the middle of a fight");
            Assert.AreEqual(1, m.State.Peoples.Ruckus.Roars[0]);
            Assert.AreEqual(1, m.State.HouseRules.Events.Count(e => e.Kind == HouseRuleEventKind.Roar));
        }

        [TestCase("brawlpit", 0, "brawler", 6)]
        [TestCase("scrapyard", 1, "ironwagon", 2)]
        [TestCase("wildhunt", 0, "rider", 8)]
        public void EveryRoarSendsTheBuildsCharge(string build, int town, string unit, int count)
        {
            var m = New("orc");
            TestWorld.NoHeroes(m);
            Pick(m, build, town);
            Assert.AreEqual(0, Alive(m, unit));
            Fill(m);
            Assert.AreEqual(count, Alive(m, unit));
        }

        [TestCase("brawlpit", 1, "brawler")]
        [TestCase("wildhunt", 1, "rider")]
        public void HuntersGoForHeroesAndAFallenOnePays(string build, int town, string unit)
        {
            var m = New("orc");
            Pick(m, build, town);
            Assert.IsTrue(BuildBoard.HuntsHeroes(m.State, m.Defs, Soldier(m, 0, unit, Geo.TileCenter(m.State.Map.TownHalls[0]))));
            int gold = m.State.Players[0].Gold;
            BuildBoard.HeroDown(m.State, m.Defs, Teams.At(m.State, 1, 0));
            Assert.AreEqual(gold + 60000, m.State.Players[0].Gold);
        }

        // Fells an own iron wagon beside an enemy deputy; what the deputy lost.
        static int Bang(string build, int town, out int blown)
        {
            var m = New("orc");
            TestWorld.NoHeroes(m);
            Pick(m, build, town);
            var at = Geo.TileCenter(m.State.Map.Lanes[1].Waypoints[1]);
            var foe = Soldier(m, 1, "deputy", new Vec2i(at.X + 2000, at.Y));
            foe.Hp = foe.MaxHp = 1000;
            var friend = Soldier(m, 0, "medic", new Vec2i(at.X - 1000, at.Y));
            Soldier(m, 0, "ironwagon", at).Hp = 0;
            m.Tick();
            Assert.AreEqual(friend.MaxHp, friend.Hp, "friends are safe");
            blown = m.State.HouseRules.Blown[0];
            return 1000 - foe.Hp;
        }

        [Test]
        public void ScrapYardMachinesGoOffAsTheyFallAndHarderWithBiggerBangs()
        {
            Assert.AreEqual(41, Bang("scrapyard", -1, out int blown));
            Assert.AreEqual(1, blown);
            Assert.AreEqual(83, Bang("scrapyard", 0, out _), "100, less the deputy's 20 armor");
            Assert.AreEqual(0, Bang("brawlpit", -1, out blown), "nobody else's do");
            Assert.AreEqual(0, blown);
        }

        [Test]
        public void ABangNeverFinishesAnybodyByItself()
        {
            var m = New("orc");
            TestWorld.NoHeroes(m);
            Pick(m, "scrapyard");
            var at = Geo.TileCenter(m.State.Map.Lanes[1].Waypoints[1]);
            var foe = Soldier(m, 1, "medic", new Vec2i(at.X + 1500, at.Y));
            foe.Hp = 10;
            Soldier(m, 0, "ironwagon", at).Hp = 0;
            m.Tick();
            Assert.AreEqual(1, foe.Hp);
        }

        [TestCase("brawlpit", 0, "brawler", 1)]
        [TestCase("scrapyard", 0, "ironwagon", 2)]
        [TestCase("wildhunt", 0, "grizzly", 2)]
        [TestCase("wildhunt", -1, "grizzly", 3)]
        public void EscortsWalkWithTheSquads(string build, int boom, string unit, int everySquads)
        {
            var m = New("orc");
            m.Defs.houseRules.stream.column.everyTicks = 100000; // no wagons from the full stores
            TestWorld.NoHeroes(m);
            Pick(m, build, -1, boom);
            Put(m, "sheriff");
            int size = BuildBoard.Rules(m.Defs).squadSize * everySquads;
            for (int i = 0; i < 4000 && m.State.HouseRules.BoardSent[0] < size; i++) { m.Tick(); m.State.Units.RemoveAll(u => u.Owner == 1); }
            Assert.AreEqual(1, Alive(m, unit));
        }

        [Test]
        public void SecondRoundBigBarrelsAndTheCoyotePack()
        {
            var m = New("orc");
            Pick(m, "brawlpit", -1, 1);
            Assert.IsTrue(BuildBoard.Rules(m.Defs).builds[BuildBoard.BuildOf(m.State, 0)].boomtown[1].revive);

            m = New("orc");
            int foundry = DefIndex.Building(m.Defs, "foundry");
            Pick(m, "scrapyard");
            Assert.IsFalse(Stream.Offered(m.State, m.Defs, foundry, 0));
            m = New("orc");
            Pick(m, "scrapyard", -1, 1);
            Assert.IsTrue(Stream.Offered(m.State, m.Defs, foundry, 0));

            m = New("orc");
            Pick(m, "wildhunt", -1, 1);
            Run(m, 1201);
            Assert.GreaterOrEqual(m.State.HouseRules.Events.Count(e => e.Kind == HouseRuleEventKind.Stampede && e.Player == 0 && e.Gold == 10), 1, "ten coyotes");
        }

        [Test]
        public void TheBrawlPitSendsBrawlersFromTheStart()
        {
            var m = New("orc");
            int pit = DefIndex.Building(m.Defs, "brawlpit");
            Assert.IsFalse(Stream.Offered(m.State, m.Defs, pit, 0));
            Pick(m, "brawlpit");
            Put(m, "brawlpit");
            for (int i = 0; i < 600 && Alive(m, "brawler") == 0; i++) m.Tick();
            Assert.Greater(Alive(m, "brawler"), 0);
        }

        [TestCase(MapLayout.Badlands)]
        [TestCase(MapLayout.BitterFlats)]
        public void BotsRoarSaveAndPlayOnTheSame(MapLayout layout)
        {
            var s = new MatchSession(layout, 3, 5, 0, TestWorld.LoadDefs(), races: new[] { "orc", "orc" }, houseRules: "stream") { BotPlaysHuman = true };
            var st = s.Match.State;
            for (int i = 0; i < 6000 && st.Peoples.Ruckus.Roars.Min() < 1; i++) s.Step();
            TestContext.Out.WriteLine(layout + ": " + Lanes.Count(st.Map) + " trails, both have roared by tick " + st.Tick);
            Assert.GreaterOrEqual(st.Peoples.Ruckus.Roars.Min(), 1, "both towns have roared");
            SavesAndPlaysOn(s);
        }
    }
}
