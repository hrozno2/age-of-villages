using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>The core game's shared buildings, the Railroad Station, the Preacher and the upgrades of the towers and the town wall.</summary>
    public class StreamPlacesTests
    {
        static Match New(int seed = 1)
        {
            return new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.Badlands, seed), Seed = seed, TeamSize = 5, HouseRules = "stream" }, TestWorld.LoadDefs());
        }

        static void Run(Match m, int ticks) { for (int i = 0; i < ticks; i++) m.Tick(); }

        static void Rich(Match m) { foreach (var p in m.State.Players) { p.Wood = p.Stone = p.Gold = p.Food = 5000000; } m.State.Tech.Players[0].HallTier = m.State.Tech.Players[1].HallTier = 3; }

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

        // What every people builds: the list of 25 December 2026, then stone with its Quarry, the four camps' helpers and the Generator; the Glacians have no Stable, the Elves have their Grove.
        static readonly string[] Shared = { "house", "saloon", "market", "homestead", "lumbercamp", "mine", "depot", "sheriff", "range", "stable", "teslaworkshop", "smithy", "bathhouse", "livery", "powderhouse", "watchtower", "quarry", "windmill", "timbermill", "oremill", "stonecutter", "generator" };

        [Test]
        public void EveryPeopleHasTheSharedBuildingsAndItsStylesOwn([Values("human", "orc", "elf", "glacian", "ancient_elf", "hag")] string race)
        {
            var m = StreamPeoplesKit.New(race);
            var plain = new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.Badlands, 1), Seed = 1, TeamSize = 5 }, TestWorld.LoadDefs());
            string[] Offered() { return m.Defs.buildings.Where((b, i) => Stream.Offered(m.State, m.Defs, i, 0)).Select(b => b.id).ToArray(); }
            var shared = Shared.Where(id => race != "glacian" || id != "stable").Concat(race == "elf" ? new[] { "grove" } : new string[0]).ToList();
            CollectionAssert.AreEquivalent(shared, Offered(), "before a play style is picked");
            foreach (var style in BuildBoard.Rules(m.Defs).builds.Where(b => (string.IsNullOrEmpty(b.race) ? "human" : b.race) == race))
            {
                m = StreamPeoplesKit.New(race);
                StreamPeoplesKit.Pick(m, style.id);
                CollectionAssert.AreEquivalent(shared.Concat(style.buildings), Offered(), style.name);
                Assert.AreEqual(style.id == "ironhorse", Offered().Contains("railstation"), "the Railroad Station is Big Guns' alone");
            }
            Assert.AreEqual(-1, DefIndex.Building(plain.Defs, "railstation"), "the normal game has none");
        }

        [Test]
        public void ATownHasOneRailroadStation()
        {
            var m = New();
            Rich(m);
            int station = DefIndex.Building(m.Defs, "railstation");
            Assert.AreNotEqual(PlacementResult.Ok, FirstAnswer(m, station), "not without Big Guns");
            BigGuns(m);
            Put(m, 0, "railstation");
            Assert.IsTrue(Stream.AtCap(m.State, m.Defs, 0, station));
            Assert.IsFalse(Stream.AtCap(m.State, m.Defs, 1, station));
        }

        // Ok when some tile round the hall takes the building.
        static PlacementResult FirstAnswer(Match m, int def)
        {
            var hall = m.State.Map.TownHalls[0]; var last = PlacementResult.Ok;
            for (int y = -14; y <= 14; y++)
                for (int x = -14; x <= 14; x++)
                    if ((last = Placement.Validate(m.State, m.Defs, 0, def, new TilePos(hall.X + x, hall.Y + y))) == PlacementResult.Ok) return last;
            return last;
        }

        static void BigGuns(Match m) { m.Enqueue(new PickBuild { Player = 0, Build = m.Defs.houseRules.stream.board.builds.FindIndex(b => b.id == "ironhorse") }); m.Tick(); }

        [Test]
        public void AHomesteadGrowsMoreFoodWithEveryLevel()
        {
            var m = New();
            Rich(m);
            var home = Put(m, 0, "homestead");
            home.Workers = m.Defs.buildings[home.Def].workers;
            long one = Gathering.PerMinute(m.State, m.Defs, home);
            var tech = new BuildingTech { BuildingId = home.Id, Level = 2 };
            m.State.Tech.Buildings.Add(tech);
            Assert.AreEqual(one * 7 / 6, Gathering.PerMinute(m.State, m.Defs, home), one / 100, "a level adds as much as at any other camp; the Windmill is a building of its own again");
            tech.Level = 3;
            Assert.AreEqual(one * 4 / 3, Gathering.PerMinute(m.State, m.Defs, home), one / 100);
        }

        [Test]
        public void TheSmithyMakesFightersAndMagicSoldiersStronger()
        {
            var m = New();
            Rich(m);
            Put(m, 0, "smithy");
            Assert.AreEqual(15, StreamKinds.SchoolPercent(m.State, m.Defs, 0, "body"));
            Assert.AreEqual(15, StreamKinds.SchoolPercent(m.State, m.Defs, 0, "magic"));
            Assert.AreEqual(0, StreamKinds.SchoolPercent(m.State, m.Defs, 0, "help"), "the helpers have the Church");
        }

        // A match saved before the cut (state 9f1a3cf8): player 0 had every kind that is gone, an upgrade under way, a relic at home and one on a hero.
        [Test]
        public void ASaveFromTheTimeOfTwentySixKindsLoadsAndPlaysOn()
        {
            var save = SaveFile.Parse(System.IO.File.ReadAllText("Assets/Game/Sim.Tests/Fixtures/town-of-26-kinds.sav"));
            var session = SaveFile.Load(save, TestWorld.LoadDefs(), out string error);
            Assert.IsNotNull(session, error + " " + save.LoadReason);
            var s = session.Match.State; var d = session.Match.Defs;
            Assert.AreEqual(save.Tick, s.Tick);
            var town = s.Buildings.Where(b => b.Owner == 0).Select(b => d.buildings[b.Def].id).ToList();
            foreach (var id in new[] { "homestead", "teslaworkshop", "smithy", "watchtower", "railstation" }) CollectionAssert.Contains(town, id);
            foreach (var id in new[] { "farm", "windmill", "generator", "apothecary", "clocktower" }) CollectionAssert.Contains(town, id, "it stands on, though nobody can build another");
            Assert.AreEqual(1, s.HouseRules.Researching.Count, "the upgrade goes on without the University");
            Assert.AreEqual("gunnery1", d.houseRules.stream.upgrades[s.HouseRules.Researching[0].Upgrade].id);
            int left = s.HouseRules.Researching[0].Ticks;
            for (int i = 0; i < left + 600; i++) session.Step();
            Assert.IsTrue(StreamUpgrades.Done(s, 0, 0));
            StreamPeoplesKit.SavesAndPlaysOn(session);
        }

        [Test]
        public void ABotOfEveryPlayStyleEndsItsMatchAndBuildsOnlyWhatItMay([Values("ironhorse", "openrange", "medicineshow", "brawlpit", "scrapyard", "wildhunt", "heartwood", "longshot", "windriders", "deeproad", "frozenwall", "longwinter", "stormspire", "brightgrid", "walkinglight", "blackkettle", "crookedcourt", "nightmarket")] string id)
        {
            var defs = TestWorld.LoadDefs();
            int pick = defs.houseRules.stream.board.builds.FindIndex(b => b.id == id);
            var style = defs.houseRules.stream.board.builds[pick];
            string race = string.IsNullOrEmpty(style.race) ? "human" : style.race;
            var q = new MatchSession(MapLayout.Badlands, 5, 5, 0, defs, houseRules: Stream.Id, races: new[] { race, race }) { BotPlaysHuman = true };
            q.Match.Enqueue(new PickBuild { Player = 0, Build = pick });
            var s = q.Match.State; var d = q.Match.Defs;
            var branches = style.town.Concat(style.boomtown).Where(o => o.buildings != null).SelectMany(o => o.buildings); // Leaf Sails opens the Sky Dock
            var may = Shared.Where(x => race != "glacian" || x != "stable").Concat(style.buildings).Concat(branches).Concat(race == "elf" ? new[] { "grove" } : new string[0]).ToList();
            var built = new System.Collections.Generic.HashSet<string>();
            while (s.Winner == Winner.None && s.Tick < 75 * 600) // there is no time limit; the longest of the eighteen ends at 63:28
            {
                q.Step();
                if (s.Tick % 100 == 0) foreach (var b in s.Buildings) if (b.Owner == 0 && b.PaidWood + b.PaidGold > 0) built.Add(d.buildings[b.Def].id);
            }
            TestContext.WriteLine(id + ": " + s.Winner + " at tick " + s.Tick + ", built " + string.Join(" ", built));
            Assert.AreEqual(pick, BuildBoard.BuildOf(s, 0));
            CollectionAssert.IsSubsetOf(built, may);
            if (id != "stormspire") Assert.IsTrue(style.buildings.Any(built.Contains), "it builds something of its own"); // Lightning Soldiers have the Sky Dock alone, for Town Hall level 3; this match ends in minute 14
            Assert.AreNotEqual(Winner.None, s.Winner, "it comes to an end");
        }

        [Test]
        public void UpgradesMakeTowersAndTheWallStronger()
        {
            var m = New();
            Rich(m);
            var tower = Put(m, 0, "watchtower");
            var foe = Hero(m, 1);
            int before = TownTech.TowerDamage(m.State, m.Defs, tower, foe);
            var list = m.Defs.houseRules.stream.upgrades;
            foreach (var id in new[] { "gunnery1", "spyglasses", "braces" })
            {
                int k = list.FindIndex(u => u.id == id);
                m.Enqueue(new BuyUpgrade { Player = 0, Upgrade = k });
                Run(m, list[k].ticks + 2);
                Assert.IsTrue(StreamUpgrades.Done(m.State, 0, k), id);
            }
            Assert.Greater(TownTech.TowerDamage(m.State, m.Defs, tower, foe), before, "towers hit harder");
            Assert.AreEqual(m.Defs.buildings[tower.Def].towerRange * 15 / 100, StreamPlaces.TowerRangeBonus(m.State, m.Defs, tower));
            Assert.AreEqual(100, StreamPlaces.Taken(m.State, m.Defs, tower, 130), "30% more health: 130 damage does what 100 did");
            Assert.AreEqual(130, StreamPlaces.Taken(m.State, m.Defs, m.State.Buildings.First(b => b.Owner == 0 && m.Defs.buildings[b.Def].id == "townhall"), 130), "only towers");
            var enemyTower = m.State.Buildings.First(b => b.Owner == 1 && m.Defs.buildings[b.Def].towerDamage > 0);
            Assert.AreEqual(0, StreamPlaces.TowerRangeBonus(m.State, m.Defs, enemyTower), "only the town's own");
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
            BigGuns(m);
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
    }
}
