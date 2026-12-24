using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>houseRules.stream.groves: the Elves' Groves in the core game (see <see cref="StreamElves"/>).</summary>
    [Serializable]
    public class StreamGroveRules
    {
        /// <summary>The people, the mechanic's name and its words on the setup's card.</summary>
        public string race, name, cardText;
        /// <summary>The Grove's building (one of stream.places), and how many a town may have.</summary>
        public string building;
        public int most;
        /// <summary>Least and most tiles from the middle of a trail.</summary>
        public int clearTiles, trailTiles;
        /// <summary>Every everyTicks each soldier of the town within healReach gets healPercent of its health back.</summary>
        public int healReach, healPercent, everyTicks;
    }

    /// <summary>
    /// Elves: Groves. A cheap building by a trail on the town's own side of the map that grows by itself, without the builder; the town's soldiers beside one heal,
    /// and enemy soldiers that pass attack it.
    /// </summary>
    public static class StreamElves
    {
        public static StreamGroveRules Rules(GameDefs d) { return d.houseRules != null && d.houseRules.stream != null ? d.houseRules.stream.groves : null; }

        /// <summary>Whether this building def is the Grove.</summary>
        public static bool IsGrove(GameDefs d, int def) { var r = Rules(d); return r != null && d.buildings[def].id == r.building; }

        /// <summary>How many Groves the player may have.</summary>
        public static int Most(MatchState s, GameDefs d, int player)
        {
            int most = Rules(d).most;
            foreach (var o in BuildBoard.Picks(s, d, player)) most += o.groveMore;
            return most;
        }

        /// <summary>The player's Groves, finished or going up.</summary>
        public static int Count(MatchState s, GameDefs d, int player)
        {
            int n = 0;
            foreach (var b in s.Buildings) if (b.Owner == player && b.Hp > 0 && IsGrove(d, b.Def)) n++;
            return n;
        }

        /// <summary>A Grove goes by a trail, nearer to the own hall than to any enemy's.</summary>
        internal static PlacementResult CheckPlace(MatchState s, GameDefs d, int player, int def, TilePos origin)
        {
            if (!IsGrove(d, def)) return PlacementResult.Ok;
            var r = Rules(d);
            var at = Middle(d, def, origin);
            long own = Geo.DistSq(at, Geo.TileCenter(s.Map.TownHalls[player])), off = TrailDistSq(s, at);
            if (off < Sq(r.clearTiles * Geo.Tile) || off > Sq(r.trailTiles * Geo.Tile)) return PlacementResult.NeedsTrail;
            for (int p = 0; p < s.Players.Length; p++)
                if (Sides.Hostile(s, p, player) && Geo.DistSq(at, Geo.TileCenter(s.Map.TownHalls[p])) <= own) return PlacementResult.NeedsTrail;
            return PlacementResult.Ok;
        }

        static long Sq(long v) { return v * v; }

        /// <summary>The middle of a building with its corner here.</summary>
        public static Vec2i Middle(GameDefs d, int def, TilePos o)
        {
            return new Vec2i(o.X * Geo.Tile + d.buildings[def].width * Geo.Tile / 2, o.Y * Geo.Tile + d.buildings[def].height * Geo.Tile / 2);
        }

        // Square of the distance to the middle line of the nearest trail.
        static long TrailDistSq(MatchState s, Vec2i at)
        {
            long best = long.MaxValue;
            foreach (var lane in s.Map.Lanes)
                for (int k = 0; k + 1 < lane.Waypoints.Length; k++)
                {
                    var a = Geo.TileCenter(lane.Waypoints[k]);
                    var b = Geo.TileCenter(lane.Waypoints[k + 1]);
                    long dx = b.X - a.X, dy = b.Y - a.Y, l2 = Math.Max(1, dx * dx + dy * dy);
                    long t = Math.Max(0, Math.Min(1000, ((at.X - a.X) * dx + (at.Y - a.Y) * dy) * 1000 / l2));
                    best = Math.Min(best, Geo.DistSq(at, new Vec2i((int)(a.X + dx * t / 1000), (int)(a.Y + dy * t / 1000))));
                }
            return best;
        }

        // Groves on their way up: buildTicks and they stand.
        static void Grow(MatchState s, GameDefs d, int ticks)
        {
            foreach (var b in s.Buildings)
            {
                if (b.Complete || b.Hp <= 0 || !IsGrove(d, b.Def)) continue;
                int all = Math.Max(1, d.buildings[b.Def].buildTicks), step = Math.Min(ticks, all - b.BuildProgress);
                b.BuildProgress += step;
                b.Hp = Math.Min(TownTech.MaxHp(s, d, b), b.Hp + TownTech.MaxHp(s, d, b) * step / all);
                b.Complete = b.BuildProgress >= all;
            }
        }

        /// <summary>Every pulse: Groves grow, and each hurt soldier beside a finished Grove of its town heals; two Groves heal no more than one.</summary>
        public static void Step(MatchState s, GameDefs d)
        {
            var r = Rules(d);
            if (r == null || r.everyTicks < 1 || s.Tick % r.everyTicks != 0) return;
            Grow(s, d, r.everyTicks);
            foreach (var u in s.Units)
            {
                if (u.IsHero || u.Hp <= 0 || u.Hp >= u.MaxHp || u.Owner < 0 || u.Owner >= s.Players.Length || !ByGrove(s, d, u)) continue;
                int heal = Math.Min(u.MaxHp - u.Hp, Math.Max(1, u.MaxHp * r.healPercent / 100));
                u.Hp += heal;
                s.HouseRules.GroveHealed[u.Owner] += heal;
            }
        }

        /// <summary>Whether a finished Grove of the soldier's town stands within healReach of it.</summary>
        public static bool ByGrove(MatchState s, GameDefs d, Unit u)
        {
            foreach (var b in s.Buildings)
                if (b.Owner == u.Owner && b.Complete && b.Hp > 0 && IsGrove(d, b.Def) && Geo.DistSq(Middle(d, b.Def, b.Origin), u.Pos) <= Sq(Rules(d).healReach)) return true;
            return false;
        }

        /// <summary>The index in s.Buildings of the nearest enemy Grove a unit with nothing else to fight attacks, or -1.</summary>
        internal static int GroveTarget(MatchState s, GameDefs d, Unit u, UnitDef def, long reach, bool defending, List<int> avoid)
        {
            if (defending || !Stream.On(s)) return -1;
            long best = reach * reach, rangeSq = (long)def.range * def.range;
            int found = -1;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Hp <= 0 || !IsGrove(d, b.Def) || !Sides.Hostile(s, b.Owner, u.Owner)) continue;
                var aim = MovementSystem.NearestPoint(d, b, u.Pos);
                long dist = Geo.DistSq(u.Pos, aim);
                if (dist >= best || (avoid != null && HeroAi.UnderTower(s, d, avoid, aim))) continue;
                if (dist > rangeSq && !MovementSystem.ClearApproach(s, u.Pos, aim, def.range, b.Id)) continue;
                found = i; best = dist;
            }
            return found;
        }

        /// <summary>The bot plants beside its own foremost tower on the trail with the fewest Groves, and plants again what is felled.</summary>
        internal static void Bot(MatchState s, GameDefs d, int player, List<Command> output)
        {
            if (Rules(d) == null || !StreamRaces.Is(s, d, player, StreamRaces.Elf) || s.HouseRules.FreeBuilding[player] == 0) return;
            int def = DefIndex.Building(d, Rules(d).building), lanes = Lanes.Count(s.Map), count = Count(s, d, player);
            if (def < 0 || count >= Most(s, d, player) || s.Players[player].Wood < d.buildings[def].costWood * 1000) return;
            var groves = new int[lanes];
            foreach (var b in s.Buildings) if (b.Owner == player && IsGrove(d, b.Def)) groves[StreamLate.NearestTrail(s, Middle(d, b.Def, b.Origin))]++;
            for (int have = 0; have <= count; have++)
                for (int lane = 0; lane < lanes; lane++)
                {
                    if (groves[lane] != have || !BotSite(s, d, player, def, lane, out var site)) continue;
                    output.Add(new PlaceBuilding { Player = player, Def = def, Origin = site });
                    return;
                }
        }

        // The free place nearest a spot five tiles behind the player's foremost tower still standing on the trail (its hall without one).
        static bool BotSite(MatchState s, GameDefs d, int player, int def, int lane, out TilePos site)
        {
            var hall = s.Map.TownHalls[player];
            var front = hall;
            int tier = int.MaxValue;
            foreach (var b in s.Buildings)
            {
                int t = d.buildings[b.Def].laneTier;
                if (b.Owner == player && b.Hp > 0 && b.Lane == lane && (t == 1 || t == 2) && t < tier) { tier = t; front = b.Origin; }
            }
            int far = Math.Max(1, Math.Max(Math.Abs(hall.X - front.X), Math.Abs(hall.Y - front.Y)));
            front = new TilePos(front.X + (hall.X - front.X) * 5 / far, front.Y + (hall.Y - front.Y) * 5 / far);
            for (int ring = 0; ring <= 10; ring++)
                for (int y = front.Y - ring; y <= front.Y + ring; y++)
                    for (int x = front.X - ring; x <= front.X + ring; x++)
                    {
                        site = new TilePos(x, y);
                        if (Math.Max(Math.Abs(x - front.X), Math.Abs(y - front.Y)) == ring && Placement.Validate(s, d, player, def, site) == PlacementResult.Ok) return true;
                    }
            site = front;
            return false;
        }

        internal static void Validate(GameDefs d, List<string> errors)
        {
            var r = Rules(d);
            if (r == null || string.IsNullOrEmpty(r.building)) return;
            if (StreamPlaces.Of(d, r.building) == null) errors.Add("houseRules.stream.groves.building '" + r.building + "' is not one of stream.places");
            if (r.most < 1 || r.clearTiles < 1 || r.trailTiles <= r.clearTiles || r.healReach < 1 || r.healPercent < 1 || r.everyTicks < 1) errors.Add("houseRules.stream.groves: every number must be at least 1, and trailTiles more than clearTiles");
        }
    }
}
