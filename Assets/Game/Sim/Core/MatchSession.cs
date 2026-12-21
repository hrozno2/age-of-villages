using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;

namespace AgeOfVillages.Sim
{
    /// <summary>A human-side command and the tick it was applied on. AfterBots: it came from the bot that may play the
    /// human's side (DEBUG), so it was queued after the enemy bot's commands of that tick.</summary>
    public struct RecordedCommand
    {
        public int Tick;
        public bool AfterBots;
        public Command Command;
    }

    /// <summary>
    /// A match with its two bots: the enemy bot, and the one that may play the human's side (DEBUG). The single place
    /// human commands enter, so every one is recorded with the tick it is applied on; a save is that record (see
    /// <see cref="SaveFile"/>) and loading replays it (<see cref="Replay"/>).
    /// </summary>
    public sealed class MatchSession
    {
        public const int BotThinkInterval = 10;

        public MapLayout Layout { get; }
        public int Seed { get; }
        public int TeamSize { get; }
        public int HumanPlayer { get; }
        /// <summary>The comps pinned for this match (see <see cref="MatchSetup.Comps"/>); null when drawn from the seed.</summary>
        public string[] Comps { get; }
        /// <summary>Factions round: each player's faction id (see <see cref="MatchSetup.Factions"/>); null when nobody has one.</summary>
        public string[] Factions { get; }
        /// <summary>Races round: each player's race id (see <see cref="MatchSetup.Races"/>); null when everyone is human.</summary>
        public string[] Races { get; }
        /// <summary>Weather round: the active weather id, or null when nobody has one.</summary>
        public string Weather { get; }
        /// <summary>House rules: the match's rules as text (see <see cref="AgeOfVillages.Sim.HouseRules"/>), or null for none.</summary>
        public string HouseRules { get; }
        /// <summary>Campaign: the battle's goal and twist as text (see <see cref="BattleMission"/>), or null.</summary>
        public string Mission { get; }
        /// <summary>campaign-sim: what each town started with from the campaign (see <see cref="MatchSetup.Bonuses"/>), or null.</summary>
        public MatchBonus[] Bonuses { get; }
        /// <summary>QA round: the enemy bot's level (see <see cref="MatchSetup.BotLevel"/>); null plays as today.</summary>
        public string BotLevel { get; }
        /// <summary>The map objective this match was started with, or null; kept so a save loads it back.</summary>
        public string Objective { get; }
        /// <summary>Whether team calls work without a Telegraph Office (see <see cref="MatchSetup.OpenCalls"/>); kept for the save.</summary>
        public bool OpenCalls { get; }
        /// <summary>The Sheriff's Hand plays in this match (see <see cref="MatchSetup.Hand"/>).</summary>
        public bool Hand { get; }
        /// <summary>The tutorial mission's id, or null (see <see cref="MatchSetup.Training"/>).</summary>
        public string Training { get; }
        /// <summary>The match has fog, so its bots are blind (see <see cref="MatchSetup.Fog"/>).</summary>
        public bool Fog { get; }
        public Match Match { get; }

        /// <summary>Every human-side command so far, in the order queued.</summary>
        public readonly List<RecordedCommand> Recorded = new List<RecordedCommand>();

        /// <summary>DEBUG: the second bot plays the human's side; its commands are recorded like the human's.</summary>
        public bool BotPlaysHuman;

        /// <summary>LAN round: a person plays the other side, so its bot stays silent.</summary>
        public bool EnemyBotOff;

        /// <summary>Raised for every command queued, either side: the tick it applies on and the command.</summary>
        public event Action<int, Command> CommandQueued;

        /// <summary>Raised after every tick of the match (live and when a save is replayed).</summary>
        public event Action Ticked;

        readonly BotController bot, humanBot;
        readonly BotController[] others; // the bots of a match with more than two seats after the first; else empty
        readonly List<Command> buffer = new List<Command>();

        /// <summary>The enemy bot and the bot that may play the human's side (their memory goes into a save).</summary>
        internal BotController EnemyBot { get { return bot; } }
        internal BotController HumanSideBot { get { return humanBot; } }
        internal BotController[] OtherBots { get { return others; } }

        /// <summary>The bot that plays this seat, or stands ready to (the human's own).</summary>
        public BotController BotOn(int player)
        {
            if (player == humanBot.Player) return humanBot;
            foreach (var o in others) if (o.Player == player) return o;
            return bot;
        }

        public MatchSession(MapLayout layout, int seed, int teamSize, int humanPlayer, GameDefs defs, string[] comps = null, MatchBonus[] bonuses = null, string objective = null, string[] factions = null, string botLevel = null, string[] races = null, string weather = null, string houseRules = null, bool openCalls = false, bool hand = false, string mission = null, string training = null, bool fog = false)
        {
            Fog = fog;
            Training = string.IsNullOrEmpty(training) ? null : training;
            var lesson = Training == null ? null : TrainingDefs.Find(defs, Training);
            if (Training != null && lesson == null) throw new ArgumentException("no tutorial mission '" + Training + "'");
            if (lesson != null) EnemyBotOff = true; // a mission's other side is its script
            Layout = layout; Seed = seed; TeamSize = teamSize; HumanPlayer = humanPlayer; Comps = comps; Factions = factions; Races = races; Weather = weather; HouseRules = AgeOfVillages.Sim.HouseRules.Canonical(defs, houseRules); BotLevel = botLevel; Objective = objective; OpenCalls = openCalls; Hand = hand; Mission = mission; Bonuses = bonuses;
            Match = new Match(new MatchSetup { Map = lesson != null ? TrainingSystem.Map(lesson) : MapGenerator.Create(layout, seed), Training = Training, Seed = seed, TeamSize = teamSize, Comps = comps, Bonuses = bonuses, Objective = objective, Factions = factions, Races = races, Weather = weather, HouseRules = HouseRules, BotLevel = botLevel, OpenCalls = openCalls, Hand = hand, Mission = mission, Fog = fog, SightLevels = fog && botLevel != null ? SightLevelsOf(layout, humanPlayer, botLevel, defs) : null }, defs); // campaign-sim: bonuses; objectives lane: objective; factions round; QA round
            int seats = Match.State.Players.Length;
            bot = new BotController(seats == 2 ? 1 - humanPlayer : humanPlayer == 0 ? 1 : 0, seed) { Level = Level(humanPlayer == 0 ? 1 : 0) };
            humanBot = new BotController(humanPlayer, seed + 7919);
            // More than two seats: a bot for each seat left, in seat order.
            others = new BotController[seats - 2];
            for (int p = 0, n = 0; p < seats && n < others.Length; p++)
                if (p != humanPlayer && p != bot.Player) others[n++] = new BotController(p, seed + 104729 * (p + 1)) { Level = Level(p) };
        }

        // How well each seat's side remembers: the enemy's by its bots' level, the human's side as "normal".
        static string[] SightLevelsOf(MapLayout layout, int humanPlayer, string botLevel, GameDefs defs)
        {
            var map = MapGenerator.Create(layout, 1);
            var levels = new string[map.TownHalls.Length];
            for (int p = 0; p < levels.Length; p++)
                if (levels.Length == 2 || map.Teams == null ? p != humanPlayer : map.Teams[p] != map.Teams[humanPlayer]) levels[p] = botLevel;
            return levels;
        }

        // The setup's level for the enemy's bots; an ally's is the final battle's own (siege.allyBotLevel).
        string Level(int player)
        {
            if (Match.State.Players.Length == 2 || Sides.Hostile(Match.State, player, HumanPlayer)) return BotLevel;
            var siege = Match.Defs.siege;
            return siege == null || string.IsNullOrEmpty(siege.allyBotLevel) ? null : siege.allyBotLevel;
        }

        /// <summary>Teams of five on Badlands, one elsewhere: what a new match in the game uses.</summary>
        public static int DefaultTeamSize(MapLayout layout) { return layout == MapLayout.Badlands || BadlandsFamily.Owns(layout) || layout == MapLayout.BlackSpire ? 5 : 1; }

        /// <summary>Queues a human-side command; it is applied on the next tick, which is the tick recorded.</summary>
        public void Enqueue(Command c) { Queue(c, false); }

        void Queue(Command c, bool afterBots)
        {
            if (c == null || Match.State.Winner != Winner.None) return;
            Recorded.Add(new RecordedCommand { Tick = Match.State.Tick, AfterBots = afterBots, Command = c });
            Match.Enqueue(c);
            CommandQueued?.Invoke(Match.State.Tick, c);
        }

        /// <summary>One tick: the bots think every BotThinkInterval ticks, then the match ticks.</summary>
        public void Step()
        {
            if (Match.State.Winner != Winner.None) return;
            Think(BotPlaysHuman, null);
            TickOnce();
        }

        internal void TickOnce()
        {
            Match.Tick();
            Ticked?.Invoke();
        }

        // The bots' turn at the current tick. With replayAfter set, the recorded human-bot commands stand in for it.
        internal void Think(bool humanBotOn, List<Command> replayAfter)
        {
            if (Match.State.Tick % BotThinkInterval == 0)
            {
                buffer.Clear();
                if (!EnemyBotOff) bot.Think(Match, buffer);
                for (int i = 0; i < buffer.Count; i++)
                {
                    Match.Enqueue(buffer[i]);
                    CommandQueued?.Invoke(Match.State.Tick, buffer[i]);
                }
                if (humanBotOn && replayAfter == null)
                {
                    buffer.Clear();
                    humanBot.Think(Match, buffer);
                    for (int i = 0; i < buffer.Count; i++) Queue(buffer[i], true);
                }
            }
            // The further seats think two ticks apart, so that no tick carries every town's plans.
            for (int n = 0; n < others.Length; n++)
            {
                if ((Match.State.Tick + 2 * (n + 1)) % BotThinkInterval != 0) continue;
                buffer.Clear();
                others[n].Think(Match, buffer);
                for (int i = 0; i < buffer.Count; i++)
                {
                    Match.Enqueue(buffer[i]);
                    CommandQueued?.Invoke(Match.State.Tick, buffer[i]);
                }
            }
            if (replayAfter != null)
                for (int i = 0; i < replayAfter.Count; i++) Queue(replayAfter[i], true);
        }

        internal void QueueRecorded(Command c) { Queue(c, false); }
    }

    /// <summary>
    /// A save: the match setup, the tick reached, the checksum there and every human-side command with its tick, plus
    /// plain extras (camera, speed, log file) the view keeps, and (version 2 on) the match itself as it stood (see
    /// <see cref="Snapshot"/>). Line-based text: "key=value" lines, one "cmd=tick b|a Type Field=value ..." line per
    /// command, then "snapshot=n" and the snapshot to the end of the file. Loading uses the snapshot, so a save keeps
    /// loading after the rules change; a version 1 save has none and can only be replayed (see <see cref="Load"/>).
    /// </summary>
    public sealed class SaveFile
    {
        /// <summary>2: the file carries a snapshot. 1: commands only (an old-format save, loaded by replaying it).</summary>
        public const int CurrentVersion = 2;
        public const int FirstSnapshotVersion = 2;
        /// <summary>Why an old-format save (no snapshot) cannot be continued: replaying it under today's rules went elsewhere.</summary>
        public const string OlderVersionMessage = "This is an old-format save from before saves kept the match itself, and the game has changed since, so it can't be continued. Saves made from now on keep loading after updates.";
        public const string UnreadableMessage = "This save could not be read.";

        /// <summary>
        /// Whether the file is as it was written. Since soak round two a save is sealed: a "sealed=1" header line, and
        /// as its last line "end=n hash", n the number of lines before it and hash the FNV-1a of those lines (each
        /// ended by a line break, carriage returns dropped). A file cut short or changed no longer matches its seal.
        /// Unsealed: a file from before seals (loaded as before); Whole: the seal matches; Damaged: it does not, or a
        /// sealed file lost its end line.
        /// </summary>
        public enum Seal : byte { Unsealed, Whole, Damaged }

        /// <summary>How <see cref="Load"/> went (see <see cref="LoadedBy"/>): from the snapshot; by a replay because the
        /// file is damaged, because its snapshot could not be read, or because it is an old-format save with no snapshot;
        /// or refused.</summary>
        public enum LoadPath : byte { None, Snapshot, ReplayDamaged, ReplaySnapshotUnreadable, ReplayOldFormat, Refused }

        /// <summary>Set by Parse: whether the file matched its seal.</summary>
        public Seal Integrity = Seal.Whole;
        /// <summary>Set by Load: the way it went, and why in words (for the view's message or progress bar).</summary>
        public LoadPath LoadedBy;
        public string LoadReason;

        /// <summary>
        /// The way Load will try first, known before it runs: Snapshot for a whole (or unsealed) file with a snapshot,
        /// else one of the replay paths (a replay runs every tick from 0, so the view may want a progress bar). A
        /// snapshot that fails while restoring still falls back to ReplaySnapshotUnreadable.
        /// </summary>
        public LoadPath ExpectedPath
        {
            get
            {
                if (Integrity == Seal.Damaged) return LoadPath.ReplayDamaged;
                return Snapshot != null ? LoadPath.Snapshot : LoadPath.ReplayOldFormat;
            }
        }

        public int Version = CurrentVersion;
        public MapLayout Layout;
        public int Seed, TeamSize, HumanPlayer, Tick;
        /// <summary>The pinned comps, or null when the match drew them from the seed.</summary>
        public string[] Comps;
        /// <summary>Factions round: each player's faction id, or null when nobody has one.</summary>
        public string[] Factions;
        /// <summary>Races round: each player's race id, or null when everyone is human.</summary>
        public string[] Races;
        /// <summary>Weather round: the active weather id, or null when none.</summary>
        public string Weather;
        /// <summary>House rules: the match's rules as text, or null when none.</summary>
        public string HouseRules;
        /// <summary>Campaign: the battle's mission line, or null.</summary>
        public string Mission;
        /// <summary>campaign-sim: each town's campaign bonus, or null; without it a replay would start from the wrong town.</summary>
        public MatchBonus[] Bonuses;
        /// <summary>QA round: the enemy bot's level, or null (today's bot).</summary>
        public string BotLevel;
        /// <summary>The map objective id, or null for none.</summary>
        public string Objective;
        /// <summary>Team calls without a Telegraph Office.</summary>
        public bool OpenCalls;
        /// <summary>The Sheriff's Hand plays; a save from before it has no such line and loads without.</summary>
        public bool Hand;
        /// <summary>The match has fog and its bots are blind; a save from before that has no such line and loads without.</summary>
        public bool Fog;
        /// <summary>The tutorial mission's id, or null for an ordinary match.</summary>
        public string Training;
        public ulong Checksum;
        public Winner Winner;
        public List<RecordedCommand> Commands = new List<RecordedCommand>();
        /// <summary>Command lines Parse could not read (a command or field this build does not have).</summary>
        public int SkippedCommands;
        /// <summary>The match as it stood when saved (see <see cref="Snapshot"/>), or null in an old-format save.</summary>
        public string Snapshot;
        /// <summary>View-side values, written and read back as they are (keys without '=' or line breaks).</summary>
        public Dictionary<string, string> Extras = new Dictionary<string, string>();

        public static SaveFile From(MatchSession s)
        {
            return new SaveFile
            {
                Layout = s.Layout, Seed = s.Seed, TeamSize = s.TeamSize, HumanPlayer = s.HumanPlayer,
                Tick = s.Match.State.Tick, Checksum = s.Match.Checksum(), Winner = s.Match.State.Winner, Comps = s.Comps, Factions = s.Factions, Races = s.Races, Weather = s.Weather, HouseRules = s.HouseRules, BotLevel = s.BotLevel, Objective = s.Objective, OpenCalls = s.OpenCalls, Hand = s.Hand, Mission = s.Mission, Bonuses = s.Bonuses, Training = s.Training, Fog = s.Fog,
                Commands = new List<RecordedCommand>(s.Recorded),
                Snapshot = Sim.Snapshot.Write(s),
            };
        }

        /// <summary>True when the file has the match itself, so it loads under any later rules.</summary>
        public bool HasSnapshot { get { return Snapshot != null; } }

        public string Extra(string key) { return Extras.TryGetValue(key, out var v) ? v : null; }

        public string Write()
        {
            var sb = new StringBuilder();
            Line(sb, "version", Version.ToString(CultureInfo.InvariantCulture));
            Line(sb, "sealed", "1");
            Line(sb, "layout", Layout.ToString());
            Line(sb, "seed", Num(Seed));
            Line(sb, "teamSize", Num(TeamSize));
            Line(sb, "human", Num(HumanPlayer));
            if (Comps != null) Line(sb, "comps", string.Join(",", Array.ConvertAll(Comps, c => c ?? "*")));
            if (Factions != null) Line(sb, "factions", string.Join(",", Array.ConvertAll(Factions, c => c ?? "*"))); // factions round
            if (Races != null) Line(sb, "races", string.Join(",", Array.ConvertAll(Races, c => c ?? "*"))); // races round
            if (Weather != null) Line(sb, "weather", Weather); // weather round
            if (HouseRules != null) Line(sb, "houseRules", HouseRules);
            if (Bonuses != null) Line(sb, "bonuses", string.Join(",", Array.ConvertAll(Bonuses, b => b != null ? b.Write() : "*")));
            if (Mission != null) Line(sb, "mission", Mission);
            if (BotLevel != null) Line(sb, "botLevel", BotLevel);
            if (Objective != null) Line(sb, "objective", Objective);
            if (OpenCalls) Line(sb, "openCalls", "1");
            if (Hand) Line(sb, "hand", "1");
            if (Fog) Line(sb, "fog", "1");
            if (Training != null) Line(sb, "training", Training);
            Line(sb, "tick", Num(Tick));
            Line(sb, "checksum", Checksum.ToString(CultureInfo.InvariantCulture));
            Line(sb, "winner", Winner.ToString());
            foreach (var kv in Extras) Line(sb, "x." + kv.Key, kv.Value);
            foreach (var c in Commands) Line(sb, "cmd", Num(c.Tick) + (c.AfterBots ? " a " : " b ") + CommandText.Write(c.Command));
            if (Snapshot != null)
            {
                Line(sb, "snapshot", Num(Sim.Snapshot.Version));
                sb.Append(Snapshot);
                if (Snapshot.Length > 0 && Snapshot[Snapshot.Length - 1] != '\n') sb.Append('\n');
            }
            string body = sb.ToString().Replace("\r", "");
            int count = 0;
            foreach (char ch in body) if (ch == '\n') count++;
            Line(sb, "end", Num(count) + " " + Hash(body).ToString(CultureInfo.InvariantCulture));
            return sb.ToString();
        }

        /// <summary>
        /// The text sealed anew, as a writer of any version seals what it writes: an old end line dropped, a "sealed=1"
        /// line put after the first line when missing, and a fresh end line added. For tools and tests that write a
        /// save by hand (one from another version, say); a file that was damaged stays damaged in what it says.
        /// </summary>
        public static string Reseal(string text)
        {
            var lines = new List<string>(Unseal(text ?? "", out _));
            while (lines.Count > 0 && lines[lines.Count - 1].Length == 0) lines.RemoveAt(lines.Count - 1);
            if (!lines.Contains("sealed=1")) lines.Insert(Math.Min(1, lines.Count), "sealed=1");
            var sb = new StringBuilder();
            foreach (var l in lines) sb.Append(l).Append('\n');
            string body = sb.ToString();
            Line(sb, "end", Num(lines.Count) + " " + Hash(body).ToString(CultureInfo.InvariantCulture));
            return sb.ToString();
        }

        // FNV-1a 64 over the UTF-16 code units of the text.
        static ulong Hash(string text)
        {
            ulong h = 14695981039346656037UL;
            foreach (char ch in text) { h ^= ch; h *= 1099511628211UL; }
            return h;
        }

        // Checks the seal; returns the lines without the end line (and trailing empty lines).
        static string[] Unseal(string text, out Seal seal)
        {
            var lines = text.Replace("\r", "").Split('\n');
            int last = lines.Length - 1;
            while (last >= 0 && lines[last].Length == 0) last--;
            bool sealedHeader = false;
            for (int i = 0; i <= last; i++)
                if (lines[i] == "sealed=1") { sealedHeader = true; break; }
                else if (lines[i].StartsWith("snapshot=", StringComparison.Ordinal)) break; // the header ends there
            if (last < 0 || !lines[last].StartsWith("end=", StringComparison.Ordinal))
            {
                seal = sealedHeader ? Seal.Damaged : Seal.Unsealed;
                return lines;
            }
            var parts = lines[last].Substring(4).Split(' ');
            var body = new StringBuilder();
            for (int i = 0; i < last; i++) body.Append(lines[i]).Append('\n');
            string b = body.ToString();
            seal = parts.Length == 2 && int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) && n == last
                && ulong.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out ulong h) && h == Hash(b) && sealedHeader
                ? Seal.Whole : Seal.Damaged;
            var kept = new string[last];
            Array.Copy(lines, kept, last);
            return kept;
        }

        /// <summary>Reads a save; throws FormatException when it cannot.</summary>
        public static SaveFile Parse(string text)
        {
            var f = new SaveFile { Version = 0 };
            var lines = Unseal(text ?? "", out f.Integrity);
            for (int n = 0; n < lines.Length; n++)
            {
                var line = lines[n].TrimEnd('\r');
                if (line.Length == 0) continue;
                int eq = line.IndexOf('=');
                if (eq < 0) throw new FormatException("not a save line: " + line);
                string key = line.Substring(0, eq), value = line.Substring(eq + 1);
                switch (key)
                {
                    case "version": f.Version = Int(value); break;
                    case "sealed": break; // checked by Unseal
                    case "layout": f.Layout = (MapLayout)Enum.Parse(typeof(MapLayout), value); break;
                    case "seed": f.Seed = Int(value); break;
                    case "teamSize": f.TeamSize = Int(value); break;
                    case "human": f.HumanPlayer = Int(value); break;
                    case "comps": f.Comps = Array.ConvertAll(value.Split(','), c => c == "*" ? null : c); break;
                    case "factions": f.Factions = Array.ConvertAll(value.Split(','), c => c == "*" ? null : c); break; // factions round
                    case "races": f.Races = Array.ConvertAll(value.Split(','), c => c == "*" ? null : c); break; // races round
                    case "weather": f.Weather = value.Length > 0 ? value : null; break; // weather round
                    case "houseRules": f.HouseRules = value.Length > 0 ? value : null; break;
                    case "bonuses": f.Bonuses = Array.ConvertAll(value.Split(','), MatchBonus.Read); break;
                    case "mission": BattleMission.Parse(value); f.Mission = value.Length > 0 ? value : null; break;
                    case "botLevel": f.BotLevel = value; break;
                    case "objective": f.Objective = value; break;
                    case "openCalls": f.OpenCalls = value == "1"; break;
                    case "hand": f.Hand = value == "1"; break;
                    case "fog": f.Fog = value == "1"; break;
                    case "training": f.Training = value.Length > 0 ? value : null; break;
                    case "tick": f.Tick = Int(value); break;
                    case "checksum": f.Checksum = ulong.Parse(value, CultureInfo.InvariantCulture); break;
                    case "winner": f.Winner = (Winner)Enum.Parse(typeof(Winner), value); break;
                    case "snapshot":
                        // The rest of the file is the snapshot, read by Snapshot.Restore.
                        f.Snapshot = n + 1 < lines.Length ? string.Join("\n", lines, n + 1, lines.Length - n - 1).Replace("\r", "") : "";
                        n = lines.Length;
                        break;
                    case "cmd":
                    {
                        var parts = value.Split(new[] { ' ' }, 3);
                        if (parts.Length < 3) throw new FormatException("bad command: " + value);
                        // A command this build no longer has is left out of the log (the snapshot does not need it;
                        // a replay of this save then no longer lands, as it would not anyway).
                        try { f.Commands.Add(new RecordedCommand { Tick = Int(parts[0]), AfterBots = parts[1] == "a", Command = CommandText.Parse(parts[2]) }); }
                        catch (Exception e) when (e is FormatException || e is ArgumentException || e is OverflowException) { f.SkippedCommands++; }
                        break;
                    }
                    default:
                        // Unknown keys (a newer file) are skipped.
                        if (key.StartsWith("x.", StringComparison.Ordinal)) f.Extras[key.Substring(2)] = value;
                        break;
                }
            }
            if (f.Version == 0) throw new FormatException("no version line");
            // Soak round two: a header no match can have is refused here, not met later as a crash or a hang.
            if (!Enum.IsDefined(typeof(MapLayout), f.Layout)) throw new FormatException("unknown layout " + f.Layout);
            if (!Enum.IsDefined(typeof(Winner), f.Winner)) throw new FormatException("unknown winner " + f.Winner);
            if (f.TeamSize < 1 || f.TeamSize > Teams.MaxSize) throw new FormatException("team size " + f.TeamSize);
            if (f.HumanPlayer < 0 || f.HumanPlayer >= MapGenerator.Seats(f.Layout)) throw new FormatException("human player " + f.HumanPlayer);
            if (f.Tick < 0) throw new FormatException("tick " + f.Tick);
            return f;
        }

        /// <summary>
        /// Loads a save: from its snapshot when it has one (near-instant, and under today's rules even when they changed
        /// since; notes say what had to be dropped or clamped), else by replaying its commands from tick 0, which only
        /// lands when the rules are as they were (else <see cref="OlderVersionMessage"/>). Null with a message when it
        /// cannot be continued. attach gets the session before play goes on (a replay: before its first tick).
        /// </summary>
        public static MatchSession Load(SaveFile save, GameDefs defs, Action<MatchSession> attach, out string error, List<string> notes = null)
        {
            error = null;
            if (save == null) { error = UnreadableMessage; return null; }
            save.LoadedBy = LoadPath.None;
            save.LoadReason = null;
            if (save.Integrity == Seal.Damaged)
            {
                // Soak round two: a file cut short or changed is not restored from (its later fields would keep a new
                // match's values); a replay of its commands, checked against its checksum, is the only way left.
                Said(save, notes, LoadPath.ReplayDamaged, "the file is damaged (cut short or changed since it was written); trying the replay");
                return Replayed(save, defs, attach, out error, UnreadableMessage);
            }
            if (save.Snapshot != null)
            {
                try
                {
                    var session = Sim.Snapshot.Restore(save, defs, notes);
                    save.LoadedBy = LoadPath.Snapshot;
                    save.LoadReason = save.Integrity == Seal.Unsealed ? "loaded from the snapshot (a save from before seals)" : "loaded from the snapshot";
                    attach?.Invoke(session);
                    return session;
                }
                catch (Exception e)
                {
                    Said(save, notes, LoadPath.ReplaySnapshotUnreadable, "the snapshot could not be read (" + e.GetType().Name + ": " + e.Message + "); trying the replay");
                    return Replayed(save, defs, attach, out error, UnreadableMessage);
                }
            }
            save.LoadedBy = LoadPath.ReplayOldFormat;
            save.LoadReason = "an old-format save with no snapshot: replaying it";
            return Replayed(save, defs, attach, out error, null);
        }

        static void Said(SaveFile save, List<string> notes, LoadPath path, string why)
        {
            save.LoadedBy = path;
            save.LoadReason = why;
            notes?.Add(why);
        }

        // The replay; refused (LoadedBy Refused, LoadReason says why) when it does not land. With message set, that is
        // the error shown instead of the replay's own.
        static MatchSession Replayed(SaveFile save, GameDefs defs, Action<MatchSession> attach, out string error, string message)
        {
            var replayed = Replay.Run(save, defs, attach, out error);
            if (replayed != null) return replayed;
            if (message != null) error = message;
            save.LoadReason = (save.LoadReason == null ? "" : save.LoadReason + "; ") + "the replay did not land: refused";
            save.LoadedBy = LoadPath.Refused;
            return null;
        }

        public static MatchSession Load(SaveFile save, GameDefs defs, out string error) { return Load(save, defs, null, out error); }

        static void Line(StringBuilder sb, string key, string value) { sb.Append(key).Append('=').Append(value).Append('\n'); }
        static string Num(int v) { return v.ToString(CultureInfo.InvariantCulture); }
        static int Int(string v) { return int.Parse(v, NumberStyles.Integer, CultureInfo.InvariantCulture); }
    }

    /// <summary>Commands as "Type Field=value ...": ints, bools, enums and TilePos ("x,y") fields, by reflection.</summary>
    public static class CommandText
    {
        public static string Write(Command c)
        {
            var sb = new StringBuilder(c.GetType().Name);
            foreach (var f in Fields(c.GetType()))
            {
                sb.Append(' ').Append(f.Name).Append('=');
                object v = f.GetValue(c);
                if (v is TilePos t) sb.Append(t.X.ToString(CultureInfo.InvariantCulture)).Append(',').Append(t.Y.ToString(CultureInfo.InvariantCulture));
                else if (v is int i) sb.Append(i.ToString(CultureInfo.InvariantCulture));
                else sb.Append(v);
            }
            return sb.ToString();
        }

        public static Command Parse(string text)
        {
            var parts = text.Split(' ');
            var type = typeof(Command).Assembly.GetType(typeof(Command).Namespace + "." + parts[0]);
            if (type == null || !typeof(Command).IsAssignableFrom(type) || type.IsAbstract) throw new FormatException("unknown command " + parts[0]);
            var c = (Command)Activator.CreateInstance(type);
            for (int i = 1; i < parts.Length; i++)
            {
                int eq = parts[i].IndexOf('=');
                if (eq < 0) throw new FormatException("bad field " + parts[i]);
                var f = type.GetField(parts[i].Substring(0, eq), BindingFlags.Public | BindingFlags.Instance);
                if (f == null) throw new FormatException("unknown field " + parts[i]);
                string v = parts[i].Substring(eq + 1);
                if (f.FieldType == typeof(TilePos))
                {
                    var xy = v.Split(',');
                    if (xy.Length != 2) throw new FormatException("bad tile " + parts[i]);
                    f.SetValue(c, new TilePos(int.Parse(xy[0], CultureInfo.InvariantCulture), int.Parse(xy[1], CultureInfo.InvariantCulture)));
                }
                else if (f.FieldType == typeof(int)) f.SetValue(c, int.Parse(v, CultureInfo.InvariantCulture));
                else if (f.FieldType == typeof(bool)) f.SetValue(c, bool.Parse(v));
                else if (f.FieldType.IsEnum) f.SetValue(c, Enum.Parse(f.FieldType, v));
                else throw new FormatException("unsupported field " + parts[i]);
            }
            return c;
        }

        static List<FieldInfo> Fields(Type t)
        {
            var list = new List<FieldInfo>(t.GetFields(BindingFlags.Public | BindingFlags.Instance));
            list.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
            return list;
        }
    }

    /// <summary>
    /// Rebuilds a saved match: a new session from the save's setup, run to the saved tick with the recorded commands
    /// fed on their ticks while the bots play as they did. Advance in slices to spread it over frames; then
    /// <see cref="Matches"/> says whether the checksum agrees (if not, the save does not fit this build).
    /// </summary>
    public sealed class Replay
    {
        public SaveFile Save { get; }
        public MatchSession Session { get; }
        int next;
        readonly List<Command> after = new List<Command>();

        public Replay(SaveFile save, GameDefs defs)
        {
            Save = save;
            Session = new MatchSession(save.Layout, save.Seed, save.TeamSize, save.HumanPlayer, defs, save.Comps, save.Bonuses, objective: save.Objective, factions: save.Factions, botLevel: save.BotLevel, races: save.Races, weather: save.Weather, houseRules: save.HouseRules, openCalls: save.OpenCalls, hand: save.Hand, mission: save.Mission, training: save.Training, fog: save.Fog);
        }

        public bool Done { get; private set; }

        /// <summary>The longest replay Run starts: four hours of play at ten ticks a second.</summary>
        public const int MaxTicks = 4 * 60 * 60 * 10;

        /// <summary>0..1.</summary>
        public float Progress { get { return Save.Tick <= 0 ? 1f : Math.Min(1f, Session.Match.State.Tick / (float)Save.Tick); } }

        /// <summary>Runs up to maxTicks more ticks; true once the saved tick is reached (or the match ended first).</summary>
        public bool Advance(int maxTicks)
        {
            var s = Session.Match.State;
            for (int n = 0; n < maxTicks && !Done; n++)
            {
                if (s.Tick >= Save.Tick || s.Winner != Winner.None) break;
                QueueBefore(s.Tick);
                after.Clear();
                while (next < Save.Commands.Count && Save.Commands[next].Tick == s.Tick && Save.Commands[next].AfterBots)
                    after.Add(Save.Commands[next++].Command);
                // Interleaved b/a at one tick cannot happen live (b before the step, a inside it); take any b left too.
                Session.Think(false, after);
                QueueBefore(s.Tick);
                Session.TickOnce();
            }
            if (s.Tick >= Save.Tick || s.Winner != Winner.None)
            {
                // Commands queued after the last tick but before the save: back into the queue for the next tick.
                QueueBefore(s.Tick);
                Done = true;
            }
            return Done;
        }

        void QueueBefore(int tick)
        {
            while (next < Save.Commands.Count && Save.Commands[next].Tick == tick && !Save.Commands[next].AfterBots)
                Session.QueueRecorded(Save.Commands[next++].Command);
            // Skip anything recorded for a tick already gone (cannot happen with a well-formed save).
            while (next < Save.Commands.Count && Save.Commands[next].Tick < tick) next++;
        }

        /// <summary>True when done at the saved tick with the saved checksum.</summary>
        public bool Matches
        {
            get { return Done && Session.Match.State.Tick == Save.Tick && Session.Match.Checksum() == Save.Checksum; }
        }

        /// <summary>Replays the whole save at once. Null with a plain message when it does not fit this build.</summary>
        public static MatchSession Run(SaveFile save, GameDefs defs, out string error) { return Run(save, defs, null, out error); }

        /// <summary>As Run; attach is called with the new session before its first tick (to hang a log on it).</summary>
        public static MatchSession Run(SaveFile save, GameDefs defs, Action<MatchSession> attach, out string error)
        {
            error = null;
            if (save.Version < 1 || save.Version > SaveFile.CurrentVersion) { error = SaveFile.OlderVersionMessage; return null; }
            // Soak round two: a replay longer than any match is not started (a damaged tick would run for hours).
            if (save.Tick > MaxTicks) { error = SaveFile.UnreadableMessage; return null; }
            try
            {
                var r = new Replay(save, defs);
                attach?.Invoke(r.Session);
                r.Advance(int.MaxValue);
                if (r.Matches) return r.Session;
            }
            catch (Exception) { }
            error = SaveFile.OlderVersionMessage;
            return null;
        }
    }
}
