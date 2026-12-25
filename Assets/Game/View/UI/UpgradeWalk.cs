using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Choosing an upgrade building by building (owner, 25 Dec), for a kind whose upgrade is another choice each time: the
    /// Watchtowers, Gatling or Sharpshooter. The town board's button starts it; the camera goes to the first one, which lights
    /// up, and a small panel over the bottom bar asks which it shall be, then the next one. "Later" or Esc leaves it at any
    /// time and the board's button goes on with those still left; "Skip" passes one over until the round is through.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class UpgradeWalk
    {
        public const string PanelName = "upgrade-walk";
        const int RefreshTicks = 5;

        static UpgradeWalk current;

        readonly MatchRunner runner;
        readonly PlacementController placement;
        readonly OverlayView overlay;
        readonly VisualElement panel, choices;
        readonly Label title;
        readonly List<StreamBoard.Buy> buys = new List<StreamBoard.Buy>();
        readonly List<int> options = new List<int>(), left = new List<int>(), lit = new List<int>();
        // Passed over in this round, and chosen already (the order lands a tick later).
        readonly HashSet<int> skipped = new HashSet<int>(), chosen = new HashSet<int>();
        int def = -1, at; // the kind being walked (-1: not now) and the building asked about
        int shownTick = int.MinValue;

        public UpgradeWalk(VisualElement hud, MatchRunner runner)
        {
            current = this;
            this.runner = runner;
            placement = Object.FindAnyObjectByType<PlacementController>();
            overlay = runner.GetComponent<OverlayView>();
            var old = hud.Q(PanelName);
            if (old != null) old.RemoveFromHierarchy();
            panel = new VisualElement { name = PanelName, pickingMode = PickingMode.Position };
            PanelKit.Frame(panel);
            title = HudArt.Text("", "uw-title", panel, "upgrade-walk-title");
            choices = HudArt.Box("uw-choices", panel);
            var foot = HudArt.Box("uw-foot", panel);
            Small(foot, "upgrade-walk-skip", "Skip this one", Skip);
            Small(foot, "upgrade-walk-later", "Later (Esc)", () => Stop());
            HoverCard.Tooltips(panel);
            panel.style.display = DisplayStyle.None;
            hud.Add(panel);
        }

        static void Small(VisualElement parent, string name, string word, System.Action click)
        {
            var b = new Button(click) { name = name, focusable = false };
            b.ClearClassList();
            b.AddToClassList("tb-close");
            HudArt.Text(word, "tb-close__text", b);
            parent.Add(b);
        }

        /// <summary>Leaves the walk; what is left stays for the next time. False when none was under way.</summary>
        public static bool Stop()
        {
            if (current == null || current.def < 0) return false;
            current.def = -1;
            current.panel.style.display = DisplayStyle.None;
            if (current.overlay != null) current.overlay.Light(null);
            return true;
        }

        /// <summary>Starts, or goes on, with this kind of building.</summary>
        public void Start(int kind)
        {
            var m = runner.Match;
            if (m == null) return;
            def = kind;
            chosen.Clear();
            TownTech.UpgradesOf(m.Defs, def, options);
            choices.Clear();
            buys.Clear();
            foreach (int option in options)
            {
                int to = option;
                var box = HudArt.Box("uw-choice", choices);
                var icon = new DrawnIcon(BuildingIcons.Key(m.Defs, option), HudArt.Cream);
                icon.AddToClassList("uw-choice__icon");
                box.Add(icon);
                var side = HudArt.Box("tb-card__side", box);
                HudArt.Text(m.Defs.buildings[option].name, "tb-card__name", side);
                var buy = new StreamBoard.Buy(side, "upgrade-walk-" + m.Defs.buildings[option].id, () => Choose(to));
                buys.Add(buy);
            }
            panel.style.display = DisplayStyle.Flex;
            Next();
        }

        // Those of the kind still to be chosen for.
        void Count(MatchState s, int me, int kind)
        {
            left.Clear();
            foreach (var b in s.Buildings)
            {
                if (b.Def != kind || b.Owner != me || b.Hp <= 0 || !b.Complete || chosen.Contains(b.Id)) continue;
                var e = TownTech.Entry(s, b.Id);
                if (e != null && e.Job == TechJob.Upgrade) continue;
                left.Add(b.Id);
            }
        }

        // To the nearest one left that was not passed over; with none, the round is through.
        void Next()
        {
            var s = runner.Match.State;
            Count(s, runner.HumanPlayer, def);
            var from = s.Buildings.Find(x => x.Id == at);
            Building best = null;
            long near = long.MaxValue;
            foreach (int id in left)
            {
                if (skipped.Contains(id)) continue;
                var b = s.Buildings.Find(x => x.Id == id);
                long dx = from != null ? b.Origin.X - from.Origin.X : 0, dy = from != null ? b.Origin.Y - from.Origin.Y : 0;
                if (dx * dx + dy * dy < near) { near = dx * dx + dy * dy; best = b; }
            }
            if (best == null) { skipped.Clear(); Stop(); return; }
            at = best.Id;
            lit.Clear();
            lit.Add(at);
            if (overlay != null) overlay.Light(lit);
            MatchNews.Look(WorldSpace.TileCenter(best.Origin));
            shownTick = int.MinValue;
        }

        void Skip() { if (def < 0) return; skipped.Add(at); Next(); }

        void Choose(int to)
        {
            var m = runner.Match;
            if (def < 0 || m == null || (placement != null && placement.InputBlocked)) return;
            if (TownTech.CheckUpgrade(m.State, m.Defs, runner.HumanPlayer, at, to) != TechResult.Ok) return;
            runner.Enqueue(new UpgradeTower { Player = runner.HumanPlayer, BuildingId = at, Into = to });
            chosen.Add(at);
            Next();
        }

        public void Refresh(bool on)
        {
            if (def < 0) return;
            if (!on) { Stop(); return; }
            var s = runner.Match.State; var d = runner.Match.Defs;
            if (s.Tick < shownTick + RefreshTicks && s.Tick >= shownTick) return;
            shownTick = s.Tick;
            int me = runner.HumanPlayer;
            Count(s, me, def);
            if (!left.Contains(at)) { Next(); return; } // it fell, or was upgraded on its own card
            bool blocked = placement != null && placement.InputBlocked;
            PanelKit.Set(title, "Choose for this " + d.buildings[def].name + (left.Count > 1 ? " (" + left.Count + " left)" : " (the last one)"));
            for (int i = 0; i < buys.Count; i++)
            {
                var r = TownTech.CheckUpgrade(s, d, me, at, options[i]);
                var price = BountyBoard.Price(s, me, TownTech.UpgradePrice(d, options[i]));
                buys[i].Show("Choose", price, true, r == TechResult.Ok && !blocked, true);
                buys[i].Button.tooltip = r == TechResult.Ok ? BuyPanel.TowerEffect(d.buildings[options[i]]) : BuyPanel.Reason(r, s, d, me, at, price, d.buildings[options[i]].hallTier);
            }
        }

        /// <summary>The board's button for a kind of building: how many are left to choose for, or why not yet.</summary>
        internal void FillButton(MatchState s, GameDefs d, int me, StreamBoard.Buy buy, int kind, bool blocked)
        {
            if (def < 0) chosen.Clear();
            Count(s, me, kind);
            TownTech.UpgradesOf(d, kind, options);
            int tier = int.MaxValue;
            foreach (int option in options) tier = Mathf.Min(tier, d.buildings[option].hallTier);
            bool open = TownTech.HallTier(s, me) >= tier;
            buy.Show(left.Count == 0 ? "All chosen" : "Choose upgrades", new TechPrice(), false, open && left.Count > 0 && !blocked, left.Count > 0);
            buy.Button.tooltip = left.Count == 0 ? "" : !open ? "Needs " + TownTech.TierName(d, tier) : "Goes from one to the next and asks which upgrade each shall get. Leave at any time and go on later";
        }
    }
}
