using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Land round: what is left in the ground, in words and a bar. Pointing at a tree, a vein, a herd or a camp (or at
    /// the place of a camp about to be built) shows a small card by the pointer with what is left and a bar (in the old game
    /// also the amount and about how many minutes); <see cref="LandView"/> lights up the trees or the vein it means. A line in
    /// the event feed warns once when a site the player works has a quarter left, and a click on it goes to a free one.
    /// Part of <see cref="GatherHud"/>.
    /// </summary>
    public sealed class LandHud
    {
        const float HoverEverySeconds = 0.15f, WarnEverySeconds = 1f;

        MatchRunner runner;
        VisualElement root, box, fill;
        Label text;
        LandView view;
        float hoverAt, warnAt;
        object warnedFor;
        readonly HashSet<long> warned = new HashSet<long>();
        static object leftFor;
        static int leftTick;
        static int[] left = new int[0];

        /// <summary>The card's words now, or "" (for tests).</summary>
        public string Shown { get { return box != null && !box.ClassListContains("hidden") ? text.text : ""; } }

        public void Build(VisualElement root, MatchRunner runner)
        {
            this.runner = runner;
            this.root = root;
            view = runner.GetComponent<LandView>();
            if (view == null) view = runner.gameObject.AddComponent<LandView>();
            var old = root.Q("land-hover");
            if (old != null) old.RemoveFromHierarchy();
            box = new VisualElement { name = "land-hover", pickingMode = PickingMode.Ignore };
            box.AddToClassList("hidden");
            var st = box.style;
            st.position = Position.Absolute;
            st.backgroundColor = new Color(0.12f, 0.09f, 0.06f, 0.92f);
            st.paddingLeft = st.paddingRight = 8; st.paddingTop = st.paddingBottom = 5;
            st.maxWidth = 260;
            text = new Label { pickingMode = PickingMode.Ignore };
            text.style.color = new Color(0.96f, 0.9f, 0.78f);
            text.style.fontSize = 13;
            text.style.whiteSpace = WhiteSpace.Normal;
            box.Add(text);
            var bar = new VisualElement { pickingMode = PickingMode.Ignore };
            bar.style.height = 4; bar.style.marginTop = 4;
            bar.style.backgroundColor = new Color(0.3f, 0.25f, 0.2f);
            fill = new VisualElement { pickingMode = PickingMode.Ignore };
            fill.style.height = 4;
            bar.Add(fill);
            box.Add(bar);
            root.Add(box);
        }

        public void Refresh(Match m, HudController hud)
        {
            if (box == null) return;
            if (m == null || !Land.On(m.State)) { Hide(); return; }
            float now = Time.unscaledTime;
            if (now >= warnAt) { warnAt = now + WarnEverySeconds; Warn(m, hud); }
            var placement = hud != null ? hud.Placement : null;
            if (placement == null) { Hide(); return; }
            if (!box.ClassListContains("hidden")) Place(placement.Pointer);
            if (now < hoverAt) return;
            hoverAt = now + HoverEverySeconds;
            Hover(m, placement);
        }

        void Hide()
        {
            if (!box.ClassListContains("hidden")) box.AddToClassList("hidden");
            if (view != null) view.Highlight(default, -1, 0);
        }

        // ---------------- The card by the pointer ----------------

        void Hover(Match m, PlacementController placement)
        {
            var s = m.State; var d = m.Defs;
            int me = runner.HumanPlayer;
            if (placement.Active)
            {
                int def = placement.Def;
                var kind = Gathering.CampResource(d, def);
                Hide(); // the placement's own words stand by the pointer: never two labels there
                if (kind == Resource.Wood && placement.HasSpot && !placement.JustPlaced) view.Highlight(placement.Origin, def, -1); // the trees it would cut
                return;
            }
            if (placement.PointerOverUi || !view.Ground(placement.Pointer, out var at)) { Hide(); return; }
            var t = new TilePos(Mathf.FloorToInt(at.x), Mathf.FloorToInt(at.z));
            if (!s.Map.InBounds(t.X, t.Y)) { Hide(); return; }
            int id = s.Occupancy.BuildingAt(t);
            if (id != 0)
            {
                Building b = null;
                foreach (var x in s.Buildings) if (x.Id == id) { b = x; break; }
                if (b == null || !Gathering.IsCamp(d, b.Def) || !FogOfWar.SeesBuilding(b, d.buildings[b.Def])) { Hide(); return; }
                Land.LeftFor(s, d, b, out int percent);
                var kind = Gathering.CampResource(d, b.Def);
                Show(CampLeft(s, d, b), Stream.On(s) && kind != Resource.Wood ? -1f : percent / 100f, kind, placement.Pointer);
                view.Highlight(b.Origin, b.Def, Gathering.PointOf(s, d, b));
                return;
            }
            if (Land.WoodAt(s, t.X, t.Y) > 0)
            {
                Land.WoodInReach(s, d, Geo.TileCenter(t), out long wood, out _);
                int percent = Land.WoodPercent(s, d, Geo.TileCenter(t));
                Show((Stream.On(s) ? percent + "% of the wood here is left" : "This tree: " + Land.WoodAt(s, t.X, t.Y) / 1000 + " wood. Round it: " + wood / 1000)
                    + "\nRight-click: your builder cuts here", percent / 100f, Resource.Wood, placement.Pointer);
                view.Highlight(t, -1, -1);
                return;
            }
            int at2 = HandGather.PointAt(s, d, t);
            if (at2 < 0 || at2 >= HandGather.TreeBase || s.Map.ResourcePoints[at2].Kind == Resource.Wood) { Hide(); return; }
            var p = s.Map.ResourcePoints[at2];
            Show(s.Land.PointLeft[at2] <= 0 ? Spent(p.Kind, p.Tier == 0)
                : Stream.On(s) ? (p.Kind == Resource.Gold ? "Gold vein: never runs out" : p.Kind == Resource.Stone ? "Rock: put a Quarry on it. It never runs out" : "Field: never runs out")
                : (p.Kind == Resource.Gold ? "Gold vein: " : "Field: ") + s.Land.PointLeft[at2] / 1000 + " of " + s.Land.PointFull[at2] / 1000 + " left",
                Stream.On(s) ? -1f : Land.PointPercent(s, d, at2) / 100f, p.Kind, placement.Pointer);
            view.Highlight(p.Pos, -1, at2);
        }

        void Show(string words, float share, Resource kind, Vector2 pointer)
        {
            text.text = words;
            fill.parent.style.display = share < 0f ? DisplayStyle.None : DisplayStyle.Flex;
            fill.style.width = Length.Percent(Mathf.Clamp01(share) * 100f);
            fill.style.backgroundColor = share <= 0.25f ? new Color(0.85f, 0.35f, 0.2f) : Swatches.ColorOf(GatherView.ResourceSwatch(kind));
            box.RemoveFromClassList("hidden");
            Place(pointer);
        }

        VisualElement dock;

        void Place(Vector2 pointer)
        {
            if (root.panel == null) return;
            var at = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(pointer.x, Screen.height - pointer.y));
            float w = root.resolvedStyle.width;
            float x = at.x + 18f;
            float wide = Mathf.Max(270f, float.IsNaN(box.resolvedStyle.width) ? 0f : box.resolvedStyle.width); // left of the pointer where its words would leave the screen
            if (w > 0f && x + wide > w) x = at.x - wide - 8f;
            box.style.left = x;
            // Above the pointer where it would lie over the bottom bar.
            float y = at.y + 14f, high = box.resolvedStyle.height > 0f ? box.resolvedStyle.height : 40f;
            if (dock == null) dock = root.Q("build-dock");
            if (dock != null && y + high > dock.worldBound.yMin) y = dock.worldBound.yMin - high - 6f;
            box.style.top = Mathf.Max(0f, y);
        }

        // ---------------- Words ----------------

        static string Word(Resource kind) { return kind == Resource.Wood ? "wood" : kind == Resource.Gold ? "gold" : kind == Resource.Stone ? "stone" : "food"; }

        static string Spent(Resource kind, bool home)
        {
            if (kind == Resource.Food) return "The herds are gone: a field, which gives a little for ever";
            if (home) return kind == Resource.Gold ? "The vein is spent: it still gives a little" : "The trees are cut: brushwood gives a little";
            return kind == Resource.Gold ? "The vein is spent" : "No trees left in reach";
        }

        // The core game: no amount and no minutes. Veins and herds never run out, and a tree gives a camp four times its wood.
        static string CoreLeft(Resource kind, int percent) { return kind == Resource.Wood ? percent + "% of its wood is left" : "Never runs out"; }

        /// <summary>The camp's line: what it still has to work and for how long.</summary>
        public static string CampLeft(MatchState s, GameDefs d, Building b)
        {
            var kind = Gathering.CampResource(d, b.Def);
            if (Stream.On(s) && kind != Resource.Wood) return CoreLeft(kind, 100);
            long there = Land.LeftFor(s, d, b, out int percent);
            int point = Gathering.PointOf(s, d, b);
            if (there <= 0) return Spent(kind, point >= 0 && s.Map.ResourcePoints[point].Tier == 0);
            if (Stream.On(s)) return CoreLeft(kind, percent);
            int minutes = Land.MinutesLeft(s, d, b.Owner, b.Def, b.Origin, out _);
            return there / 1000 + " " + Word(kind) + " left (" + percent + "%), about " + minutes + (minutes == 1 ? " minute" : " minutes");
        }

        /// <summary>Percent left in a point, counted at most once a second (the minimap asks for all of them).</summary>
        public static int Left(Match m, int point)
        {
            var s = m.State;
            int n = s.Map.ResourcePoints.Length;
            if (!ReferenceEquals(leftFor, m) || s.Tick >= leftTick + 10 || left.Length != n)
            {
                leftFor = m; leftTick = s.Tick;
                if (left.Length != n) left = new int[n];
                for (int i = 0; i < n; i++) left[i] = Land.PointPercent(s, m.Defs, i);
            }
            return left[point];
        }

        // ---------------- A quarter left ----------------

        void Warn(Match m, HudController hud)
        {
            var s = m.State; var d = m.Defs;
            int me = runner.HumanPlayer;
            if (!ReferenceEquals(warnedFor, m)) { warnedFor = m; warned.Clear(); }
            if (me < 0 || me >= s.Map.TownHalls.Length || MatchEvents.Current == null) return;
            foreach (var b in s.Buildings)
            {
                if (b.Owner != me || !b.Complete || b.Hp <= 0 || !Gathering.IsCamp(d, b.Def)) continue;
                var kind = Gathering.CampResource(d, b.Def);
                int point = Gathering.PointOf(s, d, b);
                long key = kind == Resource.Wood ? 1000000L + b.Id : point;
                if (warned.Contains(key)) continue;
                Land.LeftFor(s, d, b, out int percent);
                if (percent > d.land.warnPercent) continue;
                warned.Add(key);
                var site = WorldSpace.TileCenter(b.Origin);
                int free = Land.FreeSite(s, d, me, kind);
                string words = Side(s.Map.TownHalls[me], b.Origin) + (kind == Resource.Wood ? " woods nearly cut" : kind == Resource.Gold ? " vein nearly spent" : " herds nearly gone");
                MatchEvents.Current.Post(new MatchEvent
                {
                    Kind = MatchEventKind.Call, Side = me, HeroDef = -1, AskItem = -1, AskBuilding = -1, AskUnit = -1, Jump = true,
                    Text = words + (free >= 0 ? ": go to free land" : ""), At = free >= 0 ? WorldSpace.TileCenter(s.Map.ResourcePoints[free].Pos) : site,
                });
                return; // one line at a time
            }
        }

        static string Side(TilePos hall, TilePos at)
        {
            int dx = at.X - hall.X - 1, dy = at.Y - hall.Y - 1;
            if (Mathf.Abs(dx) > Mathf.Abs(dy)) return dx > 0 ? "East" : "West";
            return dy > 0 ? "North" : "South";
        }
    }
}
