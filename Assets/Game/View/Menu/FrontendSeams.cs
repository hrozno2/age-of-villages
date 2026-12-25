using System;
using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    // The seams where other lanes plug into the front end. Each has a default here, so the menu works on its own.

    /// <summary>
    /// The campaign's screen inside the main menu. The menu hands it a host element covering the screen and a way back
    /// to the title; it fills the host and calls back when the player leaves. Set <see cref="CampaignScreens.Factory"/>
    /// to plug in the real one; until then a placeholder card shows.
    /// </summary>
    public interface ICampaignScreen
    {
        void Show(VisualElement host, Action back);
        void Hide();
    }

    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class CampaignScreens
    {
        /// <summary>Makes the campaign screen; null shows <see cref="CampaignPlaceholder"/>.</summary>
        public static Func<ICampaignScreen> Factory;

        public static ICampaignScreen Make()
        {
            ICampaignScreen s = null;
            try { if (Factory != null) s = Factory(); }
            catch (Exception e) { Debug.LogWarning("Campaign screen failed to open: " + e.Message); }
            return s ?? new CampaignPlaceholder();
        }
    }

    public enum Difficulty { Tenderfoot = 0, Regular = 1, Hardcase = 2 }

    /// <summary>
    /// What the skirmish screen set up for the next match. A match reads <see cref="Last"/> when it starts. A tutorial or a loaded save sets <see cref="Last"/> to null.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class SkirmishSetup
    {
        public MapLayout Layout = MapLayout.Badlands;
        public int Seed = 1;
        /// <summary>Look only (owner, 23 Dec): the player's own outfit name and logo, and the rival's; empty for none.</summary>
        public string PlayerBanner = "", PlayerLogo = "", RivalBanner = "", RivalLogo = "";
        /// <summary>Race ids; empty is human for the player, and for the rival any race, drawn from the seed.</summary>
        public string PlayerRace = "", RivalRace = "";
        public const string RaceKey = "skirmish.race", RivalRaceKey = "skirmish.rivalrace";
        /// <summary>The weather id for the match; empty for none.</summary>
        public string Weather = "";
        public const string WeatherKey = "skirmish.weather";
        /// <summary>The layout the stored weather was picked for; on any other map the map's own weather is the start.</summary>
        public const string WeatherForKey = "skirmish.weatherFor";
        /// <summary>Tests only: the old game; it goes with that game.</summary>
        public bool OldGame;
        /// <summary>Fog of war: enemies, their town and what they do show only in sight of one's own side. The picture only.</summary>
        public bool FogOfWar = true;
        public const string FogOfWarKey = "skirmish.fogofwar";
        /// <summary>The player's comp id pinned for the match, or null to draw it from the seed.</summary>
        public string Comp;
        public Difficulty Difficulty = Difficulty.Regular;

        public static SkirmishSetup Last { get; internal set; }

        public const string DifficultyKey = "skirmish.difficulty";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Last = null; }

        /// <summary>The setup of a match that did not come from the setup screen (a loaded save, a LAN game), so that Play
        /// again plays the same one on a new seed. The match's banners must be set by now.</summary>
        public static SkirmishSetup Of(MatchSession s, int me, bool fog)
        {
            string Race(int p) { return s.Races == null ? "" : s.Races[p] ?? "human"; }
            return new SkirmishSetup
            {
                Layout = s.Layout, Seed = s.Seed, Weather = s.Weather ?? "", OldGame = s.OldGame, FogOfWar = fog, PlayerRace = Race(me), RivalRace = Race(1 - me),
                Difficulty = LevelOf(s.BotLevel),
                PlayerBanner = Banners.NameOf(me) ?? "", PlayerLogo = Banners.LogoOf(me) ?? "", RivalBanner = Banners.NameOf(1 - me) ?? "", RivalLogo = Banners.LogoOf(1 - me) ?? "",
            };
        }

        /// <summary>A match's bot level as the setup screen names it.</summary>
        public static Difficulty LevelOf(string bot) { return bot == BotLevels.Easy ? Difficulty.Tenderfoot : bot == BotLevels.Hard ? Difficulty.Hardcase : Difficulty.Regular; }

        /// <summary>Puts what only the setup knows into a save: the fog of war and the two outfits' flags.</summary>
        public static void Write(SaveFile save)
        {
            save.Extras["fog"] = Last == null || Last.FogOfWar ? "on" : "off";
            save.Extras["flag0"] = Banners.Write(0);
            save.Extras["flag1"] = Banners.Write(1);
        }

        /// <summary>A loaded match's setup: it looks the same, and Play again starts its like.</summary>
        public static void Read(SaveFile save, MatchSession session)
        {
            Banners.Clear();
            Banners.Read(0, save.Extra("flag0"));
            Banners.Read(1, save.Extra("flag1"));
            Last = Of(session, session.HumanPlayer == 1 ? 1 : 0, save.Extra("fog") != "off");
        }

        public SkirmishSetup Copy() { return (SkirmishSetup)MemberwiseClone(); }
    }
}
