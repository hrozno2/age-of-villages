using System;
using System.Collections.Generic;
using System.Globalization;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>What a LAN match is played on; the host's skirmish choices, the same on every machine.</summary>
    public sealed class LanSetup
    {
        public MapLayout Layout = MapLayout.Badlands;
        public int Seed = 1;
        /// <summary>By side (0 the red town, 1 the blue): faction and race ids, empty for none.</summary>
        public string[] Factions = { "", "" }, Races = { "", "" };
        public string Weather = "", BotLevel = "";
        /// <summary>The house rules, as the sim writes them ("gold_rush+eclipse"); empty for none.</summary>
        public string HouseRules = "";
        /// <summary>Big fights on both towns; team calls are open either way, as in a skirmish.</summary>
        public bool BigFights;
        /// <summary>The host switched the fog of war off, for everybody.</summary>
        public bool FogOff;
        /// <summary>Look only, by side: the outfit's "logo:name" (see <see cref="Banners"/>); empty for none.</summary>
        public string[] Banners = { "", "" };

        static string Clean(string s) { return (s ?? "").Replace(",", "").Replace("|", "").Replace(";", ""); }

        public string Write()
        {
            return string.Join(",", ((int)Layout).ToString(CultureInfo.InvariantCulture), Seed.ToString(CultureInfo.InvariantCulture),
                Clean(Factions[0]), Clean(Factions[1]), Clean(Races[0]), Clean(Races[1]), Clean(Weather), Clean(BotLevel), Clean(HouseRules), BigFights ? "1" : "0", Clean(Banners[0]), Clean(Banners[1]), FogOff ? "1" : "0");
        }

        public static LanSetup Parse(string text)
        {
            var p = (text ?? "").Split(',');
            if (p.Length < 8) return null;
            if (!int.TryParse(p[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int layout)) return null;
            if (!int.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int seed)) return null;
            if (!Enum.IsDefined(typeof(MapLayout), (MapLayout)layout) || MapGenerator.Seats((MapLayout)layout) > 2) return null; // LAN is two towns; the final battle is the campaign's
            return new LanSetup { Layout = (MapLayout)layout, Seed = seed, Factions = new[] { p[2], p[3] }, Races = new[] { p[4], p[5] }, Weather = p[6], BotLevel = p[7], HouseRules = p.Length > 8 ? p[8] : "", BigFights = p.Length > 9 && p[9] == "1", Banners = new[] { p.Length > 10 ? p[10] : "", p.Length > 11 ? p[11] : "" }, FogOff = p.Length > 12 && p[12] == "1" };
        }

        static string[] OrNull(string[] two) { return string.IsNullOrEmpty(two[0]) && string.IsNullOrEmpty(two[1]) ? null : two; }
        public string[] FactionsOrNull { get { return OrNull(Factions); } }
        public string[] RacesOrNull { get { return OrNull(Races); } }
    }

    public sealed class LanPeer
    {
        public int Id, Side, Conn;
        public string Name = "";
        public bool Gone;
    }

    /// <summary>
    /// LAN round: a network match for two to four people on the local network. One machine hosts and passes every
    /// line on; each person picks a side (the red town or the blue). People on the same side run that town together,
    /// and a side with nobody on it is played by the bot. Only orders cross the wire (see <see cref="Lockstep"/>).
    /// A LAN match is not saved and never paused.
    /// Lines: HELLO|name|version, WELCOME|id, NO|reason, SIDE|n, LOBBY|setup|id:side:name;..., START|setup|id:side:name;...,
    /// B|[machine|]bundle, DROP|machine|tick.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class LanGame
    {
        public enum Phase { None, Lobby, Playing }
        public const int MaxPeople = 4;

        public static Phase State { get; private set; }
        public static bool Playing { get { return State == Phase.Playing; } }
        public static bool IsHost { get { return link != null && link.IsHost; } }
        public static LanSetup Setup { get; private set; }
        public static readonly List<LanPeer> Peers = new List<LanPeer>();
        public static int LocalId { get; private set; }
        public static Lockstep Net { get; private set; }
        /// <summary>A line for the person: why a join failed, who left, who the match waits on, a split.</summary>
        public static string Status { get; private set; }
        /// <summary>Raised when the lobby's people or the status change.</summary>
        public static event Action Changed;
        /// <summary>Tests: start the match scene (default) or not.</summary>
        public static bool LoadScene = true;
        /// <summary>The port hosted on and joined at (tests use their own).</summary>
        public static int Port = LanLink.Port;

        static bool fresh;
        /// <summary>True once for each LAN match that begins: the match scene's runner takes it.</summary>
        public static bool TakeStart() { bool b = fresh && Playing && Net != null && Setup != null; fresh = false; return b; }

        static LanLink link;
        static int nextId;
        static string localName = "";
        static float stalledSince = -1f;
        /// <summary>The host drops a machine the match has waited on this long (unplugged, asleep); the others play on.</summary>
        public static float DropAfterSeconds = 60f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Clear(); Changed = null; LoadScene = true; DropAfterSeconds = 60f; Port = LanLink.Port; }

        static string version;
        /// <summary>The game's version and a mark of its rules' data: two test builds of one version may still differ.</summary>
        public static string Version { get { return version ?? (version = Application.version + "-" + Snapshot.Fingerprint(DefsLoader.Load()).Substring(0, 6)); } }

        public static LanPeer Local { get { return Find(LocalId); } }
        public static int LocalSide { get { var p = Local; return p != null ? p.Side : 0; } }

        static LanPeer Find(int id) { foreach (var p in Peers) if (p.Id == id) return p; return null; }
        static LanPeer ByConn(int conn) { foreach (var p in Peers) if (p.Conn == conn && p.Id != LocalId) return p; return null; }
        static int IndexOf(int id) { for (int i = 0; i < Peers.Count; i++) if (Peers[i].Id == id) return i; return -1; }

        static string CleanName(string n)
        {
            n = (n ?? "").Replace("|", "").Replace(";", "").Replace(":", "").Replace(",", "").Trim();
            if (n.Length > 16) n = n.Substring(0, 16);
            return n.Length == 0 ? "Player" : n;
        }

        static void Say(string status) { Status = status; Changed?.Invoke(); }

        // ---------------- Lobby ----------------

        public static bool Host(string name, LanSetup setup, int port = 0)
        {
            Leave();
            link = LanLink.Host(out string error, port > 0 ? port : Port);
            if (link == null) { Say(error); return false; }
            Setup = setup;
            localName = CleanName(name);
            LocalId = 0; nextId = 1;
            Peers.Add(new LanPeer { Id = 0, Side = 0, Conn = -1, Name = localName });
            State = Phase.Lobby;
            LanPump.Ensure();
            Say(null);
            return true;
        }

        public static bool Join(string address, string name, int port = 0)
        {
            Leave();
            link = LanLink.Join(address, out string error, port > 0 ? port : Port);
            if (link == null) { Say(error); return false; }
            localName = CleanName(name);
            LocalId = -1;
            State = Phase.Lobby;
            link.Send(0, "HELLO|" + localName + "|" + Version);
            LanPump.Ensure();
            Say("Joining...");
            return true;
        }

        /// <summary>This person's side in the lobby: 0 the red town, 1 the blue.</summary>
        public static void SetSide(int side)
        {
            if (State != Phase.Lobby || link == null) return;
            side = side == 1 ? 1 : 0;
            if (IsHost) { var me = Local; if (me != null) me.Side = side; BroadcastLobby(); }
            else link.Send(0, "SIDE|" + side);
        }

        static string PeerList()
        {
            var parts = new List<string>();
            foreach (var p in Peers) parts.Add(p.Id + ":" + p.Side + ":" + p.Name);
            return string.Join(";", parts);
        }

        static void ReadPeers(string text)
        {
            Peers.Clear();
            foreach (var one in text.Split(';'))
            {
                var f = one.Split(':');
                if (f.Length < 3) continue;
                Peers.Add(new LanPeer { Id = int.Parse(f[0], CultureInfo.InvariantCulture), Side = int.Parse(f[1], CultureInfo.InvariantCulture), Name = f[2], Conn = 0 });
            }
        }

        // Host: a line to everyone in the game (not to a connection that was never let in).
        static void ToPeers(string line, int exceptConn = -1)
        {
            if (link == null) return;
            foreach (var p in Peers) if (p.Id != LocalId && !p.Gone && p.Conn != exceptConn) link.Send(p.Conn, line);
        }

        static void BroadcastLobby()
        {
            ToPeers("LOBBY|" + Setup.Write() + "|" + PeerList());
            Say(null);
        }

        /// <summary>The host starts the match for everyone in the lobby.</summary>
        public static void StartMatch()
        {
            if (!IsHost || State != Phase.Lobby) return;
            ToPeers("START|" + Setup.Write() + "|" + PeerList());
            Begin();
        }

        static void Begin()
        {
            var sides = new int[Peers.Count];
            for (int i = 0; i < sides.Length; i++) sides[i] = Peers[i].Side;
            int me = IndexOf(LocalId);
            Net = new Lockstep(sides, me);
            Net.Send = line => { if (link == null) return; if (IsHost) ToPeers("B|" + me + "|" + line); else link.Send(0, "B|" + line); };
            State = Phase.Playing;
            fresh = true;
            stalledSince = -1f;
            Status = null;
            Changed?.Invoke();
            if (LoadScene) MatchLaunch.StartLan(Setup);
        }

        /// <summary>The match of the LAN game being played: the same on every machine.</summary>
        /// <summary>Look only: the match's outfit names and logos, from the host's line (side 0 the red town).</summary>
        public static void SetBanners()
        {
            AgeOfVillages.View.Banners.Clear();
            if (Setup == null || Setup.Banners == null) return;
            for (int side = 0; side < 2 && side < Setup.Banners.Length; side++) AgeOfVillages.View.Banners.Read(side, Setup.Banners[side]);
        }

        public static MatchSession NewSession(GameDefs defs)
        {
            return SessionFor(Setup, defs);
        }

        /// <summary>The session of a setup: the same on every machine that has the same line.</summary>
        public static MatchSession SessionFor(LanSetup lan, GameDefs defs)
        {
            ObjectiveChoice.Ensure();
            bool core = (HouseRules.Read(defs, lan.HouseRules) & HouseRule.Stream) != 0; // the core game has no powers
            return new MatchSession(lan.Layout, lan.Seed, MatchSession.DefaultTeamSize(lan.Layout), 0, defs, null, factions: lan.FactionsOrNull,
                botLevel: string.IsNullOrEmpty(lan.BotLevel) ? null : lan.BotLevel, races: lan.RacesOrNull, weather: string.IsNullOrEmpty(lan.Weather) ? null : lan.Weather, houseRules: lan.HouseRules,
                objective: lan.BigFights ? ObjectiveSystem.Fights : null, openCalls: true, hand: !core);
        }

        /// <summary>Whether anyone plays this side; a side with nobody is the bot's.</summary>
        public static bool AnyoneOn(int side) { foreach (var p in Peers) if (p.Side == side) return true; return false; }

        /// <summary>Leaves the lobby or the match and closes the wire. The match on screen carries on alone.</summary>
        public static void Leave()
        {
            if (link != null) { try { link.Dispose(); } catch (Exception) { } }
            link = null;
            if (Net != null) for (int i = 0; i < Peers.Count; i++) if (Peers[i].Id != LocalId) Net.Drop(i, Net.LastFrom(i) + 1);
            if (State != Phase.Playing) { Net = null; Peers.Clear(); Setup = null; }
            State = State == Phase.Playing ? Phase.Playing : Phase.None;
        }

        /// <summary>Ends the LAN match altogether (the next match is an ordinary one).</summary>
        public static void Clear()
        {
            State = Phase.None;
            Leave();
            Net = null; Peers.Clear(); Setup = null; Status = null;
        }

        // ---------------- The wire, every frame ----------------

        public static void Pump()
        {
            if (link == null) return;
            for (int guard = 0; guard < 2000 && link != null && link.TryRead(out int conn, out string line); guard++)
            {
                try { if (IsHost) HostRead(conn, line); else ClientRead(line); }
                catch (Exception e) { Debug.LogWarning("LAN: " + e.Message); }
            }
        }

        static void HostRead(int conn, string line)
        {
            var peer = ByConn(conn);
            if (line == null)
            {
                if (peer == null) return;
                if (State == Phase.Lobby) { Peers.Remove(peer); BroadcastLobby(); return; }
                int i = IndexOf(peer.Id);
                int from = Net.LastFrom(i) + 1;
                peer.Gone = true;
                Net.Drop(i, from);
                ToPeers("DROP|" + i + "|" + from);
                Say(peer.Name + " left the match.");
                return;
            }
            var p = line.Split(new[] { '|' }, 2);
            switch (p[0])
            {
                case "HELLO":
                {
                    if (peer != null) return; // it is in already: a second seat would never send orders
                    var f = (p.Length > 1 ? p[1] : "").Split('|');
                    string why = State != Phase.Lobby ? "The match has already started." : Peers.Count >= MaxPeople ? "The game is full." : null;
                    if (f.Length < 2 || f[1] != Version)
                    {
                        // Two versions would play two different matches. Both people are told, with both numbers.
                        string theirs = f.Length < 2 ? "an unknown version" : "version " + CleanName(f[1]);
                        why = "You have " + theirs + " of the game and the host has version " + Version + ". Both need the same one: the older copy has to update.";
                        if (State == Phase.Lobby) Say(CleanName(f[0]) + " could not join: they have " + theirs + ", you have version " + Version + ".");
                    }
                    if (why != null) { link.Send(conn, "NO|" + why); link.Close(conn); return; }
                    int id = nextId++;
                    // New people go to the side with fewer on it.
                    int on0 = 0, on1 = 0;
                    foreach (var q in Peers) { if (q.Side == 0) on0++; else on1++; }
                    Peers.Add(new LanPeer { Id = id, Conn = conn, Name = CleanName(f[0]), Side = on1 < on0 ? 1 : 0 });
                    link.Send(conn, "WELCOME|" + id);
                    BroadcastLobby();
                    break;
                }
                case "SIDE":
                    if (peer != null && State == Phase.Lobby) { peer.Side = p.Length > 1 && p[1] == "1" ? 1 : 0; BroadcastLobby(); }
                    break;
                case "B":
                    if (peer != null && Net != null && p.Length > 1)
                    {
                        int i = IndexOf(peer.Id);
                        Net.Receive(i, p[1]);
                        ToPeers("B|" + i + "|" + p[1], conn);
                    }
                    break;
            }
        }

        static void ClientRead(string line)
        {
            if (line == null)
            {
                if (State == Phase.Playing) { Leave(); Say("The host left. The bot rides for the others."); }
                else { Clear(); Say("The host closed the game."); }
                return;
            }
            var p = line.Split(new[] { '|' }, 3);
            switch (p[0])
            {
                case "WELCOME": LocalId = int.Parse(p[1], CultureInfo.InvariantCulture); Say(null); break;
                case "NO": { string why = p.Length > 1 ? p[1] : "The host said no."; Clear(); Say(why); break; }
                case "LOBBY":
                    if (p.Length < 3) break;
                    Setup = LanSetup.Parse(p[1]) ?? Setup;
                    ReadPeers(p[2]);
                    Say(null);
                    break;
                case "START":
                    if (p.Length < 3 || State != Phase.Lobby) break;
                    Setup = LanSetup.Parse(p[1]) ?? Setup;
                    ReadPeers(p[2]);
                    if (Setup != null && IndexOf(LocalId) >= 0) Begin();
                    break;
                case "B":
                    if (Net != null && p.Length >= 3) Net.Receive(int.Parse(p[1], CultureInfo.InvariantCulture), p[2]);
                    break;
                case "DROP":
                    if (Net != null && p.Length >= 3)
                    {
                        int i = int.Parse(p[1], CultureInfo.InvariantCulture);
                        Net.Drop(i, int.Parse(p[2], CultureInfo.InvariantCulture));
                        if (i >= 0 && i < Peers.Count) { Peers[i].Gone = true; Say(Peers[i].Name + " left the match."); }
                    }
                    break;
            }
        }

        // ---------------- In the match ----------------

        /// <summary>Steps the match one tick when every machine's orders are in; keeps the "waiting for" line.</summary>
        public static bool TryStep(MatchSession session)
        {
            if (Net == null) return false;
            bool stepped = Net.TryStep(session);
            if (Net.DesyncPeer >= 0 && (Status == null || !Status.StartsWith("Out of step")))
                Say("Out of step with " + NameOf(Net.DesyncPeer) + " since tick " + Net.DesyncTick + ". The matches differ.");
            if (stepped) { if (stalledSince >= 0f && Status != null && Status.StartsWith("Waiting")) Say(null); stalledSince = -1f; return true; }
            if (session.Match.State.Winner != Winner.None) return false;
            if (stalledSince < 0f) stalledSince = Time.realtimeSinceStartup;
            float stalled = Time.realtimeSinceStartup - stalledSince;
            int late = Net.WaitingFor(session.Match.State.Tick);
            string who = "Waiting for " + NameOf(late) + "...";
            if (stalled > 0.7f && Status != who && Net.DesyncPeer < 0) Say(who);
            if (IsHost && late >= 0 && stalled > DropAfterSeconds) link.Close(Peers[late].Conn); // read back as a machine that left
            return false;
        }

        static string NameOf(int index) { return index >= 0 && index < Peers.Count ? Peers[index].Name : "another player"; }
    }

    /// <summary>Empties the wire every frame, in the menu and in the match alike.</summary>
    public sealed class LanPump : MonoBehaviour
    {
        static LanPump instance;

        public static void Ensure()
        {
            if (instance != null) return;
            var go = new GameObject("LAN pump");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<LanPump>();
        }

        void Update() { LanGame.Pump(); }

        void OnApplicationQuit() { LanGame.Clear(); }
    }
}
