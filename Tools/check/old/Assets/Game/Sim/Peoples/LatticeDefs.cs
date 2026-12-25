using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Ancient Elves: the "lattice" block of defs.json. A missing block turns the Lattice off. Every number is a first
    /// guess. Tiles are map tiles; ticks are match ticks; costs are whole units.
    /// </summary>
    [Serializable]
    public sealed class LatticeRules
    {
        /// <summary>The race id (in the races block) that plays the Lattice.</summary>
        public string race;
        /// <summary>What the race's card and the HUD call the mechanic, and its one-paragraph text.</summary>
        public string name, cardText;
        /// <summary>The Spire: a prebuilt 1x1 building the town raises itself (never placed from the build bar).</summary>
        public BuildingDef spire;
        /// <summary>The most Spires a town keeps.</summary>
        public int maxSpires;

        /// <summary>Two Spires at most linkTiles apart are linked; three that are all linked close a triangle, when it
        /// holds at least minAreaTiles. A Spire goes in the build zone or within linkTiles of a finished one.</summary>
        public int linkTiles, minAreaTiles;

        /// <summary>Gold a minute for every 100 tiles inside the Lattice, and the most it pays, paid every payEveryTicks.</summary>
        public int goldPer100TilesPerMinute, maxGoldPerMinute, payEveryTicks;
        /// <summary>Every mendEveryTicks a building inside regains mendPercent of its max health.</summary>
        public int mendPercent, mendEveryTicks;
        /// <summary>Percent added to the reach of towers inside.</summary>
        public int towerRangePercent;
        /// <summary>A wave fighter formed inside marches out with a shield of this percent of its max health.</summary>
        public int shieldPercent;

        /// <summary>Recall: a fallen tower inside stands again for recallTicks with recallHpPercent of its health.</summary>
        public string recallName;
        public int recallTicks, recallHpPercent, recallCooldownTicks, recallCostGold, maxFallen;

        /// <summary>The Sweep: after sweepWarningTicks a beam runs sweepLengthTiles along a lane in sweepTicks,
        /// its middle on the spot it was called on. The enemy
        /// wave fighters within sweepHalfWidth milli-tiles of it, sweepMax at most, fight for the caster for sweepTurnTicks.
        /// It starts within sweepReachTiles of a finished Spire and needs a closed triangle.</summary>
        public string sweepName;
        public int sweepReachTiles, sweepWarningTicks, sweepTicks, sweepLengthTiles, sweepHalfWidth, sweepMax, sweepTurnTicks, sweepCooldownTicks, sweepCostGold;

        /// <summary>Bot: the Spires it wants, the gold it keeps back for anything past the first triangle, how near an
        /// enemy makes it recall a tower, and the enemy fighters within a Sweep's way that make it worth it.</summary>
        public int botSpires, botReserveGold, botRecallEnemyTiles, botSweepEnemies;
    }

    /// <summary>A tower or a Spire that fell, and where.</summary>
    public sealed class FallenTower
    {
        public int Owner;
        [SaveDef(DefList.Building)] public int Def;
        public TilePos At;
        public int Lane;
    }

    /// <summary>A recalled tower: the building's id and the tick it fades.</summary>
    public sealed class TowerEcho
    {
        public int Id, EndTick;
    }

    /// <summary>What is left of a fighter's Lattice shield.</summary>
    public sealed class LatticeShield
    {
        public int UnitId, Hp, Full;
    }

    /// <summary>A Sweep under way. Lane is -1 on a map without lanes; From is the spot it was called on, in milli-tiles along the lane from the caster's end.</summary>
    public sealed class SweepBeam
    {
        public int Owner, Lane, StartTick, Turned, From;
        public Vec2i At;
    }

    /// <summary>A fighter that fights for the other side, whose it was, and the tick it goes back.</summary>
    public sealed class TurnedFighter
    {
        public int UnitId, From, EndTick;
    }

    /// <summary>Ancient Elves: what the Lattice keeps. Empty in a match without the race.</summary>
    public sealed class LatticeState
    {
        /// <summary>Per player: plays the Lattice. Empty when nobody does.</summary>
        public bool[] Plays = new bool[0];
        /// <summary>Per player: ticks until Recall and the Sweep are ready, and the gold paid so far (milli-units).</summary>
        public int[] RecallCooldown = new int[0], SweepCooldown = new int[0], GoldPaid = new int[0];
        /// <summary>Ids of the Spires still going up.</summary>
        public List<int> Raising = new List<int>();
        public List<FallenTower> Fallen = new List<FallenTower>();
        public List<TowerEcho> Echoes = new List<TowerEcho>();
        public List<LatticeShield> Shields = new List<LatticeShield>();
        public List<SweepBeam> Beams = new List<SweepBeam>();
        public List<TurnedFighter> Turned = new List<TurnedFighter>();

        // Caches, rebuilt from the buildings whenever one is placed, finished or falls.
        [NotSaved] internal int Version = int.MinValue, SpireDef = -1;
        /// <summary>Counts the rebuilds, so a view knows when to draw again.</summary>
        [NotSaved] internal int Drawn;
        /// <summary>Per player: its finished Spires, in building order.</summary>
        [NotSaved] internal List<Building>[] Spires;
        /// <summary>Per map tile: bit p is set where player p's Lattice is closed.</summary>
        [NotSaved] internal byte[] Cover;
        /// <summary>Per player: the tiles inside and the triangles closed.</summary>
        [NotSaved] internal int[] Tiles, Triangles;
    }

    /// <summary>Why a Spire, a Recall or a Sweep was refused.</summary>
    public enum LatticeResult { Ok, NotYours, OutOfMap, TooFar, EnemyBase, Occupied, WrongTerrain, Cramped, UnitInTheWay, TooMany, CannotAfford, Cooling, Open, NothingFell, NoLane }

    /// <summary>Ancient Elves: raises a Spire on the tile (see <see cref="Lattice.CheckSpire"/>).</summary>
    public sealed class RaiseSpire : Command
    {
        public TilePos At;
    }

    /// <summary>Ancient Elves: calls back the tower that fell over the tile (see <see cref="Lattice.CheckRecall"/>).</summary>
    public sealed class RecallTower : Command
    {
        public TilePos At;
    }

    /// <summary>Ancient Elves: the Sweep, from the lane point nearest the tile (see <see cref="Lattice.CheckSweep"/>).</summary>
    public sealed class SweepLane : Command
    {
        public TilePos At;
    }
}
