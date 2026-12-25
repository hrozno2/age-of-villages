using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;

namespace AgeOfVillages.Sim
{
    /// <summary>Left out of a save: a cache the match rebuilds by itself (flow fields, copies of defs, scratch).</summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class NotSavedAttribute : Attribute { }

    /// <summary>
    /// Saved, but restored only when the save was made under the same defs; otherwise the new match's own value stays
    /// (a cache shaped by the defs and rebuilt from them on the next step).
    /// </summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class SaveDerivedAttribute : Attribute { }

    /// <summary>
    /// An int (or every int of a list or array, or a def object) that indexes a defs list (see <see cref="DefList"/>):
    /// saved by the def's id, so a reordered list still loads and a removed def is dropped. With When set, it applies
    /// only while that int or enum field of the same object equals Is (the first match wins, then one without When).
    /// </summary>
    [AttributeUsage(AttributeTargets.Field, AllowMultiple = true)]
    public sealed class SaveDefAttribute : Attribute
    {
        public readonly string List;
        public string When;
        public int Is;
        public SaveDefAttribute(string list) { List = list; }
    }

    /// <summary>An array with one entry per def of a defs list, saved as id=value so it survives a changed list.</summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class SaveByDefAttribute : Attribute
    {
        public readonly string List;
        public SaveByDefAttribute(string list) { List = list; }
    }

    /// <summary>The defs lists a save refers to by id, by short name.</summary>
    public static class DefList
    {
        public const string Building = "b", Unit = "u", Hero = "h", Item = "i", Research = "r", Focus = "f", Comp = "c",
            CampKind = "k", CampUnit = "m", Personality = "p", Upgrade = "g", Build = "d", Perk = "e", Line = "l";

        internal static string Path(string alias)
        {
            switch (alias)
            {
                case Building: return "buildings";
                case Unit: return "units";
                case Hero: return "heroes";
                case Item: return "shop.items";
                case Research: return "tech.research";
                case Focus: return "comps.focuses";
                case Comp: return "comps.comps";
                case CampKind: return "lane.campKinds";
                case CampUnit: return "lane.campUnits";
                case Personality: return "morale.personalities";
                case Upgrade: return "houseRules.stream.upgrades";
                case Build: return "houseRules.stream.board.builds";
                case Perk: return "houseRules.stream.board.perks";
                case Line: return "houseRules.stream.lines";
                default: return null;
            }
        }
    }

    /// <summary>
    /// The match as it stands, for a save: the state, both bots' memory and the commands queued for the next tick,
    /// written field by field (by name) and read back onto a new match made from the save's setup under today's defs.
    /// A key the reader does not know is skipped; a key it misses keeps the new match's value; a def that is gone is
    /// dropped with a note. Integers, bools, enums and strings only: the simulation has no floats.
    /// <para>Format, one item per line (leading spaces are only for reading): "key=token", "key {" ... "}" for an object,
    /// "key [" ... "]" for a list of objects ("{" ... "}" or "~" per element), "key [table A B ..." for a list of flat
    /// objects, one row of tokens per line. Tokens: integers, 1/0 for bools, enum names, 'text (percent-escaped), ~ for
    /// null, x,y for a tile or point, alias:id for a def (see <see cref="DefList"/>), [a b c] for a list (a*n repeats a
    /// n times), {k=v ...} for a map.</para>
    /// <para>Reflection reads every instance field, public or not. A Mono player keeps them (user assemblies are not
    /// stripped); an IL2CPP build needs the sim assembly preserved (Assets/Game/Sim/link.xml does that).</para>
    /// </summary>
    public static class Snapshot
    {
        public const int Version = 1;

        /// <summary>The snapshot of the session's match, without the leading "snapshot=" line.</summary>
        public static string Write(MatchSession session)
        {
            var w = new Writer(new DefTables(session.Match.Defs));
            w.Line(0, "defs", Fingerprint(session.Match.Defs));
            w.Line(0, "botPlaysHuman", session.BotPlaysHuman ? "1" : "0");
            w.Object(0, "state", session.Match.State);
            w.Object(0, "bot", session.EnemyBot);
            w.Object(0, "humanBot", session.HumanSideBot);
            for (int i = 0; i < session.OtherBots.Length; i++) w.Object(0, "seatBot" + i, session.OtherBots[i]); // more than two seats
            w.Raw(0, "pending [");
            foreach (var c in session.Match.Pending) w.Raw(1, CommandText.Write(c));
            w.Raw(0, "]");
            return w.Text;
        }

        /// <summary>
        /// A new session from the save's setup with the saved state laid over it, repaired where today's defs make it
        /// invalid. Notes say what was dropped, clamped or skipped. Throws when the snapshot cannot be read at all.
        /// </summary>
        public static MatchSession Restore(SaveFile save, GameDefs defs, List<string> notes)
        {
            var session = new MatchSession(save.Layout, save.Seed, save.TeamSize, save.HumanPlayer, defs, save.Comps, save.Bonuses, factions: save.Factions, botLevel: save.BotLevel, races: save.Races, weather: save.Weather, houseRules: save.HouseRules, openCalls: save.OpenCalls, hand: save.Hand, mission: save.Mission, training: save.Training);
            var d = session.Match.Defs;
            var root = Tree.Parse(save.Snapshot);
            var r = new Reader(new DefTables(d), root.Text("defs") == Fingerprint(d));
            var s = session.Match.State;
            var shape = Shape.Of(s);
            r.FixedArrays = true;
            if (root.Fields.TryGetValue("state", out var state)) r.Apply(state, s, "state");
            else throw new FormatException("the snapshot has no state");
            r.FixedArrays = false;
            if (root.Fields.TryGetValue("bot", out var bot)) r.Apply(bot, session.EnemyBot, "bot");
            if (root.Fields.TryGetValue("humanBot", out var humanBot)) r.Apply(humanBot, session.HumanSideBot, "humanBot");
            for (int i = 0; i < session.OtherBots.Length; i++)
                if (root.Fields.TryGetValue("seatBot" + i, out var seatBot)) r.Apply(seatBot, session.OtherBots[i], "seatBot" + i);
            session.BotPlaysHuman = root.Text("botPlaysHuman") == "1";
            session.Recorded.AddRange(save.Commands);

            Camps.RenumberNeutral(s);
            Repair(s, d, r);
            // Caches built from the state: dropped, so they are rebuilt on first use from what was loaded.
            s.FlowFields = null;
            s.Open = null;
            s.WallGrid = null;
            Walls.Init(s, d);
            SupportSystem.FitCache(s, d);
            Groves.Ensure(s); // peoples round, Elves: the regrown forest back on the new map, before any path is built
            if (s.Land != null) s.Land.Full = null;
            Land.Ensure(s, d); // land round: the felled trees off the new map again
            if (s.Tech != null && s.Tech.Players != null)
                for (int p = 0; p < s.Tech.Players.Length; p++)
                    if (s.Tech.Players[p] != null && s.Tech.Players[p].Done != null) TownTech.RebuildEffective(s, d, p);
            if (!r.SameDefs) // an update may have made a building weaker
                foreach (var b in s.Buildings) b.Hp = Math.Min(b.Hp, TownTech.MaxHp(s, d, b));

            if (root.Fields.TryGetValue("pending", out var pending) && pending.Items != null)
                foreach (var line in pending.Items)
                {
                    if (string.IsNullOrEmpty(line.Value)) continue;
                    try { session.Match.Enqueue(CommandText.Parse(line.Value)); }
                    catch (Exception e) when (e is FormatException || e is ArgumentException || e is OverflowException) { r.Note("dropped a queued command (" + e.Message + ")"); }
                }

            // Soak round two: a damaged save is refused (the caller then tries the replay) rather than loaded half right.
            // The setup's shape must be the new match's, and the state must hold together; under the same defs every
            // field must read and the checksum agree, so any note there means the file was damaged.
            if (!Shape.Of(s).Equals(shape)) throw new FormatException("the snapshot's shape does not fit its setup (team size, map or sides)");
            var broken = Check(s, d);
            if (broken.Count > 0) throw new FormatException("the snapshot does not hold together: " + string.Join("; ", broken));
            // Keys this build does not have, or misses, come from another version and are let be (the check above holds);
            // a value that cannot be read, or a whole save with every key and the wrong checksum, is damage.
            if (r.SameDefs && r.Unreadable > 0)
            {
                var why = new List<string>();
                r.CopyNotes(why);
                throw new FormatException("the snapshot is damaged: " + string.Join("; ", why));
            }
            if (r.SameDefs && r.Unknown == 0 && r.Missing == 0 && session.Match.Checksum() != save.Checksum)
                throw new FormatException("the loaded match differs from the saved checksum (same defs): the snapshot is damaged");
            if (r.Missing > 0) r.Note(r.Missing + " values were missing from the save; the new match's stand");
            r.CopyNotes(notes);
            return session;
        }

        /// <summary>A stable hash of the defs (the wall pieces a match adds to the buildings left out), as hex.</summary>
        public static string Fingerprint(GameDefs d)
        {
            var h = Match.Fnv.Start();
            var skip = new HashSet<string>();
            if (d.walls != null && d.walls.pieces != null) foreach (var p in d.walls.pieces) if (p != null && p.id != null) skip.Add(p.id);
            HashValue(ref h, d, typeof(GameDefs), skip, 0);
            return h.Value.ToString("x16", CultureInfo.InvariantCulture);
        }

        static void HashValue(ref Match.Fnv h, object v, Type t, HashSet<string> skipBuildings, int depth)
        {
            if (depth > 32) return;
            if (v == null) { h.Add(-1); return; }
            if (v is string str) { h.Add(str.Length); foreach (char c in str) h.Add(c); return; }
            if (v is bool b) { h.Add(b); return; }
            if (v is Enum) { h.Add(Convert.ToInt32(v, CultureInfo.InvariantCulture)); return; }
            if (v is float f) { h.Add(BitConverter.ToInt32(BitConverter.GetBytes(f), 0)); return; }
            if (v is double dbl) { long l = BitConverter.DoubleToInt64Bits(dbl); h.Add((int)l); h.Add((int)(l >> 32)); return; }
            if (v.GetType().IsPrimitive) { long l = Convert.ToInt64(v, CultureInfo.InvariantCulture); h.Add((int)l); h.Add((int)(l >> 32)); return; }
            if (v is IList list)
            {
                h.Add(list.Count);
                foreach (var e in list)
                {
                    if (e is BuildingDef bd && skipBuildings.Contains(bd.id ?? "")) continue;
                    HashValue(ref h, e, e == null ? typeof(object) : e.GetType(), skipBuildings, depth + 1);
                }
                return;
            }
            var fields = v.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance);
            Array.Sort(fields, (x, y) => string.CompareOrdinal(x.Name, y.Name));
            foreach (var fi in fields)
            {
                foreach (char c in fi.Name) h.Add(c);
                HashValue(ref h, fi.GetValue(v), fi.FieldType, skipBuildings, depth + 1);
            }
        }

        // ---------------- Repair: what today's defs make invalid ----------------

        static void Repair(MatchState s, GameDefs d, Reader r)
        {
            int nb = d.buildings != null ? d.buildings.Count : 0;
            int nu = d.units != null ? d.units.Count : 0;
            int nh = d.heroes != null ? d.heroes.Count : 0;
            int ni = d.shop != null && d.shop.items != null ? d.shop.items.Count : 0;
            int nm = d.lane != null && d.lane.campUnits != null ? d.lane.campUnits.Count : 0;

            for (int i = s.Buildings.Count - 1; i >= 0; i--)
            {
                var b = s.Buildings[i];
                if (b.Def >= 0 && b.Def < nb) continue;
                if (b.Owner >= 0 && b.Owner < s.Players.Length) { s.Players[b.Owner].Wood += b.PaidWood * 1000; s.Players[b.Owner].Gold += b.PaidGold * 1000; }
                s.Occupancy.ClearId(b.Id);
                s.Buildings.RemoveAt(i);
                r.Note("took down a building this version does not have; what it cost went back to its town");
            }
            // Walls and gates took a worker until 20 December 2026: a building that asks for fewer people now sends the rest home.
            foreach (var b in s.Buildings)
            {
                int places = d.buildings[b.Def].workers;
                if (b.Assigned <= places) continue;
                b.Assigned = places;
                if (b.Workers > places) b.Workers = places;
                r.Note("sent workers home from a building that needs fewer now");
            }
            // The core game's lists: what today's defs no longer have goes, a brew that is new starts empty.
            var core = s.HouseRules;
            core.Upgraded.RemoveAll(x => x < 0);
            core.Researching.RemoveAll(x => x.Upgrade < 0);
            core.BoardPerks.RemoveAll(x => x < 0);
            int brews = Stream.On(s) ? d.houseRules.stream.brews.Count : 0;
            foreach (var side in core.Spoils)
            {
                while (side.Stock.Count < brews) side.Stock.Add(0);
                if (side.Stock.Count > brews) side.Stock.RemoveRange(brews, side.Stock.Count - brews);
                if (side.Brew >= brews) side.Brew = -1;
            }
            foreach (var bu in s.Builders)
                if (bu != null && bu.Queue != null && bu.Queue.RemoveAll(o => o.Def < 0 || o.Def >= nb) > 0) r.Note("dropped a build order whose def no longer exists");

            for (int i = s.Units.Count - 1; i >= 0; i--)
            {
                var u = s.Units[i];
                if (u.IsHero) continue;
                int n = u.Owner == Camps.Neutral ? nm : nu;
                if (u.Def >= 0 && u.Def < n) continue;
                s.Units.RemoveAt(i);
                r.Note("removed a unit whose def no longer exists");
            }

            int maxLevel = d.rules != null && d.rules.heroLevelXp != null && d.rules.heroLevelXp.Count > 0 ? d.rules.heroLevelXp.Count : int.MaxValue;
            foreach (var h in s.Heroes)
            {
                if (h == null) continue;
                if (Stream.On(s)) { h.Stance = HeroStance.Steady; h.Focus = HeroFocus.Push; } // no orders any more: an older save's go
                if (nh > 0 && (h.Def < 0 || h.Def >= nh)) { h.Def = 0; r.Note("a hero whose def no longer exists became " + d.heroes[0].id); }
                if (h.Level > maxLevel) { h.Level = maxLevel; r.Note("clamped a hero level to today's maximum"); }
                int gone = h.Items != null ? h.Items.RemoveAll(x => x < 0 || x >= ni) : 0;
                if (gone > 0)
                {
                    // The shop's tally of items sold goes down with them, so it still adds up to what the heroes own.
                    var shop = s.Shop != null && s.Shop.Players != null && h.Owner >= 0 && h.Owner < s.Shop.Players.Length ? s.Shop.Players[h.Owner] : null;
                    if (shop != null) shop.Sold = Math.Max(0, shop.Sold - gone);
                    r.Note("dropped a hero's item that no longer exists");
                }
            }

            if (Stream.On(s) && !TrainingSystem.On(s)) // no workers by hand any more: an older save's workplaces fill themselves; the shop opens as it always does
            {
                foreach (var p in s.Players) p.WorkersSetByHand = false;
                foreach (var b in s.Buildings) if (b.HandSet && b.Id != ShopSystem.BuildingOf(s, b.Owner)?.Id && !s.Demolish.Ids.Contains(b.Id)) b.HandSet = false;
            }
            foreach (var p in s.Players)
                for (int i = 0; p.BoardSlots != null && i < p.BoardSlots.Length; i++)
                    if (p.BoardSlots[i] < -1 || p.BoardSlots[i] >= nu) { p.BoardSlots[i] = -1; r.Note("cleared a board slot whose unit no longer exists"); }

            if (s.Shop != null && s.Shop.Players != null)
                foreach (var sp in s.Shop.Players)
                {
                    if (sp == null) continue;
                    for (int i = sp.Queue.Count - 1; i >= 0; i--)
                    {
                        if (sp.Queue[i] >= 0 && sp.Queue[i] < ni) continue;
                        sp.Queue.RemoveAt(i);
                        if (i < sp.QueueFor.Count) sp.QueueFor.RemoveAt(i);
                        if (i == 0) sp.Progress = 0;
                        r.Note("dropped a queued craft whose item no longer exists");
                    }
                    for (int i = sp.Shelf.Count - 1; i >= 0; i--)
                    {
                        if (sp.Shelf[i] >= 0 && sp.Shelf[i] < ni) continue;
                        sp.Shelf.RemoveAt(i);
                        if (i < sp.ShelfIdle.Count) sp.ShelfIdle.RemoveAt(i);
                        if (i < sp.ShelfFor.Count) sp.ShelfFor.RemoveAt(i);
                        if (i < sp.ShelfAt.Count) sp.ShelfAt.RemoveAt(i);
                        r.Note("dropped a shelf item that no longer exists");
                    }
                    var cart = sp.Wagon != null ? sp.Wagon.Cart : null;
                    if (cart != null)
                        for (int i = cart.Items.Count - 1; i >= 0; i--)
                        {
                            if (cart.Items[i] >= 0 && cart.Items[i] < ni) continue;
                            cart.Items.RemoveAt(i);
                            if (i < cart.For.Count) cart.For.RemoveAt(i);
                            r.Note("dropped a wagon item that no longer exists");
                        }
                    for (int slot = 0; sp.Path != null && slot < sp.Path.Length; slot++)
                    {
                        var h = Teams.At(s, Array.IndexOf(s.Shop.Players, sp), slot);
                        if (h != null && sp.Path[slot] >= BuildPaths.Count(d, h.Def)) { sp.Path[slot] = -1; r.Note("cleared a build path that no longer exists"); }
                    }
                }

            if (s.Tech != null && d.tech != null)
            {
                int tiers = d.tech.hallTiers != null ? d.tech.hallTiers.Count : 0;
                if (s.Tech.Players != null)
                    foreach (var tp in s.Tech.Players)
                        if (tp != null && tiers > 0 && tp.HallTier > tiers) { tp.HallTier = tiers; r.Note("clamped a hall tier to today's maximum"); }
                int nr = d.tech.research != null ? d.tech.research.Count : 0;
                foreach (var e in s.Tech.Buildings)
                {
                    if (d.tech.maxLevel >= 1 && e.Level > d.tech.maxLevel) { e.Level = d.tech.maxLevel; r.Note("clamped a building level to today's maximum"); }
                    bool bad = e.Job == TechJob.Research && (e.JobWhat < 0 || e.JobWhat >= nr)
                        || e.Job == TechJob.Upgrade && (e.JobWhat < 0 || e.JobWhat >= nb)
                        || e.Job == TechJob.Level && d.tech.maxLevel >= 1 && e.JobWhat > d.tech.maxLevel
                        || e.Job == TechJob.Tier && tiers > 0 && e.JobWhat > tiers;
                    if (!bad) continue;
                    e.Job = TechJob.None; e.JobWhat = 0; e.JobTicks = 0; e.JobTotal = 0;
                    r.Note("stopped a building job that today's rules no longer have");
                }
            }

            int kinds = d.lane != null && d.lane.campKinds != null ? d.lane.campKinds.Count : 0;
            if (s.Lane != null && s.Lane.Camps != null)
                foreach (var c in s.Lane.Camps)
                    if (c != null && kinds > 0 && (c.Kind < 0 || c.Kind >= kinds)) { c.Kind = 0; r.Note("a camp whose kind no longer exists became " + d.lane.campKinds[0].id); }

            if (s.Morale != null)
            {
                int np = d.morale != null && d.morale.personalities != null ? d.morale.personalities.Count : 0;
                foreach (var m in s.Morale.Heroes)
                {
                    if (m == null) continue;
                    if (np > 0 && (m.Personality < 0 || m.Personality >= np)) { m.Personality = 0; r.Note("a personality that no longer exists became " + d.morale.personalities[0].id); }
                    int n = m.Ask == AskKind.Building ? nb : m.Ask == AskKind.Bond ? nu : ni;
                    if (m.Ask != AskKind.None && (m.AskSubject < 0 || m.AskSubject >= n || m.AskItem >= ni))
                    {
                        m.Ask = AskKind.None;
                        m.AskSubject = m.AskItem = m.AskLane = -1;
                        r.Note("dropped a hero's request for something that no longer exists");
                    }
                }
                if (!r.SameDefs)
                {
                    int groups = d.morale != null && d.morale.lines != null ? d.morale.lines.Count : 0;
                    int dropped = s.Morale.Chat.RemoveAll(e => e.Group < 0 || e.Group >= groups || e.Line >= d.morale.lines[e.Group].lines.Count);
                    if (dropped > 0) r.Note("dropped " + dropped + " old chat lines that today's chat no longer has");
                    for (int i = 0; i < s.Morale.Chat.Count; i++)
                    {
                        var e = s.Morale.Chat[i];
                        if (e.Item >= ni) e.Item = -1;
                        if (e.Building >= nb) e.Building = -1;
                        if (e.Unit >= nu) e.Unit = -1;
                        s.Morale.Chat[i] = e;
                    }
                }
            }

            if (s.Team != null && s.Team.Comp != null && d.comps != null)
            {
                int nc = d.comps.comps != null ? d.comps.comps.Count : 0, nf = d.comps.focuses != null ? d.comps.focuses.Count : 0;
                foreach (var side in s.Team.Comp.Sides)
                {
                    if (side == null) continue;
                    if (side.Comp >= nc) side.Comp = -1;
                    if (side.Focus >= nf) side.Focus = -1;
                }
            }

            if (Stream.On(s)) RepairCore(s, d, r);
            if (s.Fort != null && d.fort != null && d.fort.wallLevels != null)
                foreach (var side in s.Fort.Sides)
                    if (side != null && side.Level > d.fort.wallLevels.Count) { side.Level = d.fort.wallLevels.Count; r.Note("clamped a Town Wall level to today's maximum"); }
        }

        // The core game's picks are saved as places in their lists: one past the end of today's list is dropped.
        static void RepairCore(MatchState s, GameDefs d, Reader r)
        {
            var st = s.HouseRules;
            var rules = d.houseRules.stream;
            int builds = rules.board != null && rules.board.builds != null ? rules.board.builds.Count : 0, perks = rules.board != null && rules.board.perks != null ? rules.board.perks.Count : 0;
            int cards = rules.squad != null && rules.squad.cards != null ? rules.squad.cards.Count : 0, brews = rules.brews.Count;
            int gone = st.BoardPerks.RemoveAll(x => x % 1000 >= perks) + st.Upgraded.RemoveAll(x => x % 1000 >= rules.upgrades.Count);
            foreach (var j in st.Researching) if (j.Upgrade < rules.upgrades.Count) st.Upgraded.Add(j.Player * 1000 + j.Upgrade); // paid for: done
            st.Researching.Clear();
            TownLines.FromBuildings(s);
            for (int p = 0; p < s.Players.Length; p++)
            {
                if (st.BoardPick[p] >= builds) { st.BoardPick[p] = st.BoardTown[p] = st.BoardBoom[p] = -1; gone++; }
                if (st.Squad[p] >= cards) { st.Squad[p] = -1; gone++; }
                var side = st.Spoils[p];
                if (side.Brew >= brews) { side.Brew = -1; gone++; }
                while (side.Stock.Count < brews) side.Stock.Add(0);
                if (side.Stock.Count > brews) side.Stock.RemoveRange(brews, side.Stock.Count - brews);
            }
            for (int i = 0; i < st.BuffOf.Length; i++) if (st.BuffOf[i] >= brews) { st.BuffOf[i] = -1; st.BuffTicks[i] = 0; gone++; }
            if (gone > 0) r.Note("dropped " + gone + " picks, upgrades or brews that no longer exist");
            if (r.SameDefs) return;
            // Pairs of good neighbours are told apart by their place in the list, which may be another one now.
            foreach (var u in s.Units) u.Gifts = 0;
            foreach (var side in st.Deep.Sides) foreach (var u in side.Under) u.Gifts = 0;
            st.Dropped += st.Events.Count;
            st.Events.Clear();
        }

        // ---------------- Check: a loaded state must hold together ----------------

        /// <summary>The shape a match of this setup has (fixed for the whole match), taken from the fresh session.</summary>
        internal struct Shape
        {
            public int TeamSize, Players, Heroes, TeamHeroes, Width, Height, Tiles, Builders, Points, Shops, Supports, Forts;

            public static Shape Of(MatchState s)
            {
                return new Shape
                {
                    TeamSize = s.TeamSize, Players = s.Players.Length, Heroes = s.Heroes.Length,
                    TeamHeroes = s.Team != null && s.Team.Heroes != null ? s.Team.Heroes.Length : -1,
                    Width = s.Map.Width, Height = s.Map.Height, Tiles = s.Map.Tiles != null ? s.Map.Tiles.Length : -1,
                    Builders = s.Builders.Length, Points = s.Points.Length,
                    Shops = s.Shop != null && s.Shop.Players != null ? s.Shop.Players.Length : -1,
                    Supports = s.Support != null && s.Support.Sides != null ? s.Support.Sides.Length : -1,
                    Forts = s.Fort != null && s.Fort.Sides != null ? s.Fort.Sides.Length : -1,
                };
            }
        }

        /// <summary>
        /// The rules a loaded state must keep for the match to run (soak harness Invariants, the same list): ids unique
        /// and in range, every reference to a unit or building pointing at one that is there, health, stock, timers and
        /// counts in range, buildings on their own footprint, the setup's shape unchanged. Broken rules as plain lines;
        /// empty is good. A save that breaks any is refused rather than loaded half right.
        /// </summary>
        public static List<string> Check(MatchState s, GameDefs d)
        {
            var bad = new List<string>();
            try { CheckAll(s, d, bad); }
            catch (Exception e) { bad.Add("the check threw " + e.GetType().Name + ": " + e.Message + Where(e)); }
            return bad;
        }

        // Where a check threw (its top frames), so a save that will not load says which rule tripped.
        static string Where(Exception e)
        {
            var lines = (e.StackTrace ?? "").Split('\n');
            string at = "";
            for (int i = 0; i < lines.Length && i < 3; i++) at += " <" + lines[i].Trim();
            return at;
        }

        static void CheckAll(MatchState s, GameDefs d, List<string> bad)
        {
            void Bad(string what) { if (bad.Count < 20) bad.Add(what); }
            var map = s.Map;
            if (map == null || map.Tiles == null || map.Width <= 0 || map.Height <= 0 || map.Tiles.Length != map.Width * map.Height) { Bad("the map"); return; }
            if (s.Occupancy == null || !s.Occupancy.Fits(map.Width, map.Height)) { Bad("the occupancy grid"); return; }
            if (map.TownHalls == null || map.TownHalls.Length < 2 || map.Points == null || map.LaneTowers == null || map.Lanes == null
                || map.Arroyo == null) { Bad("a part of the map is missing"); return; } // Camps and ResourcePoints are null on the old maps
            foreach (var t in map.TownHalls) if (!map.InBounds(t.X, t.Y)) Bad("a town hall site off the map");
            for (int l = 0; l < map.Lanes.Length; l++)
            {
                var lane = map.Lanes[l];
                if (lane == null || lane.Waypoints == null) { Bad("lane " + l + " has no waypoints"); return; }
                foreach (var t in lane.Waypoints) if (!map.InBounds(t.X, t.Y)) Bad("lane " + l + " waypoint off the map");
            }
            if (s.Players == null || s.Buildings == null || s.Units == null || s.Heroes == null || s.Builders == null || s.Points == null
                || s.Lane == null || s.Team == null || s.Tech == null || s.Gather == null || s.Support == null || s.Shop == null
                || s.Morale == null || s.Fort == null || s.Plan == null || s.Econ == null || s.Rng == null) { Bad("a part of the state is missing"); return; }
            int nb = d.buildings.Count, nu = d.units != null ? d.units.Count : 0, ni = d.shop != null && d.shop.items != null ? d.shop.items.Count : 0;
            long w = (long)map.Width * Geo.Tile, h = (long)map.Height * Geo.Tile;
            bool OnMap(Vec2i p) { return p.X >= 0 && p.Y >= 0 && p.X < w && p.Y < h; }
            int targets = Targets.Count(s);

            var buildings = new Dictionary<int, Building>();
            var units = new Dictionary<int, Unit>();
            var ids = new HashSet<int>();
            foreach (var b in s.Buildings)
            {
                if (b == null) { Bad("a null building"); return; }
                if (b.Id <= 0 || b.Id >= s.NextEntityId || !ids.Add(b.Id)) Bad("building id " + b.Id);
                buildings[b.Id] = b;
            }
            foreach (var u in s.Units)
            {
                if (u == null) { Bad("a null unit"); return; }
                if (u.Id <= 0 || u.Id >= s.NextEntityId || !ids.Add(u.Id)) Bad("unit id " + u.Id);
                units[u.Id] = u;
            }
            if (bad.Count > 0) return;

            for (int p = 0; p < s.Players.Length; p++)
            {
                var pl = s.Players[p];
                if (pl == null || pl.BoardSlots == null || pl.SlotActive == null || pl.SlotUnitId == null || pl.HeldBack == null || pl.TokensSeen == null) { Bad("p" + p + " is missing a part"); continue; }
                if (pl.Food < 0 || pl.Wood < 0 || pl.Gold < 0) Bad("p" + p + " negative stock");
                if (pl.Population < 0 || pl.Enlisted < 0 || pl.PopulationCap < 0) Bad("p" + p + " negative population");
                if (pl.WaveCountdown < 0) Bad("p" + p + " negative wave countdown");
                if (pl.TargetId < 0 || pl.TargetId >= targets) Bad("p" + p + " target " + pl.TargetId);
                if (pl.SlotActive.Length != pl.BoardSlots.Length || pl.SlotUnitId.Length != pl.BoardSlots.Length) Bad("p" + p + " board lists differ in length");
                for (int i = 0; i < pl.BoardSlots.Length; i++)
                {
                    if (pl.BoardSlots[i] < -1 || pl.BoardSlots[i] >= nu) Bad("p" + p + " board slot " + i + " def " + pl.BoardSlots[i]);
                    if (i < pl.SlotUnitId.Length && pl.SlotUnitId[i] != 0 && !units.ContainsKey(pl.SlotUnitId[i])) Bad("p" + p + " board slot " + i + " unit " + pl.SlotUnitId[i]);
                }
                if (pl.HeldBack.Length != pl.TokensSeen.Length) Bad("p" + p + " token lists differ in length");
                for (int i = 0; i < pl.HeldBack.Length && i < pl.TokensSeen.Length; i++) if (pl.HeldBack[i] < 0 || pl.TokensSeen[i] < 0) Bad("p" + p + " negative tokens");
            }

            foreach (var b in s.Buildings)
            {
                if (b.Def < 0 || b.Def >= nb) { Bad("building " + b.Id + " def " + b.Def); continue; }
                var def = d.buildings[b.Def];
                string tag = "building " + b.Id;
                if (b.Owner < 0 || b.Owner >= s.Players.Length) { Bad(tag + " owner " + b.Owner); continue; }
                if (b.Hp <= 0 && !(def.id == Placement.TownHallId && (s.Winner != Winner.None || SeatSystem.IsOut(s, b.Owner)))) Bad(tag + " hp " + b.Hp);
                int max = TownTech.MaxHp(s, d, b);
                if (b.Hp > max) Bad(tag + " hp " + b.Hp + " above " + max);
                if (b.Assigned < 0 || b.Assigned > def.workers || b.Workers < 0 || b.Workers > b.Assigned || (!b.Complete && b.Assigned > 0)) Bad(tag + " workers");
                if (b.BuildProgress < 0 || b.Cooldown < 0) Bad(tag + " negative progress or cooldown");
                if (b.Origin.X < 0 || b.Origin.Y < 0 || b.Origin.X > map.Width - def.width || b.Origin.Y > map.Height - def.height) { Bad(tag + " off the map"); continue; }
                for (int y = b.Origin.Y; y < b.Origin.Y + def.height; y++)
                    for (int x = b.Origin.X; x < b.Origin.X + def.width; x++)
                        if (s.Occupancy.BuildingAt(new TilePos(x, y)) != b.Id) { Bad(tag + " tile " + x + "," + y); y = int.MaxValue - 1; break; }
            }
            for (int y = 0; y < map.Height; y++)
                for (int x = 0; x < map.Width; x++)
                {
                    int at = s.Occupancy.BuildingAt(new TilePos(x, y));
                    if (at == 0) continue;
                    if (!buildings.TryGetValue(at, out var b) || b.Def < 0 || b.Def >= nb) { Bad("tile " + x + "," + y + " held by gone building " + at); continue; }
                    var def = d.buildings[b.Def];
                    if (x < b.Origin.X || y < b.Origin.Y || x >= b.Origin.X + def.width || y >= b.Origin.Y + def.height) Bad("tile " + x + "," + y + " held by building " + at + " elsewhere");
                }

            foreach (var u in s.Units)
            {
                string tag = "unit " + u.Id;
                if (u.Hp <= 0 || u.MaxHp <= 0 || u.Hp > u.MaxHp) Bad(tag + " hp " + u.Hp + "/" + u.MaxHp);
                if (!OnMap(u.Pos)) Bad(tag + " off the map");
                if (u.Cooldown < 0 || u.StunTicks < 0) Bad(tag + " negative timer");
                if (u.Owner < 0 || u.Owner > Camps.Neutral) Bad(tag + " owner " + u.Owner);
                if (!u.IsHero && (u.Def < 0 || u.Def >= (u.Owner == Camps.Neutral ? (d.lane != null && d.lane.campUnits != null ? d.lane.campUnits.Count : 0) : nu))) Bad(tag + " def " + u.Def);
                if (u.IsHero && (u.HeroIndex < 0 || u.HeroIndex >= s.Heroes.Length || s.Heroes[u.HeroIndex] == null || s.Heroes[u.HeroIndex].UnitId != u.Id)) Bad(tag + " is not its hero's unit");
            }

            int nh = d.heroes != null ? d.heroes.Count : 0;
            for (int i = 0; i < s.Heroes.Length; i++)
            {
                var e = s.Heroes[i];
                string tag = "hero " + i;
                if (e == null || e.Items == null) { Bad(tag + " is missing"); continue; }
                if (e.Index != i || e.Owner < 0 || e.Owner >= s.Players.Length) Bad(tag + " index or owner");
                if (e.Level < 1 || e.Xp < 0 || e.Purse < 0) Bad(tag + " level, xp or purse");
                if (e.RespawnTicks < 0 || e.SaloonCooldown < 0 || e.AggroTicks < 0) Bad(tag + " negative timer");
                if (e.Goal < 0 || e.Goal >= targets) Bad(tag + " goal " + e.Goal);
                if (e.Lane < 0 || (map.Lanes.Length > 0 && e.Lane >= map.Lanes.Length)) Bad(tag + " lane " + e.Lane);
                if (nh > 0 && (e.Def < 0 || e.Def >= nh)) Bad(tag + " def " + e.Def);
                if (e.UnitId != 0)
                {
                    if (!units.TryGetValue(e.UnitId, out var u) || !u.IsHero || u.HeroIndex != i) Bad(tag + " unit " + e.UnitId);
                    if (e.Mode == HeroMode.Dead) Bad(tag + " dead with a unit");
                }
                else if (e.Mode != HeroMode.Dead && nh > 0) Bad(tag + " has no unit in mode " + e.Mode);
                foreach (int it in e.Items) if (it < 0 || it >= ni) Bad(tag + " item " + it);
            }

            foreach (var b in s.Builders)
            {
                if (b == null || b.Queue == null) { Bad("a builder is missing"); continue; }
                if (!OnMap(b.Pos)) Bad("builder " + b.Owner + " off the map");
                foreach (var o in b.Queue)
                    if (!buildings.TryGetValue(o.BuildingId, out var site) || site.Owner != b.Owner || o.Def < 0 || o.Def >= nb) Bad("builder " + b.Owner + " order for " + o.BuildingId);
            }
            foreach (var c in s.Points)
                if (c == null || c.Owner < -1 || c.Owner >= s.Players.Length || c.Capturer < -1 || c.Capturer >= s.Players.Length || c.Progress < 0) Bad("a capture point");

            var hauls = new HashSet<int>();
            foreach (var hl in s.Gather.Haulers)
            {
                if (hl == null) { Bad("a null hauler"); continue; }
                if (!hauls.Add(hl.Id) || hl.Owner < 0 || hl.Owner >= s.Players.Length) Bad("hauler " + hl.Id);
                if (buildings.TryGetValue(hl.CampId, out var camp) && camp.Owner != hl.Owner) Bad("hauler " + hl.Id + " camp");
                if (hl.Carry < 0 || hl.Timer < 0 || !OnMap(hl.Pos)) Bad("hauler " + hl.Id + " carry, timer or position");
            }

            for (int p = 0; p < s.Shop.Players.Length; p++)
            {
                var sp = s.Shop.Players[p];
                if (sp == null) continue;
                string tag = "shop p" + p;
                if (sp.Queue == null || sp.QueueFor == null || sp.Shelf == null || sp.ShelfIdle == null || sp.ShelfFor == null || sp.ShelfAt == null || sp.Serving == null) { Bad(tag + " is missing a list"); continue; }
                // A shop that fell stays named (ShopSystem.BuildingOf then finds none); a standing one is the owner's shop.
                if (sp.BuildingId != 0 && buildings.TryGetValue(sp.BuildingId, out var shopB) && (shopB.Owner != p || shopB.Def < 0 || shopB.Def >= d.buildings.Count || d.buildings[shopB.Def].id != ShopSystem.ShopId)) Bad(tag + " building " + sp.BuildingId);
                foreach (int it in sp.Queue) if (it < 0 || it >= ni) Bad(tag + " queues " + it);
                foreach (int it in sp.Shelf) if (it < 0 || it >= ni) Bad(tag + " shelves " + it);
                if (d.shop != null && sp.Shelf.Count > d.shop.shelfSlots) Bad(tag + " shelf over full");
                if (sp.Queue.Count != sp.QueueFor.Count) Bad(tag + " queue lists differ");
                if (sp.Shelf.Count != sp.ShelfIdle.Count || sp.Shelf.Count != sp.ShelfFor.Count || sp.Shelf.Count != sp.ShelfAt.Count) Bad(tag + " shelf lists differ");
                if (sp.Progress < 0) Bad(tag + " negative progress");
                int owned = 0;
                for (int slot = 0; slot < s.TeamSize; slot++) { var th = Teams.At(s, p, slot); if (th != null && th.Items != null) owned += th.Items.Count; }
                if (owned != sp.Sold) Bad(tag + " sold " + sp.Sold + " but heroes own " + owned);
                var seen = new HashSet<int>();
                foreach (int slot in sp.Serving) if (slot < 0 || slot >= s.TeamSize || !seen.Add(slot)) Bad(tag + " serving " + slot);
                foreach (int f in sp.ShelfFor) if (f < -1 || f >= s.TeamSize) Bad(tag + " shelf for " + f);
                foreach (int f in sp.QueueFor) if (f < -1 || f >= s.TeamSize) Bad(tag + " queue for " + f);
                if (sp.Path != null && sp.Path.Length != s.TeamSize) Bad(tag + " build paths");
                var cart = sp.Wagon != null ? sp.Wagon.Cart : null;
                if (sp.Wagon != null && sp.Wagon.Cooldown < 0) Bad(tag + " wagon cooldown");
                if (cart != null)
                {
                    if (cart.Items == null || cart.For == null || cart.Items.Count != cart.For.Count) { Bad(tag + " wagon lists"); continue; }
                    if (cart.Hp <= 0 || cart.Hp > cart.MaxHp || !OnMap(cart.Pos)) Bad(tag + " wagon hp or position");
                    foreach (int it in cart.Items) if (it < 0 || it >= ni) Bad(tag + " wagon item " + it);
                    foreach (int f in cart.For) { int slot = f < -1 ? -2 - f : f; if (slot < 0 || slot >= s.TeamSize) Bad(tag + " wagon item for " + f); }
                }
            }

            for (int p = 0; p < s.Support.Sides.Length; p++)
            {
                var side = s.Support.Sides[p];
                if (side == null || side.Boons == null || side.Cooldown == null) { Bad("support p" + p + " is missing"); continue; }
                if (side.Call < 0 || side.Call > TeamCalls.Kinds) Bad("support p" + p + " call " + side.Call);
                if (side.Call == 1 + (int)TeamCallKind.GroupUp && (side.CallLane < 0 || side.CallLane >= Math.Max(1, map.Lanes.Length))) Bad("support p" + p + " lane");
                foreach (int b in side.Boons) if (b < 0 || b > (int)Boon.Bank) Bad("support p" + p + " boon " + b);
            }

            for (int p = 0; p < s.Fort.Sides.Length; p++)
            {
                var f = s.Fort.Sides[p];
                if (f == null || f.Ring == null || f.Gate == null) { Bad("wall p" + p + " is missing"); continue; }
                if (f.Ring.Count != f.Gate.Count || f.Raise < 0 || f.Raise > f.Ring.Count) Bad("wall p" + p + " ring");
                if (f.Level < 0 || f.Sections < 0 || f.Lost < 0 || f.Gaps < 0 || f.Sections > f.Ring.Count || (f.Pending != 0 && f.Pending != f.Level + 1)) Bad("wall p" + p + " level");
                if (f.Level == 0 && f.Ring.Count > 0 && f.Pending == 0) Bad("wall p" + p + " has a ring but no level");
                foreach (var t in f.Ring) if (!map.InBounds(t.X, t.Y)) Bad("wall p" + p + " ring off the map");
                if (f.NextRing == null || f.NextGate == null || f.NextRing.Count != f.NextGate.Count || f.NextRaise < 0 || f.NextRaise > f.NextRing.Count) { Bad("wall p" + p + " next ring"); continue; }
                foreach (var t in f.NextRing) if (!map.InBounds(t.X, t.Y)) Bad("wall p" + p + " next ring off the map");
            }
            if (s.Land == null || s.Land.Cut == null || s.Land.Taken == null || s.Land.Fallen == null || s.Land.Cut.Count != s.Land.Taken.Count) { Bad("the land lists"); return; }
            foreach (int t in s.Land.Cut) if (t < 0 || t >= map.Tiles.Length) Bad("a felled tree off the map");
            foreach (int t in s.Land.Fallen) if (t < 0 || t >= map.Tiles.Length) Bad("a fallen tree off the map");
            if (s.Fort.AlertIds == null || s.Fort.AlertNext == null || s.Fort.AlertIds.Count != s.Fort.AlertNext.Count) Bad("fort alert lists");
            if (s.Econ.RepairIds == null || s.Econ.RepairReady == null || s.Econ.RepairIds.Count != s.Econ.RepairReady.Count) Bad("econ repair lists");
            foreach (var c in s.Lane.Camps) if (c == null || c.RespawnTicks < 0) Bad("a camp");
            if (s.Team.Heroes.Length != s.Heroes.Length) Bad("team list");
            foreach (var t in s.Team.Heroes) if (t == null || t.HitTick == null) Bad("a team hero is missing");

            // Generic: no timer below zero, no enum value the type does not have, no null list entry.
            Walk(s, "s", bad, new HashSet<object>(RefEq.Instance), 0);
        }

        static void Walk(object o, string path, List<string> bad, HashSet<object> seen, int depth)
        {
            if (o == null || depth > 8 || bad.Count >= 20 || !seen.Add(o)) return;
            var t = o.GetType();
            if (t.Namespace != typeof(MatchState).Namespace || t == typeof(MapDef) || t == typeof(Occupancy) || t == typeof(GameDefs)) return;
            foreach (var f in Fields(t))
            {
                if (!f.Info.IsPublic || (f.Defs.Length > 0 && IsDefObject(f))) continue;
                var v = f.Info.GetValue(o);
                if (v == null) continue;
                var ft = f.Type;
                if (ft == typeof(int))
                {
                    if (Timer(f.Name) && (int)v < 0) bad.Add(path + "." + f.Name + " = " + v);
                }
                else if (ft.IsEnum)
                {
                    if (!ft.IsDefined(typeof(FlagsAttribute), false) && !Enum.IsDefined(ft, v)) bad.Add(path + "." + f.Name + " = " + v);
                }
                else if (v is int[] ai) { if (Timer(f.Name)) foreach (int x in ai) if (x < 0) { bad.Add(path + "." + f.Name + " negative"); break; } }
                else if (v is List<int> li) { if (Timer(f.Name)) foreach (int x in li) if (x < 0) { bad.Add(path + "." + f.Name + " negative"); break; } }
                else if (v is IList list && !(v is string))
                {
                    var et = ElementOf(ft);
                    if (et == null || IsAtomic(et) || ElementOf(et) != null) continue;
                    if (f.Name == "Events") continue;
                    for (int i = 0; i < list.Count; i++)
                    {
                        if (list[i] == null) { if (!et.IsValueType) { bad.Add(path + "." + f.Name + "[" + i + "] is null"); return; } continue; }
                        Walk(list[i], path + "." + f.Name + "[" + i + "]", bad, seen, depth + 1);
                    }
                }
                else if (!ft.IsValueType && !IsDict(ft)) Walk(v, path + "." + f.Name, bad, seen, depth + 1);
                else if (ft.IsValueType && !IsAtomic(ft)) Walk(v, path + "." + f.Name, bad, seen, depth + 1);
            }
        }

        static bool Timer(string n)
        {
            return n.EndsWith("Ticks", StringComparison.Ordinal) || n.EndsWith("Cooldown", StringComparison.Ordinal)
                || n.EndsWith("Timer", StringComparison.Ordinal) || n.EndsWith("Countdown", StringComparison.Ordinal);
        }

        // ---------------- Field metadata ----------------

        internal sealed class SField
        {
            public FieldInfo Info;
            public string Name;
            public Type Type;
            public bool Derived;
            public SaveDefAttribute[] Defs;
            public string ByDef;
        }

        static readonly Dictionary<Type, SField[]> fieldCache = new Dictionary<Type, SField[]>();
        static readonly Dictionary<Type, bool> flatCache = new Dictionary<Type, bool>();

        internal static SField[] Fields(Type t)
        {
            lock (fieldCache)
            {
                if (fieldCache.TryGetValue(t, out var cached)) return cached;
                var list = new List<SField>();
                var names = new HashSet<string>();
                for (var bt = t; bt != null && bt != typeof(object) && bt != typeof(ValueType); bt = bt.BaseType)
                    foreach (var f in bt.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    {
                        if (f.IsDefined(typeof(NotSavedAttribute), false) || typeof(Delegate).IsAssignableFrom(f.FieldType)) continue;
                        string name = f.Name;
                        if (name.StartsWith("<", StringComparison.Ordinal))
                        {
                            int end = name.IndexOf('>');
                            name = end > 1 ? name.Substring(1, end - 1) : name;
                        }
                        if (!names.Add(name)) continue;
                        var by = (SaveByDefAttribute)f.GetCustomAttribute(typeof(SaveByDefAttribute), false);
                        list.Add(new SField
                        {
                            Info = f, Name = name, Type = f.FieldType,
                            Derived = f.IsDefined(typeof(SaveDerivedAttribute), false),
                            Defs = (SaveDefAttribute[])f.GetCustomAttributes(typeof(SaveDefAttribute), false),
                            ByDef = by != null ? by.List : null,
                        });
                    }
                list.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
                var arr = list.ToArray();
                fieldCache[t] = arr;
                return arr;
            }
        }

        internal static bool IsAtomic(Type t)
        {
            var u = Nullable.GetUnderlyingType(t);
            if (u != null) t = u;
            if (t == typeof(float) || t == typeof(double) || t == typeof(decimal))
                throw new NotSupportedException("floats have no place in the simulation's state (" + t.Name + ")");
            return t.IsPrimitive || t.IsEnum || t == typeof(string) || t == typeof(TilePos) || t == typeof(Vec2i);
        }

        internal static Type ElementOf(Type t)
        {
            if (t.IsArray) return t.GetArrayRank() == 1 ? t.GetElementType() : throw new NotSupportedException("multi-dimensional arrays");
            if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(List<>)) return t.GetGenericArguments()[0];
            return null;
        }

        internal static bool IsDict(Type t)
        {
            return t.IsGenericType && t.GetGenericTypeDefinition() == typeof(Dictionary<,>);
        }

        static bool IsDefObject(SField f)
        {
            return f.Defs.Length > 0 && !f.Type.IsPrimitive && ElementOf(f.Type) == null && !IsDict(f.Type);
        }

        static bool Flat(Type t)
        {
            lock (flatCache)
            {
                if (flatCache.TryGetValue(t, out bool flat)) return flat;
                flat = true;
                foreach (var f in Fields(t)) if (f.ByDef != null || IsDefObject(f) || !IsAtomic(f.Type)) { flat = false; break; }
                flatCache[t] = flat;
                return flat;
            }
        }

        // The def list a field's ints refer to, for this owner (see SaveDefAttribute.When); null for plain ints.
        static string DefFor(SField f, object owner)
        {
            if (f.Defs.Length == 0) return null;
            string plain = null;
            foreach (var a in f.Defs)
            {
                if (a.When == null) { if (plain == null) plain = a.List; continue; }
                var other = owner.GetType().GetField(a.When, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (other != null && Convert.ToInt32(other.GetValue(owner), CultureInfo.InvariantCulture) == a.Is) return a.List;
            }
            return plain;
        }

        // ---------------- Defs by id ----------------

        sealed class DefTable
        {
            public IList Items;
            public string[] Ids;
        }

        sealed class DefTables
        {
            readonly GameDefs defs;
            readonly Dictionary<string, DefTable> tables = new Dictionary<string, DefTable>();
            public DefTables(GameDefs defs) { this.defs = defs; }

            public DefTable Get(string alias)
            {
                if (tables.TryGetValue(alias, out var t)) return t;
                t = null;
                var path = DefList.Path(alias);
                object at = defs;
                if (path != null)
                    foreach (var part in path.Split('.'))
                    {
                        if (at == null) break;
                        var fi = at.GetType().GetField(part, BindingFlags.Public | BindingFlags.Instance);
                        at = fi != null ? fi.GetValue(at) : null;
                    }
                if (at is IList list)
                {
                    t = new DefTable { Items = list, Ids = new string[list.Count] };
                    for (int i = 0; i < list.Count; i++) t.Ids[i] = IdOf(list[i]);
                }
                tables[alias] = t;
                return t;
            }

            public static string IdOf(object def)
            {
                if (def == null) return null;
                var fi = def.GetType().GetField("id", BindingFlags.Public | BindingFlags.Instance);
                return fi != null ? fi.GetValue(def) as string : null;
            }

            /// <summary>alias:id, with #n for the n-th repeat of an id; the plain number when it is no def. The core game
            /// keeps "player * 1000 + index" in some lists: that is player@alias:id.</summary>
            public string Token(string alias, int index)
            {
                var t = Get(alias);
                if (index >= 1000 && t != null && index % 1000 < t.Ids.Length) return (index / 1000).ToString(CultureInfo.InvariantCulture) + "@" + Token(alias, index % 1000);
                if (t == null || index < 0 || index >= t.Ids.Length || string.IsNullOrEmpty(t.Ids[index])) return index.ToString(CultureInfo.InvariantCulture);
                return alias + ":" + Key(t, index);
            }

            /// <summary>The id with #n for the n-th repeat (no alias).</summary>
            public static string Key(DefTable t, int index)
            {
                string id = t.Ids[index];
                int repeat = 0;
                for (int i = 0; i < index; i++) if (t.Ids[i] == id) repeat++;
                return Escape(id) + (repeat == 0 ? "" : "#" + repeat.ToString(CultureInfo.InvariantCulture));
            }

            /// <summary>Index of a key written by <see cref="Key"/>, or -1.</summary>
            public static int Find(DefTable t, string key)
            {
                int repeat = 0, hash = key.LastIndexOf('#');
                if (hash > 0 && int.TryParse(key.Substring(hash + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out repeat)) key = key.Substring(0, hash);
                else repeat = 0;
                key = Unescape(key);
                for (int i = 0; i < t.Ids.Length; i++)
                    if (t.Ids[i] == key && repeat-- == 0) return i;
                return -1;
            }
        }

        // ---------------- Tokens ----------------

        const string EscapeChars = "% \n\r\t*[]{}=:~'#";

        static string Escape(string s)
        {
            if (s == null) return "~";
            StringBuilder sb = null;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (EscapeChars.IndexOf(c) < 0 && c >= ' ') { sb?.Append(c); continue; }
                if (sb == null) sb = new StringBuilder(s, 0, i, s.Length + 8);
                sb.Append('%').Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
            }
            return sb != null ? sb.ToString() : s;
        }

        static string Unescape(string s)
        {
            if (s.IndexOf('%') < 0) return s;
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '%' && i + 5 <= s.Length && int.TryParse(s.Substring(i + 1, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int code))
                {
                    sb.Append((char)code);
                    i += 4;
                }
                else sb.Append(s[i]);
            }
            return sb.ToString();
        }

        static string Atom(object v, Type t, string alias, DefTables defs)
        {
            if (v == null) return "~";
            var u = Nullable.GetUnderlyingType(t);
            if (u != null) t = u;
            if (t == typeof(bool)) return (bool)v ? "1" : "0";
            if (t == typeof(string)) return "'" + Escape((string)v);
            if (t == typeof(TilePos)) { var p = (TilePos)v; return I(p.X) + "," + I(p.Y); }
            if (t == typeof(Vec2i)) { var p = (Vec2i)v; return I(p.X) + "," + I(p.Y); }
            if (t.IsEnum)
            {
                string name = Enum.GetName(t, v);
                return name ?? Convert.ToInt64(v, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);
            }
            if (alias != null && t == typeof(int)) return defs.Token(alias, (int)v);
            return ((IFormattable)v).ToString(null, CultureInfo.InvariantCulture);
        }

        static string I(int v) { return v.ToString(CultureInfo.InvariantCulture); }

        // ---------------- Writer ----------------

        sealed class Writer
        {
            readonly StringBuilder sb = new StringBuilder(1 << 16);
            readonly DefTables defs;
            readonly HashSet<object> seen = new HashSet<object>(RefEq.Instance);
            readonly List<string> tokens = new List<string>();

            public Writer(DefTables defs) { this.defs = defs; }

            public string Text { get { return sb.ToString(); } }

            void Indent(int depth) { sb.Append(' ', depth); }

            public void Raw(int depth, string text) { Indent(depth); sb.Append(text).Append('\n'); }

            public void Line(int depth, string key, string value) { Indent(depth); sb.Append(key).Append('=').Append(value).Append('\n'); }

            public void Object(int depth, string key, object o)
            {
                if (o == null) { Line(depth, key, "~"); return; }
                Indent(depth);
                if (key != null) sb.Append(key).Append(' ');
                sb.Append("{\n");
                Fields(depth + 1, o);
                Indent(depth);
                sb.Append("}\n");
            }

            void Fields(int depth, object o)
            {
                if (!o.GetType().IsValueType && !seen.Add(o))
                    throw new NotSupportedException("an object is reachable twice (" + o.GetType().Name + "): state must refer by id");
                foreach (var f in Snapshot.Fields(o.GetType())) Field(depth, f, o, f.Info.GetValue(o));
            }

            void Field(int depth, SField f, object owner, object v)
            {
                if (v == null) { Line(depth, f.Name, "~"); return; }
                var t = f.Type;
                if (f.ByDef != null) { Line(depth, f.Name, ByDef(f.ByDef, (Array)v)); return; }
                if (IsDefObject(f)) { Line(depth, f.Name, f.Defs[0].List + ":" + Escape(DefTables.IdOf(v) ?? "")); return; }
                if (IsAtomic(t)) { Line(depth, f.Name, Atom(v, t, DefFor(f, owner), defs)); return; }
                if (IsDict(t)) { Line(depth, f.Name, Map((IDictionary)v, t)); return; }
                var et = ElementOf(t);
                if (et != null) { Collection(depth, f.Name, (IList)v, et, DefFor(f, owner)); return; }
                if (t.IsAbstract || t.IsInterface || v.GetType() != t) throw new NotSupportedException("a field of a base type (" + f.Name + ")");
                Object(depth, f.Name, v);
            }

            string Inline(IList list, Type et, string alias)
            {
                tokens.Clear();
                foreach (var e in list) tokens.Add(Atom(e, et, alias, defs));
                var line = new StringBuilder("[");
                for (int i = 0; i < tokens.Count;)
                {
                    int j = i + 1;
                    while (j < tokens.Count && tokens[j] == tokens[i]) j++;
                    if (i > 0) line.Append(' ');
                    line.Append(tokens[i]);
                    if (j - i >= 3) line.Append('*').Append(I(j - i));
                    else for (int k = i + 1; k < j; k++) line.Append(' ').Append(tokens[i]);
                    i = j;
                }
                return line.Append(']').ToString();
            }

            void Collection(int depth, string key, IList list, Type et, string alias)
            {
                if (IsAtomic(et)) { Line(depth, key, Inline(list, et, alias)); return; }
                var inner = ElementOf(et);
                if (inner != null)
                {
                    if (!IsAtomic(inner)) throw new NotSupportedException("lists of lists of objects (" + key + ")");
                    Raw(depth, key + " [");
                    foreach (var e in list) Raw(depth + 1, e == null ? "~" : Inline((IList)e, inner, alias));
                    Raw(depth, "]");
                    return;
                }
                bool table = Flat(et);
                if (table) foreach (var e in list) if (e == null) { table = false; break; }
                if (!table)
                {
                    Raw(depth, key + " [");
                    foreach (var e in list)
                    {
                        if (e == null) { Raw(depth + 1, "~"); continue; }
                        if (e.GetType() != et) throw new NotSupportedException("a list of a base type (" + key + ")");
                        Object(depth + 1, null, e);
                    }
                    Raw(depth, "]");
                    return;
                }
                var cols = Snapshot.Fields(et);
                Indent(depth);
                sb.Append(key).Append(" [table");
                foreach (var c in cols) sb.Append(' ').Append(c.Name);
                sb.Append('\n');
                foreach (var e in list)
                {
                    if (!et.IsValueType && !seen.Add(e)) throw new NotSupportedException("an object is reachable twice (" + et.Name + ")");
                    Indent(depth + 1);
                    for (int i = 0; i < cols.Length; i++)
                    {
                        if (i > 0) sb.Append(' ');
                        sb.Append(Atom(cols[i].Info.GetValue(e), cols[i].Type, DefFor(cols[i], e), defs));
                    }
                    sb.Append('\n');
                }
                Raw(depth, "]");
            }

            string ByDef(string alias, Array a)
            {
                var t = defs.Get(alias);
                var et = a.GetType().GetElementType();
                var line = new StringBuilder("{");
                for (int i = 0; i < a.Length; i++)
                {
                    if (i > 0) line.Append(' ');
                    bool named = t != null && i < t.Ids.Length && !string.IsNullOrEmpty(t.Ids[i]);
                    line.Append(named ? DefTables.Key(t, i) : "#" + I(i)).Append('=').Append(Atom(a.GetValue(i), et, null, defs));
                }
                return line.Append('}').ToString();
            }

            string Map(IDictionary dict, Type t)
            {
                var args = t.GetGenericArguments();
                if (!IsAtomic(args[0]) || !IsAtomic(args[1])) throw new NotSupportedException("a map of objects");
                var line = new StringBuilder("{");
                bool first = true;
                foreach (DictionaryEntry kv in dict)
                {
                    if (!first) line.Append(' ');
                    first = false;
                    line.Append(Atom(kv.Key, args[0], null, defs)).Append('=').Append(Atom(kv.Value, args[1], null, defs));
                }
                return line.Append('}').ToString();
            }
        }

        sealed class RefEq : IEqualityComparer<object>
        {
            public static readonly RefEq Instance = new RefEq();
            public new bool Equals(object a, object b) { return ReferenceEquals(a, b); }
            public int GetHashCode(object o) { return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(o); }
        }

        // ---------------- Tree ----------------

        internal sealed class Tree
        {
            public string Value;
            public Dictionary<string, Tree> Fields;
            public List<Tree> Items;

            public string Text(string key) { return Fields != null && Fields.TryGetValue(key, out var t) ? t.Value : null; }

            /// <summary>Deeper nesting than any state has: a file nested deeper is refused (not a stack overflow).</summary>
            public const int MaxDepth = 64;

            public static Tree Parse(string text)
            {
                var lines = (text ?? "").Split('\n');
                int i = 0;
                return Object(lines, ref i, 0);
            }

            static Tree Object(string[] lines, ref int i, int depth)
            {
                if (depth > MaxDepth) throw new FormatException("nested deeper than " + MaxDepth);
                var node = new Tree { Fields = new Dictionary<string, Tree>() };
                while (i < lines.Length)
                {
                    var line = lines[i++].Trim();
                    if (line.Length == 0) continue;
                    if (line == "}") break;
                    int eq = line.IndexOf('='), sp = line.IndexOf(' ');
                    if (eq > 0 && (sp < 0 || eq < sp)) { node.Fields[line.Substring(0, eq)] = new Tree { Value = line.Substring(eq + 1) }; continue; }
                    if (sp <= 0) continue; // not a line this reader knows: skipped
                    string key = line.Substring(0, sp), rest = line.Substring(sp + 1);
                    if (rest == "{") node.Fields[key] = Object(lines, ref i, depth + 1);
                    else if (rest == "[") node.Fields[key] = List(lines, ref i, null, depth + 1);
                    else if (rest.StartsWith("[table", StringComparison.Ordinal))
                        node.Fields[key] = List(lines, ref i, rest.Substring(6).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries), depth + 1);
                }
                return node;
            }

            static Tree List(string[] lines, ref int i, string[] cols, int depth)
            {
                if (depth > MaxDepth) throw new FormatException("nested deeper than " + MaxDepth);
                var node = new Tree { Items = new List<Tree>() };
                while (i < lines.Length)
                {
                    var line = lines[i++].Trim();
                    if (line.Length == 0) continue;
                    if (line == "]") break;
                    if (line == "{") { node.Items.Add(Object(lines, ref i, depth + 1)); continue; }
                    if (cols == null) { node.Items.Add(new Tree { Value = line }); continue; }
                    var cells = line.Split(' ');
                    if (cells.Length != cols.Length) continue; // a broken row is skipped
                    var row = new Tree { Fields = new Dictionary<string, Tree>() };
                    for (int c = 0; c < cols.Length; c++) row.Fields[cols[c]] = new Tree { Value = cells[c] };
                    node.Items.Add(row);
                }
                return node;
            }
        }

        // ---------------- Reader ----------------

        /// <summary>More entries than any list of the state holds (the map's tiles are the most): a longer one is refused.</summary>
        public const int MaxItems = 1 << 21;

        sealed class Reader
        {
            readonly DefTables defs;
            readonly Dictionary<string, int> notes = new Dictionary<string, int>();
            readonly List<string> order = new List<string>();
            public readonly bool SameDefs;

            public Reader(DefTables defs, bool sameDefs) { this.defs = defs; SameDefs = sameDefs; }

            public int Count { get { return order.Count; } }
            /// <summary>Values that could not be read or named a def today's defs lack; keys the save has that this build
            /// does not; fields this build has that the save does not.</summary>
            public int Unreadable, Unknown, Missing;
            /// <summary>While reading the state (not the bots' memory, whose lists grow): arrays keep their length.</summary>
            public bool FixedArrays;

            public void Note(string text)
            {
                if (notes.TryGetValue(text, out int n)) { notes[text] = n + 1; return; }
                notes[text] = 1;
                order.Add(text);
            }

            public void CopyNotes(List<string> into)
            {
                if (into == null) return;
                foreach (var text in order) into.Add(notes[text] > 1 ? text + " (x" + notes[text] + ")" : text);
            }

            public void Apply(Tree node, object target, string path)
            {
                if (node.Fields == null) throw new FormatException(path + " is not an object");
                var fields = Snapshot.Fields(target.GetType());
                foreach (var f in fields)
                {
                    if (!node.Fields.TryGetValue(f.Name, out var child)) { Missing++; continue; }
                    if (f.Derived && !SameDefs) continue;
                    object cur = f.Info.GetValue(target);
                    object v;
                    try { v = Value(child, f, f.Type, cur, target); }
                    catch (Exception e) when (e is FormatException || e is OverflowException || e is ArgumentException || e is InvalidCastException)
                    {
                        Unreadable++;
                        Note(target.GetType().Name + "." + f.Name + " could not be read (" + e.Message + "); the new match's value stays");
                        continue;
                    }
                    // Soak round two: in the state, a part the new match has is never taken away by a "~".
                    if (v == null && cur != null && FixedArrays)
                    {
                        Unreadable++;
                        Note(target.GetType().Name + "." + f.Name + " was empty in the save; the new match's value stays");
                        continue;
                    }
                    if (f.Type.IsValueType || !ReferenceEquals(v, cur)) f.Info.SetValue(target, v);
                }
                if (node.Fields.Count > fields.Length || !SameDefs)
                    foreach (var key in node.Fields.Keys)
                    {
                        bool known = false;
                        foreach (var f in fields) if (f.Name == key) { known = true; break; }
                        if (!known) { Unknown++; Note("skipped " + target.GetType().Name + "." + key + ", which this version does not have"); }
                    }
            }

            object Value(Tree node, SField f, Type t, object cur, object owner)
            {
                if (node.Value == "~" && node.Fields == null && node.Items == null)
                {
                    if (!t.IsValueType || Nullable.GetUnderlyingType(t) != null) return null;
                    return cur;
                }
                if (f != null && f.ByDef != null && t.IsArray) return ByDef(node.Value, f.ByDef, t, cur);
                if (f != null && IsDefObject(f)) return DefObject(node.Value, f);
                if (IsAtomic(t)) return Atom(node.Value, t);
                if (IsDict(t)) return Map(node.Value, t, cur);
                var et = ElementOf(t);
                if (et != null) return Collection(node, t, et, cur);
                if (node.Fields == null) throw new FormatException("expected an object");
                object target = cur ?? Create(t);
                Apply(node, target, t.Name);
                return target;
            }

            static object Create(Type t)
            {
                if (t.IsValueType) return Activator.CreateInstance(t);
                if (t.GetConstructor(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null) != null)
                    return Activator.CreateInstance(t, true);
#pragma warning disable SYSLIB0050
                return System.Runtime.Serialization.FormatterServices.GetUninitializedObject(t);
#pragma warning restore SYSLIB0050
            }

            object Atom(string tok, Type t)
            {
                if (tok == null) throw new FormatException("expected a value");
                var u = Nullable.GetUnderlyingType(t);
                if (u != null) { if (tok == "~") return null; t = u; }
                if (t == typeof(bool))
                {
                    if (tok == "1" || tok == "true" || tok == "True") return true;
                    if (tok == "0" || tok == "false" || tok == "False") return false;
                    throw new FormatException("not a bool: " + tok);
                }
                if (t == typeof(string))
                {
                    if (tok == "~") return null;
                    return Unescape(tok.StartsWith("'", StringComparison.Ordinal) ? tok.Substring(1) : tok);
                }
                if (t == typeof(TilePos) || t == typeof(Vec2i))
                {
                    int comma = tok.IndexOf(',');
                    if (comma < 0) throw new FormatException("not a point: " + tok);
                    int x = int.Parse(tok.Substring(0, comma), NumberStyles.Integer, CultureInfo.InvariantCulture);
                    int y = int.Parse(tok.Substring(comma + 1), NumberStyles.Integer, CultureInfo.InvariantCulture);
                    return t == typeof(TilePos) ? (object)new TilePos(x, y) : new Vec2i(x, y);
                }
                if (t.IsEnum)
                {
                    if (long.TryParse(tok, NumberStyles.Integer, CultureInfo.InvariantCulture, out long n)) return Enum.ToObject(t, n);
                    if (!Enum.IsDefined(t, tok)) throw new FormatException(t.Name + " has no " + tok);
                    return Enum.Parse(t, tok);
                }
                if (t == typeof(int) && tok.IndexOf(':') > 0) return Def(tok);
                if (t == typeof(uint)) return uint.Parse(tok, NumberStyles.Integer, CultureInfo.InvariantCulture);
                if (t == typeof(ulong)) return ulong.Parse(tok, NumberStyles.Integer, CultureInfo.InvariantCulture);
                long l = long.Parse(tok, NumberStyles.Integer, CultureInfo.InvariantCulture);
                return Convert.ChangeType(l, t, CultureInfo.InvariantCulture);
            }

            int Def(string tok)
            {
                int colon = tok.IndexOf(':'), at = tok.IndexOf('@', 0, colon);
                if (at > 0)
                {
                    int one = Def(tok.Substring(at + 1));
                    return one < 0 ? -1 : int.Parse(tok.Substring(0, at), CultureInfo.InvariantCulture) * 1000 + one;
                }
                string alias = tok.Substring(0, colon), key = tok.Substring(colon + 1);
                var table = defs.Get(alias);
                int index = table != null ? DefTables.Find(table, key) : -1;
                if (index < 0) { Unreadable++; Note("dropped " + (DefList.Path(alias) ?? alias) + " '" + Unescape(key) + "', which today's defs do not have"); }
                return index;
            }

            object DefObject(string tok, SField f)
            {
                if (tok == null || tok == "~") return null;
                int colon = tok.IndexOf(':');
                var table = defs.Get(f.Defs[0].List);
                if (colon < 0 || table == null) return null;
                int index = DefTables.Find(table, tok.Substring(colon + 1));
                if (index < 0) { Unreadable++; Note("dropped " + DefList.Path(f.Defs[0].List) + " '" + Unescape(tok.Substring(colon + 1)) + "', which today's defs do not have"); return null; }
                return table.Items[index];
            }

            static List<string> Tokens(string inline, char open, char close)
            {
                if (inline == null || inline.Length < 2 || inline[0] != open || inline[inline.Length - 1] != close)
                    throw new FormatException("expected " + open + "..." + close);
                var list = new List<string>();
                foreach (var part in inline.Substring(1, inline.Length - 2).Split(' '))
                {
                    if (part.Length == 0) continue;
                    int star = part.LastIndexOf('*');
                    if (star > 0 && int.TryParse(part.Substring(star + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int n))
                    {
                        if (n < 0 || n > MaxItems - list.Count) throw new FormatException("a repeat count of " + n);
                        string one = part.Substring(0, star);
                        for (int k = 0; k < n; k++) list.Add(one);
                    }
                    else list.Add(part);
                }
                return list;
            }

            object ByDef(string tok, string alias, Type t, object cur)
            {
                var table = defs.Get(alias);
                var et = t.GetElementType();
                if (table == null) return cur;
                int n = table.Ids.Length;
                var arr = cur is Array a && a.Length == n ? (Array)a.Clone() : Array.CreateInstance(et, n);
                foreach (var entry in Tokens(tok, '{', '}'))
                {
                    int eq = entry.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = entry.Substring(0, eq);
                    int index = key[0] == '#'
                        ? (int.TryParse(key.Substring(1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int raw) ? raw : -1)
                        : DefTables.Find(table, key);
                    if (index < 0 || index >= n) { Unreadable++; Note("dropped " + DefList.Path(alias) + " '" + Unescape(key) + "', which today's defs do not have"); continue; }
                    arr.SetValue(Atom(entry.Substring(eq + 1), et), index);
                }
                return arr;
            }

            object Map(string tok, Type t, object cur)
            {
                var args = t.GetGenericArguments();
                var dict = (IDictionary)(cur ?? Create(t));
                dict.Clear();
                foreach (var entry in Tokens(tok, '{', '}'))
                {
                    int eq = entry.IndexOf('=');
                    if (eq <= 0) continue;
                    dict[Atom(entry.Substring(0, eq), args[0])] = Atom(entry.Substring(eq + 1), args[1]);
                }
                return dict;
            }

            object Collection(Tree node, Type t, Type et, object cur)
            {
                var values = new List<object>();
                if (IsAtomic(et))
                    foreach (var tok in Tokens(node.Value, '[', ']')) values.Add(Atom(tok, et));
                else if (ElementOf(et) != null)
                {
                    if (node.Items == null) throw new FormatException("expected a list");
                    foreach (var item in node.Items) values.Add(item.Value == "~" ? null : Collection(item, et, ElementOf(et), null));
                }
                else
                {
                    if (node.Items == null) throw new FormatException("expected a list");
                    var old = t.IsArray ? cur as Array : null;
                    for (int i = 0; i < node.Items.Count; i++)
                    {
                        var item = node.Items[i];
                        if (item.Fields == null) { values.Add(null); continue; }
                        object existing = old != null && i < old.Length ? old.GetValue(i) : null;
                        object target = existing ?? Create(et);
                        Apply(item, target, et.Name);
                        values.Add(target);
                    }
                }
                if (t.IsArray)
                {
                    // Soak round two: an array keeps the length the new match gave it (per player, per tile, per slot);
                    // one of another length is not read, so the match never indexes past its end.
                    if (FixedArrays && cur is Array fixedLength && fixedLength.Length > 0 && fixedLength.Length != values.Count)
                        throw new FormatException("a list of " + values.Count + " where the match has " + fixedLength.Length);
                    if (cur is Array same && same.Length == values.Count && IsAtomic(et))
                    {
                        for (int i = 0; i < values.Count; i++) same.SetValue(values[i], i);
                        return same;
                    }
                    var arr = Array.CreateInstance(et, values.Count);
                    for (int i = 0; i < values.Count; i++) arr.SetValue(values[i], i);
                    return arr;
                }
                var list = (IList)(cur ?? Create(t));
                list.Clear();
                foreach (var v in values) list.Add(v);
                return list;
            }
        }
    }
}
