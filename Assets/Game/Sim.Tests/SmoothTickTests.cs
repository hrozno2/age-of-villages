using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // The shortcuts that keep a tick short (repaired flow fields, Placement's pieces of open ground, the bots' site
    // scores) must give exactly what working everything out again gives.
    public class SmoothTickTests
    {
        static bool Free(Match m, int x, int y, int size)
        {
            for (int dy = 0; dy < size; dy++)
                for (int dx = 0; dx < size; dx++)
                    if (!m.State.Map.InBounds(x + dx, y + dy) || m.State.Occupancy.BuildingAt(new TilePos(x + dx, y + dy)) != 0) return false;
            return true;
        }

        // Puts up or pulls down one building somewhere, the same way in every match given.
        static void Change(Random rng, params Match[] matches)
        {
            var m = matches[0];
            if (rng.Next(4) == 0)
            {
                int k = rng.Next(m.State.Buildings.Count);
                if (m.Defs.buildings[m.State.Buildings[k].Def].id == Placement.TownHallId || m.Defs.buildings[m.State.Buildings[k].Def].laneTier > 0) return;
                foreach (var each in matches)
                {
                    var b = each.State.Buildings[k];
                    each.State.Occupancy.Clear(b, each.Defs.buildings[b.Def]);
                    each.State.Buildings.RemoveAt(k);
                }
                return;
            }
            int kind = rng.Next(5);
            string id = kind == 0 ? "watchtower" : kind == 1 && Walls.Active(m.State) ? m.Defs.walls.wallId : kind == 2 && Walls.Active(m.State) ? m.Defs.walls.gateId : "house";
            int owner = rng.Next(2);
            for (int tries = 0; tries < 50; tries++)
            {
                // Mostly near a hall, where the towns are dense.
                var hall = m.State.Map.TownHalls[rng.Next(2)];
                bool near = rng.Next(3) > 0;
                int x = near ? hall.X - 14 + rng.Next(30) : rng.Next(m.State.Map.Width), y = near ? hall.Y - 14 + rng.Next(30) : rng.Next(m.State.Map.Height);
                if (!Free(m, x, y, 2)) continue;
                foreach (var each in matches) TestWorld.CompleteBuilding(each, owner, id, x, y);
                return;
            }
        }

        // Every kind of field; with some, only about half of them, each in a tick of its own.
        static List<FlowField> Fields(Match m, TilePos[] spots, Random some = null)
        {
            var s = m.State;
            var list = new List<FlowField>();
            Func<bool> skip = () => { if (some != null) s.Tick++; return some != null && some.Next(2) == 0; };
            for (int p = 0; p < 2; p++)
            {
                for (int t = 0; t < Targets.Count(s); t++) if (!skip()) list.Add(FlowField.Get(s, m.Defs, p, t));
                for (int l = 0; l < s.Map.Lanes.Length; l++) if (!skip()) list.Add(FlowField.GetLane(s, m.Defs, p, l));
                foreach (var at in spots) if (!skip()) list.Add(FlowField.GetHaulPoint(s, m.Defs, p, at));
                foreach (var b in s.Buildings) if (b.Owner == p) { if (!skip()) list.Add(FlowField.GetHaul(s, m.Defs, p, b)); break; }
            }
            return list;
        }

        // A field is worked out as far as somebody asks: here nobody does, or for places near its goal or anywhere.
        static void Ask(FlowField f, Random rng)
        {
            for (int k = rng.Next(4); f != null && k > 0; k--)
                f.Next(rng.Next(2) == 0 ? new TilePos(f.Goal.X - 12 + rng.Next(25), f.Goal.Y - 12 + rng.Next(25)) : new TilePos(rng.Next(128), rng.Next(128)));
        }

        [TestCase(MapLayout.ThreeLanes)]
        [TestCase(MapLayout.Badlands)]
        [TestCase(MapLayout.Splitwater)]
        [TestCase(MapLayout.AshfallCaldera)]
        public void ARepairedFlowFieldIsTheOneBuiltFromNothing(MapLayout layout)
        {
            var rng = new Random(2); // this one also meets a new route whose start is itself bettered (a crash once)
            var live = TestWorld.NewMatch(1, layout);
            var fresh = TestWorld.NewMatch(1, layout);
            var map = live.State.Map;
            var spots = new[] { new TilePos(map.Width / 3, map.Height / 2), new TilePos(map.Width / 2, map.Height / 4) };
            for (int round = 0; round < 60; round++)
            {
                int changes = 1 + rng.Next(round % 3 == 0 ? 30 : 2); // many at once: new routes that start from several places
                for (int i = 0; i < changes; i++) Change(rng, live, fresh);
                if (round % 3 == 1) // the ground itself changes, seen only with the next change of the buildings
                {
                    int tile = rng.Next(map.Tiles.Length);
                    var kind = (Terrain)rng.Next(Enum.GetValues(typeof(Terrain)).Length);
                    map.Tiles[tile] = kind; fresh.State.Map.Tiles[tile] = kind;
                    map.TileChanges++;
                    live.State.Occupancy.Touch();
                    live.State.Tick++;
                }
                if (rng.Next(3) == 0) continue; // the fields miss some changes
                foreach (var f in Fields(live, spots)) { Ask(f, rng); Assert.IsTrue(f == null || f.MatchesPlain(), layout + " round " + round); }
            }
            // Now each field misses changes of its own, and the ground is looked at again with nothing new on it.
            var some = new Random(3);
            for (int round = 0; round < 40; round++)
            {
                if (round == 20 && map.Features != null) // an event shuts a third of the ground
                {
                    map.Features.Shut = fresh.State.Map.Features.Shut = new bool[map.Tiles.Length];
                    for (int i = 0; i < map.Tiles.Length; i += 3) map.Features.Shut[i] = true;
                    live.State.Occupancy.Touch();
                }
                if (some.Next(3) > 0) Change(rng, live, fresh);
                foreach (var f in Fields(live, spots, some)) { Ask(f, some); Assert.IsTrue(f == null || f.MatchesPlain(), layout + " later round " + round); }
            }
            // The ground turns over again and again, more often than it is remembered, while most fields are asked nothing.
            for (int round = 0; round < 4 && map.Features != null; round++)
            {
                map.Features.Shut = fresh.State.Map.Features.Shut = new bool[map.Tiles.Length];
                for (int i = round; i < map.Tiles.Length; i += 3) map.Features.Shut[i] = true;
                live.State.Occupancy.Touch();
                FlowField.Get(live.State, live.Defs, 0, 0);
            }
            // The other match has the same buildings and never built a field until now.
            var a = Fields(live, spots);
            var b = Fields(fresh, spots);
            for (int i = 0; i < a.Count; i++)
                for (int y = 0; y < map.Height; y++)
                    for (int x = 0; x < map.Width; x++)
                    {
                        var t = new TilePos(x, y);
                        if (a[i] == null) { Assert.IsNull(b[i]); continue; }
                        TilePos p = a[i].Next(t), q = b[i].Next(t);
                        if (a[i].Cost(t) != b[i].Cost(t) || p.X != q.X || p.Y != q.Y) Assert.Fail(layout + " field " + i + " differs at " + x + "," + y);
                    }
            foreach (var f in a) Assert.IsTrue(f == null || f.MatchesPlain(true), layout + ": every place was asked for, so what has no way now has none");
        }

        [Test]
        public void ANewHouseCostsTheFlowFieldsLittleWork()
        {
            var m = TestWorld.NewMatch(1, MapLayout.Badlands);
            var s = m.State;
            var spots = new[] { new TilePos(40, 40) };
            Func<int> askForEveryPlace = () =>
            {
                var asked = Fields(m, spots).FindAll(f => f != null);
                foreach (var f in asked) for (int i = 0; i < s.Map.Tiles.Length; i++) f.Cost(new TilePos(i % s.Map.Width, i / s.Map.Width));
                return asked.Count;
            };
            long before = FlowField.Worked(s);
            int fields = askForEveryPlace();
            long first = FlowField.Worked(s) - before;
            Assert.Greater(first, 10000L * fields / 2, "each kind of field covers the map once");
            // Far from every lane, at the edge of the map, nobody's route changes by much.
            TestWorld.CompleteBuilding(m, 0, "house", 120, 4);
            before = FlowField.Worked(s);
            askForEveryPlace();
            Assert.Less(FlowField.Worked(s) - before, first / 20, "one house must not cost the fields the whole map again");
        }

        [Test]
        public void AFlowFieldIsWorkedOutNoFurtherThanSomebodyAsks()
        {
            var m = TestWorld.NewMatch(1, MapLayout.Badlands);
            long before = FlowField.Worked(m.State);
            FlowField.GetHaulPoint(m.State, m.Defs, 0, new TilePos(40, 40)).Next(new TilePos(46, 40));
            Assert.Less(FlowField.Worked(m.State) - before, 128 * 128 / 10, "six tiles' way is not the whole map's work");
            // Nobody gets out of the middle of a building, or out of a yard with houses all round it.
            for (int i = 0; i < 9; i++) if (i != 4) TestWorld.CompleteBuilding(m, 0, "house", 60 + i % 3 * 2, 20 + i / 3 * 2);
            var field = FlowField.GetHaulPoint(m.State, m.Defs, 0, new TilePos(40, 40));
            var hall = m.State.Map.TownHalls[0];
            before = FlowField.Worked(m.State);
            Assert.AreEqual(FlowField.Unreachable, field.Cost(new TilePos(62, 22)), "the yard");
            Assert.AreEqual(FlowField.Unreachable, field.Cost(new TilePos(hall.X + 1, hall.Y + 1)), "the middle of the hall");
            Assert.Less(FlowField.Worked(m.State) - before, 128 * 128 / 10, "nor is a place without a way");
        }

        // Placement's last two checks the plain way: fill the open ground from the hall's sides and from the builder with
        // the site built, and look at what was reached.
        static PlacementResult Plain(Match m, int player, int def, TilePos at)
        {
            var s = m.State;
            int w = s.Map.Width, h = s.Map.Height;
            var b = m.Defs.buildings[def];
            Func<int, int, bool> open = (x, y) => Placement.Walkable(s, x, y) && !(x >= at.X && y >= at.Y && x < at.X + b.width && y < at.Y + b.height);
            Func<List<int>, bool[]> fill = from =>
            {
                var reached = new bool[w * h];
                var queue = new Queue<int>(from);
                foreach (int i in from) reached[i] = true;
                while (queue.Count > 0)
                {
                    int c = queue.Dequeue(), x = c % w, y = c / w;
                    foreach (int k in new[] { 0, 1, 2, 3 })
                    {
                        int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), ny = y + (k == 2 ? 1 : k == 3 ? -1 : 0);
                        if (!open(nx, ny) || reached[ny * w + nx]) continue;
                        reached[ny * w + nx] = true;
                        queue.Enqueue(ny * w + nx);
                    }
                }
                return reached;
            };
            long far = (long)(TownGrowth.Radius(s, m.Defs, player) + (Walls.Active(s) ? m.Defs.walls.openMarginTiles : 0)) * Geo.Tile;
            var centre = Defence.HallCentre(s, m.Defs, player);
            Func<bool[], bool> leadsOut = reached =>
            {
                for (int i = 0; i < reached.Length; i++)
                    if (reached[i] && !Placement.InZone(s, m.Defs, player, new TilePos(i % w, i / w))
                        && (!Walls.Active(s) || Geo.DistSq(Geo.TileCenter(new TilePos(i % w, i / w)), centre) > far * far)) return true;
                return false;
            };
            Func<TilePos, BuildingDef, List<int>> beside = (o, d) =>
            {
                var list = new List<int>();
                for (int y = o.Y; y < o.Y + d.height; y++) { if (open(o.X - 1, y)) list.Add(y * w + o.X - 1); if (open(o.X + d.width, y)) list.Add(y * w + o.X + d.width); }
                for (int x = o.X; x < o.X + d.width; x++) { if (open(x, o.Y - 1)) list.Add((o.Y - 1) * w + x); if (open(x, o.Y + d.height)) list.Add((o.Y + d.height) * w + x); }
                return list;
            };
            if (!leadsOut(fill(beside(s.Map.TownHalls[player], m.Defs.buildings[TestWorld.Def(m, Placement.TownHallId)])))) return PlacementResult.BlocksTownHall;
            var walked = fill(new List<int> { s.Builders[player].Pos.Y / Geo.Tile * w + s.Builders[player].Pos.X / Geo.Tile });
            if (!beside(at, b).Exists(i => walked[i]) || !leadsOut(walked)) return PlacementResult.Unreachable;
            foreach (var order in s.Builders[player].Queue)
                if (!beside(order.Origin, m.Defs.buildings[order.Def]).Exists(i => walked[i])) return PlacementResult.Unreachable;
            return PlacementResult.Ok;
        }

        [TestCase(MapLayout.ThreeLanes, 3)]
        [TestCase(MapLayout.ThreeLanes, 8)]
        [TestCase(MapLayout.Badlands, 5)]
        public void PlacementSealsAndStrandsAsAFullFillSays(MapLayout layout, int seed)
        {
            var rng = new Random(seed);
            int checkedSites = 0;
            var seen = new int[3];
            for (int round = 0; round < 14; round++)
            {
                var m = TestWorld.NewMatch(1, layout);
                TestWorld.Give(m, 0, 100000, 100000, 100000);
                var s = m.State;
                var hall = s.Map.TownHalls[0];
                int house = TestWorld.Def(m, "house");
                // A ring of towers round the hall with a few gaps, and some houses in and about it: narrow ways and pockets.
                int r = 5 + rng.Next(3);
                for (int y = hall.Y + 1 - r; y <= hall.Y + 1 + r; y++)
                    for (int x = hall.X + 1 - r; x <= hall.X + 1 + r; x++)
                        if (Math.Max(Math.Abs(x - hall.X - 1), Math.Abs(y - hall.Y - 1)) == r && rng.Next(100) >= 6 && Free(m, x, y, 1)) TestWorld.CompleteBuilding(m, 0, "watchtower", x, y);
                for (int k = 0; k < 8; k++)
                {
                    int x = hall.X - 8 + rng.Next(18), y = hall.Y - 8 + rng.Next(18);
                    if (Free(m, x, y, 2)) TestWorld.CompleteBuilding(m, 0, "house", x, y);
                }
                // The builder where it starts, or somewhere else, now and then on a building; sometimes with an order waiting.
                if (round % 3 > 0) s.Builders[0].Pos = Geo.TileCenter(new TilePos(hall.X - 8 + rng.Next(20), hall.Y - 8 + rng.Next(20)));
                if (round % 4 == 1) s.Builders[0].Queue.Add(new BuildOrder { Def = s.Buildings[s.Buildings.Count - 1].Def, Origin = s.Buildings[s.Buildings.Count - 1].Origin });
                for (int y = hall.Y - 10; y <= hall.Y + 11; y++)
                    for (int x = hall.X - 10; x <= hall.X + 11; x++)
                    {
                        if (!Free(m, x, y, 2)) continue;
                        bool atRing = Math.Abs(Math.Max(Math.Abs(x - hall.X - 1), Math.Abs(y - hall.Y - 1)) - r) <= 1;
                        if (!atRing && rng.Next(6) > 0) continue;
                        var at = new TilePos(x, y);
                        var got = Placement.Validate(s, m.Defs, 0, house, at);
                        if (got != PlacementResult.Ok && got != PlacementResult.BlocksTownHall && got != PlacementResult.Unreachable) continue;
                        Assert.AreEqual(Plain(m, 0, house, at), got, layout + " round " + round + " at " + x + "," + y);
                        checkedSites++;
                        seen[got == PlacementResult.Ok ? 0 : got == PlacementResult.Unreachable ? 1 : 2]++;
                    }
            }
            Assert.Greater(checkedSites, 60, "enough sites came down to the last two checks");
            Assert.Greater(seen[0], 0, "some were fine");
            if (layout == MapLayout.Badlands) Assert.Greater(seen[1], 0, "some left the builder no way");
            Assert.Greater(seen[2], 0, "some shut the hall in");
        }

        // What each side attacks next on each trail is found once and kept: as towers and whole towns fall it must stay the
        // one found anew.
        [TestCase(MapLayout.Badlands)]
        [TestCase(MapLayout.BlackSpire)]
        public void TheNextEnemyBuildingKeptIsTheOneFoundAnew(MapLayout layout)
        {
            var session = new MatchSession(layout, 4, 5, 0, TestWorld.LoadDefs(), houseRules: Stream.Id) { BotPlaysHuman = true };
            var m = session.Match;
            var s = m.State;
            var rng = new Random(5);
            Func<string> next = () =>
            {
                string all = "";
                for (int p = 0; p < s.Players.Length; p++)
                    for (int lane = 0; lane < s.Map.Lanes.Length; lane++) all += (Lanes.NextEnemyStructure(s, m.Defs, p, lane)?.Id ?? 0) + " " + (Lanes.Front(s, m.Defs, p, lane)?.Id ?? 0) + "  ";
                return all;
            };
            Action<string> check = when =>
            {
                string kept = next();
                s.Occupancy.Touch(); // now everything is looked up again
                Assert.AreEqual(next(), kept, layout + " tick " + s.Tick + " " + when);
            };
            int hall = TestWorld.Def(m, Placement.TownHallId);
            var seen = new HashSet<string>();
            for (int round = 0; s.Winner == Winner.None && round < 60; round++)
            {
                var towers = s.Buildings.FindAll(x => x.Hp > 0 && x.Def != hall && m.Defs.buildings[x.Def].laneTier > 0);
                bool town = towers.Count == 0 || (s.Players.Length > 2 && round % 5 == 4); // of five towns some fall early
                var standing = town ? s.Buildings.FindAll(x => x.Hp > 0 && x.Def == hall) : towers;
                standing[rng.Next(standing.Count)].Hp = 0;
                check("a building down");
                session.Step();
                check("a tick later");
                for (int i = 0; i < 25; i++) session.Step();
                check("in play");
                seen.Add(next());
            }
            Assert.Greater(seen.Count, 6, "the answers changed as the towns fell");
        }

        // Allies share the fields to the enemy: each seat must get one to its own goal, as towers and whole towns fall.
        [TestCase(null)]
        [TestCase(new[] { 0, 1, 0, 2, 2 })]
        public void EverySeatsFieldLeadsToItsOwnGoal(int[] teams)
        {
            var m = new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.BlackSpire, 1), Seed = 1, TeamSize = 5, Teams = teams, HouseRules = Stream.Id }, TestWorld.LoadDefs());
            var s = m.State;
            var rng = new Random(6);
            int fallen = 0;
            for (int round = 0; s.Winner == Winner.None && round < 80; round++)
            {
                var standing = s.Buildings.FindAll(x => x.Hp > 0 && (m.Defs.buildings[x.Def].laneTier > 0 || (round % 5 == 4 && m.Defs.buildings[x.Def].id == Placement.TownHallId)));
                if (standing.Count > 0) { standing[rng.Next(standing.Count)].Hp = 0; fallen++; }
                for (int i = 0; i < 12; i++) m.Tick(); // the seats look for their next enemy every ten
                for (int p = 0; p < s.Players.Length; p++)
                {
                    Assert.AreEqual(MovementSystem.TargetTile(s, p, Targets.EnemyTown(s)), FlowField.Get(s, m.Defs, p, Targets.EnemyTown(s)).Goal, "round " + round + " seat " + p);
                    for (int lane = 0; lane < s.Map.Lanes.Length; lane++)
                    {
                        var goal = Lanes.NextEnemyStructure(s, m.Defs, p, lane);
                        var field = FlowField.GetLane(s, m.Defs, p, lane);
                        Assert.AreEqual(goal == null ? 0 : goal.Id, field == null ? 0 : s.Occupancy.BuildingAt(field.Goal), "round " + round + " seat " + p + " trail " + lane);
                    }
                }
            }
            Assert.Greater(fallen, 10, "much fell on the way");
        }

        // Garbage made in every tick piles up until the game stops to clear it away. Some is made when a soldier appears or
        // falls, or a path is asked for the first time; in most ticks nothing of that happens.
        [TestCase("human", "orc")]
        [TestCase("elf", "glacian")]
        [TestCase("hag", "ancient_elf")]
        public void MostTicksMakeNoGarbage(string one, string other)
        {
            var session = new MatchSession(MapLayout.Badlands, 4, 5, 0, TestWorld.LoadDefs(), races: new[] { one, other }, houseRules: Stream.Id) { BotPlaysHuman = true };
            for (int i = 0; i < 1800; i++) session.Step();
            var made = new long[200];
            for (int i = 0; i < made.Length; i++)
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                session.Match.Tick();
                made[i] = GC.GetAllocatedBytesForCurrentThread() - before;
            }
            Array.Sort(made);
            Assert.AreEqual(0, made[made.Length / 2], "bytes in the middle one of 200 ticks; the most: " + made[made.Length - 1]);
        }

        // Where everybody stands is looked up once, before the first one takes aim; and a building is looked for by its
        // number the short way, which needs them in the order of their numbers.
        [TestCase("orc", "elf")]
        [TestCase("glacian", "hag")]
        public void NobodyComesOrMovesWhileTheyFightAndTheBuildingsStandInOrder(string one, string other)
        {
            var session = new MatchSession(MapLayout.Badlands, 5, 5, 0, TestWorld.LoadDefs(), races: new[] { one, other }, houseRules: Stream.Id) { BotPlaysHuman = true };
            var s = session.Match.State;
            var stood = new Dictionary<int, Vec2i>();
            for (int i = 0; i < 5000; i++)
            {
                session.Step();
                if (i % 5 != 0) continue;
                stood.Clear();
                foreach (var u in s.Units) stood.Add(u.Id, u.Pos);
                CombatSystem.Step(s, session.Match.Defs);
                foreach (var u in s.Units) if (!stood.TryGetValue(u.Id, out var at) || at.X != u.Pos.X || at.Y != u.Pos.Y) Assert.Fail("fighter " + u.Id + " in tick " + s.Tick);
                for (int b = 1; b < s.Buildings.Count; b++) if (s.Buildings[b].Id <= s.Buildings[b - 1].Id) Assert.Fail("building " + s.Buildings[b].Id + " in tick " + s.Tick);
            }
        }

        [Test]
        public void TheSiteScoreIsTheSumOfThePreview()
        {
            var session = new MatchSession(MapLayout.Badlands, 4, 5, 0, TestWorld.LoadDefs()) { BotPlaysHuman = true };
            for (int i = 0; i < 2500; i++) session.Step();
            var m = session.Match;
            var hall = m.State.Map.TownHalls[0];
            foreach (var id in new[] { "saloon", "smithy", "windmill", "livery" }) TestWorld.CompleteBuilding(m, 0, id, hall.X + 40, hall.Y + 40);
            TestWorld.CompleteBuilding(m, 0, "house", hall.X + 43, hall.Y + 40);
            var sum = new Modifiers.PreviewSum();
            int different = 0;
            for (int def = 0; def < m.Defs.buildings.Count; def++)
            {
                sum.Prepare(m.State, m.Defs, 0, def);
                for (int y = hall.Y - 12; y <= hall.Y + 46; y += 2)
                    for (int x = hall.X - 12; x <= hall.X + 46; x += 1)
                    {
                        int plain = 0;
                        foreach (var p in Modifiers.Preview(m.State, m.Defs, 0, def, new TilePos(x, y))) plain += p.Percent;
                        if (plain != 0) different++;
                        if (plain != sum.At(x, y)) Assert.Fail(m.Defs.buildings[def].id + " at " + x + "," + y + ": " + sum.At(x, y) + " for " + plain);
                    }
            }
            Assert.Greater(different, 20, "some sites had something to score");
        }
    }
}
