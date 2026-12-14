using System.Collections.Generic;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Five against five on Badlands with the bot on both sides (stream B, task 5).
    public class TeamMatchTests
    {
        static readonly int[] Marks = { 3000, 6000 };

        // Runs a bot-vs-bot Badlands match with teams of five for `ticks` ticks; returns the checksum at each mark.
        static ulong[] Play(int ticks, bool report)
        {
            var m = TestWorld.NewMatch(1, MapLayout.Badlands, 5);
            var bots = new[] { new BotController(0, 1), new BotController(1, 2) };
            var buffer = new List<Command>();
            var sums = new ulong[Marks.Length];
            var deaths = new int[m.State.Heroes.Length];
            var still = new int[m.State.Heroes.Length];
            var longestStill = new int[m.State.Heroes.Length];
            var last = new Vec2i[m.State.Heroes.Length];
            var modeTicks = new int[m.State.Heroes.Length, 10];
            int towersStart = Towers(m, 0) + Towers(m, 1);
            for (int tick = 1; tick <= ticks; tick++)
            {
                if (tick % 10 == 1 && m.State.Winner == Winner.None)
                    foreach (var bot in bots) { buffer.Clear(); bot.Think(m, buffer); foreach (var c in buffer) m.Enqueue(c); }
                var before = new HeroMode[m.State.Heroes.Length];
                for (int i = 0; i < before.Length; i++) before[i] = m.State.Heroes[i].Mode;
                m.Tick();
                for (int i = 0; i < m.State.Heroes.Length; i++)
                {
                    var h = m.State.Heroes[i];
                    if (h.Mode == HeroMode.Dead && before[i] != HeroMode.Dead) deaths[i]++;
                    modeTicks[i, (int)h.Mode]++;
                    var u = HeroSystem.HeroUnit(m.State, h);
                    if (u == null) { still[i] = 0; continue; }
                    if (u.Pos.Equals(last[i])) { if (++still[i] > longestStill[i]) longestStill[i] = still[i]; }
                    else still[i] = 0;
                    last[i] = u.Pos;
                }
                int mark = System.Array.IndexOf(Marks, tick);
                if (mark >= 0) sums[mark] = m.Checksum();
            }
            if (report)
            {
                TestContext.WriteLine("tick " + m.State.Tick + " winner " + m.State.Winner + " towers standing p0 " + Towers(m, 0)
                    + " p1 " + Towers(m, 1) + " of " + towersStart);
                foreach (var h in m.State.Heroes)
                {
                    var t = TeamSystem.Of(m.State, h);
                    var line = "p" + h.Owner + " slot " + h.Slot + " " + m.Defs.heroes[h.Def].id + " lv " + h.Level + " xp " + h.Xp
                        + " dealt " + t.Dealt + " deaths " + deaths[h.Index] + " longest still " + longestStill[h.Index] + " modes";
                    for (int k = 0; k < 10; k++) if (modeTicks[h.Index, k] > 0) line += " " + (HeroMode)k + ":" + modeTicks[h.Index, k];
                    TestContext.WriteLine(line);
                }
            }
            if (report)
                foreach (var h in m.State.Heroes)
                    Assert.IsTrue(h.Xp > 0 || TeamSystem.Of(m.State, h).Dealt > 0, "p" + h.Owner + " slot " + h.Slot + " did nothing");
            return sums;
        }

        static int Towers(Match m, int owner)
        {
            int n = 0;
            foreach (var b in m.State.Buildings)
                if (b.Owner == owner && b.Hp > 0 && m.Defs.buildings[b.Def].laneTier > 0) n++;
            return n;
        }

        [Test]
        public void FiveAgainstFiveRuns6000TicksAndReplays()
        {
            ulong[] first = null, second = null;
            Assert.DoesNotThrow(() => first = Play(6000, true));
            Assert.DoesNotThrow(() => second = Play(6000, false));
            Assert.AreEqual(first[0], second[0], "checksum at tick 3000");
            Assert.AreEqual(first[1], second[1], "checksum at tick 6000");
        }

        // QA I7: on Badlands only the two heroes nearest an intruder guard (ties to the lower slot), and the bot holds a
        // hero's focus 60 ticks (team.botGuardHeroes, team.botFocusHoldTicks) before it changes it back.
        [Test]
        public void BotSetsEveryHerosFocus()
        {
            var m = TestWorld.NewMatch(1, MapLayout.Badlands, 5);
            var bot = new BotController(0, 1);
            var buffer = new List<Command>();
            var raider = TestWorld.SpawnUnit(m, 1, "deputy", new TilePos(0, 0));
            raider.Pos = Defence.HallCentre(m.State, m.Defs, 0);
            raider.Pos = new Vec2i(raider.Pos.X + 4000, raider.Pos.Y);

            var bySlot = new List<int> { 0, 1, 2, 3, 4 };
            bySlot.Sort((a, b) =>
            {
                long da = Geo.DistSq(HeroSystem.HeroUnit(m.State, Teams.At(m.State, 0, a)).Pos, raider.Pos);
                long db = Geo.DistSq(HeroSystem.HeroUnit(m.State, Teams.At(m.State, 0, b)).Pos, raider.Pos);
                return da != db ? da.CompareTo(db) : a.CompareTo(b);
            });
            var nearest = new[] { bySlot[0], bySlot[1] };

            bot.Think(m, buffer);
            var slots = new List<int>();
            foreach (var c in buffer)
                if (c is SetHeroFocus f) { Assert.AreEqual(HeroFocus.Guard, f.Focus); slots.Add(f.Hero); }
            CollectionAssert.AreEquivalent(nearest, slots, "only the two nearest heroes guard");
            foreach (var c in buffer) m.Enqueue(c);
            m.Tick();
            m.State.Units.Remove(raider);

            // Within the hold the guards keep their focus.
            buffer.Clear();
            bot.Think(m, buffer);
            foreach (var c in buffer) Assert.IsFalse(c is SetHeroFocus, "no focus change within the hold");

            // After it they go back to Push; the others were never moved.
            while (m.State.Tick < 61) m.Tick();
            buffer.Clear();
            bot.Think(m, buffer);
            slots.Clear();
            foreach (var c in buffer)
                if (c is SetHeroFocus f) { Assert.AreEqual(HeroFocus.Push, f.Focus); slots.Add(f.Hero); }
            CollectionAssert.AreEquivalent(nearest, slots, "the two guards return to Push after the hold");
        }
    }
}
