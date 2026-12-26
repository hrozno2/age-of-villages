using System;
using System.Text;
using System.Threading.Tasks;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>
    /// The final battle's balance batch: whole battles with a bot in every seat, over seeds and over who marches with
    /// the player (all sworn, all taken, mixed, nobody but volunteers). One line per battle and a table. Run with
    /// Tools/balance-siege.sh; SIEGE_SEEDS, SIEGE_FROM, SIEGE_THREADS, SIEGE_KINDS (sworn,taken,mixed,alone), SIEGE_SET
    /// (as BAL_SET: defs changes to try).
    /// </summary>
    public class FinalBattleBatch
    {
        const int City = BlackSpire.City, LongestTicks = 36000;
        static readonly string[] Rivals = { "saints", "compact", "kin" };

        sealed class Result
        {
            public string Kind;
            public int Seed, Tick, TownsLost, FirstLost = -1, FirstLane = -1, Broken, CityHall, PlayerHall, AllyDeaths, CityDeaths;
            public Winner Winner;
            public bool Sundown;
        }

        static string Env(string name, string fallback) { var v = Environment.GetEnvironmentVariable(name); return string.IsNullOrEmpty(v) ? fallback : v; }

        static MatchSession Battle(string kind, int seed, string set)
        {
            var d = TestWorld.LoadDefs();
            if (set != null) BalanceHarness.Override(d, set);
            var sworn = kind == "sworn" ? new[] { true, true, true } : kind == "mixed" ? new[] { true, false, false } : new[] { false, false, false };
            var plan = SiegeTowns.Plan(d, "dominion", new MatchBonus { StartGold = 700, FirstWavePercent = 15 }, kind == "alone" ? null : Rivals, sworn, "elder",
                new MatchBonus { StartGold = 500, FirstWavePercent = 30 }); // what a late campaign brings to either side
            return new MatchSession(MapLayout.BlackSpire, seed, d.siege.teamSize, 0, d, bonuses: plan.Bonuses, factions: plan.Factions,
                botLevel: string.IsNullOrEmpty(d.siege.cityBotLevel) ? null : d.siege.cityBotLevel, races: plan.Races, weather: string.IsNullOrEmpty(d.siege.weather) ? null : d.siege.weather, houseRules: Stream.Id) { BotPlaysHuman = true };
        }

        static Result Play(string kind, int seed, string set)
        {
            var a = Battle(kind, seed, set);
            var s = a.Match.State; var d = a.Match.Defs;
            var r = new Result { Kind = kind, Seed = seed };
            while (s.Winner == Winner.None && s.Tick < LongestTicks)
            {
                a.Step();
                if (r.FirstLane < 0 && s.Tick % 20 == 0 && Siege.Broken(s, d, City) > 0) r.FirstLane = s.Tick;
            }
            r.Winner = s.Winner; r.Tick = s.Tick; r.Sundown = s.Lane.Sundown; r.Broken = Siege.Broken(s, d, City);
            for (int p = 0; p < s.Players.Length; p++)
            {
                if (p == City || !SeatSystem.IsOut(s, p)) continue;
                r.TownsLost++;
                if (r.FirstLost < 0 || s.Seats.OutAt[p] < r.FirstLost) r.FirstLost = s.Seats.OutAt[p];
            }
            int hall = DefIndex.Building(d, Placement.TownHallId);
            foreach (var b in s.Buildings) if (b.Def == hall) { if (b.Owner == City) r.CityHall = b.Hp; else if (b.Owner == 0) r.PlayerHall = b.Hp; }
            foreach (var h in s.Heroes) if (h.Owner == City) r.CityDeaths += KillCredit.Deaths(s, h); else r.AllyDeaths += KillCredit.Deaths(s, h);
            return r;
        }

        static string Clock(int ticks) { return ticks < 0 ? "-" : ticks / 600 + ":" + (ticks / 10 % 60).ToString("00"); }

        [Test] public void EveryBuildingOfTheTownsStands()
        {
            foreach (var kind in new[] { "sworn", "taken" })
            {
                var m = Battle(kind, 1, null).Match;
                var s = m.State; var d = m.Defs;
                Assert.IsTrue(Stream.On(s));
                int Stand(int p, string id) { return s.Buildings.FindAll(b => b.Owner == p && b.Complete && d.buildings[b.Def].id == id).Count; }
                foreach (var b in d.siege.city.buildings) Assert.GreaterOrEqual(Stand(City, b.id), b.count, "the city's " + b.id);
                for (int n = 0; n < Rivals.Length; n++)
                {
                    var nation = d.siege.Nation(Rivals[n]);
                    var town = kind == "sworn" ? nation.sworn : nation.taken;
                    if (town.buildings != null) foreach (var b in town.buildings) Assert.GreaterOrEqual(Stand(City + 1 + n, b.id), b.count, Rivals[n] + " " + kind + " " + b.id);
                }
                Assert.Greater(s.HouseRules.Posts.FindAll(p => s.Buildings.Find(b => b.Id == p.Building).Owner == City).Count, 4, "the city's soldier buildings send soldiers");
            }
        }

        [Test] public void TheCityHasItsSpellEarlyAndItsGhostsLater()
        {
            var m = Battle("sworn", 1, "siege.standWaitTicks=900;siege.standSoldiersTicks=1200").Match;
            var s = m.State; var d = m.Defs;
            m.Tick();
            Assert.IsFalse(StreamLastStand.Side(s, City).Buff, "no ghosts at the start");
            Assert.IsFalse(StreamLastStand.CanBuy(s, d, City), "and it cannot buy them sooner");
            Assert.IsFalse(StreamLastStand.Open(s, d, 0), "the allies wait for Death March");
            Assert.IsFalse(StreamLastStand.CanCast(s, d, City), "one wait before the first spell");
            for (int i = 0; i < 900; i++) m.Tick();
            Assert.IsTrue(StreamLastStand.CanCast(s, d, City));
            int gold = s.Players[City].Gold;
            m.Enqueue(new CastLastStand { Player = City, Lane = 0 });
            m.Tick();
            Assert.GreaterOrEqual(s.Players[City].Gold, gold, "it pays nothing");
            Assert.Greater(StreamLastStand.Side(s, City).Wait, 890);
            Assert.IsFalse(StreamLastStand.Side(s, City).Buff);
            while (s.Tick < 1202) m.Tick();
            Assert.IsTrue(StreamLastStand.Side(s, City).Buff, "the ghosts come later");
            m.Enqueue(new BuyLastStand { Player = 0 });
            m.Tick();
            Assert.IsFalse(StreamLastStand.Side(s, 0).Buff);
        }

        [Test, Category("Slow")] public void TheFinalBattleCanBeWonAndLost()
        {
            bool won = false, lost = false;
            foreach (var kind in new[] { "sworn", "alone", "mixed" })
                for (int seed = 1; seed <= 3 && !(won && lost); seed++)
                {
                    var r = Play(kind, seed, null);
                    TestContext.Out.WriteLine("t32 hard " + kind + " " + seed + " " + r.Winner + " " + r.Tick + " towns lost " + r.TownsLost + " city hall " + r.CityHall);
                    Assert.AreNotEqual(Winner.None, r.Winner);
                    if (r.Winner == Winner.Player0) won = true; else lost = true;
                }
            Assert.IsTrue(won && lost, "won " + won + ", lost " + lost);
        }

        [Test, Explicit("long: run with Tools/balance-siege.sh")]
        public void SiegeBatch()
        {
            // Several settings in one go: SIEGE_SET="a=1;b=2|a=3" plays the whole batch for each.
            foreach (var set in Env("SIEGE_SET", "").Split('|')) Batch(set.Length == 0 ? null : set);
        }

        static void Batch(string set)
        {
            int seeds = int.Parse(Env("SIEGE_SEEDS", "4")), from = int.Parse(Env("SIEGE_FROM", "1")), threads = int.Parse(Env("SIEGE_THREADS", "2"));
            var kinds = Env("SIEGE_KINDS", "sworn,taken,mixed,alone").Split(',');
            var all = new Result[kinds.Length * seeds];
            Parallel.For(0, all.Length, new ParallelOptions { MaxDegreeOfParallelism = threads }, i => all[i] = Play(kinds[i / seeds], from + i % seeds, set));
            var sb = new StringBuilder("## Siege batch" + (set == null ? "" : " with " + set) + "\n");
            for (int k = 0; k < kinds.Length; k++)
            {
                int won = 0, ticks = 0, lost = 0, low = int.MaxValue, high = 0;
                for (int i = 0; i < seeds; i++)
                {
                    var r = all[k * seeds + i];
                    if (r.Winner == Winner.Player0) won++;
                    ticks += r.Tick; lost += r.TownsLost; low = Math.Min(low, r.Tick); high = Math.Max(high, r.Tick);
                }
                sb.Append(kinds[k] + ": allies win " + won + "/" + seeds + ", length " + Clock(low) + " to " + Clock(high) + " (mean " + Clock(ticks / seeds) + "), towns lost " + (lost / (float)seeds).ToString("0.0") + " a battle\n");
            }
            foreach (var r in all)
                sb.Append("  " + r.Kind + " seed " + r.Seed + ": " + r.Winner + (r.Sundown ? " at sundown" : "") + " " + Clock(r.Tick) + ", first city lane " + Clock(r.FirstLane) + ", lanes broken " + r.Broken
                    + ", towns lost " + r.TownsLost + " (first " + Clock(r.FirstLost) + "), city hall " + r.CityHall + ", player hall " + r.PlayerHall + ", hero deaths allies " + r.AllyDeaths + " city " + r.CityDeaths + "\n");
            sb.Append("## End");
            TestContext.Out.WriteLine(sb.ToString());
        }
    }
}
