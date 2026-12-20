using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    // Content wave: how the bot uses Ironhorse Cut's switch, the Wheelhouse's Wheel and the storm answers (numbers: frontier).
    public sealed partial class BotController
    {
        // One building at a time, with the builder idle and the price in hand: a Switch House on the Cut, then rods or
        // braziers by its lane towers under the weather they answer, then a Croupier's Post. True when it placed one.
        bool FrontierBuild(MatchState s, GameDefs d, List<Command> output)
        {
            var r = d.frontier;
            if (r == null || s.Map.Lanes.Length == 0 || s.Tick % 10 != 0 || s.Builders[player].Queue.Count > 0) return false;
            var f = s.Frontier;
            if (f.Freight.On && r.freight.switchHouse != null && s.Tick >= r.freight.switchHouse.botFromTicks
                && Wants(s, d, FrontierSystem.SwitchDef(s, d), 1) && RailSite(s, d, output)) return true;
            if (r.storm != null && r.storm.rod != null && StormAnswers.RodUseful(s) && s.Tick >= r.storm.rod.botFromTicks
                && Wants(s, d, FrontierSystem.RodDef(s, d), r.storm.rod.botCount) && PostSite(s, d, FrontierSystem.RodDef(s, d), r.storm.rod, output)) return true;
            if (r.storm != null && r.storm.brazier != null && StormAnswers.BrazierUseful(s) && s.Tick >= r.storm.brazier.botFromTicks
                && Wants(s, d, FrontierSystem.BrazierDef(s, d), r.storm.brazier.botCount) && PostSite(s, d, FrontierSystem.BrazierDef(s, d), r.storm.brazier, output)) return true;
            if (f.Wheel.On && r.wheel.croupier != null && s.Tick >= r.wheel.croupier.botFromTicks)
            {
                int def = FrontierSystem.CroupierDef(s, d);
                if (Wants(s, d, def, 1))
                {
                    if (FindSite(s, d, def, out TilePos at)) { output.Add(new PlaceBuilding { Player = player, Def = def, Origin = at }); return true; }
                    noSiteVersion[def] = s.Occupancy.Version;
                }
            }
            return Wells(s, d, r.wells, output);
        }

        // Main street's places first, a different kind each, starting with a different one per build order; then levels when rich;
        // then one post by an outer tower at a time. True when it placed or bought something.
        bool Wells(MatchState s, GameDefs d, WellRules r, List<Command> output)
        {
            if (r == null || !WellSystem.On(s, d) || s.Tick < r.botFromTicks) return false;
            // The next hall and the town's first wall come before any of this: their price stays in stock.
            var save = BotGathering.Saving(s, d, player);
            var wall = Walls.Saving(s, d, player);
            long wood = s.Players[player].Wood - (save.Wood + wall.Wood) * 1000L, gold = s.Players[player].Gold - (save.Gold + wall.Gold) * 1000L;
            bool Spare(int def) { return wood >= d.buildings[def].costWood * 1000L && gold >= d.buildings[def].costGold * 1000L; }
            int taken = WellSystem.Taken(s, d, player);
            // The heroes' first building does not wait for the next hall, only for the wall.
            if (taken == 0) { wood += save.Wood * 1000L; gold += save.Gold * 1000L; }
            if (taken < WellSystem.Places(s, d, player))
                for (int k = 0; k < r.kinds.Count; k++)
                {
                    var w = r.kinds[(k + OrderIndex) % r.kinds.Count];
                    int def = DefIndex.Building(d, w.building.id);
                    if (w.byTower || !Spare(def) || !Wants(s, d, def, 1)) continue;
                    if (FindSite(s, d, def, out TilePos at)) { output.Add(new PlaceBuilding { Player = player, Def = def, Origin = at }); return true; }
                    noSiteVersion[def] = s.Occupancy.Version;
                }
            if (taken == 0) return false;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner != player || WellSystem.Of(s, d, b.Def) == null || TownTech.CheckLevel(s, d, player, b.Id) != TechResult.Ok) continue;
                var price = TownTech.LevelPrice(d, b.Def, TownTech.Level(s, b) + 1);
                if (gold < price.Gold * 2000L || wood < price.Wood * 1500L) continue;
                output.Add(new BuyLevel { Player = player, BuildingId = b.Id });
                return true;
            }
            if (s.Tick < r.botTowerFromTicks) return false;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var tower = s.Buildings[i];
                if (tower.Owner != player || tower.Hp <= 0 || d.buildings[tower.Def].laneTier != 1 || WellSystem.FreeBy(s, d, tower) < 1) continue;
                for (int k = 0; k < r.kinds.Count; k++)
                {
                    var w = r.kinds[(k + tower.Lane) % r.kinds.Count];
                    int def = DefIndex.Building(d, w.building.id);
                    if (w.byTower && Spare(def) && Wants(s, d, def, s.Map.Lanes.Length) && Ring(s, d, def, tower.Origin, 2, r.towerReach, output)) return true;
                }
            }
            return false;
        }

        // Fewer than count of them, the price twice over in gold (the heroes' shop and the waves come first) and a site not yet ruled out.
        bool Wants(MatchState s, GameDefs d, int def, int count)
        {
            if (def < 0 || !MaySite(s, def) || FrontierSystem.Count(s, player, def, false) >= count) return false;
            FactionSystem.BuildingCost(s, d, player, def, out int wood, out int gold);
            var p = s.Players[player];
            return p.Wood >= wood * 1000L && p.Gold >= gold * 2000L;
        }

        // The Switch House: the first free spot beside one of the town's rail beds, walking out from the hall.
        bool RailSite(MatchState s, GameDefs d, List<Command> output)
        {
            int def = FrontierSystem.SwitchDef(s, d), reach = d.frontier.freight.switchHouse.railReach;
            for (long along = 4 * Geo.Tile; along <= TownGrowth.Radius(s, d, player) * (long)Geo.Tile; along += 2 * Geo.Tile)
                for (int l = 0; l < s.Map.Lanes.Length; l++)
                {
                    var on = SupplyLine.PointAlong(s, player, l, along, out _);
                    if (Ring(s, d, def, new TilePos(on.X / Geo.Tile, on.Y / Geo.Tile), 3, reach, output)) return true;
                }
            noSiteVersion[def] = s.Occupancy.Version;
            return false;
        }

        // A rod or a brazier: by the standing outer tower (else the inner) with the fewest of them about, the busiest lane first.
        bool PostSite(MatchState s, GameDefs d, int def, StormPostRules r, List<Command> output)
        {
            Building best = null;
            long bestScore = long.MinValue;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                int tier = d.buildings[b.Def].laneTier;
                if (b.Owner != player || b.Hp <= 0 || tier < 1 || tier > 2) continue;
                long score = tier == 1 ? 50 : 0;
                for (int k = 0; k < s.Buildings.Count; k++)
                    if (s.Buildings[k].Def == def && s.Buildings[k].Owner == player && Geo.DistSq(Geo.TileCenter(s.Buildings[k].Origin), Geo.TileCenter(b.Origin)) < 100L * Geo.Tile * Geo.Tile) score -= 1000;
                for (int k = 0; k < s.Units.Count; k++)
                    if (s.Units[k].Owner == player && Geo.DistSq(s.Units[k].Pos, Geo.TileCenter(b.Origin)) < 144L * Geo.Tile * Geo.Tile) score++;
                if (score > bestScore) { bestScore = score; best = b; }
            }
            if (best != null && bestScore > -500 && Ring(s, d, def, best.Origin, 2, r.towerReach, output)) return true;
            noSiteVersion[def] = s.Occupancy.Version;
            return false;
        }

        // The first tile that takes the building, ring by ring round a centre (mirrored for the far town, so both look the same way round).
        bool Ring(MatchState s, GameDefs d, int def, TilePos c, int from, int to, List<Command> output)
        {
            int sign = s.Map.TownHalls[player].Y * 2 > s.Map.Height ? -1 : 1;
            for (int ring = from; ring <= to; ring++)
                for (int y = -ring; y <= ring; y++)
                    for (int x = -ring; x <= ring; x++)
                    {
                        if (Math.Abs(x) != ring && Math.Abs(y) != ring) continue;
                        var at = new TilePos(c.X + x * sign, c.Y + y * sign);
                        if (!s.Map.InBounds(at.X, at.Y) || s.Map.At(at.X, at.Y) == Terrain.Dirt) continue; // never on the road
                        if (Placement.Validate(s, d, player, def, at) != PlacementResult.Ok) continue;
                        output.Add(new PlaceBuilding { Player = player, Def = def, Origin = at });
                        return true;
                    }
            return false;
        }

        // The switch, the Wheel's struck events and the Bucket Brigade.
        void Frontier(MatchState s, GameDefs d, List<Command> output)
        {
            var r = d.frontier;
            if (r == null || s.Tick % 10 != 0) return;
            if (s.Frontier.Freight.On && r.freight.switchHouse != null) BotThrow(s, d, r.freight.switchHouse, output);
            if (s.Frontier.Wheel.On) BotStrike(s, d, output);
            if (r.storm != null && r.storm.brigade != null && s.Tick >= r.storm.brigade.botFromTicks && StormAnswers.CheckHire(s, d, player) == BrigadeResult.Ok
                && s.Players[player].Gold >= r.storm.brigade.costGold * 2000L) output.Add(new HireBrigade { Player = player });
        }

        // Down the lane where the enemy's fighters outnumber the bot's by the most, when that is at least botLead.
        void BotThrow(MatchState s, GameDefs d, SwitchHouseRules r, List<Command> output)
        {
            var st = s.Frontier.Freight;
            if (st.Cooldown[player] > 0 || s.Players[player].Gold < r.costGold * 1500L) return;
            int lanes = s.Map.Lanes.Length;
            if (laneLead == null || laneLead.Length < lanes) laneLead = new int[lanes];
            for (int l = 0; l < lanes; l++) laneLead[l] = 0;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (u.Hp <= 0 || u.IsHero || u.Lane < 0 || u.Lane >= lanes || u.Owner < 0 || u.Owner >= s.Players.Length) continue;
                laneLead[u.Lane] += Sides.Hostile(s, u.Owner, player) ? 1 : -1;
            }
            int best = 0;
            for (int l = 1; l < lanes; l++) if (laneLead[l] > laneLead[best]) best = l;
            if (laneLead[best] < r.botLead || best == st.NextLane) return;
            if (NightFreight.CheckThrow(s, d, player, best) == SwitchResult.Ok) output.Add(new ThrowSwitch { Player = player, Lane = best });
        }

        // Ahead on lane towers it strikes Snake Eyes (its towers are its lead), behind it strikes Gravecall; a second
        // Post strikes Powder Night. A choice once made stands.
        void BotStrike(MatchState s, GameDefs d, List<Command> output)
        {
            int posts = WheelSystem.Posts(s, d, player);
            for (int k = 0; k < posts; k++)
            {
                if (WheelSystem.Ban(s, player, k) != 0) continue;
                int lead = 0;
                for (int i = 0; i < s.Buildings.Count; i++)
                    if (s.Buildings[i].Hp > 0 && d.buildings[s.Buildings[i].Def].laneTier > 0) lead += Sides.Hostile(s, s.Buildings[i].Owner, player) ? -1 : 1;
                var e = k == 1 ? WheelEvent.PowderNight : lead >= 0 ? WheelEvent.SnakeEyes : WheelEvent.Gravecall;
                if (WheelSystem.CheckStrike(s, d, player, k, (int)e) == CroupierResult.Ok) output.Add(new StrikeWheelEvent { Player = player, Slot = k, Event = (int)e });
            }
        }
    }
}
