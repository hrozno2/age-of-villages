using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Support round: grit (hero mana) as a thin bar under the health bar of every roster tile, and in the hero
    /// panel's reserved "hero-grit" slot (Hud.uxml), shown only where the match uses grit. In the core game it is called
    /// mana, is blue, and the panel's bar says its number.
    /// </summary>
    public sealed class GritBars : IHudPart
    {
        const string TileBar = "roster-grit", PanelSlot = "hero-grit";

        MatchRunner runner;
        HeroPanel heroPanel;
        VisualElement root, panelFill;
        Label panelText;
        readonly VisualElement[] tileFills = new VisualElement[Teams.MaxSize];
        readonly int[] shown = new int[Teams.MaxSize + 1];
        readonly VisualElement[] tileBars = new VisualElement[Teams.MaxSize];
        readonly RosterTiles tiles = new RosterTiles();

        public void Build(VisualElement root, MatchRunner runner)
        {
            this.root = root;
            this.runner = runner;
            var slot = root.Q(PanelSlot);
            if (slot != null) { slot.Clear(); slot.AddToClassList("hidden"); }
            root.Query(TileBar).ForEach(e => e.RemoveFromHierarchy());
            for (int i = 0; i < tileFills.Length; i++) { tileFills[i] = null; tileBars[i] = null; }
            tiles.Bind(root);
            panelFill = null;
            shownMana = -1;
            for (int i = 0; i < shown.Length; i++) shown[i] = -1;
        }

        static VisualElement NewBar(string name, string barClass, VisualElement after, out VisualElement fill)
        {
            var bar = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            bar.AddToClassList(barClass);
            fill = new VisualElement { pickingMode = PickingMode.Ignore };
            fill.AddToClassList("grit-fill");
            bar.Add(fill);
            var parent = after.parent;
            parent.Insert(parent.IndexOf(after) + 1, bar);
            return bar;
        }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || root == null || !SupportSystem.GritOn(m.State, m.Defs)) return;
            var s = m.State;
            for (int slot = 0; slot < s.TeamSize && slot < tileFills.Length; slot++)
            {
                var tile = tiles.Get(slot);
                if (tile == null) continue;
                // The bar is rebuilt only when the tile lost it (a roster rebuild clears the tile).
                var bar = tileBars[slot];
                if (tileFills[slot] == null || tileFills[slot].panel == null || bar == null || bar.panel == null || !tile.Contains(bar))
                {
                    var hp = tile.Q("roster-hp");
                    if (hp == null) continue;
                    var stale = tile.Q(TileBar);
                    if (stale != null) stale.RemoveFromHierarchy();
                    tileBars[slot] = NewBar(TileBar, "roster-grit", hp, out tileFills[slot]);
                    shown[slot] = -1;
                }
                Show(s, m.Defs, Teams.At(s, runner.HumanPlayer, slot), tileFills[slot], slot);
            }
            if (panelFill == null || panelFill.panel == null)
            {
                var slot = root.Q(PanelSlot);
                if (slot == null) return;
                slot.Clear();
                panelFill = new VisualElement { pickingMode = PickingMode.Ignore };
                panelFill.AddToClassList("grit-fill");
                slot.Add(panelFill);
                panelText = CoreScreen.On(runner) ? HudArt.Text("", "hero-panel__hp", slot, "hero-mana") : null;
                slot.RemoveFromClassList("hidden");
                shown[Teams.MaxSize] = -1;
            }
            if (heroPanel == null) heroPanel = Object.FindAnyObjectByType<HeroPanel>();
            Show(s, m.Defs, Teams.At(s, runner.HumanPlayer, heroPanel != null ? heroPanel.Slot : 0), panelFill, Teams.MaxSize);
        }

        int shownMana = -1;

        void Show(MatchState s, GameDefs d, HeroState h, VisualElement fill, int key)
        {
            if (!CoreStats.Mana(s, d, h, out int now, out int max)) return;
            if (key == Teams.MaxSize && panelText != null && now * 10000 + max != shownMana) { shownMana = now * 10000 + max; panelText.text = now + " / " + max; }
            int pct = now * 100 / max;
            if (pct == shown[key]) return;
            shown[key] = pct;
            fill.style.width = Length.Percent(pct);
            fill.EnableInClassList("short", !SupportSystem.HasGrit(s, d, h));
        }
    }
}
