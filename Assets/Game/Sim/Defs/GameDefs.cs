using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    // Plain serializable data read from defs.json with JsonUtility: public fields only, no properties, no dictionaries.
    // Resource amounts here are whole units; systems multiply by 1000 when they apply them.

    [Serializable]
    public class GameDefs
    {
        public RulesDef rules;
        public List<BuildingDef> buildings;
        public List<UnitDef> units;
        public List<TraitDef> traits;
        /// <summary>The heroes a town can field; a hero's stats come from its nested unit def, not from <see cref="units"/>.</summary>
        public List<HeroDef> heroes;
        /// <summary>One rules block per stream (lane, team, tech); a missing block loads as an empty object.</summary>
        public LaneRules lane;
        /// <summary>The final battle's numbers (see <see cref="Siege"/>); a missing block means none of its extra rules.</summary>
        public SiegeRules siege;
        public TeamRules team;
        public TechRules tech;
        /// <summary>The gathering round's numbers (resource points, camps, haulers, Depot); a missing block turns gathering off.</summary>
        public GatherRules gather;
        /// <summary>Support round: support buildings, grit and team calls; a missing block loads with zeros (all off).</summary>
        public SupportRules support;
        public CompRules comps;
        /// <summary>loop-town: the town plan (likes, sidequests, sets, pairs, formations); null turns it off.</summary>
        public PlanRules plan;
        /// <summary>The Hero Shop's numbers, recipes and wish lists; a missing block loads as an empty object (no shop).</summary>
        public ShopRules shop;
        /// <summary>The Badlands railway; a missing block (or enabled false) means no train.</summary>
        public TrainRules train;
        /// <summary>Map events round: each family layout's event (see <see cref="MapEventSystem"/>); a missing block (or enabled false) means none.</summary>
        public MapEventRules mapEvents;
        /// <summary>Walls round: walls, gates and the layout rules (see <see cref="Walls"/>); a missing block means no walls.</summary>
        public WallRules walls;
        /// <summary>Town-wall round: the Town Wall, the tower cap, fortify, outposts and escorts (see <see cref="FortSystem"/>).</summary>
        public FortRules fort;
        public MillRules mills; // windmills on fields (gathering maps; see Mills)
        /// <summary>Personalities, morale and chat lines; a missing block loads as an empty object (no morale).</summary>
        public MoraleRules morale;
        // Market round: the live market's prices (MarketSystem) and the HUD's tunables (View/UI).
        public MarketRules market;
        public HudRules hud;
        // Loop-shop round
        /// <summary>Build paths per hero, the shelf's hand-out and the supply wagon (see <see cref="BuildPaths"/>, <see cref="SupplyWagons"/>).</summary>
        public ShopLoopRules shopLoop;
        // end loop-shop round
        /// <summary>Economy catch-up round: discount, storage, helps for heroes, level benefits (see <see cref="EconSystem"/>).</summary>
        public EconRules econ;
        /// <summary>Loss-feedback round: the end screen's "How it went" rules.</summary>
        public SummaryRules summary;
        /// <summary>Maps round: the terrain features' numbers (see <see cref="TerrainRules"/>); a missing block turns slowing and cover off.</summary>
        public MapRules maps;
        /// <summary>Factions round: read from its own file, Resources/factions.json (not defs.json); null means no factions.</summary>
        [NonSerialized] public FactionRules factions;
        /// <summary>The tutorial missions, from their own file, Resources/training.json; null means none.</summary>
        [NonSerialized] public TrainingRules training;
        /// <summary>Races round: the races and their one trait each (see <see cref="RaceSystem"/>); a missing block means everyone is human.</summary>
        public RaceRules races;
        /// <summary>Pace: the three acts, the four openings and the late things (see <see cref="PaceSystem"/>); missing or off plays as before.</summary>
        public PaceRules pace;
        public FrontierRules frontier; // content wave: Ironhorse Cut, the Wheelhouse and the storm answers (see FrontierSystem)
        public PeoplesRules peoples; // peoples round: the Ruckus and the Supply Line (see PeoplesSystem)
        /// <summary>Weather round: the weather types and their rules (see <see cref="WeatherSystem"/>); a missing block means no weather.</summary>
        public WeatherRules weather;
        /// <summary>House rules: the optional rules a match can be set up with (see <see cref="HouseRules"/>); a missing block means none.</summary>
        public HouseRulesDef houseRules;
        public GrovesRules groves; public GalleryRules galleries; // peoples round, Elves and Glacians (see GrovesAndGalleries); a missing block turns that mechanic off
        public LatticeRules lattice; // Ancient Elves
        public HandRules hand; // the Sheriff's Hand: the four powers aimed with the mouse (see SheriffsHand)
        public SightDefs sight; // the fog of war's reaches (see Sight)
        public BlindRules blind; // blind bots: how well they remember and guess (see Blind)
        public BargainRules bargains; // peoples round, Hag Covens (see Bargains); a missing block turns it off
        /// <summary>Cancelling planned buildings and demolishing finished ones (see <see cref="Demolition"/>); a missing block loads with zeros.</summary>
        public DemolishRules demolish;
        /// <summary>QA round: the bot's levels (see <see cref="BotLevels"/>); a missing block means one level, today's.</summary>
        public QaRules qa;
        public LandRules land; // land round: growing towns, woods and veins that run out, outposts' buildings
    }

    [Serializable]
    public class RulesDef
    {
        public int waveIntervalTicks, buildZoneRadius, startFood, startWood, startGold, startPopulation,
            foodPerPersonPerMinute, growthThreshold, starveIntervalTicks, capturePointRadius, captureTicks, pointGoldPerMinute,
            boardRows, boardCols, tokensPerMilitaryBuilding, enemyBuildingPathCost, builderSpeed, aggroExtraRange,
            poweredTowerSplashRadius;
        /// <summary>A marketplace trade: marketLot wood or food for marketSellGold gold, or marketBuyGold gold for
        /// marketLot wood or food; then the market waits marketCooldownTicks.</summary>
        public int marketLot, marketSellGold, marketBuyGold, marketCooldownTicks;
        /// <summary>Playtest 4: wood a town's hall gives per minute while the town has no wood building (finished or
        /// being built) and less wood than the cheapest one costs, so a wrong first build is never a dead end. 0: off.</summary>
        public int reliefWoodPerMinute;
        /// <summary>Hunger takes nobody once the town is down to this many people, so a starving town can still work its way out.</summary>
        public int starveFloor;
        /// <summary>Newly gained recruits join the board by themselves only while at least this many people would
        /// still be working afterwards.</summary>
        public int autoEnlistMinWorkers;
        /// <summary>Percent of damage a shielded lane structure takes (25 = it takes 75% less).</summary>
        public int shieldedDamagePercent;
        /// <summary>Gold the town of the attacker receives when an enemy lane tower is destroyed.</summary>
        public int towerBountyGold;

        /// <summary>The hero's respawn wait is base + perLevel x level ticks; xp is earned from enemies dying within
        /// heroXpRadius tiles (creep, hero, building); each level adds heroHpPerLevelPercent of base hp and
        /// heroDamagePerLevelPercent of base damage and heals heroLevelHealPercent.</summary>
        public int heroRespawnBaseTicks, heroRespawnPerLevelTicks, heroXpRadius, heroXpCreep, heroXpHero, heroXpBuilding,
            heroHpPerLevelPercent, heroDamagePerLevelPercent, heroLevelHealPercent;
        /// <summary>The hero's purse, kept apart from the town's gold: per creep, per hero, per lane tower, per minute.</summary>
        public int heroPurseCreep, heroPurseHero, heroPurseTower, heroPursePerMinute;
        /// <summary>Regeneration in percent of max hp per minute, in the field and inside the own build zone.</summary>
        public int heroRegenFieldPercentPerMinute, heroRegenZonePercentPerMinute;
        /// <summary>A hero within heroSaloonHealRadius tiles of an own Saloon heals fully, then waits the cooldown.</summary>
        public int heroSaloonHealRadius, heroSaloonHealCooldownTicks;
        /// <summary>A retreating hero is ready again at this health percent; a hunting hero looks this far (milli-tiles).</summary>
        public int heroReadyPercent, heroHuntReach;
        /// <summary>Creep health and damage as a percent of the unit def's.</summary>
        public int creepPercent;
        /// <summary>Ticks a hero stays the target of enemy lane towers after hitting their hero.</summary>
        public int towerAggroTicks;
        /// <summary>Total xp to be at level i+1 (first entry 0).</summary>
        public List<int> heroLevelXp;
        /// <summary>Retreat health percent for the stances Bold, Steady and Careful.</summary>
        public List<int> heroRetreatPercent;
    }

    /// <summary>category: Town, Economy, Military or Defence, the build bar tab it is on.</summary>
    [Serializable]
    public class BuildingDef
    {
        public string id, name, category;
        public int width, height, costWood, costGold, buildTicks, hp, workers, housing;
        public string requiresTerrain, produces;
        public int outputPerMinute, woodBurnPerMinute, powerRadius, growthPoints;
        public string unlocksUnit;
        public bool isIndustry, requiresPower;
        public int towerRange, towerDamage, towerCooldownTicks;
        /// <summary>0 for buildings the player places; 1 outer tower, 2 inner tower, 3 town hall. A lane structure is
        /// shielded while one with a lower tier of its owner stands.</summary>
        public int laneTier;
        public List<ModifierDef> modifiers;
        /// <summary>Stream C: the hall tier the player needs to place it; 0 (and 1) means no gate.</summary>
        public int hallTier;
        /// <summary>Stream C: the id of the tower this def is a one-way upgrade of, or "". Such a def is never placed.</summary>
        public string upgradeOf;
        /// <summary>Stream C: percents a shot gains against a creep and against a hero (negative: loses).</summary>
        public int towerCreepBonusPercent, towerHeroBonusPercent;
        /// <summary>Stream C: the tower shoots any hero in range before any creep.</summary>
        public bool towerPrefersHeroes;
        /// <summary>Support round: the town focus a support building belongs to (healer, aggressive, jungle, defensive), or empty.</summary>
        public string focus;
        /// <summary>Hero Shop: a building the match puts down itself (the Hero Shop); the player never places one.</summary>
        public bool prebuilt;
    }

    /// <summary>
    /// stat: Output, Growth, UnitDamage or TowerDamage.
    /// source: AdjacentBuilding, BuildingInRadius, TerrainInRadius or Powered.
    /// sourceId: a building id, a Terrain name, or @industry (unused for Powered).
    /// maxPercent caps the total; a negative percentEach with a negative maxPercent is a floor.
    /// </summary>
    [Serializable]
    public class ModifierDef
    {
        public string stat, source, sourceId;
        public int radius, percentEach, maxPercent;
    }

    /// <summary>targeting: Nearest or BackLine. preferredRow: Front, Middle or Back, the board row its newly gained
    /// tokens fill first.</summary>
    [Serializable]
    public class UnitDef
    {
        public string id, name;
        public int hp, damage, range, cooldownTicks, speed, splashRadius, costFood, costGold;
        public string targeting, preferredRow;
        public List<string> traits;
    }

    /// <summary>A hero: its level 1 stats are the nested unit def (cost, splash, row and traits are unused).</summary>
    [Serializable]
    public class HeroDef
    {
        public string id, name;
        public UnitDef unit;
        /// <summary>The hero's part in the team: carry, support, mage, tank or roamer.</summary>
        public string role;
        public AbilityDef ability;
        public BondDef bond;
    }

    /// <summary>stat: Hp, Damage or AttackSpeed. thresholds and percents are parallel lists.</summary>
    [Serializable]
    public class TraitDef
    {
        public string id, name, stat;
        public List<int> thresholds, percents;
    }
}
