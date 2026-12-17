using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    // Factions round: the four factions' numbers, read from Resources/factions.json (its own file; see FactionsLoader in
    // the view and FactionDefs.Load in the tests). Plain data for JsonUtility: public fields only, no dictionaries.
    // Every percent here is a change (0 = as today, -25 = a quarter less, 40 = forty percent more), so a field the file
    // leaves out changes nothing.

    /// <summary>The whole file: the factions, in the order the picker shows them.</summary>
    [Serializable]
    public class FactionRules
    {
        public List<FactionDef> factions;
    }

    /// <summary>A change to one building (or, as <see cref="FactionDef.allBuildings"/>, to every building).</summary>
    [Serializable]
    public class BuildingMod
    {
        /// <summary>The building id; unused for allBuildings.</summary>
        public string id;
        /// <summary>Percent changes: wood and gold cost, build time (only faster, at most -90), max health, tower damage.</summary>
        public int cost, buildTime, hp, strength;
    }

    /// <summary>A change to one wave unit (or, as <see cref="FactionDef.allUnits"/>, to every wave unit).</summary>
    [Serializable]
    public class UnitMod
    {
        public string id;
        /// <summary>Percent changes: food and gold cost, speed, health, damage.</summary>
        public int cost, speed, hp, damage;
    }

    /// <summary>What the bot does differently with this faction.</summary>
    [Serializable]
    public class FactionBot
    {
        /// <summary>From this tick it puts down the faction's unique building (up to uniqueCount), ahead of its order.</summary>
        public int uniqueFromTick, uniqueCount;
        /// <summary>From extraFromTick it keeps at least as many of each listed building as the list names (a building
        /// listed twice: two), placed ahead of its order once the opening is done.</summary>
        public int extraFromTick;
        public List<string> extra;
        /// <summary>Wood and gold the bot keeps in stock when it places a faction building.</summary>
        public int reserveWood, reserveGold;
    }

    [Serializable]
    public class FactionDef
    {
        public string id, name, blurb;
        /// <summary>The faction's colour pair (hex) and its banner mark's name, for the view.</summary>
        public string colour, colourDark, mark;

        // ---- Builder bonus ----
        public BuildingMod allBuildings;
        public List<BuildingMod> buildings;
        public UnitMod allUnits;
        public List<UnitMod> units;
        /// <summary>The faction's changed wave unit (its entry in <see cref="units"/> carries the change).</summary>
        public string changedUnit, changedUnitName;
        /// <summary>Percent change to the town's growth (people).</summary>
        public int growthPercent;
        /// <summary>Percent of each Town Wall level's price paid back when it is bought.</summary>
        public int wallRefundPercent;
        /// <summary>Milli-tiles further from a drop-off at which its haulers hand their load over (gathering from further away).</summary>
        public int gatherReach;
        /// <summary>Percent more a hauler carries; percent more health on the supply wagon.</summary>
        public int carryPercent, wagonHpPercent;
        /// <summary>Scrap: anything (either side's) destroyed within scrapRadius tiles of this town's hall pays the town
        /// scrapUnitGold gold a unit and scrapBuildingPercent of a building's wood and gold cost, in gold.</summary>
        public int scrapRadius, scrapUnitGold, scrapBuildingPercent;

        // ---- Unique building ----
        /// <summary>The faction's own building; added to the defs' buildings when a match with factions is made.</summary>
        public BuildingDef unique;
        /// <summary>What it does: Courthouse, Reliquary, Waystation or BoilerHouse (see <see cref="FactionSystem"/>).</summary>
        public string uniqueEffect, uniqueText;
        /// <summary>The effect's numbers; which ones it reads is in uniqueText and in FactionSystem.</summary>
        public int uniqueRadius, uniquePercent, uniqueTicks, uniqueGold, uniquePurse;

        // ---- Passive ----
        /// <summary>The faction passive: PosseLaw, SalvageBlessing, HitAndRun or CompanyScrip.</summary>
        public string passive, passiveName, passiveText;
        public int passivePercent, passiveTicks, passivePurse, passiveRadius;

        // ---- Favoured heroes ----
        public List<string> favoured;
        /// <summary>Percent more xp a favoured hero earns; whole gold put in its purse at the start.</summary>
        public int favouredXpPercent, favouredPurse;

        public FactionBot bot;
    }

    /// <summary>The unique buildings' effects, by <see cref="FactionDef.uniqueEffect"/>, and the passives.</summary>
    public enum FactionEffect : byte { None, Courthouse, Reliquary, Waystation, BoilerHouse }

    public enum FactionPassive : byte { None, PosseLaw, SalvageBlessing, HitAndRun, CompanyScrip }

    /// <summary>Lookups and checks over the faction rules.</summary>
    public static class FactionDefs
    {
        /// <summary>The ids fixed by the roadmap.</summary>
        public const string Compact = "compact", Saints = "saints", Kin = "kin", Dominion = "dominion";

        /// <summary>Index of the faction with this id in the rules, or -1 (null or empty id, unknown id, no rules).</summary>
        public static int Index(FactionRules r, string id)
        {
            if (r == null || r.factions == null || string.IsNullOrEmpty(id)) return -1;
            for (int i = 0; i < r.factions.Count; i++)
                if (r.factions[i] != null && r.factions[i].id == id) return i;
            return -1;
        }

        public static FactionEffect Effect(FactionDef f)
        {
            if (f == null || string.IsNullOrEmpty(f.uniqueEffect)) return FactionEffect.None;
            return Enum.TryParse(f.uniqueEffect, out FactionEffect e) ? e : FactionEffect.None;
        }

        public static FactionPassive Passive(FactionDef f)
        {
            if (f == null || string.IsNullOrEmpty(f.passive)) return FactionPassive.None;
            return Enum.TryParse(f.passive, out FactionPassive p) ? p : FactionPassive.None;
        }

        /// <summary>What is wrong with the rules against these defs; empty when they hold together.</summary>
        public static List<string> Validate(FactionRules r, GameDefs d)
        {
            var errors = new List<string>();
            if (r == null || r.factions == null) { errors.Add("factions.json has no factions"); return errors; }
            var seen = new List<string>();
            foreach (var f in r.factions)
            {
                if (f == null || string.IsNullOrEmpty(f.id)) { errors.Add("a faction has no id"); continue; }
                if (seen.Contains(f.id)) errors.Add("faction " + f.id + " is listed twice");
                seen.Add(f.id);
                string at = "faction " + f.id;
                if (f.buildings != null)
                    foreach (var m in f.buildings)
                        if (m == null || (DefIndex.Building(d, m.id) < 0 && (f.unique == null || f.unique.id != m.id))) errors.Add(at + " changes an unknown building " + (m == null ? "?" : m.id));
                CheckMod(errors, at, f.allBuildings);
                if (f.buildings != null) foreach (var m in f.buildings) CheckMod(errors, at, m);
                if (f.units != null)
                    foreach (var m in f.units)
                    {
                        if (m == null || UnitIndex(d, m.id) < 0) errors.Add(at + " changes an unknown unit " + (m == null ? "?" : m.id));
                        else if (m.cost < -90 || m.speed < -90 || m.hp < -90 || m.damage < -90) errors.Add(at + " unit " + m.id + " changes below -90%");
                    }
                if (!string.IsNullOrEmpty(f.changedUnit) && UnitIndex(d, f.changedUnit) < 0) errors.Add(at + " changedUnit is unknown");
                if (f.unique == null || string.IsNullOrEmpty(f.unique.id)) errors.Add(at + " has no unique building");
                else
                {
                    if (DefIndex.Building(d, f.unique.id) >= 0 && !Appended(d, f.unique)) errors.Add(at + " unique id " + f.unique.id + " is taken");
                    if (f.unique.width < 1 || f.unique.height < 1 || f.unique.hp < 1 || f.unique.buildTicks < 1) errors.Add(at + " unique building needs a size, hp and build time");
                    bool known = false;
                    foreach (var c in DefIndex.Categories) known |= c == f.unique.category;
                    if (!known) errors.Add(at + " unique building has an unknown category");
                }
                if (Effect(f) == FactionEffect.None) errors.Add(at + " has an unknown uniqueEffect");
                if (Passive(f) == FactionPassive.None) errors.Add(at + " has an unknown passive");
                if (f.favoured == null || f.favoured.Count != 2) errors.Add(at + " needs two favoured heroes");
                else foreach (var h in f.favoured) if (HeroIndex(d, h) < 0) errors.Add(at + " favours an unknown hero " + h);
            }
            foreach (var id in new[] { Compact, Saints, Kin, Dominion })
                if (!seen.Contains(id)) errors.Add("faction " + id + " is missing");
            return errors;
        }

        static void CheckMod(List<string> errors, string at, BuildingMod m)
        {
            if (m == null) return;
            if (m.cost < -90 || m.hp < -90 || m.strength < -90) errors.Add(at + " changes a building below -90%");
            if (m.buildTime < -90 || m.buildTime > 0) errors.Add(at + " buildTime must lie in -90..0");
        }

        // The def object itself is already in the list: a match appended it.
        static bool Appended(GameDefs d, BuildingDef b)
        {
            for (int i = 0; i < d.buildings.Count; i++) if (ReferenceEquals(d.buildings[i], b)) return true;
            return false;
        }

        public static int UnitIndex(GameDefs d, string id)
        {
            if (d.units == null || string.IsNullOrEmpty(id)) return -1;
            for (int i = 0; i < d.units.Count; i++) if (d.units[i].id == id) return i;
            return -1;
        }

        public static int HeroIndex(GameDefs d, string id)
        {
            if (d.heroes == null || string.IsNullOrEmpty(id)) return -1;
            for (int i = 0; i < d.heroes.Count; i++) if (d.heroes[i].id == id) return i;
            return -1;
        }
    }
}
