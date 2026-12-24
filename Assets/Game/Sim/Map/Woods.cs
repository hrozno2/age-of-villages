using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// The core game: natural woods. The generator lays the wood at home as a rectangle and each wood outside as a square
    /// ring; here every one of them grows again from one tree, a neighbour at a time as the seed says, to as many trees as it
    /// had. A wood keeps off trails, water, towers, camps, and the open ground where a camp is built. Every tree moves together
    /// with its mirror tree, so both towns have the same woods. Only for the mirrored maps with resource points.
    /// </summary>
    public static class Woods
    {
        // How far a wood reaches from its spot, in tiles, squared (a Lumber Camp cuts 7 tiles far), and the one at home from its middle.
        const int Reach = 42, HomeReach = 26;
        // The first Town Wall runs along this row and column (fort.wallGap tiles from the hall); trees on it are cleared away.
        const int TownWall = 28;

        public static void Grow(MapDef map, int seed)
        {
            if (map.Layout != MapLayout.Badlands || map.ResourcePoints == null) return;
            var rng = new SimRandom((uint)seed * 2654435761u ^ 0x5F0E57u);
            for (int i = 0; i < map.ResourcePoints.Length / 2; i++) // the other half are the mirrors
                if (map.ResourcePoints[i].Kind == Resource.Wood) Grow(map, map.ResourcePoints[i], rng);
        }

        static void Grow(MapDef map, ResourcePoint spot, SimRandom rng)
        {
            int n = map.Width, last = map.Tiles.Length - 1;
            bool home = spot.Tier == 0;
            var middle = new TilePos(spot.Pos.X - 1, spot.Pos.Y + 4); // of the wood at home: the camp stands beside it
            var ground = new HashSet<int>();
            var old = new List<int>();
            for (int i = 0; i <= last; i++)
            {
                if (Far(spot.Pos, i, n) > Reach || Far(spot.Pos, last - i, n) <= Reach || (home && Far(middle, i, n) > HomeReach) || !MayStand(map, i, home)) continue;
                ground.Add(i);
                if (map.Tiles[i] == Terrain.Forest) old.Add(i);
            }
            if (old.Count == 0) return;

            var wood = new HashSet<int>();
            // At home it grows from its middle, so that the way to the trees stays as long as it was; outside from any tree.
            var edge = new List<int> { home ? middle.Y * n + middle.X : old[rng.Next(old.Count)] };
            while (wood.Count < old.Count && edge.Count > 0)
            {
                int k = rng.Next(edge.Count), t = edge[k];
                edge[k] = edge[edge.Count - 1];
                edge.RemoveAt(edge.Count - 1);
                if (!wood.Add(t)) continue;
                foreach (int next in new[] { t - 1, t + 1, t - n, t + n })
                    if (ground.Contains(next) && !wood.Contains(next)) edge.Add(next);
            }

            // A tree that is not in the new wood changes places with open ground that is.
            old.RemoveAll(wood.Remove);
            var open = new List<int>(wood);
            open.Sort();
            for (int k = 0; k < open.Count; k++)
            {
                var bare = map.Tiles[open[k]];
                map.Tiles[open[k]] = map.Tiles[last - open[k]] = Terrain.Forest;
                map.Tiles[old[k]] = map.Tiles[last - old[k]] = bare;
            }
        }

        static int Far(TilePos p, int tile, int n)
        {
            int dx = tile % n - p.X, dy = tile / n - p.Y;
            return dx * dx + dy * dy;
        }

        // Trees stay where they are allowed already; new ones keep off everything the generator keeps its scrub off.
        static bool MayStand(MapDef map, int tile, bool home)
        {
            var t = map.Tiles[tile];
            int n = map.Width, x = tile % n, y = tile / n;
            if (home ? !MapCanvas.InZone(x, y) : x <= TownWall && y <= TownWall) return false; // the wood at home stays at home, the others outside
            if (t == Terrain.Forest) return true;
            if (t != Terrain.Grass && t != Terrain.Salt && t != Terrain.Dune) return false;
            for (int l = 0; l < map.Lanes.Length; l++) if (LaneCorridor.Contains(map, l, x, y, home ? 2 : 4)) return false;
            if (map.Arroyo.Length > 0 && System.Math.Abs(x + y - (n - 1)) <= 5) return false;
            foreach (var p in map.ResourcePoints) if (System.Math.Abs(x - p.Pos.X) <= 2 && System.Math.Abs(y - p.Pos.Y) <= 2) return false;
            foreach (var c in map.Camps) if (Far(c.Pos, tile, n) <= 25) return false;
            foreach (var o in map.LaneTowers) if (x >= o.Origin.X - 1 && x <= o.Origin.X + 2 && y >= o.Origin.Y - 1 && y <= o.Origin.Y + 2) return false;
            for (int k = 0; k < 9; k++)
            {
                int sx = x + k % 3 - 1, sy = y + k / 3 - 1;
                if (!map.InBounds(sx, sy)) continue;
                var by = map.At(sx, sy);
                if (by >= Terrain.Water && by <= Terrain.Mesa || by >= Terrain.Ice) return false;
            }
            return true;
        }
    }
}
