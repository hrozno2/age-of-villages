using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Peoples round, Elves and Glacians: one small panel under the wave timer for a player of either people. A grove
    /// town reads its grove (forest tiles and the wood they pay a minute, water and its food) and has Regrow; a gallery
    /// town reads its mouths (how many, whether they are linked, trips made) and has Dig mouth, Sinkhole and Deep
    /// Winter. Every button says its price or the time until it is ready and carries a hover card with the rules'
    /// numbers. While a tile is picked a line by the pointer says what the click will do, or why it cannot. Strike camp
    /// is an action of the selected support building. Hidden for any other people. The texts are rebuilt only when what
    /// they say changes; the buttons hold only their text (no child elements), the panel's trim is drawn.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class GrovesGalleriesHud : IHudPart
    {
        public const string PanelName = "peoples-panel", ReasonName = "peoples-reason";

        /// <summary>What the panel says now: its two lines joined, "" when hidden (tests).</summary>
        public static string LastText { get; private set; } = "";
        /// <summary>The line by the pointer now, "" when none (tests).</summary>
        public static string LastReason { get; private set; } = "";

        static readonly BuildingActions.Source StrikeSource = Strike;

        MatchRunner runner;
        VisualElement root, panel;
        Label title, line1, line2, reason;
        Button regrow, dig, sinkhole, winter;
        GrovesGalleriesView view;
        bool shown = true;
        int shownVersion = -1, k0 = int.MinValue, k1, k2, k3, k4, k5, k6;
        int b0 = int.MinValue, b1, b2, b3;
        Vector2 shownPointer;

        public void Build(VisualElement hudRoot, MatchRunner matchRunner)
        {
            runner = matchRunner;
            root = hudRoot;
            var hud = root.Q("hud") ?? root;
            foreach (var name in new[] { PanelName, ReasonName })
            {
                var old = root.Q(name);
                if (old != null) old.RemoveFromHierarchy();
            }
            BuildingActions.Register(StrikeSource);

            panel = new VisualElement { name = PanelName };
            panel.AddToClassList("panel-wood");
            var ps = panel.style;
            ps.paddingLeft = ps.paddingRight = 10; ps.paddingTop = 6; ps.paddingBottom = 8;
            // In the right column's flow, between the wave timer and the board, so neither ever covers it; on a HUD
            // without that column, on its own in the same corner.
            var header = hud.Q("army-header");
            if (header != null && header.parent != null)
            {
                ps.marginTop = 8; ps.flexShrink = 0;
                header.parent.Insert(header.parent.IndexOf(header) + 1, panel);
            }
            else
            {
                ps.position = Position.Absolute; ps.right = 8; ps.top = 124; ps.width = 384;
                hud.Add(panel);
            }

            title = Line("peoples-title", HudArt.Brass, true);
            line1 = Line("peoples-line1", HudArt.Cream, false);
            line2 = Line("peoples-line2", HudArt.Neutral, false);
            var row = new VisualElement { name = "peoples-buttons", pickingMode = PickingMode.Ignore };
            row.style.flexDirection = FlexDirection.Row; row.style.flexWrap = Wrap.Wrap; row.style.marginTop = 4;
            panel.Add(row);
            regrow = Button(row, "peoples-regrow", () => Toggle(GrovesGalleriesView.Pick.Regrow));
            dig = Button(row, "peoples-dig", () => Toggle(GrovesGalleriesView.Pick.Mouth));
            sinkhole = Button(row, "peoples-sinkhole", () => Toggle(GrovesGalleriesView.Pick.Sinkhole));
            winter = Button(row, "peoples-winter", () => { var m = runner.Match; if (m != null) runner.Enqueue(new DeepWinter { Player = runner.HumanPlayer }); });
            HoverCard.Attach(title, () => { var m = runner.Match; int me = runner.HumanPlayer; return m == null ? new CardInfo() : Groves.Plays(m.State, me) ? GrovesGalleriesText.GroveCard(m.State, m.Defs, me) : GrovesGalleriesText.GalleryCard(m.State, m.Defs, me); });
            title.pickingMode = PickingMode.Position;
            HoverCard.Attach(regrow, () => GrovesGalleriesText.RegrowCard(runner.Match.State, runner.Match.Defs, runner.HumanPlayer));
            HoverCard.Attach(dig, () => GrovesGalleriesText.MouthCard(runner.Match.State, runner.Match.Defs, runner.HumanPlayer));
            HoverCard.Attach(sinkhole, () => GrovesGalleriesText.SinkholeCard(runner.Match.State, runner.Match.Defs, runner.HumanPlayer));
            HoverCard.Attach(winter, () => GrovesGalleriesText.WinterCard(runner.Match.State, runner.Match.Defs, runner.HumanPlayer));
            HudSkin.Trim(panel, FrameTrim.Kind.Wood);

            // The line by the pointer while a tile is picked: on top of the HUD, never taking the pointer.
            reason = new Label { name = ReasonName, pickingMode = PickingMode.Ignore };
            var rs = reason.style;
            rs.position = Position.Absolute; rs.fontSize = 14; rs.color = HudArt.Cream; rs.maxWidth = 420; rs.whiteSpace = WhiteSpace.Normal;
            rs.paddingLeft = rs.paddingRight = 8; rs.paddingTop = rs.paddingBottom = 3;
            rs.backgroundColor = new Color(0.16f, 0.11f, 0.07f, 0.92f);
            rs.borderTopLeftRadius = rs.borderTopRightRadius = rs.borderBottomLeftRadius = rs.borderBottomRightRadius = 4;
            rs.display = DisplayStyle.None;
            hud.Add(reason);

            view = GrovesGalleriesView.Ensure(runner);
            shown = true; shownVersion = -1; k0 = int.MinValue; b0 = int.MinValue;
            LastText = ""; LastReason = "";
            Refresh();
        }

        Label Line(string name, Color color, bool caption)
        {
            var l = new Label { name = name, pickingMode = PickingMode.Ignore };
            if (caption) l.AddToClassList("caption");
            var s = l.style;
            s.fontSize = caption ? 13 : 14; s.color = color; s.whiteSpace = WhiteSpace.Normal;
            s.marginLeft = s.marginRight = 0; s.marginTop = 0; s.marginBottom = 2; s.paddingLeft = s.paddingRight = 0; s.paddingTop = s.paddingBottom = 0;
            panel.Add(l);
            return l;
        }

        static Button Button(VisualElement row, string name, System.Action click)
        {
            var b = new Button(click) { name = name, focusable = false };
            b.AddToClassList("peoples-button");
            var s = b.style;
            s.fontSize = 13; s.color = HudArt.Cream; s.unityFontStyleAndWeight = FontStyle.Bold;
            s.backgroundColor = new Color(0.33f, 0.22f, 0.12f, 1f);
            s.borderLeftColor = s.borderRightColor = s.borderTopColor = s.borderBottomColor = HudArt.Brass;
            s.borderLeftWidth = s.borderRightWidth = s.borderTopWidth = s.borderBottomWidth = 1;
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = 3;
            s.paddingLeft = s.paddingRight = 8; s.paddingTop = s.paddingBottom = 4;
            s.marginLeft = 0; s.marginRight = 6; s.marginTop = 2; s.marginBottom = 0;
            b.RegisterCallback<PointerEnterEvent>(e => b.style.backgroundColor = new Color(0.45f, 0.31f, 0.16f, 1f));
            b.RegisterCallback<PointerLeaveEvent>(e => b.style.backgroundColor = new Color(0.33f, 0.22f, 0.12f, 1f));
            row.Add(b);
            return b;
        }

        void Toggle(GrovesGalleriesView.Pick mode)
        {
            if (view == null) return;
            if (view.Mode == mode) view.Cancel(); else view.Begin(mode);
        }

        // Strike camp, in the selected building's action row.
        static void Strike(ActionContext c, List<BuildingAction> into)
        {
            if (c.D.groves == null || c.B.Owner != c.Player || !Groves.Movable(c.S, c.D, c.B)) return;
            var g = c.D.groves;
            int id = c.B.Id;
            into.Add(new BuildingAction
            {
                Name = "strike-camp", Icon = "escort", What = "striking camp",
                Title = () => g.strikeName + " — " + g.strikeCostWood + " wood: roll this building to a new site",
                Cost = () => g.strikeCostWood + "w",
                Price = () => new TechPrice { Wood = g.strikeCostWood },
                Blocked = () => GrovesGalleriesText.StrikeCard(c.S, c.D, c.B).Blocked,
                Progress = () => { var mv = Groves.MoveOf(c.S, id); return mv == null || mv.Total <= 0 ? -1f : Mathf.Clamp01(1f - mv.TicksLeft / (float)mv.Total); },
                Run = () => { var v = GrovesGalleriesView.Instance; if (v != null) v.Begin(GrovesGalleriesView.Pick.Strike, id); },
                Card = () => GrovesGalleriesText.StrikeCard(c.S, c.D, c.B),
            });
        }

        public void Refresh()
        {
            if (panel == null) return;
            var m = runner != null ? runner.Match : null;
            int me = runner != null ? runner.HumanPlayer : 0;
            bool elf = m != null && Groves.Plays(m.State, me), ice = m != null && Galleries.Plays(m.State, me);
            bool visible = (elf || ice) && m.State.Winner == Winner.None;
            if (visible != shown)
            {
                shown = visible;
                panel.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
                if (!visible) { LastText = ""; k0 = int.MinValue; b0 = int.MinValue; }
            }
            RefreshReason();
            if (!visible) return;
            var s = m.State; var d = m.Defs;
            if (elf) RefreshGrove(s, d, me); else RefreshGalleries(s, d, me);
        }

        void RefreshGrove(MatchState s, GameDefs d, int me)
        {
            int tiles = Groves.StandingTiles(s, me), wood = Groves.WoodPerMinute(s, d, me), water = Groves.WaterTiles(s, me), food = Groves.FoodPerMinute(s, d, me);
            int resting = 0, mills = 0;
            if (s.Tick / 10 != k4 || k0 == int.MinValue)
            {
                for (int i = 0; i < s.Buildings.Count; i++)
                {
                    var b = s.Buildings[i];
                    if (b.Owner != me || !b.Complete || !Groves.GivesWood(d, b.Def)) continue;
                    mills++;
                    if (Groves.Resting(s, d, b)) resting++;
                }
                k5 = resting; k6 = mills;
            }
            resting = k5; mills = k6;
            if (k0 != tiles || k1 != wood || k2 != water || k3 != food || k4 != s.Tick / 10 && (resting != b2 || mills != b3))
            {
                k0 = tiles; k1 = wood; k2 = water; k3 = food; b2 = resting; b3 = mills;
                title.text = d.groves.name.ToUpperInvariant();
                line1.text = resting > 0
                    ? "Grove: " + tiles + (tiles == 1 ? " forest tile" : " forest tiles") + " by " + resting + (resting == 1 ? " resting wood camp" : " resting wood camps") + ", +" + wood + " wood a minute"
                    : mills > 0 ? "Grove: no wood yet. Take the workers off a lumber camp or sawmill to rest it"
                    : "Grove: no wood yet. Build a lumber camp or sawmill near forest and leave it unworked";
                line2.text = "Water by the hall: " + water + (water == 1 ? " tile" : " tiles") + ", +" + food + " food a minute";
                line2.style.display = d.groves.foodPerWaterTilePerMinute > 0 && water > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                LastText = water > 0 ? line1.text + "\n" + line2.text : line1.text;
                Show(regrow, true); Show(dig, false); Show(sinkhole, false); Show(winter, false);
            }
            k4 = s.Tick / 10;
            int left = HudArt.Seconds(Groves.RegrowTicksLeft(s, me));
            bool picking = view != null && view.Mode == GrovesGalleriesView.Pick.Regrow;
            int key = left * 2 + (picking ? 1 : 0);
            if (key != b0)
            {
                b0 = key;
                regrow.text = picking ? d.groves.regrowName + ": pick the ground" : left > 0 ? d.groves.regrowName + " " + HudArt.Clock(left) : d.groves.regrowName;
                regrow.style.opacity = left > 0 ? 0.6f : 1f;
            }
        }

        void RefreshGalleries(MatchState s, GameDefs d, int me)
        {
            var g = d.galleries;
            int mouths = Galleries.MouthCount(s, d, me), trips = Galleries.TripCount(s, me), winterOn = HudArt.Seconds(Galleries.WinterOn(s, me));
            int surveys = 0;
            for (int i = 0; i < s.Galleries.Surveys.Count; i++) if (s.Galleries.Surveys[i].Owner == me) surveys++;
            int digging = 0;
            for (int i = 0; i < s.Galleries.Digs.Count; i++) digging++;
            if (k0 != mouths || k1 != trips || k2 != winterOn || k3 != surveys || k5 != digging)
            {
                k0 = mouths; k1 = trips; k2 = winterOn; k3 = surveys; k5 = digging;
                title.text = g.name.ToUpperInvariant();
                line1.text = mouths == 0 ? "No Gallery Mouths yet: dig two to link them"
                    : mouths == 1 ? "1 Gallery Mouth of " + g.maxMouths + ": dig a second to link it"
                    : mouths + " Gallery Mouths of " + g.maxMouths + ", linked. " + trips + (trips == 1 ? " trip made" : " trips made");
                line2.text = (winterOn > 0 ? g.deepWinterName + " over the enemy: " + HudArt.Clock(winterOn) + " left. " : "")
                    + (surveys == 0 ? "No ground surveyed beyond town yet: a hero holding its ground surveys it" : surveys + (surveys == 1 ? " site" : " sites") + " surveyed beyond town");
                line2.style.display = DisplayStyle.Flex;
                LastText = line1.text + "\n" + line2.text;
                Show(regrow, false); Show(dig, true); Show(sinkhole, true); Show(winter, true);
            }
            var mode = view != null ? view.Mode : GrovesGalleriesView.Pick.None;
            int sink = HudArt.Seconds(Galleries.SinkholeTicksLeft(s, me)), cold = HudArt.Seconds(Galleries.WinterTicksLeft(s, me));
            if (b0 != (int)mode || b1 != sink || b2 != cold || b3 != winterOn)
            {
                b0 = (int)mode; b1 = sink; b2 = cold; b3 = winterOn;
                dig.text = mode == GrovesGalleriesView.Pick.Mouth ? "Dig: pick the ground" : "Dig mouth " + g.mouth.costWood + "w " + g.mouth.costGold + "g";
                sinkhole.text = mode == GrovesGalleriesView.Pick.Sinkhole ? g.sinkholeName + ": pick the ground" : sink > 0 ? g.sinkholeName + " " + HudArt.Clock(sink) : g.sinkholeName + " " + g.sinkholeCostGold + "g";
                winter.text = winterOn > 0 ? g.deepWinterName + ": snowing" : cold > 0 ? g.deepWinterName + " " + HudArt.Clock(cold) : g.deepWinterName + " " + g.deepWinterCostGold + "g";
                sinkhole.style.opacity = sink > 0 ? 0.6f : 1f;
                winter.style.opacity = cold > 0 ? 0.6f : 1f;
            }
        }

        static void Show(VisualElement e, bool on) { e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None; }

        // The line by the pointer: what the click will do, or why it cannot.
        void RefreshReason()
        {
            bool on = view != null && view.Mode != GrovesGalleriesView.Pick.None && view.HasSpot;
            if (!on)
            {
                if (LastReason.Length > 0 || shownVersion != -1) { reason.style.display = DisplayStyle.None; LastReason = ""; shownVersion = -1; }
                return;
            }
            if (view.Version != shownVersion)
            {
                shownVersion = view.Version;
                bool ok = view.Reason.Length == 0;
                string text = ok ? view.Note : view.Reason;
                if (text != LastReason) { LastReason = text; reason.text = text; }
                reason.style.color = ok ? HudArt.Cream : new Color(1f, 0.62f, 0.5f, 1f);
                reason.style.display = text.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (view.Pointer != shownPointer && root.panel != null)
            {
                shownPointer = view.Pointer;
                var p = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(shownPointer.x, Screen.height - shownPointer.y));
                reason.style.left = p.x + 18; reason.style.top = p.y + 18;
            }
        }
    }
}
