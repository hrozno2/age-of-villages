using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The scoreboard shown while Tab is held (Hud.uxml "scoreboard", over the world box only): per side a header
    /// with kills and towers standing, then one row per hero with portrait, name and role, lane, level, deaths,
    /// purse, the six item slots and the respawn count. Assists and creep score wait until the Sim counts them.
    /// Rows are made once per match, in its first frame, so that the first Tab neither builds them nor waits for the enemy
    /// heroes' portraits; they are refreshed once a tick while the board is open.
    /// </summary>
    public sealed class Scoreboard : IHudPart
    {
        const int ItemSlots = 6;

        sealed class Row
        {
            public int Hero;
            public HeroPortrait Portrait;
            public Label Lane, Level, Deaths, Gold, Respawn;
            public VisualElement[] Slots;
            public int[] SlotItem;
        }

        MatchRunner runner;
        VisualElement board;
        Match boundTo;
        int shownTick;
        readonly List<Row> rows = new List<Row>();
        readonly Label[] sideLines = new Label[2];

        public void Build(VisualElement root, MatchRunner runner)
        {
            this.runner = runner;
            board = root.Q("scoreboard");
            board.Clear();
            rows.Clear();
            boundTo = null;
        }

        void Make(Match m)
        {
            board.Clear();
            rows.Clear();
            boundTo = m;
            var s = m.State;
            var d = m.Defs;
            int me = runner.HumanPlayer;
            PanelKit.Frame(board);
            var title = HudArt.Box("scoreboard__title", board);
            HudArt.Text("Scoreboard", "scoreboard__heading", title);
            HudArt.Text("hold " + GameKeys.Score.Name, "scoreboard__hint", title);
            var next = StreamControls.Small(title, "scoreboard-next", "Statistics (" + GameKeys.Stats.Name + ")", () => AdvancedStats.Current.SetOpen(true));
            next.style.marginLeft = StyleKeyword.Auto;
            for (int k = 0; k < 2; k++)
            {
                int side = k == 0 ? me : Sides.Rival(s, me);
                var head = HudArt.Box("scoreboard__side " + (side == me ? "scoreboard__side--ally" : "scoreboard__side--enemy"), board);
                // Look only: the outfit's own logo when the match has one, else the side's icon.
                if (Banners.LogoOf(side) != null) { var flag = new FactionEmblem(Banners.LogoOf(side)); flag.AddToClassList("scoreboard__emblem"); flag.AddToClassList("scoreboard__flag"); head.Add(flag); }
                else head.Add(HudArt.Icon(side == me ? "icon-g-guard" : "icon-ab-ambush", "scoreboard__emblem"));
                sideLines[k] = HudArt.Text("", "scoreboard__side-text", head);
                var cols = HudArt.Box("scoreboard__row scoreboard__cols", board);
                bool gold = !AgeOfVillages.Sim.Stream.On(s); // the core game: the town pays, a hero carries none
                foreach (var c in new[] { "Hero|sb-hero", "Trail|sb-lane", "Level|sb-num", "K/D/A|sb-num", "Gold|sb-gold", "Items|sb-items", "Back in|sb-num" })
                {
                    var parts = c.Split('|');
                    if (parts[0] == "Gold" && !gold) continue;
                    HudArt.Text(parts[0], "caption " + parts[1], cols);
                }
                for (int i = 0; i < s.Heroes.Length; i++)
                {
                    var h = s.Heroes[i];
                    if (h.Owner != side) continue;
                    var r = new Row { Hero = i, Slots = new VisualElement[ItemSlots], SlotItem = new int[ItemSlots] };
                    var line = HudArt.Box("scoreboard__row" + (rows.Count % 2 == 1 ? " scoreboard__row--odd" : ""), board, "scoreboard-row-" + i);
                    var who = HudArt.Box("sb-hero sb-who", line);
                    r.Portrait = new HeroPortrait(side == me, "portrait--small");
                    who.Add(r.Portrait.Root);
                    r.Portrait.Show(d, h, true); // asks for the photograph
                    var names = HudArt.Box("sb-names", who);
                    HudArt.Text(MatchEvents.HeroName(d, h.Def), "sb-name", names);
                    HudArt.Text(h.Def >= 0 && h.Def < d.heroes.Count ? d.heroes[h.Def].role : "", "sb-role", names);
                    r.Lane = HudArt.Text("", "sb-lane", line);
                    r.Level = HudArt.Text("", "sb-num", line);
                    r.Deaths = HudArt.Text("", "sb-num", line);
                    r.Gold = HudArt.Text("", "sb-gold", gold ? line : null);
                    var items = HudArt.Box("sb-items", line);
                    for (int j = 0; j < ItemSlots; j++) { r.Slots[j] = HudArt.Box("item-slot item-slot--small", items); r.SlotItem[j] = -2; }
                    r.Respawn = HudArt.Text("", "sb-num sb-respawn", line);
                    rows.Add(r);
                }
            }
            HudArt.Text("Heroes grow where enemies fall near them: send soldiers along.", "scoreboard__hint", board, "scoreboard-grow"); // see HeroRewards
        }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || board == null) return;
            if (boundTo != m) Make(m);
            var s = m.State;
            if (!board.ClassListContains("hud--scoreboard")) { shownTick = -1; return; }
            if (shownTick < 0 && AdvancedStats.IsOpen) AdvancedStats.Current.SetOpen(false); // Tab pressed anew: the first page
            if (s.Tick == shownTick) return;
            shownTick = s.Tick;
            var d = m.Defs;
            var ev = MatchEvents.Current;
            int me = runner.HumanPlayer;
            for (int k = 0; k < 2; k++)
            {
                int side = k == 0 ? me : Sides.Rival(s, me);
                int kills = ev != null ? ev.Kills(side) : 0, towers = ev != null ? ev.TowersStanding(side) : 0;
                // Hero-first round: the comparison strip's numbers, per side.
                var t = TeamTally.Of(s, d, side);
                sideLines[k].text = (Banners.NameOf(side) ?? HudArt.SideName(side, me)) + "  ·  " + MatchWiring.People(s, d, side) + "  ·  " + kills + " kills  ·  " + towers + " towers  ·  level "
                    + TeamTally.Level(t.LevelTenths) + "  ·  " + t.Items + " items" + (AgeOfVillages.Sim.Stream.On(s) ? "" : "  ·  " + t.Gold + " hero gold");
            }
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                if (r.Hero >= s.Heroes.Length) continue;
                var h = s.Heroes[r.Hero];
                bool alive = HeroSystem.HeroUnit(s, h) != null;
                r.Portrait.Show(d, h, alive);
                var plan = TeamSystem.Of(s, h);
                bool hidden = FogOfWar.On && !HudArt.Friend(h.Owner, me); // fog of war: where theirs mean to go and what they hold is their business
                r.Lane.text = hidden ? "?" : HeroNames.Lane(s.Map, h.Lane, plan != null && plan.Roams);
                r.Level.text = h.Level.ToString();
                // wiring: kills and assists from the sim's kill credit; deaths as the HUD counted them.
                r.Deaths.text = KillCredit.Kills(s, h) + "/" + (ev != null ? ev.Deaths(r.Hero) : 0) + "/" + KillCredit.Assists(s, h);
                int worth = h.Purse / 1000;
                if (d.shop != null) foreach (var it in h.Items) if (it >= 0 && it < d.shop.items.Count) worth += d.shop.items[it].price;
                r.Gold.text = hidden ? "?" : (h.Purse / 1000) + " (" + worth + ")"; // purse, and with its items
                r.Respawn.text = alive ? "—" : HudArt.Seconds(h.RespawnTicks) + " s";
                r.Respawn.EnableInClassList("dead", !alive);
                ItemSlotsView.Show(d, h, r.Slots, r.SlotItem);
            }
        }
    }

    /// <summary>Fills a row of item slots with a hero's items (icon by family, frame by tier).</summary>
    public static class ItemSlotsView
    {
        public static void Show(GameDefs d, HeroState h, VisualElement[] slots, int[] shown)
        {
            for (int j = 0; j < slots.Length; j++)
            {
                int item = h.Items != null && j < h.Items.Count ? h.Items[j] : -1;
                if (item == shown[j]) continue;
                shown[j] = item;
                var slot = slots[j];
                slot.Clear();
                slot.RemoveFromClassList("tier-1"); slot.RemoveFromClassList("tier-2"); slot.RemoveFromClassList("tier-3");
                if (item < 0 || d.shop == null || item >= d.shop.items.Count) continue;
                var it = d.shop.items[item];
                slot.AddToClassList("tier-" + Mathf.Clamp(it.tier, 1, 3));
                slot.Add(CoreShop.Icon(it, "item-slot__icon"));
                slot.tooltip = it.Label;
            }
        }
    }
}
