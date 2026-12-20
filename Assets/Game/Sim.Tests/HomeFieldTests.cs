using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Town-wall round, item D: home resource points take several camps at falling yield, and a Windmill sits on a field.
    public class HomeFieldTests
    {
        static Match Calm()
        {
            var defs = TestWorld.LoadDefs();
            defs.rules.waveIntervalTicks = 1000000;
            defs.rules.foodPerPersonPerMinute = 0;
            defs.rules.growthThreshold = 1000000000;
            var m = TestWorld.NewMatch(defs, MapLayout.Badlands, 5);
            TestWorld.NoHeroes(m);
            TestWorld.Give(m, 0, 2000, 2000, 2000);
            return m;
        }

        // Player 0's first point of this kind inside its build zone, or the first outside it.
        static int Point(Match m, Resource kind, bool home)
        {
            var points = m.State.Map.ResourcePoints;
            for (int i = 0; i < points.Length; i++)
                if (points[i].Kind == kind && Placement.InZone(m.State, m.Defs, 0, points[i].Pos) == home && !Gathering.InEnemyBase(m.State, m.Defs, 0, i)) return i;
            Assert.Fail("no " + (home ? "home " : "outlying ") + kind + " point"); return -1;
        }

        // The first valid spot for the camp in the point's claim area, placed and finished at once.
        static Building Camp(Match m, string id, int point, out PlacementResult refused)
        {
            var d = m.Defs;
            int def = DefIndex.Building(d, id);
            var p = m.State.Map.ResourcePoints[point];
            int r = d.gather.claimRadius;
            refused = PlacementResult.Ok;
            for (int y = p.Pos.Y - r; y <= p.Pos.Y + r - 1; y++)
                for (int x = p.Pos.X - r; x <= p.Pos.X + r - 1; x++)
                {
                    var res = Placement.Validate(m.State, d, 0, def, new TilePos(x, y));
                    if (res == PlacementResult.Ok) return TestWorld.CompleteBuilding(m, 0, id, x, y);
                    if (res == PlacementResult.PointFull || res == PlacementResult.PointTaken) refused = res;
                }
            return null;
        }

        [Test]
        public void AHomePointTakesThreeCampsAtFallingYieldAndAnOutlyingOneTakesOne()
        {
            var m = Calm();
            var d = m.Defs;
            int home = Point(m, Resource.Gold, true);
            Assert.AreEqual(d.gather.homeCampCap, Gathering.Capacity(m.State, d, 0, home));
            var a = Camp(m, "mine", home, out _);
            var b = Camp(m, "mine", home, out _);
            var c = Camp(m, "mine", home, out _);
            Assert.IsNotNull(a); Assert.IsNotNull(b); Assert.IsNotNull(c);
            Assert.AreEqual(3, Gathering.CampsOn(m.State, d, home));
            Assert.IsNull(Camp(m, "mine", home, out var why), "a fourth camp is refused");
            Assert.AreEqual(PlacementResult.PointFull, why);
            Assert.AreEqual(100, Gathering.ShareYieldPercent(m.State, d, a));
            Assert.AreEqual(70, Gathering.ShareYieldPercent(m.State, d, b));
            Assert.AreEqual(50, Gathering.ShareYieldPercent(m.State, d, c));
            Assert.AreEqual(Gathering.Load(m.State, d, a) * 70 / 100, Gathering.Load(m.State, d, b), "the second camp hauls 70%");

            int outlying = Point(m, Resource.Gold, false);
            Assert.AreEqual(1, Gathering.Capacity(m.State, d, 0, outlying));
            Assert.IsNotNull(Camp(m, "mine", outlying, out _));
            Assert.IsNull(Camp(m, "mine", outlying, out why), "an outlying point stays one camp");
            Assert.AreEqual(PlacementResult.PointTaken, why);
            // Land round: woods hold as many Lumber camps as fit.
            int wood = Point(m, Resource.Wood, false);
            Assert.IsNotNull(Camp(m, "lumbercamp", wood, out _));
            var second = Camp(m, "lumbercamp", wood, out _);
            Assert.IsNotNull(second);
            Assert.AreEqual(100, Gathering.ShareYieldPercent(m.State, d, second));
        }

        [Test]
        public void AnEmptyHomePointIsOrdinaryBuildingGround()
        {
            var m = Calm();
            var d = m.Defs;
            var p = m.State.Map.ResourcePoints[Point(m, Resource.Food, true)];
            int house = DefIndex.Building(d, "house");
            bool any = false;
            int r = d.gather.claimRadius;
            for (int y = p.Pos.Y - r; y <= p.Pos.Y + r && !any; y++)
                for (int x = p.Pos.X - r; x <= p.Pos.X + r && !any; x++)
                    any = Placement.Validate(m.State, d, 0, house, new TilePos(x, y)) == PlacementResult.Ok;
            Assert.IsTrue(any, "a house may stand on an unused home point");
        }

        [Test]
        public void AWindmillGoesOnAFieldOncePerFieldAndItsLevelsRaiseTheBoost()
        {
            var m = Calm();
            var s = m.State;
            var d = m.Defs;
            int mill = Mills.MillDef(d);
            Assert.IsTrue(Mills.Active(s, d));
            var hall = s.Map.TownHalls[0];
            Assert.AreEqual(PlacementResult.NeedsField, Placement.Validate(s, d, 0, mill, new TilePos(hall.X - 2, hall.Y - 2)), "not off a field");

            var field = Camp(m, "homestead", Point(m, Resource.Food, true), out _);
            Assert.IsNotNull(field);
            int bare = Gathering.Load(s, d, field);
            Assert.IsTrue(Mills.Spot(s, d, 0, out var at), "a spot on the field's edge");
            var w = TestWorld.CompleteBuilding(m, 0, "windmill", at.X, at.Y);
            Assert.AreEqual(field.Id, Mills.FieldOf(s, d, w).Id);
            Assert.AreEqual(d.mills.boostPercent[0], Mills.BoostPercent(s, d, field));
            Assert.Greater(Gathering.Load(s, d, field), bare, "the mill raises the field's loads");
            Assert.IsFalse(Mills.Spot(s, d, 0, out _), "one mill per field");
            var fd = d.buildings[field.Def];
            bool refused = false;
            for (int y = field.Origin.Y - 1; y <= field.Origin.Y + fd.height; y++)
                for (int x = field.Origin.X - 1; x <= field.Origin.X + fd.width; x++)
                    if (Placement.Validate(s, d, 0, mill, new TilePos(x, y)) == PlacementResult.FieldHasMill) refused = true;
            Assert.IsTrue(refused, "a second mill beside the same field is refused as FieldHasMill");

            s.Tech.Players[0].HallTier = 3;
            w.Workers = 1;
            m.Enqueue(new BuyLevel { Player = 0, BuildingId = w.Id });
            TestWorld.Run(m, 2000);
            Assert.AreEqual(2, TownTech.Level(s, w));
            Assert.AreEqual(d.mills.boostPercent[1], Mills.BoostPercent(s, d, field), "level 2 gives the second boost");
        }
    }
}
