using System;
using System.Collections.Generic;
using System.Globalization;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// LAN round: lockstep for one machine of a network match. Every machine runs the same match and sends only its
    /// player's orders. An order given while the match stands at tick T is put in this machine's bundle for tick
    /// T + Delay; a machine steps tick T only once it holds every machine's bundle for T, and applies them in machine
    /// order, so all matches stay the same. Every CheckEvery ticks a bundle also carries the match checksum, and a
    /// difference is reported as <see cref="DesyncPeer"/>. A machine that left is dropped from an agreed tick on.
    /// When somebody comes back, or two machines differ, every machine loads the host's match and a new lockstep starts
    /// at its tick.
    /// No sockets here: <see cref="Send"/> hands out the lines to send and <see cref="Receive"/> takes the others'.
    /// </summary>
    public sealed class Lockstep
    {
        public const int DefaultDelay = 3, CheckEvery = 20;
        public const char Sep = '\u001f';

        public readonly int Peers, Local, Delay;
        /// <summary>A sealed bundle of this machine, to send to every other machine: "tick|checkTick|checksum|orders".</summary>
        public Action<string> Send;
        /// <summary>The first machine whose checksum differed from this one's, and the tick; -1 while in step.</summary>
        public int DesyncPeer = -1, DesyncTick = -1;

        readonly int[] sideOf;
        readonly Dictionary<long, string[]> bundles = new Dictionary<long, string[]>();
        readonly bool[] dropped;
        readonly int[] droppedFrom, last;
        readonly List<string> pending = new List<string>();
        readonly Dictionary<int, ulong> sums = new Dictionary<int, ulong>();
        readonly Dictionary<long, ulong> theirs = new Dictionary<long, ulong>();
        readonly int start;
        int sealedThrough;
        static readonly string[] None = new string[0];

        /// <param name="sideOfPeer">The side (player index) each machine plays; an order for another side is ignored.</param>
        /// <param name="start">The tick every machine's match stands at: 0, or the host's when a match goes on from there.</param>
        /// <param name="before">This machine's lockstep until now: its person's orders from that tick on go along.</param>
        public Lockstep(int[] sideOfPeer, int local, int delay = DefaultDelay, int start = 0, Lockstep before = null)
        {
            Peers = sideOfPeer.Length; Local = local; Delay = Math.Max(1, delay);
            sideOf = (int[])sideOfPeer.Clone();
            dropped = new bool[Peers];
            droppedFrom = new int[Peers];
            last = new int[Peers];
            this.start = start;
            for (int p = 0; p < Peers; p++) last[p] = start + Delay - 1;
            sealedThrough = start + Delay - 1; // the first Delay ticks have no orders from anyone
            if (before == null) return;
            for (int t = start; t <= before.sealedThrough; t++) if (before.bundles.TryGetValue(Key(before.Local, t), out var mine)) pending.AddRange(mine);
            pending.AddRange(before.pending);
        }

        static long Key(int peer, int tick) { return (long)tick * 16 + peer; }

        /// <summary>An order from this machine's player; it is applied Delay ticks from now on every machine.</summary>
        public void Add(Command c) { if (c != null) pending.Add(CommandText.Write(c)); }

        bool Has(int peer, int tick)
        {
            if (tick < start + Delay) return true;
            if (dropped[peer] && tick >= droppedFrom[peer]) return true;
            return bundles.ContainsKey(Key(peer, tick));
        }

        /// <summary>The machine the match is waiting on to step this tick, or -1.</summary>
        public int WaitingFor(int tick)
        {
            for (int p = 0; p < Peers; p++) if (!Has(p, tick)) return p;
            return -1;
        }

        public bool IsDropped(int peer) { return dropped[peer]; }

        /// <summary>The highest tick a bundle of this machine has arrived for, used already or not: a slower machine may still have to use it.</summary>
        public int LastFrom(int peer) { return last[peer]; }

        /// <summary>The machine left: from this tick on it has no orders.</summary>
        public void Drop(int peer, int fromTick)
        {
            if (peer < 0 || peer >= Peers || dropped[peer]) return;
            dropped[peer] = true;
            droppedFrom[peer] = fromTick;
        }

        /// <summary>A bundle line from another machine (as given to its <see cref="Send"/>).</summary>
        public void Receive(int peer, string line)
        {
            if (peer < 0 || peer >= Peers || peer == Local || line == null) return;
            var parts = line.Split(new[] { '|' }, 4);
            if (parts.Length < 4) return;
            if (!int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int tick)) return;
            if (tick != last[peer] + 1) return; // bundles come in order, one a tick: anything else would hold up or split the match
            int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int checkTick);
            ulong.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out ulong sum);
            last[peer] = tick;
            bundles[Key(peer, tick)] = parts[3].Length == 0 ? None : parts[3].Split(Sep);
            if (checkTick >= 0)
            {
                if (sums.TryGetValue(checkTick, out ulong mine)) Compare(peer, checkTick, mine, sum);
                else theirs[Key(peer, checkTick)] = sum;
            }
        }

        void Compare(int peer, int tick, ulong mine, ulong other)
        {
            if (mine != other && DesyncPeer < 0) { DesyncPeer = peer; DesyncTick = tick; }
        }

        /// <summary>
        /// Steps the match one tick if every machine's orders for it are here: seals and sends this machine's bundle
        /// for Delay ticks ahead (once a tick), applies everyone's orders in machine order and ticks. False while waiting.
        /// </summary>
        public bool TryStep(MatchSession s)
        {
            int t = s.Match.State.Tick;
            if (s.Match.State.Winner != Winner.None) return false;
            if (sealedThrough < t + Delay)
            {
                int checkTick = -1; ulong sum = 0;
                if (t % CheckEvery == 0)
                {
                    checkTick = t; sum = s.Match.Checksum();
                    sums[t] = sum;
                    for (int p = 0; p < Peers; p++)
                        if (theirs.TryGetValue(Key(p, t), out ulong other)) { Compare(p, t, sum, other); theirs.Remove(Key(p, t)); }
                    sums.Remove(t - CheckEvery * 8);
                }
                var mine = pending.Count == 0 ? None : pending.ToArray();
                pending.Clear();
                sealedThrough = t + Delay;
                last[Local] = sealedThrough;
                bundles[Key(Local, sealedThrough)] = mine;
                Send?.Invoke(sealedThrough.ToString(CultureInfo.InvariantCulture) + "|" + checkTick.ToString(CultureInfo.InvariantCulture) + "|"
                    + sum.ToString(CultureInfo.InvariantCulture) + "|" + string.Join(Sep.ToString(), mine));
            }
            for (int p = 0; p < Peers; p++) if (!Has(p, t)) return false;
            for (int p = 0; p < Peers; p++)
            {
                long k = Key(p, t);
                if (!bundles.TryGetValue(k, out var orders)) continue;
                for (int i = 0; i < orders.Length; i++)
                {
                    Command c;
                    try { c = CommandText.Parse(orders[i]); } catch (Exception) { continue; }
                    if (c.Player == sideOf[p]) s.Enqueue(c);
                }
                bundles.Remove(p == Local ? Key(p, t - Delay) : k); // its own stay a little longer: this machine may be Delay ticks ahead of the host
            }
            // A side with nobody (left) on it is the bot's, from the same tick on every machine.
            bool on0 = false, on1 = false;
            for (int p = 0; p < Peers; p++)
            {
                if (dropped[p] && t >= droppedFrom[p]) continue;
                if (sideOf[p] == 0) on0 = true; else on1 = true;
            }
            s.EnemyBotOff = on1;
            s.BotPlaysHuman = !on0;
            s.Step();
            return true;
        }
    }
}
