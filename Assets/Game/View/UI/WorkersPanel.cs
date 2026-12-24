using AgeOfVillages.Sim;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The workers row of the info card, for the human's selected building that takes workers: − and + to take one
    /// person off or put one on, Fill and Empty, Auto, the people assigned as pips and "2 / 3" (assigned, so it matches
    /// what − and + change even while an unpowered building's people wait), and a line saying what limits it. − + Fill
    /// and Empty send <see cref="SetWorkers"/>; Auto sends <see cref="AutoWorkers"/> and is offered only for a hand-set
    /// building. + and Fill need a free worker; everything is disabled while the match is paused or over, and while
    /// the building is still a site. The core game has no workers by hand (owner, 24 Dec): there the row has only the
    /// pips, the count and one Priority toggle (<see cref="SetPriority"/>), which fills the building before the others.
    /// </summary>
    public sealed class WorkersPanel
    {
        readonly MatchRunner runner;
        readonly PlacementController placement;
        readonly VisualElement root, pips;
        readonly Button minus, plus, fill, empty, auto, priority;
        readonly Label count, hint;
        int buildingId, assigned, max, free;
        bool handSet, marked, core;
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
            minus = NewButton(row, "workers-minus", "−", () => Send(assigned - 1), "workers-button--step");
            pips = new VisualElement { pickingMode = PickingMode.Ignore };
            pips.AddToClassList("workers-pips");
            row.Add(pips);
            count = new Label { name = "workers-count", pickingMode = PickingMode.Ignore };
            count.AddToClassList("workers-count");
            row.Add(count);
            plus = NewButton(row, "workers-plus", "+", () => Send(assigned + 1), "workers-button--step");
            var spacer = new VisualElement { pickingMode = PickingMode.Ignore };
            spacer.style.flexGrow = 1f;
            row.Add(spacer);
            fill = NewButton(row, "workers-fill", "Fill", () => Send(System.Math.Min(max, assigned + free)), "workers-button--word");
            empty = NewButton(row, "workers-empty", "Empty", () => Send(0), "workers-button--word");
            auto = NewButton(row, "workers-auto", "Auto", SendAuto, "workers-button--word");
            priority = NewButton(row, "workers-priority", "Priority", SendPriority, "workers-button--word");
            priority.AddToClassList("workers-button--priority");

            hint = new Label();
            hint.AddToClassList("workers-hint");
            hint.AddToClassList("hidden");
            root.Add(hint);
            root.AddToClassList("hidden");
        }

        static Button NewButton(VisualElement row, string name, string text, System.Action click, string kind)
        {
            var b = new Button(click) { name = name, text = text, focusable = false };
            b.ClearClassList();
            b.AddToClassList("workers-button");
            b.AddToClassList(kind);
            row.Add(b);
            return b;
        }

        /// <summary>Shows the row for this building, or hides it (null, the enemy's, or one that takes no workers).</summary>
        public void Show(Match m, Building b)
        {
            var def = b != null ? m.Defs.buildings[b.Def] : null;
            bool visible = b != null && b.Owner == runner.HumanPlayer && def.workers > 0;
            if (visible != Visible) { root.EnableInClassList("hidden", !visible); Visible = visible; }
            buildingId = visible ? b.Id : 0;
            if (!visible) return;

            assigned = b.Assigned;
            max = def.workers;
            handSet = b.HandSet;
            marked = b.Priority;
            core = AgeOfVillages.Sim.Stream.On(m.State);
            foreach (var hand in new[] { minus, plus, fill, empty, auto }) hand.EnableInClassList("hidden", core);
            priority.EnableInClassList("hidden", !core);
            priority.EnableInClassList("workers-button--priority-on", marked);
            string mark = marked ? "★ Priority" : "☆ Priority";
            if (priority.text != mark) priority.text = mark;
            free = EconomySystem.FreeWorkers(m.State, m.Defs, runner.HumanPlayer);
            WorkerPips.Show(pips, assigned, max);
            string text = assigned + " / " + max;
            if (count.text != text) count.text = text;

            bool usable = b.Complete && placement != null && !placement.InputBlocked;
            Enable(minus, usable && assigned > 0);
            Enable(empty, usable && assigned > 0);
            Enable(plus, usable && assigned < max && free > 0);
            Enable(fill, usable && assigned < max && free > 0);
            Enable(auto, usable && handSet);
            Enable(priority, usable);

            string h = HintText(def, b);
            if (hint.text != h) { hint.text = h; hint.EnableInClassList("hidden", h.Length == 0); }
            ruleText = core ? (marked ? "Priority: it is filled before your other buildings, from their people if need be. Click to clear it."
                    : "It fills itself from your free people. Mark it Priority to fill it before your other buildings.")
                : handSet ? "Set by hand: it keeps this many. Auto lets it fill itself again." : "It fills itself from your free workers until you set it by hand.";
        }

        static void Enable(Button b, bool on)
        {
            if (b.enabledSelf != on) b.SetEnabled(on);
        }

        string HintText(BuildingDef def, Building b)
        {
            if (!b.Complete) return "Workers come when it is finished.";
            if (def.requiresPower && !b.Powered && b.Assigned > 0) return "Its workers wait for power.";
            if (assigned < max && free == 0) return core ? (b.Priority ? "Priority: people come from your other buildings." : "No free people: mark it Priority to fill it first.")
                : "No free workers: press − on another building.";
            if (b.Workers == 0 && NeedsWorkersToWork(def)) return "No workers: it has stopped.";
            return ""; // how it works reads on hover
        }

        void Send(int target)
        {
            if (buildingId == 0 || runner.Match == null || placement == null || placement.InputBlocked) return;
            runner.Enqueue(new SetWorkers { Player = runner.HumanPlayer, BuildingId = buildingId, Count = target });
        }

        void SendAuto()
        {
            if (buildingId == 0 || runner.Match == null || placement == null || placement.InputBlocked || !handSet) return;
            runner.Enqueue(new AutoWorkers { Player = runner.HumanPlayer, BuildingId = buildingId });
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
