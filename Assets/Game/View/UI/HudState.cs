using System;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>What fills the bottom-right selection slot.</summary>
    public enum HudSelection { Hero, Building }

    /// <summary>
    /// The HUD's modes (v2): builder panels collapsed (`), the Hero Shop open (G, or selecting the shop), the
    /// scoreboard held (Tab) and what the selection slot shows. Each mode is a class ("hud--shop", "hud--scoreboard",
    /// "hud--town") on the regions HudLayout.uss shows, hides or moves by it, so no part moves another part's
    /// elements; only the rare "hud--collapsed" is on #hud itself (see <see cref="Mark"/>), and a selected building has
    /// no class (see ShowBuilding). Match screen redesign: a hero's full card (a click on its face) and
    /// the town drawer are modes too ("hud--hero", "hud--town"); <see cref="MatchScreen"/> keeps one panel
    /// open at a time. Owned and updated by <see cref="HudController"/>.
    /// </summary>
    public sealed class HudState
    {
        VisualElement hud, bar, slot, dock, board, card; // the last five: what a selected building moves
        bool collapsed, shop, scoreboard, hero, town;
        HudSelection selection;
        bool applied;

        /// <summary>Raised after any mode changes.</summary>
        public event Action Changed;

        public bool BuilderCollapsed { get { return collapsed; } }
        public bool ShopOpen { get { return shop; } }
        public bool ScoreboardHeld { get { return scoreboard; } }
        public HudSelection Selection { get { return selection; } }

        /// <summary>The selected hero's full card, the town drawer: closed until asked for.</summary>
        public bool HeroOpen { get { return hero; } }
        public bool TownOpen { get { return town; } }

        public void SetHero(bool on) { if (hero != on) { hero = on; Apply(); } }
        public void SetTown(bool on) { if (town != on) { town = on; Apply(); } }

        /// <summary>For tests and scripts: holds the scoreboard open (as Tab does) until set false.</summary>
        public bool ForceScoreboard { get; set; }

        public void Bind(VisualElement root)
        {
            hud = root.Q("hud") ?? root;
            bar = hud.Q("build-bar"); slot = hud.Q("building-slot"); dock = hud.Q("build-dock");
            board = hud.Q("army-column"); card = hud.Q("selection-slot");
            applied = false;
            hero = town = false;
            var toggle = root.Q<Button>("builder-toggle");
            if (toggle != null)
            {
                toggle.clicked -= ToggleCollapsed;
                toggle.clicked += ToggleCollapsed;
            }
        }

        /// <summary>Collapses or restores the builder panels (the ` key).</summary>
        public void SetCollapsed(bool on)
        {
            if (collapsed == on) return;
            collapsed = on;
            Apply();
        }

        void ToggleCollapsed() { SetCollapsed(!collapsed); }

        /// <summary>Reads the keys and the selection, then puts the classes on #hud.</summary>
        public void Update(MatchRunner runner, PlacementController placement)
        {
            if (hud == null || runner == null || runner.Match == null) return;
            var s = runner.Match.State;
            var keyboard = Keyboard.current;
            bool typing = hud.panel != null && hud.panel.focusController.focusedElement is TextField;
            bool blocked = placement != null && placement.InputBlocked;
            if (keyboard != null && !typing && !blocked)
            {
                if (keyboard.backquoteKey.wasPressedThisFrame) collapsed = !collapsed;
                if (keyboard.gKey.wasPressedThisFrame) ToggleShop(s, runner.HumanPlayer, placement);
            }
            bool held = ForceScoreboard || (keyboard != null && !typing && keyboard.tabKey.isPressed);

            int selected = placement != null ? placement.SelectedBuildingId : 0;
            var shopBuilding = ShopSystem.BuildingOf(s, runner.HumanPlayer);
            bool shopOpen = shopBuilding != null && selected == shopBuilding.Id;
            var sel = selected != 0 && !shopOpen ? HudSelection.Building : HudSelection.Hero;
            // Selecting a building restores the builder panels.
            if (sel == HudSelection.Building && selection != HudSelection.Building) collapsed = false;

            if (applied && held == scoreboard && shopOpen == shop && sel == selection && collapsedShown == collapsed) return;
            scoreboard = held; shop = shopOpen; selection = sel;
            Apply();
        }

        bool collapsedShown;

        void Apply()
        {
            if (hud == null) return;
            hud.EnableInClassList("hud--collapsed", collapsed);
            Mark(hud, "hud--shop", shop, "shop-slot");
            Mark(hud, "hud--scoreboard", scoreboard, "scoreboard", "event-feed", "announce", "stats-board", "fight-card");
            ShowBuilding(selection == HudSelection.Building);
            Mark(hud, "hud--hero", hero, "selection-slot");
            Mark(hud, "hud--town", town, "town-drawer");
            collapsedShown = collapsed;
            applied = true;
            if (Changed != null) Changed();
        }

        // A building selected: its card takes the place of the build pictures, the console grows for its buttons (the calm
        // screen stays under 22 percent), and what stands on the console, the board and the hero's card, moves up with it.
        // Written on the elements, not as a class: one on the console would restyle the 740 elements in it, 5 ms a click.
        void ShowBuilding(bool on)
        {
            bool core = hud.ClassListContains(CoreScreen.ClassName);
            bar.style.display = on ? DisplayStyle.None : StyleKeyword.Null;
            slot.style.display = on ? DisplayStyle.Flex : StyleKeyword.Null;
            dock.style.height = !on ? StyleKeyword.Null : core ? StyleKeyword.Auto : new StyleLength(262f);
            board.style.bottom = on ? 266f : StyleKeyword.Null;
            card.style.bottom = on && core ? 212f : StyleKeyword.Null;
        }

        /// <summary>
        /// Puts a mode's class on the regions that change with it, all of them children of #hud. Never on #hud: a class
        /// there makes each of the HUD's 3,500 elements look up its style again, a stutter of 26 ms at every opening and closing.
        /// </summary>
        public static void Mark(VisualElement hud, string mode, bool on, params string[] regions)
        {
            foreach (var e in hud.Children()) if (Array.IndexOf(regions, e.name) >= 0) e.EnableInClassList(mode, on);
        }

        static void ToggleShop(MatchState s, int player, PlacementController placement)
        {
            if (placement == null) return;
            var b = ShopSystem.BuildingOf(s, player);
            if (b == null) return;
            placement.Select(placement.SelectedBuildingId == b.Id ? 0 : b.Id);
        }
    }
}
