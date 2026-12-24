using System.Collections.Generic;
using AgeOfVillages.Sim;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Joins the lanes at match start: what the skirmish screen set up (<see cref="SkirmishSetup.Last"/>) becomes the
    /// match's factions and bot level, and the building skins follow the factions the match really has. With no
    /// skirmish setup (tests, a tutorial, a loaded save) the older pickers decide, as before.
    /// </summary>
    public static class MatchWiring
    {
        /// <summary>The factions for a new match by player, or null for none.</summary>
        public static string[] Factions(GameDefs defs, int humanPlayer, int seed)
        {
            var setup = SkirmishSetup.Last;
            if (setup == null || string.IsNullOrEmpty(setup.PlayerFaction)) return FactionPicker.ForMatch(humanPlayer);
            var ids = new List<string>();
            if (defs != null && defs.factions != null && defs.factions.factions != null)
                foreach (var f in defs.factions.factions) ids.Add(f.id);
            if (!ids.Contains(setup.PlayerFaction)) return FactionPicker.ForMatch(humanPlayer);
            string rival = setup.RivalFaction;
            if (string.IsNullOrEmpty(rival) || !ids.Contains(rival))
            {
                // "Any": drawn from the seed among the other factions, so the same seed gives the same rival.
                var others = ids.FindAll(i => i != setup.PlayerFaction);
                rival = others.Count == 0 ? setup.PlayerFaction : others[(int)((uint)seed % (uint)others.Count)];
            }
            var result = new string[2];
            int me = humanPlayer == 1 ? 1 : 0;
            result[me] = setup.PlayerFaction;
            result[1 - me] = rival;
            return result;
        }

        /// <summary>Races round: the races for a new match by player, or null when the setup picked none (everyone human).</summary>
        public static string[] Races(GameDefs defs, int humanPlayer, int seed)
        {
            var setup = SkirmishSetup.Last;
            if (setup == null || defs == null || defs.races == null || defs.races.races == null || defs.races.races.Count == 0) return null;
            if (string.IsNullOrEmpty(setup.PlayerRace) && string.IsNullOrEmpty(setup.RivalRace)) return null;
            var ids = new List<string>();
            foreach (var r in defs.races.races) if (RaceUnlocks.Playable(r)) ids.Add(r.id); // a locked people is neither picked nor drawn
            if (ids.Count == 0) return null;
            string mine = ids.Contains(setup.PlayerRace) ? setup.PlayerRace : ids[0];
            // "Any": drawn from the seed, so the same seed gives the same rival people.
            string rival = ids.Contains(setup.RivalRace) ? setup.RivalRace : ids[(int)((uint)(seed / 7 + 3) % (uint)ids.Count)];
            var result = new string[2];
            int me = humanPlayer == 1 ? 1 : 0;
            result[me] = mine;
            result[1 - me] = rival;
            return result;
        }

        /// <summary>Weather round: the weather id the setup picked for a new match, or null for none.</summary>
        public static string Weather(GameDefs defs)
        {
            var setup = SkirmishSetup.Last;
            if (setup == null || string.IsNullOrEmpty(setup.Weather) || defs == null || defs.weather == null || defs.weather.weather == null) return null;
            foreach (var w in defs.weather.weather) if (w != null && w.id == setup.Weather && w.onTicks > 0) return w.id;
            return null;
        }

        /// <summary>House rules: the rules the setup picked for a new match, or null for none.</summary>
        public static string HouseRules(GameDefs defs)
        {
            var setup = SkirmishSetup.Last;
            return setup == null ? null : AgeOfVillages.Sim.HouseRules.Canonical(defs, setup.HouseRules);
        }

        /// <summary>The bot level for a new match, or null for today's bot.</summary>
        public static string BotLevel()
        {
            var setup = SkirmishSetup.Last;
            if (setup == null) return null;
            switch (setup.Difficulty)
            {
                case Difficulty.Tenderfoot: return BotLevels.Easy;
                case Difficulty.Hardcase: return BotLevels.Hard;
                default: return null;
            }
        }

        /// <summary>The skirmish setup that starts another match like this one (Play again after a loaded save or a LAN game).</summary>
        public static SkirmishSetup SetupOf(MatchSession s, int me)
        {
            string Race(int side) { return s.Races != null && side < s.Races.Length ? s.Races[side] ?? "" : ""; }
            return new SkirmishSetup
            {
                Layout = s.Layout, Seed = s.Seed, HouseRules = s.HouseRules ?? "", Weather = s.Weather ?? "", PlayerRace = Race(me), RivalRace = Race(1 - me),
                Difficulty = s.BotLevel == BotLevels.Easy ? Difficulty.Tenderfoot : s.BotLevel == BotLevels.Hard ? Difficulty.Hardcase : Difficulty.Regular,
            };
        }

        /// <summary>Building skins follow the match's factions.</summary>
        public static void Hook(GameDefs defs)
        {
            // Look only: a side with its own outfit logo draws its town in that logo's look; else the sim's faction.
            FactionLook.Source = (s, owner) => Banners.LogoOf(owner) != null ? Banners.Skin(Banners.LogoOf(owner)) : FactionSystem.Id(s, defs, owner);
        }
    }
}
