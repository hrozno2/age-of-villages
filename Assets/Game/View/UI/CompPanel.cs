using System.Text;
using AgeOfVillages.Sim;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The comp read-out, in HUD v2's reserved "comp-slot" of the "YOUR TEAM" block at the top of the team column:
    /// the human's comp and identity, its best and worst town focus, the town's focus now, the best focus's wants as
    /// a checklist with what they give, and the enemy's comp and town focus. The header (the comp's name) opens and
    /// closes it; it starts closed so the roster keeps its room, and the open body scrolls. Hidden in matches without
    /// comps.
    /// </summary>
    public sealed class CompPanel : IHudPart
    {
        MatchRunner runner;
        VisualElement panel, body;
        Label header, identity, towns, focusNow, bonus, items, enemy;
        readonly Label[] wants = new Label[8];
        bool open;
        string shown;
        CompDef shownComp;
        bool shownOpen;
        int shownFocus, shownFoeComp, shownFoeFocus;
        bool[] shownMet = new bool[0];

        bool SameMet(bool[] met)
        {
            if (met.Length != shownMet.Length) return false;
            for (int i = 0; i < met.Length; i++) if (met[i] != shownMet[i]) return false;
            return true;
        }

        public void Build(VisualElement root, MatchRunner matchRunner)
        {
            runner = matchRunner;
            var old = root.Q("comp-panel");
            if (old != null) old.RemoveFromHierarchy();
            if (panel != null) panel.RemoveFromHierarchy();
            panel = new VisualElement { name = "comp-panel" };
            panel.AddToClassList("comp-panel");
            open = false;
            var toggle = new Button(() => { open = !open; shown = null; Refresh(); }) { name = "comp-toggle", focusable = false }; // Space (jump to hero) must not flip it
            toggle.AddToClassList("comp-panel__toggle");
            header = new Label { name = "comp-name" };
            header.AddToClassList("comp-panel__name");
            toggle.Add(header);
            panel.Add(toggle);
            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "comp-body", horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            scroll.AddToClassList("comp-panel__body");
            body = scroll;
            identity = Line(body, "comp-identity", "comp-panel__line");
            towns = Line(body, "comp-towns", "comp-panel__dim");
            focusNow = Line(body, "comp-focus", "comp-panel__focus");
            for (int i = 0; i < wants.Length; i++) wants[i] = Line(body, "comp-want-" + i, "comp-panel__want");
            bonus = Line(body, "comp-bonus", "comp-panel__dim");
            items = Line(body, "comp-items", "comp-panel__dim");
            enemy = Line(body, "comp-enemy", "comp-panel__enemy");
            panel.Add(body);
            (root.Q("comp-slot") ?? root).Add(panel);
            shown = null;
            Refresh();
        }

        static Label Line(VisualElement parent, string name, string cls)
        {
            var l = new Label { name = name, pickingMode = PickingMode.Ignore };
            l.AddToClassList(cls);
            parent.Add(l);
            return l;
        }

        public void Refresh()
        {
            if (panel == null || runner == null || runner.Match == null) return;
            var m = runner.Match;
            var s = m.State;
            var d = m.Defs;
            int me = runner.HumanPlayer;
            var comp = Stream.On(s) ? null : TeamComps.CompOf(s, d, me); // the core game has no board and no research for its goals
            if (comp == null)
            {
                if (shown != "") { shown = ""; panel.style.display = DisplayStyle.None; }
                return;
            }
            var side = TeamComps.Side(s, me);
            // Rebuild only when something shown changes: the key covers the focus, the parts met and open/closed.
            // (Compared field by field, so a frame where nothing changed allocates nothing.)
            var foe = TeamComps.Side(s, Sides.Rival(s, me));
            if (shown != null && shown.Length != 0 && ReferenceEquals(comp, shownComp) && open == shownOpen && side.Focus == shownFocus
                && SameMet(side.Met) && (foe == null ? -2 : foe.Comp) == shownFoeComp && (foe == null ? -2 : foe.Focus) == shownFoeFocus) return;
            shown = comp.id;
            shownComp = comp; shownOpen = open; shownFocus = side.Focus;
            if (shownMet.Length != side.Met.Length) shownMet = new bool[side.Met.Length];
            System.Array.Copy(side.Met, shownMet, side.Met.Length);
            shownFoeComp = foe == null ? -2 : foe.Comp; shownFoeFocus = foe == null ? -2 : foe.Focus;
            panel.style.display = DisplayStyle.Flex;

            header.text = comp.name.ToUpperInvariant() + (open ? "  [-]" : "  [+]");
            body.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            if (!open) return;

            int best = TeamComps.FocusIndex(d, comp.best), worst = TeamComps.FocusIndex(d, comp.worst);
            var bestFocus = d.comps.focuses[best];
            identity.text = comp.line + " Strong: " + comp.good + ". Lacks: " + comp.lacks + ".";
            towns.text = "Best town: " + bestFocus.name + "  ·  worst: " + d.comps.focuses[worst].name;

            var now = TeamComps.FocusOf(s, d, me);
            var points = new StringBuilder();
            for (int f = 0; f < d.comps.focuses.Count; f++)
                points.Append(f == 0 ? "" : ", ").Append(d.comps.focuses[f].name).Append(' ').Append(TeamComps.Points(s, d, me, f));
            focusNow.text = "Town focus now: " + (now == null ? "none (mixed)" : now.name + " (" + TeamComps.Fit(comp, now.id) + "% fit)")
                + "\n" + points + "  (needs " + d.comps.focusMinPoints + " and a lead)";
            focusNow.EnableInClassList("comp-panel__focus--good", now != null && now.id == comp.best);
            focusNow.EnableInClassList("comp-panel__focus--bad", now != null && now.id == comp.worst);

            for (int i = 0; i < wants.Length; i++)
            {
                bool any = i < bestFocus.parts.Count;
                wants[i].style.display = any ? DisplayStyle.Flex : DisplayStyle.None;
                if (!any) continue;
                bool met = TeamComps.PartMet(s, d, me, best, i);
                wants[i].text = (met ? "[x] " : "[ ] ") + bestFocus.parts[i].text;
                wants[i].EnableInClassList("comp-panel__want--met", met);
            }
            var give = new StringBuilder(bestFocus.name + " town gives: ");
            for (int i = 0; i < bestFocus.bonuses.Count; i++)
            {
                var b = bestFocus.bonuses[i];
                give.Append(i == 0 ? "" : ", ").Append(b.text);
            }
            give.Append(" (x" + TeamComps.Fit(comp, bestFocus.id) + "% for this team)");
            if (comp.signature != null) foreach (var b in comp.signature) give.Append("; plus: ").Append(b.text);
            bonus.text = give.ToString();

            var want = new StringBuilder("Heroes buy first: ");
            for (int i = 0; comp.items != null && i < comp.items.Count; i++)
            {
                int it = ShopSystem.ItemIndex(d, comp.items[i]);
                want.Append(i == 0 ? "" : ", ").Append(it >= 0 ? d.shop.items[it].name : comp.items[i]);
            }
            items.text = comp.items == null || comp.items.Count == 0 ? "" : want.ToString();

            var enemyComp = TeamComps.CompOf(s, d, Sides.Rival(s, me));
            var enemyFocus = TeamComps.FocusOf(s, d, Sides.Rival(s, me));
            enemy.text = enemyComp == null ? "" : "Enemy: " + enemyComp.name + ". " + enemyComp.line
                + (FogOfWar.On ? "" : " Their town: " + (enemyFocus == null ? "mixed" : enemyFocus.name) + ".");
        }
    }
}
