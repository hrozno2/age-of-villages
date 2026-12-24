using System.Collections.Generic;
using System.Text;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Support round: five-against-five Badlands bot matches, one side with a support plan against the same bot without
    // support buildings or calls. Explicit: run with --filter "FullyQualifiedName~SupportMeasureTests" and a detailed
    // console logger. Writes per plan: wins, match length, deaths, ticks dead, ticks walking home, abilities fired.
    public class SupportMeasureTests
    {
        const int ThinkInterval = 10;

        public sealed class Side
        {
            public int Wins, Deaths, DeadTicks, HomeTicks, Abilities, Calls, Answered, Refills, Matches;
        }

        // plan null: no support buildings and no calls.
        public static void Run(int seed, string plan0, string plan1, Side[] into, out int ticks, out Winner winner, bool noGrit = false)
        {
            var setup = new MatchSetup { OldGame = true, Map = MapGenerator.Create(MapLayout.Badlands, seed), Seed = seed, TeamSize = 5 };
            var defs = TestWorld.LoadDefs();
            if (noGrit) defs.support.gritMax = 0;
            var m = new Match(setup, defs);
            var bots = new[] { new BotController(0, seed), new BotController(1, seed + 1) };
            var plans = new[] { plan0, plan1 };
            for (int p = 0; p < 2; p++)
            {
                bots[p].BuildsSupport = plans[p] != null;
                bots[p].MakesCalls = plans[p] != null;
                bots[p].SupportPlan = plans[p];
            }
            var s = m.State;
            int heroes = s.Heroes.Length;
            var cd = new int[heroes];
            var wasDead = new bool[heroes];
            var buffer = new List<Command>();
            int sundown = m.Defs.lane.sundownTicks;
            while (s.Winner == Winner.None && s.Tick <= sundown + 10)
            {
                if (s.Tick % ThinkInterval == 0)
                    foreach (var bot in bots)
                    {
                        buffer.Clear();
                        bot.Think(m, buffer);
                        foreach (var c in buffer) m.Enqueue(c);
                    }
                m.Tick();
                for (int i = 0; i < heroes; i++)
                {
                    var h = s.Heroes[i];
                    var side = into[h.Owner];
                    if (h.Mode == HeroMode.Dead) { side.DeadTicks++; if (!wasDead[i]) side.Deaths++; }
                    wasDead[i] = h.Mode == HeroMode.Dead;
                    if (h.Mode == HeroMode.Retreat || h.Mode == HeroMode.Recall) side.HomeTicks++;
                    int now = s.Team.Heroes[i].AbilityCooldown;
                    if (now > cd[i]) side.Abilities++;
                    cd[i] = now;
                }
            }
            ticks = s.Tick;
            winner = s.Winner;
            for (int p = 0; p < 2; p++)
            {
                into[p].Matches++;
                into[p].Calls += s.Support.Sides[p].CallsIssued;
                if (winner == (p == 0 ? Winner.Player0 : Winner.Player1)) into[p].Wins++;
            }
            for (int i = 0; i < heroes; i++) into[s.Heroes[i].Owner].Refills += s.Support.Heroes[i].Refills;
        }

        static void Measure(string plan, int[] seeds, StringBuilder sb) { Measure(plan, null, seeds, sb); }

        // plan against other (null: no support), both seats per seed.
        static void Measure(string plan, string other, int[] seeds, StringBuilder sb)
        {
            // [0] = the side with the plan, [1] = the side without, summed over both seats.
            var with = new Side(); var without = new Side();
            long ticks = 0; int ended = 0;
            foreach (int seed in seeds)
                for (int seat = 0; seat < 2; seat++)
                {
                    var sides = new[] { new Side(), new Side() };
                    Run(seed, seat == 0 ? plan : other, seat == 0 ? other : plan, sides, out int t, out var w);
                    ticks += t;
                    if (w != Winner.None && w != Winner.Draw) ended++;
                    Add(with, sides[seat]); Add(without, sides[1 - seat]);
                }
            int n = seeds.Length * 2;
            sb.Append(((plan ?? "none") + (other != null ? " v " + other : "")).PadRight(20) + " wins " + with.Wins + "/" + n + " (other side " + without.Wins + ")"
                + ", avg min " + (ticks / n / 600.0).ToString("0.0") + ", ended " + ended + "/" + n
                + " | deaths " + with.Deaths / (double)n + " vs " + without.Deaths / (double)n
                + " | dead ticks/match " + with.DeadTicks / n + " vs " + without.DeadTicks / n
                + " | home ticks " + with.HomeTicks / n + " vs " + without.HomeTicks / n
                + " | abilities " + with.Abilities / n + " vs " + without.Abilities / n
                + " | calls " + with.Calls / (double)n + " refills " + with.Refills / n + "\n");
        }

        static void Add(Side a, Side b)
        {
            a.Wins += b.Wins; a.Deaths += b.Deaths; a.DeadTicks += b.DeadTicks; a.HomeTicks += b.HomeTicks; a.Abilities += b.Abilities;
            a.Calls += b.Calls; a.Refills += b.Refills; a.Matches += b.Matches;
        }

        [Test, Explicit("measuring run, several minutes")]
        public void SupportPlansAreMeasured()
        {
            var seeds = new[] { 1, 2, 3, 4, 5, 6 };
            var sb = new StringBuilder();
            foreach (var plan in new[] { null, "healer", "aggressive", "jungle", "spread" }) Measure(plan, seeds, sb);
            TestContext.Out.Write(sb.ToString());
        }
    
        [Test, Explicit("measuring run")]
        public void NoGritBaselineIsMeasured()
        {
            foreach (int seed in new[] { 1, 2, 3, 4, 5, 6 })
                foreach (bool noGrit in new[] { true, false })
                {
                    var sides = new[] { new Side(), new Side() };
                    Run(seed, null, null, sides, out int t, out _, noGrit);
                    TestContext.Out.WriteLine("seed " + seed + (noGrit ? " no grit" : " grit") + ": abilities " + (sides[0].Abilities + sides[1].Abilities) + " in " + t + " ticks, per side-minute " + ((sides[0].Abilities + sides[1].Abilities) * 600.0 / t / 2).ToString("0.0"));
                }
        }

        [Test, Explicit("diagnostic")]
        public void OneSupportMatchIsTraced()
        {
            var setup = new MatchSetup { OldGame = true, Map = MapGenerator.Create(MapLayout.Badlands, 1), Seed = 1, TeamSize = 5 };
            var m = new Match(setup, TestWorld.LoadDefs());
            var bots = new[] { new BotController(0, 1) { BuildsSupport = true, SupportPlan = "jungle" }, new BotController(1, 2) { BuildsSupport = false, MakesCalls = false } };
            var buffer = new List<Command>();
            var sb = new StringBuilder();
            while (m.State.Winner == Winner.None && m.State.Tick < 24000)
            {
                if (m.State.Tick % ThinkInterval == 0)
                    foreach (var bot in bots) { buffer.Clear(); bot.Think(m, buffer); foreach (var c in buffer) { m.Enqueue(c); if (c.Player == 0 && (c is TeamCall || c is BuyHallTier || (c is PlaceBuilding pb && SupportSystem.IsSupport(m.Defs, pb.Def)))) sb.Append(m.State.Tick + " " + CommandText.Write(c) + "\n"); } }
                m.Tick();
                if (m.State.Tick % 1200 == 0)
                {
                    var p = m.State.Players[0];
                    string sup = "";
                    foreach (var b in m.State.Buildings) if (b.Owner == 0 && SupportSystem.IsSupport(m.Defs, b.Def)) sup += m.Defs.buildings[b.Def].id + (b.Complete ? "" : "(site)") + "w" + b.Workers + " ";
                    sb.Append("t" + m.State.Tick + " tier " + TownTech.HallTier(m.State, 0) + " wood " + p.Wood / 1000 + " gold " + p.Gold / 1000 + " pop " + p.Population + " queue " + m.State.Builders[0].Queue.Count + " | " + sup + "\n");
                }
            }
            TestContext.Out.Write(sb.ToString());
        }
}
}
