using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Hag Covens: the open book. Three cards, each a Bargain with what you get and what you pay in full. A click only
    /// chooses one; the strip under the cards then says it again, asks which hero signs when one must, and has the Sign
    /// button, so nothing is signed by one stray click. It opens by itself the first time the book does after a signing;
    /// the x closes it, and the panel's button or the Ledger House opens it again. It waits behind the build picker,
    /// the shop and the scoreboard. The match does not pause.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class BargainsPicker : IHudPart
    {
        public const string RegionName = "bargains-picker";

        static BargainsPicker current;
        /// <summary>The part built last.</summary>
        public static BargainsPicker Current { get { return current; } }

        MatchRunner runner;
        HudController hudc;
        VisualElement panel, hudRoot, heroes;
        Label sub, deal;
        Button sign;
        Card[] cards = new Card[0];
        Button[] heroButtons = new Button[0];
        VisualElement cardRow;
        Match boundTo;
        bool open;
        int chosen = -1, hero = -1, openedFor = -1, pageSeen = -1;

        sealed class Card
        {
            public Button Box;
            public Label Name, Boon, Price;
            public int Bargain = -1;
        }

        public bool IsOpen { get { return panel != null && !panel.ClassListContains("hidden"); } }
        /// <summary>The Bargain chosen but not yet signed, or -1.</summary>
        public int Chosen { get { return chosen; } }

        public void Build(VisualElement root, MatchRunner matchRunner)
        {
            current = this;
            runner = matchRunner;
            var old = root.Q(RegionName);
            if (old != null) old.RemoveFromHierarchy();
            panel = HudArt.Box("region path-picker hidden", null, RegionName);
            panel.pickingMode = PickingMode.Position;
            var head = HudArt.Box("path-picker__head", panel);
            var words = HudArt.Box("path-picker__words", head);
            HudArt.Text("The covens' book", "path-picker__title", words, "bargains-picker-title");
            sub = HudArt.Text("", "path-picker__sub", words, "bargains-picker-sub");
            sub.style.fontSize = 14;
            var close = new Button(Close) { name = "bargains-picker-close", focusable = false, text = "x" };
            close.ClearClassList();
            close.AddToClassList("hero-prompt__close");
            close.AddToClassList("path-picker__close");
            head.Add(close);
            cardRow = HudArt.Box("path-picker__cards", panel, "bargains-picker-cards");
            deal = HudArt.Text("", "path-picker__town", panel, "bargains-picker-deal");
            deal.style.fontSize = 14; deal.style.whiteSpace = WhiteSpace.Normal;
            heroes = HudArt.Box("", panel, "bargains-picker-heroes");
            heroes.style.flexDirection = FlexDirection.Row; heroes.style.flexWrap = Wrap.Wrap; heroes.style.marginTop = 4;
            sign = BargainsHud.Button(panel, "bargains-picker-sign", Sign);
            sign.style.alignSelf = Align.Center; sign.style.marginTop = 8; sign.style.fontSize = 15;
            sign.style.paddingLeft = sign.style.paddingRight = 24;
            hudRoot = root.Q("hud") ?? root;
            hudRoot.Add(panel);
            cards = new Card[0]; heroButtons = new Button[0];
            boundTo = null; open = false;
        }

        public void Open() { open = true; chosen = -1; hero = -1; Refresh(); }
        public void Close() { open = false; chosen = -1; if (panel != null) panel.AddToClassList("hidden"); }
        public void Toggle() { if (IsOpen) Close(); else Open(); }

        /// <summary>Chooses a card (a click); nothing is signed yet.</summary>
        public void Choose(int card)
        {
            if (card < 0 || card >= cards.Length || cards[card].Bargain < 0) return;
            chosen = cards[card].Bargain; hero = -1;
            Refresh();
        }

        /// <summary>Names the hero who signs, for a Bargain that binds one.</summary>
        public void ChooseHero(int slot) { hero = slot; Refresh(); }

        /// <summary>Signs the chosen Bargain, for good.</summary>
        public void Sign()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || Bargains.CheckSign(m.State, m.Defs, runner.HumanPlayer, chosen, hero) != BargainResult.Ok) return;
            runner.Enqueue(new SignBargain { Player = runner.HumanPlayer, Bargain = chosen, Hero = hero });
            Close();
        }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || panel == null) return;
            if (boundTo != m) { boundTo = m; open = false; chosen = hero = openedFor = pageSeen = -1; panel.AddToClassList("hidden"); }
            var s = m.State; var d = m.Defs;
            int me = runner.HumanPlayer;
            bool page = Bargains.Plays(s, me) && s.Winner == Winner.None && Bargains.Offered(s, d, me, 0) >= 0 && Bargains.Ledger(s, d, me) != null;
            if (!page) { open = false; panel.AddToClassList("hidden"); return; }
            int signed = Bargains.SignedCount(s, me);
            if (openedFor != signed) { openedFor = signed; open = true; chosen = hero = -1; }
            if (hudc == null) hudc = Object.FindAnyObjectByType<HudController>();
            bool behind = (hudc != null && hudc.State != null && hudc.State.ShopOpen) || hudRoot.ClassListContains("hud--scoreboard") || (PathPicker.Current != null && PathPicker.Current.IsOpen);
            bool showing = open && !behind;
            if (showing && panel.ClassListContains("hidden")) HudSkin.Enter(panel);
            panel.EnableInClassList("hidden", !showing);
            if (!showing) return;

            if (cards.Length != d.bargains.offers) MakeCards(d.bargains.offers);
            bool still = false;
            int key = 17;
            for (int k = 0; k < cards.Length; k++)
            {
                int i = Bargains.Offered(s, d, me, k);
                key = key * 31 + i;
                var c = cards[k];
                if (c.Bargain != i)
                {
                    c.Bargain = i;
                    c.Box.EnableInClassList("hidden", i < 0);
                    if (i >= 0) { c.Name.text = d.bargains.list[i].name; c.Boon.text = d.bargains.list[i].boon; c.Price.text = d.bargains.list[i].price; }
                }
                if (i == chosen) still = true;
            }
            if (!still) { chosen = -1; hero = -1; } // the page turned under it
            int left = HudArt.Seconds(Bargains.PageTicksLeft(s, me)), shownNow = left * 64 + signed;
            if (shownNow != pageSeen)
            {
                pageSeen = shownNow;
                sub.text = "We only ever offer, dear. " + signed + " of " + d.bargains.maxBargains + " signed; this page turns in " + HudArt.Clock(left) + ".";
            }
            for (int k = 0; k < cards.Length; k++) cards[k].Box.EnableInClassList("chosen", chosen >= 0 && cards[k].Bargain == chosen);
            bool needs = chosen >= 0 && d.bargains.list[chosen].needsHero;
            heroes.style.display = needs ? DisplayStyle.Flex : DisplayStyle.None;
            if (needs) Heroes(s, d, me);
            string words = "Choose a card to read it again before you sign.";
            if (chosen >= 0) words = d.bargains.list[chosen].name + (needs && hero < 0 ? ": which hero signs?" : ": this holds for the whole match. Nothing undoes it.");
            if (deal.text != words) deal.text = words;
            bool ready = chosen >= 0 && Bargains.CheckSign(s, d, me, chosen, hero) == BargainResult.Ok;
            string label = ready && needs ? "Sign, with " + heroButtons[hero].text + ", for good" : "Sign for good";
            if (sign.text != label) sign.text = label;
            sign.SetEnabled(ready);
            sign.style.display = chosen >= 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        void Heroes(MatchState s, GameDefs d, int me)
        {
            if (heroButtons.Length != s.TeamSize)
            {
                heroes.Clear();
                heroButtons = new Button[s.TeamSize];
                for (int k = 0; k < heroButtons.Length; k++)
                {
                    int pick = k;
                    heroButtons[k] = BargainsHud.Button(heroes, "bargains-hero-" + k, () => ChooseHero(pick));
                }
            }
            for (int k = 0; k < heroButtons.Length; k++)
            {
                var h = Teams.At(s, me, k);
                string name = h != null ? HudArt.ShortName(MatchEvents.HeroName(d, h.Def)) : "";
                if (heroButtons[k].text != name) heroButtons[k].text = name;
                var edge = k == hero ? HudArt.Cream : HudArt.Brass;
                var st = heroButtons[k].style;
                st.borderLeftColor = st.borderRightColor = st.borderTopColor = st.borderBottomColor = edge;
                st.opacity = hero < 0 || k == hero ? 1f : 0.6f;
            }
        }

        void MakeCards(int n)
        {
            cardRow.Clear();
            cards = new Card[n];
            for (int k = 0; k < n; k++)
            {
                int pick = k;
                var c = cards[k] = new Card();
                c.Box = new Button(() => Choose(pick)) { name = "bargains-card-" + k, focusable = false };
                c.Box.ClearClassList();
                c.Box.AddToClassList("path-card");
                c.Name = HudArt.Text("", "path-card__name", c.Box, "bargains-card-name-" + k);
                Tag("You get", true, c.Box);
                c.Boon = Words(c.Box, "bargains-card-boon-" + k);
                Tag("You pay, for good", false, c.Box);
                c.Price = Words(c.Box, "bargains-card-price-" + k);
                cardRow.Add(c.Box);
            }
        }

        static void Tag(string text, bool good, VisualElement box)
        {
            var t = HudArt.Text(text, "path-card__home", box);
            t.style.fontSize = 13;
            t.EnableInClassList("path-card__home--ok", good);
        }

        static Label Words(VisualElement box, string name)
        {
            var l = HudArt.Text("", "path-card__text", box, name);
            l.style.fontSize = 15; l.style.height = 62; l.style.color = HudArt.Cream;
            return l;
        }
    }
}
