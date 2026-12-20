using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>The land round's numbers, the "land" block of defs.json. A missing block turns the round off; the one-lane
    /// and three-lane maps never use it.</summary>
    [Serializable]
    public class LandRules
    {
        /// <summary>The build zone's radius in tiles by town hall tier, tier 1 first (see <see cref="TownGrowth"/>).</summary>
        public List<int> townRadius;

        /// <summary>Wood in one forest tile, in whole units; 0 turns the woods and sites that run out off.</summary>
        public int treeWood;
        /// <summary>What a site holds, in whole units, by its point's tier (0 in a town). A wood site's amount is shared
        /// by the forest tiles within siteRadius of its point, each holding treeWood to treeWoodMax.</summary>
        public List<int> siteAmount;
        public int siteRadius, treeWoodMax;
        /// <summary>Percent of a load a spent site in a town still gives: its gold vein, its wood. And any food site once
        /// its herd is gone: a field, which lasts for ever.</summary>
        public int homeSpentPercent, fieldPercent;
        /// <summary>What a used-up site outside the town still gives, in percent of a load, for good (the owner's rule: no camp is wasted).</summary>
        public int spentYieldPercent;
        /// <summary>Whole food a minute a food site nobody works gains back, up to its full amount.</summary>
        public int wildFoodPerMinute;
        /// <summary>How far from a Lumber camp's centre its people go for a tree, in tiles.</summary>
        public int chopReach;
        /// <summary>Felled tiles turn into open ground together, this many ticks apart (every path is worked out again then).</summary>
        public int clearEveryTicks;
        /// <summary>The player is warned when this percent of a site is left.</summary>
        public int warnPercent;
        /// <summary>Bot: a Lumber camp site must have this much wood in reach; with less than this in reach of its camps it looks for a new one.</summary>
        public int botWoodInReach;
        /// <summary>Bot: how far from its hall it puts a Lumber camp, in tiles.</summary>
        public int botWoodTiles;
        /// <summary>Outposts and the buildings round them.</summary>
        public OutworkRules outworks;
    }

    /// <summary>The land round's mutable state: what is left in each site and which trees are cut. Off (and out of the
    /// checksum) on every map but the Badlands family.</summary>
    public sealed class LandState
    {
        public bool On;
        /// <summary>Per resource point: milli-units left in its vein or herd, and what it held at the start; for a wood
        /// point both are 0 and TreeWood says what each forest tile of its site holds.</summary>
        public int[] PointLeft = new int[0], PointFull = new int[0], TreeWood = new int[0];
        /// <summary>The forest tiles somebody has cut from, in the order first touched, and the milli-units taken.</summary>
        public List<int> Cut = new List<int>(), Taken = new List<int>();
        /// <summary>Felled tiles still drawn as forest by the paths: they turn into open ground together.</summary>
        public List<int> Fallen = new List<int>();
        public int ClearTimer;
        /// <summary>A running hash of every change to Cut and Taken, for the checksum.</summary>
        public int Hash;
        /// <summary>Trees felled since the start, and how often the terrain changed (the view's cue).</summary>
        public int Felled, Version;
        /// <summary>Milli-units taken from the ground, per player and resource (player * 3 + resource - 1): inside the own build zone, and outside it.</summary>
        public int[] Home = new int[6], Away = new int[6];

        // Worked out from the map and the lists above.
        [NotSaved] internal int[] Record, Full;
    }
}
