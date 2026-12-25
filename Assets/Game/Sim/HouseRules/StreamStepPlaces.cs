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
            int def = r == null ? -1 : DefIndex.Building(d, r.station);
            if (def < 0 || TownTech.HallTier(s, player) < 3 || Has(s, d, player, r.station) || !Stream.Offered(s, d, def, player)) return default(NextStep);
            FactionSystem.BuildingCost(s, d, player, def, out int wood, out int gold, out int stone);
            var p = s.Players[player];
            if (p.Wood / 1000 < wood || p.Stone / 1000 < stone || p.Gold / 1000 < gold + StationSpareGold) return default(NextStep);
            return Place(s, d, player, r.station, "Spare gold: a Railroad Station sends trains of soldiers to the front.");
        }
    }
}
