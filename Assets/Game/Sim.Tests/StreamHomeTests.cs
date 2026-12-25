using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>The core game's Home order: every soldier walks back along its trail and clears the town, new ones stay, and a trail sends all out again.</summary>
    public class StreamHomeTests
    {
        static Match New()
        {
            return new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.Badlands, 1), Seed = 1, TeamSize = 5, HouseRules = "stream" }, TestWorld.LoadDefs());
        }

        static Building Sheriff(Match m, int player)
        {
            var s = m.State;
            int def = DefIndex.Building(m.Defs, "sheriff");
            var hall = s.Map.TownHalls[player];
            for (int r = 4; r < 16; r++)
                for (int y = -r; y <= r; y++)
                    for (int x = -r; x <= r; x++)
                    {
                        var at = new TilePos(hall.X + x, hall.Y + y);
                        if (Placement.Validate(s, m.Defs, player, def, at) != PlacementResult.Ok) continue;
                        m.Enqueue(new PlaceBuilding { Player = player, Def = def, Origin = at });
                        m.Tick();
                        var b = s.Buildings.Last(o => o.Owner == player && o.Def == def);
                        b.BuildProgress = m.Defs.buildings[def].buildTicks;
                        for (int i = 0; i < 600 && !Stream.Works(m.Defs, b); i++) m.Tick();
                        return b;
                    }
            Assert.Fail("no room for a Sheriff");
            return null;
        }

        static void House(Match m, int x, int y)
        {
            int def = DefIndex.Building(m.Defs, "house");
            var b = new Building { Id = m.State.NextEntityId++, Owner = 0, Def = def, Origin = new TilePos(x, y), Hp = 1000, Complete = true };
            m.State.Buildings.Add(b);
            m.State.Occupancy.Set(b, m.Defs.buildings[def]);
        }

        static List<Unit> Soldiers(Match m, int player) { return m.State.Units.Where(u => u.Owner == player && !u.IsHero && u.Hp > 0).ToList(); }

        static void Order(Match m, bool on) { m.Enqueue(new ComeHome { Player = 0, On = on }); m.Tick(); }

        // A soldier this many percent of the way from its town to the other hall, on the trail.
        static Unit Far(Match m, Building b, int lane, int percent)
        {
            var w = m.State.Map.Lanes[lane].Waypoints.Select(Geo.TileCenter).ToList();
            if (Lanes.Backwards(m.State, lane, b.Owner)) w.Reverse();
            double left = 0;
            for (int k = 0; k + 1 < w.Count; k++) left += System.Math.Sqrt(Geo.DistSq(w[k], w[k + 1]));
            left *= percent / 100.0;
            int i = 0;
            for (; i + 2 < w.Count && left > System.Math.Sqrt(Geo.DistSq(w[i], w[i + 1])); i++) left -= System.Math.Sqrt(Geo.DistSq(w[i], w[i + 1]));
            double part = left / System.Math.Sqrt(Geo.DistSq(w[i], w[i + 1]));
            var at = new TilePos((int)(w[i].X + (w[i + 1].X - w[i].X) * part) / Geo.Tile, (int)(w[i].Y + (w[i + 1].Y - w[i].Y) * part) / Geo.Tile);
            return Stream.Field(m.State, m.Defs, b, lane, DefIndex.Unit(m.Defs, m.Defs.buildings[b.Def].unlocksUnit), at);
        }

        // How far (milli-tiles) the point is from the nearest of the trail's straight parts.
        static double Off(Match m, int lane, Vec2i p)
        {
            var w = m.State.Map.Lanes[lane].Waypoints;
            double best = double.MaxValue;
            for (int k = 0; k + 1 < w.Length; k++)
            {
                Vec2i a = Geo.TileCenter(w[k]), b = Geo.TileCenter(w[k + 1]);
                double dx = b.X - a.X, dy = b.Y - a.Y, t = System.Math.Max(0, System.Math.Min(1, ((p.X - a.X) * dx + (p.Y - a.Y) * dy) / System.Math.Max(1, dx * dx + dy * dy)));
                double ox = p.X - a.X - t * dx, oy = p.Y - a.Y - t * dy;
                best = System.Math.Min(best, System.Math.Sqrt(ox * ox + oy * oy));
            }
            return best;
        }

        [Test]
        public void EverySoldierWalksHomeAlongItsTrailAndOutAgain([Values(0, 1, 2)] int lane)
        {
            var m = New();
            var s = m.State;
            var b = Sheriff(m, 0);
            s.Units.RemoveAll(u => u.IsHero); // nobody shoots on the way
            var u1 = Far(m, b, lane, 45);
            Assert.IsFalse(Defence.InZone(s, m.Defs, 0, u1.Pos), "it starts outside the town");
            Order(m, true);
            int speed = UnitStats.Of(s, m.Defs, u1).speed;
            for (int i = 0; i < 3000 && !Defence.InZone(s, m.Defs, 0, u1.Pos); i++)
            {
                var was = u1.Pos;
                m.Tick();
                Assert.Greater(u1.Hp, 0);
                Assert.Less(Geo.DistSq(was, u1.Pos), 4L * (speed + 200) * (speed + 200), "it walks, it does not jump");
                if (!Stream.NearTown(s, m.Defs, 0, u1.Pos)) Assert.Less(Off(m, lane, u1.Pos), 7000, "along its own trail, tick " + s.Tick);
            }
            Assert.IsTrue(Defence.InZone(s, m.Defs, 0, u1.Pos), "it is home");
            for (int i = 0; i < 300; i++) m.Tick();
            Assert.IsTrue(Soldiers(m, 0).All(u => Defence.InZone(s, m.Defs, 0, u.Pos)), "it stays, and so do the new ones");
            Assert.Greater(Soldiers(m, 0).Count, 1, "new soldiers go on coming");

            foreach (var c in StreamOrders.AllTo(s, 0, lane)) m.Enqueue(c);
            for (int i = 0; i < 1500; i++) m.Tick();
            Assert.IsTrue(!Stream.IsHome(s, 0) && Soldiers(m, 0).Any(u => !Stream.NearTown(s, m.Defs, 0, u.Pos)), "a trail sends them out again");
        }

        [Test]
        public void TheyDriveOutWhoeverStandsInTheTown()
        {
            var m = New();
            var s = m.State;
            var b = Sheriff(m, 0);
            var theirs = Sheriff(m, 1);
            s.Units.Clear();
            foreach (var h in s.Heroes) h.UnitId = 0;
            var army = Enumerable.Range(0, 12).Select(i => Far(m, b, 1, 45)).ToList();
            var hall = Defence.HallCentre(s, m.Defs, 0);
            var raider = Stream.Field(s, m.Defs, theirs, 1, DefIndex.Unit(m.Defs, m.Defs.buildings[theirs.Def].unlocksUnit), new TilePos(hall.X / Geo.Tile + 5, hall.Y / Geo.Tile + 5));
            raider.Hp = raider.MaxHp = 100000000;
            raider.StunTicks = 100000; // it stands there and takes it
            Order(m, true);
            for (int i = 0; i < 1500; i++) m.Tick();
            Assert.GreaterOrEqual(army.Count(u => u.Hp > 0 && u.TargetEntityId == raider.Id), 8, "the army is back and fights the raider");
        }

        [Test]
        public void TheyGoRoundTheHousesToARaiderBehindThem()
        {
            var m = New();
            var s = m.State;
            var b = Sheriff(m, 0);
            var theirs = Sheriff(m, 1);
            s.Units.Clear();
            foreach (var h in s.Heroes) h.UnitId = 0;
            var c = Defence.HallCentre(s, m.Defs, 0);
            var at = new TilePos(c.X / Geo.Tile + 9, c.Y / Geo.Tile + 9);
            // Two rows of houses that meet between the hall and the raider: nobody at the hall has a straight way.
            for (int k = -4; k < 4; k += 2) { House(m, at.X + k, at.Y - 4); House(m, at.X - 4, at.Y + k); }
            int kind = DefIndex.Unit(m.Defs, m.Defs.buildings[b.Def].unlocksUnit);
            var raider = Stream.Field(s, m.Defs, theirs, 1, kind, at);
            raider.Hp = raider.MaxHp = 100000000;
            raider.StunTicks = 100000;
            Assert.IsTrue(Defence.InZone(s, m.Defs, 0, raider.Pos), "the raider stands in the town");
            var army = Enumerable.Range(0, 12).Select(i => Stream.Field(s, m.Defs, b, 1, kind, new TilePos(c.X / Geo.Tile - 4, c.Y / Geo.Tile - 4))).ToList();
            Order(m, true);
            for (int i = 0; i < 600; i++) m.Tick();
            Assert.GreaterOrEqual(army.Count(u => u.TargetEntityId == raider.Id), 8, "they go round the houses and fight the raider");
        }

        [Test]
        public void NobodyNewIsShutInBetweenTheHouses()
        {
            var m = New();
            var s = m.State;
            var b = Sheriff(m, 0);
            Order(m, true);
            var c = Defence.HallCentre(s, m.Defs, 0);
            int x = c.X / Geo.Tile, y = c.Y / Geo.Tile;
            for (int k = -8; k < 8; k += 2) { House(m, x + k, y - 8); House(m, x + k, y + 6); House(m, x - 8, y + k); House(m, x + 6, y + k); } // all round the hall
            var u = Stream.Field(s, m.Defs, b, 1, DefIndex.Unit(m.Defs, m.Defs.buildings[b.Def].unlocksUnit), new TilePos(x + 4, y + 4));
            Assert.AreNotEqual(FlowField.Unreachable, FlowField.GetLane(s, m.Defs, 0, 1).Cost(new TilePos(u.Pos.X / Geo.Tile, u.Pos.Y / Geo.Tile)), "it has a way out onto its trail");
        }

        [Test]
        public void ASoldierInAFightTurnsRound()
        {
            var m = New();
            var s = m.State;
            var b = Sheriff(m, 0);
            var theirs = Sheriff(m, 1);
            s.Units.Clear();
            foreach (var h in s.Heroes) h.UnitId = 0;
            var mine = Far(m, b, 1, 50);
            var foe = Stream.Field(s, m.Defs, theirs, 1, mine.Def, new TilePos(mine.Pos.X / Geo.Tile, mine.Pos.Y / Geo.Tile));
            mine.Hp = foe.Hp = mine.MaxHp = foe.MaxHp = 1000000;
            foe.StunTicks = 100000;
            for (int i = 0; i < 20; i++) m.Tick();
            Assert.AreEqual(foe.Id, mine.TargetEntityId, "they fight");
            var at = mine.Pos;
            Order(m, true);
            for (int i = 0; i < 100; i++) m.Tick();
            Assert.Greater(Geo.DistSq(at, mine.Pos), 9L * Geo.Tile * Geo.Tile, "it leaves the fight and walks");
        }

        [Test]
        public void TheOrderIsSavedAndOnlyForTheCoreGame()
        {
            var m = New();
            Order(m, true);
            var c = (ComeHome)CommandText.Parse(CommandText.Write(new ComeHome { Player = 1, On = true }));
            Assert.IsTrue(c.On && c.Player == 1, "it travels as text, for LAN and saves");
            Assert.IsTrue(Stream.IsHome(m.State, 0) && !Stream.IsHome(m.State, 1));
            ulong was = m.Checksum();
            Order(m, false);
            Assert.IsFalse(Stream.IsHome(m.State, 0));
            Assert.AreNotEqual(was, m.Checksum());

            var old = new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.Badlands, 1), Seed = 1, TeamSize = 5 }, TestWorld.LoadDefs());
            int target = old.State.Players[0].TargetId;
            Order(old, true);
            Assert.AreEqual(target, old.State.Players[0].TargetId);
        }
    }
}
