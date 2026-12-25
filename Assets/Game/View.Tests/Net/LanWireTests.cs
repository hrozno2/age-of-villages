using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using AgeOfVillages.Sim;
using NUnit.Framework;

namespace AgeOfVillages.View.Tests
{
    /// <summary>
    /// The LAN wire without the game around it, over real sockets on this machine. No Unity in it: Tools/SimTests runs these
    /// with plain .NET too, also on Windows and Linux.
    /// </summary>
    public class LanWireTests
    {
        const int Port = 47810;

        static bool Within(double seconds, Func<bool> done)
        {
            var end = DateTime.UtcNow.AddSeconds(seconds);
            while (DateTime.UtcNow < end) { if (done()) return true; Thread.Sleep(20); }
            return done();
        }

        static string Next(LanLink link, double seconds)
        {
            string line = null;
            return Within(seconds, () => link.TryRead(out _, out line)) ? line : "nothing came";
        }

        [Test]
        public void AGameOpenedLaterIsFoundAndIsOffTheListWhenItCloses()
        {
            using (var looker = new LanSearch(Port))
            {
                Thread.Sleep(1500);
                Assert.AreEqual(0, looker.Games().Count);
                var host = new LanSearch(Port, "7|1|" + (int)MapLayout.Badlands + "|Ann");
                try
                {
                    Assert.IsTrue(Within(6, () => looker.Games().Count > 0), "found by itself");
                    var game = looker.Games()[0];
                    Assert.AreEqual(7, game.Id);
                    Assert.AreEqual("Ann", game.Host);
                    Assert.AreEqual(1, game.People);
                    Assert.AreEqual(MapLayout.Badlands, game.Map);
                    Assert.IsTrue(IPAddress.TryParse(game.Address, out _), game.Address);
                    host.Offer = "7|0|" + (int)MapLayout.Badlands + "|Ann";
                    Assert.IsTrue(Within(4, () => looker.Games().Exists(g => g.People == 0)), "its match has begun");
                    Assert.AreEqual(1, looker.Games().Count, "one game, whichever way it was heard");
                }
                finally { host.Dispose(); }
                Assert.IsTrue(Within(8, () => looker.Games().Count == 0), "closed, so off the list");
            }
        }

        [Test]
        public void OnlyAnAnswerThatMakesSenseIsShown()
        {
            string[] answers = { "hello", "Age of Villages", "Age of Villages|x|1|0|Bob", "Age of Villages|1|9|0|Bob", "Age of Villages|2|1|-5|Bob", "Age of Villages|3|1|0|" + new string('B', 400), "Age of Villages|4|1|0|<b>Bob</b>" };
            using (var fake = new UdpClient(new IPEndPoint(IPAddress.Any, Port + 1)))
            using (var looker = new LanSearch(Port + 1))
            {
                fake.Client.ReceiveTimeout = 5000;
                IPEndPoint from = null;
                Assert.AreEqual("Age of Villages", Encoding.UTF8.GetString(fake.Receive(ref from)));
                foreach (var answer in answers) { var data = Encoding.UTF8.GetBytes(answer); fake.Send(data, data.Length, from); }
                Assert.IsTrue(Within(5, () => looker.Games().Count > 0));
                Assert.AreEqual(1, looker.Games().Count);
                Assert.AreEqual("bBobb", looker.Games()[0].Host);
            }
        }

        [Test]
        public void AWholeMatchComesFromTheHostInOneLineAndNoneGoesToIt()
        {
            using (var host = LanLink.Host(out string error, Port + 2))
            using (var joiner = LanLink.Join("127.0.0.1", out string error2, Port + 2))
            {
                Assert.IsNull(error, error);
                Assert.IsNull(error2, error2);
                joiner.Send(0, "HELLO");
                Assert.AreEqual("HELLO", Next(host, 5));
                string match = new string('m', 300000);
                host.SendAll(match);
                Assert.AreEqual(match, Next(joiner, 5));
                joiner.Send(0, new string('x', LanLink.MaxLine + 10));
                Assert.IsNull(Next(host, 5), "a joiner that sends that much is cut off");
            }
        }

        [Test]
        public void AMachineThatFallsSilentIsNoticedAndOneThatOnlyWaitsIsNot()
        {
            using (var host = LanLink.Host(out _, Port + 3))
            using (var waits = LanLink.Join("127.0.0.1", out _, Port + 3))
            using (var asleep = new TcpClient("127.0.0.1", Port + 3))
            {
                Assert.IsTrue(asleep.Connected);
                waits.Send(0, "HELLO");
                Assert.IsTrue(Within(5, () => host.TryRead(out _, out string line) && line == "HELLO"));
                Assert.IsNull(Next(host, 25), "the silent one is let go");
                Assert.AreEqual("nothing came", Next(host, 3), "the other says it is there, though the game has nothing to say");
                Assert.IsFalse(waits.TryRead(out _, out _), "and hears that the host is");
            }
        }
    }
}
