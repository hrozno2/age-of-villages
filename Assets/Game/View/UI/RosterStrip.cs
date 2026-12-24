using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The human's heroes as faces down the top left corner (Hud.uxml "roster-mount"), in slot order: the portrait in its
    /// ring with the level; its health bar; what it is doing now in two or three words (<see cref="HeroDoing"/>); and a brass mark when the hero asks for
    /// something the player can give it now (a build to pick, an affordable item or building). The hover card says the
    /// rest. A click opens that hero's full card (<see cref="HeroPanel"/>), a second click closes it. While the Hero Shop
    /// is open the faces show the serving order. The hero's path and its one open need, with the button that answers it,
    /// are rows in the full card: one box per hero, the selected hero's showing.
    /// </summary>
    public sealed class RosterStrip : IHudPart
    {
        const string StripName = "roster-strip";

        MatchRunner runner;
        HeroPanel panel;
        HudController hud;
        VisualElement root, mount, strip;
        VisualElement wants;
        Tile[] tiles = new Tile[0];
        Match boundTo;
        bool shownServing;

        sealed class Tile
        {
            // The turn of five ticks its need was last read in, and the tick its can-buy mark was (read on every fifth, once).
            public int NeedTurn = -1, CanBuyTick = -1;
            public Button Box;
            public HeroPortrait Portrait;
            public VisualElement Fill, Ticks;
            public VisualElement Card;
            public Label Order, Mark, Doing, Name, Role, Said;
            public string DoingShown = "", NameShown = "", SaidWords = "";
            public float SaidUntil = float.MinValue;
            public bool SaidOn;
            public int DoingAt = int.MinValue;
            public bool DoingDead;
            public int Hp = int.MinValue, Max = -1, Order0 = -1;
            public bool Selected, Dead, Asks, NeedsYou, Marked, Fresh = true;
            // HUD theme round: the purse covers the next item of the hero's build (lit, and a pulse when it starts to).
            public bool CanBuy;
            // Hero-first round: the hero's one open need under its tile, with the one button that answers it.
            public VisualElement Need;
            public DrawnIcon NeedIcon;
            public VisualElement NeedImage;
            public Label NeedText, NeedWhy;
            public Button NeedButton;
            public HeroNeed Open;
            public int NeedKey = -1, MetUntil = int.MinValue, NeedSince;
            public string NeedShown = "", WhyShown = "", ImageClass;
            public Match NeedMatch;
            // Hero paths round: the path row under the tile: path name (or "Pick a build") and six pips.
            public Button PathRow;
            public Label PathText;
            public VisualElement[] Pips;
            public string PathShown = "";
            public int PipsShown = -1;
        }

        PlacementController placement;
        BoardPanel board;
        Label discountMark;
        int shownOff;

        static RosterStrip current;

        /// <summary>A hero's words in its own row for a few seconds, when the words over its head would stand on the left
        /// rail (<see cref="HeroSpeech"/>).</summary>
        public static void Speak(int slot, string words, float seconds)
        {
            var me = current;
            if (me == null || slot < 0 || slot >= me.tiles.Length || me.tiles[slot] == null) return;
            var t = me.tiles[slot];
            t.SaidWords = string.IsNullOrEmpty(words) ? "" : "\u201C" + words + "\u201D";
            t.SaidUntil = ViewClock.Time + seconds;
        }

        public void Build(VisualElement root, MatchRunner runner)
        {
            current = this;
            this.root = root;
            this.runner = runner;
            var old = root.Q(StripName);
            if (old != null) old.RemoveFromHierarchy();
            mount = root.Q("roster-mount") ?? root;
            var oldHeader = mount.Q("roster-header");
            if (oldHeader != null) oldHeader.RemoveFromHierarchy();
            // Glue round: the catch-up discount's mark while it is on (the cards' prices are already discounted).
            discountMark = HudArt.Text("", "roster-header__discount hidden", null, "roster-discount");
            discountMark.pickingMode = PickingMode.Position;
            HoverCard.Attach(discountMark, () => new CardInfo
            {
                Title = "Catch-up discount " + shownOff + "% off", Icon = "buy",
                Hint = "Your heroes pay " + shownOff + "% less for Hero Shop items while they are behind. The prices on the cards are the discounted ones. Turn it off in the Hero Shop (" + GameKeys.Shop.Name + ").",
            });
            shownOff = 0;
            strip = new VisualElement { name = StripName, pickingMode = PickingMode.Ignore };
            strip.AddToClassList("roster-strip");
            mount.Add(strip);
            var oldMark = mount.Q("roster-discount");
            if (oldMark != null) oldMark.RemoveFromHierarchy();
            mount.Add(discountMark);
            // The rows of the full card: what the hero wants, under its ability.
            var oldWants = root.Q("hero-wants");
            if (oldWants != null) oldWants.RemoveFromHierarchy();
            wants = HudArt.Box("hero-wants", null, "hero-wants");
            var ability = root.Q("hero-ability");
            if (ability != null) ability.parent.Insert(ability.parent.IndexOf(ability) + 1, wants);
            var face = root.Q("hero-portrait");
            if (face != null && !face.ClassListContains("carded"))
            {
                face.AddToClassList("carded");
                face.pickingMode = PickingMode.Position;
                HoverCard.Attach(face, () => TownPlanLines.HeroCard(runner, panel != null ? panel.Slot : 0)); // loop-town: likes, sidequest, creeps
            }
            tiles = new Tile[0];
            boundTo = null;
            shownServing = false;
        }

        public void Refresh()
        {
            if (strip == null || runner == null || runner.Match == null) return;
            var m = runner.Match;
            var s = m.State;
            if (boundTo != m || tiles.Length != s.TeamSize) MakeTiles(m);
            if (panel == null) panel = Object.FindAnyObjectByType<HeroPanel>();
            if (hud == null) hud = Object.FindAnyObjectByType<HudController>();
            int selected = panel != null ? panel.Slot : 0;
            bool serving = hud != null && hud.State != null && hud.State.ShopOpen;
            if (serving != shownServing)
            {
                strip.EnableInClassList("serving", serving);
                shownServing = serving;
            }
            int off = EconSystem.DiscountPercent(s, m.Defs, runner.HumanPlayer);
            if (off != shownOff && discountMark != null)
            {
                shownOff = off;
                discountMark.text = off + "% off";
                discountMark.EnableInClassList("hidden", off <= 0);
            }
            var sp = serving ? ShopSystem.Of(s, runner.HumanPlayer) : null;
            bool opened = hud != null && hud.State != null && hud.State.HeroOpen;
            for (int slot = 0; slot < tiles.Length; slot++)
            {
                var h = Teams.At(s, runner.HumanPlayer, slot);
                if (h == null) continue;
                var t = tiles[slot];
                var unit = HeroSystem.HeroUnit(s, h);
                bool dead = unit == null;
                t.Portrait.Show(m.Defs, h, !dead, StreamPlaces.InJail(s, h)); // the core game: "In jail"
                int max = dead ? Mathf.Max(1, t.Max) : Mathf.Max(1, unit.MaxHp);
                int hp = dead ? 0 : unit.Hp;
                if (hp != t.Hp || max != t.Max)
                {
                    t.Fill.style.width = Length.Percent(100f * hp / max);
                    t.Fill.EnableInClassList("low", hp * 100 < max * 35);
                    if (max != t.Max) HealthTicks.Draw(t.Ticks, max);
                    t.Hp = hp; t.Max = max;
                }
                int order = sp != null ? System.Array.IndexOf(sp.Serving, h.Slot) : -1;
                if (order != t.Order0) { t.Order.text = order >= 0 ? (order + 1).ToString() : ""; t.Order0 = order; }
                if (t.Fresh || dead != t.Dead) { t.Box.EnableInClassList("dead", dead); t.Dead = dead; }
                bool sel = slot == selected;
                if (t.Fresh || sel != t.Selected) { t.Box.EnableInClassList("selected", sel); t.Selected = sel; }
                if (sel) t.Box.EnableInClassList("roster-tile--open", opened); else if (t.Box.ClassListContains("roster-tile--open")) t.Box.RemoveFromClassList("roster-tile--open");
                if (t.Fresh || t.Card.ClassListContains("hidden") == sel) t.Card.EnableInClassList("hidden", !sel);
                ShowNeed(m, h, t);
                ShowPath(m, h, t);
                bool mark = !dead && !Stream.On(s) && (t.Asks || t.NeedsYou); // the core game: the glowing Play Style button asks, the shop makes the items
                if (mark != t.Marked || t.Fresh) { t.Marked = mark; t.Mark.EnableInClassList("hidden", !mark); }
                if (t.Fresh || (s.Tick % 5 == 0 && s.Tick != t.CanBuyTick)) { t.CanBuyTick = s.Tick; ShowCanBuy(m, h, t); }
                // Twice a second at most: what it is doing now (a death and a return are told at once).
                if (t.Fresh || s.Tick >= t.DoingAt + 5 || s.Tick < t.DoingAt || dead != t.DoingDead)
                {
                    t.DoingAt = s.Tick; t.DoingDead = dead;
                    string doing = HeroDoing.Words(s, m.Defs, h);
                    if (doing != t.DoingShown) { t.Doing.text = doing; t.DoingShown = doing; }
                }
                string name = h.Def >= 0 && h.Def < m.Defs.heroes.Count ? m.Defs.heroes[h.Def].name : "";
                if (name != t.NameShown)
                {
                    t.Name.text = Stream.On(s) ? HudArt.ShortName(name) : name; t.NameShown = name;
                    // The hero's colour down the tile's edge and on its role, so two faces never read as one.
                    t.Role.text = HudArt.RoleName(m.Defs, h.Def);
                    t.Role.style.color = t.Portrait.Colour;
                    t.Box.style.borderLeftColor = t.Portrait.Colour;
                    if (Stream.On(s)) t.Box.style.borderTopColor = t.Box.style.borderRightColor = t.Box.style.borderBottomColor = t.Portrait.Colour; // the core screen's squares: all round
                }
                // What the hero just said, in place of what it is doing, while it lasts.
                bool said = !dead && ViewClock.Time < t.SaidUntil && t.SaidWords.Length > 0;
                if (said && t.Said.text != t.SaidWords) t.Said.text = t.SaidWords;
                if (said != t.SaidOn || t.Fresh)
                {
                    t.SaidOn = said;
                    t.Said.EnableInClassList("hidden", !said);
                    t.Doing.EnableInClassList("hidden", said);
                }
                t.Fresh = false;
            }
        }

        // ---------------- HUD theme round: can buy ----------------

        /// <summary>True when the hero's purse covers the next item its build wants (and the town makes items).</summary>
        public static bool CanBuy(MatchState s, GameDefs d, HeroState h)
        {
            if (h == null || d.shop == null || s.Shop == null || h.Purse <= 0) return false; // an empty purse (always, in the core game) buys nothing
            int next = ShopSystem.NextWanted(s, d, h, false);
            if (next < 0) return false;
            return (long)h.Purse >= ShopSystem.Price(d, ShopSystem.Of(s, h.Owner), next);
        }

        void ShowCanBuy(Match m, HeroState h, Tile t)
        {
            bool can = CanBuy(m.State, m.Defs, h);
            if (can == t.CanBuy && !t.Fresh) return;
            if (can && !t.CanBuy && !t.Fresh) HudSkin.Pulse(t.Box, "roster-tile--pulse", 700);
            t.CanBuy = can;
            t.Box.EnableInClassList("roster-tile--can-buy", can);
        }

        // ---------------- Hero paths round: the path row ----------------

        /// <summary>The words of a hero's path row: "Pick a build" (the core game: "Choose your play style first"), or the path's name.</summary>
        public static string PathRowText(MatchState s, GameDefs d, HeroState h)
        {
            var p = Signatures.PathOf(s, d, h);
            if (p == null) return BuildBoard.On(s, d) ? "Choose your play style first" : "Pick a build";
            return p.name;
        }

        void ShowPath(Match m, HeroState h, Tile t)
        {
            if (t.PathRow == null) return;
            var s = m.State; var d = m.Defs;
            var sp = s.Shop != null && h.Owner >= 0 && h.Owner < s.Shop.Players.Length ? s.Shop.Players[h.Owner] : null;
            bool on = Signatures.Active(d) && BuildPaths.Count(d, h.Def) > 0 && sp != null && h.Slot < sp.Path.Length && h.Slot < sp.AskedAt.Length;
            t.PathRow.EnableInClassList("hidden", !on);
            if (!on) { t.Asks = false; return; }
            string text = PathRowText(s, d, h);
            if (text != t.PathShown) { t.PathText.text = text; t.PathShown = text; }
            bool asks = sp != null && sp.Path[h.Slot] < 0 && sp.AskedAt[h.Slot] >= 0;
            t.Asks = asks;
            t.PathRow.EnableInClassList("roster-path--ask", asks);
            int k = BuildPaths.ChosenIndex(s, d, h);
            int owned = 0;
            if (AgeOfVillages.Sim.Stream.On(s))
            {
                foreach (int item in h.Items) if (d.shop.items[item].tier >= 3) owned = owned << 1 | 1; // the core game: a dot for every finished item
            }
            else if (k >= 0 && sp.Path[h.Slot] >= 0)
            {
                var items = BuildPaths.Items(s, d, h.Def, k);
                for (int i = 0; i < items.Length && i < t.Pips.Length; i++) if (h.Items.Contains(items[i])) owned |= 1 << i;
            }
            else if (h.Items.Contains(Signatures.Starter(s, d, h))) owned = 1;
            if (owned != t.PipsShown)
            {
                for (int i = 0; i < t.Pips.Length; i++) t.Pips[i].EnableInClassList("roster-pip--owned", (owned & (1 << i)) != 0);
                t.PipsShown = owned;
            }
        }

        void OpenPick(int slot)
        {
            if (CoreScreen.On(runner)) BuildBoardHud.SetOpen(true); // the core game: the build sets every hero's path
            else if (PathPicker.Current != null) PathPicker.Current.Open(slot);
        }

        // ---------------- Hero-first round: needs ----------------

        void ShowNeed(Match m, HeroState h, Tile t)
        {
            var s = m.State; var d = m.Defs;
            t.Need.EnableInClassList("hidden", BuildBoard.On(s, d) && BuildBoard.BuildOf(s, h.Owner) < 0); // the core game: first the play style, then what it wants
            int turn = (s.Tick + h.Slot) / 5; // one hero a tick, not all five in one frame
            if (turn == t.NeedTurn && !t.Fresh && t.NeedKey >= 0) return;
            t.NeedTurn = turn;
            var n = HeroNeeds.Of(s, d, h);
            int key = n.Key;
            var hr = d.hud;
            // A new match (or a test's fresh one) starts with nothing to tick off.
            if (t.NeedMatch != m) { t.NeedMatch = m; t.NeedKey = key; t.Open = n; t.MetUntil = int.MinValue; t.NeedSince = s.Tick; }
            if (key != t.NeedKey)
            {
                // The old need was met: flash it ticked off (Open keeps it until the flash ends).
                // (A need that only flickered, under 5 s, or one from the opening seconds while the town sets up, is not worth a flash.)
                if (t.NeedKey > 0 && t.NeedSince >= 30 && s.Tick - t.NeedSince >= 50 && Met(s, d, h, t.Open))
                    t.MetUntil = s.Tick + (hr != null && hr.metFlashSeconds > 0 ? hr.metFlashSeconds : 3) * 10;
                else t.Open = n;
                t.NeedKey = key;
                t.NeedSince = s.Tick;
            }
            bool flashing = s.Tick < t.MetUntil;
            string text, why = "", verb = "";
            int coming = -1; // the core game: the item on its way to the hero
            if (flashing)
            {
                text = "Done: " + HeroNeeds.Label(s, d, t.Open);
                SetIcon(t, "check", null);
            }
            else if (n.Kind == NeedKind.None)
            {
                text = HeroNeeds.Coming(s, d, h, out coming);
                if (coming < 0) text = "All set";
                SetIcon(t, coming < 0 ? "check" : CoreShop.Glyph(d.shop.items[coming]), null);
                if (TownPlanLines.QuestRow(s, d, h, out string quest)) { text = quest; SetIcon(t, "quest", null); } // loop-town: the sidequest
            }
            else
            {
                t.Open = n;
                text = HeroNeeds.Label(s, d, n);
                string key0 = HeroNeeds.Icon(d, n, out string cls);
                SetIcon(t, key0, cls);
                why = HeroNeeds.Blocked(s, d, runner.HumanPlayer, n);
                verb = HeroNeeds.Verb(n.Kind);
            }
            if (text != t.NeedShown) { t.NeedText.text = text; t.NeedShown = text; }
            if (why != t.WhyShown) { t.NeedWhy.text = why; t.WhyShown = why; }
            t.NeedWhy.EnableInClassList("hidden", why.Length == 0);
            t.Need.EnableInClassList("roster-need--met", flashing);
            t.Need.EnableInClassList("roster-need--none", !flashing && n.Kind == NeedKind.None && coming < 0);
            t.Need.EnableInClassList("roster-need--blocked", why.Length > 0);
            var label = t.NeedButton.Q<Label>();
            if (label.text != verb) label.text = verb;
            t.NeedButton.EnableInClassList("hidden", verb.Length == 0 || flashing);
            t.NeedButton.EnableInClassList("greyed", why.Length > 0);
            t.NeedsYou = verb.Length > 0 && why.Length == 0 && !flashing;
        }

        static void SetIcon(Tile t, string key, string cls)
        {
            bool image = !string.IsNullOrEmpty(cls);
            if (cls != t.ImageClass)
            {
                if (t.ImageClass != null) t.NeedImage.RemoveFromClassList(t.ImageClass);
                if (image) t.NeedImage.AddToClassList(cls);
                t.ImageClass = cls;
            }
            t.NeedImage.EnableInClassList("hidden", !image);
            t.NeedIcon.EnableInClassList("hidden", image);
            if (!image) t.NeedIcon.Set(key, key == "check" ? new Color(0.56f, 0.88f, 0.42f) : HudArt.Cream);
        }

        static bool Met(MatchState s, GameDefs d, HeroState h, HeroNeed n)
        {
            switch (n.Kind)
            {
                case NeedKind.Item: return h.Items.Contains(n.Subject);
                case NeedKind.Building:
                    for (int i = 0; i < s.Buildings.Count; i++) { var b = s.Buildings[i]; if (b.Owner == h.Owner && b.Def == n.Subject && b.Complete && b.Hp > 0) return true; }
                    return false;
                case NeedKind.Tier: return n.Subject >= 0 && ShopSystem.Locked(s, d, h.Owner, n.Subject) != ShopResult.NeedsTier;
                case NeedKind.Bond: return MoraleSystem.BondOnBoard(s, d, h);
                default: return false;
            }
        }

        CardInfo PathCard(int slot)
        {
            var m = runner != null ? runner.Match : null;
            if (m == null) return null;
            var h = Teams.At(m.State, runner.HumanPlayer, slot);
            if (h == null) return null;
            string sig = HeroPanel.SignatureText(m.State, m.Defs, h, out _);
            var p = Signatures.PathOf(m.State, m.Defs, h);
            bool locked = Signatures.Locked(m.State, m.Defs, h);
            return new CardInfo
            {
                Title = PathRowText(m.State, m.Defs, h), Icon = "buy",
                Hint = sig + (locked ? "\nLocked for the match." : CoreScreen.On(runner) ? "\nClick to open Play Style." : "\nClick to pick or change the build."),
            };
        }

        CardInfo NeedCard(Tile t)
        {
            var m = runner != null ? runner.Match : null;
            if (m != null && t.Open.Kind == NeedKind.None)
            {
                var idle = Teams.At(m.State, runner.HumanPlayer, System.Array.IndexOf(tiles, t));
                HeroNeeds.Coming(m.State, m.Defs, idle, out int coming);
                return coming >= 0 ? GameCards.ForItem(m.State, m.Defs, runner.HumanPlayer, coming) : TownPlanLines.QuestCard(m.State, m.Defs, idle); // loop-town
            }
            if (m == null || t.Open.Kind == NeedKind.None) return null;
            var c = GameCards.ForNeed(m.State, m.Defs, runner.HumanPlayer, t.Open);
            var h = Teams.At(m.State, runner.HumanPlayer, System.Array.IndexOf(tiles, t));
            if (c != null && h != null) c.WantedBy.Insert(0, m.Defs.heroes[h.Def].name + " needs this");
            return c;
        }

        /// <summary>The need button: build (placement), craft (queue), raise the hall, or open the board.</summary>
        public void Answer(int slot)
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || slot < 0 || slot >= tiles.Length) return;
            if (placement == null) placement = Object.FindAnyObjectByType<PlacementController>();
            if (placement == null || placement.InputBlocked) return;
            var s = m.State; var d = m.Defs;
            int player = runner.HumanPlayer;
            var h = Teams.At(s, player, slot);
            var n = HeroNeeds.Of(s, d, h);
            string why = HeroNeeds.Blocked(s, d, player, n);
            switch (n.Kind)
            {
                case NeedKind.Building:
                {
                    var bd = d.buildings[n.Subject];
                    if (why.Length > 0) { ResourceWarning.Report("a " + bd.name, bd.costWood, 0, bd.costGold); return; }
                    var hudc = Object.FindAnyObjectByType<HudController>();
                    if (hudc != null && hudc.BuildBar != null) hudc.BuildBar.Reveal(n.Subject);
                    placement.Begin(n.Subject);
                    break;
                }
                case NeedKind.Item:
                {
                    int item = HeroNeeds.CraftStep(s, d, player, n.Subject);
                    if (item < 0) return;
                    var it = d.shop.items[item];
                    if (why.Length > 0 && StreamItems.On(d)) return; // the row says why
                    if (why.Length > 0) { ResourceWarning.Report("the " + it.Label, it.costWood, 0, it.costGold); return; }
                    runner.Enqueue(new QueueCraft { Player = player, Item = item });
                    break;
                }
                case NeedKind.Tier:
                {
                    var price = TownTech.TierPrice(d, TownTech.HallTier(s, player) + 1);
                    if (why.Length > 0) { ResourceWarning.Report("the hall upgrade", price.Wood, 0, price.Gold); return; }
                    runner.Enqueue(new BuyHallTier { Player = player });
                    break;
                }
                case NeedKind.Bond:
                    if (board == null) board = Object.FindAnyObjectByType<BoardPanel>();
                    if (board != null) board.SetOpen(true);
                    break;
            }
        }

        /// <summary>The short card beside a face: where it rides, what it does, what it has and what it wants.</summary>
        public CardInfo FaceCard(int slot)
        {
            var m = runner != null ? runner.Match : null;
            if (m == null) return null;
            var s = m.State; var d = m.Defs;
            var h = Teams.At(s, runner.HumanPlayer, slot);
            if (h == null || h.Def < 0 || h.Def >= d.heroes.Count) return null;
            var def = d.heroes[h.Def];
            var unit = HeroSystem.HeroUnit(s, h);
            var plan = TeamSystem.Of(s, h);
            var c = new CardInfo { Title = def.name, IconClass = HudArt.Portrait(d, h.Def) };
            if (Stream.On(s)) c.Effects.Add(HudArt.RoleWords(d, h.Def)); // the core screen's squares show no role
            c.Effects.Add(HeroNames.Lane(s.Map, h.Lane, plan != null && plan.Roams) + ", level " + h.Level);
            c.Effects.Add(Stream.On(s) ? HeroDoing.Line(s, d, h) : HeroPanel.Intent(h));
            if (unit != null) c.Effects.Add(unit.Hp + " of " + unit.MaxHp + " health");
            if (def.ability != null && plan != null)
                c.Effects.Add(def.ability.name + (unit == null ? "" : plan.AbilityCooldown <= 0 ? ": ready" : ": ready in " + HudArt.Seconds(plan.AbilityCooldown) + " s"));
            string coming = HeroNeeds.Coming(s, d, h, out _);
            c.Effects.Add(coming.Length > 0 ? coming : "Next item: " + (Stream.On(s) ? NextName(d, ShopSystem.NextWanted(s, d, h, false)) : NextItem(s, d, h, h.Purse / 1000) + " gold"));
            var t = slot < tiles.Length ? tiles[slot] : null;
            if (t != null && t.Asks) c.Needs.Add(Stream.On(s) ? "Choose your play style first" : "Asks which build to play");
            string wants = t != null && t.NeedKey > 0 ? HeroNeeds.Label(s, d, t.Open) : "";
            if (wants.Length > 0) c.Needs.Add(char.ToUpperInvariant(wants[0]) + wants.Substring(1) + (t.WhyShown.Length > 0 ? " (" + t.WhyShown + ")" : ""));
            c.Hint = "Click for the full card. " + GameKeys.Hero.Name + " goes to the next hero.";
            return c;
        }

        static string NextName(GameDefs d, int next) { return next < 0 || d.shop == null || next >= d.shop.items.Count ? "nothing wanted" : d.shop.items[next].Label; }

        static string NextItem(MatchState s, GameDefs d, HeroState h, int gold)
        {
            int next = ShopSystem.NextWanted(s, d, h, false);
            if (next < 0 || d.shop == null || next >= d.shop.items.Count) return "nothing wanted, " + gold;
            var it = d.shop.items[next];
            return it.name + ", " + gold + " / " + ShopSystem.PriceGold(d, ShopSystem.Of(s, h.Owner), next); // economy round: after any catch-up discount
        }

        void MakeTiles(Match m)
        {
            strip.Clear();
            boundTo = m;
            int n = m.State.TeamSize;
            tiles = new Tile[n];
            wants.Clear();
            for (int slot = 0; slot < n; slot++)
            {
                int pick = slot;
                var t = tiles[slot] = new Tile();
                t.Box = new Button(() => Select(pick)) { name = "roster-tile-" + slot, focusable = false, text = "" };
                t.Box.ClearClassList();
                t.Box.AddToClassList("roster-tile");
                t.Box.AddToClassList("ally");
                t.Order = HudArt.Text("", "roster-tile__order", t.Box);
                t.Portrait = new HeroPortrait(true);
                t.Box.Add(t.Portrait.Root);
                // Beside the face, one column: the name and the mark, the health bar (grit under it), what it does.
                var body = HudArt.Box("roster-tile__body", t.Box);
                body.pickingMode = PickingMode.Ignore;
                var top = HudArt.Box("roster-tile__top", body);
                top.pickingMode = PickingMode.Ignore;
                t.Name = HudArt.Text("", "roster-tile__hero", top, "roster-name-" + slot);
                t.Role = HudArt.Text("", "roster-tile__role", top, "roster-role-" + slot);
                t.Mark = HudArt.Text("!", "face-mark hidden", top, "face-mark-" + slot);

                var bar = new VisualElement { name = "roster-hp", pickingMode = PickingMode.Ignore };
                bar.AddToClassList("roster-tile__bar");
                t.Fill = new VisualElement { name = "roster-hp-fill", pickingMode = PickingMode.Ignore };
                t.Fill.AddToClassList("roster-tile__fill");
                bar.Add(t.Fill);
                t.Ticks = HudArt.Box("hp-ticks", bar);
                body.Add(bar);
                if (Stream.On(m.State)) body.Add(t.Name); // the core screen's squares: the name under the face and its health
                t.Doing = HudArt.Text("", "roster-doing", body, "roster-doing-" + slot);
                t.Said = HudArt.Text("", "roster-said hidden", body, "roster-said-" + slot);
                strip.Add(t.Box);
                var heroCard = t.Card = HudArt.Box("roster-card hidden", wants, "roster-card-" + slot);

                // Hero paths round: the path row between the tile and its need.
                t.PathRow = new Button(() => OpenPick(pick)) { name = "roster-path-" + slot, focusable = false };
                t.PathRow.ClearClassList();
                t.PathRow.AddToClassList("roster-path");
                t.PathRow.AddToClassList("hidden");
                t.PathText = HudArt.Text("", "roster-path__text", t.PathRow, "roster-path-text-" + slot);
                var pips = HudArt.Box("roster-path__pips", t.PathRow);
                t.Pips = new VisualElement[6];
                for (int i = 0; i < 6; i++) t.Pips[i] = HudArt.Box("roster-pip" + (i == 2 || i == 5 ? " roster-pip--stage" : ""), pips, "roster-pip-" + slot + "-" + i);
                heroCard.Add(t.PathRow);
                HoverCard.Attach(t.PathRow, () => PathCard(pick));

                t.Need = HudArt.Box("roster-need", heroCard, "roster-need-" + slot);
                t.Need.pickingMode = PickingMode.Position;
                t.NeedIcon = new DrawnIcon("building");
                t.NeedIcon.AddToClassList("roster-need__icon");
                t.Need.Add(t.NeedIcon);
                t.NeedImage = HudArt.Icon(null, "roster-need__image hidden");
                t.Need.Add(t.NeedImage);
                t.NeedText = HudArt.Text("", "roster-need__text", t.Need, "roster-need-text-" + slot);
                t.NeedWhy = HudArt.Text("", "roster-need__why hidden", t.Need, "roster-need-why-" + slot);
                t.NeedButton = new Button(() => Answer(pick)) { name = "roster-need-do-" + slot, focusable = false };
                t.NeedButton.ClearClassList();
                t.NeedButton.AddToClassList("bar-trade__button");
                t.NeedButton.AddToClassList("roster-need__button");
                HudArt.Text("", "bar-trade__text", t.NeedButton);
                t.Need.Add(t.NeedButton);
                if (Stream.On(m.State)) t.NeedWhy.BringToFront(); // the core game: a line of its own under the row
                var tile = t;
                HoverCard.Attach(t.Need, () => NeedCard(tile));
                HoverCard.Attach(t.Box, () => FaceCard(pick));
            }
        }

        void Select(int slot)
        {
            if (panel == null) panel = Object.FindAnyObjectByType<HeroPanel>();
            if (panel == null) return;
            bool again = panel.Slot == slot;
            panel.Select(slot);
            if (hud != null && hud.State != null) hud.State.SetHero(!again || !hud.State.HeroOpen);
        }
    }

    /// <summary>Health bar ticks: a light tick every 100 hp, a heavy one every 500 (HUD v2 map language).</summary>
    public static class HealthTicks
    {
        public static void Draw(VisualElement layer, int maxHp)
        {
            layer.Clear();
            if (maxHp <= 0) return;
            for (int hp = 100; hp < maxHp; hp += 100)
            {
                var tick = new VisualElement { pickingMode = PickingMode.Ignore };
                tick.AddToClassList(hp % 500 == 0 ? "hp-tick--heavy" : "hp-tick");
                tick.style.left = Length.Percent(100f * hp / maxHp);
                layer.Add(tick);
            }
        }
    }
}
