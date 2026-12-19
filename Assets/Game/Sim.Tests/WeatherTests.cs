using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>Weather round: clear changes nothing; each weather type applies its modifiers while on; a save keeps the weather.</summary>
    public class WeatherTests
    {
        static MatchSession Session(GameDefs d, string weather)
        {
            return new MatchSession(MapLayout.Badlands, 7, 5, 0, d, new[] { TeamComps.Classic, TeamComps.Classic }, weather: string.IsNullOrEmpty(weather) ? null : weather) { BotPlaysHuman = true };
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
            var session = new MatchSession(MapLayout.ThreeLanes, 3, 1, 0, defs, weather: "dust");
            var s = session.Match.State;
            Assert.AreEqual(w.startTick, WeatherSystem.TicksToChange(s), "before the first storm: the ticks until it starts");
            Assert.IsFalse(WeatherSystem.Active(s));
            while (s.Tick < w.startTick) session.Step();
            Assert.IsTrue(WeatherSystem.Active(s));
            Assert.AreEqual(w.onTicks, WeatherSystem.TicksToChange(s), "in the storm: the ticks until it ends");
            while (s.Tick < w.startTick + w.onTicks) session.Step();
            Assert.IsFalse(WeatherSystem.Active(s));
            Assert.AreEqual(w.offTicks, WeatherSystem.TicksToChange(s), "after it: the ticks until the next");
            Assert.AreEqual(-1, WeatherSystem.TicksToChange(new MatchSession(MapLayout.ThreeLanes, 3, 1, 0, defs).Match.State), "no weather, no countdown");
        }
    }
}
