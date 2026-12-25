using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>What a LAN match is played on; the host's skirmish choices, the same on every machine.</summary>
    public sealed class LanSetup
    {
        public MapLayout Layout = MapLayout.Badlands;
        public int Seed = 1;
        /// <summary>By side (0 the first town, 1 the second): faction and race ids, empty for none.</summary>
        public string[] Factions = { "", "" }, Races = { "", "" };
        public string Weather = "", BotLevel = "";
        /// <summary>The host switched the fog of war off, for everybody.</summary>
        public bool FogOff;
        /// <summary>Look only, by side: the outfit's "logo:name" (see <see cref="Banners"/>); empty for none.</summary>
        public string[] Banners = { "", "" };

        static string Clean(string s) { return (s ?? "").Replace(",", "").Replace("|", "").Replace(";", ""); }

        public string Write()
        {
            return string.Join(",", ((int)Layout).ToString(CultureInfo.InvariantCulture), Seed.ToString(CultureInfo.InvariantCulture),
                Clean(Factions[0]), Clean(Factions[1]), Clean(Races[0]), Clean(Races[1]), Clean(Weather), Clean(BotLevel), Clean(Banners[0]), Clean(Banners[1]), FogOff ? "1" : "0");
        }

        public static LanSetup Parse(string text)
        {
            var p = (text ?? "").Split(',');
            if (p.Length < 8) return null;
            if (!int.TryParse(p[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int layout)) return null;
            if (!int.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int seed)) return null;
            if (seed < 0 || !Enum.IsDefined(typeof(MapLayout), (MapLayout)layout) || MapGenerator.Seats((MapLayout)layout) > 2) return null; // LAN is two towns; the final battle is the campaign's
            return new LanSetup { Layout = (MapLayout)layout, Seed = seed, Factions = new[] { p[2], p[3] }, Races = new[] { p[4], p[5] }, Weather = p[6], BotLevel = p[7], Banners = new[] { p.Length > 8 ? p[8] : "", p.Length > 9 ? p[9] : "" }, FogOff = p.Length > 10 && p[10] == "1" };
        }

        /// <summary>Whether this game has every people, faction, bot and weather named in it (a map's weather is always its own).</summary>
        public bool Known(GameDefs d)
        {
            foreach (var id in Races) if (id.Length > 0 && !d.races.races.Exists(r => r.id == id)) return false;
            foreach (var id in Factions) if (id.Length > 0 && BuildBoard.OfFaction(d, id) < 0 && !d.factions.factions.Exists(f => f.id == id)) return false;
            if (BotLevel.Length > 0 && BotLevels.Get(d, BotLevel) == null) return false;
            return Weather.Length == 0 || Weather == MapCatalog.Weather(d, Layout);
        }

        static string[] OrNull(string[] two) { return string.IsNullOrEmpty(two[0]) && string.IsNullOrEmpty(two[1]) ? null : two; }
        public string[] FactionsOrNull { get { return OrNull(Factions); } }
        public string[] RacesOrNull { get { return OrNull(Races); } }
    }

    public enum LanSeat { Here, Away, Gone }

    public sealed class LanPeer
    {
        public int Id, Side, Conn;
        public string Name = "";
        /// <summary>In a match: here; away (the connection broke and the match waits); gone (it goes on without them until they come back).</summary>
        public LanSeat Seat;
        /// <summary>Known to the host: the people they picked, their outfit's "logo:name", and the number that gives them their own seat back.</summary>
        public string Race = "", Faction = "", Banner = "";
        public int Key;
    }

    /// <summary>
    /// LAN round: a network match for two to four people on the local network. One machine hosts and passes every
    /// line on; each person picks a side (the first town or the second). People on the same side run that town together,
    /// and a side with nobody on it is played by the bot. Only orders cross the wire (see <see cref="Lockstep"/>), except
    /// when somebody comes back or two machines differ: then every machine goes on from the host's match, sent as a save.
    /// A LAN match is never paused, and after it everybody is in the lobby again.
    /// To the host: HELLO|name|version|key, MINE|race|logo:outfit|name|faction, SIDE|n, B|round|bundle, BYE.
    /// From the host: WELCOME|id|key, NO|reason, LOBBY|setup|people, START|round|setup|people, B|machine|bundle,
    /// AWAY|machine, DROP|machine|tick, STATE|round|setup|people|line|save, BYE. People are id:side:name:seat;...
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class LanGame
    {
        public enum Phase { None, Lobby, Playing }
        public static Phase State { get; private set; }
        public static bool Playing { get { return State == Phase.Playing; } }
        public static bool IsHost { get { return link != null && link.IsHost; } }
        public static LanSetup Setup { get; private set; }
        public static readonly List<LanPeer> Peers = new List<LanPeer>();
        public static int LocalId { get; private set; }
        public static Lockstep Net { get; private set; }
        /// <summary>A line for the person: why a join failed, who left, who the match waits on, why it goes on from the host's.</summary>
        public static string Status { get; private set; }
        /// <summary>Raised when the lobby's people or the status change.</summary>
        public static event Action Changed;
        /// <summary>Tests: start the match scene (default) or not.</summary>
        public static bool LoadScene = true;
        /// <summary>The port hosted on and joined at (tests use their own); the search uses the next one.</summary>
        public static int Port = LanLink.Port;

        static bool fresh;
        /// <summary>True once for each LAN match that begins: the match scene's runner takes it.</summary>
        public static bool TakeStart() { bool b = fresh && Playing && Net != null && Setup != null; fresh = false; return b; }

        static MatchSession resumed;
        /// <summary>The host's match waits here for this machine's runner, which goes on from it.</summary>
        public static bool Resumed { get { return resumed != null; } }
        public static MatchSession TakeResumed() { var s = resumed; resumed = null; return s; }

        static LanLink link;
        static LanSearch search;
        static int gameId, nextId, round, key;
        static string localName = "", botRace = "", botFaction = "", botBanner = "";
        static string why; // host: the line everybody reads when the match goes on from the host's; set, the next step sends it
        static string held; // the host is in the lobby again, or further, while this machine's match still runs
        static float stalledSince = -1f, repairedAt = float.MinValue;
        /// <summary>How long a match waits for somebody whose connection broke; twice as long for one that is still
        /// connected, who may be loading. Then it goes on without them.</summary>
        public static float DropAfterSeconds = 30f;
        // Two machines that differ again right after a repair play on for this long before the next one.
        const float RepairSeconds = 30f;

        // The way to the host, on a joiner: its address, and the call that is being made to it on another thread.
        static string address;
        static Task<LanLink> dial;
        static float dialUntil, nextDial;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Clear(); Changed = null; LoadScene = true; DropAfterSeconds = 30f; Port = LanLink.Port; }

        static GameDefs data;
        // The game's data as every new match gets it: for its fingerprint and for the names a host may send.
        static GameDefs Data { get { return data ?? (data = DefsLoader.Load()); } }
        static string version;
        /// <summary>The game's version and a mark of its rules' data: two test builds of one version may still differ.</summary>
        public static string Version { get { return version ?? (version = Application.version + "-" + Snapshot.Fingerprint(Data).Substring(0, 6)); } }

        public static LanPeer Local { get { return Peers.Find(p => p.Id == LocalId); } }
        public static int LocalSide { get { var p = Local; return p != null ? p.Side : 0; } }
        /// <summary>The first person on a side: they pick its people and its flag. Null: the bot has it.</summary>
        public static LanPeer First(int side) { return Peers.Find(p => p.Side == side && p.Seat != LanSeat.Gone); }

        // A line from another machine as this one shows it: no markup, no essay.
        static string Plain(string s) { s = s.Replace("<", "").Replace(">", ""); return s.Length > 300 ? s.Substring(0, 300) : s; }

        static void Say(string status) { Status = status; Changed?.Invoke(); }

        // ---------------- Lobby ----------------

        /// <summary>Opens a lobby. The setup's first race and flag are the host's own, the second a rival bot's.</summary>
        public static bool Host(string name, LanSetup setup)
        {
            Clear();
            link = LanLink.Host(out string error, Port);
            if (link == null) { Say(error); return false; }
            Setup = setup;
            botRace = setup.Races[1]; botFaction = setup.Factions[1]; botBanner = setup.Banners[1];
            LocalId = 0; nextId = 1;
            gameId = Environment.TickCount & 0xffffff;
            Peers.Add(new LanPeer { Id = 0, Name = LanLink.CleanName(name), Race = setup.Races[0], Faction = setup.Factions[0], Banner = setup.Banners[0] });
            State = Phase.Lobby;
            search = new LanSearch(Port + 1, Offer());
            LanPump.Ensure();
            Say(null);
            return true;
        }

        static string Offer() { return gameId + "|" + (Playing ? 0 : Peers.Count) + "|" + (int)Setup.Layout + "|" + Peers[0].Name; }

        /// <summary>The games hosted on this network. The first call starts the search; joining one, or <see cref="Clear"/>, ends it.</summary>
        public static List<LanFound> Look()
        {
            if (State != Phase.None) return new List<LanFound>();
            if (search == null) search = new LanSearch(Port + 1);
            return search.Games();
        }

        /// <summary>Calls the host until it answers or half a minute is over (<see cref="Status"/> says which); the picture never waits for it.</summary>
        public static void Join(string to, string name)
        {
            if (State != Phase.None) Clear();
            HangUp();
            address = to;
            localName = LanLink.CleanName(name);
            LocalId = -1;
            dialUntil = Time.realtimeSinceStartup + DropAfterSeconds;
            nextDial = 0f;
            LanPump.Ensure();
            Say("Joining...");
        }

        // The call is made on another thread, and again every second: a Mac lets nobody through before its person has said
        // yes to the question about the local network, and in a match the host may be back in a moment.
        static void Dial()
        {
            float now = Time.realtimeSinceStartup;
            if (dial == null)
            {
                if (now > dialUntil) { NoAnswer(); return; }
                if (now < nextDial) return;
                nextDial = now + 1f;
                string to = address; int port = Port;
                dial = Task.Run(() => LanLink.Join(to, out _, port));
                return;
            }
            if (!dial.IsCompleted) return;
            var done = dial;
            dial = null;
            link = done.Result;
            if (link != null) link.Send(0, "HELLO|" + localName + "|" + Version + "|" + key);
        }

        static void NoAnswer()
        {
            string to = address;
            if (Playing) { Leave(); Say("The host cannot be reached any more. The bot rides for the others."); }
            else { Clear(); Say("No answer from " + to + ". Are you on the same Wi-Fi, and does the host's firewall allow the game?"); }
        }

        static void HangUp()
        {
            if (link != null) link.Dispose();
            if (dial != null) dial.ContinueWith(t => { if (t.Result != null) t.Result.Dispose(); }); // nobody waits for this call any more
            link = null; dial = null; address = null;
        }

        /// <summary>What this person rides with: their people, their outfit's "logo:name" and their own name. The host is told.</summary>
        public static void SetMine(string race, string banner, string name, string faction = "")
        {
            localName = LanLink.CleanName(name);
            if (State != Phase.Lobby || link == null) return;
            if (IsHost) { Picked(Local, race, banner, name, faction); BroadcastLobby(); }
            else link.Send(0, "MINE|" + race + "|" + banner + "|" + localName + "|" + faction);
        }

        // Host: what a person says they ride with. A people or a logo the game does not have is not taken.
        static void Picked(LanPeer p, string race, string banner, string name, string faction)
        {
            if (Data.races.races.Exists(r => r.id == race)) p.Race = race;
            p.Faction = FactionCards.FindOrFirst(Data, p.Race, faction).id; // always one of its people's
            if (Banners.Parse(banner, out string logo, out string outfit)) p.Banner = logo + ":" + outfit;
            p.Name = Unique(name, p);
        }

        // Host: two people of one name are told apart by a number.
        static string Unique(string name, LanPeer self)
        {
            name = LanLink.CleanName(name);
            string one = name;
            for (int n = 2; Peers.Exists(p => p != self && p.Name == one); n++) one = name.Substring(0, Math.Min(name.Length, 14)) + " " + n;
            return one;
        }

        /// <summary>This person's side in the lobby: 0 the first town, 1 the second.</summary>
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
            foreach (var p in Peers) parts.Add(p.Id + ":" + p.Side + ":" + p.Name + ":" + (int)p.Seat);
            return string.Join(";", parts);
        }

        static void ReadPeers(string text)
        {
            var read = new List<LanPeer>();
            foreach (var one in text.Split(';'))
            {
                var f = Parts(one, ':', 4);
                read.Add(new LanPeer { Id = Int(f[0]), Side = f[1] == "1" ? 1 : 0, Name = LanLink.CleanName(f[2]), Seat = f[3] == "2" ? LanSeat.Gone : f[3] == "1" ? LanSeat.Away : LanSeat.Here });
            }
            if (read.Count > LanLink.MaxPeople || !read.Exists(p => p.Id == LocalId)) throw new FormatException("a list of people that cannot be right");
            Peers.Clear();
            Peers.AddRange(read);
        }

        static LanSetup ReadSetup(string text)
        {
            var s = LanSetup.Parse(text);
            if (s == null || !s.Known(Data)) throw new FormatException("a match this game does not have");
            return s;
        }

        static int Int(string s) { return int.Parse(s, CultureInfo.InvariantCulture); }

        static string[] Parts(string text, char sep, int n)
        {
            var f = text.Split(new[] { sep }, n);
            if (f.Length < n) throw new FormatException("a line cut short");
            return f;
        }

        // Host: a line to everyone in the game (not to a connection that was never let in).
        static void ToPeers(string line, int exceptConn = -1)
        {
            if (link == null) return;
            foreach (var p in Peers) if (p.Id != LocalId && p.Seat == LanSeat.Here && p.Conn != exceptConn) link.Send(p.Conn, line);
        }

        static void BroadcastLobby()
        {
            for (int side = 0; side < 2; side++)
            {
                var first = First(side);
                Setup.Races[side] = first != null && first.Race.Length > 0 ? first.Race : botRace;
                Setup.Factions[side] = first != null && first.Faction.Length > 0 ? first.Faction : botFaction;
                Setup.Banners[side] = first != null && first.Banner.Length > 0 ? first.Banner : botBanner;
            }
            search.Offer = Offer();
            ToPeers("LOBBY|" + Setup.Write() + "|" + PeerList());
            Say(null);
        }

        /// <summary>The host starts the match for everyone in the lobby.</summary>
        public static void StartMatch()
        {
            if (!IsHost || State != Phase.Lobby) return;
            round++;
            ToPeers("START|" + round + "|" + Setup.Write() + "|" + PeerList());
            Begin(0);
            Open();
            search.Offer = Offer();
        }

        // This machine's lockstep from a tick of the match on. Who is gone gives no orders: the bot has their town when
        // nobody else is on it.
        static void Begin(int tick)
        {
            var sides = new int[Peers.Count];
            for (int i = 0; i < sides.Length; i++) sides[i] = Peers[i].Side;
            int me = Peers.FindIndex(p => p.Id == LocalId), now = round;
            Net = new Lockstep(sides, me, start: tick, before: Net);
            for (int i = 0; i < sides.Length; i++) if (Peers[i].Seat == LanSeat.Gone) Net.Drop(i, tick);
            Net.Send = line => { if (link == null) return; if (IsHost) ToPeers("B|" + me + "|" + line); else link.Send(0, "B|" + now + "|" + line); };
            State = Phase.Playing;
            fresh = true;
            stalledSince = -1f;
            Status = null;
            Changed?.Invoke();
        }

        // Into the match scene, from the menu behind its loading screen.
        static void Open()
        {
            if (!LoadScene) return;
            var menu = UnityEngine.Object.FindAnyObjectByType<MainMenu>();
            if (menu != null) menu.RideOutLan(); else MatchLaunch.StartLan(Setup);
        }

        /// <summary>Look only: the match's outfit names and logos, from the host's line (side 0 the first town).</summary>
        public static void SetBanners()
        {
            Banners.Clear();
            for (int side = 0; side < 2; side++) Banners.Read(side, Setup.Banners[side]);
        }

        /// <summary>The match of the LAN game being played: the same on every machine.</summary>
        public static MatchSession NewSession(GameDefs defs)
        {
            return SessionFor(Setup, defs);
        }

        /// <summary>The session of a setup: the same on every machine that has the same line.</summary>
        public static MatchSession SessionFor(LanSetup lan, GameDefs defs)
        {
            return new MatchSession(lan.Layout, lan.Seed, MatchSession.DefaultTeamSize(lan.Layout), 0, defs, null, factions: lan.FactionsOrNull,
                botLevel: string.IsNullOrEmpty(lan.BotLevel) ? null : lan.BotLevel, races: lan.RacesOrNull, weather: string.IsNullOrEmpty(lan.Weather) ? null : lan.Weather, houseRules: Stream.Id);
        }

        /// <summary>Leaves the lobby or the match and closes the wire. The match on screen carries on alone.</summary>
        public static void Leave()
        {
            if (IsHost) ToPeers("BYE"); else if (link != null) link.Send(0, "BYE");
            HangUp();
            if (search != null) search.Dispose();
            search = null; why = null; held = null;
            if (Net != null) for (int i = 0; i < Peers.Count; i++) if (Peers[i].Id != LocalId) Net.Drop(i, Net.LastFrom(i) + 1);
            if (State == Phase.Playing) return;
            Net = null; Peers.Clear(); Setup = null; State = Phase.None;
        }

        /// <summary>Ends the LAN match altogether (the next match is an ordinary one).</summary>
        public static void Clear()
        {
            State = Phase.None;
            Leave();
            resumed = null; Status = null; round = 0; key = 0; repairedAt = float.MinValue;
        }

        // ---------------- The wire, every frame ----------------

        public static void Pump()
        {
            if (link == null && address != null) Dial();
            for (int guard = 0; guard < 2000 && held == null && link != null && link.TryRead(out int conn, out string line); guard++)
            {
                try { if (IsHost) HostRead(conn, line ?? "", line == null); else ClientRead(line ?? "", line == null); }
                catch (Exception e) { Debug.LogWarning("LAN: " + e.Message); }
            }
        }

        static void HostRead(int conn, string line, bool closed)
        {
            var peer = Peers.Find(p => p.Conn == conn && p.Seat == LanSeat.Here && p.Id != LocalId);
            Cut(line, out string what, out string rest);
            if (what == "HELLO" && peer == null) { Hello(conn, rest.Split('|')); return; }
            if (peer == null) return; // never let in, or let go
            if (closed || what == "BYE")
            {
                if (State == Phase.Lobby) { Peers.Remove(peer); BroadcastLobby(); return; }
                if (closed) { peer.Seat = LanSeat.Away; ToPeers("AWAY|" + Peers.IndexOf(peer)); } else LetGo(peer);
                return;
            }
            switch (what)
            {
                case "SIDE":
                    if (State == Phase.Lobby) { peer.Side = rest == "1" ? 1 : 0; BroadcastLobby(); }
                    break;
                case "MINE":
                {
                    if (State != Phase.Lobby) break;
                    var f = Parts(rest, '|', 4);
                    Picked(peer, f[0], f[1], f[2], f[3]);
                    BroadcastLobby();
                    break;
                }
                case "B":
                {
                    var f = Parts(rest, '|', 2);
                    if (Net == null || Int(f[0]) != round) break; // given before the match went on from the host's
                    int i = Peers.IndexOf(peer);
                    Net.Receive(i, f[1]);
                    ToPeers("B|" + i + "|" + f[1], conn);
                    break;
                }
            }
        }

        static void Cut(string line, out string what, out string rest)
        {
            int bar = line.IndexOf('|');
            what = bar < 0 ? line : line.Substring(0, bar);
            rest = bar < 0 ? "" : line.Substring(bar + 1);
        }

        // Host: somebody is at the door: a new person for the lobby, or one for a seat of the running match.
        static void Hello(int conn, string[] f)
        {
            string name = LanLink.CleanName(f[0]), theirs = f.Length > 1 ? "version " + LanLink.CleanName(f[1]) : "an unknown version", no = null;
            var seat = f.Length > 2 && f[2] != "0" ? Peers.Find(p => p.Key.ToString(CultureInfo.InvariantCulture) == f[2]) : null; // their own again
            if (f.Length < 2 || f[1] != Version)
            {
                // Two versions would play two different matches. Both people are told, with both numbers.
                no = "You have " + theirs + " of the game and the host has version " + Version + ". Both need the same one: the older copy has to update.";
                if (State == Phase.Lobby) Say(name + " could not join: they have " + theirs + ", you have version " + Version + ".");
            }
            else if (seat != null) { }
            else if (State == Phase.Playing)
            {
                // The game was started anew: the seat of that name if it is empty, else any empty one.
                seat = Peers.Find(p => p.Seat != LanSeat.Here && p.Name == name) ?? Peers.Find(p => p.Seat != LanSeat.Here);
                if (seat == null) no = "The match has already started.";
                else seat.Key = UnityEngine.Random.Range(1, int.MaxValue); // the old key opens it no longer: two with one key would throw each other out
            }
            else if (Peers.Count >= LanLink.MaxPeople) no = "The game is full.";
            if (no != null) { link.Send(conn, "NO|" + no); link.Close(conn); return; }
            if (seat == null)
            {
                // New people go to the side with fewer on it.
                int more = 0;
                foreach (var p in Peers) more += p.Side == 0 ? 1 : -1;
                seat = new LanPeer { Id = nextId++, Side = more > 0 ? 1 : 0, Key = UnityEngine.Random.Range(1, int.MaxValue) };
                Peers.Add(seat);
            }
            else if (seat.Seat == LanSeat.Here) link.Close(seat.Conn); // the old connection is dead, only nobody noticed yet
            seat.Name = Unique(name, seat);
            seat.Conn = conn;
            seat.Seat = LanSeat.Here;
            link.Send(conn, "WELCOME|" + seat.Id + "|" + seat.Key);
            if (State == Phase.Playing) why = seat.Name + " is back."; else BroadcastLobby();
        }

        // Host: the match goes on without them, on every machine from the same tick; they may still come back.
        static void LetGo(LanPeer peer)
        {
            int i = Peers.IndexOf(peer), from = Net.LastFrom(i) + 1;
            ToPeers("DROP|" + i + "|" + from);
            if (peer.Seat == LanSeat.Here) link.Close(peer.Conn);
            Gone(i, from);
        }

        static void Gone(int i, int from)
        {
            Net.Drop(i, from);
            Peers[i].Seat = LanSeat.Gone;
            Say(Peers[i].Name + " left the match" + (First(Peers[i].Side) == null ? ": the bot has the town now." : "."));
        }

        static void ClientRead(string line, bool closed)
        {
            if (closed && Playing)
            {
                // The connection broke: back to the host, for as long as it waits.
                link.Dispose();
                link = null;
                dialUntil = Time.realtimeSinceStartup + DropAfterSeconds;
                return;
            }
            if (closed || line == "BYE")
            {
                if (Playing) { Leave(); Say("The host left. The bot rides for the others."); }
                else { Clear(); Say("The host closed the game."); }
                return;
            }
            Cut(line, out string what, out string rest);
            if (Playing && (what == "LOBBY" || what == "START")) { held = line; return; } // read once this machine's match is over too, and nothing after it before that
            switch (what)
            {
                case "WELCOME": { var f = Parts(rest, '|', 2); LocalId = Int(f[0]); key = Int(f[1]); break; }
                case "NO":
                    if (Playing) { NoAnswer(); break; }
                    Clear();
                    Say(Plain(rest));
                    break;
                case "LOBBY":
                {
                    var f = Parts(rest, '|', 2);
                    Enter(ReadSetup(f[0]), f[1]);
                    State = Phase.Lobby;
                    Say(null);
                    break;
                }
                case "START":
                {
                    var f = Parts(rest, '|', 3);
                    Enter(ReadSetup(f[1]), f[2]);
                    round = Int(f[0]);
                    Begin(0);
                    Open();
                    break;
                }
                case "STATE":
                {
                    var f = Parts(rest, '|', 5);
                    Enter(ReadSetup(f[1]), f[2]);
                    round = Int(f[0]);
                    bool menu = !Playing;
                    try { GoOn(Unpacked(f[4]), Plain(f[3])); }
                    catch (Exception e) { Leave(); Say("The host's match could not be taken over: " + e.Message); break; }
                    if (menu) Open();
                    break;
                }
                case "B": { var f = Parts(rest, '|', 2); if (Net != null) Net.Receive(Int(f[0]), f[1]); break; }
                case "AWAY": Peers[Int(rest)].Seat = LanSeat.Away; break;
                case "DROP": { var f = Parts(rest, '|', 2); if (Net != null) Gone(Int(f[0]), Int(f[1])); break; }
            }
        }

        // What the host's line says about the game, once all of it could be read.
        static void Enter(LanSetup setup, string people)
        {
            ReadPeers(people);
            Setup = setup;
            if (search != null) search.Dispose();
            search = null;
        }

        // ---------------- In the match ----------------

        /// <summary>Steps the match one tick when every machine's orders are in; keeps the "waiting for" line.</summary>
        public static bool TryStep(MatchSession session)
        {
            if (Net == null || resumed != null) return false;
            float now = Time.realtimeSinceStartup;
            if (IsHost && why == null && Net.DesyncPeer >= 0 && now > repairedAt + RepairSeconds) { repairedAt = now; why = "Two machines did not agree on the match. It goes on from " + Peers[0].Name + "'s."; }
            if (IsHost && why != null) { HandOut(session); return false; }
            if (Net.TryStep(session))
            {
                if (stalledSince >= 0f) Say(null);
                stalledSince = -1f;
                if (session.Match.State.Winner != Winner.None) Over();
                return true;
            }
            if (session.Match.State.Winner == Winner.None) Wait(Net.WaitingFor(session.Match.State.Tick), now);
            return false;
        }

        // The match stands still: says for whom and how long yet; when the time is up the host lets them go. A machine that
        // the host has let down for that long plays on alone.
        static void Wait(int late, float now)
        {
            if (stalledSince < 0f) stalledSince = now;
            if (now - stalledSince < 0.7f || late < 0) return;
            bool off = link == null && address != null; // this machine is the one that lost its connection: Dial has the clock
            float left = off ? dialUntil - now : stalledSince - now + DropAfterSeconds * (Peers[late].Seat == LanSeat.Away ? 1f : 2f);
            if (left <= 0f && !off)
            {
                if (IsHost) { LetGo(Peers[late]); return; }
                if (late == 0) { NoAnswer(); return; }
            }
            // Said once each: a ticking number would write a new row in the match's log every second.
            string line = off ? "The connection is lost. Trying to get back in for " + DropAfterSeconds + " seconds."
                : left > DropAfterSeconds ? "Waiting for " + Peers[late].Name + "..."
                : "Waiting for " + Peers[late].Name + " to come back, " + DropAfterSeconds + " seconds at most.";
            if (Status != line) Say(line);
        }

        // Host: everybody, this machine too, goes on from this machine's match.
        static void HandOut(MatchSession session)
        {
            string line = why;
            why = null;
            string save = Packed(session);
            var mine = Unpacked(save);
            round++;
            ToPeers("STATE|" + round + "|" + Setup.Write() + "|" + PeerList() + "|" + line + "|" + save);
            GoOn(mine, line);
        }

        // A save's text as one line, and back: a match that does not fit its own checksum is refused.
        public static string Packed(MatchSession session) { return SaveFile.From(session).Write().Replace('\n', '\u001e'); }
        public static MatchSession Unpacked(string line) { return Snapshot.Restore(SaveFile.Parse(line.Replace('\u001e', '\n')), DefsLoader.Load(), new List<string>()); }

        static void GoOn(MatchSession session, string line)
        {
            Begin(session.Match.State.Tick);
            resumed = session;
            Say(line);
        }

        // The match has a winner: everybody is in the lobby again. Who was gone by then stays out, and the next match has a new seed.
        static void Over()
        {
            Net = null;
            if (link == null) { Clear(); return; } // played on alone
            State = Phase.Lobby;
            if (!IsHost) { if (held != null) { string line = held; held = null; ClientRead(line, false); } return; }
            Peers.RemoveAll(p => p.Seat != LanSeat.Here);
            Setup.Seed++;
            BroadcastLobby();
        }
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
