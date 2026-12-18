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

    /// <summary>Chains faction pick to the map screen. Slice 2+3 integration.</summary>
    sealed class CampaignFlow : ICampaignScreen
    {
        ICampaignScreen current;
        VisualElement host;
        Action backToTitle;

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

            var defs = CampaignDefs.Parse(textAsset.text);
            var seed = UnityEngine.Random.Range(0, int.MaxValue);
            var game = CampaignGame.New(defs, seed, CampaignFactionPick.SelectedFaction);
            CampaignMapScreen.Game = game;

            // Show the map.
            var map = new CampaignMapScreen();
            current = map;
            map.Show(host, backToTitle);
        }

        public void Hide() { if (current != null) current.Hide(); current = null; }
    }
}
