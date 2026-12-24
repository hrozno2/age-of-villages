using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Gathering from the map (gathering round): resource points, camps, haulers, the Depot and raids, on Badlands.
    public class GatheringTests
    {
        // A Badlands match with no waves, no heroes, and a town that neither eats nor grows.
        static Match Calm()
        {
            var defs = TestWorld.LoadDefs();
            defs.rules.waveIntervalTicks = 1000000;
            defs.rules.foodPerPersonPerMinute = 0;
            defs.rules.growthThreshold = 1000000000;
            var m = TestWorld.NewMatch(defs, MapLayout.Badlands, 5);
            TestWorld.NoHeroes(m);
            // Loop-shop round: no crafting along the build paths either, so only loads move the gold.
            m.Enqueue(new SetShopAuto { Player = 0, On = false });
            m.Enqueue(new SetShopAuto { Player = 1, On = false });
            return m;
        }

        static int PointAt(Match m, int x, int y)
        {
            var points = m.State.Map.ResourcePoints;
            for (int i = 0; i < points.Length; i++) if (points[i].Pos.X == x && points[i].Pos.Y == y) return i;
            Assert.Fail("no point at " + x + "," + y); return -1;
        }

        // Player 0's gold point just outside its base, beside the north trail: a Mine there, staffed by the town.
        static Building NearMine(Match m)
        {
            var mine = TestWorld.CompleteBuilding(m, 0, "mine", 5, 42);
            Assert.AreEqual(PointAt(m, 5, 42), Gathering.PointOf(m.State, m.Defs, mine));
            return mine;
        }

        [Test]
        public void IncomeArrivesOnlyWithALoadAndIsWorkersTimesLoadOverTripTime()
        {
            var m = Calm();
            var mine = NearMine(m);
            var g = m.State.Gather;
            int gold = m.State.Players[0].Gold, loads = 0;
            int load = 0, trip = 0, start = -1, startLoads = 0;
            for (int t = 0; t < 6000; t++)
            {
                m.Tick();
                int now = m.State.Players[0].Gold;
                if (g.Loads[0] == loads) Assert.AreEqual(gold, now, "gold moved at tick " + t + " with no load handed in");
                else Assert.AreEqual(gold + (g.Loads[0] - loads) * Gathering.Load(m.State, m.Defs, mine), now, "a load is worth its load");
                gold = now; loads = g.Loads[0];
                if (t == 1000) { start = t; startLoads = loads; load = Gathering.Load(m.State, m.Defs, mine); trip = Gathering.TripTicks(m.State, m.Defs, mine); }
            }
            Assert.AreEqual(4, mine.Workers);
            Assert.Greater(trip, m.Defs.gather.loadTicks + 200, "a trip from beyond the base takes a while");
            // Over 5000 ticks: workers x ticks / trip loads, give or take one per hauler.
            double expected = 4.0 * (6000 - 1 - start) / trip;
            Assert.AreEqual(expected, loads - startLoads, 4.0);
            // The rate the HUD shows is the same rule.
            Assert.AreEqual(4L * load * 600 / trip, Gathering.PerMinute(m.State, m.Defs, mine));
        }

        [Test]
        public void ADepotShortensTheTrip()
        {
            var without = Calm();
            var a = NearMine(without);
            var with = Calm();
            var b = NearMine(with);
            TestWorld.CompleteBuilding(with, 0, "depot", 3, 40);
            Assert.Less(Gathering.TripTicks(with.State, with.Defs, b), Gathering.TripTicks(without.State, without.Defs, a) / 3);
            TestWorld.Run(without, 3000);
            TestWorld.Run(with, 3000);
            Assert.Greater(with.State.Gather.Loads[0], without.State.Gather.Loads[0] * 2);
        }

        [Test]
        public void AHitHaulerDropsItsLoadAndReturnsToWorkAfterTheStatedTime()
        {
            var m = Calm();
            NearMine(m);
            var g = m.State.Gather;
            // Wait for a hauler out on the trail with a load, well away from the camp.
            Hauler h = null;
            for (int t = 0; t < 2000 && h == null; t++)
            {
                m.Tick();
                foreach (var x in g.Haulers) if (x.State == HaulerState.ToDrop && x.Pos.Y < 36000) { h = x; break; }
            }
            Assert.IsNotNull(h, "a hauler on its way in");
            int people = m.State.Players[0].Population;
            var raider = TestWorld.SpawnUnit(m, 1, "deputy", new TilePos(h.Pos.X / Geo.Tile, h.Pos.Y / Geo.Tile));
            m.Tick();
            Assert.AreEqual(HaulerState.Down, h.State);
            Assert.AreEqual(0, h.Carry, "the load is dropped");
            Assert.AreEqual(1, g.Drops[0]);
            m.State.Units.Remove(raider);
            int down = m.Defs.gather.downTicks;
            TestWorld.Run(m, down - 2);
            Assert.AreEqual(HaulerState.Down, h.State, "still out of work");
            TestWorld.Run(m, 2);
            Assert.AreNotEqual(HaulerState.Down, h.State, "back at work after downTicks");
            Assert.IsTrue(g.Haulers.Contains(h), "the same person");
            Assert.AreEqual(people, m.State.Players[0].Population, "the town lost nobody");
        }

        // QA 2 I2: houses across the straight way from the Mine to the hall: the haulers walk round them, never through.
        [Test]
        public void HaulersWalkRoundBuildingsInTheirWay()
        {
            var m = Calm();
            var mine = NearMine(m);
            var s = m.State;
            var hall = s.Map.TownHalls[0];
            var from = Gathering.Centre(m.Defs, mine);
            var to = Geo.TileCenter(new TilePos(hall.X + 1, hall.Y + 1));
            int placed = 0;
            for (int k = 2; k <= 8; k++)
            {
                var p = new Vec2i(from.X + (to.X - from.X) * k / 10, from.Y + (to.Y - from.Y) * k / 10);
                int x = p.X / Geo.Tile, y = p.Y / Geo.Tile;
                bool free = true;
                for (int yy = y - 1; yy <= y + 2; yy++) for (int xx = x - 1; xx <= x + 2; xx++) if (s.Occupancy.BuildingAt(new TilePos(xx, yy)) != 0) free = false;
                if (!free) continue;
                TestWorld.CompleteBuilding(m, 0, "house", x, y);
                placed++;
            }
            Assert.Greater(placed, 1, "houses in the way");
            var g = s.Gather;
            for (int t = 0; t < 4000; t++)
            {
                m.Tick();
                foreach (var h in g.Haulers)
                {
                    if (h.State == HaulerState.Loading) continue;
                    int id = s.Occupancy.BuildingAt(new TilePos(h.Pos.X / Geo.Tile, h.Pos.Y / Geo.Tile));
                    if (id == 0 || id == h.CampId || id == h.DropId) continue;
                    var b = s.Buildings.Find(x => x.Id == id);
                    Assert.IsTrue(b != null && Walls.IsGateDef(s, b.Def) && b.Owner == h.Owner,
                        "a hauler walked through " + (b != null ? m.Defs.buildings[b.Def].id : "?") + " at tick " + s.Tick);
                }
            }
            Assert.Greater(g.Loads[0], 4, "the loads still come in");
        }

        // QA 2 I2: a hauler on the track when the train passes drops its load, as when raided.
        [Test]
        public void TheTrainKnocksDownAHaulerOnTheTrack()
        {
            var m = Calm();
            NearMine(m);
            var s = m.State;
            var g = s.Gather;
            Hauler h = null;
            for (int t = 0; t < 2000 && h == null; t++)
            {
                m.Tick();
                foreach (var x in g.Haulers) if (x.State == HaulerState.ToDrop && x.Carry > 0) { h = x; break; }
            }
            Assert.IsNotNull(h, "a hauler with a load");
            Assert.IsTrue(TrainSystem.Active(s, m.Defs));
            long along = TrainSystem.Length(s) / 5;
            Assert.GreaterOrEqual(TrainSystem.ArrivalTicks(s, m.Defs, along), 0, "not under the trestle");
            h.Pos = TrainSystem.PointAt(s, along, 0); // direct test writes: on the track, the train just short of it
            var train = s.Lane.Train;
            train.Phase = TrainPhase.Running;
            train.NextRun = s.Tick;
            train.Front = (int)(train.Dir > 0 ? along : TrainSystem.Length(s) - along) - m.Defs.train.speed / 2;
            m.Tick();
            Assert.AreEqual(HaulerState.Down, h.State, "knocked down");
            Assert.AreEqual(0, h.Carry, "the load is dropped");
            Assert.AreEqual(1, g.Drops[0]);
        }

        [Test]
        public void ADestroyedCampFreesItsPoint()
        {
            var m = Calm();
            var mine = NearMine(m);
            int point = Gathering.PointOf(m.State, m.Defs, mine);
            TestWorld.Run(m, 5);
            Assert.AreEqual(4, Count(m, mine.Id));
            TestWorld.Give(m, 1, 500, 500, 500);
            int def = TestWorld.Def(m, "mine");
            Assert.AreEqual(PlacementResult.PointTaken, Placement.Validate(m.State, m.Defs, 1, def, new TilePos(4, 40)));
            mine.Hp = 0;
            m.Tick();
            Assert.IsNull(Gathering.ClaimedBy(m.State, m.Defs, point));
            Assert.AreEqual(0, Count(m, mine.Id), "its haulers go home");
            Assert.AreEqual(PlacementResult.Ok, Placement.Validate(m.State, m.Defs, 1, def, new TilePos(4, 40)), "anyone may claim it now");
        }

        static int Count(Match m, int camp)
        {
            int n = 0;
            foreach (var h in m.State.Gather.Haulers) if (h.CampId == camp) n++;
            return n;
        }

        [Test]
        public void APointInsideTheEnemyBaseCannotBeClaimed()
        {
            var m = Calm();
            TestWorld.Give(m, 0, 500, 500, 500);
            TestWorld.Give(m, 1, 500, 500, 500);
            int homestead = TestWorld.Def(m, "homestead");
            // Player 1's fertile patch: the mirror of player 0's at (6,18).
            var origin = new TilePos(121, 108);
            Assert.AreEqual(PlacementResult.EnemyBase, Placement.Validate(m.State, m.Defs, 0, homestead, origin));
            Assert.AreEqual(PlacementResult.Ok, Placement.Validate(m.State, m.Defs, 1, homestead, origin));
            Assert.AreEqual(PlacementResult.NeedsPoint, Placement.Validate(m.State, m.Defs, 0, homestead, new TilePos(30, 30)));
            Assert.AreEqual(PlacementResult.Ok, Placement.Validate(m.State, m.Defs, 0, homestead, new TilePos(25, 35)), "a point outside the base, far from the hall");
            // Land round: the row below is where the Town Wall will run once the town has grown to its last size.
            Assert.AreEqual(PlacementResult.OnWallLine, Placement.Validate(m.State, m.Defs, 0, homestead, new TilePos(23, 33)));
        }

        [Test]
        public void BadlandsReplacesTheZoneProducersAndTheOldMapsKeepThem()
        {
            var bad = Calm();
            TestWorld.Give(bad, 0, 500, 500, 500);
            var farm = TestWorld.Def(bad, "farm");
            Assert.AreEqual(PlacementResult.ReplacedByCamps, Placement.Validate(bad.State, bad.Defs, 0, farm, TestWorld.Spot(bad, 0, Terrain.Fertile)));
            var old = TestWorld.NewMatch(1, MapLayout.ThreeLanes);
            TestWorld.Give(old, 0, 500, 500, 500);
            Assert.AreEqual(PlacementResult.Ok, Placement.Validate(old.State, old.Defs, 0, farm, TestWorld.Spot(old, 0, Terrain.Fertile)));
            Assert.AreEqual(PlacementResult.NeedsPoint, Placement.Validate(old.State, old.Defs, 0, TestWorld.Def(old, "homestead"), new TilePos(20, 20)));
            Assert.IsNull(old.State.Map.ResourcePoints);
        }

        [Test]
        public void NoPointSitsOnAMonsterCampAndTheLayoutIsMirrored()
        {
            var map = MapGenerator.Create(MapLayout.Badlands, 1);
            var points = map.ResourcePoints;
            Assert.AreEqual(26, points.Length);
            foreach (var p in points)
            {
                foreach (var c in map.Camps)
                {
                    int dx = p.Pos.X - c.Pos.X, dy = p.Pos.Y - c.Pos.Y;
                    Assert.Greater(dx * dx + dy * dy, 9 * 9, "point " + p.Pos.X + "," + p.Pos.Y + " by the camp at " + c.Pos.X + "," + c.Pos.Y);
                }
                bool mirrored = false;
                foreach (var q in points) mirrored |= q.Pos.X == 127 - p.Pos.X && q.Pos.Y == 127 - p.Pos.Y && q.Kind == p.Kind && q.Tier == p.Tier;
                Assert.IsTrue(mirrored);
            }
        }

        [Test]
        public void GatheringIsDeterministicAndInTheChecksum()
        {
            System.Func<ulong> play = () =>
            {
                var m = Calm();
                NearMine(m);
                TestWorld.CompleteBuilding(m, 0, "lumbercamp", 20, 3);
                for (int t = 0; t < 1500; t++)
                {
                    if (t == 700) TestWorld.SpawnUnit(m, 1, "gunslinger", new TilePos(9, 30));
                    m.Tick();
                }
                return m.Checksum();
            };
            Assert.AreEqual(play(), play());

            var n = Calm();
            NearMine(n);
            TestWorld.Run(n, 50);
            ulong before = n.Checksum();
            n.State.Gather.Haulers[0].Carry++;
            Assert.AreNotEqual(before, n.Checksum());
        }

        [Test]
        public void ACampPlacedByCommandSavesAndReplays()
        {
            var defs = TestWorld.LoadDefs();
            var live = new MatchSession(MapLayout.Badlands, 2, 5, 0, defs, oldGame: true);
            int mine = DefIndex.Building(defs, "mine");
            int depot = DefIndex.Building(defs, "depot");
            for (int i = 0; i < 2500; i++)
            {
                if (live.Match.State.Tick == 3) live.Enqueue(new PlaceBuilding { Player = 0, Def = mine, Origin = new TilePos(21, 17) });
                if (live.Match.State.Tick == 900) live.Enqueue(new PlaceBuilding { Player = 0, Def = depot, Origin = new TilePos(19, 15) });
                live.Step();
            }
            Assert.Greater(live.Match.State.Gather.Loads[0], 0, "the camp was built and hauled");
            var loaded = Replay.Run(SaveFile.Parse(SaveFile.From(live).Write()), defs, out var error);
            Assert.IsNull(error, error);
            Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum());
            Assert.AreEqual(live.Match.State.Gather.Haulers.Count, loaded.Match.State.Gather.Haulers.Count);
        }

        // Sim audit: seat fairness. Both seats with the same comp and the same bot build the same town, so each camp
        // and Depot player 1's bot places is the point mirror of one of player 0's (the tie between two equally
        // central spots in a claim area used to go to the lower row for both seats, which put every player 0 camp
        // a diagonal tile nearer its hall: about a fifth more gathered by minute 20, 77 of 120 matches won).
        [Test]
        public void BothSeatsPlaceTheirCampsAsMirrorImages()
        {
            var m = TestWorld.NewMatch(TestWorld.LoadDefs(), MapLayout.Badlands, 5, 1, "revival", "revival");
            var bots = new[] { new BotController(0, 1), new BotController(1, 1) };
            var buffer = new System.Collections.Generic.List<Command>();
            var s = m.State;
            while (s.Tick < 900)
            {
                if (s.Tick % MatchSession.BotThinkInterval == 0)
                    foreach (var bot in bots) { buffer.Clear(); bot.Think(m, buffer); foreach (var c in buffer) m.Enqueue(c); }
                m.Tick();
            }
            var mine = new System.Collections.Generic.List<string>();
            var theirs = new System.Collections.Generic.List<string>();
            foreach (var b in s.Buildings)
            {
                if (!Gathering.IsGatherBuilding(m.Defs, b.Def)) continue;
                var def = m.Defs.buildings[b.Def];
                if (b.Owner == 0) mine.Add(def.id + " " + (s.Map.Width - b.Origin.X - def.width) + "," + (s.Map.Height - b.Origin.Y - def.height));
                else theirs.Add(def.id + " " + b.Origin.X + "," + b.Origin.Y);
            }
            mine.Sort(System.StringComparer.Ordinal);
            theirs.Sort(System.StringComparer.Ordinal);
            Assert.That(mine.Count, Is.GreaterThan(0));
            Assert.AreEqual(mine, theirs, "player 0's camps, mirrored, against player 1's");
        }
    }
}
