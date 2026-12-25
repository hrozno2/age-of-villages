namespace AgeOfVillages.Sim
{
    public static partial class StreamStep
    {
        /// <summary>Gold the town keeps after paying for the Railroad Station before the line suggests it.</summary>
        const int StationSpareGold = 200;

        /// <summary>The Railroad Station, once a grown town that may have one can pay for it now with gold to spare (so it never holds up the basics).</summary>
        static NextStep PlaceStep(MatchState s, GameDefs d, int player)
        {
            var r = d.houseRules.stream.places;
            if (r == null || TownTech.HallTier(s, player) < 3 || !Ready(s, d, player, r.station, StationSpareGold)) return default(NextStep);
            return Place(s, d, player, r.station, "Spare gold: a Railroad Station sends trains of soldiers to the front.");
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
    }
}
