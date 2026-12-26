using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    // The core game's fighting stats (docs/superpowers/specs/2026-12-24-moba-stats-design.md). Three parts are built side
    // by side on this file: the fight (StreamStats), the items' effects (StreamItemEffects) and the screens, which only read Of().

    public enum DamageKind : byte { Physical, Magic, True }

    /// <summary>What a hit is: an attack on its target (a tower's shot too), the splash round it, an ability, or the world (lava, trains, lightning).</summary>
    public enum HitFrom : byte { Attack, Splash, Ability, World }

    /// <summary>What one unit fights with right now: base, level and items together.</summary>
    public struct StatLine
    {
        public int Health, HealthRegen, Mana, ManaRegen, AttackDamage, AbilityPower, Armor, MagicResist;
        /// <summary>HealthRegen and ManaRegen: points back per minute in the field. AttackSpeed: percent more attacks than the base. MoveSpeed and Range: world units, as UnitDef has them.</summary>
        public int AttackSpeed, AbilityHaste, MoveSpeed, Range, ArmorPen, MagicPen, LifeStealPercent;
    }

    /// <summary>A hero's or a soldier's stats beside what its unit def holds (hp, damage, range, cooldownTicks, speed).</summary>
    [Serializable]
    public class StatDef
    {
        /// <summary>The hero's, the soldier kind's or the building's id.</summary>
        public string id;
        /// <summary>What its attacks and its ability deal: physical (or empty), magic, true.</summary>
        public string attack, ability;
        public int armor, armorPerLevel, magicResist, magicResistPerLevel;
        /// <summary>Heroes: the mana pool, what a level adds, mana back per minute, and what one ability costs.</summary>
        public int mana, manaPerLevel, manaRegen, abilityMana;
        /// <summary>What its second ability costs (see StreamHeroes).</summary>
        public int areaMana;
        /// <summary>The ability's damage or healing grows by these percents of the hero's bonus Attack Damage and of its Ability Power.</summary>
        public int adPercent, apPercent;
    }

    /// <summary>houseRules.stream.stats in defs.json.</summary>
    [Serializable]
    public class StatRules
    {
        public List<StatDef> heroes, units, buildings;
        /// <summary>A tower's shots at the same hero: percent more for each one in a row, up to this many percent more.</summary>
        public int towerRampPercent, towerRampMost;
        /// <summary>Home: percent of full health and of full mana back per second.</summary>
        public int homeHealthPercent, homeManaPercent;
        /// <summary>The hero turns to a well or home below this percent of its mana.</summary>
        public int seekManaPercent;
        [NonSerialized] internal Dictionary<string, StatDef> heroById, unitById, buildingById;
    }

    public static class StreamStats
    {
        public static StatRules Rules(GameDefs d) { return d.houseRules != null && d.houseRules.stream != null ? d.houseRules.stream.stats : null; }

        /// <summary>Whether this match fights with these stats: the core game, with the block in the defs.</summary>
        public static bool On(MatchState s, GameDefs d) { return Stream.On(s) && Rules(d) != null && Rules(d).heroes != null && Rules(d).heroes.Count > 0; }

        public static DamageKind Kind(string kind) { return kind == "magic" ? DamageKind.Magic : kind == "true" ? DamageKind.True : DamageKind.Physical; }

        /// <summary>Damage after a resist: damage x 100 / (100 + resist - penetration). A resist at or below 0 lets all of it through; a hit always does 1.</summary>
        public static int After(int damage, int resist, int penetration)
        {
            int left = resist - penetration;
            if (damage <= 0 || left <= 0) return damage;
            return Math.Max(1, (int)((long)damage * 100 / (100 + left)));
        }

        /// <summary>A wait after haste: ticks x 100 / (100 + haste).</summary>
        public static int Hasted(int ticks, int haste) { return haste <= 0 ? ticks : Math.Max(1, (int)((long)ticks * 100 / (100 + haste))); }

        // ---- What a unit has ----

        static readonly StatDef Plain = new StatDef();

        static StatDef Find(List<StatDef> list, ref Dictionary<string, StatDef> by, string id)
        {
            if (by == null)
            {
                by = new Dictionary<string, StatDef>();
                if (list != null) foreach (var x in list) by[x.id] = x;
            }
            return by.TryGetValue(id, out var def) ? def : Plain;
        }

        static StatDef HeroDef(GameDefs d, HeroState h) { return Find(Rules(d).heroes, ref Rules(d).heroById, d.heroes[h.Def].id); }

        /// <summary>The unit's own stats block; one with nothing in it for a kind the defs do not name.</summary>
        public static StatDef DefOf(MatchState s, GameDefs d, Unit u)
        {
            if (u.IsHero) return HeroDef(d, Teams.Of(s, u));
            if (u.Owner != Camps.Neutral && (u.Def < 0 || u.Def >= d.units.Count)) return Plain;
            return Find(Rules(d).units, ref Rules(d).unitById, u.Owner == Camps.Neutral ? Camps.DefOf(d, u).id : d.units[u.Def].id);
        }

        static readonly Func<ShopItemDef, int> ArmorOf = x => x.armor, MagicResistOf = x => x.magicResist, ArmorPenOf = x => x.armorPen, MagicPenOf = x => x.magicPen,
            PowerOf = x => x.abilityPower, HasteOf = x => x.abilityHaste + x.cooldownPercent, StealOf = x => x.lifeStealPercent, ManaOf = x => x.mana, ManaRegenOf = x => x.manaRegen;

        static int Resist(MatchState s, GameDefs d, Unit u, DamageKind kind)
        {
            if (kind == DamageKind.True || LaneSystem.DeathMarch(s, d)) return 0;
            bool magic = kind == DamageKind.Magic;
            var def = DefOf(s, d, u);
            int resist = magic ? def.magicResist : def.armor;
            if (!u.IsHero) return resist;
            var h = Teams.Of(s, u);
            return resist + (magic ? def.magicResistPerLevel : def.armorPerLevel) * (h.Level - 1) + ShopSystem.Sum(d, h, magic ? MagicResistOf : ArmorOf);
        }

        static int Penetration(MatchState s, GameDefs d, Unit by, DamageKind kind)
        {
            return by == null || !by.IsHero || kind == DamageKind.True ? 0 : ShopSystem.Sum(d, Teams.Of(s, by), kind == DamageKind.Magic ? MagicPenOf : ArmorPenOf);
        }

        public static int Haste(GameDefs d, HeroState h) { return ShopSystem.Sum(d, h, HasteOf); }

        /// <summary>The hero's mana pool, in whole points.</summary>
        public static int ManaMax(GameDefs d, HeroState h) { var def = HeroDef(d, h); return def.mana + def.manaPerLevel * (h.Level - 1) + ShopSystem.Sum(d, h, ManaOf); }

        /// <summary>Mana back per minute away from home.</summary>
        public static int ManaRegen(GameDefs d, HeroState h) { return HeroDef(d, h).manaRegen + ShopSystem.Sum(d, h, ManaRegenOf); }

        /// <summary>What the hero's ability costs, in whole points of mana.</summary>
        public static int AbilityMana(GameDefs d, HeroState h) { return HeroDef(d, h).abilityMana; }

        /// <summary>What its second ability costs.</summary>
        public static int AreaMana(GameDefs d, HeroState h) { return HeroDef(d, h).areaMana; }

        /// <summary>What the hero's items add to a hit or a healing of its abilities; 0 in the old game.</summary>
        public static int AbilityBonus(MatchState s, GameDefs d, HeroState h)
        {
            if (!On(s, d)) return 0;
            var def = HeroDef(d, h);
            return (int)(((long)ShopSystem.DamageBonus(d, h) * def.adPercent + (long)ShopSystem.Sum(d, h, PowerOf) * def.apPercent) / 100);
        }

        /// <summary>What the unit fights with now. The old game has only what its defs hold.</summary>
        public static StatLine Of(MatchState s, GameDefs d, Unit u)
        {
            var def = UnitStats.Of(s, d, u);
            var line = new StatLine { Health = u.MaxHp, AttackDamage = u.Damage, MoveSpeed = def.speed, Range = def.range };
            var h = u.IsHero ? Teams.Of(s, u) : null;
            if (h != null)
            {
                line.HealthRegen = (int)((long)u.MaxHp * (d.rules.heroRegenFieldPercentPerMinute + ShopSystem.RegenPercent(d, h)) / 100);
                line.AttackSpeed = ShopSystem.AttackSpeedPercent(d, h);
            }
            if (!On(s, d)) return line;
            line.Armor = Resist(s, d, u, DamageKind.Physical);
            line.MagicResist = Resist(s, d, u, DamageKind.Magic);
            if (h == null) return line;
            line.Mana = ManaMax(d, h);
            line.ManaRegen = ManaRegen(d, h);
            line.AbilityPower = ShopSystem.Sum(d, h, PowerOf);
            line.AbilityHaste = Haste(d, h);
            line.ArmorPen = Penetration(s, d, u, DamageKind.Physical);
            line.MagicPen = Penetration(s, d, u, DamageKind.Magic);
            line.LifeStealPercent = ShopSystem.Sum(d, h, StealOf);
            return line;
        }

        // ---- A hit ----

        /// <summary>Whether nobody can hurt this unit now, and it cannot act (an item's stasis). Shooters look elsewhere; what still hits it does nothing.</summary>
        public static bool Shut(MatchState s, GameDefs d, Unit u) { return u.IsHero && Stream.On(s) && StreamItemEffects.Untouchable(s, d, u); }

        // Attacks and abilities deal what their owner's line says, towers physical, the world true damage.
        static DamageKind KindOf(MatchState s, GameDefs d, Unit by, HitFrom from)
        {
            if (from == HitFrom.World) return DamageKind.True;
            if (by == null) return DamageKind.Physical;
            var def = DefOf(s, d, by);
            return Kind(from == HitFrom.Ability ? def.ability : def.attack);
        }

        /// <summary>
        /// Every hit on a unit in the core game goes through here and comes out as the health it takes: a spell shield, the
        /// attacker's buffs and on-hit effects, the resist less penetration, the target's buffs and items, and last life
        /// steal. By: null for a tower or the world. The old game: the damage as it is.
        /// </summary>
        public static int Hit(MatchState s, GameDefs d, Unit by, Unit target, int damage, HitFrom from)
        {
            if (damage <= 0 || !On(s, d)) return damage;
            if (Shut(s, d, target) || (from == HitFrom.World && StreamLate.Flies(s, d, target))) return 0; // trains, floods and lava stay on the ground
            if (from == HitFrom.Ability && StreamItemEffects.Blocks(s, d, by, target)) return 0;
            if (by != null) damage = StreamSpoils.Damage(s, d, by, damage);
            if (from == HitFrom.Attack && by != null) damage = StreamItemEffects.OnAttack(s, d, by, target, damage);
            var kind = KindOf(s, d, by, from);
            damage = Taken(s, d, by, target, damage, kind);
            if (from == HitFrom.Attack && by != null && by.IsHero)
                Heal(s, d, by, (int)((long)Math.Min(damage, target.Hp) * ShopSystem.Sum(d, Teams.Of(s, by), StealOf) / 100));
            return damage;
        }

        /// <summary>The second half of a hit, and all of one an item deals by itself: the resist less penetration, then the target's buffs and items.</summary>
        internal static int Taken(MatchState s, GameDefs d, Unit by, Unit target, int damage, DamageKind kind)
        {
            target.LastHit = kind;
            if (LaneSystem.DeathMarch(s, d)) damage = Marched(s, d, damage);
            else damage = StreamSpoils.Taken(s, d, target, After(damage, Resist(s, d, target, kind), Penetration(s, d, by, kind)));
            return StreamItemEffects.OnDamaged(s, d, by, target, damage, kind);
        }

        static int Marched(MatchState s, GameDefs d, int damage) { return (int)System.Math.Min(int.MaxValue / 4, (long)damage * LaneSystem.DeathMarchPercent(s, d) / 100); }

        /// <summary>The same for a building: the attacker's buffs, and the building's resist less penetration.</summary>
        public static int HitBuilding(MatchState s, GameDefs d, Unit by, Building b, int damage, HitFrom from)
        {
            if (damage <= 0 || !On(s, d)) return damage;
            if (by != null) damage = StreamSpoils.Damage(s, d, by, damage);
            if (LaneSystem.DeathMarch(s, d)) return Marched(s, d, damage);
            var kind = KindOf(s, d, by, from);
            var def = Find(Rules(d).buildings, ref Rules(d).buildingById, d.buildings[b.Def].id);
            return After(damage, kind == DamageKind.Magic ? def.magicResist : def.armor, Penetration(s, d, by, kind));
        }

        /// <summary>Every healing of a unit goes through here: less what cuts it, up to full health.</summary>
        public static void Heal(MatchState s, GameDefs d, Unit u, int heal)
        {
            if (heal > 0 && Stream.On(s)) heal = StreamItemEffects.OnHeal(s, d, u, heal);
            u.Hp = (int)Math.Min(u.MaxHp, (long)u.Hp + heal);
        }

        /// <summary>A tower's shot: harder for each one before it at the same hero, up to towerRampMost percent; another target starts over.</summary>
        public static int TowerShot(MatchState s, GameDefs d, Building tower, Unit target, int damage)
        {
            if (!On(s, d)) return damage;
            int hero = target.IsHero ? target.Id : 0;
            if (tower.RampUnit != hero) { tower.RampUnit = hero; tower.RampShots = 0; }
            if (hero == 0) return damage;
            int more = Math.Min(Rules(d).towerRampMost, Rules(d).towerRampPercent * tower.RampShots++);
            return (int)((long)damage * (100 + more) / 100);
        }

        // ---- Mana and home ----

        /// <summary>
        /// Whether the hero goes home for mana: below seekManaPercent with nobody to fight, and then until it has
        /// heroReadyPercent again, so it does not turn round half way. Enemies in its town come first.
        /// </summary>
        public static bool Dry(MatchState s, GameDefs d, HeroState h, Unit hero)
        {
            var g = SupportSystem.Of(s, h);
            if (g == null || !On(s, d)) return false;
            long mana = g.Grit * 100L, max = SupportSystem.GritMax(s, d, h);
            bool back = h.Mode == HeroMode.Retreat || h.Mode == HeroMode.Recall || h.Mode == HeroMode.Heal;
            if (back ? mana >= max * d.rules.heroReadyPercent : mana >= max * Rules(d).seekManaPercent || hero.TargetEntityId != 0) return false;
            return !(Defence.InZone(s, d, h.Owner, hero.Pos) && Defence.EnemyInZone(s, d, h.Owner, out _));
        }

        /// <summary>Full mana to begin with (the support round starts before the match knows its rules).</summary>
        internal static void Init(MatchState s, GameDefs d)
        {
            if (On(s, d)) foreach (var h in s.Heroes) SupportSystem.Of(s, h).Grit = ManaMax(d, h) * 1000;
        }

        /// <summary>Every tick: heroes on their own plaza fill up quickly, health only while nobody hits them.</summary>
        internal static void Step(MatchState s, GameDefs d)
        {
            if (!On(s, d)) return;
            var r = Rules(d);
            foreach (var h in s.Heroes)
            {
                var u = HeroSystem.HeroUnit(s, h);
                if (u == null || !HeroRoute.OnPlaza(s, d, h.Owner, u.Pos)) continue;
                var g = SupportSystem.Of(s, h);
                int max = SupportSystem.GritMax(s, d, h);
                if (g != null) g.Grit = (int)Math.Min(max, g.Grit + (long)max * r.homeManaPercent / 1000);
                var t = TeamSystem.Of(s, h);
                if (u.Hp < u.MaxHp && (t == null || t.PlazaPause <= 0)) Heal(s, d, u, (int)((long)u.MaxHp * r.homeHealthPercent / 1000));
            }
        }

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            foreach (var b in s.Buildings) { h.Add(b.RampUnit); h.Add(b.RampShots); }
        }

        internal static void Validate(GameDefs d, List<string> errors)
        {
            const string who = "houseRules.stream.stats";
            var r = Rules(d);
            if (r == null || r.heroes == null || r.heroes.Count == 0) return;
            foreach (var h in d.heroes)
            {
                var x = r.heroes.Find(y => y.id == h.id);
                if (x == null || x.mana < 1 || x.abilityMana < 1 || x.abilityMana > x.mana) errors.Add(who + ".heroes: '" + h.id + "' needs mana, and an abilityMana it can pay");
            }
            Lines(r.heroes, who + ".heroes", errors); Lines(r.units, who + ".units", errors); Lines(r.buildings, who + ".buildings", errors);
            if (r.towerRampPercent < 0 || r.towerRampMost < 0 || r.homeHealthPercent < 0 || r.homeManaPercent < 1 || r.seekManaPercent < 0 || r.seekManaPercent >= d.rules.heroReadyPercent)
                errors.Add(who + ": the ramp and home percents must be 0 or more, homeManaPercent at least 1, seekManaPercent below rules.heroReadyPercent");
        }

        static void Lines(List<StatDef> list, string who, List<string> errors)
        {
            if (list == null) return;
            foreach (var x in list)
            {
                if (string.IsNullOrEmpty(x.id) || list.FindAll(y => y.id == x.id).Count > 1) errors.Add(who + ": every line needs an id of its own ('" + x.id + "')");
                foreach (var kind in new[] { x.attack, x.ability })
                    if (!string.IsNullOrEmpty(kind) && kind != "physical" && kind != "magic" && kind != "true") errors.Add(who + " '" + x.id + "': '" + kind + "' is no kind of damage (physical, magic, true)");
            }
        }
    }
}
