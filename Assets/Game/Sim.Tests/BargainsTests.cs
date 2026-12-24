using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>Hag Covens: the ledger and its Bargains, Black water, Called In, the bound debtors, the bot, saves, and that other matches are untouched.</summary>
    public class BargainsTests
    {
        static Match NewMatch(GameDefs d, string race0, string race1, MapLayout layout = MapLayout.ThreeLanes, int team = 1, int seed = 1)
        {
            return new Match(new MatchSetup { OldGame = true, Map = MapGenerator.Create(layout, seed), Seed = seed, TeamSize = team,
                Comps = new[] { TeamComps.Classic, TeamComps.Classic }, Races = new[] { race0, race1 } }, d);
        }

        static void Run(Match m, int ticks) { for (int i = 0; i < ticks; i++) m.Tick(); }

        // A finished Ledger House put straight into the state, on ground the ordinary rules allow.
        static Building House(Match m, int player)
        {
            var s = m.State;
            int def = Bargains.LedgerDef(s, m.Defs);
            s.Players[player].Wood = s.Players[player].Gold = 5000000;
            var hall = s.Map.TownHalls[player];
            for (int r = 3; r < 14; r++)
                for (int y = hall.Y - r; y <= hall.Y + r; y++)
                    for (int x = hall.X - r; x <= hall.X + r; x++)
                    {
                        if (Placement.Validate(s, m.Defs, player, def, new TilePos(x, y)) != PlacementResult.Ok) continue;
                        var bd = m.Defs.buildings[def];
                        var b = new Building { Id = s.NextEntityId++, Owner = player, Def = def, Origin = new TilePos(x, y), Hp = bd.hp, BuildProgress = bd.buildTicks, Complete = true };
                        s.Buildings.Add(b);
                        s.Occupancy.Set(b, bd);
                        return b;
                    }
            Assert.Fail("no site");
            return null;
        }

        static int Index(GameDefs d, string id) { return d.bargains.list.FindIndex(b => b.id == id); }

        // Signs a Bargain by the book, its page put on top.
        static void Sign(Match m, int player, string id, int hero = -1)
        {
            var s = m.State;
            int i = Index(m.Defs, id);
            s.Bargains.SignWait[player] = 0;
            s.Bargains.Offer[player * m.Defs.bargains.offers] = i;
            s.Bargains.PageTicks[player] = 1000;
            int had = Bargains.SignedCount(s, player);
            m.Enqueue(new SignBargain { Player = player, Bargain = i, Hero = hero });
            m.Tick();
            Assert.AreEqual(had + 1, Bargains.SignedCount(s, player), id + " was not signed");
        }

        static Unit Fighter(Match m, int player, Vec2i at, int slot = -1)
        {
            var u = new Unit { Id = m.State.NextEntityId++, Owner = player, Def = 0, Slot = slot, Pos = at, Hp = 5000, MaxHp = 5000, Damage = 1, CooldownTicks = 10, PlainMaxHp = 5000, PlainDamage = 1 };
            m.State.Units.Add(u);
            return u;
        }

        [Test]
        public void TheShippedBargainsAreValidSpeltOutAndABadOneIsReported()
        {
            var d = TestWorld.LoadDefs();
            CollectionAssert.IsEmpty(DefIndex.Validate(d));
            foreach (var b in d.bargains.list)
            {
                // Every number a Bargain works with is in the words the player signs.
                string text = b.boon + " " + b.price;
                foreach (int n in new[] { b.heroDamagePercent, b.heroBleedPercent, b.heroXpPercent, b.heroRespawnPercent, b.wavePercent, b.fighterHpPercent,
                    b.fighterDamagePercent, b.fighterCostPercent, b.fallenGold, b.towerDamagePercent, b.haulerSpeedPercent, b.goldNow })
                    if (n != 0) StringAssert.Contains(System.Math.Abs(n).ToString(), text, b.id);
            }
            d.bargains.blackWaterRadius = 0;
            d.bargains.list[1].id = d.bargains.list[0].id;
            d.bargains.list[2].price = "";
            Assert.AreEqual(3, DefIndex.Validate(d).Count);
        }

        [Test]
        public void AMatchWithoutTheHagsKeepsNoLedgerAndTheSameChecksum()
        {
            var with = TestWorld.LoadDefs();
            var without = TestWorld.LoadDefs();
            without.bargains = null;
            var a = NewMatch(with, "human", "orc");
            var b = NewMatch(without, "human", "orc");
            Run(a, 1500); Run(b, 1500);
            Assert.AreEqual(b.Checksum(), a.Checksum());
            Assert.IsFalse(Bargains.Any(a.State));
            Assert.IsFalse(PeoplesSystem.Offered(a.State, with, 0, Bargains.LedgerDef(a.State, with)), "only hag towns are offered the Ledger House");
        }

        [Test]
        public void TheLedgerOffersThreeSignsFourAndNeverUndoesOne()
        {
            var d = TestWorld.LoadDefs();
            var m = NewMatch(d, "hag", "human");
            var s = m.State;
            Run(m, 20);
            Assert.AreEqual(-1, Bargains.Offered(s, d, 0, 0), "no house, no page");
            var house = House(m, 0);
            Assert.AreEqual(PlacementResult.LedgerCap, Placement.Validate(s, d, 0, house.Def, house.Origin));
            Run(m, 11);
            var page = Enumerable.Range(0, 3).Select(k => Bargains.Offered(s, d, 0, k)).ToArray();
            Assert.AreEqual(3, page.Where(i => i >= 0).Distinct().Count(), "three different Bargains");
            int notOffered = Enumerable.Range(0, d.bargains.list.Count).First(i => !page.Contains(i));
            Assert.AreEqual(BargainResult.NotOffered, Bargains.CheckSign(s, d, 0, notOffered, 0));
            Assert.AreEqual(BargainResult.NotYours, Bargains.CheckSign(s, d, 1, page[0], 0));
            for (int n = 0; n < d.bargains.maxBargains; n++)
            {
                int pick = Bargains.Offered(s, d, 0, 0);
                Assert.GreaterOrEqual(pick, 0);
                if (d.bargains.list[pick].needsHero) Assert.AreEqual(BargainResult.NeedsHero, Bargains.CheckSign(s, d, 0, pick, -1));
                m.Enqueue(new SignBargain { Player = 0, Bargain = pick, Hero = 0 });
                m.Tick();
                Assert.IsTrue(Bargains.IsSigned(s, 0, pick));
                Assert.AreEqual(-1, Bargains.Offered(s, d, 0, 0), "the book closes after a signing");
                Run(m, d.bargains.signWaitTicks + 11);
                house.Hp = 500;
            }
            Assert.AreEqual(-1, Bargains.Offered(s, d, 0, 0), "all four signed: no more pages");
            Assert.AreEqual(BargainResult.AllSigned, Bargains.CheckSign(s, d, 0, notOffered, 0));
            house.Hp = 0;
            Run(m, 5);
            Assert.AreEqual(4, Bargains.SignedCount(s, 0), "signed is signed, house or no house");
        }

        [Test]
        public void EachBargainGivesAndTakesWhatItSays()
        {
            var d = TestWorld.LoadDefs();
            var m = NewMatch(d, "hag", "human");
            var s = m.State;
            House(m, 0);
            var hero = s.Heroes[0];
            var unit = HeroSystem.HeroUnit(s, hero);
            Sign(m, 0, "blood", 0);
            Assert.AreEqual(130, Bargains.Damage(s, d, unit, 100));
            Assert.AreEqual(100, Bargains.Damage(s, d, HeroSystem.HeroUnit(s, s.Heroes[1]), 100));
            var hurt = new int[s.Units.Count];
            int at = s.Units.IndexOf(unit);
            while (s.Tick % 10 != 0) m.Tick();
            unit.TargetEntityId = 0;
            Bargains.Bleed(s, d, hurt);
            Assert.AreEqual(0, hurt[at], "no fight, no blood");
            unit.TargetEntityId = 1;
            Bargains.Bleed(s, d, hurt);
            Assert.AreEqual(unit.MaxHp / 100, hurt[at]);
            hurt[at] = 0; unit.Hp = 2; unit.MaxHp = 1000;
            Bargains.Bleed(s, d, hurt);
            Assert.AreEqual(1, hurt[at], "never the last point");

            Sign(m, 0, "study", 0);
            Assert.AreEqual(125, Bargains.Xp(s, d, hero, 100));
            hero.RespawnTicks = 100; Bargains.HeroDown(s, d, hero); Assert.AreEqual(130, hero.RespawnTicks); hero.RespawnTicks = 0;

            int gold = s.Players[0].Gold;
            Sign(m, 0, "purse");
            Assert.GreaterOrEqual(s.Players[0].Gold - gold, 399000);
            Assert.AreEqual(120, Bargains.FighterCost(s, d, 0, 100));
            Assert.AreEqual(100, Bargains.FighterCost(s, d, 1, 100));

            Sign(m, 0, "procession");
            var tower = new Building { Owner = 0 };
            Assert.AreEqual(75, Bargains.TowerShot(s, d, tower, 100));
            int units = s.Units.Count;
            for (int k = 0; k < 8; k++) Bargains.Spawned(s, d, new Unit { Owner = 0, Pos = unit.Pos, Hp = 10, MaxHp = 10, PlainMaxHp = 10, Damage = 5, PlainDamage = 5 });
            Assert.AreEqual(units + 2, s.Units.Count, "eight fighters bring two more");
        }

        [Test]
        public void TheBeastSetsOutInsteadOfAWaveAndAnotherComesLater()
        {
            var d = TestWorld.LoadDefs();
            var m = NewMatch(d, "hag", "human");
            var s = m.State;
            House(m, 0);
            Sign(m, 0, "beast");
            s.Players[0].WaveCountdown = 1;
            m.Tick();
            var beast = s.Units.Single(u => Bargains.IsBeast(s, u));
            Assert.AreEqual(d.bargains.beastHp, beast.MaxHp);
            Assert.IsFalse(Bargains.BeastInstead(s, d, 0), "one at a time");
            beast.Hp = 0;
            Run(m, 2);
            Assert.IsFalse(s.Units.Any(u => Bargains.IsBeast(s, u)));
            Assert.IsFalse(Bargains.BeastInstead(s, d, 0), "the next one takes its time");
            Run(m, d.bargains.beastReturnTicks + d.rules.waveIntervalTicks);
            Assert.AreNotEqual(0, s.Bargains.BeastId[0]);
        }

        [Test]
        public void BlackWaterSlowsTheEnemyHidesItsOwnAndNeedsWaterOrTheHouse()
        {
            var d = TestWorld.LoadDefs();
            var m = NewMatch(d, "hag", "human");
            var s = m.State;
            s.Players[0].Gold = 1000000;
            // A pond in the open, with a hag fighter beside it.
            var at = new TilePos(s.Map.Width / 2, s.Map.Height / 2);
            for (int y = -6; y <= 6; y++) for (int x = -6; x <= 6; x++) s.Map.Tiles[(at.Y + y) * s.Map.Width + at.X + x] = Terrain.Dirt;
            Assert.AreEqual(BargainResult.NoWater, Bargains.CheckWater(s, d, 0, at));
            s.Map.Tiles[at.Y * s.Map.Width + at.X] = Terrain.Ford;
            Assert.AreEqual(BargainResult.TooFar, Bargains.CheckWater(s, d, 0, at));
            var mine = Fighter(m, 0, Geo.TileCenter(at));
            Assert.AreEqual(BargainResult.Ok, Bargains.CheckWater(s, d, 0, at));
            m.Enqueue(new BlackWater { Player = 0, At = at });
            m.Tick();
            Assert.AreEqual(1, s.Bargains.Pools.Count);
            Assert.AreEqual(BargainResult.Cooling, Bargains.CheckWater(s, d, 0, at));
            var theirs = Fighter(m, 1, Geo.TileCenter(at));
            mine.Pos = theirs.Pos = Geo.TileCenter(at);
            Assert.AreEqual(d.units[0].speed * d.bargains.blackWaterSpeedPercent / 100, UnitStats.Of(s, d, theirs).speed, 1);
            Assert.AreEqual(d.units[0].speed, UnitStats.Of(s, d, mine).speed, 1);
            Assert.IsTrue(Bargains.Hidden(s, d, mine));
            Assert.IsFalse(Bargains.Hidden(s, d, theirs));
            // An enemy tower beside the pond sees nobody there.
            int tower = d.buildings.FindIndex(b => b.towerDamage > 0);
            var eye = new Building { Id = 99999, Owner = 1, Def = tower, Origin = new TilePos(at.X + 1, at.Y), Hp = 100, Complete = true };
            s.Units.RemoveAll(u => u != mine);
            Assert.AreEqual(-1, CombatSystem.TowerTarget(s, d, eye));
            s.Bargains.Pools.Clear(); s.Bargains.PoolsDrawn = -1;
            Assert.AreEqual(0, CombatSystem.TowerTarget(s, d, eye));
        }

        [Test]
        public void CalledInDragsTheRichestHurtEnemyHeroToTheDoorstepButNotOutOfItsTown()
        {
            var d = TestWorld.LoadDefs();
            var m = NewMatch(d, "hag", "human", team: 2);
            var s = m.State;
            s.Players[0].Gold = 1000000;
            Assert.AreEqual(BargainResult.NoTarget, Bargains.CheckCall(s, d, 0));
            var poor = s.Heroes[2]; var rich = s.Heroes[3];
            poor.Purse = 10000; rich.Purse = 90000;
            var up = HeroSystem.HeroUnit(s, poor); var ur = HeroSystem.HeroUnit(s, rich);
            up.Hp = up.MaxHp / 5; ur.Hp = ur.MaxHp / 5;
            Assert.AreEqual(BargainResult.NoTarget, Bargains.CheckCall(s, d, 0), "safe in their own town");
            var mid = Geo.TileCenter(new TilePos(s.Map.Width / 2, s.Map.Height / 2));
            up.Pos = ur.Pos = mid;
            Assert.AreSame(rich, Bargains.Debtor(s, d, 0));
            m.Enqueue(new CallIn { Player = 0 });
            m.Tick();
            Assert.IsTrue(Placement.InZone(s, d, 0, new TilePos(ur.Pos.X / Geo.Tile, ur.Pos.Y / Geo.Tile)), "on the doorstep");
            Assert.Greater(ur.StunTicks, 0);
            Assert.AreEqual(1, s.Bargains.Called[0]);
            Assert.AreEqual(BargainResult.Cooling, Bargains.CheckCall(s, d, 0));
        }

        [Test]
        public void AFallenWaveFighterPaysItsDebt()
        {
            var d = TestWorld.LoadDefs();
            var m = NewMatch(d, "hag", "human");
            var s = m.State;
            int gold = s.Players[0].Gold, theirs = s.Players[1].Gold;
            Bargains.UnitDied(s, d, new Unit { Owner = 0, Slot = 1 });
            Bargains.UnitDied(s, d, new Unit { Owner = 0, Slot = -1 });
            Bargains.UnitDied(s, d, new Unit { Owner = 1, Slot = 1 });
            Assert.AreEqual(gold + 2000, s.Players[0].Gold, "a wave fighter pays; a free one and a human one do not");
            Assert.AreEqual(theirs, s.Players[1].Gold);
            House(m, 0);
            Sign(m, 0, "roll");
            gold = s.Players[0].Gold;
            Bargains.UnitDied(s, d, new Unit { Owner = 0, Slot = 1 });
            Assert.AreEqual(gold + 6000, s.Players[0].Gold);
        }

        [Test]
        public void TheBotNeverPutsAPriceOnItsCarry()
        {
            var d = TestWorld.LoadDefs();
            var m = NewMatch(d, "hag", "human", team: 3);
            var s = m.State;
            Assert.AreEqual("carry", d.heroes[Teams.At(s, 0, BotBargains.Carry(s, d, 0)).Def].role);
            Assert.AreNotEqual(BotBargains.Carry(s, d, 0), BotBargains.Signer(s, d, 0));
            Assert.AreEqual(0, BotBargains.Rank(s, d, 0, Index(d, "years")));
            for (int i = 0; i < d.bargains.list.Count; i++)
                if (BotBargains.PricesTheTeam(d.bargains.list[i])) Assert.AreEqual(0, BotBargains.Rank(s, d, 0, i), d.bargains.list[i].id);
            var one = NewMatch(d, "hag", "human");
            Assert.AreEqual(-1, BotBargains.Signer(one.State, d, 0), "a lone hero is the carry");
        }

        [Test]
        public void TwoHagBotsPlayAMatchToItsEndSignAndASaveBringsItAllBack()
        {
            var d = TestWorld.LoadDefs();
            MatchSession New(GameDefs defs) { return new MatchSession(MapLayout.Badlands, 7, 3, 0, defs, races: new[] { "hag", "hag" }, oldGame: true) { BotPlaysHuman = true }; }
            var a = New(d);
            var s = a.Match.State;
            while (s.Tick < 6000 && s.Winner == Winner.None) a.Step();
            Assert.Greater(s.Bargains.Signed.Count, 1, "both bots sign");
            var file = SaveFile.Parse(SaveFile.From(a).Write());
            var b = SaveFile.Load(file, TestWorld.LoadDefs(), out string error);
            Assert.IsNull(error, error);
            Assert.AreEqual(SaveFile.LoadPath.Snapshot, file.LoadedBy, "restored from the snapshot, not replayed: " + file.LoadReason);
            Assert.AreEqual(a.Match.Checksum(), b.Match.Checksum());
            for (int i = 0; i < 600; i++) { a.Step(); b.Step(); }
            Assert.AreEqual(a.Match.Checksum(), b.Match.Checksum(), "they go on alike");
            while (s.Tick < 60000 && s.Winner == Winner.None) a.Step();
            Assert.AreNotEqual(Winner.None, s.Winner, "the match ends");
            foreach (var g in s.Bargains.Signed)
            {
                var def = d.bargains.list[g.Bargain];
                Assert.IsFalse(BotBargains.PricesTheTeam(def), def.id);
                if (g.Hero >= 0) Assert.AreNotEqual(BotBargains.Carry(s, d, g.Owner), g.Hero, def.id + " on the carry");
            }
            TestContext.Out.WriteLine("ended at " + s.Tick + ", " + s.Winner + "; signed " + string.Join(", ", s.Bargains.Signed.Select(g => g.Owner + ":" + d.bargains.list[g.Bargain].id + "@" + g.Tick))
                + "; called " + string.Join("/", s.Bargains.Called));
        }
    }
}
