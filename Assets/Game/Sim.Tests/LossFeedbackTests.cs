using System.Collections.Generic;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Loss-feedback round: the feast (food for the heroes, Badlands) and the per-side facts the end screen's summary reads.
    public class LossFeedbackTests
    {
        static Match Calm()
        {
            var defs = TestWorld.LoadDefs();
            defs.rules.waveIntervalTicks = 1000000;
            defs.rules.foodPerPersonPerMinute = 0;
            defs.rules.growthThreshold = 1000000000;
            var m = TestWorld.NewMatch(defs, MapLayout.Badlands, 5);
            TestWorld.NoHeroes(m);
            return m;
        }

        [Test]
        public void AFeastCostsFoodIsRefusedWithoutItAndWaitsItsCooldown()
        {
            var m = Calm();
            var d = m.Defs;
            var h = d.econ.helps;
            var side = EconSystem.Side(m.State, 0);
            TestWorld.Give(m, 0, h.feastFood - 1, 0, 0);
            ulong before = m.Checksum();
            Assert.AreEqual(EconResult.CannotAfford, EconSystem.CheckFeast(m.State, d, 0));
            m.Enqueue(new Feast { Player = 0 });
            m.Tick();
            Assert.AreEqual(0, side.Feasts, "no feast without the food");
            Assert.AreEqual((h.feastFood - 1) * 1000, m.State.Players[0].Food);

            TestWorld.Give(m, 0, h.feastFood, 0, 0);
            m.Enqueue(new Feast { Player = 0 });
            m.Tick();
            Assert.AreEqual(1, side.Feasts);
            Assert.AreEqual(0, m.State.Players[0].Food, "the feast eats its food");
            Assert.IsTrue(EconSystem.Feasting(m.State, d, 0));
            Assert.IsFalse(EconSystem.Feasting(m.State, d, 1), "only the side that feasts");
            Assert.AreEqual(EconResult.Active, EconSystem.CheckFeast(m.State, d, 0));
            TestWorld.Give(m, 0, h.feastFood, 0, 0);
            m.Enqueue(new Feast { Player = 0 });
            m.Tick();
            Assert.AreEqual(1, side.Feasts, "no second feast while one runs");
            TestWorld.Run(m, h.feastTicks);
            Assert.IsFalse(EconSystem.Feasting(m.State, d, 0), "the feast ends");
            Assert.AreEqual(EconResult.Cooldown, EconSystem.CheckFeast(m.State, d, 0));
            TestWorld.Run(m, h.feastCooldownTicks - h.feastTicks);
            Assert.AreEqual(EconResult.Ok, EconSystem.CheckFeast(m.State, d, 0), "ready again feastCooldownTicks after the last began");
            Assert.AreNotEqual(before, m.Checksum());
        }

        [Test]
        public void WhileItLastsTheHeroesHitHarderAndHealFasterAndTheDeadComeBackSooner()
        {
            var m = Calm();
            var d = m.Defs;
            var h = d.econ.helps;
            var s = m.State;
            foreach (var x in s.Heroes) x.RespawnTicks = 1000; // direct test write: all dead, back in 1000 ticks
            var mine = Teams.At(s, 0, 0);
            var probe = new Unit { IsHero = true, Owner = 0 };
            int regenBefore = EconSystem.RegenPercent(s, d, mine);
            TestWorld.Give(m, 0, h.feastFood, 0, 0);
            m.Enqueue(new Feast { Player = 0 });
            m.Tick();
            Assert.AreEqual(Teams.At(s, 1, 0).RespawnTicks - 1000 * h.feastRespawnCutPercent / 100, mine.RespawnTicks, "the dead's wait is cut");
            Assert.AreEqual(h.feastDamagePercent, EconSystem.FeastDamagePercent(s, d, probe));
            Assert.AreEqual(0, EconSystem.FeastDamagePercent(s, d, new Unit { IsHero = true, Owner = 1 }));
            Assert.AreEqual(0, EconSystem.FeastDamagePercent(s, d, new Unit { IsHero = false, Owner = 0 }), "heroes only");
            Assert.AreEqual(regenBefore + h.feastRegenPercentPerMinute, EconSystem.RegenPercent(s, d, mine));
            TestWorld.Run(m, h.feastTicks);
            Assert.AreEqual(0, EconSystem.FeastDamagePercent(s, d, probe), "over");
            Assert.AreEqual(regenBefore, EconSystem.RegenPercent(s, d, mine));
        }

        [Test]
        public void TheOldMapsHaveNoFeastAndTheCommandLeavesNoTrace()
        {
            var a = TestWorld.NewMatch(TestWorld.LoadDefs(), MapLayout.ThreeLanes, 1);
            var b = TestWorld.NewMatch(TestWorld.LoadDefs(), MapLayout.ThreeLanes, 1);
            TestWorld.Give(a, 0, 5000, 0, 0); TestWorld.Give(b, 0, 5000, 0, 0);
            Assert.AreEqual(EconResult.Off, EconSystem.CheckFeast(a.State, a.Defs, 0));
            a.Enqueue(new Feast { Player = 0 });
            a.Enqueue(new Feast { Player = 7 });
            for (int i = 0; i < 50; i++) { a.Tick(); b.Tick(); }
            Assert.AreEqual(b.Checksum(), a.Checksum());
            Assert.AreEqual(b.State.Players[0].Food, a.State.Players[0].Food, "no food spent");
        }

        [Test]
        public void AMatchSavedMidFeastLoadsAndGoesOnExactlyAsTheOriginal()
        {
            var defs = TestWorld.LoadDefs();
            var live = new MatchSession(MapLayout.Badlands, 4, 5, 0, defs) { BotPlaysHuman = true };
            for (int i = 0; i < 2000; i++) live.Step();
            var s = live.Match.State;
            s.Players[0].Food = defs.econ.helps.feastFood * 1000; // direct test write
            live.Enqueue(new Feast { Player = 0 });
            for (int i = 0; i < 100; i++) live.Step();
            Assert.Greater(EconSystem.Side(s, 0).FeastTicks, 0, "the feast is on at the save");
            string text = SaveFile.From(live).Write();
            var loaded = SaveFile.Load(SaveFile.Parse(text), TestWorld.LoadDefs(), null, out var error, null);
            Assert.IsNull(error, error);
            Assert.AreEqual(EconSystem.Side(s, 0).FeastTicks, EconSystem.Side(loaded.Match.State, 0).FeastTicks);
            Assert.AreEqual(MatchStats.Of(s, 0).EmptyWaves, MatchStats.Of(loaded.Match.State, 0).EmptyWaves, "the stats come along");
            Assert.AreEqual(MatchStats.Of(s, 1).FirstUnitBuildingTick, MatchStats.Of(loaded.Match.State, 1).FirstUnitBuildingTick);
            for (int i = 0; i < 1200; i++)
            {
                live.Step(); loaded.Step();
                if (i % 100 == 99) Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum(), "diverged by tick " + s.Tick);
            }
            Assert.AreEqual(SaveFile.From(live).Write().Split('\n').Length, SaveFile.From(loaded).Write().Split('\n').Length);
        }

        [Test]
        public void TheBotFeastsOnAFullStoreAndTwoRunsAgree()
        {
            ulong[] sums = new ulong[2];
            int feasts = 0;
            for (int run = 0; run < 2; run++)
            {
                var session = new MatchSession(MapLayout.Splitwater, 2, 5, 0, TestWorld.LoadDefs()) { BotPlaysHuman = true }; // the Badlands are laid out for the core game since 25 December
                var s = session.Match.State;
                while (s.Winner == Winner.None && s.Tick < 15000) session.Step();
                sums[run] = session.Match.Checksum();
                feasts = EconSystem.Side(s, 0).Feasts + EconSystem.Side(s, 1).Feasts;
            }
            Assert.AreEqual(sums[0], sums[1], "deterministic");
            TestContext.Progress.WriteLine("feasts held in 25 minutes: " + feasts);
            Assert.Greater(feasts, 0, "the bots feast at some point");
        }

        [Test]
        public void TheStatsAgreeWithTheMatchLog()
        {
            var defs = TestWorld.LoadDefs();
            var session = new MatchSession(MapLayout.Badlands, 3, 5, 0, defs) { BotPlaysHuman = true };
            var lines = new List<string>();
            new MatchLog(session, lines.Add);
            var s = session.Match.State;
            while (s.Winner == Winner.None && s.Tick < 9000) session.Step();
            int[] deaths = new int[2], firstWave = { -1, -1 }, feasts = new int[2];
            foreach (var l in lines)
            {
                int p = l.Contains("\"p\":1") ? 1 : 0;
                if (l.Contains("\"e\":\"hero_died\"")) deaths[p]++;
                if (l.Contains("\"e\":\"feast\"")) feasts[p]++;
                if (l.Contains("\"e\":\"wave\"") && !l.Contains("\"size\":0,") && firstWave[p] < 0) firstWave[p] = Tick(l);
            }
            for (int p = 0; p < 2; p++)
            {
                var st = MatchStats.Of(s, p);
                Assert.AreEqual(deaths[p], st.HeroDeaths, "p" + p + " hero deaths");
                Assert.AreEqual(firstWave[p], st.FirstSoldiersTick, "p" + p + " first wave with soldiers");
                Assert.AreEqual(feasts[p], EconSystem.Side(s, p).Feasts, "p" + p + " feasts logged");
                Assert.GreaterOrEqual(st.FirstSoldiersTick, st.FirstUnitBuildingTick, "soldiers come from a soldier building");
                if (s.Tick >= MatchStats.TenMinutes) Assert.GreaterOrEqual(st.ItemsAtTen, 0);
            }
        }

        static int Tick(string line)
        {
            int at = line.IndexOf("\"t\":", System.StringComparison.Ordinal) + 4;
            int end = at;
            while (end < line.Length && char.IsDigit(line[end])) end++;
            return int.Parse(line.Substring(at, end - at));
        }

        [Test]
        public void AWaveWithAnEmptyBoardAndAHeroDeathAreCounted()
        {
            var defs = TestWorld.LoadDefs();
            var m = TestWorld.NewMatch(defs, MapLayout.Badlands, 5);
            int wave = m.State.Players[0].WaveCountdown;
            TestWorld.Run(m, wave + 1);
            var st = MatchStats.Of(m.State, 0);
            Assert.AreEqual(1, st.EmptyWaves, "the first wave marched with nobody");
            Assert.AreEqual(-1, st.FirstSoldiersTick);
            var hero = HeroSystem.HeroUnit(m.State, Teams.At(m.State, 0, 0));
            Assert.IsNotNull(hero);
            hero.Hp = 0; // direct test write
            TestWorld.Run(m, 2);
            Assert.AreEqual(1, st.HeroDeaths);
            Assert.AreEqual(0, MatchStats.Of(m.State, 1).HeroDeaths);
        }
    }
}
