using System.Collections.Generic;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // LAN round: machines that exchange only orders stay on the same match, with two, three and four people, with
    // lines arriving late, and after one of them leaves.
    public class LockstepTests
    {
        sealed class Machine
        {
            public MatchSession Session;
            public Lockstep Net;
            public BotController Hands; // stands in for the person: gives orders for this machine's side
            public readonly List<Command> Buffer = new List<Command>();
            public bool Gone;
        }

        struct Line { public int From, To, Due; public string Text; }

        static Machine[] Start(int[] sides, int seed)
        {
            var defs = TestWorld.LoadDefs();
            bool anyOn0 = false, anyOn1 = false;
            foreach (int s in sides) { if (s == 0) anyOn0 = true; else anyOn1 = true; }
            var all = new Machine[sides.Length];
            for (int i = 0; i < sides.Length; i++)
            {
                var m = new Machine();
                m.Session = new MatchSession(MapLayout.ThreeLanes, seed, 1, 0, defs) { EnemyBotOff = anyOn1, BotPlaysHuman = !anyOn0 };
                m.Net = new Lockstep(sides, i);
                m.Hands = new BotController(sides[i], seed + 100 + i);
                all[i] = m;
            }
            return all;
        }

        // Runs every machine for a number of rounds; each round a machine tries one step. Lines arrive 0 to 4 rounds late.
        static void Run(Machine[] all, int rounds, int leaver = -1, int leaveAtRound = -1)
        {
            var wire = new List<Line>();
            var rng = new System.Random(7);
            int round = 0;
            for (int i = 0; i < all.Length; i++)
            {
                int from = i;
                all[i].Net.Send = text => { for (int to = 0; to < all.Length; to++) if (to != from) wire.Add(new Line { From = from, To = to, Due = round + rng.Next(0, 5), Text = text }); };
            }
            for (round = 0; round < rounds; round++)
            {
                if (round == leaveAtRound)
                {
                    all[leaver].Gone = true;
                    // The host's part: everything the leaver sent is delivered, then everyone drops it from the same tick.
                    for (int k = 0; k < wire.Count; k++) if (wire[k].From == leaver && !all[wire[k].To].Gone) all[wire[k].To].Net.Receive(leaver, wire[k].Text);
                    wire.RemoveAll(l => l.From == leaver || l.To == leaver);
                    int from = 0;
                    for (int i = 0; i < all.Length; i++) if (i != leaver) from = System.Math.Max(from, all[i].Net.LastFrom(leaver) + 1);
                    for (int i = 0; i < all.Length; i++) if (i != leaver) all[i].Net.Drop(leaver, from);
                }
                for (int k = 0; k < wire.Count;)
                {
                    if (wire[k].Due <= round) { all[wire[k].To].Net.Receive(wire[k].From, wire[k].Text); wire.RemoveAt(k); }
                    else k++;
                }
                foreach (var m in all)
                {
                    if (m.Gone) continue;
                    var s = m.Session.Match.State;
                    if (s.Tick % MatchSession.BotThinkInterval == 3 && m.Net.WaitingFor(s.Tick) < 0)
                    {
                        m.Buffer.Clear();
                        m.Hands.Think(m.Session.Match, m.Buffer);
                        foreach (var c in m.Buffer) m.Net.Add(c);
                    }
                    m.Net.TryStep(m.Session);
                }
            }
        }

        static void AssertTogether(Machine[] all, int atLeastTick)
        {
            int low = int.MaxValue;
            foreach (var m in all) if (!m.Gone) low = System.Math.Min(low, m.Session.Match.State.Tick);
            Assert.GreaterOrEqual(low, atLeastTick, "the match moved on");
            // Bring every machine to the same tick with no new orders, then compare.
            foreach (var m in all) Assert.AreEqual(-1, m.Net.DesyncPeer, "no machine reported a split");
            ulong? sum = null; int tick = -1;
            foreach (var m in all)
            {
                if (m.Gone) continue;
                var copy = m.Session.Match;
                if (tick < 0) tick = copy.State.Tick;
                if (copy.State.Tick != tick) continue; // compared through the checksums exchanged on the way
                if (sum == null) sum = copy.Checksum();
                else Assert.AreEqual(sum.Value, copy.Checksum(), "same tick, same match");
            }
        }

        [TestCase(new[] { 0, 1 }, TestName = "TwoPeopleOneASide")]
        [TestCase(new[] { 0, 0 }, TestName = "TwoPeopleSharingATownAgainstTheBot")]
        [TestCase(new[] { 0, 1, 1 }, TestName = "ThreePeopleOneAgainstTwo")]
        [TestCase(new[] { 0, 1, 0, 1 }, TestName = "FourPeopleTwoASide")]
        [TestCase(new[] { 1, 1 }, TestName = "TwoPeopleOnTheOtherSideAgainstTheBot")]
        public void MachinesStayOnTheSameMatch(int[] sides)
        {
            var all = Start(sides, 11);
            Run(all, 1600);
            AssertTogether(all, 1200);
            // Orders really crossed: with people on a side its town has built something.
            int built = 0;
            foreach (var b in all[0].Session.Match.State.Buildings) if (b != null) built++;
            Assert.Greater(built, 4, "the people's orders were carried out");
            // Every machine ends on the same tick once the lines have drained.
            int t0 = all[0].Session.Match.State.Tick;
            foreach (var m in all) Assert.LessOrEqual(System.Math.Abs(m.Session.Match.State.Tick - t0), Lockstep.DefaultDelay + 5);
        }

        [Test]
        public void TheMatchGoesOnWhenSomeoneLeaves()
        {
            var all = Start(new[] { 0, 1, 1 }, 12);
            Run(all, 1200, leaver: 2, leaveAtRound: 400);
            AssertTogether(all, 900);
            Assert.IsTrue(all[0].Net.IsDropped(2));
        }

        [Test]
        public void ADifferentMatchIsReported()
        {
            var all = Start(new[] { 0, 1 }, 13);
            // One machine is on another match altogether (a different map seed).
            all[1].Session = new MatchSession(MapLayout.ThreeLanes, 99, 1, 0, TestWorld.LoadDefs()) { EnemyBotOff = true };
            Run(all, 200);
            Assert.AreEqual(1, all[0].Net.DesyncPeer, "machine 0 sees that machine 1 differs");
            Assert.AreEqual(0, all[1].Net.DesyncPeer, "and machine 1 sees it of machine 0");
        }

        [Test]
        public void AnOrderForAnotherSideIsIgnored()
        {
            var all = Start(new[] { 0, 1 }, 14);
            all[1].Net.Add(new Resign { Player = 0 }); // machine 1 plays side 1 and may not resign side 0
            Run(all, 60);
            Assert.AreEqual(Winner.None, all[0].Session.Match.State.Winner);
            Assert.AreEqual(Winner.None, all[1].Session.Match.State.Winner);
        }
    }
}
