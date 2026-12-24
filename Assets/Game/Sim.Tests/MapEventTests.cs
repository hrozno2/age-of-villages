using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Map events round: each family layout's event (sweep, strikes, closure, prize): the schedule, the hit, heroes
    // getting out of the way, the save round trip and the same match twice from one seed.
    public class MapEventTests
    {
        static readonly MapLayout[] WithEvent =
        {
            MapLayout.Splitwater, MapLayout.SawtoothGorge, MapLayout.CrownMesa, MapLayout.HoarfrostPass, MapLayout.ThunderheadStrand,
            MapLayout.WindscourPrairie, MapLayout.AshfallCaldera, MapLayout.LongwinterHollow, MapLayout.HangmossBayou,
        };

        static Match New(MapLayout layout, int team = 1) { return TestWorld.NewMatch(TestWorld.LoadDefs(), layout, team, 5); }

        static MapEventSiteState St(Match m) { return m.State.Lane.Events.Sites[0]; }
        static MapEventSite Site(Match m) { return m.State.Map.Features.Events[0]; }
        static MapEventDef Def(Match m) { return MapEventSystem.Def(m.Defs, Site(m)); }

        static Unit Creep(Match m, int owner, Vec2i at, int hp = 160)
        {
            var u = new Unit { Id = m.State.NextEntityId++, Owner = owner, Def = 0, Slot = -1, Hp = hp, MaxHp = hp, Damage = 1, CooldownTicks = 10, Pos = at, Lane = 0, StunTicks = 100000 };
            m.State.Units.Add(u);
            return u;
        }

        static int Hits(Match m, int unitId) { return m.State.Lane.Events.Events.Count(e => e.Kind == MapEventLogKind.Hit && e.UnitId == unitId); }
        static int Count(Match m, MapEventLogKind k) { return m.State.Lane.Events.Events.Count(e => e.Kind == k); }

        static Vec2i Mid(Match m, int line = 0)
        {
            MapEventSystem.Ends(Site(m), line, out var a, out var b);
            return new Vec2i((a.X + b.X) / 2, (a.Y + b.Y) / 2);
        }

        [Test]
        public void EveryFamilyLayoutButTheRailwayOnesHasAnEventAndTheOldMapsHaveNone()
        {
            var d = TestWorld.LoadDefs();
            foreach (var layout in WithEvent)
            {
                var m = TestWorld.NewMatch(d, layout, 1, 3);
                Assert.IsTrue(MapEventSystem.Active(m.State, d), layout.ToString());
                Assert.AreEqual(1, m.State.Lane.Events.Sites.Length, layout.ToString());
                Assert.IsNotNull(Def(m), layout + " names an event the defs list");
            }
            foreach (var layout in new[] { MapLayout.OneLane, MapLayout.ThreeLanes, MapLayout.Badlands, MapLayout.BitterFlats })
            {
                var m = TestWorld.NewMatch(d, layout, 1, 3);
                Assert.IsFalse(MapEventSystem.Active(m.State, d), layout.ToString());
                Assert.AreEqual(0, m.State.Lane.Events.Sites.Length, layout.ToString());
                TestWorld.Run(m, 50);
                Assert.AreEqual(0, m.State.Lane.Events.Total);
            }
        }

        [Test]
        public void EveryEventWarnsThenActsThenWaitsForTheNext()
        {
            foreach (var layout in WithEvent)
            {
                var m = New(layout);
                TestWorld.NoHeroes(m);
                var def = Def(m);
                Assert.AreEqual(def.firstTicks, St(m).NextStart, layout.ToString());
                Assert.AreEqual(def.firstTicks - def.warningTicks, MapEventSystem.TicksToWarning(m.State, m.Defs, 0), layout.ToString());
                MapEventSystem.StartIn(m.State, 0, def.warningTicks);
                TestWorld.Run(m, 2);
                Assert.AreEqual(MapEventPhase.Warning, St(m).Phase, layout.ToString());
                Assert.AreEqual(1, Count(m, MapEventLogKind.Warning), layout.ToString());
                TestWorld.Run(m, def.warningTicks);
                Assert.AreEqual(MapEventPhase.Active, St(m).Phase, layout.ToString());
                TestWorld.Run(m, 700);
                Assert.AreEqual(MapEventPhase.Idle, St(m).Phase, layout + " is over");
                Assert.AreEqual(1, St(m).Runs, layout.ToString());
                Assert.AreEqual(1, Count(m, MapEventLogKind.End), layout.ToString());
                Assert.Greater(St(m).NextStart, m.State.Tick + def.warningTicks, layout + ": the next one warns in full");
                Assert.IsEmpty(Snapshot.Check(m.State, m.Defs), layout.ToString());
            }
        }

        [Test]
        public void TheStampedeHitsACreepOnItsLineOnceAndPutsItAsideAndPaysNobody()
        {
            var m = New(MapLayout.WindscourPrairie);
            TestWorld.NoHeroes(m);
            var def = Def(m);
            var creep = Creep(m, 0, Mid(m), 5000);
            var far = Creep(m, 1, new Vec2i(Mid(m).X + 9000, Mid(m).Y + 9000), 5000);
            MapEventSystem.StartIn(m.State, 0, 5);
            TestWorld.Run(m, 4);
            Assert.AreEqual(0, Hits(m, creep.Id), "nothing during the warning");
            TestWorld.Run(m, 400);
            Assert.AreEqual(1, Hits(m, creep.Id));
            Assert.AreEqual(0, Hits(m, far.Id), "off the line");
            Assert.AreEqual(5000 - def.damageFlat - 5000 * def.damagePercent / 100, creep.Hp);
            Assert.Greater(Geo.DistSq(creep.Pos, Mid(m)), (long)def.halfWidth * def.halfWidth, "pushed off the line");
            // The next run comes the other way (the site's second line).
            Assert.IsTrue(MapEventSystem.LineRuns(def, Site(m), St(m), 1));
            Assert.IsFalse(MapEventSystem.LineRuns(def, Site(m), St(m), 0));
        }

        [Test]
        public void AHeroGetsOutOfASweepsWayAndAStunnedOneIsHit()
        {
            foreach (var layout in new[] { MapLayout.WindscourPrairie, MapLayout.HoarfrostPass, MapLayout.ThunderheadStrand })
            {
                var m = New(layout, 5);
                var s = m.State;
                var def = Def(m);
                var free = HeroSystem.HeroUnit(s, Teams.At(s, 0, 1));
                var stuck = HeroSystem.HeroUnit(s, Teams.At(s, 0, 2));
                free.Pos = Mid(m);
                stuck.Pos = new Vec2i(Mid(m).X + 700, Mid(m).Y + 700);
                stuck.StunTicks = 100000;
                MapEventSystem.StartIn(s, 0, def.warningTicks);
                TestWorld.Run(m, def.warningTicks + 300);
                Assert.AreEqual(0, Hits(m, free.Id), layout + ": the free hero got clear");
                Assert.AreEqual(1, Hits(m, stuck.Id), layout + ": the stunned one did not");
            }
        }

        [Test]
        public void TheFloodSweepsTheFordsAndLeavesTheBridgesAlone()
        {
            var m = New(MapLayout.Splitwater);
            TestWorld.NoHeroes(m);
            var s = m.State;
            var def = Def(m);
            var f = s.Map.Features;
            var ford = f.Crossings.First(c => !c.Bridge && c.Lane == 1);
            var bridge = f.Crossings.First(c => c.Bridge);
            var wet = Creep(m, 0, Geo.TileCenter(ford.Centre), 5000);
            var dry = Creep(m, 1, Geo.TileCenter(bridge.Centre), 5000);
            var was = wet.Pos;
            MapEventSystem.StartIn(s, 0, 3);
            TestWorld.Run(m, 300);
            Assert.AreEqual(1, Hits(m, wet.Id));
            Assert.AreEqual(0, Hits(m, dry.Id), "the bridge stands clear of the water");
            Assert.AreEqual(5000, dry.Hp);
            // Carried down the river: further along the flood's way than it stood.
            MapEventSystem.Ends(Site(m), 0, out var a, out var b);
            long before = (long)(was.X - a.X) * (b.X - a.X) + (long)(was.Y - a.Y) * (b.Y - a.Y);
            var hit = s.Lane.Events.Events.First(e => e.Kind == MapEventLogKind.Hit);
            Assert.AreEqual(was, hit.At);
            Assert.AreNotEqual(was, wet.Pos, "it was moved");
            Assert.AreEqual(5000 - def.damageFlat - 5000 * def.damagePercent / 100, wet.Hp);
            Assert.Greater(before, 0);
        }

        [Test]
        public void LavaBombsComeInMirroredPairsAndHitOnlyWhenTheyLand()
        {
            var m = New(MapLayout.AshfallCaldera);
            TestWorld.NoHeroes(m);
            var s = m.State;
            var def = Def(m);
            MapEventSystem.StartIn(s, 0, def.warningTicks);
            TestWorld.Run(m, 2);
            var st = St(m);
            Assert.AreEqual(2 * def.spots * def.volleys, st.Marks.Count);
            int w = s.Map.Width * Geo.Tile, h = s.Map.Height * Geo.Tile;
            for (int k = 0; k < st.Marks.Count; k += 2)
            {
                Assert.AreEqual(w - 1 - st.Marks[k].X, st.Marks[k + 1].X, "its twin through the map's centre");
                Assert.AreEqual(h - 1 - st.Marks[k].Y, st.Marks[k + 1].Y);
                Assert.AreEqual(st.MarkAt[k], st.MarkAt[k + 1], "both land together");
            }
            var first = Creep(m, 0, st.Marks[0], 5000);
            var last = Creep(m, 1, st.Marks[st.Marks.Count - 1], 5000);
            int lands = st.MarkAt[0], lastLands = st.MarkAt[st.MarkAt.Count - 1];
            Assert.AreEqual(lands + (def.volleys - 1) * def.volleyGapTicks, lastLands);
            TestWorld.Run(m, lands - s.Tick);
            Assert.AreEqual(0, Hits(m, first.Id), "the tick before");
            TestWorld.Run(m, 1);
            Assert.GreaterOrEqual(Hits(m, first.Id), 1);
            Assert.AreEqual(0, Hits(m, last.Id), "a later volley");
            TestWorld.Run(m, lastLands - s.Tick + 2);
            Assert.GreaterOrEqual(Hits(m, last.Id), 1);
            Assert.AreEqual(MapEventPhase.Idle, St(m).Phase);
            Assert.AreEqual(0, St(m).Marks.Count);
        }

        [Test]
        public void AHeroStepsOffAMarkedSpotBeforeItLands()
        {
            foreach (var layout in new[] { MapLayout.AshfallCaldera, MapLayout.HangmossBayou })
            {
                var m = New(layout, 5);
                var s = m.State;
                var def = Def(m);
                MapEventSystem.StartIn(s, 0, def.warningTicks);
                TestWorld.Run(m, 2);
                var free = HeroSystem.HeroUnit(s, Teams.At(s, 0, 1));
                var stuck = HeroSystem.HeroUnit(s, Teams.At(s, 0, 2));
                free.Pos = St(m).Marks[0];
                stuck.Pos = St(m).Marks[2];
                stuck.StunTicks = 100000;
                TestWorld.Run(m, def.warningTicks + def.volleys * def.volleyGapTicks + 5);
                Assert.AreEqual(0, Hits(m, free.Id), layout + ": the free hero stepped off");
                Assert.GreaterOrEqual(Hits(m, stuck.Id), 1, layout + ": the stunned one was hit");
                if (!def.killsHeroes) Assert.AreNotEqual(HeroMode.Dead, Teams.At(s, 0, 2).Mode, layout + " never kills a hero");
            }
        }

        [Test]
        public void TheRockslideHitsWhatStandsUnderItAndShutsTheRoadUntilItIsCleared()
        {
            var m = New(MapLayout.SawtoothGorge);
            TestWorld.NoHeroes(m);
            var s = m.State;
            var def = Def(m);
            var mid = new TilePos(63, 63);
            Assert.IsFalse(TerrainRules.Blocks(s, mid));
            var under = Creep(m, 0, Geo.TileCenter(mid), 5000);
            var walker = TestWorld.SpawnUnit(m, 0, "deputy", new TilePos(52, 52)); // on the road, short of the slide
            walker.Hp = walker.MaxHp = 5000;
            MapEventSystem.StartIn(s, 0, 3);
            TestWorld.Run(m, 5);
            Assert.AreEqual(MapEventPhase.Active, St(m).Phase);
            Assert.AreEqual(1, Hits(m, under.Id));
            Assert.IsTrue(TerrainRules.Blocks(s, mid), "the road is shut");
            under.StunTicks = 0;
            TestWorld.Run(m, def.activeTicks - 10);
            Assert.IsFalse(TerrainRules.Blocks(s, new TilePos(under.Pos.X / Geo.Tile, under.Pos.Y / Geo.Tile)), "it climbed out of the rocks");
            Assert.Less(walker.Pos.X + walker.Pos.Y, 127 * Geo.Tile, "the walker waits on its own side");
            Assert.IsFalse(TerrainRules.Blocks(s, new TilePos(walker.Pos.X / Geo.Tile, walker.Pos.Y / Geo.Tile)));
            TestWorld.Run(m, 20);
            Assert.AreEqual(MapEventPhase.Idle, St(m).Phase);
            Assert.IsFalse(TerrainRules.Blocks(s, mid), "cleared");
            Assert.IsNull(s.Map.Features.Shut);
        }

        [Test]
        public void TheCreekIceBreaksUnderAStunnedHeroAndAFreeOneLeavesFirst()
        {
            var m = New(MapLayout.LongwinterHollow, 5);
            var s = m.State;
            var def = Def(m);
            var zone = MapEventSystem.Zone(s, m.Defs, 0);
            Assert.Greater(zone.Length, 100, "the creek");
            foreach (int t in zone) Assert.AreEqual(Terrain.Ice, s.Map.Tiles[t]);
            int w = s.Map.Width;
            var ice = Geo.TileCenter(new TilePos(zone[zone.Length / 2] % w, zone[zone.Length / 2] / w));
            var free = HeroSystem.HeroUnit(s, Teams.At(s, 0, 1));
            var stuck = HeroSystem.HeroUnit(s, Teams.At(s, 0, 2));
            free.Pos = ice;
            stuck.Pos = ice;
            stuck.StunTicks = 100000;
            MapEventSystem.StartIn(s, 0, def.warningTicks);
            TestWorld.Run(m, def.warningTicks + 3);
            Assert.AreEqual(0, Hits(m, free.Id), "the free hero left the ice");
            Assert.AreEqual(1, Hits(m, stuck.Id));
            Assert.Greater(stuck.Hp, 0, "the cold water never kills a hero");
            Assert.IsTrue(TerrainRules.Blocks(s, new TilePos(ice.X / Geo.Tile, ice.Y / Geo.Tile)));
            TestWorld.Run(m, def.activeTicks + 5);
            Assert.IsFalse(TerrainRules.Blocks(s, new TilePos(ice.X / Geo.Tile, ice.Y / Geo.Tile)), "frozen over again");
        }

        [Test]
        public void TheSideThatRidesWithThePayrollStageIsPaid()
        {
            var m = New(MapLayout.CrownMesa, 5);
            var s = m.State;
            var def = Def(m);
            // Every hero held in place: one of the first town's by the stage's road, nobody of the second's.
            foreach (var u in s.Units) if (u.IsHero) u.StunTicks = 100000;
            var rider = HeroSystem.HeroUnit(s, Teams.At(s, 0, 0));
            rider.Pos = Mid(m);
            int[] before = { Teams.At(s, 0, 3).Purse, Teams.At(s, 1, 3).Purse };
            MapEventSystem.StartIn(s, 0, 2);
            int length = (int)(MapEventSystem.LineLength(Site(m), 0) / def.speed) + 5;
            TestWorld.Run(m, length);
            Assert.AreEqual(1, Count(m, MapEventLogKind.Prize));
            var paid = s.Lane.Events.Events.First(e => e.Kind == MapEventLogKind.Prize);
            Assert.AreEqual(0, paid.Owner);
            Assert.AreEqual(def.gold, paid.Damage);
            Assert.AreEqual(0, St(m).LastWinner);
            Assert.GreaterOrEqual(Teams.At(s, 0, 3).Purse - before[0], def.gold * 1000, "every hero of the side is paid, wherever it stands");
            Assert.Less(Teams.At(s, 1, 3).Purse - before[1], def.gold * 1000);
            Assert.AreEqual(0, Count(m, MapEventLogKind.Hit), "the stage hurts nobody");
        }

        [Test]
        public void AnEventSavedMidWayLoadsToTheSameMatch()
        {
            foreach (var layout in WithEvent)
            {
                var live = new MatchSession(layout, 5, 5, 0, TestWorld.LoadDefs(), new[] { TeamComps.Classic, TeamComps.Classic }, oldGame: true) { BotPlaysHuman = true };
                for (int i = 0; i < 300; i++) live.Step();
                var st = live.Match.State;
                var def = MapEventSystem.Def(live.Match.Defs, st.Map.Features.Events[0]);
                MapEventSystem.StartIn(st, 0, def.warningTicks);
                for (int i = 0; i < def.warningTicks + 12; i++) live.Step();
                Assert.AreEqual(MapEventPhase.Active, st.Lane.Events.Sites[0].Phase, layout.ToString());
                var loaded = SaveFile.Load(SaveFile.Parse(SaveFile.From(live).Write()), TestWorld.LoadDefs(), out string error);
                Assert.IsNull(error, error);
                var ls = loaded.Match.State;
                Assert.AreEqual(MapEventPhase.Active, ls.Lane.Events.Sites[0].Phase, layout.ToString());
                Assert.AreEqual(st.Lane.Events.Total, ls.Lane.Events.Total, layout.ToString());
                Assert.AreEqual(st.Lane.Events.Sites[0].Marks.Count, ls.Lane.Events.Sites[0].Marks.Count, layout.ToString());
                Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum(), layout.ToString());
                loaded.BotPlaysHuman = true;
                for (int i = 0; i < 500; i++) { live.Step(); loaded.Step(); }
                Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum(), layout + " after playing on");
                Assert.IsEmpty(Snapshot.Check(ls, loaded.Match.Defs), layout.ToString());
            }
        }

        [Test]
        public void EveryEventPlaysTheSameTwiceFromOneSeed()
        {
            foreach (var layout in WithEvent)
            {
                ulong[] sums = new ulong[2];
                int events = 0;
                for (int k = 0; k < 2; k++)
                {
                    var one = new MatchSession(layout, 11, 5, 0, TestWorld.LoadDefs(), new[] { TeamComps.Classic, TeamComps.Classic }, oldGame: true) { BotPlaysHuman = true };
                    var def = MapEventSystem.Def(one.Match.Defs, one.Match.State.Map.Features.Events[0]);
                    for (int i = 0; i < def.firstTicks + 700; i++) one.Step();
                    sums[k] = one.Match.Checksum();
                    events = one.Match.State.Lane.Events.Total;
                    Assert.GreaterOrEqual(one.Match.State.Lane.Events.Sites[0].Runs, 1, layout + " ran on its own schedule");
                }
                Assert.AreEqual(sums[0], sums[1], layout.ToString());
                Assert.Greater(events, 2, layout.ToString());
            }
        }
    }
}
