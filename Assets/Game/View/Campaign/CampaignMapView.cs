using System;
using System.Collections.Generic;
using AgeOfVillages.Sim.Campaign;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The campaign's war table on the screen: the model (<see cref="WarTable"/>) fills the frame, and over it lie one
    /// button a region (what can be attacked carries a gunsight seal, what is sealed a padlock, capitals a star), name
    /// tags, a legend, a compass and a tooltip. The wheel zooms, a drag moves the table, the region under the pointer
    /// stands up, a click picks it. The marks follow the table as it moves; at the Low graphics level nothing moves
    /// unless the player moves it.
    /// </summary>
    public sealed partial class CampaignMapView : VisualElement
    {
        /// <summary>A rival's march to show for a moment after the turn ends.</summary>
        public struct Move { public int From, To, Faction; }

        /// <summary>No easing and no waiting: the land is ready when the map opens and every change shows at once. On by
        /// default in batch mode, where no one is watching.</summary>
        [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
        public static bool Instant = Application.isBatchMode;

        const float PlateBox = 44f, MovesShown = 4f;
        const float PriceHeight = 25f, PriceWidth = 84f, LesserNamesAt = 1.35f;

        readonly CampaignDefs defs;
        readonly CampaignGame game;
        readonly Action<int> onPick;
        readonly Func<int, string> nameOf, tipOf, blockOf;
        readonly Func<int, bool> hiddenOf;
        readonly VisualElement viewport, content, markers, labelLayer, legend, tip;
        readonly Label tipTitle, tipBody, price, reach;
        readonly List<Button> plates = new List<Button>();
        readonly List<Label> labels = new List<Label>();
        readonly List<Label> legendCounts = new List<Label>();
        readonly List<int> legendFactions = new List<int>();
        readonly List<Move> moveList = new List<Move>();
        readonly List<Rect> placed = new List<Rect>();
        readonly List<WarTable.Arrow> arrows = new List<WarTable.Arrow>();
        readonly float[] labelWidth, labelSize;
        readonly Rect[] flags;
        readonly int[] order, state;
        readonly long[] orderKeys;
        readonly bool[] canAttack, borders;
        readonly Vector2[] spots;

        readonly List<WarTable.Beat> beats = new List<WarTable.Beat>();
        readonly Label caption;
        WarTable table;
        Action afterShow;
        RenderTexture shown;
        int selected = -1, tipFor = -1;
        bool tipFromNav, movesGone = true, pressed, dragged, labelsMeasured, tableReady;
        float width, height, movesAt, lastFrame = -1f;
        Vector2 pressedAt;
        bool still;
        VisualElement lastNav;

        public CampaignMapView(CampaignDefs defs, CampaignGame game, Action<int> onPick, Func<int, string> nameOf = null,
            Func<int, string> tipOf = null, Func<int, string> blockOf = null)
        {
            this.defs = defs;
            this.game = game;
            this.onPick = onPick;
            this.nameOf = nameOf ?? (i => defs.Territories[i].Id);
            this.tipOf = tipOf;
            this.blockOf = blockOf;
            hiddenOf = i => game.Owner(i) < 0 && defs.Territories[i].Unknown && !game.IsDiscovered(i);
            int n = defs.Territories.Count;
            labelWidth = new float[n]; labelSize = new float[n]; flags = new Rect[n]; spots = new Vector2[n];
            order = new int[n]; orderKeys = new long[n]; state = new int[n];
            canAttack = new bool[n]; borders = new bool[n];
            for (int i = 0; i < n; i++) state[i] = int.MinValue;

            name = "campaign-map-view";
            AddToClassList("campaign-map-view");
            MakeTable();

            viewport = MenuUi.Box("campaign-map-viewport", this, "campaign-map-viewport");
            content = MenuUi.Box("campaign-map-content campaign-map-layer fe-bleed", viewport, "campaign-map-content");
            links = new Layer(PaintLinks); content.Add(links);
            markers = MenuUi.Box("campaign-map-layer campaign-markers fe-bleed", content, "campaign-markers");
            markers.pickingMode = PickingMode.Ignore;
            labelLayer = MenuUi.Box("campaign-map-layer fe-bleed", content, "campaign-plate-names");
            labelLayer.pickingMode = PickingMode.Ignore;
            BuildPlates();
            price = MenuUi.Text("", "campaign-price fe-bleed hidden", labelLayer, "campaign-price");

            viewport.Add(new InnerShade());

            // Over the table, fixed to the frame: the zoom buttons, the legend and the tooltip. (The compass is drawn on the chart.)
            var tools = MenuUi.Box("campaign-map-tools", this, "campaign-map-tools");
            tools.pickingMode = PickingMode.Ignore;
            tools.Add(MenuTip.On(FrontendUi.Button("campaign-zoom-in", "+", () => ZoomBy(1.35f), false, "campaign-zoom"), "Closer", "The wheel zooms too; drag to move the table."));
            tools.Add(MenuTip.On(FrontendUi.Button("campaign-zoom-all", "Whole map", () => ZoomBy(0.01f), false, "campaign-zoom campaign-zoom--all"), "The whole chart", "Drag, the arrow keys or WASD move the view; the wheel zooms."));
            tools.Add(MenuTip.On(FrontendUi.Button("campaign-zoom-out", "-", () => ZoomBy(1f / 1.35f), false, "campaign-zoom"), "Further out", "The wheel zooms too; drag to move the table."));
            legend = MenuUi.Box("campaign-legend", this, "campaign-legend");
            legend.pickingMode = PickingMode.Ignore;
            BuildLegend();
            reach = MenuUi.Text("", "campaign-legend__reach", legend, "campaign-legend-reach");
            // The key to the symbols, just above the owners.
            key = MenuUi.Box("campaign-key", this, "campaign-key");
            key.pickingMode = PickingMode.Ignore;
            KeyChip("Capital", true, false, false); KeyChip("Can attack", false, true, false); KeyChip("Closed", false, false, true); KeyChip("Unknown", false, false, false, true);
            tip = MenuUi.Box("campaign-tip hidden", this, "campaign-map-tip");
            tip.pickingMode = PickingMode.Ignore;
            tipTitle = MenuUi.Text("", "campaign-tip__title", tip, "campaign-map-tip-title");
            tipBody = MenuUi.Text("", "campaign-tip__body", tip, "campaign-map-tip-body");

            caption = MenuUi.Text("", "campaign-map-caption hidden", this, "campaign-map-caption");
            caption.pickingMode = PickingMode.Ignore;
            var c = caption.style;
            c.position = Position.Absolute; c.top = 16f; c.left = Length.Percent(50f); c.translate = new Translate(Length.Percent(-50f), 0f);
            c.paddingLeft = c.paddingRight = 16f; c.paddingTop = c.paddingBottom = 6f;
            c.fontSize = 16f; c.unityFontStyleAndWeight = FontStyle.Bold; c.color = new Color(1f, 0.95f, 0.82f); c.backgroundColor = new Color(0.10f, 0.06f, 0.03f, 0.86f);
            c.borderTopLeftRadius = c.borderTopRightRadius = c.borderBottomLeftRadius = c.borderBottomRightRadius = 5f;

            viewport.RegisterCallback<GeometryChangedEvent>(_ => Place());
            viewport.RegisterCallback<WheelEvent>(OnWheel);
            viewport.RegisterCallback<PointerDownEvent>(OnDown);
            viewport.RegisterCallback<PointerMoveEvent>(OnMove);
            viewport.RegisterCallback<PointerLeaveEvent>(_ => pointerAt = new Vector2(-1f, -1f));
            viewport.RegisterCallback<PointerUpEvent>(OnUp);
            viewport.RegisterCallback<PointerLeaveEvent>(_ => { if (!tipFromNav && !pressed) HideTip(); });
            viewport.RegisterCallback<PointerCaptureOutEvent>(_ => { pressed = false; });
            // The table's pictures and meshes live only as long as the map is on a screen.
            RegisterCallback<DetachFromPanelEvent>(_ => DropTable());
            RegisterCallback<AttachToPanelEvent>(_ => { if (table == null) { MakeTable(); Refresh(); } });
            schedule.Execute(Tick).Every(1);
            Refresh();
        }

        void MakeTable()
        {
            int n = defs.Territories.Count;
            var people = new string[defs.Factions.Count];
            for (int f = 0; f < people.Length; f++) people[f] = defs.Factions[f].Id;
            var percent = new Vector2[n]; var links = new int[n][];
            for (int i = 0; i < n; i++) { percent[i] = new Vector2(defs.Territories[i].X, defs.Territories[i].Y); links[i] = defs.Territories[i].Links; }
            table = new WarTable(people, game.Player, percent, links, game.Spire, GraphicsQuality.Current == GraphicsQuality.Level.Low, Instant);
            tableReady = false;
        }

        void DropTable()
        {
            if (table == null) return;
            content.style.backgroundImage = StyleKeyword.None;
            shown = null;
            table.Dispose();
            table = null;
        }

        /// <summary>The model itself (pictures and tests set its hour and read whether it is ready).</summary>
        public WarTable Table { get { return table; } }

        /// <summary>A layer over the map that draws itself and never takes the pointer.</summary>
        sealed class Layer : VisualElement
        {
            public Layer(Action<MeshGenerationContext> paint)
            {
                pickingMode = PickingMode.Ignore;
                AddToClassList("campaign-map-layer");
                generateVisualContent += paint;
            }
        }

        // Names are lettered straight onto the map, outlined, so that they cover as little of it as they can.
        static void Plain(Label l)
        {
            var s = l.style;
            s.fontSize = 14f;
            s.unityTextOutlineColor = new Color(0.07f, 0.04f, 0.02f, 1f); s.unityTextOutlineWidth = 1.2f;
            s.textShadow = new TextShadow { offset = new Vector2(0f, 1.5f), blurRadius = 3f, color = new Color(0f, 0f, 0f, 0.9f) };
        }

        void BuildPlates()
        {
            for (int i = 0; i < defs.Territories.Count; i++)
            {
                int index = i;
                var t = defs.Territories[i];
                var b = FrontendUi.Card("campaign-marker-" + t.Id, "campaign-plate fe-bleed", () => onPick?.Invoke(index));
                b.userData = index;
                b.style.left = 0f; b.style.top = 0f;
                b.usageHints = UsageHints.DynamicTransform;
                b.generateVisualContent += ctx => PaintPlate(ctx, index);
                b.RegisterCallback<PointerEnterEvent>(_ => { tipFromNav = false; ShowTip(index); });
                b.RegisterCallback<PointerLeaveEvent>(_ => { if (tipFor == index) HideTip(); });
                plates.Add(b);
                markers.Add(b);

                var l = MenuUi.Text(nameOf(i), "campaign-plate-name fe-bleed", labelLayer, "campaign-name-" + t.Id);
                Plain(l);
                l.style.left = 0f; l.style.top = 0f;
                l.usageHints = UsageHints.DynamicTransform;
                labels.Add(l);
                var badge = MenuUi.Text("", "campaign-badge fe-bleed", labelLayer, "campaign-badge-" + t.Id);
                badge.style.left = 0f; badge.style.top = 0f; badge.usageHints = UsageHints.DynamicTransform;
                badges.Add(badge);
            }
        }

        readonly List<Label> badges = new List<Label>();
        Layer links;
        VisualElement viewBox, viewPicture;

        /// <summary>Shows the picked region, as the table sees it, in a box of the screen's panel (kept in step as the view moves).</summary>
        public void ShowPickedIn(VisualElement box, VisualElement picture) { viewBox = box; viewPicture = picture; PlaceView(); }

        void PlaceView()
        {
            if (viewBox == null || viewPicture == null || viewBox.panel == null || selected < 0 || table == null || table.Picture == null || width <= 1f) return;
            float bw = viewBox.resolvedStyle.width, bh = viewBox.resolvedStyle.height;
            if (float.IsNaN(bw) || bw < 4f) return;
            const float k = 1.7f;
            viewPicture.style.backgroundImage = new StyleBackground(Background.FromRenderTexture(table.Picture));
            viewPicture.style.width = width * k; viewPicture.style.height = height * k;
            viewPicture.style.left = bw * 0.5f - spots[selected].x * k; viewPicture.style.top = bh * 0.5f - spots[selected].y * k;
        }

        /// <summary>The strength a region would meet an attack with, as its badge shows it.</summary>
        int Defence(int i)
        {
            int p = game.Player;
            var battle = game.MakeBattle(p, i, 0, game.State.Factions[p].Helper, -1);
            game.Strength(battle, out _, out int defend);
            return defend;
        }

        // ---------------- The legend ----------------

        void BuildLegend()
        {
            int p = game.Player;
            LegendChip(p, true);
            for (int f = 0; f < defs.Factions.Count; f++) if (f != p) LegendChip(f, false);
            LegendChip(-1, false);
        }

        VisualElement key;

        void KeyChip(string words, bool capital, bool attack, bool shut, bool unknown = false)
        {
            var chip = MenuUi.Box("campaign-legend__chip", key);
            var sign = new Layer(ctx => { var r = ctx.visualElement.contentRect; if (unknown) { Hatched(ctx.painter2D, new Rect(r.center.x - 10f, r.center.y - 8f, 20f, 16f)); return; } Symbol(ctx.painter2D, r.center + new Vector2(capital ? 15f : 0f, 1f), new Color(0.75f, 0.70f, 0.60f), true, capital, attack, shut); });
            sign.RemoveFromClassList("campaign-map-layer");
            sign.AddToClassList("campaign-key__sign");
            chip.Add(sign);
            MenuUi.Text(words, "campaign-legend__text", chip);
        }

        void LegendChip(int faction, bool mine)
        {
            string id = faction < 0 ? "none" : defs.Factions[faction].Id;
            var chip = MenuUi.Box("campaign-legend__chip" + (mine ? " campaign-legend__chip--mine" : ""), legend, "campaign-legend-" + id);
            var swatch = new Layer(ctx => PaintSwatch(ctx, faction, mine));
            swatch.RemoveFromClassList("campaign-map-layer");
            swatch.AddToClassList("campaign-legend__swatch");
            chip.Add(swatch);
            legendCounts.Add(MenuUi.Text("", "campaign-legend__text", chip, "campaign-legend-count-" + id));
            legendFactions.Add(faction);
        }

        /// <summary>How much of the map's right side lies under the screen's panel: the chart, the names and the legend keep clear of it.</summary>
        public float Covered { get { return covered; } set { covered = value; Place(); } }
        float covered;
        float Free { get { return Mathf.Max(200f, width - covered); } }

        /// <summary>The words a legend chip shows for a faction (tests and the screen read it).</summary>
        public Func<int, string> FactionName;

        void RefreshLegend()
        {
            int p = game.Player, unheld = 0, open = 0;
            for (int i = 0; i < defs.Territories.Count; i++) { if (game.Owner(i) < 0) unheld++; if (canAttack[i]) open++; }
            for (int k = 0; k < legendCounts.Count; k++)
            {
                int f = legendFactions[k];
                string words;
                if (f < 0) words = "Unclaimed  " + unheld;
                else
                {
                    string who = FactionName != null ? FactionName(f) : defs.Factions[f].Id;
                    if (who.StartsWith("The ", StringComparison.Ordinal)) who = who.Substring(4);
                    words = (f == p ? "You: " : "") + who + "  " + game.Held(f);
                }
                if (legendCounts[k].text != words) legendCounts[k].text = words;
                legendCounts[k].parent.EnableInClassList("campaign-legend__chip--out", f >= 0 && game.Held(f) == 0);
                // The Elder Pact is on the legend only once it is on the map.
                legendCounts[k].parent.style.display = f >= 0 && game.IsElder(f) && !game.ElderEntered ? DisplayStyle.None : DisplayStyle.Flex;
            }
            string line;
            if (game.Over) line = "";
            else if (open > 0) line = open + (open == 1 ? " land" : " lands") + " in reach, " + game.AttackFoodCost(p) + " food each";
            else
            {
                // Nothing can be attacked: say why, in the words the region panel uses.
                line = "";
                if (blockOf != null)
                    for (int i = 0; i < defs.Territories.Count && line.Length == 0; i++)
                        if (borders[i] && game.Owner(i) != p && !game.SpineLocked(i, out _)) line = blockOf(i) ?? "";
            }
            if (reach.text != line) reach.text = line;
            reach.EnableInClassList("hidden", line.Length == 0);
        }

        // ---------------- State ----------------

        /// <summary>Re-reads holders, forts, seals and what can be attacked, and redraws only what changed.</summary>
        public void Refresh()
        {
            int p = game.Player, n = defs.Territories.Count;
            still = GraphicsQuality.Current == GraphicsQuality.Level.Low; // read here, not every frame
            bool changed = false;
            for (int i = 0; i < n; i++)
            {
                var t = defs.Territories[i];
                int owner = game.Owner(i);
                borders[i] = owner != p && game.Reaches(i);
                canAttack[i] = borders[i] && !game.Over && blockOf != null && blockOf(i) == null;
                bool unseen = hiddenOf(i);
                badges[i].EnableInClassList("hidden", unseen || game.Over);
                if (!unseen && !game.Over) { string d = Defence(i).ToString(); if (badges[i].text != d) badges[i].text = d; }
                bool hidden = hiddenOf(i), locked = owner != p && game.SpineLocked(i, out _);
                int s = (owner + 2) | (game.FortLevel(i) << 4) | (i == selected ? 1 << 8 : 0) | (hidden ? 1 << 10 : 0)
                    | (locked ? 1 << 11 : 0) | (canAttack[i] ? 1 << 12 : 0) | (owner == p ? 1 << 13 : 0);
                var b = plates[i];
                if (s != state[i])
                {
                    state[i] = s;
                    changed = true;
                    b.MarkDirtyRepaint();
                    b.EnableInClassList("campaign-plate--selected", i == selected);
                    b.EnableInClassList("campaign-plate--mine", owner == p);
                    labels[i].EnableInClassList("campaign-plate-name--mine", owner == p);
                    labels[i].EnableInClassList("campaign-plate-name--picked", i == selected);
                    labels[i].EnableInClassList("campaign-plate-name--quiet", owner == p && i != selected && !t.Capital);
                    labels[i].style.color = owner == p ? BrassLight : Cream;
                }
                b.EnableInClassList("campaign-plate--dim", owner != p && !borders[i] && i != selected);
                if (table == null) continue;
                table.Set(i, new WarRegion { Holder = owner, Fort = game.FortLevel(i), Capital = t.Capital, Unknown = hidden, Blight = game.BlightOf(i) / 100f });
                table.InReach(i, canAttack[i]);
                table.Threaten(i, false);
            }
            if (table != null && !game.Over)
                for (int f = 0; f < defs.Factions.Count; f++) { int aim = game.IntentOf(f); if (aim >= 0 && game.Owner(aim) == p) table.Threaten(aim, true); }
            if (table != null) table.Selected = selected;
            RefreshLegend();
            LayArrows();
            if (changed) Place();
            if (tipFor >= 0) ShowTip(tipFor);
        }

        /// <summary>Highlights one region (-1 for none) and lights its neighbours and the trails to them.</summary>
        public void Select(int territory)
        {
            selected = territory;
            // With nothing moving (Low graphics) the rivals' arrows stay until the player picks a region.
            if (still && moveList.Count > 0) ShowMoves(null);
            Refresh();
            if (table != null && territory >= 0) table.LookAt(territory);
        }

        public int Selected { get { return selected; } }

        /// <summary>True when the player can attack this region now (it carries the gunsight seal).</summary>
        public bool CanAttack(int territory) { return territory >= 0 && territory < canAttack.Length && canAttack[territory]; }

        /// <summary>How far the map is zoomed in: 1 shows all of it.</summary>
        public float Zoom { get { return table != null ? table.Zoom : 1f; } }

        /// <summary>The rivals' marches of the turn just ended: drawn as arrows that fade after a few seconds.</summary>
        public void ShowMoves(IReadOnlyList<Move> list)
        {
            moveList.Clear();
            AddMoves(list);
        }

        /// <summary>More marches of the same turn (a battle interrupted it): added to the ones on show.</summary>
        public void AddMoves(IReadOnlyList<Move> list)
        {
            if (list != null) for (int i = 0; i < list.Count; i++) moveList.Add(list[i]);
            movesGone = moveList.Count == 0;
            movesAt = ViewClock.Time;
            LayArrows();
        }

        /// <summary>The marches on show right now.</summary>
        public int MovesShownCount { get { return moveList.Count; } }

        // The arrows on the table: the rivals' marches of the turn just ended, and the player's way into the picked region.
        void LayArrows()
        {
            if (table == null) return;
            arrows.Clear();
            if (!movesGone)
                foreach (var m in moveList)
                    if (m.From >= 0 && m.To >= 0 && m.Faction >= 0) arrows.Add(new WarTable.Arrow { From = m.From, To = m.To, Colour = WarTowns.Tint(defs.Factions[m.Faction].Id), Width = 0.7f });
            // Where each rival has set its eyes for the next turn: faint, and gone while this turn's marches are shown.
            if (!game.Over && !Playing)
                for (int f = 0; f < defs.Factions.Count; f++)
                {
                    int aim = game.IntentOf(f);
                    if (aim < 0) continue;
                    var tint = WarTowns.Tint(defs.Factions[f].Id); tint.a = (byte)(game.Owner(aim) == game.Player ? 190 : 120);
                    arrows.Add(new WarTable.Arrow { From = GateOf(f, aim), To = aim, Colour = tint, Width = 0.55f });
                }
            int from = selected >= 0 && canAttack[selected] ? Gate(selected) : -1;
            if (from >= 0) arrows.Add(new WarTable.Arrow { From = from, To = selected, Colour = new Color32(0xE8, 0x36, 0x1E, 245), Width = 0.95f });
            table.SetArrows(arrows);
        }

        // ---------------- The marches on show ----------------

        /// <summary>
        /// Shows these moves on the table one after another before the map settles into what the rules say now; call it
        /// before <see cref="Refresh"/>. <paramref name="done"/> runs when the last one is over or the player skips.
        /// False when nothing is shown (no moves, or <see cref="Instant"/>): then the caller carries on at once.
        /// </summary>
        public bool Play(IReadOnlyList<WarTable.Beat> list, Action done)
        {
            if (Instant || table == null || list == null || list.Count == 0) return false;
            beats.Clear(); beats.AddRange(list);
            table.Play(beats);
            afterShow = done;
            return true;
        }

        /// <summary>True while a turn's marches are being shown.</summary>
        public bool Playing { get { return afterShow != null; } }

        /// <summary>Jumps to the end of the marches on show. True when there was something to skip.</summary>
        public bool Skip()
        {
            if (!Playing) return false;
            if (table != null) table.EndShow();
            EndPlay();
            return true;
        }

        void EndPlay()
        {
            var next = afterShow;
            afterShow = null;
            caption.AddToClassList("hidden");
            LayArrows(); PlaceMarks();
            next?.Invoke();
        }

        // The region of a nation from which it would march on this one, or its capital.
        int GateOf(int faction, int target)
        {
            var links = defs.Territories[target].Links;
            for (int k = 0; k < links.Length; k++) if (game.Owner(links[k]) == faction) return links[k];
            return game.Capital(faction);
        }

        // Every frame: the table moves on and is drawn, and whatever lies over it follows.
        void Tick()
        {
            float now = ViewClock.Time, dt = lastFrame < 0f ? 0f : Mathf.Clamp(now - lastFrame, 0f, 0.1f);
            lastFrame = now;
            if (table != null)
            {
                table.Hover = tipFor;
                table.Frame(now, dt, Instant);
                if (table.Ready && !tableReady)
                {
                    tableReady = true; LayArrows(); Place();
                    // It opens close up, on the player's own lands; the wheel or Whole map shows all of it.
                    table.ZoomTo(2.1f, new Vector2(Free * 0.5f / Mathf.Max(1f, width), 0.48f));
                    table.LookAt(game.Capital(game.Player));
                    if (Instant) { table.Settle(); Place(); }
                }
                Pan(dt);
                if (shown != table.Picture && table.Ready)
                {
                    shown = table.Picture;
                    content.style.backgroundImage = shown != null ? new StyleBackground(Background.FromRenderTexture(shown)) : new StyleBackground(StyleKeyword.None);
                }
                if (table.Moved) PlaceMarks();
                if (Playing)
                {
                    string words = table.ShowCaption;
                    caption.EnableInClassList("hidden", string.IsNullOrEmpty(words));
                    if (!string.IsNullOrEmpty(words) && caption.text != words) { caption.text = words; if (table.Zoom > 1.05f && table.ShowAt >= 0) table.LookAt(table.ShowAt); }
                    if (!table.ShowRunning) EndPlay();
                }
            }
            if (!movesGone && !still && (now - movesAt > MovesShown || now < movesAt)) { movesGone = true; LayArrows(); }
            // The keyboard's focus ring landing on a plate shows its tooltip, as the pointer does.
            var nav = FrontendUi.Nav != null ? FrontendUi.Nav.Current : null;
            if (!ReferenceEquals(nav, lastNav))
            {
                lastNav = nav;
                if (nav != null && nav.parent == markers && nav.userData is int index)
                {
                    if (tipFor != index) { tipFromNav = true; Reveal(index); ShowTip(index); }
                }
                else if (tipFromNav) HideTip();
            }
        }

        // ---------------- Zoom and pan ----------------

        Vector2 pointerAt = new Vector2(-1f, -1f);

        // The arrow keys and WASD move the view, and so does the pointer resting at the frame's edge.
        void Pan(float dt)
        {
            if (table == null || !table.Ready || dt <= 0f || Playing) return;
            var move = Vector2.zero;
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null)
            {
                if (kb.leftArrowKey.isPressed || kb.aKey.isPressed) move.x -= 1f;
                if (kb.rightArrowKey.isPressed || kb.dKey.isPressed) move.x += 1f;
                if (kb.upArrowKey.isPressed || kb.wKey.isPressed) move.y -= 1f;
                if (kb.downArrowKey.isPressed || kb.sKey.isPressed) move.y += 1f;
            }
            if (!pressed && pointerAt.x >= 0f && Application.isFocused)
            {
                const float edge = 14f;
                if (pointerAt.x < edge) move.x -= 1f; else if (pointerAt.x > Free - edge && pointerAt.x < Free) move.x += 1f;
                if (pointerAt.y < edge) move.y -= 1f; else if (pointerAt.y > height - edge) move.y += 1f;
            }
            if (move == Vector2.zero) return;
            table.PanBy(move.normalized * dt * 0.55f);
        }

        float PlateX(int i) { return spots[i].x; }
        float PlateY(int i) { return spots[i].y; }

        // The frame's size changed, or what the marks show did.
        void Place()
        {
            float vw = viewport.resolvedStyle.width, vh = viewport.resolvedStyle.height;
            if (float.IsNaN(vw) || float.IsNaN(vh) || vw < 4f || vh < 4f || panel == null) return;
            width = vw; height = vh;
            if (table == null) return;
            float k = panel.scaledPixelsPerPoint;
            if (float.IsNaN(k) || k <= 0f) k = 1f;
            legend.style.left = caption.style.left = key.style.left = Free * 0.5f;
            legend.style.maxWidth = Free - 24f;
            table.Inset(covered / vw, 14f / vh);
            table.Resize(Mathf.RoundToInt(vw * k), Mathf.RoundToInt(vh * k));
            if (Instant) table.Frame(ViewClock.Time, 0f, true);
            PlaceMarks();
        }

        // Puts every region's button, name and price where the table shows it.
        void PlaceMarks()
        {
            if (width <= 1f || table == null) return;
            for (int i = 0; i < plates.Count; i++)
            {
                var at = table.Project(table.Site(i));
                spots[i] = new Vector2(at.x * width, at.y * height);
                plates[i].style.translate = new Translate(spots[i].x - PlateBox * 0.5f, spots[i].y - PlateBox * 0.5f);
                badges[i].style.translate = new Translate(spots[i].x + 9f, spots[i].y - 25f);
            }
            PlaceLabels();
            links?.MarkDirtyRepaint();
            PlaceView();
            if (tipFor >= 0) PlaceTip();
        }

        /// <summary>Zooms in or out about a point of the frame (its middle when none is given).</summary>
        public void ZoomBy(float factor, Vector2? about = null)
        {
            if (table == null) return;
            var m = about.HasValue && width > 1f ? new Vector2(about.Value.x / width, about.Value.y / height) : new Vector2(Free * 0.5f / width, 0.48f);
            table.ZoomTo(table.Zoom * factor, m);
            if (Instant) Place();
        }

        // Brings a region into view (the keyboard's focus landed on it while the map is zoomed in).
        void Reveal(int i)
        {
            if (table == null || width <= 1f) return;
            float x = PlateX(i), y = PlateY(i);
            if (x > 60f && x < Free - 60f && y > 60f && y < height - 60f) return;
            table.LookAt(i);
        }

        Vector2 Share(Vector2 panelPoint) { var p = viewport.WorldToLocal(panelPoint); return new Vector2(p.x / Mathf.Max(1f, width), p.y / Mathf.Max(1f, height)); }

        void OnWheel(WheelEvent e)
        {
            float f = Mathf.Clamp(Mathf.Exp(-e.delta.y * 0.12f), 0.6f, 1.6f);
            ZoomBy(f, viewport.WorldToLocal(e.mousePosition));
            e.StopPropagation();
        }

        void OnDown(PointerDownEvent e)
        {
            if (Skip()) { e.StopPropagation(); return; }
            if (e.target is Button || table == null) return; // a press on a region's button picks it
            pressed = true; dragged = false;
            pressedAt = e.position;
            table.Grab(Share(e.position));
        }

        void OnMove(PointerMoveEvent e)
        {
            if (table == null) return;
            pointerAt = viewport.WorldToLocal(e.position);
            if (!pressed)
            {
                if (e.target is Button) return;
                int over = table.Pick(Share(e.position));
                if (over == tipFor && !tipFromNav) return;
                tipFromNav = false;
                if (over >= 0) ShowTip(over); else HideTip();
                return;
            }
            if ((e.pressedButtons & 7) == 0) { pressed = false; return; }
            if (!dragged)
            {
                if (((Vector2)e.position - pressedAt).sqrMagnitude < 16f) return;
                dragged = true;
                HideTip();
                viewport.CapturePointer(e.pointerId);
            }
            table.Drag(Share(e.position));
            PlaceMarks();
        }

        void OnUp(PointerUpEvent e)
        {
            bool click = pressed && !dragged;
            pressed = false;
            if (viewport.HasPointerCapture(e.pointerId)) viewport.ReleasePointer(e.pointerId);
            if (!click || table == null) return;
            int at = table.Pick(Share(e.position));
            if (at < 0) return;
            MenuSounds.Press();
            onPick?.Invoke(at);
        }

        // ---------------- Name tags ----------------

        // One name a region, lettered under its town where there is room: the picked region first, then the player's
        // capital and land, what can be attacked, capitals, and the rest; the greater the region, the larger the letters.
        // A name that would cover a flag, a town, a mark or another name moves aside, and is left out if it cannot.
        // Names of land that is neither held nor in reach wait until the map is zoomed in.
        void PlaceLabels()
        {
            if (width <= 1f || panel == null || table == null) return;
            int n = labels.Count, p = game.Player;
            if (!labelsMeasured)
            {
                for (int i = 0; i < n; i++)
                {
                    float w = labels[i].MeasureTextSize(labels[i].text, 0, MeasureMode.Undefined, 0, MeasureMode.Undefined).x;
                    if (float.IsNaN(w) || w < 4f) { w = labels[i].text.Length * 7.6f; }
                    else labelsMeasured = true;
                    labelWidth[i] = w; // at 14 points
                }
            }
            bool far = table.Zoom < LesserNamesAt;
            for (int i = 0; i < n; i++)
            {
                bool mine = game.Owner(i) == p, capital = defs.Territories[i].Capital && !hiddenOf(i);
                int rank = i == selected ? 0 : capital ? 1 : mine ? 2 : canAttack[i] ? 3 : game.Owner(i) >= 0 ? 4 : hiddenOf(i) ? 6 : 5;
                orderKeys[i] = rank * 1000L + i;
                order[i] = i;
                float size = capital ? 17f : i == selected ? 16f : defs.Territories[i].Links.Length >= 4 ? 15f : 13f;
                if (labelsMeasured && labelSize[i] != size) { labelSize[i] = size; labels[i].style.fontSize = size; labels[i].style.height = size + 6f; }
                var f = table.FlagBox(i);
                flags[i] = new Rect(f.x * width, f.y * height, f.width * width, f.height * height);
            }
            Array.Sort(orderKeys, order);
            placed.Clear();
            placed.Add(new Rect(0f, 0f, 90f, 54f)); // the zoom buttons
            var l = legend.layout;
            if (!float.IsNaN(l.width) && l.width > 1f) placed.Add(l);
            bool priced = false;
            const float r = 14f;
            for (int k = 0; k < n; k++)
            {
                int i = order[k];
                // The food an attack costs stands under the name of the picked region, and nowhere else.
                bool withPrice = false; // the price is on the card under the pointer and in the panel
                float size = labelSize[i] > 0f ? labelSize[i] : 14f;
                float w = labelWidth[i] * size / 14f + (i == selected ? 18f : 8f), h = size + 6f, cx = PlateX(i), cy = PlateY(i);
                float bw = withPrice ? Mathf.Max(w, PriceWidth) : w, bh = withPrice ? h + PriceHeight : h;
                bool done = false;
                for (int side = 0; side < 9 && !done && !(orderKeys[k] >= 6000L); side++)
                {
                    // Under the town first, then under it to one side, then beside it, then further down.
                    float x = side == 0 || side == 5 ? cx - bw * 0.5f : side == 1 || side == 6 ? cx - 8f : side == 2 || side == 7 ? cx - bw + 8f : side == 3 ? cx + r + 8f : side == 4 ? cx - r - 8f - bw : cx - bw * 0.5f;
                    float y = side < 3 ? cy + r - 1f : side < 5 ? cy - bh * 0.5f + 4f : side < 8 ? cy + r + 13f : cy + r + 26f;
                    if (cx < -20f || cx > Free + 10f || cy < -30f || cy > height + 30f) break;
                    x = Mathf.Clamp(x, 6f, Mathf.Max(6f, Free - bw - 6f));
                    if (y < 6f || y + bh > height - 6f) continue;
                    var rect = new Rect(x, y, bw, bh);
                    if (Blocked(rect, i)) continue;
                    placed.Add(rect);
                    labels[i].style.translate = new Translate(x + (bw - w) * 0.5f + 1f, y);
                    labels[i].RemoveFromClassList("hidden");
                    if (withPrice) { priced = true; PlacePrice(x + bw * 0.5f, y + h + PriceHeight * 0.5f + 1.5f); }
                    done = true;
                }
                if (!done) labels[i].AddToClassList("hidden");
            }
            if (!priced) price.AddToClassList("hidden");
        }

        bool Blocked(Rect rect, int self)
        {
            for (int j = 0; j < placed.Count; j++) if (placed[j].Overlaps(rect)) return true;
            const float half = 15f;
            for (int j = 0; j < plates.Count; j++)
            {
                if (flags[j].width > 0f && flags[j].Overlaps(rect)) return true;
                if (j == self) continue;
                float x = PlateX(j), y = PlateY(j);
                if (x + half > rect.xMin && x - half < rect.xMax && y + half > rect.yMin && y - half < rect.yMax) return true;
            }
            return false;
        }

        void PlacePrice(float x, float y)
        {
            string words = game.AttackFoodCost(game.Player) + " food";
            if (price.text != words) price.text = words;
            price.style.left = x; price.style.top = y;
            price.RemoveFromClassList("hidden");
        }

        /// <summary>A region's flag on the map, in the map's own points (empty when it flies none). Tests read it.</summary>
        public Rect FlagOnMap(int i) { return flags[i]; }

        // The player's region an attack on this one would start from (the first that borders it; a last march on the Spire
        // sets out from the capital, or from whatever land is left), or -1.
        int Gate(int target)
        {
            int p = game.Player;
            var links = defs.Territories[target].Links;
            for (int k = 0; k < links.Length; k++) if (game.Owner(links[k]) == p) return links[k];
            if (!game.Reaches(target)) return -1;
            if (game.Owner(game.Capital(p)) == p) return game.Capital(p);
            for (int i = 0; i < game.TerritoryCount; i++) if (game.Owner(i) == p) return i;
            return -1;
        }

        // ---------------- Tooltip ----------------

        /// <summary>Shows the tooltip of a region beside its plate (the pointer and the focus ring call this).</summary>
        public void ShowTip(int territory)
        {
            if (territory < 0 || territory >= plates.Count) { HideTip(); return; }
            tipFor = territory;
            string title = nameOf(territory), body = tipOf != null ? tipOf(territory) : "";
            if (tipTitle.text != title) tipTitle.text = title;
            if (tipBody.text != body) tipBody.text = body;
            tipBody.EnableInClassList("hidden", string.IsNullOrEmpty(body));
            tip.RemoveFromClassList("hidden");
            PlaceTip();
        }

        public void HideTip()
        {
            tipFor = -1;
            tipFromNav = false;
            tip.AddToClassList("hidden");
        }

        /// <summary>The region whose tooltip is up, or -1.</summary>
        public int TipFor { get { return tipFor; } }

        void PlaceTip()
        {
            float vw = viewport.resolvedStyle.width, vh = viewport.resolvedStyle.height;
            if (float.IsNaN(vw) || width <= 1f || tipFor < 0) return;
            const float w = 260f;
            vw = Free;
            // Lines of the body, counting the ones that wrap.
            int lines = 0, run = 0;
            string body = tipBody.text;
            for (int i = 0; i <= body.Length; i++)
            {
                if (i < body.Length && body[i] != '\n') { run++; continue; }
                lines += 1 + run / 37;
                run = 0;
            }
            float h = 38f + (string.IsNullOrEmpty(body) ? 0f : lines * 18f);
            float x = PlateX(tipFor), y = PlateY(tipFor);
            // A region moved out of the frame takes its tooltip with it.
            bool seen = x > -10f && x < vw + 10f && y > -10f && y < vh + 10f;
            tip.EnableInClassList("hidden", !seen);
            if (!seen) return;
            float tx = x + 34f;
            if (tx + w > vw - 6f) tx = x - 34f - w;
            tx = Mathf.Clamp(tx, 6f, Mathf.Max(6f, vw - w - 6f));
            float ty = Mathf.Clamp(y - 22f, 6f, Mathf.Max(6f, vh - h - 6f));
            // Never over the picked region: then it goes to the other side.
            if (selected >= 0 && selected != tipFor && new Rect(tx - 24f, ty - 24f, w + 48f, h + 48f).Contains(new Vector2(PlateX(selected), PlateY(selected))))
            {
                float other = tx > x ? x - 34f - w : x + 34f;
                if (other >= 6f && other + w <= vw - 6f) tx = other;
            }
            tip.style.left = tx; tip.style.top = ty;
        }
    }
}
