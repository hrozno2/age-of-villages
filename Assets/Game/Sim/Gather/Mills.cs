using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>The "mills" block of defs.json: which building sits on which fields and what it adds by level.</summary>
    [Serializable]
    public class MillRules
    {
        /// <summary>The building that is placed on a field's edge (the Windmill).</summary>
        public string millId;
        /// <summary>The camps it may sit on (the Homestead).</summary>
        public List<string> fieldIds;
        /// <summary>Output percent the mill adds to its field, by the mill's level (1, 2, 3...); the last entry holds above.</summary>
        public List<int> boostPercent;
    }

    /// <summary>
    /// Windmills on fields (gathering maps only, with a "mills" block): a mill must be placed touching one of its
    /// owner's fields that has no mill yet, and from then on it belongs to that field (the lowest-id field it touches that
    /// no older mill holds). A complete, standing mill adds mills.boostPercent at its level to its field's loads; BuyLevel
    /// on the mill raises it. Elsewhere the old windmill (an adjacency modifier on farms) is unchanged.
    /// </summary>
    public static class Mills
    {
        public static bool Active(MatchState s, GameDefs d)
        {
            return d.mills != null && !string.IsNullOrEmpty(d.mills.millId) && d.mills.fieldIds != null && d.mills.fieldIds.Count > 0 && Gathering.Active(s, d);
        }

        public static int MillDef(GameDefs d) { return d.mills == null ? -1 : DefIndex.Building(d, d.mills.millId); }

        public static bool IsField(GameDefs d, int def)
        {
            return d.mills != null && d.mills.fieldIds != null && d.mills.fieldIds.Contains(d.buildings[def].id);
        }

        /// <summary>The field the mill belongs to, or null (its field is gone).</summary>
        public static Building FieldOf(MatchState s, GameDefs d, Building mill)
        {
            if (!Active(s, d) || mill.Def != MillDef(d)) return null;
            var taken = new List<int>();
            foreach (var m in Sorted(s, d, mill.Owner))
            {
                var f = FirstFreeField(s, d, m.Owner, m.Origin, d.buildings[m.Def], taken);
                if (f != null) taken.Add(f.Id);
                if (m.Id == mill.Id) return f;
            }
            return null;
        }

        /// <summary>The complete, standing mill on this field, or null.</summary>
        public static Building MillOn(MatchState s, GameDefs d, Building field)
        {
            if (!Active(s, d) || !IsField(d, field.Def)) return null;
            var taken = new List<int>();
            foreach (var m in Sorted(s, d, field.Owner))
            {
                var f = FirstFreeField(s, d, m.Owner, m.Origin, d.buildings[m.Def], taken);
                if (f == null) continue;
                taken.Add(f.Id);
                if (f.Id == field.Id) return m.Complete ? m : null;
            }
            return null;
        }

        /// <summary>Output percent the field's mill adds to it: boostPercent at the mill's level; 0 without one.</summary>
        public static int BoostPercent(MatchState s, GameDefs d, Building field)
        {
            var mill = MillOn(s, d, field);
            if (mill == null) return 0;
            var list = d.mills.boostPercent;
            if (list == null || list.Count == 0) return 0;
            int level = TownTech.Level(s, mill);
            return list[Math.Max(0, Math.Min(level, list.Count) - 1)];
        }

        /// <summary>Placement's mill check: Ok for anything else; NeedsField when the site touches none of the player's fields, FieldHasMill when each it touches has one.</summary>
        public static PlacementResult CheckSite(MatchState s, GameDefs d, int player, int def, TilePos origin)
        {
            if (!Active(s, d) || def != MillDef(d)) return PlacementResult.Ok;
            var taken = new List<int>();
            foreach (var m in Sorted(s, d, player))
            {
                var f = FirstFreeField(s, d, player, m.Origin, d.buildings[m.Def], taken);
                if (f != null) taken.Add(f.Id);
            }
            if (FirstFreeField(s, d, player, origin, d.buildings[def], taken) != null) return PlacementResult.Ok;
            return FirstFreeField(s, d, player, origin, d.buildings[def], null) != null ? PlacementResult.FieldHasMill : PlacementResult.NeedsField;
        }

        /// <summary>A mill is placed by its field, not the build zone.</summary>
        public static bool SkipsZone(MatchState s, GameDefs d, int def) { return Active(s, d) && def == MillDef(d); }

        /// <summary>Bot: the valid mill spot beside the player's lowest-id complete field without a mill, farthest from its hall.</summary>
        public static bool Spot(MatchState s, GameDefs d, int player, out TilePos origin)
        {
            origin = default(TilePos);
            int def = MillDef(d);
            if (!Active(s, d) || def < 0) return false;
            var md = d.buildings[def];
            foreach (var f in s.Buildings)
            {
                if (f.Owner != player || !f.Complete || f.Hp <= 0 || !IsField(d, f.Def) || HasAnyMill(s, d, f)) continue;
                var fd = d.buildings[f.Def];
                // On the field's far side from the hall, out of the haulers' way.
                var c = Defence.HallCentre(s, d, player);
                bool found = false;
                long best = 0;
                // Ties go to the lowest row, then column, as seen from the player's own side, so both seats mirror.
                int side = s.Map.TownHalls[player].Y * 2 > s.Map.Height ? -1 : 1;
                for (int y = f.Origin.Y - md.height; y <= f.Origin.Y + fd.height; y++)
                    for (int x = f.Origin.X - md.width; x <= f.Origin.X + fd.width; x++)
                    {
                        var at = new TilePos(x, y);
                        long dist = Geo.DistSq(new Vec2i(x * Geo.Tile + md.width * Geo.Tile / 2, y * Geo.Tile + md.height * Geo.Tile / 2), c);
                        if (found && (dist < best || (dist == best
                            && (y * side > origin.Y * side || (y == origin.Y && x * side >= origin.X * side))))) continue;
                        if (Placement.Validate(s, d, player, def, at) != PlacementResult.Ok) continue;
                        found = true; best = dist; origin = at;
                    }
                if (found) return true;
            }
            return false;
        }

        static bool HasAnyMill(MatchState s, GameDefs d, Building field)
        {
            var taken = new List<int>();
            foreach (var m in Sorted(s, d, field.Owner))
            {
                var f = FirstFreeField(s, d, m.Owner, m.Origin, d.buildings[m.Def], taken);
                if (f == null) continue;
                if (f.Id == field.Id) return true;
                taken.Add(f.Id);
            }
            return false;
        }

        // The player's standing mills (sites too), by id.
        static List<Building> Sorted(MatchState s, GameDefs d, int player)
        {
            var list = new List<Building>();
            int def = MillDef(d);
            foreach (var b in s.Buildings) if (b.Owner == player && b.Def == def && b.Hp > 0) list.Add(b);
            list.Sort((a, b) => a.Id.CompareTo(b.Id));
            return list;
        }

        // The lowest-id standing field of the player that a footprint at origin touches along an edge, skipping taken ids.
        static Building FirstFreeField(MatchState s, GameDefs d, int player, TilePos origin, BuildingDef md, List<int> taken)
        {
            Building best = null;
            foreach (var f in s.Buildings)
            {
                if (f.Owner != player || f.Hp <= 0 || !IsField(d, f.Def) || (taken != null && taken.Contains(f.Id))) continue;
                if (best != null && f.Id >= best.Id) continue;
                var fd = d.buildings[f.Def];
                bool overlapX = origin.X < f.Origin.X + fd.width && f.Origin.X < origin.X + md.width;
                bool overlapY = origin.Y < f.Origin.Y + fd.height && f.Origin.Y < origin.Y + md.height;
                bool touchX = origin.X + md.width == f.Origin.X || f.Origin.X + fd.width == origin.X;
                bool touchY = origin.Y + md.height == f.Origin.Y || f.Origin.Y + fd.height == origin.Y;
                if ((touchX && overlapY) || (touchY && overlapX)) best = f;
            }
            return best;
        }
    }
}
