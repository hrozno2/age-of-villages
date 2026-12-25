using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>The testing map's settings (owner, 25 Dec): a people, one of its factions and a map, kept between runs and apart from the skirmish's.</summary>
    public static class TestMatch
    {
        const string RaceKey = "testing.race", FactionKey = "testing.faction", MapKey = "testing.map", HelpersKey = "testing.helpers";
        public const int Seed = 1;

        public static string Race = "human", Faction = "";
        public static MapLayout Map = MapLayout.Badlands;
        /// <summary>Never short of anything, building in a second, everything open. Off: by a skirmish's rules.</summary>
        public static bool Helpers;

        /// <summary>Whether the match on screen is a test.</summary>
        public static bool On { get { return !LanGame.Playing && SkirmishSetup.Last != null && SkirmishSetup.Last.Testing; } }

        static bool loaded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { loaded = false; }

        public static void Load(GameDefs d)
        {
            if (loaded) return;
            loaded = true;
            Race = PlayerPrefs.GetString(RaceKey, "human");
            if (!d.races.races.Exists(r => r.id == Race)) Race = "human";
            Faction = FactionCards.FindOrFirst(d, Race, PlayerPrefs.GetString(FactionKey, "")).id;
            var maps = MapCatalog.Picker(d);
            Map = (MapLayout)PlayerPrefs.GetInt(MapKey, (int)MapLayout.Badlands);
            if (!maps.Contains(Map)) Map = MapLayout.Badlands;
            Helpers = PlayerPrefs.GetInt(HelpersKey, 0) == 1;
        }

        public static void PickRace(GameDefs d, string race) { Race = race; Faction = FactionCards.FindOrFirst(d, race, Faction).id; }

        /// <summary>Starts the test, from the menu or over the one that runs.</summary>
        public static void Start()
        {
            PlayerPrefs.SetString(RaceKey, Race);
            PlayerPrefs.SetString(FactionKey, Faction);
            PlayerPrefs.SetInt(MapKey, (int)Map);
            PlayerPrefs.SetInt(HelpersKey, Helpers ? 1 : 0);
            PlayerPrefs.Save();
            MatchLaunch.StartSkirmish(new SkirmishSetup { Layout = Map, Seed = Seed, PlayerRace = Race, PlayerFaction = Faction, RivalRace = "human", Weather = MapCatalog.Weather(DefsLoader.Load(), Map), Testing = true, Helpers = Helpers });
        }
    }
}
