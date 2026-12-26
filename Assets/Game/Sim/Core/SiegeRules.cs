using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// The final battle's numbers (defs.json "siege"): four allied towns against the hags' city on
    /// <see cref="MapLayout.BlackSpire"/>. Read only by a match with more than two seats and by the campaign's launcher.
    /// </summary>
    [Serializable]
    public class SiegeRules
    {
        /// <summary>The team that wins when Sundown comes with both sides standing (the city outlasts the siege); -1 compares structure health.</summary>
        public int sundownTeam = -1;
        /// <summary>
        /// The ward over the city: the percent of damage its hall takes with 0, 1, 2 ... of its lanes broken (no tower
        /// of it left in the lane). One town alone cannot bring it down quickly; the allies must break several lanes.
        /// </summary>
        public List<int> wardPercent;
        /// <summary>The percent of damage the city's lane towers take (0 or 100: all of it).</summary>
        public int towerPercent;
        /// <summary>The Banner over the allies' towns: until bannerTicks their halls take only bannerPercent of every blow,
        /// so nobody is out of the siege before it has begun. 0 ticks: no Banner.</summary>
        public int bannerTicks, bannerPercent;
        /// <summary>What the covens' tithes bring the city every minute, on top of its own trade.</summary>
        public int tithesGold, tithesFood;
        /// <summary>The city has its people's powers of Death March (see StreamLastStand) early and pays nothing for them: the
        /// spell with this long a wait before each cast, its soldiers' power from standSoldiersTicks on. 0: like everybody else.</summary>
        public int standWaitTicks, standSoldiersTicks;
        /// <summary>The muster: from start, every musterEvery ticks the allied heroes ride together for musterTicks
        /// down the city's weakest lane. 0 turns it off.</summary>
        public int musterStartTicks, musterEveryTicks, musterTicks;
        /// <summary>Heroes a town fields, and the bots' levels (<see cref="BotLevels"/>; "" plays as today).</summary>
        public int teamSize = 5;
        public string cityBotLevel, allyBotLevel;
        /// <summary>The city's race: the first of these ids this build has. The one place the Hag people is named.</summary>
        public List<string> cityRaces;
        /// <summary>The weather the campaign's final battle is fought in (a weather id; empty for the region's own).</summary>
        public string weather;
        public SiegeTown city;
        /// <summary>What a town of volunteers brings, when fewer nations march than there are seats.</summary>
        public SiegeTown volunteers;
        public List<SiegeNation> nations;

        /// <summary>The nation's entry, or null.</summary>
        public SiegeNation Nation(string faction)
        {
            if (nations != null) foreach (var n in nations) if (n.faction == faction) return n;
            return null;
        }
    }

    /// <summary>What a town has when the final battle starts, on top of every town's start.</summary>
    [Serializable]
    public class SiegeTown
    {
        public int gold, wood, food, people, wavePercent, heroLevel, hallTier, wallLevel;
        /// <summary>Percent on the hp and damage of its fighters and heroes, all match long.</summary>
        public int guardPercent;
        public List<SiegeBuilding> buildings;
        /// <summary>One line for the campaign's card: what this town brings.</summary>
        public string text;

        /// <summary>As the match takes it.</summary>
        public MatchBonus Bonus()
        {
            var ids = new List<string>();
            if (buildings != null) foreach (var b in buildings) for (int i = 0; i < b.count; i++) ids.Add(b.id);
            return new MatchBonus
            {
                StartGold = gold, Wood = wood, Food = food, People = people, FirstWavePercent = wavePercent,
                HeroLevel = heroLevel, HallTier = hallTier, WallLevel = wallLevel, GuardPercent = guardPercent, FreeBuildings = ids.ToArray(),
            };
        }
    }

    [Serializable]
    public class SiegeBuilding { public string id; public int count = 1; }

    /// <summary>A campaign nation in the final battle: what it brings when sworn, and when taken by force.</summary>
    [Serializable]
    public class SiegeNation
    {
        public string faction;
        /// <summary>Its people's race id; empty for the default.</summary>
        public string race;
        public SiegeTown sworn, taken;
    }

    /// <summary>The rules only a match with more than two seats has: the ward over the city and the allies' muster.</summary>
    public static class Siege
    {
        // The city's lane towers stand under the ward's edge; a town with one road has no ward.
        static int TowerPercent(MatchState s, GameDefs d, Building b)
        {
            int tier = d.buildings[b.Def].laneTier;
            if (d.siege == null || d.siege.towerPercent <= 0 || (tier != 1 && tier != 2) || LaneCount(s, b.Owner) < 2) return 100;
            return d.siege.towerPercent;
        }

        /// <summary>The city's tithes, each tick; called only in a match with more than two seats.</summary>
        internal static void Step(MatchState s, GameDefs d)
        {
            var r = d.siege;
            if (r == null || (r.tithesGold <= 0 && r.tithesFood <= 0)) return;
            for (int p = 0; p < s.Players.Length; p++)
            {
                if (s.Seats.Out[p] || LaneCount(s, p) < 2) continue;
                s.Players[p].Gold += Share(r.tithesGold, s.Tick);
                s.Players[p].Food += Share(r.tithesFood, s.Tick);
            }
        }

        /// <summary>How long the seat waits between spells of Death March when it has them from the start; 0 when it does not.</summary>
        public static int StandWait(MatchState s, GameDefs d, int player)
        {
            return d.siege != null && d.siege.standWaitTicks > 0 && SeatSystem.Active(s) && LaneCount(s, player) > 1 ? d.siege.standWaitTicks : 0;
        }

        // This tick's part of a minute's sum, in thousandths, with nothing lost to rounding.
        static int Share(int perMinute, int tick)
        {
            const int minute = 600;
            long at = tick % minute, all = perMinute * 1000L;
            return (int)(all * (at + 1) / minute - all * at / minute);
        }

        /// <summary>Damage to a hall after the ward, or to the city's towers; unchanged with two seats, or for a town with a single lane.</summary>
        internal static int Warded(MatchState s, GameDefs d, Building hall, int hallDef, int damage)
        {
            if (damage <= 0 || !SeatSystem.Active(s)) return damage;
            int p = hall.Def == hallDef ? Math.Min(WardPercent(s, d, hall.Owner), BannerPercent(s, d, hall.Owner)) : TowerPercent(s, d, hall);
            return p >= 100 ? damage : Math.Max(1, (int)((long)damage * p / 100));
        }

        /// <summary>The percent of damage an allied town's hall takes while the Banner flies over it (100: no longer, or not such a town).</summary>
        public static int BannerPercent(MatchState s, GameDefs d, int player)
        {
            var r = d.siege;
            if (r == null || r.bannerPercent <= 0 || s.Tick >= r.bannerTicks || !SeatSystem.Active(s) || LaneCount(s, player) > 1) return 100;
            return r.bannerPercent;
        }

        /// <summary>The percent of damage the seat's hall takes now (100: no ward).</summary>
        public static int WardPercent(MatchState s, GameDefs d, int player)
        {
            var w = d.siege == null ? null : d.siege.wardPercent;
            if (!SeatSystem.Active(s) || w == null || w.Count == 0 || LaneCount(s, player) < 2) return 100;
            return w[Math.Min(w.Count - 1, Broken(s, d, player))];
        }

        /// <summary>Lanes that end at the seat's town.</summary>
        public static int LaneCount(MatchState s, int player)
        {
            int n = 0;
            for (int l = 0; l < s.Map.Lanes.Length; l++) if (Lanes.Ends(s, l, player)) n++;
            return n;
        }

        /// <summary>Lanes that end at the seat's town with none of its towers left standing.</summary>
        public static int Broken(MatchState s, GameDefs d, int player)
        {
            long standing = 0;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                int tier = d.buildings[b.Def].laneTier;
                if (b.Owner == player && b.Hp > 0 && (tier == 1 || tier == 2) && b.Lane >= 0) standing |= 1L << b.Lane;
            }
            int n = 0;
            for (int l = 0; l < s.Map.Lanes.Length; l++) if (Lanes.Ends(s, l, player) && (standing & (1L << l)) == 0) n++;
            return n;
        }

        /// <summary>Whether the towns that share this seat's side ride together now (never for a town without allies).</summary>
        public static bool Mustering(MatchState s, GameDefs d, int player)
        {
            var r = d.siege;
            if (r == null || r.musterEveryTicks <= 0 || !SeatSystem.Active(s) || s.Tick < r.musterStartTicks || !HasAllies(s, player)) return false;
            return (s.Tick - r.musterStartTicks) % r.musterEveryTicks < r.musterTicks;
        }

        /// <summary>The lane the muster rides down (see <see cref="Camps.PushLane"/>), or -1 when there is none now.</summary>
        public static int MusterLane(MatchState s, GameDefs d, int player)
        {
            return Mustering(s, d, player) ? Camps.PushLane(s, d, player) : -1;
        }

        static bool HasAllies(MatchState s, int player)
        {
            for (int p = 0; p < s.Players.Length; p++)
                if (p != player && !Sides.Hostile(s, p, player) && !SeatSystem.IsOut(s, p)) return true;
            return false;
        }

        internal static void Validate(GameDefs d, List<string> errors)
        {
            var r = d.siege;
            if (r == null) return;
            if (r.wardPercent != null) foreach (int p in r.wardPercent) if (p < 1 || p > 100) { errors.Add("siege.wardPercent must be 1 to 100"); break; }
            if (r.musterStartTicks < 0 || r.musterEveryTicks < 0 || r.musterTicks < 0 || (r.musterEveryTicks > 0 && r.musterTicks >= r.musterEveryTicks))
                errors.Add("siege.muster: start, every and ticks must be 0 or more, and ticks below every");
            if (r.towerPercent < 0 || r.towerPercent > 100) errors.Add("siege.towerPercent must be 0 to 100");
            if (!string.IsNullOrEmpty(r.weather) && d.weather != null && d.weather.weather != null && !d.weather.weather.Exists(w => w != null && w.id == r.weather)) errors.Add("siege.weather: no weather " + r.weather);
            if (r.bannerTicks < 0 || r.bannerPercent < 0 || r.bannerPercent > 100) errors.Add("siege.banner: ticks 0 or more, percent 0 to 100");
            if (r.tithesGold < 0 || r.tithesFood < 0) errors.Add("siege.tithes must be 0 or more");
            if (r.standWaitTicks < 0 || r.standSoldiersTicks < 0) errors.Add("siege.standWaitTicks and standSoldiersTicks must be 0 or more");
            if (r.teamSize < 1 || r.teamSize > Teams.MaxSize) errors.Add("siege.teamSize must be 1 to " + Teams.MaxSize);
            if (r.sundownTeam < -1 || r.sundownTeam >= Sides.MaxSeats) errors.Add("siege.sundownTeam must be a team, or -1");
            Town(d, r.city, "siege.city", errors);
            Town(d, r.volunteers, "siege.volunteers", errors);
            if (r.nations == null) return;
            var seen = new HashSet<string>();
            foreach (var n in r.nations)
            {
                if (string.IsNullOrEmpty(n.faction) || !seen.Add(n.faction)) errors.Add("siege.nations: each faction once, and named");
                Town(d, n.sworn, "siege." + n.faction + ".sworn", errors);
                Town(d, n.taken, "siege." + n.faction + ".taken", errors);
            }
        }

        static void Town(GameDefs d, SiegeTown t, string at, List<string> errors)
        {
            if (t == null) return;
            if (t.gold < 0 || t.wood < 0 || t.food < 0 || t.people < 0 || t.wavePercent < 0 || t.guardPercent < 0 || t.hallTier < 0 || t.wallLevel < 0) errors.Add(at + ": nothing below 0");
            int max = d.rules == null || d.rules.heroLevelXp == null ? 1 : d.rules.heroLevelXp.Count;
            if (t.heroLevel < 0 || t.heroLevel > max) errors.Add(at + ".heroLevel must be 0 to " + max);
            if (t.buildings != null)
                foreach (var b in t.buildings)
                    if ((DefIndex.Building(d, b.id) < 0 && !StreamKinds.Own(d, b.id)) || b.count < 1) errors.Add(at + ".buildings: " + b.id + " x" + b.count);
        }
    }
}
