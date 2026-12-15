using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Support round: grit (hero mana) as a thin bar under the health bar of every roster tile, and in the hero
    /// panel's reserved "hero-grit" slot (Hud.uxml), shown only where the match uses grit.
    /// </summary>
    public sealed class GritBars : IHudPart
    {
        const string TileBar = "roster-grit", PanelSlot = "hero-grit";

        MatchRunner runner;
        HeroPanel heroPanel;
        VisualElement root, panelFill;
        readonly VisualElement[] tileFills = new VisualElement[Teams.MaxSize];
        readonly int[] shown = new int[Teams.MaxSize + 1];

        public void Build(VisualElement root, MatchRunner runner)
        {
            this.root = root;
            this.runner = runner;
            var slot = root.Q(PanelSlot);
            if (slot != null) { slot.Clear(); slot.AddToClassList("hidden"); }
            root.Query(TileBar).ForEach(e => e.RemoveFromHierarchy());
            for (int i = 0; i < tileFills.Length; i++) tileFills[i] = null;
            panelFill = null;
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
                var tile = root.Q("roster-tile-" + slot);
                if (tile == null) continue;
                if (tileFills[slot] == null || tileFills[slot].panel == null || tile.Q(TileBar) == null)
                {
                    var hp = tile.Q("roster-hp");
                    if (hp == null) continue;
                    NewBar(TileBar, "roster-grit", hp, out tileFills[slot]);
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
                slot.RemoveFromClassList("hidden");
                shown[Teams.MaxSize] = -1;
            }
            if (heroPanel == null) heroPanel = Object.FindAnyObjectByType<HeroPanel>();
            Show(s, m.Defs, Teams.At(s, runner.HumanPlayer, heroPanel != null ? heroPanel.Slot : 0), panelFill, Teams.MaxSize);
        }

        void Show(MatchState s, GameDefs d, HeroState h, VisualElement fill, int key)
        {
            var g = SupportSystem.Of(s, h);
            if (g == null) return;
            int max = Mathf.Max(1, SupportSystem.GritMax(s, d, h));
            int pct = g.Grit * 100 / max;
            if (pct == shown[key]) return;
            shown[key] = pct;
            fill.style.width = Length.Percent(pct);
            fill.EnableInClassList("short", !SupportSystem.HasGrit(s, d, h));
        }
    }
}
