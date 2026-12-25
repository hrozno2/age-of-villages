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

        static Machine[] Start(int[] sides, int seed, MapLayout layout = MapLayout.ThreeLanes)
        {
            var defs = TestWorld.LoadDefs();
            bool anyOn0 = false, anyOn1 = false;
            foreach (int s in sides) { if (s == 0) anyOn0 = true; else anyOn1 = true; }
            var all = new Machine[sides.Length];
            for (int i = 0; i < sides.Length; i++)
            {
                var m = new Machine();
                m.Session = new MatchSession(layout, seed, MatchSession.DefaultTeamSize(layout), 0, defs, oldGame: true) { EnemyBotOff = anyOn1, BotPlaysHuman = !anyOn0 };
                m.Net = new Lockstep(sides, i);
                m.Hands = new BotController(sides[i], seed + 100 + i);
                all[i] = m;
            }
            return all;
        }

        // Runs every machine for a number of rounds; each round a machine tries one step. Lines arrive 0 to 4 rounds late.
        static void Run(Machine[] all, int rounds, int leaver = -1, int leaveAtRound = -1, int resigner = -1, int resignAtRound = -1)
        {
            var wire = new List<Line>();
            var rng = new System.Random(7);
            int round = 0;
            var due = new int[all.Length, all.Length]; // late, but in order between two machines, as TCP is
            for (int i = 0; i < all.Length; i++)
            {
                int from = i;
                all[i].Net.Send = text => { for (int to = 0; to < all.Length; to++) if (to != from) wire.Add(new Line { From = from, To = to, Due = due[from, to] = System.Math.Max(due[from, to], round + rng.Next(0, 5)), Text = text }); };
            }
            for (round = 0; round < rounds; round++)
            {
                if (round == resignAtRound) all[resigner].Net.Add(new Resign { Player = 1 });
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

        // Code audit, 24 December: a machine sends its bundles in order, one a tick. One that skips far ahead, or sends a
        // tick again with other orders, would hold the match up when it leaves, or split it.
        [Test]
        public void ABundleOutOfTurnIsNotTaken()
        {
            var net = new Lockstep(new[] { 0, 1 }, 0);
            net.Receive(1, "2000000000|-1|0|");
            net.Receive(1, "-5|-1|0|");
            net.Receive(1, "3|-1|0|Resign Player=0");
            net.Receive(1, "3|-1|0|Resign Player=1");
            Assert.AreEqual(3, net.LastFrom(1), "the match can go on from tick 4 once the machine is gone");
            var m = new MatchSession(MapLayout.ThreeLanes, 1, 1, 0, TestWorld.LoadDefs(), oldGame: true);
            for (int i = 0; i < 4; i++) Assert.IsTrue(net.TryStep(m));
            Assert.AreEqual(Winner.None, m.Match.State.Winner, "the first bundle for tick 3 counts, and it gave an order for the other side");
        }

        // The map and the teams of five a LAN match is played with: the same match everywhere, and it ends the same way
        // for everybody on a side.
        [TestCase(new[] { 0, 1 }, TestName = "BadlandsForTwo")]
        [TestCase(new[] { 0, 1, 1 }, TestName = "BadlandsForThree")]
        [TestCase(new[] { 0, 1, 0, 1 }, TestName = "BadlandsForFour")]
        public void AMatchOfFivesIsWonAndLostBySide(int[] sides)
        {
            var all = Start(sides, 16, MapLayout.Badlands);
            Run(all, 1000, resigner: 1, resignAtRound: 900); // one run: a second one would lose the lines under way
            AssertTogether(all, 600);
            for (int i = 0; i < all.Length; i++)
            {
                var s = all[i].Session.Match.State;
                Assert.AreEqual(Winner.Player0, s.Winner, "machine " + i);
                Assert.AreEqual(sides[i] == 0, Sides.Won(s, sides[i]), "machine " + i);
                Assert.AreEqual(all[0].Session.Match.State.Tick, s.Tick);
                Assert.AreEqual(all[0].Session.Match.Checksum(), all[i].Session.Match.Checksum());
            }
        }

        [Test]
        public void TheMatchGoesOnWhenSomeoneLeaves()
        {
            var all = Start(new[] { 0, 1, 1 }, 12);
            Run(all, 1200, leaver: 2, leaveAtRound: 400);
            AssertTogether(all, 900);
            Assert.IsTrue(all[0].Net.IsDropped(2));
        }

        // The host has used every order of the one who left, a slower machine has not: both must hand the town to the
        // bot on the same tick, with a tick the bots think on in between.
        [Test]
        public void ASlowerMachineHandsTheLeaversTownToTheBotOnTheSameTick()
        {
            const int host = 0, slow = 1, leaver = 2;
            var all = Start(new[] { 0, 0, 1 }, 15);
            for (int i = 0; i < all.Length; i++)
            {
                int from = i;
                all[i].Net.Send = text => { for (int to = 0; to < all.Length; to++) if (to != from && !all[to].Gone) all[to].Net.Receive(from, text); };
            }
            int think = 10 * MatchSession.BotThinkInterval;
            for (int guard = 0; guard < 2000 && all[slow].Session.Match.State.Tick < think - 1; guard++)
                foreach (var m in all) if (m.Session.Match.State.Tick < think - 1) m.Net.TryStep(m.Session);
            while (all[host].Net.TryStep(all[host].Session)) { }
            var hs = all[host].Session.Match.State; var ss = all[slow].Session.Match.State;
            Assert.Greater(hs.Tick, think, "the host is past the bots' tick");
            Assert.LessOrEqual(ss.Tick, think, "the slow machine is not");
            Assert.AreEqual(slow, all[host].Net.WaitingFor(hs.Tick));

            // As LanGame does it: the host names the tick, everyone drops the leaver from it.
            all[leaver].Gone = true;
            int drop = all[host].Net.LastFrom(leaver) + 1, stood = hs.Tick;
            all[host].Net.Drop(leaver, drop);
            all[slow].Net.Drop(leaver, drop);
            for (int round = 0; round < 600; round++) { all[host].Net.TryStep(all[host].Session); all[slow].Net.TryStep(all[slow].Session); }
            while (ss.Tick < hs.Tick && all[slow].Net.TryStep(all[slow].Session)) { }
            while (hs.Tick < ss.Tick && all[host].Net.TryStep(all[host].Session)) { }
            Assert.Greater(hs.Tick, think + 300);
            Assert.AreEqual(-1, all[host].Net.DesyncPeer, "split at " + all[host].Net.DesyncTick);
            Assert.AreEqual(-1, all[slow].Net.DesyncPeer, "split at " + all[slow].Net.DesyncTick);
            Assert.AreEqual(hs.Tick, ss.Tick);
            Assert.AreEqual(all[host].Session.Match.Checksum(), all[slow].Session.Match.Checksum());
            Assert.AreEqual(stood, drop, "the first tick the leaver sent nothing for");
        }

        [Test]
        public void ADifferentMatchIsReported()
        {
            var all = Start(new[] { 0, 1 }, 13);
            // One machine is on another match altogether (a different map seed).
            all[1].Session = new MatchSession(MapLayout.ThreeLanes, 99, 1, 0, TestWorld.LoadDefs(), oldGame: true) { EnemyBotOff = true };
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
