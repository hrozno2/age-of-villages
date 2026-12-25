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
        /// <summary>Hazards round. Percent of its speed a ground unit has on ice (130: a third faster; 0 or 100: no change), and
        /// percent of its damage a ranged attacker (range of coverMinRange or more) deals while it stands on ice (0 or 100: all).</summary>
        public int iceSpeedPercent, iceRangedDamagePercent;
        /// <summary>Flow-field cost of entering an ice or a lava tile (0 reads as 1). Lava's is high, so fields go round it
        /// unless crossing saves that many tiles of walking.</summary>
        public int icePathCost, lavaPathCost;
        /// <summary>Damage lava does to a unit standing in it, per second, dealt every lavaBurnEveryTicks ticks (0: no burn).</summary>
        public int lavaDamagePerSecond, lavaBurnEveryTicks;
        /// <summary>The owner's decisions (23 Dec): the layouts the setup offers, by their enum names, in picker order; the
        /// rest stay in the game, saved for later. Empty or missing: every layout of <see cref="MapCatalog.Menu"/>.</summary>
        public System.Collections.Generic.List<string> offered;
        /// <summary>Each map's own weather (not picked in the setup): a layout's enum name and a weather id ("" for clear).</summary>
        public System.Collections.Generic.List<MapWeather> weather;
    }

    /// <summary>One map's own weather (see <see cref="MapRules.weather"/>).</summary>
    [Serializable]
    public class MapWeather
    {
        public string map, weather;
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
            return EnterCost(d, map.Tiles[i], hauler);
        }

        /// <summary>The same for a kind of terrain.</summary>
        internal static int EnterCost(GameDefs d, Terrain t, bool hauler)
        {
            if (t < Terrain.Water) return t == Terrain.Forest && !hauler ? 2 : 1;
            var r = d.maps;
            switch (t)
            {
                case Terrain.Water:
                case Terrain.Mesa: return Impassable;
                case Terrain.Dune: return r != null && r.dunePathCost > 0 ? r.dunePathCost : 1;
                case Terrain.Ford: return r != null && r.fordPathCost > 0 ? r.fordPathCost : 1;
                case Terrain.Ruins: return r != null && r.ruinsPathCost > 0 ? r.ruinsPathCost : 1;
                case Terrain.Ice: return r != null && r.icePathCost > 0 ? r.icePathCost : 1;
                case Terrain.Lava: return r != null && r.lavaPathCost > 0 ? r.lavaPathCost : 1;
                default: return 1;
            }
        }

        /// <summary>Water or mesa on the tile (false off the map and on a map without features).</summary>
        public static bool Blocks(MatchState s, TilePos t)
        {
            var f = s.Map.Features;
            return f != null && f.AnyBlockedNow && s.Map.InBounds(t.X, t.Y) && f.BlockedAt(t.X, t.Y);
        }

        /// <summary>
        /// Whether a move from one tile to the next is barred by terrain: the next tile is blocked, or a diagonal cuts a
        /// blocked corner (as for buildings). A unit standing on a blocked tile (pushed or pulled there) may always move.
        /// </summary>
        public static bool BlocksStep(MatchState s, TilePos from, TilePos to)
        {
            var f = s.Map.Features;
            if (f == null || !f.AnyBlockedNow || Blocks(s, from)) return false;
            if (Blocks(s, to)) return true;
            return to.X != from.X && to.Y != from.Y && (Blocks(s, new TilePos(to.X, from.Y)) || Blocks(s, new TilePos(from.X, to.Y)));
        }

        /// <summary>A living unit on water or mesa (put there by a pull or a push).</summary>
        public static bool Stranded(MatchState s, Unit u)
        {
            return s.Map.Features != null && s.Map.Features.AnyBlockedNow && Blocks(s, new TilePos(u.Pos.X / Geo.Tile, u.Pos.Y / Geo.Tile));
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
            if (f == null || !f.AnyBlockedNow) return true;
            if (Geo.DistSq(from, aim) <= (long)range * range) return true;
            return LineClear(s, from, aim);
        }

        /// <summary>The straight segment enters no blocked tile and cuts no blocked corner (sampled every 100 milli-tiles).</summary>
        public static bool LineClear(MatchState s, Vec2i from, Vec2i to)
        {
            var f = s.Map.Features;
            if (f == null || !f.AnyBlockedNow) return true;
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
            if (f == null || def == null || d.maps == null || StreamLate.Flies(s, d, u)) return def;
            int tx = u.Pos.X / Geo.Tile, ty = u.Pos.Y / Geo.Tile;
            if (!s.Map.InBounds(tx, ty)) return def;
            var t = s.Map.At(tx, ty);
            int pct = t == Terrain.Dune ? d.maps.duneSpeedPercent : t == Terrain.Ford ? d.maps.fordSpeedPercent : 0;
            if (t == Terrain.Ice) { pct = d.maps.iceSpeedPercent; if (pct == 100) return def; } // hazards round: ice is faster
            else if (pct >= 100) return def;
            if (pct <= 0) return def;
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
                if (c >= 0 && BridgeHolder(s, c) == Sides.TeamOf(s, victim.Owner)) pct = r.bridgeCoverPercent;
            }
            if (pct <= 0 || pct >= 100) return damage;
            return (int)((long)damage * pct / 100);
        }

        // ---------------- Hazards round: ice and lava ----------------

        /// <summary>Lava on the tile (false off the map and on a map without any).</summary>
        public static bool Lava(MatchState s, TilePos t)
        {
            var f = s.Map.Features;
            return f != null && f.AnyLava && s.Map.InBounds(t.X, t.Y) && s.Map.At(t.X, t.Y) == Terrain.Lava;
        }

        /// <summary>
        /// Whether the straight walk from one point to the other touches lava (sampled every 100 milli-tiles, both ends
        /// included). A hero whose way ahead does takes a flow field instead, which counts lava at its path cost: round
        /// it when that is cheaper, across it when the crossing is a real shortcut. Always false on a map without lava.
        /// </summary>
        public static bool Scorches(MatchState s, Vec2i from, Vec2i to)
        {
            var f = s.Map.Features;
            if (f == null || !f.AnyLava) return false;
            const int Sample = 100;
            long dx = to.X - from.X, dy = to.Y - from.Y;
            long dist = HeroRoute.Isqrt(dx * dx + dy * dy);
            for (long t = 0; ; t += Sample)
            {
                if (t > dist) t = dist;
                var p = dist == 0 ? from : new Vec2i(from.X + (int)(dx * t / dist), from.Y + (int)(dy * t / dist));
                if (Lava(s, new TilePos(p.X / Geo.Tile, p.Y / Geo.Tile))) return true;
                if (t >= dist) return false;
            }
        }

        /// <summary>The share (percent, 0 to 100) of a hazard's harm a unit's gear turns away: a hero's items' hazardWardPercent, summed.</summary>
        public static int Ward(MatchState s, GameDefs d, Unit u)
        {
            if (!u.IsHero) return 0;
            int w = ShopSystem.HazardWardPercent(d, Teams.Of(s, u));
            return w < 0 ? 0 : w > 100 ? 100 : w;
        }

        /// <summary>
        /// Lava burns: every lavaBurnEveryTicks ticks each living unit standing on a lava tile (creeps, heroes, builders
        /// and camp monsters alike) is queued its share of lavaDamagePerSecond, less its gear's ward. One tile lookup a
        /// unit; nothing at all on a map without lava. Called by CombatSystem before the tick's damage is applied.
        /// </summary>
        public static void Burn(MatchState s, GameDefs d, int[] unitDamage)
        {
            var f = s.Map.Features;
            var r = d.maps;
            if (f == null || !f.AnyLava || r == null || r.lavaDamagePerSecond <= 0) return;
            int every = r.lavaBurnEveryTicks > 0 ? r.lavaBurnEveryTicks : 1;
            if (s.Tick % every != 0) return;
            int burn = r.lavaDamagePerSecond * every / WeatherSystem.TicksPerSecond;
            if (burn < 1) burn = 1;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (u.Hp <= 0) continue;
                int tx = u.Pos.X / Geo.Tile, ty = u.Pos.Y / Geo.Tile;
                if (!s.Map.InBounds(tx, ty) || s.Map.At(tx, ty) != Terrain.Lava) continue;
                int ward = Ward(s, d, u);
                unitDamage[i] += ward <= 0 ? burn : burn * (100 - ward) / 100;
            }
        }

        /// <summary>
        /// Poor footing: a ranged attacker (range of coverMinRange or more) standing on ice deals only
        /// iceRangedDamagePercent of its damage; a hero's ward gives that share of the loss back. Unchanged off ice.
        /// </summary>
        public static int Footing(MatchState s, GameDefs d, Unit attacker, UnitDef def, int damage)
        {
            var f = s.Map.Features;
            var r = d.maps;
            if (f == null || !f.AnyIce || r == null || def == null || def.range < r.coverMinRange) return damage;
            int pct = r.iceRangedDamagePercent;
            if (pct <= 0 || pct >= 100) return damage;
            int tx = attacker.Pos.X / Geo.Tile, ty = attacker.Pos.Y / Geo.Tile;
            if (!s.Map.InBounds(tx, ty) || s.Map.At(tx, ty) != Terrain.Ice) return damage;
            pct += (100 - pct) * Ward(s, d, attacker) / 100;
            return (int)((long)damage * pct / 100);
        }

        /// <summary>The hazard numbers a match divides by or counts with must make sense.</summary>
        internal static void Validate(GameDefs d, System.Collections.Generic.List<string> errors)
        {
            var r = d.maps;
            if (r == null) return;
            if (r.iceSpeedPercent < 0 || r.iceSpeedPercent > 300) errors.Add("maps.iceSpeedPercent is " + r.iceSpeedPercent + "; it must be 0 to 300");
            if (r.iceRangedDamagePercent < 0 || r.iceRangedDamagePercent > 100) errors.Add("maps.iceRangedDamagePercent is " + r.iceRangedDamagePercent + "; it must be 0 to 100");
            if (r.icePathCost < 0 || r.lavaPathCost < 0) errors.Add("maps.icePathCost and maps.lavaPathCost must be at least 0");
            if (r.lavaPathCost > 100) errors.Add("maps.lavaPathCost is " + r.lavaPathCost + "; it must be at most 100");
            if (r.lavaDamagePerSecond < 0 || r.lavaBurnEveryTicks < 0) errors.Add("maps.lavaDamagePerSecond and maps.lavaBurnEveryTicks must be at least 0");
            if (r.lavaDamagePerSecond > 0 && r.lavaBurnEveryTicks < 1) errors.Add("maps.lavaBurnEveryTicks must be at least 1 while lava burns");
            if (d.shop != null && d.shop.items != null)
                foreach (var it in d.shop.items)
                    if (it != null && (it.hazardWardPercent < 0 || it.hazardWardPercent > 100)) errors.Add("shop item '" + it.id + "' has hazardWardPercent " + it.hazardWardPercent + "; it must be 0 to 100");
        }

        /// <summary>
        /// Which team holds the crossing (an index into MapFeatures.Crossings; a player with two seats): the one side with living units on its tiles while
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
                // Bit 1: team 0 is on it (player 0 with two seats); bit 2: team 1.
                for (int c = 0; c < n; c++) f.Holders[c] = 0;
                int w = s.Map.Width;
                for (int i = 0; i < s.Units.Count; i++)
                {
                    var u = s.Units[i];
                    int team = Sides.TeamOf(s, u.Owner);
                    if (u.Hp <= 0 || team < 0 || team > 1) continue;
                    int tx = u.Pos.X / Geo.Tile, ty = u.Pos.Y / Geo.Tile;
                    if (!s.Map.InBounds(tx, ty)) continue;
                    int c = f.BridgeAt[ty * w + tx];
                    if (c >= 0) f.Holders[c] |= 1 << team;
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
