using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>
    /// The soak-and-fuzz harness: plays whole matches (bots on both sides, optionally a random "human" on one side),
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
            public string[] Comps;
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

            public override string ToString()
            {
                return Layout + " seed " + Seed + " team " + TeamSize + " human p" + Human + " comps "
                    + (Comps == null ? "drawn" : (Comps[0] ?? "*") + "/" + (Comps[1] ?? "*")) + (HumanBot ? "" : " (no human bot)")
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
            public int Commands, FuzzCommands;
            public int MaxUnits, MaxHaulers;
            public long Millis;
            public bool Failed => Error != null || Broken.Count > 0;

            public string Line()
            {
                var sb = new StringBuilder();
                sb.Append(Spec).Append(": tick ").Append(Tick).Append(' ').Append(Winner).Append(Sundown ? " (sundown)" : "")
                    .Append(" cs ").Append(Checksum.ToString("x16")).Append(" cmds ").Append(Commands).Append(" fuzz ").Append(FuzzCommands)
                    .Append(" units<=").Append(MaxUnits).Append(" haulers<=").Append(MaxHaulers).Append(' ').Append(Millis).Append("ms");
                if (Error != null) sb.Append("\n  EXCEPTION at tick ").Append(ErrorTick).Append(": ").Append(Error);
                if (Broken.Count > 0) sb.Append("\n  BROKEN from tick ").Append(FirstBrokenTick).Append(":\n    ").Append(string.Join("\n    ", Broken));
                if (Stalls.Count > 0) sb.Append("\n  STALLS:\n    ").Append(string.Join("\n    ", Stalls));
                return sb.ToString();
            }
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
            var session = new MatchSession(spec.Layout, spec.Seed, spec.TeamSize, spec.Human, Defs(), spec.Comps);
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
                while (m.State.Winner == Winner.None && m.State.Tick < spec.MaxTicks)
                {
                    if (spec.Fuzzer != Fuzz.None && rng.Next(100) < spec.FuzzPercent)
                    {
                        fuzz.Clear();
                        if (spec.Fuzzer == Fuzz.Wild) WildCommands(rng, m, spec, fuzz);
                        else PlausibleCommands(rng, m, spec.Human, fuzz);
                        foreach (var c in fuzz)
                        {
                            r.FuzzCommands++;
                            if (r.FirstCommandText == null) r.FirstCommandText = CommandText.Write(c);
                            session.Enqueue(c);
                        }
                    }
                    r.ErrorTick = m.State.Tick;
                    session.Step();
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

                // Gold ledger: what the heroes' purses lost this tick is exactly what their shop was paid.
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
                    if (paid[p] >= 0 && spent[p] > sp.Paid - paid[p])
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
                    else if (f.FieldType == typeof(int)) v = rng.Next(4);
                    else if (f.FieldType == typeof(TilePos)) v = new TilePos(0, 0);
                }
                f.SetValue(c, v);
            }
            if (c is PlaceBuilding pb)
            {
                // A placeable def at a spot that passes, near the hall, if one is found in a few tries.
                var hall = s.Map.TownHalls[player];
                bool found = false;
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
