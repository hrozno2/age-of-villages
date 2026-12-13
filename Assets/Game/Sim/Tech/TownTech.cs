namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Read-only lookups of what a town's tech does to its numbers, used by the places that compute each number.
    /// With nothing bought every value equals the def's own.
    /// </summary>
    public static class TownTech
    {
        static readonly TechRules NoRules = new TechRules();

        static TechRules Rules(GameDefs d) { return d.tech ?? NoRules; }

        public static int HallTier(MatchState s, int player)
        {
            var players = s.Tech == null ? null : s.Tech.Players;
            if (players == null || player < 0 || player >= players.Length) return 1;
            return players[player].HallTier;
        }

        /// <summary>The number of hall tiers in the defs, or 1 when there are none.</summary>
        public static int MaxTier(GameDefs d)
        {
            var tiers = Rules(d).hallTiers;
            return tiers == null || tiers.Count == 0 ? 1 : tiers.Count;
        }

        /// <summary>The building's tech entry, or null when it has none.</summary>
        public static BuildingTech Entry(MatchState s, int buildingId)
        {
            var list = s.Tech == null ? null : s.Tech.Buildings;
            if (list == null) return null;
            for (int i = 0; i < list.Count; i++)
                if (list[i].BuildingId == buildingId) return list[i];
            return null;
        }

        /// <summary>The building's level; 1 when it has bought none.</summary>
        public static int Level(MatchState s, Building b)
        {
            var e = Entry(s, b.Id);
            return e == null ? 1 : e.Level;
        }

        /// <summary>Whether the building can take levels: one the player places (not the hall, not a lane structure).</summary>
        public static bool Levels(GameDefs d, Building b)
        {
            var def = d.buildings[b.Def];
            return def.id != Placement.TownHallId && def.laneTier == 0;
        }

        /// <summary>What reaching this tier (2..MaxTier) costs; all 0 for any other.</summary>
        public static TechPrice TierPrice(GameDefs d, int tier)
        {
            var tiers = Rules(d).hallTiers;
            if (tiers == null || tier < 1 || tier > tiers.Count) return new TechPrice();
            var t = tiers[tier - 1];
            return new TechPrice { Wood = t.costWood, Gold = t.costGold, Ticks = t.ticks };
        }

        /// <summary>What raising a building of this def to this level costs: the level's percent of its cost and buildTicks.</summary>
        public static TechPrice LevelPrice(GameDefs d, int buildingDef, int level)
        {
            var r = Rules(d);
            if (buildingDef < 0 || buildingDef >= d.buildings.Count) return new TechPrice();
            var def = d.buildings[buildingDef];
            int cost = At(r.levelCostPercent, level - 1), ticks = At(r.levelTicksPercent, level - 1);
            return new TechPrice
            {
                Wood = (int)((long)def.costWood * cost / 100),
                Gold = (int)((long)def.costGold * cost / 100),
                Ticks = (int)((long)def.buildTicks * ticks / 100),
            };
        }

        static int At(System.Collections.Generic.List<int> list, int i)
        {
            return list == null || i < 0 || i >= list.Count ? 0 : list[i];
        }

        /// <summary>Whether the player can buy the next hall tier now: MaxTier, Busy (the hall has a job), CannotAfford.</summary>
        public static TechResult CheckTier(MatchState s, GameDefs d, int player)
        {
            if (player < 0 || player >= s.Players.Length) return TechResult.Unknown;
            int tier = HallTier(s, player);
            if (tier >= MaxTier(d)) return TechResult.MaxTier;
            var hall = HallOf(s, d, player);
            if (hall == null) return TechResult.Unknown;
            var e = Entry(s, hall.Id);
            if (e != null && e.Job != TechJob.None) return TechResult.Busy;
            if (!Affords(s.Players[player], TierPrice(d, tier + 1))) return TechResult.CannotAfford;
            return TechResult.Ok;
        }

        /// <summary>Whether the player can raise this building one level now; the checks run in the enum's order.</summary>
        public static TechResult CheckLevel(MatchState s, GameDefs d, int player, int buildingId)
        {
            var b = Find(s, buildingId);
            if (b == null || player < 0 || player >= s.Players.Length) return TechResult.Unknown;
            if (b.Owner != player) return TechResult.NotOwned;
            if (!b.Complete) return TechResult.Unfinished;
            if (!Levels(d, b)) return TechResult.NoLevels;
            var e = Entry(s, b.Id);
            int level = e == null ? 1 : e.Level;
            if (level >= Rules(d).maxLevel) return TechResult.MaxLevel;
            if (HallTier(s, player) < level + 1) return TechResult.NeedsTier;
            if (d.buildings[b.Def].workers > 0 && b.Workers <= 0) return TechResult.NeedsStaff;
            if (e != null && e.Job != TechJob.None) return TechResult.Busy;
            if (!Affords(s.Players[player], LevelPrice(d, b.Def, level + 1))) return TechResult.CannotAfford;
            return TechResult.Ok;
        }

        /// <summary>The building's full health: its def's, plus levelHpPercent for each level above 1.</summary>
        public static int MaxHp(MatchState s, GameDefs d, Building b)
        {
            return Scale(d.buildings[b.Def].hp, Rules(d).levelHpPercent * (Level(s, b) - 1));
        }

        /// <summary>The people the building houses: its def's, plus levelHousingPercent for each level above 1.</summary>
        public static int Housing(MatchState s, GameDefs d, Building b)
        {
            return Scale(d.buildings[b.Def].housing, Rules(d).levelHousingPercent * (Level(s, b) - 1));
        }

        /// <summary>The output percent the building's levels add: levelOutputPercent for each level above 1.</summary>
        public static int LevelOutputPercent(MatchState s, GameDefs d, Building b)
        {
            return Rules(d).levelOutputPercent * (Level(s, b) - 1);
        }

        /// <summary>
        /// The board tokens the building gives its owner: tokensPerMilitaryBuilding plus levelTokens for each level
        /// above 1, while it is complete, unlocks a unit and (if it needs power) is powered; else 0.
        /// </summary>
        public static int TokensOf(MatchState s, GameDefs d, Building b)
        {
            var def = d.buildings[b.Def];
            if (!b.Complete || string.IsNullOrEmpty(def.unlocksUnit) || (def.requiresPower && !b.Powered)) return 0;
            return d.rules.tokensPerMilitaryBuilding + Rules(d).levelTokens * (Level(s, b) - 1);
        }

        /// <summary>
        /// One shot of the tower at the target: towerDamage x (100 + its TowerDamage modifiers + levelTowerDamagePercent
        /// for each level above 1) / 100, never below 0.
        /// </summary>
        public static int TowerDamage(MatchState s, GameDefs d, Building b, Unit target)
        {
            var def = d.buildings[b.Def];
            int percent = 100 + Modifiers.Percent(s, d, b, Stat.TowerDamage) + Rules(d).levelTowerDamagePercent * (Level(s, b) - 1);
            return percent <= 0 ? 0 : (int)((long)def.towerDamage * percent / 100);
        }

        /// <summary>The building with this id, or null.</summary>
        internal static Building Find(MatchState s, int buildingId)
        {
            for (int i = 0; i < s.Buildings.Count; i++)
                if (s.Buildings[i].Id == buildingId) return s.Buildings[i];
            return null;
        }

        /// <summary>The player's town hall, or null when it is gone.</summary>
        internal static Building HallOf(MatchState s, GameDefs d, int player)
        {
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner == player && d.buildings[b.Def].id == Placement.TownHallId) return b;
            }
            return null;
        }

        static bool Affords(PlayerState p, TechPrice price)
        {
            return p.Wood >= price.Wood * 1000 && p.Gold >= price.Gold * 1000;
        }

        // value x (100 + percent) / 100, never below 0.
        static int Scale(int value, int percent)
        {
            long v = (long)value * (100 + percent) / 100;
            return v < 0 ? 0 : (int)v;
        }
    }
}
