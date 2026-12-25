using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>The computer's hands: so many orders a minute, the most important first, and how far each level goes. Who wins is PaceBatch's to measure.</summary>
    public class BotHandsTests
    {
        static MatchSession Session(string level, int seed = 1)
        {
            return new MatchSession(MapLayout.Badlands, seed, 5, 0, TestWorld.LoadDefs(), botLevel: level, houseRules: Stream.Id);
        }

        // Whether this takes a hand; the rest a person's town does by itself or in passing.
        static bool Order(Command c) { return !(c is Trade || c is Feast || c is AutoWorkers || c is SetWorkers || c is SetShopAuto || c is SetBoardSlot || c is RepairLaneTower || c is SetTarget || c is SetHeroStance || c is SetHeroFocus || c is SendSupplyWagon); }

        static int Soldiers(Match m, int player) { return m.State.Buildings.Count(b => b.Owner == player && BotLevels.IsSoldierBuilding(m.Defs, b.Def)); }

        [TestCase("newplayer")]
        [TestCase("easy")]
        [TestCase("normal")]
        [TestCase("person4")]
        public void ALevelGivesItsOrdersAMinuteAndNoMore(string level)
        {
            var m = Session(level);
            int orders = m.Match.Defs.qa.levels.Find(l => l.id == level).orders;
            var at = new List<int>(); var what = new List<string>();
            // All its buildings onto a trail are one press of one button.
            m.CommandQueued += (tick, c) => { if (Order(c) && !(c is SetBuildingLane && at.Count > 0 && at[at.Count - 1] == tick)) { at.Add(tick); what.Add(c.GetType().Name); } };
            for (int i = 0; i < 6000; i++) m.Step();
            for (int i = 1; i < at.Count; i++) Assert.GreaterOrEqual(at[i] - at[i - 1], 600 / orders, "order " + i + " at tick " + at[i] + ": " + string.Join(", ", what.Skip(i - 1).Take(2)));
            Assert.Greater(at.Count, orders * 6, "it uses most of them in ten minutes");
        }

        // A rich town of seat 1 with these buildings, and its computer.
        static BotController Town(string level, out Match m, params string[] buildings)
        {
            m = StreamPeoplesKit.New("human");
            TestWorld.NoHeroes(m);
            foreach (var id in buildings) StreamPeoplesKit.Put(m, id);
            return new BotController(0, 1) { Level = level };
        }

        static List<Command> Think(BotController bot, Match m, int tick)
        {
            var orders = new List<Command>();
            m.State.Tick = tick;
            bot.Think(m, orders);
            foreach (var c in orders) m.Enqueue(c);
            orders.RemoveAll(c => !Order(c));
            m.Tick();
            return orders;
        }

        static List<int> Trails(Match m) { return m.State.HouseRules.Posts.Select(p => p.Lane).Take(4).ToList(); }

        [Test]
        public void ABigAttackIsSettledAMinuteAheadAndThenTheySpreadOutAgain()
        {
            var bot = Town(BotLevels.Hard, out var m, "sheriff", "range", "stable", "sheriff");
            var r = m.Defs.houseRules.stream;
            var spread = Trails(m);
            Assert.AreEqual(3, spread.Distinct().Count(), "in quiet times they spread out");
            Think(bot, m, r.botAllFromTick - BotController.AttackNoticeTicks - 10);
            Assert.AreEqual(-1, bot.AttackLane);
            Think(bot, m, r.botAllFromTick - BotController.AttackNoticeTicks);
            int lane = bot.AttackLane;
            Assert.GreaterOrEqual(lane, 0, "a minute ahead it knows the trail");
            CollectionAssert.AreEqual(spread, Trails(m), "but nobody goes yet");
            Think(bot, m, r.botAllFromTick);
            Assert.IsTrue(Trails(m).All(l => l == lane), "everybody down one trail");
            Think(bot, m, r.botAllFromTick + r.allTicks);
            CollectionAssert.AreEqual(spread, Trails(m));
            Think(bot, m, r.botAllFromTick + r.allWaitTicks);
            Assert.AreEqual(1, Trails(m).Distinct().Count(), "and again");
        }

        [Test]
        public void TenderfootSendsEverySecondBuildingAndLater()
        {
            var bot = Town(BotLevels.Easy, out var m, "sheriff", "range", "stable", "sheriff");
            var l = m.Defs.qa.levels.Find(x => x.id == BotLevels.Easy);
            var spread = Trails(m);
            Think(bot, m, l.attackFromTick - 600 / l.orders);
            CollectionAssert.AreEqual(spread, Trails(m), "nobody goes when the others would: " + m.Defs.houseRules.stream.botAllFromTick);
            var orders = Think(bot, m, l.attackFromTick);
            Assert.IsTrue(orders.All(c => c is SetBuildingLane), "the attack comes before anything it could build: " + string.Join(", ", orders.Select(c => c.GetType().Name)));
            for (int i = 0; i < 4; i++) Assert.AreEqual(i % 2 == 0 ? bot.AttackLane : spread[i], Trails(m)[i], "building " + i);
        }

        [Test]
        public void WhoeverAttacksItsTownHallBringsItsSoldiersHomeAtEveryLevel()
        {
            foreach (var level in new[] { BotLevels.NewPlayer, BotLevels.Easy, BotLevels.Normal, BotLevels.Hard, "person2" })
            {
                var bot = Town(level, out var m, "sheriff", "range", "stable");
                var s = m.State;
                foreach (var b in s.Buildings) if (b.Owner == 0 && b.Lane == 2 && m.Defs.buildings[b.Def].laneTier < 3 && m.Defs.buildings[b.Def].laneTier > 0) b.Hp = 0;
                m.Tick();
                var hall = Defence.HallCentre(s, m.Defs, 0);
                for (int i = 0; i < 12; i++) StreamPeoplesKit.Soldier(m, 1, "deputy", new Vec2i(hall.X + 7000, hall.Y + (i - 6) * 500)).Lane = 2;
                int late = m.Defs.qa.levels.Find(x => x.id == level).answerTicks, from = 600;
                Think(bot, m, from);
                Assert.AreEqual(late == 0, Trails(m).All(l => l == 2), level + " at once");
                if (late == 0) continue;
                Think(bot, m, from + late - 10);
                Assert.IsFalse(Trails(m).All(l => l == 2), level + " has not seen it yet");
                for (int t = from + late; t <= from + late + 300; t += 10) Think(bot, m, t);
                Assert.IsTrue(Trails(m).All(l => l == 2), level + " after " + late);
            }
        }

        [Test]
        public void TenderfootStopsAtItsLimits()
        {
            var m = Session(BotLevels.Easy);
            var s = m.Match.State; var d = m.Match.Defs;
            var from = d.qa.levels.Find(l => l.id == BotLevels.Easy).soldierTicks;
            int most = 0; var orders = new List<string>();
            m.CommandQueued += (tick, c) => { if (Order(c)) orders.Add(tick + " " + c.GetType().Name + (c is PlaceBuilding p ? " " + d.buildings[p.Def].id : "")); };
            while (s.Tick < 15000 && s.Winner == Winner.None)
            {
                s.Players[1].Wood = s.Players[1].Gold = s.Players[1].Food = 3000000; // money is not what holds it back
                foreach (var b in s.Buildings) if (b.Owner == 0) b.Hp = TownTech.MaxHp(s, d, b); // nobody plays the other town, and it may not fall
                m.Step();
                int n = Soldiers(m.Match, 1);
                most = System.Math.Max(most, n);
                Assert.LessOrEqual(n, from.Count(t => t <= s.Tick), "soldier buildings at tick " + s.Tick);
            }
            Assert.AreEqual(from.Count, most, "and it has them in the end, tick " + s.Tick + ": " + string.Join(", ", orders));
            Assert.AreEqual(2, TownTech.HallTier(s, 1));
            Assert.AreEqual(2, s.Buildings.Where(b => b.Owner == 1).Max(b => TownTech.Level(s, b)), "first steps only");
            Assert.IsTrue(s.Heroes.Where(h => h.Owner == 1).All(h => h.Items.All(i => d.shop.items[i].tier <= 2)), "nothing above the middle price");
            Assert.IsTrue(s.Heroes.Any(h => h.Owner == 1 && h.Items.Count > 1));
        }

        [Test]
        public void TheTownHallWaitsForThreeSoldierBuildings()
        {
            var bot = Town(BotLevels.Hard, out var two, "sheriff", "range");
            Assert.IsFalse(Think(bot, two, 600).Exists(c => c is BuyHallTier));
            bot = Town(BotLevels.Hard, out var three, "sheriff", "range", "stable");
            Assert.IsTrue(Think(bot, three, 600).Exists(c => c is BuyHallTier));
        }

        [Test]
        public void ItsHandAndItsAttackGoIntoASave()
        {
            var m = Session(BotLevels.Normal);
            while (m.Match.State.Tick < m.Match.Defs.houseRules.stream.botAllFromTick - 295) m.Step();
            StreamPeoplesKit.SavesAndPlaysOn(m);
        }

        [Test]
        public void AnUnknownLevelPlaysAsHardcase()
        {
            var d = TestWorld.LoadDefs();
            Assert.AreEqual(BotLevels.Hard, BotLevels.Get(d, null).id);
            Assert.AreEqual(BotLevels.Hard, BotLevels.Get(d, "sharpshooter").id);
            d.qa.levels.RemoveAll(l => l.id == BotLevels.Easy);
            var errors = new List<string>();
            BotLevels.Validate(d, errors);
            Assert.AreEqual(1, errors.Count, "a missing level is a fault of the data");
        }
    }
}
