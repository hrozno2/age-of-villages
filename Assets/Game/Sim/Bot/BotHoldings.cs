using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// How the bot guards what it gathers outside its town (town-wall round, Badlands): it fortifies a camp or Depot once
    /// it has been hit, puts an Outpost by each of its fort.botOutposts richest outlying camps from fort.botOutpostFromTicks,
    /// and turns hauler escorts on once fort.botEscortDrops loads were dropped to raids. It keeps fort.botReserveWood /
    /// Gold in stock and sends at most one command of each kind a think. Commands only; it never writes the state.
    /// </summary>
    public sealed class BotHoldings
    {
        readonly List<int> raided = new List<int>();

        /// <summary>As the bot asks, on its side's view of the match (<see cref="Blind.For"/>).</summary>
        public void Think(int player, Match m, List<Command> output) { Think(player, Blind.For(m.State, m.Defs, player), m.Defs, output); }

        public void Think(int player, MatchState s, GameDefs d, List<Command> output)
        {
            if (!FortSystem.Active(s, d) || !Gathering.Active(s, d)) return;
            var r = d.fort;
            var p = s.Players[player];
            long wood = p.Wood - r.botReserveWood * 1000L, gold = p.Gold - r.botReserveGold * 1000L;

            // A camp or Depot that has lost health was raided: fortify it.
            foreach (var b in s.Buildings)
                if (b.Owner == player && b.Complete && b.Hp > 0 && Gathering.IsGatherBuilding(d, b.Def) && b.Hp < TownTech.MaxHp(s, d, b) && !raided.Contains(b.Id))
                    raided.Add(b.Id);
            foreach (int id in raided)
            {
                if (FortSystem.CheckFortify(s, d, player, id) != FortResult.Ok) continue;
                if (wood < r.fortifyCostWood * 1000L || gold < r.fortifyCostGold * 1000L) break;
                output.Add(new FortifyBuilding { Player = player, BuildingId = id });
                wood -= r.fortifyCostWood * 1000L; gold -= r.fortifyCostGold * 1000L;
                break;
            }

            if (r.botEscortDrops > 0 && s.Gather.Drops[player] >= r.botEscortDrops && !FortSystem.Side(s, player).Escorts
                && FortSystem.CheckEscort(s, d, player, true) == FortResult.Ok && gold >= r.escortGoldPerMinute * 5000L)
                output.Add(new SetHaulerEscort { Player = player, On = true });

            int outpost = FortSystem.OutpostDef(d);
            if (outpost < 0 || s.Tick < r.botOutpostFromTicks || s.Builders[player].Queue.Count > 0) return;
            if (Outworks.On(s, d) && s.Tick >= d.land.outworks.botFromTicks)
                foreach (var b in s.Buildings)
                {
                    // Land round: then what its Outposts want round them.
                    if (b.Def != outpost || b.Owner != player || !b.Complete || b.Hp <= 0) continue;
                    int want = Outworks.BotWants(s, d, player, b);
                    if (want < 0 || wood < d.buildings[want].costWood * 1000L || gold < d.buildings[want].costGold * 1000L) continue;
                    if (!Outworks.BotSpot(s, d, player, b, want, out var spot)) continue;
                    output.Add(new PlaceBuilding { Player = player, Def = want, Origin = spot });
                    return;
                }
            if (FortSystem.Outposts(s, d, player) >= (Outworks.On(s, d) ? Outworks.Cap(s, d, player) : System.Math.Min(r.botOutposts, r.outpostCap))) return;
            var od = d.buildings[outpost];
            if (wood < od.costWood * 1000L || gold < od.costGold * 1000L) return;
            var camp = RichestUnwatched(s, d, player, outpost);
            if (camp == null) return;
            if (Spot(s, d, player, outpost, camp, out var at)) output.Add(new PlaceBuilding { Player = player, Def = outpost, Origin = at });
        }

        // The player's outlying camp (outside its build zone) on the richest point with no Outpost of its own within the
        // outpost reach of the point; lowest id on ties. Null for none.
        static Building RichestUnwatched(MatchState s, GameDefs d, int player, int outpost)
        {
            Building best = null;
            int bestRich = -1;
            int reach = d.fort.outpostReachTiles;
            foreach (var b in s.Buildings)
            {
                if (b.Owner != player || !b.Complete || b.Hp <= 0 || !Gathering.IsCamp(d, b.Def)) continue;
                int point = Gathering.PointOf(s, d, b);
                if (!Gathering.SiteOf(s, d, b, out var site) || Land.Idle(s, d, b)) continue;
                if (Placement.InZone(s, d, player, site)) continue;
                bool watched = false;
                foreach (var o in s.Buildings)
                    if (o.Owner == player && o.Def == outpost && System.Math.Abs(o.Origin.X - site.X) <= reach && System.Math.Abs(o.Origin.Y - site.Y) <= reach) watched = true;
                if (watched) continue;
                int rich = Gathering.RichnessAt(s, d, point);
                if (rich > bestRich || (rich == bestRich && b.Id < best.Id)) { best = b; bestRich = rich; }
            }
            return best;
        }

        // A valid Outpost tile within reach of the camp's point, nearest the camp's centre.
        static bool Spot(MatchState s, GameDefs d, int player, int outpost, Building camp, out TilePos at)
        {
            Gathering.SiteOf(s, d, camp, out var pt);
            var c = Gathering.Centre(d, camp);
            int reach = d.fort.outpostReachTiles;
            at = new TilePos(-1, -1);
            long best = long.MaxValue;
            int side = Land.SideOf(s, d, player); // ties as seen from the player's own side of the map
            for (int y = pt.Y - reach; y <= pt.Y + reach; y++)
                for (int x = pt.X - reach; x <= pt.X + reach; x++)
                {
                    var t = new TilePos(x, y);
                    long dist = Geo.DistSq(Geo.TileCenter(t), c);
                    if (dist > best || (dist == best && (y * side > at.Y * side || (y == at.Y && x * side > at.X * side))) || dist < 2L * Geo.Tile * Geo.Tile) continue; // not hard against the camp: haulers pass
                    if (Placement.Validate(s, d, player, outpost, t) != PlacementResult.Ok) continue;
                    best = dist; at = t;
                }
            return at.X >= 0;
        }
    }
}
