using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // On Badlands the lane shield works per lane: an inner tower stands behind its own lane's outer tower, and the hall
    // behind the three inner towers. The one-lane rule is covered by LaneTowerTests.
    public class LaneShieldTests
    {
        static Match Badlands()
        {
            var m = TestWorld.NewMatch(1, MapLayout.Badlands);
            TestWorld.NoHeroes(m);
            return m;
        }

        static Building Tower(Match m, int owner, int lane, int tier)
        {
            foreach (var b in m.State.Buildings)
            {
                var def = m.Defs.buildings[b.Def];
                if (b.Owner == owner && b.Lane == lane && def.laneTier == tier && def.id != Placement.TownHallId) return b;
            }
            Assert.Fail("no tower for owner " + owner + " lane " + lane + " tier " + tier);
            return null;
        }

        static Building Hall(Match m, int owner)
        {
            int id = m.State.Occupancy.BuildingAt(m.State.Map.TownHalls[owner]);
            return m.State.Buildings.Find(b => b.Id == id);
        }

        static bool Shielded(Match m, Building b) { return LaneShield.Shielded(m.State, m.Defs, b); }

        static void Fell(Match m, Building tower)
        {
            tower.Hp = 0;
            m.Tick();
            Assert.IsFalse(m.State.Buildings.Contains(tower), "the tower is gone");
        }

        [Test] public void EachInnerIsShieldedByItsOwnOuterOnly()
        {
            var m = Badlands();
            for (int lane = 0; lane < 3; lane++) Assert.IsTrue(Shielded(m, Tower(m, 1, lane, 2)), "lane " + lane + " inner at the start");
            Fell(m, Tower(m, 1, 0, 1));
            Assert.IsFalse(Shielded(m, Tower(m, 1, 0, 2)), "lane 0's outer is gone");
            Assert.IsTrue(Shielded(m, Tower(m, 1, 1, 2)), "lane 1 still has its outer");
            Assert.IsTrue(Shielded(m, Tower(m, 1, 2, 2)), "lane 2 still has its outer");
        }

        [Test] public void OuterTowersAreNeverShielded()
        {
            var m = Badlands();
            for (int owner = 0; owner < 2; owner++)
                for (int lane = 0; lane < 3; lane++)
                    Assert.IsFalse(Shielded(m, Tower(m, owner, lane, 1)), "owner " + owner + " lane " + lane);
        }

        [Test] public void TheHallIsShieldedWhileAllThreeInnersStand()
        {
            var m = Badlands();
            Assert.IsTrue(Shielded(m, Hall(m, 1)), "at the start");
            for (int lane = 0; lane < 3; lane++) Fell(m, Tower(m, 1, lane, 1));
            Assert.IsTrue(Shielded(m, Hall(m, 1)), "all outers gone, inners stand");
            var m2 = Badlands();
            Fell(m2, Tower(m2, 1, 1, 2));
            Assert.IsFalse(Shielded(m2, Hall(m2, 1)), "lane 1's inner gone, outers stand");
        }

        // A deputy of player 0 (damage 100) beside the tower, which is its Blocker; one hit and the loss is read.
        static int OneHit(Match m, Building target)
        {
            var def = m.Defs.buildings[target.Def];
            var u = TestWorld.SpawnUnit(m, 0, "deputy", new TilePos(target.Origin.X - 1, target.Origin.Y + def.height / 2));
            u.Damage = 100;
            u.Hp = u.MaxHp = 1000000;
            u.Cooldown = 0;
            u.Blocker = target.Id;
            int before = target.Hp;
            for (int t = 0; t < 40 && target.Hp == before; t++) m.Tick();
            return before - target.Hp;
        }

        [Test] public void ShieldedDamageLandsPerLane()
        {
            var open = Badlands();
            Assert.Less(open.State.Tick, 12000, "before High noon (minute 20)");
            Fell(open, Tower(open, 1, 0, 1));
            // Integration pass: lane towers take lane.structureDamagePercent of every hit on Badlands.
            int structure = open.Defs.lane.structureDamagePercent;
            Assert.AreEqual(structure, OneHit(open, Tower(open, 1, 0, 2)), "lane 0 inner has no outer: the full hit");

            var shielded = Badlands();
            Fell(shielded, Tower(shielded, 1, 0, 1));
            Assert.AreEqual(100 * 25 / 100 * structure / 100, OneHit(shielded, Tower(shielded, 1, 1, 2)), "lane 1 inner still has its outer: a quarter");
        }
    }
}
