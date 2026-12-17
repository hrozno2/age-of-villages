using System;

namespace AgeOfVillages.Sim
{
    /// <summary>Maps round: the "maps" block of defs.json, the numbers of the terrain features. A missing block (zeros) turns
    /// slowing and cover off and keeps path costs at 1; water and mesa block either way.</summary>
    [Serializable]
    public class MapRules
    {
        /// <summary>Percent of its speed a ground unit keeps on a dune or in a ford (0 or 100: no slowing).</summary>
        public int duneSpeedPercent, fordSpeedPercent;
        /// <summary>Flow-field cost of entering a dune, ford or ruins tile (open ground costs 1, forest 2; 0 reads as 1).</summary>
        public int dunePathCost, fordPathCost, ruinsPathCost;
        /// <summary>Percent of a ranged attacker's damage a unit takes standing in ruins, or on a bridge its side holds (0: no cover).</summary>
        public int ruinsCoverPercent, bridgeCoverPercent;
        /// <summary>An attacker with at least this range (milli-tiles) counts as ranged for cover.</summary>
        public int coverMinRange;
    }

    /// <summary>
    /// Maps round: what the terrain features do. Water and mesa block every ground unit (movement, flow fields, straight
    /// walks, haulers and building sites); fords and dunes slow a unit standing on them and cost more to path through;
    /// ruins, and a bridge its side holds, cover a unit from ranged attackers. A bridge is held by the one side with
    /// living units on it while the other has none. Every rule is a no-op on a map without <see cref="MapFeatures"/>, so
    /// OneLane, ThreeLanes and Badlands play exactly as before. Ints only.
    /// </summary>
    public static class TerrainRules
    {
        public const int Impassable = -1;

        /// <summary>Water and mesa: no ground unit enters.</summary>
        public static bool IsBlocking(Terrain t) { return t == Terrain.Water || t == Terrain.Mesa; }

        /// <summary>No building goes on water, fords, bridges, mesa, dunes or ruins (salt flats are fine).</summary>
        public static bool Unbuildable(Terrain t) { return t >= Terrain.Water && t != Terrain.Salt; }

        /// <summary>
        /// Flow-field cost of entering tile i: 2 in forest (1 for a hauler) and 1 on other old ground, exactly as before;
        /// the rules' costs on dunes, fords and ruins; Impassable on water and mesa.
        /// </summary>
        public static int EnterCost(GameDefs d, MapDef map, int i, bool hauler)
        {
            var t = map.Tiles[i];
            if (t < Terrain.Water) return t == Terrain.Forest && !hauler ? 2 : 1;
            var r = d.maps;
            switch (t)
            {
                case Terrain.Water:
                case Terrain.Mesa: return Impassable;
                case Terrain.Dune: return r != null && r.dunePathCost > 0 ? r.dunePathCost : 1;
                case Terrain.Ford: return r != null && r.fordPathCost > 0 ? r.fordPathCost : 1;
                case Terrain.Ruins: return r != null && r.ruinsPathCost > 0 ? r.ruinsPathCost : 1;
                default: return 1;
            }
        }

        /// <summary>Water or mesa on the tile (false off the map and on a map without features).</summary>
        public static bool Blocks(MatchState s, TilePos t)
        {
            var f = s.Map.Features;
            return f != null && f.AnyBlocked && s.Map.InBounds(t.X, t.Y) && f.BlockedAt(t.X, t.Y);
        }

        /// <summary>
        /// Whether a move from one tile to the next is barred by terrain: the next tile is blocked, or a diagonal cuts a
        /// blocked corner (as for buildings). A unit standing on a blocked tile (pushed or pulled there) may always move.
        /// </summary>
        public static bool BlocksStep(MatchState s, TilePos from, TilePos to)
        {
            var f = s.Map.Features;
            if (f == null || !f.AnyBlocked || Blocks(s, from)) return false;
            if (Blocks(s, to)) return true;
            return to.X != from.X && to.Y != from.Y && (Blocks(s, new TilePos(to.X, from.Y)) || Blocks(s, new TilePos(from.X, to.Y)));
        }

        /// <summary>A living unit on water or mesa (put there by a pull or a push).</summary>
        public static bool Stranded(MatchState s, Unit u)
        {
            return s.Map.Features != null && s.Map.Features.AnyBlocked && Blocks(s, new TilePos(u.Pos.X / Geo.Tile, u.Pos.Y / Geo.Tile));
        }

        /// <summary>Walks a stranded unit straight toward the nearest open tile (4-connected search, ties up, right, down, left).</summary>
        public static void WadeOut(MatchState s, Unit u, int speed)
        {
            const int R = 8, N = 2 * R + 1;
            var start = new TilePos(u.Pos.X / Geo.Tile, u.Pos.Y / Geo.Tile);
            int found = -1;
            // Rings of growing Chebyshev radius; within a ring the first in scan order wins.
            for (int r = 1; r <= R && found < 0; r++)
                for (int dy = -r; dy <= r && found < 0; dy++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r) continue;
                        int x = start.X + dx, y = start.Y + dy;
                        if (!s.Map.InBounds(x, y) || s.Map.Features.BlockedAt(x, y) || s.Occupancy.BuildingAt(new TilePos(x, y)) != 0) continue;
                        found = (dy + R) * N + dx + R;
                        break;
                    }
            if (found < 0) return;
            var to = Geo.TileCenter(new TilePos(start.X + found % N - R, start.Y + found / N - R));
            long ddx = to.X - u.Pos.X, ddy = to.Y - u.Pos.Y;
            long dist = HeroRoute.Isqrt(ddx * ddx + ddy * ddy);
            if (dist <= 0) return;
            long step = Math.Max(1, Math.Min(dist, speed));
            u.Pos = new Vec2i(u.Pos.X + (int)(ddx * step / dist), u.Pos.Y + (int)(ddy * step / dist));
        }

        /// <summary>
        /// Whether a unit should chase its target straight on: always when in range or on an open map; otherwise only when
        /// the straight line to it crosses no water or mesa (else it keeps to its field, round by the crossing).
        /// </summary>
        public static bool Engage(MatchState s, Vec2i from, Vec2i aim, int range)
        {
            var f = s.Map.Features;
            if (f == null || !f.AnyBlocked) return true;
            if (Geo.DistSq(from, aim) <= (long)range * range) return true;
            return LineClear(s, from, aim);
        }

        /// <summary>The straight segment enters no blocked tile and cuts no blocked corner (sampled every 100 milli-tiles).</summary>
        public static bool LineClear(MatchState s, Vec2i from, Vec2i to)
        {
            var f = s.Map.Features;
            if (f == null || !f.AnyBlocked) return true;
            const int Sample = 100;
            long dx = to.X - from.X, dy = to.Y - from.Y;
            long dist = HeroRoute.Isqrt(dx * dx + dy * dy);
            if (dist <= 0) return true;
            var prev = new TilePos(from.X / Geo.Tile, from.Y / Geo.Tile);
            for (long t = Sample; ; t += Sample)
            {
                if (t > dist) t = dist;
                var p = new Vec2i(from.X + (int)(dx * t / dist), from.Y + (int)(dy * t / dist));
                var tile = new TilePos(p.X / Geo.Tile, p.Y / Geo.Tile);
                if (tile.X != prev.X || tile.Y != prev.Y)
                {
                    if (BlocksStep(s, prev, tile)) return false;
                    prev = tile;
                }
                if (t == dist) return true;
            }
        }

        /// <summary>The unit's def with its speed cut on a dune or in a ford (one shared copy per def and percent); else the def.</summary>
        public static UnitDef Slowed(MatchState s, GameDefs d, Unit u, UnitDef def)
        {
            var f = s.Map.Features;
            if (f == null || def == null || d.maps == null) return def;
            int tx = u.Pos.X / Geo.Tile, ty = u.Pos.Y / Geo.Tile;
            if (!s.Map.InBounds(tx, ty)) return def;
            var t = s.Map.At(tx, ty);
            int pct = t == Terrain.Dune ? d.maps.duneSpeedPercent : t == Terrain.Ford ? d.maps.fordSpeedPercent : 0;
            if (pct <= 0 || pct >= 100) return def;
            int speed = (int)((long)def.speed * pct / 100);
            if (speed < 1) speed = 1;
            var cache = f.Slow;
            for (int i = 0; i < cache.Count; i++) if (ReferenceEquals(cache[i].Key, def) && cache[i].Value.speed == speed) return cache[i].Value;
            var copy = new UnitDef
            {
                id = def.id, name = def.name, hp = def.hp, damage = def.damage, range = def.range, cooldownTicks = def.cooldownTicks,
                speed = speed, splashRadius = def.splashRadius, costFood = def.costFood, costGold = def.costGold,
                targeting = def.targeting, preferredRow = def.preferredRow, traits = def.traits,
            };
            if (cache.Count > 512) cache.Clear();
            cache.Add(new System.Collections.Generic.KeyValuePair<UnitDef, UnitDef>(def, copy));
            return copy;
        }

        /// <summary>
        /// A ranged attacker's damage to a unit standing in ruins, or on a bridge its own side holds, cut to the rules'
        /// percent; unchanged otherwise (and on every map without features).
        /// </summary>
        public static int Cover(MatchState s, GameDefs d, Unit attacker, UnitDef def, Unit victim, int damage)
        {
            var f = s.Map.Features;
            var r = d.maps;
            if (f == null || r == null || def == null || def.range < r.coverMinRange) return damage;
            int tx = victim.Pos.X / Geo.Tile, ty = victim.Pos.Y / Geo.Tile;
            if (!s.Map.InBounds(tx, ty)) return damage;
            var t = s.Map.At(tx, ty);
            int pct = 0;
            if (t == Terrain.Ruins) pct = r.ruinsCoverPercent;
            else if (t == Terrain.Bridge)
            {
                int c = f.BridgeAt[ty * s.Map.Width + tx];
                if (c >= 0 && BridgeHolder(s, c) == victim.Owner) pct = r.bridgeCoverPercent;
            }
            if (pct <= 0 || pct >= 100) return damage;
            return (int)((long)damage * pct / 100);
        }

        /// <summary>
        /// Who holds the crossing (an index into MapFeatures.Crossings): the one side with living units on its tiles while
        /// the other has none; -1 for nobody, a contested one, a ford or a map without features. Worked out once a tick.
        /// </summary>
        public static int BridgeHolder(MatchState s, int crossing)
        {
            var f = s.Map.Features;
            if (f == null || crossing < 0 || crossing >= f.Crossings.Length || !f.Crossings[crossing].Bridge) return -1;
            if (!ReferenceEquals(f.HolderState, s) || f.HolderTick != s.Tick)
            {
                f.HolderState = s;
                f.HolderTick = s.Tick;
                int n = f.Crossings.Length;
                // Bit 1: player 0 is on it; bit 2: player 1.
                for (int c = 0; c < n; c++) f.Holders[c] = 0;
                int w = s.Map.Width;
                for (int i = 0; i < s.Units.Count; i++)
                {
                    var u = s.Units[i];
                    if (u.Hp <= 0 || u.Owner < 0 || u.Owner > 1) continue;
                    int tx = u.Pos.X / Geo.Tile, ty = u.Pos.Y / Geo.Tile;
                    if (!s.Map.InBounds(tx, ty)) continue;
                    int c = f.BridgeAt[ty * w + tx];
                    if (c >= 0) f.Holders[c] |= 1 << u.Owner;
                }
            }
            int bits = f.Holders[crossing];
            return bits == 1 ? 0 : bits == 2 ? 1 : -1;
        }

        /// <summary>The index of the crossing with this id, or -1.</summary>
        public static int CrossingIndex(MapDef map, string id)
        {
            var f = map.Features;
            if (f == null) return -1;
            for (int i = 0; i < f.Crossings.Length; i++) if (f.Crossings[i].Id == id) return i;
            return -1;
        }
    }
}
