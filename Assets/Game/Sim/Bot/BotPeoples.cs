using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    // Peoples round: how the bot plays its people's mechanic (numbers: peoples.supply.bot and peoples.ruckus.bot).
    public sealed partial class BotController
    {
        /// <summary>Whether the bot uses its people's mechanic at all (the harness turns it off to measure the mechanic). On by default.</summary>
        public bool UsesPeoples = true;

        [NotSaved] int[] laneLead;

        // Humans: one Freight Depot, once the town trains fighters, sited like any building (so near the hall, where
        // most of the town is within road reach). Only when the setup named the bot's race, so a match set up without
        // races keeps today's build. True when it placed the Depot.
        bool PeoplesBuild(MatchState s, GameDefs d, List<Command> output)
        {
            if (!UsesPeoples || d.peoples == null || d.peoples.supply == null || d.peoples.supply.bot == null) return false;
            if (PeoplesSystem.Kind(s, player) != PeopleKind.Supply || !PeoplesSystem.Named(s, player)) return false;
            var bot = d.peoples.supply.bot;
            int depot = PeoplesSystem.DepotDef(s, d);
            if (depot < 0 || s.Tick < bot.depotFromTicks || s.Builders[player].Queue.Count > 0 || !MaySite(s, depot)) return false;
            int training = 0;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner != player || b.Hp <= 0) continue;
                if (b.Def == depot) return false; // one is enough: built or on the way
                if (b.Complete && SupplyLine.IsTraining(d, b.Def)) training++;
            }
            if (training < bot.depotMinTraining) return false;
            FactionSystem.BuildingCost(s, d, player, depot, out int wood, out int gold, out int stone);
            var p = s.Players[player];
            if (p.Wood < wood * 1000L || p.Gold < gold * 1000L || p.Stone < stone * 1000L) return false;
            if (!FindSite(s, d, depot, out TilePos at)) { noSiteVersion[depot] = s.Occupancy.Version; return false; }
            output.Add(new PlaceBuilding { Player = player, Def = depot, Origin = at });
            return true;
        }

        // The town abilities. Humans: the freight goes down the lane where the enemy's fighters outnumber the bot's by
        // the most, when that is at least freightLead. Orcs: a post is slung beside a camp one of the bot's heroes and
        // an enemy hero are both at.
        void Peoples(MatchState s, GameDefs d, List<Command> output)
        {
            if (!UsesPeoples || d.peoples == null) return;
            var kind = PeoplesSystem.Kind(s, player);
            if (kind == PeopleKind.Supply) Freight(s, d, output);
            else if (kind == PeopleKind.Ruckus) Sling(s, d, output);
        }

        void Freight(MatchState s, GameDefs d, List<Command> output)
        {
            var r = d.peoples.supply;
            if (r == null || r.bot == null || !SupplyLine.Active(s) || SupplyLine.CheckFreight(s, d, player, 0) != PeoplesResult.Ok) return;
            int lanes = s.Map.Lanes.Length;
            if (laneLead == null || laneLead.Length < lanes) laneLead = new int[lanes];
            for (int l = 0; l < lanes; l++) laneLead[l] = 0;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (u.Hp <= 0 || u.IsHero || u.Lane < 0 || u.Lane >= lanes || u.Owner < 0 || u.Owner >= s.Players.Length) continue;
                laneLead[u.Lane] += Sides.Hostile(s, u.Owner, player) ? 1 : -1;
            }
            int best = -1;
            for (int l = 0; l < lanes; l++)
                if (laneLead[l] >= r.bot.freightLead && (best < 0 || laneLead[l] > laneLead[best])) best = l;
            if (best >= 0 && SupplyLine.CheckFreight(s, d, player, best) == PeoplesResult.Ok) output.Add(new CallFreight { Player = player, Lane = best });
        }

        void Sling(MatchState s, GameDefs d, List<Command> output)
        {
            var r = d.peoples.ruckus;
            int sling = PeoplesSystem.SlingDef(s, d);
            if (r == null || r.bot == null || r.sling == null || sling < 0 || s.Tick % 10 != 0) return;
            if (RuckusSystem.SlingWait(s, player) > 0 || s.Players[player].Wood < r.bot.slingAboveWood * 1000L) return;
            var camps = s.Lane.Camps;
            long reach = r.bot.slingContestRange, reachSq = reach * reach;
            for (int c = 0; c < camps.Length; c++)
            {
                var at = Geo.TileCenter(camps[c].Pos);
                bool mine = false, theirs = false;
                foreach (var h in s.Heroes)
                {
                    var u = HeroSystem.HeroUnit(s, h);
                    if (u == null || u.Hp <= 0 || Geo.DistSq(u.Pos, at) > reachSq) continue;
                    if (!Sides.Hostile(s, h.Owner, player)) mine = true; else theirs = true;
                }
                if (!mine || !theirs) continue;
                // The free tile nearest the camp, ring by ring.
                for (int ring = 1; ring <= r.sling.campReach; ring++)
                    for (int y = camps[c].Pos.Y - ring; y <= camps[c].Pos.Y + ring; y++)
                        for (int x = camps[c].Pos.X - ring; x <= camps[c].Pos.X + ring; x++)
                        {
                            if (System.Math.Abs(x - camps[c].Pos.X) != ring && System.Math.Abs(y - camps[c].Pos.Y) != ring) continue;
                            var spot = new TilePos(x, y);
                            if (Placement.Validate(s, d, player, sling, spot) != PlacementResult.Ok) continue;
                            output.Add(new PlaceBuilding { Player = player, Def = sling, Origin = spot });
                            return;
                        }
            }
        }
    }
}
