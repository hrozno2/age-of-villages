using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Hero-first round: the building panel. A header (icon, name, level, health) and a row of square action buttons
    /// from <see cref="BuildingActions"/>: icon, short cost, greyed with the reason when unavailable, a progress ring while
    /// its job runs, and a hover card with the exact effect. Before: the Buy section on the info card of the human's own finished building (stream C): the next level, the next
    /// hall tier, the research it sells and the watchtower upgrades, each a button with its price and time. A refused
    /// item is disabled with the reason under it; a running job shows its progress bar.
    /// </summary>
    public sealed class BuyPanel : IHudPart
    {
        const int RefreshTicks = 5;

        sealed class Item
        {
            public BuildingAction Action;
            public Button Button;
            public Label Text, Reason;
            public PriceTag Cost;
            public VisualElement Face;
            public ProgressRing Ring; // made when its action first runs
            public string Why = "";
        }

        MatchRunner runner;
        PlacementController placement;
        VisualElement section, rows, job, jobFill, head, hpFill, powerRow, workersRow;
        Label outputDetail, modifiers;
        DrawnIcon headIcon;
        Label jobText, pips, headLevel, headHp;
        readonly List<Item> items = new List<Item>();
        readonly ActionContext ctx = new ActionContext();
        int shownId = -1, shownDef = -1, shownTick = int.MinValue, shownJob = -1, shownHp = -1, shownMax;

        /// <summary>The row's buttons for the selected building, for tests.</summary>
        public IReadOnlyList<Button> Buttons { get { var l = new List<Button>(); foreach (var it in items) l.Add(it.Button); return l; } }

        public void Build(VisualElement root, MatchRunner runner)
        {
            this.runner = runner;
            PanelKit.Runner = runner; // what every price in the panels is judged against
            placement = Object.FindAnyObjectByType<PlacementController>();
            var card = root.Q("info-card");
            var old = card.Q("buy-section");
            if (old != null) old.RemoveFromHierarchy();

            // Hero-first round: the card's header, the building's icon, name, level and health.
            var oldHead = card.Q("info-head");
            var name = card.Q<Label>("info-name");
            // In the card's side column, over the status line; straight in the card it shared the row with what the
            // building can do and was squeezed to nothing.
            var side = card.Q("info-side") ?? card;
            if (oldHead != null) { side.Insert(0, name); oldHead.RemoveFromHierarchy(); }
            head = HudArt.Box("info-head", null, "info-head");
            side.Insert(0, head);
            headIcon = new DrawnIcon("building", HudArt.Brass);
            headIcon.AddToClassList("info-head__icon");
            head.Add(headIcon);
            var titles = HudArt.Box("info-head__titles", head);
            var line = HudArt.Box("info-head__line", titles);
            line.Add(name);
            headLevel = HudArt.Text("", "info-head__level", line, "info-level");
            var bar = HudArt.Box("info-head__bar", titles);
            hpFill = HudArt.Box("info-head__fill", bar);
            headHp = HudArt.Text("", "info-head__hp", bar);

            section = new VisualElement { name = "buy-section" };
            section.AddToClassList("info-card__section");
            section.AddToClassList("buy-section");
            section.AddToClassList("hidden");
            pips = new Label { name = "buy-pips", pickingMode = PickingMode.Ignore };
            pips.AddToClassList("buy-pips");
            pips.AddToClassList("hidden");
            section.Add(pips);
            rows = new VisualElement { name = "action-row" };
            rows.AddToClassList("action-row");
            section.Add(rows);
            job = new VisualElement { pickingMode = PickingMode.Ignore };
            job.AddToClassList("buy-job-row");
            jobText = new Label { name = "buy-job", pickingMode = PickingMode.Ignore };
            jobText.AddToClassList("buy-job");
            var track = new VisualElement { pickingMode = PickingMode.Ignore };
            track.AddToClassList("trade-cooldown");
            jobFill = new VisualElement { name = "buy-job-fill", pickingMode = PickingMode.Ignore };
            jobFill.AddToClassList("trade-cooldown__fill");
            track.Add(jobFill);
            job.Add(jobText); job.Add(track);
            section.Add(job);
            // The row sits right under the header, above the stats.
            var rule = card.Q(className: "info-card__rule");
            int at = rule != null ? card.IndexOf(rule) + 1 : 1;
            card.Insert(at, section);
            // The health is on the bar above, so its row goes; how the output comes about reads on hover.
            var hpRow = card.Q("info-hp");
            if (hpRow != null) hpRow.parent.AddToClassList("action-button__hidden");
            var power = card.Q("info-power");
            powerRow = power != null ? power.parent : null;
            workersRow = card.Q("info-workers-row");
            outputDetail = card.Q<Label>("info-output-detail");
            modifiers = card.Q<Label>("info-modifiers");
            var output = card.Q("info-output");
            if (output != null && !output.parent.ClassListContains("info-row--output"))
            {
                output.parent.AddToClassList("info-row--output");
                output.parent.pickingMode = PickingMode.Position;
                HoverCard.Attach(output.parent, OutputCard);
            }
            PanelKit.Frame(card);
            items.Clear();
            shownId = shownDef = shownHp = -1;
            shownTick = int.MinValue;
        }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || section == null) return;
            var s = m.State;
            var d = m.Defs;
            int player = runner.HumanPlayer;
            int id = placement != null ? placement.SelectedBuildingId : 0;
            Building b = null;
            for (int i = 0; id != 0 && i < s.Buildings.Count; i++) if (s.Buildings[i].Id == id) { b = s.Buildings[i]; break; }
            if (b != null) ShowHead(s, d, b);
            bool visible = b != null && b.Owner == player && b.Hp > 0 // demolish: an unfinished one shows its Cancel
                && b != ShopSystem.BuildingOf(s, player); // the shop has its own panel, and this card is not on the screen
            if (!visible)
            {
                if (shownId != 0) { section.AddToClassList("hidden"); shownId = 0; shownDef = -1; }
                return;
            }
            if (b.Id != shownId || b.Def != shownDef)
            {
                ctx.S = s; ctx.D = d; ctx.Player = player; ctx.B = b; ctx.Runner = runner; ctx.Placement = placement;
                shownId = b.Id; shownDef = b.Def;
                shownTick = int.MinValue;
            }
            var e = TownTech.Entry(s, b.Id);
            int jobKey = e == null ? 0 : (int)e.Job * 100000 + e.JobWhat + TownTech.HallTier(s, player) * 1000000;
            if (jobKey == shownJob && s.Tick < shownTick + RefreshTicks && s.Tick >= shownTick) return;
            shownJob = jobKey;
            shownTick = s.Tick;
            Layout();
            Fill(s, d, player, b);
        }

        // What a building makes, part by part: the lines that used to stand on the card.
        CardInfo OutputCard()
        {
            var c = new CardInfo { Title = "What it does now", Icon = "stat-output" };
            if (outputDetail != null && !outputDetail.ClassListContains("hidden")) Split(outputDetail.text, c.Effects);
            if (modifiers != null) Split(modifiers.text, c.Needs);
            return c.Effects.Count + c.Needs.Count > 0 ? c : null;
        }

        static void Split(string text, List<string> into)
        {
            if (string.IsNullOrEmpty(text)) return;
            foreach (var l in text.Split('\n')) if (l.Trim().Length > 0) into.Add(l.Trim());
        }

        void ShowHead(MatchState s, GameDefs d, Building b)
        {
            // Power is worth a row only when the building has it or lacks it.
            if (workersRow != null) workersRow.EnableInClassList("action-button__hidden", d.buildings[b.Def].workers == 0);
            if (powerRow != null) powerRow.EnableInClassList("action-button__hidden", !d.buildings[b.Def].requiresPower && (!b.Powered || Stream.On(s)));
            headIcon.Set(BuildingIcons.Key(d, b.Def), b.Owner == runner.HumanPlayer ? HudArt.Brass : HudArt.SideLight(b.Owner, runner.HumanPlayer));
            int max = b.Complete ? TownTech.MaxHp(s, d, b) : d.buildings[b.Def].hp;
            max = Mathf.Max(1, max);
            hpFill.style.width = Length.Percent(Mathf.Clamp01(b.Hp / (float)max) * 100f);
            if (b.Hp != shownHp || max != shownMax) headHp.text = b.Hp + " / " + max;
            shownHp = b.Hp; shownMax = max;
            string lv = TownTech.Levels(d, b) ? "Lv " + TownTech.Level(s, b) : d.buildings[b.Def].id == Sim.Placement.TownHallId ? "Level " + TownTech.HallTier(s, b.Owner) : "";
            if (headLevel.text != lv) headLevel.text = lv;
        }

        // The buttons are made again only when the building's actions are others than those shown (another kind of
        // building, a boon pick that opens or closes); two of a kind share them, each button taking the new action.
        void Layout()
        {
            var actions = BuildingActions.For(ctx);
            section.EnableInClassList("hidden", actions.Count == 0);
            bool same = actions.Count == items.Count;
            for (int i = 0; same && i < items.Count; i++)
            {
                BuildingAction a = actions[i], was = items[i].Action;
                same = a.Name == was.Name && a.Group == was.Group && a.Icon == was.Icon && a.IconClass == was.IconClass;
            }
            if (same) { for (int i = 0; i < items.Count; i++) items[i].Action = actions[i]; return; }
            rows.Clear();
            items.Clear();
            string group = null;
            VisualElement into = rows;
            bool groups = false;
            foreach (var a in actions)
            {
                if (a.Group != group)
                {
                    group = a.Group;
                    if (group == null) into = rows;
                    else
                    {
                        // A pick-one set: its own boxed group with the caption over it.
                        groups = true;
                        var box = HudArt.Box("action-group", rows);
                        HudArt.Text(group, "action-group__caption", box);
                        into = HudArt.Box("action-group__row", box);
                    }
                }
                AddItem(into, a);
            }
            section.EnableInClassList("buy-section--groups", groups);
        }

        void AddItem(VisualElement into, BuildingAction a)
        {
            var it = new Item { Action = a };
            it.Button = new Button(() => Send(it)) { name = a.Name, focusable = false };
            it.Button.ClearClassList();
            it.Button.AddToClassList("action-button");
            var face = it.Face = HudArt.Box("action-button__face", it.Button);
            if (!string.IsNullOrEmpty(a.IconClass)) face.Add(HudArt.Icon(a.IconClass, "action-button__image"));
            else { var icon = new DrawnIcon(a.Icon); icon.AddToClassList("action-button__icon"); face.Add(icon); }
            if (a.Word != null) HudArt.Text(a.Word, "action-button__word", it.Button);
            it.Cost = new PriceTag("action-button__cost");
            it.Button.Add(it.Cost);
            // The full lines stay on the button, hidden: the hover card and the tests read them.
            it.Text = HudArt.Text("", "trade-button__text action-button__hidden", it.Button);
            it.Reason = HudArt.Text("", "trade-button__short buy-reason action-button__hidden", it.Button);
            // A disabled button takes no pointer events, so the hover card and the refused click live on its cell.
            var cell = HudArt.Box("action-cell", into, "cell-" + a.Name);
            cell.pickingMode = PickingMode.Position;
            cell.Add(it.Button);
            HoverCard.Attach(cell, () => it.Action.Card != null ? it.Action.Card() : PlainCard(it.Action));
            cell.RegisterCallback<PointerDownEvent>(_ => { if (!it.Button.enabledSelf) Send(it); });
            items.Add(it);
        }

        // An action without a card of its own: its full line, and why not.
        static CardInfo PlainCard(BuildingAction a)
        {
            string why = a.Blocked != null ? a.Blocked() : "";
            var c = new CardInfo { Title = a.What ?? a.Name, Icon = a.Icon, Blocked = why == "Done" ? "It does so now" : why };
            c.Title = char.ToUpperInvariant(c.Title[0]) + c.Title.Substring(1);
            if (a.Title != null) c.Effects.Add(a.Title());
            return c;
        }

        void Fill(MatchState s, GameDefs d, int player, Building b)
        {
            bool blocked = placement == null || placement.InputBlocked;
            var def = d.buildings[b.Def];
            var e = TownTech.Entry(s, b.Id);
            bool running = e != null && e.Job != TechJob.None;
            string line = !running && def.id == Sim.Placement.TownHallId ? InLine(s, d, player) : ""; // the hall's next tier, waiting for its price
            job.EnableInClassList("hidden", !running && line.Length == 0);
            jobFill.parent.EnableInClassList("hidden", !running);
            if (line.Length > 0) Set(jobText, line);
            if (running)
            {
                int pct = e.JobTotal > 0 ? e.JobTicks * 100 / e.JobTotal : 100;
                string text = JobName(d, e) + " — " + pct + "%";
                if (def.workers > 0 && b.Workers <= 0 && e.Job != TechJob.Tier) text += " (paused: needs workers)";
                Set(jobText, text);
                jobFill.style.width = Length.Percent(pct);
            }
            foreach (var it in items)
            {
                var a = it.Action;
                Set(it.Text, a.Title != null ? a.Title() : a.Name);
                it.Cost.SetShort(a.Cost != null ? a.Cost() : "");
                string why = a.Blocked != null ? a.Blocked() : "";
                it.Why = why;
                Set(it.Reason, why);
                bool on = why.Length == 0 && !blocked;
                if (it.Button.enabledSelf != on) it.Button.SetEnabled(on);
                it.Button.EnableInClassList("done", why == "Done" || why == "Top level" || why == "Top tier");
                float f = a.Progress != null ? a.Progress() : -1f;
                if (it.Ring == null && f >= 0f) { it.Ring = new ProgressRing(); it.Ring.AddToClassList("action-button__ring"); it.Face.Add(it.Ring); }
                if (it.Ring != null) it.Ring.Set(f);
                it.Button.EnableInClassList("running", f >= 0f);
            }
        }

        void Send(Item it)
        {
            if (shownId <= 0 || runner.Match == null || placement == null || placement.InputBlocked) return;
            var a = it.Action;
            string why = a.Blocked != null ? a.Blocked() : "";
            if (why.Length > 0)
            {
                if (a.Price != null) { var p = a.Price(); ResourceWarning.Report(a.What ?? a.Name, p.Wood, 0, p.Gold); }
                it.Button.AddToClassList("refused");
                it.Button.schedule.Execute(() => it.Button.RemoveFromClassList("refused")).ExecuteLater(250);
                return;
            }
            if (a.Run != null) a.Run();
            shownTick = int.MinValue; // show the job at once
        }

        /// <summary>Plain words for why a tech purchase (or a fusion) is refused.</summary>
        public static string Reason(TechResult r, MatchState s, GameDefs d, int player, int buildingId, TechPrice price,
            int needTier = 0, string needResearch = null)
        {
            switch (r)
            {
                case TechResult.Ok: return "";
                case TechResult.NeedsTier: return "Needs " + TownTech.TierName(d, needTier < 1 ? TownTech.HallTier(s, player) + 1 : needTier);
                case TechResult.NeedsResearch: return "Needs " + (needResearch ?? "earlier research");
                case TechResult.NeedsStaff: return "Needs workers";
                case TechResult.Busy:
                {
                    var e = TownTech.Entry(s, buildingId);
                    if (e == null && d.buildings != null)
                    {
                        // The hall's tier job sits on the hall's entry.
                        for (int i = 0; i < s.Buildings.Count && e == null; i++)
                        {
                            var b = s.Buildings[i];
                            if (b.Owner == player && d.buildings[b.Def].id == Placement.TownHallId) e = TownTech.Entry(s, b.Id);
                        }
                    }
                    return e != null && e.Job != TechJob.None ? "Busy: " + JobName(d, e) : "Busy";
                }
                case TechResult.CannotAfford:
                {
                    string lacks = Lacks(s, player, price);
                    return lacks.Length > 0 ? "Needs " + lacks : "Not enough wood or gold";
                }
                case TechResult.AlreadyDone: return "Done";
                case TechResult.InProgressElsewhere: return "Under way at another building";
                case TechResult.MaxLevel: return "Top level";
                case TechResult.MaxTier: return "Top tier";
                case TechResult.Unfinished: return "Not finished yet";
                case TechResult.Forging: return "Another token is being forged";
                case TechResult.NoLaneTowers: return "No trail towers to reinforce";
                case TechResult.MaxStar: return "Already top star";
                case TechResult.TooFew: return "Needs 3 matching tokens";
                case TechResult.NeedsSmithy: return "Needs a staffed Smithy";
                case TechResult.NeedsSmithyLevel: return "Needs a level " + (needTier > 0 ? needTier : 2) + " Smithy";
                case TechResult.NoToken: return "Empty slot";
                default: return "Can't buy that";
            }
        }

        // What is still missing for a price: "40 more wood and 60 more gold"; empty when it can be paid.
        static string Lacks(MatchState s, int player, TechPrice price)
        {
            var p = s.Players[player];
            int wood = price.Wood - p.Wood / 1000, gold = price.Gold - p.Gold / 1000;
            return (wood > 0 ? wood + " more wood" : "") + (wood > 0 && gold > 0 ? " and " : "") + (gold > 0 ? gold + " more gold" : "");
        }

        static TechPrice HallPrice(MatchState s, GameDefs d, int player) { return BountyBoard.Price(s, player, TownTech.TierPrice(d, TownTech.HallTier(s, player) + 1)); }

        /// <summary>Why the Town Hall cannot grow. In the core game a price not covered yet is no reason: the press puts it in line.</summary>
        public static string HallBlocked(MatchState s, GameDefs d, int player)
        {
            var r = TownTech.CheckTier(s, d, player);
            return r == TechResult.CannotAfford && Stream.On(s) ? "" : Reason(r, s, d, player, 0, HallPrice(s, d, player));
        }

        /// <summary>A Town Hall in line, as its button says it: "In line: 60 more gold". Empty when it is not in line.</summary>
        public static string InLine(MatchState s, GameDefs d, int player)
        {
            if (!TownTech.HallWaits(s, player)) return "";
            string lacks = Lacks(s, player, HallPrice(s, d, player));
            return lacks.Length > 0 ? "In line: " + lacks : "In line";
        }

        /// <summary>What a press does while the Town Hall cannot be paid yet; empty otherwise.</summary>
        public static string HallHint(MatchState s, GameDefs d, int player)
        {
            if (!Stream.On(s) || TownTech.CheckTier(s, d, player) != TechResult.CannotAfford) return "";
            return TownTech.HallWaits(s, player) ? "It is bought the moment you can pay. Until then the Hero Shop starts nothing by itself. Press again to take it out."
                : "Press to put it in line: it is bought the moment you can pay, and until then the Hero Shop starts nothing by itself.";
        }

        static string JobName(GameDefs d, BuildingTech e)
        {
            switch (e.Job)
            {
                case TechJob.Level: return "Building level " + e.JobWhat;
                case TechJob.Tier: return "Growing to " + TownTech.TierName(d, e.JobWhat);
                case TechJob.Research:
                    return "Researching " + (e.JobWhat >= 0 && e.JobWhat < d.tech.research.Count ? d.tech.research[e.JobWhat].name : "");
                case TechJob.Upgrade:
                    return "Upgrading to " + (e.JobWhat >= 0 && e.JobWhat < d.buildings.Count ? d.buildings[e.JobWhat].name : "");
                default: return "";
            }
        }

        /// <summary>"◆◆◇": filled pips up to the level.</summary>
        public static string Pips(int level, int max)
        {
            var text = "";
            for (int i = 1; i <= max; i++) text += i <= level ? "◆" : "◇";
            return text;
        }

        public static string Price(TechPrice p)
        {
            string cost = "";
            if (p.Wood > 0) cost = p.Wood + " wood";
            if (p.Gold > 0) cost += (cost.Length > 0 ? ", " : "") + p.Gold + " gold";
            if (cost.Length == 0) cost = "free";
            return cost + " · " + Seconds(p.Ticks);
        }

        static string Seconds(int ticks)
        {
            int secs = (ticks + 9) / 10;
            return secs >= 60 && secs % 60 == 0 ? secs / 60 + " min" : secs + " s";
        }

        public static string LevelEffect(MatchState s, GameDefs d, Building b, int level)
        {
            var t = d.tech;
            var def = d.buildings[b.Def];
            var parts = new List<string>();
            if (def.housing > 0)
            {
                int next = (int)((long)def.housing * (100 + t.levelHousingPercent * level) / 100);
                parts.Add("+" + (next - TownTech.Housing(s, d, b)) + " housing");
            }
            if (!string.IsNullOrEmpty(def.unlocksUnit) && Stream.On(s)) parts.Add("Its soldiers get " + d.houseRules.stream.levelPercent + "% stronger");
            else if (!string.IsNullOrEmpty(def.unlocksUnit) && t.levelTokens > 0)
            {
                int u = DefIndex.Unit(d, def.unlocksUnit);
                parts.Add("+" + t.levelTokens + " " + (u >= 0 ? d.units[u].name : def.unlocksUnit) + " token");
            }
            if (Stream.On(s)) foreach (var w in d.houseRules.stream.workshops) if (w.id == def.id) parts.Add(StreamBoard.School(w.school) + " get " + w.percent + "% stronger");
            if (!string.IsNullOrEmpty(def.produces) && def.outputPerMinute > 0) parts.Add("+" + t.levelOutputPercent + "% output");
            if (def.towerDamage > 0) parts.Add("+" + t.levelTowerDamagePercent + "% damage");
            if (b.Def == SupportSystem.HouseDef(d)) parts.Add("one more boon pick; every boon works at level " + (level + 1));
            parts.AddRange(EconSystem.LevelLines(s, d, b, level + 1)); // economy round: what the level does beyond health
            parts.Add("+" + t.levelHpPercent + "% health");
            return string.Join(", ", parts);
        }

        public static string ResearchEffect(GameDefs d, ResearchDef r)
        {
            string who = "all your units";
            if (!string.IsNullOrEmpty(r.unit))
            {
                int u = DefIndex.Unit(d, r.unit);
                who = (u >= 0 ? d.units[u].name : r.unit) + "s";
            }
            switch (r.stat)
            {
                case TownTech.CreepHp: return "+" + r.amount + "% health for " + who;
                case TownTech.CreepDamage: return "+" + r.amount + "% damage for " + who;
                case TownTech.CreepRange: return "+" + r.amount + "% range for " + who;
                case TownTech.CreepSpeed: return "+" + r.amount + "% speed for " + who;
                case TownTech.LaneTowerHp: return "+" + r.amount + "% health for your trail towers";
                default: return "";
            }
        }

        public static string TowerEffect(BuildingDef t)
        {
            string text = "range " + (t.towerRange / 1000f).ToString("0.#") + ", damage " + t.towerDamage
                + ", a shot every " + (t.towerCooldownTicks / 10f).ToString("0.#") + " s";
            if (t.towerCreepBonusPercent != 0) text += ", " + Signed(t.towerCreepBonusPercent) + " vs creeps";
            if (t.towerHeroBonusPercent != 0) text += ", " + Signed(t.towerHeroBonusPercent) + " vs heroes";
            if (t.towerPrefersHeroes) text += ", aims at heroes first";
            return text;
        }

        static string Signed(int pct) { return pct >= 0 ? "+" + pct + "%" : "−" + (-pct) + "%"; }

        static void Set(Label l, string text) { if (l.text != text) l.text = text; }
    }
}
