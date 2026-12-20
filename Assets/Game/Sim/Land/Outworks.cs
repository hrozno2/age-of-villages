using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>Land round: what an Outpost's buildings do (see <see cref="Outworks"/>).</summary>
    [Serializable]
    public class OutworkRules
    {
        /// <summary>Outposts a town may hold at hall tier 1, 2, 3.</summary>
        public List<int> outpostsByTier;
        /// <summary>Places round each, how far from it a building may stand, and how far from it a site is still its own, in tiles.</summary>
        public int places, reachTiles, siteTiles;
        /// <summary>Percent more in every load from this site's trees or vein.</summary>
        public int boostPercent;
        /// <summary>Percent of a load a spent vein gives again by a working Deep shaft.</summary>
        public int deepShaftPercent;
        /// <summary>How far either side of the straight way between the town and the Relay station a rider keeps the horse, in tiles.</summary>
        public int roadTiles;
        /// <summary>Bot: from this tick on it builds round its Outposts.</summary>
        public int botFromTicks;
        public List<OutworkDef> kinds;
    }

    [Serializable]
    public class OutworkDef
    {
        public BuildingDef building;
        /// <summary>store, bunk, wood, gold, ranch, guard, relay or shaft.</summary>
        public string role;
        /// <summary>The model it wears until it has one of its own: another building's id.</summary>
        public string look;
        /// <summary>One line for the build bar.</summary>
        public string text;
    }

    /// <summary>
    /// Land round: an Outpost holds a site outside the town and has a few places round it. Every building there works
    /// while its own Outpost stands within reach, and stops when that is lost until another goes up. Nothing is kept in
    /// the state: what belongs to what follows from the buildings as they stand.
    /// </summary>
    public static class Outworks
    {
        static OutworkRules Rules(GameDefs d) { return d.land != null ? d.land.outworks : null; }

        public static bool On(MatchState s, GameDefs d) { return Rules(d) != null && Rules(d).kinds != null && Land.On(s) && FortSystem.Active(s, d); }

        internal static void Init(MatchState s, GameDefs d)
        {
            if (!On(s, d)) return;
            foreach (var k in Rules(d).kinds) if (DefIndex.Building(d, k.building.id) < 0) d.buildings.Add(k.building);
            // As FrontierSystem.Init: the town plan's tally must have the full length from the start.
            if (s.Plan != null && s.Plan.Owned != null && s.Plan.Owned.Length > 0 && s.Plan.Owned.Length != d.buildings.Count) s.Plan.Owned = new int[d.buildings.Count];
        }

        /// <summary>The kind this building def is, or null.</summary>
        public static OutworkDef Of(GameDefs d, int def)
        {
            var r = Rules(d);
            if (r == null || r.kinds == null || def < 0 || def >= d.buildings.Count) return null;
            string id = d.buildings[def].id;
            for (int i = 0; i < r.kinds.Count; i++) if (r.kinds[i].building.id == id) return r.kinds[i];
            return null;
        }

        static bool Is(GameDefs d, int def, string role) { var k = Of(d, def); return k != null && k.role == role; }

        public static int DefOf(GameDefs d, string role)
        {
            var r = Rules(d);
            if (r != null && r.kinds != null) foreach (var k in r.kinds) if (k.role == role) return DefIndex.Building(d, k.building.id);
            return -1;
        }

        /// <summary>Outposts the player may hold now.</summary>
        public static int Cap(MatchState s, GameDefs d, int player)
        {
            if (!On(s, d)) return d.fort.outpostCap;
            var list = Rules(d).outpostsByTier;
            return list[Math.Max(0, Math.Min(TownTech.HallTier(s, player), list.Count) - 1)];
        }

        // Distances run from centre to centre, so that both seats of the mirrored map have the same spots.
        static int Far(Vec2i a, Vec2i b) { return Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y)); }

        static Vec2i Mid(GameDefs d, int def, TilePos origin) { return Land.Centre(d.buildings[def], origin); }

        static Building PostOf(MatchState s, GameDefs d, Building b) { return OutpostAt(s, d, b.Owner, Gathering.Centre(d, b)); }

        /// <summary>The player's complete Outpost a building with its centre here belongs to: the nearest within reach, the oldest on a tie. Null for none.</summary>
        public static Building OutpostAt(MatchState s, GameDefs d, int player, Vec2i at)
        {
            int def = FortSystem.OutpostDef(d), best = int.MaxValue, reach = Rules(d).reachTiles * Geo.Tile;
            Building post = null;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Def != def || b.Owner != player || b.Hp <= 0 || !b.Complete) continue;
                int far = Far(Gathering.Centre(d, b), at);
                if (far > reach || far > best || (far == best && post.Id < b.Id)) continue;
                best = far; post = b;
            }
            return post;
        }

        /// <summary>Places still free round this Outpost, the builder's orders counted.</summary>
        public static int FreeBy(MatchState s, GameDefs d, Building post)
        {
            var r = Rules(d);
            int free = r.places;
            foreach (var b in s.Buildings)
                if (b.Owner == post.Owner && b.Hp > 0 && Of(d, b.Def) != null && PostOf(s, d, b) == post) free--;
            foreach (var o in s.Builders[post.Owner].Queue)
                if (Of(d, o.Def) != null && OutpostAt(s, d, post.Owner, Mid(d, o.Def, o.Origin)) == post && !Stands(s, post.Owner, o.Def, o.Origin)) free--;
            return free;
        }

        static bool Stands(MatchState s, int player, int def, TilePos at)
        {
            foreach (var b in s.Buildings) if (b.Owner == player && b.Def == def && b.Origin.X == at.X && b.Origin.Y == at.Y) return true;
            return false;
        }

        internal static PlacementResult CheckPlace(MatchState s, GameDefs d, int player, int def, TilePos origin)
        {
            var k = Of(d, def);
            if (k == null) return PlacementResult.Ok;
            if (!On(s, d)) return PlacementResult.UnknownBuilding;
            var post = OutpostAt(s, d, player, Mid(d, def, origin));
            if (post == null) return PlacementResult.NeedsOutpost;
            if (Placement.InZone(s, d, Sides.Rival(s, player), origin)) return PlacementResult.EnemyBase;
            if (FreeBy(s, d, post) < 1) return PlacementResult.OutpostFull;
            return k.role == "shaft" && VeinAt(s, d, post) < 0 ? PlacementResult.NeedsPoint : PlacementResult.Ok;
        }

        internal static bool SkipsZone(GameDefs d, int def) { return Of(d, def) != null; }

        static bool AtSite(GameDefs d, Building post, Vec2i at) { return Far(Gathering.Centre(d, post), at) <= Rules(d).siteTiles * Geo.Tile; }

        // The first gold point of the Outpost's site, or -1.
        static int VeinAt(MatchState s, GameDefs d, Building post)
        {
            var points = s.Map.ResourcePoints;
            for (int i = 0; i < points.Length; i++)
                if (points[i].Kind == Resource.Gold && Far(Geo.TileCenter(points[i].Pos), Gathering.Centre(d, post)) <= Rules(d).siteTiles * Geo.Tile) return i;
            return -1;
        }

        // ---------------- What works ----------------

        /// <summary>One of an Outpost's buildings whose Outpost is gone.</summary>
        public static bool Stopped(MatchState s, GameDefs d, Building b)
        {
            return Of(d, b.Def) != null && PostOf(s, d, b) == null;
        }

        static bool Works(MatchState s, GameDefs d, Building b) { return b.Complete && b.Hp > 0 && !Stopped(s, d, b); }

        /// <summary>Loads are handed in here: a Storehouse whose Outpost stands.</summary>
        internal static bool TakesLoads(MatchState s, GameDefs d, Building b) { return Is(d, b.Def, "store") && Works(s, d, b); }

        /// <summary>Nobody works here: the Outpost is lost, or a Bunkhouse has no camp to send its people to.</summary>
        internal static bool Idle(MatchState s, GameDefs d, Building b)
        {
            var k = Of(d, b.Def);
            return k != null && (Stopped(s, d, b) || (k.role == "bunk" && CampOf(s, d, b) == null));
        }

        // The camp a Bunkhouse's people join: the nearest working one at its Outpost's site, the oldest on a tie.
        static Building CampOf(MatchState s, GameDefs d, Building bunk)
        {
            var post = PostOf(s, d, bunk);
            if (post == null) return null;
            Building best = null;
            int bestFar = 0;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner != bunk.Owner || b.Hp <= 0 || !b.Complete || !Gathering.IsCamp(d, b.Def)) continue;
                if (!AtSite(d, post, Gathering.Centre(d, b)) || Land.Idle(s, d, b)) continue;
                int far = Far(Gathering.Centre(d, b), Gathering.Centre(d, bunk));
                if (best != null && (far > bestFar || (far == bestFar && b.Id > best.Id))) continue;
                best = b; bestFar = far;
            }
            return best;
        }

        /// <summary>People of Bunkhouses who work at this camp.</summary>
        public static int ExtraCrew(MatchState s, GameDefs d, Building camp)
        {
            if (!On(s, d)) return 0;
            int bunk = DefOf(d, "bunk"), n = 0;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Def == bunk && b.Owner == camp.Owner && b.Workers > 0 && Works(s, d, b) && CampOf(s, d, b) == camp) n += b.Workers;
            }
            return n;
        }

        /// <summary>Percent more in this camp's loads from a Sawpit or Stamp mill at the same Outpost (one of them counts).</summary>
        public static int BoostPercent(MatchState s, GameDefs d, Building camp)
        {
            if (!On(s, d)) return 0;
            var kind = Gathering.CampResource(d, camp.Def);
            string role = kind == Resource.Wood ? "wood" : kind == Resource.Gold ? "gold" : "";
            return role != "" && Serves(s, d, camp.Owner, Gathering.Centre(d, camp), role) ? Rules(d).boostPercent : 0;
        }

        // Whether a working building of this role stands at an Outpost whose site holds the tile.
        static bool Serves(MatchState s, GameDefs d, int player, Vec2i at, string role)
        {
            int def = DefOf(d, role);
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Def != def || b.Owner != player || !Works(s, d, b)) continue;
                if (AtSite(d, PostOf(s, d, b), at)) return true;
            }
            return false;
        }

        /// <summary>What a spent vein gives this player again, in percent of a load; 0 without a Deep shaft there.</summary>
        internal static int ShaftPercent(MatchState s, GameDefs d, int player, int point)
        {
            return On(s, d) && Serves(s, d, player, Geo.TileCenter(s.Map.ResourcePoints[point].Pos), "shaft") ? Rules(d).deepShaftPercent : 0;
        }

        /// <summary>Whether the spot lies on the road between the player's town and one of its working Relay stations: there a rider keeps the horse.</summary>
        public static bool OnRoad(MatchState s, GameDefs d, int player, Vec2i at)
        {
            if (!On(s, d)) return false;
            int def = DefOf(d, "relay");
            const int Scale = 100; // a tenth of a tile: the products stay small
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Def != def || b.Owner != player || !Works(s, d, b)) continue;
                var hall = Defence.HallCentre(s, d, player);
                var to = Gathering.Centre(d, b);
                long ax = (at.X - hall.X) / Scale, ay = (at.Y - hall.Y) / Scale, bx = (to.X - hall.X) / Scale, by = (to.Y - hall.Y) / Scale;
                long len = bx * bx + by * by, dot = ax * bx + ay * by, wide = (long)Rules(d).roadTiles * Geo.Tile / Scale;
                long offSq;
                if (len == 0 || dot <= 0) offSq = ax * ax + ay * ay;
                else if (dot >= len) offSq = (ax - bx) * (ax - bx) + (ay - by) * (ay - by);
                else offSq = ax * ax + ay * ay - dot * dot / len;
                if (offSq <= wide * wide) return true;
            }
            return false;
        }

        // ---------------- The bot ----------------

        /// <summary>
        /// What the bot should put up next round this Outpost: a drop-off when the way home is long, then more out of the
        /// site, then more people, and a Deep shaft when the vein is spent; a Guard post where its haulers are robbed. -1 for nothing.
        /// </summary>
        internal static int BotWants(MatchState s, GameDefs d, int player, Building post)
        {
            if (FreeBy(s, d, post) < 1) return -1;
            var r = Rules(d);
            Building camp = null;
            bool spentVein = false;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner != player || b.Hp <= 0 || !b.Complete || !Gathering.IsCamp(d, b.Def) || !AtSite(d, post, Gathering.Centre(d, b))) continue;
                var kind = Gathering.CampResource(d, b.Def);
                if (kind == Resource.Gold && Land.YieldPercent(s, d, b) < r.deepShaftPercent) { spentVein = true; continue; }
                if (!Land.Idle(s, d, b) && camp == null) camp = b;
            }
            if (spentVein && !Has(s, d, player, post, "shaft")) return DefOf(d, "shaft");
            if (camp == null) return -1;
            var c = Gathering.Centre(d, camp);
            var drop = Gathering.Dropoff(s, d, player, c);
            long near = 8L * Geo.Tile;
            if (drop == null || Geo.DistSq(MovementSystem.NearestPoint(d, drop, c), c) > near * near) return DefOf(d, "store");
            var gives = Gathering.CampResource(d, camp.Def);
            string mill = gives == Resource.Wood ? "wood" : gives == Resource.Gold ? "gold" : "ranch";
            if (!Has(s, d, player, post, mill)) return DefOf(d, mill);
            if (s.Gather.Drops[player] > 2 && !Has(s, d, player, post, "guard")) return DefOf(d, "guard");
            if (!Has(s, d, player, post, "bunk") && EconomySystem.FreeWorkers(s, d, player) >= 3) return DefOf(d, "bunk");
            return -1;
        }

        static bool Has(MatchState s, GameDefs d, int player, Building post, string role)
        {
            int def = DefOf(d, role);
            foreach (var b in s.Buildings) if (b.Def == def && b.Owner == player && b.Hp > 0 && PostOf(s, d, b) == post) return true;
            return false;
        }

        /// <summary>The bot's spot for it: the valid tile nearest the Outpost but not hard against it, mirrored for the far town.</summary>
        internal static bool BotSpot(MatchState s, GameDefs d, int player, Building post, int def, out TilePos at)
        {
            at = default(TilePos);
            var b = d.buildings[def];
            int reach = Rules(d).reachTiles, side = Land.SideOf(s, d, player);
            var centre = Geo.TileCenter(post.Origin);
            bool found = false;
            long best = 0;
            for (int y = post.Origin.Y - reach - 1; y <= post.Origin.Y + reach; y++)
                for (int x = post.Origin.X - reach - 1; x <= post.Origin.X + reach; x++)
                {
                    var t = new TilePos(x, y);
                    long dist = Geo.DistSq(Land.Centre(b, t), centre);
                    if (dist < 4L * Geo.Tile * Geo.Tile) continue;
                    if (found && (dist > best || (dist == best && (y * side > at.Y * side || (y == at.Y && x * side > at.X * side))))) continue;
                    if (OnSite(s, d, t, b) || Placement.Validate(s, d, player, def, t) != PlacementResult.Ok) continue;
                    found = true; at = t; best = dist;
                }
            return found;
        }

        // The ground camps need stays free.
        static bool OnSite(MatchState s, GameDefs d, TilePos t, BuildingDef b)
        {
            foreach (var p in s.Map.ResourcePoints) if (p.Kind != Resource.Wood && Gathering.InClaim(d, p, t, b.width, b.height)) return true;
            return false;
        }

        internal static void Validate(GameDefs d, List<string> errors)
        {
            var r = Rules(d);
            if (r == null) return;
            const string who = "land.outworks";
            if (r.outpostsByTier == null || r.outpostsByTier.Count == 0 || r.places < 1 || r.reachTiles < 2 || r.siteTiles < 1) errors.Add(who + ": outpostsByTier must have entries, places and siteTiles be at least 1, reachTiles at least 2");
            if (r.kinds == null || r.kinds.Count == 0) { errors.Add(who + " has no kinds"); return; }
            foreach (var k in r.kinds)
            {
                FrontierDefs.Building(k.building, who, errors);
                if (Array.IndexOf(new[] { "store", "bunk", "wood", "gold", "ranch", "guard", "relay", "shaft" }, k.role) < 0) errors.Add(who + ": unknown role '" + k.role + "'");
            }
        }
    }
}
