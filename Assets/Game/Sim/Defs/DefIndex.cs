using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>Lookups and consistency checks over <see cref="GameDefs"/>. Null and "" both mean "not set".</summary>
    public static class DefIndex
    {
        public const string IndustryTag = "@industry";

        static readonly string[] Stats = { "Output", "Growth", "UnitDamage", "TowerDamage" };
        static readonly string[] Sources = { "AdjacentBuilding", "BuildingInRadius", "TerrainInRadius", "Powered" };
        static readonly string[] Targetings = { "Nearest", "BackLine" };
        static readonly string[] Rows = { "Front", "Middle", "Back" };
        /// <summary>The build bar's tabs, in order; every building's category is one of them.</summary>
        public static readonly IReadOnlyList<string> Categories = Array.AsReadOnly(new[] { "Town", "Economy", "Military", "Defence", "Support" });
        static readonly string[] TraitStats = { "Hp", "Damage", "AttackSpeed" };
        static readonly string[] Produced = { "Food", "Wood", "Gold" };

        /// <summary>Index of the building with this id in defs.buildings, or -1.</summary>
        public static int Building(GameDefs defs, string id)
        {
            if (defs == null || defs.buildings == null || string.IsNullOrEmpty(id)) return -1;
            for (int i = 0; i < defs.buildings.Count; i++)
                if (defs.buildings[i].id == id) return i;
            return -1;
        }

        /// <summary>Index of the lane tower (a non-hall building) with this laneTier, or -1.</summary>
        public static int LaneTower(GameDefs defs, int tier)
        {
            if (defs == null || defs.buildings == null || tier < 1) return -1;
            for (int i = 0; i < defs.buildings.Count; i++)
                if (defs.buildings[i].laneTier == tier && defs.buildings[i].id != Placement.TownHallId) return i;
            return -1;
        }

        /// <summary>Index of the unit with this id in defs.units, or -1.</summary>
        public static int Unit(GameDefs defs, string id)
        {
            if (defs == null || defs.units == null || string.IsNullOrEmpty(id)) return -1;
            for (int i = 0; i < defs.units.Count; i++)
                if (defs.units[i].id == id) return i;
            return -1;
        }

        /// <summary>Index of the trait with this id in defs.traits, or -1.</summary>
        public static int Trait(GameDefs defs, string id)
        {
            if (defs == null || defs.traits == null || string.IsNullOrEmpty(id)) return -1;
            for (int i = 0; i < defs.traits.Count; i++)
                if (defs.traits[i].id == id) return i;
            return -1;
        }

        /// <summary>Returns one message per fault; an empty list means the defs are consistent.</summary>
        public static List<string> Validate(GameDefs defs)
        {
            var errors = new List<string>();
            if (defs == null) { errors.Add("defs are missing"); return errors; }
            if (defs.rules == null) errors.Add("rules are missing");
            else ValidateRules(defs.rules, errors);

            var buildings = defs.buildings ?? new List<BuildingDef>();
            var units = defs.units ?? new List<UnitDef>();
            var traits = defs.traits ?? new List<TraitDef>();

            for (int i = 0; i < buildings.Count; i++)
            {
                var b = buildings[i];
                if (IsDuplicate(buildings, i, x => x.id)) errors.Add("duplicate building id '" + b.id + "'");
                if (!Contains(Categories, b.category))
                    errors.Add("building '" + b.id + "' has unknown category '" + b.category + "'");
                if (!string.IsNullOrEmpty(b.unlocksUnit) && Unit(defs, b.unlocksUnit) < 0)
                    errors.Add("building '" + b.id + "' unlocks unknown unit '" + b.unlocksUnit + "'");
                if (!string.IsNullOrEmpty(b.requiresTerrain) && !IsTerrain(b.requiresTerrain))
                    errors.Add("building '" + b.id + "' requires unknown terrain '" + b.requiresTerrain + "'");
                if (!string.IsNullOrEmpty(b.produces) && Array.IndexOf(Produced, b.produces) < 0)
                    errors.Add("building '" + b.id + "' produces unknown resource '" + b.produces + "'");
                if (b.laneTier < 0)
                    errors.Add("building '" + b.id + "' has laneTier " + b.laneTier + "; it must be at least 0");
                else if (b.laneTier > 0 && b.id != Placement.TownHallId && LaneTierSharedEarlier(buildings, i))
                    errors.Add("building '" + b.id + "' shares laneTier " + b.laneTier + " with another lane tower");
                if (b.modifiers == null) continue;
                for (int m = 0; m < b.modifiers.Count; m++)
                    ValidateModifier(defs, b, b.modifiers[m], errors);
            }

            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (IsDuplicate(units, i, x => x.id)) errors.Add("duplicate unit id '" + u.id + "'");
                if (Array.IndexOf(Targetings, u.targeting) < 0)
                    errors.Add("unit '" + u.id + "' has unknown targeting '" + u.targeting + "'");
                if (Array.IndexOf(Rows, u.preferredRow) < 0)
                    errors.Add("unit '" + u.id + "' has unknown preferredRow '" + u.preferredRow + "'");
                if (u.traits == null) continue;
                for (int t = 0; t < u.traits.Count; t++)
                    if (Trait(defs, u.traits[t]) < 0)
                        errors.Add("unit '" + u.id + "' has unknown trait '" + u.traits[t] + "'");
            }

            var heroes = defs.heroes ?? new List<HeroDef>();
            for (int i = 0; i < heroes.Count; i++)
            {
                var h = heroes[i];
                if (IsDuplicate(heroes, i, x => x.id)) errors.Add("duplicate hero id '" + h.id + "'");
                if (h.unit == null) { errors.Add("hero '" + h.id + "' has no unit"); continue; }
                if (Array.IndexOf(Targetings, h.unit.targeting) < 0)
                    errors.Add("hero '" + h.id + "' has unknown targeting '" + h.unit.targeting + "'");
            }

            for (int i = 0; i < traits.Count; i++)
            {
                var t = traits[i];
                if (IsDuplicate(traits, i, x => x.id)) errors.Add("duplicate trait id '" + t.id + "'");
                if (Array.IndexOf(TraitStats, t.stat) < 0)
                    errors.Add("trait '" + t.id + "' has unknown stat '" + t.stat + "'");
                int nt = t.thresholds == null ? 0 : t.thresholds.Count;
                int np = t.percents == null ? 0 : t.percents.Count;
                if (nt != np)
                    errors.Add("trait '" + t.id + "' has " + nt + " thresholds but " + np + " percents");
            }
            if (defs.lane != null) LaneSystem.Validate(defs, errors);
            Siege.Validate(defs, errors); // the final battle
            if (defs.team != null) TeamSystem.Validate(defs, errors);
            if (defs.tech != null) TechSystem.Validate(defs, errors);
            if (defs.comps != null) TeamComps.Validate(defs, errors);
            if (defs.shop != null) ShopSystem.Validate(defs, errors);
            EconSystem.Validate(defs, errors); // economy catch-up round
            WeatherSystem.Validate(defs, errors); // weather mechanics round
            HouseRules.Validate(defs, errors);
            PeoplesDefs.Validate(defs, errors); // peoples round
            GrovesAndGalleries.Validate(defs, errors); // peoples round, Elves and Glacians
            Lattice.Validate(defs, errors); // Ancient Elves
            SheriffsHand.Validate(defs, errors);
            PaceSystem.Validate(defs, errors); // pace
            FrontierDefs.Validate(defs, errors); // content wave
            Bargains.Validate(defs, errors); // peoples round, Hag Covens
            TerrainRules.Validate(defs, errors); // hazards round
            MapEventSystem.Validate(defs, errors); // map events round
            TownGrowth.Validate(defs, errors); // land round
            BlindRules.Validate(defs, errors); // the fog's reaches, and the blind bots
            Land.Validate(defs, errors);
            return errors;
        }

        // Rules the systems divide by, count down from or loop over (a zero path cost would also collide with the
        // flow field's impassable mark) must be at least 1, as must the marketplace's amounts and cooldown.
        static void ValidateRules(RulesDef r, List<string> errors)
        {
            AtLeastOne(r.waveIntervalTicks, "waveIntervalTicks", errors);
            AtLeastOne(r.boardRows, "boardRows", errors);
            AtLeastOne(r.boardCols, "boardCols", errors);
            AtLeastOne(r.growthThreshold, "growthThreshold", errors);
            AtLeastOne(r.starveIntervalTicks, "starveIntervalTicks", errors);
            AtLeastOne(r.captureTicks, "captureTicks", errors);
            AtLeastOne(r.tokensPerMilitaryBuilding, "tokensPerMilitaryBuilding", errors);
            AtLeastOne(r.builderSpeed, "builderSpeed", errors);
            AtLeastOne(r.enemyBuildingPathCost, "enemyBuildingPathCost", errors);
            AtLeastOne(r.marketLot, "marketLot", errors);
            AtLeastOne(r.marketSellGold, "marketSellGold", errors);
            AtLeastOne(r.marketBuyGold, "marketBuyGold", errors);
            AtLeastOne(r.marketCooldownTicks, "marketCooldownTicks", errors);
            if (r.shieldedDamagePercent < 0 || r.shieldedDamagePercent > 100)
                errors.Add("rule shieldedDamagePercent is " + r.shieldedDamagePercent + "; it must be 0 to 100");
            if (r.towerBountyGold < 0)
                errors.Add("rule towerBountyGold is " + r.towerBountyGold + "; it must be at least 0");
            AtLeastOne(r.creepPercent, "creepPercent", errors);
            ValidateHeroRules(r, errors);
            if (r.autoEnlistMinWorkers < 0)
                errors.Add("rule autoEnlistMinWorkers is " + r.autoEnlistMinWorkers + "; it must be at least 0");
        }

        // The level curve must start at 0 and rise strictly; there is one retreat percent per stance.
        static void ValidateHeroRules(RulesDef r, List<string> errors)
        {
            AtLeastOne(r.heroRespawnBaseTicks, "heroRespawnBaseTicks", errors);
            var xp = r.heroLevelXp;
            if (xp == null || xp.Count == 0 || xp[0] != 0)
                errors.Add("rule heroLevelXp must start with 0");
            else
                for (int i = 1; i < xp.Count; i++)
                    if (xp[i] <= xp[i - 1]) { errors.Add("rule heroLevelXp must rise strictly (entry " + i + ")"); break; }
            var retreat = r.heroRetreatPercent;
            if (retreat == null || retreat.Count != 3)
                errors.Add("rule heroRetreatPercent needs exactly 3 values");
            else
                for (int i = 0; i < 3; i++)
                    if (retreat[i] < 0 || retreat[i] > 100) { errors.Add("rule heroRetreatPercent values must be 0..100"); break; }
        }

        static void AtLeastOne(int value, string rule, List<string> errors)
        {
            if (value < 1) errors.Add("rule " + rule + " is " + value + "; it must be at least 1");
        }

        static void ValidateModifier(GameDefs defs, BuildingDef owner, ModifierDef m, List<string> errors)
        {
            string who = "building '" + owner.id + "' modifier";
            if (Array.IndexOf(Stats, m.stat) < 0)
                errors.Add(who + " has unknown stat '" + m.stat + "'");
            switch (m.source)
            {
                case "AdjacentBuilding":
                case "BuildingInRadius":
                    if (m.sourceId != IndustryTag && Building(defs, m.sourceId) < 0)
                        errors.Add(who + " has unknown sourceId '" + m.sourceId + "'");
                    break;
                case "TerrainInRadius":
                    if (!IsTerrain(m.sourceId))
                        errors.Add(who + " has unknown terrain sourceId '" + m.sourceId + "'");
                    break;
                case "Powered":
                    break;
                default:
                    errors.Add(who + " has unknown source '" + m.source + "'");
                    break;
            }
        }

        static bool IsTerrain(string name)
        {
            return !string.IsNullOrEmpty(name) && Array.IndexOf(Enum.GetNames(typeof(Terrain)), name) >= 0;
        }

        static bool Contains(IReadOnlyList<string> list, string value)
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i] == value) return true;
            return false;
        }

        // True when an earlier non-hall building has the same non-zero laneTier, so each extra copy is reported once.
        static bool LaneTierSharedEarlier(List<BuildingDef> buildings, int index)
        {
            for (int i = 0; i < index; i++)
                if (buildings[i].laneTier == buildings[index].laneTier && buildings[i].id != Placement.TownHallId) return true;
            return false;
        }

        // True when an earlier entry has the same id, so each duplicate is reported once per extra copy.
        static bool IsDuplicate<T>(List<T> list, int index, Func<T, string> id)
        {
            string mine = id(list[index]);
            for (int i = 0; i < index; i++)
                if (id(list[i]) == mine) return true;
            return false;
        }
    }
}
