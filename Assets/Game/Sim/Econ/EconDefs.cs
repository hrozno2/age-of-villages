using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// The economy catch-up round's numbers, read from the "econ" block of defs.json. Badlands only; a missing block
    /// turns the whole round off (see <see cref="EconSystem.Active"/>).
    /// </summary>
    [Serializable]
    public class EconRules
    {
        public EconDiscount discount;
        public EconStorage storage;
        public EconHelps helps;
        public EconLevels levels;
        public EconBot bot;
    }

    /// <summary>The catch-up discount on Hero Shop items for the side whose heroes are behind.</summary>
    [Serializable]
    public class EconDiscount
    {
        /// <summary>Ticks between looks at the gap; no discount before startTicks.</summary>
        public int checkTicks, startTicks;
        /// <summary>Average hero level behind the enemy's, in hundredths of a level, that opens step 1, 2, 3.</summary>
        public List<int> levelGap;
        /// <summary>Total item value (shop prices, whole gold) behind the enemy's that opens step 1, 2, 3.</summary>
        public List<int> valueGap;
        /// <summary>The discount of step 1, 2, 3 in percent.</summary>
        public List<int> percent;
        /// <summary>A step closes only once both gaps are this much below its opening gap (hysteresis).</summary>
        public int levelBack, valueBack;
    }

    /// <summary>Storage limits and point yields.</summary>
    [Serializable]
    public class EconStorage
    {
        /// <summary>Whole units of each resource the town can keep, by hall tier (1, 2, 3).</summary>
        public List<int> hall;
        /// <summary>What each complete Depot adds, by its level (1, 2, 3).</summary>
        public List<int> depot;
        /// <summary>Whole units (before output bonuses) a point of richness 100 gives a minute, shared by its camps: food, wood, gold.</summary>
        public List<int> pointPerMinute;
        /// <summary>How many ticks of a point's yield can pile up while nobody draws on it.</summary>
        public int pointBankTicks;
    }

    /// <summary>The small helps a rich town can buy for its heroes.</summary>
    [Serializable]
    public class EconHelps
    {
        /// <summary>Provisions: food per hero as it rides out of the build zone; regen percent of max hp a minute for provisionTicks; at most once per provisionCooldownTicks.</summary>
        public int provisionFood, provisionTicks, provisionRegenPercent, provisionCooldownTicks;
        /// <summary>The supply wagon heals the hero it reaches by this percent of its max hp.</summary>
        public int wagonHealPercent;
        /// <summary>Lane tower repair: wood per use, percent of max hp restored, ticks before the same tower can be repaired again.</summary>
        public int repairWood, repairPercent, repairCooldownTicks;
        /// <summary>The core game mends by itself: only with this much wood left after paying and no enemy within so many tiles.</summary>
        public int repairKeepWood, repairQuietTiles;
        /// <summary>Bounty posters: gold, how long, the extra percent on hero purse from kills and towers, cooldown after it ends.</summary>
        public int bountyGold, bountyTicks, bountyPercent, bountyCooldownTicks;
        /// <summary>Hired hands: food for hireTokens extra tokens of hireUnit on the board for hireTicks; cooldown after they leave.</summary>
        public int hireFood, hireTokens, hireTicks, hireCooldownTicks;
        public string hireUnit;
        /// <summary>Loss-feedback round, the feast: food per feast, how long it lasts, the wait from one feast to the next;
        /// while it lasts the side's heroes deal feastDamagePercent more damage and heal feastRegenPercentPerMinute of
        /// their max hp a minute; heroes dead when it starts have feastRespawnCutPercent of their wait cut.</summary>
        public int feastFood, feastTicks, feastCooldownTicks, feastDamagePercent, feastRegenPercentPerMinute, feastRespawnCutPercent;
    }

    /// <summary>What building levels give beyond health (index 0 is level 1).</summary>
    [Serializable]
    public class EconLevels
    {
        /// <summary>Saloon: its heal's wait in percent of heroSaloonHealCooldownTicks, and tiles added to its reach.</summary>
        public List<int> saloonCooldownPercent, saloonRadiusPlus;
        /// <summary>Market (the best one the town has): percent off buying and on top of selling.</summary>
        public List<int> marketPercent;
        /// <summary>Generator: tiles added to its power radius.</summary>
        public List<int> generatorRadiusPlus;
    }

    /// <summary>When the bot uses the round's helps.</summary>
    [Serializable]
    public class EconBot
    {
        public int provisionAboveFood, repairAboveWood, repairBelowHpPercent, bountyAboveGold, fromTicks, hireAboveFood, hireBelowTokens;
        /// <summary>Loss-feedback round: feasts with this much food or more while at least feastHeroes of its heroes are in a fight or grouping.</summary>
        public int feastAboveFood, feastHeroes;
    }
}
