using System;
using AgeOfVillages.Sim.Campaign;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    // The tour of the campaign: the real map with one card of words at a time and a light on what it is about. It comes
    // by itself once, when a new campaign starts, can be left at any stop, and changes nothing: while it is on, only its
    // own buttons can be pressed. From the list of chapters it runs over a map of its own that is never saved.
    public sealed partial class CampaignScreen
    {
        const string TourKey = "campaign.tour";

        bool tourOnly;                 // the map was made for the tour: not a campaign, never saved
        VisualElement tourLayer, tourGlow;
        Label tourCount, tourTitle, tourLine;
        Button tourBack, tourNext;
        float tourMarked;

        /// <summary>The stop of the tour on screen, or -1 (tests read it).</summary>
        public int TourStop { get; private set; } = -1;

        void TourOfNewCampaign() { if (!TrainingProgress.Done(TourKey)) ShowTour(); }

        /// <summary>The tour from the list of chapters: over a fresh map that is thrown away afterwards.</summary>
        public void ShowTourOnly()
        {
            LeaveLesson();
            text.OwnPlace = null;
            tourOnly = true;
            game = CampaignGame.New(defs, 5, defs.Factions[0].Elder ? defs.Factions[1].Id : defs.Factions[0].Id, "normal");
            ShowMap();
            ShowTour();
        }

        /// <summary>Starts the tour, unless something on the map waits for an answer.</summary>
        public void ShowTour()
        {
            if (game == null || lesson != null || tourLayer != null || text.Tour.Count == 0) return;
            if (game.State.Phase != CampaignPhase.PlayerTurn || discoveryQueue.Count > 0 || storyQueue.Count > 0 || game.Over) return;
            if (mapView != null) mapView.Skip();
            if (noteLayer != null) { noteLayer.RemoveFromHierarchy(); noteLayer = null; StoryNote = ""; }
            tourLayer = MenuUi.Box("training-layer", root, "campaign-tour"); // it takes every click, so nothing under it is pressed by accident
            tourGlow = MenuUi.Box("training-glow hidden", tourLayer, "campaign-tour-glow");
            tourGlow.pickingMode = PickingMode.Ignore;
            var card = MenuUi.Box("training-card training-card--tour", tourLayer, "campaign-tour-card");
            Wood.Nail(card);
            var top = MenuUi.Box("training-card__top", card);
            tourTitle = MenuUi.Text("", "training-done__title", top, "campaign-tour-title");
            tourCount = MenuUi.Text("", "training-card__count", top, "campaign-tour-count");
            tourLine = MenuUi.Text("", "training-card__line", card, "campaign-tour-line");
            var row = MenuUi.Box("menu-row", card);
            row.Add(MenuUi.Button("campaign-tour-skip", "Skip the tour", EndTour, false, "menu-button--small"));
            MenuUi.Box("menu-grow", row).pickingMode = PickingMode.Ignore;
            tourBack = MenuUi.Button("campaign-tour-back", "Back", () => GoTour(TourStop - 1), false, "menu-button--small");
            tourNext = MenuUi.Button("campaign-tour-next", "Next", () => GoTour(TourStop + 1), true, "menu-button--small");
            row.Add(tourBack); row.Add(tourNext);
            tourLayer.schedule.Execute(TourTick).Every(33);
            GoTour(0);
        }

        /// <summary>To this stop; past the last one the tour is over.</summary>
        public void GoTour(int stop)
        {
            if (tourLayer == null || stop < 0) return;
            if (stop >= text.Tour.Count) { EndTour(); return; }
            TourStop = stop;
            tourMarked = 0f;
            var s = text.Tour[stop];
            tourTitle.text = s.Title;
            tourLine.text = TourFill(s.Text);
            tourCount.text = (stop + 1) + " of " + text.Tour.Count;
            tourBack.SetEnabled(stop > 0);
            tourNext.text = stop + 1 < text.Tour.Count ? "Next" : "Done";
            if (CardShown != Card.None) CloseCard();
            int region = TourRegion(s.Region);
            if (region >= 0) SelectRegion(region);
            if (Enum.TryParse(s.Card, out Card open) && open != Card.None) OpenCard(open);
            tourLayer.BringToFront();
        }

        /// <summary>Leaves the tour where it stands; it does not come by itself again.</summary>
        public void EndTour()
        {
            if (tourLayer == null) return;
            tourLayer.RemoveFromHierarchy();
            tourLayer = null;
            TourStop = -1;
            TrainingProgress.SetDone(TourKey);
            PlayerPrefs.Save();
            if (tourOnly) { ShowChapters(); return; }
            CloseCard();
            NextCard();
        }

        int TourRegion(string id)
        {
            if (id.Length == 0) return -1;
            if (id == "home") return game.Capital(game.Player);
            if (id != "target") return defs.Territory(id);
            foreach (int t in game.Targets(game.Player)) if (game.Owner(t) < 0 && game.CanSettle(t) && AttackBlock(t) == null) return t;
            foreach (int t in game.Targets(game.Player)) return t;
            return -1;
        }

        string TourFill(string s)
        {
            var r = game.Rules;
            return s.Replace("{alone}", r.SettleAlone.ToString()).Replace("{friendly}", r.SettleFriendly.ToString()).Replace("{pact}", r.SettlePact.ToString())
                .Replace("{riding}", r.SettleRiding.ToString()).Replace("{fort}", r.FortifyGold.ToString()).Replace("{warm}", r.FriendlyRelation.ToString());
        }

        void TourTick()
        {
            if (tourLayer == null || TourStop < 0) return;
            var s = text.Tour[TourStop];
            var e = s.Card.Length > 0 ? modal.Q("campaign-card") : s.Point.Length > 0 ? root.Q(s.Point) : null;
            bool on = e != null && Visible(e);
            tourGlow.EnableInClassList("hidden", !on);
            if (!on) return;
            var about = root.Q<ScrollView>("campaign-region-about");
            if (about != null && about.contentContainer.Contains(e)) about.ScrollTo(e);
            tourMarked += 0.033f;
            Light(tourLayer, tourGlow, e, tourMarked);
        }
    }
}
