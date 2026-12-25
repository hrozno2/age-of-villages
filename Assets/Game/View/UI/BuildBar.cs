using System.Collections.Generic;
using System.Linq;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The build bar along the bottom of the HUD (Hud.uxml "build-bar"): a row of category tabs (Town, Economy,
    /// Military, Defence, from each building's defs category; F1-F4 or a click) over the open tab's buildings, each a
    /// card with its picture, its price and its hotkey, 1-9 in order within the tab; the name too while the tab has few
    /// cards, and everything else in its hover card. The core game has three tabs by what a building is for (defs.json
    /// stream.about), in the order the buildings open. What has not opened yet is not shown: a grey line at the end of the
    /// tab says when more comes, and a card that has just come wears "New" until it is looked at. A click or the
    /// hotkey starts placing that building, or puts it away when it is in hand already; one the town cannot afford
    /// only flashes. Nothing while input is blocked (paused, or after the match).
    /// </summary>
    public sealed class BuildBar
    {
        readonly VisualElement bar, tabRow, buttonRow;
        readonly PlacementController placement;
        readonly GameDefs defs;
        readonly List<Button> tabs = new List<Button>();
        readonly List<Button> buttons = new List<Button>();
        readonly List<int> buttonDefs = new List<int>(), buttonTab = new List<int>(), buttonSlot = new List<int>();
        readonly List<Label> woodCosts = new List<Label>(), goldCosts = new List<Label>();
        int tab = -1, shownPlacingDef = -2;
        // Hidden until the building opens.
        readonly List<bool> buttonLocked = new List<bool>();
        int shownTick = -1;
        Label more; // the core game: when the next buildings of the open tab come
        bool wallClosed, hasWall;
        bool updated; // HUD theme round: true after the first Update, so the start of a match pulses nothing
        // The core screen: flat drawn glyphs in small squares instead of the buildings' photographs.
        readonly bool glyphs;

        public BuildBar(VisualElement bar, GameDefs d, PlacementController placement, MatchState s = null)
        {
            this.bar = bar;
            this.placement = placement;
            defs = d;
            glyphs = s != null && Stream.On(s);
            bar.EnableInClassList("build-bar--glyphs", glyphs);
            bar.Clear();
            tabRow = new VisualElement { name = "build-tabs" };
            tabRow.AddToClassList("build-tabs");
            buttonRow = new VisualElement { name = "build-buttons" };
            buttonRow.AddToClassList("build-buttons");
            bar.Add(tabRow);
            bar.Add(buttonRow);
            // Hero-first round: a click on a button the town cannot afford names what is missing over the resource bar.
            buttonRow.RegisterCallback<PointerDownEvent>(e =>
            {
                for (int i = 0; i < buttons.Count; i++)
                    if (!buttons[i].enabledSelf && buttons[i].worldBound.Contains(e.position)) { Refuse(i); Flash(buttons[i]); }
            }, TrickleDown.TrickleDown);
            // The hover card for every entry, disabled ones included (a disabled button gets no pointer events itself).
            buttonRow.RegisterCallback<PointerMoveEvent>(e =>
            {
                for (int i = 0; i < buttons.Count; i++)
                {
                    if (buttons[i].resolvedStyle.display == DisplayStyle.None || !buttons[i].worldBound.Contains(e.position)) continue;
                    buttons[i].RemoveFromClassList("build-button--new");
                    if (glyphs && placement != null && placement.Active && placement.Def == buttonDefs[i]) { if (hovered >= 0) { hovered = -1; HoverCard.Hide(); } return; } // chosen: the words for placing it stand there
                    if (hovered != i || !HoverCard.Open) { hovered = i; int k = i; HoverCard.Show(buttons[i], () => Card(k)); }
                    return;
                }
                // The Town Wall buttons too: a greyed one says why (its tooltip shows only in the editor).
                for (int i = 0; i < fortButtons.Count; i++)
                {
                    if (fortButtons[i].resolvedStyle.display == DisplayStyle.None || !fortButtons[i].worldBound.Contains(e.position)) continue;
                    if (hovered != FortHover + i || !HoverCard.Open) { hovered = FortHover + i; int k = i; HoverCard.Show(fortButtons[i], () => FortCard(k)); }
                    return;
                }
                if (hovered >= 0) { hovered = -1; HoverCard.Hide(); }
            }, TrickleDown.TrickleDown);
            // Only its own card: the leave comes after the pointer is already over the next thing (the team calls), whose
            // card must stay.
            buttonRow.RegisterCallback<PointerLeaveEvent>(_ => { hovered = -1; if (HoverCard.IsFor(buttonRow)) HoverCard.Hide(); });

            IReadOnlyList<string> categories = glyphs ? CoreTabs : DefIndex.Categories;
            // Support round: the Support tab (the last category) only where support buildings work (Badlands).
            bool supportTab = glyphs || s == null || s.Map.Layout == MapLayout.Badlands;
            int shownTabs = supportTab ? categories.Count : categories.Count - 1;
            for (int t = 0; t < shownTabs; t++)
            {
                int index = t;
                var b = new Button(() => SelectTab(index)) { name = "build-tab-" + (glyphs ? CoreTabIds[t] : categories[t].ToLowerInvariant()), focusable = false };
                b.ClearClassList();
                b.AddToClassList("build-tab");
                var text = new Label(categories[t]) { pickingMode = PickingMode.Ignore };
                text.AddToClassList("build-tab__name");
                var key = new Label("F" + (t + 1)) { pickingMode = PickingMode.Ignore };
                key.AddToClassList("build-tab__key");
                if (t >= 4) key.AddToClassList("hidden"); // F5 is quick save: the fifth tab has no key
                b.Add(HudArt.Icon(HudArt.Category(categories[t]), "build-tab__icon"));
                b.Add(text); b.Add(key);
                tabRow.Add(b);
                tabs.Add(b);
            }

            int me = placement != null && placement.Runner != null ? placement.Runner.HumanPlayer : 0;
            BuildingPictures.Begin(me, FactionLook.Of(s, me));
            var perTab = new int[categories.Count];
            IEnumerable<int> defOrder = Enumerable.Range(0, d.buildings.Count);
            if (glyphs) defOrder = defOrder.OrderBy(i => BuildBoard.MomentOf(d, i)).ThenBy(i => d.houseRules.stream.opens == null ? 0 : d.houseRules.stream.opens.start.IndexOf(d.buildings[i].id)); // what opens later stands behind
            foreach (int i in defOrder)
            {
                var bd = d.buildings[i];
                int t = glyphs ? CoreTab(d, bd.id) : IndexOf(categories, bd.category);
                if (bd.id == Sim.Placement.TownHallId || bd.laneTier > 0 || !string.IsNullOrEmpty(bd.upgradeOf) || bd.prebuilt || t < 0 || t >= shownTabs) continue;
                // Gathering: camps and the Depot only on a map with resource points, the old producers only without.
                if (s != null && (Gathering.Active(s, d) ? Gathering.Replaced(d, i) : Gathering.IsGatherBuilding(d, i))) continue;
                // Town-wall round: on Badlands the wall comes whole from the Town Wall buttons, not piece by piece.
                if (s != null && FortSystem.Active(s, d) && Walls.IsPieceDef(s, i)) continue;
                // Meeting House round: on Badlands the six support buildings are boons of the one Meeting House.
                if (s != null && SupportSystem.HouseOn(s, d) && SupportSystem.IsSupport(d, i)) continue;
                // Peoples round: the Freight Depot only for a Supply Line town, the Scrap-Sling's post only for a Ruckus town.
                if (s != null && !PeoplesSystem.Offered(s, d, placement != null && placement.Runner != null ? placement.Runner.HumanPlayer : 0, i)) continue;
                if (s != null && Outworks.Of(d, i) != null && !Outworks.On(s, d)) continue; // land round
                if (s != null && !Stream.Offered(s, d, i)) continue; // the core game's few (the build board's picks are asked in Update, per player)
                if (s != null && !FrontierSystem.Offered(s, d, i)) continue; // content wave: only where it does something
                AddButton(bd, i, t, perTab[t]++);
            }
            if (s != null && FortSystem.Active(s, d)) AddFortButtons(d, glyphs ? 2 : IndexOf(categories, "Defence"));
            if (glyphs)
            {
                more = new Label("") { name = "build-more" };
                more.AddToClassList("build-more");
                buttonRow.Add(more);
            }
            SelectTab(0);
        }

        // The core game's tabs say what a building is for (defs.json stream.about has the ids).
        static readonly string[] CoreTabs = { "Makes", "Helps others", "Defends" }, CoreTabIds = { "makes", "helps", "defends" };

        static int CoreTab(GameDefs d, string id)
        {
            var about = BuildBoard.About(d, id);
            return about == null ? -1 : System.Array.IndexOf(CoreTabIds, about.tab);
        }

        /// <summary>The bar's upper edge on the panel.</summary>
        public float Top { get { return bar.worldBound.yMin; } }

        /// <summary>The open tab: its place in the row.</summary>
        public int Tab { get { return tab; } }

        /// <summary>The buttons, in the order they stand in, whether their tab is open or not.</summary>
        public IReadOnlyList<Button> Buttons { get { return buttons; } }

        /// <summary>The building def each of <see cref="Buttons"/> places.</summary>
        public IReadOnlyList<int> ButtonDefs { get { return buttonDefs; } }

        /// <summary>The building defs on the open tab, in hotkey order (1 first).</summary>
        public List<int> OpenDefs()
        {
            var list = new List<int>();
            for (int i = 0; i < buttons.Count; i++) if (buttonTab[i] == tab) list.Add(buttonDefs[i]);
            return list;
        }

        /// <summary>Shows this tab. The card of a selected building stands over the bar, so it gives way.</summary>
        public void SelectTab(int index)
        {
            if (index < 0 || index >= tabs.Count) return;
            if (placement != null && placement.SelectedBuildingId != 0) placement.Select(0);
            if (index == tab) return;
            tab = index;
            for (int t = 0; t < tabs.Count; t++) tabs[t].EnableInClassList("current", t == tab);
            ShowTab();
        }

        // Which cards the open tab shows: its own, without those the hall's tier still keeps back. Past ten the names go
        // (the hover says them) and past twelve the cards get narrower, so one row always holds them.
        void ShowTab()
        {
            int count = 0;
            for (int i = 0; i < buttons.Count; i++)
            {
                bool on = buttonTab[i] == tab && !buttonLocked[i];
                buttons[i].EnableInClassList("hidden", !on);
                if (!on) continue;
                buttonSlot[i] = count++; // the number keys follow what shows, without gaps
                buttons[i].Q<Label>(className: "build-button__key").text = count <= 9 ? count.ToString() : "";
            }
            // Fortify works on a selected camp, whose own card has it: here it would only ever be refused.
            for (int i = 0; i < fortButtons.Count; i++)
            {
                bool on = fortTab == tab && fortButtons[i].name != FortifyButton && !(glyphs && FortClosed(i));
                fortButtons[i].EnableInClassList("hidden", !on);
                if (on) count++;
            }
            buttonRow.EnableInClassList("build-buttons--dense", count > 10);
            buttonRow.EnableInClassList("build-buttons--packed", count > 12);
            if (more != null) more.text = MoreText();
        }

        static readonly string[] MoreWords = { "", "More when your first five buildings stand", "More when the gates open", "More at Town Hall 2", "More at Town Hall 3" };

        // When the next buildings of the open tab come; "" when there are none.
        string MoreText()
        {
            var m = placement != null && placement.Runner != null ? placement.Runner.Match : null;
            if (m == null) return "";
            int me = placement.Runner.HumanPlayer;
            var next = tab == fortTab && FortClosed(0) ? Moment.Town : Moment.Boomtown + 1;
            for (int i = 0; i < buttons.Count; i++)
                if (buttonTab[i] == tab && buttonLocked[i] && Stream.PeopleHas(m.State, m.Defs, buttonDefs[i], me) && BuildBoard.Chosen(m.State, m.Defs, me, m.Defs.buildings[buttonDefs[i]].id) && !Stream.AtCap(m.State, m.Defs, me, buttonDefs[i]))
                    next = (Moment)Mathf.Min((int)next, (int)BuildBoard.MomentFor(m.State, m.Defs, me, buttonDefs[i]));
            return next > Moment.Boomtown ? "" : MoreWords[(int)next];
        }

        // The core game: no wall before its hall tier, and nothing to repair before there is one.
        bool FortClosed(int i)
        {
            var m = placement != null && placement.Runner != null ? placement.Runner.Match : null;
            return m != null && fortButtons.Count > i && FortSystem.WallLevel(m.State, Human(m)) == 0
                && (fortButtons[i].name == RepairButton || TownTech.HallTier(m.State, Human(m)) < m.Defs.fort.wallLevels[0].hallTier);
        }

        // ---- Town-wall round: the Town Wall, its repair, hauler escorts and fortifying the selected camp ----

        readonly List<Button> fortButtons = new List<Button>();
        readonly List<Label> fortTitles = new List<Label>(), fortDescs = new List<Label>(), fortWood = new List<Label>(), fortGold = new List<Label>();
        readonly List<string> fortReasons = new List<string>();
        readonly List<TechPrice> fortPrices = new List<TechPrice>();
        const int FortHover = 1000;

        /// <summary>Why the Town Wall button i cannot be used now ("" when it can), as its hover card says.</summary>
        public string FortReason(int i) { return i >= 0 && i < fortReasons.Count ? fortReasons[i] : ""; }

        CardInfo FortCard(int i)
        {
            var info = new CardInfo { Title = fortTitles[i].text, Hint = fortDescs[i].text, Icon = "boon" };
            info.Wood = fortPrices[i].Wood; info.Gold = fortPrices[i].Gold;
            info.Blocked = fortReasons[i];
            return info;
        }
        int fortTab = -1, fortLevel = 1;
        readonly ActionContext fortContext = new ActionContext();
        public const string WallButton = "build-townwall", RepairButton = "build-repairwall", EscortButton = "build-escorts", FortifyButton = "build-fortify";

        void AddFortButtons(GameDefs d, int tabIndex)
        {
            fortTab = tabIndex;
            AddFortButton(WallButton, () => Send(m => FortSystem.WallLevel(m.State, Human(m)) == 0 ? (Command)new BuyTownWall() : new UpgradeTownWall()));
            AddFortButton(RepairButton, () => Send(m => new RepairTownWall()));
            if (glyphs) return; // the core game has no escorts and no fortified camps
            AddFortButton(EscortButton, () => Send(m => new SetHaulerEscort { On = !FortSystem.Side(m.State, Human(m)).Escorts }));
            AddFortButton(FortifyButton, () => Send(m => new FortifyBuilding { BuildingId = placement.SelectedBuildingId }));
        }

        static string FortIcon(string name) { return name == WallButton ? "wall" : name == RepairButton ? "repair" : name == EscortButton ? "escort" : "fortify"; }

        void AddFortButton(string name, System.Action click)
        {
            var button = new Button(() => { if (placement != null && !placement.InputBlocked) click(); }) { name = name, focusable = false };
            button.ClearClassList();
            button.AddToClassList("build-button");
            button.Add(new DrawnIcon(FortIcon(name)) { name = name + "-icon" });
            var title = new Label("");
            title.AddToClassList("build-button__name");
            var cost = new VisualElement();
            cost.AddToClassList("build-button__cost");
            var wood = CostLabel(cost, 0, "cost--wood");
            var gold = CostLabel(cost, 0, "cost--gold");
            var desc = new Label("");
            desc.AddToClassList("build-button__desc");
            button.Add(title); button.Add(cost); button.Add(desc);
            buttonRow.Add(button);
            fortButtons.Add(button); fortTitles.Add(title); fortDescs.Add(desc); fortWood.Add(wood); fortGold.Add(gold);
            fortReasons.Add(""); fortPrices.Add(new TechPrice());
        }

        int Human(Match m) { return placement != null && placement.Runner != null ? placement.Runner.HumanPlayer : 0; }

        void Send(System.Func<Match, Command> make)
        {
            var runner = placement != null ? placement.Runner : null;
            var m = runner != null ? runner.Match : null;
            if (m == null) return;
            var c = make(m);
            c.Player = runner.HumanPlayer;
            runner.Enqueue(c);
        }

        // The four buttons' text, cost and whether they can be used now.
        void UpdateFort()
        {
            if (fortButtons.Count == 0) return;
            var runner = placement != null ? placement.Runner : null;
            var m = runner != null ? runner.Match : null;
            if (m == null) return;
            var s = m.State; var d = m.Defs; int p = runner.HumanPlayer;
            var f = FortSystem.Side(s, p);
            if (f == null) return;
            int max = FortSystem.MaxLevel(d);
            // The Town Wall: buy, then each level; while a level is building it shows the time left.
            fortContext.S = s; fortContext.D = d; fortContext.Player = p; fortContext.Runner = runner; fortContext.Placement = placement;
            fortLevel = f.Level + 1;
            // The words are built only when what they say changes (this runs every frame).
            long k0 = f.Level == 0 ? 0 : f.Pending != 0 ? 1000000L + f.Pending * 100000L + f.JobTicks / 10 : f.NextTier != 0 ? 4000000L + f.NextRaise * 1000L + f.NextRing.Count : f.Level >= max ? 2000000L + f.Level : 3000000L + f.Level;
            string t0 = null, d0 = null;
            if (k0 != fortTextKey[0])
            {
                if (f.Level == 0) { t0 = "Town Wall: " + d.fort.wallLevels[0].name; d0 = d.fort.wallLevels[0].text; }
                else if (f.Pending != 0) { t0 = "Building " + d.fort.wallLevels[f.Pending - 1].name; d0 = (f.JobTicks / 10) + " s left"; }
                else if (f.NextTier != 0) { t0 = "Wall moving out"; d0 = f.NextRaise + " of " + f.NextRing.Count + " sections up at the new edge"; } // land round
                else if (f.Level >= max) { t0 = d.fort.wallLevels[f.Level - 1].name; d0 = "The Town Wall is at its best"; }
                else { t0 = "Upgrade: " + d.fort.wallLevels[f.Level].name; d0 = d.fort.wallLevels[f.Level].text; }
                fortTextKey[0] = k0;
            }
            if (f.Level == 0) SetFort(0, t0, d0, FortSystem.LevelPrice(d, 1), FortSystem.CheckBuy(s, d, p));
            else if (f.Pending != 0 || f.NextTier != 0) SetFort(0, t0, d0, new TechPrice(), FortResult.Busy);
            else if (f.Level >= max) SetFort(0, t0, d0, new TechPrice(), FortResult.MaxLevel);
            else SetFort(0, t0, d0, FortSystem.LevelPrice(d, f.Level + 1), FortSystem.CheckUpgrade(s, d, p));
            bool rising = f.Level > 0 && f.Raise < f.Ring.Count;
            long k1 = rising ? 1 + f.Raise * 100000L + f.Ring.Count : 0;
            string up = null;
            if (k1 != fortTextKey[1]) { up = rising ? "Rising: " + f.Raise + " of " + f.Ring.Count + " sections" : "Heal and rebuild every section"; fortTextKey[1] = k1; }
            SetFort(1, k1 != fortShownKey1 ? "Repair wall" : null, up, FortSystem.RepairPrice(s, d, p), FortSystem.CheckRepair(s, d, p));
            fortShownKey1 = k1;
            if (glyphs) return; // no escorts and no fortified camps in the core game
            long k2 = f.Escorts ? 1 : 0;
            string t2 = null, d2 = null;
            if (k2 != fortTextKey[2]) { t2 = f.Escorts ? "Escorts: on" : "Escorts: off"; d2 = "A deputy rides with haulers, " + d.fort.escortGoldPerMinute + " gold/min"; fortTextKey[2] = k2; }
            SetFort(2, t2, d2, new TechPrice(), f.Escorts ? FortResult.Ok : FortSystem.CheckEscort(s, d, p, true));
            int sel = placement.SelectedBuildingId;
            var r = FortSystem.CheckFortify(s, d, p, sel);
            long k3 = r == FortResult.Ok || r == FortResult.CannotAfford ? 1 : 0;
            string t3 = null, d3 = null;
            if (k3 != fortTextKey[3]) { t3 = "Fortify camp"; d3 = k3 == 1 ? "More health and a guard post" : "Select a camp or Depot first"; fortTextKey[3] = k3; }
            SetFort(3, t3, d3, new TechPrice { Wood = d.fort.fortifyCostWood, Gold = d.fort.fortifyCostGold }, r);
        }

        // What each fort card's words were built from (-1: never), the prices and results they show.
        readonly long[] fortTextKey = { -1, -1, -1, -1 };
        long fortShownKey1 = -1;
        readonly int[] fortShownWood = { -1, -1, -1, -1 }, fortShownGold = { -1, -1, -1, -1 };
        readonly FortResult[] fortShownResult = new FortResult[4];
        readonly bool[] fortShownAny = new bool[4];
        readonly long[] fortShownWhy = new long[4];

        // title and desc are null when unchanged since the last call.
        void SetFort(int i, string title, string desc, TechPrice price, FortResult r)
        {
            bool textChanged = title != null || desc != null;
            if (title != null && fortTitles[i].text != title) fortTitles[i].text = title;
            if (desc != null && fortDescs[i].text != desc) fortDescs[i].text = desc;
            if (price.Wood != fortShownWood[i]) { fortWood[i].text = price.Wood.ToString(); fortShownWood[i] = price.Wood; }
            if (price.Gold != fortShownGold[i]) { fortGold[i].text = price.Gold.ToString(); fortShownGold[i] = price.Gold; }
            fortWood[i].parent.EnableInClassList("hidden", price.Wood <= 0);
            fortGold[i].parent.EnableInClassList("hidden", price.Gold <= 0);
            bool on = r == FortResult.Ok;
            if (fortButtons[i].enabledSelf != on) fortButtons[i].SetEnabled(on);
            fortPrices[i] = price;
            // The reason in words (it was the result's name, "CannotAfford"), worked out again only when its inputs change.
            var pl = fortContext.S.Players[fortContext.Player];
            long whyKey = ((long)price.Wood * 1000003L + price.Gold) * 31 + fortLevel;
            if (r == FortResult.CannotAfford) whyKey = whyKey * 1000003L + (pl.Wood / 1000) * 7919L + pl.Gold / 1000;
            if (fortShownAny[i] && !textChanged && r == fortShownResult[i] && whyKey == fortShownWhy[i]) return;
            fortShownAny[i] = true; fortShownResult[i] = r; fortShownWhy[i] = whyKey;
            string why = on ? "" : FortActions.Reason(fortContext, r, price, fortLevel);
            fortReasons[i] = why;
            fortButtons[i].tooltip = on ? fortDescs[i].text : why;
        }

        /// <summary>wiring: opens the tab with this building's button and flashes the button; false when it has none.</summary>
        public bool Reveal(int defIndex)
        {
            int i = buttonDefs.IndexOf(defIndex);
            if (i < 0) return false;
            SelectTab(buttonTab[i]);
            if (buttonLocked[i]) buttons[i].RemoveFromClassList("hidden"); // asked for by name: shown, with what it needs in its hover
            buttons[i].AddToClassList("build-button--asked");
            var b = buttons[i];
            b.schedule.Execute(() => b.RemoveFromClassList("build-button--asked")).StartingIn(3000);
            return true;
        }

        readonly List<int> shownWood = new List<int>(), shownGold = new List<int>(); // the price on each button now
        MatchRunner cardRunner;
        int hovered = -1;

        CardInfo Card(int i)
        {
            if (cardRunner == null) cardRunner = Object.FindAnyObjectByType<MatchRunner>();
            var m = cardRunner != null ? cardRunner.Match : null;
            return m != null ? GameCards.ForBuilding(m.State, m.Defs, cardRunner.HumanPlayer, buttonDefs[i]) : null;
        }

        void AddButton(BuildingDef bd, int defIndex, int tabIndex, int slot)
        {
            var button = new Button(() => OnBuildClicked(defIndex)) { name = "build-" + bd.id, focusable = false };
            button.ClearClassList();
            button.AddToClassList("build-button");
            button.Add(new DrawnIcon(BuildingIcons.Key(defs, defIndex)));
            if (!glyphs) BuildingPictures.Ask(LandView.Look(defs, bd.id), button);

            var key = new Label(slot < 9 ? ((char)('1' + slot)).ToString() : "");
            key.AddToClassList("build-button__key");
            var title = new Label(bd.name);
            title.AddToClassList("build-button__name");

            var cost = new VisualElement();
            cost.AddToClassList("build-button__cost");
            var wood = CostLabel(cost, bd.costWood, "cost--wood");
            var gold = CostLabel(bd.costGold > 0 ? cost : null, bd.costGold, "cost--gold");

            var desc = new Label(Description(bd.id));
            desc.AddToClassList("build-button__desc");

            button.Add(title); button.Add(cost); button.Add(desc); button.Add(key);
            var fresh = new Label("New") { pickingMode = PickingMode.Ignore };
            fresh.AddToClassList("build-button__new");
            button.Add(fresh);
            buttonRow.Add(button);
            buttonLocked.Add(false);
            buttons.Add(button); buttonDefs.Add(defIndex); buttonTab.Add(tabIndex); buttonSlot.Add(slot);
            woodCosts.Add(wood); goldCosts.Add(gold);
            shownWood.Add(-1); shownGold.Add(-1);
        }

        // A coin of the resource's colour and the amount; added to row unless row is null.
        static Label CostLabel(VisualElement row, int amount, string kind)
        {
            var item = new VisualElement();
            item.AddToClassList("cost");
            item.AddToClassList(kind);
            var coin = new VisualElement();
            coin.AddToClassList("cost__coin");
            var label = new Label(amount.ToString());
            label.AddToClassList("cost__amount");
            item.Add(coin); item.Add(label);
            if (row != null) row.Add(item);
            return label;
        }

        void OnBuildClicked(int defIndex)
        {
            if (placement == null || placement.InputBlocked) return;
            placement.Press(defIndex);
            if (glyphs) HoverCard.Hide();
        }

        /// <summary>F1-F4 open a tab; 1-9 act as a click on the open tab's buttons. Not while typing into a text field.</summary>
        public void ReadHotkeys()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || placement == null || placement.InputBlocked) return;
            var focused = bar.panel != null ? bar.panel.focusController.focusedElement : null;
            if (focused is TextField) return;
            // F1-F4 only: F5 and F9 are quick save and quick load.
            for (int t = 0; t < tabs.Count && t < 4; t++)
                if (keyboard[Key.F1 + t].wasPressedThisFrame) SelectTab(t);
            if (BuildBoardHud.Open || placement.SelectedBuildingId != 0) return; // the digits choose the board's cards; under a building's card nobody sees the bar
            for (int i = 0; i < buttons.Count; i++)
            {
                if (buttonTab[i] != tab || buttonSlot[i] >= 9 || buttonLocked[i]) continue;
                if (!keyboard[Key.Digit1 + buttonSlot[i]].wasPressedThisFrame) continue;
                if (!buttons[i].enabledSelf) { Refuse(i); Flash(buttons[i]); continue; }
                OnBuildClicked(buttonDefs[i]);
            }
        }

        // What this building costs the player now: a further copy costs more in the core game.
        void Price(int def, out int wood, out int gold)
        {
            wood = defs.buildings[def].costWood; gold = defs.buildings[def].costGold;
            var m = placement != null && placement.Runner != null ? placement.Runner.Match : null;
            if (m != null && Stream.On(m.State)) Placement.Cost(m.State, defs, placement.Runner.HumanPlayer, def, out wood, out gold);
        }

        void Refuse(int i)
        {
            if (defs == null) return;
            var bd = defs.buildings[buttonDefs[i]];
            Price(buttonDefs[i], out int wood, out int gold);
            ResourceWarning.Report("a " + bd.name, wood, 0, gold);
        }

        // Briefly marks a button the player tried to use but cannot.
        static void Flash(VisualElement button)
        {
            button.AddToClassList("refused");
            button.schedule.Execute(() => button.RemoveFromClassList("refused")).ExecuteLater(250);
        }

        /// <summary>Greys out what the town cannot afford, marks the short cost, and highlights the one being placed.</summary>
        public void Update(PlayerState p, GameDefs d)
        {
            // The hall's tier decides which cards there are.
            var match = placement != null && placement.Runner != null ? placement.Runner.Match : null;
            int me = match != null ? placement.Runner.HumanPlayer : 0;
            int tier = match != null ? TownTech.HallTier(match.State, me) : 0;
            if (match != null && match.State.Tick != shownTick)
            {
                bool first = shownTick < 0, changed = first, wall = glyphs && FortClosed(0);
                shownTick = match.State.Tick;
                string opened = "";
                for (int i = 0; i < buttons.Count; i++)
                {
                    int def = buttonDefs[i];
                    // The core game: what is open now, without the one a town has only once and has already.
                    bool locked = glyphs ? !Stream.MayBuild(match.State, d, def, me) || StreamPlaces.AtCap(match.State, d, me, def) : d.buildings[def].hallTier > tier;
                    if (locked == buttonLocked[i]) continue;
                    changed = true;
                    buttonLocked[i] = locked;
                    if (locked || first || !glyphs) continue;
                    buttons[i].AddToClassList("build-button--new");
                    opened += (opened.Length > 0 ? ", " : "") + d.buildings[def].name;
                }
                if (wall != wallClosed) { if (!wall && !first) opened += (opened.Length > 0 ? ", " : "") + "Town Wall"; wallClosed = wall; changed = true; }
                bool walled = glyphs && FortSystem.WallLevel(match.State, me) > 0;
                if (walled != hasWall) { hasWall = walled; changed = true; }
                if (changed) ShowTab();
                if (opened.Length > 0) EventFeed.Post(NewsKind.Brass, shownTick + ":opened", "You can now build: " + opened);
            }
            for (int i = 0; i < buttons.Count; i++)
            {
                var bd = d.buildings[buttonDefs[i]];
                int needWood = bd.costWood, needGold = bd.costGold;
                if (match != null && Stream.On(match.State)) // the core game: the first soldier building is free
                {
                    Placement.Cost(match.State, d, placement.Runner.HumanPlayer, buttonDefs[i], out needWood, out needGold);
                    if (needWood != shownWood[i] || needGold != shownGold[i])
                    {
                        shownWood[i] = needWood; shownGold[i] = needGold;
                        bool free = needWood == 0 && needGold == 0;
                        woodCosts[i].text = !free ? needWood.ToString() : Stream.NextIsFree(match.State, d, me, buttonDefs[i]) ? "First one free" : "Free";
                        goldCosts[i].text = needGold.ToString();
                        goldCosts[i].parent.style.display = free ? DisplayStyle.None : StyleKeyword.Null;
                    }
                }
                bool affordable = match != null ? Purse.CanPay(match.State, d, me, needWood, needGold) : p.Wood >= needWood * 1000 && p.Gold >= needGold * 1000; // surplus pays by itself
                bool woodShort = !affordable && p.Wood < needWood * 1000, goldShort = !affordable && p.Gold < needGold * 1000;
                if (buttons[i].enabledSelf != affordable)
                {
                    buttons[i].SetEnabled(affordable);
                    // HUD theme round: a short pulse when the town can afford it again (not on the first frame).
                    if (affordable && updated) HudSkin.Pulse(buttons[i], "build-button--affordable", 700);
                }
                woodCosts[i].EnableInClassList("short", woodShort);
                goldCosts[i].EnableInClassList("short", goldShort);
            }
            updated = true;
            BuildingPictures.Step();
            UpdateFort();
            int placing = placement != null && placement.Active ? placement.Def : -1;
            if (placing == shownPlacingDef) return;
            for (int i = 0; i < buttons.Count; i++) buttons[i].EnableInClassList("selected", buttonDefs[i] == placing);
            shownPlacingDef = placing;
        }

        static string Description(string id)
        {
            switch (id)
            {
                case "house": return "Houses more people";
                case "farm": return "Food; only on fertile soil";
                case "windmill": return "Boosts the farm or field it stands on";
                case "sawmill": return "Wood; likes forest nearby";
                case "goldmine": return "Gold; only on a gold vein";
                case "saloon": return "Houses nearby grow faster";
                case "generator": return "Powers nearby, burns wood";
                case "smithy": return "Boosts adjacent military";
                case "sheriff": return "Trains Deputies";
                case "range": return "Trains Gunslingers";
                case "stable": return "Trains Riders";
                case "teslaworkshop": return "Trains Sparkers; needs a Generator";
                case "watchtower": return "Shoots enemy units; few per town";
                case "outpost": return "Holds a site outside the town: warns, shoots and has places round it";
                case "market": return "Trades wood or food for gold";
                case "wall": return "Blocks both sides; drag a line";
                case "gate": return "Stands open to your side, shut to theirs";
                case "meetinghouse": return "One hall: pick a boon per level, up to 3";
                // peoples round
                case "freightdepot": return "Roads supply training and hero buildings";
                case "scrappost": return "Scrap-Sling: thrown ready-built by a camp";
                // content wave
                case "switchhouse": return "By the rails: send the next freight down a trail";
                case "croupierspost": return "Strike one event from the Wheel";
                case "lightningrod": return "By a trail tower: takes the lightning, charges a wave";
                case "brazier": return "By a trail tower: no cold near it";
                // land round: round an Outpost
                case "storehouse": return "By an Outpost: loads are handed in here, no long walk home";
                case "bunkhouse": return "By an Outpost: four more people work at the nearest camp there";
                case "sawpit": return "By an Outpost: 25% more out of this site's wood";
                case "stampmill": return "By an Outpost: 25% more out of this site's gold";
                case "ranch": return "By an Outpost: food that never runs out";
                case "picket": return "By an Outpost: shoots raiders";
                case "relaystation": return "By an Outpost: heroes riding between town and here keep their horse";
                case "deepshaft": return "By an Outpost: a spent vein gives half again";
                // wells
                case "bathhouse": return "Heroes wash up: health and mana at once";
                case "apothecary": return "Hands each hero a bottle for when they are nearly down";
                case "clocktower": return "Heroes passing have their ability ready again";
                case "livery": return "A fresh horse: faster until the hero is hit";
                case "powderhouse": return "Fresh powder: heroes hit harder for a while";
                case "waterwagon": return "By a trail tower: a drink for a hurt hero";
                case "ammocrate": return "By a trail tower: heroes hit harder for a while";
                case "hitchingpost": return "By a trail tower: a spare horse to ride on";
                case "ledgerhouse": return "Opens the book of Bargains"; // Hag Covens
                // support round
                case "docsoffice": return "Healer: faster respawn, field healing";
                case "chapel": return "Healer: more mana, refilled in town";
                case "trainingyard": return "Aggressive: xp for lagging heroes";
                case "stagecoach": return "Aggressive: heroes gallop to the trail";
                case "telegraph": return "Jungle: team calls, boss timer";
                case "bank": return "Jungle: hero purses grow, camp gold";
                default: return "";
            }
        }

        static int IndexOf(IReadOnlyList<string> list, string value)
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i] == value) return i;
            return -1;
        }
    }
}
