using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>The town plan's state (loop-town round): per side the sets and pairs in force, per hero its likes and
    /// sidequest. In the checksum; empty off Badlands.</summary>
    public sealed class PlanState
    {
        public PlanSide[] Sides = new PlanSide[0];
        /// <summary>Per hero in MatchState.Heroes.</summary>
        public PlanHeroState[] Heroes = new PlanHeroState[0];
        // Def indexes resolved once per match from the defs (derived, left out of the checksum).
        [NotSaved] internal int[][] LikeDefs = new int[0][], SetDefs = new int[0][], PairA = new int[0][], PairB = new int[0][];
        [SaveDerived] internal int[] Owned = new int[0];
        // Formation places this tick (derived, see Formations).
        [SaveDerived] internal readonly Dictionary<int, Vec2i> Places = new Dictionary<int, Vec2i>();
        [SaveDerived] internal int[] Leader = new int[0];
        [SaveDerived] internal readonly List<int> Members = new List<int>();
        // Balance3: per side and lane, the walking speed of the slowest creep the leader leads (0: none), and
        // whether the leader walks forward this tick (its creeps then hold their places).
        [SaveDerived] internal int[] Pace = new int[0];
        [SaveDerived] internal bool[] Advancing = new bool[0];
    }

    public sealed class PlanSide
    {
        [SaveDerived] public bool[] Sets = new bool[0];
        [SaveDerived] public bool[] Pairs = new bool[0];
        // The team's bonus percents by kind, rebuilt every step (derived).
        [SaveDerived] internal readonly int[] Team = new int[TownPlan.KindCount];
    }

    public sealed class PlanHeroState
    {
        /// <summary>Index into plan.heroes of this hero's entry, or -1 when it has none.</summary>
        [SaveDerived] public int Entry = -1;
        /// <summary>Per like of the entry: whether the town owns it now.</summary>
        [SaveDerived] public bool[] Likes = new bool[0];
        /// <summary>Ticks the sidequest's parts have all held (for a quest with holdTicks).</summary>
        public int Held;
        public bool Done;
        /// <summary>The tick the sidequest was done, or -1.</summary>
        public int DoneTick = -1;
        // The hero's bonus percents by kind (likes, sidequest, the team's sets and pairs), rebuilt every step (derived).
        [SaveDerived] internal readonly int[] Percent = new int[TownPlan.KindCount];
    }

    /// <summary>
    /// The town plan (loop-town round), on Badlands with teams of five: each hero's liked buildings give it a small
    /// passive per one owned; its one sidequest, once every part holds (for its hold time), gives it a strong passive
    /// for good; a named set of buildings all owned, or a neighbour pair placed, switches a team bonus on while it
    /// stands. Read every step from the town; the bonuses reach the game through the hooks below (attack damage,
    /// ability power and haste, damage taken, regeneration, and the team's percents).
    /// </summary>
    public static class TownPlan
    {
        public const int TowerDamage = 0, HeroDamage = 2, HeroStructure = 3, CreepDamage = 4, CreepStructure = 5,
            AbilityPower = 6, AbilityHaste = 7, CampReward = 8, HeroTough = 11, HeroRegen = 12, KindCount = 13;
        static readonly string[] Kinds = { "TowerDamage", "HeroHp", "HeroDamage", "HeroStructure", "CreepDamage", "CreepStructure",
            "AbilityPower", "AbilityHaste", "CampReward", "TowerSoak", "Pin", "HeroTough", "HeroRegen" };

        public static int Kind(string name) { return string.IsNullOrEmpty(name) ? -1 : Array.IndexOf(Kinds, name); }

        /// <summary>Whether the kind is a hero's own (else the team's).</summary>
        public static bool HeroKind(int k)
        {
            return k == HeroDamage || k == HeroStructure || k == AbilityPower || k == AbilityHaste || k == HeroTough || k == HeroRegen;
        }

        public static PlanRules Rules(GameDefs d) { return d.plan; }

        /// <summary>Badlands, a team of five, and a plan block with heroes.</summary>
        public static bool Active(MatchState s, GameDefs d)
        {
            return d.plan != null && d.plan.heroes != null && d.plan.heroes.Count > 0 && s.Map.Layout == MapLayout.Badlands
                && (s.TeamSize == Teams.MaxSize || TrainingSystem.On(s)) && s.Plan != null && s.Plan.Heroes.Length == s.Heroes.Length;
        }

        /// <summary>Whether the plan's likes, sets, pairs and sidequests count: never in the core game (the owner cut it).</summary>
        public static bool Counts(MatchState s, GameDefs d) { return Active(s, d) && !Stream.On(s); }

        /// <summary>The plan entry of a hero def, or null.</summary>
        public static PlanHero Entry(GameDefs d, int heroDef)
        {
            if (d.plan == null || d.plan.heroes == null || d.heroes == null || heroDef < 0 || heroDef >= d.heroes.Count) return null;
            foreach (var e in d.plan.heroes) if (e != null && e.hero == d.heroes[heroDef].id) return e;
            return null;
        }

        public static PlanHeroState Of(MatchState s, HeroState h)
        {
            if (h == null || s.Plan == null || h.Index < 0 || h.Index >= s.Plan.Heroes.Length) return null;
            return s.Plan.Heroes[h.Index];
        }

        public static PlanSide Side(MatchState s, int owner)
        {
            return s.Plan == null || owner < 0 || owner >= s.Plan.Sides.Length ? null : s.Plan.Sides[owner];
        }

        /// <summary>The style creeps take round this hero, or null.</summary>
        public static PlanStyle Style(GameDefs d, int heroDef)
        {
            var e = Entry(d, heroDef);
            if (e == null || d.plan.styles == null) return null;
            foreach (var st in d.plan.styles) if (st != null && st.id == e.style) return st;
            return null;
        }

        /// <summary>Whether a like id names a Meeting House boon (a support id) rather than a building.</summary>
        public static bool IsBoon(string id) { return Array.IndexOf(SupportSystem.Ids, id) >= 0; }

        // ---------------- Init, step, checksum ----------------

        internal static void Init(MatchState s, GameDefs d)
        {
            var st = s.Plan;
            st.Sides = new PlanSide[0];
            st.Heroes = new PlanHeroState[0];
            var r = d.plan;
            if (r == null || r.heroes == null || r.heroes.Count == 0 || s.Map.Layout != MapLayout.Badlands || (s.TeamSize != Teams.MaxSize && !TrainingSystem.On(s))) return;
            int sets = r.sets == null ? 0 : r.sets.Count, pairs = r.pairs == null ? 0 : r.pairs.Count;
            st.Sides = new PlanSide[s.Players.Length];
            for (int p = 0; p < st.Sides.Length; p++) st.Sides[p] = new PlanSide { Sets = new bool[sets], Pairs = new bool[pairs] };
            st.Heroes = new PlanHeroState[s.Heroes.Length];
            for (int i = 0; i < s.Heroes.Length; i++)
            {
                var e = Entry(d, s.Heroes[i].Def);
                int index = e == null ? -1 : r.heroes.IndexOf(e);
                st.Heroes[i] = new PlanHeroState { Entry = index, Likes = new bool[e == null || e.likes == null ? 0 : e.likes.Count] };
            }
            st.LikeDefs = new int[r.heroes.Count][];
            for (int k = 0; k < r.heroes.Count; k++)
            {
                var likes = r.heroes[k] == null ? null : r.heroes[k].likes;
                st.LikeDefs[k] = new int[likes == null ? 0 : likes.Count];
                for (int j = 0; j < st.LikeDefs[k].Length; j++) st.LikeDefs[k][j] = IsBoon(likes[j].id) ? -2 : DefIndex.Building(d, likes[j].id);
            }
            st.SetDefs = new int[sets][];
            for (int k = 0; k < sets; k++) st.SetDefs[k] = Defs(d, r.sets[k].ids);
            st.PairA = new int[pairs][];
            st.PairB = new int[pairs][];
            for (int k = 0; k < pairs; k++) { st.PairA[k] = Defs(d, r.pairs[k].a); st.PairB[k] = Defs(d, r.pairs[k].b); }
            st.Owned = new int[d.buildings.Count];
        }

        static int[] Defs(GameDefs d, List<string> ids)
        {
            var list = new int[ids == null ? 0 : ids.Count];
            for (int i = 0; i < list.Length; i++) list[i] = DefIndex.Building(d, ids[i]);
            return list;
        }

        /// <summary>Once a tick: likes, sets, pairs and sidequests from the town; then the bonus percents. Public so tests
        /// can re-read the town without a tick.</summary>
        public static void Step(MatchState s, GameDefs d)
        {
            if (!Counts(s, d)) return;
            var st = s.Plan;
            var r = d.plan;
            if (st.Owned.Length != d.buildings.Count) st.Owned = new int[d.buildings.Count];
            for (int p = 0; p < st.Sides.Length; p++)
            {
                Count(s, p, st.Owned);
                var side = st.Sides[p];
                for (int k = 0; k < side.Sets.Length; k++) side.Sets[k] = AllOwned(st.Owned, st.SetDefs[k]);
                for (int k = 0; k < side.Pairs.Length; k++) side.Pairs[k] = PairPlaced(s, d, p, r.pairs[k], st.PairA[k], st.PairB[k]);
                Array.Clear(side.Team, 0, KindCount);
                for (int k = 0; k < side.Sets.Length; k++) if (side.Sets[k]) AddTeam(side.Team, r.sets[k].bonus);
                for (int k = 0; k < side.Pairs.Length; k++) if (side.Pairs[k]) AddTeam(side.Team, r.pairs[k].bonus);
                for (int slot = 0; slot < s.TeamSize; slot++)
                {
                    var h = Teams.At(s, p, slot);
                    var ph = Of(s, h);
                    if (ph == null) continue;
                    var want = Entry(d, h.Def);
                    int wantIndex = want == null ? -1 : r.heroes.IndexOf(want);
                    if (wantIndex != ph.Entry)
                    {
                        // The hero's def changed: its likes start over; a sidequest done stays done.
                        ph.Entry = wantIndex;
                        ph.Likes = new bool[want == null || want.likes == null ? 0 : want.likes.Count];
                    }
                    Array.Clear(ph.Percent, 0, KindCount);
                    // The team's hero bonuses reach every hero.
                    for (int k = 0; k < KindCount; k++) if (HeroKind(k)) ph.Percent[k] += side.Team[k];
                    if (ph.Entry < 0) continue;
                    var e = r.heroes[ph.Entry];
                    for (int k = 0; k < ph.Likes.Length; k++)
                    {
                        int def = st.LikeDefs[ph.Entry][k];
                        ph.Likes[k] = def == -2 ? SupportSystem.Has(s, d, p, e.likes[k].id) : def >= 0 && st.Owned[def] > 0;
                        if (ph.Likes[k]) Add(ph.Percent, Kind(e.likes[k].kind), e.likes[k].percent);
                    }
                    Quest(s, d, p, ph, e.quest);
                    if (ph.Done && e.quest != null && e.quest.reward != null) Add(ph.Percent, Kind(e.quest.reward.kind), e.quest.reward.percent);
                }
            }
        }

        // Complete, standing buildings per def.
        static void Count(MatchState s, int p, int[] owned)
        {
            Array.Clear(owned, 0, owned.Length);
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner == p && b.Complete && b.Hp > 0 && b.Def >= 0 && b.Def < owned.Length) owned[b.Def]++;
            }
        }

        static bool AllOwned(int[] owned, int[] defs)
        {
            if (defs.Length == 0) return false;
            foreach (int def in defs) if (def < 0 || owned[def] <= 0) return false;
            return true;
        }

        static void AddTeam(int[] team, PlanBonus b)
        {
            if (b == null) return;
            Add(team, Kind(b.kind), b.percent);
        }

        static void Add(int[] into, int kind, int percent)
        {
            if (kind >= 0 && kind < KindCount) into[kind] += percent;
        }

        static void Quest(MatchState s, GameDefs d, int p, PlanHeroState ph, PlanQuest q)
        {
            if (ph.Done || q == null || q.parts == null || q.parts.Count == 0) return;
            foreach (var part in q.parts)
                if (!PartMet(s, d, p, part)) return;
            if (q.holdTicks > 0 && ++ph.Held < q.holdTicks) return;
            ph.Done = true;
            ph.DoneTick = s.Tick;
        }

        /// <summary>Whether the side's town has this part now.</summary>
        public static bool PartMet(MatchState s, GameDefs d, int p, PlanPart part)
        {
            Progress(s, d, p, part, out int have, out int need);
            return have >= need;
        }

        /// <summary>How far the side's town is on a part: have of need (have may pass need).</summary>
        public static void Progress(MatchState s, GameDefs d, int p, PlanPart part, out int have, out int need)
        {
            have = 0;
            need = Math.Max(1, part.count);
            switch (part.kind)
            {
                case "Building":
                    foreach (var b in s.Buildings)
                        if (b.Owner == p && b.Complete && b.Hp > 0 && part.ids != null && part.ids.Contains(d.buildings[b.Def].id)) have++;
                    break;
                case "Tokens":
                {
                    int unit = DefIndex.Unit(d, part.id);
                    if (unit >= 0) foreach (int slot in s.Players[p].BoardSlots) if (slot == unit) have++;
                    break;
                }
                case "TownWall":
                    need = Math.Max(1, part.level);
                    have = FortSystem.WallLevel(s, p);
                    break;
                case "HouseLevel":
                {
                    need = Math.Max(1, part.level);
                    var b = SupportSystem.House(s, d, p);
                    have = b != null && b.Complete ? TownTech.Level(s, b) : 0;
                    break;
                }
                case "Outlying":
                    foreach (var b in s.Buildings)
                    {
                        if (b.Owner != p || !b.Complete || b.Hp <= 0 || !Gathering.IsCamp(d, b.Def)) continue;
                        if (Gathering.SiteOf(s, d, b, out var site) && !Placement.InZone(s, d, p, site)) have++;
                    }
                    break;
            }
        }

        // A complete building of a within gap tiles of a complete one of b (both the side's); onField: a windmill on a field.
        static bool PairPlaced(MatchState s, GameDefs d, int p, PlanPair pair, int[] a, int[] b)
        {
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var x = s.Buildings[i];
                if (x.Owner != p || !x.Complete || x.Hp <= 0 || Array.IndexOf(a, x.Def) < 0) continue;
                if (pair.onField) { if (Mills.FieldOf(s, d, x) != null) return true; continue; }
                var xd = d.buildings[x.Def];
                for (int j = 0; j < s.Buildings.Count; j++)
                {
                    var y = s.Buildings[j];
                    if (j == i || y.Owner != p || !y.Complete || y.Hp <= 0 || Array.IndexOf(b, y.Def) < 0) continue;
                    var yd = d.buildings[y.Def];
                    if (Close(Modifiers.Gap(x.Origin.X, xd.width, y.Origin.X, yd.width),
                        Modifiers.Gap(x.Origin.Y, xd.height, y.Origin.Y, yd.height), pair.gap)) return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Whether placing def at origin would put it in this pair (with an existing complete building of the other
        /// half, or a site of it). For the placement ghost.
        /// </summary>
        public static bool WouldPair(MatchState s, GameDefs d, int p, int pairIndex, int def, TilePos origin)
        {
            var near = new List<Building>();
            PairPartners(s, d, p, pairIndex, def, near);
            foreach (var o in near) if (Pairs(d, pairIndex, def, origin.X, origin.Y, o)) return true;
            return false;
        }

        /// <summary>The player's buildings that would make this pair with one of this def close enough to them, added to the list.</summary>
        internal static void PairPartners(MatchState s, GameDefs d, int p, int pairIndex, int def, List<Building> partners)
        {
            var r = d.plan;
            if (r == null || r.pairs == null || pairIndex < 0 || pairIndex >= r.pairs.Count) return;
            var pair = r.pairs[pairIndex];
            if (pair.onField) return;
            int[] a = s.Plan.PairA.Length > pairIndex ? s.Plan.PairA[pairIndex] : Defs(d, pair.a);
            int[] b = s.Plan.PairB.Length > pairIndex ? s.Plan.PairB[pairIndex] : Defs(d, pair.b);
            bool inA = Array.IndexOf(a, def) >= 0, inB = Array.IndexOf(b, def) >= 0;
            if (!inA && !inB) return;
            foreach (var o in s.Buildings)
            {
                if (o.Owner != p || o.Hp <= 0) continue;
                if ((inA && Array.IndexOf(b, o.Def) >= 0) || (inB && Array.IndexOf(a, o.Def) >= 0)) partners.Add(o);
            }
        }

        /// <summary>Whether a building of this def at x, y stands close enough to the partner for the pair.</summary>
        internal static bool Pairs(GameDefs d, int pairIndex, int def, int x, int y, Building partner)
        {
            var me = d.buildings[def];
            var od = d.buildings[partner.Def];
            return Close(Modifiers.Gap(x, me.width, partner.Origin.X, od.width),
                Modifiers.Gap(y, me.height, partner.Origin.Y, od.height), d.plan.pairs[pairIndex].gap);
        }

        // Gap 1 is touching edge to edge, as the buildings' AdjacentBuilding modifiers count it; more is a radius.
        static bool Close(int gapX, int gapY, int gap)
        {
            if (gap <= 1) return (gapX == 1 && gapY == 0) || (gapX == 0 && gapY == 1);
            return gapX <= gap && gapY <= gap;
        }

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            var st = s.Plan;
            if (st == null) return;
            h.Add(st.Sides.Length);
            foreach (var side in st.Sides)
            {
                h.Add(side.Sets.Length); foreach (var x in side.Sets) h.Add(x);
                h.Add(side.Pairs.Length); foreach (var x in side.Pairs) h.Add(x);
            }
            h.Add(st.Heroes.Length);
            foreach (var ph in st.Heroes)
            {
                h.Add(ph.Entry); h.Add(ph.Held); h.Add(ph.Done); h.Add(ph.DoneTick);
                h.Add(ph.Likes.Length); foreach (var x in ph.Likes) h.Add(x);
            }
        }

        // ---------------- What the bonuses do (hooks) ----------------

        /// <summary>The hero's percent of a hero kind (its likes, sidequest and the team's sets and pairs); 0 off the plan.</summary>
        public static int HeroPercent(MatchState s, HeroState h, int kind)
        {
            var ph = Of(s, h);
            return ph == null || kind < 0 || kind >= KindCount ? 0 : ph.Percent[kind];
        }

        /// <summary>The team's percent of a team kind from its sets and pairs (a hero kind answers 0; see HeroPercent).</summary>
        public static int TeamPercent(MatchState s, int owner, int kind)
        {
            var side = Side(s, owner);
            return side == null || kind < 0 || kind >= KindCount || HeroKind(kind) ? 0 : side.Team[kind];
        }

        /// <summary>A hero's attack percent: HeroDamage, plus HeroStructure on a building; 0 for a creep.</summary>
        public static int AttackPercent(MatchState s, Unit u, bool building)
        {
            if (!u.IsHero) return 0;
            var h = Teams.Of(s, u);
            return HeroPercent(s, h, HeroDamage) + WellSystem.DamagePercent(s, h) + (building ? HeroPercent(s, h, HeroStructure) : 0);
        }

        /// <summary>The value with the team's percent of this kind on it.</summary>
        public static int Scaled(MatchState s, int owner, int kind, int value)
        {
            int percent = TeamPercent(s, owner, kind);
            return percent == 0 ? value : (int)Math.Max(0, (long)value * (100 + percent) / 100);
        }

        /// <summary>An attack's damage: a hero's with its own percent, a soldier's with its team's.</summary>
        public static int AttackDamage(MatchState s, Unit u, int damage, bool building)
        {
            if (!u.IsHero) return Scaled(s, u.Owner, building ? CreepStructure : CreepDamage, damage);
            int percent = AttackPercent(s, u, building);
            return percent == 0 ? damage : (int)Math.Max(0, (long)damage * (100 + percent) / 100);
        }

        /// <summary>Damage queued for each unit this tick, lowered for heroes by their HeroTough percent (at most 60).</summary>
        public static void Soften(MatchState s, int[] damage)
        {
            if (s.Plan == null || s.Plan.Heroes.Length == 0) return;
            int n = Math.Min(s.Units.Count, damage.Length);
            for (int i = 0; i < n; i++)
            {
                if (damage[i] <= 0) continue;
                var u = s.Units[i];
                if (!u.IsHero) continue;
                int tough = Math.Min(60, HeroPercent(s, Teams.Of(s, u), HeroTough));
                if (tough > 0) damage[i] = (int)((long)damage[i] * (100 - tough) / 100);
            }
        }

        /// <summary>Extra regeneration, in percent of max hp a minute.</summary>
        public static int RegenPercent(MatchState s, HeroState h) { return HeroPercent(s, h, HeroRegen); }

        /// <summary>An ability cooldown after the hero's AbilityHaste (at least 1, cut at most 60%).</summary>
        public static int Haste(MatchState s, HeroState h, int ticks)
        {
            int haste = Math.Min(60, HeroPercent(s, h, AbilityHaste));
            return haste <= 0 ? ticks : Math.Max(1, (int)((long)ticks * (100 - haste) / 100));
        }

        // ---------------- Words (shared by the HUD, the log and the bot) ----------------

        /// <summary>A bonus as the player gains it: "+6% attack damage".</summary>
        public static string Text(string kind, int percent)
        {
            string sign = percent >= 0 ? "+" : "";
            switch (kind)
            {
                case "HeroDamage": return sign + percent + "% attack damage";
                case "HeroStructure": return sign + percent + "% damage to buildings";
                case "AbilityPower": return sign + percent + "% ability power";
                case "AbilityHaste": return percent + "% faster ability";
                case "HeroTough": return percent + "% less damage taken";
                case "HeroRegen": return sign + percent + "% health a minute";
                case "TowerDamage": return "towers " + sign + percent + "% damage";
                case "CreepDamage": return "creeps " + sign + percent + "% damage";
                case "CreepStructure": return "creeps " + sign + percent + "% to buildings";
                case "CampReward": return "camp xp and gold " + sign + percent + "%";
                default: return "";
            }
        }

        public static string Text(PlanBonus b) { return b == null || string.IsNullOrEmpty(b.kind) ? "" : Text(b.kind, b.percent); }

        /// <summary>The like's name: the building's, or the boon's ("Meeting House: Chapel Bell").</summary>
        public static string LikeName(GameDefs d, string id)
        {
            if (IsBoon(id)) return "Meeting House: " + SupportSystem.BoonInfo(d, Array.IndexOf(SupportSystem.Ids, id)).name;
            int def = DefIndex.Building(d, id);
            return def >= 0 ? d.buildings[def].name : id;
        }

        /// <summary>The unit defs a hero's bond favours: its bond unit, the units with its trait, or the units whose
        /// preferred row is its bond row.</summary>
        public static List<int> LikedUnits(GameDefs d, int heroDef)
        {
            var list = new List<int>();
            if (d.heroes == null || heroDef < 0 || heroDef >= d.heroes.Count || d.units == null) return list;
            var bond = d.heroes[heroDef].bond;
            if (bond == null) return list;
            for (int u = 0; u < d.units.Count; u++)
            {
                var ud = d.units[u];
                bool liked = bond.kind == "Unit" ? ud.id == bond.id
                    : bond.kind == "Trait" ? ud.traits != null && ud.traits.Contains(bond.id)
                    : bond.kind == "Row" && ud.preferredRow == bond.id;
                if (liked) list.Add(u);
            }
            return list;
        }

        /// <summary>The sidequest's parts met now, of all of them.</summary>
        public static int PartsMet(MatchState s, GameDefs d, HeroState h, out int total)
        {
            total = 0;
            var e = Entry(d, h.Def);
            if (e == null || e.quest == null || e.quest.parts == null) return 0;
            total = e.quest.parts.Count;
            int n = 0;
            foreach (var part in e.quest.parts) if (PartMet(s, d, h.Owner, part)) n++;
            return n;
        }
    }
}
