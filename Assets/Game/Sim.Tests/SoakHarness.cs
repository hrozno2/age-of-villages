using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>
    /// The soak-and-fuzz harness: plays whole matches of the core game (bots on both sides, optionally a random "human" on one side),
    /// checks <see cref="Invariants"/> every few ticks, watches for stalls and records what it saw. Used by the Explicit
    /// SoakTests and FuzzTests; run them in bulk with Tools/soak.sh. Public members of the sim only.
    /// </summary>
    public static class SoakHarness
    {
        public enum Fuzz : byte { None, Wild, Plausible }

        public sealed class Spec
        {
            public MapLayout Layout = MapLayout.Badlands;
            public int Seed = 1, TeamSize = 5, Human = 0;
            /// <summary>Race and faction ids per player, the weather id and the opponent's level (BotLevels); null as in a plain match.</summary>
            public string[] Races, Factions;
            public string Weather, Level;
            /// <summary>A match of the old game: only for the tests that replay a recorded one.</summary>
            public bool OldGame;
            /// <summary>Ticks to play at most (Badlands ends at sundown, 24000, by itself).</summary>
            public int MaxTicks = 24100;
            public int CheckEvery = 10;
            /// <summary>Whether a bot plays the human's side too.</summary>
            public bool HumanBot = true;
            /// <summary>A random player on the human's side, and the chance per tick (percent) that it issues a command.</summary>
            public Fuzz Fuzzer;
            public int FuzzPercent = 20;
            /// <summary>Wild fuzz: also commands from the bot's side and from players that do not exist.</summary>
            public bool FuzzEverySide = true;
            /// <summary>Stop at the first broken invariant (else collect up to 20).</summary>
            public bool StopAtFirst = true;
            public bool WatchStalls = true;
            /// <summary>
            /// Save points per match (at random ticks): the save is parsed and loaded, must load clean (same checksum,
            /// invariants, a second save identical), and the loaded copy is then played in step with the original for
            /// TwinTicks ticks with the same commands. A match that ends is also saved and loaded once more.
            /// </summary>
            public int SaveChecks = 2;
            public int TwinTicks = 400;

            public override string ToString()
            {
                return Layout + " seed " + Seed + " team " + TeamSize + " human p" + Human + (OldGame ? " old game" : "") + " level " + (Level ?? "normal") + (Races == null ? "" : " races " + Races[0] + "/" + Races[1]) + (Factions == null ? "" : " factions " + Factions[0] + "/" + Factions[1])
                    + (Weather == null ? "" : " weather " + Weather) + (HumanBot ? "" : " (no human bot)")
                    + (Fuzzer == Fuzz.None ? "" : " fuzz " + Fuzzer + " " + FuzzPercent + "%");
            }
        }

        public sealed class Result
        {
            public Spec Spec;
            public int Tick;
            public Winner Winner;
            public bool Sundown;
            public ulong Checksum;
            public Exception Error;
            public int ErrorTick = -1;
            public string FirstCommandText;
            public List<string> Broken = new List<string>();
            public int FirstBrokenTick = -1;
            public List<string> Stalls = new List<string>();
            public int Commands, FuzzCommands, Saves, TwinTicks;
            public int MaxUnits, MaxHaulers;
            /// <summary>Hero paths round: per hero "p0 marshal=deadeye@1201 m@8000 f@14000" (Badlands), for the balance batch.</summary>
            public string Paths;
            public long Millis;
            public bool Failed => Error != null || Broken.Count > 0;

            public string Line()
            {
                var sb = new StringBuilder();
                sb.Append(Spec).Append(": tick ").Append(Tick).Append(' ').Append(Winner).Append(Sundown ? " (sundown)" : "")
                    .Append(" cs ").Append(Checksum.ToString("x16")).Append(" cmds ").Append(Commands).Append(" fuzz ").Append(FuzzCommands)
                    .Append(" saves ").Append(Saves).Append(" twin ").Append(TwinTicks)
                    .Append(" units<=").Append(MaxUnits).Append(" haulers<=").Append(MaxHaulers).Append(' ').Append(Millis).Append("ms");
                if (!string.IsNullOrEmpty(Paths)) sb.Append("\n  PATHS ").Append(Paths);
                if (Error != null) sb.Append("\n  EXCEPTION at tick ").Append(ErrorTick).Append(": ").Append(Error);
                if (Broken.Count > 0) sb.Append("\n  BROKEN from tick ").Append(FirstBrokenTick).Append(":\n    ").Append(string.Join("\n    ", Broken));
                if (Stalls.Count > 0) sb.Append("\n  STALLS:\n    ").Append(string.Join("\n    ", Stalls));
                return sb.ToString();
            }
        }

        /// <summary>Hero paths round: each hero's path, when it got it, and the ticks its signature's stages arrived.</summary>
        public static string PathsText(MatchState s, GameDefs d)
        {
            if (s.Shop == null || s.Shop.Players.Length == 0 || !Signatures.Active(d)) return null;
            var sb = new StringBuilder();
            for (int p = 0; p < s.Shop.Players.Length; p++)
            {
                var sp = s.Shop.Players[p];
                for (int slot = 0; slot < sp.Path.Length; slot++)
                {
                    var h = Teams.At(s, p, slot);
                    var path = sp.Path[slot] >= 0 ? BuildPaths.Get(d, h.Def, sp.Path[slot]) : null;
                    sb.Append(sb.Length > 0 ? "; " : "").Append('p').Append(p).Append(' ').Append(d.heroes[h.Def].id).Append('=')
                        .Append(path != null ? path.id : "none").Append(sp.PickedBy[slot] == 2 ? "(self)" : "")
                        .Append(" m@").Append(sp.MarkAt[slot]).Append(" f@").Append(sp.FullAt[slot]).Append(" items ").Append(h.Items.Count);
                }
            }
            return sb.ToString();
        }

        static string defsText;
        static readonly object defsLock = new object();

        /// <summary>A fresh copy of the shipped defs for each match (the file is read once), so parallel matches never share one.</summary>
        public static GameDefs Defs()
        {
            lock (defsLock) { if (defsText == null) defsText = System.IO.File.ReadAllText("Assets/Game/Data/Resources/defs.json"); }
            return UnityEngine.JsonUtility.FromJson<GameDefs>(defsText);
        }

        /// <summary>Ticks a reference to a gone entity may stand before it counts as broken.</summary>
        public const int StaleLimit = 3;
        /// <summary>Ticks a unit may stand inside a building (caught on a new site) before it counts as broken.</summary>
        public const int InsideLimit = 1200;

        public static MatchSession NewSession(Spec spec)
        {
            var session = new MatchSession(spec.Layout, spec.Seed, spec.TeamSize, spec.Human, Defs(), factions: spec.Factions, botLevel: spec.Level, races: spec.Races, weather: spec.Weather, houseRules: spec.OldGame ? null : Stream.Id);
            session.BotPlaysHuman = spec.HumanBot;
            return session;
        }

        /// <summary>Plays one match by the spec; never throws (the exception is in the result).</summary>
        public static Result Play(Spec spec, Action<MatchSession> afterTick = null)
        {
            var r = new Result { Spec = spec };
            var clock = System.Diagnostics.Stopwatch.StartNew();
            MatchSession session = null;
            try
            {
                session = NewSession(spec);
                var m = session.Match;
                var stalls = spec.WatchStalls ? new StallWatch() : null;
                var rng = new SimRandom((uint)(spec.Seed * 7 + 12345));
                var fuzz = new List<Command>();
                session.CommandQueued += (t, c) => r.Commands++;
                var staleFor = new Dictionary<string, int>();
                var staleNow = new Dictionary<string, int>();
                // Save points: their own random stream, so the match itself plays exactly as without them.
                var saveRng = new SimRandom((uint)(spec.Seed * 13 + 777 + spec.TeamSize * 101 + (int)spec.Layout * 7 + (int)spec.Fuzzer * 3));
                var saveAt = new List<int>();
                int lastTick = Math.Min(spec.MaxTicks, 10000); // most core matches end between 8000 and 15000
                for (int k = 0; k < spec.SaveChecks; k++) saveAt.Add(50 + saveRng.Next(Math.Max(1, lastTick - 50)));
                var twins = new List<Twin>();
                while (m.State.Winner == Winner.None && m.State.Tick < spec.MaxTicks)
                {
                    fuzz.Clear();
                    if (spec.Fuzzer != Fuzz.None && rng.Next(100) < spec.FuzzPercent)
                    {
                        if (spec.Fuzzer == Fuzz.Wild) WildCommands(rng, m, spec, fuzz);
                        else PlausibleCommands(rng, m, spec.Human, fuzz);
                        foreach (var c in fuzz)
                        {
                            r.FuzzCommands++;
                            if (r.FirstCommandText == null) r.FirstCommandText = CommandText.Write(c);
                            session.Enqueue(c);
                        }
                    }
                    // The twins get the same commands (copies), the new save point gets them in its pending queue.
                    foreach (var tw in twins) foreach (var c in fuzz) tw.Session.Enqueue(CommandText.Parse(CommandText.Write(c)));
                    if (saveAt.Contains(m.State.Tick))
                    {
                        r.Saves++;
                        var tw = SavePoint(session, r);
                        if (tw != null) { tw.Until = m.State.Tick + spec.TwinTicks; twins.Add(tw); }
                    }
                    r.ErrorTick = m.State.Tick;
                    session.Step();
                    for (int k = twins.Count - 1; k >= 0; k--)
                    {
                        var tw = twins[k];
                        try { tw.Session.Step(); }
                        catch (Exception e) { Broke(r, m.State.Tick, "twin loaded at t" + tw.From + " threw: " + e); twins.RemoveAt(k); continue; }
                        r.TwinTicks++;
                        if (tw.Session.Match.Checksum() != m.Checksum())
                        {
                            Broke(r, m.State.Tick, "twin loaded at t" + tw.From + " diverged from the original by t" + m.State.Tick + Diff(session, tw.Session));
                            twins.RemoveAt(k);
                        }
                        else if (m.State.Tick >= tw.Until || m.State.Winner != Winner.None) twins.RemoveAt(k);
                    }
                    afterTick?.Invoke(session);
                    if (m.State.Units.Count > r.MaxUnits) r.MaxUnits = m.State.Units.Count;
                    if (m.State.Gather.Haulers.Count > r.MaxHaulers) r.MaxHaulers = m.State.Gather.Haulers.Count;
                    if (stalls != null) stalls.Watch(m.State, m.Defs);
                    var stale = Invariants.StaleRefs(m.State);
                    foreach (var k in stale)
                    {
                        staleFor.TryGetValue(k, out int n);
                        staleNow[k] = n + 1;
                        if (n + 1 == (k.StartsWith("inside:", StringComparison.Ordinal) ? InsideLimit : StaleLimit) && r.Broken.Count < 20) { r.Broken.Add("t" + m.State.Tick + " " + k + " for " + (n + 1) + " ticks"); if (r.FirstBrokenTick < 0) r.FirstBrokenTick = m.State.Tick; }
                    }
                    var swap = staleFor; staleFor = staleNow; staleNow = swap; staleNow.Clear();
                    if (m.State.Tick % spec.CheckEvery == 0 || m.State.Winner != Winner.None)
                    {
                        var bad = Invariants.Check(m.State, m.Defs);
                        if (bad.Count > 0)
                        {
                            if (r.FirstBrokenTick < 0) r.FirstBrokenTick = m.State.Tick;
                            foreach (var b in bad) if (r.Broken.Count < 20 && !r.Broken.Contains(b)) r.Broken.Add("t" + m.State.Tick + " " + b);
                            if (spec.StopAtFirst) break;
                        }
                    }
                }
                r.ErrorTick = -1;
                // A save taken after the winner is decided loads ended and stays ended.
                if (m.State.Winner != Winner.None && spec.SaveChecks > 0)
                {
                    r.Saves++;
                    var tw = SavePoint(session, r);
                    if (tw != null)
                    {
                        if (tw.Session.Match.State.Winner != m.State.Winner) Broke(r, m.State.Tick, "the ended save loaded with winner " + tw.Session.Match.State.Winner);
                        ulong before = tw.Session.Match.Checksum();
                        for (int i = 0; i < 5; i++) { tw.Session.Enqueue(new Resign { Player = 0 }); tw.Session.Step(); }
                        if (tw.Session.Match.Checksum() != before) Broke(r, m.State.Tick, "the ended save played on after loading");
                    }
                }
                // After the end: commands and ticks must do nothing.
                if (m.State.Winner != Winner.None && spec.Fuzzer == Fuzz.Wild)
                {
                    ulong before = m.Checksum();
                    for (int i = 0; i < 20; i++)
                    {
                        fuzz.Clear();
                        WildCommands(rng, m, spec, fuzz);
                        foreach (var c in fuzz) { m.Enqueue(c); session.Enqueue(c); }
                        session.Step();
                        m.Tick();
                    }
                    if (m.Checksum() != before) r.Broken.Add("the state changed after the match had a winner");
                }
                if (stalls != null) stalls.Report(m.State, m.Defs, r.Stalls);
                r.Paths = PathsText(m.State, m.Defs); // hero paths round
                r.Tick = m.State.Tick;
                r.Winner = m.State.Winner;
                r.Sundown = m.State.Lane.Sundown;
                r.Checksum = m.Checksum();
            }
            catch (Exception e)
            {
                r.Error = e;
                if (session != null) { r.Tick = session.Match.State.Tick; }
            }
            r.Millis = clock.ElapsedMilliseconds;
            return r;
        }

        public sealed class Twin { public MatchSession Session; public int From, Until; }

        static void Broke(Result r, int tick, string what)
        {
            if (r.FirstBrokenTick < 0) r.FirstBrokenTick = tick;
            if (r.Broken.Count < 20) r.Broken.Add("t" + tick + " " + what);
        }

        /// <summary>The first line where the two states' snapshots differ (for a report), or "".</summary>
        public static string Diff(MatchSession a, MatchSession b)
        {
            try
            {
                var sa = Snapshot.Write(a).Split('\n');
                var sb = Snapshot.Write(b).Split('\n');
                for (int i = 0; i < Math.Min(sa.Length, sb.Length); i++)
                    if (sa[i] != sb[i])
                    {
                        // The path: the nearest opening lines above at a smaller indent.
                        var path = new List<string>();
                        int indent = sa[i].Length - sa[i].TrimStart().Length;
                        for (int j = i - 1; j >= 0 && indent > 0; j--)
                        {
                            int ind = sa[j].Length - sa[j].TrimStart().Length;
                            if (ind < indent) { path.Insert(0, sa[j].Trim()); indent = ind; }
                        }
                        string Cut(string x) { x = x.Trim(); return x.Length > 300 ? x.Substring(0, 300) + "..." : x; }
                        return "; first difference at " + string.Join(" / ", path) + ": original " + Cut(sa[i]) + " | loaded " + Cut(sb[i]);
                    }
                return sa.Length == sb.Length ? "; snapshots equal (a field the checksum has and the snapshot not?)" : "; snapshots differ in length";
            }
            catch (Exception e) { return "; diff failed: " + e.Message; }
        }

        /// <summary>
        /// Saves the session, parses and loads the text with fresh defs, and checks the loaded match: no error or note,
        /// the same checksum, the invariants, and a second save identical to the first. The loaded session, or null.
        /// </summary>
        public static Twin SavePoint(MatchSession session, Result r)
        {
            var m = session.Match;
            int tick = m.State.Tick;
            string text;
            try { text = SaveFile.From(session).Write(); }
            catch (Exception e) { Broke(r, tick, "save threw: " + e); return null; }
            var notes = new List<string>();
            MatchSession loaded;
            string error;
            try { loaded = SaveFile.Load(SaveFile.Parse(text), Defs(), null, out error, notes); }
            catch (Exception e) { Broke(r, tick, "load threw: " + e); return null; }
            if (loaded == null) { Broke(r, tick, "load refused: " + error + " notes " + string.Join("; ", notes)); return null; }
            if (notes.Count > 0) Broke(r, tick, "load notes: " + string.Join("; ", notes));
            if (loaded.Match.Checksum() != m.Checksum()) { Broke(r, tick, "loaded checksum differs" + Diff(session, loaded)); return null; }
            var bad = Invariants.Check(loaded.Match.State, loaded.Match.Defs);
            if (bad.Count > 0) Broke(r, tick, "loaded match breaks invariants: " + string.Join("; ", bad));
            string again = SaveFile.From(loaded).Write();
            if (again != text)
            {
                var a = text.Split('\n'); var b = again.Split('\n');
                int i = 0;
                while (i < a.Length && i < b.Length && a[i] == b[i]) i++;
                Broke(r, tick, "save, load, save gave a different file at line " + i + ": " + (i < a.Length ? a[i] : "<end>") + " | " + (i < b.Length ? b[i] : "<end>"));
            }
            return new Twin { Session = loaded, From = tick };
        }

        /// <summary>Plays the spec with no checks and no observers at all: the plain final checksum and tick.</summary>
        public static Result PlayBare(Spec spec)
        {
            var r = new Result { Spec = spec };
            try
            {
                var session = NewSession(spec);
                var m = session.Match;
                var rng = new SimRandom((uint)(spec.Seed * 7 + 12345));
                var fuzz = new List<Command>();
                while (m.State.Winner == Winner.None && m.State.Tick < spec.MaxTicks)
                {
                    if (spec.Fuzzer != Fuzz.None && rng.Next(100) < spec.FuzzPercent)
                    {
                        fuzz.Clear();
                        if (spec.Fuzzer == Fuzz.Wild) WildCommands(rng, m, spec, fuzz);
                        else PlausibleCommands(rng, m, spec.Human, fuzz);
                        foreach (var c in fuzz) session.Enqueue(c);
                    }
                    session.Step();
                }
                r.Tick = m.State.Tick;
                r.Winner = m.State.Winner;
                r.Checksum = m.Checksum();
            }
            catch (Exception e) { r.Error = e; }
            return r;
        }

        // ---------------- Stall watch ----------------

        /// <summary>
        /// Watches for things that should move and do not: units that neither move, attack nor lose health for long,
        /// haulers stuck on the road, a builder whose head order never finishes, a wagon that never comes home.
        /// </summary>
        public sealed class StallWatch
        {
            sealed class Seen { public Vec2i Pos; public int Hp, Since, Cooldown; }
            readonly Dictionary<int, Seen> units = new Dictionary<int, Seen>();
            readonly Dictionary<int, Seen> haulers = new Dictionary<int, Seen>();
            readonly int[] builderHead = { 0, 0 }, builderSince = { 0, 0 };
            readonly int[] wagonSince = { -1, -1 };
            public readonly List<string> Found = new List<string>();
            readonly HashSet<string> reported = new HashSet<string>();
            readonly int[] heroLevel, heroXp;
            const int UnitLimit = 3600, HaulerLimit = 1800, BuilderLimit = 6000, WagonLimit = 6000;

            readonly int[] heroPurse = new int[10];
            readonly int[] paid = { -1, -1 };

            public StallWatch() { heroLevel = new int[10]; heroXp = new int[10]; }

            void Add(string key, string text) { if (reported.Add(key) && Found.Count < 30) Found.Add(text); }

            public void Watch(MatchState s, GameDefs d)
            {
                int t = s.Tick;
                var alive = new HashSet<int>();
                foreach (var u in s.Units)
                {
                    alive.Add(u.Id);
                    if (!units.TryGetValue(u.Id, out var seen)) { units[u.Id] = new Seen { Pos = u.Pos, Hp = u.Hp, Since = t, Cooldown = u.Cooldown }; continue; }
                    bool acted = u.Cooldown > seen.Cooldown; // fired: the cooldown was reset upwards
                    if (u.Pos.X != seen.Pos.X || u.Pos.Y != seen.Pos.Y || u.Hp != seen.Hp || acted) { seen.Pos = u.Pos; seen.Hp = u.Hp; seen.Since = t; }
                    seen.Cooldown = u.Cooldown;
                    if (u.Owner == Camps.Neutral || t - seen.Since < UnitLimit) continue;
                    if (u.IsHero)
                    {
                        var hs = s.Heroes[u.HeroIndex];
                        if (hs.Mode == HeroMode.Defend || hs.Mode == HeroMode.Heal || hs.Mode == HeroMode.Dead) continue;
                        if (Defence.InZone(s, d, hs.Owner, u.Pos)) continue; // waiting in town (no creeps to farm, shopping) is allowed
                        Add("u" + u.Id, "t" + t + " hero " + u.HeroIndex + " (p" + u.Owner + ", " + hs.Mode + ", lane " + hs.Lane + ") has not moved, fought or been hurt since t" + seen.Since + " at " + u.Pos.X / Geo.Tile + "," + u.Pos.Y / Geo.Tile + " target " + u.TargetEntityId + " blocker " + u.Blocker);
                    }
                    else
                        Add("u" + u.Id, "t" + t + " unit " + u.Id + " (p" + u.Owner + " def " + u.Def + " lane " + u.Lane + ") has not moved, fought or been hurt since t" + seen.Since + " at " + u.Pos.X / Geo.Tile + "," + u.Pos.Y / Geo.Tile + " target " + u.TargetEntityId + " blocker " + u.Blocker);
                }
                if (t % 600 == 0)
                {
                    var gone = new List<int>();
                    foreach (var k in units.Keys) if (!alive.Contains(k)) gone.Add(k);
                    foreach (var k in gone) units.Remove(k);
                }

                var hl = new HashSet<int>();
                foreach (var h in s.Gather.Haulers)
                {
                    hl.Add(h.Id);
                    if (!haulers.TryGetValue(h.Id, out var seen)) { haulers[h.Id] = new Seen { Pos = h.Pos, Since = t, Hp = (int)h.State }; continue; }
                    if (h.Pos.X != seen.Pos.X || h.Pos.Y != seen.Pos.Y || (int)h.State != seen.Hp || h.State == HaulerState.Down || h.State == HaulerState.Loading)
                    { seen.Pos = h.Pos; seen.Hp = (int)h.State; seen.Since = t; continue; }
                    if (t - seen.Since >= HaulerLimit)
                        Add("h" + h.Id, "t" + t + " hauler " + h.Id + " (p" + h.Owner + ", " + h.State + ", camp " + h.CampId + ", drop " + h.DropId + ") stood still since t" + seen.Since + " at " + h.Pos.X / Geo.Tile + "," + h.Pos.Y / Geo.Tile);
                }
                if (t % 600 == 0)
                {
                    var gone = new List<int>();
                    foreach (var k in haulers.Keys) if (!hl.Contains(k)) gone.Add(k);
                    foreach (var k in gone) haulers.Remove(k);
                }

                for (int p = 0; p < s.Builders.Length && p < 2; p++)
                {
                    var q = s.Builders[p].Queue;
                    int head = q.Count > 0 ? q[0].BuildingId : 0;
                    if (head != builderHead[p]) { builderHead[p] = head; builderSince[p] = t; }
                    else if (head != 0 && t - builderSince[p] >= BuilderLimit)
                        Add("b" + p + "-" + head, "t" + t + " builder p" + p + " still on building " + head + " since t" + builderSince[p] + " (queue " + q.Count + ")");
                }

                for (int p = 0; p < s.Shop.Players.Length && p < 2; p++)
                {
                    var sp = s.Shop.Players[p];
                    var cart = sp == null || sp.Wagon == null ? null : sp.Wagon.Cart;
                    if (cart == null) { wagonSince[p] = -1; continue; }
                    if (wagonSince[p] < 0) wagonSince[p] = t;
                    else if (t - wagonSince[p] >= WagonLimit)
                        Add("w" + p + "-" + cart.Id, "t" + t + " wagon p" + p + " on the road since t" + wagonSince[p] + " (" + cart.Leg + ", ticks " + cart.Ticks + ") at " + cart.Pos.X / Geo.Tile + "," + cart.Pos.Y / Geo.Tile);
                }

                // Gold ledger: what the heroes' purses lost this tick is exactly what their shop was paid (in the core game their gold is the town's).
                var spent = new long[2];
                for (int i = 0; i < s.Heroes.Length && i < heroPurse.Length; i++)
                {
                    var e = s.Heroes[i];
                    if (paid[0] >= 0 && e.Purse < heroPurse[i] && e.Owner >= 0 && e.Owner < 2) spent[e.Owner] += heroPurse[i] - e.Purse;
                    heroPurse[i] = e.Purse;
                }
                for (int p = 0; p < s.Shop.Players.Length && p < 2; p++)
                {
                    var sp = s.Shop.Players[p];
                    if (sp == null) continue;
                    if (paid[p] >= 0 && spent[p] > sp.Paid - paid[p] && !Stream.On(s))
                        Add("g" + p + "-" + t, "t" + t + " p" + p + " heroes' purses lost " + spent[p] + " but the shop was paid " + (sp.Paid - paid[p]));
                    paid[p] = sp.Paid;
                }
                if (s.Shop.Players.Length == 0) paid[0] = 0;

                for (int i = 0; i < s.Heroes.Length && i < heroLevel.Length; i++)
                {
                    var e = s.Heroes[i];
                    if (e.Level < heroLevel[i] || (e.Level == heroLevel[i] && e.Xp < heroXp[i]))
                        Add("x" + i + "-" + t, "t" + t + " hero " + i + " lost xp: level " + heroLevel[i] + " xp " + heroXp[i] + " -> level " + e.Level + " xp " + e.Xp);
                    heroLevel[i] = e.Level; heroXp[i] = e.Xp;
                }
            }

            public void Report(MatchState s, GameDefs d, List<string> into) { into.AddRange(Found); }
        }

        // ---------------- Fuzzers ----------------

        static Type[] commandTypes;

        /// <summary>Every concrete command type of the sim, found by reflection as CommandText does, sorted by name.</summary>
        public static Type[] CommandTypes()
        {
            if (commandTypes != null) return commandTypes;
            var list = new List<Type>();
            foreach (var t in typeof(Command).Assembly.GetTypes())
                if (typeof(Command).IsAssignableFrom(t) && !t.IsAbstract && t.IsPublic) list.Add(t);
            list.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
            return commandTypes = list.ToArray();
        }

        static int Pick(SimRandom rng, int n) { return n <= 0 ? 0 : rng.Next(n); }

        static int AnyEntityId(SimRandom rng, MatchState s)
        {
            int n = s.Buildings.Count + s.Units.Count;
            if (n == 0) return 1;
            int i = rng.Next(n);
            return i < s.Buildings.Count ? s.Buildings[i].Id : s.Units[i - s.Buildings.Count].Id;
        }

        static int WildInt(SimRandom rng, MatchState s, GameDefs d)
        {
            switch (rng.Next(14))
            {
                case 0: return -1;
                case 1: return 0;
                case 2: return 1;
                case 3: return 2;
                case 4: return rng.Next(8);
                case 5: return 100 + rng.Next(1000);
                case 6: return -2 - rng.Next(1000);
                case 7: return int.MaxValue;
                case 8: return int.MinValue;
                case 9: return AnyEntityId(rng, s);
                case 10: return AnyEntityId(rng, s);
                case 11: return s.NextEntityId + rng.Next(3);
                case 12: return Pick(rng, d.buildings.Count + 2);
                default: return rng.Next(40);
            }
        }

        /// <summary>One to three commands of random types with random, often invalid, fields.</summary>
        public static void WildCommands(SimRandom rng, Match m, Spec spec, List<Command> into)
        {
            var s = m.State;
            var types = CommandTypes();
            int n = 1 + rng.Next(3);
            for (int k = 0; k < n; k++)
            {
                var c = (Command)Activator.CreateInstance(types[rng.Next(types.Length)]);
                foreach (var f in c.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (f.Name == "Player") continue;
                    if (f.FieldType == typeof(int)) f.SetValue(c, WildInt(rng, s, m.Defs));
                    else if (f.FieldType == typeof(bool)) f.SetValue(c, rng.Next(2) == 0);
                    else if (f.FieldType == typeof(TilePos))
                        f.SetValue(c, rng.Next(6) == 0 ? new TilePos(WildInt(rng, s, m.Defs), WildInt(rng, s, m.Defs))
                            : new TilePos(rng.Next(s.Map.Width + 10) - 5, rng.Next(s.Map.Height + 10) - 5));
                    else if (f.FieldType.IsEnum)
                    {
                        var values = Enum.GetValues(f.FieldType);
                        int raw = rng.Next(5) == 0 ? 3 + rng.Next(250) : Convert.ToInt32(values.GetValue(rng.Next(values.Length)));
                        f.SetValue(c, Enum.ToObject(f.FieldType, raw));
                    }
                }
                int who = rng.Next(10);
                c.Player = !spec.FuzzEverySide || who < 7 ? spec.Human : who < 9 ? 1 - spec.Human : (rng.Next(2) == 0 ? -1 - rng.Next(3) : 2 + rng.Next(100));
                // A real player's resign would end the run at once: only players that do not exist resign.
                if (c is Resign && c.Player >= 0 && c.Player < 2) c.Player = 2 + rng.Next(100);
                into.Add(c);
                // The same command spammed now and then.
                if (rng.Next(8) == 0) for (int i = 0; i < 1 + rng.Next(5); i++) into.Add(c);
            }
        }

        static int OwnBuildingId(SimRandom rng, MatchState s, int player)
        {
            int n = 0;
            foreach (var b in s.Buildings) if (b.Owner == player) n++;
            if (n == 0) return 0;
            int pick = rng.Next(n);
            foreach (var b in s.Buildings) if (b.Owner == player && pick-- == 0) return b.Id;
            return 0;
        }

        static int OwnBuilding(SimRandom rng, MatchState s, int player, Func<Building, bool> fits, int otherwise)
        {
            int n = 0;
            foreach (var b in s.Buildings) if (b.Owner == player && b.Hp > 0 && fits(b)) n++;
            if (n == 0) return otherwise;
            int pick = rng.Next(n);
            foreach (var b in s.Buildings) if (b.Owner == player && b.Hp > 0 && fits(b) && pick-- == 0) return b.Id;
            return otherwise;
        }

        /// <summary>A command of a random type with fields drawn from what is legal (own ids, real slots, valid enums).</summary>
        public static void PlausibleCommands(SimRandom rng, Match m, int player, List<Command> into)
        {
            var s = m.State;
            var d = m.Defs;
            var types = CommandTypes();
            var type = types[rng.Next(types.Length)];
            if (type == typeof(Resign)) return; // a plausible human plays on
            var c = (Command)Activator.CreateInstance(type);
            c.Player = player;
            int slots = s.Players[player].BoardSlots.Length;
            foreach (var f in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (f.Name == "Player") continue;
                object v = null;
                switch (f.Name)
                {
                    case "BuildingId": case "MarketId": v = OwnBuildingId(rng, s, player); break;
                    case "Hero": v = rng.Next(s.TeamSize + 1) - (type == typeof(Cheer) ? 1 : 0); break;
                    case "Lane": v = Pick(rng, Math.Max(1, s.Map.Lanes.Length)); break;
                    case "Slot": case "From": case "To": v = Pick(rng, slots); break;
                    case "Item": v = d.shop != null && d.shop.items != null ? Pick(rng, d.shop.items.Count) : 0; break;
                    case "Research": v = d.tech != null && d.tech.research != null ? Pick(rng, d.tech.research.Count) : 0; break;
                    case "Into": case "Def": v = Pick(rng, d.buildings.Count); break;
                    case "UnitDef": v = rng.Next((d.units == null ? 0 : d.units.Count) + 1) - 1; break;
                    case "Count": v = rng.Next(6); break;
                    case "TargetId": v = Pick(rng, Targets.Count(s)); break;
                    case "Path": v = rng.Next(4); break;
                }
                if (v == null)
                {
                    if (f.FieldType == typeof(bool)) v = rng.Next(2) == 0;
                    else if (f.FieldType.IsEnum) { var values = Enum.GetValues(f.FieldType); v = values.GetValue(rng.Next(values.Length)); }
                    else if (f.FieldType == typeof(int)) v = rng.Next(6);
                    else if (f.FieldType == typeof(TilePos)) v = new TilePos(rng.Next(s.Map.Width), rng.Next(s.Map.Height));
                }
                f.SetValue(c, v);
            }
            // Soak round two: the towers and camps these act on, not any own building.
            if (c is RepairLaneTower rl) rl.BuildingId = OwnBuilding(rng, s, player, b => d.buildings[b.Def].laneTier > 0, rl.BuildingId);
            if (c is FortifyBuilding fb) fb.BuildingId = OwnBuilding(rng, s, player, b => Gathering.IsCamp(d, b.Def), fb.BuildingId);
            if (c is PlaceBuilding pb)
            {
                // A placeable def at a spot that passes, near the hall, if one is found in a few tries. Soak round two:
                // one time in three the spot is first tried under a unit that stands there (own, enemy or neutral).
                var hall = s.Map.TownHalls[player];
                bool found = false;
                if (rng.Next(3) == 0 && s.Units.Count > 0)
                    for (int tries = 0; tries < 20 && !found; tries++)
                    {
                        var u = s.Units[rng.Next(s.Units.Count)];
                        if (u.Hp <= 0) continue;
                        var o = new TilePos(u.Pos.X / Geo.Tile - rng.Next(2), u.Pos.Y / Geo.Tile - rng.Next(2));
                        if (Placement.Validate(s, d, player, pb.Def, o) == PlacementResult.Ok) { pb.Origin = o; found = true; }
                    }
                for (int tries = 0; tries < 40 && !found; tries++)
                {
                    var o = new TilePos(hall.X + rng.Next(41) - 20, hall.Y + rng.Next(41) - 20);
                    if (Placement.Validate(s, d, player, pb.Def, o) == PlacementResult.Ok) { pb.Origin = o; found = true; }
                }
                if (!found) return;
            }
            into.Add(c);
        }
    }
}
