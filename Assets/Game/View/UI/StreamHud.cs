using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The core game's line under the score: the most useful next step with a button that does it (see
    /// <see cref="StreamStep"/>), and the news of its monsters. Hidden in every other match. On the core screen
    /// (<see cref="CoreScreen"/>) the line is not under the score: each new step is a line in the message list with its
    /// button, and the step before it loses its button.
    /// </summary>
    public sealed class StreamHud : IHudPart
    {
        public const string RowName = "next-step";
        MatchRunner runner;
        VisualElement row;
        Label text, buttonText;
        Button button;
        NextStep shown;
        int[] stock;
        bool ghost, won;
        Match boundTo;
        int shownTick;
        // The step said in the list last: its key, kind, subject, words and whether it was being saved for.
        string saidKey;
        StepKind saidKind = StepKind.None;
        int saidSubject;
        string saidText;
        bool saidSaving;

        public void Build(VisualElement root, MatchRunner matchRunner)
        {
            runner = matchRunner;
            var old = root.Q(RowName);
            if (old != null) old.RemoveFromHierarchy();
            row = new VisualElement { name = RowName, pickingMode = PickingMode.Ignore };
            var s = row.style;
            s.position = Position.Absolute; s.top = 62; s.left = 0; s.right = 0;
            s.flexDirection = FlexDirection.Row; s.justifyContent = Justify.Center;
            var box = new VisualElement { name = "next-step-box" };
            var b = box.style;
            b.flexDirection = FlexDirection.Row; b.alignItems = Align.Center; b.maxWidth = 640;
            b.paddingLeft = 12; b.paddingRight = 6; b.paddingTop = b.paddingBottom = 4;
            b.backgroundColor = new Color(0.12f, 0.08f, 0.05f, 0.94f);
            b.borderTopWidth = b.borderBottomWidth = b.borderLeftWidth = b.borderRightWidth = 1;
            b.borderTopColor = b.borderBottomColor = b.borderLeftColor = b.borderRightColor = HudArt.Brass;
            b.borderTopLeftRadius = b.borderTopRightRadius = b.borderBottomLeftRadius = b.borderBottomRightRadius = 4;
            text = new Label { name = "next-step-text", pickingMode = PickingMode.Ignore };
            text.style.color = HudArt.Cream; text.style.fontSize = 15; text.style.whiteSpace = WhiteSpace.Normal; text.style.flexShrink = 1;
            button = new Button(Do) { name = "next-step-do", focusable = false };
            button.ClearClassList();
            button.AddToClassList("trade-button");
            button.style.marginLeft = 10; button.style.flexShrink = 0;
            buttonText = new Label { pickingMode = PickingMode.Ignore };
            buttonText.AddToClassList("trade-button__text");
            button.Add(buttonText);
            box.Add(text); box.Add(button);
            row.Add(box);
            row.style.display = DisplayStyle.None;
            (root.Q("hud") ?? root).Add(row);
            boundTo = null;
        }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            if (row == null || m == null) return;
            if (!Stream.On(m.State)) { row.style.display = DisplayStyle.None; return; }
            if (boundTo == m && m.State.Tick == shownTick) return; // the step changes with the match, not with the frame
            shownTick = m.State.Tick;
            News(m);
            shown = StreamStep.For(m.State, m.Defs, runner.HumanPlayer);
            bool listed = CoreScreen.On(runner);
            row.style.display = listed || shown.Kind == StepKind.None || m.State.Winner != Winner.None ? DisplayStyle.None : DisplayStyle.Flex;
            if (listed && m.State.Winner == Winner.None) Say();
            if (shown.Kind == StepKind.None) return;
            if (text.text != shown.Text) text.text = shown.Text;
            if (buttonText.text != shown.Button) buttonText.text = shown.Button;
            if (button.enabledSelf == shown.Saving) button.SetEnabled(!shown.Saving);
        }

        // The step into the list when it changed; strings are made only then.
        void Say()
        {
            if (shown.Kind == saidKind && shown.Subject == saidSubject && shown.Text == saidText && shown.Saving == saidSaving) return;
            bool same = shown.Kind == saidKind && shown.Subject == saidSubject;
            if (!same && saidKey != null) EventFeed.Retire(saidKey);
            saidKind = shown.Kind; saidSubject = shown.Subject; saidText = shown.Text; saidSaving = shown.Saving;
            if (shown.Kind == StepKind.None) { saidKey = null; return; }
            if (!same) saidKey = "next:" + (int)shown.Kind + ":" + shown.Subject;
            bool can = !shown.Saving && !string.IsNullOrEmpty(shown.Button);
            bool told = EventFeed.PostButtons(NewsKind.Brass, saidKey, shown.Text, "icon-i-lead", 90f, can ? new NewsButton("next-step-do", shown.Button, Do) : default(NewsButton));
            if (!told && !EventFeed.Shows(saidKey)) saidText = null; // held back (tips are paced): try again next frame
        }

        void Do()
        {
            var m = runner.Match;
            int me = runner.HumanPlayer;
            if (shown.Kind == StepKind.Build) { var p = Object.FindAnyObjectByType<PlacementController>(); if (p != null) p.Begin(shown.Subject); }
            else if (shown.Kind == StepKind.Staff) runner.Enqueue(new AutoWorkers { Player = me, BuildingId = shown.Subject });
            else if (shown.Kind == StepKind.Level) runner.Enqueue(new BuyLevel { Player = me, BuildingId = shown.Subject });
            else if (shown.Kind == StepKind.Hall) runner.Enqueue(new BuyHallTier { Player = me });
            else if (shown.Kind == StepKind.All) runner.Enqueue(new SendAll { Player = me, Lane = shown.Subject });
        }

        // An ingredient won, the great monster's coming and its prize: each said once, with a way to the shop.
        void News(Match m)
        {
            var st = m.State.HouseRules;
            var side = st.Spoils[runner.HumanPlayer];
            if (boundTo != m) { boundTo = m; stock = side.Stock.ToArray(); ghost = st.GhostCame; won = side.LegendWon; saidKey = null; saidKind = StepKind.None; saidText = null; return; }
            var r = m.Defs.houseRules.stream;
            for (int i = 0; i < stock.Length; i++)
            {
                if (side.Stock[i] > stock[i]) EventFeed.Post(NewsKind.Brass, "brew:" + i, "Won: " + r.brews[i].ingredient + ". Brew a " + r.brews[i].name + " for one hero", "Shop", OpenShop);
                stock[i] = side.Stock[i];
            }
            if (st.GhostCame && !ghost) EventFeed.Post(NewsKind.Red, "ghost", "The Red Ghost walks. Who fells it gets the one legendary item");
            ghost = st.GhostCame;
            if (side.LegendWon && !won) EventFeed.Post(NewsKind.Brass, "legend", r.legend.name + " is yours to make. Choose the hero who wears it", "Shop", OpenShop);
            won = side.LegendWon;
        }

        void OpenShop()
        {
            var shop = ShopSystem.BuildingOf(runner.Match.State, runner.HumanPlayer);
            var p = Object.FindAnyObjectByType<PlacementController>();
            if (shop != null && p != null) p.Select(shop.Id);
        }
    }
}
