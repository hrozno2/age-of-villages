using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The core game's next step (see <see cref="StreamStep"/>): the last row of the message list, always there with its
    /// button, under all the news. Also the goal, said first, and the news of its monsters. Hidden in every other match.
    /// </summary>
    public sealed class StreamHud : IHudPart
    {
        public const string RowName = "next-step";
        MatchRunner runner;
        VisualElement row;
        Label text;
        Button button;
        NextStep shown;
        int[] stock;
        bool won;
        Match boundTo;
        int shownTick;

        public void Build(VisualElement root, MatchRunner matchRunner)
        {
            runner = matchRunner;
            var old = root.Q(RowName);
            if (old != null) old.RemoveFromHierarchy();
            row = HudArt.Box("next-step hidden", root.Q("event-feed"), RowName);
            text = HudArt.Text("", "next-step__text", row, "next-step-text");
            button = new Button(Do) { name = "next-step-do", focusable = false, text = "" };
            button.ClearClassList();
            button.AddToClassList("news__do");
            row.Add(button);
            boundTo = null;
        }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            if (row == null || m == null || !Stream.On(m.State)) return;
            if (boundTo == m && m.State.Tick == shownTick) return; // the step changes with the match, not with the frame
            shownTick = m.State.Tick;
            News(m);
            shown = StreamStep.For(m.State, m.Defs, runner.HumanPlayer);
            row.EnableInClassList("hidden", shown.Kind == StepKind.None || m.State.Winner != Winner.None);
            if (shown.Kind == StepKind.None) return;
            if (text.text != shown.Text) text.text = shown.Text;
            if (button.text != shown.Button) button.text = shown.Button;
            button.EnableInClassList("hidden", shown.Saving && shown.Kind != StepKind.Hall); // nothing to press before it can be paid; the hall is put in line
        }

        void Do()
        {
            int me = runner.HumanPlayer;
            var p = Object.FindAnyObjectByType<PlacementController>();
            if (shown.Kind == StepKind.Build) { if (p != null) p.Begin(shown.Subject); }
            else if (shown.Kind == StepKind.Buy) MarketTrades.Trade(runner, p, Resource.Wood, true, shown.Subject);
            else if (shown.Kind == StepKind.Staff) runner.Enqueue(new AutoWorkers { Player = me, BuildingId = shown.Subject });
            else if (shown.Kind == StepKind.Level) runner.Enqueue(new BuyLevel { Player = me, BuildingId = shown.Subject });
            else if (shown.Kind == StepKind.Hall) runner.Enqueue(new BuyHallTier { Player = me, Wait = true });
            else if (shown.Kind == StepKind.All)
            {
                // The same as that trail's button at the right end of the bar, which then shows it.
                var s = runner.Match.State;
                runner.Enqueue(new SendAll { Player = me, Lane = shown.Subject });
                StreamControls.Send(runner, StreamOrders.SetLane(s, me, StreamOrders.SoldierBuildings(s, me), shown.Subject));
            }
        }

        // The goal as the match opens; an ingredient won and the great monster's prize: each said once, with a way to the shop.
        void News(Match m)
        {
            var st = m.State.HouseRules;
            var side = st.Spoils[runner.HumanPlayer];
            if (boundTo != m)
            {
                boundTo = m; stock = side.Stock.ToArray(); won = side.LegendWon;
                if (runner.Mission == null && CampaignBattle.Fighting == null) EventFeed.Post(NewsKind.Brass, "goal", Goal(m.State, runner.HumanPlayer), null, null, "icon-i-lead"); // a lesson and a battle say their own
                return;
            }
            var r = m.Defs.houseRules.stream;
            for (int i = 0; i < stock.Length; i++)
            {
                if (side.Stock[i] > stock[i]) EventFeed.Post(NewsKind.Brass, "brew:" + i, "Won: " + r.brews[i].ingredient + ". Make a " + r.brews[i].name + " from it, a strong drink for one hero", "Shop", OpenShop);
                stock[i] = side.Stock[i];
            }
            if (side.LegendWon && !won) EventFeed.Post(NewsKind.Brass, "legend", r.legend.name + " is yours to make. Choose the hero who wears it", "Shop", OpenShop);
            won = side.LegendWon;
        }

        /// <summary>How to win, and where on the small map their Town Hall stands.</summary>
        public static string Goal(MatchState s, int me)
        {
            var hall = s.Map.TownHalls[Sides.Rival(s, me)];
            return "Destroy their Town Hall to win. It is at the " + (hall.Y * 2 > s.Map.Height ? "top " : "bottom ") + (hall.X * 2 > s.Map.Width ? "right" : "left") + " of your map.";
        }

        void OpenShop()
        {
            var shop = ShopSystem.BuildingOf(runner.Match.State, runner.HumanPlayer);
            var p = Object.FindAnyObjectByType<PlacementController>();
            if (shop != null && p != null) p.Select(shop.Id);
        }
    }
}
