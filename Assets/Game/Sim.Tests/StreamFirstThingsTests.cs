using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>What a newcomer sees the town and its heroes do without an order: a hurt hero goes home and comes back
    /// healed, a hero alone keeps off an enemy tower's ground, and a camp near the hall brings in more than a far one.</summary>
    public class StreamFirstThingsTests
    {
        static Match New(MapLayout layout)
        {
            return new Match(new MatchSetup { Map = MapGenerator.Create(layout, 1), Seed = 1, TeamSize = 5, HouseRules = "stream" }, TestWorld.LoadDefs());
        }

        // Player 0's first hero at this place, with nobody else on the field; every other hero is gone for good.
        static HeroState Alone(Match m, Vec2i at, out Unit hero)
        {
            var h = m.State.Heroes[0];
            var mine = hero = HeroSystem.HeroUnit(m.State, h);
            m.State.Units.RemoveAll(u => u != mine);
            foreach (var o in m.State.Heroes) if (o != h) { o.UnitId = 0; o.Mode = HeroMode.Dead; o.RespawnTicks = 1000000; }
            hero.Pos = at;
            return h;
        }

        [TestCase(MapLayout.Badlands)]
        [TestCase(MapLayout.SawtoothGorge)]
        public void AHurtHeroGoesHomeByItselfAndComesBackHealed(MapLayout layout)
        {
            var m = New(layout);
            var halls = m.State.Map.TownHalls;
            var h = Alone(m, Geo.TileCenter(new TilePos((halls[0].X + halls[1].X) / 2, (halls[0].Y + halls[1].Y) / 2)), out var hero);
            bool Back() { m.State.Units.RemoveAll(u => !u.IsHero); m.Tick(); return h.Mode == HeroMode.Retreat || h.Mode == HeroMode.Recall || h.Mode == HeroMode.Heal; }
            Assert.IsFalse(Back(), "in good health it stays out");
            hero.Hp = hero.MaxHp / 5;
            Assert.IsTrue(Back(), "hurt");
            int ticks = 0;
            while (Back() && ticks < 1500) ticks++;
            Assert.Less(ticks, 1500, "it goes out again");
            Assert.GreaterOrEqual(hero.Hp * 100L, hero.MaxHp * (long)m.Defs.rules.heroReadyPercent, "healed before it left");
        }

        [Test]
        public void AHeroAloneKeepsOffAnEnemyTowersGroundAndGoesInBehindASoldier()
        {
            foreach (bool soldier in new[] { false, true })
            {
                var m = New(MapLayout.Badlands);
                var tower = m.State.Buildings.First(b => b.Owner == 1 && m.Defs.buildings[b.Def].laneTier == 1);
                int edge = tower.Origin.X * Geo.Tile - (int)CombatSystem.TowerReach(m.State, m.Defs, tower), y = tower.Origin.Y * Geo.Tile + 500;
                Alone(m, new Vec2i(edge - 1000, y), out var hero);
                Unit At(int owner, int x) { var u = TestWorld.SpawnUnit(m, owner, "gunslinger", new TilePos(0, 0)); u.Pos = new Vec2i(x, y); u.Cooldown = 1000000; return u; }
                var foe = At(1, edge + 1500);
                if (soldier) At(0, edge + 500);
                m.Tick();
                Assert.AreEqual(soldier, hero.TargetEntityId == foe.Id, soldier ? "with a soldier of its own there" : "alone");
            }
        }

        [Test]
        public void ACampNearTheHallBringsInMoreThanOneFarOut()
        {
            int[] wood = new int[2];
            for (int far = 0; far < 2; far++)
            {
                var m = New(MapLayout.Badlands);
                var s = m.State;
                var hall = s.Map.TownHalls[0];
                int def = TestWorld.Def(m, "lumbercamp");
                var spots = Enumerable.Range(0, s.Map.Width * s.Map.Height).Select(i => new TilePos(i % s.Map.Width, i / s.Map.Width))
                    .Where(t => Placement.Validate(s, m.Defs, 0, def, t) == PlacementResult.Ok).OrderBy(t => Geo.DistSq(Geo.TileCenter(t), Geo.TileCenter(hall))).ToList();
                var at = far == 1 ? spots.Last() : spots.First();
                TestWorld.CompleteBuilding(m, 0, "lumbercamp", at.X, at.Y);
                int before = s.Players[0].Wood;
                TestWorld.Run(m, 900);
                wood[far] = (s.Players[0].Wood - before) / 1000;
            }
            TestContext.WriteLine("wood in 90 s: near " + wood[0] + ", far " + wood[1]);
            Assert.Greater(wood[0], wood[1] * 3 / 2);
        }
    }
}
