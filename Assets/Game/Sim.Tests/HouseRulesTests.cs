using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>House rules: none changes nothing; each does what its text says; saves, loads and a whole bot match hold.</summary>
    public class HouseRulesTests
    {
        const string All = "gold_rush+bounty_board+eclipse";

        static MatchSession Session(string rules, int seed = 7)
        {
            return new MatchSession(MapLayout.Badlands, seed, 5, 0, TestWorld.LoadDefs(), new[] { TeamComps.Classic, TeamComps.Classic }, houseRules: rules) { BotPlaysHuman = true };
        }

        static void Run(MatchSession s, int ticks) { for (int i = 0; i < ticks; i++) s.Step(); }

        // A match without waves, with this rule on.
        static Match Quiet(string rules)
        {
            var d = TestWorld.LoadDefs();
            d.rules.waveIntervalTicks = 1000000;
            return new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.Badlands, 1), Seed = 1, TeamSize = 5, HouseRules = rules }, d);
        }

        static HeroState Hero(Match m, int player, int slot) { return Teams.At(m.State, player, slot); }

        static Unit UnitOf(Match m, HeroState h) { return HeroSystem.HeroUnit(m.State, h); }

        // The hero falls this tick, last hit by the killer (none for null).
        static void Kill(Match m, HeroState dead, HeroState killer)
        {
            var t = TeamSystem.Of(m.State, dead);
            t.HitTick = Enumerable.Repeat(-1, m.State.Heroes.Length).ToArray();
            if (killer != null) t.HitTick[killer.Index] = m.State.Tick;
            UnitOf(m, dead).Hp = 0;
            m.Tick();
            Assert.AreEqual(0, dead.UnitId, "the hero is down");
        }

        [Test]
        public void ThePickIsReadInOrderAndUnknownIdsAreDropped()
        {
            var d = TestWorld.LoadDefs();
            Assert.AreEqual(All, HouseRules.Canonical(d, "eclipse+nonsense+gold_rush+bounty_board+eclipse"));
            Assert.IsNull(HouseRules.Canonical(d, ""));
            Assert.IsNull(HouseRules.Canonical(d, "none"));
            foreach (var r in d.houseRules.rules) Assert.IsNotEmpty(HouseRules.Effects(d, HouseRules.Parse(r.id)), r.id);
        }

        [Test]
        public void NoRulesPlayExactlyAsBefore()
        {
            var plain = Session(null);
            var none = Session("none");
            Run(plain, 2500); Run(none, 2500);
            Assert.IsNull(none.HouseRules);
            Assert.AreEqual(plain.Match.Checksum(), none.Match.Checksum());
            StringAssert.DoesNotContain("houseRules", SaveFile.From(none).Write());
        }

        [TestCase("gold_rush")]
        [TestCase("bounty_board")]
        [TestCase("eclipse")]
        [TestCase(All)]
        public void ASaveAndASnapshotKeepTheRulesAndPlayOnAlike(string rules)
        {
            var live = Session(rules);
            Run(live, 3500);
            var save = SaveFile.Parse(SaveFile.From(live).Write());
            Assert.AreEqual(rules, save.HouseRules);
            var loaded = SaveFile.Load(save, TestWorld.LoadDefs(), out string error);
            Assert.IsNull(error, error);
            Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum());
            for (int i = 0; i < 1500; i++)
            {
                live.Step(); loaded.Step();
                if (live.Match.Checksum() != loaded.Match.Checksum()) Assert.Fail("apart at tick " + live.Match.State.Tick);
            }
        }

        [Test]
        public void GoldRushPaysMoreForMinesAndPurses()
        {
            var plain = Quiet(null); var rush = Quiet("gold_rush");
            var mineA = TestWorld.CompleteBuilding(plain, 0, "mine", 5, 42); var mineB = TestWorld.CompleteBuilding(rush, 0, "mine", 5, 42);
            int load = Gathering.Load(plain.State, plain.Defs, mineA);
            Assert.AreEqual(load * 3 / 2, Gathering.Load(rush.State, rush.Defs, mineB), 10);
            int a = Hero(plain, 0, 0).Purse, b = Hero(rush, 0, 0).Purse;
            TestWorld.Run(plain, 600); TestWorld.Run(rush, 600);
            int want = plain.Defs.rules.heroPursePerMinute * 1000;
            Assert.GreaterOrEqual(Hero(rush, 0, 0).Purse - b, want * 3 / 2);
            Assert.AreEqual((Hero(plain, 0, 0).Purse - a) + want / 2, Hero(rush, 0, 0).Purse - b, 5);
        }

        [Test]
        public void AFallenHerosSackIsCarriedHomeByAHauler()
        {
            var m = Quiet("gold_rush");
            var s = m.State;
            TestWorld.CompleteBuilding(m, 0, "mine", 5, 42);
            TestWorld.Run(m, 100);
            Assert.Greater(s.Gather.Haulers.Count(h => h.Owner == 0), 0, "the mine has haulers");
            var dead = Hero(m, 0, 0);
            dead.Purse = 500000;
            UnitOf(m, dead).Pos = Geo.TileCenter(new TilePos(12, 46));
            Kill(m, dead, null);
            int share = 500 * m.Defs.houseRules.goldRush.sackPursePercent / 100 * 1000;
            Assert.AreEqual(1, s.HouseRules.Sacks.Count);
            Assert.AreEqual(share, s.HouseRules.Sacks[0].Gold, 1000);
            Assert.AreEqual(500000 - s.HouseRules.Sacks[0].Gold, dead.Purse, 100);
            for (int i = 0; i < 2000 && s.HouseRules.Banked[0] == 0; i++) m.Tick();
            Assert.AreEqual(share, s.HouseRules.Banked[0], 1000);
            Assert.AreEqual(0, s.HouseRules.Sacks.Count);
            Assert.AreEqual(0, s.HouseRules.Errands.Count);
        }

        [Test]
        public void AHitHaulerDropsTheSackAndAnUnfetchedSackIsLost()
        {
            var m = Quiet("gold_rush");
            var s = m.State;
            TestWorld.CompleteBuilding(m, 0, "mine", 5, 42);
            TestWorld.Run(m, 100);
            var dead = Hero(m, 0, 0);
            dead.Purse = 500000;
            UnitOf(m, dead).Pos = Geo.TileCenter(new TilePos(12, 46));
            Kill(m, dead, null);
            for (int i = 0; i < 2000 && !s.HouseRules.Errands.Any(e => e.Carry > 0); i++) m.Tick();
            var run = s.HouseRules.Errands.First(e => e.Carry > 0);
            int gold = run.Carry;
            var hauler = s.Gather.Haulers.First(h => h.Id == run.Hauler);
            hauler.State = HaulerState.Down; hauler.Timer = 100000;
            m.Tick();
            Assert.AreEqual(1, s.HouseRules.Sacks.Count);
            Assert.AreEqual(gold, s.HouseRules.Sacks[0].Gold);
            foreach (var h in s.Gather.Haulers) { h.State = HaulerState.Down; h.Timer = 100000; }
            TestWorld.Run(m, m.Defs.houseRules.goldRush.sackLifeTicks + 5);
            Assert.AreEqual(0, s.HouseRules.Sacks.Count);
            Assert.AreEqual(0, s.HouseRules.Banked[0]);
        }

        [Test]
        public void TheRichestHeroIsMarkedAndTheKillPaysAFreeUpgrade()
        {
            var m = Quiet("bounty_board");
            var s = m.State;
            TestWorld.Run(m, m.Defs.houseRules.bounty.firstTick - 1);
            Assert.AreEqual(-1, BountyBoard.Marked(s, 1));
            var rich = Hero(m, 1, 3);
            rich.Purse = 9000000;
            TestWorld.Run(m, 3);
            Assert.AreEqual(rich.Index, BountyBoard.Marked(s, 1));
            Assert.AreEqual(0, s.Heroes[BountyBoard.Marked(s, 0)].Owner);

            Kill(m, rich, Hero(m, 0, 0));
            Assert.AreEqual(1, BountyBoard.FreeSteps(s, 0));
            Assert.AreEqual(0, BountyBoard.FreeSteps(s, 1));
            Assert.AreEqual(-1, BountyBoard.Marked(s, 1));

            TestWorld.Give(m, 0, 500, 0, 0);
            Assert.AreEqual(TechResult.Ok, TownTech.CheckTier(s, m.Defs, 0), "a free step needs no stock");
            m.Enqueue(new BuyHallTier { Player = 0 });
            m.Tick();
            Assert.AreEqual(0, BountyBoard.FreeSteps(s, 0));
            Assert.GreaterOrEqual(s.Players[0].Wood, 0);
            Assert.GreaterOrEqual(s.Players[0].Gold, 0);
            Assert.AreEqual(TechResult.Busy, TownTech.CheckTier(s, m.Defs, 0));
        }

        [Test]
        public void AKillNoHeroHadAHandInLeavesTheMarkUp()
        {
            var m = Quiet("bounty_board");
            TestWorld.Run(m, m.Defs.houseRules.bounty.firstTick + 2);
            int marked = BountyBoard.Marked(m.State, 1);
            Kill(m, m.State.Heroes[marked], null);
            Assert.AreEqual(marked, BountyBoard.Marked(m.State, 1));
            Assert.AreEqual(0, BountyBoard.FreeSteps(m.State, 0));
            TestWorld.Run(m, m.Defs.houseRules.bounty.markTicks);
            Assert.AreEqual(-1, BountyBoard.Marked(m.State, 1), "the mark comes down in time");
        }

        [Test]
        public void TheEclipseShortensRangesOnlyInTheDark()
        {
            var m = Quiet("eclipse");
            var s = m.State;
            var hall = s.Buildings.First(b => b.Owner == 0 && m.Defs.buildings[b.Def].id == Placement.TownHallId);
            string ranged = m.Defs.units.First(u => u.range >= 3000).id, melee = m.Defs.units.First(u => u.range < 2000 && u.range > 0).id;
            var lit = TestWorld.SpawnUnit(m, 0, ranged, new TilePos(hall.Origin.X - 2, hall.Origin.Y));
            var dark = TestWorld.SpawnUnit(m, 0, ranged, new TilePos(64, 64));
            var close = TestWorld.SpawnUnit(m, 0, melee, new TilePos(64, 64));
            Assert.IsFalse(Eclipse.Lit(s, m.Defs, new TilePos(64, 64)));
            int full = TownTech.UnitDefOf(s, m.Defs, 0, lit.Def).range;
            Assert.AreEqual(full, UnitStats.Of(s, m.Defs, lit).range);
            Assert.AreEqual(full * (100 + m.Defs.houseRules.eclipse.rangedRangePercent) / 100, UnitStats.Of(s, m.Defs, dark).range);
            Assert.AreEqual(TownTech.UnitDefOf(s, m.Defs, 0, close.Def).range, UnitStats.Of(s, m.Defs, close).range);
            // A tower beside it brings its light with it, and takes it away when it falls.
            var tower = TestWorld.CompleteBuilding(m, 0, "watchtower", 66, 64);
            m.Tick();
            Assert.IsTrue(Eclipse.Lit(s, m.Defs, new TilePos(64, 64)));
            tower.Hp = 0;
            m.Tick();
            Assert.IsFalse(Eclipse.Lit(s, m.Defs, new TilePos(64, 64)));
        }

        [Test]
        public void AWholeBotMatchWithEveryRuleUsesThemAll()
        {
            var m = Session(All, 3);
            int posted = 0, dropped = 0, banked = 0, claimed = 0, used = 0, seen = 0;
            var s = m.Match.State;
            for (int i = 0; i < 15000 && s.Winner == Winner.None; i++)
            {
                m.Step();
                for (; seen < s.HouseRules.Total; seen++)
                {
                    var e = s.HouseRules.Events[seen - s.HouseRules.Dropped];
                    if (e.Kind == HouseRuleEventKind.Posted) posted++;
                    if (e.Kind == HouseRuleEventKind.SackDropped) dropped++;
                    if (e.Kind == HouseRuleEventKind.SackBanked) banked++;
                    if (e.Kind == HouseRuleEventKind.Claimed) claimed++;
                    if (e.Kind == HouseRuleEventKind.FreeStepUsed) used++;
                }
            }
            TestContext.WriteLine("ended " + s.Tick + " " + s.Winner + ": sacks " + dropped + ", banked " + banked + ", posted " + posted + ", claimed " + claimed + ", free steps used " + used);
            Assert.Greater(dropped, 0); Assert.Greater(banked, 0);
            Assert.Greater(claimed, 0); Assert.Greater(used, 0);
        }
    }
}
