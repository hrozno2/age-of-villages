using System;
using UnityEngine;
using UnityEngine.UIElements;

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

    /// <summary>Registers CampaignScreen through CampaignScreens.Factory at startup.</summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class CampaignScreenBoot
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { CampaignScreens.Factory = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Register() { CampaignScreens.Factory = () => new CampaignScreen(); }
    }
}
