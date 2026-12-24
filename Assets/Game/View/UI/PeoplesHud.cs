using System.Text;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Peoples round: one compact row under the resource strip, left of the Advanced stats button, for the mechanic of
    /// the player's own people. An Orc town: the Ruckus meter (drawn: its fill, a notch at the build mark, one where the
    /// roar ends and the roar mark at its end), the points beside it and the Scrap-Sling's state. A Human town: how
    /// many of its training and hero buildings are supplied, and the Armoured Freight, a button per lane. Each has a
    /// hover card with the data's numbers. Hidden for any other people. The text is rebuilt only when what it says
    /// changes; the meter is drawn, not built of elements. Adds the world view (<see cref="PeoplesView"/>) too.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class PeoplesHud : IHudPart
    {
        public const string RowName = "peoples-row";

        /// <summary>What the row says now, for tests: "" when hidden.</summary>
        public static string LastLine { get; private set; } = "";

        static readonly Color Wood = new Color(0.16f, 0.11f, 0.07f, 0.9f), Trough = new Color(0.07f, 0.045f, 0.03f, 1f);
        static readonly Color Ember = new Color(0.86f, 0.36f, 0.14f, 1f), Good = new Color(0.56f, 0.88f, 0.42f, 1f), Bad = new Color(0.95f, 0.45f, 0.36f, 1f);

        MatchRunner runner;
        VisualElement row, meter;
        Label title, value, state, chip;
        readonly Button[] lanes = new Button[3];
        readonly Label[] laneText = new Label[3];
        PeopleKind kind;
        int shownTick = int.MinValue, shownPoints = -1, lastPoints = -1;
        bool shownRoar;
        string shownValue, shownState, shownChip;
        readonly bool[] laneOn = { true, true, true };
        // What the row was last built from: nothing is rebuilt, and no text made, while these stand.
        int sigA = int.MinValue, sigB = int.MinValue, sigC = int.MinValue, sigD = int.MinValue;

        bool Same(int a, int b, int c, int d)
        {
            if (a == sigA && b == sigB && c == sigC && d == sigD) return true;
            sigA = a; sigB = b; sigC = c; sigD = d;
            return false;
        }
        Match boundTo;

        public void Build(VisualElement root, MatchRunner matchRunner)
        {
            runner = matchRunner;
            var old = root.Q(RowName);
            if (old != null) old.RemoveFromHierarchy();
            LastLine = "";
            boundTo = null; shownTick = int.MinValue;
            var hud = root.Q("hud") ?? root;

            row = new VisualElement { name = RowName, pickingMode = PickingMode.Position };
            var s = row.style;
            s.position = Position.Absolute; s.left = 264; s.top = 124; s.height = 26;
            s.flexDirection = FlexDirection.Row; s.alignItems = Align.Center;
            s.paddingLeft = 8; s.paddingRight = 6;
            s.backgroundColor = Wood;
            s.borderTopWidth = s.borderBottomWidth = s.borderLeftWidth = s.borderRightWidth = 1;
            s.borderTopColor = s.borderBottomColor = s.borderLeftColor = s.borderRightColor = new Color(HudArt.Brass.r, HudArt.Brass.g, HudArt.Brass.b, 0.7f);
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = 3;
            s.display = DisplayStyle.None;
            hud.Add(row);

            title = Text(row, HudArt.Brass, true);
            meter = new VisualElement { name = "ruckus-meter", pickingMode = PickingMode.Ignore };
            meter.style.width = 108; meter.style.height = 12; meter.style.marginLeft = 6; meter.style.marginRight = 6; meter.style.flexShrink = 0;
            meter.generateVisualContent += DrawMeter;
            row.Add(meter);
            value = Text(row, HudArt.Cream, true);
            state = Text(row, HudArt.Cream, false);
            state.style.marginLeft = 6;
            chip = Text(row, HudArt.Cream, false);
            chip.style.marginLeft = 8;
            for (int i = 0; i < lanes.Length; i++)
            {
                int lane = i;
                var b = new Button(() => Call(lane)) { name = "freight-lane-" + i, focusable = false };
                b.ClearClassList();
                b.AddToClassList("bar-trade__button");
                b.style.height = 20; b.style.marginLeft = 4; b.style.marginTop = 0; b.style.marginBottom = 0; b.style.flexShrink = 0;
                laneText[i] = HudArt.Text("", "bar-trade__text", b);
                laneText[i].style.fontSize = 13;
                row.Add(b);
                lanes[i] = b;
                HoverCard.Attach(b, () => FreightCard(lane));
                laneOn[i] = true;
            }
            HoverCard.Attach(row, Card);

            if (runner != null && runner.GetComponent<PeoplesView>() == null) runner.gameObject.AddComponent<PeoplesView>();
        }

        static Label Text(VisualElement parent, Color color, bool bold)
        {
            var l = new Label { pickingMode = PickingMode.Ignore };
            var s = l.style;
            s.fontSize = 13; s.color = color; s.marginLeft = s.marginRight = s.marginTop = s.marginBottom = 0;
            s.paddingLeft = s.paddingRight = s.paddingTop = s.paddingBottom = 0;
            s.unityTextAlign = TextAnchor.MiddleLeft; s.flexShrink = 0;
            if (bold) s.unityFontStyleAndWeight = FontStyle.Bold;
            parent.Add(l);
            return l;
        }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || row == null) return;
            if (!ReferenceEquals(m, boundTo)) Bind(m);
            if (kind == PeopleKind.None || m.State.Tick == shownTick) return;
            shownTick = m.State.Tick;
            if (kind == PeopleKind.Ruckus) RefreshRuckus(m.State, m.Defs);
            else RefreshSupply(m.State, m.Defs);
        }

        void Bind(Match m)
        {
            boundTo = m;
            var d = m.Defs;
            kind = d.peoples == null || Stream.On(m.State) ? PeopleKind.None : PeoplesSystem.Kind(m.State, runner.HumanPlayer);
            if (kind == PeopleKind.Ruckus && d.peoples.ruckus == null) kind = PeopleKind.None;
            if (kind == PeopleKind.Supply && d.peoples.supply == null) kind = PeopleKind.None;
            row.style.display = kind == PeopleKind.None ? DisplayStyle.None : DisplayStyle.Flex;
            shownValue = shownState = shownChip = null; shownPoints = lastPoints = -1; shownRoar = false;
            sigA = sigB = sigC = sigD = int.MinValue;
            LastLine = "";
            bool ruckus = kind == PeopleKind.Ruckus;
            meter.style.display = ruckus ? DisplayStyle.Flex : DisplayStyle.None;
            value.style.display = ruckus ? DisplayStyle.Flex : DisplayStyle.None;
            for (int i = 0; i < lanes.Length; i++) Show(i, false);
            if (kind == PeopleKind.None) return;
            title.text = (ruckus ? d.peoples.ruckus.name : d.peoples.supply.name).ToUpperInvariant();
            if (!ruckus)
            {
                int n = Mathf.Min(lanes.Length, m.State.Map.Lanes.Length);
                for (int i = 0; i < n; i++) laneText[i].text = LaneWord(i, m.State.Map.Lanes.Length);
            }
        }

        void Show(int lane, bool on)
        {
            if (laneOn[lane] == on) return;
            laneOn[lane] = on;
            lanes[lane].style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>The lane's short word on its freight button: North, Main, South on three lanes.</summary>
        public static string LaneWord(int lane, int laneCount)
        {
            var names = HeroNames.LaneNames;
            if (laneCount == 1) return "Send";
            if (laneCount == names.Length && lane >= 0 && lane < names.Length)
            {
                string n = names[lane];
                int space = n.IndexOf(' ');
                return space > 0 ? n.Substring(0, space) : n;
            }
            return "Trail " + (lane + 1);
        }

        // ---- The Ruckus ----

        void RefreshRuckus(MatchState s, GameDefs d)
        {
            var r = d.peoples.ruckus;
            int me = runner.HumanPlayer;
            int points = RuckusSystem.Points(s, me);
            bool roar = RuckusSystem.Roaring(s, me);
            int slingSeconds = r.sling != null && s.Lane.Camps.Length > 0 ? HudArt.Seconds(RuckusSystem.SlingWait(s, me)) : -1;
            if (Same(points, roar ? 1 : 0, RuckusSystem.BuildsFaster(s, d, me) ? 1 : 0, slingSeconds)) return;
            if (points != shownPoints || roar != shownRoar)
            {
                shownPoints = lastPoints = points; shownRoar = roar;
                meter.MarkDirtyRepaint();
            }
            string v = points.ToString();
            if (v != shownValue) { shownValue = v; value.text = v; }
            string st = roar ? "ROAR +" + r.attackSpeedPercent + "% attack" : RuckusSystem.BuildsFaster(s, d, me) ? "builder +" + r.buildPercent + "%" : "";
            if (st != shownState)
            {
                shownState = st; state.text = st;
                state.style.color = roar ? HudArt.Noon : Good;
                state.style.display = st.Length == 0 ? DisplayStyle.None : DisplayStyle.Flex;
            }
            string c = "";
            if (r.sling != null && s.Lane.Camps.Length > 0)
            {
                int wait = RuckusSystem.SlingWait(s, me);
                c = wait > 0 ? "Sling " + HudArt.Clock(HudArt.Seconds(wait)) : "Sling ready";
            }
            if (c != shownChip)
            {
                shownChip = c; chip.text = c;
                chip.style.color = c.EndsWith("ready") ? Good : HudArt.Cream;
                chip.style.display = c.Length == 0 ? DisplayStyle.None : DisplayStyle.Flex;
            }
            LastLine = title.text + " " + v + (st.Length > 0 ? " " + st : "") + (c.Length > 0 ? " | " + c : "");
        }

        // The trough, the fill (ember; noon while roaring), then the notches: the build mark and where the roar ends.
        void DrawMeter(MeshGenerationContext ctx)
        {
            var m = runner != null ? runner.Match : null;
            var r = m != null && m.Defs.peoples != null ? m.Defs.peoples.ruckus : null;
            if (r == null || r.max <= 0) return;
            var rect = meter.contentRect;
            float w = rect.width, h = rect.height;
            if (w < 2f || h < 2f) return;
            var p = ctx.painter2D;
            Fill(p, 0, 0, w, h, Trough);
            float f = Mathf.Clamp01(Mathf.Max(0, lastPoints) / (float)r.max);
            if (f > 0f) Fill(p, 1, 1, Mathf.Max(1f, (w - 2) * f), h - 2, shownRoar ? HudArt.Noon : Ember);
            Fill(p, Mathf.Round((w - 2) * r.buildAt / r.max), 0, 1.5f, h, HudArt.Cream);
            if (r.roarEndsBelow < r.roarAt) Fill(p, Mathf.Round((w - 2) * r.roarEndsBelow / r.max), h * 0.5f, 1.5f, h * 0.5f, HudArt.Brass);
            p.strokeColor = HudArt.Brass; p.lineWidth = 1f;
            p.BeginPath(); p.MoveTo(new Vector2(0.5f, 0.5f)); p.LineTo(new Vector2(w - 0.5f, 0.5f)); p.LineTo(new Vector2(w - 0.5f, h - 0.5f)); p.LineTo(new Vector2(0.5f, h - 0.5f)); p.ClosePath(); p.Stroke();
        }

        static void Fill(Painter2D p, float x, float y, float w, float h, Color c)
        {
            p.fillColor = c;
            p.BeginPath(); p.MoveTo(new Vector2(x, y)); p.LineTo(new Vector2(x + w, y)); p.LineTo(new Vector2(x + w, y + h)); p.LineTo(new Vector2(x, y + h)); p.ClosePath(); p.Fill();
        }

        // ---- The Supply Line ----

        void RefreshSupply(MatchState s, GameDefs d)
        {
            var r = d.peoples.supply;
            int me = runner.HumanPlayer;
            string st; Color col = HudArt.Cream;
            bool depot = SupplyLine.HasDepot(s, d, me);
            int supplied = 0, total = 0;
            if (depot) SupplyLine.Count(s, d, me, out supplied, out total);
            bool canPay = r.freight != null && s.Players[me].Gold >= r.freight.costGold * 1000;
            if (Same(depot ? 1 : 0, supplied * 1000 + total, r.freight != null ? HudArt.Seconds(SupplyLine.FreightWait(s, me)) : -1, canPay ? 1 : 0)) return;
            if (!depot) st = "no " + r.building.name;
            else
            {
                st = "supplied " + supplied + "/" + total;
                col = total == 0 ? HudArt.Cream : supplied == total ? Good : Bad;
            }
            if (st != shownState) { shownState = st; state.text = st; state.style.color = col; }

            string c = "";
            int laneCount = Mathf.Min(lanes.Length, s.Map.Lanes.Length);
            bool buttons = false;
            if (r.freight != null && depot && laneCount > 0)
            {
                int wait = SupplyLine.FreightWait(s, me);
                if (wait > 0) c = "Freight " + HudArt.Clock(HudArt.Seconds(wait));
                else { c = "Freight:"; buttons = true; }
            }
            if (c != shownChip)
            {
                shownChip = c; chip.text = c;
                chip.style.display = c.Length == 0 ? DisplayStyle.None : DisplayStyle.Flex;
            }
            bool afford = r.freight != null && s.Players[me].Gold >= r.freight.costGold * 1000;
            for (int i = 0; i < lanes.Length; i++)
            {
                Show(i, buttons && i < laneCount);
                if (buttons && i < laneCount) lanes[i].EnableInClassList("greyed", !afford);
            }
            LastLine = title.text + " " + st + (c.Length > 0 ? " | " + c : "");
        }

        void Call(int lane)
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || runner.Paused || m.State.Winner != Winner.None || kind != PeopleKind.Supply) return;
            var result = SupplyLine.CheckFreight(m.State, m.Defs, runner.HumanPlayer, lane);
            if (result == PeoplesResult.CannotAfford) { ResourceWarning.Report("the " + m.Defs.peoples.supply.freight.name, 0, 0, m.Defs.peoples.supply.freight.costGold); return; }
            if (result != PeoplesResult.Ok) return;
            runner.Enqueue(new CallFreight { Player = runner.HumanPlayer, Lane = lane });
        }

        // ---- Cards ----

        CardInfo Card()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || kind == PeopleKind.None) return null;
            return kind == PeopleKind.Ruckus ? RuckusCard(m.State, m.Defs, runner.HumanPlayer) : SupplyCard(m.State, m.Defs, runner.HumanPlayer);
        }

        /// <summary>The Ruckus meter's card: where it stands and every mark, with the data's numbers.</summary>
        public static CardInfo RuckusCard(MatchState s, GameDefs d, int player)
        {
            var r = d.peoples.ruckus;
            var c = new CardInfo { Title = r.name + ": " + RuckusSystem.Points(s, player) + " of " + r.max, Icon = "boon" };
            c.Effects.Add("Rises " + Milli(r.gainPerHit) + " for each blow your fighters and heroes land, " + Milli(r.gainPerHurt) + " for each they take");
            c.Effects.Add("Drains " + Milli(r.decayPerTick * 10) + " a second, always");
            c.Effects.Add("From " + r.buildAt + ": your builder works " + r.buildPercent + "% faster" + (RuckusSystem.BuildsFaster(s, d, player) ? " (on now)" : ""));
            c.Effects.Add("At " + r.roarAt + " the town roars: fighters attack " + r.attackSpeedPercent + "% faster, heroes "
                + (r.roarRetreatPercent == 0 ? "do not turn back for low health" : "turn back at " + r.roarRetreatPercent + "% of their usual health")
                + ", until it falls under " + r.roarEndsBelow + (RuckusSystem.Roaring(s, player) ? " (roaring now)" : ""));
            if (r.sling != null && r.sling.building != null)
            {
                var b = r.sling.building;
                if (s.Lane.Camps.Length == 0) c.Needs.Add(r.sling.name + ": this map has no camps to throw a post at");
                else
                {
                    c.Effects.Add(r.sling.name + " (Defence tab): throws a ready-built " + b.name + " (" + b.hp + " health, " + b.towerDamage + " damage a shot) within "
                        + r.sling.campReach + " tiles of a camp your fighters can see. " + b.costWood + " wood; it falls apart after "
                        + HudArt.Clock(HudArt.Seconds(r.sling.lifeTicks)) + "; one every " + HudArt.Clock(HudArt.Seconds(r.sling.cooldownTicks)));
                    int wait = RuckusSystem.SlingWait(s, player);
                    if (wait > 0) c.Blocked = r.sling.name + " ready in " + HudArt.Clock(HudArt.Seconds(wait));
                }
            }
            c.Hint = "Keep fighting to keep it up: a quiet town cools off";
            return c;
        }

        /// <summary>The Supply Line's card: what a supplied building gives and which of the town's are not supplied now.</summary>
        public static CardInfo SupplyCard(MatchState s, GameDefs d, int player)
        {
            var r = d.peoples.supply;
            var c = new CardInfo { Title = r.name, Icon = "boon" };
            c.Effects.Add("Roads run free from a " + r.building.name + " to training and hero buildings within " + r.roadReach + " tiles");
            c.Effects.Add("Fighters from a supplied training building: +" + r.fighterPercent + "% health and damage");
            c.Effects.Add("Any supplied hero building: heroes come back " + r.respawnPercent + "% sooner");
            c.Effects.Add("An enemy standing on a road cuts it for " + HudArt.Seconds(r.cutTicks) + " seconds");
            if (!SupplyLine.HasDepot(s, d, player))
            {
                c.Blocked = "No " + r.building.name + " standing: nothing is supplied";
                c.Hint = "Build one from the Town tab (" + r.building.costWood + " wood, " + r.building.costGold + " gold)";
                return c;
            }
            var sb = new StringBuilder();
            int depot = PeoplesSystem.DepotDef(s, d), missing = 0;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner != player || b.Def == depot || !b.Complete || b.Hp <= 0) continue;
                if (!SupplyLine.IsTraining(d, b.Def) && !SupplyLine.IsHeroBuilding(d, b.Def)) continue;
                if (SupplyLine.Supplied(s, d, b)) continue;
                int cut = SupplyLine.CutTicks(s, b.Id);
                if (missing++ > 0) sb.Append(", ");
                sb.Append(d.buildings[b.Def].name).Append(cut > 0 ? " (road cut, " + HudArt.Seconds(cut) + " s)" : " (out of reach)");
            }
            if (missing > 0) c.Needs.Add("Not supplied: " + sb);
            else c.Hint = "Every training and hero building is supplied";
            return c;
        }

        CardInfo FreightCard(int lane)
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || kind != PeopleKind.Supply || m.Defs.peoples.supply.freight == null || m.Defs.train == null) return null;
            var s = m.State; var d = m.Defs; var f = d.peoples.supply.freight;
            string where = s.Map.TownHalls.Length > 2 ? "the Spire road" : lane < s.Map.Lanes.Length && s.Map.Lanes.Length == HeroNames.LaneNames.Length ? HeroNames.LaneNames[lane] : "the trail";
            var c = new CardInfo { Title = f.name + ": " + where, Icon = "boon", Gold = f.costGold };
            c.Effects.Add("A freight runs the trail from your town, " + HudArt.Seconds(f.warningTicks) + " s after the call");
            c.Effects.Add("Each enemy fighter or hero on the trail as it passes takes " + (d.train.damageFlat * f.trainDamagePercent / 100) + " + "
                + (d.train.damagePercent * f.trainDamagePercent / 100) + "% of its health, once");
            c.Effects.Add("Your own are waved through. One call every " + HudArt.Clock(HudArt.Seconds(f.cooldownTicks)));
            switch (SupplyLine.CheckFreight(s, d, runner.HumanPlayer, lane))
            {
                case PeoplesResult.CannotAfford: c.Blocked = "Not enough gold"; break;
                case PeoplesResult.Cooldown: c.Blocked = "Ready in " + HudArt.Clock(HudArt.Seconds(SupplyLine.FreightWait(s, runner.HumanPlayer))); break;
                case PeoplesResult.NoDepot: c.Blocked = "Needs a " + d.peoples.supply.building.name; break;
            }
            return c;
        }

        // Milli-points as a short number: 500 is 0.5, 1500 is 1.5.
        static string Milli(int milli) { return (milli / 1000f).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture); }
    }
}
