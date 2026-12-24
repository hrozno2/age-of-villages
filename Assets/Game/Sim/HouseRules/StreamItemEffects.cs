using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    public enum ItemMarkKind : byte { AntiHeal, Slow, Stasis, Shield, Wait }

    /// <summary>Something an item put on a unit for a while. Value: the percent cut or slowed, the shield's points left, or the item that waits.</summary>
    public sealed class ItemMark
    {
        public int Unit, Value, Ticks;
        public ItemMarkKind Kind;
    }

    /// <summary>A hit an item deals of itself; it lands at the next tick's start, so the order of the units decides nothing.</summary>
    public sealed class ItemHit
    {
        public int By, Target, Damage;
        public DamageKind Kind;
    }

    /// <summary>
    /// What finished items do beyond their stats (ShopItemDef.effect), at most one each. The fight calls these at fixed
    /// moments; each does nothing until an item with that effect is carried. Heroes play themselves, so each goes off by itself:
    ///   burst        an ability hits: amount + percent of Ability Power, magic, to the target and everyone within radius
    ///   spellshield  an enemy ability would hit: it does not
    ///   stasis       a hit would leave less than below percent of health: untouchable, and still, for effectTicks
    ///   shield       the same moment: a shield of percent of full health for effectTicks
    ///   (these four then wait waitTicks)
    ///   maxhealth    attacks add percent of the target's full health, at most amount
    ///   onhit        attacks add amount + percent of Ability Power, magic
    ///   splash       attacks do percent of their damage to everyone within radius of the target
    ///   slow         attacks slow by percent for effectTicks
    ///   antiheal     whoever the hero hurts gets percent less healing for effectTicks
    ///   reflect      attackers take amount + percent of their hit, magic
    /// </summary>
    public static class StreamItemEffects
    {
        public static readonly string[] All = { "burst", "spellshield", "stasis", "shield", "maxhealth", "onhit", "splash", "slow", "antiheal", "reflect" };

        /// <summary>The item with this effect that the unit carries, or null.</summary>
        static ShopItemDef Carried(MatchState s, GameDefs d, Unit u, string effect)
        {
            if (u == null || !u.IsHero || !StreamItems.On(d)) return null;
            foreach (int x in Teams.Of(s, u).Items) if (d.shop.items[x].effect == effect) return d.shop.items[x];
            return null;
        }

        /// <summary>The same, if it is not waiting; it goes off now and starts its wait.</summary>
        static ShopItemDef Fire(MatchState s, GameDefs d, Unit u, string effect)
        {
            var it = Carried(s, d, u, effect);
            if (it == null) return null;
            int item = d.shop.items.IndexOf(it);
            if (s.HouseRules.ItemMarks.Exists(m => m.Unit == u.Id && m.Kind == ItemMarkKind.Wait && m.Value == item)) return null;
            s.HouseRules.ItemMarks.Add(new ItemMark { Unit = u.Id, Kind = ItemMarkKind.Wait, Value = item, Ticks = it.waitTicks });
            s.HouseRules.Add(new HouseRuleEvent { Tick = s.Tick, Kind = HouseRuleEventKind.ItemFired, Player = u.Owner, Hero = u.HeroIndex, Gold = item, At = u.Pos });
            return it;
        }

        /// <summary>The unit's mark of this kind, or null (also for the view: Stasis, Shield, Slow, AntiHeal).</summary>
        public static ItemMark Marked(MatchState s, Unit u, ItemMarkKind kind)
        {
            foreach (var m in s.HouseRules.ItemMarks) if (m.Unit == u.Id && m.Kind == kind) return m;
            return null;
        }

        internal static void Mark(MatchState s, Unit u, ItemMarkKind kind, int value, int ticks)
        {
            var m = Marked(s, u, kind);
            if (m == null) s.HouseRules.ItemMarks.Add(m = new ItemMark { Unit = u.Id, Kind = kind });
            m.Value = Math.Max(m.Value, value);
            m.Ticks = Math.Max(m.Ticks, ticks);
        }

        static void Hit(MatchState s, Unit by, Unit target, int damage, DamageKind kind)
        {
            if (damage > 0) s.HouseRules.ItemHits.Add(new ItemHit { By = by.Id, Target = target.Id, Damage = damage, Kind = kind });
        }

        // The same hit on every enemy near the target, but not on the target; monsters only when a monster was hit.
        static void HitAround(MatchState s, Unit by, Unit target, int radius, int damage, DamageKind kind)
        {
            foreach (var e in s.Units)
                if (e != target && e.Hp > 0 && Sides.Hostile(s, e.Owner, by.Owner) && (e.Owner != Camps.Neutral || target.Owner == Camps.Neutral)
                    && Geo.DistSq(e.Pos, target.Pos) <= (long)radius * radius) Hit(s, by, e, damage, kind);
        }

        // amount + percent of the hero's Ability Power.
        static int Magic(MatchState s, GameDefs d, Unit u, ShopItemDef it) { return it.amount + ShopSystem.Sum(d, Teams.Of(s, u), x => x.abilityPower) * it.percent / 100; }

        /// <summary>An attack lands on a unit, before resists: returns the damage it does (on-hit extras, first strikes).</summary>
        public static int OnAttack(MatchState s, GameDefs d, Unit by, Unit target, int damage)
        {
            if (by == null) return damage;
            var it = Carried(s, d, target, "reflect");
            if (it != null) Hit(s, target, by, it.amount + damage * it.percent / 100, DamageKind.Magic);
            it = Carried(s, d, by, "onhit");
            if (it != null) Hit(s, by, target, Magic(s, d, by, it), DamageKind.Magic);
            it = Carried(s, d, by, "splash");
            if (it != null) HitAround(s, by, target, it.radius, damage * it.percent / 100, DamageKind.Physical);
            it = Carried(s, d, by, "slow");
            if (it != null) Mark(s, target, ItemMarkKind.Slow, it.percent, it.effectTicks);
            it = Carried(s, d, by, "maxhealth");
            return it == null ? damage : damage + Math.Min(it.amount, target.MaxHp * it.percent / 100);
        }

        /// <summary>An ability is about to hit this unit: true when a spell shield eats it.</summary>
        public static bool Blocks(MatchState s, GameDefs d, Unit by, Unit target)
        {
            if (by == null || !Sides.Hostile(s, by.Owner, target.Owner)) return false;
            if (Fire(s, d, target, "spellshield") != null) return true;
            var it = Fire(s, d, by, "burst");
            if (it == null) return false;
            Hit(s, by, target, Magic(s, d, by, it), DamageKind.Magic);
            HitAround(s, by, target, it.radius, Magic(s, d, by, it), DamageKind.Magic);
            return false;
        }

        /// <summary>Damage after resists is about to come off a unit (by may be null: a tower, weather): returns what still lands (reflects, shields when low, untouchable).</summary>
        public static int OnDamaged(MatchState s, GameDefs d, Unit by, Unit target, int damage, DamageKind kind)
        {
            if (damage <= 0 || !StreamItems.On(d)) return damage;
            if (Untouchable(s, d, target)) return 0;
            var it = Carried(s, d, by, "antiheal");
            if (it != null) Mark(s, target, ItemMarkKind.AntiHeal, it.percent, it.effectTicks);
            if (!target.IsHero) return damage;
            if (kind != DamageKind.True) s.HouseRules.HeroHurt[target.Owner * 2 + (int)kind] += damage; // what the heroes buy against

            if (Low(target, damage, Carried(s, d, target, "shield")) && (it = Fire(s, d, target, "shield")) != null)
                Mark(s, target, ItemMarkKind.Shield, (int)((long)target.MaxHp * it.percent / 100), it.effectTicks);
            var shield = Marked(s, target, ItemMarkKind.Shield);
            if (shield != null)
            {
                int eaten = Math.Min(shield.Value, damage);
                shield.Value -= eaten;
                damage -= eaten;
            }
            if (!Low(target, damage, Carried(s, d, target, "stasis")) || (it = Fire(s, d, target, "stasis")) == null) return damage;
            Mark(s, target, ItemMarkKind.Stasis, 0, it.effectTicks);
            target.StunTicks = Math.Max(target.StunTicks, it.effectTicks);
            return 0;
        }

        // Whether this damage would leave the unit with less than the item's below percent of its health.
        static bool Low(Unit u, int damage, ShopItemDef it) { return it != null && (long)(u.Hp - damage) * 100 < (long)u.MaxHp * it.below; }

        /// <summary>Healing about to reach a unit: returns what is left of it (anti-heal).</summary>
        public static int OnHeal(MatchState s, GameDefs d, Unit target, int heal)
        {
            var cut = Marked(s, target, ItemMarkKind.AntiHeal);
            return cut == null ? heal : heal * (100 - cut.Value) / 100;
        }

        /// <summary>True while nobody can target or hurt this unit (stasis); it cannot act either.</summary>
        public static bool Untouchable(MatchState s, GameDefs d, Unit u) { return u.IsHero && Marked(s, u, ItemMarkKind.Stasis) != null; }

        /// <summary>The unit's def with its speed lowered by a slow (a kept copy), or the def itself.</summary>
        internal static UnitDef Slowed(MatchState s, Unit u, UnitDef def)
        {
            var slow = Marked(s, u, ItemMarkKind.Slow);
            return slow == null ? def : Signatures.AtSpeed(s, def, def.speed * (100 - slow.Value) / 100);
        }

        /// <summary>Every tick: marks run out, and the hits items dealt since the last tick land.</summary>
        public static void Step(MatchState s, GameDefs d)
        {
            var st = s.HouseRules;
            st.ItemMarks.RemoveAll(m => --m.Ticks <= 0);
            foreach (var k in st.ItemHits)
            {
                var by = s.Units.Find(u => u.Id == k.By);
                var target = s.Units.Find(u => u.Id == k.Target);
                if (target == null || target.Hp <= 0) continue;
                target.Hp -= OnDamaged(s, d, by, target, StreamStats.After(k.Damage, Resist(s, d, target, k.Kind), Penetration(s, d, by, k.Kind)), k.Kind);
                if (by != null) KillCredit.NoteHit(s, by, target);
            }
            st.ItemHits.Clear();
        }

        static int Penetration(MatchState s, GameDefs d, Unit by, DamageKind kind)
        {
            if (by == null || !by.IsHero) return 0;
            return kind == DamageKind.Magic ? ShopSystem.Sum(d, Teams.Of(s, by), x => x.magicPen) : ShopSystem.Sum(d, Teams.Of(s, by), x => x.armorPen);
        }

        // The resist of the hero's items. The unit's own joins it once the fight's stat line is in (StreamStats.Of).
        static int Resist(MatchState s, GameDefs d, Unit u, DamageKind kind)
        {
            if (!u.IsHero) return 0;
            return kind == DamageKind.Magic ? ShopSystem.Sum(d, Teams.Of(s, u), x => x.magicResist) : ShopSystem.Sum(d, Teams.Of(s, u), x => x.armor);
        }

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            var st = s.HouseRules;
            foreach (int x in st.HeroHurt) h.Add(x);
            h.Add(st.ItemMarks.Count);
            foreach (var m in st.ItemMarks) { h.Add(m.Unit); h.Add((int)m.Kind); h.Add(m.Value); h.Add(m.Ticks); }
            h.Add(st.ItemHits.Count);
            foreach (var k in st.ItemHits) { h.Add(k.By); h.Add(k.Target); h.Add(k.Damage); h.Add((int)k.Kind); }
        }
    }
}
