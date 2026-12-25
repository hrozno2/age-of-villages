namespace AgeOfVillages.Sim
{
    public static partial class StreamStep
    {
        /// <summary>Gold the town keeps after paying for the Railroad Station before the line suggests it.</summary>
        const int StationSpareGold = 200;

        /// <summary>
        /// The University, Monastery, Jail or Railroad Station when it is the useful next thing and the town can pay for it
        /// now (so these never hold up the basics with a "saving" line). None once the town has one.
        /// </summary>
        static NextStep PlaceStep(MatchState s, GameDefs d, int player)
        {
            var r = d.houseRules.stream.places;
            if (r == null) return default(NextStep);
            int tier = TownTech.HallTier(s, player);
            if (tier >= 2 && Turrets(s, d, player) >= 3 && Ready(s, d, player, r.university, 0))
                return Place(s, d, player, r.university, "Three turrets: a University makes them hit harder and last longer.");
            if (FreeRelic(s) && Ready(s, d, player, r.monastery, 0))
                return Place(s, d, player, r.monastery, "A relic lies free: with a Monastery your heroes bring relics home for gold.");
            if (tier >= 2 && Ready(s, d, player, r.jail, 0))
                return Place(s, d, player, r.jail, "A Jail holds enemy heroes who fall in your town twice as long.");
            if (tier >= 3 && Ready(s, d, player, r.station, StationSpareGold))
                return Place(s, d, player, r.station, "Spare gold: a Railroad Station sends trains of soldiers to the front.");
            return default(NextStep);
        }

        // Whether the building exists here, the hall is high enough, the town has none yet and can pay with gold to spare.
        static bool Ready(MatchState s, GameDefs d, int player, string id, int spareGold)
        {
            int def = DefIndex.Building(d, id);
            if (def < 0 || BuildBoard.HallTierFor(s, d, player, def) > TownTech.HallTier(s, player) || Has(s, d, player, id) || !Stream.Offered(s, d, def, player)) return false;
            FactionSystem.BuildingCost(s, d, player, def, out int wood, out int gold);
            var p = s.Players[player];
            return p.Wood / 1000 >= wood && p.Gold / 1000 >= gold + spareGold;
        }

        static int Turrets(MatchState s, GameDefs d, int player)
        {
            int n = 0;
            foreach (var b in s.Buildings)
                if (b.Owner == player && b.Complete && d.buildings[b.Def].towerDamage > 0 && d.buildings[b.Def].laneTier == 0) n++;
            return n;
        }

        static bool FreeRelic(MatchState s)
        {
            foreach (var relic in s.HouseRules.Relics) if (relic.Carrier < 0 && relic.Home == 0) return true;
            return false;
        }
    }
}
