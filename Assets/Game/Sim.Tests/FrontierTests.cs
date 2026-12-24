using System;
using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>Content wave: the Night Freight and the Switch House, the Wheel and the Croupier's Post, the storm answers; the bots use them; a save brings them back.</summary>
    public class FrontierTests
    {
        static Match New(MapLayout layout, string weather = null, GameDefs d = null)
        {
            var m = new Match(new MatchSetup { OldGame = true, Map = MapGenerator.Create(layout, 5), Seed = 5, TeamSize = 1, Comps = new[] { TeamComps.Classic, TeamComps.Classic }, Weather = weather }, d ?? TestWorld.LoadDefs());
            TestWorld.NoHeroes(m);
            return m;
        }

        static TilePos Near(Match m, int player, int def, TilePos c, int reach)
        {
            PlacementResult last = PlacementResult.Ok;
            for (int ring = 0; ring <= reach; ring++)
                for (int dy = -ring; dy <= ring; dy++)
                    for (int dx = -ring; dx <= ring; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != ring) continue;
                        last = Placement.Validate(m.State, m.Defs, player, def, new TilePos(c.X + dx, c.Y + dy));
                        if (last == PlacementResult.Ok) return new TilePos(c.X + dx, c.Y + dy);
                    }
            Assert.Fail("no site for " + m.Defs.buildings[def].id + ": " + last);
            return c;
        }

        static Vec2i Mid(Match m, int lane) { return Lanes.PointAlong(m.State, 0, lane, Lanes.Length(m.State, lane) / 2, out _); }

        static Unit Stand(Match m, int player, Vec2i at)
        {
            var u = TestWorld.SpawnUnit(m, player, "deputy", new TilePos(at.X / Geo.Tile, at.Y / Geo.Tile));
            u.MaxHp = u.Hp = 100000; u.StunTicks = 1000000;
            return u;
        }

        [Test]
        public void TheShippedNumbersAreValidAndBadOnesAreReported()
        {
            var d = TestWorld.LoadDefs();
            CollectionAssert.IsEmpty(DefIndex.Validate(d));
            d.frontier.freight.speed = 0; d.frontier.wheel.events.RemoveAt(0); d.frontier.wheel.graveUnit = "nobody"; d.frontier.storm.rod.radius = 0;
            var errors = DefIndex.Validate(d);
            foreach (var word in new[] { "frontier.freight", "frontier.wheel.events", "graveUnit", "frontier.storm.rod" })
                Assert.IsTrue(errors.Any(e => e.Contains(word)), word + " in " + string.Join("\n", errors));
        }

        [Test]
        public void ElsewhereNothingIsOfferedAndNothingIsInTheChecksum()
        {
            var m = New(MapLayout.Badlands);
            foreach (var id in new[] { "switchhouse", "croupierspost", "lightningrod", "brazier" })
            {
                int def = DefIndex.Building(m.Defs, id);
                Assert.GreaterOrEqual(def, 0, id);
                Assert.IsFalse(FrontierSystem.Offered(m.State, m.Defs, def), id);
                Assert.AreEqual(PlacementResult.UnknownBuilding, Placement.Validate(m.State, m.Defs, 0, def, new TilePos(16, 18)));
            }
            TestWorld.Run(m, 200);
            var before = m.Checksum();
            m.State.Frontier.Freight.NextRun = 77; m.State.Frontier.Wheel.Spins = 3;
            Assert.AreEqual(before, m.Checksum(), "the state of a machine this map lacks is not in the checksum");
            Assert.AreEqual(BrigadeResult.Off, StormAnswers.CheckHire(m.State, m.Defs, 0));
            Assert.AreEqual(SwitchResult.Off, NightFreight.CheckThrow(m.State, m.Defs, 0, 0));
        }

        // ---- Ironhorse Cut ----

        [Test]
        public void TheFreightTakesTheMiddleBedUnlessASwitchHouseSendsItElsewhere()
        {
            var m = New(MapLayout.IronhorseCut);
            var s = m.State; var d = m.Defs;
            var r = d.frontier.freight;
            int def = DefIndex.Building(d, "switchhouse");
            TestWorld.Give(m, 0, 0, 1000, 2000);
            Assert.AreEqual(PlacementResult.NeedsRail, Placement.Validate(s, d, 0, def, new TilePos(4, 4)));
            var site = Near(m, 0, def, new TilePos(17, 22), 8);
            Assert.AreEqual(SwitchResult.NoSwitchHouse, NightFreight.CheckThrow(s, d, 0, 2));
            TestWorld.CompleteBuilding(m, 0, "switchhouse", site.X, site.Y);
            Assert.AreEqual(PlacementResult.PostCap, Placement.Validate(s, d, 0, def, site));

            var onMiddle = Stand(m, 1, Mid(m, 1));
            s.Tick = r.firstRunTicks - r.warningTicks;
            TestWorld.Run(m, 2);
            Assert.AreEqual(TrainPhase.Warning, s.Frontier.Freight.Phase);
            Assert.AreEqual(1, NightFreight.LaneAhead(s));
            // A throw after the whistle is for the run after.
            int gold = s.Players[0].Gold;
            m.Enqueue(new ThrowSwitch { Player = 0, Lane = 2 });
            m.Tick();
            Assert.LessOrEqual(s.Players[0].Gold, gold - r.switchHouse.costGold * 1000 + 1000);
            Assert.AreEqual(1, NightFreight.LaneAhead(s));
            Assert.AreEqual(SwitchResult.Cooldown, NightFreight.CheckThrow(s, d, 0, 0));
            for (int i = 0; i < 1000 && s.Frontier.Freight.Runs == 0; i++) m.Tick();
            Assert.AreEqual(1, s.Frontier.Freight.Runs);
            long full = d.train.damageFlat + 100000L * d.train.damagePercent / 100;
            Assert.AreEqual(100000 - full, onMiddle.Hp, "one hit with the train's damage");

            var enemy = Stand(m, 1, Mid(m, 2));
            var own = Stand(m, 0, Mid(m, 2));
            Assert.AreEqual(2, NightFreight.LaneAhead(s));
            s.Tick = s.Frontier.Freight.NextRun - r.warningTicks - 1;
            for (int i = 0; i < 1000 && s.Frontier.Freight.Runs == 1; i++) m.Tick();
            Assert.AreEqual(100000 - full, enemy.Hp);
            Assert.AreEqual(100000 - full * r.throwerPercent / 100, own.Hp, "the thrower's own had word of it");
            Assert.AreEqual(1, NightFreight.LaneAhead(s), "and the switches spring back");
        }

        [Test]
        public void AHeroStepsOffTheRailsInTime()
        {
            var m = new Match(new MatchSetup { OldGame = true, Map = MapGenerator.Create(MapLayout.IronhorseCut, 5), Seed = 5, TeamSize = 1 }, TestWorld.LoadDefs());
            var s = m.State;
            var h = HeroSystem.HeroUnit(s, s.Heroes[0]);
            s.Tick = m.Defs.frontier.freight.firstRunTicks - 20;
            h.Pos = Mid(m, 1);
            int hits = 0;
            for (int i = 0; i < 1000 && s.Frontier.Freight.Runs == 0; i++) { m.Tick(); }
            foreach (var e in s.Frontier.Events) if (e.Kind == FrontierEventKind.FreightHit && e.A >= 0) hits++;
            Assert.AreEqual(1, s.Frontier.Freight.Runs);
            Assert.AreEqual(0, hits, "no hero was hit");
        }

        // ---- The Wheelhouse ----

        [Test]
        public void EveryBossKillTurnsTheWheelToAnEventNobodyStruckOut()
        {
            var m = New(MapLayout.Wheelhouse);
            var s = m.State; var d = m.Defs;
            TestWorld.CompleteBuilding(m, 0, "croupierspost", 17, 20);
            TestWorld.CompleteBuilding(m, 1, "croupierspost", 108, 105);
            Assert.AreEqual(CroupierResult.NoPost, WheelSystem.CheckStrike(s, d, 0, 1, 1));
            m.Enqueue(new StrikeWheelEvent { Player = 0, Slot = 0, Event = (int)WheelEvent.GoldRain });
            m.Enqueue(new StrikeWheelEvent { Player = 1, Slot = 0, Event = (int)WheelEvent.SnakeEyes });
            m.Tick();
            var seen = new int[WheelSystem.Events + 1];
            for (int i = 0; i < 80; i++)
            {
                s.Lane.BossKills[i % 2]++;
                m.Tick();
                Assert.AreEqual(i + 1, s.Frontier.Wheel.Spins);
                Assert.AreEqual(i % 2, s.Frontier.Wheel.Side);
                seen[s.Frontier.Wheel.Event]++;
            }
            Assert.AreEqual(0, seen[0] + seen[(int)WheelEvent.GoldRain] + seen[(int)WheelEvent.SnakeEyes]);
            for (int e = 1; e <= WheelSystem.Events; e++)
                if (e != (int)WheelEvent.GoldRain && e != (int)WheelEvent.SnakeEyes) Assert.Greater(seen[e], 4, ((WheelEvent)e).ToString());
            s.Tick = s.Frontier.Wheel.EndTick;
            m.Tick();
            Assert.AreEqual(WheelEvent.None, WheelSystem.Now(s), "and it ends");
        }

        [Test]
        public void EachEventDoesWhatItsCardSays()
        {
            var m = New(MapLayout.Wheelhouse, "rain");
            var s = m.State; var d = m.Defs;
            int house = DefIndex.Building(d, "house");
            Placement.Cost(s, d, 0, house, out int wood, out _);
            WheelSystem.Turn(s, d, 0, (int)WheelEvent.GoldRain);
            Placement.Cost(s, d, 0, house, out int cheap, out _);
            Assert.AreEqual(wood * (100 - d.frontier.wheel.goldRainPercent) / 100, cheap);

            WheelSystem.Turn(s, d, 0, (int)WheelEvent.DoubleStakes);
            Assert.AreEqual(20, WheelSystem.Purse(s, d, 10));

            // Dead Calm: the rain stops, the buildings' health goes back and forth with it, the hurt mend.
            s.Tick = d.weather.weather.First(w => w.id == "rain").startTick + 5;
            Assert.IsTrue(WeatherSystem.Active(s));
            var hall = s.Buildings[0];
            var hurt = Stand(m, 0, Mid(m, 0)); hurt.Hp = 50000;
            WheelSystem.Turn(s, d, 0, (int)WheelEvent.DeadCalm);
            Assert.IsTrue(WeatherSystem.Active(s), "from the next tick");
            TestWorld.Run(m, 40);
            Assert.IsFalse(WeatherSystem.Active(s));
            Assert.Greater(hurt.Hp, 50000);
            Assert.LessOrEqual(hall.Hp, TownTech.MaxHp(s, d, hall));

            // Gravecall: as many rise against each town, and they lie down at the end.
            WheelSystem.Turn(s, d, 0, (int)WheelEvent.Gravecall);
            int n = d.frontier.wheel.graveCount * 2;
            Assert.AreEqual(n * 2, s.Frontier.Wheel.Risen.Count);
            foreach (int side in new[] { 0, 1 }) Assert.AreEqual(n, s.Units.Count(u => u.Owner == side && s.Frontier.Wheel.Risen.Contains(u.Id)));
            TestWorld.Run(m, 2);
            Assert.IsTrue(WeatherSystem.Active(s), "the calm was cut short");
            var ids = s.Frontier.Wheel.Risen.ToArray();
            WheelSystem.Turn(s, d, 1, (int)WheelEvent.SnakeEyes);
            Assert.IsFalse(s.Units.Any(u => ids.Contains(u.Id)));

            // Snake Eyes: an enemy under a tower is not shot until it is over.
            var tower = s.Map.LaneTowers.First(t => t.Owner == 0 && t.Tier == 1).Origin;
            var target = Stand(m, 1, Geo.TileCenter(new TilePos(tower.X + 3, tower.Y)));
            TestWorld.Run(m, 100);
            Assert.AreEqual(100000, target.Hp);
            TestWorld.Run(m, 100);
            Assert.Less(target.Hp, 100000);

            // Powder Night: one that falls hurts its neighbours, either side's.
            var at = Geo.TileCenter(new TilePos(40, 60));
            var dies = Stand(m, 0, at); var friend = Stand(m, 0, at); var foe = Stand(m, 1, at);
            WheelSystem.Turn(s, d, 0, (int)WheelEvent.PowderNight);
            dies.Hp = 0;
            int before = friend.Hp, foeBefore = foe.Hp;
            m.Tick();
            Assert.LessOrEqual(friend.Hp, before - d.frontier.wheel.powderDamage);
            Assert.LessOrEqual(foe.Hp, foeBefore - d.frontier.wheel.powderDamage);
        }

        // ---- The storm answers ----

        [Test]
        public void ARodTakesTheLightningAndChargesTheNextWave()
        {
            var m = New(MapLayout.ThunderheadStrand, "thunder");
            var s = m.State; var d = m.Defs;
            int def = DefIndex.Building(d, "lightningrod");
            TestWorld.Give(m, 0, 0, 1000, 2000);
            Assert.AreEqual(PlacementResult.NeedsLaneTower, Placement.Validate(s, d, 0, def, new TilePos(63, 63)));
            var tower = s.Map.LaneTowers.First(t => t.Owner == 0 && t.Tier == 1 && t.Lane == 1).Origin;
            var site = Near(m, 0, def, tower, 5);
            TestWorld.CompleteBuilding(m, 0, "lightningrod", site.X, site.Y);
            var under = Stand(m, 1, Geo.TileCenter(new TilePos(site.X + 2, site.Y)));
            var w = s.Weather;
            s.Tick = w.startTick + w.lightningEveryTicks - 1;
            // Only the one unit is out, so the strike falls by it.
            s.Units.RemoveAll(u => u != under);
            int total = s.Storm.Total;
            m.Tick();
            Assert.AreEqual(total + 1, s.Storm.Total);
            Assert.AreEqual(1, s.Frontier.Storm.RodStrikes);
            Assert.AreEqual(Geo.TileCenter(site).X, s.Storm.Events.Last().X);
            Assert.AreEqual(0, s.Storm.Events.Last().Units);
            Assert.AreEqual(d.frontier.storm.rodWavePercent, StormAnswers.WaveCharge(s, 0, 1));
            var u2 = new Unit { Owner = 0, Lane = 1, Damage = 100, PlainDamage = 100 };
            StormAnswers.Spawned(s, u2);
            StormAnswers.AfterWave(s, 0);
            Assert.AreEqual(100 + d.frontier.storm.rodWavePercent, u2.Damage);
            Assert.AreEqual(0, StormAnswers.WaveCharge(s, 0, 1), "once");
        }

        [Test]
        public void ABrazierMeltsTheColdRoundIt()
        {
            var m = New(MapLayout.LongwinterHollow, "snowfall");
            var s = m.State; var d = m.Defs;
            TestWorld.CompleteBuilding(m, 0, "brazier", 18, 20);
            s.Tick = s.Weather.startTick;
            m.Tick();
            Assert.IsTrue(WeatherSystem.Active(s));
            var near = Geo.TileCenter(new TilePos(19, 20)); var far = Geo.TileCenter(new TilePos(40, 40));
            var def = d.units[0];
            Assert.AreEqual(def.speed, WeatherSystem.Stats(s, d, def, near).speed);
            Assert.Less(WeatherSystem.Stats(s, d, def, far).speed, def.speed);
            Assert.AreEqual(100, WeatherSystem.WorkSpeed(s, d, near, 100));
            Assert.Less(WeatherSystem.WorkSpeed(s, d, far, 100), 100);
        }

        [Test]
        public void EmbersSingeWoodUntilTheBrigadeIsHiredAndFordsAreLiveInAStorm()
        {
            var m = New(MapLayout.AshfallCaldera, "ash");
            var s = m.State; var d = m.Defs;
            var mine = TestWorld.CompleteBuilding(m, 0, "house", 18, 20);
            var theirs = TestWorld.CompleteBuilding(m, 1, "house", 107, 106);
            TestWorld.Give(m, 0, 0, 500, 500);
            m.Enqueue(new HireBrigade { Player = 0 });
            s.Tick = s.Weather.startTick + 5;
            m.Tick();
            Assert.IsTrue(StormAnswers.Hired(s, 0));
            mine.Hp = theirs.Hp = TownTech.MaxHp(s, d, mine);
            int full = mine.Hp;
            TestWorld.Run(m, 110);
            Assert.AreEqual(full, mine.Hp);
            Assert.AreEqual(full - 2 * d.frontier.storm.emberDamage, theirs.Hp);

            m = New(MapLayout.Splitwater, "thunder");
            s = m.State;
            TilePos ford = default(TilePos);
            for (int i = 0; i < s.Map.Tiles.Length; i++) if (s.Map.Tiles[i] == Terrain.Ford) { ford = new TilePos(i % s.Map.Width, i / s.Map.Width); break; }
            s.Units.Clear();
            var wader = Stand(m, 0, Geo.TileCenter(ford));
            s.Tick = s.Weather.startTick + 1;
            TestWorld.Run(m, 20);
            Assert.AreEqual(100000 - 2 * s.Weather.fordDamagePerSecond, wader.Hp);
        }

        // ---- Bots and saves ----

        static MatchSession Session(MapLayout layout, string weather)
        {
            return new MatchSession(layout, 7, 5, 0, TestWorld.LoadDefs(), new[] { TeamComps.Classic, TeamComps.Classic }, weather: weather, oldGame: true) { BotPlaysHuman = true };
        }

        [TestCase(MapLayout.IronhorseCut, "dust", "switchhouse")]
        [TestCase(MapLayout.Wheelhouse, null, "croupierspost")]
        [TestCase(MapLayout.ThunderheadStrand, "thunder", "lightningrod")]
        [TestCase(MapLayout.LongwinterHollow, "snowfall", "brazier")]
        [TestCase(MapLayout.AshfallCaldera, "ash", null)]
        public void TheBotsUseThemAndASaveBringsThemBack(MapLayout layout, string weather, string building)
        {
            var live = Session(layout, weather);
            for (int i = 0; i < 6500 && live.Match.State.Winner == Winner.None; i++) live.Step();
            var s = live.Match.State;
            var f = s.Frontier;
            int built = building == null ? 0 : s.Buildings.Count(b => b.Def == DefIndex.Building(live.Match.Defs, building));
            TestContext.Out.WriteLine(layout + " tick " + s.Tick + " winner " + s.Winner + ": " + building + " " + built + ", freights " + f.Freight.Runs + " throws " + string.Join("/", f.Freight.Throws)
                + ", spins " + f.Wheel.Spins + " bans " + string.Join("/", f.Wheel.Bans) + ", rod strikes " + f.Storm.RodStrikes + ", brigades " + string.Join("/", f.Storm.Brigade)
                + "; " + string.Join(" ", f.Events.Select(e => e.Kind.ToString()).GroupBy(k => k).Select(g => g.Key + "x" + g.Count())));
            if (building != null) Assert.Greater(built, 0, "the bots built one");
            else Assert.IsTrue(f.Storm.Brigade[0] || f.Storm.Brigade[1], "a bot hired the brigade");
            var save = SaveFile.Parse(SaveFile.From(live).Write());
            var loaded = SaveFile.Load(save, TestWorld.LoadDefs(), out string error);
            Assert.IsNull(error, error);
            Assert.AreEqual(SaveFile.LoadPath.Snapshot, save.LoadedBy, save.LoadReason);
            Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum());
            for (int i = 0; i < 700; i++) { live.Step(); loaded.Step(); }
            Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum(), "the two go on alike");
        }
    }
}
