using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>A named spot on a map for other systems to use (map objectives, events, hints): "mid", "ford1", "northPass".</summary>
    public struct MapPoint
    {
        public string Id;
        public TilePos Pos;
    }

    /// <summary>A crossing of a river: a bridge or a ford, its tiles and its named point. Bridges can be held (see <see cref="TerrainRules.BridgeHolder"/>).</summary>
    public sealed class Crossing
    {
        public string Id;
        public bool Bridge;
        /// <summary>The lane it carries, or -1 for a side crossing off every lane.</summary>
        public int Lane = -1;
        public TilePos Centre;
        /// <summary>Its tiles, row-major indices into MapDef.Tiles, in ascending order.</summary>
        public int[] Tiles;
    }

    /// <summary>
    /// Maps round: what a Badlands-family layout adds to its MapDef. The layout's id, its named points and crossings,
    /// and per-tile lookups made once from the tiles (blocked, slow and cover), so the rules ask in O(1). Static for the
    /// match and made again from the layout and seed, so none of it is in the checksum or a save.
    /// </summary>
    public sealed class MapFeatures
    {
        /// <summary>The exact layout (MapDef.Layout reads Badlands for all of the family).</summary>
        public MapLayout Shape;
        /// <summary>Which of the generator's tries made this map (0 the first; -1 the plain fallback with no seed variation).</summary>
        public int Variant;
        public MapPoint[] Points = new MapPoint[0];
        public Crossing[] Crossings = new Crossing[0];
        /// <summary>Per tile: water or mesa (no ground unit enters).</summary>
        public bool[] Blocked;
        /// <summary>True when any tile is blocked, so the rules can skip line checks on open maps.</summary>
        public bool AnyBlocked;
        /// <summary>Per tile: the index into Crossings of the bridge on it, or -1.</summary>
        public short[] BridgeAt;
        /// <summary>Hazards round: true when the map has any lava (any ice), so the rules skip their lookups on maps without.</summary>
        public bool AnyLava, AnyIce;
        int width;
        /// <summary>Map events round: the layout's events (see <see cref="MapEventSites"/>); never null, empty on a layout without.</summary>
        public MapEventSite[] Events = new MapEventSite[0];
        /// <summary>Map events round: per tile, shut by a closure event right now (null: nothing is). Laid from the match's
        /// state by MapEventSystem.Sync, for the state that asked last; read by <see cref="BlockedAt"/>.</summary>
        public bool[] Shut;
        [NotSaved] internal object ShutFor;
        internal int ShutKey;
        /// <summary>Per site, a closure's tiles; made on first use.</summary>
        [NotSaved] internal int[][] EventZones;
        /// <summary>Anything blocked now: water, mesa or a strip an event has shut.</summary>
        public bool AnyBlockedNow { get { return AnyBlocked || Shut != null; } }

        // Speed copies by (def, percent), as Signatures.Faster keeps them; derived, so outside the checksum and the
        // save (hazards round: a def with two copies, snow and ice, was the same def twice in a save, which it refuses).
        [NotSaved] internal readonly List<KeyValuePair<UnitDef, UnitDef>> Slow = new List<KeyValuePair<UnitDef, UnitDef>>();
        // Bridge holders, worked out once a tick for the state that asked last.
        // (Neither is saved: a save refused the state's own reference, so no match with a held bridge could be saved.)
        [NotSaved] internal object HolderState;
        [NotSaved] internal int HolderTick = -1;
        internal int[] Holders;

        /// <summary>Fills the lookups from the map's tiles; called once by the generator.</summary>
        public void Index(MapDef map)
        {
            width = map.Width;
            int n = map.Width * map.Height;
            Blocked = new bool[n];
            BridgeAt = new short[n];
            AnyBlocked = false; AnyLava = false; AnyIce = false;
            for (int i = 0; i < n; i++)
            {
                Blocked[i] = TerrainRules.IsBlocking(map.Tiles[i]);
                if (Blocked[i]) AnyBlocked = true;
                if (map.Tiles[i] == Terrain.Lava) AnyLava = true;
                else if (map.Tiles[i] == Terrain.Ice) AnyIce = true;
                BridgeAt[i] = -1;
            }
            for (int c = 0; c < Crossings.Length; c++)
            {
                if (!Crossings[c].Bridge) continue;
                foreach (int t in Crossings[c].Tiles) BridgeAt[t] = (short)c;
            }
            Holders = new int[Crossings.Length];
        }

        /// <summary>The named point's tile; false when the layout has no point of that id.</summary>
        public bool TryPoint(string id, out TilePos pos)
        {
            for (int i = 0; i < Points.Length; i++)
                if (Points[i].Id == id) { pos = Points[i].Pos; return true; }
            pos = default(TilePos);
            return false;
        }

        /// <summary>Whether the tile (on the map) is water or mesa, or shut by an event.</summary>
        public bool BlockedAt(int x, int y) { int i = y * width + x; return Blocked[i] || (Shut != null && Shut[i]); }
    }
}
