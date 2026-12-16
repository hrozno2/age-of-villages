using System.Collections.Generic;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Wiring round: the bot answers its heroes' chat requests, the side's chatter is rate limited, and heroes are
    // credited with kills and assists.
    public class WiringTests
    {
        static Match BotMatch(int seed, int ticks, bool answer, out List<int> deathsAt)
        {
            var m = TestWorld.NewMatch(TestWorld.LoadDefs(), MapLayout.Badlands, 5, seed);
            var bots = new[] { new BotController(0, seed * 3 + 1) { AnswersAsks = answer }, new BotController(1, seed * 5 + 2) { AnswersAsks = answer } };
            var buffer = new List<Command>();
            deathsAt = new List<int>();
            var mode = new HeroMode[m.State.Heroes.Length];
            while (m.State.Winner == Winner.None && m.State.Tick < ticks)
            {
                if (m.State.Tick % 10 == 0)
                    foreach (var bot in bots) { buffer.Clear(); bot.Think(m, buffer); foreach (var c in buffer) m.Enqueue(c); }
                m.Tick();
                for (int i = 0; i < mode.Length; i++)
                {
                    var h = m.State.Heroes[i];
                    if (h.Mode == HeroMode.Dead && mode[i] != HeroMode.Dead) deathsAt.Add(m.State.Tick);
                    mode[i] = h.Mode;
                }
            }
            return m;
        }

        static void Asks(Match m, out int asked, out int met)
        {
            asked = met = 0;
            foreach (var h in m.State.Morale.Heroes) { asked += h.Asked; met += h.Met; }
        }

        [Test]
        public void ABotThatAnswersItsHeroesMeetsMoreOfTheirRequests()
        {
            var on = BotMatch(2, 9000, true, out _);
            var off = BotMatch(2, 9000, false, out _);
            Asks(on, out int askedOn, out int metOn);
            Asks(off, out int askedOff, out int metOff);
            Assert.Greater(askedOn, 0);
            Assert.Greater(metOn * 100 / askedOn, metOff * 100 / System.Math.Max(1, askedOff), "answering raises the share of requests met");
        }

        [Test]
        public void HeroChatterOutsideBigEventsStaysNearTwoLinesAMinuteASide()
        {
            var m = BotMatch(3, 9000, true, out _);
            var quiet = new int[2];
            foreach (var e in m.State.Morale.Chat)
                if (e.Event == ChatEvent.AskItem || e.Event == ChatEvent.AskBuilding || e.Event == ChatEvent.AskTier || e.Event == ChatEvent.AskBond
                    || e.Event == ChatEvent.Complain || e.Event == ChatEvent.LaneCall || e.Event == ChatEvent.WentWithout)
                    quiet[e.Player]++;
            float minutes = m.State.Tick / 600f;
            for (int p = 0; p < 2; p++) Assert.LessOrEqual(quiet[p] / minutes, 2.5f, "player " + p + " requests and grumbles per minute");
        }

        [Test]
        public void AHeroAsksForItsCreepTypeInChatAtMostOncePerMatch()
        {
            // Balance3: the creep wish lives on the creep board and the Town plan; the chat says it once, no complaint.
            var m = BotMatch(4, 15000, true, out _);
            var said = new Dictionary<int, int>();
            foreach (var e in m.State.Morale.Chat)
            {
                int key = e.Player * 16 + e.Hero;
                if (e.Event == ChatEvent.AskBond) { said.TryGetValue(key, out int n); said[key] = n + 1; }
                Assert.IsFalse(e.Event == ChatEvent.Complain && e.Unit >= 0, "no complaint about creeps");
            }
            foreach (var kv in said) Assert.LessOrEqual(kv.Value, 1, "hero " + kv.Key + " asked for its creeps more than once");
        }

        [Test]
        public void HeroKillsAndAssistsAreCreditedNoMoreThanTheDeaths()
        {
            var m = BotMatch(1, 12000, true, out var deaths);
            int kills = 0, assists = 0;
            foreach (var h in m.State.Heroes) { kills += KillCredit.Kills(m.State, h); assists += KillCredit.Assists(m.State, h); }
            Assert.Greater(deaths.Count, 0, "heroes died");
            Assert.Greater(kills, 0, "some deaths were kills by heroes");
            Assert.LessOrEqual(kills, deaths.Count, "one kill at most per death");
            Assert.GreaterOrEqual(assists, 0);
            // QA 2 M5: the sim counts each death, so the scoreboard can be rebuilt from it after a load.
            int counted = 0;
            foreach (var h in m.State.Heroes) counted += KillCredit.Deaths(m.State, h);
            Assert.AreEqual(deaths.Count, counted, "every death counted");
            // Same seed, same credit: it is part of the deterministic state.
            var again = BotMatch(1, 12000, true, out _);
            Assert.AreEqual(m.Checksum(), again.Checksum());
        }
    }
}
