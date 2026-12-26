using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Hero-first round: one plain line over the resource bar ("resource-warning") when the town is held up by a
    /// resource, most important first: food run out; then the last thing the player tried that the stock could not pay
    /// ("Out of wood: the hall upgrade needs 120.") until it is paid for or hud.blockedSeconds pass; then gold piling up
    /// over hud.idleGold for hud.idleSeconds while wood or food is short. The line carries the fix as a button: buy
    /// what is missing at the Marketplace (enough lots to cover it), or place a Marketplace when the town has none.
    /// Any panel reports a refused purchase with <see cref="Report"/>.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class ResourceWarning : IHudPart
    {
        public const string RegionName = "resource-warning";

        static ResourceWarning current;

        MatchRunner runner;
        PlacementController placement;
        VisualElement line;
        Label text;
        Button fix;
        Label fixText;
        string shownText = "", shownFix = "";
        Resource fixGood = Resource.None;
        int fixLots;
        bool fixBuilds;
        string fixBuilding;

        // The last refused purchase.
        string blockedWhat;
        int blockedWood, blockedStone, blockedFood, blockedGold, blockedTick = int.MinValue;
        int idleSince = -1;

        /// <summary>Loss-feedback round: the line shows the town starving or a refused purchase (HeroPrompt then waits).</summary>
        public static bool Urgent { get; private set; }

        /// <summary>The line's text now, for tests ("" when hidden).</summary>
        public static string Text { get { return current != null && current.line != null && !current.line.ClassListContains("hidden") ? current.text.text : ""; } }

        /// <summary>The words on the line's button ("" without one), and what it does: the message list offers both.</summary>
        public static string FixText { get { return Text.Length > 0 && !current.fix.ClassListContains("hidden") ? current.shownFix : ""; } }
        public static void Fix() { if (current != null && current.runner != null && current.runner.Match != null) current.OnFix(); }

        /// <summary>Something the player tried could not be paid: what it was and its full price.</summary>
        public static void Report(string what, int wood, int food, int gold, int stone = 0)
        {
            var w = current;
            if (w == null || w.runner == null || w.runner.Match == null) return;
            w.blockedWhat = what; w.blockedWood = wood; w.blockedStone = stone; w.blockedFood = food; w.blockedGold = gold;
            w.blockedTick = w.runner.Match.State.Tick;
            w.Refresh();
            // An answer to a press: said every time, however lately it was said before.
            string fix = FixText;
            EventFeed.Post(NewsKind.Brass, "refused", Text, fix.Length > 0 ? fix : null, fix.Length > 0 ? Fix : (System.Action)null, "icon-i-gold", 0f);
        }

        public void Build(VisualElement root, MatchRunner runner)
        {
            current = this;
            this.runner = runner;
            placement = Object.FindAnyObjectByType<PlacementController>();
            var old = root.Q(RegionName);
            if (old != null) old.RemoveFromHierarchy();
            line = HudArt.Box("region resource-warning hidden", null, RegionName);
            line.pickingMode = PickingMode.Ignore;
            var inner = HudArt.Box("resource-warning__line", line);
            inner.Add(new DrawnIcon("buy", HudArt.Noon) { name = "resource-warning-icon" });
            text = HudArt.Text("", "resource-warning__text", inner, "resource-warning-text");
            fix = new Button(OnFix) { name = "resource-warning-fix", focusable = false };
            fix.ClearClassList();
            fix.AddToClassList("bar-trade__button");
            fix.AddToClassList("resource-warning__fix");
            fixText = HudArt.Text("", "bar-trade__text", fix);
            inner.Add(fix);
            var hud = root.Q("hud") ?? root;
            var dock = hud.Q("build-dock");
            if (dock != null) hud.Insert(hud.IndexOf(dock) + 1, line); else hud.Add(line);
            shownText = shownFix = "";
            blockedTick = int.MinValue; idleSince = -1; Urgent = false;
        }

        // What brings food back: a Depot beside a good field that has none near, else a Homestead on the next free field; null for neither.
        static string ForFood(MatchState s, GameDefs d, int player)
        {
            if (!Stream.On(s) || !Land.On(s)) return null;
            foreach (var b in s.Buildings)
            {
                if (b.Owner != player || !b.Complete || b.Hp <= 0 || Gathering.CampResource(d, b.Def) != Resource.Food || Land.YieldPercent(s, d, b) < 100) continue;
                var at = Gathering.Centre(d, b);
                var drop = Gathering.Dropoff(s, d, player, at);
                if (drop != null && Geo.DistSq(at, MovementSystem.NearestPoint(d, drop, at)) > 64L * Geo.Tile * Geo.Tile) return d.gather.depot;
            }
            return Land.FreeSite(s, d, player, Resource.Food) >= 0 ? "homestead" : null;
        }

        void OnFix()
        {
            if (fixBuilds)
            {
                int def = DefIndex.Building(runner.Match.Defs, fixBuilding);
                if (placement != null && def >= 0 && !placement.InputBlocked) placement.Begin(def);
                return;
            }
            if (fixGood != Resource.None) MarketTrades.Trade(runner, placement, fixGood, true, fixLots);
        }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || line == null) return;
            var s = m.State; var d = m.Defs;
            int player = runner.HumanPlayer;
            var p = s.Players[player];
            var hr = d.hud;
            int lot = Mathf.Max(1, MarketSystem.Lot(s, d));
            string msg = "";
            Resource good = Resource.None;
            int shortBy = 0;

            // 1. Food run out.
            if (p.Food < 1000 && p.Population > 0)
            {
                msg = "Out of food: your people are starving.";
                good = Resource.Food; shortBy = lot;
            }
            // 2. The last refused purchase, while it is still short.
            int blockedFor = (hr != null && hr.blockedSeconds > 0 ? hr.blockedSeconds : 12) * 10;
            if (msg.Length == 0 && blockedWhat != null && s.Tick - blockedTick <= blockedFor && s.Tick >= blockedTick)
            {
                int w = blockedWood - p.Wood / 1000, st = blockedStone - p.Stone / 1000, f = blockedFood - p.Food / 1000, g = blockedGold - p.Gold / 1000;
                if (w > 0) { msg = "Out of wood: " + blockedWhat + " needs " + blockedWood + "."; good = Resource.Wood; shortBy = w; }
                else if (st > 0) { msg = "Out of stone: " + blockedWhat + " needs " + blockedStone + "."; good = Resource.Stone; shortBy = st; }
                else if (f > 0) { msg = "Out of food: " + blockedWhat + " needs " + blockedFood + "."; good = Resource.Food; shortBy = f; }
                else if (g > 0) msg = "Out of gold: " + blockedWhat + " needs " + blockedGold + ".";
                else blockedWhat = null;
            }
            // 3. Gold idle while wood or food is short.
            int idleGold = hr != null && hr.idleGold > 0 ? hr.idleGold : 400;
            int idleTicks = (hr != null && hr.idleSeconds > 0 ? hr.idleSeconds : 30) * 10;
            bool woodShort = p.Wood < (hr != null && hr.shortWood > 0 ? hr.shortWood : 150) * 1000;
            bool foodShort = p.Food < (hr != null && hr.shortFood > 0 ? hr.shortFood : 100) * 1000;
            bool idle = p.Gold >= idleGold * 1000 && (woodShort || foodShort);
            if (!idle) idleSince = -1;
            else if (idleSince < 0 || idleSince > s.Tick) idleSince = s.Tick;
            Urgent = msg.Length > 0;
            if (msg.Length == 0 && idle && s.Tick - idleSince >= idleTicks && !HeroPrompt.Showing) // the louder prompt first
            {
                good = woodShort ? Resource.Wood : Resource.Food;
                msg = (p.Gold / 1000) + " gold sits idle while " + (good == Resource.Wood ? "wood" : "food") + " is short.";
                shortBy = lot * Mathf.Max(1, d.market != null && d.market.bulkLots > 0 ? d.market.bulkLots : 1);
            }

            // The fix.
            string fixLabel = "";
            fixBuilds = false; fixGood = Resource.None; fixLots = 0;
            string land = good == Resource.Food && p.Food < 1000 ? ForFood(s, d, player) : null;
            if (land != null)
            {
                fixBuilds = true; fixBuilding = land;
                fixLabel = "Build a " + d.buildings[DefIndex.Building(d, land)].name;
                msg = land == d.gather.depot ? "Out of food: the way from your field is long. A Depot beside it shortens it." : "Out of food: your fields give too little. Open the next one.";
            }
            else if (good != Resource.None)
            {
                if (MarketSystem.FirstMarket(s, d, player) != null)
                {
                    fixGood = good;
                    int cap = d.market != null && d.market.bulkLots > 0 ? d.market.bulkLots * 2 : 2;
                    fixLots = Mathf.Clamp((shortBy + lot - 1) / lot, 1, cap);
                    fixLabel = "Buy " + good.ToString().ToLowerInvariant() + (fixLots > 1 ? " x" + fixLots : "");
                }
                else if (!MarketSystem.HasMarket(s, d, player))
                {
                    fixBuilds = true; fixBuilding = MarketSystem.MarketId;
                    fixLabel = "Build a Marketplace";
                }
                else fixLabel = "";
            }
            line.EnableInClassList("hidden", msg.Length == 0);
            if (msg != shownText) { text.text = msg; shownText = msg; }
            if (fixLabel != shownFix) { fixText.text = fixLabel; shownFix = fixLabel; }
            fix.EnableInClassList("hidden", fixLabel.Length == 0);
        }
    }
}
