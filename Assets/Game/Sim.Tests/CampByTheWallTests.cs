using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>
    /// The core game (owner, 24 Dec: "outposts near the city wall sometimes interfere in zoning and placing buildings", and by
    /// those the gathering camps): the Town Wall goes round a gathering spot, never through it. Measured on every offered map,
    /// several seeds, both towns.
    /// </summary>
    public class CampByTheWallTests
    {
        const int Seeds = 24;
        static readonly string[] Camps = { "homestead", "lumbercamp", "mine", "quarry" };

        static Match New(MapLayout layout, int seed)
        {
            var m = new Match(new MatchSetup { Map = MapGenerator.Create(layout, seed), Seed = seed, TeamSize = 1, HouseRules = "stream" }, TestWorld.LoadDefs());
            foreach (var p in m.State.Players) p.Wood = p.Stone = p.Gold = p.Food = 90000000;
            return m;
        }

        static int CampOf(Match m, Resource kind) { return TestWorld.Def(m, Camps[(int)kind - (int)Resource.Food]); }

        // Every place a camp can stand at the spot: wholly on its claim area.
        static List<TilePos> Sites(Match m, ResourcePoint p)
        {
            int r = m.Defs.gather.claimRadius;
            var list = new List<TilePos>();
            for (int y = p.Pos.Y - r; y < p.Pos.Y + r; y++) for (int x = p.Pos.X - r; x < p.Pos.X + r; x++) list.Add(new TilePos(x, y));
            return list;
        }

        // What a walk from the hall reaches when it may cross neither a wall section, a gate nor a building.
        static HashSet<TilePos> Reached(Match m, int player)
        {
            var s = m.State;
            var seen = new HashSet<TilePos>();
            var open = new Stack<TilePos>();
            var h = s.Map.TownHalls[player];
            for (int d = -1; d <= 4; d++) { open.Push(new TilePos(h.X + d, h.Y - 1)); open.Push(new TilePos(h.X - 1, h.Y + d)); }
            while (open.Count > 0)
            {
                var t = open.Pop();
                if (!s.Map.InBounds(t.X, t.Y) || s.Occupancy.BuildingAt(t) != 0 || !seen.Add(t)) continue;
                for (int k = 0; k < 4; k++) open.Push(new TilePos(t.X + new[] { 1, -1, 0, 0 }[k], t.Y + new[] { 0, 0, 1, -1 }[k]));
            }
            return seen;
        }

        static void Put(Match m, int player, int def, TilePos at)
        {
            var b = new Building { Id = m.State.NextEntityId++, Owner = player, Def = def, Origin = at, Hp = m.Defs.buildings[def].hp, Complete = true };
            m.State.Buildings.Add(b);
            m.State.Occupancy.Set(b, m.Defs.buildings[def]);
        }

        // Two tiles outside the section of player 1's wall that is farthest from every gate.
        static TilePos OutsideTheWall(Match m, List<Building> gates)
        {
            var s = m.State; var d = m.Defs;
            var hall = Defence.HallCentre(s, d, 1);
            // The section farthest from every gate with open ground two tiles outside it.
            Building section = null; TilePos spot = default; long far = -1;
            foreach (var b in s.Buildings)
            {
                if (b.Owner != 1 || b.Def != Walls.WallDef(s)) continue;
                long apart = gates.Min(g => Geo.DistSq(Geo.TileCenter(g.Origin), Geo.TileCenter(b.Origin)));
                for (int k = 0; k < 4; k++)
                {
                    int dx = new[] { 1, -1, 0, 0 }[k], dy = new[] { 0, 0, 1, -1 }[k];
                    TilePos near = new TilePos(b.Origin.X + dx, b.Origin.Y + dy), at = new TilePos(b.Origin.X + 2 * dx, b.Origin.Y + 2 * dy);
                    if (!s.Map.InBounds(at.X, at.Y) || s.Occupancy.BuildingAt(near) != 0 || s.Occupancy.BuildingAt(at) != 0) continue;
                    if (Walls.Behind(s, d, 1, Geo.TileCenter(at)) || Geo.DistSq(Geo.TileCenter(at), hall) < Geo.DistSq(Geo.TileCenter(b.Origin), hall)) continue;
                    if (apart > far) { far = apart; section = b; spot = at; }
                }
            }
            Assert.IsNotNull(section);
            return spot;
        }

        // Owner, 26 Dec: "heroes should also attack walls to let soldiers in".
        [Test]
        public void AHeroBreaksTheWallToo()
        {
            var m = New(MapLayout.Badlands, 1);
            var s = m.State; var d = m.Defs;
            m.Tick();
            FortSystem.RaiseAll(s, d, 1, 1);
            m.Tick();
            var spot = OutsideTheWall(m, s.Buildings.FindAll(b => b.Owner == 1 && Walls.IsGateDef(s, b.Def)));
            var u = s.Units.Find(x => x.IsHero && x.Owner == 0);
            Assert.IsNotNull(u);
            u.Pos = Geo.TileCenter(spot); u.MaxHp = u.Hp = 1000000;
            int hits = 0;
            for (int i = 0; i < 100; i++) { m.Tick(); if (s.Buildings.Exists(b => b.Id == u.TargetEntityId && Walls.IsPieceDef(s, b.Def))) hits++; }
            Assert.Greater(hits, 50, "it stays and hits the wall");
            Assert.IsTrue(s.Buildings.Exists(b => b.Owner == 1 && Walls.IsPieceDef(s, b.Def) && b.Hp < FortSystem.SectionMaxHp(s, d, b)) || !Walls.Enclosed(s, d, 1), "a section is hurt or gone");
        }

        // Owner, 26 Dec: soldiers attack the Town Wall itself instead of bunching up at its gates.
        [Test]
        public void SoldiersAttackTheWallWhereTheyStandAndWalkInThroughTheHole()
        {
            var m = New(MapLayout.Badlands, 1);
            var s = m.State; var d = m.Defs;
            m.Tick();
            TestWorld.NoHeroes(m);
            FortSystem.RaiseAll(s, d, 1, 1);
            m.Tick();
            Assert.IsTrue(Walls.Enclosed(s, d, 1), "closed");
            var gates = s.Buildings.FindAll(b => b.Owner == 1 && Walls.IsGateDef(s, b.Def));
            var spot = OutsideTheWall(m, gates);
            var units = new List<Unit>();
            for (int i = 0; i < 4; i++) { var u = TestWorld.SpawnUnit(m, 0, "deputy", spot); u.MaxHp = u.Hp = 1000000; units.Add(u); }
            for (int i = 0; i < 30; i++) m.Tick();
            Assert.IsTrue(units.TrueForAll(u => s.Buildings.Exists(b => b.Id == u.TargetEntityId && b.Def == Walls.WallDef(s))), "each hits a section of the wall");
            for (int i = 0; i < 3000 && Walls.Enclosed(s, d, 1); i++) m.Tick();
            Assert.IsFalse(Walls.Enclosed(s, d, 1), "the wall breaks");
            Assert.IsTrue(gates.TrueForAll(g => s.Buildings.Contains(g) && g.Hp > 0), "no gate was needed");
            int standing = s.Buildings.Count(b => b.Owner == 1 && Walls.IsPieceDef(s, b.Def));
            for (int i = 0; i < 100; i++) m.Tick();
            Assert.GreaterOrEqual(s.Buildings.Count(b => b.Owner == 1 && Walls.IsPieceDef(s, b.Def)), standing - 1, "with a hole open nobody stays to pull the rest down");
        }

        [Test]
        public void TheWallClosesWhereTheIdleBuilderStands()
        {
            foreach (var layout in new[] { MapLayout.Badlands, MapLayout.AshfallCaldera })
                for (int k = 0; k < 4; k++)
                {
                    var m = New(layout, 1);
                    var s = m.State;
                    var line = BotWalls.TownWallOutline(s, m.Defs, 0).Select(kv => kv.Key).ToList();
                    var stood = line[k * line.Count / 4];
                    var builder = s.Builders.First(b => b.Owner == 0);
                    builder.Pos = Geo.TileCenter(stood); // where its last camp left it
                    m.Enqueue(new BuyTownWall { Player = 0 });
                    for (int t = 0; t < 2500 && line.Any(x => s.Occupancy.BuildingAt(x) == 0); t++) m.Tick();
                    Assert.IsEmpty(line.Where(x => s.Occupancy.BuildingAt(x) == 0).Select(x => x.X + "," + x.Y), layout + ": the wall closes though the builder stood on " + stood.X + "," + stood.Y);
                    Assert.IsTrue(Placement.InZone(s, m.Defs, 0, new TilePos(builder.Pos.X / Geo.Tile, builder.Pos.Y / Geo.Tile)), layout + ": and the builder is inside");
                }
        }

        [TestCase(MapLayout.Badlands)]
        [TestCase(MapLayout.Splitwater)]
        [TestCase(MapLayout.LongwinterHollow)]
        [TestCase(MapLayout.BitterFlats)]
        [TestCase(MapLayout.AshfallCaldera)]
        public void TheWallGoesRoundEveryGatheringSpot(MapLayout layout)
        {
            int cut = 0, onLine = 0, sites = 0, lost = 0, holes = 0, inside = 0, near = 0;
            for (int seed = 1; seed <= Seeds; seed++)
                for (int player = 0; player < 2; player++)
                    for (int level = 0; level <= 1; level++)
                    {
                        var m = New(layout, seed);
                        var s = m.State;
                        if (level > 0) FortSystem.RaiseAll(s, m.Defs, player, 1);
                        var line = new HashSet<TilePos>(BotWalls.TownWallOutline(s, m.Defs, player).Select(kv => kv.Key));
                        for (int i = 0; i < s.Map.ResourcePoints.Length; i++)
                        {
                            var p = s.Map.ResourcePoints[i];
                            if (!line.Any(t => System.Math.Max(System.Math.Abs(t.X - p.Pos.X), System.Math.Abs(t.Y - p.Pos.Y)) <= 6)) continue;
                            near++;
                            var spot = Sites(m, p);
                            var why = spot.Select(t => Placement.Validate(s, m.Defs, player, CampOf(m, p.Kind), t)).ToList();
                            int no = why.Count(r => r == PlacementResult.OnWallLine);
                            sites += spot.Count; onLine += no;
                            if (no > 0) cut++;
                            if (Placement.Reserved(s, m.Defs, player, p.Pos)) inside++;
                            TestContext.WriteLine(layout + " seed " + seed + " side " + player + " wall " + level + " " + p.Kind + " " + p.Pos.X + "," + p.Pos.Y + " tier " + p.Tier + ": "
                                + string.Join(" ", why.GroupBy(r => r).Select(g => g.Key + "=" + g.Count())));
                        }
                    }
            // A camp on every spot there is by the wall, before it is bought: what else may be built, and the wall that then goes up.
            for (int seed = 1; seed <= Seeds; seed++)
                for (int player = 0; player < 2; player++)
                {
                    var m = New(layout, seed);
                    var s = m.State;
                    int tower = TestWorld.Def(m, "watchtower");
                    var map = s.Map;
                    var line = BotWalls.TownWallOutline(s, m.Defs, player).Select(kv => kv.Key).ToList();
                    var all = Enumerable.Range(0, map.Width * map.Height).Select(i => new TilePos(i % map.Width, i / map.Width)).Where(t => Placement.InZone(s, m.Defs, player, t)).ToList();
                    var ok = all.Where(t => Placement.Validate(s, m.Defs, player, tower, t) == PlacementResult.Ok).ToList();
                    int camps = 0;
                    foreach (var p in map.ResourcePoints)
                    {
                        if (!line.Any(t => System.Math.Max(System.Math.Abs(t.X - p.Pos.X), System.Math.Abs(t.Y - p.Pos.Y)) <= 6)) continue;
                        // The place nearest the line that is allowed.
                        var free = Sites(m, p).Where(t => Placement.Validate(s, m.Defs, player, CampOf(m, p.Kind), t) == PlacementResult.Ok)
                            .OrderBy(t => line.Min(l => (l.X - t.X) * (l.X - t.X) + (l.Y - t.Y) * (l.Y - t.Y))).ToList();
                        if (free.Count == 0) continue;
                        Put(m, player, CampOf(m, p.Kind), free[0]);
                        camps++;
                    }
                    lost += ok.Count(t => s.Occupancy.BuildingAt(t) == 0 && Placement.Validate(s, m.Defs, player, tower, t) != PlacementResult.Ok);
                    int before = s.Buildings.Count(b => Gathering.IsCamp(m.Defs, b.Def) && b.Hp > 0);
                    FortSystem.RaiseAll(s, m.Defs, player, 1);
                    Assert.AreEqual(before, s.Buildings.Count(b => Gathering.IsCamp(m.Defs, b.Def) && b.Hp > 0), "the camps still stand");
                    var f = FortSystem.Side(s, player);
                    var walk = Reached(m, player);
                    bool open = walk.Contains(new TilePos(map.Width / 2, map.Height / 2)) || walk.Count > 2000;
                    if (open) holes++;
                    foreach (var t in f.Ring) if (s.Occupancy.BuildingAt(t) == 0) holes++;
                    TestContext.WriteLine(layout + " seed " + seed + " side " + player + ": " + camps + " camps, ring " + f.Ring.Count + " gates " + f.Gate.Count(x => x) + " inside " + walk.Count + (open ? " OPEN" : ""));
                }
            TestContext.WriteLine("TOTAL " + layout + ": spots by the wall " + near + ", cut by the line " + cut + ", inside " + inside + "; camp places " + sites + ", refused on the line " + onLine + "; tiles a camp takes from other buildings " + lost + "; holes " + holes);
            Assert.AreEqual(0, onLine, "camp places refused because of the wall's line");
            Assert.AreEqual(0, lost, "tiles beside a camp where a tower is no longer allowed");
            Assert.AreEqual(0, holes, "holes in the wall");
        }

        [Test]
        public void AWallBoughtBeforeThisRuleKeepsItsLineInASave()
        {
            var live = new MatchSession(MapLayout.Badlands, 5, 1, 0, TestWorld.LoadDefs(), houseRules: "stream");
            var s = live.Match.State;
            FortSystem.RaiseAll(s, live.Match.Defs, 0, 1);
            // As an older save has it: the wall one tile short of today's line at one place.
            var f = FortSystem.Side(s, 0);
            int i = f.Ring.FindIndex(t => t.X == 0);
            var was = f.Ring[i];
            f.Ring[i] = new TilePos(0, was.Y - 1);
            var loaded = SaveFile.Load(SaveFile.Parse(SaveFile.From(live).Write()), TestWorld.LoadDefs(), out var error);
            Assert.IsNotNull(loaded, error);
            int tower = TestWorld.Def(loaded.Match, "watchtower");
            Assert.IsTrue(FortSystem.OnWallLine(loaded.Match.State, loaded.Match.Defs, 0, tower, f.Ring[i]), "the wall as it stands");
            Assert.IsFalse(FortSystem.OnWallLine(loaded.Match.State, loaded.Match.Defs, 0, tower, was), "not today's line");
        }
    }
}
