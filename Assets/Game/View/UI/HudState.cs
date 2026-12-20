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
    /// scoreboard held (Tab) and what the selection slot shows. Each mode is a class on #hud ("hud--collapsed",
    /// "hud--shop", "hud--scoreboard", "hud--building") that HudLayout.uss turns into which regions show, so no part
    /// moves another part's elements. Match screen redesign: a hero's full card (a click on its face), the team calls and
    /// the town drawer are modes too ("hud--hero", "hud--calls", "hud--town"); <see cref="MatchScreen"/> keeps one panel
    /// open at a time. Owned and updated by <see cref="HudController"/>.
    /// </summary>
    public sealed class HudState
    {
        VisualElement hud;
        bool collapsed, shop, scoreboard, hero, calls, town;
        HudSelection selection;
        bool applied;

        /// <summary>Raised after any mode changes.</summary>
        public event Action Changed;

        public bool BuilderCollapsed { get { return collapsed; } }
        public bool ShopOpen { get { return shop; } }
        public bool ScoreboardHeld { get { return scoreboard; } }
        public HudSelection Selection { get { return selection; } }

        /// <summary>The selected hero's full card, the team calls, the town drawer: closed until asked for.</summary>
        public bool HeroOpen { get { return hero; } }
        public bool CallsOpen { get { return calls; } }
        public bool TownOpen { get { return town; } }

        public void SetHero(bool on) { if (hero != on) { hero = on; Apply(); } }
        public void SetCalls(bool on) { if (calls != on) { calls = on; Apply(); } }
        public void SetTown(bool on) { if (town != on) { town = on; Apply(); } }

        /// <summary>For tests and scripts: holds the scoreboard open (as Tab does) until set false.</summary>
        public bool ForceScoreboard { get; set; }

        public void Bind(VisualElement root)
        {
            hud = root.Q("hud") ?? root;
            applied = false;
            hero = calls = town = false;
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
            hud.EnableInClassList("hud--shop", shop);
            hud.EnableInClassList("hud--scoreboard", scoreboard);
            hud.EnableInClassList("hud--building", selection == HudSelection.Building);
            hud.EnableInClassList("hud--hero", hero);
            hud.EnableInClassList("hud--calls", calls);
            hud.EnableInClassList("hud--town", town);
            collapsedShown = collapsed;
            applied = true;
            if (Changed != null) Changed();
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
