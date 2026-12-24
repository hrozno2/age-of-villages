using System.Linq;
using NUnit.Framework;
using static AgeOfVillages.Sim.Tests.DeepTestWorld;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>The core game's Ancient Elves: links, sparks, and what their three builds do.</summary>
    public class AncientElfTests
    {
        static Match New(MapLayout map = MapLayout.Badlands) { return DeepTestWorld.New("ancient_elf", 1, map); }

        static Unit NextSoldier(Match m)
        {
            int newest = m.State.NextEntityId;
            for (int i = 0; i < 300; i++) { m.Tick(); var u = m.State.Units.Find(x => x.Owner == 0 && !x.IsHero && x.Id >= newest); if (u != null) return u; }
            Assert.Fail("no soldier came");
            return null;
        }

        [Test]
        public void BuildingsCloseTogetherLinkAndRazingOneBreaksItsLinks()
        {
            var m = New();
            var a = Put(m, "sheriff");
            var b = Put(m, "range");
            var far = m.State.Buildings.Find(x => x.Owner == 0 && m.Defs.buildings[x.Def].laneTier == 1);
            Assert.IsTrue(StreamAncients.Linked(m.State, m.Defs, a, b));
            Assert.IsFalse(StreamAncients.Linked(m.State, m.Defs, a, far), "a trail's tower is no part of the grid");
            int sparks = StreamAncients.Sparks(m.State, m.Defs, a);
            Assert.Greater(sparks, 0);
            Assert.AreEqual(sparks, NextSoldier(m).Sparks, "its soldiers carry them");
            b.Hp = 0;
            Assert.IsFalse(StreamAncients.Linked(m.State, m.Defs, a, b));
            Assert.Less(StreamAncients.Sparks(m.State, m.Defs, a), sparks);
        }

        [Test]
        public void ASparkMakesOneHitJumpToASecondEnemyAndIsKeptWhileThereIsNone()
        {
            var m = New();
            var by = Soldier(m, 0, Mid(m));
            by.Sparks = 1;
            var first = Soldier(m, 1, Beside(Mid(m), 900), "ammomule");
            Run(m, 15);
            Assert.AreEqual(1, by.Sparks, "nobody to jump to");
            var second = Soldier(m, 1, Beside(Mid(m), 2900), "ammomule");
            Run(m, 15);
            Assert.AreEqual(0, by.Sparks);
            Assert.Less(second.Hp, second.MaxHp, "it felt the jump");
            Assert.Greater(StreamDeep.Side(m.State, m.Defs, 0, "ancient_elf").Uses, 0);
            int hp = second.Hp;
            Run(m, 8);
            Assert.AreEqual(hp, second.Hp, "one spark, one jump");
        }

        [Test]
        public void LongSparkAddsTwoAndBrightGridShields()
        {
            var m = New();
            Pick(m, "stormspire");
            var b = Put(m, "sheriff");
            Put(m, "range");
            int plain = StreamAncients.Sparks(m.State, m.Defs, b);
            Send(m, new PickBranch { Player = 0, Step = 0, Option = 1 });
            Assert.AreEqual(plain + 2, StreamAncients.Sparks(m.State, m.Defs, b));

            m = New();
            Pick(m, "brightgrid");
            Put(m, "sheriff");
            Put(m, "range");
            var u = NextSoldier(m);
            Assert.AreEqual(u.MaxHp / 4, Lattice.ShieldOf(m.State, u.Id));
        }

        [Test]
        public void ThunderheadTakesHalfTheHealthOfTheNearestEnemies()
        {
            var m = New();
            Pick(m, "stormspire", "thunderhead");
            var foes = Enumerable.Range(0, 8).Select(i => Soldier(m, 1, Beside(Mid(m), 700 * i))).ToList();
            m.State.HouseRules.BoardStampede[0] = 599;
            m.Tick();
            Assert.AreEqual(6, foes.Count(f => f.Hp <= f.MaxHp / 2));
        }

        [Test]
        public void WalkingLightJumpsForASparkAndLamplitRoadMarchesFaster()
        {
            var m = New();
            Pick(m, "walkinglight", "lamplitroad");
            var by = Soldier(m, 0, Mid(m));
            Assert.AreEqual(m.Defs.units[by.Def].speed * 133 / 100, UnitStats.Of(m.State, m.Defs, by).speed);
            by.Sparks = 1;
            var foe = Soldier(m, 1, Beside(Mid(m), 3000), "ammomule");
            foe.StunTicks = 50;
            Run(m, 3);
            Assert.AreEqual(0, by.Sparks);
            Assert.LessOrEqual(Geo.DistSq(by.Pos, foe.Pos), 1300L * 1300, "one jump and it is there");
        }

        [TestCase(MapLayout.Badlands)]
        [TestCase(MapLayout.Wheelhouse)]
        public void TheBotsTownLinksAndItsSparksJump(MapLayout map)
        {
            var m = New(map);
            Play(m, 6000);
            Assert.Greater(StreamDeep.Side(m.State, m.Defs, 0, "ancient_elf").Uses, 10);
        }

        [Test]
        public void ASaveWithSparksOnTheFieldGoesOnTheSame() { SavesAndGoesOn("ancient_elf", x => x.Uses > 5); }
    }
}
