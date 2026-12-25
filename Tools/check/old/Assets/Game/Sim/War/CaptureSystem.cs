namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Capture points. Per point, the living units within capturePointRadius tiles of its tile centre decide: exactly
    /// one side present that does not own it captures (a new capturer starts from 0), taking ownership after
    /// captureTicks ticks; anything else (both sides, nobody, or only the owner) lets progress fall by 1 toward 0.
    /// Every owned point pays its owner pointGoldPerMinute a minute, the fraction carried per point.
    /// </summary>
    public static class CaptureSystem
    {
        const int TicksPerMinute = 600;

        public static void Step(MatchState s, GameDefs d)
        {
            long radius = (long)d.rules.capturePointRadius * Geo.Tile;
            long radiusSq = radius * radius;
            for (int i = 0; i < s.Points.Length; i++)
            {
                var c = s.Points[i];
                int side = Present(s, Geo.TileCenter(c.Pos), radiusSq);
                if (side >= 0 && Sides.Hostile(s, side, c.Owner))
                {
                    if (c.Capturer != side) { c.Capturer = side; c.Progress = 0; }
                    c.Progress++;
                    if (c.Progress >= d.rules.captureTicks) { c.Owner = side; c.Progress = 0; }
                }
                else if (c.Progress > 0) c.Progress--;
                Pay(s, d, c);
            }
        }

        // The one player with living units in the circle; -1 when nobody is there or more than one side is.
        static int Present(MatchState s, Vec2i centre, long radiusSq)
        {
            int side = -1;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (u.Hp <= 0 || Geo.DistSq(u.Pos, centre) > radiusSq) continue;
                if (side == -1) side = u.Owner;
                else if (Sides.Hostile(s, side, u.Owner)) return -1;
            }
            return side;
        }

        // pointGoldPerMinute * 1000 / 600 milli-gold per tick, carrying the remainder in the point.
        static void Pay(MatchState s, GameDefs d, CapturePoint c)
        {
            if (c.Owner < 0 || c.Owner >= s.Players.Length) return;
            int numerator = GoldRush.TownGold(s, d, d.rules.pointGoldPerMinute * 1000) + c.GoldRemainder;
            s.Players[c.Owner].Gold += numerator / TicksPerMinute;
            c.GoldRemainder = numerator % TicksPerMinute;
        }
    }
}
