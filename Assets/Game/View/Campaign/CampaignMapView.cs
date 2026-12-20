using System;
using System.Collections.Generic;
using AgeOfVillages.Sim.Campaign;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The campaign's war table. The ground (<see cref="CampaignMapGround"/>) is washed in each holder's colour; over
    /// it lie dashed wagon trails, one plate a region (the holder's crest, a brass ring and a flag on the player's, a
    /// star on capitals, a dashed blank or a question mark on unheld land), paper name tags, a legend, a compass and a
    /// tooltip. The wheel zooms, a drag moves the map. Regions the player can attack this turn carry a gunsight seal
    /// and a pulsing ring, and the trails to them from the player's land are inked red.
    /// Everything is redrawn only when something changes; the pulse and the flip are stylesheet transitions, so they
    /// cost no repaint, and at the Low graphics level nothing moves at all.
    /// </summary>
    public sealed partial class CampaignMapView : VisualElement
    {
        /// <summary>A rival's march to show for a moment after the turn ends.</summary>
        public struct Move { public int From, To, Faction; }

        const float Aspect = CampaignMapGround.W / (float)CampaignMapGround.H;
        const float MaxZoom = 3f, PlateBox = 44f, PulsePeriod = 0.8f, MovesShown = 4f;
        const int LabelHeight = 20;

        readonly CampaignDefs defs;
        readonly CampaignGame game;
        readonly Action<int> onPick;
        readonly Func<int, string> nameOf, tipOf, blockOf;
        readonly Func<int, int> ownerOf;
        readonly Func<int, bool> hiddenOf;
        readonly CampaignMapGround ground;
        readonly VisualElement viewport, content, markers, pulses, labelLayer, legend, tip;
        readonly Layer trails, moves;
        readonly Label tipTitle, tipBody, price, reach;
        readonly List<Button> plates = new List<Button>();
        readonly List<VisualElement> rings = new List<VisualElement>();
        readonly List<Label> labels = new List<Label>();
        readonly List<Label> legendCounts = new List<Label>();
        readonly List<int> legendFactions = new List<int>();
        readonly List<Move> moveList = new List<Move>();
        readonly List<Rect> placed = new List<Rect>();
        readonly float[] labelWidth;
        readonly int[] order, state, lastOwner;
        readonly long[] orderKeys;
        readonly bool[] canAttack, borders, flipping;

        int selected = -1, tipFor = -1;
        bool tipFromNav, pulseOut, anyFlip, movesGone = true, dragging, dragged, labelsMeasured;
        float zoom = 1f, left, top, width, height, flipAt, movesAt;
        Vector2 dragFrom, dragOrigin;
        Rect priceRect;
        bool priceOn, still;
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
            ownerOf = game.Owner;
            hiddenOf = i => defs.Territories[i].Unknown && !game.IsDiscovered(i);
            int n = defs.Territories.Count;
            labelWidth = new float[n];
            order = new int[n]; orderKeys = new long[n]; state = new int[n]; lastOwner = new int[n];
            canAttack = new bool[n]; borders = new bool[n]; flipping = new bool[n];
            for (int i = 0; i < n; i++) { lastOwner[i] = int.MinValue; state[i] = int.MinValue; }

            name = "campaign-map-view";
            AddToClassList("campaign-map-view");
            ground = CampaignMapGround.For(defs, game.Lesson ? null : LoadPicture()); // the training map is drawn, the race has its picture

            viewport = MenuUi.Box("campaign-map-viewport", this, "campaign-map-viewport");
            content = MenuUi.Box("campaign-map-content fe-bleed", viewport, "campaign-map-content");
            content.style.backgroundImage = new StyleBackground(ground.Texture);
            trails = new Layer(PaintTrails) { name = "campaign-trails" };
            trails.AddToClassList("fe-bleed");
            content.Add(trails);
            pulses = MenuUi.Box("campaign-map-layer campaign-pulses fe-bleed", content, "campaign-pulses");
            pulses.pickingMode = PickingMode.Ignore;
            moves = new Layer(PaintMoves) { name = "campaign-moves" };
            moves.AddToClassList("campaign-moves");
            moves.AddToClassList("fe-bleed");
            content.Add(moves);
            markers = MenuUi.Box("campaign-map-layer campaign-markers fe-bleed", content, "campaign-markers");
            markers.pickingMode = PickingMode.Ignore;
            labelLayer = MenuUi.Box("campaign-map-layer fe-bleed", content, "campaign-plate-names");
            labelLayer.pickingMode = PickingMode.Ignore;
            BuildPlates();
            price = MenuUi.Text("", "campaign-price fe-bleed hidden", labelLayer, "campaign-price");

            // Over the map, fixed to the frame: stitching, the compass, the zoom buttons, the legend and the tooltip.
            var stitch = MenuUi.Box("campaign-map-layer campaign-map-stitch", this);
            stitch.pickingMode = PickingMode.Ignore;
            FrontendArt.Trim(stitch);
            var compass = new Layer(PaintCompass) { name = "campaign-compass" };
            compass.AddToClassList("campaign-compass");
            Add(compass);
            var tools = MenuUi.Box("campaign-map-tools", this, "campaign-map-tools");
            tools.pickingMode = PickingMode.Ignore;
            tools.Add(FrontendUi.Button("campaign-zoom-in", "+", () => ZoomBy(1.35f), false, "campaign-zoom"));
            tools.Add(FrontendUi.Button("campaign-zoom-out", "-", () => ZoomBy(1f / 1.35f), false, "campaign-zoom"));
            MenuUi.Text("Wheel zooms, drag moves", "campaign-map-hint", tools, "campaign-map-hint");
            legend = MenuUi.Box("campaign-legend", this, "campaign-legend");
            legend.pickingMode = PickingMode.Ignore;
            BuildLegend();
            reach = MenuUi.Text("", "campaign-legend__reach", legend, "campaign-legend-reach");
            tip = MenuUi.Box("campaign-tip hidden", this, "campaign-map-tip");
            tip.pickingMode = PickingMode.Ignore;
            tipTitle = MenuUi.Text("", "campaign-tip__title", tip, "campaign-map-tip-title");
            tipBody = MenuUi.Text("", "campaign-tip__body", tip, "campaign-map-tip-body");

            viewport.RegisterCallback<GeometryChangedEvent>(_ => Place(true));
            viewport.RegisterCallback<WheelEvent>(OnWheel);
            viewport.RegisterCallback<PointerDownEvent>(OnDown);
            viewport.RegisterCallback<PointerMoveEvent>(OnMove);
            viewport.RegisterCallback<PointerUpEvent>(OnUp);
            viewport.RegisterCallback<PointerCaptureOutEvent>(_ => { dragging = false; });
            schedule.Execute(Tick).Every(100);
            Refresh();
        }

        static Texture2D LoadPicture()
        {
            try { return Resources.Load<Texture2D>("campaign-map"); }
            catch (Exception e) { Debug.LogWarning("campaign-map: " + e.Message); return null; }
        }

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

        void BuildPlates()
        {
            for (int i = 0; i < defs.Territories.Count; i++)
            {
                int index = i;
                var t = defs.Territories[i];

                var ring = MenuUi.Box("campaign-pulse fe-bleed hidden", pulses);
                ring.pickingMode = PickingMode.Ignore;
                Pin(ring, t);
                rings.Add(ring);

                var b = FrontendUi.Card("campaign-marker-" + t.Id, "campaign-plate fe-bleed", () => onPick?.Invoke(index));
                b.userData = index;
                Pin(b, t);
                b.generateVisualContent += ctx => PaintPlate(ctx, index);
                b.RegisterCallback<PointerEnterEvent>(_ => { tipFromNav = false; ShowTip(index); });
                b.RegisterCallback<PointerLeaveEvent>(_ => { if (tipFor == index) HideTip(); });
                plates.Add(b);
                markers.Add(b);

                var l = MenuUi.Text(nameOf(i), "campaign-plate-name fe-bleed", labelLayer, "campaign-name-" + t.Id);
                labels.Add(l);
            }
        }

        static void Pin(VisualElement e, TerritoryDef t)
        {
            e.style.left = Length.Percent(t.X);
            e.style.top = Length.Percent(t.Y);
            e.style.translate = new Translate(Length.Percent(-50f), Length.Percent(-50f));
        }

        // ---------------- The legend ----------------

        void BuildLegend()
        {
            int p = game.Player;
            LegendChip(p, true);
            for (int f = 0; f < defs.Factions.Count; f++) if (f != p) LegendChip(f, false);
            LegendChip(-1, false);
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
            else if (open > 0) line = open + (open == 1 ? " land" : " lands") + " in reach  -  an attack costs " + game.AttackFoodCost(p) + " food";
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
            still = GraphicsQuality.Current == GraphicsQuality.Level.Low; // read here, not ten times a second
            bool changed = false;
            ground.Paint(ownerOf, hiddenOf, p);
            for (int i = 0; i < n; i++)
            {
                var t = defs.Territories[i];
                int owner = game.Owner(i);
                borders[i] = owner != p && game.Borders(p, i);
                canAttack[i] = borders[i] && !game.Over && blockOf != null && blockOf(i) == null;
                bool near = selected >= 0 && i != selected && Array.IndexOf(defs.Territories[selected].Links, i) >= 0;
                bool hidden = owner < 0 && t.Unknown && !game.IsDiscovered(i);
                bool locked = owner != p && game.SpineLocked(i, out _);
                int s = (owner + 2) | (game.FortLevel(i) << 4) | (i == selected ? 1 << 8 : 0) | (near ? 1 << 9 : 0) | (hidden ? 1 << 10 : 0)
                    | (locked ? 1 << 11 : 0) | (canAttack[i] ? 1 << 12 : 0) | (owner == p ? 1 << 13 : 0);
                var b = plates[i];
                if (s != state[i])
                {
                    state[i] = s;
                    changed = true;
                    b.MarkDirtyRepaint();
                    b.EnableInClassList("campaign-plate--selected", i == selected);
                    b.EnableInClassList("campaign-plate--mine", owner == p);
                    b.EnableInClassList("campaign-plate--dim", owner != p && !borders[i] && i != selected);
                    rings[i].EnableInClassList("hidden", !canAttack[i]);
                    labels[i].EnableInClassList("campaign-plate-name--mine", owner == p);
                }
                else b.EnableInClassList("campaign-plate--dim", owner != p && !borders[i] && i != selected);
                // A region that changed hands flips over to its new colours.
                if (lastOwner[i] != owner)
                {
                    if (lastOwner[i] != int.MinValue && !still)
                    {
                        b.AddToClassList("campaign-plate--flip");
                        flipping[i] = true; anyFlip = true; flipAt = ViewClock.Time;
                    }
                    lastOwner[i] = owner;
                }
            }
            RefreshLegend();
            PlacePrice();
            if (changed)
            {
                trails.MarkDirtyRepaint();
                PlaceLabels();
            }
            if (tipFor >= 0) ShowTip(tipFor);
        }

        /// <summary>Highlights one region (-1 for none) and lights its neighbours and the trails to them.</summary>
        public void Select(int territory)
        {
            selected = territory;
            // With nothing moving (Low graphics) the rivals' arrows stay until the player picks a region.
            if (still && moveList.Count > 0) ShowMoves(null);
            Refresh();
        }

        public int Selected { get { return selected; } }

        /// <summary>True when the player can attack this region now (it carries the gunsight seal).</summary>
        public bool CanAttack(int territory) { return territory >= 0 && territory < canAttack.Length && canAttack[territory]; }

        /// <summary>How far the map is zoomed in: 1 shows all of it.</summary>
        public float Zoom { get { return zoom; } }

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
            moves.MarkDirtyRepaint();
            moves.RemoveFromClassList("campaign-moves--gone");
            movesGone = moveList.Count == 0;
            movesAt = ViewClock.Time;
        }

        /// <summary>The marches on show right now.</summary>
        public int MovesShownCount { get { return moveList.Count; } }

        // The pulse, the flip and the fading arrows: class changes only, read off the view clock ten times a second.
        void Tick()
        {
            float now = ViewClock.Time;
            bool wantOut = !still && ((int)(now / PulsePeriod) & 1) == 1;
            if (wantOut != pulseOut) { pulseOut = wantOut; pulses.EnableInClassList("campaign-pulses--out", pulseOut); }
            if (anyFlip && (now - flipAt > 0.04f || now < flipAt))
            {
                anyFlip = false;
                for (int i = 0; i < flipping.Length; i++)
                    if (flipping[i]) { flipping[i] = false; plates[i].RemoveFromClassList("campaign-plate--flip"); }
            }
            if (!movesGone && !still && (now - movesAt > MovesShown || now < movesAt))
            {
                movesGone = true;
                moves.AddToClassList("campaign-moves--gone");
            }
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

        float PlateX(int i) { return defs.Territories[i].X * width / 100f; }
        float PlateY(int i) { return defs.Territories[i].Y * height / 100f; }

        // Sizes the map inside its frame: at zoom 1 it fills the frame (losing at most a sliver of ice off two sides).
        void Place(bool resized)
        {
            float vw = viewport.resolvedStyle.width, vh = viewport.resolvedStyle.height;
            if (float.IsNaN(vw) || float.IsNaN(vh) || vw < 4f || vh < 4f) return;
            float contain = Mathf.Min(vw, vh * Aspect), cover = Mathf.Max(vw, vh * Aspect);
            float w = Mathf.Min(cover, contain * 1.12f) * zoom, h = w / Aspect;
            if (resized && width > 1f)
            {
                // Keep the same point in the middle when the frame or the zoom changes.
                float cx = (vw * 0.5f - left) / width, cy = (vh * 0.5f - top) / height;
                left = vw * 0.5f - cx * w; top = vh * 0.5f - cy * h;
            }
            else if (width <= 1f) { left = (vw - w) * 0.5f; top = (vh - h) * 0.5f; }
            bool sized = Mathf.Abs(w - width) > 0.01f;
            width = w; height = h;
            left = w <= vw ? (vw - w) * 0.5f : Mathf.Clamp(left, vw - w, 0f);
            top = h <= vh ? (vh - h) * 0.5f : Mathf.Clamp(top, vh - h, 0f);
            content.style.left = left; content.style.top = top;
            if (sized) { content.style.width = w; content.style.height = h; PlacePrice(); PlaceLabels(); }
            if (tipFor >= 0) PlaceTip();
        }

        /// <summary>Zooms in or out about a point of the frame (its middle when none is given).</summary>
        public void ZoomBy(float factor, Vector2? about = null)
        {
            float vw = viewport.resolvedStyle.width, vh = viewport.resolvedStyle.height;
            float z = Mathf.Clamp(zoom * factor, 1f, MaxZoom);
            if (Mathf.Approximately(z, zoom) || float.IsNaN(vw) || width <= 1f) { zoom = z; return; }
            var m = about ?? new Vector2(vw * 0.5f, vh * 0.5f);
            float nx = (m.x - left) / width, ny = (m.y - top) / height, k = z / zoom;
            zoom = z;
            // Place keeps the frame's middle; shift so the point under the pointer stays under it instead.
            float w = width * k, h = height * k;
            float wantLeft = m.x - nx * w, wantTop = m.y - ny * h;
            width = w; height = h; left = wantLeft; top = wantTop;
            content.style.width = w; content.style.height = h;
            Place(false);
            PlacePrice(); PlaceLabels();
        }

        // Brings a region into view (the keyboard's focus landed on it while the map is zoomed in).
        void Reveal(int i)
        {
            float vw = viewport.resolvedStyle.width, vh = viewport.resolvedStyle.height;
            if (float.IsNaN(vw) || width <= 1f) return;
            float x = left + PlateX(i), y = top + PlateY(i);
            if (x > 40f && x < vw - 40f && y > 40f && y < vh - 40f) return;
            left = vw * 0.5f - PlateX(i); top = vh * 0.5f - PlateY(i);
            Place(false);
        }

        void OnWheel(WheelEvent e)
        {
            float f = Mathf.Clamp(Mathf.Exp(-e.delta.y * 0.12f), 0.6f, 1.6f);
            ZoomBy(f, viewport.WorldToLocal(e.mousePosition));
            e.StopPropagation();
        }

        void OnDown(PointerDownEvent e)
        {
            if (e.target is Button) return; // a press on a plate picks it
            dragging = true; dragged = false;
            dragFrom = e.position;
            dragOrigin = new Vector2(left, top);
        }

        void OnMove(PointerMoveEvent e)
        {
            if (!dragging) return;
            if ((e.pressedButtons & 7) == 0) { dragging = false; return; }
            Vector2 d = (Vector2)e.position - dragFrom;
            if (!dragged)
            {
                if (d.sqrMagnitude < 16f) return;
                dragged = true;
                viewport.CapturePointer(e.pointerId);
            }
            left = dragOrigin.x + d.x; top = dragOrigin.y + d.y;
            Place(false);
        }

        void OnUp(PointerUpEvent e)
        {
            dragging = false;
            if (viewport.HasPointerCapture(e.pointerId)) viewport.ReleasePointer(e.pointerId);
        }

        // ---------------- Name tags ----------------

        // One paper tag a region, beside its plate where there is room: the picked region first, then the player's
        // land, what can be attacked, capitals, and the rest. A tag that would cover a plate or another tag is left
        // out until the map is zoomed in far enough to fit it.
        void PlaceLabels()
        {
            if (width <= 1f || panel == null) return;
            int n = labels.Count, p = game.Player;
            if (!labelsMeasured)
            {
                for (int i = 0; i < n; i++)
                {
                    float w = labels[i].MeasureTextSize(labels[i].text, 0, MeasureMode.Undefined, 0, MeasureMode.Undefined).x;
                    if (float.IsNaN(w) || w < 4f) { w = labels[i].text.Length * 7.6f; }
                    else labelsMeasured = true;
                    labelWidth[i] = w + 14f;
                }
            }
            for (int i = 0; i < n; i++)
            {
                int rank = i == selected ? 0 : game.Owner(i) == p ? 1 : canAttack[i] ? 2 : defs.Territories[i].Capital ? 3 : game.Owner(i) >= 0 ? 4 : 5;
                orderKeys[i] = rank * 1000L + i;
                order[i] = i;
            }
            Array.Sort(orderKeys, order);
            placed.Clear();
            if (priceOn) placed.Add(priceRect);
            const float r = PlateBox * 0.5f - 1f;
            for (int k = 0; k < n; k++)
            {
                int i = order[k];
                float w = labelWidth[i], h = LabelHeight, cx = PlateX(i), cy = PlateY(i);
                bool done = false;
                for (int side = 0; side < 4 && !done; side++)
                {
                    float x = side == 2 ? cx + r : side == 3 ? cx - r - w : cx - w * 0.5f;
                    float y = side == 0 ? cy + r - 3f : side == 1 ? cy - r - h + 1f : cy - h * 0.5f;
                    x = Mathf.Clamp(x, 3f, Mathf.Max(3f, width - w - 3f));
                    if (y < 3f || y + h > height - 3f) continue;
                    var rect = new Rect(x, y, w, h);
                    if (Blocked(rect, i)) continue;
                    placed.Add(rect);
                    labels[i].style.left = x; labels[i].style.top = y;
                    labels[i].RemoveFromClassList("hidden");
                    done = true;
                }
                if (!done) labels[i].AddToClassList("hidden");
            }
        }

        bool Blocked(Rect rect, int self)
        {
            for (int j = 0; j < placed.Count; j++) if (placed[j].Overlaps(rect)) return true;
            const float half = 15f;
            for (int j = 0; j < plates.Count; j++)
            {
                if (j == self) continue;
                float x = PlateX(j), y = PlateY(j);
                if (x + half > rect.xMin && x - half < rect.xMax && y + half > rect.yMin && y - half < rect.yMax) return true;
            }
            return false;
        }

        // The food an attack costs, on the trail into the picked region when it can be attacked.
        void PlacePrice()
        {
            int from = selected >= 0 && canAttack[selected] ? Gate(selected) : -1;
            priceOn = from >= 0 && width > 1f;
            if (!priceOn) { price.AddToClassList("hidden"); return; }
            string words = game.AttackFoodCost(game.Player) + " food";
            if (price.text != words) price.text = words;
            float px = (PlateX(from) + PlateX(selected)) * 0.5f, py = (PlateY(from) + PlateY(selected)) * 0.5f;
            price.style.left = px; price.style.top = py;
            priceRect = new Rect(px - 44f, py - 12f, 88f, 24f);
            price.RemoveFromClassList("hidden");
        }

        // The player's region an attack on this one would start from (the first that borders it), or -1.
        int Gate(int target)
        {
            int p = game.Player;
            var links = defs.Territories[target].Links;
            for (int k = 0; k < links.Length; k++) if (game.Owner(links[k]) == p) return links[k];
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
            const float w = 270f;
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
            float x = left + PlateX(tipFor), y = top + PlateY(tipFor);
            // A region moved out of the frame takes its tooltip with it.
            bool seen = x > -10f && x < vw + 10f && y > -10f && y < vh + 10f;
            tip.EnableInClassList("hidden", !seen);
            if (!seen) return;
            float tx = x + 28f;
            if (tx + w > vw - 6f) tx = x - 28f - w;
            tx = Mathf.Clamp(tx, 6f, Mathf.Max(6f, vw - w - 6f));
            float ty = Mathf.Clamp(y - 22f, 6f, Mathf.Max(6f, vh - h - 6f));
            tip.style.left = tx; tip.style.top = ty;
        }
    }
}
