using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // LAN: somebody lost the connection and comes back, or two machines had drifted apart. Every machine then goes on
    // from the host's match (the text of a save), and all of them stay on the same match from there.
    public class LockstepAgainTests
    {
        const int Host = 0;

        sealed class Machine
        {
            public MatchSession Session;
            public Lockstep Net;
            public BotController Hands; // stands in for the person
            public bool Away;
        }

        static readonly int[] TwoAgainstOne = { 0, 1, 1 };

        static Machine[] Start(int[] sides, int seed, string mine, string theirs)
        {
            var all = new Machine[sides.Length];
            for (int i = 0; i < sides.Length; i++)
                all[i] = new Machine
                {
                    Session = new MatchSession(MapLayout.Badlands, seed, 5, 0, TestWorld.LoadDefs(), races: new[] { mine, theirs }, houseRules: "stream"),
                    Net = new Lockstep(sides, i), Hands = new BotController(sides[i], seed + 100 + i),
                };
            Wire(all);
            return all;
        }

        static void Wire(Machine[] all)
        {
            for (int i = 0; i < all.Length; i++)
            {
                int from = i;
                all[i].Net.Send = text => { for (int to = 0; to < all.Length; to++) if (to != from && !all[to].Away) all[to].Net.Receive(from, text); };
            }
        }

        // Until the host stands at this tick, each machine giving its person's orders.
        static void PlayTo(Machine[] all, int tick)
        {
            var orders = new List<Command>();
            for (int guard = 0; guard < tick * 4 && all[Host].Session.Match.State.Tick < tick; guard++)
                foreach (var m in all)
                {
                    if (m.Away) continue;
                    int t = m.Session.Match.State.Tick;
                    if (t % MatchSession.BotThinkInterval == 3 && m.Net.WaitingFor(t) < 0)
                    {
                        orders.Clear();
                        m.Hands.Think(m.Session.Match, orders);
                        foreach (var c in orders) m.Net.Add(c);
                    }
                    m.Net.TryStep(m.Session);
                }
            Assert.AreEqual(tick, all[Host].Session.Match.State.Tick, "the match went on");
        }

        static void Leaves(Machine[] all, int who)
        {
            all[who].Away = true;
            int from = all[Host].Net.LastFrom(who) + 1;
            foreach (var m in all) if (!m.Away) m.Net.Drop(who, from);
        }

        // As LanGame does it: the host's match goes out as a save's text, and everybody, the host too, goes on from that.
        static void GoOnFromTheHosts(Machine[] all, int[] sides)
        {
            string text = SaveFile.From(all[Host].Session).Write();
            for (int i = 0; i < all.Length; i++)
            {
                var m = all[i];
                var before = m.Away ? null : m.Net;
                m.Away = false;
                m.Session = Snapshot.Restore(SaveFile.Parse(text), TestWorld.LoadDefs(), new List<string>());
                m.Net = new Lockstep(sides, i, start: m.Session.Match.State.Tick, before: before);
            }
            Wire(all);
        }

        static void Together(Machine[] all)
        {
            int t = all[Host].Session.Match.State.Tick;
            foreach (var m in all)
            {
                Assert.AreEqual(-1, m.Net.DesyncPeer, "split at tick " + m.Net.DesyncTick);
                while (m.Session.Match.State.Tick < t) Assert.IsTrue(m.Net.TryStep(m.Session), "a slower machine catches up");
            }
            while (all[Host].Session.Match.State.Tick < all[1].Session.Match.State.Tick) all[Host].Net.TryStep(all[Host].Session);
            foreach (var m in all) Assert.AreEqual(all[Host].Session.Match.Checksum(), m.Session.Match.Checksum(), "the same match everywhere");
        }

        [TestCase("human", "orc")]
        [TestCase("elf", "glacian")]
        [TestCase("ancient_elf", "hag")]
        public void SomebodyWhoComesBackPlaysOnInTheSameMatch(string mine, string theirs)
        {
            var all = Start(TwoAgainstOne, 21, mine, theirs);
            PlayTo(all, 900);
            Leaves(all, 2);
            PlayTo(all, 1100);
            GoOnFromTheHosts(all, TwoAgainstOne);
            Assert.IsFalse(all[Host].Net.IsDropped(2));
            PlayTo(all, 1700);
            Together(all);
            // The one who came back gives orders again.
            all[2].Net.Add(new Resign { Player = 1 });
            PlayTo(all, 1700 + Lockstep.DefaultDelay + 1);
            Assert.AreEqual(Winner.Player0, all[Host].Session.Match.State.Winner);
        }

        [Test]
        public void MachinesThatDriftedApartAreTogetherAgain()
        {
            var all = Start(TwoAgainstOne, 22, "human", "human");
            PlayTo(all, 300);
            all[1].Session.Match.State.Players[0].Gold += 1000;
            PlayTo(all, 400);
            Assert.AreEqual(1, all[Host].Net.DesyncPeer, "the host sees it");
            GoOnFromTheHosts(all, TwoAgainstOne);
            PlayTo(all, 1000);
            Together(all);
        }

        // A machine may be a few ticks ahead of the host: what its person ordered in those is not in the host's match yet.
        [Test]
        public void OrdersOfAMachineAheadOfTheHostAreKept()
        {
            var all = Start(TwoAgainstOne, 24, "human", "human");
            PlayTo(all, 60);
            all[1].Net.Add(new SetHeroStance { Player = 1, Hero = 0, Stance = HeroStance.Careful }); // for tick 63
            PlayTo(all, 61);
            while (all[1].Net.TryStep(all[1].Session)) { }
            Assert.Greater(all[1].Session.Match.State.Tick, 63, "it carried the order out");
            int before = all[Host].Session.Recorded.Count;
            GoOnFromTheHosts(all, TwoAgainstOne);
            for (int i = 0; i < 40; i++) foreach (var m in all) m.Net.TryStep(m.Session);
            Assert.AreEqual(before + 1, all[Host].Session.Recorded.Count, "so does everybody, once");
            Together(all);
        }

        // An order given while the match stood still, waiting, is carried out once it goes on, and only once.
        [Test]
        public void OrdersGivenWhileWaitingAreKept()
        {
            var all = Start(TwoAgainstOne, 23, "human", "human");
            PlayTo(all, 60);
            all[2].Away = true;
            all[1].Net.Add(new SetHeroStance { Player = 1, Hero = 0, Stance = HeroStance.Careful }); // sealed and sent before the match stops
            for (int i = 0; i < 20; i++) foreach (var m in all) if (!m.Away) m.Net.TryStep(m.Session);
            int stands = all[Host].Session.Match.State.Tick;
            Assert.AreEqual(2, all[Host].Net.WaitingFor(stands), "it waits for the one who is gone");
            all[1].Net.Add(new SetHeroStance { Player = 1, Hero = 1, Stance = HeroStance.Careful }); // not sealed yet
            int before = all[Host].Session.Recorded.Count;
            GoOnFromTheHosts(all, TwoAgainstOne);
            for (int i = 0; i < 40; i++) foreach (var m in all) m.Net.TryStep(m.Session);
            Assert.AreEqual(before + 2, all[Host].Session.Recorded.Count, "both orders, once each");
            Together(all);
        }
    }
}
