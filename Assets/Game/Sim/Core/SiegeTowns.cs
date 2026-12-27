using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>One seat of a match with several: its nation, its people and what it starts with.</summary>
    public sealed class SeatPlan
    {
        public string[] Factions, Races;
        public MatchBonus[] Bonuses;
    }

    /// <summary>
    /// The final battle's towns: who sits where, and setting a town down as the "siege" data describes it, the hags'
    /// city above all: its tier, its wall, its streets of finished buildings, its people and its grown heroes.
    /// </summary>
    public static class SiegeTowns
    {
        // Building rows keep this far off the town's own roads, so its fighters can leave.
        const int RoadClear = 3;

        /// <summary>
        /// The five seats of the final battle: the player's town, the city (seat 1), then the nations that march (in the
        /// order given; sworn says how each came), then towns of volunteers.
        /// </summary>
        public static SeatPlan Plan(GameDefs d, string playerFaction, MatchBonus playerBonus, IList<string> joined, IList<bool> sworn, string cityFaction, MatchBonus cityBonus)
        {
            const int seats = BlackSpire.Seats, city = BlackSpire.City;
            var r = d.siege ?? new SiegeRules();
            var plan = new SeatPlan { Factions = new string[seats], Races = new string[seats], Bonuses = new MatchBonus[seats] };
            plan.Factions[0] = Faction(d, playerFaction);
            plan.Races[0] = Race(d, r.Nation(playerFaction));
            plan.Bonuses[0] = playerBonus;
            for (int p = city + 1; p < seats; p++)
            {
                int n = p - city - 1;
                bool marches = joined != null && n < joined.Count;
                var nation = marches ? r.Nation(joined[n]) : null;
                var town = nation == null ? r.volunteers : sworn != null && n < sworn.Count && !sworn[n] ? nation.taken : nation.sworn;
                plan.Factions[p] = marches ? Faction(d, joined[n]) : null;
                plan.Races[p] = Race(d, nation);
                plan.Bonuses[p] = town == null ? null : town.Bonus();
            }
            plan.Factions[city] = Faction(d, cityFaction);
            plan.Races[city] = CityRace(d);
            plan.Bonuses[city] = Add(r.city == null ? null : r.city.Bonus(), cityBonus);
            return plan;
        }

        /// <summary>The city's people: the first race of siege.cityRaces this build has; null for the default.</summary>
        public static string CityRace(GameDefs d)
        {
            if (d.siege != null && d.siege.cityRaces != null)
                foreach (var id in d.siege.cityRaces) if (HasRace(d, id)) return id;
            return null;
        }

        static string Race(GameDefs d, SiegeNation n) { return n != null && HasRace(d, n.race) ? n.race : null; }

        static bool HasRace(GameDefs d, string id)
        {
            if (string.IsNullOrEmpty(id) || d.races == null || d.races.races == null) return false;
            foreach (var r in d.races.races) if (r.id == id) return true;
            return false;
        }

        static string Faction(GameDefs d, string id)
        {
            if (BuildBoard.OfFaction(d, id) >= 0) return id;
            if (string.IsNullOrEmpty(id) || d.factions == null || d.factions.factions == null) return null;
            foreach (var f in d.factions.factions) if (f.id == id) return id;
            return null;
        }

        // The campaign's own bonus on top of the town's.
        static MatchBonus Add(MatchBonus a, MatchBonus b)
        {
            if (a == null || b == null) return a ?? b;
            a.StartGold += b.StartGold;
            a.Wood += b.Wood;
            a.Stone += b.Stone;
            a.FirstWavePercent += b.FirstWavePercent;
            if (b.FreeBuildings == null) return a;
            var all = new List<string>(a.FreeBuildings ?? new string[0]);
            all.AddRange(b.FreeBuildings);
            a.FreeBuildings = all.ToArray();
            return a;
        }

        /// <summary>What a bonus gives beyond gold, a first wave and single free buildings (see <see cref="CampaignMatchHook"/>).</summary>
        internal static void Settle(MatchState s, GameDefs d, int player, MatchBonus b)
        {
            var p = s.Players[player];
            p.Wood += b.Wood * 1000;
            p.Stone += b.Stone * 1000;
            p.Food += b.Food * 1000;
            if (b.GuardPercent > 0 && SeatSystem.Active(s)) s.Seats.Guard[player] = b.GuardPercent;

            int tier = Math.Min(b.HallTier, TownTech.MaxTier(d));
            if (tier > 1 && s.Tech.Players != null)
            {
                s.Tech.Players[player].HallTier = tier;
                for (int i = 0; i < s.Buildings.Count; i++)
                    if (s.Buildings[i].Owner == player) s.Buildings[i].Hp = TownTech.MaxHp(s, d, s.Buildings[i]);
            }
            if (b.WallLevel > 0) FortSystem.RaiseAll(s, d, player, b.WallLevel);
            for (int slot = 0; slot < s.TeamSize && b.GuardPercent > 0 && SeatSystem.Active(s); slot++) Teams.At(s, player, slot).Guard = b.GuardPercent;
            if ((b.HeroLevel > 1 || b.GuardPercent > 0) && d.rules.heroLevelXp != null)
                for (int slot = 0; slot < s.TeamSize; slot++)
                {
                    var h = Teams.At(s, player, slot);
                    h.Level = Math.Min(Math.Max(1, b.HeroLevel), d.rules.heroLevelXp.Count);
                    h.Xp = d.rules.heroLevelXp[h.Level - 1];
                    var u = HeroSystem.HeroUnit(s, h);
                    if (u == null) continue;
                    HeroSystem.ApplyLevel(d, h, u);
                    u.Hp = u.MaxHp;
                }
            p.Population += b.People;
        }

        /// <summary>
        /// A finished building in a town of many: rings out from the hall, off the town's roads and a tile from its
        /// neighbours, the towers from the edge inward. False when nothing fits (the town is full).
        /// </summary>
        internal static bool Place(MatchState s, GameDefs d, int player, string id)
        {
            int def = DefIndex.Building(d, id);
            if (def < 0) return false;
            var bd = d.buildings[def];
            var pl = s.Players[player];
            int wood = pl.Wood, gold = pl.Gold, stone = pl.Stone;
            pl.Wood = pl.Gold = pl.Stone = 100000 * 1000; // the rules for a site, without its price
            var hall = s.Map.TownHalls[player];
            int cx = hall.X + 1, cy = hall.Y + 1;
            bool edge = bd.towerRange > 0, placed = false;
            for (int k = 0; k < 10 && !placed; k++)
            {
                int r = edge ? 12 - k : 4 + k;
                for (int y = cy - r; y <= cy + r && !placed; y++)
                    for (int x = cx - r; x <= cx + r && !placed; x++)
                    {
                        if (Math.Abs(x - cx) != r && Math.Abs(y - cy) != r) continue;
                        // The wide way round: rows first, then the quarter the last one left emptiest comes of itself.
                        var at = new TilePos(x, y);
                        if (!Roomy(s, player, at, bd, edge ? 3 : 1)) continue;
                        if (Placement.Validate(s, d, player, def, at) != PlacementResult.Ok) continue;
                        var b = new Building { Id = s.NextEntityId++, Owner = player, Def = def, Origin = at, Hp = bd.hp, BuildProgress = bd.buildTicks, Complete = true };
                        b.Hp = TownTech.MaxHp(s, d, b);
                        s.Buildings.Add(b);
                        s.Occupancy.Set(b, bd);
                        Stream.Placed(s, d, b);
                        placed = true;
                    }
            }
            pl.Wood = wood; pl.Gold = gold; pl.Stone = stone;
            return placed;
        }

        static bool Roomy(MatchState s, int player, TilePos at, BuildingDef bd, int gap)
        {
            for (int y = at.Y - gap; y < at.Y + bd.height + gap; y++)
                for (int x = at.X - gap; x < at.X + bd.width + gap; x++)
                    if (s.Map.InBounds(x, y) && s.Occupancy.BuildingAt(new TilePos(x, y)) != 0) return false;
            for (int y = at.Y; y < at.Y + bd.height; y++)
                for (int x = at.X; x < at.X + bd.width; x++)
                    if (OnRoad(s, player, x, y)) return false;
            return true;
        }

        static bool OnRoad(MatchState s, int player, int x, int y)
        {
            for (int l = 0; l < s.Map.Lanes.Length; l++)
            {
                if (!Lanes.Ends(s, l, player)) continue;
                var w = s.Map.Lanes[l].Waypoints;
                for (int k = 0; k + 1 < w.Length; k++)
                {
                    long dx = w[k + 1].X - w[k].X, dy = w[k + 1].Y - w[k].Y, len2 = dx * dx + dy * dy;
                    long dot = (x - w[k].X) * dx + (y - w[k].Y) * dy;
                    if (dot < 0) dot = 0; else if (dot > len2) dot = len2;
                    long ex = (x - w[k].X) * len2 - dx * dot, ey = (y - w[k].Y) * len2 - dy * dot;
                    if (ex * ex + ey * ey < RoadClear * RoadClear * len2 * len2) return true;
                }
            }
            return false;
        }
    }
}
