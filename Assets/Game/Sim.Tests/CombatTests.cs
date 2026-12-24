using System.Collections.Generic;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Player 0's hall covers (12..14, 12..14), player 1's (81..83, 81..83). Neither board holds tokens, so the only
    // units are the ones a test spawns. The open ground around (40, 40) is far from both towns and every point.
    // Tests about who hits whom park every unit (speed 0) so distances stay where the test put them.
    public class CombatTests
    {
        static readonly TilePos HallEdge = new TilePos(15, 13); // dirt ring just east of player 0's hall

        static Match NewMatchWith(System.Action<GameDefs> tweak)
        {
            var defs = TestWorld.LoadDefs();
            if (tweak != null) tweak(defs);
            return new Match(new MatchSetup { OldGame = true, Map = MapGenerator.Create(MapLayout.ThreeLanes, 1), Seed = 1 }, defs);
        }

        static void Parked(GameDefs d) { foreach (var u in d.units) u.speed = 0; }

        static BuildingDef BuildingDefOf(GameDefs d, string id) { return d.buildings[DefIndex.Building(d, id)]; }

        static UnitDef UnitDefOf(GameDefs d, string id) { return d.units[DefIndex.Unit(d, id)]; }

        // A unit at an exact position in milli-tiles.
        static Unit At(Match m, int player, string id, int x, int y)
        {
            var u = TestWorld.SpawnUnit(m, player, id, new TilePos(x / Geo.Tile, y / Geo.Tile));
            u.Pos = new Vec2i(x, y);
            return u;
        }

        static Building Hall(Match m, int player)
        {
            int id = m.State.Occupancy.BuildingAt(m.State.Map.TownHalls[player]);
            return m.State.Buildings.Find(b => b.Id == id);
        }

        static TilePos TileOf(Unit u) { return new TilePos(u.Pos.X / Geo.Tile, u.Pos.Y / Geo.Tile); }

        // Watchtowers (1x1) of the player on every tile of the square ring from (min,min) to (max,max).
        static List<Building> Ring(Match m, int player, int min, int max)
        {
            var towers = new List<Building>();
            for (int y = min; y <= max; y++)
                for (int x = min; x <= max; x++)
                    if (x == min || x == max || y == min || y == max)
                        towers.Add(TestWorld.CompleteBuilding(m, player, "watchtower", x, y));
            return towers;
        }

        [Test] public void MeleeUnitsFightWhenTheyMeet()
        {
            var m = TestWorld.NewMatch();
            var a = TestWorld.SpawnUnit(m, 0, "deputy", new TilePos(40, 40));
            var b = TestWorld.SpawnUnit(m, 1, "deputy", new TilePos(41, 40));
            TestWorld.Run(m, 30);
            Assert.Less(a.Hp, a.MaxHp, "player 0's deputy was hit");
            Assert.Less(b.Hp, b.MaxHp, "player 1's deputy was hit");
        }

        [Test] public void RangedOutranges()
        {
            var m = TestWorld.NewMatch();
            var gun = At(m, 0, "gunslinger", 40500, 40500);
            var dep = At(m, 1, "deputy", 44000, 40500); // 3.5 tiles: inside 4000, outside the deputy's 1200
            int t = 0;
            for (; t < 100 && dep.Hp == dep.MaxHp; t++) m.Tick();
            Assert.Less(dep.Hp, dep.MaxHp, "the gunslinger landed a shot");
            Assert.AreEqual(gun.MaxHp, gun.Hp, "before taking any damage itself (tick " + t + ")");
        }

        [Test] public void RiderPrefersBackLine()
        {
            var m = NewMatchWith(Parked);
            var rider = At(m, 0, "rider", 40500, 40500);
            var lawman = At(m, 0, "deputy", 40500, 40500); // Nearest targeting, same spot: the control
            var dep = At(m, 1, "deputy", 42500, 40500); // 2 tiles
            var gun = At(m, 1, "gunslinger", 40500, 43500); // 3 tiles, longer range
            m.Tick();
            Assert.AreEqual(gun.Id, rider.TargetEntityId, "BackLine picks the longest-ranged enemy in reach");
            Assert.AreEqual(dep.Id, lawman.TargetEntityId, "Nearest picks the closest");
        }

        [Test] public void SparkerSplashes()
        {
            var m = NewMatchWith(Parked);
            var sparker = At(m, 0, "sparker", 40500, 40500);
            var first = At(m, 1, "deputy", 43500, 40500); // 3000 away: the nearest, in range 3500
            var second = At(m, 1, "deputy", 44500, 40500); // 1000 from the first: inside splash 1500
            var friend = At(m, 0, "deputy", 42100, 40500); // 1400 from the first: inside splash, out of everyone's range
            int damage = UnitDefOf(m.Defs, "sparker").damage;
            m.Tick();
            Assert.AreEqual(first.Id, sparker.TargetEntityId);
            Assert.AreEqual(first.MaxHp - damage, first.Hp, "the target is hit once, not again by its own splash");
            Assert.AreEqual(second.MaxHp - damage, second.Hp, "the enemy beside it is splashed by the same attack");
            Assert.AreEqual(friend.MaxHp, friend.Hp, "splash never hurts the attacker's own side");
        }

        [Test] public void TowerShootsUnitsInRange()
        {
            int towerDamage = BuildingDefOf(TestWorld.LoadDefs(), "watchtower").towerDamage;

            var near = NewMatchWith(Parked);
            TestWorld.CompleteBuilding(near, 1, "watchtower", 40, 40);
            var a = TestWorld.SpawnUnit(near, 0, "deputy", new TilePos(44, 40)); // 3500 from the tower's edge
            near.Tick();
            Assert.AreEqual(a.MaxHp - towerDamage, a.Hp, "4 tiles away: shot");

            var far = NewMatchWith(Parked);
            TestWorld.CompleteBuilding(far, 1, "watchtower", 40, 40);
            var b = TestWorld.SpawnUnit(far, 0, "deputy", new TilePos(47, 40)); // 6500: beyond towerRange 5000
            TestWorld.Run(far, 50);
            Assert.AreEqual(b.MaxHp, b.Hp, "7 tiles away: never shot");
        }

        [Test] public void PoweredTowerDoesDoubleAndSplashes()
        {
            var defs = TestWorld.LoadDefs();
            var towerDef = BuildingDefOf(defs, "watchtower");
            var powerMod = towerDef.modifiers.Find(x => x.stat == "TowerDamage" && x.source == "Powered");
            Assert.IsNotNull(powerMod, "defs give the watchtower a Powered TowerDamage bonus");
            int powered = towerDef.towerDamage * (100 + powerMod.percentEach) / 100;
            Assert.AreEqual(2 * towerDef.towerDamage, powered, "the shipped bonus doubles the damage");

            Match Build(bool withPower, out Building tower, out Unit target, out Unit beside, out Unit apart, int splash = 0)
            {
                var m = NewMatchWith(d => { Parked(d); if (splash > 0) d.rules.poweredTowerSplashRadius = splash; });
                if (withPower)
                {
                    TestWorld.CompleteBuilding(m, 1, "generator", 40, 40); // 40..41: touching the tower
                    TestWorld.Give(m, 1, 1000, 100, 0);
                }
                tower = TestWorld.CompleteBuilding(m, 1, "watchtower", 42, 40);
                TestWorld.Run(m, 2); // staff the generator, then power comes on
                target = At(m, 0, "deputy", 45500, 40500); // 2500 from the tower: the nearest
                beside = At(m, 0, "deputy", 46500, 40500); // 1000 from the target
                apart = At(m, 0, "deputy", 47500, 40500); // 2000 from the target, still in tower range
                m.Tick();
                return m;
            }

            var on = Build(true, out var t1, out var a1, out var b1, out var c1);
            Assert.IsTrue(t1.Powered, "the tower is powered");
            Assert.AreEqual(a1.MaxHp - powered, a1.Hp, "powered: double damage to the target");
            Assert.AreEqual(b1.MaxHp - powered, b1.Hp, "powered: splash within 1500 of the target");
            Assert.AreEqual(c1.MaxHp, c1.Hp, "powered: nothing beyond 1500");

            var off = Build(false, out var t2, out var a2, out var b2, out _);
            Assert.IsFalse(t2.Powered);
            Assert.AreEqual(a2.MaxHp - towerDef.towerDamage, a2.Hp, "unpowered: base damage");
            Assert.AreEqual(b2.MaxHp, b2.Hp, "unpowered: no splash");

            // The splash radius is read from defs: shrunk to 500, the unit 1000 from the target is spared.
            Build(true, out var t3, out var a3, out var b3, out _, 500);
            Assert.IsTrue(t3.Powered);
            Assert.AreEqual(a3.MaxHp - powered, a3.Hp);
            Assert.AreEqual(b3.MaxHp, b3.Hp, "outside rules.poweredTowerSplashRadius");
        }

        [Test] public void IncompleteTowerDoesNotShoot()
        {
            Unit Run(bool complete, out Building tower)
            {
                var m = NewMatchWith(Parked);
                tower = TestWorld.CompleteBuilding(m, 1, "watchtower", 40, 40);
                if (!complete) { tower.Complete = false; tower.BuildProgress = 0; } // direct test write: a fresh site
                var u = TestWorld.SpawnUnit(m, 0, "deputy", new TilePos(43, 40)); // 2500: in tower range
                TestWorld.Run(m, 50);
                return u;
            }
            var site = Run(false, out var siteTower);
            Assert.AreEqual(site.MaxHp, site.Hp, "an unfinished tower never shoots");
            Assert.AreEqual(siteTower.Id, site.TargetEntityId, "but it can still be targeted");
            var done = Run(true, out _);
            Assert.Less(done.Hp, done.MaxHp, "the finished tower does");
        }

        [Test] public void DeadUnitsAreRemoved()
        {
            var m = TestWorld.NewMatch();
            var weak = TestWorld.SpawnUnit(m, 0, "deputy", new TilePos(40, 40));
            weak.Hp = 1;
            weak.Slot = 0;
            m.State.Players[0].SlotUnitId[0] = weak.Id; // direct test write: fielded from slot 0
            var enemy = TestWorld.SpawnUnit(m, 1, "deputy", new TilePos(41, 40));
            m.Tick();
            Assert.IsFalse(m.State.Units.Contains(weak), "killed and removed");
            Assert.AreEqual(0, m.State.Players[0].SlotUnitId[0], "its slot is free for the next wave");
            Assert.IsTrue(m.State.Units.Contains(enemy), "the survivor stays");
            Assert.Less(enemy.Hp, enemy.MaxHp, "the dead unit's own hit still landed");
        }

        [Test] public void BlockingBuildingIsAttackedAndRemoved()
        {
            // Towers that do not shoot are plain buildings to the attacker: only being in its way makes one a target.
            var m = NewMatchWith(d => BuildingDefOf(d, "watchtower").towerDamage = 0);
            var s = m.State;
            // One tile clear of player 1's hall: no open path in, and the hall beyond a deputy's reach over the wall.
            var towers = Ring(m, 1, 79, 85);
            foreach (var t in towers) t.Hp = 1; // direct test write: crumbling
            var u = TestWorld.SpawnUnit(m, 0, "deputy", HallEdge);
            int version = s.Occupancy.Version; // nothing else builds or falls in this match
            for (int t = 0; t < 4000 && u.Blocker == 0; t++) m.Tick();
            Assert.AreNotEqual(0, u.Blocker, "reached the ring and was blocked");

            var blocker = towers.Find(b => b.Id == u.Blocker);
            Assert.IsNotNull(blocker);
            for (int t = 0; t < 30 && s.Buildings.Contains(blocker); t++) m.Tick();
            Assert.IsFalse(s.Buildings.Contains(blocker), "the blocker is destroyed and removed");
            Assert.AreEqual(0, s.Occupancy.BuildingAt(blocker.Origin), "its tile is free");
            Assert.AreNotEqual(version, s.Occupancy.Version, "occupancy changed, so paths rebuild");
            int standing = 0;
            foreach (var t in towers) if (s.Buildings.Contains(t)) standing++;
            Assert.AreEqual(towers.Count - 1, standing, "only the blocker fell");
        }

        [Test] public void RingedHallIsBreachedAndEntered()
        {
            // Review Focus 2 end to end: a closed ring of towers one tile clear of player 1's hall. Weak towers and a
            // sturdy deputy keep it short; the deputy must break in rather than freeze against the wall.
            var m = NewMatchWith(d =>
            {
                var tower = BuildingDefOf(d, "watchtower");
                tower.hp = 30;
                tower.towerDamage = 1;
                UnitDefOf(d, "deputy").hp = 100000;
            });
            var s = m.State;
            TestWorld.NoHeroes(m); // a hero defending its town would hold the deputy off the ring
            var towers = Ring(m, 1, 79, 85);
            var hall = Hall(m, 1);
            var u = TestWorld.SpawnUnit(m, 0, "deputy", HallEdge);

            bool inside = false;
            int t = 0;
            for (; t < 6000 && !inside; t++)
            {
                m.Tick();
                var tile = TileOf(u);
                Assert.AreEqual(0, s.Occupancy.BuildingAt(tile), "on a building tile at tick " + t);
                bool closed = true;
                foreach (var b in towers) closed &= s.Buildings.Contains(b);
                if (closed) Assert.AreNotEqual(hall.Id, u.TargetEntityId, "chose the hall behind the closed ring at tick " + t);
                inside = tile.X >= 80 && tile.X <= 84 && tile.Y >= 80 && tile.Y <= 84;
            }
            Assert.IsTrue(inside, "got inside the ring");
            int standing = 0;
            foreach (var b in towers) if (s.Buildings.Contains(b)) standing++;
            Assert.Less(standing, towers.Count, "by destroying towers");

            for (int k = 0; k < 3000 && hall.Hp == m.Defs.buildings[hall.Def].hp; k++) m.Tick();
            Assert.Less(hall.Hp, m.Defs.buildings[hall.Def].hp, "and then attacks the hall");
        }

        [Test] public void FlushRingDoesNotFreezeTheAttacker()
        {
            // A closed ring of shooting towers touching player 1's hall on every side; a sturdy deputy walks at it.
            var m = NewMatchWith(d => UnitDefOf(d, "deputy").hp = 100000);
            var s = m.State;
            TestWorld.NoHeroes(m); // a hero at home would draw the deputy's fire away from the ring
            var towers = Ring(m, 1, 80, 84);
            var hall = Hall(m, 1);
            int hallHp = hall.Hp, towerHp = BuildingDefOf(m.Defs, "watchtower").hp;
            var u = TestWorld.SpawnUnit(m, 0, "deputy", HallEdge);
            bool hurt = false;
            for (int t = 0; t < 3000 && !hurt; t++)
            {
                m.Tick();
                Assert.AreEqual(0, s.Occupancy.BuildingAt(TileOf(u)), "on a building tile at tick " + t);
                hurt = hall.Hp < hallHp;
                foreach (var b in towers) hurt |= b.Hp < towerHp;
            }
            Assert.IsTrue(hurt, "a tower or the hall lost Hp within 3000 ticks");
        }

        [Test] public void DestroyedHouseLowersCap()
        {
            var m = TestWorld.NewMatch();
            var s = m.State;
            var o = TestWorld.Spot(m, 0, Terrain.Grass);
            var house = TestWorld.CompleteBuilding(m, 0, "house", o.X, o.Y);
            int hallHousing = BuildingDefOf(m.Defs, "townhall").housing;
            int houseHousing = BuildingDefOf(m.Defs, "house").housing;
            m.Tick();
            Assert.AreEqual(hallHousing + houseHousing, s.Players[0].PopulationCap);

            house.Hp = 0; // direct test write: destroyed
            m.Tick();
            Assert.IsFalse(s.Buildings.Contains(house), "removed");
            Assert.AreEqual(0, s.Occupancy.BuildingAt(o), "its tiles are free");
            m.Tick();
            Assert.AreEqual(hallHousing, s.Players[0].PopulationCap, "the cap drops by its housing");
        }

        [Test] public void DestroyedSheriffEmptiesBoardButKeepsLivingUnits()
        {
            var m = NewMatchWith(Parked);
            TestWorld.NoHeroes(m); // living heroes would be counted as units
            var s = m.State;
            var o = TestWorld.Spot(m, 0, Terrain.Grass);
            var sheriff = TestWorld.CompleteBuilding(m, 0, "sheriff", o.X, o.Y);
            int deputy = DefIndex.Unit(m.Defs, "deputy");
            for (int i = 0; i < 3; i++) m.Enqueue(new SetBoardSlot { Player = 0, Slot = i, UnitDef = deputy });
            TestWorld.Run(m, m.Defs.rules.waveIntervalTicks);
            Assert.AreEqual(3, s.Units.Count, "a wave of three");
            var fielded = new List<Unit>(s.Units);

            sheriff.Hp = 0; // direct test write: destroyed
            m.Tick();
            m.Tick();
            Assert.IsFalse(s.Buildings.Contains(sheriff));
            for (int i = 0; i < s.Players[0].BoardSlots.Length; i++)
                Assert.AreEqual(-1, s.Players[0].BoardSlots[i], "slot " + i + " emptied");
            Assert.AreEqual(3, s.Players[0].Enlisted, "the living units are still soldiers");
            Assert.AreEqual(3, s.Units.Count, "the living units stay");
            foreach (var u in fielded)
            {
                Assert.IsTrue(s.Units.Contains(u));
                Assert.AreEqual(u.MaxHp, u.Hp, "and are unharmed");
            }
        }

        [Test] public void HallAtZeroEndsMatch()
        {
            var m = TestWorld.NewMatch();
            TestWorld.NoHeroes(m); // the enemy hero would draw the deputy's hit
            var hall = Hall(m, 1);
            hall.Hp = 1; // direct test write: one hit from falling
            var u = TestWorld.SpawnUnit(m, 0, "deputy", new TilePos(80, 82)); // dirt just west of the hall
            Assert.AreEqual(Winner.None, m.State.Winner);
            m.Tick();
            Assert.AreEqual(1 - u.Damage, hall.Hp, "the deputy's hit took it to 0 or below");
            Assert.AreEqual(Winner.Player0, m.State.Winner);
            Assert.IsTrue(m.State.Buildings.Contains(hall), "the hall stays in the list for VictorySystem");
        }

        [Test] public void SimultaneousKillsBothDie()
        {
            var m = TestWorld.NewMatch();
            var a = TestWorld.SpawnUnit(m, 0, "deputy", new TilePos(40, 40));
            var b = TestWorld.SpawnUnit(m, 1, "deputy", new TilePos(41, 40));
            a.Hp = 1;
            b.Hp = 1;
            m.Tick();
            Assert.IsFalse(m.State.Units.Contains(a), "player 0's deputy died");
            Assert.IsFalse(m.State.Units.Contains(b), "player 1's deputy died too: list order gives no first shot");
        }
    }
}
