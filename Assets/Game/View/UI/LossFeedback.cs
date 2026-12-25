using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>The early warnings <see cref="HeroPrompt"/> raises, most important first.</summary>
    public enum PromptKind { None, NoSoldiers, HeroWaits, NoItems }

    /// <summary>
    /// Loss-feedback round (Badlands): one loud prompt in the warning line's slot when the heroes' town lets them down,
    /// most important first: waves marching with no soldiers and no soldier building after hud.promptNoSoldiersSeconds;
    /// a hero waiting hud.promptAskSeconds on a building the town could pay for; no hero item by hud.promptNoItemsMinute
    /// while the enemy's heroes have some. It carries the fix as a button (start placing the building, or open the Hero
    /// Shop) and goes the moment the cause is fixed. Its x hides that prompt for hud.promptAgainSeconds. While it shows,
    /// the quieter idle-gold line of <see cref="ResourceWarning"/> waits; a starving town or a refused purchase is shown
    /// instead of it. Quiet while the tutorial runs.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class HeroPrompt : IHudPart
    {
        public const string RegionName = "hero-prompt";

        static HeroPrompt current;

        MatchRunner runner;
        PlacementController placement;
        VisualElement line;
        Label text;
        Button fix, close;
        Label fixText;
        string shownText = "", shownFix = "";
        int fixBuilding = -1, fixShop;
        PromptKind kind;
        PromptKind dismissed;
        int dismissedUntil = int.MinValue;
        // Per hero (MatchState.Heroes index): the building it waits on, and since when (view time, ticks).
        int[] waitDef = new int[0], waitSince = new int[0];

        /// <summary>The prompt's text now ("" when hidden), for tests and the warning line.</summary>
        public static string Text { get { return Showing ? current.text.text : ""; } }

        /// <summary>The prompt shown now.</summary>
        public static PromptKind Kind { get { return Showing ? current.kind : PromptKind.None; } }

        public static bool Showing { get { return current != null && current.line != null && !current.line.ClassListContains("hidden"); } }

        /// <summary>The words on the prompt's button ("" when hidden or without one).</summary>
        public static string FixText { get { return Showing ? current.shownFix : ""; } }

        /// <summary>The building the fix button places (-1: none).</summary>
        public static int FixBuilding { get { return current != null ? current.fixBuilding : -1; } }

        public void Build(VisualElement root, MatchRunner matchRunner)
        {
            current = this;
            runner = matchRunner;
            placement = Object.FindAnyObjectByType<PlacementController>();
            var old = root.Q(RegionName);
            if (old != null) old.RemoveFromHierarchy();
            line = HudArt.Box("region hero-prompt hidden", null, RegionName);
            line.pickingMode = PickingMode.Ignore;
            var inner = HudArt.Box("hero-prompt__line", line, "hero-prompt-line");
            inner.Add(new DrawnIcon("boon", HudArt.Cream) { name = "hero-prompt-icon" });
            text = HudArt.Text("", "hero-prompt__text", inner, "hero-prompt-text");
            fix = new Button(OnFix) { name = "hero-prompt-fix", focusable = false };
            fix.ClearClassList();
            fix.AddToClassList("hero-prompt__fix");
            fixText = HudArt.Text("", "hero-prompt__fix-text", fix);
            inner.Add(fix);
            close = new Button(Dismiss) { name = "hero-prompt-close", focusable = false, text = "x" };
            close.ClearClassList();
            close.AddToClassList("hero-prompt__close");
            inner.Add(close);
            var hud = root.Q("hud") ?? root;
            var warning = hud.Q(ResourceWarning.RegionName);
            if (warning != null) hud.Insert(hud.IndexOf(warning) + 1, line); else hud.Add(line);
            shownText = shownFix = "";
            kind = dismissed = PromptKind.None;
            dismissedUntil = int.MinValue;
            waitDef = new int[0]; waitSince = new int[0];
        }

        /// <summary>The prompt's button: starts placing the building it names, or opens the Hero Shop.</summary>
        public void OnFix()
        {
            if (runner == null || runner.Match == null || placement == null || placement.InputBlocked) return;
            if (fixBuilding >= 0) placement.Begin(fixBuilding);
            else if (fixShop != 0) placement.Select(fixShop);
        }

        /// <summary>Hides the prompt shown now for hud.promptAgainSeconds (another kind may still show).</summary>
        public void Dismiss()
        {
            if (runner == null || runner.Match == null || kind == PromptKind.None) return;
            var hr = runner.Match.Defs.hud;
            dismissed = kind;
            dismissedUntil = runner.Match.State.Tick + (hr != null && hr.promptAgainSeconds > 0 ? hr.promptAgainSeconds : 90) * 10;
            Refresh();
        }

        /// <summary>The part built last (for tests).</summary>
        public static HeroPrompt Current { get { return current; } }

        int pickedTick = -1, pickedBuild = -1, pickedShop;
        bool pickedQuiet;
        Match pickedMatch;
        string pickedMsg = "", pickedLabel = "";
        PromptKind pickedKind;

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || line == null) return;
            var s = m.State; var d = m.Defs;
            int me = runner.HumanPlayer;
            bool quiet = !EconSystem.Active(s, d) || s.Winner != Winner.None || runner.Mission != null || ResourceWarning.Urgent;
            // What the prompt says follows the sim: worked out again once per tick, not every frame (its words were garbage).
            if (s.Tick != pickedTick || quiet != pickedQuiet || !ReferenceEquals(m, pickedMatch))
            {
                pickedTick = s.Tick; pickedQuiet = quiet; pickedMatch = m;
                Track(s, d, me);
                pickedMsg = pickedLabel = ""; pickedBuild = -1; pickedShop = 0; pickedKind = PromptKind.None;
                if (!quiet) pickedKind = Pick(s, d, me, out pickedMsg, out pickedLabel, out pickedBuild, out pickedShop);
            }
            string msg = pickedMsg, label = pickedLabel;
            int build = pickedBuild, shop = pickedShop;
            var k = pickedKind;
            if (k != PromptKind.None && k == dismissed && s.Tick < dismissedUntil) { k = PromptKind.None; msg = label = ""; build = -1; shop = 0; }
            kind = k; fixBuilding = build; fixShop = shop;
            line.EnableInClassList("hidden", msg.Length == 0);
            if (msg != shownText) { text.text = msg; shownText = msg; }
            if (label != shownFix) { fixText.text = label; shownFix = label; }
            fix.EnableInClassList("hidden", label.Length == 0);
        }

        // How long each hero has waited on the building its need names (reset when the need changes).
        void Track(MatchState s, GameDefs d, int me)
        {
            if (waitDef.Length != s.Heroes.Length)
            {
                waitDef = new int[s.Heroes.Length]; waitSince = new int[s.Heroes.Length];
                for (int i = 0; i < waitDef.Length; i++) waitDef[i] = -1;
            }
            for (int i = 0; i < s.Heroes.Length; i++)
            {
                var h = s.Heroes[i];
                int want = -1;
                if (h.Owner == me)
                {
                    var n = HeroNeeds.Of(s, d, h);
                    if (n.Kind == NeedKind.Building && n.Subject >= 0) want = n.Subject;
                }
                if (want != waitDef[i] || waitSince[i] > s.Tick) { waitDef[i] = want; waitSince[i] = s.Tick; }
            }
        }

        PromptKind Pick(MatchState s, GameDefs d, int me, out string msg, out string label, out int build, out int shop)
        {
            msg = label = ""; build = -1; shop = 0;
            var hr = d.hud;
            var st = MatchStats.Of(s, me);
            if (st == null) return PromptKind.None;
            var p = s.Players[me];

            // 1. Empty waves and nothing that trains soldiers, built or on the way.
            int noSoldiers = (hr != null && hr.promptNoSoldiersSeconds > 0 ? hr.promptNoSoldiersSeconds : 120) * 10;
            if ((st.EmptyWaves > 0 || Sim.Stream.On(s)) && s.Tick >= noSoldiers && MatchStats.Soldiers(s, me) == 0 && !HasSoldierBuilding(s, d, me))
            {
                int def = DefIndex.Building(d, hr != null && !string.IsNullOrEmpty(hr.promptSoldierBuilding) ? hr.promptSoldierBuilding : "sheriff");
                if (def >= 0)
                {
                    msg = (Sim.Stream.On(s) ? "No soldiers are marching. Build a " : "Your waves have no soldiers. Build a ") + d.buildings[def].name + ".";
                    label = "Build";
                    build = def;
                    return PromptKind.NoSoldiers;
                }
            }

            // 2. A hero waits on a building the town could pay for (or it sits on idle gold).
            int askTicks = (hr != null && hr.promptAskSeconds > 0 ? hr.promptAskSeconds : 45) * 10;
            int idleGold = hr != null && hr.idleGold > 0 ? hr.idleGold : 400;
            for (int slot = 0; slot < s.TeamSize; slot++)
            {
                var h = Teams.At(s, me, slot);
                if (h == null || h.Index >= waitDef.Length) continue;
                int def = waitDef[h.Index];
                if (def < 0 || s.Tick - waitSince[h.Index] < askTicks || Has(s, me, def)) continue;
                var bd = d.buildings[def];
                if (bd.hallTier > TownTech.HallTier(s, me)) continue;
                bool afford = p.Wood >= bd.costWood * 1000L && p.Gold >= bd.costGold * 1000L;
                if (!afford && p.Gold < idleGold * 1000L) continue;
                var n = HeroNeeds.Of(s, d, h);
                string hero = d.heroes[h.Def].name;
                int unit = string.IsNullOrEmpty(bd.unlocksUnit) ? -1 : DefIndex.Unit(d, bd.unlocksUnit);
                msg = n.Item >= 0 || unit < 0
                    ? hero + " can't get items without a " + bd.name + "."
                    : hero + " wants " + d.units[unit].name + "s on the trail. Build a " + bd.name + ".";
                label = "Build";
                build = def;
                return PromptKind.HeroWaits;
            }

            // 3. No hero item yet while the enemy's heroes have some.
            int noItems = (hr != null && hr.promptNoItemsMinute > 0 ? hr.promptNoItemsMinute : 6) * 600;
            int theirs = MatchStats.Items(s, Sides.Rival(s, me));
            if (s.Tick >= noItems && MatchStats.Items(s, me) == 0 && theirs > 0)
            {
                var b = ShopSystem.BuildingOf(s, me);
                int shopDef = d.shop != null && d.shop.building != null ? DefIndex.Building(d, d.shop.building.id) : -1;
                int opens = ShopSystem.OpensAt(s, d, me); // too few people for the shop: opening it would not help
                bool cramped = opens > p.PopulationCap;
                msg = "Your heroes have no items yet; theirs have " + theirs + ". " + (opens > 0 ? "The Hero Shop opens when your town has " + opens + " people (now " + p.Population + ")." + (cramped ? " Build Houses." : "")
                    : b != null ? "Open the Hero Shop." : "Build a Hero Shop.");
                if (cramped) { label = "House"; build = DefIndex.Building(d, "house"); }
                else if (b != null && opens <= 0) { label = "Hero Shop"; shop = b.Id; }
                else if (shopDef >= 0 && !Has(s, me, shopDef)) { label = "Build"; build = shopDef; }
                return PromptKind.NoItems;
            }
            return PromptKind.None;
        }

        static bool HasSoldierBuilding(MatchState s, GameDefs d, int player)
        {
            foreach (var b in s.Buildings) if (b.Owner == player && b.Hp > 0 && MatchStats.TrainsSoldiers(d, b.Def)) return true;
            if (s.Builders != null && player < s.Builders.Length)
                foreach (var o in s.Builders[player].Queue) if (MatchStats.TrainsSoldiers(d, o.Def)) return true;
            return false;
        }

        // Built, being built or queued.
        static bool Has(MatchState s, int player, int def)
        {
            foreach (var b in s.Buildings) if (b.Owner == player && b.Def == def && b.Hp > 0) return true;
            if (s.Builders != null && player < s.Builders.Length)
                foreach (var o in s.Builders[player].Queue) if (o.Def == def) return true;
            return false;
        }
    }

    /// <summary>
    /// Loss-feedback round: the Feast button among the resource strip's chips (Badlands): what it costs and gives when it
    /// can be held (bright while the food store is full), "Feasting 1:12" while it runs, "Feast in 2:10" while it waits.
    /// The same feast is on the town hall's action row. In the core game a line says when it starts and when it is over.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class FeastButton : IHudPart
    {
        public const string ButtonName = "feast-button";

        MatchRunner runner;
        Button button;
        Label label;
        string shown;
        int shownTick = int.MinValue;
        bool feasting;

        /// <summary>The button's text now ("" when hidden), for tests.</summary>
        public static string Text { get; private set; } = "";

        public void Build(VisualElement root, MatchRunner matchRunner)
        {
            runner = matchRunner;
            var old = root.Q(ButtonName);
            if (old != null) old.RemoveFromHierarchy();
            current = this;
            button = null; shown = null; shownTick = int.MinValue; Text = "";
            // Match screen redesign: with the food it spends, beside Buy and Sell, under the stock while it is hovered.
            var notices = root.Q("bar-trade-food") ?? root.Q(className: "notice-chips");
            if (notices == null) return;
            button = new Button(Send) { name = ButtonName, focusable = false };
            button.ClearClassList();
            button.AddToClassList("bar-trade__button");
            button.AddToClassList("feast-button");
            button.AddToClassList("hidden");
            label = HudArt.Text("", "bar-trade__text", button);
            notices.Add(button);
            HoverCard.Attach(button, () =>
            {
                var m = runner != null ? runner.Match : null;
                return m == null || !EconSystem.Active(m.State, m.Defs) ? null : EconActions.FeastCard(m.State, m.Defs, runner.HumanPlayer);
            });
        }

        static FeastButton current;

        /// <summary>Holds the feast, as the button does (the message list offers it).</summary>
        public static void Press() { if (current != null) current.Send(); }

        void Send()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || runner.Paused || m.State.Winner != Winner.None) return;
            if (EconSystem.CheckFeast(m.State, m.Defs, runner.HumanPlayer) != EconResult.Ok)
            {
                if (EconSystem.CheckFeast(m.State, m.Defs, runner.HumanPlayer) == EconResult.CannotAfford)
                    ResourceWarning.Report("the feast", 0, m.Defs.econ.helps.feastFood, 0);
                return;
            }
            runner.Enqueue(new Feast { Player = runner.HumanPlayer });
        }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || button == null || m.State.Tick == shownTick) return;
            shownTick = m.State.Tick;
            var s = m.State; var d = m.Defs;
            int me = runner.HumanPlayer;
            var result = EconSystem.CheckFeast(s, d, me);
            string text = "";
            if (result != EconResult.Off)
            {
                var side = EconSystem.Side(s, me);
                text = result == EconResult.Active ? "Feasting " + HudArt.Clock(HudArt.Seconds(side.FeastTicks))
                    : result == EconResult.Cooldown ? "Feast in " + HudArt.Clock(HudArt.Seconds(side.FeastCooldown))
                    : EconActions.FeastLine(d);
            }
            bool on = result == EconResult.Active;
            if (on != feasting && shown != null && Sim.Stream.On(s))
                EventFeed.Post(NewsKind.Grey, "answer:feast", on ? "The feast is on: your heroes hit " + d.econ.helps.feastDamagePercent + "% harder and heal for " + d.econ.helps.feastTicks / 10 + " s" : "The feast is over", null, null, "icon-i-lead", 1f);
            feasting = on;
            Text = text;
            if (text != shown) { label.text = text; shown = text; button.EnableInClassList("hidden", text.Length == 0); }
            button.EnableInClassList("greyed", result == EconResult.CannotAfford || result == EconResult.Cooldown);
            button.EnableInClassList("feast-button--on", on);
            // Bright when the food store is full or nearly (nine tenths): the food is better eaten than left to pile up.
            int cap = EconSystem.StorageCap(s, d, me);
            bool nearlyFull = cap != int.MaxValue && s.Players[me].Food >= cap * 900L;
            button.EnableInClassList("feast-button--ready", result == EconResult.Ok && nearlyFull);
        }
    }

    /// <summary>One row of the end screen's table: what, yours, theirs, and whether yours was better (1), worse (-1) or even.</summary>
    public struct SummaryRow
    {
        public string Name, Mine, Theirs;
        public int Better;
    }

    /// <summary>
    /// Loss-feedback round: the end screen's "How it went": a short table of you against the enemy (when soldiers first
    /// marched, the first soldier building, hero items at minute 10, hero deaths, average hero level at the end, gold
    /// not spent while heroes needed items, full storage) and up to summary.maxLines plain sentences on the biggest gaps, each a cause
    /// and its fix. After a win the sentences say what went well. Thresholds are in the "summary" block of defs.json.
    /// </summary>
    public sealed class MatchSummary
    {
        public readonly List<string> Lines = new List<string>();
        public readonly List<SummaryRow> Rows = new List<SummaryRow>();

        static string Time(int ticks) { return ticks < 0 ? "never" : HudArt.Clock(ticks / 10); }

        // A first-time tick for comparing: never counts as the match's end.
        static int When(int tick, int end) { return tick < 0 ? end : tick; }

        public static MatchSummary Of(MatchState s, GameDefs d, int me, bool won)
        {
            var sum = new MatchSummary();
            var a = MatchStats.Of(s, me);
            var b = MatchStats.Of(s, Sides.Rival(s, me));
            if (a == null || b == null) return sum;
            var r = d.summary ?? new SummaryRules();
            int end = s.Tick;
            bool ten = s.Tick >= MatchStats.TenMinutes;
            int itemsA = ten && a.ItemsAtTen >= 0 ? a.ItemsAtTen : MatchStats.Items(s, me);
            int itemsB = ten && b.ItemsAtTen >= 0 ? b.ItemsAtTen : MatchStats.Items(s, Sides.Rival(s, me));
            string itemsWhen = ten ? "at 10:00" : "at the end";
            int levelA = Level(s, me), levelB = Level(s, Sides.Rival(s, me));
            int soldierA = When(a.FirstSoldiersTick, end), soldierB = When(b.FirstSoldiersTick, end);
            int buildA = When(a.FirstUnitBuildingTick, end), buildB = When(b.FirstUnitBuildingTick, end);

            bool core = AgeOfVillages.Sim.Stream.On(s); // no waves, feasts by hand or hero builds to look back on
            if (!core) sum.Rows.Add(Row("Soldiers first marched", Time(a.FirstSoldiersTick), Time(b.FirstSoldiersTick), soldierB - soldierA, 300));
            sum.Rows.Add(Row("First soldier building", Time(a.FirstUnitBuildingTick), Time(b.FirstUnitBuildingTick), buildB - buildA, 300));
            sum.Rows.Add(Row("Hero items " + itemsWhen, itemsA.ToString(), itemsB.ToString(), itemsA - itemsB, 2));
            sum.Rows.Add(Row("Hero deaths", a.HeroDeaths.ToString(), b.HeroDeaths.ToString(), b.HeroDeaths - a.HeroDeaths, 3));
            sum.Rows.Add(Row("Average hero level", TeamTally.Level(levelA), TeamTally.Level(levelB), levelA - levelB, 5));
            if (!core) sum.Rows.Add(Row("Gold not spent while heroes needed items", Time(a.IdleAskTicks), Time(b.IdleAskTicks), b.IdleAskTicks - a.IdleAskTicks, 600));
            sum.Rows.Add(Row("Time with full storage", Time(a.FullStoreTicks), Time(b.FullStoreTicks), b.FullStoreTicks - a.FullStoreTicks, 600));
            if (!core && Signatures.Active(d) && s.Shop != null && s.Shop.Players.Length == 2) // hero paths round
            {
                Paths(s, me, out string pa, out int fa); Paths(s, Sides.Rival(s, me), out string pb, out int fb);
                sum.Rows.Add(Row("Builds picked · marks · full", pa, pb, fa - fb, 1));
            }

            int soldiersGap = (r.soldiersGapSeconds > 0 ? r.soldiersGapSeconds : 90) * 10;
            int itemsGap = r.itemsGap > 0 ? r.itemsGap : 3, deathsGap = r.deathsGap > 0 ? r.deathsGap : 4;
            int idle = (r.idleSeconds > 0 ? r.idleSeconds : 90) * 10, full = (r.fullSeconds > 0 ? r.fullSeconds : 120) * 10;
            int soldierDef = DefIndex.Building(d, d.hud != null && !string.IsNullOrEmpty(d.hud.promptSoldierBuilding) ? d.hud.promptSoldierBuilding : "sheriff");
            string soldierName = soldierDef >= 0 ? d.buildings[soldierDef].name : "soldier building";
            var found = new List<KeyValuePair<int, string>>();
            if (!won)
            {
                if (!core && soldierA - soldierB >= soldiersGap)
                    found.Add(Pair(soldierA - soldierB, (a.FirstSoldiersTick < 0 ? "Your waves never had soldiers" : "Your waves had no soldiers until " + Time(a.FirstSoldiersTick))
                        + (b.FirstSoldiersTick >= 0 ? "; theirs marched from " + Time(b.FirstSoldiersTick) : "") + ". Build a " + soldierName + " early."));
                int opens = core ? ShopSystem.OpensAt(s, d, me) : 0;
                if (itemsB - itemsA >= itemsGap)
                    found.Add(Pair((itemsB - itemsA) * 600, "Your heroes had " + Count(itemsA, "item") + " " + itemsWhen + "; theirs had " + itemsB + (opens > 0 ? ". Your town had " + s.Players[me].Population + " people and the Hero Shop opens at " + opens + ": build Houses early." : core ? ". Keep some gold for the Hero Shop." : ". Build the Hero Shop and the buildings your heroes ask for early.")));
                if (a.HeroDeaths - b.HeroDeaths >= deathsGap)
                    found.Add(Pair((a.HeroDeaths - b.HeroDeaths) * 300, "Your heroes died " + Count(a.HeroDeaths, "time") + "; theirs " + b.HeroDeaths + (core ? ". Gear them, and send soldiers down their trails." : ". Gear them first, and feast before big fights.")));
                if (!core && a.IdleAskTicks >= idle && a.IdleAskTicks > b.IdleAskTicks) // the core game's shop spends by itself
                    found.Add(Pair(a.IdleAskTicks / 2, "Your gold sat idle for " + Time(a.IdleAskTicks) + " while your heroes asked for things. Build what they ask for."));
                if (a.FullStoreTicks >= full && a.FullStoreTicks > b.FullStoreTicks)
                    found.Add(Pair(a.FullStoreTicks / 4, "Your storage was full for " + Time(a.FullStoreTicks) + (core ? ". Spend it: grow the hall, level up, build more." : ". Spend it on your heroes: a Feast, the Hero Shop, provisions.")));
            }
            else
            {
                if (!core && soldierB - soldierA >= soldiersGap)
                    found.Add(Pair(soldierB - soldierA, "Your soldiers marched from " + Time(a.FirstSoldiersTick) + (b.FirstSoldiersTick < 0 ? "; theirs never did." : "; theirs not until " + Time(b.FirstSoldiersTick) + ".")));
                if (itemsA - itemsB >= itemsGap)
                    found.Add(Pair((itemsA - itemsB) * 600, "Your heroes had " + Count(itemsA, "item") + " " + itemsWhen + "; theirs had " + itemsB + "."));
                if (b.HeroDeaths - a.HeroDeaths >= deathsGap)
                    found.Add(Pair((b.HeroDeaths - a.HeroDeaths) * 300, "Your heroes died " + Count(a.HeroDeaths, "time") + "; theirs " + b.HeroDeaths + "."));
                if (!core && b.IdleAskTicks - a.IdleAskTicks >= idle)
                    found.Add(Pair((b.IdleAskTicks - a.IdleAskTicks) / 2, "Your gold went to work: idle " + Time(a.IdleAskTicks) + " while heroes asked; theirs " + Time(b.IdleAskTicks) + "."));
            }
            found.Sort((x, y) => y.Key.CompareTo(x.Key));
            int max = r.maxLines > 0 ? r.maxLines : 3;
            for (int i = 0; i < found.Count && i < max; i++) sum.Lines.Add(found[i].Value);
            if (sum.Lines.Count == 0) sum.Lines.Add(won ? "A close win: no single big lead." : "A close match: no single big gap. Keep building, and keep the heroes geared.");
            return sum;
        }

        // Hero paths round: "4 · 3 · 1": heroes whose build was picked (not left to pick itself), first marks, full signatures.
        static void Paths(MatchState s, int player, out string text, out int full)
        {
            var sp = s.Shop.Players[player];
            int picked = 0, marks = 0; full = 0;
            for (int k = 0; k < sp.Path.Length; k++)
            {
                if (sp.Path[k] >= 0 && k < sp.PickedBy.Length && sp.PickedBy[k] != 2) picked++;
                if (k < sp.Stage.Length && sp.Stage[k] >= 1) marks++;
                if (k < sp.Stage.Length && sp.Stage[k] >= 2) full++;
            }
            text = picked + " · " + marks + " · " + full;
        }

        static KeyValuePair<int, string> Pair(int weight, string text) { return new KeyValuePair<int, string>(weight, text); }

        static string Count(int n, string word) { return n + " " + word + (n == 1 ? "" : "s"); }

        static SummaryRow Row(string name, string mine, string theirs, int lead, int even)
        {
            return new SummaryRow { Name = name, Mine = mine, Theirs = theirs, Better = lead >= even ? 1 : lead <= -even ? -1 : 0 };
        }

        // Average hero level in tenths.
        static int Level(MatchState s, int player)
        {
            int n = 0, sum = 0;
            foreach (var h in s.Heroes) if (h.Owner == player) { n++; sum += h.Level; }
            return n > 0 ? sum * 10 / n : 0;
        }
    }
}
