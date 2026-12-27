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
        /// <summary>The final battle's towns (see <see cref="SiegeTowns"/>): wood, food and people on top of the start, the
        /// hall's tier, the Town Wall's level (standing), the heroes' level, and a lasting percent on fighters and heroes.</summary>
        public int Wood, Food, People, HallTier, WallLevel, HeroLevel, GuardPercent;
        /// <summary>Stone on top of the start: a war chest's.</summary>
        public int Stone;

        /// <summary>One word for a save's header: "gold/percent/building+building", and for a town of the final battle
        /// "/wood+food+people+hallTier+wallLevel+heroLevel+guardPercent" after it, with "+stone" when there is any.</summary>
        public string Write()
        {
            return StartGold.ToString(System.Globalization.CultureInfo.InvariantCulture) + "/" + FirstWavePercent.ToString(System.Globalization.CultureInfo.InvariantCulture)
                + "/" + (FreeBuildings != null ? string.Join("+", FreeBuildings) : "")
                + (Wood == 0 && Food == 0 && People == 0 && HallTier == 0 && WallLevel == 0 && HeroLevel == 0 && GuardPercent == 0 && Stone == 0 ? ""
                    : "/" + string.Join("+", System.Array.ConvertAll(new[] { Wood, Food, People, HallTier, WallLevel, HeroLevel, GuardPercent }, n => n.ToString(System.Globalization.CultureInfo.InvariantCulture)))
                        + (Stone == 0 ? "" : "+" + Stone.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        }

        /// <summary>Reads <see cref="Write"/>'s word; null for "*" (no bonus). Throws FormatException on anything else.</summary>
        public static MatchBonus Read(string word)
        {
            if (word == "*") return null;
            var f = word.Split('/');
            if (f.Length != 3 && f.Length != 4) throw new System.FormatException("match bonus: " + word);
            var town = f.Length == 4 ? System.Array.ConvertAll(f[3].Split('+'), n => int.Parse(n, System.Globalization.CultureInfo.InvariantCulture)) : new int[7];
            if (town.Length != 7 && town.Length != 8) throw new System.FormatException("match bonus: " + word);
            return new MatchBonus
            {
                StartGold = int.Parse(f[0], System.Globalization.CultureInfo.InvariantCulture), FirstWavePercent = int.Parse(f[1], System.Globalization.CultureInfo.InvariantCulture),
                FreeBuildings = f[2].Length > 0 ? f[2].Split('+') : new string[0],
                Wood = town[0], Food = town[1], People = town[2], HallTier = town[3], WallLevel = town[4], HeroLevel = town[5], GuardPercent = town[6], Stone = town.Length > 7 ? town[7] : 0,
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
                SiegeTowns.Settle(s, d, p, b); // the final battle: nothing for a bonus without its fields
                if (b.FreeBuildings != null)
                    foreach (var id in b.FreeBuildings) if (SeatSystem.Active(s)) SiegeTowns.Place(s, d, p, id); else PlaceFree(s, d, p, id);
            }
            if (!any) s.Boost.WavePercent = null;
        }

        /// <summary>The percent the player's coming wave gets on hp and damage (0 with no boost left).</summary>
        public static int WavePercent(MatchState s, int player)
        {
            var w = s.Boost.WavePercent;
            return w == null || player >= w.Length ? 0 : w[player];
        }

        /// <summary>The core game: the percent this town's next soldier gets, one of its first few.</summary>
        internal static int FirstSoldiers(MatchState s, GameDefs d, int player)
        {
            return s.HouseRules.BoardSent[player] < d.houseRules.stream.firstSoldiers ? WavePercent(s, player) : 0;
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
                        Stream.Placed(s, d, b);
                        return true;
                    }
            return false;
        }
    }
}
