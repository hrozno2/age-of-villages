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
            public int FocusShare0, FocusShare1; // % of ticks the side's town had the focus its bot aimed for
            public string Focus0, Focus1; // the town focus at the end
            public int Paid0, Paid1, Crafted0, Crafted1; // Hero Shop: gold paid to each town, items crafted
            public int[] Bought, TripTicks, Trips, PurseEnd; // per hero
            public int OutlawLaneSwaps, OutlawModeSwitches, FocusCommands; // QA fixes I2, I3, I7
            public string Text;
        }

        public static Report Run(int seed, int bot0Seed, int bot1Seed)
        {
            return Run(seed, bot0Seed, bot1Seed, TeamComps.Classic, TeamComps.Classic, null, null);
        }

        /// <summary>As Run, with each side's comp pinned and each bot's town focus set (see BotController.Focus).</summary>
        public static Report Run(int seed, int bot0Seed, int bot1Seed, string comp0, string comp1, string focus0, string focus1)
        {
            var setup = new MatchSetup { Map = MapGenerator.Create(MapLayout.Badlands, seed), Seed = seed, TeamSize = 5, Comps = new[] { comp0, comp1 } };
            var m = new Match(setup, TestWorld.LoadDefs());
            var bots = new[] { new BotController(0, bot0Seed) { Focus = focus0 }, new BotController(1, bot1Seed) { Focus = focus1 } };
            var focusTicks = new int[2];
            int towers0 = Towers(m, 0), towers1 = Towers(m, 1);
            int heroes = m.State.Heroes.Length;
            var r = new Report { Modes = new int[heroes, 10], GroupHome = new int[heroes] };
            var wasDead = new bool[heroes];
            var buffer = new List<Command>();
            string falls = "";
            int sundown = m.Defs.lane.sundownTicks;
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
                m.Tick();
                for (int p = 0; p < 2; p++)
                {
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
            foreach (var e in shop.Events)
                if (e.Kind == ShopEventKind.Finished) { if (e.Player == 0) r.Crafted0++; else r.Crafted1++; }
            for (int i = 0; i < heroes; i++)
            {
                var h = m.State.Heroes[i];
                var sp = ShopSystem.Of(m.State, h.Owner);
                r.Bought[i] = h.Items.Count;
                r.PurseEnd[i] = h.Purse / 1000;
                if (sp != null) { r.TripTicks[i] = sp.TripTicks[h.Slot]; r.Trips[i] = sp.Trips[h.Slot]; }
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
            r.Text = sb.ToString();
            return r;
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
    }
}
