using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>Hero paths round: what a timed path buff changes on a unit.</summary>
    public enum BuffStat : byte { Armor, Speed, Damage }

    /// <summary>Hero paths round: a timed buff from a signature (percent; Armor is less damage taken).</summary>
    public struct PathBuff
    {
        public int UnitId;
        public BuffStat Stat;
        public int Percent, Ticks;
    }

    /// <summary>Hero paths round: a signature ability cast this tick, for the view (hero index, stage, the second
    /// lasso target's unit id or 0).</summary>
    public struct SigCast
    {
        public int Hero, Stage, Second;
    }

    /// <summary>
    /// Hero paths round: the pick's numbers (ticks; items owned of the path). A hero asks when its starter arrives, or at
    /// askTicks + its slot × askStaggerTicks. The bot picks at botPickTicks by a weighted draw over the hero's paths:
    /// botWeightBase each, botWeightCompItem per item shared with the comp's list, botWeightHome when the town has the
    /// path's home building or a teammate's path needs it.
    /// </summary>
    [Serializable]
    public class PathPickRules
    {
        public int askTicks, timeoutTicks, lockItems, markItems, botPickTicks, askStaggerTicks;
        public int botWeightBase, botWeightCompItem, botWeightHome;
    }

    /// <summary>A path's signature: its name, the one line a card shows, and what it changes.</summary>
    [Serializable]
    public class SignatureDef
    {
        public string name, text;
        public List<SignatureEffect> effects;
    }

    /// <summary>
    /// One change a signature makes, with its number at the first mark and at full. Kinds: Targets (+targets), Radius,
    /// Range, Damage, Heal, Splash (+percent), Cooldown (percent shorter), Stun (+ticks; a stun of that length on each
    /// target of an ability that has none), FirstStun (ticks, the first target), FirstHit (+percent, the first target),
    /// HealOnHit (percent of max health per hit), VsHeroes, VsBuildings (+percent), ExtraTarget (Lasso: a second
    /// target at this percent; 100 also pulls it), ResetOnKill (percent of the cooldown given back on a kill), SelfBuff
    /// and AllyBuff (stat Armor, Speed or Damage, by the percent, for ticks; allies within radius, 0 for the ability's
    /// own, only units of def id unit when set).
    /// </summary>
    [Serializable]
    public class SignatureEffect
    {
        public string kind, stat, unit;
        public int mark, full, ticks, radius;
    }

    /// <summary>Hero paths round: a hero's signature at its stage, worked out from the defs (cached per hero).</summary>
    public sealed class SigMods
    {
        public int Path = -1, Stage;
        /// <summary>The hero's ability with the number kinds applied.</summary>
        public AbilityDef Ability;
        public int HealOnHit, VsHeroes, VsBuildings, FirstHit, FirstStun, ExtraTarget, ResetOnKill;
        public readonly List<SignatureEffect> Buffs = new List<SignatureEffect>();
        public readonly List<int> BuffValues = new List<int>();
    }

    /// <summary>
    /// Hero paths round (Badlands): each hero picks one of its three paths; three path items owned is the first mark of
    /// its signature (and locks the path), the sixth, the capstone, full. The capstone is crafted only while the town has
    /// the path's home building. A hero with no path has no signature, so off Badlands (no shop) nothing changes.
    /// </summary>
    public static class Signatures
    {
        public static PathPickRules Rules(GameDefs d) { return d.shopLoop != null ? d.shopLoop.pick : null; }

        /// <summary>Whether the defs carry picks and signatures.</summary>
        public static bool Active(GameDefs d)
        {
            var r = Rules(d);
            return BuildPaths.Active(d) && r != null && r.lockItems > 0;
        }

        /// <summary>The hero's chosen path def, or null.</summary>
        public static BuildPathDef PathOf(MatchState s, GameDefs d, HeroState h)
        {
            int k = BuildPaths.ChosenIndex(s, d, h);
            return k < 0 ? null : BuildPaths.Get(d, h.Def, k);
        }

        /// <summary>Items of the path k the hero owns.</summary>
        public static int OwnedOf(MatchState s, GameDefs d, HeroState h, int k)
        {
            var items = k < 0 ? null : BuildPaths.Items(s, d, h.Def, k);
            if (items == null) return 0;
            int n = 0;
            foreach (int it in items) if (StreamItems.On(d) ? StreamItems.Has(d, h, it) : h.Items.Contains(it)) n++;
            return n;
        }

        /// <summary>0 no signature, 1 the first mark (markItems path items owned), 2 full (the capstone owned).</summary>
        public static int Stage(MatchState s, GameDefs d, HeroState h)
        {
            if (h == null || !Active(d)) return 0;
            int k = BuildPaths.ChosenIndex(s, d, h);
            if (k < 0) return 0;
            if (StreamItems.On(d)) return StreamItems.Stage(d, h);
            var items = BuildPaths.Items(s, d, h.Def, k);
            if (items == null || items.Length == 0) return 0;
            if (h.Items.Contains(items[items.Length - 1])) return 2;
            return OwnedOf(s, d, h, k) >= Rules(d).markItems ? 1 : 0;
        }

        /// <summary>Whether the hero's path can no longer change (lockItems of it owned).</summary>
        public static bool Locked(MatchState s, GameDefs d, HeroState h)
        {
            if (h == null || !Active(d)) return false;
            int k = BuildPaths.ChosenIndex(s, d, h);
            return k >= 0 && OwnedOf(s, d, h, k) >= Rules(d).lockItems;
        }

        /// <summary>The item every path of the hero starts with (the first path's first item), or -1.</summary>
        public static int Starter(MatchState s, GameDefs d, HeroState h)
        {
            var items = h == null ? null : BuildPaths.Items(s, d, h.Def, 0);
            return items == null || items.Length == 0 ? -1 : items[0];
        }

        /// <summary>The path's capstone (its last item), or -1.</summary>
        public static int Capstone(MatchState s, GameDefs d, HeroState h, int k)
        {
            var items = k < 0 || h == null ? null : BuildPaths.Items(s, d, h.Def, k);
            return items == null || items.Length == 0 ? -1 : items[items.Length - 1];
        }

        /// <summary>The building def index of the path's home, or -1.</summary>
        public static int HomeDef(GameDefs d, BuildPathDef p)
        {
            return p == null || string.IsNullOrEmpty(p.home) ? -1 : DefIndex.Building(d, p.home);
        }

        /// <summary>Whether the town has a complete, standing copy of the building def.</summary>
        public static bool HasComplete(MatchState s, int player, int def)
        {
            if (def < 0) return false;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner == player && b.Def == def && b.Complete && b.Hp > 0) return true;
            }
            return false;
        }

        /// <summary>The home building the hero's capstone waits for (-1: none, or it stands).</summary>
        public static int MissingHome(MatchState s, GameDefs d, HeroState h)
        {
            if (h == null || !Active(d) || StreamItems.On(d)) return -1; // the core game's items need no workshop
            var p = PathOf(s, d, h);
            int home = HomeDef(d, p);
            return home < 0 || HasComplete(s, h.Owner, home) ? -1 : home;
        }

        /// <summary>Whether this item is the hero's capstone and its home building is missing (so it is not crafted).</summary>
        public static bool Blocks(MatchState s, GameDefs d, HeroState h, int item)
        {
            if (item < 0 || h == null || !Active(d)) return false;
            int k = BuildPaths.ChosenIndex(s, d, h);
            return k >= 0 && Capstone(s, d, h, k) == item && MissingHome(s, d, h) >= 0;
        }

        // ---------------- The signature's numbers ----------------

        static int Value(SignatureEffect e, int stage) { return stage >= 2 ? e.full : e.mark; }

        static int Pct(int v, int pct) { return (int)((long)v * (100 + pct) / 100); }

        /// <summary>The hero's signature at its stage now; null at stage 0 or with no ability.</summary>
        public static SigMods Mods(MatchState s, GameDefs d, HeroState h)
        {
            int stage = Stage(s, d, h);
            if (stage == 0 || d.heroes == null || h.Def < 0 || h.Def >= d.heroes.Count || d.heroes[h.Def].ability == null) return null;
            int k = BuildPaths.ChosenIndex(s, d, h);
            var sh = s.Shop;
            if (sh.Mods == null || sh.Mods.Length != s.Heroes.Length) sh.Mods = new SigMods[s.Heroes.Length];
            var m = sh.Mods[h.Index];
            if (m != null && m.Path == k && m.Stage == stage) return m;
            return sh.Mods[h.Index] = Build(d, d.heroes[h.Def].ability, BuildPaths.Get(d, h.Def, k), k, stage);
        }

        static SigMods Build(GameDefs d, AbilityDef a, BuildPathDef p, int k, int stage)
        {
            var m = new SigMods { Path = k, Stage = stage };
            var t = new AbilityDef
            {
                id = a.id, name = a.name, kind = a.kind, cooldownTicks = a.cooldownTicks, range = a.range, radius = a.radius,
                targets = a.targets, damage = a.damage, heal = a.heal, stunTicks = a.stunTicks, belowPercent = a.belowPercent,
                quietTicks = a.quietTicks, bondPercent = a.bondPercent, bondExtraTargets = a.bondExtraTargets, bondCap = a.bondCap,
                splashDamage = a.splashDamage,
            };
            m.Ability = t;
            var effects = p != null && p.signature != null ? p.signature.effects : null;
            if (effects == null) return m;
            foreach (var e in effects)
            {
                int v = Value(e, stage);
                switch (e.kind)
                {
                    case "Targets": t.targets += v; break;
                    case "Radius": t.radius = Pct(t.radius, v); break;
                    case "Range": t.range = Pct(t.range, v); break;
                    case "Damage": t.damage = Pct(t.damage, v); break;
                    case "Heal": t.heal = Pct(t.heal, v); break;
                    case "Splash": t.splashDamage = Pct(t.splashDamage, v); break;
                    case "Cooldown": t.cooldownTicks = Math.Max(1, (int)((long)t.cooldownTicks * (100 - Math.Min(90, v)) / 100)); break;
                    case "Stun": t.stunTicks += v; break;
                    case "FirstStun": m.FirstStun += v; break;
                    case "FirstHit": m.FirstHit += v; break;
                    case "HealOnHit": m.HealOnHit += v; break;
                    case "VsHeroes": m.VsHeroes += v; break;
                    case "VsBuildings": m.VsBuildings += v; break;
                    case "ExtraTarget": m.ExtraTarget += v; break;
                    case "ResetOnKill": m.ResetOnKill += v; break;
                    case "SelfBuff": case "AllyBuff": m.Buffs.Add(e); m.BuffValues.Add(v); break;
                }
            }
            return m;
        }

        /// <summary>The hero's ability as its signature has it now (the def's own when it has none).</summary>
        public static AbilityDef AbilityOf(MatchState s, GameDefs d, HeroState h)
        {
            if (h == null || d.heroes == null || h.Def < 0 || h.Def >= d.heroes.Count) return null;
            var m = Mods(s, d, h);
            return m != null ? m.Ability : d.heroes[h.Def].ability;
        }

        /// <summary>The kinds a signature effect may have (for validation and tests).</summary>
        public static readonly string[] Kinds =
        {
            "Targets", "Radius", "Range", "Damage", "Heal", "Splash", "Cooldown", "Stun", "FirstStun", "FirstHit", "HealOnHit",
            "VsHeroes", "VsBuildings", "ExtraTarget", "ResetOnKill", "SelfBuff", "AllyBuff",
        };

        // ---------------- Timed buffs ----------------

        static bool ParseStat(string stat, out BuffStat b) { return Enum.TryParse(stat, out b); }

        /// <summary>Gives the unit a timed buff; the same stat on the same unit keeps the higher percent and longer time.</summary>
        public static void AddBuff(MatchState s, int unitId, BuffStat stat, int percent, int ticks)
        {
            if (percent <= 0 || ticks <= 0 || s.Shop == null) return;
            var list = s.Shop.Buffs;
            for (int i = 0; i < list.Count; i++)
            {
                var b = list[i];
                if (b.UnitId != unitId || b.Stat != stat) continue;
                b.Percent = Math.Max(b.Percent, percent);
                b.Ticks = Math.Max(b.Ticks, ticks);
                list[i] = b;
                return;
            }
            list.Add(new PathBuff { UnitId = unitId, Stat = stat, Percent = percent, Ticks = ticks });
        }

        /// <summary>The unit's buff percent for the stat now (0 for none).</summary>
        public static int BuffPercent(MatchState s, int unitId, BuffStat stat)
        {
            var sh = s.Shop;
            if (sh == null || sh.Buffs.Count == 0) return 0;
            int best = 0;
            for (int i = 0; i < sh.Buffs.Count; i++)
            {
                var b = sh.Buffs[i];
                if (b.UnitId == unitId && b.Stat == stat && b.Percent > best) best = b.Percent;
            }
            return best;
        }

        /// <summary>Whether the unit has any path buff now (for the view).</summary>
        public static bool Buffed(MatchState s, int unitId, out BuffStat stat)
        {
            stat = BuffStat.Armor;
            var sh = s.Shop;
            if (sh == null) return false;
            for (int i = 0; i < sh.Buffs.Count; i++) if (sh.Buffs[i].UnitId == unitId) { stat = sh.Buffs[i].Stat; return true; }
            return false;
        }

        /// <summary>Damage after the unit's Damage buff.</summary>
        public static int BuffDamage(MatchState s, Unit u, int damage)
        {
            int pct = BuffPercent(s, u.Id, BuffStat.Damage);
            return pct <= 0 ? damage : Pct(damage, pct);
        }

        /// <summary>Damage queued on buffed units this tick, cut by their Armor buffs.</summary>
        public static void Soften(MatchState s, int[] damage)
        {
            if (s.Shop == null || s.Shop.Buffs.Count == 0) return;
            int n = Math.Min(s.Units.Count, damage.Length);
            for (int i = 0; i < n; i++)
            {
                if (damage[i] <= 0) continue;
                int pct = Math.Min(90, BuffPercent(s, s.Units[i].Id, BuffStat.Armor));
                if (pct > 0) damage[i] = (int)((long)damage[i] * (100 - pct) / 100);
            }
        }

        /// <summary>The unit's def with its Speed buff (a cached copy), or the def itself.</summary>
        public static UnitDef Faster(MatchState s, Unit u, UnitDef def)
        {
            if (def == null || s.Shop == null || s.Shop.Buffs.Count == 0) return def;
            int pct = BuffPercent(s, u.Id, BuffStat.Speed);
            return pct <= 0 ? def : AtSpeed(s, def, Pct(def.speed, pct));
        }

        /// <summary>A kept copy of the def at this speed.</summary>
        internal static UnitDef AtSpeed(MatchState s, UnitDef def, int speed)
        {
            var sh = s.Shop;
            if (sh.Fast == null) sh.Fast = new List<KeyValuePair<UnitDef, UnitDef>>();
            foreach (var kv in sh.Fast) if (ReferenceEquals(kv.Key, def) && kv.Value.speed == speed) return kv.Value;
            var copy = new UnitDef
            {
                id = def.id, name = def.name, hp = def.hp, damage = def.damage, range = def.range, cooldownTicks = def.cooldownTicks,
                speed = speed, splashRadius = def.splashRadius, costFood = def.costFood, costGold = def.costGold,
                targeting = def.targeting, preferredRow = def.preferredRow, traits = def.traits,
            };
            if (sh.Fast.Count > 256) sh.Fast.Clear();
            sh.Fast.Add(new KeyValuePair<UnitDef, UnitDef>(def, copy));
            return copy;
        }

        /// <summary>After a signature cast: the self and ally buffs.</summary>
        internal static void AfterCast(MatchState s, GameDefs d, HeroState h, Unit hu, SigMods m)
        {
            for (int k = 0; k < m.Buffs.Count; k++)
            {
                var e = m.Buffs[k];
                if (!ParseStat(e.stat, out var stat)) continue;
                int v = m.BuffValues[k];
                if (e.kind == "SelfBuff") { AddBuff(s, hu.Id, stat, v, e.ticks); continue; }
                long r = e.radius > 0 ? e.radius : m.Ability.radius;
                long r2 = r * r;
                int only = string.IsNullOrEmpty(e.unit) ? -2 : DefIndex.Unit(d, e.unit);
                for (int i = 0; i < s.Units.Count; i++)
                {
                    var u = s.Units[i];
                    if (u.Owner != hu.Owner || u.Hp <= 0 || Geo.DistSq(hu.Pos, u.Pos) > r2) continue;
                    if (only != -2 && (u.IsHero || u.Def != only)) continue;
                    AddBuff(s, u.Id, stat, v, e.ticks);
                }
            }
        }

        // ---------------- The pick ----------------

        /// <summary>Each step (from ShopSystem.Step): buffs count down, heroes without a path ask for one and pick for
        /// themselves after the wait, stages reached are noted.</summary>
        internal static void Step(MatchState s, GameDefs d)
        {
            var sh = s.Shop;
            for (int i = sh.Buffs.Count - 1; i >= 0; i--)
            {
                var b = sh.Buffs[i];
                b.Ticks--;
                if (b.Ticks <= 0 || !Alive(s, b.UnitId)) sh.Buffs.RemoveAt(i);
                else sh.Buffs[i] = b;
            }
            if (!Active(d)) return;
            var r = Rules(d);
            for (int p = 0; p < sh.Players.Length; p++)
            {
                var sp = sh.Players[p];
                Fit(sp, sp.Path.Length);
                for (int slot = 0; slot < sp.Path.Length; slot++)
                {
                    var h = Teams.At(s, p, slot);
                    if (h == null) continue;
                    if (BuildPaths.ChosenIndex(s, d, h) < 0)
                    {
                        if (Stream.On(s)) continue; // the core game: the squad picks once (StreamSquadPath)
                        int starter = Starter(s, d, h);
                        if (sp.AskedAt[slot] < 0 && (PaceSystem.On(s) ? PaceSystem.MayAsk(s, d, sp) : s.Tick >= r.askTicks + slot * r.askStaggerTicks || (starter >= 0 && h.Items.Contains(starter))))
                        {
                            sp.AskedAt[slot] = s.Tick;
                            sh.Add(new ShopEvent { Tick = s.Tick, Kind = ShopEventKind.PathAsked, Player = p, Hero = slot, Item = -1 });
                            MoraleSystem.PathSaid(s, d, h, false, -1);
                        }
                        if (sp.AskedAt[slot] >= 0 && s.Tick - sp.AskedAt[slot] >= r.timeoutTicks)
                        {
                            int k = BuildPaths.DefaultFor(s, d, h);
                            if (k >= 0) Choose(s, d, sp, h, k, 2);
                            MoraleSystem.PathSaid(s, d, h, true, k);
                        }
                        continue;
                    }
                    int stage = Stage(s, d, h);
                    if (stage <= sp.Stage[slot]) continue;
                    if (sp.MarkAt[slot] < 0) sp.MarkAt[slot] = s.Tick;
                    if (stage >= 2) sp.FullAt[slot] = s.Tick;
                    sp.Stage[slot] = stage;
                    sh.Add(new ShopEvent { Tick = s.Tick, Kind = stage >= 2 ? ShopEventKind.SignatureFull : ShopEventKind.SignatureMark, Player = p, Hero = slot, Item = -1, Count = BuildPaths.ChosenIndex(s, d, h) });
                }
            }
        }

        static bool Alive(MatchState s, int id)
        {
            for (int i = 0; i < s.Units.Count; i++) if (s.Units[i].Id == id) return s.Units[i].Hp > 0;
            return false;
        }

        /// <summary>The per-slot pick arrays follow the team (an old save or a test may lack them).</summary>
        internal static void Fit(ShopPlayer sp, int n)
        {
            if (sp.AskedAt == null || sp.AskedAt.Length != n) sp.AskedAt = Filled(n, -1);
            if (sp.PickedBy == null || sp.PickedBy.Length != n) sp.PickedBy = new int[n];
            if (sp.Stage == null || sp.Stage.Length != n) sp.Stage = new int[n];
            if (sp.MarkAt == null || sp.MarkAt.Length != n) sp.MarkAt = Filled(n, -1);
            if (sp.FullAt == null || sp.FullAt.Length != n) sp.FullAt = Filled(n, -1);
        }

        static int[] Filled(int n, int v) { var a = new int[n]; for (int i = 0; i < n; i++) a[i] = v; return a; }

        /// <summary>Puts the hero on path k (how: 1 by command, 2 by itself after the wait).</summary>
        internal static void Choose(MatchState s, GameDefs d, ShopPlayer sp, HeroState h, int k, int how)
        {
            Fit(sp, sp.Path.Length);
            sp.Path[h.Slot] = k;
            sp.PickedBy[h.Slot] = how;
            s.Shop.Add(new ShopEvent { Tick = s.Tick, Kind = ShopEventKind.PathPicked, Player = h.Owner, Hero = h.Slot, Item = -1, Count = k, Auto = how == 2 });
        }

        internal static void Checksum(MatchState s, ref Match.Fnv hash)
        {
            var sh = s.Shop;
            hash.Add(sh.Buffs.Count);
            foreach (var b in sh.Buffs) { hash.Add(b.UnitId); hash.Add((int)b.Stat); hash.Add(b.Percent); hash.Add(b.Ticks); }
            foreach (var p in sh.Players)
            {
                Sum(ref hash, p.AskedAt); Sum(ref hash, p.PickedBy); Sum(ref hash, p.Stage); Sum(ref hash, p.MarkAt); Sum(ref hash, p.FullAt);
            }
        }

        static void Sum(ref Match.Fnv hash, int[] a)
        {
            hash.Add(a == null ? -1 : a.Length);
            if (a != null) foreach (var x in a) hash.Add(x);
        }

        /// <summary>Faults in the paths' homes and signatures; each starts with "shopLoop.".</summary>
        public static void Validate(GameDefs d, List<string> errors)
        {
            if (!Active(d)) return;
            foreach (var p in d.shopLoop.paths)
            {
                if (!string.IsNullOrEmpty(p.home) && DefIndex.Building(d, p.home) < 0) errors.Add("shopLoop.paths '" + p.id + "' has unknown home '" + p.home + "'");
                if (p.signature == null || p.signature.effects == null) continue;
                foreach (var e in p.signature.effects)
                {
                    if (Array.IndexOf(Kinds, e.kind) < 0) errors.Add("shopLoop.paths '" + p.id + "' has unknown signature kind '" + e.kind + "'");
                    if ((e.kind == "SelfBuff" || e.kind == "AllyBuff") && !ParseStat(e.stat, out _)) errors.Add("shopLoop.paths '" + p.id + "' has unknown buff stat '" + e.stat + "'");
                }
            }
        }
    }
}
