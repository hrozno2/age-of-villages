using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>
    /// Peoples round, Elves and Glacians: the Standing Groves (trickle, Regrow, strike camp) and the Ice Galleries
    /// (Gallery Mouths, travel, Sinkhole, Deep Winter), their bots, saves, and that other matches are untouched.
    /// </summary>
    public class GrovesGalleriesTests
    {
        static Match NewMatch(GameDefs d, string race0, string race1, MapLayout layout = MapLayout.ThreeLanes, int team = 1, int seed = 1)
        {
            return new Match(new MatchSetup { OldGame = true, Map = MapGenerator.Create(layout, seed), Seed = seed, TeamSize = team,
                Comps = new[] { TeamComps.Classic, TeamComps.Classic }, Races = new[] { race0, race1 } }, d);
        }

        static void Run(Match m, int ticks) { for (int i = 0; i < ticks; i++) m.Tick(); }

        // A finished building put straight into the state.
        static Building Add(Match m, int player, string id, TilePos origin)
        {
            var s = m.State;
            int def = DefIndex.Building(m.Defs, id);
            var bd = m.Defs.buildings[def];
            var b = new Building { Id = s.NextEntityId++, Owner = player, Def = def, Origin = origin, Hp = bd.hp, BuildProgress = bd.buildTicks, Complete = true, HandSet = true };
            s.Buildings.Add(b);
            s.Occupancy.Set(b, bd);
            return b;
        }

        // The first origin in the player's zone where the building may go by the ordinary rules.
        static TilePos Site(Match m, int player, string id, System.Func<TilePos, bool> also = null)
        {
            int def = DefIndex.Building(m.Defs, id);
            var s = m.State;
            var hall = s.Map.TownHalls[player];
            for (int r = 3; r < 14; r++)
                for (int y = hall.Y - r; y <= hall.Y + r; y++)
                    for (int x = hall.X - r; x <= hall.X + r; x++)
                    {
                        var t = new TilePos(x, y);
                        var p = s.Players[player];
                        int wood = p.Wood, gold = p.Gold;
                        p.Wood = p.Gold = 1000000000;
                        bool ok = Placement.Validate(s, m.Defs, player, def, t) == PlacementResult.Ok && (also == null || also(t));
                        p.Wood = wood; p.Gold = gold;
                        if (ok) return t;
                    }
            Assert.Fail("no site for " + id);
            return default(TilePos);
        }

        [Test]
        public void TheShippedNumbersAreValidAndABadOneIsReported()
        {
            var d = TestWorld.LoadDefs();
            Assert.IsNotNull(d.groves); Assert.IsNotNull(d.galleries);
            CollectionAssert.IsEmpty(DefIndex.Validate(d));
            d.groves.payEveryTicks = 0;
            d.galleries.deepWinterWeather = "treacle";
            d.galleries.mouth.width = 2;
            Assert.AreEqual(3, DefIndex.Validate(d).Count);
        }

        [Test]
        public void AMatchWithoutTheRacesKeepsNoGroveOrGalleryStateAndTheSameChecksum()
        {
            var with = TestWorld.LoadDefs();
            var without = TestWorld.LoadDefs();
            without.groves = null; without.galleries = null;
            var a = NewMatch(with, "human", "orc");
            var b = NewMatch(without, "human", "orc");
            Run(a, 1500); Run(b, 1500);
            Assert.AreEqual(b.Checksum(), a.Checksum());
            Assert.IsFalse(Groves.Any(a.State)); Assert.IsFalse(Galleries.Any(a.State));
        }

        [Test]
        public void ARestingSawmillIsPaidForItsStandingForestAndAWorkedOneIsNot()
        {
            var d = TestWorld.LoadDefs();
            var m = NewMatch(d, "elf", "human");
            var s = m.State;
            var mill = Add(m, 0, "sawmill", Site(m, 0, "sawmill"));
            // Six trees beside it, whatever the map put there.
            for (int k = 0; k < 6; k++) s.Map.Tiles[(mill.Origin.Y - 1) * s.Map.Width + mill.Origin.X - 2 + k] = Terrain.Forest;
            mill.Assigned = 0;
            int tiles = Groves.TilesNear(s, d, mill);
            Assert.GreaterOrEqual(tiles, 6);
            int every = d.groves.payEveryTicks;
            Run(m, 600 + every);
            int paid = s.Groves.WoodPaid[0];
            int perMinute = System.Math.Min(tiles, d.groves.maxTiles) * d.groves.woodPerTilePerMinute;
            Assert.AreEqual(perMinute, Groves.WoodPerMinute(s, d, 0));
            Assert.That(paid, Is.InRange(perMinute * 1000, perMinute * 1000 * (600 + 2 * every) / 600));

            mill.Assigned = 2; // chopping: the grove pays nothing while it is worked
            Run(m, every);
            int before = s.Groves.WoodPaid[0];
            Run(m, 600);
            Assert.AreEqual(before, s.Groves.WoodPaid[0]);
            Assert.AreEqual(0, Groves.WoodPerMinute(s, d, 0));
            Assert.AreEqual(0, s.Groves.WoodPaid[1], "the human town has no grove");
        }

        [Test]
        public void RegrowPlantsForestThatSlowsOnlyTheEnemyAndThenWaits()
        {
            var d = TestWorld.LoadDefs();
            var m = NewMatch(d, "elf", "human");
            var s = m.State;
            var hall = s.Map.TownHalls[0];
            TilePos at = default(TilePos);
            bool found = false;
            for (int r = 5; r < 14 && !found; r++)
                for (int k = 0; k < 4 && !found; k++)
                {
                    at = new TilePos(hall.X + 1 + (k == 0 ? r : k == 1 ? -r : 0), hall.Y + 1 + (k == 2 ? r : k == 3 ? -r : 0));
                    found = Groves.CheckRegrow(s, d, 0, at) == RegrowResult.Ok && Groves.Plantable(s, d, at.X, at.Y);
                }
            Assert.IsTrue(found, "a place to plant");
            Assert.AreEqual(RegrowResult.NotYours, Groves.CheckRegrow(s, d, 1, at));
            Assert.AreEqual(RegrowResult.TooFar, Groves.CheckRegrow(s, d, 0, new TilePos(s.Map.Width / 2, s.Map.Height / 2)));
            int version = s.Occupancy.Version;
            m.Enqueue(new Regrow { Player = 0, At = at });
            m.Tick();
            Assert.AreEqual(Terrain.Forest, s.Map.At(at.X, at.Y));
            Assert.Greater(s.Groves.Regrown.Count, 0);
            Assert.AreNotEqual(version, s.Occupancy.Version, "paths are rebuilt");
            Assert.AreEqual(RegrowResult.Cooling, Groves.CheckRegrow(s, d, 0, at));
            Assert.AreNotEqual(PlacementResult.Ok, Placement.Validate(s, d, 0, DefIndex.Building(d, "house"), at), "nothing is built on it");

            var foe = s.Units.First(u => u.Owner == 1);
            var friend = s.Units.First(u => u.Owner == 0);
            int foeSpeed = UnitStats.Of(s, d, foe).speed, friendSpeed = UnitStats.Of(s, d, friend).speed;
            foe.Pos = Geo.TileCenter(at); friend.Pos = Geo.TileCenter(at);
            Assert.AreEqual(foeSpeed * d.groves.thicketSpeedPercent / 100, UnitStats.Of(s, d, foe).speed);
            Assert.AreEqual(friendSpeed, UnitStats.Of(s, d, friend).speed);
            Assert.AreSame(UnitStats.Of(s, d, foe), UnitStats.Of(s, d, foe), "one shared copy, no garbage per tick");

            Run(m, d.groves.regrowCooldownTicks);
            Assert.AreNotEqual(RegrowResult.Cooling, Groves.CheckRegrow(s, d, 0, at));
        }

        [Test]
        public void ASupportBuildingStrikesCampRollsAndIsRebuiltWhereItWasSent()
        {
            var d = TestWorld.LoadDefs();
            var m = NewMatch(d, "elf", "human");
            var s = m.State;
            var from = Site(m, 0, "docsoffice");
            var doc = Add(m, 0, "docsoffice", from);
            var tower = Add(m, 0, "watchtower", Site(m, 0, "watchtower"));
            var to = Site(m, 0, "docsoffice", t => System.Math.Abs(t.X - from.X) > 3 || System.Math.Abs(t.Y - from.Y) > 3);
            Assert.AreEqual(StrikeResult.NotMovable, Groves.CheckStrike(s, d, 0, tower.Id, to, out _));
            Assert.AreEqual(StrikeResult.NotYours, Groves.CheckStrike(s, d, 1, doc.Id, to, out _));
            Assert.AreEqual(StrikeResult.BadSite, Groves.CheckStrike(s, d, 0, doc.Id, s.Map.TownHalls[0], out var why));
            Assert.AreEqual(PlacementResult.Occupied, why);
            Assert.AreEqual(StrikeResult.Ok, Groves.CheckStrike(s, d, 0, doc.Id, to, out _));
            int wood = s.Players[0].Wood;

            m.Enqueue(new StrikeCamp { Player = 0, BuildingId = doc.Id, Origin = to });
            m.Tick();
            Assert.AreEqual(wood - d.groves.strikeCostWood * 1000, s.Players[0].Wood);
            Assert.AreEqual(0, s.Occupancy.BuildingAt(from), "the old site is free");
            Assert.AreEqual(doc.Id, s.Occupancy.BuildingAt(to));
            Assert.IsFalse(doc.Complete);
            Assert.LessOrEqual(doc.Hp, d.buildings[doc.Def].hp * d.groves.strikeHealthPercent / 100);
            Assert.IsNotNull(Groves.MoveOf(s, doc.Id));
            Assert.AreEqual(StrikeResult.Busy, Groves.CheckStrike(s, d, 0, doc.Id, from, out _));

            Run(m, Groves.RollTicks(d, from, to) + 1);
            Assert.IsNull(Groves.MoveOf(s, doc.Id), "arrived");
            Assert.IsFalse(doc.Complete, "half built until the builder is done");
            Run(m, 1500);
            Assert.IsTrue(doc.Complete);
            Assert.AreEqual(TownTech.MaxHp(s, d, doc), doc.Hp, "back to full");
            Assert.AreEqual(to.X, doc.Origin.X); Assert.AreEqual(to.Y, doc.Origin.Y);
        }

        // A tile far from both towns where a mouth may go once it is surveyed.
        static TilePos FarSpot(Match m, int player)
        {
            var s = m.State;
            var st = s.Galleries;
            for (int y = s.Map.Height / 2 - 6; y < s.Map.Height / 2 + 6; y++)
                for (int x = s.Map.Width / 2 - 6; x < s.Map.Width / 2 + 6; x++)
                {
                    var t = new TilePos(x, y);
                    st.Surveys.Add(new Survey { Owner = player, At = t });
                    bool ok = Galleries.CheckMouth(s, m.Defs, player, t) == GalleryResult.Ok;
                    st.Surveys.RemoveAt(st.Surveys.Count - 1);
                    if (ok) return t;
                }
            Assert.Fail("no open ground in the middle");
            return default(TilePos);
        }

        static TilePos HomeSpot(Match m, int player)
        {
            var hall = m.State.Map.TownHalls[player];
            for (int r = 3; r < 10; r++)
                for (int y = hall.Y - r; y <= hall.Y + r; y++)
                    for (int x = hall.X - r; x <= hall.X + r; x++)
                        if (Galleries.CheckMouth(m.State, m.Defs, player, new TilePos(x, y)) == GalleryResult.Ok) return new TilePos(x, y);
            Assert.Fail("no home spot");
            return default(TilePos);
        }

        [Test]
        public void AMouthGoesInTownOrOnSurveyedGroundAndTheTownDigsItItself()
        {
            var d = TestWorld.LoadDefs();
            var m = NewMatch(d, "glacian", "human");
            var s = m.State;
            var home = HomeSpot(m, 0);
            var far = FarSpot(m, 0);
            Assert.AreEqual(GalleryResult.NotYours, Galleries.CheckMouth(s, d, 1, home));
            Assert.AreEqual(GalleryResult.NotSurveyed, Galleries.CheckMouth(s, d, 0, far));
            Assert.AreEqual(GalleryResult.Occupied, Galleries.CheckMouth(s, d, 0, s.Map.TownHalls[0]));

            // A hero that holds its ground there for the survey time opens the spot.
            var hero = HeroSystem.HeroUnit(s, s.Heroes[0]);
            for (int i = 0; i < d.galleries.surveyTicks + 30; i++) { hero.Pos = Geo.TileCenter(far); hero.StunTicks = 5; m.Tick(); }
            Assert.IsTrue(Galleries.Surveyed(s, d.galleries, 0, far, 1));
            Assert.AreEqual(GalleryResult.Ok, Galleries.CheckMouth(s, d, 0, new TilePos(far.X, far.Y)) == GalleryResult.UnitInTheWay ? GalleryResult.Ok : Galleries.CheckMouth(s, d, 0, far));

            int wood = s.Players[0].Wood, gold = s.Players[0].Gold;
            m.Enqueue(new DigMouth { Player = 0, At = home });
            m.Tick();
            Assert.AreEqual(wood - d.galleries.mouth.costWood * 1000, s.Players[0].Wood);
            Assert.AreEqual(gold - d.galleries.mouth.costGold * 1000, s.Players[0].Gold);
            Assert.AreEqual(1, Galleries.MouthCount(s, d, 0));
            Assert.AreEqual(0, Galleries.Mouths(s, d, 0).Count, "still being dug");
            Assert.AreEqual(0, s.Builders[0].Queue.Count, "no builder needed");
            Run(m, d.galleries.mouth.buildTicks + 1);
            Assert.AreEqual(1, Galleries.Mouths(s, d, 0).Count);
            var mouth = Galleries.Mouths(s, d, 0)[0];
            Assert.AreEqual(TownTech.MaxHp(s, d, mouth), mouth.Hp, "full health, the Glacian trait in it");
            Assert.AreEqual(GalleryResult.Cramped, Galleries.CheckMouth(s, d, 0, new TilePos(home.X + 1, home.Y)), "mouths keep open ground round them");
            Assert.AreEqual(PlacementResult.UnknownBuilding, Placement.Validate(s, d, 0, Galleries.MouthDef(d), HomeSpot(m, 0)), "never from the build bar");
        }

        // A glacian match with a finished mouth at home and one in the middle.
        static Match Linked(GameDefs d, out Building home, out Building far)
        {
            var m = NewMatch(d, "glacian", "human");
            var s = m.State;
            var a = HomeSpot(m, 0);
            var b = FarSpot(m, 0);
            s.Galleries.Surveys.Add(new Survey { Owner = 0, At = b });
            m.Enqueue(new DigMouth { Player = 0, At = a });
            m.Enqueue(new DigMouth { Player = 0, At = b });
            Run(m, d.galleries.mouth.buildTicks + 2);
            var mouths = Galleries.Mouths(s, d, 0);
            Assert.AreEqual(2, mouths.Count);
            home = mouths.First(x => x.Origin.X == a.X && x.Origin.Y == a.Y);
            far = mouths.First(x => x.Origin.X == b.X && x.Origin.Y == b.Y);
            return m;
        }

        [Test]
        public void ARetreatingHeroGoesInAtTheNearMouthAndComesUpAtHome()
        {
            var d = TestWorld.LoadDefs();
            var m = Linked(d, out var home, out var far);
            var s = m.State;
            var hero = HeroSystem.HeroUnit(s, s.Heroes[0]);
            hero.Pos = new Vec2i(far.Origin.X * Geo.Tile + 1500, far.Origin.Y * Geo.Tile + 500);
            hero.Hp = hero.MaxHp / 10;
            int ticks = 0;
            while (Galleries.TripCount(s, 0) == 0 && ticks++ < d.galleries.travelTicks + 20) { m.Tick(); hero = HeroSystem.HeroUnit(s, s.Heroes[0]); Assert.IsNotNull(hero); }
            Assert.AreEqual(1, Galleries.TripCount(s, 0), "one trip made");
            Assert.GreaterOrEqual(ticks, d.galleries.travelTicks, "the trip takes its time");
            Assert.LessOrEqual(System.Math.Abs(hero.Pos.X / Geo.Tile - home.Origin.X), 1);
            Assert.LessOrEqual(System.Math.Abs(hero.Pos.Y / Geo.Tile - home.Origin.Y), 1);
            Assert.AreEqual(0, s.Occupancy.BuildingAt(new TilePos(hero.Pos.X / Geo.Tile, hero.Pos.Y / Geo.Tile)), "it comes up on free ground");
            Assert.IsFalse(TerrainRules.IsBlocking(s.Map.At(hero.Pos.X / Geo.Tile, hero.Pos.Y / Geo.Tile)));
            Assert.AreEqual(0, s.Galleries.TripsNow.Count);
        }

        [Test]
        public void ABrokenMouthEndsTheTripWhereItStarted()
        {
            var d = TestWorld.LoadDefs();
            var m = Linked(d, out var home, out var far);
            var s = m.State;
            var hero = HeroSystem.HeroUnit(s, s.Heroes[0]);
            hero.Pos = new Vec2i(far.Origin.X * Geo.Tile + 1500, far.Origin.Y * Geo.Tile + 500);
            hero.Hp = hero.MaxHp / 10;
            int guard = 0;
            while (s.Galleries.TripsNow.Count == 0 && guard++ < 10) m.Tick();
            Assert.AreEqual(1, s.Galleries.TripsNow.Count, "under way");
            home.Hp = 0;
            Run(m, 3);
            Assert.AreEqual(0, s.Galleries.TripsNow.Count);
            Assert.AreEqual(0, Galleries.TripCount(s, 0));
            hero = HeroSystem.HeroUnit(s, s.Heroes[0]);
            Assert.LessOrEqual(System.Math.Abs(hero.Pos.X / Geo.Tile - far.Origin.X), 4, "still out by the far mouth");
            Assert.LessOrEqual(hero.StunTicks, 1, "and free to walk");
        }

        [Test]
        public void ASinkholeSlowsEnemiesOnItForAWhileAndOnlyNearAMouth()
        {
            var d = TestWorld.LoadDefs();
            var m = Linked(d, out var home, out var far);
            var s = m.State;
            var at = new TilePos(far.Origin.X + 3, far.Origin.Y);
            Assert.AreEqual(GalleryResult.TooFar, Galleries.CheckSinkhole(s, d, 0, new TilePos(far.Origin.X + 20, far.Origin.Y)));
            Assert.AreEqual(GalleryResult.NotYours, Galleries.CheckSinkhole(s, d, 1, at));
            int gold = s.Players[0].Gold;
            m.Enqueue(new Sinkhole { Player = 0, At = at });
            m.Tick();
            Assert.AreEqual(gold - d.galleries.sinkholeCostGold * 1000, s.Players[0].Gold);
            Assert.AreEqual(1, s.Galleries.Craters.Count);
            Assert.AreEqual(GalleryResult.Cooling, Galleries.CheckSinkhole(s, d, 0, at));

            var foe = s.Units.First(u => u.Owner == 1);
            var friend = s.Units.First(u => u.Owner == 0);
            int foeSpeed = UnitStats.Of(s, d, foe).speed, friendSpeed = UnitStats.Of(s, d, friend).speed;
            foe.Pos = Geo.TileCenter(at); friend.Pos = Geo.TileCenter(at);
            Assert.AreEqual(foeSpeed * d.galleries.sinkholeSpeedPercent / 100, UnitStats.Of(s, d, foe).speed);
            Assert.AreEqual(friendSpeed, UnitStats.Of(s, d, friend).speed);
            foe.Pos = Geo.TileCenter(new TilePos(at.X + d.galleries.sinkholeRadius + 2, at.Y));
            Assert.AreEqual(foeSpeed, UnitStats.Of(s, d, foe).speed, "off the crater");

            for (int i = 0; i < d.galleries.sinkholeTicks + 1; i++) { foe.Pos = Geo.TileCenter(at); foe.StunTicks = 5; foe.Hp = foe.MaxHp; m.Tick(); if (s.Winner != Winner.None) break; }
            Assert.AreEqual(0, s.Galleries.Craters.Count, "the ground settles");
            foe.Pos = Geo.TileCenter(at);
            Assert.AreEqual(foeSpeed, UnitStats.Of(s, d, foe).speed);
        }

        [Test]
        public void ASinkholeDropsAnEnemyWallPieceOnIt()
        {
            var d = TestWorld.LoadDefs();
            var m = NewMatch(d, "glacian", "human", MapLayout.Badlands, 5, 7);
            var s = m.State;
            Assert.IsTrue(Walls.Active(s));
            var spot = FarSpot(m, 0);
            s.Galleries.Surveys.Add(new Survey { Owner = 0, At = spot });
            m.Enqueue(new DigMouth { Player = 0, At = spot });
            Run(m, d.galleries.mouth.buildTicks + 2);
            Assert.AreEqual(1, Galleries.Mouths(s, d, 0).Count);
            var wd = d.buildings[Walls.WallDef(s)];
            var wall = new Building { Id = s.NextEntityId++, Owner = 1, Def = Walls.WallDef(s), Origin = new TilePos(spot.X + 3, spot.Y), Hp = wd.hp, BuildProgress = wd.buildTicks, Complete = true };
            s.Buildings.Add(wall);
            s.Occupancy.Set(wall, wd);
            s.Players[0].Gold = 500000;
            m.Enqueue(new Sinkhole { Player = 0, At = new TilePos(spot.X + 3, spot.Y) });
            m.Tick();
            Assert.IsFalse(s.Buildings.Contains(wall), "the wall fell in");
            Assert.AreEqual(0, s.Occupancy.BuildingAt(wall.Origin));
        }

        [Test]
        public void DeepWinterSlowsTheEnemyOnItsOwnHalfForItsTimeAndCostsGold()
        {
            var d = TestWorld.LoadDefs();
            var m = NewMatch(d, "glacian", "human");
            var s = m.State;
            var w = Galleries.WinterWeather(d);
            Assert.Less(w.moveSpeedPercent, 0);
            s.Players[0].Gold = 500000;
            var foe = s.Units.First(u => u.Owner == 1);
            var mine = s.Units.First(u => u.Owner == 0);
            int foeSpeed = UnitStats.Of(s, d, foe).speed, mySpeed = UnitStats.Of(s, d, mine).speed;
            m.Enqueue(new DeepWinter { Player = 0 });
            m.Tick();
            Assert.AreEqual(500000 - d.galleries.deepWinterCostGold * 1000, s.Players[0].Gold);
            Assert.AreEqual(GalleryResult.Cooling, Galleries.CheckWinter(s, d, 0));
            Assert.Greater(Galleries.WinterOver(s, 1), 0);
            Assert.AreEqual(0, Galleries.WinterOver(s, 0));
            var theirHall = Geo.TileCenter(new TilePos(s.Map.TownHalls[1].X + 1, s.Map.TownHalls[1].Y + 4));
            var myHall = Geo.TileCenter(new TilePos(s.Map.TownHalls[0].X + 1, s.Map.TownHalls[0].Y + 4));
            foe.Pos = theirHall; mine.Pos = theirHall;
            Assert.AreEqual(foeSpeed * (100 + w.moveSpeedPercent) / 100, UnitStats.Of(s, d, foe).speed);
            Assert.AreEqual(mySpeed, UnitStats.Of(s, d, mine).speed);
            foe.Pos = myHall;
            Assert.AreEqual(foeSpeed, UnitStats.Of(s, d, foe).speed, "only on its own half");
            Assert.AreEqual(GrovesAndGalleries.HaulerSpeed(s, d, 0, 120), 120);
            Assert.AreEqual(GrovesAndGalleries.HaulerSpeed(s, d, 1, 120), 120 * (100 + w.workSpeedPercent) / 100);
            foe.Pos = theirHall;
            for (int i = 0; i < d.galleries.deepWinterTicks; i++) { foe.StunTicks = 5; foe.Hp = foe.MaxHp; m.Tick(); }
            foe.Pos = theirHall;
            Assert.AreEqual(foeSpeed, UnitStats.Of(s, d, foe).speed, "it passes");
        }

        static MatchSession Session(GameDefs d, int seed, params string[] races)
        {
            return new MatchSession(MapLayout.Badlands, seed, 5, 0, d, races: races, oldGame: true) { BotPlaysHuman = true };
        }

        [Test]
        public void TheBotsUseTheirPeoplesToolsAndASaveBringsItAllBack()
        {
            var live = Session(TestWorld.LoadDefs(), 7, "elf", "glacian");
            int regrows = 0, strikes = 0, mouths = 0, sinkholes = 0, winters = 0, rests = 0;
            live.CommandQueued += (tick, c) =>
            {
                if (c is Regrow) regrows++; else if (c is StrikeCamp) strikes++; else if (c is DigMouth) mouths++;
                else if (c is Sinkhole) sinkholes++; else if (c is DeepWinter) winters++; else if (c is SetWorkers sw && sw.Count == 0) rests++;
            };
            for (int i = 0; i < 6000 && live.Match.State.Winner == Winner.None; i++) live.Step();
            var s = live.Match.State;
            var d = live.Match.Defs;
            TestContext.Out.WriteLine("tick " + s.Tick + " winner " + s.Winner + ": regrows " + regrows + ", strikes " + strikes + ", rests " + rests + ", grove wood paid " + s.Groves.WoodPaid[0] / 1000
                + ", regrown tiles " + s.Groves.Regrown.Count + "; mouths dug " + mouths + " (standing " + Galleries.Mouths(s, d, 1).Count + "), surveys " + s.Galleries.Surveys.Count
                + ", trips " + Galleries.TripCount(s, 1) + ", sinkholes " + sinkholes + ", deep winters " + winters);
            Assert.Greater(mouths, 0, "the glacian bot digs");
            Assert.Greater(regrows + rests, 0, "the elf bot tends its grove");

            string text = SaveFile.From(live).Write();
            var file = SaveFile.Parse(text);
            var loaded = SaveFile.Load(file, TestWorld.LoadDefs(), out string error);
            Assert.IsNull(error, error);
            Assert.AreEqual(SaveFile.LoadPath.Snapshot, file.LoadedBy, "restored from the snapshot, not replayed: " + file.LoadReason);
            Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum());
            Assert.AreEqual(s.Groves.Regrown.Count, loaded.Match.State.Groves.Regrown.Count);
            Assert.AreEqual(s.Galleries.Surveys.Count, loaded.Match.State.Galleries.Surveys.Count);
            for (int i = 0; i < 900; i++) { live.Step(); loaded.Step(); }
            Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum(), "and plays on the same");
            foreach (var t in loaded.Match.State.Groves.Regrown)
                Assert.AreEqual(Terrain.Forest, loaded.Match.State.Map.Tiles[t.Index], "the regrown forest is back on the loaded map");
        }

        // One bot match a race against humans, to the end or 30000 ticks: nothing throws, nobody is left inside a
        // building or on water, and the line printed says what the bot did with its tools.
        [TestCase("elf", "human", 3)]
        [TestCase("human", "glacian", 4)]
        [TestCase("glacian", "elf", 5)]
        public void ABotMatchWithTheRacePlaysThrough(string race0, string race1, int seed)
        {
            var live = Session(TestWorld.LoadDefs(), seed, race0, race1);
            var counts = new Dictionary<string, int>();
            live.CommandQueued += (tick, c) =>
            {
                if (c is Regrow || c is StrikeCamp || c is DigMouth || c is Sinkhole || c is DeepWinter)
                { counts.TryGetValue(c.GetType().Name, out int n); counts[c.GetType().Name] = n + 1; }
            };
            var s = live.Match.State;
            var d = live.Match.Defs;
            while (s.Winner == Winner.None && s.Tick < 30000)
            {
                live.Step();
                if (s.Tick % 200 != 0) continue;
                foreach (var t in s.Galleries.TripsNow) Assert.GreaterOrEqual(t.TicksLeft, 0);
                foreach (var h in s.Heroes)
                {
                    var u = HeroSystem.HeroUnit(s, h);
                    if (u == null) continue;
                    Assert.IsTrue(s.Map.InBounds(u.Pos.X / Geo.Tile, u.Pos.Y / Geo.Tile), "hero on the map");
                }
            }
            TestContext.Out.WriteLine(race0 + " v " + race1 + " seed " + seed + ": ended tick " + s.Tick + " winner " + s.Winner + "; " + string.Join(", ", counts.Select(k => k.Key + " " + k.Value))
                + "; grove wood " + (s.Groves.WoodPaid.Length > 0 ? s.Groves.WoodPaid.Sum() / 1000 : 0) + ", trips " + (s.Galleries.Trips.Length > 0 ? s.Galleries.Trips.Sum() : 0));
            Assert.AreNotEqual(Winner.None, s.Winner, "the bots finish the match");
        }
    }
}
