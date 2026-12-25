using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>The core game's soldier stream: a steady flow from each building, down the trail it is set to, the first building free.</summary>
    public class StreamTests
    {
        static Match New(bool stream = true, int seed = 1)
        {
            return new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.Badlands, seed), Seed = seed, TeamSize = 5, HouseRules = stream ? "stream" : null }, TestWorld.LoadDefs());
        }

        static void Run(Match m, int ticks) { for (int i = 0; i < ticks; i++) m.Tick(); }

        [Test] public void AMatchHasNoTimeLimit()
        {
            var m = New();
            m.Defs.lane.sundownTicks = 100;
            Run(m, 150);
            Assert.AreEqual(Winner.None, m.State.Winner);
        }

        static void Rich(Match m) { foreach (var p in m.State.Players) { p.Wood = p.Stone = p.Gold = p.Food = 5000000; } }

        // Places the building at the first tile round the hall that takes it, and finishes and staffs it.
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
                        var b = m.State.Buildings.Last(x => x.Owner == player && x.Def == def);
                        b.BuildProgress = m.Defs.buildings[def].buildTicks;
                        return b;
                    }
            Assert.Fail("no room for " + id);
            return null;
        }

        static int Count(Match m, int player, int lane = -1) { return m.State.Units.Count(u => u.Owner == player && !u.IsHero && (lane < 0 || u.Lane == lane)); }

        [Test]
        public void ABuildingSendsASoldierEveryThreeSecondsForNothing()
        {
            var m = New();
            var b = Put(m, 0, "sheriff");
            for (int i = 0; i < 600 && Count(m, 0) == 0; i++) m.Tick();
            Assert.AreEqual(1, Count(m, 0), "the first soldier");
            Assert.IsTrue(b.Complete);
            Run(m, 3 * m.Defs.houseRules.stream.everyTicks);
            Assert.AreEqual(4, Count(m, 0), "one more every everyTicks");
            Assert.AreEqual(0, Count(m, 1), "the other town has no soldier building");
        }

        [Test]
        public void OnlyTheFirstSoldierBuildingIsFree()
        {
            var m = New();
            var p = m.State.Players[0];
            int def = DefIndex.Building(m.Defs, "sheriff");
            FactionSystem.BuildingCost(m.State, m.Defs, 0, def, out int wood, out int gold);
            Assert.AreEqual(0, wood + gold);
            Put(m, 0, "sheriff");
            FactionSystem.BuildingCost(m.State, m.Defs, 0, def, out wood, out gold);
            Assert.AreEqual(m.Defs.buildings[def].costWood * 150 / 100, wood, "the second one pays, and half again");
            Assert.AreEqual(m.Defs.buildings[def].costGold * 150 / 100, gold);
            Demolition.DemolishRefund(m.State, m.Defs, m.State.Buildings.Last(x => x.Def == def), out wood, out gold, out _);
            Assert.AreEqual(0, wood + gold, "what cost nothing gives nothing back");
            Assert.AreEqual(0, m.State.HouseRules.FreeBuilding[1], "the other town still has its own");
        }

        [Test]
        public void ABuildingSendsDownTheTrailItIsSetTo()
        {
            var m = New();
            var b = Put(m, 0, "sheriff");
            Assert.AreEqual(1, Stream.LaneOf(m.State, b.Id), "the middle trail first");
            m.Enqueue(new SetBuildingLane { Player = 1, BuildingId = b.Id, Lane = 0 });
            m.Enqueue(new SetBuildingLane { Player = 0, BuildingId = b.Id, Lane = 9 });
            m.Tick();
            Assert.AreEqual(1, Stream.LaneOf(m.State, b.Id), "not for the other town, and not to a trail there is none of");
            m.Enqueue(new SetBuildingLane { Player = 0, BuildingId = b.Id, Lane = 2 });
            Run(m, 300);
            Assert.Greater(Count(m, 0, 2), 2);
            Assert.AreEqual(Count(m, 0), Count(m, 0, 2));
        }

        [Test]
        public void AHigherLevelSendsStrongerSoldiers()
        {
            var m = New();
            var b = Put(m, 0, "sheriff");
            Run(m, 200);
            var plain = m.State.Units.Last(u => u.Owner == 0 && !u.IsHero);
            m.State.Tech.Buildings.Add(new BuildingTech { BuildingId = b.Id, Level = 3 });
            Run(m, 40);
            var better = m.State.Units.Last(u => u.Owner == 0 && !u.IsHero);
            Assert.AreEqual(plain.MaxHp * 180 / 100, better.MaxHp, 1);
            Assert.AreEqual(plain.Damage * 180 / 100, better.Damage, 1);
        }

        [Test]
        public void ABuildingCanSplitItsSoldiersOverAllTrails()
        {
            var m = New();
            var b = Put(m, 0, "sheriff");
            m.Enqueue(new SetBuildingLane { Player = 0, BuildingId = b.Id, Lane = 3 });
            Run(m, 340);
            var each = new[] { Count(m, 0, 0), Count(m, 0, 1), Count(m, 0, 2) };
            Assert.Greater(each.Min(), 1);
            Assert.LessOrEqual(each.Max() - each.Min(), 1, "one after the other");
        }

        [Test]
        public void EverythingGoesDownOneTrailForAWhileAndThenBack()
        {
            var m = New();
            Rich(m);
            Put(m, 0, "sheriff"); Put(m, 0, "sheriff"); Put(m, 0, "sheriff");
            CollectionAssert.AreEquivalent(new[] { 0, 1, 2 }, m.State.HouseRules.Posts.Select(p => p.Lane), "three buildings, three trails");
            m.Enqueue(new SendAll { Player = 0, Lane = 0 });
            m.Tick();
            int last = m.State.Units.Count == 0 ? 0 : m.State.Units.Max(u => u.Id);
            Run(m, m.Defs.houseRules.stream.allTicks - 5);
            var sent = m.State.Units.Where(u => u.Owner == 0 && !u.IsHero && u.Id > last).ToList();
            Assert.IsNotEmpty(sent);
            Assert.IsTrue(sent.All(u => u.Lane == 0));
            m.Enqueue(new SendAll { Player = 0, Lane = 2 });
            Run(m, 10);
            Assert.AreEqual(0, m.State.HouseRules.AllTicks[0], "not again before the wait is over");
            Run(m, 60);
            Assert.Greater(m.State.Units.Where(u => u.Owner == 0 && !u.IsHero).Select(u => u.Lane).Distinct().Count(), 1, "back to their own trails");
        }

        [Test]
        public void AFallenTowerCountsOnItsOwnTrailForTheOtherSide()
        {
            var m = New();
            Assert.AreEqual(0, Stream.FallenTowers(m.State, m.Defs, 0, 1));
            m.State.Buildings.First(b => b.Owner == 1 && b.Lane == 1 && m.Defs.buildings[b.Def].laneTier == 1).Hp = 0;
            m.Tick();
            Assert.AreEqual(1, Stream.FallenTowers(m.State, m.Defs, 0, 1));
            Assert.AreEqual(0, Stream.FallenTowers(m.State, m.Defs, 0, 0), "not on the other trails");
            Assert.AreEqual(0, Stream.FallenTowers(m.State, m.Defs, 1, 1), "not for the side that lost it");
        }

        // The trail's tower of this side: 1 the one next to its town, 2 the outer one, told apart by the way to its own hall.
        static Building Tower(Match m, int player, int lane, int place)
        {
            var home = Geo.TileCenter(m.State.Map.TownHalls[player]);
            return m.State.Buildings.Where(b => b.Owner == player && b.Lane == lane && (m.Defs.buildings[b.Def].id == "outertower" || m.Defs.buildings[b.Def].id == "innertower"))
                .OrderBy(b => Geo.DistSq(Geo.TileCenter(b.Origin), home)).ElementAt(place - 1);
        }

        static void Fell(Match m, int player, int lane, int place) { Tower(m, player, lane, place).Hp = 0; }

        // Which own tower the trail starts from, as Tower counts them; 0 for the town.
        static int Start(Match m, int player, int lane)
        {
            var at = Stream.StartTower(m.State, m.Defs, player, lane);
            return at == null ? 0 : at == Tower(m, player, lane, 1) ? 1 : 2;
        }

        [TestCase(0), TestCase(1)]
        public void EachEnemyTowerDownMovesTheStartOneOwnTowerForward(int me)
        {
            var m = New();
            int foe = 1 - me;
            Building first = Tower(m, me, 1, 1), second = Tower(m, me, 1, 2);
            Assert.AreEqual(0, Start(m, me, 1), "every tower stands: the town");
            Fell(m, foe, 1, 2);
            Assert.AreEqual(1, Start(m, me, 1), "one down: the own first tower");
            Assert.AreEqual(0, Start(m, me, 0), "not on the other trails");
            Assert.AreEqual(0, Start(m, foe, 1), "not for the town that lost it");
            first.Hp = 0;
            Assert.AreEqual(0, Start(m, me, 1), "the first tower lies in ruins: the town, not the outer one");
            Fell(m, foe, 1, 1);
            Assert.AreEqual(2, Start(m, me, 1), "both down: the own outer tower");
            first.Hp = 1000; second.Hp = 0;
            Assert.AreEqual(1, Start(m, me, 1), "the outer one lies in ruins: the next behind it");
            first.Hp = 0;
            Assert.AreEqual(0, Start(m, me, 1), "none left: the town");
        }

        [TestCase(0), TestCase(1)]
        public void SoldiersComeUpBesideTheTowerTheyStartFromAndFallBackWhenItFalls(int me)
        {
            var m = New();
            var home = Put(m, me, "sheriff");
            m.Enqueue(new SetBuildingLane { Player = me, BuildingId = home.Id, Lane = 1 });
            Building first = Tower(m, me, 1, 1), second = Tower(m, me, 1, 2);
            Assert.Less(Far(m, me, home.Origin), 4, "out of the building's own door");
            Fell(m, 1 - me, 1, 2); Fell(m, 1 - me, 1, 1);
            Assert.Less(Far(m, me, second.Origin), 4, "beside the outer tower");
            var taken = new System.Collections.Generic.List<TilePos>();
            for (int i = 0; i < 12; i++)
            {
                var u = Stream.Field(m.State, m.Defs, home, 1, DefIndex.Unit(m.Defs, "deputy"), null, taken);
                var at = taken[i];
                Assert.IsTrue(Placement.Walkable(m.State, at.X, at.Y), "outside the tower");
                Assert.AreEqual(Geo.TileCenter(at), u.Pos);
                Assert.LessOrEqual(Geo.DistSq(u.Pos, Geo.TileCenter(second.Origin)), 25L * Geo.Tile * Geo.Tile, "near it, twelve at once");
            }
            Assert.AreEqual(12, taken.Distinct().Count(), "each on a tile of its own");
            second.Hp = 0;
            Assert.Less(Far(m, me, first.Origin), 4, "the outer tower fell: beside the first");
            first.Hp = 0;
            Assert.Less(Far(m, me, home.Origin), 4, "both fell: out of the building's own door again");
        }

        [Test]
        public void OnEveryMapTheTowerWithTheHigherTierStandsNearerItsTown()
        {
            foreach (MapLayout layout in System.Enum.GetValues(typeof(MapLayout)))
            {
                var map = layout == MapLayout.BlackSpire ? BlackSpire.Create(1) : MapGenerator.Create(layout, 1);
                foreach (var inner in map.LaneTowers.Where(t => t.Tier == 2))
                {
                    var outer = map.LaneTowers.Single(t => t.Tier == 1 && t.Owner == inner.Owner && t.Lane == inner.Lane);
                    var home = Geo.TileCenter(map.TownHalls[inner.Owner]);
                    Assert.Less(Geo.DistSq(Geo.TileCenter(inner.Origin), home), Geo.DistSq(Geo.TileCenter(outer.Origin), home), layout + " trail " + inner.Lane + " seat " + inner.Owner);
                }
            }
        }

        [Test]
        public void ATrailWithFewerTowersStartsAtTheOnesItHas()
        {
            var map = MapGenerator.Create(MapLayout.Badlands, 1);
            map.LaneTowers = map.LaneTowers.Where(t => !(t.Lane == 0 && t.Owner == 0 && t.Tier == 2) && !(t.Lane == 1 && t.Owner == 0) && !(t.Lane == 2 && t.Owner == 1)).ToArray();
            var m = new Match(new MatchSetup { Map = map, Seed = 1, TeamSize = 5, HouseRules = "stream" }, TestWorld.LoadDefs());
            Fell(m, 1, 0, 2);
            Assert.AreEqual(Tower(m, 0, 0, 1), Stream.StartTower(m.State, m.Defs, 0, 0), "a single own tower is the first one");
            Fell(m, 1, 0, 1);
            Assert.AreEqual(Tower(m, 0, 0, 1), Stream.StartTower(m.State, m.Defs, 0, 0), "and there is none farther on");
            Fell(m, 1, 1, 1); Fell(m, 1, 1, 2);
            Assert.IsNull(Stream.StartTower(m.State, m.Defs, 0, 1), "no own tower on the trail: the town");
            Assert.IsNull(Stream.StartTower(m.State, m.Defs, 0, 2), "the enemy never had one there: nothing was broken");
        }

        [Test]
        public void InTheFinalBattleEveryTownStartsFartherForwardOnItsOwnTrailOnly()
        {
            var m = new Match(new MatchSetup { Map = BlackSpire.Create(1), Seed = 1, TeamSize = 5, HouseRules = "stream" }, TestWorld.LoadDefs());
            var lanes = m.State.Map.Lanes;
            int ally = lanes[0].A, city = lanes[0].B;
            Fell(m, city, 0, 2);
            Assert.AreEqual(1, Start(m, ally, 0), "the town at the end of this trail");
            Assert.IsNull(Stream.StartTower(m.State, m.Defs, lanes[1].A, 0), "not its ally, who has no tower here");
            Assert.AreEqual(0, Start(m, lanes[1].A, 1));
            Fell(m, ally, 0, 2); Fell(m, ally, 0, 1);
            Assert.AreEqual(2, Start(m, city, 0), "the city goes by the same rule");
            Assert.AreEqual(0, Start(m, city, 1));
        }

        // Tiles from the place to where the player's next soldier comes out.
        static int Far(Match m, int player, TilePos from)
        {
            int last = m.State.NextEntityId;
            Unit next = null;
            for (int i = 0; i < 900 && next == null; i++) { m.Tick(); next = m.State.Units.Find(u => u.Id >= last && u.Owner == player && !u.IsHero); }
            Assert.IsNotNull(next);
            return (int)System.Math.Sqrt(Geo.DistSq(next.Pos, Geo.TileCenter(from))) / Geo.Tile;
        }

        [Test]
        public void BothCornersBuildAndSendAlike()
        {
            // A minute of the same orders for both towns, the far one's turned round the middle of the map; one every 7 ticks, so
            // that the builders look for their way again wherever they are.
            var m = New();
            Rich(m);
            var s = m.State;
            int edge = s.Map.Width * Geo.Tile, soldiers = 0;
            var ids = new[] { "sheriff", "house", "house", "saloon", "house", "house", "house", "house" };
            for (int i = 0; i < 600; i++)
            {
                if (i % 7 == 0 && i / 7 < ids.Length)
                {
                    int def = DefIndex.Building(m.Defs, ids[i / 7]);
                    var b = m.Defs.buildings[def];
                    var hall = s.Map.TownHalls[0];
                    var at = (from y in Enumerable.Range(hall.Y - 8, 12) from x in Enumerable.Range(hall.X - 8, 12) select new TilePos(x, y)).First(t => Placement.Validate(s, m.Defs, 0, def, t) == PlacementResult.Ok);
                    m.Enqueue(new PlaceBuilding { Player = 0, Def = def, Origin = at });
                    m.Enqueue(new PlaceBuilding { Player = 1, Def = def, Origin = new TilePos(s.Map.Width - b.width - at.X, s.Map.Height - b.height - at.Y) });
                }
                int last = s.NextEntityId;
                m.Tick();
                Assert.AreEqual((s.Builders[0].Pos.X, s.Builders[0].Pos.Y), (edge - s.Builders[1].Pos.X, edge - s.Builders[1].Pos.Y), "the builders at tick " + s.Tick);
                var ours = s.Units.Find(u => u.Id >= last && u.Owner == 0 && !u.IsHero);
                var theirs = s.Units.Find(u => u.Id >= last && u.Owner == 1 && !u.IsHero);
                Assert.AreEqual(ours == null, theirs == null, "a soldier each at tick " + s.Tick);
                if (ours == null) continue;
                Assert.AreEqual((ours.Pos.X, ours.Pos.Y), (edge - theirs.Pos.X, edge - theirs.Pos.Y), "where they come out");
                soldiers++;
            }
            Assert.Greater(soldiers, 3);
        }

        [Test]
        public void WhichTownsUnitsMoveFirstChangesNothing()
        {
            Assert.AreEqual(ThreeMinutes(false), ThreeMinutes(true));
        }

        // Where everyone stands after three minutes of two computers, with either town's units first in the list all along.
        static string ThreeMinutes(bool theirsFirst)
        {
            var m = New();
            var s = m.State;
            var bots = new[] { new BotController(1, 1), new BotController(0, 1) };
            var orders = new System.Collections.Generic.List<Command>();
            while (s.Tick < 1800)
            {
                orders.Clear();
                if (s.Tick % MatchSession.BotThinkInterval == 0) foreach (var bot in bots) bot.Think(m, orders);
                foreach (var c in orders) m.Enqueue(c);
                if (theirsFirst) s.Units.Sort((a, b) => a.Owner != b.Owner ? b.Owner.CompareTo(a.Owner) : a.Id.CompareTo(b.Id));
                m.Tick();
            }
            return string.Join("\n", s.Units.OrderBy(u => u.Id).Select(u => u.Owner + " " + u.Id + " at " + u.Pos.X + "," + u.Pos.Y + " health " + u.Hp));
        }

        [Test]
        public void OnTwoTrailsTwoHeroesHoldEachAndOneRoams()
        {
            var d = TestWorld.LoadDefs();
            foreach (var squad in d.houseRules.stream.squads)
            {
                var m = new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.BitterFlats, 1), Seed = 1, TeamSize = 5, HouseRules = "stream", Comps = new[] { squad.id, squad.id } }, d);
                for (int p = 0; p < 2; p++)
                {
                    var hold = m.State.Heroes.Where(h => h.Owner == p && !TeamSystem.Of(m.State, h).Roams).ToList();
                    Assert.AreEqual(2, hold.Count(h => h.Lane == 0), squad.id);
                    Assert.AreEqual(2, hold.Count(h => h.Lane == 1), squad.id);
                }
            }
        }

        [Test]
        public void SoldiersFillTheTrailInsteadOfWalkingInFile()
        {
            var m = New();
            var b = Put(m, 0, "sheriff");
            m.Enqueue(new SetBuildingLane { Player = 0, BuildingId = b.Id, Lane = 0 });
            Run(m, 700);
            int half = m.State.Map.Height / 2;
            var x = m.State.Units.Where(u => u.Owner == 0 && !u.IsHero && u.TargetEntityId == 0 && System.Math.Abs(u.Pos.Y / 1000 - half) < 22).Select(u => u.Pos.X).ToList();
            Assert.Greater(x.Count, 5);
            Assert.Greater(x.Max() - x.Min(), 1500, "across the trail");
            Assert.Less(x.Max() - x.Min(), 5000, "and on it");
        }

        [Test]
        public void GunWagonsGoRoundAHouseThatStandsOnTheirTrail()
        {
            // A new player's town, 24 Dec: her house at 21,13 beside the mine held up to seven gun wagons for two minutes.
            var m = New();
            Rich(m);
            m.Enqueue(new PickBuild { Player = 0, Build = 0 }); // Big Guns
            foreach (var (id, x, y) in new[] { ("gunworks", 3, 13), ("mine", 19, 15), ("house", 21, 13) })
            {
                m.Enqueue(new PlaceBuilding { Player = 0, Def = DefIndex.Building(m.Defs, id), Origin = new TilePos(x, y) });
                m.Tick();
                Assert.IsTrue(m.State.Buildings.Exists(b => b.Origin.X == x && b.Origin.Y == y), id + " may stand there");
            }
            m.Enqueue(new SetBuildingLane { Player = 0, BuildingId = m.State.HouseRules.Posts[0].Building, Lane = 2 });
            Run(m, 1200);
            var wagons = m.State.Units.Where(u => u.Owner == 0 && !u.IsHero).ToList();
            Assert.GreaterOrEqual(wagons.Count, 4, "all her Gun Works sends");
            Run(m, 400); // the walk from the door to behind the house is 23 tiles, 250 ticks for a wagon
            Assert.IsEmpty(wagons.Where(u => u.Hp > 0 && u.Pos.X < 23000).Select(u => u.Id + " at " + u.Pos.X + "," + u.Pos.Y), "still before the house");
        }

        [Test]
        public void SoldiersWalkOffTheSiteOfAHousePlacedOnThem()
        {
            var m = New();
            Rich(m);
            var b = Put(m, 0, "sheriff");
            var wagons = Enumerable.Range(0, 5).Select(i => Stream.Field(m.State, m.Defs, b, 2, DefIndex.Unit(m.Defs, "gatlingwagon"))).ToList(); // one for each place across the trail
            for (int i = 0; i < 5; i++) wagons[i].Pos = new Vec2i(20200 + 400 * i, 13900);
            m.Enqueue(new PlaceBuilding { Player = 0, Def = DefIndex.Building(m.Defs, "house"), Origin = new TilePos(20, 13) });
            m.Tick();
            Assert.AreNotEqual(0, m.State.Occupancy.BuildingAt(new TilePos(20, 13)), "the house may stand there");
            Run(m, 30);
            Assert.IsEmpty(wagons.Where(u => m.State.Occupancy.BuildingAt(new TilePos(u.Pos.X / 1000, u.Pos.Y / 1000)) != 0).Select(u => u.Id + " at " + u.Pos.X + "," + u.Pos.Y), "still on the site");
        }

        [Test]
        public void ASaveOfACoreGamePlaysOnTheSame()
        {
            var s = new MatchSession(MapLayout.Badlands, 5, 5, 0, TestWorld.LoadDefs(), houseRules: "stream") { BotPlaysHuman = true };
            for (int i = 0; i < 2500; i++) s.Step();
            Assert.IsNotEmpty(s.Match.State.HouseRules.Posts);
            var file = SaveFile.Parse(SaveFile.From(s).Write());
            var notes = new System.Collections.Generic.List<string>();
            var back = SaveFile.Load(file, TestWorld.LoadDefs(), null, out string error, notes);
            Assert.IsNotNull(back, error + " NOTES " + string.Join("; ", notes));
            Assert.AreEqual("Snapshot", file.LoadedBy.ToString(), string.Join("; ", notes));
            Assert.AreEqual(s.Match.Checksum(), back.Match.Checksum());
        }

        // Each people sends the kinds of its own builds, and Humans the rest; a kind no building sends (a tamed beast) comes with an option.
        [TestCase("human")]
        [TestCase("orc")]
        [TestCase("elf")]
        public void EveryKindMarchesFromItsOwnBuilding(string race)
        {
            var d = TestWorld.LoadDefs();
            var m = new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.Badlands, 1), Seed = 1, TeamSize = 5, HouseRules = "stream", Races = new[] { race, "human" } }, d);
            var builds = d.houseRules.stream.board.builds;
            d.houseRules.stream.board = null; // every kind at once: no build board (see StreamBoardTests for what it holds back)
            m.State.Tech.Players[0].HallTier = 3;
            foreach (var b in d.buildings) b.requiresPower = false; // power is tested in StreamTrimTests
            int seen = 0;
            foreach (var k in d.houseRules.stream.kinds)
            {
                var b = d.buildings.Find(x => x.unlocksUnit == k.unit);
                if (b == null) continue;
                var peoples = builds.Where(x => x.buildings != null && x.buildings.Contains(b.id)).Select(x => string.IsNullOrEmpty(x.race) ? "human" : x.race).ToList();
                if (peoples.Count == 0 || peoples.Contains("human") ? race != "human" : peoples[0] != race) continue;
                seen++;
                Rich(m);
                m.State.Players[0].Population = 60;
                Put(m, 0, b.id);
                int unit = DefIndex.Unit(d, k.unit);
                for (int i = 0; i < 900 && !m.State.Units.Any(u => u.Owner == 0 && !u.IsHero && u.Def == unit); i++) m.Tick();
                Assert.IsTrue(m.State.Units.Any(u => u.Owner == 0 && !u.IsHero && u.Def == unit), k.unit + " comes out of the " + b.name);
            }
            Assert.Greater(seen, 0, race + " has kinds of its own");
        }

        [Test]
        public void TheNormalGameHasNoneOfTheCoreGamesBuildings()
        {
            var m = New(false);
            Assert.AreEqual(-1, DefIndex.Building(m.Defs, "church"));
            var core = New();
            foreach (var id in new[] { "outpost", "storehouse", "farm", "apothecary", "clocktower" })
                Assert.IsFalse(Stream.Offered(core.State, core.Defs, DefIndex.Building(core.Defs, id)), id);
            foreach (var id in new[] { "church", "quarry", "windmill", "generator", "saloon", "market", "depot", "bathhouse", "gunworks", "foundry" }) Assert.IsTrue(Stream.Offered(core.State, core.Defs, DefIndex.Building(core.Defs, id)), id);
        }

        [Test]
        public void AMedicMendsAndHurtsNobody()
        {
            var m = New();
            var hero = HeroSystem.HeroUnit(m.State, m.State.Heroes[0]);
            m.State.Units.Add(new Unit { Id = 900000, Owner = 0, Def = DefIndex.Unit(m.Defs, "medic"), Pos = hero.Pos, Hp = 50, MaxHp = 50, Damage = 12, CooldownTicks = 10 });
            m.State.Units.Add(new Unit { Id = 900001, Owner = 0, Def = 0, Pos = hero.Pos, Hp = 20, MaxHp = 90, Damage = 1, CooldownTicks = 10 });
            Run(m, 25);
            Assert.Greater(m.State.Units.First(u => u.Id == 900001).Hp, 40);
        }

        [Test]
        public void AHawkHouseKeepsTheFogOffItsTrailAndNoOther()
        {
            var m = New();
            Rich(m);
            m.Defs.houseRules.stream.board = null; // every kind at once
            m.State.Players[0].Population = 60;
            var house = Put(m, 0, "hawkhouse");
            m.Enqueue(new SetBuildingLane { Player = 0, BuildingId = house.Id, Lane = 0 });
            for (int i = 0; i < 600 && m.State.HouseRules.Hawks.Count == 0; i++) m.Tick();
            Run(m, 40);
            var sight = new Sight(UnityEngine.JsonUtility.FromJson<SightDefs>(System.IO.File.ReadAllText("Assets/Game/Data/Resources/sight.json")), m.Defs);
            var units = m.State.Units.ToList();
            m.State.Units.Clear(); // what the hawks see, not the soldiers and heroes
            Assert.IsTrue(sight.CanSee(m.State, 0, Middle(m, 0)), "its own trail");
            Assert.IsFalse(sight.CanSee(m.State, 0, Middle(m, 2)), "not another");
            Assert.IsFalse(sight.CanSee(m.State, 0, m.State.Map.TownHalls[1]), "nor the enemy's town");
            m.State.Units.AddRange(units.Where(u => u.IsHero)); // no hawker lives
            m.State.HouseRules.Posts.Find(p => p.Building == house.Id).Wait = 100000;
            Run(m, 400);
            Assert.IsNotEmpty(m.State.HouseRules.Hawks, "hawks need no food");
            house.Hp = 0;
            Run(m, 21);
            Assert.IsEmpty(m.State.HouseRules.Hawks, "they go with their house");
        }

        // Both towns' Hawk Houses on every trail of the maps the skirmish offers: each trail clear from the town's own land on, but for
        // the last tiles before the enemy's; the hawks equally far apart, and a second house on the trail adds none.
        [Test]
        public void HawksAreSpacedEvenlyAlongEveryTrail()
        {
            foreach (var layout in MapCatalog.Picker(TestWorld.LoadDefs()))
            {
                var m = new Match(new MatchSetup { Map = MapGenerator.Create(layout, 1), Seed = 1, TeamSize = 5, HouseRules = "stream" }, TestWorld.LoadDefs());
                var s = m.State; var r = m.Defs.houseRules.stream;
                Rich(m);
                r.board = null;
                for (int p = 0; p < 2; p++)
                {
                    s.Players[p].Population = 60;
                    foreach (var house in new[] { Put(m, p, "hawkhouse"), Put(m, p, "hawkhouse") })
                        m.Enqueue(new SetBuildingLane { Player = p, BuildingId = house.Id, Lane = s.Map.Lanes.Length });
                }
                Run(m, 400);
                for (int p = 0; p < 2; p++)
                {
                    var hawks = s.HouseRules.Hawks.Where(h => h.Owner == p).ToList();
                    int spots = 0;
                    foreach (var lane in s.Map.Lanes)
                    {
                        int last = -1, step = 0, fog = 0; // steps of a tenth of a tile along the trail
                        for (int i = 0; i + 1 < lane.Waypoints.Length; i++)
                        {
                            Vec2i a = Geo.TileCenter(lane.Waypoints[i]), b = Geo.TileCenter(lane.Waypoints[i + 1]);
                            long len = (long)System.Math.Sqrt(Geo.DistSq(a, b));
                            for (long k = 0; k < len; k += 100, step++)
                            {
                                var at = new Vec2i((int)(a.X + (b.X - a.X) * k / len), (int)(a.Y + (b.Y - a.Y) * k / len));
                                if (Defence.InZone(s, m.Defs, 0, at) || Defence.InZone(s, m.Defs, 1, at)) continue;
                                fog = hawks.Any(h => Geo.DistSq(h.Pos, at) <= (long)r.hawkSight * r.hawkSight) ? 0 : fog + 1;
                                Assert.LessOrEqual(fog, (r.hawkApart - r.hawkSight) / 100, layout + ": a gap in trail " + System.Array.IndexOf(s.Map.Lanes, lane));
                                if (!hawks.Any(h => Geo.DistSq(h.Pos, at) <= 60 * 60)) continue;
                                if (last >= 0 && step - last > 1) { Assert.AreEqual(r.hawkApart / 100, step - last, 3, layout + ": uneven"); }
                                if (last < 0 || step - last > 1) spots++;
                                last = step;
                            }
                        }
                    }
                    Assert.AreEqual(spots, hawks.Count, layout + ": one hawk a place");
                }
            }
        }

        static TilePos Middle(Match m, int lane) { var w = m.State.Map.Lanes[lane].Waypoints; return w[w.Length / 2]; }

        [Test]
        public void TheWallGoesUpOnceAndEveryTowerCanBeMended()
        {
            var m = New();
            Rich(m);
            m.Enqueue(new BuyTownWall { Player = 0 });
            Run(m, 3);
            var f = FortSystem.Side(m.State, 0);
            Assert.AreEqual(TownGrowth.Tiers(m.State, m.Defs), f.RingTier, "at the town's last edge from the start");
            m.State.Tech.Players[0].HallTier = 3;
            Run(m, 20);
            Assert.AreEqual(0, f.NextTier, "it does not go up again when the town grows");
            var tower = Put(m, 0, "watchtower");
            Run(m, 2);
            tower.Complete = true; tower.Hp = 10; // finished: a site is not mended
            Assert.AreEqual(EconResult.Ok, EconSystem.CheckRepair(m.State, m.Defs, 0, tower.Id));
        }

        [Test]
        public void AGrownHeroClearsMoreAndLeadsItsSoldiers()
        {
            var m = New();
            var hero = HeroSystem.HeroUnit(m.State, m.State.Heroes[0]);
            int young = Stream.HeroSplashPercent(m.State, m.Defs, hero);
            m.State.Heroes[0].Level = 10;
            Assert.Greater(Stream.HeroSplashPercent(m.State, m.Defs, hero), young + 60);
            var near = new Unit { Id = 900000, Owner = 0, Def = 0, Pos = hero.Pos, Hp = 10, MaxHp = 10 };
            var far = new Unit { Id = 900001, Owner = 0, Def = 0, Pos = new Vec2i(hero.Pos.X + 40000, hero.Pos.Y), Hp = 10, MaxHp = 10 };
            Assert.IsTrue(StreamSpoils.Captained(m.State, m.Defs, near));
            Assert.IsFalse(StreamSpoils.Captained(m.State, m.Defs, far));
        }

        [Test]
        public void CopiesGetDearerAndThreeIsTheMost()
        {
            var m = New();
            Rich(m);
            int def = DefIndex.Building(m.Defs, "range");
            FactionSystem.BuildingCost(m.State, m.Defs, 0, def, out int free, out int _);
            Put(m, 0, "range");
            FactionSystem.BuildingCost(m.State, m.Defs, 0, def, out int first, out int _);
            Put(m, 0, "range");
            FactionSystem.BuildingCost(m.State, m.Defs, 0, def, out int third, out int _);
            Assert.AreEqual(0, free, "the first soldier building is free");
            Assert.AreEqual(m.Defs.buildings[def].costWood * 150 / 100, first, "the second costs half again");
            Assert.AreEqual(m.Defs.buildings[def].costWood * 200 / 100, third, "the third twice");
            Put(m, 0, "range");
            Assert.AreEqual(PlacementResult.KindCap, Placement.Validate(m.State, m.Defs, 0, def, m.State.Map.TownHalls[0]), "no fourth");
            Assert.AreEqual(10, FortSystem.TowerCap(m.State, m.Defs));
            int house = DefIndex.Building(m.Defs, "house");
            Put(m, 0, "house"); Put(m, 0, "house");
            FactionSystem.BuildingCost(m.State, m.Defs, 0, house, out int houseWood, out int _);
            Assert.AreEqual(m.Defs.buildings[house].costWood, houseWood, "houses do not get dearer");
        }

        [Test]
        public void ABuffIsForOneHeroAndRunsOut()
        {
            var m = New();
            m.State.Players[0].Population = m.Defs.shop.botStaffPopulation; // the shop is open
            Run(m, 2);
            m.State.HouseRules.Spoils[0].Stock[0] = 2;
            m.Enqueue(new BrewBuff { Player = 0, Brew = 0, Hero = 1 });
            var r = m.Defs.houseRules.stream.brews[0];
            Run(m, r.ticks + 2);
            var h = Teams.At(m.State, 0, 1);
            Assert.AreEqual(0, m.State.HouseRules.BuffOf[h.Index]);
            Assert.AreEqual(1, m.State.HouseRules.Spoils[0].Stock[0]);
            Assert.AreEqual(SpoilResult.HasBuff, StreamSpoils.CheckBrew(m.State, m.Defs, 0, 0, 1), "one buff a hero");
            Assert.AreEqual(SpoilResult.Ok, StreamSpoils.CheckBrew(m.State, m.Defs, 0, 0, 2));
            Run(m, r.lastTicks + 2);
            Assert.AreEqual(-1, m.State.HouseRules.BuffOf[h.Index]);
        }

        [Test]
        public void TheRedGhostComesOnceAndItsPrizeNeedsLevelSix()
        {
            var m = New();
            m.State.Players[0].Population = m.Defs.shop.botStaffPopulation; // the shop is open
            m.State.Tick = m.Defs.houseRules.stream.ghostTick;
            foreach (var c in m.State.Lane.Camps) if (m.Defs.lane.campKinds[c.Kind].boss) c.Up = false;
            Run(m, 3);
            var camp = m.State.Lane.Camps.First(c => m.Defs.lane.campKinds[c.Kind].boss);
            Assert.AreEqual("redghost", m.Defs.lane.campKinds[camp.Kind].id);
            Assert.IsTrue(camp.Up);
            StreamSpoils.Cleared(m.State, m.Defs, 0, camp);
            Assert.AreEqual("flyer", m.Defs.lane.campKinds[camp.Kind].id, "after it the flyer is back");
            Assert.AreEqual(SpoilResult.HeroTooYoung, StreamSpoils.CheckLegend(m.State, m.Defs, 0, 0));
            Teams.At(m.State, 0, 0).Level = 6;
            m.Enqueue(new ForgeLegend { Player = 0, Hero = 0 });
            Run(m, m.Defs.houseRules.stream.legend.ticks + 2);
            Assert.IsTrue(StreamSpoils.Wears(m.State, Teams.At(m.State, 0, 0)));
            Assert.AreEqual(SpoilResult.None, StreamSpoils.CheckLegend(m.State, m.Defs, 0, 1), "one a match");
        }

        // A player who only gives a few orders: the same orders played again land on the same match.
        [TestCase("stream")]
        [TestCase(null)]
        public void AReplayLandsOnTheSameMatch(string rules)
        {
            var s = new MatchSession(MapLayout.Badlands, 37161, 5, 0, SoakHarness.Defs(), houseRules: rules, openCalls: true);
            for (int i = 0; i < 3000; i++) s.Step();
            var r = new Replay(SaveFile.Parse(SaveFile.From(s).Write()), SoakHarness.Defs());
            r.Advance(5000);
            Assert.IsTrue(r.Matches);
        }

        // How many soldiers a match carries and what a tick costs then: run it by name.
        [Test, Explicit]
public void MeasureTheStream()
        {
            int seed = int.TryParse(System.Environment.GetEnvironmentVariable("CORE_SEED"), out int n) ? n : 4;
            var m = New(true, seed); var st = m.State; var d = m.Defs;
            var bots = new[] { new BotController(1, seed), new BotController(0, seed + 7919) };
            var w = System.Diagnostics.Stopwatch.StartNew();
            var orders = new System.Collections.Generic.List<Command>();
            for (int minute = 1; minute <= 40 && st.Winner == Winner.None && w.ElapsedMilliseconds < 240000; minute++)
            {
                for (int i = 0; i < 600; i++)
                {
                    orders.Clear();
                    foreach (var b in bots) b.Think(m, orders);
                    foreach (var c in orders) m.Enqueue(c);
                    m.Tick();
                }
                if (minute % 3 != 0) continue;
                var sb = new System.Text.StringBuilder("minute " + minute + " (" + w.ElapsedMilliseconds / 1000 + " s)");
                for (int p = 0; p < 2; p++)
                {
                    sb.Append(" | " + p + ":");
                    for (int l = 0; l < 3; l++)
                        sb.Append(" " + Count(m, p, l) + "s" + st.HouseRules.Posts.Count(x => x.Lane == l && st.Buildings.Any(b => b.Id == x.Building && b.Owner == p)) + "b" + (2 - Stream.FallenTowers(st, d, 1 - p, l)) + "t");
                    sb.Append(" hall " + st.Buildings.Where(b => b.Owner == p && d.buildings[b.Def].laneTier >= 3).Sum(b => b.Hp)
                        + " wall " + st.Buildings.Count(b => b.Owner == p && b.Def == DefIndex.Building(d, d.walls.wallId)) + " guns " + st.Buildings.Count(b => b.Owner == p && d.buildings[b.Def].towerDamage > 0 && d.buildings[b.Def].laneTier == 0)
                        + " level " + string.Join(",", st.Heroes.Where(h => h.Owner == p).Select(h => h.Level)) + " stock " + st.Players[p].Wood / 1000 + "w/" + st.Players[p].Gold / 1000 + "g kinds " + st.Buildings.Where(b => b.Owner == p && !string.IsNullOrEmpty(d.buildings[b.Def].unlocksUnit)).Select(b => b.Def).Distinct().Count() + " ups " + st.HouseRules.Upgraded.Count(u => u / 1000 == p) + " split " + st.HouseRules.Posts.Count(x => x.Lane == 3 && st.Buildings.Any(b => b.Id == x.Building && b.Owner == p)));
                }
                System.Console.WriteLine(sb);
            }
            System.Console.WriteLine("winner " + st.Winner);
        }

        // Plays a saved match again and says how its stream went: CORE_SAVE=<file>, run by name.
        [Test, Explicit]
        public void RetellASavedMatch()
        {
            var full = SoakHarness.Defs();
            full.factions = UnityEngine.JsonUtility.FromJson<FactionRules>(System.IO.File.ReadAllText("Assets/Game/Data/Resources/factions.json"));
            var r = new Replay(SaveFile.Parse(System.IO.File.ReadAllText(System.Environment.GetEnvironmentVariable("CORE_SAVE"))), full);
            var st = r.Session.Match.State; var d = r.Session.Match.Defs;
            int next = 0;
            while (st.Tick < r.Save.Tick)
            {
                r.Advance(1);
                if (st.Tick < next) continue;
                next += 300;
                var sb = new System.Text.StringBuilder("at " + st.Tick / 600 + ":" + (st.Tick / 10 % 60).ToString("00"));
                for (int p = 0; p < 2; p++)
                {
                    sb.Append(" | " + p + ":");
                    for (int l = 0; l < 3; l++) sb.Append(" " + Count(r.Session.Match, p, l) + "s/" + (2 - Stream.FallenTowers(st, d, 1 - p, l)) + "t");
                    foreach (var x in st.HouseRules.Posts)
                    {
                        var b = st.Buildings.Find(y => y.Id == x.Building);
                        if (b != null && b.Owner == p) sb.Append(" " + d.buildings[b.Def].id + "@" + x.Lane + "L" + TownTech.Level(st, b) + (Stream.Works(d, b) ? "" : "(off" + (b.Complete ? " w" + b.Workers : "") + ")"));
                    }
                    sb.Append(" stock " + st.Players[p].Food / 1000 + "/" + st.Players[p].Wood / 1000 + "/" + st.Players[p].Gold / 1000 + " free " + (st.Players[p].Population - st.Buildings.Where(b => b.Owner == p).Sum(b => b.Assigned)) + " hero " + string.Join(",", st.Heroes.Where(h => h.Owner == p).Select(h => h.Level)));
                }
                System.Console.WriteLine(sb);
            }
            r.Advance(1);
            System.Console.WriteLine("at same as saved: " + r.Matches);
        }
    }
}
