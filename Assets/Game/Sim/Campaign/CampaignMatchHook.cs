namespace AgeOfVillages.Sim
{
    /// <summary>
    /// campaign-sim: what a campaign battle gives one town at the start of its match: extra starting gold, buildings
    /// standing complete beside the hall, and a stronger first wave. Null (the default) changes nothing.
    /// </summary>
    public sealed class MatchBonus
    {
        public int StartGold;
        public int FirstWavePercent;
        public string[] FreeBuildings;

        /// <summary>One word for a save's header: "gold/percent/building+building".</summary>
        public string Write()
        {
            return StartGold.ToString(System.Globalization.CultureInfo.InvariantCulture) + "/" + FirstWavePercent.ToString(System.Globalization.CultureInfo.InvariantCulture)
                + "/" + (FreeBuildings != null ? string.Join("+", FreeBuildings) : "");
        }

        /// <summary>Reads <see cref="Write"/>'s word; null for "*" (no bonus). Throws FormatException on anything else.</summary>
        public static MatchBonus Read(string word)
        {
            if (word == "*") return null;
            var f = word.Split('/');
            if (f.Length != 3) throw new System.FormatException("match bonus: " + word);
            return new MatchBonus
            {
                StartGold = int.Parse(f[0], System.Globalization.CultureInfo.InvariantCulture), FirstWavePercent = int.Parse(f[1], System.Globalization.CultureInfo.InvariantCulture),
                FreeBuildings = f[2].Length > 0 ? f[2].Split('+') : new string[0],
            };
        }
    }

    /// <summary>campaign-sim: the first-wave boost still to come, per player. Empty (no array) in a match without bonuses.</summary>
    public sealed class BoostState
    {
        /// <summary>Per player, the percent the next wave that fields a unit gets on hp and damage; 0 once used.</summary>
        public int[] WavePercent;
    }

    /// <summary>
    /// campaign-sim: applies <see cref="MatchSetup.Bonuses"/> when a match is made, and the first-wave boost when
    /// that wave spawns. With no bonuses nothing is touched and nothing enters the checksum.
    /// </summary>
    public static class CampaignMatchHook
    {
        public static void Init(MatchState s, GameDefs d, MatchSetup setup)
        {
            var bonuses = setup.Bonuses;
            if (bonuses == null) return;
            bool any = false;
            for (int p = 0; p < s.Players.Length && p < bonuses.Length; p++)
            {
                var b = bonuses[p];
                if (b == null) continue;
                if (b.StartGold > 0) s.Players[p].Gold += b.StartGold * 1000;
                if (b.FirstWavePercent > 0)
                {
                    if (s.Boost.WavePercent == null) s.Boost.WavePercent = new int[s.Players.Length];
                    s.Boost.WavePercent[p] = b.FirstWavePercent;
                    any = true;
                }
                if (b.FreeBuildings != null)
                    foreach (var id in b.FreeBuildings) PlaceFree(s, d, p, id);
            }
            if (!any) s.Boost.WavePercent = null;
        }

        /// <summary>The percent the player's coming wave gets on hp and damage (0 with no boost left).</summary>
        public static int WavePercent(MatchState s, int player)
        {
            var w = s.Boost.WavePercent;
            return w == null || player >= w.Length ? 0 : w[player];
        }

        /// <summary>After a wave: once one has fielded a unit, the boost is spent.</summary>
        public static void AfterWave(MatchState s, int player, bool fielded)
        {
            var w = s.Boost.WavePercent;
            if (fielded && w != null && player < w.Length) w[player] = 0;
        }

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            var w = s.Boost.WavePercent;
            if (w == null) return;
            h.Add(w.Length);
            for (int i = 0; i < w.Length; i++) h.Add(w[i]);
        }

        /// <summary>
        /// Puts a complete building of this def beside the player's hall: the first valid site, scanning square rings
        /// out from the hall (row by row in each ring). Skipped when the def is unknown or nothing fits.
        /// </summary>
        public static bool PlaceFree(MatchState s, GameDefs d, int player, string id)
        {
            int def = DefIndex.Building(d, id);
            if (def < 0) return false;
            var bd = d.buildings[def];
            var hall = s.Map.TownHalls[player];
            int cx = hall.X + 1, cy = hall.Y + 1;
            for (int r = 3; r <= 14; r++)
                for (int y = cy - r; y <= cy + r; y++)
                    for (int x = cx - r; x <= cx + r; x++)
                    {
                        int ex = x - cx, ey = y - cy;
                        if ((ex < 0 ? -ex : ex) != r && (ey < 0 ? -ey : ey) != r) continue;
                        var at = new TilePos(x, y);
                        if (Placement.Validate(s, d, player, def, at) != PlacementResult.Ok) continue;
                        var b = new Building { Id = s.NextEntityId++, Owner = player, Def = def, Origin = at, Hp = bd.hp, BuildProgress = bd.buildTicks, Complete = true };
                        b.Hp = TownTech.MaxHp(s, d, b);
                        s.Buildings.Add(b);
                        s.Occupancy.Set(b, bd);
                        return true;
                    }
            return false;
        }
    }
}
