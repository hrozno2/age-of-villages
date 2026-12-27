using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>The levels of the computer opponent (defs.json "qa").</summary>
    [Serializable]
    public class QaRules
    {
        public List<BotLevelDef> levels;
    }

    /// <summary>One level of the core game's computer opponent. With every number 0 it is the plain bot, the level "normal".</summary>
    [Serializable]
    public class BotLevelDef
    {
        public string id;
        /// <summary>Its n-th soldier building comes no sooner than n times this many ticks.</summary>
        public int soldierEvery;
        /// <summary>Its n-th House comes no sooner than n times this many ticks.</summary>
        public int houseEvery;
        /// <summary>It looks up from its building only once every this many ticks: levels, upgrades, where its soldiers walk, when it sends them all. 0: every time it thinks, as only a machine could.</summary>
        public int decideEvery;
    }

    /// <summary>The level ids the game knows, and lookups.</summary>
    public static class BotLevels
    {
        public const string Easy = "easy", Normal = "normal", Hard = "hard", NewPlayer = "newplayer";

        /// <summary>The level by id, or null (plays as the plain bot) for null, "normal" with no entry, or an unknown id.</summary>
        public static BotLevelDef Get(GameDefs d, string id)
        {
            if (string.IsNullOrEmpty(id) || d == null || d.qa == null || d.qa.levels == null) return null;
            foreach (var l in d.qa.levels) if (l != null && l.id == id) return l;
            return null;
        }

        /// <summary>Faults in the "qa" block: a level that is missing would play as the plain bot, and nobody would notice.</summary>
        public static void Validate(GameDefs d, List<string> errors)
        {
            if (d.qa == null || d.qa.levels == null) return;
            foreach (var id in new[] { Easy, Normal, Hard, NewPlayer }) if (Get(d, id) == null) errors.Add("qa.levels needs a '" + id + "' entry");
            foreach (var l in d.qa.levels) if (l.soldierEvery < 0 || l.houseEvery < 0 || l.decideEvery < 0 || l.decideEvery % 10 != 0) errors.Add("qa.levels '" + l.id + "': no setting may be negative, and decideEvery goes in tens");
        }

        /// <summary>Whether this def is a soldier building (it unlocks a unit).</summary>
        public static bool IsSoldierBuilding(GameDefs d, int def)
        {
            return def >= 0 && def < d.buildings.Count && !string.IsNullOrEmpty(d.buildings[def].unlocksUnit);
        }
    }
}
