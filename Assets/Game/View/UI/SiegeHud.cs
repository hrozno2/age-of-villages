using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The final battle's readout, top centre: the city's ward (how much of a blow its hall takes, and what weakens it)
    /// and each town with its hall's health, the player's first, then the allies, then the city. Posts a poster when a
    /// town falls or the ward weakens. Hidden in every match of two towns. Text changes only when what it shows does.
    /// </summary>
    public sealed class SiegeHud : IHudPart
    {
        const int City = BlackSpire.City;

        MatchRunner runner;
        VisualElement panel;
        Label ward;
        readonly VisualElement[] cells = new VisualElement[Sides.MaxSeats], fills = new VisualElement[Sides.MaxSeats];
        readonly Label[] names = new Label[Sides.MaxSeats];
        readonly int[] shownHp = new int[Sides.MaxSeats];
        readonly bool[] fallen = new bool[Sides.MaxSeats];
        Match boundTo;
        int shownTick = -1, shownWard = -1, shownOpen = -1;
        bool shownMuster, shownBanner;

        public void Build(VisualElement root, MatchRunner matchRunner)
        {
            runner = matchRunner;
            var old = root.Q("siege-readout");
            if (old != null) old.RemoveFromHierarchy();
            panel = new VisualElement { name = "siege-readout", pickingMode = PickingMode.Ignore };
            panel.AddToClassList("panel-wood");
            var s = panel.style;
            s.position = Position.Absolute; s.left = new Length(50, LengthUnit.Percent); s.marginLeft = -290; s.top = 250; s.width = 580;
            s.paddingLeft = s.paddingRight = 8; s.paddingTop = s.paddingBottom = 4;
            s.backgroundColor = new Color(0.16f, 0.11f, 0.07f, 0.86f);
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = 4;
            ward = Text(panel, 14, HudArt.Cream);
            ward.name = "siege-ward";
            ward.style.unityTextAlign = TextAnchor.MiddleCenter;
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.style.flexDirection = FlexDirection.Row;
            panel.Add(row);
            // Cell order: the player's town, the allies, the city last.
            for (int i = 0; i < cells.Length; i++)
            {
                int p = i == 0 ? 0 : i == cells.Length - 1 ? City : i + 1;
                var cell = new VisualElement { name = "siege-town-" + p, pickingMode = PickingMode.Ignore };
                cell.style.flexGrow = 1; cell.style.flexBasis = 0; cell.style.marginLeft = cell.style.marginRight = 3;
                names[p] = Text(cell, 13, HudArt.Cream);
                names[p].style.unityTextAlign = TextAnchor.MiddleCenter;
                names[p].style.overflow = Overflow.Hidden;
                names[p].style.textOverflow = TextOverflow.Ellipsis;
                var track = new VisualElement { pickingMode = PickingMode.Ignore };
                track.style.height = 7; track.style.marginBottom = 2;
                track.style.backgroundColor = new Color(0f, 0f, 0f, 0.45f);
                fills[p] = new VisualElement { pickingMode = PickingMode.Ignore };
                fills[p].style.height = new Length(100, LengthUnit.Percent);
                track.Add(fills[p]);
                cell.Add(track);
                row.Add(cell);
                cells[p] = cell;
            }
            panel.style.display = DisplayStyle.None;
            (root.Q("hud") ?? root).Add(panel);
            boundTo = null;
            Refresh();
        }

        static Label Text(VisualElement parent, int size, Color color)
        {
            var l = new Label { pickingMode = PickingMode.Ignore };
            l.AddToClassList("caption");
            l.style.fontSize = size;
            l.style.color = color;
            l.style.marginTop = l.style.marginBottom = 0;
            l.style.paddingTop = l.style.paddingBottom = 0;
            parent.Add(l);
            return l;
        }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            if (panel == null || m == null) return;
            var s = m.State;
            if (boundTo != m) Bind(m);
            if (!SeatSystem.Active(s) || s.Tick == shownTick) return;
            bool fresh = shownTick >= 0 && s.Tick > shownTick; // not after a load: what had fallen is no news
            shownTick = s.Tick;
            var d = m.Defs;
            for (int p = 0; p < s.Players.Length && p < cells.Length; p++)
            {
                int hp = HallPercent(s, d, p);
                if (hp == shownHp[p]) continue;
                shownHp[p] = hp;
                fills[p].style.width = new Length(hp, LengthUnit.Percent);
                if (hp > 0 || fallen[p]) continue;
                fallen[p] = true;
                names[p].style.color = HudArt.Neutral;
                names[p].text = Name(s, d, p) + " fell";
                if (fresh && p != runner.HumanPlayer && p != City) Post(MatchEventKind.TownAttack, p, "An allied town has fallen", Name(s, d, p) + " is out of the fight");
            }
            int w = Siege.WardPercent(s, d, City), open = Siege.Broken(s, d, City);
            bool muster = Siege.Mustering(s, d, runner.HumanPlayer), banner = Siege.BannerPercent(s, d, runner.HumanPlayer) < 100;
            if (w == shownWard && open == shownOpen && muster == shownMuster && banner == shownBanner) return;
            if (fresh && w > shownWard && shownWard >= 0) Post(MatchEventKind.Supplies, runner.HumanPlayer, "The city's ward weakens", "Its hall now takes " + w + "% of every blow");
            if (fresh && shownBanner && !banner) Post(MatchEventKind.Supplies, runner.HumanPlayer, "The Banner comes down", "From now on the four halls take every blow in full");
            shownBanner = banner; shownWard = w; shownOpen = open; shownMuster = muster;
            ward.text = (w >= 100 ? "The city's ward is broken: bring down its hall"
                : "The city's hall takes " + w + "% of a blow  •  clear a road of towers for more") + (muster ? "  •  MUSTER" : "")
                + (banner ? "\nThe Banner shields your four halls until " + Clock(d.siege.bannerTicks) : "");
        }

        void Bind(Match m)
        {
            boundTo = m;
            shownTick = -1; shownWard = shownOpen = -1; shownMuster = shownBanner = false;
            var s = m.State;
            bool on = SeatSystem.Active(s);
            panel.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (!on) return;
            panel.style.top = ObjectiveSystem.On(s) ? 340 : 250; // under the posters, and the objective's readout when there is one
            for (int p = 0; p < cells.Length; p++)
            {
                bool there = p < s.Players.Length;
                cells[p].style.display = there ? DisplayStyle.Flex : DisplayStyle.None;
                shownHp[p] = -1;
                fallen[p] = false;
                if (!there) continue;
                var c = HudArt.Side(p, runner.HumanPlayer);
                names[p].text = Name(s, m.Defs, p);
                names[p].style.color = HudArt.SideLight(p, runner.HumanPlayer);
                fills[p].style.backgroundColor = c;
            }
        }

        /// <summary>A town's name here: "You", its nation's short name, "Volunteers", or "The city".</summary>
        public string Name(MatchState s, GameDefs d, int p) { return Name(s, d, p, runner.HumanPlayer); }

        public static string Name(MatchState s, GameDefs d, int p, int human)
        {
            if (p == human) return "You";
            if (p == City) return "The city";
            var f = FactionSystem.Def(s, d, p);
            if (f == null || string.IsNullOrEmpty(f.name)) return "Volunteers";
            return f.name.StartsWith("The ") ? f.name.Substring(4) : f.name;
        }

        public static int HallPercent(MatchState s, GameDefs d, int p)
        {
            if (SeatSystem.IsOut(s, p)) return 0;
            int id = s.Occupancy.BuildingAt(s.Map.TownHalls[p]);
            for (int i = 0; id > 0 && i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Id != id) continue;
                int max = TownTech.MaxHp(s, d, b);
                return b.Hp <= 0 || max <= 0 ? 0 : Mathf.Max(1, (int)((long)b.Hp * 100 / max));
            }
            return 0;
        }

        static string Clock(int ticks) { int s = Mathf.RoundToInt(ticks * MatchRunner.TickSeconds); return s / 60 + ":" + (s % 60).ToString("00"); }

        static void Post(MatchEventKind kind, int side, string text, string sub)
        {
            if (MatchEvents.Current != null) MatchEvents.Current.Post(new MatchEvent { Kind = kind, Side = side, HeroDef = -1, Text = text, Sub = sub });
        }
    }
}
