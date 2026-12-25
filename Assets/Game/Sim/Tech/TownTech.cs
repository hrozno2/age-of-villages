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

        /// <summary>Whether the player's next hall tier is in line: it is bought the moment the town can pay (see <see cref="BuyHallTier.Wait"/>).</summary>
        public static bool HallWaits(MatchState s, int player) { return player >= 0 && player < s.Tech.Players.Length && s.Tech.Players[player].HallWaits; }

        /// <summary>The hall's step as the player reads it everywhere: "Town Hall level 2 (Town)".</summary>
        public static string TierName(GameDefs d, int tier)
        {
            var tiers = Rules(d).hallTiers;
            return "Town Hall level " + tier + (tiers != null && tier > 1 && tier <= tiers.Count ? " (" + tiers[tier - 1].name + ")" : "");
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

        /// <summary>The building's level; 1 when it has bought none. In the core game its line's (see <see cref="TownLines"/>).</summary>
        public static int Level(MatchState s, Building b)
        {
            if (s.Tech != null && s.Tech.LineOf != null) return TownLines.Level(s, b); // the core game: its line's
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
            var line = d.houseRules == null || d.houseRules.stream == null ? null : d.houseRules.stream.lineOf; // the core game
            if (line != null) return buildingDef < line.Length && line[buildingDef] >= 0 ? TownLines.Price(d, line[buildingDef], level) : new TechPrice();
            var house = SupportSystem.HouseLevelPrice(d, buildingDef, level); // Meeting House round: its own level prices
            if (house.HasValue) return house.Value;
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
            if (!Affords(s, d, player, BountyBoard.Price(s, player, TierPrice(d, tier + 1)))) return TechResult.CannotAfford;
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
            if (FortSystem.IsTownWallSection(s, d, b)) return TechResult.NoLevels; // glue: one section is not levelled, the whole wall is
            if (s.Tech.LineOf != null) return TownLines.Check(s, d, player, TownLines.LineOf(s, b.Def));
            var e = Entry(s, b.Id);
            int level = e == null ? 1 : e.Level;
            if (level >= Rules(d).maxLevel) return TechResult.MaxLevel;
            if (HallTier(s, player) < level + 1) return TechResult.NeedsTier;
            if (d.buildings[b.Def].workers > 0 && b.Workers <= 0) return TechResult.NeedsStaff;
            if (e != null && e.Job != TechJob.None) return TechResult.Busy;
            if (!Affords(s, d, player, BountyBoard.Price(s, player, LevelPrice(d, b.Def, level + 1)))) return TechResult.CannotAfford;
            return TechResult.Ok;
        }

        /// <summary>
        /// The building's full health: its def's, plus levelHpPercent for each level above 1, plus (for an outer or
        /// inner lane tower) its owner's LaneTowerHp research.
        /// </summary>
        public static int MaxHp(MatchState s, GameDefs d, Building b)
        {
            return MaxHpWith(s, d, b, WeatherSystem.BuildingHpPercent(s)); // weather round
        }

        /// <summary>MaxHp with the weather's building percent given, so a weather flip can rescale by both old and new.</summary>
        internal static int MaxHpWith(MatchState s, GameDefs d, Building b, int weatherPercent)
        {
            var def = d.buildings[b.Def];
            int section = FortSystem.SectionMaxHp(s, d, b); // town-wall round: a Town Wall section's health is its level's
            if (section > 0) return section;
            int percent = Rules(d).levelHpPercent * (Level(s, b) - 1) + FortSystem.HpPercent(s, d, b);
            if (def.laneTier == 1 || def.laneTier == 2) percent += ResearchPercent(s, d, b.Owner, LaneTowerHp, -1);
            percent += FactionSystem.HpPercent(s, d, b); // factions round
            percent += RaceSystem.BuildingHpPercent(s, d, b); // races round
            percent += weatherPercent; // weather round
            return Scale(def.hp, percent);
        }

        /// <summary>The people the building houses: its def's, plus levelHousingPercent for each level above 1.</summary>
        public static int Housing(MatchState s, GameDefs d, Building b)
        {
            return Scale(d.buildings[b.Def].housing, Rules(d).levelHousingPercent * (Level(s, b) - 1));
        }

        /// <summary>The output percent the building's levels add: PerLevelOutput for each level above 1.</summary>
        public static int LevelOutputPercent(MatchState s, GameDefs d, Building b)
        {
            return PerLevelOutput(s, d, b.Def) * (Level(s, b) - 1);
        }

        /// <summary>Percent one level adds to what a building of this def brings in: levelOutputPercent; the core game's Homestead has its own number.</summary>
        internal static int PerLevelOutput(MatchState s, GameDefs d, int def)
        {
            return Stream.On(s) && Gathering.CampResource(d, def) == Resource.Food ? d.houseRules.stream.homesteadLevelPercent : Rules(d).levelOutputPercent;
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
        /// for each level above 1) / 100, then x (100 + towerHeroBonusPercent or towerCreepBonusPercent, by the
        /// target's kind) / 100; never below 0.
        /// </summary>
        public static int TowerDamage(MatchState s, GameDefs d, Building b, Unit target)
        {
            var def = d.buildings[b.Def];
            int percent = 100 + Modifiers.Percent(s, d, b, Stat.TowerDamage) + Rules(d).levelTowerDamagePercent * (Level(s, b) - 1)
                + FortSystem.TowerDamagePercent(s, d, b) + FactionSystem.TowerPercent(s, d, b) // factions round
                + StreamPlaces.TowerDamagePercent(s, d, b); // the core game: Gunnery
            if (percent <= 0) return 0;
            long shot = (long)def.towerDamage * percent / 100 * (100 + StreamNeighbours.Percent(s, d, b, StreamNeighbours.TowerDamage)) / 100; // the core game: a friend beside it
            int bonus = 100 + (target.IsHero ? def.towerHeroBonusPercent : def.towerCreepBonusPercent);
            return bonus <= 0 ? 0 : (int)(shot * bonus / 100);
        }

        // ---- Research ----

        /// <summary>The research stats.</summary>
        public const string CreepHp = "CreepHp", CreepDamage = "CreepDamage", CreepRange = "CreepRange",
            CreepSpeed = "CreepSpeed", LaneTowerHp = "LaneTowerHp";

        static System.Collections.Generic.List<ResearchDef> ResearchList(GameDefs d)
        {
            return Rules(d).research;
        }

        static int ResearchCount(GameDefs d)
        {
            var list = ResearchList(d);
            return list == null ? 0 : list.Count;
        }

        /// <summary>Whether the player has finished this research (an index into tech.research).</summary>
        public static bool Done(MatchState s, int player, int research)
        {
            var players = s.Tech == null ? null : s.Tech.Players;
            if (players == null || player < 0 || player >= players.Length) return false;
            var done = players[player].Done;
            return done != null && research >= 0 && research < done.Length && done[research];
        }

        /// <summary>The index in tech.research of the research with this id, or -1.</summary>
        public static int ResearchIndex(GameDefs d, string id)
        {
            var list = ResearchList(d);
            if (list == null || string.IsNullOrEmpty(id)) return -1;
            for (int i = 0; i < list.Count; i++)
                if (list[i].id == id) return i;
            return -1;
        }

        /// <summary>
        /// The percent the player's finished research adds to this stat for this unit def: the sum of the amounts of
        /// the done research with that stat whose unit is "" or the unit's id. unitDef -1 (lane towers) counts only
        /// research whose unit is "".
        /// </summary>
        public static int ResearchPercent(MatchState s, GameDefs d, int player, string stat, int unitDef)
        {
            var list = ResearchList(d);
            if (list == null) return 0;
            string unitId = d.units != null && unitDef >= 0 && unitDef < d.units.Count ? d.units[unitDef].id : null;
            int sum = 0;
            for (int i = 0; i < list.Count; i++)
            {
                var r = list[i];
                if (r.stat != stat || !Done(s, player, i)) continue;
                if (string.IsNullOrEmpty(r.unit) || r.unit == unitId) sum += r.amount;
            }
            return sum;
        }

        /// <summary>What this research costs and takes; all 0 for an index out of range.</summary>
        public static TechPrice ResearchPrice(GameDefs d, int research)
        {
            if (research < 0 || research >= ResearchCount(d)) return new TechPrice();
            var r = ResearchList(d)[research];
            return new TechPrice { Wood = r.costWood, Gold = r.costGold, Ticks = r.ticks };
        }

        /// <summary>Whether the player can start this research at this building now; the checks run in the order below.</summary>
        public static TechResult CheckResearch(MatchState s, GameDefs d, int player, int buildingId, int research)
        {
            if (research < 0 || research >= ResearchCount(d) || Stream.On(s)) return TechResult.Unknown; // the core game's workshops grow by level only
            var b = Find(s, buildingId);
            if (b == null || player < 0 || player >= s.Players.Length) return TechResult.Unknown;
            if (b.Owner != player) return TechResult.NotOwned;
            if (!b.Complete) return TechResult.Unfinished;
            var r = ResearchList(d)[research];
            var def = d.buildings[b.Def];
            if (def.id != r.building) return TechResult.WrongBuilding;
            if (Done(s, player, research)) return TechResult.AlreadyDone;
            if (Researching(s, player, research)) return TechResult.InProgressElsewhere;
            if (r.stat == LaneTowerHp && !HasLaneTower(s, d, player)) return TechResult.NoLaneTowers;
            if (!string.IsNullOrEmpty(r.requires) && !Done(s, player, ResearchIndex(d, r.requires))) return TechResult.NeedsResearch;
            if (HallTier(s, player) < r.hallTier) return TechResult.NeedsTier;
            if (def.workers > 0 && b.Workers <= 0) return TechResult.NeedsStaff;
            var e = Entry(s, b.Id);
            if (e != null && e.Job != TechJob.None) return TechResult.Busy;
            if (!Affords(s, d, player, BountyBoard.Price(s, player, ResearchPrice(d, research)))) return TechResult.CannotAfford;
            return TechResult.Ok;
        }

        /// <summary>Whether the player has a standing inner or outer lane tower (laneTier 1 or 2), the towers LaneTowerHp reinforces.</summary>
        public static bool HasLaneTower(MatchState s, GameDefs d, int player)
        {
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                int tier = d.buildings[b.Def].laneTier;
                if (b.Owner == player && b.Hp > 0 && (tier == 1 || tier == 2)) return true;
            }
            return false;
        }

        // Whether any building of the player runs this research.
        static bool Researching(MatchState s, int player, int research)
        {
            var list = s.Tech == null ? null : s.Tech.Buildings;
            if (list == null) return false;
            for (int i = 0; i < list.Count; i++)
            {
                var e = list[i];
                if (e.Job != TechJob.Research || e.JobWhat != research) continue;
                var b = Find(s, e.BuildingId);
                if (b != null && b.Owner == player) return true;
            }
            return false;
        }

        /// <summary>Fills `into` with the indices of the research bought at buildings of this def, in defs order.</summary>
        public static void ResearchSoldBy(GameDefs d, int buildingDef, System.Collections.Generic.List<int> into)
        {
            into.Clear();
            var list = ResearchList(d);
            if (list == null || buildingDef < 0 || buildingDef >= d.buildings.Count) return;
            string id = d.buildings[buildingDef].id;
            for (int i = 0; i < list.Count; i++)
                if (list[i].building == id) into.Add(i);
        }

        /// <summary>
        /// The player's copy of the unit def with its range and speed research applied, or the def itself when the
        /// player has none for it. The copy keeps the def's id and every other field.
        /// </summary>
        public static UnitDef UnitDefOf(MatchState s, GameDefs d, int owner, int unitDef)
        {
            var players = s.Tech == null ? null : s.Tech.Players;
            if (players != null && owner >= 0 && owner < players.Length)
            {
                var effective = players[owner].Effective;
                if (effective != null && unitDef >= 0 && unitDef < effective.Length && effective[unitDef] != null)
                    return effective[unitDef];
            }
            return d.units[unitDef];
        }

        /// <summary>Rebuilds the player's research copies of the unit defs from the research done.</summary>
        internal static void RebuildEffective(MatchState s, GameDefs d, int player)
        {
            var tp = s.Tech.Players[player];
            int n = d.units == null ? 0 : d.units.Count;
            UnitDef[] effective = null;
            for (int u = 0; u < n; u++)
            {
                int range = ResearchPercent(s, d, player, CreepRange, u);
                int speed = ResearchPercent(s, d, player, CreepSpeed, u);
                if (range == 0 && speed == 0) continue;
                var def = d.units[u];
                if (effective == null) effective = new UnitDef[n];
                effective[u] = new UnitDef
                {
                    id = def.id, name = def.name,
                    hp = def.hp, damage = def.damage,
                    range = Scale(def.range, range),
                    cooldownTicks = def.cooldownTicks,
                    speed = Scale(def.speed, speed),
                    splashRadius = def.splashRadius, costFood = def.costFood, costGold = def.costGold,
                    targeting = def.targeting, preferredRow = def.preferredRow, traits = def.traits,
                };
            }
            tp.Effective = effective;
        }

        // ---- Tower upgrades ----

        /// <summary>What upgrading into this def costs and takes: the def's own cost and buildTicks.</summary>
        public static TechPrice UpgradePrice(GameDefs d, int intoDef)
        {
            if (intoDef < 0 || intoDef >= d.buildings.Count) return new TechPrice();
            var def = d.buildings[intoDef];
            return new TechPrice { Wood = def.costWood, Gold = def.costGold, Ticks = def.buildTicks };
        }

        /// <summary>Fills `into` with the defs that are upgrades of this def, in defs order.</summary>
        public static void UpgradesOf(GameDefs d, int buildingDef, System.Collections.Generic.List<int> into)
        {
            into.Clear();
            if (buildingDef < 0 || buildingDef >= d.buildings.Count) return;
            string id = d.buildings[buildingDef].id;
            for (int i = 0; i < d.buildings.Count; i++)
                if (d.buildings[i].upgradeOf == id && !string.IsNullOrEmpty(id)) into.Add(i);
        }

        /// <summary>Whether the player can upgrade this tower into this def now; the checks run in the order below.</summary>
        public static TechResult CheckUpgrade(MatchState s, GameDefs d, int player, int buildingId, int intoDef)
        {
            var b = Find(s, buildingId);
            if (b == null || player < 0 || player >= s.Players.Length) return TechResult.Unknown;
            if (b.Owner != player) return TechResult.NotOwned;
            if (!b.Complete) return TechResult.Unfinished;
            string id = d.buildings[b.Def].id;
            bool tower = false;
            for (int i = 0; i < d.buildings.Count && !tower; i++) tower = d.buildings[i].upgradeOf == id;
            if (!tower) return TechResult.NotATower;
            if (intoDef < 0 || intoDef >= d.buildings.Count || d.buildings[intoDef].upgradeOf != id) return TechResult.NotAnUpgrade;
            if (HallTier(s, player) < d.buildings[intoDef].hallTier) return TechResult.NeedsTier;
            var e = Entry(s, b.Id);
            if (e != null && e.Job != TechJob.None) return TechResult.Busy;
            if (!Affords(s, d, player, BountyBoard.Price(s, player, UpgradePrice(d, intoDef)))) return TechResult.CannotAfford;
            return TechResult.Ok;
        }

        /// <summary>The building with this id, or null.</summary>
        public static Building Find(MatchState s, int buildingId)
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

        internal static bool Affords(MatchState s, GameDefs d, int player, TechPrice price) { return Purse.CanPay(s, d, player, price.Wood, price.Gold); }

        // value x (100 + percent) / 100, never below 0.
        static int Scale(int value, int percent)
        {
            long v = (long)value * (100 + percent) / 100;
            return v < 0 ? 0 : (int)v;
        }
    }
}
