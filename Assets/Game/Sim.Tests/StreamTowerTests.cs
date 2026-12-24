using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>The core game, on every map: a hero barely hurts a tower until soldiers of its own stand beside it.</summary>
    public class StreamTowerTests
    {
        // What one hit of a hero of this kind, or its powder keg, takes off the enemy's first tower on this map.
        static int Hit(MapLayout layout, string hero, bool ability, bool soldier, int owner = 0, string rules = "stream")
        {
            var m = new Match(new MatchSetup { Map = MapGenerator.Create(layout, 1), Seed = 1, TeamSize = 5, HouseRules = rules }, TestWorld.LoadDefs());
            var s = m.State;
            var tower = s.Buildings.First(b => b.Owner != owner && m.Defs.buildings[b.Def].laneTier == 1);
            var h = s.Heroes.First(x => x.Owner == owner);
            h.Def = m.Defs.heroes.FindIndex(x => x.id == hero);
            var hu = HeroSystem.HeroUnit(s, h);
            s.Units.RemoveAll(u => u != hu);
            foreach (var o in s.Heroes) if (o != h) { o.UnitId = 0; o.Mode = HeroMode.Dead; o.RespawnTicks = 1000000; }
            hu.Pos = new Vec2i((tower.Origin.X - 1) * Geo.Tile, (tower.Origin.Y - 1) * Geo.Tile);
            hu.Hp = hu.MaxHp = 1000000;
            hu.Damage = 200;
            hu.Cooldown = ability ? 1000 : 0;
            hu.Blocker = ability ? 0 : tower.Id; // it strikes the tower
            h.Focus = HeroFocus.Hunt;
            h.Stance = HeroStance.Bold; // it strikes a tower with no soldiers there
            if (soldier)
            {
                var u = TestWorld.SpawnUnit(m, owner, "deputy", new TilePos(tower.Origin.X - 3, tower.Origin.Y - 2));
                u.Damage = 0;
                u.Hp = u.MaxHp = 1000000;
            }
            int was = tower.Hp;
            if (ability) m.Tick(); else CombatSystem.Step(s, m.Defs);
            return was - tower.Hp;
        }

        [Test]
        public void AHeroAloneBarelyHurtsATower([Values(MapLayout.Badlands, MapLayout.Splitwater, MapLayout.LongwinterHollow)] MapLayout layout, [Values(0, 1)] int owner)
        {
            int helped = Hit(layout, "marshal", false, true, owner), alone = Hit(layout, "marshal", false, false, owner);
            Assert.Greater(alone, 0, "it still hurts a little");
            Assert.Less(alone * 5, helped, "alone " + alone + ", beside a soldier " + helped);
        }

        [Test]
        public void ItsPowderKegNeedsSoldiersToo()
        {
            int helped = Hit(MapLayout.Badlands, "sapper", true, true), alone = Hit(MapLayout.Badlands, "sapper", true, false);
            Assert.Greater(alone, 0);
            Assert.Less(alone * 5, helped, "alone " + alone + ", beside a soldier " + helped);
        }

        [Test]
        public void TheOldGameKeepsItsTowers()
        {
            Assert.AreEqual(Hit(MapLayout.Badlands, "marshal", false, true, 0, ""), Hit(MapLayout.Badlands, "marshal", false, false, 0, ""));
        }
    }
}
