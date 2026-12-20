using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>
    /// Ancient Elves: the Lattice (Spires, triangles, what the ground inside gives), Recall and the Sweep, the bot, saves,
    /// and that other matches are untouched.
    /// </summary>
    public class LatticeTests
    {
        const string Race = "ancient_elf";

        static Match NewMatch(GameDefs d, string race0 = Race, string race1 = "human", MapLayout layout = MapLayout.ThreeLanes, int team = 1, int seed = 1)
        {
            return new Match(new MatchSetup { Map = MapGenerator.Create(layout, seed), Seed = seed, TeamSize = team,
                Comps = new[] { TeamComps.Classic, TeamComps.Classic }, Races = new[] { race0, race1 } }, d);
        }

        static void Run(Match m, int ticks) { for (int i = 0; i < ticks; i++) m.Tick(); }

        static void Rich(Match m) { foreach (var p in m.State.Players) { p.Wood = 5000000; p.Gold = 5000000; p.Food = 5000000; } }

        static Building Add(Match m, int player, string id, TilePos origin)
        {
            var s = m.State;
            int def = DefIndex.Building(m.Defs, id);
            var bd = m.Defs.buildings[def];
            var b = new Building { Id = s.NextEntityId++, Owner = player, Def = def, Origin = origin, Hp = bd.hp, BuildProgress = bd.buildTicks, Complete = true, HandSet = true };
            s.Buildings.Add(b);
            s.Occupancy.Set(b, bd);
            return b;
        }

        // Clears a square of ground round the hall of everything but the hall, so the sites are known.
        static TilePos ClearGround(Match m, int player)
        {
            var s = m.State;
            var hall = s.Map.TownHalls[player];
            for (int y = hall.Y - 9; y <= hall.Y + 11; y++)
                for (int x = hall.X - 9; x <= hall.X + 11; x++)
                    if (s.Map.InBounds(x, y)) s.Map.Tiles[y * s.Map.Width + x] = Terrain.Grass;
            return hall;
        }

        // Three finished Spires round the hall, set by command.
        static Match Closed(GameDefs d, out TilePos hall, string race1 = "human", MapLayout layout = MapLayout.ThreeLanes, int team = 1)
        {
            var m = NewMatch(d, Race, race1, layout, team);
            Rich(m);
            hall = ClearGround(m, 0);
            foreach (var t in Corners(m, hall)) m.Enqueue(new RaiseSpire { Player = 0, At = t });
            Run(m, d.lattice.spire.buildTicks + 2);
            Assert.AreEqual(3, Lattice.Spires(m.State, m.Defs, 0).Count, "three Spires stand");
            return m;
        }

        static TilePos[] Corners(Match m, TilePos hall)
        {
            return new[] { new TilePos(hall.X - 4, hall.Y - 4), new TilePos(hall.X + 6, hall.Y - 3), new TilePos(hall.X - 2, hall.Y + 5) };
        }

        static Building SpireAt(Match m, TilePos t) { return Lattice.Spires(m.State, m.Defs, 0).First(b => b.Origin.X == t.X && b.Origin.Y == t.Y); }

        static void Near(Building b, Unit u) { u.Pos = new Vec2i(b.Origin.X * Geo.Tile + 500, b.Origin.Y * Geo.Tile + 1500); }

        [Test]
        public void TheShippedNumbersAreValidAndBadOnesAreReported()
        {
            var d = TestWorld.LoadDefs();
            Assert.IsNotNull(d.lattice);
            CollectionAssert.IsEmpty(DefIndex.Validate(d));
            d.lattice.payEveryTicks = 0;
            d.lattice.spire.width = 2;
            d.lattice.sweepMax = 0;
            d.lattice.minAreaTiles = 500;
            Assert.AreEqual(4, DefIndex.Validate(d).Count);
            var race = d.races.races.First(r => r.id == Race);
            Assert.IsTrue(race.locked); Assert.IsNotEmpty(race.lockedText);
        }

        [Test]
        public void AMatchWithoutTheRaceKeepsNoLatticeStateAndTheSameChecksum()
        {
            var with = TestWorld.LoadDefs();
            var without = TestWorld.LoadDefs();
            without.lattice = null;
            var a = NewMatch(with, "human", "orc");
            var b = NewMatch(without, "human", "orc");
            Run(a, 1500); Run(b, 1500);
            Assert.AreEqual(b.Checksum(), a.Checksum());
            Assert.IsFalse(Lattice.Any(a.State));
        }

        [Test]
        public void ThreeSpiresCloseATriangleThatPaysMendsAndOpensWhenOneFalls()
        {
            var d = TestWorld.LoadDefs();
            var m = NewMatch(d);
            var s = m.State;
            Rich(m);
            var hall = ClearGround(m, 0);
            var at = Corners(m, hall);
            Assert.AreEqual(LatticeResult.NotYours, Lattice.CheckSpire(s, d, 1, at[0]));
            Assert.AreEqual(LatticeResult.Occupied, Lattice.CheckSpire(s, d, 0, hall));
            Assert.AreEqual(LatticeResult.TooFar, Lattice.CheckSpire(s, d, 0, new TilePos(s.Map.Width / 2, s.Map.Height / 2)));
            int wood = s.Players[0].Wood;
            m.Enqueue(new RaiseSpire { Player = 0, At = at[0] });
            m.Enqueue(new RaiseSpire { Player = 0, At = at[1] });
            m.Tick();
            Assert.AreEqual(wood - 2 * d.lattice.spire.costWood * 1000, s.Players[0].Wood);
            Assert.AreEqual(0, s.Builders[0].Queue.Count, "no builder needed");
            Run(m, d.lattice.spire.buildTicks + 1);
            Assert.AreEqual(0, Lattice.Triangles(s, d, 0), "two Spires close nothing");
            Assert.AreEqual(0, Lattice.GoldPerMinute(s, d, 0));
            m.Enqueue(new RaiseSpire { Player = 0, At = at[2] });
            Run(m, d.lattice.spire.buildTicks + 2);
            Assert.AreEqual(1, Lattice.Triangles(s, d, 0));
            Assert.IsTrue(Lattice.Covers(s, d, 0, hall.X + 1, hall.Y + 1), "the hall is inside");
            Assert.IsFalse(Lattice.Covers(s, d, 0, hall.X + 8, hall.Y + 8));
            int tiles = Lattice.TilesInside(s, d, 0), rate = Lattice.GoldPerMinute(s, d, 0);
            Assert.Greater(tiles, 40);
            Assert.AreEqual(System.Math.Min(d.lattice.maxGoldPerMinute, tiles * d.lattice.goldPer100TilesPerMinute / 100), rate);
            int paid = s.Lattice.GoldPaid[0];
            var h = s.Buildings.First(b => b.Owner == 0 && b.Def == DefIndex.Building(d, Placement.TownHallId));
            h.Hp /= 2;
            int hurt = h.Hp;
            Run(m, 600);
            Assert.That(s.Lattice.GoldPaid[0] - paid, Is.InRange(rate * 980, rate * 1020), "a minute's gold");
            Assert.Greater(h.Hp, hurt, "the hall mends");
            TestContext.Out.WriteLine("one triangle: " + tiles + " tiles, " + rate + " gold a minute");

            SpireAt(m, at[0]).Hp = 0;
            m.Tick();
            Assert.AreEqual(0, Lattice.Triangles(s, d, 0), "one broken Spire opens it");
            Assert.IsFalse(Lattice.Covers(s, d, 0, hall.X + 1, hall.Y + 1));
            Assert.AreEqual(1, s.Lattice.Fallen.Count, "and the town remembers where");
            Assert.AreEqual(PlacementResult.UnknownBuilding, Placement.Validate(s, d, 0, Lattice.SpireDef(d), at[0]), "never from the build bar");
        }

        [Test]
        public void TowersInsideReachFurtherAndFightersFormedInsideCarryAShield()
        {
            var d = TestWorld.LoadDefs();
            var m = Closed(d, out var hall);
            var s = m.State;
            var inside = Add(m, 0, "watchtower", new TilePos(hall.X + 1, hall.Y - 2));
            var outside = Add(m, 0, "watchtower", new TilePos(hall.X + 9, hall.Y + 9));
            Assert.AreEqual(d.buildings[inside.Def].towerRange * d.lattice.towerRangePercent / 100, Lattice.RangeBonus(s, d, inside));
            Assert.AreEqual(0, Lattice.RangeBonus(s, d, outside));

            var u = s.Units.First(x => x.Owner == 0);
            u.Pos = Geo.TileCenter(new TilePos(hall.X + 1, hall.Y - 1));
            Lattice.Spawned(s, d, u);
            int shield = Lattice.ShieldOf(s, u.Id);
            Assert.AreEqual(u.MaxHp * d.lattice.shieldPercent / 100, shield);
            var damage = new int[s.Units.Count];
            int i = s.Units.IndexOf(u);
            damage[i] = shield + 7;
            Lattice.Soak(s, damage);
            Assert.AreEqual(7, damage[i], "the shield takes the rest");
            Assert.AreEqual(0, Lattice.ShieldOf(s, u.Id), "and is spent");
        }

        [Test]
        public void AnEnemyWithNothingElseToFightBreaksASpire()
        {
            var d = TestWorld.LoadDefs();
            var m = Closed(d, out var hall);
            var s = m.State;
            var spire = SpireAt(m, Corners(m, hall)[0]);
            var foe = s.Units.First(x => x.Owner == 1);
            Near(spire, foe);
            var def = UnitStats.Of(s, d, foe);
            int at = Lattice.SpireTarget(s, d, foe, def, def.range + 2000, false, null);
            Assert.GreaterOrEqual(at, 0);
            Assert.AreEqual(spire.Id, s.Buildings[at].Id);
            Assert.AreEqual(-1, Lattice.SpireTarget(s, d, foe, def, def.range + 2000, true, null), "a defender leaves them");
        }

        [Test]
        public void RecallStandsAFallenTowerUpForAWhileAndItLeavesNothingBehind()
        {
            var d = TestWorld.LoadDefs();
            var m = Closed(d, out var hall);
            var s = m.State;
            var at = new TilePos(hall.X + 1, hall.Y - 2);
            Assert.AreEqual(LatticeResult.NothingFell, Lattice.CheckRecall(s, d, 0, at));
            Add(m, 0, "watchtower", at).Hp = 0;
            m.Tick();
            Assert.AreEqual(0, s.Occupancy.BuildingAt(at));
            Assert.AreEqual(LatticeResult.Ok, Lattice.CheckRecall(s, d, 0, at));
            Assert.AreEqual(LatticeResult.NotYours, Lattice.CheckRecall(s, d, 1, at));
            int gold = s.Players[0].Gold;
            m.Enqueue(new RecallTower { Player = 0, At = at });
            m.Tick();
            Assert.Less(s.Players[0].Gold, gold);
            var echo = s.Buildings.First(b => b.Id == s.Occupancy.BuildingAt(at));
            Assert.IsTrue(Lattice.IsEcho(d, echo.Def));
            Assert.AreEqual(d.buildings[DefIndex.Building(d, "watchtower")].towerDamage, d.buildings[echo.Def].towerDamage, "the same gun");
            Assert.AreEqual(LatticeResult.Cooling, Lattice.CheckRecall(s, d, 0, at));
            int fallen = s.Lattice.Fallen.Count;
            Run(m, d.lattice.recallTicks + 1);
            Assert.AreEqual(0, s.Occupancy.BuildingAt(at), "it fades");
            Assert.AreEqual(0, s.Lattice.Echoes.Count);
            Assert.AreEqual(fallen, s.Lattice.Fallen.Count, "an echo is not remembered");
            foreach (var b in d.buildings.Where(b => b.id.StartsWith(Lattice.EchoPrefix))) { Assert.AreEqual(0, b.laneTier); Assert.IsTrue(b.prebuilt); }
        }

        [Test]
        public void TheSweepTurnsEnemyFightersForAWhileAndThenTheyGoBack()
        {
            var d = TestWorld.LoadDefs();
            var m = Closed(d, out var hall);
            var s = m.State;
            var at = new TilePos(hall.X + 8, hall.Y + 8);
            var foe = new Unit { Id = s.NextEntityId++, Owner = 1, Def = 0, Slot = 0, Pos = Geo.TileCenter(at), Hp = 100000, MaxHp = 100000, Damage = 1, CooldownTicks = 10, PlainMaxHp = 100000, PlainDamage = 1, Star = 1 };
            s.Units.Add(foe);
            s.Players[1].SlotUnitId[0] = foe.Id;
            var hero = s.Units.First(x => x.Owner == 1 && x.IsHero);
            Assert.AreEqual(LatticeResult.NotYours, Lattice.CheckSweep(s, d, 1, at));
            Assert.AreEqual(LatticeResult.Ok, Lattice.CheckSweep(s, d, 0, at));
            m.Enqueue(new SweepLane { Player = 0, At = at });
            m.Tick();
            Assert.AreEqual(1, foe.Owner, "the warning first");
            for (int i = 0; i < d.lattice.sweepWarningTicks + d.lattice.sweepTicks && foe.Owner == 1; i++) { foe.Pos = Geo.TileCenter(at); hero.Pos = foe.Pos; hero.Hp = hero.MaxHp; m.Tick(); }
            Assert.AreEqual(0, foe.Owner, "it fights for the Lattice now");
            Assert.AreEqual(1, hero.Owner, "a hero never turns");
            Assert.AreEqual(foe.Id, s.Players[1].SlotUnitId[0], "its own town keeps its place");
            Run(m, d.lattice.sweepTurnTicks + 1);
            Assert.AreEqual(1, foe.Owner, "and goes back");
            Assert.AreEqual(0, s.Lattice.Turned.Count);
            Assert.AreEqual(LatticeResult.Cooling, Lattice.CheckSweep(s, d, 0, at));
        }

        static MatchSession Session(GameDefs d, int seed, string a, string b)
        {
            return new MatchSession(MapLayout.Badlands, seed, 5, 0, d, races: new[] { a, b }) { BotPlaysHuman = true };
        }

        // One bot match with the race on both sides of the table, to the end: nothing throws, the bot closes a triangle and
        // the line printed says what it did. A save in the middle comes back by its snapshot and plays on the same.
        [TestCase(Race, "human", 3)]
        [TestCase("orc", Race, 4)]
        public void ABotMatchPlaysToItsEndAndASaveBringsTheLatticeBack(string race0, string race1, int seed)
        {
            var live = Session(TestWorld.LoadDefs(), seed, race0, race1);
            int me = race0 == Race ? 0 : 1;
            var counts = new Dictionary<string, int>();
            live.CommandQueued += (tick, c) => { if (c is RaiseSpire || c is RecallTower || c is SweepLane) { counts.TryGetValue(c.GetType().Name, out int n); counts[c.GetType().Name] = n + 1; } };
            var s = live.Match.State;
            var d = live.Match.Defs;
            int closedAt = -1, most = 0, turned = 0, shielded = 0;
            MatchSession loaded = null;
            while (s.Winner == Winner.None && s.Tick < 30000)
            {
                live.Step();
                if (loaded != null) { loaded.Step(); if (s.Tick == 4600) { Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum(), "plays on the same"); loaded = null; } }
                if (s.Tick % 10 == 0)
                {
                    int t = Lattice.Triangles(s, d, me);
                    if (t > 0 && closedAt < 0) closedAt = s.Tick;
                    if (t > most) most = t;
                    turned = System.Math.Max(turned, s.Lattice.Turned.Count);
                    shielded = System.Math.Max(shielded, s.Lattice.Shields.Count);
                }
                if (s.Tick == 4000)
                {
                    var file = SaveFile.Parse(SaveFile.From(live).Write());
                    loaded = SaveFile.Load(file, TestWorld.LoadDefs(), out string error);
                    Assert.IsNull(error, error);
                    Assert.AreEqual(SaveFile.LoadPath.Snapshot, file.LoadedBy, "restored from the snapshot, not replayed: " + file.LoadReason);
                    Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum());
                    Assert.AreEqual(Lattice.TilesInside(s, d, me), Lattice.TilesInside(loaded.Match.State, loaded.Match.Defs, me));
                }
            }
            TestContext.Out.WriteLine(race0 + " v " + race1 + " seed " + seed + ": ended tick " + s.Tick + " winner " + s.Winner + "; " + string.Join(", ", counts.Select(k => k.Key + " " + k.Value))
                + "; first closed at " + closedAt + ", most triangles " + most + ", gold paid " + s.Lattice.GoldPaid[me] / 1000 + ", most shields " + shielded + ", most turned at once " + turned);
            Assert.AreNotEqual(Winner.None, s.Winner, "the bots finish the match");
            Assert.Greater(closedAt, 0, "the bot closes a triangle");
        }
    }
}
