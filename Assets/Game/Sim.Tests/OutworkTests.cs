using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Land round: Outposts by hall tier, three places round each, and what the buildings there do while the Outpost stands.
    public class OutworkTests
    {
        static Match Calm(MapLayout layout = MapLayout.Badlands)
        {
            var defs = TestWorld.LoadDefs();
            defs.rules.waveIntervalTicks = 1000000;
            defs.rules.foodPerPersonPerMinute = 0;
            defs.rules.growthThreshold = 1000000000;
            var m = TestWorld.NewMatch(defs, layout, 5);
            TestWorld.NoHeroes(m);
            TestWorld.Give(m, 0, 0, 2000, 2000);
            m.Enqueue(new SetShopAuto { Player = 0, On = false });
            m.Enqueue(new SetShopAuto { Player = 1, On = false });
            return m;
        }

        // The nearest point of this kind outside player 0's last town edge, on its own half.
        static TilePos Site(Match m, Resource kind)
        {
            foreach (var p in m.State.Map.ResourcePoints) if (p.Kind == kind && p.Tier == 1) return p.Pos;
            Assert.Fail("no site");
            return default;
        }

        static Building Put(Match m, string id, TilePos near, int from = 0)
        {
            int def = TestWorld.Def(m, id);
            for (int r = from; r < 9; r++)
                for (int y = near.Y - r; y <= near.Y + r; y++)
                    for (int x = near.X - r; x <= near.X + r; x++)
                        if (Placement.Validate(m.State, m.Defs, 0, def, new TilePos(x, y)) == PlacementResult.Ok)
                        {
                            var b = TestWorld.CompleteBuilding(m, 0, id, x, y);
                            b.Assigned = m.Defs.buildings[def].workers;
                            return b;
                        }
            Assert.Fail("no spot for " + id);
            return null;
        }

        static void Lose(Match m, Building b) { b.Hp = 0; m.Tick(); }

        [Test]
        public void AsManyOutpostsAsTheHallAllows()
        {
            var m = Calm();
            Assert.AreEqual(1, Outworks.Cap(m.State, m.Defs, 0));
            Put(m, "outpost", Site(m, Resource.Gold), 3);
            var other = Site(m, Resource.Wood);
            Assert.AreEqual(PlacementResult.OutpostCap, Placement.Validate(m.State, m.Defs, 0, TestWorld.Def(m, "outpost"), new TilePos(other.X + 3, other.Y + 3)));
            m.State.Tech.Players[0].HallTier = 2;
            Assert.AreEqual(2, Outworks.Cap(m.State, m.Defs, 0));
            m.State.Tech.Players[0].HallTier = 3;
            Assert.AreEqual(4, Outworks.Cap(m.State, m.Defs, 0));
        }

        [Test]
        public void ThreePlacesRoundAnOutpostAndNoneWithoutOne()
        {
            var m = Calm();
            var site = Site(m, Resource.Gold);
            int store = TestWorld.Def(m, "storehouse"), picket = TestWorld.Def(m, "picket");
            Assert.AreEqual(PlacementResult.NeedsOutpost, Placement.Validate(m.State, m.Defs, 0, store, new TilePos(site.X + 3, site.Y + 3)));
            var post = Put(m, "outpost", site, 3);
            Put(m, "storehouse", post.Origin, 2);
            Put(m, "bunkhouse", post.Origin, 2);
            Assert.AreEqual(1, Outworks.FreeBy(m.State, m.Defs, post));
            Put(m, "picket", post.Origin, 2);
            Assert.AreEqual(PlacementResult.OutpostFull, Placement.Validate(m.State, m.Defs, 0, picket, new TilePos(post.Origin.X + 1, post.Origin.Y + 1)));

            var old = Calm(MapLayout.ThreeLanes);
            Assert.AreEqual(-1, DefIndex.Building(old.Defs, "storehouse"), "the old maps do not have them");
        }

        [Test]
        public void AStorehouseSavesTheWalkAndStopsWithItsOutpost()
        {
            var m = Calm();
            var mine = Put(m, "mine", Site(m, Resource.Gold));
            int walk = Gathering.TripTicks(m.State, m.Defs, mine);
            var post = Put(m, "outpost", mine.Origin, 3);
            var store = Put(m, "storehouse", mine.Origin, 2);
            int shorter = Gathering.TripTicks(m.State, m.Defs, mine);
            Assert.Less(shorter * 2, walk);
            Lose(m, post);
            Assert.IsTrue(Outworks.Stopped(m.State, m.Defs, store));
            Assert.AreEqual(walk, Gathering.TripTicks(m.State, m.Defs, mine), "lost with the Outpost");
            Put(m, "outpost", mine.Origin, 3);
            Assert.AreEqual(shorter, Gathering.TripTicks(m.State, m.Defs, mine), "and won back with it");
            TestContext.WriteLine("trip " + walk + " -> " + shorter + " ticks");
        }

        [Test]
        public void BunkhouseStampMillAndDeepShaft()
        {
            var m = Calm();
            var s = m.State;
            TestWorld.Give(m, 0, 2000, 2000, 2000);
            s.Players[0].Population = 40;
            var site = Site(m, Resource.Gold);
            var mine = Put(m, "mine", site);
            var post = Put(m, "outpost", mine.Origin, 3);
            int load = Gathering.Load(s, m.Defs, mine);
            Put(m, "stampmill", post.Origin, 2);
            Assert.AreEqual(load * (100 + m.Defs.land.outworks.boostPercent) / 100, Gathering.Load(s, m.Defs, mine));
            var bunk = Put(m, "bunkhouse", post.Origin, 2);
            TestWorld.Run(m, 5);
            Gathering.Haulers(s, mine.Id, out int count, out _);
            Assert.AreEqual(mine.Workers + 4, count, "four more people at the mine");
            Assert.AreEqual(4, bunk.Workers);

            int point = Gathering.PointOf(s, m.Defs, mine);
            s.Land.PointLeft[point] = 0;
            Assert.AreEqual(m.Defs.land.spentYieldPercent, Land.YieldPercent(s, m.Defs, mine), "a spent vein out here keeps its share (land.spentYieldPercent)");
            var shaft = Put(m, "deepshaft", post.Origin, 2);
            Assert.AreEqual(50, Land.YieldPercent(s, m.Defs, mine));
            TestWorld.Run(m, 5);
            Assert.Greater(mine.Workers, 0);
            Lose(m, post);
            TestWorld.Run(m, 2);
            Assert.AreEqual(m.Defs.land.spentYieldPercent, Land.YieldPercent(s, m.Defs, mine), "the deep shaft lost with its Outpost: back to the spent share, never 0");
            Assert.AreEqual(0, bunk.Assigned, "and its people are free");
            Assert.IsTrue(shaft.Complete);
        }

        [Test]
        public void ARanchFeedsAndAGuardPostShootsOnlyWhileTheOutpostStands()
        {
            var m = Calm();
            var s = m.State;
            s.Players[0].Population = 40;
            var post = Put(m, "outpost", Site(m, Resource.Gold), 3);
            post.HandSet = true;
            var ranch = Put(m, "ranch", post.Origin, 2);
            var guard = Put(m, "picket", post.Origin, 2);
            s.Players[0].Food = 0;
            TestWorld.Run(m, 600);
            Assert.AreEqual(70000, s.Players[0].Food, 2000);
            Lose(m, post);
            TestWorld.Run(m, 2);
            Assert.AreEqual(0, ranch.Workers);
            var raider = TestWorld.SpawnUnit(m, 1, "deputy", new TilePos(guard.Origin.X + 2, guard.Origin.Y + 2));
            guard.Hp = 100000;
            int hp = raider.Hp;
            TestWorld.Run(m, 30);
            Assert.AreEqual(hp, raider.Hp, "silent");
        }

        [Test]
        public void TheRoadToARelayStationKeepsAHorse()
        {
            var m = Calm();
            var s = m.State;
            var post = Put(m, "outpost", Site(m, Resource.Gold), 3);
            var relay = Put(m, "relaystation", post.Origin, 2);
            var hall = Defence.HallCentre(s, m.Defs, 0);
            var to = Gathering.Centre(m.Defs, relay);
            var half = new Vec2i((hall.X + to.X) / 2, (hall.Y + to.Y) / 2);
            Assert.IsTrue(Outworks.OnRoad(s, m.Defs, 0, half));
            Assert.IsFalse(Outworks.OnRoad(s, m.Defs, 1, half));
            Assert.IsFalse(Outworks.OnRoad(s, m.Defs, 0, new Vec2i(48000, 48000)));
            Lose(m, post);
            Assert.IsFalse(Outworks.OnRoad(s, m.Defs, 0, half));
        }

        [Test]
        public void PeopleLeaveAWorkedOutHomeVeinForAFullOne()
        {
            var m = Calm();
            var s = m.State;
            s.Players[0].Population = 4;
            TilePos home = default;
            int point = -1;
            for (int i = 0; i < s.Map.ResourcePoints.Length && point < 0; i++)
                if (s.Map.ResourcePoints[i].Kind == Resource.Gold && s.Map.ResourcePoints[i].Tier == 0) { point = i; home = s.Map.ResourcePoints[i].Pos; }
            var old = Put(m, "mine", home);
            var far = Put(m, "mine", Site(m, Resource.Gold));
            old.HandSet = false; far.HandSet = false; old.Assigned = 0; far.Assigned = 0;
            foreach (var b in s.Buildings) if (b.Owner == 0 && b != old && b != far) { b.HandSet = true; b.Assigned = 0; }
            TestWorld.Run(m, 3);
            int hands = old.Workers + far.Workers;
            Assert.Greater(old.Workers, 0);
            s.Land.PointLeft[point] = 0;
            TestWorld.Run(m, 3);
            Assert.IsTrue(Land.Lean(s, m.Defs, old));
            Assert.AreEqual(System.Math.Min(hands, m.Defs.buildings[far.Def].workers), far.Workers);
            s.Land.PointLeft[Gathering.PointOf(s, m.Defs, far)] = 0;
            TestWorld.Run(m, 3);
            Assert.AreEqual(0, far.Workers);
            Assert.AreEqual(System.Math.Min(hands, m.Defs.buildings[old.Def].workers), old.Workers, "back to what is left at home");
        }

        [Test]
        public void TheBotHoldsOutpostsAndBuildsRoundThem()
        {
            int built = 0, posts = 0;
            for (int seed = 1; seed <= 3; seed++)
            {
                var live = new MatchSession(MapLayout.Badlands, seed, 1, 0, TestWorld.LoadDefs(), oldGame: true) { BotPlaysHuman = true };
                var seen = new System.Collections.Generic.SortedDictionary<int, string>();
                var s = live.Match.State;
                var d = live.Match.Defs;
                while (s.Winner == Winner.None && s.Tick < 12000)
                {
                    live.Step();
                    foreach (var b in s.Buildings)
                    {
                        if (seen.ContainsKey(b.Id)) continue;
                        if (b.Def == FortSystem.OutpostDef(d)) { posts++; seen[b.Id] = "p" + b.Owner + " outpost " + s.Tick / 600; }
                        else if (Outworks.Of(d, b.Def) != null) { built++; seen[b.Id] = "p" + b.Owner + " " + d.buildings[b.Def].id + " " + s.Tick / 600; }
                    }
                }
                TestContext.WriteLine("seed " + seed + " to minute " + s.Tick / 600 + ": " + string.Join(", ", seen.Values));
            }
            Assert.Greater(posts, 0);
            Assert.Greater(built, 0);
        }
    }
}
