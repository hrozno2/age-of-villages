using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>The levels of the computer opponent (defs.json "qa"): how it plays, never what its numbers are.</summary>
    [Serializable]
    public class QaRules
    {
        public List<BotLevelDef> levels;
    }

    /// <summary>
    /// One level: how many orders a minute its hand gives, how it attacks, and how far its town goes. It never gets a price,
    /// an income or a soldier of its own. With every number 0 it is the plain computer, which does everything it can.
    /// </summary>
    [Serializable]
    public class BotLevelDef
    {
        public string id;
        /// <summary>Orders a minute, the most important first (see BotHands); 0: as many as it likes.</summary>
        public int orders;
        /// <summary>How long an attack lasts before it answers; 0: at once.</summary>
        public int answerTicks;
        /// <summary>Its first big attack, the time from one to the next (0: as the match says), and how many of its soldier buildings go: one in so many (0: all).</summary>
        public int attackFromTick, attackEveryTicks, attackShare;
        /// <summary>The tick from which it may have one, two, three and so on soldier buildings, and never more than the list is long; empty: as it likes.</summary>
        public List<int> soldierTicks;
        /// <summary>The highest Town Hall level, level of anything else and tier of shop item it buys; 0: all.</summary>
        public int topHall, topLevel, topItem;

        /// <summary>Whether it may still buy this level (1: as built), where top is one of the three above.</summary>
        internal static bool Buys(int top, int level) { return top == 0 || level <= top; }
    }

    /// <summary>The level ids the game knows, and lookups. The ids stand in saves and settings: Tutorial, Tenderfoot, Regular and Hardcase.</summary>
    public static class BotLevels
    {
        public const string NewPlayer = "newplayer", Easy = "easy", Normal = "normal", Hard = "hard";
        static readonly BotLevelDef Plain = new BotLevelDef { id = Hard };

        /// <summary>The level by id; for null or an id the game does not know, the plain computer.</summary>
        public static BotLevelDef Get(GameDefs d, string id)
        {
            if (d.qa != null && d.qa.levels != null) foreach (var l in d.qa.levels) if (l.id == id) return l;
            return Plain;
        }

        /// <summary>Faults in "qa": a level that is missing would play as the plain computer, and nobody would notice.</summary>
        public static void Validate(GameDefs d, List<string> errors)
        {
            if (d.qa == null || d.qa.levels == null) return;
            foreach (var id in new[] { NewPlayer, Easy, Normal, Hard }) if (!d.qa.levels.Exists(l => l.id == id)) errors.Add("qa.levels needs a '" + id + "' entry");
            foreach (var l in d.qa.levels)
                if (l.orders < 0 || l.orders > 600 || l.answerTicks < 0 || l.attackFromTick < 0 || l.attackEveryTicks < 0 || l.attackShare < 0 || l.topHall < 0 || l.topLevel < 0 || l.topItem < 0)
                    errors.Add("qa.levels '" + l.id + "': no number may be negative, and at most 600 orders a minute");
        }

        /// <summary>Whether this def is a soldier building (it unlocks a unit).</summary>
        public static bool IsSoldierBuilding(GameDefs d, int def)
        {
            return def >= 0 && def < d.buildings.Count && !string.IsNullOrEmpty(d.buildings[def].unlocksUnit);
        }
    }
}
