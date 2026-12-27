using AgeOfVillages.Sim;
using AgeOfVillages.Sim.Campaign;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The campaign's last battle as a match: the player's town and the nations under the Banner, four allied towns on
    /// the Black Spire, against the hags' finished city. Who sits where and what each brings is in defs.json "siege".
    /// </summary>
    public static class FinalBattle
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install() { CampaignBattle.FinalBattleLauncher = Launch; }

        static void Launch(BattleSetup b) { MatchLaunch.StartNew(MapLayout.BlackSpire, b.Seed); }

        /// <summary>
        /// The match of a map with several towns: the campaign's final battle when that is being fought, else (the map
        /// opened directly) the same battle with volunteer towns. Null on every other map.
        /// </summary>
        public static MatchSession NewSession(GameDefs defs, MapLayout layout, int seed, int humanPlayer, BattleSetup battle)
        {
            if (MapGenerator.Seats(layout) <= 2) return null;
            bool campaign = battle != null && battle.Final;
            var plan = campaign
                ? SiegeTowns.Plan(defs, battle.PlayerFaction, battle.PlayerBonus.ToMatch(), battle.Joined, battle.JoinedSworn, battle.EnemyFaction, battle.EnemyBonus.ToMatch())
                : SiegeTowns.Plan(defs, null, null, null, null, null, null);
            if (humanPlayer == BlackSpire.City) humanPlayer = 0; // nobody at a screen plays the city
            if (campaign)
            {
                // The peoples of a campaign battle come from one place. It knows the two sides of an ordinary battle:
                // what it gives the side against the player is the city's; the nations keep their own.
                var peoples = CampaignRaces.For(battle, defs, 0);
                if (peoples != null && peoples[1] != null) plan.Races[BlackSpire.City] = peoples[1];
                if (battle.PlayerStyle.Length > 0) { plan.Factions[0] = battle.PlayerStyle; plan.Races[0] = battle.PlayerRace; }
            }
            var r = defs.siege;
            string level = campaign && battle.MatchBotLevel != null ? battle.MatchBotLevel : r == null || string.IsNullOrEmpty(r.cityBotLevel) ? null : r.cityBotLevel;
            return new MatchSession(layout, seed, r == null ? MatchSession.DefaultTeamSize(layout) : r.teamSize, humanPlayer, defs, MatchRunner.PinComps,
                plan.Bonuses, factions: plan.Factions, botLevel: level, races: plan.Races, weather: campaign ? Weather(defs, battle) : null,
                houseRules: Stream.Id, mission: campaign ? battle.MatchMission(0) : null); // the towns under the Banner are side 0, the city side 1
        }

        /// <summary>The weather over the final battle: the siege data's, else the region's.</summary>
        public static string Weather(GameDefs defs, BattleSetup battle)
        {
            return defs == null || defs.siege == null || string.IsNullOrEmpty(defs.siege.weather) ? battle.Weather : defs.siege.weather;
        }

        /// <summary>What the city brings, for the card.</summary>
        public static string CityBrings(GameDefs defs)
        {
            return defs == null || defs.siege == null || defs.siege.city == null ? "" : defs.siege.city.text ?? "";
        }

        /// <summary>What a nation brings, for the campaign's card: "" for one the data does not know.</summary>
        public static string Brings(GameDefs defs, string faction, bool sworn)
        {
            var n = defs == null || defs.siege == null ? null : defs.siege.Nation(faction);
            var town = n == null ? null : sworn ? n.sworn : n.taken;
            return town == null || string.IsNullOrEmpty(town.text) ? "" : town.text;
        }
    }
}
