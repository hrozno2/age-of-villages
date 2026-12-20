using System;
using System.Collections.Generic;
using AgeOfVillages.Sim.Campaign;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// "The Long Dry" campaign screen, plugged in through <see cref="CampaignScreens.Factory"/>. It owns the whole
    /// flow: faction pick, the map, region and side panels, battles, events, discoveries, saves, victory and defeat.
    /// Built in UI Toolkit from the front end's own pieces (Frontend.uss) plus Campaign.uss.
    /// </summary>
    public sealed partial class CampaignScreen : ICampaignScreen
    {
        public enum View { None, Pick, Confirm, Map, Victory, Defeat, Chapters }

        VisualElement root;
        Action back;
        CampaignDefs defs;
        CampaignText text;
        CampaignGame game, savedGame;
        CampaignMapView mapView;
        string pendingFaction;
        int selectedTerritory = -1;

        /// <summary>The screen shown right now (tests read it).</summary>
        public View Showing { get; private set; }
        /// <summary>The running campaign (null while picking a faction).</summary>
        public CampaignGame Game { get { return game; } }

        public void Show(VisualElement host, Action back)
        {
            this.back = back;
            host.Clear();
            root = MenuUi.Box("campaign-screen", host, "campaign-screen");
            text = CampaignText.Load();
            defs = LoadDefs();
            if (defs == null)
            {
                ShowError("The campaign data could not be read (Resources/campaign).");
                return;
            }
            // Back from a training battle: the chapter waited in memory, apart from the campaign's save.
            lesson = null;
            if (CampaignBattle.ReturnToCampaign && waiting != null)
            {
                CampaignBattle.ReturnToCampaign = false;
                ResumeLesson();
                return;
            }
            savedGame = null;
            if (CampaignSaveSystem.HasSave)
            {
                savedGame = CampaignSaveSystem.Load(defs, out _);
            }
            // Back from a battle fought as a match (won, lost or left): straight to the map, where it is settled.
            if (CampaignBattle.ReturnToCampaign)
            {
                CampaignBattle.ReturnToCampaign = false;
                if (savedGame != null) { ContinueGame(); return; }
            }
            ShowPick();
        }

        static CampaignDefs LoadDefs()
        {
            try
            {
                var asset = Resources.Load<TextAsset>("campaign");
                if (asset == null) return null;
                return CampaignDefs.Parse(asset.text);
            }
            catch (Exception e)
            {
                Debug.LogWarning("Campaign data: " + e.Message);
                return null;
            }
        }

        // ---------------- Faction pick ----------------

        void ShowPick()
        {
            Showing = View.Pick;
            root.Clear();
            var card = MenuUi.Box("menu-card fe-sheet fe-campaign campaign-pick", root, "campaign-pick");
            FrontendArt.Trim(card);
            var head = MenuUi.Box("fe-head", card);
            var words = MenuUi.Box("fe-head__words", head);
            MenuUi.Text("The Race for Kade", "fe-heading", words);
            MenuUi.Text("Choose a faction to lead into the unknown lands.", "fe-heading__sub", words, "campaign-pick-hint");

            if (savedGame != null)
            {
                var contRow = MenuUi.Box("campaign-continue-row", card);
                var cont = FrontendUi.Button("campaign-continue", "Continue", ContinueGame, true, "campaign-continue");
                contRow.Add(cont);
                MenuUi.Text("Turn " + savedGame.State.Turn + ", " + text.FactionName(savedGame.Defs.Factions[savedGame.Player].Id),
                    "fe-body campaign-continue-text", contRow, "campaign-continue-text");
            }
            else if (CampaignSaveSystem.HasSave)
            {
                MenuUi.Text("The saved campaign could not be read; starting a new one replaces it.", "fe-body", card, "campaign-save-note");
            }

            RopesRow(card);
            var grid = MenuUi.Box("fe-factions campaign-factions", card, "campaign-faction-grid");
            foreach (var fd in defs.Factions) if (!fd.Elder) grid.Add(FactionCard(fd));
            DifficultyRow(card);
            if (defs.Elder >= 0)
                MenuUi.Text(CampaignUnlocks.LongWinter
                    ? "The Long Winter: unlocked. It opens in a coming update."
                    : "The Long Winter: locked. Win The Race for Kade to unlock it.",
                    "fe-sub campaign-bonus", card, "campaign-long-winter");

            var foot = MenuUi.Box("menu-row menu-row--end", card);
            foot.Add(FrontendUi.Button("campaign-back", "Back", OnBack, false, null, true));
            FrontendArt.Skin(card);
        }

        /// <summary>The difficulty a new campaign starts on (a difficulty id of campaign.json).</summary>
        public string Difficulty { get; private set; } = "normal";

        public void PickDifficulty(string id)
        {
            if (defs == null || defs.DifficultyIndex(id) < 0) return;
            Difficulty = id;
            if (Showing == View.Pick) ShowPick();
        }

        void DifficultyRow(VisualElement card)
        {
            if (defs.Difficulties.Count == 0) return;
            var row = MenuUi.Box("menu-row", card, "campaign-difficulty");
            foreach (var d in defs.Difficulties)
            {
                string id = d.Id;
                row.Add(FrontendUi.Button("campaign-difficulty-" + id, text.Difficulty(id).Name, () => PickDifficulty(id), id == Difficulty));
            }
            MenuUi.Text(text.Difficulty(Difficulty).Text, "fe-sub", row, "campaign-difficulty-text");
        }

        VisualElement FactionCard(FactionDef def)
        {
            var info = text.Faction(def.Id);
            var colours = FactionArt.Of(def.Id);
            var card = FrontendUi.Card("campaign-faction-" + def.Id, "fe-faction campaign-faction", () => PickFaction(def.Id));
            var stripe = MenuUi.Box("fe-faction__stripe", card);
            MenuUi.Box("fe-faction__band", stripe).style.backgroundColor = colours.Primary;
            MenuUi.Box("fe-faction__band", stripe).style.backgroundColor = colours.Secondary;
            var top = MenuUi.Box("fe-faction__top", card);
            var emblem = new FactionEmblem(def.Id) { Alpha = 1f };
            emblem.AddToClassList("fe-faction__emblem");
            top.Add(emblem);
            MenuUi.Text(info.Name, "fe-faction__name", top);
            MenuUi.Text(string.IsNullOrEmpty(info.Leader) ? info.Title : info.Leader + (string.IsNullOrEmpty(info.Title) ? "" : ", " + info.Title),
                "fe-faction__bonus", card);
            MenuTip.On(card, info.Name, info.Blurb);
            return card;
        }

        /// <summary>Picks a faction: starts at once, or asks before replacing an existing save.</summary>
        public void PickFaction(string id)
        {
            if (defs == null || defs.Faction(id) < 0 || defs.Factions[defs.Faction(id)].Elder) return;
            if (savedGame != null || CampaignSaveSystem.HasSave)
            {
                pendingFaction = id;
                ShowConfirm(id);
                return;
            }
            StartNew(id, NewSeed());
        }

        void ShowConfirm(string id)
        {
            Showing = View.Confirm;
            root.Clear();
            var card = MenuUi.Box("menu-card fe-sheet campaign-confirm", root, "campaign-confirm");
            FrontendArt.Trim(card);
            var head = MenuUi.Box("fe-head", card);
            var words = MenuUi.Box("fe-head__words", head);
            MenuUi.Text("Start a new campaign?", "fe-heading campaign-confirm__heading", words);
            string existing = savedGame != null
                ? text.FactionName(savedGame.Defs.Factions[savedGame.Player].Id) + ", turn " + savedGame.State.Turn
                : "an unreadable save";
            MenuUi.Text("A saved campaign is already in the slot: " + existing + ". Starting as " + text.FactionName(id) +
                " replaces it. This cannot be undone.", "fe-body campaign-confirm__text", card, "campaign-confirm-text");
            var foot = MenuUi.Box("menu-row menu-row--end", card);
            foot.Add(FrontendUi.Button("campaign-confirm-cancel", "Cancel", ShowPick, false, null, true));
            foot.Add(FrontendUi.Button("campaign-confirm-new", "Start new", ConfirmNew, true));
            FrontendArt.Skin(card);
        }

        void ConfirmNew()
        {
            if (string.IsNullOrEmpty(pendingFaction)) { ShowPick(); return; }
            string id = pendingFaction;
            pendingFaction = null;
            savedGame = null;
            StartNew(id, NewSeed());
        }

        static int NewSeed()
        {
            uint v = unchecked((uint)Environment.TickCount);
            return (int)(v & 0x7fffffffu) + 1;
        }

        /// <summary>Starts a fresh campaign as this faction with a given seed.</summary>
        public void StartNew(string factionId, int seed)
        {
            lesson = null;
            game = CampaignGame.New(defs, seed, factionId, Difficulty);
            savedGame = null;
            ShowMap();
            FindLog(factionId);
        }

        /// <summary>Loads the saved campaign and opens the map.</summary>
        public void ContinueGame()
        {
            game = savedGame;
            if (game == null)
            {
                game = CampaignSaveSystem.Load(defs, out string error);
                if (game == null)
                {
                    Debug.LogWarning("Campaign continue: " + error);
                    ShowPick();
                    return;
                }
            }
            savedGame = null;
            ShowMap();
        }

        void ShowError(string message)
        {
            Showing = View.None;
            root.Clear();
            var card = MenuUi.Box("menu-card fe-sheet campaign-error", root, "campaign-error");
            FrontendArt.Trim(card);
            var head = MenuUi.Box("fe-head", card);
            var words = MenuUi.Box("fe-head__words", head);
            MenuUi.Text("The Race for Kade", "fe-heading", words);
            MenuUi.Text(message, "fe-body", card, "campaign-error-text");
            var foot = MenuUi.Box("menu-row menu-row--end", card);
            foot.Add(FrontendUi.Button("campaign-back", "Back", OnBack, false, null, true));
            FrontendArt.Skin(card);
        }

        void OnBack()
        {
            MenuSounds.Back();
            back?.Invoke();
        }

        public void Hide()
        {
            if (root != null) root.RemoveFromHierarchy();
            root = null;
            lesson = null;
            game = null;
            savedGame = null;
            defs = null;
            mapView = null; modal = null; ledger = null; stats = null; regionBox = null; newsList = null; newsScroll = null; mapSub = null; endTurn = null;
            CardShown = Card.None;
            Showing = View.None;
        }
    }

    /// <summary>Registers the campaign screen through CampaignScreens.Factory when the game starts.</summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class CampaignScreenBoot
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { CampaignScreens.Factory = null; CampaignScreen.FightHook = null; CampaignScreen.ForgetLesson(); }

        // Before the first scene: the main menu builds its title in OnEnable and greys the Campaign row when this is unset.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register() { CampaignScreens.Factory = () => new CampaignScreen(); }
    }
}
