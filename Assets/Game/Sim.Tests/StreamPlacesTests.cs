using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>The core game's University, Monastery (relics and the Preacher), Railroad Station and Jail.</summary>
    public class StreamPlacesTests
    {
        static Match New(int seed = 1)
        {
            return new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.Badlands, seed), Seed = seed, TeamSize = 5, HouseRules = "stream" }, TestWorld.LoadDefs());
        }

        static void Run(Match m, int ticks) { for (int i = 0; i < ticks; i++) m.Tick(); }

        static void Rich(Match m) { foreach (var p in m.State.Players) { p.Wood = p.Gold = p.Food = 5000000; } m.State.Tech.Players[0].HallTier = m.State.Tech.Players[1].HallTier = 3; }

        // Places the building at the first tile round the hall that takes it, and finishes it.
        static Building Put(Match m, int player, string id)
        {
            int def = DefIndex.Building(m.Defs, id);
            var hall = m.State.Map.TownHalls[player];
            for (int r = 4; r < 14; r++)
                for (int y = -r; y <= r; y++)
                    for (int x = -r; x <= r; x++)
                    {
                        var at = new TilePos(hall.X + x, hall.Y + y);
                        if (Placement.Validate(m.State, m.Defs, player, def, at) != PlacementResult.Ok) continue;
                        m.Enqueue(new PlaceBuilding { Player = player, Def = def, Origin = at });
                        m.Tick();
                        var b = m.State.Buildings.Last(x2 => x2.Owner == player && x2.Def == def);
                        b.BuildProgress = m.Defs.buildings[def].buildTicks;
                        b.Complete = true;
                        b.Hp = TownTech.MaxHp(m.State, m.Defs, b);
                        m.State.Builders[player].Queue.Clear();
                        Run(m, 2);
                        return b;
                    }
            Assert.Fail("no room for " + id);
            return null;
        }

        static Unit Hero(Match m, int player, int nth = 0) { return HeroSystem.HeroUnit(m.State, m.State.Heroes.Where(h => h.Owner == player).ElementAt(nth)); }

        [Test]
        public void TheNewBuildingsAreOnlyInTheCoreGame()
        {
            var plain = new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.Badlands, 1), Seed = 1, TeamSize = 5 }, TestWorld.LoadDefs());
            var core = New();
            foreach (var id in new[] { "university", "monastery", "jail", "railstation" })
            {
                Assert.AreEqual(-1, DefIndex.Building(plain.Defs, id), id + " in the normal game");
                Assert.IsTrue(Stream.Offered(core.State, core.Defs, DefIndex.Building(core.Defs, id)), id);
            }
        }

        [Test]
        public void AUniversityTownHasOneOfEachSingleBuilding()
        {
            var m = New();
            Rich(m);
            Put(m, 0, "university");
            Assert.IsTrue(Stream.AtCap(m.State, m.Defs, 0, DefIndex.Building(m.Defs, "university")));
            Assert.IsFalse(Stream.AtCap(m.State, m.Defs, 1, DefIndex.Building(m.Defs, "university")));
            Assert.IsFalse(Stream.AtCap(m.State, m.Defs, 0, DefIndex.Building(m.Defs, "railstation")));
        }

        [Test]
        public void UniversityUpgradesMakeTowersAndTheWallStronger()
        {
            var m = New();
            Rich(m);
            var uni = Put(m, 0, "university");
            var tower = Put(m, 0, "watchtower");
            var foe = Hero(m, 1);
            int before = TownTech.TowerDamage(m.State, m.Defs, tower, foe);
            var list = m.Defs.houseRules.stream.upgrades;
            foreach (var id in new[] { "gunnery1", "spyglasses", "braces" })
            {
                int k = list.FindIndex(u => u.id == id);
                m.Enqueue(new BuyUpgrade { Player = 0, BuildingId = uni.Id, Upgrade = k });
                Run(m, list[k].ticks + 2);
                Assert.IsTrue(StreamUpgrades.Done(m.State, 0, k), id);
            }
            Assert.Greater(TownTech.TowerDamage(m.State, m.Defs, tower, foe), before, "towers hit harder");
            Assert.AreEqual(m.Defs.buildings[tower.Def].towerRange * 15 / 100, StreamPlaces.TowerRangeBonus(m.State, m.Defs, tower));
            Assert.AreEqual(100, StreamPlaces.Taken(m.State, m.Defs, tower, 130), "30% more health: 130 damage does what 100 did");
            Assert.AreEqual(130, StreamPlaces.Taken(m.State, m.Defs, uni, 130), "only towers");
            var enemyTower = m.State.Buildings.First(b => b.Owner == 1 && m.Defs.buildings[b.Def].towerDamage > 0);
            Assert.AreEqual(0, StreamPlaces.TowerRangeBonus(m.State, m.Defs, enemyTower), "only the town's own");
        }

        [Test]
        public void ARelicIsCarriedHomeAndPaysEveryMinute()
        {
            var m = New();
            Rich(m);
            var st = m.State.HouseRules;
            Assert.AreEqual(5, st.Relics.Count, "one in the middle and two mirrored pairs");
            var mid = new Vec2i((st.Relics[1].Pos.X + st.Relics[2].Pos.X) / 2, (st.Relics[1].Pos.Y + st.Relics[2].Pos.Y) / 2);
            Assert.Less(Geo.DistSq(mid, st.Relics[0].Pos), 4L * Geo.Tile * Geo.Tile, "the pair lies either side of the middle");
            var monastery = Put(m, 0, "monastery");
            var hero = Hero(m, 0);
            hero.Pos = st.Relics[1].Pos;
            m.Tick();
            Assert.AreEqual(1, StreamPlaces.Carries(m.State, hero.HeroIndex), "picked up");
            hero.Pos = Geo.TileCenter(monastery.Origin);
            Run(m, 2);
            Assert.AreEqual(1, StreamPlaces.AtHome(m.State, 0));
            Assert.AreEqual(-1, StreamPlaces.Carries(m.State, hero.HeroIndex));
            m.State.Shop.Players[0].Auto = false; // the shop spends nothing, so the gold can be counted
            long gold = m.State.Players[0].Gold;
            Run(m, m.Defs.houseRules.stream.places.relicEveryTicks + 1);
            Assert.GreaterOrEqual(m.State.Players[0].Gold - gold, m.Defs.houseRules.stream.places.relicGold * 1000L, "a minute's pay");
            monastery.Hp = 0;
            Run(m, 3);
            Assert.AreEqual(0, StreamPlaces.AtHome(m.State, 0), "a fallen Monastery leaves its relics for anyone");
        }

        [Test]
        public void AFallenCarrierDropsItsRelicWhereItFell()
        {
            var m = New();
            var st = m.State.HouseRules;
            var hero = Hero(m, 1);
            hero.Pos = st.Relics[0].Pos;
            m.Tick();
            Assert.AreEqual(0, StreamPlaces.Carries(m.State, hero.HeroIndex));
            var at = new Vec2i(hero.Pos.X + 3000, hero.Pos.Y);
            hero.Pos = at;
            m.Tick();
            hero.Hp = 0;
            Run(m, 3);
            Assert.AreEqual(-1, st.Relics[0].Carrier);
            Assert.Less(Geo.DistSq(st.Relics[0].Pos, at), 2L * Geo.Tile * Geo.Tile, "dropped where it fell");
        }

        [Test]
        public void AHeroWalksToARelicNearItsPath()
        {
            var m = New();
            var st = m.State.HouseRules;
            var hero = Hero(m, 0);
            hero.Pos = new Vec2i(st.Relics[0].Pos.X - 6000, st.Relics[0].Pos.Y);
            Assert.IsTrue(StreamPlaces.Steer(m.State, m.Defs, m.State.Heroes[hero.HeroIndex], hero, out var to));
            Assert.AreEqual(st.Relics[0].Pos, to);
        }

        [Test]
        public void APreacherTurnsAnEnemySoldier()
        {
            var m = New();
            var at = Geo.TileCenter(new TilePos(m.State.Map.Width / 2, m.State.Map.Height / 2 + 6));
            int preacher = DefIndex.Unit(m.Defs, "preacher"), deputy = DefIndex.Unit(m.Defs, "deputy");
            m.State.Units.Add(new Unit { Id = 900000, Owner = 0, Def = preacher, Pos = at, Hp = 5000, MaxHp = 5000, Damage = 1, CooldownTicks = 10, Lane = 1 });
            var foe = new Unit { Id = 900001, Owner = 1, Def = deputy, Pos = new Vec2i(at.X + 2000, at.Y), Hp = 5000, MaxHp = 5000, Damage = 1, CooldownTicks = 10, Lane = 1 };
            m.State.Units.Add(foe);
            Run(m, m.Defs.houseRules.stream.places.convertEveryTicks + 1);
            Assert.AreEqual(0, foe.Owner, "on our side now");
            Assert.IsTrue(m.State.HouseRules.Events.Any(e => e.Kind == HouseRuleEventKind.Converted));
        }

        [Test]
        public void TheTrainBringsALoadOfSoldiersToTheTrailItIsSetTo()
        {
            var m = New();
            Rich(m);
            Put(m, 0, "sheriff");
            Put(m, 0, "range");
            Put(m, 0, "railstation");
            m.Enqueue(new SetTrainLane { Player = 0, Lane = 2 });
            m.Enqueue(new SetTrainLane { Player = 0, Lane = 7 });
            m.Tick();
            Assert.AreEqual(2, StreamPlaces.TrainLane(m.State, m.Defs, 0), "a trail there is none of is ignored");
            int last = m.State.NextEntityId;
            var r = m.Defs.houseRules.stream.places;
            for (int i = 0; i < r.trainEveryTicks + 5 && !m.State.HouseRules.Events.Any(e => e.Kind == HouseRuleEventKind.TrainIn); i++) m.Tick();
            var came = m.State.HouseRules.Events.Last(e => e.Kind == HouseRuleEventKind.TrainIn);
            Assert.AreEqual(r.trainSoldiers + 4, came.Gold, "its load, and four from the soldier building this Station touches (Troop Train)");
            Assert.AreEqual(2, came.Hero, "down the trail picked");
            var stop = StreamPlaces.Stop(m.State, m.Defs, 0, 2);
            var load = m.State.Units.Where(u => u.Owner == 0 && !u.IsHero && u.Id >= last && Geo.DistSq(u.Pos, stop) < 64L * Geo.Tile * Geo.Tile).ToList();
            Assert.GreaterOrEqual(load.Count, r.trainSoldiers, "they get off together at the front");
            Assert.AreEqual(2, load.Select(u => u.Def).Distinct().Count(), "a mix of the town's own kinds");
            var hall = Geo.TileCenter(m.State.Map.TownHalls[0]);
            Assert.Greater(Geo.DistSq(stop, hall), 30L * Geo.Tile * 30L * Geo.Tile, "far out from home");
        }

        [Test]
        public void AJailHoldsAHeroAndAPrisonBreakFreesIt()
        {
            var m = New();
            Rich(m);
            var jail = Put(m, 0, "jail");
            var foe = Hero(m, 1);
            var h = m.State.Heroes[foe.HeroIndex];
            foe.Pos = Geo.TileCenter(new TilePos(jail.Origin.X - 6, jail.Origin.Y - 6));
            foe.Hp = 0;
            m.Tick();
            Assert.IsTrue(StreamPlaces.InJail(m.State, h));
            Assert.Greater(h.RespawnTicks, HeroSystem.RespawnTicksFor(m.Defs, h.Level) * 3 / 2, "it waits about twice as long");
            int hp = jail.Hp;
            var friend = Hero(m, 1, 1);
            friend.Pos = Geo.TileCenter(new TilePos(jail.Origin.X - 2, jail.Origin.Y));
            Run(m, 12);
            Assert.IsFalse(StreamPlaces.InJail(m.State, h), "broken out");
            Assert.AreNotEqual(0, h.UnitId, "back at once");
            Assert.Less(jail.Hp, hp, "the Jail takes the damage");
            Assert.IsTrue(m.State.HouseRules.Events.Any(e => e.Kind == HouseRuleEventKind.PrisonBreak));
        }

        [Test]
        public void AHeroFallingOutsideTheTownIsNotHeld()
        {
            var m = New();
            Rich(m);
            Put(m, 0, "jail");
            var foe = Hero(m, 1);
            foe.Hp = 0; // at home, far from the Jail
            m.Tick();
            Assert.IsFalse(StreamPlaces.InJail(m.State, m.State.Heroes[foe.HeroIndex]));
        }

        [Test]
        public void TheBotBuildsAndUsesTheNewBuildings()
        {
            var defs = TestWorld.LoadDefs();
            defs.houseRules.stream.structurePercent = 60; // a long match, so the late buildings get used by both towns (60 since the computer keeps its people at work: at 150 it won before the other town had its Monastery)
            var s = new MatchSession(MapLayout.Badlands, 3, 5, 0, defs, houseRules: "stream") { BotPlaysHuman = true }; // seed 3 is a long match (about 18000 ticks); seed 5 ends before 10000, sometimes before the Jail stands
            for (int i = 0; i < 20000 && s.Match.State.Winner == Winner.None; i++) s.Step(); // up to 33 minutes: the order grew (Generator, Farm, Windmill)
            var st = s.Match.State;
            var d = s.Match.Defs;
            for (int p = 0; p < 2; p++)
                foreach (var id in new[] { "university", "monastery", "jail" })
                    Assert.IsTrue(st.Buildings.Any(b => b.Owner == p && d.buildings[b.Def].id == id), "town " + p + " builds the " + id + " (tick " + st.Tick + ")");
            System.Console.WriteLine("tick " + st.Tick + " relics: " + string.Join(" | ", st.HouseRules.Relics.Select(r => r.Carrier + "/" + r.Home + "/" + r.Owner + " at " + r.Pos.X / 1000 + "," + r.Pos.Y / 1000)));
            System.Console.WriteLine("events: " + string.Join(",", st.HouseRules.Events.GroupBy(e => e.Kind).Select(g => g.Key + "=" + g.Count())));
            System.Console.WriteLine("buildings: " + string.Join(",", st.Buildings.Where(b => b.Owner < 2).GroupBy(b => b.Owner + ":" + d.buildings[b.Def].id).Select(g => g.Key + "x" + g.Count())));
            Assert.IsTrue(st.HouseRules.Events.Any(e => e.Kind == HouseRuleEventKind.RelicHome) || st.HouseRules.Relics.Any(r => r.Home != 0), "heroes bring relics home");
            var list = d.houseRules.stream.upgrades;
            Assert.IsTrue(Enumerable.Range(0, list.Count).Any(i => list[i].building == "university" && (StreamUpgrades.Done(st, 0, i) || StreamUpgrades.Done(st, 1, i))), "University upgrades bought");
        }
    }
}
