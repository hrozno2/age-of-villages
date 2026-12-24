using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using AgeOfVillages.Sim;

namespace AgeOfVillages.View
{
    /// <summary>A game that somebody near hosts, as it says itself. No people: its match is on.</summary>
    public sealed class LanFound
    {
        public int Id, People;
        public MapLayout Map;
        public string Host, Address;
        public long HeardAt;
    }

    /// <summary>
    /// LAN: finds the games on the home network, so nobody has to type an address. Who looks for one calls out to every
    /// machine near once a second, and who hosts one answers. All of it runs on a thread of its own with a new socket every
    /// second: the picture never waits for it, and a late yes to the system's question about the local network still finds
    /// the game. Nothing here goes past the local network.
    /// </summary>
    public sealed class LanSearch : IDisposable
    {
        const string Head = "Age of Villages";
        const int MaxBytes = 300, MaxGames = 16, MostSilentMilliseconds = 3500;

        /// <summary>The host's own game, for those who look: "id|people|map|host's name". Null: this machine looks for one.</summary>
        public volatile string Offer;

        readonly int port;
        readonly List<LanFound> found = new List<LanFound>();
        readonly Stopwatch clock = Stopwatch.StartNew();
        volatile bool closed;

        public LanSearch(int port, string offer = null)
        {
            this.port = port;
            Offer = offer;
            new Thread(Run) { IsBackground = true, Name = "LAN search" }.Start();
        }

        public void Dispose() { closed = true; }

        /// <summary>The games heard of in the last few seconds.</summary>
        public List<LanFound> Games()
        {
            lock (found)
            {
                found.RemoveAll(g => clock.ElapsedMilliseconds - g.HeardAt > MostSilentMilliseconds);
                return new List<LanFound>(found);
            }
        }

        void Run()
        {
            // A host calls out once too: that is what makes a Mac ask for the local network while its person looks at the lobby.
            for (bool call = true; !closed; call = Offer == null)
            {
                try { Second(call); }
                catch (Exception) { Thread.Sleep(1000); } // no network, or not allowed yet: again with a new socket
            }
        }

        void Second(bool call)
        {
            using (var udp = new UdpClient(AddressFamily.InterNetwork))
            {
                udp.EnableBroadcast = true;
                udp.Client.Bind(new IPEndPoint(IPAddress.Any, Offer != null ? port : 0));
                if (call) foreach (var to in Everybody()) Tell(udp, Head, new IPEndPoint(to, port));
                for (long end = clock.ElapsedMilliseconds + 1000, left = 1000; left > 0 && !closed; left = end - clock.ElapsedMilliseconds)
                {
                    if (!udp.Client.Poll((int)left * 1000, SelectMode.SelectRead)) return;
                    IPEndPoint from = null;
                    byte[] data;
                    try { data = udp.Receive(ref from); }
                    catch (SocketException) { continue; } // Windows says so when nobody listens on a machine that was asked
                    if (data.Length > MaxBytes) continue;
                    string text = Encoding.UTF8.GetString(data), offer = Offer;
                    if (offer == null) Heard(text, from.Address.ToString());
                    else if (text == Head) Tell(udp, Head + "|" + offer, from);
                }
            }
        }

        static void Tell(UdpClient udp, string text, IPEndPoint to)
        {
            var data = Encoding.UTF8.GetBytes(text);
            try { udp.Send(data, data.Length, to); }
            catch (SocketException) { } // that network is down or not allowed: the others are still asked
        }

        void Heard(string text, string address)
        {
            var f = text.Split('|');
            if (f.Length != 5 || f[0] != Head || !Int(f[1], out int id) || !Int(f[2], out int people) || !Int(f[3], out int map)) return;
            if (people < 0 || people > LanGame.MaxPeople || !Enum.IsDefined(typeof(MapLayout), (MapLayout)map)) return;
            lock (found)
            {
                var game = found.Find(g => g.Id == id);
                if (game == null && found.Count >= MaxGames) return;
                if (game == null) found.Add(game = new LanFound { Id = id });
                game.People = people; game.Map = (MapLayout)map; game.Host = LanGame.CleanName(f[4]); game.Address = address; game.HeardAt = clock.ElapsedMilliseconds;
            }
        }

        static bool Int(string s, out int n) { return int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out n); }

        // This machine itself, and everybody on each network it is on.
        static List<IPAddress> Everybody()
        {
            var all = new List<IPAddress> { IPAddress.Loopback, IPAddress.Broadcast };
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                    foreach (var a in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (a.Address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(a.Address)) continue;
                        byte[] at = a.Address.GetAddressBytes(), mask = a.IPv4Mask.GetAddressBytes();
                        for (int i = 0; i < at.Length; i++) at[i] |= (byte)~mask[i];
                        all.Add(new IPAddress(at));
                    }
            }
            catch (Exception) { } // the first two still reach the usual home
            return all;
        }
    }
}
