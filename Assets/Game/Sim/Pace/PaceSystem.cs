using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    public enum PaceEventKind : byte { Act, Founding, CampPaid, FoodBought, WorkAsked, WorkMade, SecondWind, TrainCalled, TrainOut, TrainStopped, LandmarkBegun, LandmarkUp, LandmarkLost }

    /// <summary>Something for the screen to show. What: the act, opening, masterwork, lane or landmark (its index); Hero: a team slot or -1.</summary>
    public sealed class PaceEvent
    {
        public int Tick, Player, What, Hero = -1, Gold;
        public PaceEventKind Kind;
    }

    public sealed class PaceState
    {
        public bool On;
        public PaceSide[] Sides = new PaceSide[0];
        public PaceHero[] Heroes = new PaceHero[0];
        public List<PaceEvent> Events = new List<PaceEvent>();
        /// <summary>Events ever added (the list keeps the last few).</summary>
        public int Total;

        public void Add(int tick, PaceEventKind kind, int player, int what, int hero = -1, int gold = 0)
        {
            if (Events.Count >= 32) Events.RemoveAt(0);
            Events.Add(new PaceEvent { Tick = tick, Kind = kind, Player = player, What = what, Hero = hero, Gold = gold });
            Total++;
        }
    }

    public sealed class PaceSide
    {
        public int Act = 1;
        /// <summary>Index into pace.openings.list, or -1 until one stands; the tick it stood.</summary>
        public int Founding = -1, FoundedAt;
        public int FoodWait, FoodBought;
        // The posse: its riders' unit ids, the camp they ride to (-1 none) and the wait for the next one.
        public List<int> Posse = new List<int>();
        public int PosseCamp = -1, PosseWait, CampsPaid;
        // The siege train: wait for the next, ticks until it leaves (0 none called), its lane and its unit on the field.
        public int TrainWait, TrainWarn, TrainLane, TrainId, Trains, FreeTrainIn;
        /// <summary>Index into pace.landmarks.list of the one standing complete and the one being built, or -1.</summary>
        public int Landmark = -1, Rising = -1;
        public int LandmarkAt;
        /// <summary>Hero gold given to masterworks, trains and the landmark, in milli-gold.</summary>
        public int PursePaid;
    }

    public sealed class PaceHero
    {
        /// <summary>Index into pace.masterworks.list, or -1; when it asked (-1 not yet) and when it was made.</summary>
        public int Work = -1, AskedAt = -1, MadeAt;
        public int WindWait, StormWait, Winds;
    }

    /// <summary>The acts: what the hall's tiers open, the calmer start, and the hooks the late things share.</summary>
    public static class PaceSystem
    {
        // What a defs object said before this block changed it, so that a match on another map with the same defs plays as before.
        internal sealed class Plain
        {
            public readonly Dictionary<BuildingDef, int> Buildings = new Dictionary<BuildingDef, int>();
            public readonly Dictionary<ResearchDef, int> Research = new Dictionary<ResearchDef, int>();
            public int Wood = -1, Gold, Ticks, Wall = -1;
            public List<int> Save;
        }

        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<PaceRules, Plain> plains = new System.Runtime.CompilerServices.ConditionalWeakTable<PaceRules, Plain>();

        public static bool On(MatchState s) { return s.Pace != null && s.Pace.On; }

        // A tutorial lesson and a campaign battle are scripted and balanced with everything open, and a map with more than
        // two towns is not made for it: there a match plays as before.
        static bool Plays(MatchState s, PaceRules r, MatchSetup setup)
        {
            if (!r.on || s.Map.Layout != MapLayout.Badlands || s.Players.Length > 2) return false;
            if (!string.IsNullOrEmpty(setup.Training) || !string.IsNullOrEmpty(setup.Mission)) return false;
            if (setup.Bonuses != null) foreach (var b in setup.Bonuses) if (b != null) return false;
            return true;
        }

        /// <summary>
        /// After a save's state was laid over a new match: a match begun without the pace goes on without it, so the
        /// new match's unlocks are taken back out of the defs. had: whether the save knew the pace at all.
        /// </summary>
        internal static void Loaded(MatchState s, GameDefs d, bool had)
        {
            if (!had) s.Pace = new PaceState();
            if (!On(s) && d.pace != null) Restore(d, d.pace);
        }

        internal static void Init(MatchState s, GameDefs d, MatchSetup setup)
        {
            var r = d.pace;
            if (r == null) return;
            bool on = Plays(s, r, setup);
            Restore(d, r);
            if (!on) return;
            var st = s.Pace;
            st.On = true;
            if (TownLandmarks.AddDefs(d) && s.Plan != null && s.Plan.Owned != null && s.Plan.Owned.Length > 0 && s.Plan.Owned.Length != d.buildings.Count)
                s.Plan.Owned = new int[d.buildings.Count];
            Open(d, r);
            st.Sides = new PaceSide[s.Players.Length];
            for (int p = 0; p < st.Sides.Length; p++)
            {
                st.Sides[p] = new PaceSide { PosseWait = r.openings != null ? r.openings.posseFirstTicks : 0 };
                if (r.firstWaveTicks > 0) s.Players[p].WaveCountdown = r.firstWaveTicks;
            }
            st.Heroes = new PaceHero[s.Heroes.Length];
            for (int i = 0; i < st.Heroes.Length; i++) st.Heroes[i] = new PaceHero();
        }

        // The unlocks are written into the match's own defs, so every place that reads a building's tier agrees.
        static void Open(GameDefs d, PaceRules r)
        {
            var plain = plains.GetOrCreateValue(r);
            if (r.buildings != null)
                foreach (var u in r.buildings)
                    foreach (var id in u.ids)
                    {
                        int i = DefIndex.Building(d, id);
                        if (i < 0) continue;
                        var b = d.buildings[i];
                        if (!plain.Buildings.ContainsKey(b)) plain.Buildings.Add(b, b.hallTier);
                        b.hallTier = u.tier;
                    }
            if (r.wallTier > 0 && d.fort != null && d.fort.wallLevels != null && d.fort.wallLevels.Count > 0) { plain.Wall = d.fort.wallLevels[0].hallTier; d.fort.wallLevels[0].hallTier = r.wallTier; }
            if (d.tech == null) return;
            if (r.research != null && d.tech.research != null)
                foreach (var u in r.research)
                    foreach (var id in u.ids)
                    {
                        int i = TownTech.ResearchIndex(d, id);
                        if (i < 0) continue;
                        var t = d.tech.research[i];
                        if (!plain.Research.ContainsKey(t)) plain.Research.Add(t, t.hallTier);
                        t.hallTier = u.tier;
                    }
            if (d.tech.hallTiers != null && d.tech.hallTiers.Count > 1 && r.firstTierTicks > 0)
            {
                var t = d.tech.hallTiers[1];
                plain.Wood = t.costWood; plain.Gold = t.costGold; plain.Ticks = t.ticks;
                t.costWood = r.firstTierWood; t.costGold = r.firstTierGold; t.ticks = r.firstTierTicks;
            }
            if (d.gather != null && r.botSaveTierTicks != null && r.botSaveTierTicks.Count > 0) { plain.Save = d.gather.botSaveTierTicks; d.gather.botSaveTierTicks = r.botSaveTierTicks; }
        }

        internal static void Restore(GameDefs d, PaceRules r)
        {
            if (!plains.TryGetValue(r, out var plain)) return;
            foreach (var kv in plain.Buildings) kv.Key.hallTier = kv.Value;
            foreach (var kv in plain.Research) kv.Key.hallTier = kv.Value;
            if (plain.Wood >= 0) { var t = d.tech.hallTiers[1]; t.costWood = plain.Wood; t.costGold = plain.Gold; t.ticks = plain.Ticks; }
            if (plain.Wall >= 0) d.fort.wallLevels[0].hallTier = plain.Wall;
            if (plain.Save != null) d.gather.botSaveTierTicks = plain.Save;
            plains.Remove(r);
        }

        public static PaceSide Side(MatchState s, int player)
        {
            return !On(s) || player < 0 || player >= s.Pace.Sides.Length ? null : s.Pace.Sides[player];
        }

        public static PaceHero Hero(MatchState s, HeroState h)
        {
            return h == null || !On(s) || h.Index >= s.Pace.Heroes.Length ? null : s.Pace.Heroes[h.Index];
        }

        /// <summary>Whether the town's act lets this building be raised (always, where the pace is off).</summary>
        internal static bool IsOpen(MatchState s, GameDefs d, int player, int def) { return !On(s) || d.buildings[def].hallTier <= TownTech.HallTier(s, player); }

        /// <summary>An order the town's act has not opened yet. It is dropped; the screen asks this to say why.</summary>
        public static bool Held(MatchState s, GameDefs d, Command c)
        {
            if (!On(s)) return false;
            return TownTech.HallTier(s, c.Player) < TierFor(s, d, c);
        }

        /// <summary>The hall tier this order needs here beyond its own rules (1: any).</summary>
        public static int TierFor(MatchState s, GameDefs d, Command c)
        {
            if (!On(s)) return 1;
            switch (c)
            {
                case SetDiscount sd: return sd.On ? d.pace.helpsTier : 1;
                case SetProvisions sp: return sp.On ? d.pace.helpsTier : 1;
                case PostBounty _: case HireHands _: return d.pace.helpsTier;
                case SetHaulerEscort e: return e.On ? d.pace.escortTier : 1;
                case FuseTokens f:
                    return f.Slot >= 0 && c.Player >= 0 && c.Player < s.Players.Length && f.Slot < s.Players[c.Player].BoardSlots.Length
                        && s.Players[c.Player].BoardSlots[f.Slot] >= 0 && Board.Star(s, c.Player, f.Slot) >= 2 ? d.pace.starThreeTier : 1;
                default: return 1;
            }
        }

        /// <summary>Whether the next hero of this side may ask for its build now: one at a time, with a pause between.</summary>
        internal static bool MayAsk(MatchState s, GameDefs d, ShopPlayer sp)
        {
            if (s.Tick < d.pace.pickFromTicks) return false;
            int last = -1;
            for (int i = 0; i < sp.AskedAt.Length; i++) if (sp.AskedAt[i] > last) last = sp.AskedAt[i];
            return last < 0 || s.Tick - last >= d.pace.pickGapTicks;
        }

        internal static bool Apply(MatchState s, GameDefs d, Command c)
        {
            switch (c)
            {
                case BuyFood _: Openings.Buy(s, d, c.Player); return true;
                case MakeMasterwork m: Masterworks.Make(s, d, c.Player, m.Hero, m.Work); return true;
                case SendSiegeTrain t: SiegeTrain.Send(s, d, c.Player, t.Lane); return true;
                default: return false;
            }
        }

        internal static void Step(MatchState s, GameDefs d)
        {
            if (!On(s)) return;
            for (int p = 0; p < s.Pace.Sides.Length; p++)
            {
                var side = s.Pace.Sides[p];
                int act = TownTech.HallTier(s, p);
                if (act != side.Act) { side.Act = act; s.Pace.Add(s.Tick, PaceEventKind.Act, p, act); }
                Openings.Step(s, d, p, side);
                Posse.Step(s, d, p, side);
                TownLandmarks.Step(s, d, p, side);
                SiegeTrain.Step(s, d, p, side);
            }
            Masterworks.Step(s, d);
        }

        // ---------------- Combat ----------------

        /// <summary>Riders and engines keep their own stats: the def they fight by, or null for an ordinary unit.</summary>
        internal static UnitDef DefOf(MatchState s, GameDefs d, Unit u)
        {
            if (u.IsHero || u.Slot >= 0 || !On(s) || u.Owner < 0 || u.Owner >= s.Pace.Sides.Length) return null;
            var side = s.Pace.Sides[u.Owner];
            if (side.TrainId == u.Id) return d.pace.siegeTrain.unit;
            return side.Posse.Count > 0 && side.Posse.Contains(u.Id) ? d.pace.openings.posseUnit : null;
        }

        /// <summary>A hit's damage with the attacker's masterwork and its town's landmark.</summary>
        public static int Damage(MatchState s, GameDefs d, Unit u, int damage, bool building)
        {
            if (!On(s) || u.Owner < 0 || u.Owner >= s.Pace.Sides.Length) return damage;
            int pct = 0;
            var mark = TownLandmarks.Of(s, d, u.Owner);
            if (mark != null) pct += mark.damagePercent;
            if (u.IsHero)
            {
                var w = Masterworks.Of(s, d, Teams.Of(s, u));
                if (w != null) pct += w.damagePercent + (building ? w.buildingPercent : 0);
            }
            return pct == 0 ? damage : (int)((long)damage * (100 + pct) / 100);
        }

        // ---------------- Checksum and validation ----------------

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            if (!On(s)) return;
            h.Add(7321);
            foreach (var p in s.Pace.Sides)
            {
                h.Add(p.Act); h.Add(p.Founding); h.Add(p.FoundedAt); h.Add(p.FoodWait); h.Add(p.FoodBought);
                h.Add(p.Posse.Count); foreach (int x in p.Posse) h.Add(x);
                h.Add(p.PosseCamp); h.Add(p.PosseWait); h.Add(p.CampsPaid);
                h.Add(p.TrainWait); h.Add(p.TrainWarn); h.Add(p.TrainLane); h.Add(p.TrainId); h.Add(p.Trains); h.Add(p.FreeTrainIn);
                h.Add(p.Landmark); h.Add(p.Rising); h.Add(p.LandmarkAt); h.Add(p.PursePaid);
            }
            foreach (var e in s.Pace.Heroes) { h.Add(e.Work); h.Add(e.AskedAt); h.Add(e.MadeAt); h.Add(e.WindWait); h.Add(e.StormWait); h.Add(e.Winds); }
            h.Add(s.Pace.Total);
        }

        /// <summary>Faults in d.pace; each starts with "pace.".</summary>
        internal static void Validate(GameDefs d, List<string> errors)
        {
            var r = d.pace;
            if (r == null || !r.on) return;
            void Need(bool ok, string what) { if (!ok) errors.Add("pace." + what); }
            Need(r.firstWaveTicks > 0, "firstWaveTicks must be at least 1");
            Need(r.pickGapTicks >= 0 && r.pickFromTicks >= 0, "pick ticks must not be negative");
            // A defs file without a tech block (or with no research in it) is reported by tech.* itself.
            if (r.research != null && d.tech != null && d.tech.research != null && d.tech.research.Count > 0) foreach (var u in r.research) foreach (var id in u.ids) Need(TownTech.ResearchIndex(d, id) >= 0, "research names unknown " + id);
            var o = r.openings;
            Need(o != null && o.list != null && o.list.Count > 0, "openings needs a list");
            if (o != null && o.list != null)
            {
                foreach (var e in o.list) { Need(DefIndex.Building(d, e.building) >= 0, "openings names unknown building " + e.building); Need(e.growthPercent >= 0 && e.costPercent > -90 && e.workPercent >= 0 && e.workPercent <= 100, "openings " + e.building + ": a percent is out of range"); }
                Need(DefIndex.Unit(d, o.posseLooks) >= 0 && o.posseUnit != null && o.posseUnit.hp > 0 && o.posseUnit.speed > 0 && o.posseCount > 0, "openings: the posse needs riders");
                Need(o.foodLot > 0 && o.foodGold > 0, "openings: food lot and price must be at least 1");
            }
            var m = r.masterworks;
            Need(m != null && m.price > 0 && m.list != null && m.list.Count > 0, "masterworks needs a price and a list");
            if (m != null && m.list != null) foreach (var w in m.list) Need(w.families != null && w.families.Count > 0, "masterworks " + w.id + " names no item family");
            var t = r.siegeTrain;
            Need(t != null && t.unit != null && t.unit.hp > 0 && t.unit.speed > 0 && t.warnTicks > 0 && DefIndex.Unit(d, t.looks) >= 0, "siegeTrain needs a unit, a warning and looks");
            var l = r.landmarks;
            Need(l != null && l.list != null && l.list.Count > 0, "landmarks needs a list");
            if (l != null && l.list != null) foreach (var e in l.list) Need(e.building != null && !string.IsNullOrEmpty(e.building.id) && e.building.buildTicks > 0 && e.building.hp > 0, "landmarks: an entry has no building");
        }
    }
}
