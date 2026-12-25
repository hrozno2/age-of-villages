using System.Collections.Generic;
using System.Text;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Integration pass: five-against-five Badlands bot matches (bots buying tech), measured. Each run writes the end
    // tick and reason, lane towers lost per side, hero deaths and the share of ticks each hero spent in each mode to
    // the test output (dotnet test --logger "console;verbosity=detailed"). It asserts only that every match ends.
    public class BadlandsTeamMeasureTests
    {
        const int ThinkInterval = 10;

        public sealed class Report
        {
            public int Tick, Lost0, Lost1, Deaths0, Deaths1;
            public Winner Winner;
            public bool Sundown;
            public int[,] Modes; // [hero, mode] ticks
            public int Camps0, Camps1, Boss0, Boss1, OutlawJungle; // camps cleared, Thunderbirds killed, outlaw jungle share %
            public int[] GroupHome; // ticks in Group inside the own build zone
            public long[,] Income10, IncomeAll; // [player, food/wood/gold] milli-units produced: first ten minutes, whole match
            public int[] Delivered10 = new int[6]; // gathering: milli-units handed in by minute ten, per player * 3 + resource
            public int[] CampsLost = new int[2], DepotsLost = new int[2], CampsBuilt = new int[2]; // camps and Depots destroyed, camps placed
            public string Stock = ""; // wood/gold in stock every three minutes
            public int[] Tier2 = { -1, -1 }, Tier3 = { -1, -1 }; // tick each hall reached tier 2 and 3, -1 never
            public int FocusShare0, FocusShare1; // % of ticks the side's town had the focus its bot aimed for
            public string Focus0, Focus1; // the town focus at the end
            public int Paid0, Paid1, Crafted0, Crafted1; // Hero Shop: gold paid to each town, items crafted
            public int Repeats; // the most times one hero made one request
            public int[] Bought, TripTicks, Trips, PurseEnd; // per hero
            public int OutlawLaneSwaps, OutlawModeSwitches, FocusCommands; // QA fixes I2, I3, I7
            public int TrainRuns, TrainHits, TrainHeroHits, TrainHeroDeaths, TrainCreeps0, TrainCreeps1, TrainSwing; // the railway
            public string Text;
        }

        public static Report Run(int seed, int bot0Seed, int bot1Seed, bool gather = true, GameDefs defs = null)
        {
            return Run(seed, bot0Seed, bot1Seed, TeamComps.Classic, TeamComps.Classic, null, null, gather, defs);
        }

        /// <summary>As Run, with each side's comp pinned and each bot's town focus set (see BotController.Focus).</summary>
        public static Report Run(int seed, int bot0Seed, int bot1Seed, string comp0, string comp1, string focus0, string focus1,
            bool gather = true, GameDefs defs = null)
        {
            var setup = new MatchSetup { OldGame = true, Map = MapGenerator.Create(MapLayout.Badlands, seed), Seed = seed, TeamSize = 5, Comps = new[] { comp0, comp1 } };
            defs = defs ?? TestWorld.LoadDefs();
            if (!gather) defs.gather = null; // the old zone producers, for comparison
            var m = new Match(setup, defs);
            var bots = new[] { new BotController(0, bot0Seed) { Focus = focus0 }, new BotController(1, bot1Seed) { Focus = focus1 } };
            var focusTicks = new int[2];
            int towers0 = Towers(m, 0), towers1 = Towers(m, 1);
            int heroes = m.State.Heroes.Length;
            var r = new Report { Modes = new int[heroes, 10], GroupHome = new int[heroes], Income10 = new long[2, 3], IncomeAll = new long[2, 3] };
            var wasDead = new bool[heroes];
            var buffer = new List<Command>();
            string falls = "";
            int sundown = m.Defs.lane.sundownTicks;
            // The shop's and the train's event lists are bounded: copy each tick's new events out as they come.
            var trainAll = new List<TrainEvent>();
            int trainSeen = 0;
            while (m.State.Winner == Winner.None && m.State.Tick <= sundown + 10)
            {
                if (m.State.Tick % ThinkInterval == 0)
                    foreach (var bot in bots)
                    {
                        buffer.Clear();
                        bot.Think(m, buffer);
                        foreach (var c in buffer) { m.Enqueue(c); if (c is SetHeroFocus) r.FocusCommands++; }
                    }
                var outlawLane = new int[heroes];
                var outlawMode = new HeroMode[heroes];
                for (int i = 0; i < heroes; i++) { outlawLane[i] = m.State.Heroes[i].Lane; outlawMode[i] = m.State.Heroes[i].Mode; }
                int before0 = Towers(m, 0), before1 = Towers(m, 1);
                SampleIncome(m, r);
                SampleCamps(m, r, before: true);
                m.Tick();
                var tr = m.State.Lane.Train;
                for (; trainSeen < tr.Total; trainSeen++) trainAll.Add(tr.Events[trainSeen - tr.Dropped]);
                SampleCamps(m, r, before: false);
                if (m.State.Tick == 6000) System.Array.Copy(m.State.Gather.Delivered, r.Delivered10, 6);
                if (m.State.Tick % 1800 == 0 && m.State.Tick <= 14400)
                    r.Stock += " m" + m.State.Tick / 600 + " " + m.State.Players[0].Wood / 1000 + "/" + m.State.Players[0].Gold / 1000
                        + " " + m.State.Players[1].Wood / 1000 + "/" + m.State.Players[1].Gold / 1000 + ";";
                for (int p = 0; p < 2; p++)
                {
                    int tier = TownTech.HallTier(m.State, p);
                    if (tier >= 2 && r.Tier2[p] < 0) r.Tier2[p] = m.State.Tick;
                    if (tier >= 3 && r.Tier3[p] < 0) r.Tier3[p] = m.State.Tick;
                    var comp = TeamComps.CompOf(m.State, m.Defs, p);
                    var f = TeamComps.FocusOf(m.State, m.Defs, p);
                    if (comp != null && f != null && f.id == (p == 0 ? focus0 ?? comp.best : focus1 ?? comp.best)) focusTicks[p]++;
                }
                if (Towers(m, 0) < before0) falls += " p0@" + (m.State.Tick / 600);
                if (Towers(m, 1) < before1) falls += " p1@" + (m.State.Tick / 600);
                for (int i = 0; i < heroes; i++)
                {
                    var h = m.State.Heroes[i];
                    r.Modes[i, (int)h.Mode]++;
                    if (m.Defs.heroes[h.Def].id == "outlaw")
                    {
                        if (h.Lane != outlawLane[i]) r.OutlawLaneSwaps++;
                        if (h.Mode != outlawMode[i]) r.OutlawModeSwitches++;
                    }
                    var hu = HeroSystem.HeroUnit(m.State, h);
                    if (h.Mode == HeroMode.Group && hu != null && Defence.InZone(m.State, m.Defs, h.Owner, hu.Pos)) r.GroupHome[i]++;
                    bool dead = h.Mode == HeroMode.Dead;
                    if (dead && !wasDead[i]) { if (h.Owner == 0) r.Deaths0++; else r.Deaths1++; }
                    wasDead[i] = dead;
                }
            }
            r.Tick = m.State.Tick;
            r.FocusShare0 = focusTicks[0] * 100 / System.Math.Max(1, m.State.Tick);
            r.FocusShare1 = focusTicks[1] * 100 / System.Math.Max(1, m.State.Tick);
            r.Focus0 = TeamComps.FocusOf(m.State, m.Defs, 0)?.id ?? "-";
            r.Focus1 = TeamComps.FocusOf(m.State, m.Defs, 1)?.id ?? "-";
            r.Winner = m.State.Winner;
            r.Sundown = m.State.Lane.Sundown;
            r.Lost0 = towers0 - Towers(m, 0);
            r.Lost1 = towers1 - Towers(m, 1);
            r.Camps0 = m.State.Lane.CampsCleared[0]; r.Camps1 = m.State.Lane.CampsCleared[1];
            r.Boss0 = m.State.Lane.BossKills[0]; r.Boss1 = m.State.Lane.BossKills[1];
            int jungle = 0, outlaws = 0;
            for (int i = 0; i < heroes; i++)
                if (m.Defs.heroes[m.State.Heroes[i].Def].id == "outlaw") { jungle += r.Modes[i, (int)HeroMode.Jungle]; outlaws++; }
            r.OutlawJungle = jungle * 100 / System.Math.Max(1, r.Tick * System.Math.Max(1, outlaws));
            var sb = new StringBuilder();
            sb.Append("seed " + seed + " bots " + bot0Seed + "/" + bot1Seed + ": tick " + r.Tick + " (min " + (r.Tick / 600) + "), "
                + r.Winner + (r.Sundown ? " by Sundown" : " hall destroyed") + "; towers lost p0 " + r.Lost0 + " p1 " + r.Lost1
                + "; hero deaths p0 " + r.Deaths0 + " p1 " + r.Deaths1
                + "; camps p0 " + r.Camps0 + " p1 " + r.Camps1 + "; thunderbird p0 " + r.Boss0 + " p1 " + r.Boss1
                + "; outlaw jungle " + r.OutlawJungle + "%"
                + "; outlaw lane swaps/min " + r.OutlawLaneSwaps * 6000 / System.Math.Max(1, r.Tick * 2) / 10.0
                + ", mode switches/min " + r.OutlawModeSwitches * 6000 / System.Math.Max(1, r.Tick * 2) / 10.0
                + "; focus commands " + r.FocusCommands + "\n"
                + "  towers fell (minute):" + falls + "; hall hp left p0 " + HallHp(m, 0) + " p1 " + HallHp(m, 1) + "\n");
            r.Bought = new int[heroes]; r.TripTicks = new int[heroes]; r.Trips = new int[heroes]; r.PurseEnd = new int[heroes];
            var shop = m.State.Shop;
            if (shop.Players.Length > 1) { r.Crafted0 = shop.Players[0].Finished; r.Crafted1 = shop.Players[1].Finished; }
            for (int i = 0; i < heroes; i++)
            {
                var h = m.State.Heroes[i];
                var sp = ShopSystem.Of(m.State, h.Owner);
                r.Bought[i] = h.Items.Count;
                r.PurseEnd[i] = h.Purse / 1000;
                if (sp != null) { r.TripTicks[i] = sp.TripTicks[h.Slot]; r.Trips[i] = sp.Trips[h.Slot]; }
            }
            var asks = new Dictionary<string, int>();
            foreach (var c in m.State.Morale.Chat)
            {
                // Asks, complaints and "went without" lines about one thing, per hero.
                if (c.Event != ChatEvent.AskItem && c.Event != ChatEvent.AskBuilding && c.Event != ChatEvent.AskTier && c.Event != ChatEvent.AskBond
                    && c.Event != ChatEvent.Complain && c.Event != ChatEvent.WentWithout) continue;
                string key = c.Player + "/" + c.Hero + "/" + c.Item + "/" + c.Building + "/" + c.Unit;
                asks.TryGetValue(key, out int n);
                asks[key] = ++n;
                if (n > r.Repeats) r.Repeats = n;
            }
            var s0 = ShopSystem.Of(m.State, 0); var s1 = ShopSystem.Of(m.State, 1);
            r.Paid0 = s0 == null ? 0 : s0.Paid / 1000; r.Paid1 = s1 == null ? 0 : s1.Paid / 1000;
            sb.Append("  shop: crafted p0 " + r.Crafted0 + " p1 " + r.Crafted1 + "; gold paid to town p0 " + r.Paid0 + " p1 " + r.Paid1 + "\n");
            for (int i = 0; i < heroes; i++)
            {
                var h = m.State.Heroes[i];
                sb.Append("  p" + h.Owner + " " + m.Defs.heroes[h.Def].id.PadRight(10));
                for (int mode = 0; mode < 10; mode++)
                {
                    int pct = r.Modes[i, mode] * 100 / System.Math.Max(1, r.Tick);
                    if (pct > 0) sb.Append(" " + (HeroMode)mode + " " + pct + "%");
                }
                sb.Append(" (Group at home " + r.GroupHome[i] * 100 / System.Math.Max(1, r.Tick) + "%)");
                sb.Append(" items " + r.Bought[i] + ", shop recalls " + r.Trips[i] + " (" + r.TripTicks[i] * 1000 / System.Math.Max(1, r.Tick) / 10.0 + "% of the match), purse left " + r.PurseEnd[i] + "\n");
            }
            sb.Append("  income/min food wood gold, first 10 min | whole match:");
            for (int p = 0; p < 2; p++)
            {
                sb.Append(" p" + p);
                for (int k = 0; k < 3; k++) sb.Append(" " + r.Income10[p, k] / 1000 / 10);
                sb.Append(" |");
                for (int k = 0; k < 3; k++) sb.Append(" " + r.IncomeAll[p, k] * 600 / 1000 / System.Math.Max(1, r.Tick));
                sb.Append(";");
            }
            sb.Append("\n");
            var g = m.State.Gather;
            sb.Append("  gathered/min food wood gold, first 10 min | whole match:");
            for (int p = 0; p < 2; p++)
            {
                sb.Append(" p" + p);
                for (int k = 0; k < 3; k++) sb.Append(" " + r.Delivered10[p * 3 + k] / 1000 / 10);
                sb.Append(" |");
                for (int k = 0; k < 3; k++) sb.Append(" " + (long)g.Delivered[p * 3 + k] * 600 / 1000 / System.Math.Max(1, r.Tick));
                sb.Append(";");
            }
            sb.Append("\n  loads in p0 " + g.Loads[0] + " p1 " + g.Loads[1] + "; dropped (haulers hit) p0 " + g.Drops[0] + " p1 " + g.Drops[1]
                + "; camps placed p0 " + r.CampsBuilt[0] + " p1 " + r.CampsBuilt[1] + "; camps lost to raids p0 " + r.CampsLost[0] + " p1 " + r.CampsLost[1]
                + "; depots lost p0 " + r.DepotsLost[0] + " p1 " + r.DepotsLost[1] + "\n");
            sb.Append("  hall tier 2 at minute p0 " + Minute(r.Tier2[0]) + " p1 " + Minute(r.Tier2[1])
                + "; tier 3 p0 " + Minute(r.Tier3[0]) + " p1 " + Minute(r.Tier3[1]) + "\n  stock wood/gold p0 p1:" + r.Stock + "\n");
            // The railway: hits per run, heroes hit and killed, creeps killed per side, and the swing (per run, how many
            // more creeps of one side than of the other it killed).
            var train = m.State.Lane.Train;
            r.TrainRuns = train.Runs;
            int run0 = 0, run1 = 0;
            foreach (var e in trainAll)
            {
                if (e.Kind == TrainEventKind.Run) { r.TrainSwing += System.Math.Abs(run0 - run1); run0 = run1 = 0; }
                if (e.Kind != TrainEventKind.Hit) continue;
                r.TrainHits++;
                if (e.HeroIndex >= 0) { r.TrainHeroHits++; if (e.Killed) r.TrainHeroDeaths++; }
                else if (e.Killed && e.Owner == 0) { r.TrainCreeps0++; run0++; }
                else if (e.Killed && e.Owner == 1) { r.TrainCreeps1++; run1++; }
            }
            r.TrainSwing += System.Math.Abs(run0 - run1);
            if (r.TrainRuns > 0)
                sb.Append("  train: runs " + r.TrainRuns + ", hits " + r.TrainHits + " (" + r.TrainHits * 10 / r.TrainRuns / 10.0 + "/run), heroes hit " + r.TrainHeroHits
                    + ", heroes killed " + r.TrainHeroDeaths + ", creeps killed p0 " + r.TrainCreeps0 + " p1 " + r.TrainCreeps1 + ", swing " + r.TrainSwing + "\n");
            r.Text = sb.ToString();
            return r;
        }

        static string Minute(int tick) { return tick < 0 ? "never" : (tick / 600.0).ToString("0.0"); }

        static readonly string[] Resources = { "Food", "Wood", "Gold" };
        [System.ThreadStatic] static Dictionary<int, int> campsSeenT;
        static Dictionary<int, int> campsSeen => campsSeenT ?? (campsSeenT = new Dictionary<int, int>());

        // Camps and Depots standing before the tick (id to def), and those gone after it: destroyed, as nothing else
        // removes a building.
        static void SampleCamps(Match m, Report r, bool before)
        {
            var s = m.State;
            if (before)
            {
                campsSeen.Clear();
                foreach (var b in s.Buildings) if (Gathering.IsGatherBuilding(m.Defs, b.Def)) campsSeen[b.Id] = b.Def * 2 + b.Owner;
                return;
            }
            var now = new HashSet<int>();
            foreach (var b in s.Buildings)
            {
                if (!Gathering.IsGatherBuilding(m.Defs, b.Def)) continue;
                now.Add(b.Id);
                if (!campsSeen.ContainsKey(b.Id) && Gathering.IsCamp(m.Defs, b.Def)) r.CampsBuilt[b.Owner]++;
            }
            foreach (var kv in campsSeen)
            {
                if (now.Contains(kv.Key)) continue;
                int def = kv.Value / 2, owner = kv.Value % 2;
                if (Gathering.IsDepot(m.Defs, def)) r.DepotsLost[owner]++; else r.CampsLost[owner]++;
            }
        }

        // What each town's producers make this tick (their per-minute rate over 600), counted to the report.
        static void SampleIncome(Match m, Report r)
        {
            for (int p = 0; p < 2; p++)
                for (int k = 0; k < 3; k++)
                {
                    long perTick = EconomySystem.OutputPerMinute(m.State, m.Defs, p, Resources[k]) / 600;
                    r.IncomeAll[p, k] += perTick;
                    if (m.State.Tick < 6000) r.Income10[p, k] += perTick;
                }
        }

        static int HallHp(Match m, int p)
        {
            foreach (var b in m.State.Buildings)
                if (b.Owner == p && m.Defs.buildings[b.Def].id == Placement.TownHallId) return b.Hp;
            return 0;
        }

        static int Towers(Match m, int player)
        {
            int count = 0;
            foreach (var b in m.State.Buildings)
            {
                var def = m.Defs.buildings[b.Def];
                if (b.Owner == player && b.Hp > 0 && def.laneTier > 0 && def.id != Placement.TownHallId) count++;
            }
            return count;
        }

        [Test]
        public void FiveAgainstFiveOnBadlandsIsMeasured()
        {
            var runs = new[] { (1, 1, 2), (2, 2, 3), (3, 3, 4), (4, 4, 5), (5, 5, 6), (1, 2, 1) };
            foreach (var (seed, a, b) in runs)
            {
                var r = Run(seed, a, b);
                TestContext.Out.Write(r.Text);
                Assert.AreNotEqual(Winner.None, r.Winner, "seed " + seed + " did not finish");
            }
        }

        // QA 2 C1: the Hero Shop's flow on three seeds: crafts per side, items per hero, purse at the end, and the most
        // times one hero made the same request.
        [Test, Explicit("measuring harness: the Hero Shop's flow")]
        public void ShopFlowIsMeasured()
        {
            foreach (var (seed, a, b) in new[] { (1, 1, 2), (7, 7, 8), (15, 15, 16) })
            {
                var r = Run(seed, a, b);
                TestContext.Out.WriteLine("seed " + seed + ": min " + r.Tick / 600 + " crafted p0 " + r.Crafted0 + " p1 " + r.Crafted1
                    + "; items " + string.Join(",", r.Bought) + "; purse " + string.Join(",", r.PurseEnd) + "; most repeats of one request " + r.Repeats);
            }
        }

        [Test, Explicit("measuring harness: the old zone producers on Badlands, to compare income")]
        public void FiveAgainstFiveOnBadlandsWithoutGatheringIsMeasured()
        {
            foreach (var (seed, a, b) in new[] { (1, 1, 2), (2, 2, 3), (3, 3, 4) })
                TestContext.Out.Write(Run(seed, a, b, gather: false).Text);
        }
    }
}
