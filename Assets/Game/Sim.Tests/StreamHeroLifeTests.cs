using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>The core game's heroes as a player sees them: nobody stands about while there is something to do.</summary>
    public class StreamHeroLifeTests
    {
        // A core match with no soldiers but the test's own; the enemy's heroes wait far away.
        static Match New(MapLayout map = MapLayout.Badlands)
        {
            var m = new Match(new MatchSetup { Map = MapGenerator.Create(map, 1), Seed = 1, TeamSize = 5, HouseRules = "stream" }, TestWorld.LoadDefs());
            m.State.Units.RemoveAll(u => !u.IsHero || u.Owner == 1);
            foreach (var h in m.State.Heroes) if (h.Owner == 1) { h.UnitId = 0; h.Mode = HeroMode.Dead; h.RespawnTicks = 1000000000; }
            return m;
        }

        // An enemy soldier that stands where it is put.
        static Unit Intruder(Match m, Vec2i at)
        {
            m.Defs.units[DefIndex.Unit(m.Defs, "deputy")].speed = 0;
            return DeepTestWorld.Soldier(m, 1, at);
        }

        static int Dealt(Match m) { return m.State.Heroes.Where(h => h.Owner == 0).Sum(h => TeamSystem.Of(m.State, h).Dealt); }

        // Minute 16:24 of a player's match: soldiers on the town's land, a row of houses between them and the hall, and
        // five healthy heroes that stood at the hall for half a minute, because none of them had a straight line to a soldier.
        [Test]
        public void HeroesAtHomeGoRoundTheHousesToAnIntruder()
        {
            var m = New();
            var hall = Defence.HallCentre(m.State, m.Defs, 0);
            var o = m.State.Map.TownHalls[0];
            for (int x = -8; x < 12; x += 2) TestWorld.CompleteBuilding(m, 0, "house", o.X + x, o.Y + 8);
            var foe = Intruder(m, new Vec2i(hall.X, hall.Y + 12000));
            Assert.IsTrue(Defence.InZone(m.State, m.Defs, 0, foe.Pos), "it stands on the town's land");
            TestWorld.Run(m, 200);
            Assert.Greater(Dealt(m), 0, "in twenty seconds a hero has reached it");
        }

        // The intruder walks on, so the way to it is worked out anew again and again, in the thick of a siege. That looks at
        // the town only, and finds a way from every place where a look at the whole map finds one.
        [Test]
        public void TheWayToAnIntruderIsCheapAndStartsAnywhereInTown()
        {
            foreach (var map in MapCatalog.Picker(TestWorld.LoadDefs()))
            {
                var m = New(map);
                var s = m.State;
                for (int side = 0; side < 2; side++)
                {
                    var at = new TilePos(s.Map.TownHalls[side].X + 5, s.Map.TownHalls[side].Y + 5);
                    var whole = FlowField.GetPoint(s, m.Defs, side, at);
                    long before = FlowField.Worked(s);
                    var town = FlowField.GetPoint(s, m.Defs, side, at, true);
                    Assert.Less(FlowField.Worked(s) - before, s.Map.Width * s.Map.Height / 8, map + ": tiles looked at");
                    var land = FortSystem.InsideWall(s, m.Defs, side);
                    for (int i = 0; i < land.Length; i++)
                    {
                        var t = new TilePos(i % s.Map.Width, i / s.Map.Width);
                        if (land[i]) Assert.AreEqual(whole.Cost(t) != FlowField.Unreachable, town.Cost(t) != FlowField.Unreachable, map + ", side " + side + ", a way from " + t.X + "," + t.Y);
                    }
                }
            }
        }

        // Four houses round the tile, so nothing on it can leave.
        static void Shut(Match m, Vec2i p)
        {
            int x = p.X / Geo.Tile, y = p.Y / Geo.Tile;
            foreach (var at in new[] { new TilePos(x - 2, y), new TilePos(x + 1, y - 1), new TilePos(x - 1, y - 2), new TilePos(x, y + 1) })
                TestWorld.CompleteBuilding(m, 0, "house", at.X, at.Y);
        }

        // In nine of thirty-two measured matches a hero came home into such a yard and stood there for five to twenty-three minutes.
        [Test]
        public void AHeroRidingHomeDoesNotLandInAYardShutInByHouses()
        {
            var m = New();
            var h = Teams.At(m.State, 0, 0);
            var yard = HeroRoute.ArrivalPoint(m.State, m.Defs, h);
            Shut(m, yard);
            var lands = HeroRoute.ArrivalPoint(m.State, m.Defs, h);
            Assert.IsTrue(lands.X != yard.X || lands.Y != yard.Y, "it lands where it can walk on");
        }

        [Test]
        public void AHeroShutInByANewHouseGetsOut()
        {
            var m = New();
            var h = Teams.At(m.State, 0, 0);
            var hero = HeroSystem.HeroUnit(m.State, h);
            var yard = hero.Pos = HeroRoute.ArrivalPoint(m.State, m.Defs, h);
            Shut(m, yard);
            TestWorld.Run(m, 200);
            Assert.Greater(Geo.DistSq(hero.Pos, yard), 10000L * 10000, "twenty seconds later it is on its way");
        }

        // Houses round a corner of the ring the town's guards stand on push that guard's place one tile out, a step short of
        // where heroes heal. A hurt hero walked home to it and stood there, 24 and 39 seconds in two of sixty-four matches.
        [Test]
        public void AHurtHeroGoesHomeAllTheWayToWhereItHeals()
        {
            var m = New();
            var o = m.State.Map.TownHalls[0];
            TestWorld.CompleteBuilding(m, 0, "house", o.X + 4, o.Y - 4);
            TestWorld.CompleteBuilding(m, 0, "house", o.X + 4, o.Y - 2);
            TestWorld.CompleteBuilding(m, 0, "house", o.X + 6, o.Y - 3);
            var hero = HeroSystem.HeroUnit(m.State, Teams.At(m.State, 0, 0));
            hero.Pos = Geo.TileCenter(new TilePos(o.X + 8, o.Y - 6));
            hero.Hp = hero.MaxHp / 5;
            TestWorld.Run(m, 100);
            Assert.IsTrue(HeroRoute.OnPlaza(m.State, m.Defs, 0, hero.Pos), "ten seconds later it is at the hall");
        }

        // A wide piece of open ground, away from both towns.
        static TilePos Open(Match m, int w, int h)
        {
            var s = m.State;
            for (int y = 24; y < s.Map.Height - 24; y++)
                for (int x = 24; x < s.Map.Width - 24; x++)
                {
                    bool free = true;
                    for (int k = 0; k < w * h && free; k++)
                    {
                        var at = new TilePos(x + k % w, y + k / w);
                        free = s.Occupancy.BuildingAt(at) == 0 && !TerrainRules.Blocks(s, at);
                    }
                    if (free) return new TilePos(x, y);
                }
            throw new AssertionException("no open ground of " + w + " by " + h);
        }

        // A yard that is open only at the back, between a hero and where it wants to go. It walked in, went one step back
        // by the way round, saw three free tiles ahead and walked in again: it stood there until something else called it.
        [Test]
        public void AHeroGoesRoundAYardAndDoesNotTurnBackIntoIt()
        {
            var m = New();
            var o = Open(m, 24, 14);
            for (int x = 4; x < 12; x += 2) { TestWorld.CompleteBuilding(m, 0, "house", o.X + x, o.Y + 2); TestWorld.CompleteBuilding(m, 0, "house", o.X + x, o.Y + 10); }
            for (int y = 2; y < 12; y += 2) TestWorld.CompleteBuilding(m, 0, "house", o.X + 12, o.Y + y);
            var h = Teams.At(m.State, 0, 0);
            var hero = HeroSystem.HeroUnit(m.State, h);
            var plan = TeamSystem.Of(m.State, h);
            hero.Pos = Geo.TileCenter(new TilePos(o.X + 6, o.Y + 6));
            h.Mode = HeroMode.Lane;
            plan.HasWalk = true;
            plan.WalkTo = Geo.TileCenter(new TilePos(o.X + 20, o.Y + 6));
            for (int i = 0; i < 300; i++) MovementSystem.Step(m.State, m.Defs);
            Assert.Less(Geo.DistSq(hero.Pos, plan.WalkTo), 1000L * 1000, "in thirty seconds it is there");
        }

        // The way round ends on even tiles only. With the house on that tile a hero stopped before the house, seventeen
        // seconds long at a gate of the crater, twenty seconds into a match.
        [Test]
        public void AHeroGetsToAPlaceRightBehindAHouse()
        {
            var m = New();
            var o = Open(m, 12, 8);
            int x = (o.X + 5) | 1, y = (o.Y + 3) & ~1; // the house stands on x and x + 1, and x + 1 is even
            TestWorld.CompleteBuilding(m, 0, "house", x, y);
            var h = Teams.At(m.State, 0, 0);
            var hero = HeroSystem.HeroUnit(m.State, h);
            var plan = TeamSystem.Of(m.State, h);
            hero.Pos = Geo.TileCenter(new TilePos(x - 3, y));
            h.Mode = HeroMode.Lane;
            plan.HasWalk = true;
            plan.WalkTo = Geo.TileCenter(new TilePos(x + 2, y));
            for (int i = 0; i < 100; i++) MovementSystem.Step(m.State, m.Defs);
            Assert.Less(Geo.DistSq(hero.Pos, plan.WalkTo), 1000L * 1000, "in ten seconds it is there");
        }

        // On its way up to a tower it may not enter alone, a hero stopped a step and a half before a bend of its trail,
        // where the rules still sent it to that bend: it stood there until soldiers came by.
        [Test]
        public void AHeroWithNobodyToFollowWalksAllTheWay()
        {
            var m = New();
            var h = Teams.At(m.State, 0, 0);
            var hero = HeroSystem.HeroUnit(m.State, h);
            var plan = TeamSystem.Of(m.State, h);
            var o = Open(m, 6, 6);
            hero.Pos = Geo.TileCenter(new TilePos(o.X + 2, o.Y + 2));
            h.Mode = HeroMode.Group;
            plan.HasWalk = true;
            plan.WalkTo = new Vec2i(hero.Pos.X + 1300, hero.Pos.Y);
            for (int i = 0; i < 20; i++) MovementSystem.Step(m.State, m.Defs);
            Assert.AreEqual(plan.WalkTo.X, hero.Pos.X);
        }

        // Heroes at the hall wanted a Powder House in the middle of a block of houses, and stood fifteen seconds for it each time.
        [Test]
        public void AHeroTurnsAsideOnlyToAWellItCanWalkTo()
        {
            var m = New();
            var s = m.State;
            var o = s.Map.TownHalls[0];
            var well = TestWorld.CompleteBuilding(m, 0, "powderhouse", o.X + 8, o.Y + 8);
            well.Workers = 1;
            well.Cooldown = 2;
            WellSystem.Step(s, m.Defs); // the first well makes the system live
            well.Cooldown = 0;
            var h = Teams.At(s, 0, 0);
            var hero = HeroSystem.HeroUnit(s, h);
            hero.Pos = HeroRoute.ArrivalPoint(s, m.Defs, h);
            Assert.IsTrue(WellSystem.Steer(s, m.Defs, h, hero, HeroMode.Lane, false, out _), "open ground all round it");
            for (int k = 0; k < 9; k++) if (k != 4) TestWorld.CompleteBuilding(m, 0, "house", o.X + 6 + k % 3 * 2, o.Y + 6 + k / 3 * 2);
            Assert.IsFalse(WellSystem.Steer(s, m.Defs, h, hero, HeroMode.Lane, false, out _), "houses all round it");
        }

        // A hero may stand still for one reason, and the rules can say which: the tower ahead is too strong without soldiers.
        [Test]
        public void AHeroThatStandsOutInTheFieldSaysItWaitsForSoldiers()
        {
            var m = New();
            var h = Teams.At(m.State, 0, 0);
            var at = default(Vec2i);
            int still = 0, waits = 0;
            for (int i = 0; i < 1500; i++)
            {
                m.State.Units.RemoveAll(u => !u.IsHero);
                m.Tick();
                var hero = HeroSystem.HeroUnit(m.State, h);
                still = hero.Pos.X == at.X && hero.Pos.Y == at.Y ? still + 1 : 0;
                at = hero.Pos;
                if (still < 20 || Defence.InZone(m.State, m.Defs, 0, at)) continue;
                Assert.AreEqual(HeroTask.WaitsForSoldiers, HeroNow.Of(m.State, m.Defs, h));
                waits++;
            }
            Assert.Greater(waits, 0, "nobody comes with it, so it waits outside the first tower");
        }
    }
}
