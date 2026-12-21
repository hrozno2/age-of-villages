using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>The gathering round's numbers, read from the "gather" block of defs.json. A missing block turns gathering off.</summary>
    [Serializable]
    public class GatherRules
    {
        /// <summary>The camps: a building id and the resource ("Food", "Wood" or "Gold") its point must hold.</summary>
        public List<GatherCampDef> camps;
        /// <summary>The building id of the Depot, a second drop-off placed in any claim area.</summary>
        public string depot;
        /// <summary>Building ids that cannot be placed on a map with resource points (the old zone producers).</summary>
        public List<string> replaces;
        /// <summary>A point's richness by its tier (0 in a base, 1 just outside, 2 in the badlands, 3 by the arroyo), in percent of haulerLoad.</summary>
        public List<int> richnessPercent;
        /// <summary>Tiles either side of a point's centre tile that its camp (and a Depot) must stand within.</summary>
        public int claimRadius;
        /// <summary>Whole units one hauler carries from a point of richness 100, before the camp's output bonuses.</summary>
        public int haulerLoad;
        /// <summary>Milli-tiles a hauler walks per tick.</summary>
        public int haulerSpeed;
        /// <summary>Ticks a hauler spends at the camp filling a load.</summary>
        public int loadTicks;
        /// <summary>Ticks a hit hauler is out of work before walking back to its camp.</summary>
        public int downTicks;
        /// <summary>Milli-tiles from a drop-off's footprint at which a hauler hands its load over.</summary>
        public int deliverReach;
        /// <summary>Milli-tiles a raiding hero (focus Hunt, or a roamer) goes out of its way for an enemy camp or Depot.</summary>
        public int raidReach;
        /// <summary>Bot: it claims another point once this many of its people are idle.</summary>
        public int botFreeWorkers;
        /// <summary>Bot: it puts a Depot by a camp whose nearest drop-off is further than this many tiles.</summary>
        public int botDepotTiles;
        public int botSafeTiles;  // the bot builds no camp or Depot with an enemy within this many tiles of the point
        /// <summary>Bot: from tick [t - 1] on it saves for hall tier t (the build order, research and levels keep its price in stock); 0 or missing: never.</summary>
        public List<int> botSaveTierTicks;
        /// <summary>Whole units the builder gathers by hand in one trip, and the ticks a load takes; 0: the builder cannot (see <see cref="HandGather"/>).</summary>
        public int handLoad, handLoadTicks;
        /// <summary>Camps one point in the owner's own build zone takes (outlying points take one); 0 or 1: one.</summary>
        public int homeCampCap;
        /// <summary>A home camp's yield by its place on the point (oldest first), in percent; the last entry holds for later ones.</summary>
        public List<int> homeYieldPercent;
        /// <summary>Bot: with no free point of the kind within this many tiles of its hall it adds a camp to a home point with room; 0: only when no point is free.</summary>
        public int botStackTiles;
    }

    [Serializable]
    public class GatherCampDef
    {
        public string building, resource;
    }

    /// <summary>A fixed spot on the map a camp can be built on: its centre tile, what it yields, and its tier (richness).</summary>
    public struct ResourcePoint
    {
        public TilePos Pos;
        public Resource Kind;
        public int Tier;
    }
}
