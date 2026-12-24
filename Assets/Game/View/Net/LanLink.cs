using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace AgeOfVillages.View
{
    /// <summary>
    /// LAN round: the wire. One machine hosts (listens on <see cref="Port"/>), the others join it by address; text
    /// lines go both ways over TCP. Reading happens on background threads and lands in a queue the game empties on its
    /// own thread (<see cref="TryRead"/>); a null line means that connection closed. Local network only: nothing here
    /// talks to any other machine than the ones that connect.
    /// </summary>
    public sealed class LanLink : IDisposable
    {
        public const int Port = 47770;
        /// <summary>The longest line taken from another machine; one that sends a longer one is cut off.</summary>
        public const int MaxLine = 64 * 1024;
        // A machine that stops reading (asleep, unplugged) holds the game up this long at most, then it is cut off.
        const int SendMilliseconds = 3000;

        sealed class Conn
        {
            public int Id;
            public TcpClient Client;
            public StreamWriter Out;
            public volatile bool Closed;
        }

        public bool IsHost { get; private set; }
        readonly ConcurrentQueue<KeyValuePair<int, string>> inbox = new ConcurrentQueue<KeyValuePair<int, string>>();
        readonly Dictionary<int, Conn> conns = new Dictionary<int, Conn>();
        TcpListener listener;
        int nextId = 1;
        volatile bool closed;

        /// <summary>Starts hosting; null with the reason when the port cannot be opened.</summary>
        public static LanLink Host(out string error, int port = Port)
        {
            error = null;
            var link = new LanLink { IsHost = true };
            try
            {
                link.listener = new TcpListener(IPAddress.Any, port);
                link.listener.Start();
            }
            catch (Exception e) { error = "Could not host: " + e.Message; return null; }
            var t = new Thread(link.AcceptLoop) { IsBackground = true, Name = "LAN accept" };
            t.Start();
            return link;
        }

        /// <summary>Joins a host (connection id 0); null with the reason when it cannot be reached in three seconds.</summary>
        public static LanLink Join(string address, out string error, int port = Port)
        {
            error = null;
            var link = new LanLink();
            try
            {
                var client = new TcpClient();
                var wait = client.BeginConnect(address.Trim(), port, null, null);
                if (!wait.AsyncWaitHandle.WaitOne(3000)) { client.Close(); error = "No answer from " + address + "."; return null; }
                client.EndConnect(wait);
                link.Adopt(client, 0);
            }
            catch (Exception e) { error = "Could not join " + address + ": " + e.Message; return null; }
            return link;
        }

        void AcceptLoop()
        {
            while (!closed)
            {
                TcpClient client;
                try { client = listener.AcceptTcpClient(); }
                catch (Exception) { return; }
                int id;
                lock (conns) id = nextId++;
                try { Adopt(client, id); } catch (Exception) { client.Close(); } // gone again already: the next one can still join
            }
        }

        void Adopt(TcpClient client, int id)
        {
            client.NoDelay = true;
            client.SendTimeout = SendMilliseconds;
            var stream = client.GetStream();
            var conn = new Conn { Id = id, Client = client, Out = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" } };
            lock (conns) conns[id] = conn;
            var reader = new StreamReader(stream, new UTF8Encoding(false));
            var t = new Thread(() =>
            {
                try
                {
                    string line;
                    while (!closed && (line = ReadLine(reader)) != null) inbox.Enqueue(new KeyValuePair<int, string>(id, line));
                }
                catch (Exception) { }
                conn.Closed = true;
                inbox.Enqueue(new KeyValuePair<int, string>(id, null));
            }) { IsBackground = true, Name = "LAN read " + id };
            t.Start();
        }

        // The next line, or null when the other end closed or sends more than any order of the game needs.
        static string ReadLine(StreamReader reader)
        {
            var text = new StringBuilder();
            for (int c = reader.Read(); c >= 0 && text.Length < MaxLine; c = reader.Read())
            {
                if (c == '\n') return text.ToString();
                text.Append((char)c);
            }
            return null;
        }

        /// <summary>The next line that arrived, with the connection it came on; a null line means it closed.</summary>
        public bool TryRead(out int conn, out string line)
        {
            if (inbox.TryDequeue(out var kv)) { conn = kv.Key; line = kv.Value; return true; }
            conn = -1; line = null;
            return false;
        }

        public void Send(int conn, string line)
        {
            Conn c;
            lock (conns) if (!conns.TryGetValue(conn, out c)) return;
            if (c.Closed) return;
            try { lock (c) c.Out.WriteLine(line); }
            catch (Exception) { c.Closed = true; c.Client.Close(); } // its reader ends too, and the game hears that it left
        }

        public void SendAll(string line, int except = -1)
        {
            int[] ids;
            lock (conns) { ids = new int[conns.Count]; conns.Keys.CopyTo(ids, 0); }
            foreach (int id in ids) if (id != except) Send(id, line);
        }

        public void Close(int conn)
        {
            Conn c;
            lock (conns) { if (!conns.TryGetValue(conn, out c)) return; conns.Remove(conn); }
            try { c.Client.Close(); } catch (Exception) { }
        }

        public void Dispose()
        {
            closed = true;
            try { if (listener != null) listener.Stop(); } catch (Exception) { }
            Conn[] all;
            lock (conns) { all = new Conn[conns.Count]; conns.Values.CopyTo(all, 0); conns.Clear(); }
            foreach (var c in all) try { c.Client.Close(); } catch (Exception) { }
        }

        /// <summary>This machine's addresses on the local network, for the host to read out.</summary>
        public static List<string> LocalAddresses()
        {
            var list = new List<string>();
            try
            {
                foreach (var ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up) continue;
                    foreach (var a in ni.GetIPProperties().UnicastAddresses)
                        {
                        if (a.Address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(a.Address)) continue;
                        string text = a.Address.ToString();
                        if (text.StartsWith("169.254.")) continue; // self-assigned: nobody can join there
                        if (!list.Contains(text)) list.Add(text);
                    }
                }
            }
            catch (Exception) { }
            return list;
        }
    }
}
