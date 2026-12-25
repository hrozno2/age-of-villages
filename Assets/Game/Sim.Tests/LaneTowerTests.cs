using System.Collections.Generic;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // One-lane map, player 0's side: hall (12..14, 12..14), inner tower (22..23, 22..23), outer tower (29..30, 29..30).
    // Player 1's mirror is the hall at (81..83), inner (71..72) and outer (64..65). Shots are driven by parked units
    // (speed 0) placed within a gunslinger's range of one target and out of reach of everything else.
    public class LaneTowerTests
    {
        const int Gunslinger = 14; // damage of one gunslinger shot
        const int ShotTicks = 12;  // gunslinger cooldownTicks

        static Match NewMatchWith(System.Action<GameDefs> tweak, MapLayout layout = MapLayout.OneLane)
        {
            var defs = TestWorld.LoadDefs();
            if (tweak != null) tweak(defs);
            return new Match(new MatchSetup { OldGame = true, Map = MapGenerator.Create(layout, 1), Seed = 1 }, defs);
        }

        static void Parked(GameDefs d) { foreach (var u in d.units) u.speed = 0; }

        // Towers keep shooting (a tower with no damage is no tower to the units), but nothing dies from it.
        static void Sturdy(GameDefs d) { foreach (var u in d.units) u.hp = 1000000; }

        static void ParkedHarmless(GameDefs d) { Parked(d); Sturdy(d); }

        static Unit At(Match m, int player, string id, int x, int y)
        {
            var u = TestWorld.SpawnUnit(m, player, id, new TilePos(x / Geo.Tile, y / Geo.Tile));
            u.Pos = new Vec2i(x, y);
            return u;
        }

        static Building Tower(Match m, int player, int tier)
        {
            int def = DefIndex.LaneTower(m.Defs, tier);
            return m.State.Buildings.Find(b => b.Owner == player && b.Def == def);
        }

        static Building Hall(Match m, int player)
        {
            int id = m.State.Occupancy.BuildingAt(m.State.Map.TownHalls[player]);
            return m.State.Buildings.Find(b => b.Id == id);
        }

        static bool Standing(Match m, Building b) { return m.State.Buildings.Contains(b); }

        // Player 1 gunslingers, each out of reach of every building but the one it is meant to hit.
        static Unit ShooterAtOuter(Match m) { return At(m, 1, "gunslinger", 33500, 29500); }
        static Unit ShooterAtInner(Match m) { return At(m, 1, "gunslinger", 22500, 26500); }
        static Unit ShooterAtHall(Match m) { return At(m, 1, "gunslinger", 18500, 13500); }

        // Ticks until the building's hp changes and returns the loss (-1 if none within 40 ticks).
        static int NextShot(Match m, Building target)
        {
            int before = target.Hp;
            for (int t = 0; t < 40; t++)
            {
                m.Tick();
                if (target.Hp != before) return before - target.Hp;
            }
            return -1;
        }

        // Takes the tower down through the normal route: hp 0, one tick, removed (a player 1 bounty is paid).
        static void Fell(Match m, Building tower)
        {
            tower.Hp = 0;
            m.Tick();
            Assert.IsFalse(Standing(m, tower), "the tower is gone");
        }

        [Test] public void InnerTowerTakesAQuarterWhileOuterStands()
        {
            var m = NewMatchWith(ParkedHarmless);
            var inner = Tower(m, 0, 2);
            var outer = Tower(m, 0, 1);
            ShooterAtInner(m);
            Assert.AreEqual(Gunslinger * 25 / 100, NextShot(m, inner), "shielded: a quarter of 14");
            outer.Hp = 0;
            m.Tick();
            Assert.IsFalse(Standing(m, outer));
            Assert.AreEqual(Gunslinger, NextShot(m, inner), "outer gone: the full shot");
        }

        [Test] public void HallIsShieldedWhileEitherTowerStands()
        {
            int reduced = Gunslinger * 25 / 100;
            // [killOuter, killInner] -> expected damage of one shot at the hall
            var cases = new[] { new[] { 0, 0 }, new[] { 1, 0 }, new[] { 0, 1 }, new[] { 1, 1 } };
            foreach (var c in cases)
            {
                var m = NewMatchWith(ParkedHarmless);
                TestWorld.NoHeroes(m); // The hero beside the hall would draw the shot meant for the hall.
                if (c[0] == 1) Fell(m, Tower(m, 0, 1));
                if (c[1] == 1) Fell(m, Tower(m, 0, 2));
                var hall = Hall(m, 0);
                ShooterAtHall(m);
                int expected = c[0] == 1 && c[1] == 1 ? Gunslinger : reduced;
                Assert.AreEqual(expected, NextShot(m, hall), "outer felled " + c[0] + ", inner felled " + c[1]);
            }
        }

        [Test] public void ThreeLaneHallIsNeverShielded()
        {
            var m = NewMatchWith(Parked, MapLayout.ThreeLanes);
            TestWorld.NoHeroes(m); // The hero beside the hall would draw the shot meant for the hall.
            var hall = Hall(m, 0);
            Assert.IsFalse(LaneShield.Shielded(m.State, m.Defs, hall));
            ShooterAtHall(m);
            Assert.AreEqual(Gunslinger, NextShot(m, hall), "full damage");
        }

        [Test] public void ShieldedIsFalseForOrdinaryBuildings()
        {
            var m = NewMatchWith(Parked);
            var house = TestWorld.CompleteBuilding(m, 0, "house", 16, 20);
            var watch = TestWorld.CompleteBuilding(m, 0, "watchtower", 18, 20);
            Assert.IsFalse(LaneShield.Shielded(m.State, m.Defs, house));
            Assert.IsFalse(LaneShield.Shielded(m.State, m.Defs, watch));
            Assert.IsFalse(LaneShield.Shielded(m.State, m.Defs, Tower(m, 0, 1)), "the outer tower has nothing in front");
            Assert.IsTrue(LaneShield.Shielded(m.State, m.Defs, Tower(m, 0, 2)), "the inner tower stands behind the outer");
            Assert.IsTrue(LaneShield.Shielded(m.State, m.Defs, Hall(m, 0)));
        }

        // The same match twice: the first has its tower(s) at hp 1 and a shooter at each, the control keeps full hp.
        static void BuildPair(int tiers, out Match test, out Match control)
        {
            Match Make(bool weak)
            {
                var m = NewMatchWith(ParkedHarmless);
                if ((tiers & 1) != 0) { if (weak) Tower(m, 0, 1).Hp = 1; ShooterAtOuter(m); }
                if ((tiers & 2) != 0) { if (weak) Tower(m, 0, 2).Hp = 1; ShooterAtInner(m); }
                return m;
            }
            test = Make(true);
            control = Make(false);
        }

        [Test] public void DestroyingATowerPaysTheOtherTownOnce()
        {
            BuildPair(1, out var test, out var control);
            var tower = Tower(test, 0, 1);
            var origin = tower.Origin;
            test.Tick(); control.Tick();
            Assert.IsFalse(Standing(test, tower), "the tower fell");
            Assert.IsTrue(Standing(control, Tower(control, 0, 1)));
            for (int dy = 0; dy < 2; dy++)
                for (int dx = 0; dx < 2; dx++)
                    Assert.AreEqual(0, test.State.Occupancy.BuildingAt(new TilePos(origin.X + dx, origin.Y + dy)), "tile freed");
            Assert.AreEqual(150000, test.State.Players[1].Gold - control.State.Players[1].Gold, "the bounty, once");
            Assert.AreEqual(control.State.Players[0].Gold, test.State.Players[0].Gold, "the owner pays nothing");
            for (int i = 0; i < 40; i++)
            {
                test.Tick(); control.Tick();
                Assert.AreEqual(150000, test.State.Players[1].Gold - control.State.Players[1].Gold, "tick " + i + " pays nothing more");
            }
        }

        [Test] public void BothTowersFallingOnOneTickPayTwice()
        {
            BuildPair(3, out var test, out var control);
            TestWorld.NoHeroes(test); TestWorld.NoHeroes(control); // The hero beside the hall would draw the shot meant for the hall.
            var hall = Hall(test, 0);
            ShooterAtHall(test); ShooterAtHall(control);
            int hallHp = hall.Hp;
            test.Tick(); control.Tick();
            Assert.IsNull(Tower(test, 0, 1), "outer fell");
            Assert.IsNull(Tower(test, 0, 2), "inner fell");
            Assert.AreEqual(300000, test.State.Players[1].Gold - control.State.Players[1].Gold, "two bounties");
            Assert.AreEqual(Gunslinger * 25 / 100, hallHp - hall.Hp, "the towers still shield the hall on the tick they fall");
            Assert.AreEqual(Gunslinger, NextShot(test, hall), "the next shot lands in full");
        }

        [Test] public void LaneTowerShootsTheNearestEnemyUnit()
        {
            var m = NewMatchWith(Parked);
            var deputy = At(m, 1, "deputy", 35000, 29500); // 4 tiles east of the outer tower's edge
            int damage = m.Defs.buildings[DefIndex.LaneTower(m.Defs, 1)].towerDamage;
            Assert.AreEqual(40, damage);
            m.Tick();
            Assert.AreEqual(deputy.MaxHp - damage, deputy.Hp, "first shot");
            TestWorld.Run(m, 14);
            Assert.AreEqual(deputy.MaxHp - damage, deputy.Hp, "nothing between shots");
            m.Tick();
            Assert.AreEqual(deputy.MaxHp - 2 * damage, deputy.Hp, "second shot 15 ticks later");
        }

        // Tower aggro. Player 0's outer tower (29..30) is the shooter; player 1's hero stands 4.5 tiles east of its edge,
        // player 1's deputy (the creep) is nearer the tower, player 0's hero 3.5 tiles from the enemy hero (in its range).
        static void ParkHeroes(GameDefs d)
        {
            Parked(d);
            foreach (var h in d.heroes) h.unit.speed = 0;
            d.rules.heroRegenFieldPercentPerMinute = 0; d.rules.heroRegenZonePercentPerMinute = 0;
        }

        static Unit HeroUnitOf(Match m, int player) { return HeroSystem.HeroUnit(m.State, Teams.At(m.State, player, 0)); }

        static void Place(Unit u, int x, int y) { u.Pos = new Vec2i(x, y); }

        static void Duel(Match m, out Unit attacker, out Unit victim, out Unit creep)
        {
            attacker = HeroUnitOf(m, 1); victim = HeroUnitOf(m, 0);
            Place(attacker, 35500, 30000); Place(victim, 32000, 30000);
            victim.Damage = 0; // only the attacker hits, so the damage on it is the tower's
            creep = At(m, 1, "deputy", 31500, 33000);
            creep.Hp = creep.MaxHp = 1000000;
        }

        [Test] public void LaneTowerShootsCreepsBeforeTheHero()
        {
            var m = NewMatchWith(ParkHeroes);
            var hero = HeroUnitOf(m, 1);
            Place(hero, 33500, 30000);
            hero.Damage = 0;
            var creep = At(m, 1, "deputy", 35000, 29500); // farther than the hero
            m.Tick();
            Assert.AreEqual(creep.MaxHp - 40, creep.Hp, "the creep takes the shot");
            Assert.AreEqual(hero.MaxHp, hero.Hp, "the nearer hero does not");
        }

        [Test] public void LaneTowerPunishesAHeroWhoHitsItsHero()
        {
            var m = NewMatchWith(ParkHeroes);
            Duel(m, out var attacker, out var victim, out var creep);
            m.Tick();
            Assert.Less(victim.Hp, victim.MaxHp, "the enemy hero hit the tower owner's hero");
            Assert.AreEqual(attacker.MaxHp - 40, attacker.Hp, "the tower shoots the hero that hit its hero, not the nearer creep");
            Assert.AreEqual(creep.MaxHp, creep.Hp);
            Place(victim, 12000, 12000); // out of the duel: no more hits
            int victimHp = victim.Hp;
            TestWorld.Run(m, 15); // tick 16: the second shot, aggro still on
            Assert.AreEqual(attacker.MaxHp - 80, attacker.Hp, "still the hero 15 ticks after its hit");
            Assert.AreEqual(creep.MaxHp, creep.Hp);
            TestWorld.Run(m, 15); // tick 31: 30 ticks after the hit
            Assert.AreEqual(attacker.MaxHp - 80, attacker.Hp, "creeps first again");
            Assert.AreEqual(creep.MaxHp - 40, creep.Hp);
            Assert.AreEqual(victimHp, victim.Hp);
        }

        [Test] public void LaneTowerShootsALoneHero()
        {
            var m = NewMatchWith(ParkHeroes);
            var hero = HeroUnitOf(m, 1);
            Place(hero, 33500, 30000);
            hero.Damage = 0;
            m.Tick();
            Assert.AreEqual(hero.MaxHp - 40, hero.Hp);
        }

        // TowerTarget is the one rule both TowerTurn and the view use: a lane tower picks the creep over a nearer unmarked hero.
        [Test] public void TowerTargetPicksTheCreepOverANearerUnmarkedHero()
        {
            var m = NewMatchWith(ParkHeroes);
            var tower = Tower(m, 0, 1);
            var hero = HeroUnitOf(m, 1);
            Place(hero, 33500, 30000);
            var creep = At(m, 1, "deputy", 35000, 29500); // farther than the hero
            Assert.AreSame(creep, m.State.Units[CombatSystem.TowerTarget(m.State, m.Defs, tower)], "lane tower: the creep");
            Assert.AreEqual(-1, CombatSystem.TowerTarget(m.State, m.Defs, Tower(m, 1, 1)), "nothing of player 0 near player 1's tower");
        }

        [Test] public void TowerTargetOfAWatchtowerIsTheNearest()
        {
            var m = NewMatchWith(ParkHeroes);
            var tower = TestWorld.CompleteBuilding(m, 0, "watchtower", 50, 50);
            var hero = HeroUnitOf(m, 1);
            Place(hero, 51500, 50500);
            At(m, 1, "deputy", 54000, 50500);
            Assert.AreSame(hero, m.State.Units[CombatSystem.TowerTarget(m.State, m.Defs, tower)], "watchtower: the nearer one");
        }

        [Test] public void WatchtowersStillShootTheNearest()
        {
            var m = NewMatchWith(ParkHeroes);
            TestWorld.CompleteBuilding(m, 0, "watchtower", 50, 50);
            var hero = HeroUnitOf(m, 1);
            hero.Damage = 0;
            Place(hero, 51500, 50500); // nearer than the creep, within 6 tiles of nothing else
            var creep = At(m, 1, "deputy", 54000, 50500);
            int damage = m.Defs.buildings[TestWorld.Def(m, "watchtower")].towerDamage;
            m.Tick();
            Assert.AreEqual(hero.MaxHp - damage, hero.Hp, "the watchtower takes the nearest, the hero");
            Assert.AreEqual(creep.MaxHp, creep.Hp);
        }

        [Test] public void TowerFallingPaysTheEnemyHero80()
        {
            var m = NewMatchWith(NoPassive);
            var h = Teams.At(m.State, 1, 0);
            var far = HeroUnitOf(m, 1);
            Place(far, 90000, 10000); // nowhere near the tower
            int before = h.Purse, gold = m.State.Players[1].Gold;
            Fell(m, Tower(m, 0, 1));
            Assert.AreEqual(80000, h.Purse - before, "the tower purse");
            Assert.AreEqual(150000, m.State.Players[1].Gold - gold, "besides the town's bounty");
        }

        [Test] public void TowerPurseIsPaidToADeadHero()
        {
            var m = NewMatchWith(NoPassive);
            var h = Teams.At(m.State, 1, 0);
            HeroUnitOf(m, 1).Hp = 0;
            m.Tick();
            Assert.AreEqual(HeroMode.Dead, h.Mode);
            int before = h.Purse;
            Fell(m, Tower(m, 0, 1));
            Assert.AreEqual(80000, h.Purse - before);
        }

        static void NoPassive(GameDefs d) { d.rules.heroPursePerMinute = 0; }

        [Test] public void CreepsPushTheOuterTowerBeforeTheHall()
        {
            var m = NewMatchWith(Sturdy);
            m.Enqueue(new SetTarget { Player = 1, TargetId = Targets.EnemyTown(m.State) });
            var deputy = TestWorld.SpawnUnit(m, 1, "deputy", new TilePos(33, 33));
            int outerId = Tower(m, 0, 1).Id;
            bool aimed = false;
            for (int t = 0; t < 100 && !aimed; t++)
            {
                m.Tick();
                aimed = deputy.TargetEntityId == outerId;
            }
            Assert.IsTrue(aimed, "the deputy aimed at the outer tower");
        }

        [Test] public void DefendersFightRaidersAtTheInnerTower()
        {
            var m = NewMatchWith(null);
            m.Enqueue(new SetTarget { Player = 0, TargetId = Targets.Home(m.State) });
            var defenders = new List<Unit>
            {
                TestWorld.SpawnUnit(m, 0, "deputy", new TilePos(18, 13)),
                TestWorld.SpawnUnit(m, 0, "deputy", new TilePos(13, 18)),
            };
            var raiders = new List<Unit>();
            foreach (var at in new[] { new TilePos(21, 22), new TilePos(21, 23), new TilePos(22, 21) }) // inside player 0's zone
                raiders.Add(TestWorld.SpawnUnit(m, 1, "deputy", at));
            var inner = Tower(m, 0, 2);
            bool fired = false, engaged = false;
            for (int t = 0; t < 300; t++)
            {
                m.Tick();
                fired |= inner.Cooldown > 0;
                foreach (var dfn in defenders)
                    foreach (var r in raiders)
                        if (dfn.TargetEntityId == r.Id) engaged = true;
            }
            Assert.IsTrue(fired, "the inner tower kept firing");
            Assert.IsTrue(raiders.Exists(r => r.Hp < r.MaxHp), "a raider was hurt");
            Assert.IsTrue(engaged, "a defender went for a raider");
        }
    }
}
