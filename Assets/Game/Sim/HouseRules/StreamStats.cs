using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    // The core game's fighting stats (docs/superpowers/specs/2026-12-24-moba-stats-design.md). Three parts are built side
    // by side on this file: the fight (StreamStats), the items' effects (StreamItemEffects) and the screens, which only read Of().

    public enum DamageKind : byte { Physical, Magic, True }

    /// <summary>What one unit fights with right now: base, level and items together.</summary>
    public struct StatLine
    {
        public int Health, HealthRegen, Mana, ManaRegen, AttackDamage, AbilityPower, Armor, MagicResist;
        /// <summary>AttackSpeed: percent more attacks than the base. MoveSpeed and Range: world units, as UnitDef has them.</summary>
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
    }

    public static class StreamStats
    {
        public static StatRules Rules(GameDefs d) { return d.houseRules != null && d.houseRules.stream != null ? d.houseRules.stream.stats : null; }

        /// <summary>Whether this match fights with these stats: the core game, with the block in the defs.</summary>
        public static bool On(MatchState s, GameDefs d) { return Stream.On(s) && Rules(d) != null && Rules(d).heroes != null; }

        /// <summary>What this unit fights with now. Plain stand-in for the screens: its base only (the fight's own version adds levels and items).</summary>
        public static StatLine Of(MatchState s, GameDefs d, Unit u)
        {
            var def = UnitStats.Of(s, d, u);
            return new StatLine { Health = u.MaxHp, AttackDamage = u.Damage, MoveSpeed = def.speed, Range = def.range };
        }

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
    }
}
