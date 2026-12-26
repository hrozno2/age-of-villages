using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>How soldiers go about an enemy town (owner, 26 Dec 2026), see StreamSoldiers.</summary>
    public class StreamSoldiersTests
    {
        static Match New()
        {
            var m = StreamPeoplesKit.New("human");
            m.Tick();
            TestWorld.NoHeroes(m);
            foreach (var b in m.State.Buildings) if (b.Owner == 1 && m.Defs.buildings[b.Def].towerDamage > 0) b.Hp = 0;
            m.State.HouseRules.Posts.Clear(); // nobody else sets out
            m.Tick();
            m.State.Units.RemoveAll(u => !u.IsHero);
            return m;
        }

        // A tile on the middle trail, this many tiles before player 1's land.
        static TilePos Before(Match m, int tiles)
        {
            var s = m.State;
            var field = LaneRoutes.Field(s, m.Defs, 0, 1, Targets.EnemyTown(s));
            var way = new List<TilePos>();
            var t = new TilePos(s.Map.Width / 2, s.Map.Height / 2);
            while (!Placement.InZone(s, m.Defs, 1, t)) { way.Add(t); var next = field.Next(t); Assert.IsFalse(next.X == t.X && next.Y == t.Y, "the trail leads in"); t = next; }
            return way[way.Count - tiles];
        }

        static bool Inside(Match m, Unit u) { return Defence.InZone(m.State, m.Defs, 1, u.Pos); }

        static Unit Soldier(Match m, int owner, TilePos at, int hp = 1000000)
        {
            var u = TestWorld.SpawnUnit(m, owner, "deputy", at);
            u.Lane = 1; u.MaxHp = 1000000; u.Hp = hp;
            return u;
        }

        [Test]
        public void SoldiersWaitAtTheEnemysLandUntilEnoughAreThere()
        {
            var m = New();
            int need = m.Defs.houseRules.stream.gatherCount;
            var first = Soldier(m, 0, Before(m, 3));
            var far = new List<Unit>();
            for (int i = 1; i < need; i++) far.Add(Soldier(m, 0, Before(m, 12)));
            for (int i = 0; i < 40; i++) m.Tick();
            Assert.IsFalse(Inside(m, first), "it waits for the others");
            for (int i = 0; i < 200; i++) m.Tick();
            Assert.IsTrue(Inside(m, first) && far.All(u => Inside(m, u)), "then all go in");
        }

        [Test]
        public void TheLastFewDoNotWaitForEver()
        {
            var m = New();
            var a = Soldier(m, 0, Before(m, 3)); var b = Soldier(m, 0, Before(m, 5));
            for (int i = 0; i < 200; i++) m.Tick();
            Assert.IsTrue(Inside(m, a) && Inside(m, b), "two are all there are");
        }

        [Test]
        public void ASoldierInTheTownAttacksWhatSendsSoldiers()
        {
            var m = New();
            var s = m.State;
            var spot = Before(m, 1);
            var field = LaneRoutes.Field(s, m.Defs, 0, 1, Targets.EnemyTown(s));
            for (int i = 0; i < 4; i++) spot = field.Next(spot);
            int def = TestWorld.Def(m, "sheriff");
            Building post = null;
            for (int dy = -4; dy <= 4 && post == null; dy++)
                for (int dx = -4; dx <= 4 && post == null; dx++)
                {
                    var at = new TilePos(spot.X + dx, spot.Y + dy);
                    if (Placement.Validate(s, m.Defs, 1, def, at) != PlacementResult.Ok) continue;
                    if (Geo.DistSq(MovementSystem.NearestPoint(m.Defs, new Building { Def = def, Origin = at }, Geo.TileCenter(spot)), Geo.TileCenter(spot)) > 2500L * 2500) continue;
                    TestWorld.CompleteBuilding(m, 1, "sheriff", at.X, at.Y);
                    post = s.Buildings.Find(x => x.Owner == 1 && x.Def == def);
                }
            Assert.IsNotNull(post, "room for it");
            s.HouseRules.Posts.Clear();
            s.HouseRules.Posts.Add(new StreamPost { Building = post.Id, Lane = 1, Wait = 100000 });
            var u = Soldier(m, 0, spot);
            for (int i = 0; i < 5; i++) m.Tick();
            Assert.AreEqual(post.Id, u.TargetEntityId);
        }

        [Test]
        public void SoldiersShootTheMostHurtInRange()
        {
            var m = New();
            var at = Before(m, 12);
            var u = Soldier(m, 0, at);
            var fresh = Soldier(m, 1, at); var hurt = Soldier(m, 1, at, 500000);
            hurt.Pos = new Vec2i(u.Pos.X + 600, u.Pos.Y);
            m.Tick();
            Assert.AreEqual(hurt.Id, u.TargetEntityId, "not the nearer one");
            Assert.Greater(fresh.Hp, 0);
        }
    }
}
