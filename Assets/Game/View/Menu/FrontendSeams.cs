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

    /// <summary>What a faction card shows. favoured holds hero ids (defs.json heroes).</summary>
    [Serializable]
    public sealed class FactionInfo
    {
        public string id, name, idea, bonus;
        /// <summary>Setup round: how the faction plays, in a line; empty when the text file has none.</summary>
        public string style;
        /// <summary>Setup round: how much care it takes to play well, 1 (easy to pick up) to 3 (for old hands); 0 when not rated.</summary>
        public int level;
        public List<string> favoured = new List<string>();
    }

    /// <summary>Where the skirmish screen reads the factions from. Set <see cref="FactionCatalog.Source"/> to the real data.</summary>
    public interface IFactionCatalog
    {
        IReadOnlyList<FactionInfo> All { get; }
    }

    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class FactionCatalog
    {
        public static IFactionCatalog Source;

        /// <summary>The factions to offer: the source's, else the four of the roadmap (from frontend.json).</summary>
        public static IReadOnlyList<FactionInfo> All
        {
            get
            {
                IReadOnlyList<FactionInfo> list = null;
                try { if (Source != null) list = Source.All; } catch (Exception e) { Debug.LogWarning(e.Message); }
                if (list != null && list.Count > 0) return list;
                return FrontendText.Load().factions;
            }
        }

        public static FactionInfo Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var f in All) if (f.id == id) return f;
            return null;
        }
    }

    /// <summary>The menu's sounds. Set <see cref="MenuSounds.Override"/> to route them elsewhere (the sound lane).</summary>
    public interface IMenuSounds
    {
        void Hover();
        void Press();
        void Back();
        void Open();
    }

    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class MenuSounds
    {
        public static IMenuSounds Override;
        internal static MenuAudio Local;

        public static void Hover() { if (Override != null) Override.Hover(); else if (Local != null) Local.Play(MenuAudio.Cue.Hover); }
        public static void Press() { if (Override != null) Override.Press(); else if (Local != null) Local.Play(MenuAudio.Cue.Press); }
        public static void Back() { if (Override != null) Override.Back(); else if (Local != null) Local.Play(MenuAudio.Cue.Back); }
        public static void Open() { if (Override != null) Override.Open(); else if (Local != null) Local.Play(MenuAudio.Cue.Open); }
    }

    public enum Difficulty { Tenderfoot = 0, Regular = 1, Hardcase = 2 }

    /// <summary>
    /// What the skirmish screen set up for the next match. The map, seed and comp reach the match today; the factions
    /// and the difficulty are recorded here for the lanes that make them count (factions, bot), which read
    /// <see cref="Last"/> when a match starts. A tutorial or a loaded save sets <see cref="Last"/> to null.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class SkirmishSetup
    {
        public MapLayout Layout = MapLayout.Badlands;
        public int Seed = 1;
        /// <summary>Faction ids; empty for none (the rival: any, drawn by the game).</summary>
        public string PlayerFaction = "", RivalFaction = "";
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
        /// <summary>House rules: their ids joined by "+"; empty for none.</summary>
        public string HouseRules = "";
        public const string HouseRulesKey = "skirmish.houserules";
        /// <summary>A build made for trying the core game (Tools/build-release.sh core), told by the mark it leaves.</summary>
        public static bool CoreFirst { get { return CoreInEditor || (!Application.isEditor && System.IO.File.Exists(System.IO.Path.Combine(Application.streamingAssetsPath, "core.txt"))); } }
        /// <summary>Tests: the editor acts as a core build (the setup hides the house rules and big fights).</summary>
        public static bool CoreInEditor;
        /// <summary>Big fights: a contested event every few minutes, on both towns; on unless switched off.</summary>
        public bool BigFights = true;
        /// <summary>Fog of war: enemies, their town and what they do show only in sight of one's own side. The picture only.</summary>
        public bool FogOfWar = true;
        public const string FogOfWarKey = "skirmish.fogofwar";
        /// <summary>The player's comp id pinned for the match, or null to draw it from the seed.</summary>
        public string Comp;
        public Difficulty Difficulty = Difficulty.Regular;

        public static SkirmishSetup Last { get; internal set; }

        public const string FactionKey = "skirmish.faction", RivalKey = "skirmish.rival", DifficultyKey = "skirmish.difficulty";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Last = null; CoreInEditor = false; }

        /// <summary>Puts what only the setup knows into a save: the fog of war and the two outfits' flags.</summary>
        public static void Write(SaveFile save)
        {
            save.Extras["fog"] = Last == null || Last.FogOfWar ? "on" : "off";
            save.Extras["flag0"] = Banners.Write(0);
            save.Extras["flag1"] = Banners.Write(1);
        }

        /// <summary>The setup a loaded match was started with, so that it looks the same and Play again starts its like.</summary>
        public static void Read(SaveFile save)
        {
            var races = save.Races ?? new string[0];
            int me = save.HumanPlayer == 1 ? 1 : 0;
            Banners.Clear();
            Banners.Read(0, save.Extra("flag0"));
            Banners.Read(1, save.Extra("flag1"));
            Last = new SkirmishSetup
            {
                Layout = save.Layout, Seed = save.Seed, HouseRules = save.HouseRules ?? "", Weather = save.Weather ?? "", BigFights = !string.IsNullOrEmpty(save.Objective),
                PlayerRace = me < races.Length ? races[me] ?? "" : "", RivalRace = 1 - me < races.Length ? races[1 - me] ?? "" : "",
                Difficulty = save.BotLevel == BotLevels.Easy ? Difficulty.Tenderfoot : save.BotLevel == BotLevels.Hard ? Difficulty.Hardcase : Difficulty.Regular,
                FogOfWar = save.Extra("fog") != "off",
                PlayerBanner = Banners.NameOf(me) ?? "", PlayerLogo = Banners.LogoOf(me) ?? "", RivalBanner = Banners.NameOf(1 - me) ?? "", RivalLogo = Banners.LogoOf(1 - me) ?? "",
            };
        }

        public SkirmishSetup Copy() { return (SkirmishSetup)MemberwiseClone(); }
    }
}
