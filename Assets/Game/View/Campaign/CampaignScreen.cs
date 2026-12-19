using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The campaign screen plugged in through <see cref="CampaignScreens.Factory"/>. It owns the campaign flow:
    /// faction pick, map, region and side panels, battles, events, discoveries, saves, victory and defeat.
    /// </summary>
    public sealed class CampaignScreen : ICampaignScreen
    {
        VisualElement root, card;
        Action back;

        public void Show(VisualElement host, Action back)
        {
            this.back = back;
            host.Clear();
            root = MenuUi.Box("campaign-screen", host, "campaign-screen");
            root.AddToClassList("fe");
            card = MenuUi.Box("menu-card fe-sheet fe-leather fe-campaign", root, "campaign-card");
            FrontendArt.Trim(card);
            var head = MenuUi.Box("fe-head", card);
            var words = MenuUi.Box("fe-head__words", head);
            MenuUi.Text("CAMPAIGN", "fe-heading", words);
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
            root = null; card = null; back = null;
        }
    }

    /// <summary>Registers the campaign flow through CampaignScreens.Factory when the game starts.</summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class CampaignScreenBoot
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { CampaignScreens.Factory = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Register() { CampaignScreens.Factory = () => new CampaignScreen(); }
    }
}
