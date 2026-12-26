using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The wells at a glance, over the right end of the bottom bar: how many of the hero stops' places are taken ("Hero stops
    /// 2 / 5"), then one small picture per well that stands, bright when a hero can use it and dim with the seconds left
    /// while it recharges. A hover says what it does, a click selects it. Not there in a match without wells. Read ten times
    /// a second at most, texts rebuilt only when they change.
    /// </summary>
    public sealed class WellsBar : IHudPart
    {
        public const string RowName = "wells-bar";
        const int Most = 8;

        sealed class Well { public VisualElement Box; public DrawnIcon Icon; public Label Left; public int Id, Def = -1, Seconds = -1; public bool Ready; }

        MatchRunner runner;
        PlacementController placement;
        VisualElement row;
        Label places;
        readonly List<Well> wells = new List<Well>();
        int shownTick = -1, shownTaken = -1, shownPlaces = -1;

        /// <summary>The words about main street now, and how many wells show ready (for tests).</summary>
        public static string Text { get; private set; } = "";
        public static int ReadyShown { get; private set; }

        public void Build(VisualElement root, MatchRunner matchRunner)
        {
            runner = matchRunner;
            var old = root.Q(RowName);
            if (old != null) old.RemoveFromHierarchy();
            Text = ""; ReadyShown = 0;
            wells.Clear();
            shownTick = shownTaken = shownPlaces = -1;
            // The core game: a small plate of its own over the bar's right end, clear of the building icons (owner, 26 Dec).
            bool core = CoreScreen.On(runner);
            var bar = core ? root.Q("hud") ?? root : root.Q("build-bar");
            row = HudArt.Box("wells-bar hidden" + (core ? " wells-bar--plate" : ""), bar, RowName);
            places = HudArt.Text("", "wells-bar__places", row, "wells-places");
            places.pickingMode = PickingMode.Position;
            HoverCard.Attach(places, Street);
            for (int i = 0; i < Most; i++)
            {
                var w = new Well();
                w.Box = HudArt.Box("well-chip hidden", row, "well-chip-" + i);
                w.Box.pickingMode = PickingMode.Position;
                w.Icon = new DrawnIcon("bathhouse");
                w.Box.Add(w.Icon);
                w.Left = HudArt.Text("", "well-chip__left", w.Box);
                HoverCard.Attach(w.Box, () => Card(w));
                w.Box.RegisterCallback<ClickEvent>(_ =>
                {
                    if (placement == null) placement = Object.FindAnyObjectByType<PlacementController>();
                    if (placement != null && !placement.InputBlocked) placement.Select(w.Id);
                });
                wells.Add(w);
            }
        }

        CardInfo Street()
        {
            var m = runner.Match;
            if (m == null) return null;
            var c = new CardInfo { Title = "Hero stops", Icon = "bathhouse" };
            c.Effects.Add((Stream.On(m.State) ? "Bathhouse, Livery and Powder House: " : "Bathhouse, Apothecary, Clock Tower, Livery and Powder House: ") + shownTaken + " of " + shownPlaces + " places taken");
            c.Effects.Add("A hero who walks up to one gets its effect at once; then it recharges");
            if (TownTech.HallTier(m.State, runner.HumanPlayer) < 3) c.Hint = "A bigger Town Hall gives another place.";
            return c;
        }

        CardInfo Card(Well w)
        {
            var m = runner.Match;
            if (m == null || w.Def < 0) return null;
            Building b = null;
            foreach (var x in m.State.Buildings) if (x.Id == w.Id) b = x;
            var well = WellSystem.Of(m.State, m.Defs, w.Def);
            if (b == null || well == null) return null;
            var c = new CardInfo { Title = m.Defs.buildings[w.Def].name, Icon = BuildingIcons.Key(m.Defs, w.Def) };
            c.Effects.Add(WellSystem.Describe(well, TownTech.Level(m.State, b)));
            c.Effects.Add(w.Ready ? "Ready for the next hero" : "Ready in " + w.Seconds + " s");
            c.Hint = "Click to see the building.";
            return c;
        }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || row == null || m.State.Tick == shownTick) return;
            var s = m.State; var d = m.Defs; int me = runner.HumanPlayer;
            shownTick = s.Tick;
            bool on = WellSystem.On(s, d);
            row.EnableInClassList("hidden", !on || (Stream.On(s) && WellSystem.Taken(s, d, me) == 0)); // the core game shows it with the first one built
            if (!on) { Text = ""; return; }
            if (s.Tick % 5 == 0 || shownTaken < 0)
            {
                int taken = WellSystem.Taken(s, d, me), all = WellSystem.Places(s, d, me);
                if (taken != shownTaken || all != shownPlaces)
                {
                    shownTaken = taken; shownPlaces = all;
                    places.text = Text = "Hero stops " + taken + " / " + all;
                    places.EnableInClassList("wells-bar__places--free", taken < all);
                }
            }
            int n = 0, ready = 0;
            for (int i = 0; i < s.Buildings.Count && n < Most; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner != me || b.Hp <= 0 || !b.Complete || WellSystem.Of(s, d, b.Def) == null) continue;
                var w = wells[n++];
                w.Id = b.Id;
                if (b.Def != w.Def)
                {
                    w.Def = b.Def;
                    w.Icon.Set(BuildingIcons.Key(d, b.Def), HudArt.Cream);
                    w.Seconds = -1;
                }
                bool now = WellSystem.Ready(d, b);
                int left = now ? 0 : Mathf.Max(1, HudArt.Seconds(b.Cooldown));
                if (now) ready++;
                if (left == w.Seconds) continue;
                w.Seconds = left; w.Ready = now;
                w.Left.text = now ? "" : left.ToString();
                w.Box.EnableInClassList("well-chip--ready", now);
            }
            ReadyShown = ready;
            for (int i = 0; i < Most; i++) wells[i].Box.EnableInClassList("hidden", i >= n);
        }
    }
}
