using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>The "comps" block of defs.json: town focuses and team comps. A missing block loads as null: no comps.</summary>
    [Serializable]
    public class CompRules
    {
        /// <summary>A focus is the town's when it has at least focusMinPoints parts done and leads the next by focusLead.</summary>
        public int focusMinPoints, focusLead;
        /// <summary>Wood and gold a focus bot keeps in stock after buying its focus's tech.</summary>
        public int botReserveWood, botReserveGold;
        public List<FocusDef> focuses;
        public List<CompDef> comps;
    }

    /// <summary>A town focus: the parts (checkable town facts) that make it, the bonuses it gives, and how the bot builds it.</summary>
    [Serializable]
    public class FocusDef
    {
        public string id, name, line;
        public List<FocusPart> parts;
        public List<CompBonus> bonuses;
        public List<string> botOrder, botResearch, noFuse;
        public string botUpgrade, botLevel;
    }

    /// <summary>
    /// One town fact. Building: at least count complete buildings whose id is in ids (at level or above when level is
    /// set). Research: research id done. Tokens: at least count board slots holding unit id (any star).
    /// </summary>
    [Serializable]
    public class FocusPart
    {
        public string kind, id, text;
        public List<string> ids;
        public int count, level;
    }

    /// <summary>
    /// A bonus. kind: TowerDamage, HeroHp, HeroDamage, HeroStructure, CreepDamage, CreepStructure, AbilityPower,
    /// AbilityHaste, CampReward (percents), TowerSoak (unit: enemy lane towers ignore the heroes' aggro mark while
    /// one of these creeps is in the tower's range), Pin (unit: these creeps stun an enemy hero they hit for ticks,
    /// then it is immune for immuneTicks). unit "" means every creep.
    /// </summary>
    [Serializable]
    public class CompBonus
    {
        public string kind, unit, text;
        public int percent, ticks, immuneTicks;
    }

    [Serializable]
    public class CompFit
    {
        public string focus;
        public int percent;
    }

    /// <summary>A team comp: five heroes with lanes, an identity, its best and worst town focus and their fit percents.</summary>
    [Serializable]
    public class CompDef
    {
        public string id, name, line, good, lacks, peak, best, worst;
        public List<RosterSlot> heroes;
        public List<CompFit> fit;
        /// <summary>Extra bonuses while the town's focus is the comp's best.</summary>
        public List<CompBonus> signature;
        /// <summary>Hero Shop item ids every hero of this comp wants first, ahead of its role's wish list.</summary>
        public List<string> items;
    }

    /// <summary>The comps' state: one side per player, and pin immunity per hero. In the checksum.</summary>
    public sealed class CompState
    {
        public CompSide[] Sides = new CompSide[0];
        /// <summary>Per hero in MatchState.Heroes: ticks it cannot be pinned again.</summary>
        public int[] PinImmune = new int[0];
        /// <summary>Hero indices pinned this tick; empty between ticks, left out of the checksum.</summary>
        [SaveDerived] internal readonly List<int> Pins = new List<int>();
    }

    public sealed class CompSide
    {
        /// <summary>Index into comps.comps, or -1 for no comp (today's roster, no bonuses).</summary>
        [SaveDef(DefList.Comp)] public int Comp = -1;
        /// <summary>Index into comps.focuses of the town's focus, or -1 (none or mixed).</summary>
        [SaveDef(DefList.Focus)] public int Focus = -1;
        /// <summary>The core game: index into stream.squads, or -1; read only while the match is made.</summary>
        [SaveDerived] public int Squad = -1;
        /// <summary>A campaign battle: heroes with a place of their own in the five, in order (see BattleMission.Heroes); null for none.</summary>
        [SaveDerived] public List<string> Riders;
        /// <summary>Per focus part, flattened in defs order: whether the town has it now.</summary>
        [SaveDerived] public bool[] Met = new bool[0];
        // The bonuses in force, rebuilt from Comp, Focus and the defs every step; derived, left out of the checksum.
        [SaveDerived] internal readonly List<Active> Actives = new List<Active>();
    }

    internal struct Active
    {
        public int Kind, Unit, Percent, Ticks, Immune;
    }

    /// <summary>
    /// Team comps and town focuses. Each side's comp is pinned by the setup or drawn from the seed; it sets the five
    /// heroes and lanes. Each step the town's facts are checked, its focus found, and the focus's bonuses (scaled by
    /// the comp's fit) plus the comp's signature when the focus is its best are put in force. Only on Badlands with a
    /// team of five; everywhere else every query answers 0 and nothing changes.
    /// </summary>
    public static class TeamComps
    {
        /// <summary>The pin meaning "no comp": today's five heroes from team.badlandsRoster, no bonuses.</summary>
        public const string Classic = "classic";

        public const int TowerDamage = 0, HeroHp = 1, HeroDamage = 2, HeroStructure = 3, CreepDamage = 4, CreepStructure = 5,
            AbilityPower = 6, AbilityHaste = 7, CampReward = 8, TowerSoak = 9, Pin = 10;
        static readonly string[] Kinds = { "TowerDamage", "HeroHp", "HeroDamage", "HeroStructure", "CreepDamage", "CreepStructure",
            "AbilityPower", "AbilityHaste", "CampReward", "TowerSoak", "Pin" };
        static readonly string[] PartKinds = { "Building", "Research", "Tokens", "TownWall" };

        static CompState State(MatchState s) { return s.Team == null ? null : s.Team.Comp; }

        /// <summary>The side's state, or null when the player has none.</summary>
        public static CompSide Side(MatchState s, int owner)
        {
            var c = State(s);
            return c == null || owner < 0 || owner >= c.Sides.Length ? null : c.Sides[owner];
        }

        /// <summary>The owner's comp, or null.</summary>
        public static CompDef CompOf(MatchState s, GameDefs d, int owner)
        {
            var side = Side(s, owner);
            if (side == null || side.Comp < 0 || d.comps == null || d.comps.comps == null || side.Comp >= d.comps.comps.Count) return null;
            return d.comps.comps[side.Comp];
        }

        /// <summary>The town's focus now, or null (none yet, or mixed).</summary>
        public static FocusDef FocusOf(MatchState s, GameDefs d, int owner)
        {
            var side = Side(s, owner);
            if (side == null || side.Focus < 0 || d.comps == null || side.Focus >= d.comps.focuses.Count) return null;
            return d.comps.focuses[side.Focus];
        }

        /// <summary>Index of the focus with this id, or -1.</summary>
        public static int FocusIndex(GameDefs d, string id)
        {
            if (d.comps == null || d.comps.focuses == null || string.IsNullOrEmpty(id)) return -1;
            for (int i = 0; i < d.comps.focuses.Count; i++) if (d.comps.focuses[i].id == id) return i;
            return -1;
        }

        /// <summary>Index of the comp with this id, or -1.</summary>
        public static int CompIndex(GameDefs d, string id)
        {
            if (d.comps == null || d.comps.comps == null || string.IsNullOrEmpty(id)) return -1;
            for (int i = 0; i < d.comps.comps.Count; i++) if (d.comps.comps[i].id == id) return i;
            return -1;
        }

        /// <summary>Whether the owner's town has this part of this focus now.</summary>
        public static bool PartMet(MatchState s, GameDefs d, int owner, int focus, int part)
        {
            var side = Side(s, owner);
            int i = Offset(d, focus) + part;
            return side != null && focus >= 0 && i >= 0 && i < side.Met.Length && part < d.comps.focuses[focus].parts.Count && side.Met[i];
        }

        /// <summary>How many parts of this focus the owner's town has now.</summary>
        public static int Points(MatchState s, GameDefs d, int owner, int focus)
        {
            int n = 0;
            if (d.comps == null || focus < 0 || focus >= d.comps.focuses.Count) return 0;
            for (int k = 0; k < d.comps.focuses[focus].parts.Count; k++) if (PartMet(s, d, owner, focus, k)) n++;
            return n;
        }

        /// <summary>The comp's fit with a focus, in percent: its fit entry, else 100.</summary>
        public static int Fit(CompDef c, string focus)
        {
            if (c == null || c.fit == null) return 100;
            foreach (var f in c.fit) if (f.focus == focus) return f.percent;
            return 100;
        }

        static int Offset(GameDefs d, int focus)
        {
            int o = 0;
            for (int i = 0; i < focus; i++) o += d.comps.focuses[i].parts.Count;
            return o;
        }

        static bool Applies(MatchState s, GameDefs d)
        {
            return d.comps != null && d.comps.comps != null && d.comps.focuses != null && d.comps.comps.Count > 0
                && s.Map.Layout == MapLayout.Badlands && s.Map.Lanes != null && s.Map.Lanes.Length > 0 && s.TeamSize == Teams.MaxSize;
        }

        /// <summary>The comp a side gets from this setup: the pinned id (Classic or an unknown id: none), else drawn from the seed.</summary>
        public static int Draw(MatchSetup setup, GameDefs d, int side)
        {
            string pin = setup.Comps != null && side < setup.Comps.Length ? setup.Comps[side] : null;
            if (pin != null) return CompIndex(d, pin);
            var rng = new SimRandom(unchecked((uint)setup.Seed * 2654435761u ^ (uint)(side + 1) * 0x9E3779B9u));
            rng.Next(7);
            return rng.Next(d.comps.comps.Count);
        }

        /// <summary>Called in CreateState before TeamSystem.Init, so the roster can follow the comp.</summary>
        internal static void Init(MatchState s, GameDefs d, MatchSetup setup)
        {
            var c = s.Team.Comp;
            c.Sides = new CompSide[s.Players.Length];
            c.PinImmune = new int[s.Heroes.Length];
            bool core = (HouseRules.Read(d, setup.HouseRules) & HouseRule.Stream) != 0; // before the match knows its rules
            bool on = Applies(s, d) && !core;
            var mission = core ? BattleMission.Parse(setup.Mission) : null;
            int parts = 0;
            if (on) foreach (var f in d.comps.focuses) parts += f.parts.Count;
            for (int p = 0; p < c.Sides.Length; p++)
            {
                var riders = mission != null && mission.Heroes.Count > 0 && mission.HeroSide == p ? mission.Heroes : null;
                c.Sides[p] = new CompSide { Comp = on ? Draw(setup, d, p) : -1, Met = new bool[on ? parts : 0], Squad = core && s.TeamSize == Teams.MaxSize ? DrawSquad(setup, d, p, riders) : -1, Riders = riders };
            }
        }

        /// <summary>The core game: the five heroes a side plays with, one of stream.squads by the seed (or the one the setup names); -1 without any.</summary>
        static int DrawSquad(MatchSetup setup, GameDefs d, int side, List<string> riders)
        {
            var squads = d.houseRules.stream.squads;
            if (squads == null || squads.Count == 0) return -1;
            int named = setup.Comps != null && side < setup.Comps.Length ? squads.FindIndex(q => q.id == setup.Comps[side]) : -1;
            if (named >= 0) return named;
            var rng = new SimRandom(unchecked((uint)setup.Seed * 2654435761u ^ (uint)(side + 1) * 0x9E3779B9u));
            rng.Next(7);
            if (riders == null) return rng.Next(squads.Count);
            // The campaign's own heroes join by name, so the rest is one of the fives without any of them.
            var plain = new List<int>();
            for (int i = 0; i < squads.Count; i++) if (!squads[i].heroes.Exists(x => riders.Contains(x.hero) || riders.Contains("-" + x.hero))) plain.Add(i);
            return plain.Count > 0 ? plain[rng.Next(plain.Count)] : rng.Next(squads.Count);
        }

        /// <summary>
        /// The slot's hero and lane from the owner's squad or comp, or null when it has none. On two trails two heroes of a
        /// squad hold each and the fifth roams: three on one took the enemy's tower before the first soldiers came.
        /// </summary>
        public static RosterSlot SlotFor(MatchState s, GameDefs d, int owner, int slot)
        {
            int squad = State(s) != null && owner >= 0 && owner < State(s).Sides.Length ? State(s).Sides[owner].Squad : -1;
            if (squad >= 0)
            {
                var five = d.houseRules.stream.squads[squad].heroes;
                if (slot < 0 || slot >= five.Count) return null;
                var riders = State(s).Sides[owner].Riders;
                if (riders != null && slot < riders.Count && riders[slot][0] != '-')
                    return new RosterSlot { hero = riders[slot], lane = s.Map.Lanes.Length != 2 ? five[slot].lane : five[slot].lane / 2 * 2, roams = five[slot].roams };
                return s.Map.Lanes.Length != 2 ? five[slot] : new RosterSlot { hero = five[slot].hero, lane = five[slot].lane / 2 * 2, roams = slot == (five[1].roams ? 1 : 2) };
            }
            var c = CompOf(s, d, owner);
            return c == null || c.heroes == null || slot < 0 || slot >= c.heroes.Count ? null : c.heroes[slot];
        }

        /// <summary>Once a tick, first in TeamSystem.Step: town facts, focus, bonuses in force, hero health, pin immunity.
        /// Public so tests can re-read the town without a tick.</summary>
        public static void Step(MatchState s, GameDefs d)
        {
            var c = State(s);
            if (c == null) return;
            for (int i = 0; i < c.PinImmune.Length; i++) if (c.PinImmune[i] > 0) c.PinImmune[i]--;
            if (Stream.On(s)) return; // the core game: a comp only picks the heroes; their health is the level's and the items'
            for (int p = 0; p < c.Sides.Length; p++)
            {
                var side = c.Sides[p];
                if (side.Comp < 0) continue;
                Check(s, d, p, side);
                Rebuild(d, side);
                HeroHealth(s, d, p, side);
            }
        }

        static void Check(MatchState s, GameDefs d, int p, CompSide side)
        {
            var rules = d.comps;
            int k = 0, best = -1, top = 0, second = 0;
            for (int f = 0; f < rules.focuses.Count; f++)
            {
                int points = 0;
                foreach (var part in rules.focuses[f].parts)
                {
                    bool met = Has(s, d, p, f, part);
                    side.Met[k++] = met;
                    if (met) points++;
                }
                if (points > top) { second = top; top = points; best = f; }
                else if (points > second) second = points;
            }
            side.Focus = best >= 0 && top >= rules.focusMinPoints && top - second >= rules.focusLead ? best : -1;
        }

        static bool Has(MatchState s, GameDefs d, int p, int focus, FocusPart part)
        {
            switch (part.kind)
            {
                case "Building":
                {
                    int n = 0;
                    foreach (var b in s.Buildings)
                    {
                        if (b.Owner != p || !b.Complete || b.Hp <= 0 || !Counts(d, part, focus, b.Def)) continue;
                        if (part.level > 1 && TownTech.Level(s, b) < part.level) continue;
                        n++;
                    }
                    return n >= Math.Max(1, part.count);
                }
                case "Research":
                    return TownTech.Done(s, p, TownTech.ResearchIndex(d, part.id));
                case "TownWall": // town-wall round: the bought ring at this level or higher
                    return FortSystem.WallLevel(s, p) >= Math.Max(1, part.level);
                case "Tokens":
                {
                    int unit = DefIndex.Unit(d, part.id), n = 0;
                    if (unit < 0) return false;
                    foreach (int slot in s.Players[p].BoardSlots) if (slot == unit) n++;
                    return n >= Math.Max(1, part.count);
                }
                default:
                    return false;
            }
        }

        /// <summary>
        /// The comps focus a building def's "focus" tag names (gathering camps and Depot, walls and gates, support
        /// buildings), matched to a focus's id or name in any case ("Healer" and "healer" are the sustain focus); -1
        /// for an untagged def or a tag no focus has. The one place a building's tag becomes a town focus.
        /// </summary>
        public static int TagFocus(GameDefs d, int def)
        {
            if (d.comps == null || d.comps.focuses == null || def < 0 || def >= d.buildings.Count) return -1;
            string tag = d.buildings[def].focus;
            if (string.IsNullOrEmpty(tag)) return -1;
            for (int i = 0; i < d.comps.focuses.Count; i++)
            {
                var f = d.comps.focuses[i];
                if (string.Equals(tag, f.id, StringComparison.OrdinalIgnoreCase) || string.Equals(tag, f.name, StringComparison.OrdinalIgnoreCase)) return i;
            }
            return -1;
        }

        // A Building part counts the defs it lists by id; a Building part that lists none counts every def whose
        // focus tag is the part's focus (TagFocus), with the part's count and level as its threshold.
        static bool Counts(GameDefs d, FocusPart part, int focus, int def)
        {
            if (part.ids != null && part.ids.Count > 0) return part.ids.Contains(d.buildings[def].id);
            return TagFocus(d, def) == focus;
        }

        static void Rebuild(GameDefs d, CompSide side)
        {
            side.Actives.Clear();
            if (side.Focus < 0) return;
            var focus = d.comps.focuses[side.Focus];
            var comp = d.comps.comps[side.Comp];
            int fit = Fit(comp, focus.id);
            if (focus.bonuses != null)
                foreach (var b in focus.bonuses) Add(d, side, b, fit);
            if (comp.best == focus.id && comp.signature != null)
                foreach (var b in comp.signature) Add(d, side, b, 100);
        }

        static void Add(GameDefs d, CompSide side, CompBonus b, int fit)
        {
            int kind = Array.IndexOf(Kinds, b.kind);
            if (kind < 0) return;
            side.Actives.Add(new Active
            {
                Kind = kind, Unit = string.IsNullOrEmpty(b.unit) ? -1 : DefIndex.Unit(d, b.unit) < 0 ? int.MinValue : DefIndex.Unit(d, b.unit),
                Percent = (int)((long)b.percent * fit / 100), Ticks = b.ticks, Immune = b.immuneTicks,
            });
        }

        // Max hp follows the hero's level and the HeroHp bonus; current hp keeps its share when the bonus changes.
        static void HeroHealth(MatchState s, GameDefs d, int p, CompSide side)
        {
            int bonus = Sum(side, HeroHp, -1);
            for (int slot = 0; slot < s.TeamSize; slot++)
            {
                var h = Teams.At(s, p, slot);
                var u = HeroSystem.HeroUnit(s, h);
                if (u == null) continue;
                var def = d.heroes[h.Def].unit;
                long plain = (long)def.hp * (100 + d.rules.heroHpPerLevelPercent * (h.Level - 1)) / 100;
                int want = (int)(plain * (100 + bonus) / 100);
                if (want < 1 || u.MaxHp == want) continue;
                long hp = (long)u.Hp * want / Math.Max(1, u.MaxHp);
                u.MaxHp = want;
                u.Hp = (int)Math.Max(1, Math.Min(want, hp));
            }
        }

        static int Sum(CompSide side, int kind, int unit)
        {
            int sum = 0;
            for (int i = 0; i < side.Actives.Count; i++)
            {
                var a = side.Actives[i];
                if (a.Kind == kind && (a.Unit == -1 || a.Unit == unit)) sum += a.Percent;
            }
            return sum;
        }

        /// <summary>The percent the owner's bonuses add for this kind (and creep unit def, -1 for none); 0 without a comp.</summary>
        public static int Percent(MatchState s, int owner, int kind, int unit = -1)
        {
            var side = Side(s, owner);
            return (side == null || side.Comp < 0 ? 0 : Sum(side, kind, unit))
                + TownPlan.TeamPercent(s, owner, kind, unit); // loop-town: the town plan's sets and pairs
        }

        static int Scale(int value, int percent) { return percent == 0 ? value : (int)Math.Max(0, (long)value * (100 + percent) / 100); }

        /// <summary>An attack's damage with the attacker's comp bonuses: heroes' HeroDamage (+HeroStructure on a building), creeps' CreepDamage or CreepStructure.</summary>
        public static int AttackDamage(MatchState s, Unit u, int damage, bool building)
        {
            if (u.Owner < 0 || u.Owner >= s.Players.Length) return damage;
            int percent = u.IsHero
                ? Percent(s, u.Owner, HeroDamage) + (building ? Percent(s, u.Owner, HeroStructure) : 0)
                : building ? Percent(s, u.Owner, CreepStructure, u.Def) : Percent(s, u.Owner, CreepDamage, u.Def);
            percent += TownPlan.AttackPercent(s, u, building); // loop-town: a hero's likes, sidequest and sets
            return Scale(damage, percent);
        }

        /// <summary>A tower shot with the owner's TowerDamage bonus.</summary>
        public static int TowerShot(MatchState s, Building b, int damage)
        {
            if (b.Owner < 0 || b.Owner >= s.Players.Length) return damage;
            return Scale(damage, Percent(s, b.Owner, TowerDamage));
        }

        /// <summary>Camp xp or purse with the owner's CampReward bonus.</summary>
        public static int CampAmount(MatchState s, int owner, int amount) { return Scale(amount, Percent(s, owner, CampReward)); }

        /// <summary>An ability's cooldown after AbilityHaste (at least 1).</summary>
        public static int Cooldown(MatchState s, int owner, int ticks)
        {
            int haste = Percent(s, owner, AbilityHaste);
            return haste == 0 ? ticks : Math.Max(1, (int)((long)ticks * (100 - Math.Min(90, haste)) / 100));
        }

        /// <summary>
        /// TowerSoak: whether a lane tower ignores this hero's aggro mark because one of the hero's team's soak creeps
        /// stands in the tower's range.
        /// </summary>
        public static bool Soaked(MatchState s, GameDefs d, Building tower, Unit hero)
        {
            var side = Side(s, hero.Owner);
            if (side == null || side.Actives.Count == 0) return false;
            var def = d.buildings[tower.Def];
            long rangeSq = (long)def.towerRange * def.towerRange;
            for (int i = 0; i < side.Actives.Count; i++)
            {
                var a = side.Actives[i];
                if (a.Kind != TowerSoak) continue;
                for (int k = 0; k < s.Units.Count; k++)
                {
                    var c = s.Units[k];
                    if (c.Owner != hero.Owner || c.IsHero || c.Hp <= 0 || (a.Unit != -1 && c.Def != a.Unit)) continue;
                    if (Geo.DistSq(MovementSystem.NearestPoint(d, tower, c.Pos), c.Pos) <= rangeSq) return true;
                }
            }
            return false;
        }

        /// <summary>Pin: a creep hit an enemy hero; queues the pin (applied after the damage, see <see cref="ApplyPins"/>).</summary>
        internal static void NoteHit(MatchState s, Unit attacker, Unit victim)
        {
            if (attacker.IsHero || !victim.IsHero || victim.HeroIndex < 0) return;
            var side = Side(s, attacker.Owner);
            if (side == null || side.Actives.Count == 0) return;
            for (int i = 0; i < side.Actives.Count; i++)
            {
                var a = side.Actives[i];
                if (a.Kind == Pin && (a.Unit == -1 || a.Unit == attacker.Def) && !s.Team.Comp.Pins.Contains(victim.HeroIndex))
                {
                    s.Team.Comp.Pins.Add(victim.HeroIndex);
                    return;
                }
            }
        }

        /// <summary>After CombatSystem removes the dead: each pinned living hero not immune is stunned, then made immune.</summary>
        internal static void ApplyPins(MatchState s, GameDefs d)
        {
            var c = State(s);
            if (c == null || c.Pins.Count == 0) return;
            foreach (int i in c.Pins)
            {
                var h = s.Heroes[i];
                var u = HeroSystem.HeroUnit(s, h);
                if (u == null || c.PinImmune[i] > 0) continue;
                bool pinned = false; // by the side against it that pins (allied towns may each play their own comp)
                for (int p = 0; p < c.Sides.Length && !pinned; p++)
                {
                    if (!Sides.Hostile(s, h.Owner, p)) continue;
                    foreach (var a in c.Sides[p].Actives)
                    {
                        if (a.Kind != Pin) continue;
                        if (a.Ticks > u.StunTicks) u.StunTicks = a.Ticks;
                        c.PinImmune[i] = a.Immune;
                        pinned = true;
                        break;
                    }
                }
            }
            c.Pins.Clear();
        }

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            var c = State(s);
            if (c == null) return;
            h.Add(c.Sides.Length);
            foreach (var side in c.Sides)
            {
                h.Add(side.Comp); h.Add(side.Focus); h.Add(side.Met.Length);
                foreach (var m in side.Met) h.Add(m);
            }
            h.Add(c.PinImmune.Length);
            foreach (var t in c.PinImmune) h.Add(t);
        }

        /// <summary>One message per fault in d.comps, each starting with "comps.".</summary>
        internal static void Validate(GameDefs d, List<string> errors)
        {
            var r = d.comps;
            if (r == null) return;
            var focuses = r.focuses ?? new List<FocusDef>();
            foreach (var f in focuses)
            {
                if (f.parts == null) { errors.Add("comps.focus '" + f.id + "' has no parts"); continue; }
                foreach (var p in f.parts)
                {
                    // Unknown ids are not errors: such a part is simply never met.
                    if (Array.IndexOf(PartKinds, p.kind) < 0) errors.Add("comps.focus '" + f.id + "' part has unknown kind '" + p.kind + "'");
                }
                Bonuses(d, f.bonuses, "comps.focus '" + f.id + "'", errors);
            }
            foreach (var c in r.comps ?? new List<CompDef>())
            {
                if (c.heroes == null || c.heroes.Count != Teams.MaxSize) { errors.Add("comps.comp '" + c.id + "' needs " + Teams.MaxSize + " heroes"); continue; }
                foreach (var slot in c.heroes)
                {
                    bool known = d.heroes != null && d.heroes.Exists(h => h.id == slot.hero);
                    if (!known) errors.Add("comps.comp '" + c.id + "' hero '" + slot.hero + "' is not a hero");
                    if (slot.lane < 0 || slot.lane > 2) errors.Add("comps.comp '" + c.id + "' lane " + slot.lane + " must be 0..2");
                }
                if (FocusIndex(d, c.best) < 0 || FocusIndex(d, c.worst) < 0) errors.Add("comps.comp '" + c.id + "' best or worst is not a focus");
                Bonuses(d, c.signature, "comps.comp '" + c.id + "'", errors);
            }
        }

        static void Bonuses(GameDefs d, List<CompBonus> list, string where, List<string> errors)
        {
            if (list == null) return;
            foreach (var b in list)
            {
                if (Array.IndexOf(Kinds, b.kind) < 0) errors.Add(where + " bonus has unknown kind '" + b.kind + "'");
            }
        }
    }
}
