using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>One side's heroes in four numbers: average level (tenths), items owned, hero gold (purses plus what their
    /// items cost), lane towers standing.</summary>
    public struct TeamTally
    {
        public int LevelTenths, Items, Gold, Towers;

        public static TeamTally Of(MatchState s, GameDefs d, int player)
        {
            var t = new TeamTally();
            int n = 0, levels = 0;
            for (int i = 0; i < s.Heroes.Length; i++)
            {
                var h = s.Heroes[i];
                if (h.Owner != player) continue;
                n++; levels += h.Level;
                t.Items += h.Items.Count;
                t.Gold += h.Purse / 1000;
                if (d.shop != null) foreach (var it in h.Items) if (it >= 0 && it < d.shop.items.Count) t.Gold += d.shop.items[it].price;
            }
            t.LevelTenths = n > 0 ? levels * 10 / n : 0;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner == player && b.Hp > 0 && d.buildings[b.Def].laneTier > 0) t.Towers++;
            }
            return t;
        }

        public static string Level(int tenths) { return (tenths / 10) + "." + (tenths % 10); }
    }

    /// <summary>
    /// Hero-first round: under the score header, always on, your five against theirs in four cells (average level, items,
    /// hero gold, towers), each "yours v theirs" with an up, down or level mark in the good, bad or plain colour, and a
    /// hint line when your heroes trail by hud.hintLevelsBehind levels or hud.hintItemsBehind items saying what would
    /// help most. Region "compare-strip".
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class CompareStrip : IHudPart
    {
        sealed class Cell { public Label Value; public DrawnIcon Mark; public string Shown = ""; public int Sign = 2; }

        MatchRunner runner;
        VisualElement region;
        Label hint;
        Button feast;
        readonly Cell[] cells = new Cell[4];
        string shownHint = "";
        int shownTick = int.MinValue;

        /// <summary>The hint line now, for tests.</summary>
        public static string Hint { get; private set; }

        /// <summary>Glue round: the moments' hints (enemy calls, the Thunderbird, no calls, off-focus town), ahead of the rest.</summary>
        public static readonly PlayHints Moments = new PlayHints();
        TutorialOverlay tutorial;

        public void Build(VisualElement root, MatchRunner runner)
        {
            this.runner = runner;
            var hud = root.Q("hud") ?? root;
            var old = hud.Q("compare-strip");
            if (old != null) old.RemoveFromHierarchy();
            region = HudArt.Box("region compare-strip", null, "compare-strip");
            var row = HudArt.Box("compare-strip__row panel-wood", region, "compare-row");
            string[] names = { "LEVEL", "ITEMS", "HERO GOLD", "TOWERS" };
            string[] tips =
            {
                "Average hero level, yours against theirs", "Items your heroes own, against theirs",
                "Hero gold: purses plus what their items cost", "Lane towers standing",
            };
            for (int i = 0; i < 4; i++)
            {
                var c = cells[i] = new Cell();
                var box = HudArt.Box("compare-cell", row, "compare-" + names[i].ToLowerInvariant().Replace(' ', '-'));
                box.pickingMode = PickingMode.Position;
                HudArt.Text(names[i], "caption compare-cell__name", box);
                c.Value = HudArt.Text("", "compare-cell__value", box);
                c.Mark = new DrawnIcon("even");
                c.Mark.AddToClassList("compare-cell__mark");
                box.Add(c.Mark);
                string tip = tips[i];
                HoverCard.Attach(box, () => new CardInfo { Title = tip, Icon = "boon", Hint = "Yours first, then theirs. Hold Tab for each hero." });
            }
            hint = HudArt.Text("", "compare-strip__hint hidden", region, "compare-hint");
            // Loss-feedback round: a full food store with the feast ready: the line carries the Feast button.
            feast = new Button(() =>
            {
                var m = this.runner != null ? this.runner.Match : null;
                if (m != null && !this.runner.Paused && EconSystem.CheckFeast(m.State, m.Defs, this.runner.HumanPlayer) == EconResult.Ok)
                    this.runner.Enqueue(new Feast { Player = this.runner.HumanPlayer });
            }) { name = "compare-feast", focusable = false };
            feast.ClearClassList();
            feast.AddToClassList("bar-trade__button");
            feast.AddToClassList("compare-strip__feast");
            feast.AddToClassList("hidden");
            HudArt.Text("Feast", "bar-trade__text", feast);
            hint.Add(feast);
            var header = hud.Q("score-header");
            if (header != null) hud.Insert(hud.IndexOf(header) + 1, region); else hud.Add(region);
            shownHint = ""; shownTick = int.MinValue; Hint = "";
            Moments.Reset();
            tutorial = Object.FindAnyObjectByType<TutorialOverlay>();
            foreach (var c in cells) { c.Shown = ""; c.Sign = 2; }
        }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || region == null) return;
            var s = m.State; var d = m.Defs;
            if (s.Tick < shownTick + 5 && s.Tick >= shownTick) return;
            shownTick = s.Tick;
            int me = runner.HumanPlayer, them = 1 - me;
            bool team = s.Players.Length > 1 && s.Heroes.Length > 0;
            region.EnableInClassList("hidden", !team);
            if (!team) return;
            var a = TeamTally.Of(s, d, me);
            var b = TeamTally.Of(s, d, them);
            Show(cells[0], TeamTally.Level(a.LevelTenths) + " v " + TeamTally.Level(b.LevelTenths), a.LevelTenths - b.LevelTenths, 5);
            Show(cells[1], a.Items + " v " + b.Items, a.Items - b.Items, 1);
            Show(cells[2], Thousands(a.Gold) + " v " + Thousands(b.Gold), a.Gold - b.Gold, 150);
            Show(cells[3], a.Towers + " v " + b.Towers, a.Towers - b.Towers, 1);

            if (tutorial == null) tutorial = Object.FindAnyObjectByType<TutorialOverlay>();
            bool teaching = tutorial != null && tutorial.Active;
            Moments.Paused = teaching; // never over the tutorial's own steps
            string h = Moments.Update(s, d, me);
            if (h.Length == 0) h = HintText(s, d, me, a, b);
            if (teaching) h = ""; // the tutorial's cards are the help while it runs: no line of advice beside them
            h = h.Replace(PlayHints.LaneNames[1], HeroNames.LaneNames[1]); // "Main street" is the town's own street now
            Hint = h;
            if (h != shownHint)
            {
                hint.text = h; shownHint = h; hint.EnableInClassList("hidden", h.Length == 0);
                bool withFeast = h == EconSystem.FeastHint;
                feast.EnableInClassList("hidden", !withFeast);
                hint.EnableInClassList("compare-strip__hint--button", withFeast);
            }
        }

        static void Show(Cell c, string text, int diff, int even)
        {
            if (text != c.Shown) { c.Value.text = text; c.Shown = text; }
            int sign = diff >= even ? 1 : diff <= -even ? -1 : 0;
            if (sign == c.Sign) return;
            c.Sign = sign;
            var colour = sign > 0 ? new Color(0.56f, 0.88f, 0.42f) : sign < 0 ? new Color(1f, 0.42f, 0.31f) : HudArt.Neutral;
            c.Mark.Set(sign > 0 ? "up" : sign < 0 ? "down" : "even", colour);
            c.Value.EnableInClassList("compare-cell__value--ahead", sign > 0);
            c.Value.EnableInClassList("compare-cell__value--behind", sign < 0);
        }

        /// <summary>What would help most when your heroes trail: levels first, then items.</summary>
        public static string HintText(MatchState s, GameDefs d, int me, TeamTally a, TeamTally b)
        {
            var hr = d.hud;
            int levels = hr != null && hr.hintLevelsBehind > 0 ? hr.hintLevelsBehind : 2;
            int items = hr != null && hr.hintItemsBehind > 0 ? hr.hintItemsBehind : 5;
            int behindTenths = b.LevelTenths - a.LevelTenths;
            string econ = EconSystem.HintLine(s, d, me); // economy round: discount open, empty board, storage full
            if (econ.Length > 0) return econ;
            if (behindTenths >= levels * 10)
            {
                string fix = "buy their items first, geared heroes win fights and level";
                int helper = hr != null && !string.IsNullOrEmpty(hr.levelHelpBuilding) ? DefIndex.Building(d, hr.levelHelpBuilding) : -1;
                if (helper >= 0 && SupportSystem.HouseOn(s, d) && SupportSystem.IsSupport(d, helper))
                {
                    // Meeting House round: the helper is a boon of the Meeting House here.
                    int k = System.Array.IndexOf(SupportSystem.Ids, d.buildings[helper].id);
                    if (!SupportSystem.Has(s, d, me, d.buildings[helper].id))
                        fix = "take the " + SupportSystem.BoonInfo(d, k).name + " boon at the Meeting House" + (string.IsNullOrEmpty(hr.levelHelpText) ? "" : " " + hr.levelHelpText);
                }
                else if (helper >= 0 && !Owns(s, me, helper))
                    fix = "build a " + d.buildings[helper].name + (string.IsNullOrEmpty(hr.levelHelpText) ? "" : " " + hr.levelHelpText);
                int whole = (behindTenths + 5) / 10;
                return "Your heroes are " + whole + (whole == 1 ? " level" : " levels") + " behind: " + fix;
            }
            if (b.Items - a.Items >= items)
            {
                // The most common open need among your heroes names the fix.
                for (int pass = 0; pass < 3; pass++)
                    for (int slot = 0; slot < s.TeamSize; slot++)
                    {
                        var h = Teams.At(s, me, slot);
                        if (h == null) continue;
                        var n = HeroNeeds.Of(s, d, h);
                        if (pass == 0 && n.Kind == NeedKind.Tier) return "Items: reach hall tier " + (n.Subject >= 0 ? d.shop.items[n.Subject].tier : TownTech.HallTier(s, me) + 1);
                        if (pass == 1 && n.Kind == NeedKind.Building) return "Items: build a " + d.buildings[n.Subject].name;
                        if (pass == 2 && n.Kind == NeedKind.Item) return "Items: craft a " + d.shop.items[n.Subject].name + " for " + d.heroes[h.Def].name;
                    }
                return "Items: " + (b.Items - a.Items) + " behind, keep the Hero Shop crafting";
            }
            return "";
        }

        static bool Owns(MatchState s, int player, int def)
        {
            for (int i = 0; i < s.Buildings.Count; i++) { var b = s.Buildings[i]; if (b.Owner == player && b.Def == def && b.Hp > 0) return true; }
            return false;
        }

        static string Thousands(int v) { return v >= 10000 ? (v / 1000) + "k" : v >= 1000 ? (v / 1000) + "." + (v % 1000 / 100) + "k" : v.ToString(); }
    }
}
