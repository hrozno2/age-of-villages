using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Peoples round, Elves: the Standing Groves. A wood building (sawmill or lumber camp) with nobody assigned rests,
    /// and the town is paid a trickle of wood for every Forest tile within groves.groveRadius of a resting one (each
    /// tile once, up to groves.maxTiles); put workers on it and it works as any town's does and its grove pays
    /// nothing. Water near the hall pays food the same way. Regrow plants a patch of forest (real terrain: nothing is
    /// built on it, paths cost more through it, and the planter's enemies are slowed on it); strike camp moves a
    /// support building. Counts are cached and recounted only when a building, an assignment or the terrain changes.
    /// Ints only; nothing here runs in a match without the race.
    /// </summary>
    public static class Groves
    {
        const int TicksPerMinute = 600;

        public static bool Plays(MatchState s, int player)
        {
            var g = s.Groves;
            return player >= 0 && player < g.Plays.Length && g.Plays[player];
        }

        public static bool Any(MatchState s) { return s.Groves.Plays.Length > 0; }

        internal static void Init(MatchState s, GameDefs d)
        {
            var r = d.groves;
            if (r == null || string.IsNullOrEmpty(r.race)) return;
            int n = s.Players.Length;
            bool any = false;
            var plays = new bool[n];
            for (int p = 0; p < n; p++)
            {
                var race = RaceSystem.Def(s, d, p);
                plays[p] = race != null && race.id == r.race;
                any |= plays[p];
            }
            if (!any) return;
            var g = s.Groves;
            g.Plays = plays;
            g.RegrowCooldown = new int[n]; g.WoodRemainder = new int[n]; g.FoodRemainder = new int[n];
            g.WoodPaid = new int[n]; g.FoodPaid = new int[n];
        }

        /// <summary>Lays the regrown tiles over a map that does not have them yet (a loaded save starts from a new map).</summary>
        public static void Ensure(MatchState s)
        {
            var g = s.Groves;
            if (g.Applied == g.Regrown.Count) return;
            var map = s.Map;
            if (g.Thicket == null || g.Thicket.Length != map.Tiles.Length) g.Thicket = new byte[map.Tiles.Length];
            for (int i = g.Applied; i < g.Regrown.Count; i++)
            {
                var t = g.Regrown[i];
                if (t == null || t.Index < 0 || t.Index >= map.Tiles.Length) continue;
                map.Tiles[t.Index] = Terrain.Forest;
                g.Thicket[t.Index] = (byte)(t.Owner + 1);
            }
            g.Applied = g.Regrown.Count;
            g.TerrainVersion++;
            map.TileChanges++;
        }

        /// <summary>Land round: somebody felled the tree on this tile; a regrown one is no longer the grove's.</summary>
        internal static void Cut(MatchState s, int tile)
        {
            var g = s.Groves;
            if (g.Thicket == null || tile >= g.Thicket.Length || g.Thicket[tile] == 0) return;
            g.Thicket[tile] = 0;
            for (int i = g.Regrown.Count - 1; i >= 0; i--)
                if (g.Regrown[i] != null && g.Regrown[i].Index == tile) { g.Regrown.RemoveAt(i); if (i < g.Applied) g.Applied--; }
            g.TerrainVersion++;
        }

        internal static void Step(MatchState s, GameDefs d)
        {
            var g = s.Groves;
            if (g.Plays.Length == 0) return;
            var r = d.groves;
            Ensure(s);
            for (int p = 0; p < g.RegrowCooldown.Length; p++) if (g.RegrowCooldown[p] > 0) g.RegrowCooldown[p]--;
            for (int i = g.Moves.Count - 1; i >= 0; i--) Roll(s, d, g, i);
            int every = Math.Max(1, r.payEveryTicks);
            if (s.Tick % every != 0) return;
            Recount(s, d);
            for (int p = 0; p < g.Plays.Length; p++)
            {
                if (!g.Plays[p]) continue;
                var player = s.Players[p];
                player.Wood += Pay(g.Standing[p] * r.woodPerTilePerMinute, every, ref g.WoodRemainder[p], ref g.WoodPaid[p]);
                player.Food += Pay(g.Water[p] * r.foodPerWaterTilePerMinute, every, ref g.FoodRemainder[p], ref g.FoodPaid[p]);
            }
        }

        // perMinute whole units over `ticks` ticks, in milli-units, the rest carried.
        static int Pay(int perMinute, int ticks, ref int remainder, ref int paid)
        {
            if (perMinute <= 0) return 0;
            long owed = (long)perMinute * 1000 * ticks + remainder;
            int amount = (int)(owed / TicksPerMinute);
            remainder = (int)(owed % TicksPerMinute);
            paid += amount;
            return amount;
        }

        /// <summary>Whole wood per minute the player's grove pays now (HUD and bot).</summary>
        public static int WoodPerMinute(MatchState s, GameDefs d, int player)
        {
            var g = s.Groves;
            return Plays(s, player) && player < g.Standing.Length ? g.Standing[player] * d.groves.woodPerTilePerMinute : 0;
        }

        public static int FoodPerMinute(MatchState s, GameDefs d, int player)
        {
            var g = s.Groves;
            return Plays(s, player) && player < g.Water.Length ? g.Water[player] * d.groves.foodPerWaterTilePerMinute : 0;
        }

        public static int StandingTiles(MatchState s, int player) { var g = s.Groves; return player >= 0 && player < g.Standing.Length ? g.Standing[player] : 0; }
        public static int WaterTiles(MatchState s, int player) { var g = s.Groves; return player >= 0 && player < g.Water.Length ? g.Water[player] : 0; }
        public static int RegrowTicksLeft(MatchState s, int player) { var g = s.Groves; return player >= 0 && player < g.RegrowCooldown.Length ? g.RegrowCooldown[player] : 0; }

        /// <summary>A sawmill, or a camp that gathers wood.</summary>
        public static bool GivesWood(GameDefs d, int def)
        {
            return def >= 0 && def < d.buildings.Count && (d.buildings[def].produces == "Wood" || Gathering.CampResource(d, def) == Resource.Wood);
        }

        /// <summary>A complete wood building of a grove town with nobody assigned: its grove is paid.</summary>
        public static bool Resting(MatchState s, GameDefs d, Building b)
        {
            return b.Complete && b.Hp > 0 && b.Assigned == 0 && Plays(s, b.Owner) && GivesWood(d, b.Def);
        }

        /// <summary>Forest tiles within the grove radius of this building alone (bot and HUD; not cached).</summary>
        public static int TilesNear(MatchState s, GameDefs d, Building b)
        {
            Ensure(s);
            var def = d.buildings[b.Def];
            var map = s.Map;
            int r = d.groves.groveRadius, n = 0;
            for (int y = b.Origin.Y - r; y < b.Origin.Y + def.height + r; y++)
                for (int x = b.Origin.X - r; x < b.Origin.X + def.width + r; x++)
                    if (map.InBounds(x, y) && map.Tiles[y * map.Width + x] == Terrain.Forest) n++;
            return n;
        }

        // Recounts the standing and water tiles when a building came or went, an assignment changed or terrain grew.
        static void Recount(MatchState s, GameDefs d)
        {
            var g = s.Groves;
            var r = d.groves;
            int n = s.Players.Length;
            int key = s.Occupancy.Version * 31 + g.TerrainVersion;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (Resting(s, d, b)) key = key * 31 + b.Id;
            }
            if (key == g.CountKey && g.Standing.Length == n) return;
            g.CountKey = key;
            if (g.Standing.Length != n) { g.Standing = new int[n]; g.Water = new int[n]; }
            var map = s.Map;
            if (g.Stamp == null || g.Stamp.Length != map.Tiles.Length) g.Stamp = new int[map.Tiles.Length];
            for (int p = 0; p < n; p++)
            {
                g.Standing[p] = 0; g.Water[p] = 0;
                if (!g.Plays[p]) continue;
                int stamp = ++g.StampNow, count = 0;
                for (int i = 0; i < s.Buildings.Count; i++)
                {
                    var b = s.Buildings[i];
                    if (b.Owner != p || !Resting(s, d, b)) continue;
                    var def = d.buildings[b.Def];
                    for (int y = b.Origin.Y - r.groveRadius; y < b.Origin.Y + def.height + r.groveRadius; y++)
                        for (int x = b.Origin.X - r.groveRadius; x < b.Origin.X + def.width + r.groveRadius; x++)
                        {
                            if (!map.InBounds(x, y)) continue;
                            int t = y * map.Width + x;
                            if (map.Tiles[t] != Terrain.Forest || g.Stamp[t] == stamp) continue;
                            g.Stamp[t] = stamp;
                            count++;
                        }
                }
                g.Standing[p] = Math.Min(count, Math.Max(0, r.maxTiles));

                var hall = s.Map.TownHalls[p];
                int water = 0, wr = r.waterRadius;
                if (wr > 0 && r.foodPerWaterTilePerMinute > 0)
                    for (int y = hall.Y - wr; y < hall.Y + 3 + wr; y++)
                        for (int x = hall.X - wr; x < hall.X + 3 + wr; x++)
                        {
                            if (!map.InBounds(x, y)) continue;
                            var t = map.Tiles[y * map.Width + x];
                            if (t == Terrain.Water || t == Terrain.Ford) water++;
                        }
                g.Water[p] = Math.Min(water, Math.Max(0, r.maxWaterTiles));
            }
        }

        // ---------------- Regrow ----------------

        /// <summary>Whether Regrow can plant here now: the player's, ready, within reach of one of its complete
        /// buildings, outside the enemy's build zone, and with at least one tile of open ground in the patch.</summary>
        public static RegrowResult CheckRegrow(MatchState s, GameDefs d, int player, TilePos at)
        {
            if (!Plays(s, player)) return RegrowResult.NotYours;
            Ensure(s);
            if (s.Groves.RegrowCooldown[player] > 0) return RegrowResult.Cooling;
            if (!s.Map.InBounds(at.X, at.Y)) return RegrowResult.OutOfMap;
            if (!NearOwnBuilding(s, d, player, at, d.groves.regrowReachTiles)) return RegrowResult.TooFar;
            for (int p = 0; p < s.Players.Length; p++)
                if (p != player && Sides.Hostile(s, p, player) && Placement.InZone(s, d, p, at)) return RegrowResult.EnemyBase;
            int r = Math.Max(0, d.groves.regrowRadius);
            for (int y = at.Y - r; y <= at.Y + r; y++)
                for (int x = at.X - r; x <= at.X + r; x++)
                    if (Plantable(s, d, x, y)) return RegrowResult.Ok;
            return RegrowResult.NoGround;
        }

        /// <summary>Open ground a tree can go on: dirt, grass, dune or salt with no building, clear of every hall's
        /// doorstep and of every resource point's claim (so a camp can still be built there).</summary>
        public static bool Plantable(MatchState s, GameDefs d, int x, int y)
        {
            var map = s.Map;
            if (!map.InBounds(x, y)) return false;
            var t = map.Tiles[y * map.Width + x];
            if (t != Terrain.Dirt && t != Terrain.Grass && t != Terrain.Dune && t != Terrain.Salt) return false;
            if (s.Occupancy.BuildingAt(new TilePos(x, y)) != 0) return false;
            for (int p = 0; p < map.TownHalls.Length; p++)
            {
                var h = map.TownHalls[p];
                if (x >= h.X - 3 && x < h.X + 6 && y >= h.Y - 3 && y < h.Y + 6) return false;
            }
            var points = map.ResourcePoints;
            if (points != null)
            {
                int claim = (d.gather != null ? d.gather.claimRadius : 0) + 1;
                for (int i = 0; i < points.Length; i++)
                    if (Math.Abs(points[i].Pos.X - x) <= claim && Math.Abs(points[i].Pos.Y - y) <= claim) return false;
            }
            return true;
        }

        static bool NearOwnBuilding(MatchState s, GameDefs d, int player, TilePos at, int reach)
        {
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner != player || !b.Complete || b.Hp <= 0) continue;
                var def = d.buildings[b.Def];
                int dx = at.X < b.Origin.X ? b.Origin.X - at.X : at.X >= b.Origin.X + def.width ? at.X - (b.Origin.X + def.width - 1) : 0;
                int dy = at.Y < b.Origin.Y ? b.Origin.Y - at.Y : at.Y >= b.Origin.Y + def.height ? at.Y - (b.Origin.Y + def.height - 1) : 0;
                if (Math.Max(dx, dy) <= reach) return true;
            }
            return false;
        }

        static void ApplyRegrow(MatchState s, GameDefs d, int player, TilePos at)
        {
            if (CheckRegrow(s, d, player, at) != RegrowResult.Ok) return;
            var g = s.Groves;
            var map = s.Map;
            int r = Math.Max(0, d.groves.regrowRadius);
            for (int y = at.Y - r; y <= at.Y + r; y++)
                for (int x = at.X - r; x <= at.X + r; x++)
                    if (Plantable(s, d, x, y)) { g.Regrown.Add(new GroveTile { Index = y * map.Width + x, Owner = player }); Land.Regrown(s, y * map.Width + x); }
            g.RegrowCooldown[player] = Math.Max(0, d.groves.regrowCooldownTicks);
            Ensure(s);
            s.Occupancy.Version++; // paths and every cache keyed on the buildings see the new forest
        }

        // ---------------- Strike camp ----------------

        /// <summary>A complete building of a grove town whose category may strike camp.</summary>
        public static bool Movable(MatchState s, GameDefs d, Building b)
        {
            if (b == null || !Plays(s, b.Owner) || d.groves.strikeCategories == null) return false;
            var def = d.buildings[b.Def];
            if (def.laneTier > 0 || def.prebuilt || def.towerRange > 0 || def.id == Placement.TownHallId) return false;
            return d.groves.strikeCategories.Contains(def.category);
        }

        /// <summary>The move in progress for this building, or null.</summary>
        public static CampMove MoveOf(MatchState s, int buildingId)
        {
            var moves = s.Groves.Moves;
            for (int i = 0; i < moves.Count; i++) if (moves[i].BuildingId == buildingId) return moves[i];
            return null;
        }

        /// <summary>Ticks the roll from one origin to another takes.</summary>
        public static int RollTicks(GameDefs d, TilePos from, TilePos to)
        {
            int tiles = Math.Max(Math.Abs(from.X - to.X), Math.Abs(from.Y - to.Y));
            return Math.Max(1, d.groves.strikePackTicks + tiles * d.groves.strikeTicksPerTile);
        }

        /// <summary>
        /// Whether the building may strike camp for the new origin: the player's own, movable, complete and not on
        /// the road already, the wood in stock, nobody standing on the new site, and the site good by the ordinary
        /// placement rules (the building's price aside). site holds the placement rules' answer for BadSite.
        /// </summary>
        public static StrikeResult CheckStrike(MatchState s, GameDefs d, int player, int buildingId, TilePos origin, out PlacementResult site)
        {
            site = PlacementResult.Ok;
            if (!Plays(s, player)) return StrikeResult.NotYours;
            Ensure(s);
            Building b = null;
            for (int i = 0; i < s.Buildings.Count && b == null; i++) if (s.Buildings[i].Id == buildingId) b = s.Buildings[i];
            if (b == null || b.Owner != player) return StrikeResult.NotYours;
            if (!Movable(s, d, b)) return StrikeResult.NotMovable;
            if (!b.Complete || b.Hp <= 0 || MoveOf(s, buildingId) != null) return StrikeResult.Busy;
            var p = s.Players[player];
            if (p.Wood < d.groves.strikeCostWood * 1000) return StrikeResult.CannotAfford;
            if (origin.X == b.Origin.X && origin.Y == b.Origin.Y) return StrikeResult.SameSite;
            // The ordinary rules, with the price out of the question: the building is already paid for.
            int wood = p.Wood, gold = p.Gold, stone = p.Stone;
            p.Wood = p.Gold = p.Stone = int.MaxValue / 2;
            site = Placement.Validate(s, d, player, b.Def, origin);
            p.Wood = wood; p.Gold = gold; p.Stone = stone;
            if (site != PlacementResult.Ok) return StrikeResult.BadSite;
            var def = d.buildings[b.Def];
            if (GrovesAndGalleries.AnyoneOn(s, origin, def.width, def.height)) return StrikeResult.UnitInTheWay;
            return StrikeResult.Ok;
        }

        static void ApplyStrike(MatchState s, GameDefs d, int player, int buildingId, TilePos origin)
        {
            if (CheckStrike(s, d, player, buildingId, origin, out _) != StrikeResult.Ok) return;
            Building b = null;
            for (int i = 0; i < s.Buildings.Count && b == null; i++) if (s.Buildings[i].Id == buildingId) b = s.Buildings[i];
            var def = d.buildings[b.Def];
            var r = d.groves;
            s.Players[player].Wood -= r.strikeCostWood * 1000;
            var from = b.Origin;
            s.Occupancy.Clear(b, def);
            b.Origin = origin;
            s.Occupancy.Set(b, def);
            b.Complete = false;
            b.Workers = 0;
            b.BuildProgress = 0;
            b.Hp = Math.Max(1, Math.Min(b.Hp, HalfHp(d, def)));
            int ticks = RollTicks(d, from, origin);
            s.Groves.Moves.Add(new CampMove { BuildingId = b.Id, Owner = player, From = from, TicksLeft = ticks, Total = ticks });
        }

        static int HalfHp(GameDefs d, BuildingDef def)
        {
            // The health an undamaged site has at that much building work (BuilderSystem's curve), so the builder's
            // second half brings it to exactly full.
            int pct = Math.Max(1, Math.Min(100, d.groves.strikeHealthPercent));
            long hp = def.buildTicks <= 0 ? (long)def.hp * pct / 100 : (long)def.hp * HalfProgress(d, def) / def.buildTicks;
            return hp < 1 ? 1 : (int)hp;
        }

        static int HalfProgress(GameDefs d, BuildingDef def)
        {
            int pct = Math.Max(1, Math.Min(100, d.groves.strikeHealthPercent));
            return (int)((long)def.buildTicks * pct / 100);
        }

        // One tick of a wagon-hall on the road; on arrival the building stands half built and joins the builder's queue.
        static void Roll(MatchState s, GameDefs d, GrovesState g, int index)
        {
            var m = g.Moves[index];
            Building b = null;
            for (int i = 0; i < s.Buildings.Count && b == null; i++) if (s.Buildings[i].Id == m.BuildingId) b = s.Buildings[i];
            if (b == null || b.Hp <= 0 || b.Complete) { g.Moves.RemoveAt(index); return; }
            if (--m.TicksLeft > 0) return;
            g.Moves.RemoveAt(index);
            var def = d.buildings[b.Def];
            b.BuildProgress = Math.Min(HalfProgress(d, def), Math.Max(0, def.buildTicks - 1));
            b.Hp = Math.Max(1, Math.Min(b.Hp, HalfHp(d, def)));
            if (def.buildTicks <= 0) { b.Complete = true; return; }
            if (b.Owner >= 0 && b.Owner < s.Builders.Length)
                s.Builders[b.Owner].Queue.Add(new BuildOrder { Def = b.Def, Origin = b.Origin, BuildingId = b.Id });
        }

        // ---------------- Shared hooks ----------------

        internal static bool Apply(MatchState s, GameDefs d, Command c)
        {
            switch (c)
            {
                case Regrow r: if (d.groves != null) ApplyRegrow(s, d, c.Player, r.At); return true;
                case StrikeCamp m: if (d.groves != null) ApplyStrike(s, d, c.Player, m.BuildingId, m.Origin); return true;
            }
            return false;
        }

        /// <summary>The percent of its speed the unit keeps for the thicket it stands in (100: none).</summary>
        internal static int SpeedPercent(MatchState s, GameDefs d, Unit u, int tile)
        {
            var g = s.Groves;
            if (g.Thicket == null || g.Regrown.Count == 0) return 100;
            int owner = g.Thicket[tile] - 1;
            if (owner < 0 || !Sides.Hostile(s, owner, u.Owner)) return 100;
            int pct = d.groves.thicketSpeedPercent;
            return pct <= 0 || pct >= 100 ? 100 : pct;
        }

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            var g = s.Groves;
            if (g.Plays.Length == 0) return;
            h.Add(g.Plays.Length);
            for (int p = 0; p < g.Plays.Length; p++)
            {
                h.Add(g.Plays[p]); h.Add(g.RegrowCooldown[p]); h.Add(g.WoodRemainder[p]); h.Add(g.FoodRemainder[p]);
                h.Add(g.WoodPaid[p]); h.Add(g.FoodPaid[p]);
            }
            h.Add(g.Regrown.Count);
            for (int i = 0; i < g.Regrown.Count; i++) { h.Add(g.Regrown[i].Index); h.Add(g.Regrown[i].Owner); }
            h.Add(g.Moves.Count);
            for (int i = 0; i < g.Moves.Count; i++)
            {
                var m = g.Moves[i];
                h.Add(m.BuildingId); h.Add(m.Owner); h.Add(m.From.X); h.Add(m.From.Y); h.Add(m.TicksLeft); h.Add(m.Total);
            }
        }

        internal static void Validate(GameDefs d, List<string> errors)
        {
            var r = d.groves;
            if (r == null) return;
            if (string.IsNullOrEmpty(r.race) || RaceSystem.Index(d, r.race) < 0) errors.Add("groves.race '" + r.race + "' is not a race");
            if (string.IsNullOrEmpty(r.name) || string.IsNullOrEmpty(r.cardText) || string.IsNullOrEmpty(r.regrowName) || string.IsNullOrEmpty(r.strikeName)) errors.Add("groves needs name, cardText, regrowName and strikeName");
            if (r.groveRadius < 1 || r.groveRadius > 12) errors.Add("groves.groveRadius must be 1..12");
            if (r.woodPerTilePerMinute < 0 || r.maxTiles < 0 || r.foodPerWaterTilePerMinute < 0 || r.maxWaterTiles < 0 || r.waterRadius < 0 || r.waterRadius > 16) errors.Add("groves trickle numbers must not be negative (waterRadius 0..16)");
            if (r.payEveryTicks < 1) errors.Add("groves.payEveryTicks must be at least 1");
            if (r.regrowCooldownTicks < 1 || r.regrowRadius < 0 || r.regrowRadius > 3 || r.regrowReachTiles < 1) errors.Add("groves regrow: cooldown at least 1, radius 0..3, reach at least 1");
            if (r.thicketSpeedPercent < 0 || r.thicketSpeedPercent > 100) errors.Add("groves.thicketSpeedPercent must be 0..100");
            if (r.strikeCategories == null || r.strikeCategories.Count == 0) errors.Add("groves.strikeCategories is empty");
            if (r.strikeCostWood < 0 || r.strikePackTicks < 0 || r.strikeTicksPerTile < 0 || r.strikeHealthPercent < 1 || r.strikeHealthPercent > 100) errors.Add("groves strike camp: costs and ticks not negative, health percent 1..100");
            if (r.botRestPercent < 0 || r.botWorkedWoodPerMinute < 1 || r.botRegrowEnemyTiles < 0 || r.botStrikeHpPercent < 0 || r.botStrikeEnemyTiles < 0) errors.Add("groves bot numbers must not be negative (botWorkedWoodPerMinute at least 1)");
        }
    }
}
