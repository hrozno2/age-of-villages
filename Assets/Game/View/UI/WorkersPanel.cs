using AgeOfVillages.Sim;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The workers row of the info card, for the human's selected building that takes workers: the people assigned as
    /// pips and "2 / 3", a line saying what limits it, and one Priority toggle (<see cref="SetPriority"/>), which fills
    /// the building before the others. People sort themselves: there are no buttons to move them by hand (owner, 24 Dec).
    /// </summary>
    public sealed class WorkersPanel
    {
        readonly MatchRunner runner;
        readonly PlacementController placement;
        readonly VisualElement root, pips;
        readonly Button priority;
        readonly Label count, hint;
        int buildingId;
        bool marked;
        string ruleText = "";

        /// <summary>True while the panel shows a building (the card's plain Workers row is hidden then).</summary>
        public bool Visible { get; private set; }

        public WorkersPanel(VisualElement container, MatchRunner runner, PlacementController placement)
        {
            this.runner = runner;
            this.placement = placement;
            root = container;
            root.Clear();

            var caption = new Label("Workers");
            caption.AddToClassList("caption");
            caption.AddToClassList("info-card__caption");
            root.Add(caption);

            var row = new VisualElement();
            row.AddToClassList("workers-row");
            root.Add(row);
            HoverCard.Attach(row, () => buildingId == 0 ? null : PanelKit.Words("Workers", "workers", ruleText));
            row.pickingMode = PickingMode.Position;
            pips = new VisualElement { pickingMode = PickingMode.Ignore };
            pips.AddToClassList("workers-pips");
            row.Add(pips);
            count = new Label { name = "workers-count", pickingMode = PickingMode.Ignore };
            count.AddToClassList("workers-count");
            row.Add(count);
            var spacer = new VisualElement { pickingMode = PickingMode.Ignore };
            spacer.style.flexGrow = 1f;
            row.Add(spacer);
            priority = new Button(SendPriority) { name = "workers-priority", text = "Priority", focusable = false };
            priority.ClearClassList();
            priority.AddToClassList("workers-button");
            priority.AddToClassList("workers-button--word");
            priority.AddToClassList("workers-button--priority");
            row.Add(priority);

            hint = new Label();
            hint.AddToClassList("workers-hint");
            hint.AddToClassList("hidden");
            root.Add(hint);
            root.AddToClassList("hidden");
        }

        /// <summary>Shows the row for this building, or hides it (null, the enemy's, or one that takes no workers).</summary>
        public void Show(Match m, Building b)
        {
            var def = b != null ? m.Defs.buildings[b.Def] : null;
            bool visible = b != null && b.Owner == runner.HumanPlayer && def.workers > 0;
            if (visible != Visible) { root.EnableInClassList("hidden", !visible); Visible = visible; }
            buildingId = visible ? b.Id : 0;
            if (!visible) return;

            int assigned = b.Assigned, max = def.workers;
            marked = b.Priority;
            priority.EnableInClassList("hidden", !AgeOfVillages.Sim.Stream.On(m.State));
            priority.EnableInClassList("workers-button--priority-on", marked);
            string mark = marked ? "★ Priority" : "☆ Priority";
            if (priority.text != mark) priority.text = mark;
            WorkerPips.Show(pips, assigned, max);
            string text = assigned + " / " + max;
            if (count.text != text) count.text = text;
            bool usable = b.Complete && placement != null && !placement.InputBlocked;
            if (priority.enabledSelf != usable) priority.SetEnabled(usable);

            string h = HintText(def, b, assigned < max && EconomySystem.FreeWorkers(m.State, m.Defs, runner.HumanPlayer) == 0);
            if (hint.text != h) { hint.text = h; hint.EnableInClassList("hidden", h.Length == 0); }
            ruleText = marked ? "Priority: it is filled before your other buildings, from their people if need be. Click to clear it."
                : "It fills itself from your free people. Mark it Priority to fill it before your other buildings.";
        }

        string HintText(BuildingDef def, Building b, bool nobodyFree)
        {
            if (!b.Complete) return "Workers come when it is finished.";
            if (def.requiresPower && !b.Powered && b.Assigned > 0) return "Its workers wait for power.";
            if (nobodyFree) return b.Priority ? "Priority: people come from your other buildings." : "No free people: mark it Priority to fill it first.";
            if (b.Workers == 0 && NeedsWorkersToWork(def)) return "No workers: it has stopped.";
            return ""; // how it works reads on hover
        }

        void SendPriority()
        {
            if (buildingId == 0 || runner.Match == null || placement == null || placement.InputBlocked) return;
            runner.Enqueue(new SetPriority { Player = runner.HumanPlayer, BuildingId = buildingId, On = !marked });
        }

        /// <summary>True for buildings that do nothing unstaffed: producers, generators and the marketplace.</summary>
        public static bool NeedsWorkersToWork(BuildingDef def)
        {
            return def.outputPerMinute > 0 || def.powerRadius > 0 || def.id == MarketSystem.MarketId;
        }
    }
}
