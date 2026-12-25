using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Peoples round, Elves: the "groves" block of defs.json. A missing block turns the Standing Groves off. Every
    /// number is a first guess. Amounts per minute are whole units; tiles are map tiles; ticks are match ticks.
    /// </summary>
    [Serializable]
    public sealed class GrovesRules
    {
        /// <summary>The race id (in the races block) that plays the Standing Groves.</summary>
        public string race;
        /// <summary>What the race's card and the HUD call the mechanic, and its one-paragraph text.</summary>
        public string name, cardText;

        /// <summary>A resting wood building (nobody assigned) is paid for every Forest tile this many tiles round it.</summary>
        public int groveRadius;
        /// <summary>Wood per standing tile per minute, and the most tiles a town is paid for.</summary>
        public int woodPerTilePerMinute, maxTiles;
        /// <summary>Water and ford tiles this many tiles round the hall pay food per tile per minute, up to maxWaterTiles.</summary>
        public int waterRadius, foodPerWaterTilePerMinute, maxWaterTiles;
        /// <summary>The trickle is paid every this many ticks.</summary>
        public int payEveryTicks;

        /// <summary>Regrow: its name, wait, the patch's radius (1 = 3x3), and how far from an own building it reaches.</summary>
        public string regrowName;
        public int regrowCooldownTicks, regrowRadius, regrowReachTiles;
        /// <summary>Percent of its speed an enemy keeps on a tile this town regrew (0 or 100: no slowing).</summary>
        public int thicketSpeedPercent;

        /// <summary>Strike camp: the building categories that can move, the wood it costs, the ticks to pack and to roll one
        /// tile, and the percent of its health (and of its building work) it arrives with.</summary>
        public string strikeName;
        public List<string> strikeCategories;
        public int strikeCostWood, strikePackTicks, strikeTicksPerTile, strikeHealthPercent;

        /// <summary>Bot: it rests a wood building once the grove would pay this percent of botWorkedWoodPerMinute (0: never).</summary>
        public int botRestPercent, botWorkedWoodPerMinute;
        /// <summary>Bot: it regrows in front of a lane tower with an enemy this close, and strikes a support building's
        /// camp below this health percent with an enemy this close.</summary>
        public int botRegrowEnemyTiles, botStrikeHpPercent, botStrikeEnemyTiles;
    }

    /// <summary>One tile a town regrew: its index in the map's tiles and who planted it.</summary>
    public sealed class GroveTile
    {
        public int Index, Owner;
    }

    /// <summary>One building on the road: where it left, and the ticks until it reaches its new site.</summary>
    public sealed class CampMove
    {
        public int BuildingId, Owner;
        public TilePos From;
        public int TicksLeft, Total;
    }

    /// <summary>Peoples round, Elves: what the Standing Groves keep. Empty in a match without the race.</summary>
    public sealed class GrovesState
    {
        /// <summary>Per player: plays the Standing Groves. Empty when nobody does.</summary>
        public bool[] Plays = new bool[0];
        /// <summary>Per player: ticks until Regrow is ready, the trickle not yet paid (in 1/600 of a milli-unit per
        /// tick-of-pay), and the wood and food the grove has paid so far (milli-units).</summary>
        public int[] RegrowCooldown = new int[0], WoodRemainder = new int[0], FoodRemainder = new int[0], WoodPaid = new int[0], FoodPaid = new int[0];
        public List<GroveTile> Regrown = new List<GroveTile>();
        public List<CampMove> Moves = new List<CampMove>();

        // Caches, rebuilt from the state above, the buildings and the map.
        /// <summary>Per player: the standing tiles and water tiles the town is paid for now.</summary>
        [NotSaved] public int[] Standing = new int[0], Water = new int[0];
        [NotSaved] internal int CountKey = int.MinValue, Applied, TerrainVersion;
        /// <summary>Per map tile: 0, or 1 + the player who regrew it.</summary>
        [NotSaved] internal byte[] Thicket;
        [NotSaved] internal int[] Stamp;
        [NotSaved] internal int StampNow;
        /// <summary>Copies of unit defs with a thicket's, a crater's or Deep Winter's speed in them (see GrovesAndGalleries.Slowed).</summary>
        [NotSaved] internal List<KeyValuePair<UnitDef, UnitDef>> SlowDefs;
    }

    /// <summary>Why a Regrow was refused.</summary>
    public enum RegrowResult { Ok, NotYours, Cooling, OutOfMap, TooFar, EnemyBase, NoGround }

    /// <summary>Why a strike camp was refused; BadSite carries the placement rules' reason.</summary>
    public enum StrikeResult { Ok, NotYours, NotMovable, Busy, CannotAfford, SameSite, UnitInTheWay, BadSite }

    /// <summary>Elves: plants a patch of forest round the tile (see <see cref="Groves.CheckRegrow"/>).</summary>
    public sealed class Regrow : Command
    {
        public TilePos At;
    }

    /// <summary>Elves: packs one of the player's support buildings and rolls it to a new site (see <see cref="Groves.CheckStrike"/>).</summary>
    public sealed class StrikeCamp : Command
    {
        public int BuildingId;
        public TilePos Origin;
    }
}
