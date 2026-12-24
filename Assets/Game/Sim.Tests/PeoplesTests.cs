using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>
    /// Peoples round: the Orcs' Ruckus (meter, build bonus, roar, Scrap-Sling) and the Humans' Supply Line (Depot,
    /// roads, supplied fighters and heroes, cut roads, Armoured Freight); the bots use both; a save brings both back.
    /// </summary>
    public class PeoplesTests
    {
        static Match NewMatch(GameDefs d, MapLayout layout, params string[] races)
        {
            return new Match(new MatchSetup
            {
                OldGame = true, Map = MapGenerator.Create(layout, 5), Seed = 5, TeamSize = 1, Comps = new[] { TeamComps.Classic, TeamComps.Classic },
                Races = races.Length == 0 ? null : races,
            }, d);
        }

        // The site nearest (row-major within the square) the tile where the player may place the building now, at least
        // minGap tiles from it; fails the test when there is none within eight tiles.
        static TilePos Site(Match m, int player, int def, TilePos near, int minGap)
        {
            for (int ring = minGap; ring <= 8; ring++)
                for (int dy = -ring; dy <= ring; dy++)
                    for (int dx = -ring; dx <= ring; dx++)
                    {
                        if (System.Math.Max(System.Math.Abs(dx), System.Math.Abs(dy)) != ring) continue;
                        var at = new TilePos(near.X + dx, near.Y + dy);
                        if (Placement.Validate(m.State, m.Defs, player, def, at) == PlacementResult.Ok) return at;
                    }
            Assert.Fail("no site for " + m.Defs.buildings[def].id + " near " + near.X + "," + near.Y);
            return default(TilePos);
        }

        // ---- Data ----

        [Test]
        public void TheShippedPeoplesNumbersAreValidAndABadOneIsReported()
        {
            var d = TestWorld.LoadDefs();
            Assert.IsNotNull(d.peoples); Assert.IsNotNull(d.peoples.ruckus); Assert.IsNotNull(d.peoples.supply);
            CollectionAssert.IsEmpty(DefIndex.Validate(d));
            d.peoples.ruckus.decayPerTick = 0;
            d.peoples.supply.roadReach = 0;
            d.peoples.supply.freight.trainDamagePercent = 0;
            d.peoples.ruckus.sling.building.towerDamage = 0;
            var errors = DefIndex.Validate(d);
            Assert.IsTrue(errors.Any(e => e.Contains("decayPerTick")), string.Join("\n", errors));
            Assert.IsTrue(errors.Any(e => e.Contains("roadReach")));
            Assert.IsTrue(errors.Any(e => e.Contains("trainDamagePercent")));
            Assert.IsTrue(errors.Any(e => e.Contains("sling.building")));
        }

        [Test]
        public void EachMechanicIsDescribedWithItsNumbers()
        {
            var d = TestWorld.LoadDefs();
            Assert.IsTrue(PeoplesSystem.Describe(d, "orc", out string name, out string text));
            Assert.AreEqual(d.peoples.ruckus.name, name);
            StringAssert.Contains(d.peoples.ruckus.buildPercent + "%", text);
            Assert.IsTrue(PeoplesSystem.Describe(d, "human", out name, out text));
            Assert.AreEqual(d.peoples.supply.name, name);
            StringAssert.Contains(d.peoples.supply.fighterPercent + "%", text);
            Assert.IsFalse(PeoplesSystem.Describe(d, "elf", out name, out text));
        }

        // ---- The Ruckus ----

        [Test]
        public void OnlyAnOrcTownHasTheMeterAndAMatchWithoutOneKeepsNoRuckusState()
        {
            var plain = NewMatch(TestWorld.LoadDefs(), MapLayout.ThreeLanes);
            Assert.IsFalse(RuckusSystem.Active(plain.State));
            Assert.IsFalse(SupplyLine.Active(plain.State));
            var m = NewMatch(TestWorld.LoadDefs(), MapLayout.ThreeLanes, "orc", "human");
            Assert.IsTrue(RuckusSystem.Has(m.State, 0));
            Assert.IsFalse(RuckusSystem.Has(m.State, 1));
            Assert.AreEqual(PeopleKind.Supply, PeoplesSystem.Kind(m.State, 1));
            Assert.AreEqual(PeopleKind.None, PeoplesSystem.Kind(NewMatch(TestWorld.LoadDefs(), MapLayout.ThreeLanes, "elf", "glacian").State, 0));
        }

        [Test]
        public void TheMeterRisesInAFightAndDrainsWhenItIsQuiet()
        {
            var m = NewMatch(TestWorld.LoadDefs(), MapLayout.ThreeLanes, "orc", "human");
            var s = m.State;
            TestWorld.NoHeroes(m);
            var mid = new TilePos(s.Map.Width / 2, s.Map.Height / 2);
            for (int i = 0; i < 3; i++)
            {
                TestWorld.SpawnUnit(m, 0, "deputy", new TilePos(mid.X, mid.Y + i)).MaxHp = 100000;
                TestWorld.SpawnUnit(m, 1, "deputy", new TilePos(mid.X + 1, mid.Y + i)).MaxHp = 100000;
            }
            foreach (var u in s.Units) u.Hp = u.MaxHp;
            TestWorld.Run(m, 60);
            int fought = s.Peoples.Ruckus.Meter[0];
            Assert.Greater(fought, 0, "fighting fills the meter");
            Assert.AreEqual(0, s.Peoples.Ruckus.Meter[1], "the human town has no meter");
            s.Units.Clear();
            TestWorld.Run(m, 10);
            Assert.AreEqual(System.Math.Max(0, fought - 10 * m.Defs.peoples.ruckus.decayPerTick), s.Peoples.Ruckus.Meter[0], "quiet drains it");
            TestWorld.Run(m, fought / m.Defs.peoples.ruckus.decayPerTick + 5);
            Assert.AreEqual(0, RuckusSystem.Points(s, 0));
        }

        [Test]
        public void FromItsBuildMarkTheBuilderWorksFasterAndTheRoarQuickensFightersAndKeepsHeroesIn()
        {
            var m = NewMatch(TestWorld.LoadDefs(), MapLayout.ThreeLanes, "orc", "human");
            var s = m.State; var d = m.Defs; var r = d.peoples.ruckus;
            var st = s.Peoples.Ruckus;
            Assert.AreEqual(0, RuckusSystem.ExtraWork(s, d, 0), "no bonus on an empty meter");
            st.Meter[0] = r.buildAt * 1000;
            int extra = 0;
            for (int i = 0; i < 100; i++) extra += RuckusSystem.ExtraWork(s, d, 0);
            Assert.AreEqual(r.buildPercent, extra, "buildPercent more work over a hundred ticks");
            Assert.AreEqual(0, RuckusSystem.ExtraWork(s, d, 1), "the human builder gains nothing");

            var fighter = TestWorld.SpawnUnit(m, 0, "deputy", new TilePos(2, 2));
            var hero = s.Heroes.First(h => h.Owner == 0);
            Assert.AreEqual(20, RuckusSystem.Struck(s, d, fighter, 20), "not roaring: the usual cooldown");
            Assert.AreEqual(35, RuckusSystem.RetreatPercent(s, d, hero, 35));
            st.Meter[0] = r.max * 1000;
            m.Tick();
            Assert.IsTrue(RuckusSystem.Roaring(s, 0));
            Assert.AreEqual(1, st.Roars[0]);
            Assert.AreEqual(20 * 100 / (100 + r.attackSpeedPercent), RuckusSystem.Struck(s, d, fighter, 20), "a roaring town's fighter is ready sooner");
            Assert.AreEqual(35 * r.roarRetreatPercent / 100, RuckusSystem.RetreatPercent(s, d, hero, 35));
            Assert.AreEqual(35, RuckusSystem.RetreatPercent(s, d, s.Heroes.First(h => h.Owner == 1), 35), "the rival's heroes retreat as ever");
            // It holds until the meter falls below roarEndsBelow.
            st.Meter[0] = r.roarEndsBelow * 1000 + r.decayPerTick;
            m.Tick();
            Assert.IsTrue(RuckusSystem.Roaring(s, 0), "still at the mark");
            m.Tick();
            Assert.IsFalse(RuckusSystem.Roaring(s, 0), "below it the roar ends");
        }

        [Test]
        public void AScrapPostIsSlungBesideACampInSightStandsAtOnceAndFallsApart()
        {
            var m = NewMatch(TestWorld.LoadDefs(), MapLayout.Badlands, "orc", "human");
            var s = m.State; var d = m.Defs; var sl = d.peoples.ruckus.sling;
            TestWorld.NoHeroes(m);
            int sling = PeoplesSystem.SlingDef(s, d);
            Assert.GreaterOrEqual(sling, 0);
            Assert.Greater(s.Lane.Camps.Length, 0, "Badlands has camps");
            var camp = s.Lane.Camps[0].Pos;
            TestWorld.Give(m, 0, 0, 1000, 0);
            TestWorld.Give(m, 1, 0, 1000, 0);

            // The free tile nearest the camp the rules allow once a fighter of the town can see it.
            TilePos spot = default(TilePos); bool found = false;
            for (int ring = 1; ring <= sl.campReach && !found; ring++)
                for (int y = camp.Y - ring; y <= camp.Y + ring && !found; y++)
                    for (int x = camp.X - ring; x <= camp.X + ring && !found; x++)
                    {
                        var t = new TilePos(x, y);
                        if (!s.Map.InBounds(x, y) || s.Occupancy.BuildingAt(t) != 0 || TerrainRules.Unbuildable(s.Map.At(x, y)) || s.Map.At(x, y) == Terrain.Forest || s.Units.Any(u => u.Pos.X / Geo.Tile == x && u.Pos.Y / Geo.Tile == y)) continue;
                        spot = t; found = true;
                    }
            Assert.IsTrue(found, "a free tile by the camp");
            Assert.AreEqual(PlacementResult.OutOfSight, Placement.Validate(s, d, 0, sling, spot), "nobody of the town is there to see it");
            var scout = TestWorld.SpawnUnit(m, 0, "deputy", new TilePos(spot.X, spot.Y + 1 < s.Map.Height ? spot.Y + 1 : spot.Y - 1));
            Assert.AreEqual(PlacementResult.Ok, Placement.Validate(s, d, 0, sling, spot));
            Assert.AreEqual(PlacementResult.UnknownBuilding, Placement.Validate(s, d, 1, sling, spot), "the sling is the Orcs'");
            Assert.AreEqual(PlacementResult.NeedsCamp, Placement.Validate(s, d, 0, sling, new TilePos(s.Map.TownHalls[0].X + 4, s.Map.TownHalls[0].Y + 4)), "a town is no camp");

            int woodBefore = s.Players[0].Wood;
            m.Enqueue(new PlaceBuilding { Player = 0, Def = sling, Origin = spot });
            m.Tick();
            var post = s.Buildings.FirstOrDefault(b => b.Def == sling);
            Assert.IsNotNull(post, "the post landed");
            Assert.IsTrue(post.Complete, "ready-built");
            Assert.AreEqual(TownTech.MaxHp(s, d, post), post.Hp);
            Assert.AreEqual(0, s.Builders[0].Queue.Count, "no builder walks out to it");
            Assert.AreEqual(woodBefore - sl.building.costWood * 1000, s.Players[0].Wood);
            Assert.Greater(RuckusSystem.SlingWait(s, 0), 0);
            Assert.Greater(RuckusSystem.PostTicksLeft(s, post.Id), 0);
            Assert.AreEqual(PlacementResult.SlingCooldown, Placement.Validate(s, d, 0, sling, new TilePos(scout.Pos.X / Geo.Tile, scout.Pos.Y / Geo.Tile + 3)), "one sling at a time");

            TestWorld.Run(m, sl.lifeTicks + 1);
            Assert.IsFalse(s.Buildings.Any(b => b.Def == sling), "it fell apart");
            Assert.AreEqual(0, s.Occupancy.BuildingAt(spot), "and freed its tile");
            Assert.AreEqual(0, s.Peoples.Ruckus.PostIds.Count);
        }

        // ---- The Supply Line ----

        // A human town on Badlands with a finished Depot and a Sheriff's office beside it, both placed by command.
        static Match SuppliedTown(out Building depot, out Building sheriff)
        {
            var m = NewMatch(TestWorld.LoadDefs(), MapLayout.Badlands, "human", "human");
            var s = m.State;
            TestWorld.NoHeroes(m);
            TestWorld.Give(m, 0, 5000, 5000, 5000);
            int depotDef = PeoplesSystem.DepotDef(s, m.Defs), sheriffDef = TestWorld.Def(m, "sheriff");
            Assert.GreaterOrEqual(depotDef, 0);
            m.Enqueue(new PlaceBuilding { Player = 0, Def = depotDef, Origin = Site(m, 0, depotDef, s.Map.TownHalls[0], 4) });
            m.Tick();
            Assert.AreEqual(1, s.Peoples.Supply.Depots, "the Depot was placed");
            // The Sheriff's office goes three tiles or more along from the Depot's site, clear road tiles between them.
            var d0 = s.Buildings.First(b => b.Def == depotDef).Origin;
            m.Enqueue(new PlaceBuilding { Player = 0, Def = sheriffDef, Origin = Site(m, 0, sheriffDef, d0, 3) });
            for (int i = 0; i < 3000 && s.Buildings.Count(b => b.Owner == 0 && b.Complete && (b.Def == depotDef || b.Def == sheriffDef)) < 2; i++) m.Tick();
            depot = s.Buildings.First(b => b.Def == depotDef);
            sheriff = s.Buildings.First(b => b.Def == sheriffDef);
            Assert.IsTrue(depot.Complete && sheriff.Complete, "both were built");
            return m;
        }

        [Test]
        public void OnlyHumansMayBuildTheDepotAndUntilOneIsPlacedNothingIsSupplied()
        {
            var m = NewMatch(TestWorld.LoadDefs(), MapLayout.ThreeLanes, "orc", "human");
            var s = m.State;
            int depot = PeoplesSystem.DepotDef(s, m.Defs);
            TestWorld.Give(m, 0, 0, 1000, 1000); TestWorld.Give(m, 1, 0, 1000, 1000);
            var h0 = s.Map.TownHalls[0];
            Assert.IsFalse(PeoplesSystem.Offered(s, m.Defs, 0, depot));
            Assert.AreEqual(PlacementResult.UnknownBuilding, Placement.Validate(s, m.Defs, 0, depot, new TilePos(h0.X + 4, h0.Y + 4)));
            Assert.IsTrue(PeoplesSystem.Offered(s, m.Defs, 1, depot));
            Site(m, 1, depot, s.Map.TownHalls[1], 4);
            Assert.IsFalse(SupplyLine.Active(s));
            Assert.AreEqual(0, SupplyLine.FighterPercent(s, m.Defs, 1, "deputy"));
            var b = NewMatch(TestWorld.LoadDefs(), MapLayout.Badlands, "human", "human");
            Assert.AreEqual(PeoplesResult.NoDepot, SupplyLine.CheckFreight(b.State, b.Defs, 0, 0));
        }

        [Test]
        public void ADepotSuppliesTheTrainingBuildingItsRoadReachesAndItsFightersAreStronger()
        {
            var m = SuppliedTown(out var depot, out var sheriff);
            var s = m.State; var d = m.Defs; var r = d.peoples.supply;
            Assert.IsTrue(SupplyLine.HasDepot(s, d, 0));
            Assert.IsTrue(SupplyLine.Supplied(s, d, sheriff));
            Assert.IsFalse(SupplyLine.Supplied(s, d, depot), "the Depot itself is no customer");
            SupplyLine.Count(s, d, 0, out int supplied, out int total);
            Assert.GreaterOrEqual(supplied, 1);
            Assert.GreaterOrEqual(total, supplied);
            Assert.AreEqual(r.fighterPercent, SupplyLine.FighterPercent(s, d, 0, "deputy"));
            Assert.AreEqual(0, SupplyLine.FighterPercent(s, d, 0, "rider"), "nobody supplied trains riders");
            Assert.AreEqual(0, SupplyLine.FighterPercent(s, d, 1, "deputy"), "the rival has no Depot");

            var u = TestWorld.SpawnUnit(m, 0, "deputy", new TilePos(3, 3));
            u.PlainMaxHp = u.MaxHp; u.PlainDamage = u.Damage;
            int hp = u.MaxHp, damage = u.Damage;
            SupplyLine.Spawned(s, d, u);
            Assert.AreEqual(hp * (100 + r.fighterPercent) / 100, u.MaxHp);
            Assert.AreEqual(u.MaxHp, u.Hp);
            Assert.AreEqual(System.Math.Max(1, damage * (100 + r.fighterPercent) / 100), u.Damage);

            // The road is drawn from tiles the rules name.
            int roads = 0;
            for (int y = 0; y < s.Map.Height; y++) for (int x = 0; x < s.Map.Width; x++) if (SupplyLine.RoadAt(s, d, 0, x, y)) roads++;
            Assert.Greater(roads, 0);
            Assert.LessOrEqual(roads, 200);
        }

        [Test]
        public void AnEnemyOnTheRoadCutsItForAWhileAndLosingTheDepotEndsIt()
        {
            var m = SuppliedTown(out var depot, out var sheriff);
            var s = m.State; var d = m.Defs; var r = d.peoples.supply;
            s.Units.Clear();
            TilePos road = default(TilePos); bool found = false;
            for (int y = 0; y < s.Map.Height && !found; y++)
                for (int x = 0; x < s.Map.Width && !found; x++)
                    if (SupplyLine.RoadAt(s, d, 0, x, y)) { road = new TilePos(x, y); found = true; }
            Assert.IsTrue(found);
            var raider = TestWorld.SpawnUnit(m, 1, "deputy", road);
            raider.StunTicks = 1000; raider.MaxHp = raider.Hp = 1000000; // it stands where it is
            TestWorld.Run(m, r.cutCheckTicks + 1);
            bool anyCut = s.Buildings.Any(b => b.Owner == 0 && SupplyLine.Joined(s, d, b) && !SupplyLine.Supplied(s, d, b));
            Assert.IsTrue(anyCut, "a road with an enemy on it supplies nothing");
            s.Units.Clear();
            TestWorld.Run(m, r.cutTicks + r.cutCheckTicks + 1);
            Assert.IsTrue(SupplyLine.Supplied(s, d, sheriff), "the road mends once the enemy is gone");

            depot.Hp = 0;
            m.Tick();
            Assert.IsFalse(SupplyLine.HasDepot(s, d, 0));
            Assert.IsFalse(SupplyLine.Supplied(s, d, sheriff), "no Depot, no supply");
        }

        [Test]
        public void ASuppliedHeroBuildingBringsHeroesBackSooner()
        {
            var m = SuppliedTown(out _, out var sheriff);
            var s = m.State; var d = m.Defs; var r = d.peoples.supply;
            var hero = s.Heroes.First(h => h.Owner == 0);
            hero.RespawnTicks = 200;
            bool heroBuilding = SupplyLine.HeroesSupplied(s, d, 0);
            SupplyLine.HeroDown(s, d, hero);
            Assert.AreEqual(heroBuilding ? 200 * (100 - r.respawnPercent) / 100 : 200, hero.RespawnTicks);
            if (!heroBuilding)
            {
                // A saloon beside the Sheriff's office is on the same road.
                int saloon = TestWorld.Def(m, "saloon");
                TestWorld.Give(m, 0, 5000, 5000, 5000);
                m.Enqueue(new PlaceBuilding { Player = 0, Def = saloon, Origin = Site(m, 0, saloon, sheriff.Origin, 3) });
                for (int i = 0; i < 3000 && !s.Buildings.Any(b => b.Def == saloon && b.Complete); i++) m.Tick();
                Assert.IsTrue(SupplyLine.HeroesSupplied(s, d, 0), "the saloon is a hero building within reach");
                hero.RespawnTicks = 200;
                SupplyLine.HeroDown(s, d, hero);
                Assert.AreEqual(200 * (100 - r.respawnPercent) / 100, hero.RespawnTicks);
            }
            var rival = s.Heroes.First(h => h.Owner == 1);
            rival.RespawnTicks = 200;
            SupplyLine.HeroDown(s, d, rival);
            Assert.AreEqual(200, rival.RespawnTicks);
        }

        [Test]
        public void TheArmouredFreightRunsALaneAndHitsOnlyTheEnemyOnItOnce()
        {
            var m = SuppliedTown(out _, out _);
            var s = m.State; var d = m.Defs; var f = d.peoples.supply.freight;
            s.Units.Clear();
            int lane = 0;
            long length = Lanes.Length(s, lane);
            Assert.Greater(length, 0);
            var mid = Lanes.PointAlong(s, 0, lane, length / 2, out _);
            var midTile = new TilePos(mid.X / Geo.Tile, mid.Y / Geo.Tile);
            var enemy = TestWorld.SpawnUnit(m, 1, "deputy", midTile);
            var own = TestWorld.SpawnUnit(m, 0, "deputy", midTile);
            foreach (var u in new[] { enemy, own }) { u.MaxHp = u.Hp = 100000; u.StunTicks = 100000; }
            TestWorld.Give(m, 0, 0, 0, f.costGold);
            Assert.AreEqual(PeoplesResult.Ok, SupplyLine.CheckFreight(s, d, 0, lane));
            Assert.AreEqual(PeoplesResult.NoLane, SupplyLine.CheckFreight(s, d, 0, 99));
            Assert.AreEqual(PeoplesResult.NoDepot, SupplyLine.CheckFreight(s, d, 1, lane));
            m.Enqueue(new CallFreight { Player = 0, Lane = lane });
            m.Tick();
            Assert.AreEqual(1, s.Peoples.Supply.Freights.Count);
            Assert.AreEqual(0, s.Players[0].Gold, "paid for");
            Assert.AreEqual(PeoplesResult.Cooldown, SupplyLine.CheckFreight(s, d, 0, lane));
            for (int i = 0; i < 2000 && s.Peoples.Supply.Freights.Count > 0; i++) m.Tick();
            Assert.AreEqual(0, s.Peoples.Supply.Freights.Count, "the run ended");
            long expected = (d.train.damageFlat + 100000L * d.train.damagePercent / 100) * f.trainDamagePercent / 100;
            Assert.AreEqual(100000 - expected, enemy.Hp, "one hit, at the freight's share of the train's damage");
            Assert.AreEqual(100000, own.Hp, "the town's own fighters are waved through");
            Assert.AreEqual(1, s.Peoples.Supply.FreightsCalled[0]);
        }

        // ---- Bots and saves ----

        [Test]
        public void TheBotsUseBothMechanicsAndASaveBringsThemBack()
        {
            var live = new MatchSession(MapLayout.Badlands, 7, 5, 0, TestWorld.LoadDefs(), new[] { TeamComps.Classic, TeamComps.Classic }, races: new[] { "orc", "human" }, oldGame: true) { BotPlaysHuman = true };
            int peak = 0, first = -1;
            for (int i = 0; i < 6000 && live.Match.State.Winner == Winner.None; i++)
            {
                live.Step();
                peak = System.Math.Max(peak, RuckusSystem.Points(live.Match.State, 0));
                if (first >= 0 || i % 50 != 0) continue;
                SupplyLine.Count(live.Match.State, live.Match.Defs, 1, out int now, out _);
                if (now > 0) first = live.Match.State.Tick;
            }
            var s = live.Match.State;
            var rk = s.Peoples.Ruckus; var sp = s.Peoples.Supply;
            SupplyLine.Count(s, live.Match.Defs, 1, out int supplied, out int total);
            TestContext.Out.WriteLine("tick " + s.Tick + " winner " + s.Winner + ": ruckus peak " + peak + ", roars " + rk.Roars[0] + ", slings " + rk.Slings[0]
                + "; depots " + sp.Depots + ", supplied " + supplied + " of " + total + " (first at " + first + "), freights " + sp.FreightsCalled[1]);
            Assert.Greater(peak, 0, "the orc town's meter moved");
            Assert.GreaterOrEqual(sp.Depots, 1, "the human bot built its Depot");
            Assert.GreaterOrEqual(supplied, 1, "and something is supplied");

            string text = SaveFile.From(live).Write();
            var save = SaveFile.Parse(text);
            var loaded = SaveFile.Load(save, TestWorld.LoadDefs(), out string error);
            Assert.IsNull(error, error);
            Assert.AreEqual(SaveFile.LoadPath.Snapshot, save.LoadedBy, save.LoadReason);
            Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum());
            Assert.AreEqual(rk.Meter[0], loaded.Match.State.Peoples.Ruckus.Meter[0]);
            Assert.AreEqual(sp.Depots, loaded.Match.State.Peoples.Supply.Depots);
            for (int i = 0; i < 600; i++) { live.Step(); loaded.Step(); }
            Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum(), "the two go on alike");
        }

        [Test]
        public void ABotWhoseRaceTheSetupDidNotNameBuildsNoDepot()
        {
            var session = new MatchSession(MapLayout.Badlands, 7, 5, 0, TestWorld.LoadDefs(), new[] { TeamComps.Classic, TeamComps.Classic }, oldGame: true) { BotPlaysHuman = true };
            for (int i = 0; i < 3000; i++) session.Step();
            Assert.AreEqual(0, session.Match.State.Peoples.Supply.Depots);
            Assert.IsFalse(RuckusSystem.Active(session.Match.State));
        }
    }
}
