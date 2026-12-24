using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>Weather round: clear changes nothing; each weather type applies its modifiers while on; a save keeps the weather.</summary>
    public class WeatherTests
    {
        static MatchSession Session(GameDefs d, string weather)
        {
            return new MatchSession(MapLayout.Badlands, 7, 5, 0, d, new[] { TeamComps.Classic, TeamComps.Classic }, weather: string.IsNullOrEmpty(weather) ? null : weather, oldGame: true) { BotPlaysHuman = true };
        }

        static void Run(MatchSession s, int ticks) { for (int i = 0; i < ticks; i++) s.Step(); }

        [Test]
        public void TwoHumanSidesPlayExactlyAsAMatchWithNoWeather()
        {
            var plain = Session(TestWorld.LoadDefs(), null);
            var clear = Session(TestWorld.LoadDefs(), "clear");
            Run(plain, 3000); Run(clear, 3000);
            Assert.AreEqual(plain.Match.Checksum(), clear.Match.Checksum());
        }

        [Test]
        public void SnowWeatherChangesBuildingHealthForBothPlayers()
        {
            var d = TestWorld.LoadDefs();
            int percent = d.weather.weather.First(w => w.id == "snow").buildingHpPercent;
            Assert.Greater(percent, 0); // snow boosts building hp
            var s = Session(d, "snow").Match.State;
            // Snow: startTick=2400, so at tick 0 it is not active yet.
            // Use a tick within the on-cycle (2400..2799).
            s.Tick = 2500;
            Assert.IsTrue(WeatherSystem.Active(s));
            Assert.AreEqual(0, WeatherSystem.FighterHpPercent(s));
            Assert.AreEqual(-5, WeatherSystem.HeroXpPercent(s));
            // Building hp percent applies equally to all buildings regardless of owner.
            Assert.AreEqual(6, WeatherSystem.BuildingHpPercent(s));
            // Verify at least one building exists for each player, confirming
            // both sides are affected by the same weather modifier.
            Assert.NotNull(s.Buildings.FirstOrDefault(b => b.Owner == 0));
            Assert.NotNull(s.Buildings.FirstOrDefault(b => b.Owner == 1));
        }

        [Test]
        public void DifferentWeathersGiveDifferentMatches()
        {
            var d1 = TestWorld.LoadDefs();
            var d2 = TestWorld.LoadDefs();
            var d3 = TestWorld.LoadDefs();

            var noWeather = Session(d1, null);
            var snow = Session(d2, "snow");
            var dust = Session(d3, "dust");
            Run(noWeather, 4000); Run(snow, 4000); Run(dust, 4000);
            Assert.AreNotEqual(noWeather.Match.Checksum(), snow.Match.Checksum());
            Assert.AreNotEqual(dust.Match.Checksum(), snow.Match.Checksum());
            Assert.AreNotEqual(noWeather.Match.Checksum(), dust.Match.Checksum());
        }

        [Test]
        public void ASaveKeepsTheWeatherAndLoadsToTheSameMatch()
        {
            var live = Session(TestWorld.LoadDefs(), "dust");
            Run(live, 2500);
            string text = SaveFile.From(live).Write();
            StringAssert.Contains("weather", text);
            var save = SaveFile.Parse(text);
            Assert.AreEqual("dust", save.Weather);
            var loaded = SaveFile.Load(save, TestWorld.LoadDefs(), out string error);
            Assert.IsNull(error, error);
            Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum());
            Run(live, 600); Run(loaded, 600);
            Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum());
        }

        [Test]
        public void DustWeatherOnlyReducesFightersWhileOn()
        {
            var d = TestWorld.LoadDefs();
            var w = Session(d, "dust");

            var dustDef = d.weather.weather.First(x => x.id == "dust");
            Assert.AreEqual(1200, dustDef.startTick);
            Assert.AreEqual(300, dustDef.onTicks);
            Assert.AreEqual(600, dustDef.offTicks);
            Assert.AreEqual(-6, dustDef.fighterHpPercent);
            Assert.AreEqual(0, dustDef.buildingHpPercent);

            // Tick 0: not yet active (startTick=1200)
            Assert.IsNotNull(w.Match.State.Weather, "weather should be set");
            Assert.IsFalse(WeatherSystem.Active(w.Match.State));
            Assert.AreEqual(0, WeatherSystem.FighterHpPercent(w.Match.State));
            w.Match.State.Tick = 1300;
            Assert.IsTrue(WeatherSystem.Active(w.Match.State));
            Assert.AreEqual(-6, WeatherSystem.FighterHpPercent(w.Match.State));
            w.Match.State.Tick = 1500;
            Assert.IsFalse(WeatherSystem.Active(w.Match.State));
            w.Match.State.Tick = 2200;
            Assert.IsTrue(WeatherSystem.Active(w.Match.State));
            Assert.AreEqual(-6, WeatherSystem.FighterHpPercent(w.Match.State));
        }

        [Test]
        public void SameSeedTwoTimesGivesSameChecksumWithWeather()
        {
            var w1 = Session(TestWorld.LoadDefs(), "dust");
            var w2 = Session(TestWorld.LoadDefs(), "dust");
            Run(w1, 3000); Run(w2, 3000);
            Assert.AreEqual(w1.Match.Checksum(), w2.Match.Checksum());
        }

        [Test]
        public void ARainSaveWhileItIsOnLoadsAndKeepsTheWeather()
        {
            var d = TestWorld.LoadDefs();
            var live = Session(d, "rain");
            var st = live.Match.State;
            st.Tick = 4799; // rain starts at 4800
            live.Match.Tick();
            Assert.IsTrue(WeatherSystem.Active(st));
            Assert.IsNotNull(st.Weather);
            Assert.AreEqual("rain", st.Weather.id);
            foreach (var b in st.Buildings)
                Assert.LessOrEqual(b.Hp, TownTech.MaxHp(st, d, b), "building " + b.Id + " above max");
            Assert.IsEmpty(Snapshot.Check(st, d));

            string text = SaveFile.From(live).Write();
            StringAssert.Contains("weather", text);
            var loaded = SaveFile.Load(SaveFile.Parse(text), TestWorld.LoadDefs(), out string error);
            Assert.IsNull(error, error);
            Assert.IsNotNull(loaded.Match.State.Weather);
            Assert.AreEqual("rain", loaded.Match.State.Weather.id);
            Assert.AreEqual("rain", loaded.Weather);
            Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum());

            string again = SaveFile.From(loaded).Write();
            var reloaded = SaveFile.Load(SaveFile.Parse(again), TestWorld.LoadDefs(), out error);
            Assert.IsNull(error, error);
            Assert.AreEqual("rain", reloaded.Match.State.Weather.id);
            Assert.AreEqual(live.Match.Checksum(), reloaded.Match.Checksum());

            Run(live, 50); Run(loaded, 50); Run(reloaded, 50);
            Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum());
            Assert.AreEqual(live.Match.Checksum(), reloaded.Match.Checksum());
        }

        [Test]
        public void SnowFlipScalesBothPlayersBuildingsAndStaysWithinMaxHealth()
        {
            var d = TestWorld.LoadDefs();
            var s = Session(d, "snow");
            var st = s.Match.State;
            var startHp = st.Buildings.ToDictionary(b => b.Id, b => b.Hp);
            st.Tick = 2399; // snow starts at 2400
            s.Match.Tick();
            Assert.IsTrue(WeatherSystem.Active(st));
            Assert.AreEqual(6, WeatherSystem.BuildingHpPercent(st));
            foreach (var b in st.Buildings)
            {
                Assert.LessOrEqual(b.Hp, TownTech.MaxHp(st, d, b), "building " + b.Id + " above max");
                if (!startHp.TryGetValue(b.Id, out int oldHp)) continue;
                Assert.AreEqual(TownTech.MaxHp(st, d, b), b.Hp, "building " + b.Id + " should be at its snow max");
                Assert.Greater(b.Hp, oldHp, "building " + b.Id + " should gain health when snow starts");
            }
            Assert.IsTrue(st.Buildings.Any(b => b.Owner == 0 && startHp.TryGetValue(b.Id, out int hp0) && b.Hp != hp0));
            Assert.IsTrue(st.Buildings.Any(b => b.Owner == 1 && startHp.TryGetValue(b.Id, out int hp1) && b.Hp != hp1));
            Assert.IsEmpty(Snapshot.Check(st, d));

            st.Tick = 2799; // snow turns off at 2800
            s.Match.Tick();
            Assert.IsFalse(WeatherSystem.Active(st));
            foreach (var b in st.Buildings)
            {
                Assert.LessOrEqual(b.Hp, TownTech.MaxHp(st, d, b), "building " + b.Id + " above max");
                if (startHp.TryGetValue(b.Id, out int oldHp))
                    Assert.AreEqual(oldHp, b.Hp, "building " + b.Id + " should return to its old health when snow ends");
            }
            Assert.IsEmpty(Snapshot.Check(st, d));
        }

        [Test]
        public void DustSpawnScalesFighterHealthAndPlainMaxHp()
        {
            var d = TestWorld.LoadDefs();
            var s = Session(d, "dust").Match.State;
            var u0 = new Unit { Owner = 0, Hp = 100, MaxHp = 100, PlainMaxHp = 100 };
            var u1 = new Unit { Owner = 1, Hp = 100, MaxHp = 100, PlainMaxHp = 100 };
            s.Tick = 0;
            WeatherSystem.Spawned(s, u0);
            Assert.AreEqual(100, u0.PlainMaxHp);
            Assert.AreEqual(100, u0.MaxHp);
            Assert.AreEqual(100, u0.Hp);
            s.Tick = 1300; // dust on
            WeatherSystem.Spawned(s, u0);
            WeatherSystem.Spawned(s, u1);
            Assert.AreEqual(94, u0.PlainMaxHp);
            Assert.AreEqual(94, u0.MaxHp);
            Assert.AreEqual(94, u0.Hp);
            Assert.AreEqual(u0.PlainMaxHp, u1.PlainMaxHp, "both players are affected alike");
            Assert.AreEqual(u0.MaxHp, u1.MaxHp);
            Assert.AreEqual(u0.Hp, u1.Hp);
        }

        [Test]
        public void WeatherScalesHeroXpOnlyWhileOn()
        {
            var d = TestWorld.LoadDefs();
            var heat = Session(d, "heat");
            var s = heat.Match.State;
            Assert.AreEqual(0, WeatherSystem.HeroXpPercent(s));
            var h = s.Heroes[0];
            var h1 = s.Heroes.First(x => x.Owner == 1);
            int before = h.Xp;
            int before1 = h1.Xp;
            s.Tick = 3600; // heat on
            Assert.IsTrue(WeatherSystem.Active(s));
            Assert.AreEqual(4, WeatherSystem.HeroXpPercent(s));
            HeroRewards.AddXp(s, d, h, 100);
            HeroRewards.AddXp(s, d, h1, 100);
            Assert.AreEqual(before + 104, h.Xp);
            Assert.AreEqual(before1 + 104, h1.Xp, "both players are affected alike");
            int after = h.Xp;
            s.Tick = 3950; // heat off
            Assert.IsFalse(WeatherSystem.Active(s));
            HeroRewards.AddXp(s, d, h, 100);
            Assert.AreEqual(after + 100, h.Xp);
        }

        [Test]
        public void NoWeatherBlockPlaysExactlyLikeNoWeatherAndClear()
        {
            var dWith = TestWorld.LoadDefs();
            var dWithout = TestWorld.LoadDefs();
            dWithout.weather = null;
            var absent = Session(dWithout, null);
            var none = Session(dWith, null);
            var clear = Session(dWith, "clear");
            Run(absent, 1000); Run(none, 1000); Run(clear, 1000);
            Assert.AreEqual(absent.Match.Checksum(), none.Match.Checksum());
            Assert.AreEqual(absent.Match.Checksum(), clear.Match.Checksum());
        }

        [Test]
        public void AWeatherWithNoEffectPlaysLikeNoWeather()
        {
            var dPlain = TestWorld.LoadDefs();
            var dCalm = TestWorld.LoadDefs();
            dCalm.weather.weather.Add(new WeatherDef
            {
                id = "calm", name = "Calm", blurb = "Nothing happens.", startTick = 0, onTicks = 100, offTicks = 100,
                fighterHpPercent = 0, heroXpPercent = 0, buildingHpPercent = 0,
            });
            var plain = Session(dPlain, null);
            var calm = Session(dCalm, "calm");
            Run(plain, 500); Run(calm, 500);
            Assert.AreEqual(plain.Match.Checksum(), calm.Match.Checksum());
        }

        [Test]
        public void AZeroLengthWeatherCycleIsNeverActive()
        {
            var d = TestWorld.LoadDefs();
            d.weather.weather.Add(new WeatherDef
            {
                id = "broken", name = "Broken", blurb = "No on/off length.", startTick = 0, onTicks = 100, offTicks = -100,
                fighterHpPercent = -5,
            });
            var s = Session(d, "broken").Match.State;
            for (int t = 0; t < 500; t += 50)
            {
                s.Tick = t;
                Assert.IsFalse(WeatherSystem.Active(s));
            }
        }

        [Test]
        public void TheReadoutCountsDownToEachChangeOfTheWeather()
        {
            var defs = TestWorld.LoadDefs();
            var w = defs.weather.weather.Find(x => x.id == "dust");
            var session = new MatchSession(MapLayout.ThreeLanes, 3, 1, 0, defs, weather: "dust", oldGame: true);
            var s = session.Match.State;
            Assert.AreEqual(w.startTick, WeatherSystem.TicksToChange(s), "before the first storm: the ticks until it starts");
            Assert.IsFalse(WeatherSystem.Active(s));
            while (s.Tick < w.startTick) session.Step();
            Assert.IsTrue(WeatherSystem.Active(s));
            Assert.AreEqual(w.onTicks, WeatherSystem.TicksToChange(s), "in the storm: the ticks until it ends");
            while (s.Tick < w.startTick + w.onTicks) session.Step();
            Assert.IsFalse(WeatherSystem.Active(s));
            Assert.AreEqual(w.offTicks, WeatherSystem.TicksToChange(s), "after it: the ticks until the next");
            Assert.AreEqual(-1, WeatherSystem.TicksToChange(new MatchSession(MapLayout.ThreeLanes, 3, 1, 0, defs, oldGame: true).Match.State), "no weather, no countdown");
        }

        // ---------------- Weather mechanics round ----------------

        static readonly string[] NewWeathers = { "thunder", "twister", "snowfall", "fog" };

        static Match Small(GameDefs d, string weather, int seed = 3)
        {
            return new Match(new MatchSetup { OldGame = true, Map = MapGenerator.Create(MapLayout.ThreeLanes, seed), Seed = seed, TeamSize = 1, Weather = weather }, d);
        }

        static WeatherDef Def(GameDefs d, string id) { return d.weather.weather.First(w => w.id == id); }

        // A test weather that is on from the first tick for good.
        static WeatherDef AlwaysOn(GameDefs d, string id)
        {
            var w = new WeatherDef { id = id, name = id, blurb = "", startTick = 0, onTicks = 100000, offTicks = 0 };
            d.weather.weather.Add(w);
            return w;
        }

        static TilePos Centre(Match m) { return new TilePos(m.State.Map.Width / 2, m.State.Map.Height / 2); }

        [Test]
        public void TheDefsPassTheirCheckAndEveryNewWeatherIsThere()
        {
            var d = TestWorld.LoadDefs();
            Assert.IsEmpty(DefIndex.Validate(d));
            foreach (string id in NewWeathers)
            {
                var w = Def(d, id);
                Assert.Greater(w.onTicks, 0, id);
                Assert.IsNotNull(Small(d, id).State.Weather, id + " changes something");
            }
            Assert.Greater(Def(d, "thunder").lightningEveryTicks, 0);
            Assert.Greater(Def(d, "twister").windPush, 0);
            Assert.Less(Def(d, "snowfall").moveSpeedPercent, 0);
            Assert.Less(Def(d, "fog").rangedRangePercent, 0);
        }

        [Test]
        public void SnowSlowsFightersAndHeroesOfBothTownsOnlyWhileItFalls()
        {
            var d = TestWorld.LoadDefs();
            var w = Def(d, "snowfall");
            var m = Small(d, "snowfall");
            var s = m.State;
            var a = TestWorld.SpawnUnit(m, 0, "deputy", Centre(m));
            var b = TestWorld.SpawnUnit(m, 1, "deputy", Centre(m));
            var hero0 = s.Units.First(u => u.IsHero && u.Owner == 0);
            var hero1 = s.Units.First(u => u.IsHero && u.Owner == 1);
            int plain = UnitStats.Of(s, d, a).speed, plainHero0 = UnitStats.Of(s, d, hero0).speed, plainHero1 = UnitStats.Of(s, d, hero1).speed;
            Assert.AreEqual(d.units[a.Def].speed, plain, "off: the plain speed");
            s.Tick = w.startTick + 1;
            int slow = (int)((long)plain * (100 + w.moveSpeedPercent) / 100);
            Assert.Less(slow, plain);
            Assert.AreEqual(slow, UnitStats.Of(s, d, a).speed);
            Assert.AreEqual(slow, UnitStats.Of(s, d, b).speed, "both towns alike");
            Assert.AreEqual((int)((long)plainHero0 * (100 + w.moveSpeedPercent) / 100), UnitStats.Of(s, d, hero0).speed);
            Assert.AreEqual((int)((long)plainHero1 * (100 + w.moveSpeedPercent) / 100), UnitStats.Of(s, d, hero1).speed);
            Assert.AreSame(UnitStats.Of(s, d, a), UnitStats.Of(s, d, a), "one shared copy, not a new def each call");
            Assert.AreEqual(d.units[a.Def].range, UnitStats.Of(s, d, a).range, "snow leaves range alone");
            s.Tick = w.startTick + w.onTicks + 1;
            Assert.AreEqual(plain, UnitStats.Of(s, d, a).speed, "off again");
        }

        [Test]
        public void SnowSlowsAWalkingFighterOnTheField()
        {
            // The same lone fighter walks its lane for the same ticks under clear skies and in always-on snow.
            int Walked(string weather)
            {
                var d = TestWorld.LoadDefs();
                AlwaysOn(d, "deepsnow").moveSpeedPercent = -50;
                var m = Small(d, weather);
                var u = TestWorld.SpawnUnit(m, 0, "rider", Centre(m));
                var from = u.Pos;
                for (int i = 0; i < 20; i++) m.Tick();
                return (int)System.Math.Sqrt(Geo.DistSq(from, u.Pos));
            }
            int clear = Walked(null), snow = Walked("deepsnow");
            Assert.Greater(clear, 0);
            Assert.Less(snow, clear * 6 / 10, "half speed covers about half the ground");
            Assert.Greater(snow, clear * 4 / 10);
        }

        [Test]
        public void FogShortensGunsAndTowersButNotMeleeOnlyWhileItLies()
        {
            var d = TestWorld.LoadDefs();
            var w = Def(d, "fog");
            var m = Small(d, "fog");
            var s = m.State;
            var gun0 = TestWorld.SpawnUnit(m, 0, "gunslinger", Centre(m));
            var gun1 = TestWorld.SpawnUnit(m, 1, "gunslinger", Centre(m));
            var blade = TestWorld.SpawnUnit(m, 0, "deputy", Centre(m));
            int gunRange = d.units[gun0.Def].range, bladeRange = d.units[blade.Def].range;
            Assert.GreaterOrEqual(gunRange, WeatherSystem.RangedMinRange(d));
            Assert.Less(bladeRange, WeatherSystem.RangedMinRange(d));
            Assert.AreEqual(gunRange, UnitStats.Of(s, d, gun0).range, "off");
            Assert.AreEqual(5000, WeatherSystem.TowerRange(s, 5000), "off");
            s.Tick = w.startTick + 1;
            int foggy = (int)((long)gunRange * (100 + w.rangedRangePercent) / 100);
            Assert.Less(foggy, gunRange);
            Assert.AreEqual(foggy, UnitStats.Of(s, d, gun0).range);
            Assert.AreEqual(foggy, UnitStats.Of(s, d, gun1).range, "both towns alike");
            Assert.AreEqual(bladeRange, UnitStats.Of(s, d, blade).range, "melee is untouched");
            Assert.AreEqual(d.units[gun0.Def].speed, UnitStats.Of(s, d, gun0).speed, "fog leaves speed alone");
            Assert.AreEqual(5000L * (100 + w.rangedRangePercent) / 100, WeatherSystem.TowerRange(s, 5000));
            s.Tick = w.startTick + w.onTicks + 1;
            Assert.AreEqual(gunRange, UnitStats.Of(s, d, gun0).range, "off again");
        }

        [Test]
        public void ATowerInFogCannotShootWhatItCouldInClearAir()
        {
            var d = TestWorld.LoadDefs();
            var w = Def(d, "fog");
            var m = Small(d, "fog");
            var s = m.State;
            TestWorld.NoHeroes(m);
            var c = Centre(m);
            var tower = TestWorld.CompleteBuilding(m, 0, "watchtower", c.X, c.Y);
            var def = d.buildings[tower.Def];
            // 4.5 tiles from the tower's edge: inside its plain range, outside its range in fog.
            var foe = TestWorld.SpawnUnit(m, 1, "deputy", new TilePos(c.X + def.width + 4, c.Y));
            Assert.Less(4500, def.towerRange);
            Assert.Greater(4500, def.towerRange * (100 + w.rangedRangePercent) / 100);
            Assert.AreEqual(s.Units.IndexOf(foe), CombatSystem.TowerTarget(s, d, tower), "clear air: in range");
            s.Tick = w.startTick + 1;
            Assert.AreEqual(-1, CombatSystem.TowerTarget(s, d, tower), "fog: out of range");
            s.Tick = w.startTick + w.onTicks + 1;
            Assert.AreEqual(s.Units.IndexOf(foe), CombatSystem.TowerTarget(s, d, tower), "the fog lifted");
        }

        [Test]
        public void HeatAndSnowSlowTheBuilderAndTheHaulersOnlyWhileOn()
        {
            var d = TestWorld.LoadDefs();
            var w = Def(d, "snowfall");
            Assert.Less(w.workSpeedPercent, 0);
            var s = Small(d, "snowfall").State;
            Assert.AreEqual(1, WeatherSystem.WorkSteps(s), "off: every tick is a tick of work");
            Assert.AreEqual(250, WeatherSystem.WorkSpeed(s, 250));
            int steps = 0;
            for (int t = 0; t < w.onTicks; t++) { s.Tick = w.startTick + t; steps += WeatherSystem.WorkSteps(s); Assert.That(WeatherSystem.WorkSteps(s), Is.InRange(0, 1)); }
            Assert.AreEqual(w.onTicks * (100 + w.workSpeedPercent) / 100, steps, "the work done over a whole spell is the percent of its ticks");
            Assert.AreEqual(250 * (100 + w.workSpeedPercent) / 100, WeatherSystem.WorkSpeed(s, 250));
            s.Tick = w.startTick + w.onTicks;
            Assert.AreEqual(1, WeatherSystem.WorkSteps(s), "off again");
            Assert.Less(Def(d, "heat").workSpeedPercent, 0, "heat slows work too");
        }

        [Test]
        public void AHouseTakesLongerToBuildInWorkSlowingWeather()
        {
            int TicksToBuild(string weather)
            {
                var d = TestWorld.LoadDefs();
                AlwaysOn(d, "sweat").workSpeedPercent = -50;
                var m = Small(d, weather);
                int before = m.State.Buildings.Count;
                m.Enqueue(new PlaceBuilding { Player = 0, Def = TestWorld.Def(m, "house"), Origin = TestWorld.Spot(m, 0, Terrain.Grass) });
                m.Tick();
                var house = m.State.Buildings[before];
                int ticks = 1;
                while (!house.Complete && ticks < 5000) { m.Tick(); ticks++; }
                Assert.IsTrue(house.Complete);
                Assert.AreEqual(TownTech.MaxHp(m.State, d, house), house.Hp, "it finishes at full health");
                return ticks;
            }
            int clear = TicksToBuild(null), slow = TicksToBuild("sweat");
            Assert.Greater(slow, clear * 18 / 10, "half pace takes about twice as long: " + clear + " then " + slow);
            Assert.Less(slow, clear * 22 / 10);
        }

        [Test]
        public void WindSpoilsShotsOfGunsAndTowersButNotBlades()
        {
            var d = TestWorld.LoadDefs();
            var w = Def(d, "twister");
            Assert.Less(w.rangedDamagePercent, 0);
            var m = Small(d, "twister");
            var s = m.State;
            var gun = d.units[DefIndex.Unit(d, "gunslinger")];
            var blade = d.units[DefIndex.Unit(d, "deputy")];
            Assert.AreEqual(100, WeatherSystem.RangedDamage(s, d, gun, 100), "off");
            Assert.AreEqual(100, WeatherSystem.TowerDamage(s, 100), "off");
            s.Tick = w.startTick + 1;
            Assert.AreEqual(100 + w.rangedDamagePercent, WeatherSystem.RangedDamage(s, d, gun, 100));
            Assert.AreEqual(100, WeatherSystem.RangedDamage(s, d, blade, 100), "melee is untouched");
            Assert.AreEqual(100 + w.rangedDamagePercent, WeatherSystem.TowerDamage(s, 100));
            s.Tick = w.startTick + w.onTicks + 1;
            Assert.AreEqual(100, WeatherSystem.RangedDamage(s, d, gun, 100), "off again");
        }

        [Test]
        public void AGunslingerHitsSofterInTheWind()
        {
            int HpLeft(string weather)
            {
                var d = TestWorld.LoadDefs();
                AlwaysOn(d, "gale").rangedDamagePercent = -50;
                var m = Small(d, weather);
                TestWorld.NoHeroes(m);
                var c = Centre(m);
                var gun = TestWorld.SpawnUnit(m, 0, "gunslinger", c);
                var foe = TestWorld.SpawnUnit(m, 1, "deputy", new TilePos(c.X + 2, c.Y));
                foe.Damage = 0; // it only soaks
                m.Tick(); m.Tick();
                Assert.Less(foe.Hp, foe.MaxHp, "the gunslinger shot");
                return foe.MaxHp - foe.Hp;
            }
            int clear = HpLeft(null), gale = HpLeft("gale");
            Assert.AreEqual(clear / 2, gale);
        }

        [Test]
        public void EachGustDrawsItsDirectionAndPushesBothTownsFightersInTheOpenButNobodyInTown()
        {
            var d = TestWorld.LoadDefs();
            var w = Def(d, "twister");
            var m = Small(d, "twister");
            var s = m.State;
            Assert.AreEqual(-1, s.Storm.WindDir);
            var c = Centre(m);
            Assert.IsFalse(Defence.InZone(s, d, 0, Geo.TileCenter(c)) || Defence.InZone(s, d, 1, Geo.TileCenter(c)), "the centre is open country");
            var a = TestWorld.SpawnUnit(m, 0, "deputy", c);
            var b = TestWorld.SpawnUnit(m, 1, "deputy", c);
            var home = TestWorld.SpawnUnit(m, 0, "deputy", new TilePos(s.Map.TownHalls[0].X - 2, s.Map.TownHalls[0].Y));
            var at = a.Pos; var homeAt = home.Pos;
            WeatherSystem.Blow(s, d, a);
            Assert.AreEqual(at.X, a.Pos.X, "no wind before the first gust");

            uint rng = s.Rng.State;
            s.Tick = w.startTick - 1;
            m.Tick(); // the gust begins
            Assert.IsTrue(WeatherSystem.Active(s));
            Assert.AreEqual(1, s.Storm.Gusts);
            Assert.That(s.Storm.WindDir, Is.InRange(0, 7));
            Assert.AreNotEqual(rng, s.Rng.State, "the direction came off the match's own generator");

            s.Storm.WindDir = 0; // due east, so the sum below is plain
            a.Pos = at; b.Pos = at; home.Pos = homeAt;
            WeatherSystem.Blow(s, d, a); WeatherSystem.Blow(s, d, b); WeatherSystem.Blow(s, d, home);
            Assert.AreEqual(at.X + w.windPush, a.Pos.X);
            Assert.AreEqual(at.Y, a.Pos.Y);
            Assert.AreEqual(a.Pos.X, b.Pos.X, "both towns' fighters are pushed alike");
            Assert.AreEqual(homeAt.X, home.Pos.X, "a fighter inside a town's zone stands firm");
            s.Storm.WindDir = 3; // north-west: both axes
            a.Pos = at;
            WeatherSystem.Blow(s, d, a);
            Assert.AreEqual(at.X - w.windPush * 707 / 1000, a.Pos.X);
            Assert.AreEqual(at.Y + w.windPush * 707 / 1000, a.Pos.Y);

            s.Tick = w.startTick + w.onTicks + 1;
            a.Pos = at;
            WeatherSystem.Blow(s, d, a);
            Assert.AreEqual(at.X, a.Pos.X, "no push between gusts");
        }

        [Test]
        public void TheWindNeverCarriesAFighterOntoABuildingOrOffTheMap()
        {
            var d = TestWorld.LoadDefs();
            var gale = AlwaysOn(d, "gale");
            gale.windPush = 60;
            var m = Small(d, "gale");
            var s = m.State;
            TestWorld.NoHeroes(m);
            var c = Centre(m);
            var wall = TestWorld.CompleteBuilding(m, 1, "watchtower", c.X + 1, c.Y);
            var u = TestWorld.SpawnUnit(m, 0, "deputy", c);
            s.Storm.WindDir = 0;
            for (int i = 0; i < 200; i++) WeatherSystem.Blow(s, d, u);
            Assert.AreEqual(c.X, u.Pos.X / Geo.Tile, "it stops at the tile before the building");
            Assert.AreEqual(0, s.Occupancy.BuildingAt(new TilePos(u.Pos.X / Geo.Tile, u.Pos.Y / Geo.Tile)));
            Assert.IsNotNull(wall);
            // To the map's edge and no further (rows well clear of both towns).
            s.Storm.WindDir = 6; // north
            var edge = TestWorld.SpawnUnit(m, 0, "deputy", new TilePos(c.X - 3, 1));
            if (!Defence.InZone(s, d, 0, edge.Pos) && !Defence.InZone(s, d, 1, edge.Pos))
            {
                for (int i = 0; i < 200; i++) WeatherSystem.Blow(s, d, edge);
                Assert.GreaterOrEqual(edge.Pos.Y, 0);
                Assert.IsTrue(s.Map.InBounds(edge.Pos.X / Geo.Tile, edge.Pos.Y / Geo.Tile));
            }
        }

        [Test]
        public void LightningStrikesFightersOfBothTownsOnlyWhileTheStormIsOn()
        {
            var d = TestWorld.LoadDefs();
            var spark = new WeatherDef { id = "spark", name = "Spark", blurb = "", startTick = 20, onTicks = 10, offTicks = 1000, lightningEveryTicks = 5, lightningDamage = 10, lightningRadius = 1000000 };
            d.weather.weather.Add(spark);
            var m = Small(d, "spark");
            var s = m.State;
            var a = TestWorld.SpawnUnit(m, 0, "deputy", Centre(m));
            var b = TestWorld.SpawnUnit(m, 1, "deputy", new TilePos(Centre(m).X + 8, Centre(m).Y + 8));
            a.Damage = b.Damage = 0;
            uint rng = s.Rng.State;
            for (int i = 0; i < 20; i++) m.Tick();
            Assert.AreEqual(0, s.Storm.Total, "no strike before the storm");
            Assert.AreEqual(rng, s.Rng.State, "and nothing drawn");
            Assert.AreEqual(a.MaxHp, a.Hp);
            for (int i = 0; i < 10; i++) m.Tick();
            Assert.AreEqual(2, s.Storm.Total, "one strike every five ticks of a ten-tick storm");
            Assert.AreNotEqual(rng, s.Rng.State, "the strikes came off the match's own generator");
            Assert.AreEqual(a.MaxHp - 20, a.Hp);
            Assert.AreEqual(b.MaxHp - 20, b.Hp, "both towns' fighters are struck alike");
            var e = s.Storm.Events[0];
            Assert.AreEqual(24, e.Tick);
            Assert.IsTrue(s.Map.InBounds(e.X / Geo.Tile, e.Y / Geo.Tile), "the strike fell on the map");
            Assert.GreaterOrEqual(e.Units, 2);
            for (int i = 0; i < 100; i++) m.Tick();
            Assert.AreEqual(2, s.Storm.Total, "none after it passed");
        }

        [Test]
        public void LightningFallsNearTheFightersNotJustAnywhere()
        {
            var d = TestWorld.LoadDefs();
            var w = AlwaysOn(d, "spark");
            w.lightningEveryTicks = 1; w.lightningDamage = 1; w.lightningRadius = 500;
            var m = Small(d, "spark");
            var s = m.State;
            TestWorld.NoHeroes(m);
            var u = TestWorld.SpawnUnit(m, 0, "deputy", Centre(m));
            u.Damage = 0;
            var at = u.Pos;
            m.Tick();
            var e = s.Storm.Events[0];
            int scatter = d.weather.lightningScatterTiles;
            Assert.LessOrEqual(System.Math.Abs(e.X / Geo.Tile - at.X / Geo.Tile), scatter);
            Assert.LessOrEqual(System.Math.Abs(e.Y / Geo.Tile - at.Y / Geo.Tile), scatter);
        }

        [Test]
        public void LightningCanNeverDestroyATownHallOrKillAHero()
        {
            var d = TestWorld.LoadDefs();
            var doom = AlwaysOn(d, "doom");
            doom.lightningEveryTicks = 1; doom.lightningDamage = 1000000; doom.lightningBuildingDamage = 1000000; doom.lightningRadius = 10000000;
            var m = Small(d, "doom");
            var s = m.State;
            int hallDef = DefIndex.Building(d, Placement.TownHallId);
            int buildings = s.Buildings.Count, heroes = s.Units.Count(u => u.IsHero);
            Assert.Greater(heroes, 0);
            var a = TestWorld.SpawnUnit(m, 0, "deputy", Centre(m));
            var b = TestWorld.SpawnUnit(m, 1, "deputy", Centre(m));
            for (int i = 0; i < 300; i++) m.Tick();
            Assert.AreEqual(300, s.Storm.Total);
            Assert.AreEqual(Winner.None, s.Winner, "nobody lost to the weather");
            Assert.AreEqual(buildings, s.Buildings.Count, "no building fell");
            int floor = WeatherSystem.BuildingFloorPercent(d);
            foreach (var hall in s.Buildings.Where(x => x.Def == hallDef))
                Assert.AreEqual(TownTech.MaxHp(s, d, hall) * floor / 100, hall.Hp, "the hall stops at the floor");
            foreach (var x in s.Buildings) Assert.Greater(x.Hp, 0);
            Assert.AreEqual(heroes, s.Units.Count(u => u.IsHero), "every hero lives");
            foreach (var u in s.Units.Where(u => u.IsHero)) Assert.GreaterOrEqual(u.Hp, 1);
            Assert.IsFalse(s.Units.Contains(a) || s.Units.Contains(b), "fighters of both towns died in it");
            Assert.IsEmpty(Snapshot.Check(s, d));
        }

        [Test]
        public void TheLogAnnouncesTheWeatherEveryGustAndEveryStrike()
        {
            var d = TestWorld.LoadDefs();
            var w = new WeatherDef { id = "tempest", name = "Tempest", blurb = "", startTick = 5, onTicks = 20, offTicks = 1000, lightningEveryTicks = 10, lightningDamage = 5, lightningRadius = 1500, windPush = 10 };
            d.weather.weather.Add(w);
            var session = new MatchSession(MapLayout.ThreeLanes, 3, 1, 0, d, weather: "tempest", oldGame: true);
            var lines = new System.Collections.Generic.List<string>();
            var log = new MatchLog(session, lines.Add);
            for (int i = 0; i < 40; i++) session.Step();
            log.Detach();
            Assert.AreEqual(1, lines.Count(l => l.Contains("\"e\":\"weather_on\"") && l.Contains("tempest")));
            Assert.AreEqual(1, lines.Count(l => l.Contains("\"e\":\"weather_off\"")));
            Assert.AreEqual(1, lines.Count(l => l.Contains("\"e\":\"gust\"")));
            Assert.AreEqual(2, lines.Count(l => l.Contains("\"e\":\"lightning\"")), string.Join("\n", lines));
            StringAssert.Contains("\"radius\":1500", lines.First(l => l.Contains("\"e\":\"lightning\"")));
        }

        [Test]
        public void EveryNewWeatherPlaysTheSameTwiceFromOneSeed()
        {
            foreach (string id in NewWeathers)
            {
                var w = Def(TestWorld.LoadDefs(), id);
                int ticks = w.startTick + w.onTicks + 100;
                var one = new MatchSession(MapLayout.ThreeLanes, 11, 1, 0, TestWorld.LoadDefs(), weather: id, oldGame: true) { BotPlaysHuman = true };
                var two = new MatchSession(MapLayout.ThreeLanes, 11, 1, 0, TestWorld.LoadDefs(), weather: id, oldGame: true) { BotPlaysHuman = true };
                var clear = new MatchSession(MapLayout.ThreeLanes, 11, 1, 0, TestWorld.LoadDefs(), oldGame: true) { BotPlaysHuman = true };
                Run(one, w.startTick); Run(clear, w.startTick);
                // Until it first comes on, the weather has changed nothing a player could see.
                Assert.AreEqual(clear.Match.State.Units.Sum(u => (long)u.Pos.X * 31 + u.Pos.Y + u.Hp), one.Match.State.Units.Sum(u => (long)u.Pos.X * 31 + u.Pos.Y + u.Hp), id + " before it starts");
                Assert.AreEqual(clear.Match.State.Players[0].Gold, one.Match.State.Players[0].Gold, id);
                Run(one, ticks - w.startTick); Run(two, ticks);
                Assert.AreEqual(one.Match.Checksum(), two.Match.Checksum(), id);
                Assert.IsEmpty(Snapshot.Check(one.Match.State, one.Match.Defs), id);
            }
        }

        [Test]
        public void AStormSavedMidSpellLoadsToTheSameMatch()
        {
            foreach (string id in new[] { "thunder", "twister" })
            {
                var w = Def(TestWorld.LoadDefs(), id);
                var live = new MatchSession(MapLayout.ThreeLanes, 5, 1, 0, TestWorld.LoadDefs(), weather: id, oldGame: true) { BotPlaysHuman = true };
                Run(live, w.startTick + w.onTicks / 2);
                var st = live.Match.State;
                Assert.IsTrue(WeatherSystem.Active(st), id);
                if (id == "thunder") Assert.Greater(st.Storm.Total, 0, "strikes so far");
                else Assert.That(st.Storm.WindDir, Is.InRange(0, 7));
                var loaded = SaveFile.Load(SaveFile.Parse(SaveFile.From(live).Write()), TestWorld.LoadDefs(), out string error);
                Assert.IsNull(error, error);
                Assert.AreEqual(st.Storm.WindDir, loaded.Match.State.Storm.WindDir, id);
                Assert.AreEqual(st.Storm.Gusts, loaded.Match.State.Storm.Gusts, id);
                Assert.AreEqual(st.Storm.Total, loaded.Match.State.Storm.Total, id);
                Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum(), id);
                loaded.BotPlaysHuman = true;
                Run(live, 400); Run(loaded, 400);
                Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum(), id + " after playing on");
            }
        }

        [Test]
        public void TheEffectsLineNamesEveryNumberOfEveryWeather()
        {
            var d = TestWorld.LoadDefs();
            Assert.AreEqual("no effect", WeatherSystem.Effects(Def(d, "clear"), d));
            foreach (var w in d.weather.weather)
            {
                string text = WeatherSystem.Effects(w, d);
                foreach (int percent in new[] { w.fighterHpPercent, w.buildingHpPercent, w.heroXpPercent, w.moveSpeedPercent, w.rangedRangePercent, w.rangedDamagePercent, w.workSpeedPercent })
                    if (percent != 0) StringAssert.Contains((percent > 0 ? "+" : "") + percent + "%", text, w.id);
                if (w.lightningEveryTicks > 0)
                {
                    StringAssert.Contains("lightning every " + w.lightningEveryTicks / WeatherSystem.TicksPerSecond, text, w.id);
                    StringAssert.Contains(w.lightningDamage + " damage", text, w.id);
                    StringAssert.Contains(w.lightningBuildingDamage + " to buildings", text, w.id);
                    StringAssert.Contains("never below " + WeatherSystem.BuildingFloorPercent(d) + "%", text, w.id);
                }
                if (w.windPush > 0) StringAssert.Contains("gusts push", text, w.id);
            }
            StringAssert.Contains("0.2 tiles a second", WeatherSystem.Effects(new WeatherDef { windPush = 20 }, d));
            StringAssert.Contains("fighters and heroes -20% speed; builder and haulers -20% pace", WeatherSystem.Effects(new WeatherDef { moveSpeedPercent = -20, workSpeedPercent = -20 }, d));
        }

        [Test]
        public void ASkirmishStartsOnTheMapsOwnWeatherUntilThePlayerPicksOneForThatMap()
        {
            var d = TestWorld.LoadDefs();
            Assert.AreEqual("", MapCatalog.DefaultWeather(MapLayout.Badlands));
            Assert.AreEqual("", MapCatalog.DefaultWeather(MapLayout.ThreeLanes));
            Assert.AreEqual("heat", MapCatalog.DefaultWeather(MapLayout.BitterFlats));
            foreach (var layout in MapCatalog.Menu)
            {
                string id = MapCatalog.DefaultWeather(layout);
                Assert.IsTrue(id == "" || MapCatalog.Offered(d, id), layout + " names a weather the defs do not offer: " + id);
            }
            // Nothing picked: the map's own.
            Assert.AreEqual("heat", MapCatalog.StartWeather(d, MapLayout.BitterFlats, "", ""));
            Assert.AreEqual("", MapCatalog.StartWeather(d, MapLayout.Badlands, "", ""));
            // Picked for this map: the pick, Clear included.
            Assert.AreEqual("fog", MapCatalog.StartWeather(d, MapLayout.BitterFlats, "fog", "BitterFlats"));
            Assert.AreEqual("", MapCatalog.StartWeather(d, MapLayout.BitterFlats, "", "BitterFlats"), "Clear stays available on a map with weather");
            Assert.AreEqual("fog", MapCatalog.StartWeather(d, MapLayout.Badlands, "fog", "Badlands"));
            // Picked for another map: this map's own again.
            Assert.AreEqual("heat", MapCatalog.StartWeather(d, MapLayout.BitterFlats, "fog", "Badlands"));
            Assert.AreEqual("", MapCatalog.StartWeather(d, MapLayout.Badlands, "fog", "BitterFlats"));
            // A weather today's defs do not offer is clear.
            Assert.AreEqual("", MapCatalog.StartWeather(d, MapLayout.Badlands, "sleet", "Badlands"));
            Assert.AreEqual("", MapCatalog.StartWeather(d, MapLayout.Badlands, "clear", "Badlands"));
            d.weather = null;
            Assert.AreEqual("", MapCatalog.StartWeather(d, MapLayout.BitterFlats, "", ""));
        }
    }
}
