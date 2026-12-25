using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The core game's orders for many buildings at once (see <see cref="StreamOrders"/>): an always-on block at the right
    /// end of the bottom bar that sets the trail of every soldier building (North, Middle, South, All 3), each button with
    /// how many soldiers walk there, and says under them what that does; whether they set off in groups or nonstop (<see cref="StreamGroups"/>); the box dragged over the map while it is being drawn; and, with several
    /// buildings selected (a double click, a box), a group card over the building card: how many, one trail for them
    /// all, and every next level the stock pays for, cheapest first. Hidden in every other match.
    /// </summary>
    public sealed class StreamControls : IHudPart
    {
        public const string StripName = "trail-strip", GroupName = "group-card", BoxName = "select-box";
        const int RefreshTicks = 5;

        MatchRunner runner;
        PlacementController placement;
        VisualElement strip, group, box, buySection, card;
        readonly List<Button> stripLanes = new List<Button>(), groupLanes = new List<Button>();
        readonly Label[] stripCounts = new Label[4];
        readonly int[] shownCounts = new int[4];
        Button groups, nonstop;
        int shownLeft; // seconds to the next group; 0 while nonstop, -1 before the first look
        VisualElement groupLaneRow;
        Label groupTitle, groupKinds, levelText, levelWhy;
        Button levelAll;
        PriceTag levelPrice;
        int shownTick = int.MinValue, shownCount = -1;
        // The line under the big control.
        Label line;
        int lineKey;
        string shownKey = "";

        public void Build(VisualElement root, MatchRunner matchRunner)
        {
            runner = matchRunner;
            placement = Object.FindAnyObjectByType<PlacementController>();
            foreach (var n in new[] { StripName, GroupName, BoxName }) { var old = root.Q(n); if (old != null) old.RemoveFromHierarchy(); }
            var hud = root.Q("hud") ?? root;

            // The core screen: one block at the bottom bar's right end, every soldier building's trail with how many of
            // the town's soldiers are on each, and under them in one line what the choice does.
            strip = HudArt.Box("console-section core-trails", null, StripName);
            strip.pickingMode = PickingMode.Position;
            var head = HudArt.Box("core-trails__head", strip);
            HudArt.Text("All soldiers", "core-trails__caption", head);
            groups = Small(head, "soldiers-groups", "", () => InGroups(true));
            nonstop = Small(head, "soldiers-nonstop", "", () => InGroups(false));
            foreach (var bt in new[] { groups, nonstop }) { bt.AddToClassList("core-trails__lane"); bt.AddToClassList("core-trails__pace"); bt.style.paddingLeft = bt.style.paddingRight = 2; }
            nonstop.tooltip = "Every soldier walks straight on to the enemy, and whoever waits now sets off at once";
            shownLeft = -1;
            var row = HudArt.Box("core-trails__lanes", strip);
            stripLanes.Clear();
            for (int l = 0; l < 4; l++)
            {
                int lane = l;
                var bt = Small(row, "trail-all-" + l, "", () => AllTo(lane));
                bt.AddToClassList("core-trails__lane");
                if (l < 3) bt.AddToClassList("core-trails__lane--" + l); // its trail's colour
                stripCounts[l] = HudArt.Text("", "core-trails__count", bt, "trail-count-" + l);
                shownCounts[l] = -1;
                stripLanes.Add(bt);
            }
            line = HudArt.Text("", "core-trails__line", strip, "trail-line");
            lineKey = int.MinValue;
            strip.style.display = DisplayStyle.None;
            HoverCard.Tooltips(strip);
            var dock = root.Q("build-dock");
            var hand = dock != null ? dock.Q("hand-section") : null;
            if (dock == null) hud.Add(strip);
            else if (hand != null) dock.Insert(dock.IndexOf(hand), strip);
            else dock.Add(strip);

            box = new VisualElement { name = BoxName, pickingMode = PickingMode.Ignore };
            var b = box.style;
            b.position = Position.Absolute;
            b.borderTopWidth = b.borderBottomWidth = b.borderLeftWidth = b.borderRightWidth = 2;
            b.borderTopColor = b.borderBottomColor = b.borderLeftColor = b.borderRightColor = new Color(1f, 0.86f, 0.42f, 0.95f);
            b.backgroundColor = new Color(1f, 0.86f, 0.42f, 0.12f);
            b.display = DisplayStyle.None;
            root.Add(box);

            card = root.Q("info-card");
            group = new VisualElement { name = GroupName };
            group.style.display = DisplayStyle.None;
            group.style.paddingLeft = group.style.paddingRight = 6; group.style.paddingTop = 2;
            group.style.width = 400; group.style.flexShrink = 0; // where the building's own buttons stand
            HoverCard.Tooltips(group);
            groupTitle = Word("", 17, group, "group-title");
            groupTitle.style.color = HudArt.Brass; groupTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            groupKinds = Word("", 13, group, "group-kinds");
            groupKinds.style.whiteSpace = WhiteSpace.Normal;
            groupLaneRow = Row(group);
            Word("Trail:", 14, groupLaneRow).style.width = 52;
            groupLanes.Clear();
            for (int l = 0; l < 4; l++) { int lane = l; groupLanes.Add(Small(groupLaneRow, "group-trail-" + l, "", () => GroupTo(lane))); }
            var levelRow = Row(group);
            levelAll = new Button(LevelAll) { name = "group-level-all", focusable = false };
            levelAll.ClearClassList(); levelAll.AddToClassList("trade-button");
            levelAll.style.flexWrap = Wrap.NoWrap;
            levelText = new Label { pickingMode = PickingMode.Ignore }; levelText.AddToClassList("trade-button__text");
            levelPrice = new PriceTag();
            levelPrice.style.marginLeft = 8;
            levelAll.Add(levelText); levelAll.Add(levelPrice);
            levelRow.Add(levelAll);
            levelWhy = Word("", 13, levelRow, "group-level-why");
            levelWhy.style.marginLeft = 8; levelWhy.style.color = new Color(1f, 0.62f, 0.5f);
            if (card != null)
            {
                buySection = card.Q("buy-section");
                var rule = card.Q(className: "info-card__rule");
                int at = rule != null ? card.IndexOf(rule) + 1 : 0;
                card.Insert(Mathf.Min(at, card.childCount), group);
            }
            shownTick = int.MinValue; shownCount = -1; shownKey = "";
        }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            if (strip == null || m == null) return;
            var s = m.State;
            bool on = Stream.On(s) && s.Winner == Winner.None;
            strip.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            ShowBox(on);
            int count = on && placement != null ? placement.Group.Count : 0;
            group.style.display = count > 1 ? DisplayStyle.Flex : DisplayStyle.None;
            if (card != null) card.EnableInClassList("info-card--group", count > 1); // one building's own numbers go
            if ((buySection == null || buySection.panel == null) && group.parent != null) buySection = group.parent.Q("buy-section");
            if (buySection != null) buySection.style.display = count > 1 ? DisplayStyle.None : StyleKeyword.Null;
            if (!on) return;
            if (GameKeys.Groups.Pressed && !(strip.panel.focusController.focusedElement is TextField)) InGroups(!StreamGroups.On(s, runner.HumanPlayer));
            if (count == shownCount && s.Tick < shownTick + RefreshTicks && s.Tick >= shownTick) return;
            shownTick = s.Tick; shownCount = count;
            var d = m.Defs;
            int me = runner.HumanPlayer, lanes = Lanes.Count(s.Map);
            var mine = StreamOrders.SoldierBuildings(s, me);
            int shared = StreamOrders.SharedLane(s, mine);
            ShowLanes(stripLanes, shared, lanes, mine.Count > 0, "every soldier building");
            int used = 0; // while they go different ways: the trails that get any
            if (shared < 0) foreach (int id in mine) used |= Stream.LaneOf(s, id) >= lanes ? 7 : 1 << Stream.LaneOf(s, id);
            for (int l = 0; l < 3; l++) stripLanes[l].EnableInClassList("core-trails__lane--used", (used & 1 << l) != 0);
            Count(s, me);
            ShowLine(mine.Count == 0 ? -2 : shared, lanes);
            ShowPace(s, d, me);
            if (count > 1) FillGroup(s, d, me, lanes);
        }

        // What is true now: where new soldiers go (-2: nobody trains any, -1: not all the same way).
        void ShowLine(int shared, int lanes)
        {
            if (shared == lineKey) return;
            lineKey = shared;
            line.text = shared == -2 ? "Build a soldier building first." : shared < 0 ? "Each building sends to its own trail."
                : shared >= lanes ? "New soldiers take every trail in turn." : "New soldiers go " + TrailWord(shared, lanes) + ".";
        }

        // How many of the town's soldiers walk each trail; the last button: all of them. Texts only when a number changes.
        void Count(MatchState s, int me)
        {
            int a = 0, b = 0, c = 0, all = 0;
            foreach (var u in s.Units)
            {
                if (u.Owner != me || u.IsHero || u.Hp <= 0) continue;
                all++;
                if (u.Lane == 0) a++; else if (u.Lane == 1) b++; else if (u.Lane == 2) c++;
            }
            SetCount(0, a); SetCount(1, b); SetCount(2, c); SetCount(3, all);
        }

        void SetCount(int i, int n)
        {
            if (stripCounts[i] == null || shownCounts[i] == n) return;
            shownCounts[i] = n;
            stripCounts[i].text = n.ToString();
        }

        void FillGroup(MatchState s, GameDefs d, int me, int lanes)
        {
            var ids = placement.Group;
            groupTitle.text = ids.Count + " buildings selected";
            var kinds = new SortedDictionary<string, int>();
            var soldiers = new List<int>();
            foreach (int id in ids)
            {
                var b = s.Buildings.Find(x => x.Id == id);
                if (b == null) continue;
                string n = d.buildings[b.Def].name;
                kinds[n] = kinds.TryGetValue(n, out int k) ? k + 1 : 1;
                if (Stream.LaneOf(s, id) >= 0) soldiers.Add(id);
            }
            string key = "";
            foreach (var kv in kinds) key += (key.Length > 0 ? ", " : "") + kv.Value + " " + kv.Key;
            if (key != shownKey) { groupKinds.text = key; shownKey = key; }
            groupLaneRow.style.display = soldiers.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            ShowLanes(groupLanes, StreamOrders.SharedLane(s, soldiers), lanes, soldiers.Count > 0, "the selected soldier buildings");
            var list = StreamOrders.LevelUp(s, d, me, ids);
            int wood = 0, gold = 0;
            foreach (var c in list) { var p = StreamOrders.LevelPrice(s, d, me, ((BuyLevel)c).BuildingId); wood += p.Wood; gold += p.Gold; }
            levelText.text = list.Count == 0 ? "Level up all" : "Level up " + list.Count + " of " + ids.Count;
            levelPrice.Set(wood, gold);
            levelPrice.style.display = list.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            SetOn(levelAll, list.Count > 0 && !placement.InputBlocked);
            levelAll.tooltip = "Starts the next level of as many of them as your wood and gold pay for, cheapest first";
            levelWhy.text = list.Count > 0 ? "" : WhyNoLevel(s, d, me, ids);
        }

        /// <summary>Why none of these buildings can take a level now, in plain words.</summary>
        public static string WhyNoLevel(MatchState s, GameDefs d, int me, List<int> ids)
        {
            bool poor = false, tier = false, busy = false, staff = false;
            foreach (int id in ids)
            {
                var r = TownTech.CheckLevel(s, d, me, id);
                poor |= r == TechResult.CannotAfford; tier |= r == TechResult.NeedsTier; busy |= r == TechResult.Busy; staff |= r == TechResult.NeedsStaff;
            }
            if (poor) return "Not enough wood or gold for the next level";
            if (tier) return TownTech.TierName(d, TownTech.HallTier(s, me) + 1) + " first";
            if (busy) return "All under way";
            if (staff) return "They need workers";
            return "All at their top level";
        }

        // The four trail buttons: their words, the one all are set to marked.
        void ShowLanes(List<Button> buttons, int shared, int lanes, bool any, string whom)
        {
            for (int l = 0; l < buttons.Count; l++)
            {
                var bt = buttons[l];
                int lane = l >= 3 ? lanes : l;
                bt.style.display = (l >= 3 ? lanes > 1 : l < lanes) ? DisplayStyle.Flex : DisplayStyle.None;
                string word = TrailWord(lane, lanes);
                var label = bt.Q<Label>();
                if (label.text != word) label.text = word;
                bt.EnableInClassList("current", any && shared == lane);
                SetOn(bt, any && (placement == null || !placement.InputBlocked));
                bt.tooltip = !any ? "Build a soldier building first" : lane >= lanes ? "Share the soldiers of " + whom + " over all trails, one after the other" : "Send " + whom + " down the " + StreamActions.LaneName(lane);
            }
        }

        /// <summary>"North", "Middle", "South"; past the last trail "All 3", or "Both" on a map with two.</summary>
        public static string TrailWord(int lane, int lanes) { return lane >= lanes ? lanes == 2 ? "Both" : "All " + lanes : trailWords[lane]; }

        static readonly string[] trailWords = System.Array.ConvertAll(PlayHints.LaneNames, n => n.Split(' ')[0]);

        // Button l: trails 0..2, 3 all of them (the number of trails).
        int LaneOfButton(int l) { int lanes = Lanes.Count(runner.Match.State.Map); return l >= 3 ? lanes : l; }

        void AllTo(int l)
        {
            var m = runner.Match;
            if (m == null || (placement != null && placement.InputBlocked)) return;
            AllTo(runner, LaneOfButton(l));
            Soon();
        }

        /// <summary>Sends every soldier building's men down one trail.</summary>
        public static void AllTo(MatchRunner r, int lane)
        {
            SetTrail(r, StreamOrders.SoldierBuildings(r.Match.State, r.HumanPlayer), lane);
        }

        void InGroups(bool on)
        {
            if (placement != null && placement.InputBlocked) return;
            runner.Enqueue(new SetGroups { Player = runner.HumanPlayer, On = on });
            Soon();
        }

        // Groups with the seconds to the next one, or Nonstop: the one that is on lit, the key on the other.
        void ShowPace(MatchState s, GameDefs d, int me)
        {
            bool on = StreamGroups.On(s, me);
            int left = on ? StreamGroups.SecondsLeft(s, d) : 0;
            if (left == shownLeft) return;
            shownLeft = left;
            groups.Q<Label>().text = on ? "Groups " + left + " s" : "Groups (" + GameKeys.Groups.Name + ")";
            nonstop.Q<Label>().text = on ? "Nonstop (" + GameKeys.Groups.Name + ")" : "Nonstop";
            groups.EnableInClassList("current", on);
            nonstop.EnableInClassList("current", !on);
            groups.tooltip = "New soldiers wait at your foremost tower on their trail, and every " + d.houseRules.stream.groupTicks / 10 + " seconds all who wait set off together";
        }

        void GroupTo(int l)
        {
            var m = runner.Match;
            if (m == null || placement == null || placement.InputBlocked) return;
            SetTrail(runner, placement.Group, LaneOfButton(l));
            Soon();
        }

        void LevelAll()
        {
            var m = runner.Match;
            if (m == null || placement == null || placement.InputBlocked) return;
            Send(runner, StreamOrders.LevelUp(m.State, m.Defs, runner.HumanPlayer, placement.Group));
            Soon();
        }

        // The orders land on the next tick: look again then, not a whole refresh later.
        void Soon() { shownTick = runner.Match.State.Tick - RefreshTicks + 1; }

        /// <summary>Sets the trail of these buildings and says what that does: their new soldiers go there, whoever is on the road walks on.</summary>
        public static void SetTrail(MatchRunner r, List<int> ids, int lane)
        {
            var s = r.Match.State;
            int me = r.HumanPlayer, lanes = Lanes.Count(s.Map), road = 0;
            Send(r, StreamOrders.SetLane(s, me, ids, lane));
            foreach (var u in s.Units) if (u.Owner == me && !u.IsHero && u.Hp > 0) road++;
            string who = StreamOrders.SoldierBuildings(s, me).TrueForAll(ids.Contains) ? "New soldiers" : ids.Count == 1 ? "This building's new soldiers" : "These buildings' new soldiers";
            string way = TrailWord(lane, lanes), where = lane >= lanes ? "share " + (lanes == 2 ? "both" : "all " + lanes) + " trails" : way == "Middle" ? "go down the middle" : "go " + way;
            EventFeed.Post(NewsKind.Grey, "answer:trail", who + " " + where + "." + (road == 0 ? "" : road == 1 ? " The one on the road walks on." : " The " + road + " on the road walk on."), null, null, "icon-i-enlisted", EventFeed.LineSeconds);
        }

        /// <summary>The answer to a right-click that wants to send somebody somewhere, once a match: in the core game nobody is steered.</summary>
        public static void NobodyIsSteered(MatchState s)
        {
            if (Stream.On(s)) EventFeed.Post(NewsKind.Grey, "answer:steer", "You do not steer soldiers or heroes: pick the soldiers' trail at the bottom right.", null, null, "icon-i-enlisted", float.MaxValue);
        }

        /// <summary>Sends these commands, in order, for the human.</summary>
        public static void Send(MatchRunner r, List<Command> list) { foreach (var c in list) r.Enqueue(c); }

        void ShowBox(bool on)
        {
            bool shows = on && placement != null && placement.Boxing && box.panel != null;
            box.style.display = shows ? DisplayStyle.Flex : DisplayStyle.None;
            if (!shows) return;
            var r = placement.Box;
            var a = RuntimePanelUtils.ScreenToPanel(box.panel, new Vector2(r.xMin, Screen.height - r.yMax));
            var c = RuntimePanelUtils.ScreenToPanel(box.panel, new Vector2(r.xMax, Screen.height - r.yMin));
            box.style.left = a.x; box.style.top = a.y; box.style.width = c.x - a.x; box.style.height = c.y - a.y;
        }

        // ---- Small builders shared with the board ----

        /// <summary>A dark wooden box with a brass edge, taking the pointer so a click on it never reaches the map.</summary>
        public static VisualElement Panel(string name)
        {
            var e = new VisualElement { name = name, pickingMode = PickingMode.Position };
            var b = e.style;
            b.paddingLeft = 8; b.paddingRight = 6; b.paddingTop = b.paddingBottom = 4;
            b.backgroundColor = new Color(0.12f, 0.08f, 0.05f, 0.94f);
            b.borderTopWidth = b.borderBottomWidth = b.borderLeftWidth = b.borderRightWidth = 1;
            b.borderTopColor = b.borderBottomColor = b.borderLeftColor = b.borderRightColor = HudArt.Brass;
            b.borderTopLeftRadius = b.borderTopRightRadius = b.borderBottomLeftRadius = b.borderBottomRightRadius = 4;
            return e;
        }

        public static Label Word(string text, int size, VisualElement parent, string name = null)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            if (name != null) l.name = name;
            l.style.color = HudArt.Cream; l.style.fontSize = size;
            l.style.marginLeft = l.style.marginRight = 0; l.style.paddingLeft = l.style.paddingRight = 0;
            parent.Add(l);
            return l;
        }

        public static VisualElement Row(VisualElement parent)
        {
            var r = new VisualElement();
            r.style.flexDirection = FlexDirection.Row; r.style.alignItems = Align.Center; r.style.marginTop = 3;
            parent.Add(r);
            return r;
        }

        /// <summary>
        /// Enables or greys a button of these panels. The paper buttons' own grey (dim ink, no paper) cannot be read on
        /// the dark wood, so a greyed one keeps a dark face and pale words.
        /// </summary>
        public static void SetOn(Button bt, bool on, float off = 0.85f)
        {
            bool current = bt.ClassListContains("current");
            float opacity = on || current ? 1f : off;
            if (bt.enabledSelf == on && bt.style.opacity.value == opacity) return; // it looks so already
            bt.SetEnabled(on);
            bt.style.opacity = opacity;
            bt.style.backgroundColor = on || current ? (StyleColor)StyleKeyword.Null : new Color(0.25f, 0.18f, 0.11f, 0.9f);
            foreach (var l in bt.Query<Label>().ToList()) l.style.color = on ? (StyleColor)StyleKeyword.Null : current ? new Color(0.13f, 0.09f, 0.05f) : new Color(0.86f, 0.78f, 0.63f);
        }

        /// <summary>A small paper button with one word on it.</summary>
        public static Button Small(VisualElement parent, string name, string text, System.Action click)
        {
            var bt = new Button(click) { name = name, focusable = false };
            bt.ClearClassList();
            bt.AddToClassList("trade-button");
            bt.style.marginRight = 3; bt.style.marginBottom = 0; bt.style.minHeight = 22;
            bt.style.paddingLeft = bt.style.paddingRight = 6;
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            l.AddToClassList("trade-button__text");
            l.style.fontSize = 13;
            bt.Add(l);
            parent.Add(bt);
            return bt;
        }
    }
}
