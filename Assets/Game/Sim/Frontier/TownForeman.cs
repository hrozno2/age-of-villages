using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// The town foreman's "what next": the routine orders he would give for a player. Read-only over the match; whoever
    /// asks (the view, for the person at the screen) sends the order like any click, so saves and LAN need nothing new.
    /// </summary>
    public static class TownForeman
    {
        /// <summary>The lowest board slot whose token can be merged with alike ones now, or -1.</summary>
        public static int MergeSlot(MatchState s, GameDefs d, int player)
        {
            if (s.Tech == null || d.tech == null || player < 0 || player >= s.Players.Length) return -1;
            for (int slot = 0; slot < s.Players[player].BoardSlots.Length; slot++)
                if (Fusion.Check(s, d, player, slot) == TechResult.Ok && !PaceSystem.Held(s, d, new FuseTokens { Player = player, Slot = slot })) return slot;
            return -1;
        }

        /// <summary>The building def of the tower helper the town placed first, of those still there; -1 for none.</summary>
        public static int FirstHelper(MatchState s, GameDefs d, int player)
        {
            if (!WellSystem.On(s, d)) return -1;
            int def = -1, first = int.MaxValue;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner != player || b.Hp <= 0 || b.Id >= first) continue;
                var w = WellSystem.Of(s, d, b.Def);
                if (w != null && w.byTower) { def = b.Def; first = b.Id; }
            }
            return def;
        }

        /// <summary>
        /// Where the next helper of this kind goes: outer towers before inner ones, the one with the most free places
        /// first. False while the builder has any order, the price would cut into the reserve, or no tower has a free
        /// place that enemies are not standing near. A tower with no ground for it is added to noSite and skipped while
        /// it is in there (the caller clears the list when the map changes).
        /// </summary>
        public static bool NextHelper(MatchState s, GameDefs d, int player, int def, List<int> noSite, out TilePos at)
        {
            at = default(TilePos);
            if (!WellSystem.On(s, d) || player < 0 || player >= s.Players.Length || SeatSystem.IsOut(s, player)) return false;
            var w = WellSystem.Of(s, d, def);
            if (w == null || !w.byTower || s.Builders[player].Queue.Count > 0) return false;
            var r = d.frontier.wells;
            FactionSystem.BuildingCost(s, d, player, def, out int wood, out int gold);
            var p = s.Players[player];
            if (p.Wood < (wood + r.foremanWood) * 1000L || p.Gold < (gold + r.foremanGold) * 1000L) return false;
            for (int tier = 1; tier <= 2; tier++)
                for (int free = tier == 1 ? r.outerPlaces : r.innerPlaces; free > 0; free--)
                    for (int i = 0; i < s.Buildings.Count; i++)
                    {
                        var tower = s.Buildings[i];
                        if (tower.Owner != player || tower.Hp <= 0 || d.buildings[tower.Def].laneTier != tier || noSite.Contains(tower.Id)) continue;
                        if (WellSystem.FreeBy(s, d, tower) != free || EnemiesNear(s, player, tower.Origin, r.foremanClear)) continue;
                        if (FirstSite(s, d, player, def, tower.Origin, 2, r.towerReach, out at)) return true;
                        noSite.Add(tower.Id);
                    }
            return false;
        }

        static bool EnemiesNear(MatchState s, int player, TilePos at, int tiles)
        {
            long reach = (long)tiles * Geo.Tile;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (u.Hp <= 0 || u.Owner < 0 || u.Owner >= s.Players.Length || !Sides.Hostile(s, u.Owner, player)) continue;
                if (Geo.DistSq(u.Pos, Geo.TileCenter(at)) < reach * reach) return true;
            }
            return false;
        }

        /// <summary>The first tile that takes the building, ring by ring round a centre (mirrored for the far town, so
        /// both look the same way round), never on the road.</summary>
        public static bool FirstSite(MatchState s, GameDefs d, int player, int def, TilePos c, int from, int to, out TilePos at)
        {
            int sign = s.Map.TownHalls[player].Y * 2 > s.Map.Height ? -1 : 1;
            for (int ring = from; ring <= to; ring++)
                for (int y = -ring; y <= ring; y++)
                    for (int x = -ring; x <= ring; x++)
                    {
                        if (Math.Abs(x) != ring && Math.Abs(y) != ring) continue;
                        at = new TilePos(c.X + x * sign, c.Y + y * sign);
                        if (!s.Map.InBounds(at.X, at.Y) || s.Map.At(at.X, at.Y) == Terrain.Dirt) continue;
                        if (Placement.Validate(s, d, player, def, at) == PlacementResult.Ok) return true;
                    }
            at = default(TilePos);
            return false;
        }
    }
}
