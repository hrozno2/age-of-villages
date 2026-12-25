using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>Maps round (see <see cref="TerrainRules"/>): Water and Mesa block every ground unit, Ford and Dune slow, Bridge
    /// crosses water, Ruins give cover, Salt is open flat. Only the Badlands-family layouts use them.</summary>
    /// Hazards round: Ice is fast to cross but poor footing for a shot, Lava burns whoever stands in it; both are walkable
    /// and neither takes a building. New kinds go at the END only (views and tests index by the number).
    public enum Terrain : byte { Dirt, Grass, Forest, Fertile, GoldVein, Water, Ford, Bridge, Mesa, Dune, Ruins, Salt, Ice, Lava }

    /// <summary>
    /// OneLane: one road between the towns with two lane towers a side and no points. ThreeLanes: the original open
    /// map. Badlands: a 128x128 map with three lanes (north trail, main street, south trail).
    /// </summary>
    /// Maps round: Splitwater, SawtoothGorge, BitterFlats and CrownMesa are Badlands-family layouts (see <see cref="BadlandsFamily"/>);
    /// their MapDef.Layout reads Badlands (so every Badlands rule applies) and MapDef.Features.Shape names the layout.
    /// Weather maps round: HoarfrostPass, ThunderheadStrand, WindscourPrairie and AshfallCaldera are family layouts too,
    /// each drawn for one kind of weather. New layouts go at the END only: saves and LAN send the number.
    public enum MapLayout : byte
    {
        OneLane, ThreeLanes, Badlands, Splitwater, SawtoothGorge, BitterFlats, CrownMesa,
        HoarfrostPass, ThunderheadStrand, WindscourPrairie, AshfallCaldera,
        // Hazards round: a snowed-in map and a night swamp, family layouts too.
        LongwinterHollow, HangmossBayou,
        // Content wave: three rail beds down a canyon, and two long roads round a gambling hall on the water.
        IronhorseCut, Wheelhouse,
        // The final battle's five-town map (see BlackSpire); not a family layout, not in the skirmish menu.
        BlackSpire,
    }

    /// <summary>A lane tower placed complete at match start: its owner, its lane, its tier (1 outer, 2 inner) and its 2x2 origin.</summary>
    public struct LaneTowerSite
    {
        public int Owner, Tier;
        /// <summary>Index into <see cref="MapDef.Lanes"/>; 0 on OneLane, which has no lane list.</summary>
        public int Lane;
        public TilePos Origin;
    }

    /// <summary>A neutral camp's site: its centre tile and its kind's id in lane.campKinds.</summary>
    public struct CampSite
    {
        public TilePos Pos;
        public string Kind;
    }

    /// <summary>One lane: tile centres from player 0's hall plaza to player 1's, in walking order.</summary>
    public sealed class LaneDef
    {
        public TilePos[] Waypoints;
        /// <summary>The seats whose towns the waypoints start and end at.</summary>
        public int A, B = 1;
    }

    /// <summary>Static terrain and landmark layout of a match. Tiles are row-major: index = y * Width + x.</summary>
    public sealed class MapDef
    {
        public MapLayout Layout;
        /// <summary>Per town hall, the team its seat plays for; null on every map with two (each its own).</summary>
        public int[] Teams;
        public int Width, Height;
        public Terrain[] Tiles;
        /// <summary>Goes up whenever a tile of a running match's map becomes another kind (a tree felled or grown), for caches
        /// read within the same tick; it says nothing about any other map.</summary>
        [NotSaved] internal int TileChanges;
        /// <summary>Origin tile of each 3x3 town hall.</summary>
        public TilePos[] TownHalls;
        public TilePos[] Points;
        /// <summary>Lane towers built at match start; never null. Order: owner, then lane, then outer before inner.</summary>
        public LaneTowerSite[] LaneTowers;
        /// <summary>The lanes, hall to hall; never null. Empty on OneLane and ThreeLanes. Badlands: 0 north trail, 1 main street, 2 south trail.</summary>
        public LaneDef[] Lanes;
        /// <summary>The arroyo's centre line, end to end; never null. Badlands: (8,119) to (119,8). Empty on OneLane and ThreeLanes.</summary>
        public TilePos[] Arroyo;
        /// <summary>Neutral camps; null or empty on OneLane and ThreeLanes. Badlands: two small and one large per wedge, the boss in the arroyo. Not saved: the
        /// match's own camps are (LaneState.Camps), and an older save's still name the boss the core game no longer has.</summary>
        [NotSaved] public CampSite[] Camps;
        /// <summary>Spots camps are built on (gathering round); null or empty on OneLane and ThreeLanes.</summary>
        public ResourcePoint[] ResourcePoints;
        /// <summary>Maps round: the terrain features and named points of a Badlands-family layout; null on every other map.</summary>
        public MapFeatures Features;

        /// <summary>The core game's map: it has no boss. Where a camp stands on the boss's mirror spot, one like it takes the
        /// boss's place, so both towns have as many; else the spot stays empty.</summary>
        public MapDef WithoutBoss()
        {
            if (Camps == null) return this;
            var m = (MapDef)MemberwiseClone();
            var camps = new List<CampSite>();
            foreach (var c in Camps)
            {
                string kind = c.Kind;
                if (kind == BadlandsFamily.Boss) kind = Array.Find(Camps, t => t.Pos.X == Width - 1 - c.Pos.X && t.Pos.Y == Height - 1 - c.Pos.Y).Kind;
                if (kind != null && kind != BadlandsFamily.Boss) camps.Add(new CampSite { Pos = c.Pos, Kind = kind });
            }
            m.Camps = camps.ToArray();
            return m;
        }

        /// <summary>The same map with a copy of its tiles, for a match that changes them.</summary>
        internal MapDef WithOwnTiles() { var m = (MapDef)MemberwiseClone(); m.Tiles = (Terrain[])Tiles.Clone(); return m; }

        public bool InBounds(int x, int y) { return x >= 0 && y >= 0 && x < Width && y < Height; }

        public Terrain At(int x, int y) { return Tiles[y * Width + x]; }
    }
}
