using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// "Who marches where", over the console's wave and toggled with B (or a click on the wave): one column per trail,
    /// named and coloured like the trail on the map, with the hero who rides there and the trail's own places (Front,
    /// Middle, Back); then the soldiers who wait (one stack per unit type the town trains, placed / owned) and the one
    /// gold button that places them; then what the next wave costs and the traits in a line each.
    ///
    /// A token is moved by dragging it (tray to slot places, slot to slot moves or swaps, slot to anywhere off the board
    /// clears) or by clicking it and then clicking a slot; right-click clears a slot. Every change is a
    /// <see cref="SetBoardSlot"/> command; the grid redraws from the match state. A slot shows its unit lit while that
    /// unit lives (with a health pip), hollow while it waits for the next wave, and dimmed with a "no recruit" strike
    /// when the town has too few people to fill it. The first time the town can train units a message offers the board;
    /// it never opens by itself.
    /// </summary>
    [DefaultExecutionOrder(110)]
    [RequireComponent(typeof(UIDocument))]
    public sealed class BoardPanel : MonoBehaviour
    {
        const float DragThreshold = 6f;
        public const string FillName = "board-fill";

        /// <summary>True while the board is showing.</summary>
        public bool Open { get; private set; }

        /// <summary>The unit def picked up (by a click or a drag), or -1.</summary>
        public int HeldUnit { get; private set; } = -1;

        /// <summary>The slot the held token came from, or -1 when it came from the tray.</summary>
        public int HeldFrom { get; private set; } = -1;

        /// <summary>Time.frameCount of the last frame Esc dropped a held token or closed the board.</summary>
        public int EscapeUsedFrame { get; private set; } = -1;

        MatchRunner runner;
        PlacementController placement;
        UIDocument document;
        VisualElement hud, panel, grid, tray, traitList, dragGhost;
        Label hint, note, fuseNote, costUnits, costFood, costGold;
        DrawnIcon ghostLetter;
        Button fill;
        readonly List<Label> riders = new List<Label>();
        readonly List<string> shownRiders = new List<string>();
        int shownSeconds = -1;

        readonly List<VisualElement> slots = new List<VisualElement>();
        readonly List<VisualElement> slotTokens = new List<VisualElement>();
        readonly List<DrawnIcon> slotLetters = new List<DrawnIcon>();
        readonly List<Label> slotNames = new List<Label>();
        readonly List<VisualElement> slotHp = new List<VisualElement>();
        readonly List<Label> slotStars = new List<Label>();
        readonly List<Button> slotFuse = new List<Button>();
        readonly List<VisualElement> slotForge = new List<VisualElement>();
        int[] shownFuse = new int[0];
        string[] fuseReason = new string[0];
        string shownFuseNote;
        readonly List<VisualElement> stacks = new List<VisualElement>();
        readonly List<Label> stackCounts = new List<Label>();
        readonly List<Label> traitCounts = new List<Label>();
        readonly List<Label> traitBonus = new List<Label>();
        readonly List<List<Label>> traitSteps = new List<List<Label>>();

        // What each slot shows now: unit def, state (0 empty, 1 no recruit, 2 waiting, 3 alive) and hp in tenths.
        int[] shownUnit = new int[0], shownState = new int[0], shownHp = new int[0];
        int[] shownPlaced = new int[0], shownOwned = new int[0];
        int[] shownTrait = new int[0];
        int shownTick = -1, shownInactive = -1, shownCostKey = -1;
        bool everOwnedTokens;
        int shownWaiting = -1;

        // The pointer press in progress on a token: what it would pick up, where it started, and whether it became a drag.
        VisualElement pressed;
        int pressUnit = -1, pressFrom = -1, pressPointer = -1;
        Vector2 pressAt;
        bool dragging;
        int hoverSlot = -1;

        void Awake()
        {
            document = GetComponent<UIDocument>();
            runner = FindAnyObjectByType<MatchRunner>();
            placement = FindAnyObjectByType<PlacementController>();
        }

        void OnEnable() { if (runner != null) runner.MatchStarted += Bind; }

        void OnDisable() { if (runner != null) runner.MatchStarted -= Bind; panel = null; }

        // ---------------- Building the panel ----------------

        void Bind()
        {
            var root = document != null ? document.rootVisualElement : null;
            if (root == null || runner == null || runner.Match == null) return;
            var d = runner.Match.Defs;
            hud = root.Q("hud");
            panel = root.Q("board-panel");
            panel.Clear();
            panel.pickingMode = PickingMode.Position;
            panel.AddToClassList("panel-wood");
            // A click on the panel's own background drops whatever is held.
            panel.RegisterCallback<PointerDownEvent>(OnPanelDown);

            var header = Row("board__header");
            var title = new Label("Who marches where") { pickingMode = PickingMode.Ignore };
            title.AddToClassList("board__title");
            var key = new Label("B") { pickingMode = PickingMode.Ignore };
            key.AddToClassList("key-badge");
            hint = new Label("") { name = "board-hint", pickingMode = PickingMode.Ignore };
            hint.AddToClassList("board__hint");
            var close = new Button(() => SetOpen(false)) { name = "board-close", text = "x", focusable = false };
            close.ClearClassList();
            close.AddToClassList("panel-close");
            header.Add(title); header.Add(key); header.Add(hint); header.Add(close);
            panel.Add(header);

            BuildGrid(d);

            note = new Label { pickingMode = PickingMode.Ignore };
            note.AddToClassList("board__note");
            note.AddToClassList("hidden");
            panel.Add(note);

            fuseNote = new Label { name = "fuse-note", pickingMode = PickingMode.Ignore };
            fuseNote.AddToClassList("board__note");
            fuseNote.AddToClassList("hidden");
            panel.Add(fuseNote);

            var waiting = Row("board__waiting");
            waiting.Add(Caption("Waiting"));
            tray = Row("board__tray");
            waiting.Add(tray);
            fill = new Button(FillForMe) { name = FillName, text = "Fill for me", focusable = false };
            fill.ClearClassList();
            fill.AddToClassList("gold-button");
            HoverCard.Attach(fill, () => new CardInfo { Title = "Fill for me", Icon = "board", Hint = "Places everyone who waits in the row they fight best in, and shares them out so that no trail is left alone." });
            waiting.Add(fill);
            panel.Add(waiting);
            BuildTray(d);

            var foot = Row("board__foot");
            panel.Add(foot);
            traitList = new VisualElement { pickingMode = PickingMode.Ignore };
            traitList.AddToClassList("board__traits");
            foot.Add(traitList);
            BuildTraits(d);

            var cost = Row("board__cost");
            var costCaption = new Label("Next wave") { pickingMode = PickingMode.Ignore };
            costCaption.AddToClassList("caption");
            costUnits = new Label { pickingMode = PickingMode.Ignore };
            costUnits.AddToClassList("board__cost-units");
            costFood = CostItem(cost, "cost--food");
            costGold = CostItem(cost, "cost--gold");
            cost.Insert(0, costUnits);
            cost.Insert(0, costCaption);
            foot.Insert(0, cost);

            if (dragGhost != null) dragGhost.RemoveFromHierarchy();
            dragGhost = Token(-1, out ghostLetter);
            dragGhost.AddToClassList("board-drag-ghost");
            dragGhost.AddToClassList("hidden");
            dragGhost.pickingMode = PickingMode.Ignore;
            hud.Add(dragGhost);

            int n = slots.Count;
            shownUnit = Filled(n, int.MinValue); shownState = Filled(n, -1); shownHp = Filled(n, -1); shownFuse = Filled(n, -1);
            fuseReason = new string[n]; shownFuseNote = null;
            shownPlaced = Filled(d.units.Count, -1); shownOwned = Filled(d.units.Count, -1);
            shownTrait = Filled(d.traits.Count, -1);
            shownTick = shownInactive = shownCostKey = shownWaiting = -1;
            everOwnedTokens = false;
            shownSeconds = -1;
            HeldUnit = HeldFrom = -1;
            EndPress();
            SetOpen(false);
        }

        void BuildGrid(GameDefs d)
        {
            grid = new VisualElement { pickingMode = PickingMode.Ignore };
            grid.AddToClassList("board__grid");
            slots.Clear(); slotTokens.Clear(); slotLetters.Clear(); slotHp.Clear();
            slotStars.Clear(); slotFuse.Clear(); slotForge.Clear(); slotNames.Clear();
            riders.Clear(); shownRiders.Clear();
            var map = runner.Match.State.Map;
            int rows = d.rules.boardRows, cols = d.rules.boardCols, lanes = Lanes.Count(map);
            // A column per trail: the board's slots stand under the trail they march on (Lanes.OfSlot), front row first.
            var laneRows = new VisualElement[lanes, rows];
            for (int l = 0; l < lanes; l++)
            {
                var lane = Row("board__lane");
                lane.name = "board-lane-" + l;
                lane.style.borderTopColor = LaneColours.Of(l);
                var head = Row("board__lane-head");
                var laneName = new Label(LaneColours.Trail(map, l)) { name = "board-lane-name-" + l, pickingMode = PickingMode.Ignore };
                laneName.AddToClassList("board__lane-name");
                var rider = new Label("") { name = "board-lane-rider-" + l, pickingMode = PickingMode.Ignore };
                rider.AddToClassList("board__lane-rider");
                head.Add(laneName); head.Add(rider);
                riders.Add(rider); shownRiders.Add("");
                lane.Add(head);
                for (int r = 0; r < rows; r++)
                {
                    var row = laneRows[l, r] = Row("board__row");
                    var label = new Label(RowName(r, rows)) { pickingMode = PickingMode.Ignore };
                    label.AddToClassList("board__row-label");
                    row.Add(label);
                    lane.Add(row);
                }
                grid.Add(lane);
            }
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    int slot = r * cols + c;
                    int laneOf = Mathf.Clamp(Lanes.OfSlot(d, map, slot), 0, lanes - 1);
                    var row = laneRows[laneOf, r];
                    var cell = new VisualElement { name = "slot-" + slot };
                    cell.AddToClassList("slot");
                    var token = Token(-1, out var letter);
                    token.pickingMode = PickingMode.Ignore;
                    cell.Add(token);
                    var unitName = new Label { pickingMode = PickingMode.Ignore };
                    unitName.AddToClassList("slot__name");
                    cell.Add(unitName);
                    slotNames.Add(unitName);
                    var strike = new VisualElement { pickingMode = PickingMode.Ignore };
                    strike.AddToClassList("slot__strike");
                    cell.Add(strike);
                    var pipTrack = new VisualElement { pickingMode = PickingMode.Ignore };
                    pipTrack.AddToClassList("slot__pip");
                    var pip = new VisualElement { pickingMode = PickingMode.Ignore };
                    pip.AddToClassList("slot__pip-fill");
                    pipTrack.Add(pip);
                    cell.Add(pipTrack);
                    var forgeTrack = new VisualElement { pickingMode = PickingMode.Ignore };
                    forgeTrack.AddToClassList("slot-forge-track");
                    var forge = new VisualElement { name = "slot-forge-" + slot, pickingMode = PickingMode.Ignore };
                    forge.AddToClassList("slot-forge");
                    forgeTrack.Add(forge);
                    cell.Add(forgeTrack);
                    var stars = new Label { name = "slot-stars-" + slot, pickingMode = PickingMode.Ignore };
                    stars.AddToClassList("slot-stars");
                    stars.AddToClassList("hidden");
                    cell.Add(stars);
                    var fuse = new Button(() => Fuse(slot)) { name = "slot-fuse-" + slot, text = "Fuse", focusable = false };
                    fuse.ClearClassList();
                    fuse.AddToClassList("slot-fuse");
                    fuse.AddToClassList("hidden");
                    cell.Add(fuse);
                    slotStars.Add(stars); slotFuse.Add(fuse); slotForge.Add(forge);
                    cell.RegisterCallback<PointerDownEvent>(e => OnSlotDown(slot, e));
                    HookDrag(cell);
                    row.Add(cell);
                    slots.Add(cell); slotTokens.Add(token); slotLetters.Add(letter); slotHp.Add(pip);
                }
            }
            panel.Add(grid);
        }

        void BuildTray(GameDefs d)
        {
            tray.Clear();
            stacks.Clear(); stackCounts.Clear();
            for (int u = 0; u < d.units.Count; u++)
            {
                int unit = u;
                var stack = new VisualElement { name = "stack-" + d.units[u].id };
                stack.AddToClassList("stack");
                stack.AddToClassList("hidden");
                var token = Token(u, out _);
                token.pickingMode = PickingMode.Ignore;
                var text = new VisualElement { pickingMode = PickingMode.Ignore };
                text.AddToClassList("stack__text");
                var name = new Label(d.units[u].name) { pickingMode = PickingMode.Ignore };
                name.AddToClassList("stack__name");
                var count = new Label { pickingMode = PickingMode.Ignore };
                count.AddToClassList("stack__count");
                text.Add(name); text.Add(count);
                stack.Add(token); stack.Add(text);
                TownPlanLines.AddLikers(stack, runner, d, u); // loop-town: the heroes who like this unit
                stack.RegisterCallback<PointerDownEvent>(e => OnStackDown(unit, e));
                HookDrag(stack);
                tray.Add(stack);
                stacks.Add(stack); stackCounts.Add(count);
            }
            var empty = new Label("Build a Sheriff's Office, Shooting Range, Stable or powered Tesla Workshop to train recruits.")
                { name = "tray-empty", pickingMode = PickingMode.Ignore };
            empty.AddToClassList("board__tray-empty");
            tray.Add(empty);
        }

        void BuildTraits(GameDefs d)
        {
            traitList.Clear();
            traitCounts.Clear(); traitBonus.Clear(); traitSteps.Clear();
            for (int t = 0; t < d.traits.Count; t++)
            {
                var trait = d.traits[t];
                var row = Row("trait");
                var name = new Label(trait.name) { pickingMode = PickingMode.Ignore };
                name.AddToClassList("trait__name");
                var count = new Label("0") { pickingMode = PickingMode.Ignore };
                count.AddToClassList("trait__count");
                row.Add(name); row.Add(count);
                var steps = new List<Label>();
                int levels = Mathf.Min(trait.thresholds.Count, trait.percents.Count);
                for (int k = 0; k < levels; k++)
                {
                    var step = new Label(trait.thresholds[k].ToString()) { pickingMode = PickingMode.Ignore };
                    step.AddToClassList("trait__step");
                    row.Add(step);
                    steps.Add(step);
                }
                var bonus = new Label { pickingMode = PickingMode.Ignore };
                bonus.AddToClassList("trait__bonus");
                row.Add(bonus);
                traitList.Add(row);
                traitCounts.Add(count); traitBonus.Add(bonus); traitSteps.Add(steps);
            }
        }

        static string RowName(int row, int rows)
        {
            if (row == 0) return "Front";
            if (row == rows - 1) return "Back";
            return "Middle";
        }

        static VisualElement Row(string cls)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            e.AddToClassList(cls);
            return e;
        }

        static Label Caption(string text)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            l.AddToClassList("caption");
            l.AddToClassList("board__caption");
            return l;
        }

        static Label CostItem(VisualElement row, string kind)
        {
            var item = new VisualElement { pickingMode = PickingMode.Ignore };
            item.AddToClassList("cost");
            item.AddToClassList(kind);
            var coin = new VisualElement { pickingMode = PickingMode.Ignore };
            coin.AddToClassList("cost__coin");
            var label = new Label { pickingMode = PickingMode.Ignore };
            label.AddToClassList("cost__amount");
            item.Add(coin); item.Add(label);
            row.Add(item);
            return label;
        }

        // A round unit token: the unit's colour and its picture. unit -1 makes a blank one to fill later.
        VisualElement Token(int unit, out DrawnIcon letter)
        {
            var token = new VisualElement();
            token.AddToClassList("token");
            letter = new DrawnIcon("sheriff");
            letter.AddToClassList("token__icon");
            token.Add(letter);
            if (unit >= 0) Paint(token, letter, unit);
            return token;
        }

        // Lit: filled in the unit's colour with a dark picture. Hollow: only the ring and the picture in that colour.
        void Paint(VisualElement token, DrawnIcon letter, int unit, bool lit = true)
        {
            var d = runner.Match.Defs;
            var color = UnitColor(d.units[unit].id);
            token.style.backgroundColor = lit ? color : new Color(0f, 0f, 0f, 0.35f);
            token.style.borderTopColor = token.style.borderRightColor = token.style.borderBottomColor = token.style.borderLeftColor
                = lit ? Color.Lerp(color, Color.white, 0.35f) : color;
            letter.Set(UnitIcon(d.units[unit].id), lit ? Ink : color);
        }

        static Color Ink { get { return new Color(0.11f, 0.07f, 0.04f); } }

        static int[] Filled(int n, int value)
        {
            var a = new int[n];
            for (int i = 0; i < n; i++) a[i] = value;
            return a;
        }

        /// <summary>A unit type's picture: the one of the building that trains it.</summary>
        public static string UnitIcon(string id)
        {
            switch (id)
            {
                case "gunslinger": return "range";
                case "rider": return "stable";
                case "sparker": return "generator";
                default: return "sheriff";
            }
        }

        /// <summary>A unit type's token colour (the colour its model is known by on the field).</summary>
        public static Color UnitColor(string id)
        {
            switch (id)
            {
                case "deputy": return Palette.Brass;
                case "gunslinger": return Palette.Copper;
                case "rider": return new Color(0.62f, 0.42f, 0.27f);
                case "sparker": return Palette.Electric;
                default: return Palette.Weathered;
            }
        }

        // ---------------- Open and close ----------------

        /// <summary>Shows or hides the board. Hiding drops a held token and abandons a press or drag in progress, so
        /// releasing the pointer afterwards changes nothing.</summary>
        public void SetOpen(bool open)
        {
            if (open && runner != null && runner.Match != null && Stream.On(runner.Match.State)) return; // the core game has no board
            if (!open && pressed != null)
            {
                var target = pressed;
                int pointer = pressPointer;
                EndPress();
                if (target.HasPointerCapture(pointer)) target.ReleasePointer(pointer);
            }
            Open = open;
            shownTick = -1; // redraw at once, even while the match is paused
            if (panel != null) panel.EnableInClassList("hidden", !open);
            if (hud != null) HudState.Mark(hud, "hud--board", open, "army-column");
            if (!open) CancelPick();
        }

        public void Toggle() { SetOpen(!Open); }

        // ---------------- Commands ----------------

        /// <summary>Picks up a token of this unit: from the tray (fromSlot -1) or from a slot. Refused when the tray
        /// has no spare token of it.</summary>
        public void Pick(int unitDef, int fromSlot)
        {
            var m = runner.Match;
            if (m == null || unitDef < 0 || unitDef >= m.Defs.units.Count) return;
            if (fromSlot < 0 && Board.TokensPlaced(m.State, m.Defs, runner.HumanPlayer, unitDef) >= Board.TokensOwned(m.State, m.Defs, runner.HumanPlayer, unitDef))
            {
                Flash(stacks[unitDef]);
                return;
            }
            HeldUnit = unitDef;
            HeldFrom = fromSlot;
            ShowHeld();
        }

        /// <summary>Puts the held token on this slot: placing a new one, moving one, or swapping two.</summary>
        public void DropOn(int slot)
        {
            var m = runner.Match;
            if (m == null || HeldUnit < 0 || slot < 0 || slot >= slots.Count) return;
            int unit = HeldUnit, from = HeldFrom;
            CancelPick();
            if (from == slot || (placement != null && placement.InputBlocked)) return;
            int player = runner.HumanPlayer;
            if (from >= 0)
            {
                int there = m.State.Players[player].BoardSlots[slot];
                // The same unit at the same star is already there: moving it would change nothing.
                if (there == unit && Board.Star(m.State, player, slot) == Board.Star(m.State, player, from)) return;
                runner.Enqueue(new MoveBoardToken { Player = player, From = from, To = slot });
            }
            else runner.Enqueue(new SetBoardSlot { Player = player, Slot = slot, UnitDef = unit });
        }

        /// <summary>Fuses the slot's token with two matching ones (FuseTokens).</summary>
        public void Fuse(int slot)
        {
            if (runner.Match == null || slot < 0 || slot >= slots.Count) return;
            if (placement != null && placement.InputBlocked) return;
            CancelPick();
            runner.Enqueue(new FuseTokens { Player = runner.HumanPlayer, Slot = slot });
        }

        /// <summary>Empties a slot; its living unit stays on the field.</summary>
        public void ClearSlot(int slot)
        {
            if (runner.Match == null || slot < 0 || slot >= slots.Count) return;
            if (placement != null && placement.InputBlocked) return;
            runner.Enqueue(new SetBoardSlot { Player = runner.HumanPlayer, Slot = slot, UnitDef = -1 });
        }

        /// <summary>
        /// "Fill for me": everyone who waits goes to a free place in the row it fights best in, on the trail with the
        /// fewest soldiers; then the fullest trail gives to the emptiest until no two differ by more than one. The town
        /// keeps the workers automatic enlisting would keep. Only the same commands a drag sends.
        /// </summary>
        public void FillForMe()
        {
            var m = runner.Match;
            if (m == null || (placement != null && placement.InputBlocked)) return;
            CancelPick();
            var s = m.State; var d = m.Defs;
            int me = runner.HumanPlayer, lanes = Lanes.Count(s.Map);
            var p = s.Players[me];
            var plan = (int[])p.BoardSlots.Clone();
            var count = new int[lanes];
            for (int i = 0; i < plan.Length; i++) if (plan[i] >= 0) count[Lanes.OfSlot(d, s.Map, i)]++;
            int workers = p.Population - p.Enlisted;
            for (int u = 0; u < d.units.Count; u++)
            {
                int spare = Board.TokensOwned(s, d, me, u) - Board.TokensPlaced(s, d, me, u);
                while (spare-- > 0 && workers - 1 >= d.rules.autoEnlistMinWorkers)
                {
                    int to = Free(d, s.Map, plan, count, d.units[u].preferredRow, -1);
                    if (to < 0) break;
                    plan[to] = u;
                    count[Lanes.OfSlot(d, s.Map, to)]++;
                    workers--;
                    runner.Enqueue(new SetBoardSlot { Player = me, Slot = to, UnitDef = u });
                }
            }
            for (int guard = 0; guard < plan.Length; guard++)
            {
                int full = 0, bare = 0;
                for (int l = 1; l < lanes; l++) { if (count[l] > count[full]) full = l; if (count[l] < count[bare]) bare = l; }
                if (count[full] - count[bare] < 2) break;
                int from = -1;
                for (int i = plan.Length - 1; i >= 0 && from < 0; i--)
                    if (plan[i] >= 0 && Lanes.OfSlot(d, s.Map, i) == full && !Fusion.Forging(s, me, i)) from = i;
                int to = from < 0 ? -1 : Free(d, s.Map, plan, count, d.units[plan[from]].preferredRow, bare);
                if (to < 0) break;
                plan[to] = plan[from]; plan[from] = -1;
                count[full]--; count[bare]++;
                runner.Enqueue(new MoveBoardToken { Player = me, From = from, To = to });
            }
        }

        // A free place: the preferred row first (then the middle, then the rest), there on the trail with the fewest
        // soldiers, or on this trail only. -1 when there is none.
        static int Free(GameDefs d, MapDef map, int[] plan, int[] count, string preferred, int only)
        {
            int rows = d.rules.boardRows, cols = d.rules.boardCols;
            int first = preferred == "Back" ? rows - 1 : preferred == "Middle" ? rows / 2 : 0;
            int best = -1, bestScore = int.MaxValue;
            for (int i = 0; i < plan.Length; i++)
            {
                int lane = Lanes.OfSlot(d, map, i);
                if (plan[i] >= 0 || (only >= 0 && lane != only)) continue;
                // An even spread over the trails matters more than the row: a lone trail loses its tower.
                int score = count[lane] * 1000 + Mathf.Abs(i / cols - first) * 100 + i;
                if (score < bestScore) { bestScore = score; best = i; }
            }
            return best;
        }

        /// <summary>Drops whatever is held without changing the board.</summary>
        public void CancelPick()
        {
            HeldUnit = HeldFrom = -1;
            ShowHeld();
        }

        void ShowHeld()
        {
            for (int i = 0; i < slots.Count; i++)
            {
                slots[i].EnableInClassList("picked", HeldFrom == i && HeldUnit >= 0);
                slots[i].EnableInClassList("drop-ready", HeldUnit >= 0);
            }
            for (int u = 0; u < stacks.Count; u++) stacks[u].EnableInClassList("picked", HeldUnit == u && HeldFrom < 0);
        }

        static void Flash(VisualElement e)
        {
            e.AddToClassList("refused");
            e.schedule.Execute(() => e.RemoveFromClassList("refused")).ExecuteLater(250);
        }

        // ---------------- Pointer ----------------

        void OnSlotDown(int slot, PointerDownEvent e)
        {
            if (e.target is VisualElement t && t.ClassListContains("slot-fuse")) return; // the Fuse button handles it
            e.StopPropagation();
            if (e.button == 1) { CancelPick(); ClearSlot(slot); return; }
            if (e.button != 0) return;
            if (HeldUnit >= 0) { DropOn(slot); return; }
            int unit = runner.Match.State.Players[runner.HumanPlayer].BoardSlots[slot];
            if (unit < 0) return;
            BeginPress(slots[slot], unit, slot, e);
        }

        void OnStackDown(int unit, PointerDownEvent e)
        {
            e.StopPropagation();
            if (e.button != 0) return;
            if (HeldUnit == unit && HeldFrom < 0) { CancelPick(); return; }
            BeginPress(stacks[unit], unit, -1, e);
        }

        void OnPanelDown(PointerDownEvent e)
        {
            if (HeldUnit >= 0) CancelPick();
        }

        void BeginPress(VisualElement target, int unit, int from, PointerDownEvent e)
        {
            pressed = target;
            pressUnit = unit;
            pressFrom = from;
            pressPointer = e.pointerId;
            pressAt = e.position;
            dragging = false;
            target.CapturePointer(e.pointerId);
        }

        void HookDrag(VisualElement e)
        {
            e.RegisterCallback<PointerMoveEvent>(OnMove);
            e.RegisterCallback<PointerUpEvent>(OnUp);
            e.RegisterCallback<PointerCaptureOutEvent>(OnCaptureOut);
        }

        void OnMove(PointerMoveEvent e)
        {
            if (pressed == null || e.pointerId != pressPointer || !pressed.HasPointerCapture(e.pointerId)) return;
            Vector2 at = e.position;
            if (!dragging && (at - pressAt).sqrMagnitude < DragThreshold * DragThreshold) return;
            if (!dragging)
            {
                // Dragging a tray token the town has no spare of goes nowhere.
                var m = runner.Match;
                if (pressFrom < 0 && Board.TokensPlaced(m.State, m.Defs, runner.HumanPlayer, pressUnit) >= Board.TokensOwned(m.State, m.Defs, runner.HumanPlayer, pressUnit))
                {
                    Flash(stacks[pressUnit]);
                    var target = pressed;
                    EndPress();
                    target.ReleasePointer(e.pointerId);
                    return;
                }
                dragging = true;
                Paint(dragGhost, ghostLetter, pressUnit);
                dragGhost.RemoveFromClassList("hidden");
                dragGhost.BringToFront();
                if (pressFrom >= 0) slots[pressFrom].AddToClassList("picked");
                for (int i = 0; i < slots.Count; i++) slots[i].AddToClassList("drop-ready");
            }
            var local = hud.WorldToLocal(at);
            dragGhost.style.left = local.x;
            dragGhost.style.top = local.y;
            int over = SlotAt(at);
            if (over != hoverSlot)
            {
                if (hoverSlot >= 0) slots[hoverSlot].RemoveFromClassList("drop-hover");
                if (over >= 0) slots[over].AddToClassList("drop-hover");
                hoverSlot = over;
            }
            e.StopPropagation();
        }

        void OnUp(PointerUpEvent e)
        {
            if (pressed == null || e.pointerId != pressPointer) return;
            var target = pressed;
            bool wasDrag = dragging;
            int unit = pressUnit, from = pressFrom;
            EndPress();
            if (target.HasPointerCapture(e.pointerId)) target.ReleasePointer(e.pointerId);
            e.StopPropagation();
            if (!wasDrag)
            {
                Pick(unit, from); // click to pick; the next click on a slot drops it
                return;
            }
            Vector2 at = e.position;
            int slot = SlotAt(at);
            if (slot >= 0)
            {
                HeldUnit = unit; HeldFrom = from;
                DropOn(slot);
            }
            else if (from >= 0 && !panel.worldBound.Contains(at)) ClearSlot(from); // dragged off the board
            else CancelPick();
        }

        void OnCaptureOut(PointerCaptureOutEvent e)
        {
            // Capture can end without a pointer up (focus lost, or released by OnUp): abandon any press, and a drag's
            // held token, rather than leave them hanging.
            if (pressed == null) return;
            bool wasDrag = dragging;
            EndPress();
            if (wasDrag) CancelPick();
        }

        void EndPress()
        {
            pressed = null;
            pressUnit = pressFrom = pressPointer = -1;
            dragging = false;
            if (dragGhost != null) dragGhost.AddToClassList("hidden");
            if (hoverSlot >= 0 && hoverSlot < slots.Count) slots[hoverSlot].RemoveFromClassList("drop-hover");
            hoverSlot = -1;
            ShowHeld();
        }

        int SlotAt(Vector2 panelPosition)
        {
            for (int i = 0; i < slots.Count; i++)
                if (slots[i].worldBound.Contains(panelPosition)) return i;
            return -1;
        }

        // ---------------- Keys and refresh ----------------

        void Update()
        {
            if (panel == null) Bind();
            if (panel == null) return;
            var keyboard = Keyboard.current;
            bool blocked = placement != null && placement.InputBlocked;
            if (keyboard == null || blocked) return;
            // HUD v2: B (Tab is the scoreboard now). Opening the board closes the Hero Shop.
            if (keyboard.bKey.wasPressedThisFrame)
            {
                Toggle();
                var shop = runner.Match != null ? ShopSystem.BuildingOf(runner.Match.State, runner.HumanPlayer) : null;
                if (Open && shop != null && placement != null && placement.SelectedBuildingId == shop.Id) placement.Select(0);
            }
            if (keyboard.escapeKey.wasPressedThisFrame && (placement == null || placement.EscapeUsedFrame != Time.frameCount))
            {
                if (HeldUnit >= 0) { CancelPick(); EscapeUsedFrame = Time.frameCount; }
                else if (Open) { SetOpen(false); EscapeUsedFrame = Time.frameCount; }
            }
        }

        void LateUpdate()
        {
            if (panel == null) return;
            var m = runner.Match;
            var s = m.State;
            if (s.Tick == shownTick) return;
            shownTick = s.Tick;
            var d = m.Defs;
            var p = s.Players[runner.HumanPlayer];
            RefreshTray(s, d, p);
            if (!Open) return;
            RefreshSlots(s, d, p);
            RefreshTraits(s, d, p);
            RefreshCost(s, d, p);
            RefreshTrails(s, d, p);
        }

        void RefreshTray(MatchState s, GameDefs d, PlayerState p)
        {
            bool any = false;
            for (int u = 0; u < d.units.Count; u++)
            {
                int owned = Board.TokensOwned(s, d, runner.HumanPlayer, u), placed = Board.TokensPlaced(s, d, runner.HumanPlayer, u);
                if (owned > 0 || placed > 0) any = true;
                if (owned == shownOwned[u] && placed == shownPlaced[u]) continue;
                stacks[u].EnableInClassList("hidden", owned == 0 && placed == 0);
                stacks[u].EnableInClassList("exhausted", placed >= owned);
                stackCounts[u].text = placed + " / " + owned;
                shownOwned[u] = owned; shownPlaced[u] = placed;
            }
            tray.Q("tray-empty").EnableInClassList("hidden", any);
            if (any && !everOwnedTokens && !Stream.On(s))
            {
                // The first recruits: a message offers the board.
                everOwnedTokens = true;
                EventFeed.Post(NewsKind.Brass, "first-recruits", "Your first soldiers are ready to march", "Board", () => SetOpen(true), "icon-i-enlisted");
            }
        }

        // When they ride, and who leads each trail.
        void RefreshTrails(MatchState s, GameDefs d, PlayerState p)
        {
            int left = HudArt.Seconds(s.Tick + p.WaveCountdown);
            if (left != shownSeconds)
            {
                shownSeconds = left;
                hint.text = "Drag a soldier into a trail. They ride at " + HudArt.Clock(left) + ".";
            }
            for (int l = 0; l < riders.Count; l++)
            {
                string who = s.TeamSize > 1 ? LaneColours.Riders(s, d, runner.HumanPlayer, l) : "";
                if (who == shownRiders[l]) continue;
                shownRiders[l] = who;
                riders[l].text = who;
            }
        }

        void RefreshSlots(MatchState s, GameDefs d, PlayerState p)
        {
            int inactive = 0;
            for (int i = 0; i < slots.Count && i < p.BoardSlots.Length; i++)
            {
                int unit = p.BoardSlots[i];
                int state, hp = 0;
                bool forging = Fusion.Forging(s, runner.HumanPlayer, i);
                if (unit < 0) state = 0;
                else if (forging) state = 2; // a forging slot fields nothing until the forge is done
                else if (!p.SlotActive[i]) { state = 1; inactive++; }
                else
                {
                    var u = WaveForecast.FindUnit(s, p.SlotUnitId[i]);
                    bool alive = u != null && u.Hp > 0;
                    state = alive ? 3 : 2;
                    if (alive) hp = Mathf.Clamp(Mathf.CeilToInt(10f * u.Hp / Mathf.Max(1, u.MaxHp)), 1, 10);
                }
                RefreshFusion(s, d, i, unit);
                int star = Board.Star(s, runner.HumanPlayer, i);
                state += star * 10 + (forging ? 100 : 0);
                if (unit == shownUnit[i] && state == shownState[i] && hp == shownHp[i]) continue;
                int stateNow = state;
                state %= 10;
                var cell = slots[i];
                if (unit != shownUnit[i]) slotNames[i].text = unit < 0 ? "" : d.units[unit].name;
                if (unit >= 0 && (unit != shownUnit[i] || (state == 3) != (shownState[i] % 10 == 3)))
                    Paint(slotTokens[i], slotLetters[i], unit, state == 3);
                cell.EnableInClassList("empty", state == 0);
                cell.EnableInClassList("no-recruit", state == 1);
                cell.EnableInClassList("waiting", state == 2);
                cell.EnableInClassList("alive", state == 3);
                slotHp[i].style.width = Length.Percent(hp * 10f);
                slotHp[i].EnableInClassList("low", hp > 0 && hp <= 3);
                cell.EnableInClassList("forging", forging);
                slotStars[i].text = StarBadges.Stars(unit < 0 ? 1 : star);
                slotStars[i].EnableInClassList("hidden", unit < 0 || star < 2);
                int w = Board.Weight(d, star);
                cell.tooltip = unit < 0 ? "Empty slot" : d.units[unit].name + (star > 1 ? " " + StarBadges.Stars(star) : "")
                    + (forging ? ": being forged" : state == 1 ? ": no recruit, too few people" : state == 2 ? ": fields in the next wave" : ": on the field")
                    + " · " + (w * d.units[unit].costFood) + " food, " + (w * d.units[unit].costGold) + " gold a wave";
                shownUnit[i] = unit; shownState[i] = stateNow; shownHp[i] = hp;
            }
            string why = "";
            for (int i = 0; i < fuseReason.Length && why.Length == 0; i++)
                if (!string.IsNullOrEmpty(fuseReason[i])) why = "Fuse: " + fuseReason[i];
            if (why != shownFuseNote)
            {
                fuseNote.text = why;
                fuseNote.EnableInClassList("hidden", why.Length == 0);
                shownFuseNote = why;
            }
            int waiting = 0;
            for (int u = 0; u < p.HeldBack.Length; u++) waiting += p.HeldBack[u];
            if (inactive != shownInactive || waiting != shownWaiting)
            {
                note.EnableInClassList("hidden", inactive == 0 && waiting == 0);
                string text = inactive == 0 ? ""
                    : inactive == 1 ? "1 slot has no recruit: your town has too few people."
                    : inactive + " slots have no recruit: your town has too few people.";
                if (waiting > 0)
                    text = (waiting == 1 ? "1 recruit waiting" : waiting + " recruits waiting") + " \u2014 not enough workers"
                        + (text.Length > 0 ? "\n" + text : "");
                note.text = text;
                shownInactive = inactive;
                shownWaiting = waiting;
            }
        }

        // The slot's Fuse button (shown with two matching tokens elsewhere once the town has a Smithy; disabled, with
        // the reason in the board's fuse note, when it cannot fuse now) and its forge bar.
        void RefreshFusion(MatchState s, GameDefs d, int i, int unit)
        {
            int player = runner.HumanPlayer;
            var tp = s.Tech != null && s.Tech.Players != null ? s.Tech.Players[player] : null;
            bool forging = Fusion.Forging(s, player, i);
            if (forging && tp != null)
                slotForge[i].style.width = Length.Percent(tp.ForgeTotal > 0 ? 100f * tp.ForgeTicks / tp.ForgeTotal : 100f);
            bool show = unit >= 0 && !forging && Board.Matches(s, player, i) >= 2 && HasSmithy(s, d, player);
            var r = show ? Fusion.Check(s, d, player, i) : TechResult.Unknown;
            int key = show ? 1 + (int)r : 0;
            if (key == shownFuse[i]) return;
            shownFuse[i] = key;
            var b = slotFuse[i];
            b.EnableInClassList("hidden", !show);
            b.SetEnabled(show && r == TechResult.Ok);
            int need = 0;
            if (r == TechResult.NeedsSmithyLevel && d.tech != null && d.tech.fuseSmithyLevel != null)
            {
                int star = Board.Star(s, player, i);
                if (star < d.tech.fuseSmithyLevel.Count) need = d.tech.fuseSmithyLevel[star];
            }
            string reason = !show || r == TechResult.Ok ? "" : BuyPanel.Reason(r, s, d, player, 0, new TechPrice(), need);
            b.tooltip = !show ? "" : r == TechResult.Ok ? "Fuse three into one stronger token" : reason;
            fuseReason[i] = reason;
        }

        // Whether the player owns a Smithy at all (built or being built).
        static bool HasSmithy(MatchState s, GameDefs d, int player)
        {
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner == player && d.buildings[b.Def].id == Fusion.SmithyId) return true;
            }
            return false;
        }

        void RefreshTraits(MatchState s, GameDefs d, PlayerState p)
        {
            for (int t = 0; t < d.traits.Count; t++)
            {
                var trait = d.traits[t];
                int count = 0;
                for (int i = 0; i < p.BoardSlots.Length; i++)
                {
                    int u = p.BoardSlots[i];
                    if (p.SlotActive[i] && u >= 0 && u < d.units.Count && d.units[u].traits.Contains(trait.id)) count++;
                }
                if (count == shownTrait[t]) continue;
                shownTrait[t] = count;
                traitCounts[t].text = count.ToString();
                int percent = 0;
                var steps = traitSteps[t];
                for (int k = 0; k < steps.Count; k++)
                {
                    bool reached = count >= trait.thresholds[k];
                    steps[k].EnableInClassList("reached", reached);
                    if (reached) percent = Mathf.Max(percent, trait.percents[k]);
                }
                traitBonus[t].text = percent > 0 ? "+" + percent + "% " + TraitStatName(trait.stat) : TraitStatName(trait.stat);
                traitBonus[t].EnableInClassList("active", percent > 0);
                traitCounts[t].parent.EnableInClassList("active", percent > 0);
            }
        }

        void RefreshCost(MatchState s, GameDefs d, PlayerState p)
        {
            var f = WaveForecast.For(s, d, runner.HumanPlayer);
            bool foodShort = p.Food < f.WantedFood * 1000L, goldShort = p.Gold < f.WantedGold * 1000L;
            int key = f.Wanted * 1000000 + f.WantedFood * 1000 + f.WantedGold + (foodShort ? 1 << 30 : 0) + (goldShort ? 1 << 29 : 0);
            if (key == shownCostKey) return;
            shownCostKey = key;
            costUnits.text = f.Wanted == 1 ? "1 recruit" : f.Wanted + " recruits";
            costFood.text = f.WantedFood.ToString();
            costGold.text = f.WantedGold.ToString();
            costFood.EnableInClassList("short", foodShort);
            costGold.EnableInClassList("short", goldShort);
        }

        static string TraitStatName(string stat)
        {
            switch (stat)
            {
                case "Hp": return "health";
                case "Damage": return "damage";
                case "AttackSpeed": return "attack speed";
                default: return stat.ToLowerInvariant();
            }
        }
    }
}
