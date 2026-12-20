using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Peoples round, Glacians: the "galleries" block of defs.json. A missing block turns the Ice Galleries off. Every
    /// number is a first guess. Tiles are map tiles; ticks are match ticks; costs are whole units.
    /// </summary>
    [Serializable]
    public sealed class GalleryRules
    {
        /// <summary>The race id (in the races block) that plays the Ice Galleries.</summary>
        public string race;
        /// <summary>What the race's card and the HUD call the mechanic, and its one-paragraph text.</summary>
        public string name, cardText;
        /// <summary>The Gallery Mouth: a prebuilt 1x1 building the town digs itself (never placed from the build bar).</summary>
        public BuildingDef mouth;
        /// <summary>The most mouths a town keeps.</summary>
        public int maxMouths;

        /// <summary>A hero that stays within a tile of one spot for surveyTicks surveys it; a mouth may be dug within
        /// surveyRadius tiles of a surveyed spot (or inside the town's build zone). The town keeps its newest maxSurveys.</summary>
        public int surveyTicks, surveyRadius, maxSurveys;

        /// <summary>A retreating hero or a hauler within enterReachTiles of a mouth goes under for travelTicks and comes
        /// up at the mouth nearest where it is going, when that saves at least minGainTiles of walking.</summary>
        public int travelTicks, enterReachTiles, minGainTiles;

        /// <summary>Sinkhole: within sinkholeReachTiles of an own mouth; a crater of sinkholeRadius tiles for sinkholeTicks
        /// where enemies keep sinkholeSpeedPercent of their speed, and enemy wall pieces on it fall.</summary>
        public string sinkholeName;
        public int sinkholeReachTiles, sinkholeRadius, sinkholeTicks, sinkholeSpeedPercent, sinkholeCooldownTicks, sinkholeCostGold;

        /// <summary>Deep Winter: for deepWinterTicks the enemy's units on the enemy's half, and its haulers, move as in the
        /// weather with this id.</summary>
        public string deepWinterName, deepWinterWeather;
        public int deepWinterTicks, deepWinterCooldownTicks, deepWinterCostGold;

        /// <summary>Bot: the mouths it keeps, how far behind its forward hero the forward one goes, the enemies in reach
        /// that make a Sinkhole worth it, and the gold it keeps back.</summary>
        public int botMouths, botBehindTiles, botSinkholeEnemies, botReserveGold;
    }

    /// <summary>A spot a hero stood on long enough: mouths may be dug round it.</summary>
    public sealed class Survey
    {
        public int Owner;
        public TilePos At;
    }

    /// <summary>Someone under way between two mouths. Kind 0: a hero (Id is its index in the heroes); 1: a hauler (Id is its id).</summary>
    public sealed class GalleryTrip
    {
        public int Kind, Id, Owner, From, To, TicksLeft;
    }

    public sealed class Crater
    {
        public int Owner;
        public TilePos At;
        public int TicksLeft;
    }

    /// <summary>Peoples round, Glacians: what the Ice Galleries keep. Empty in a match without the race.</summary>
    public sealed class GalleryState
    {
        /// <summary>Per player: plays the Ice Galleries. Empty when nobody does.</summary>
        public bool[] Plays = new bool[0];
        /// <summary>Per player: ticks until Sinkhole and Deep Winter are ready, ticks of Deep Winter left over the
        /// player's enemies, and the trips its heroes and haulers have made.</summary>
        public int[] SinkholeCooldown = new int[0], WinterCooldown = new int[0], WinterTicks = new int[0], Trips = new int[0];
        /// <summary>Per hero: the tile it is standing about and for how many ticks.</summary>
        public int[] StandX = new int[0], StandY = new int[0], Stood = new int[0];
        public List<Survey> Surveys = new List<Survey>();
        /// <summary>Ids of the mouths still being dug.</summary>
        public List<int> Digs = new List<int>();
        public List<GalleryTrip> TripsNow = new List<GalleryTrip>();
        public List<Crater> Craters = new List<Crater>();

        // Caches, rebuilt from the state above and the buildings.
        /// <summary>Per player: its complete mouths, in building order.</summary>
        [NotSaved] internal List<Building>[] Mouths;
        [NotSaved] internal int MouthVersion = int.MinValue, MouthDef = -1, CraterCount = -1;
        /// <summary>Per map tile: 0, or 1 + the player whose crater it is.</summary>
        [NotSaved] internal byte[] CraterAt;
        [NotSaved] internal Vec2i[] Halls;
        [NotSaved] internal int WinterMove = int.MinValue, WinterWork;
    }

    /// <summary>Why a mouth, a Sinkhole or Deep Winter was refused.</summary>
    public enum GalleryResult { Ok, NotYours, OutOfMap, NotSurveyed, EnemyBase, Occupied, WrongTerrain, Cramped, UnitInTheWay, TooMany, CannotAfford, Cooling, TooFar }

    /// <summary>Glacians: digs a Gallery Mouth on the tile (see <see cref="Galleries.CheckMouth"/>).</summary>
    public sealed class DigMouth : Command
    {
        public TilePos At;
    }

    /// <summary>Glacians: collapses the ground round the tile (see <see cref="Galleries.CheckSinkhole"/>).</summary>
    public sealed class Sinkhole : Command
    {
        public TilePos At;
    }

    /// <summary>Glacians: Deep Winter over the enemy's half (see <see cref="Galleries.CheckWinter"/>).</summary>
    public sealed class DeepWinter : Command
    {
    }
}
