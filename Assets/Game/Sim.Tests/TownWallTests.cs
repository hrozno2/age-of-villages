using System.Collections.Generic;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Town-wall round: the Town Wall, the tower cap, fortify, outposts and hauler escorts. Badlands, teams of one.
    public class TownWallTests
    {
        static Match NewBadlands()
        {
            var m = TestWorld.NewMatch(TestWorld.LoadDefs(), MapLayout.Badlands, 1);
            m.Tick();
            TestWorld.NoHeroes(m);
            return m;
        }

        static int Sections(Match m, int player, bool gates)
        {
            int n = 0;
            foreach (var b in m.State.Buildings)
                if (b.Owner == player && b.Hp > 0 && (gates ? b.Def == Walls.GateDef(m.State) : Walls.IsPieceDef(m.State, b.Def))) n++;
            return n;
        }

        static bool HasEvent(Match m, FortEventKind kind, int player)
        {
            foreach (var e in m.State.Fort.Events) if (e.Kind == kind && e.Player == player) return true;
            return false;
        }

        // Buys the wall for player 0 and runs until every section is up.
        static FortSide RaiseWall(Match m)
        {
            TestWorld.Give(m, 0, 500, 2000, 2000);
            m.Enqueue(new BuyTownWall { Player = 0 });
            m.Tick();
            var f = FortSystem.Side(m.State, 0);
            for (int i = 0; i < 3000 && f.Raise < f.Ring.Count; i++) m.Tick();
            return f;
        }

        [Test]
        public void BuyingTheTownWallRaisesARingWithAGatePerLaneSectionBySection()
        {
            var m = NewBadlands();
            var s = m.State;
            var d = m.Defs;
            TestWorld.Give(m, 0, 500, 1000, 1000);
            Assert.IsFalse(Walls.Enclosed(s, d, 0));
            m.Enqueue(new BuyTownWall { Player = 0 });
            m.Tick();
            var f = FortSystem.Side(s, 0);
            Assert.AreEqual(1, f.Level);
            Assert.AreEqual((1000 - d.fort.wallLevels[0].costWood) * 1000, s.Players[0].Wood, "paid in wood");
            Assert.Greater(f.Ring.Count, 20);
            TestWorld.Run(m, 10 * d.fort.raiseTicksPerSection);
            int early = Sections(m, 0, false);
            Assert.Greater(early, 3, "sections rise one by one");
            Assert.Less(early, f.Ring.Count, "not all at once");
            Assert.IsFalse(Walls.Enclosed(s, d, 0) && early < 4);

            for (int i = 0; i < 3000 && f.Raise < f.Ring.Count; i++) m.Tick();
            Assert.AreEqual(f.Ring.Count, f.Raise);
            int gates = Sections(m, 0, true);
            Assert.GreaterOrEqual(gates, s.Map.Lanes.Length, "a gate where each lane leaves");
            // Wall-edge round: the lanes' gates and the roads' gates to the near holdings, each widened by fort.gateWidenTiles.
            int roads = 0;
            foreach (var rp in s.Map.ResourcePoints) if (rp.Tier >= 1 && rp.Tier <= d.fort.wallRoadGateTier) roads++;
            Assert.LessOrEqual(gates, (s.Map.Lanes.Length + roads / 2) * (1 + 2 * d.fort.gateWidenTiles) + 2, "widened by fort.gateWidenTiles, and few others");
            Assert.IsTrue(Walls.Enclosed(s, d, 0), "the ring closes the town");
            Assert.IsTrue(HasEvent(m, FortEventKind.WallUp, 0));
            foreach (var b in s.Buildings)
                if (b.Owner == 0 && Walls.IsPieceDef(s, b.Def)) Assert.AreEqual(d.fort.wallLevels[0].sectionHp, b.Hp);

            m.Enqueue(new BuyTownWall { Player = 0 });
            int wood = s.Players[0].Wood;
            m.Tick();
            Assert.AreEqual(wood, s.Players[0].Wood, "bought once");

            var one = TestWorld.NewMatch(TestWorld.LoadDefs(), MapLayout.OneLane, 1);
            TestWorld.Give(one, 0, 500, 1000, 1000);
            one.Enqueue(new BuyTownWall { Player = 0 });
            one.Tick();
            Assert.AreEqual(0, FortSystem.WallLevel(one.State, 0), "no Town Wall off Badlands");
        }

        [Test]
        public void AStandingTownWallShieldsTheHallAndInnerTowersButNotTheOuterOnes()
        {
            var m = NewBadlands();
            var s = m.State;
            var d = m.Defs;
            Building hall = null, inner = null, outer = null;
            foreach (var b in s.Buildings)
            {
                if (b.Owner != 0) continue;
                int tier = d.buildings[b.Def].laneTier;
                if (tier >= 3) hall = b; else if (tier == 2 && inner == null) inner = b; else if (tier == 1 && outer == null) outer = b;
            }
            Assert.IsNotNull(hall); Assert.IsNotNull(inner); Assert.IsNotNull(outer);
            Assert.AreEqual(1000, FortSystem.WallShield(s, d, hall, 1000), "no wall, no shield");
            var f = RaiseWall(m);
            Assert.AreEqual(f.Ring.Count, f.Raise);
            int shielded = 1000 * d.fort.wallShieldPercent / 100;
            Assert.AreEqual(shielded, FortSystem.WallShield(s, d, hall, 1000), "the hall takes wallShieldPercent");
            Assert.AreEqual(shielded, FortSystem.WallShield(s, d, inner, 1000));
            Assert.AreEqual(1000, FortSystem.WallShield(s, d, outer, 1000), "outer towers stand outside the wall");
            Assert.AreEqual(1, FortSystem.WallShield(s, d, hall, 1), "never below 1");

            // A fallen section gives back its share of the shield.
            foreach (var b in s.Buildings) if (b.Owner == 0 && Walls.IsPieceDef(s, b.Def)) { b.Hp = 0; break; }
            m.Tick();
            Assert.Greater(FortSystem.WallShield(s, d, hall, 1000), shielded);
            Assert.Less(FortSystem.WallShield(s, d, hall, 1000), 1000);

            // From High noon the shield fades, and is gone after enough steps.
            while (s.Tick < d.lane.highNoonStartTicks + 6 * d.lane.highNoonStepTicks) m.Tick();
            Assert.AreEqual(1000, FortSystem.WallShield(s, d, hall, 1000), "late in the match the wall no longer shields");
        }

        [Test]
        public void TheTimberWallGivesCoverAndTheStoneWallItsWalkway()
        {
            var m = NewBadlands();
            var s = m.State;
            var d = m.Defs;
            d.land.townRadius.RemoveRange(1, d.land.townRadius.Count - 1); // land round: a town that does not grow, so the wall stays put
            var f = RaiseWall(m);
            var gate = f.Ring[0];
            var inside = TestWorld.SpawnUnit(m, 0, "deputy", new TilePos(gate.X, gate.Y - 1));
            var shooter = TestWorld.SpawnUnit(m, 1, "gunslinger", new TilePos(gate.X + 1, gate.Y + 2));
            var gun = d.units[shooter.Def];
            var tower = TestWorld.CompleteBuilding(m, 0, "watchtower", gate.X - 2, gate.Y - 1);
            Assert.AreEqual(100, Walls.Cover(s, d, shooter, gun, inside, 100), "a palisade gives no cover");
            Assert.AreEqual(0, Walls.TowerRangeBonus(s, d, tower), "nor a walkway");

            s.Tech.Players[0].HallTier = 3;
            TestWorld.Give(m, 0, 500, 2000, 2000);
            m.Enqueue(new UpgradeTownWall { Player = 0 });
            TestWorld.Run(m, d.fort.wallLevels[1].ticks + 2);
            Assert.AreEqual(2, f.Level);
            s.Units.Remove(inside); s.Units.Remove(shooter); // they walked off while the wall was building
            inside = TestWorld.SpawnUnit(m, 0, "deputy", new TilePos(gate.X, gate.Y - 1));
            shooter = TestWorld.SpawnUnit(m, 1, "gunslinger", new TilePos(gate.X + 1, gate.Y + 2));
            foreach (var b in s.Buildings)
                if (b.Owner == 0 && Walls.IsPieceDef(s, b.Def)) Assert.AreEqual(d.fort.wallLevels[1].sectionHp, b.Hp, "every section gains health");
            Assert.AreEqual(d.walls.coverDamagePercent, Walls.Cover(s, d, shooter, gun, inside, 100), "the timber wall covers defenders");
            Assert.AreEqual(d.walls.coverDamagePercent, Walls.Siege(s, d, shooter, gun, tower, 100), "and turrets inside");
            Assert.AreEqual(0, Walls.TowerRangeBonus(s, d, tower));

            m.Enqueue(new UpgradeTownWall { Player = 0 });
            TestWorld.Run(m, d.fort.wallLevels[2].ticks + 2);
            Assert.AreEqual(3, f.Level);
            Assert.AreEqual(d.walls.towerRangeBonus, Walls.TowerRangeBonus(s, d, tower), "the walkway gives towers range");
        }

        [Test]
        public void RepairHealsTheRingAndRaisesALostSectionAgain()
        {
            var m = NewBadlands();
            var s = m.State;
            var d = m.Defs;
            var f = RaiseWall(m);
            int full = Sections(m, 0, false);
            Assert.AreEqual(FortResult.NothingToRepair, FortSystem.CheckRepair(s, d, 0));
            Building lost = null, hurt = null;
            foreach (var b in s.Buildings)
                if (b.Owner == 0 && b.Def == Walls.WallDef(s)) { if (lost == null) lost = b; else { hurt = b; break; } }
            var at = lost.Origin;
            lost.Hp = 0;
            hurt.Hp = 10;
            m.Tick();
            Assert.AreEqual(full - 1, Sections(m, 0, false));
            Assert.IsTrue(HasEvent(m, FortEventKind.WallBreached, 0));
            Assert.IsFalse(Walls.Enclosed(s, d, 0), "breached");

            var price = FortSystem.RepairPrice(s, d, 0);
            Assert.Greater(price.Wood, 0);
            Assert.Less(price.Wood, d.fort.wallLevels[0].costWood, "a repair costs a share of the wall");
            TestWorld.Give(m, 0, 500, 1000, 1000);
            m.Enqueue(new RepairTownWall { Player = 0 });
            TestWorld.Run(m, 2 * d.fort.raiseTicksPerSection + 2);
            Assert.AreEqual((1000 - price.Wood) * 1000, s.Players[0].Wood);
            Assert.AreEqual(d.fort.wallLevels[0].sectionHp, hurt.Hp, "healed");
            Assert.AreNotEqual(0, s.Occupancy.BuildingAt(at), "the lost section rose again");
            Assert.IsTrue(Walls.Enclosed(s, d, 0));
        }

        [Test]
        public void WatchtowersAreCappedPerTownAndStronger()
        {
            var m = NewBadlands();
            var s = m.State;
            var d = m.Defs;
            int tower = TestWorld.Def(m, "watchtower");
            var hall = s.Map.TownHalls[0];
            for (int i = 0; i < d.fort.towerCap; i++) TestWorld.CompleteBuilding(m, 0, "watchtower", hall.X + 4 + i * 2, hall.Y + 4);
            TestWorld.Give(m, 0, 500, 1000, 1000);
            var spot = new TilePos(hall.X + 4, hall.Y + 6);
            Assert.AreEqual(PlacementResult.TowerCap, Placement.Validate(s, d, 0, tower, spot));
            Building first = null;
            foreach (var b in s.Buildings) if (b.Def == tower) { first = b; break; }
            Assert.AreEqual(d.buildings[tower].hp * (100 + d.fort.towerHpPercent) / 100, TownTech.MaxHp(s, d, first));
            var creep = TestWorld.SpawnUnit(m, 1, "deputy", spot);
            Assert.AreEqual(d.buildings[tower].towerDamage * (100 + d.fort.towerDamagePercent) / 100, TownTech.TowerDamage(s, d, first, creep));

            var lanes = TestWorld.NewMatch(TestWorld.LoadDefs(), MapLayout.ThreeLanes, 1);
            int t3 = TestWorld.Def(lanes, "watchtower");
            var b3 = TestWorld.CompleteBuilding(lanes, 0, "watchtower", lanes.State.Map.TownHalls[0].X + 4, lanes.State.Map.TownHalls[0].Y + 4);
            Assert.AreEqual(lanes.Defs.buildings[t3].hp, TownTech.MaxHp(lanes.State, lanes.Defs, b3), "other maps unchanged");
        }

        // An outlying resource point of the player's own half with a free claim, and a camp on it.
        static Building OutlyingCamp(Match m, out ResourcePoint point)
        {
            var s = m.State;
            var d = m.Defs;
            var hall = Defence.HallCentre(s, d, 0);
            foreach (var p in s.Map.ResourcePoints)
            {
                if (Placement.InZone(s, d, 0, p.Pos) || Placement.InZone(s, d, 1, p.Pos)) continue;
                if (Geo.DistSq(Geo.TileCenter(p.Pos), hall) > Geo.DistSq(Geo.TileCenter(p.Pos), Defence.HallCentre(s, d, 1))) continue;
                string id = p.Kind == Resource.Food ? "homestead" : p.Kind == Resource.Wood ? "lumbercamp" : "mine";
                int def = TestWorld.Def(m, id);
                for (int y = p.Pos.Y - 1; y <= p.Pos.Y; y++)
                    for (int x = p.Pos.X - 1; x <= p.Pos.X; x++)
                        if (Placement.Validate(s, d, 0, def, new TilePos(x, y)) == PlacementResult.Ok)
                        {
                            point = p;
                            return TestWorld.CompleteBuilding(m, 0, id, x, y);
                        }
            }
            throw new System.InvalidOperationException("no outlying point");
        }

        [Test]
        public void FortifyGivesACampHealthAndAGuardPostOnce()
        {
            var m = NewBadlands();
            var s = m.State;
            var d = m.Defs;
            TestWorld.Give(m, 0, 500, 1000, 1000);
            var camp = OutlyingCamp(m, out _);
            int hp = camp.Hp;
            m.Enqueue(new FortifyBuilding { Player = 0, BuildingId = camp.Id });
            m.Tick();
            Assert.IsTrue(FortSystem.IsFortified(s, camp.Id));
            Assert.AreEqual(hp + d.buildings[camp.Def].hp * d.fort.fortifyHpPercent / 100, camp.Hp);
            Assert.AreEqual(TownTech.MaxHp(s, d, camp), camp.Hp);
            Building post = null;
            foreach (var b in s.Buildings) if (b.Def == FortSystem.GuardDef(d)) post = b;
            Assert.IsNotNull(post, "a guard post stands beside the camp");
            Assert.AreEqual(0, post.Owner);
            Assert.LessOrEqual(System.Math.Abs(post.Origin.X - camp.Origin.X), 2);
            Assert.AreEqual((1000 - d.fort.fortifyCostWood) * 1000, s.Players[0].Wood);
            Assert.AreEqual(FortResult.Fortified, FortSystem.CheckFortify(s, d, 0, camp.Id));
            var house = TestWorld.CompleteBuilding(m, 0, "house", TestWorld.Spot(m, 0, Terrain.Dirt).X, TestWorld.Spot(m, 0, Terrain.Dirt).Y);
            Assert.AreEqual(FortResult.NotACamp, FortSystem.CheckFortify(s, d, 0, house.Id));
        }

        [Test]
        public void AnOutpostStandsByAResourcePointShootsAndCallsRaiders()
        {
            var m = NewBadlands();
            var s = m.State;
            var d = m.Defs;
            TestWorld.Give(m, 0, 500, 1000, 1000);
            int outpost = FortSystem.OutpostDef(d);
            Assert.GreaterOrEqual(outpost, 0);
            Assert.AreEqual(PlacementResult.OutpostInTown, Placement.Validate(s, d, 0, outpost, TestWorld.Spot(m, 0, Terrain.Dirt)));
            OutlyingCamp(m, out var point);
            TilePos spot = new TilePos(-1, -1);
            for (int r = 3; r >= -3 && spot.X < 0; r--)
                for (int c = -3; c <= 3 && spot.X < 0; c++)
                    if (Placement.Validate(s, d, 0, outpost, new TilePos(point.Pos.X + c, point.Pos.Y + r)) == PlacementResult.Ok) spot = new TilePos(point.Pos.X + c, point.Pos.Y + r);
            Assert.GreaterOrEqual(spot.X, 0, "an outpost fits by an outlying point");
            m.Enqueue(new PlaceBuilding { Player = 0, Def = outpost, Origin = spot });
            m.Tick();
            Building post = null;
            foreach (var b in s.Buildings) if (b.Def == outpost) post = b;
            Assert.IsNotNull(post);
            post.Hp = d.buildings[outpost].hp; post.Complete = true; post.BuildProgress = d.buildings[outpost].buildTicks;
            var raider = TestWorld.SpawnUnit(m, 1, "deputy", new TilePos(spot.X + 3, spot.Y));
            int hp = raider.Hp;
            m.Tick();
            Assert.IsTrue(HasEvent(m, FortEventKind.RaidersNear, 0), "the outpost calls the raiders");
            TestWorld.Run(m, 12);
            Assert.Less(raider.Hp, hp, "and shoots them");
            int alerts = 0;
            foreach (var e in s.Fort.Events) if (e.Kind == FortEventKind.RaidersNear) alerts++;
            Assert.AreEqual(1, alerts, "one alert per cooldown");
        }

        [Test]
        public void EscortsNeedTheSheriffCostAWageAndShootBack()
        {
            var m = NewBadlands();
            var s = m.State;
            var d = m.Defs;
            TestWorld.Give(m, 0, 500, 1000, 1000);
            m.Enqueue(new SetHaulerEscort { Player = 0, On = true });
            m.Tick();
            Assert.IsFalse(FortSystem.Side(s, 0).Escorts, "needs a Sheriff's Office");
            var spot = TestWorld.Spot(m, 0, Terrain.Dirt);
            TestWorld.CompleteBuilding(m, 0, d.fort.escortBuilding, spot.X, spot.Y);
            m.Enqueue(new SetHaulerEscort { Player = 0, On = true });
            m.Tick();
            Assert.IsTrue(FortSystem.Side(s, 0).Escorts);
            TestWorld.Give(m, 0, 500, 1000, 1000);
            int gold = s.Players[0].Gold;
            TestWorld.Run(m, 600);
            int paid = gold - s.Players[0].Gold;
            Assert.GreaterOrEqual(paid, d.fort.escortGoldPerMinute * 1000 - 1000, "about a minute's wage (other gold aside)");

            var raider = TestWorld.SpawnUnit(m, 1, "deputy", spot);
            int hp = raider.Hp;
            Assert.AreEqual(d.gather.downTicks * d.fort.escortDownPercent / 100, FortSystem.EscortHit(s, d, 0, raider, d.gather.downTicks));
            Assert.AreEqual(hp - d.fort.escortDamage, raider.Hp, "the deputy shoots back");
            Assert.AreEqual(d.gather.downTicks, FortSystem.EscortHit(s, d, 1, raider, d.gather.downTicks), "no escort, no answer");
        }
    
        // Wall-edge round: the owner's playtest town (seed 77003): its home buildings, then a camp and a Mine on the
        // near holdings outside the base.
        static readonly string[] HomeIds = { "lumbercamp", "lumbercamp", "mine", "mine", "depot", "depot", "watchtower", "watchtower", "watchtower", "watchtower", "homestead", "homestead" };
        static readonly int[] HomeX = { 19, 21, 19, 22, 20, 20, 26, 26, 24, 21, 4, 7 }, HomeY = { 4, 4, 15, 16, 2, 18, 9, 15, 20, 24, 18, 18 };

        // Inside the player's closed ring: a free tile beside the building is behind the wall (its own tiles never are).
        static bool Inside(Match m, Building b)
        {
            var bd = m.Defs.buildings[b.Def];
            for (int y = b.Origin.Y - 1; y <= b.Origin.Y + bd.height; y++)
                for (int x = b.Origin.X - 1; x <= b.Origin.X + bd.width; x++)
                    if (Walls.Behind(m.State, m.Defs, b.Owner, Geo.TileCenter(new TilePos(x, y)))) return true;
            return false;
        }

        [Test]
        public void TheTownWallRunsAlongTheTownsOuterEdgeWithTheHomeInsideAndTheHoldingsOut()
        {
            var m = NewBadlands();
            var s = m.State;
            var d = m.Defs;
            var home = new List<Building>();
            for (int i = 0; i < HomeIds.Length; i++) home.Add(TestWorld.CompleteBuilding(m, 0, HomeIds[i], HomeX[i], HomeY[i]));
            var far = new[] { TestWorld.CompleteBuilding(m, 0, "lumbercamp", 33, 23), TestWorld.CompleteBuilding(m, 0, "mine", 5, 42) };
            var oldRing = 0;
            foreach (var kv in BotWalls.StandardPlan(s, d, 0)) if (Walls.IsPieceDef(s, kv.Key)) oldRing++;
            var f = RaiseWall(m);
            Assert.IsTrue(Walls.Enclosed(s, d, 0), "the wall closes the town");
            Assert.Greater(f.Ring.Count, oldRing, "the wall stands further out than the old ring round the hall");
            for (int i = 0; i < home.Count; i++)
                Assert.IsTrue(Inside(m, home[i]), HomeIds[i] + " at " + HomeX[i] + "," + HomeY[i] + " is inside the wall");
            foreach (var b in far) Assert.IsFalse(Inside(m, b), d.buildings[b.Def].id + " at " + b.Origin.X + "," + b.Origin.Y + " is a holding outside");
            foreach (var b in home) Assert.Greater(b.Hp, 0, "no building is harmed by the wall");
            // Gates where the lanes and the roads out to the near holdings cross the line; the bot's ring is the same line.
            int gates = 0;
            foreach (bool g in f.Gate) if (g) gates++;
            int roads = 0;
            foreach (var rp in s.Map.ResourcePoints) if (rp.Tier >= 1 && rp.Tier <= d.fort.wallRoadGateTier) roads++;
            Assert.GreaterOrEqual(gates, s.Map.Lanes.Length + roads / 2, "a gate on each lane and each road out");
            var outline = BotWalls.TownWallOutline(s, d, 1);
            Assert.AreEqual(outline.Count, f.Ring.Count, "both towns' walls have the same length");
            TestContext.Out.WriteLine("Town Wall: " + f.Ring.Count + " ring tiles, " + f.Sections + " sections, " + gates + " gate tiles; the old ring " + oldRing);
        }

        [Test]
        public void CreepsAndHaulersStillGetInAndOutThroughTheGates()
        {
            var defs = TestWorld.LoadDefs();
            defs.rules.foodPerPersonPerMinute = 0;
            var m = TestWorld.NewMatch(defs, MapLayout.Badlands, 5);
            TestWorld.NoHeroes(m);
            var s = m.State;
            var mine = TestWorld.CompleteBuilding(m, 0, "mine", 5, 42); // a holding outside the wall
            var f = RaiseWall(m);
            Assert.IsTrue(Walls.Enclosed(s, defs, 0));
            s.Players[0].Gold = 0; // under the storage limit, so the mine's haulers keep hauling
            int loads = s.Gather.Loads[0];
            var lanes = new bool[s.Map.Lanes.Length];
            // A creep of the town at the start of each lane, inside the wall.
            for (int l = 0; l < lanes.Length; l++) TestWorld.SpawnUnit(m, 0, "deputy", s.Map.Lanes[l].Waypoints[0]).Lane = l;
            for (int t = 0; t < 4000; t++)
            {
                m.Tick();
                foreach (var u in s.Units)
                    if (u.Owner == 0 && !u.IsHero && u.Lane >= 0 && u.Lane < lanes.Length && Walls.Enclosed(s, defs, 0) && !Walls.Behind(s, defs, 0, u.Pos)) lanes[u.Lane] = true;
                foreach (var h in s.Gather.Haulers)
                {
                    var at = new TilePos(h.Pos.X / Geo.Tile, h.Pos.Y / Geo.Tile);
                    Assert.IsFalse(Walls.KindAt(s, at.X, at.Y) == Walls.WallPiece, "tick " + t + ": a hauler walked through a wall section");
                }
            }
            for (int l = 0; l < lanes.Length; l++) Assert.IsTrue(lanes[l], "the town's creeps march out on lane " + l);
            Assert.Greater(s.Gather.Loads[0] - loads, 5, "loads from the holding outside still come in through a gate");
            Assert.IsTrue(Walls.Enclosed(s, defs, 0) || f.Sections < f.Ring.Count, "nothing opened the wall but a fight");
        }
}
}
