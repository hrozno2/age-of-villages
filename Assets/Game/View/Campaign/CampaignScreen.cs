using System;
using UnityEngine;
using UnityEngine.UIElements;
using AgeOfVillages.Sim.Campaign;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Slice 1: the campaign screen skeleton. Shows "Campaign" with a Back button that calls back; Hide() removes it.
    /// Registered through CampaignScreens.Factory at startup the same way other View statics register themselves.
    /// </summary>
    public sealed class CampaignScreen : ICampaignScreen
    {
        VisualElement card;
        Action back;

        public void Show(VisualElement host, Action back)
        {
            this.back = back;
            card = MenuUi.Box("menu-card fe-sheet fe-leather fe-campaign", host, "campaign-screen");
            FrontendArt.Trim(card);

            var head = MenuUi.Box("fe-head", card);
            var headWords = MenuUi.Box("fe-head__words", head);
            MenuUi.Text("CAMPAIGN", "fe-heading", headWords);

            var foot = MenuUi.Box("menu-row menu-row--end", card);
            foot.Add(FrontendUi.Button("campaign-back", "Back", () => { MenuSounds.Back(); back(); }, false));

            FrontendArt.Skin(card);
        }

        public void Hide() { if (card != null) card.RemoveFromHierarchy(); card = null; }
    }

    /// <summary>Registers the campaign flow (faction pick → map) through CampaignScreens.Factory at startup.</summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class CampaignScreenBoot
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { CampaignScreens.Factory = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Register()
        {
            CampaignScreens.Factory = () => new CampaignFlow();
        }
    }

    /// <summary>Chains faction pick → campaign map (with attack card, events, diplomacy, save, victory/defeat).
    /// Slices 2-9 integration.</summary>
    sealed class CampaignFlow : ICampaignScreen
    {
        ICampaignScreen current;
        VisualElement host;
        Action backToTitle;
        Sim.Campaign.CampaignGame game;
        Sim.Campaign.CampaignDefs defs;

        // Slices 6-7: attack card, events/discoveries panel, diplomacy panel
        CampaignAttackCard attackCard;
        CampaignEventsPanel eventsPanel;
        CampaignDiplomacyPanel diplomacyPanel;

        // Slice 9: victory/defeat cards
        CampaignVictoryCard victoryCard;
        CampaignDefeatCard defeatCard;

        // Slice 3: map screen
        CampaignMapScreen mapScreen;

        public void Show(VisualElement host, Action back)
        {
            this.host = host;
            this.backToTitle = back;
            ShowFactionPick();
        }

        void ShowFactionPick()
        {
            var fp = new CampaignFactionPick();
            current = fp;
            fp.Show(host, OnFactionPicked);
        }

        void OnFactionPicked()
        {
            if (string.IsNullOrEmpty(CampaignFactionPick.SelectedFaction))
            {
                // Back from faction pick — return to title.
                backToTitle();
                return;
            }

            // Load campaign data and create the game.
            var textAsset = Resources.Load<TextAsset>("campaign");
            if (textAsset == null) { Debug.LogError("CampaignMapScreen: campaign.json not found"); backToTitle(); return; }

            defs = Sim.Campaign.CampaignDefs.Parse(textAsset.text);

            // Try to load a save first.
            var saved = CampaignSaveSystem.Load(defs);
            if (saved != null)
            {
                game = saved;
                ShowMapAndPanels(saved);
                return;
            }

            var seed = UnityEngine.Random.Range(0, int.MaxValue);
            game = Sim.Campaign.CampaignGame.New(defs, seed, CampaignFactionPick.SelectedFaction);
            ShowMapAndPanels(game);
        }

        void ShowMapAndPanels(Sim.Campaign.CampaignGame campaign)
        {
            game = campaign;
            // Create sub-screens.
            mapScreen = new CampaignMapScreen();
            mapScreen.Game = campaign;

            current = mapScreen;

            // Wire events.
            mapScreen.OnEndTurn += OnEndTurn;
            mapScreen.OnMarkerClick += OnMarkerClick;

            mapScreen.Show(host, OnBackFromMap);

            // Create the attack card.
            attackCard = new CampaignAttackCard(game, OnBattleResult);
            host.Add(attackCard);

            // Create the events/discoveries panel.
            eventsPanel = new CampaignEventsPanel(game);
            eventsPanel.style.display = DisplayStyle.None;
            host.Add(eventsPanel);

            // Create the diplomacy panel.
            diplomacyPanel = new CampaignDiplomacyPanel(game, RefreshPanels);
            diplomacyPanel.style.display = DisplayStyle.None;
            host.Add(diplomacyPanel);

            // Show initial state.
            eventsPanel.ShowEvents(game.Events);
            eventsPanel.UpdateJournal();
            RefreshPanels();
        }

        void RefreshPanels()
        {
            diplomacyPanel.Refresh();
        }

        void OnBackFromMap()
        {
            HideSubPanels();
            current = null;
            ShowFactionPick();
        }

        void HideSubPanels()
        {
            if (attackCard != null) { attackCard.style.display = DisplayStyle.None; }
            if (eventsPanel != null) { eventsPanel.style.display = DisplayStyle.None; }
            if (diplomacyPanel != null) { diplomacyPanel.style.display = DisplayStyle.None; }
            if (victoryCard != null) { victoryCard.RemoveFromHierarchy(); victoryCard = null; }
            if (defeatCard != null) { defeatCard.RemoveFromHierarchy(); defeatCard = null; }
        }

        void OnMarkerClick(int territoryIndex)
        {
            if (attackCard != null)
            {
                HideSubPanels();
                attackCard.ShowFor(territoryIndex);
            }
        }

        void OnBattleResult(BattleResult result)
        {
            // After settling a battle, refresh everything.
            mapScreen.UpdateMarkers();
            diplomacyPanel.Refresh();
        }

        void OnEndTurn()
        {
            // Run the turn.
            game.EndTurn();

            // Save the state.
            CampaignSaveSystem.Save(game);

            // Update panels.
            if (eventsPanel != null)
            {
                eventsPanel.ShowEvents(game.Events);
                eventsPanel.UpdateJournal();
                eventsPanel.style.display = DisplayStyle.None;
            }

            if (diplomacyPanel != null) diplomacyPanel.Refresh();

            // Check for game end.
            if (game.Over)
            {
                HideSubPanels();
                if (game.PlayerWon)
                {
                    victoryCard = new CampaignVictoryCard(
                        defs.Factions[game.Player].Name,
                        game.State.Turn,
                        () => { ReturnToMenu(); });
                    host.Add(victoryCard);
                }
                else
                {
                    defeatCard = new CampaignDefeatCard(
                        game.State.Turn,
                        () => { ReturnToMenu(); });
                    host.Add(defeatCard);
                }
                return;
            }

            // Check for discoveries.
            if (eventsPanel != null && game.Discoveries.Count > 0)
            {
                eventsPanel.ShowDiscovery(game.Discoveries[game.Discoveries.Count - 1]);
            }

            // Check for offers.
            diplomacyPanel.Refresh();

            // Refresh map.
            mapScreen.UpdateMarkers();
        }

        void ReturnToMenu()
        {
            // Clean up.
            HideSubPanels();
            if (mapScreen != null) { mapScreen.Hide(); mapScreen = null; }

            // Delete the save.
            CampaignSaveSystem.DeleteSave();

            // Return to main menu.
            backToTitle();
        }

        public void Hide()
        {
            if (current != null) current.Hide();
            current = null;
            HideSubPanels();
            if (game != null)
            {
                CampaignSaveSystem.Save(game);
                game = null;
            }
            if (mapScreen != null) { mapScreen.Hide(); mapScreen = null; }
        }
    }
}
