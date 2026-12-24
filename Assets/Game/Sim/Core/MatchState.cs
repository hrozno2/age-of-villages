using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    public enum Resource : byte { None, Food, Wood, Gold }
    public enum Stat : byte { Output, Growth, UnitDamage, TowerDamage }
    public enum Winner : byte { None, Player0, Player1, Draw, Player2, Player3, Player4 }
    public enum HeroMode : byte { Lane, Fight, Retreat, Defend, Dead, Recall, Heal, Rotate, Group, Jungle }
    public enum HeroStance : byte { Bold, Steady, Careful }
    public enum HeroFocus : byte { Push, Hunt, Points, Guard }

    /// <summary>Everything that changes during a match. Plain data; only systems and command handlers write it.</summary>
    public sealed class MatchState
    {
        public int Tick;
        public PlayerState[] Players;
        public List<Building> Buildings;
        public List<Unit> Units;
        public CapturePoint[] Points;
        public Builder[] Builders;
        /// <summary>Teams, focus and fallen towns of a match with more than two seats; empty with two (see <see cref="SeatSystem"/>).</summary>
        public SeatState Seats = new SeatState();
        /// <summary>Heroes per player, 1..<see cref="Teams.MaxSize"/>.</summary>
        public int TeamSize;

        // One state object per stream, created in CreateState, never null.
        public LaneState Lane;
        public TeamState Team;
        public TechState Tech;
        /// <summary>The gathering round's haulers and tallies; empty on maps without resource points.</summary>
        public GatherState Gather = new GatherState();
        /// <summary>Support round: support buildings, grit and team calls; never null.</summary>
        public SupportState Support;
        public ShopState Shop;
        /// <summary>Personalities, morale and chat; empty off Badlands.</summary>
        public MoraleState Morale;
        /// <summary>Town-wall round: Town Walls, fortified camps, outposts' alerts and escorts; empty off Badlands.</summary>
        public FortState Fort = new FortState();
        /// <summary>loop-town: the town plan's likes, sidequests, sets and pairs; see <see cref="TownPlan"/>.</summary>
        public PlanState Plan = new PlanState();
        /// <summary>Economy catch-up round: discount, storage, point yields and the helps; empty off Badlands.</summary>
        public EconState Econ = new EconState();
        /// <summary>Loss-feedback round: what the end screen's summary reads; out of the checksum (see <see cref="MatchStats"/>).</summary>
        public StatsState Stats = new StatsState();
        /// <summary>campaign-sim: the first-wave boost a campaign battle gave; empty otherwise (see <see cref="CampaignMatchHook"/>).</summary>
        public BoostState Boost = new BoostState();
        /// <summary>Campaign: the battle's goal as it stands; untouched unless the setup names a mission (see <see cref="BattleMissions"/>).</summary>
        public BattleMissionState Mission = new BattleMissionState();
        /// <summary>Objectives lane: the map objective's rounds and the random events; off unless the setup names one.</summary>
        public ObjectiveState Objective = new ObjectiveState();
        /// <summary>Factions round: who plays which faction, and what the factions keep track of (see <see cref="FactionSystem"/>).</summary>
        public FactionState Faction = new FactionState();
        /// <summary>Races round: per player, the index of its race in the race rules, or -1; empty when no player's race has a trait (see <see cref="RaceSystem"/>).</summary>
        public int[] Races = new int[0];
        /// <summary>Peoples round: each people's signature mechanic (see <see cref="PeoplesSystem"/>): the Ruckus meter and the Supply Line's roads and freights.</summary>
        public PeoplesState Peoples = new PeoplesState();
        /// <summary>Content wave: the Night Freight, the Wheel and the storm answers (see <see cref="FrontierSystem"/>).</summary>
        public FrontierState Frontier = new FrontierState();
        public LandState Land = new LandState(); // land round: what is left in the ground; off on the old maps
        public GrovesState Groves = new GrovesState(); public GalleryState Galleries = new GalleryState(); // peoples round, Elves and Glacians: empty unless the race plays (see GrovesAndGalleries)
        public LatticeState Lattice = new LatticeState(); // Ancient Elves
        public HandState Hand = new HandState(); // the Sheriff's Hand: off unless the setup asks for it (see SheriffsHand)
        public BargainState Bargains = new BargainState(); // peoples round, Hag Covens: empty unless the race plays (see Bargains)
        /// <summary>Weather round: the weather definition currently active (see <see cref="WeatherSystem"/>). Set by <see cref="WeatherSystem.Init"/>; null for clear/no weather, and rebuilt from the save's weather id.</summary>
        [NotSaved] public WeatherDef Weather;
        /// <summary>House rules: which ones this match plays and what they keep (see <see cref="AgeOfVillages.Sim.HouseRules"/>); untouched in a match with none.</summary>
        public HouseRuleState HouseRules = new HouseRuleState();
        /// <summary>Weather mechanics round: the gust blowing and the lightning strikes so far; untouched unless the weather has wind or lightning.</summary>
        public StormState Storm = new StormState();
        /// <summary>The tutorial mission playing (see <see cref="TrainingSystem"/>); untouched in any other match.</summary>
        public TrainingState Training = new TrainingState();
        /// <summary>Buildings being torn down by their owners (see <see cref="Demolition"/>); empty in matches without it.</summary>
        public DemolishState Demolish = new DemolishState();
        // Weather mechanics round: copies of unit defs with the weather's speed and range in them (see WeatherSystem.Stats).
        [NotSaved] internal List<KeyValuePair<UnitDef, UnitDef>> WeatherDefs;
        /// <summary>
        /// TeamSize per player, player 0's first (see <see cref="Teams"/>); never null, and so is none of its entries.
        /// </summary>
        public HeroState[] Heroes;
        public Winner Winner;
        /// <summary>Next id handed to a building or unit. Ids start at 1; 0 means "none".</summary>
        public int NextEntityId;
        public MapDef Map;
        public Occupancy Occupancy;
        public SimRandom Rng;

        // Flow fields for MovementSystem, built from Occupancy, buildings and the static map, and rebuilt when
        // Occupancy.Version changes. Derived from checksummed state, so it is left out of the checksum.
        [NotSaved] internal FlowFieldCache FlowFields;

        // Which open tiles hang together, for Placement: derived from Occupancy and the wall grid and cached by
        // Occupancy.Version, so left out of the checksum.
        [NotSaved] internal OpenGround Open;

        // Damage buffers CombatSystem reuses each tick; empty between ticks, so left out of the checksum.
        [NotSaved] internal CombatSystem.CombatScratch Combat;

        [NotSaved] Vec2i[] places = new Vec2i[0];

        /// <summary>
        /// Where each unit stands now, by index into Units: side by side, for a loop in which nearly every unit is too far
        /// off to be looked at any closer. One array, filled anew by every call.
        /// </summary>
        internal Vec2i[] Places()
        {
            if (places.Length < Units.Count) places = new Vec2i[Units.Count * 2];
            for (int i = 0; i < Units.Count; i++) places[i] = Units[i].Pos;
            return places;
        }

        // What BuilderSystem's search for a way writes into, a number for each tile; rewritten before use, so left out of the checksum.
        [NotSaved] internal int[] WayFrom, WayQueue;

        // How far each unit can hit a hauler, for GatherSystem.Raids; rewritten each tick, so left out of the checksum.
        [NotSaved] internal long[] RaidSq;

        // Per-player buffers EconomySystem reuses each tick; rewritten before use, so left out of the checksum.
        [NotSaved] internal EconomyScratch Economy;

        // The generators PowerSystem found running this tick; refilled each tick, so left out of the checksum.
        [NotSaved] internal List<Building> Running;

        // Walls round: where the wall pieces stand and each town's closed ring, derived from Buildings and Occupancy and
        // cached by its version, so left out of the checksum. Null on maps without lanes.
        [NotSaved] internal WallGrid WallGrid;
    }

    public sealed class PlayerState
    {
        /// <summary>Milli-units (1 food = 1000).</summary>
        public int Food, Wood, Gold;
        public int Population, PopulationCap, Enlisted;
        public int GrowthProgress, StarveProgress;
        /// <summary>Food eaten but not yet taken off the stock, in 1/600 of a milli-unit, so no meal is lost to rounding.</summary>
        public int FoodRemainder;
        /// <summary>0..Points.Length-1 is a capture point; Points.Length is the enemy town; Points.Length+1 home. See <see cref="Targets"/>.</summary>
        public int TargetId;
        /// <summary>Length rows x cols; unit def index, or -1 when empty.</summary>
        [SaveDef(DefList.Unit)] public int[] BoardSlots;
        public bool[] SlotActive;
        /// <summary>Entity id of the living unit fielded from each slot, or 0.</summary>
        public int[] SlotUnitId;
        public int WaveCountdown;
        public bool Resigned;
        /// <summary>Per unit def: the tokens the town owned when automatic enlisting last looked.</summary>
        [SaveByDef(DefList.Unit)] public int[] TokensSeen;
        /// <summary>Per unit def: newly gained tokens still waiting to join the board (too few workers to spare).</summary>
        [SaveByDef(DefList.Unit)] public int[] HeldBack;
        /// <summary>
        /// True once the player has set any building's workers by hand. From then on a worker freed by hand stays free:
        /// untouched buildings fill only when they open and from people new to work. See <see cref="EconomySystem"/>.
        /// </summary>
        public bool WorkersSetByHand;
        /// <summary>Population - Enlisted (never below 0) at the last economy step, to tell how many are new to work.</summary>
        public int WorkersSeen;
        /// <summary>Market round: how far this town's own buying has pushed the wood and food prices, in 1/100 percent
        /// (negative after selling); drifts back to 0. See <see cref="MarketSystem"/>.</summary>
        public int MarketWood, MarketFood;
    }

    /// <summary>One hero of a town's team apart from its unit: level, xp, purse, respawn and what it is doing.</summary>
    public sealed class HeroState
    {
        public int Owner;
        /// <summary>Position in <see cref="MatchState.Heroes"/>.</summary>
        public int Index;
        /// <summary>Position within the owner's team, 0..TeamSize-1.</summary>
        public int Slot;
        /// <summary>The lane the hero belongs to; its unit carries the same lane.</summary>
        public int Lane;
        /// <summary>The final battle: percent on hp and damage all match long (the same as SeatState.Guard, which the checksum has); 0 else.</summary>
        public int Guard;
        /// <summary>Index into the defs' heroes.</summary>
        [SaveDef(DefList.Hero)] public int Def;
        /// <summary>Entity id of the living hero unit, or 0 while dead.</summary>
        public int UnitId;
        public int Level = 1, Xp;
        /// <summary>Milli-gold, kept apart from the town's gold.</summary>
        public int Purse;
        /// <summary>Purse earned by the minute but not yet added, so no income is lost to rounding.</summary>
        public int PurseRemainder;
        /// <summary>Ticks until the hero respawns; 0 while alive.</summary>
        public int RespawnTicks;
        /// <summary>Regeneration carried between ticks, so none is lost to rounding.</summary>
        public int RegenRemainder;
        public int SaloonCooldown;
        /// <summary>Ticks left in which enemy lane towers pick this hero out.</summary>
        public int AggroTicks;
        /// <summary>The target id the hero heads for; see <see cref="Targets"/>.</summary>
        public int Goal;
        public HeroMode Mode;
        public HeroStance Stance = HeroStance.Steady;
        public HeroFocus Focus;
        /// <summary>Hero Shop: the items the hero owns (indexes into shop.items), in order bought; checksummed by ShopSystem.</summary>
        [SaveDef(DefList.Item)] public List<int> Items = new List<int>();
    }

    public sealed class Building
    {
        public int Id, Owner;
        [SaveDef(DefList.Building)] public int Def;
        public TilePos Origin;
        public int Hp;
        /// <summary>Ticks of work done; complete when at least the def's buildTicks.</summary>
        public int BuildProgress;
        public bool Complete;
        /// <summary>People working here this tick: Assigned while it is complete and, if it needs power, powered; else 0.</summary>
        public int Workers;
        /// <summary>People the town has put on this building, 0..its def's workers. They are not free for others.</summary>
        public int Assigned;
        /// <summary>
        /// True once the player has set Assigned with <see cref="SetWorkers"/>; it then no longer fills itself, until
        /// <see cref="AutoWorkers"/> clears it.
        /// </summary>
        public bool HandSet;
        /// <summary>True once an untouched building has taken its first workers (when finished and able to work).</summary>
        public bool Opened;
        /// <summary>The core game: the player marked it Priority (<see cref="SetPriority"/>), so it is staffed before the
        /// town's other buildings, from their people if need be.</summary>
        public bool Priority;
        public bool Powered;
        /// <summary>Ticks until a watchtower can fire, or a marketplace can trade, again.</summary>
        public int Cooldown;
        /// <summary>The core game: the hero this tower last shot at (unit id, 0 for none) and how often in a row (see StreamStats.TowerShot).</summary>
        public int RampUnit, RampShots;
        /// <summary>Production carried between ticks, in 1/(workers*100*600) of a milli-unit, so no output is lost to rounding.</summary>
        public int OutputRemainder;
        /// <summary>Wood burn carried between ticks, in 1/600 of a milli-unit, so no burn is lost to rounding.</summary>
        public int BurnRemainder;
        /// <summary>For a lane tower, the lane of its site; 0 for every other building.</summary>
        public int Lane;
        /// <summary>Whole wood and gold its owner paid to place it: what the core game's refunds are a share of.</summary>
        public int PaidWood, PaidGold;
    }

    public sealed class Unit
    {
        public int Id, Owner;
        /// <summary>Index into the defs' units; for a camp monster (<see cref="Camps.Neutral"/>), into lane.campUnits; -1 for a hero.</summary>
        [SaveDef(DefList.CampUnit, When = nameof(Owner), Is = Camps.Neutral), SaveDef(DefList.Unit)] public int Def;
        public int Slot;
        public Vec2i Pos;
        public int Hp, MaxHp, Damage, CooldownTicks, Cooldown;
        public int TargetEntityId;
        /// <summary>Id of the enemy building on the tile this unit's path steps to next, which it waits at; else 0.</summary>
        public int Blocker;
        /// <summary>True for a town's hero: Def and Slot are -1 and its stats come from <see cref="UnitStats"/>.</summary>
        public bool IsHero;
        /// <summary>For a hero unit, the index of its state in <see cref="MatchState.Heroes"/>; -1 for every other unit.</summary>
        public int HeroIndex = -1;
        /// <summary>
        /// The lane the unit belongs to (see <see cref="Lanes.OfSlot"/>); 0 on maps without lanes. A hero's is its
        /// HeroState's lane.
        /// </summary>
        public int Lane;
        // Stream B fields
        /// <summary>Ticks the unit can neither move nor attack.</summary>
        public int StunTicks;
        /// <summary>The core game: the hits that still jump to a second enemy (see StreamAncients).</summary>
        public int Sparks;
        // end stream B
        // Stream C fields
        /// <summary>A creep's max hp and damage before research (checksummed by TechSystem); 0 for a hero, and for a
        /// unit spawned outside a wave until research first rescales it.</summary>
        public int PlainMaxHp, PlainDamage;
        /// <summary>A wave creep's star, 1..3 (checksummed by TechSystem); 0 for anything else.</summary>
        public int Star;
        // end stream C
        /// <summary>The core game: what it carries from its door's neighbours, a bit for each pair (see StreamNeighbours.Gifts).</summary>
        public int Gifts;
        /// <summary>The core game: the kind of damage that hurt it last, for the colour of the number over it. No rule reads it.</summary>
        [NotSaved] public DamageKind LastHit;
    }

    public sealed class CapturePoint
    {
        public int Id;
        public TilePos Pos;
        /// <summary>Owning player, or -1.</summary>
        public int Owner;
        public int Progress;
        /// <summary>Player currently capturing, or -1.</summary>
        public int Capturer;
        /// <summary>Gold owed to the owner but not yet paid, in 1/600 of a milli-unit, so no payout is lost to rounding.</summary>
        public int GoldRemainder;
    }

    public sealed class Builder
    {
        public int Owner;
        public Vec2i Pos;
        public List<BuildOrder> Queue;

        /// <summary>The resource point the builder gathers from by hand, plus one; 0 for none (see <see cref="HandGather"/>).</summary>
        public int HandPoint;
        /// <summary>Milli-units in the builder's arms and what they are, and the ticks spent on the next load.</summary>
        public int HandCarry, HandTimer;
        public Resource HandKind;

        // Path cache for BuilderSystem, rebuilt when the head order or Occupancy.Version changes.
        // Derived from the fields above and the command history, so it is left out of the checksum.
        internal List<TilePos> Path;
        internal int PathIndex, PathBuildingId, PathVersion;
    }

    public struct BuildOrder
    {
        [SaveDef(DefList.Building)] public int Def;
        public TilePos Origin;
        public int BuildingId;
    }
}
