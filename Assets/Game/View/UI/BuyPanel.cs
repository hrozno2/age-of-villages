using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The Buy section on the info card of the human's own finished building (stream C): the next level, the next
    /// hall tier, the research it sells and the watchtower upgrades, each a button with its price and time. A refused
    /// item is disabled with the reason under it; a running job shows its progress bar.
    /// </summary>
    public sealed class BuyPanel : IHudPart
    {
        const int RefreshTicks = 5;

        enum Kind { Level, Tier, Research, Upgrade }

        sealed class Item
        {
            public Kind Kind;
            public int What;
            public Button Button;
            public Label Text, Effect, Reason;
        }

        MatchRunner runner;
        PlacementController placement;
        VisualElement section, rows, job, jobFill;
        Label jobText, pips;
        readonly List<Item> items = new List<Item>();
        readonly List<int> scratch = new List<int>();
        int shownId = -1, shownDef = -1, shownTick = int.MinValue, shownJob = -1;

        public void Build(VisualElement root, MatchRunner runner)
        {
            this.runner = runner;
            placement = Object.FindAnyObjectByType<PlacementController>();
            var card = root.Q("info-card");
            var old = card.Q("buy-section");
            if (old != null) old.RemoveFromHierarchy();
            section = new VisualElement { name = "buy-section" };
            section.AddToClassList("info-card__section");
            section.AddToClassList("buy-section");
            section.AddToClassList("hidden");
            var caption = new Label("BUY");
            caption.AddToClassList("caption");
            caption.AddToClassList("info-card__caption");
            section.Add(caption);
            pips = new Label { name = "buy-pips", pickingMode = PickingMode.Ignore };
            pips.AddToClassList("buy-pips");
            section.Add(pips);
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
            rows = new VisualElement();
            section.Add(rows);
            (card.Q("info-body") ?? card).Add(section); // HUD v2: in the card's scrolling body, under the pinned name
            items.Clear();
            shownId = shownDef = -1;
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
            bool visible = b != null && b.Owner == player && b.Complete && b.Hp > 0;
            if (!visible)
            {
                if (shownId != 0) { section.AddToClassList("hidden"); shownId = 0; shownDef = -1; }
                return;
            }
            if (b.Id != shownId || b.Def != shownDef)
            {
                Layout(s, d, b);
                shownId = b.Id; shownDef = b.Def;
                shownTick = int.MinValue;
                section.EnableInClassList("hidden", items.Count == 0);
            }
            if (items.Count == 0) return;
            // Refill every few ticks, and at once when a job starts or ends.
            var e = TownTech.Entry(s, b.Id);
            int jobKey = e == null ? 0 : (int)e.Job * 100000 + e.JobWhat + TownTech.HallTier(s, player) * 1000000;
            if (jobKey == shownJob && s.Tick < shownTick + RefreshTicks && s.Tick >= shownTick) return;
            shownJob = jobKey;
            shownTick = s.Tick;
            Fill(s, d, player, b);
        }

        // Builds one row per thing this building sells.
        void Layout(MatchState s, GameDefs d, Building b)
        {
            rows.Clear();
            items.Clear();
            var def = d.buildings[b.Def];
            if (def.id == Placement.TownHallId) AddItem(Kind.Tier, 0, "buy-tier");
            if (TownTech.Levels(d, b)) AddItem(Kind.Level, 0, "buy-level");
            TownTech.ResearchSoldBy(d, b.Def, scratch);
            for (int i = 0; i < scratch.Count; i++)
            {
                // Lane tower research on a map (or at a moment) with no lane towers to reinforce: no row.
                if (d.tech.research[scratch[i]].stat == TownTech.LaneTowerHp && !TownTech.HasLaneTower(s, d, b.Owner)) continue;
                AddItem(Kind.Research, scratch[i], "buy-research-" + d.tech.research[scratch[i]].id);
            }
            TownTech.UpgradesOf(d, b.Def, scratch);
            for (int i = 0; i < scratch.Count; i++) AddItem(Kind.Upgrade, scratch[i], "buy-upgrade-" + d.buildings[scratch[i]].id);
        }

        void AddItem(Kind kind, int what, string name)
        {
            var it = new Item { Kind = kind, What = what };
            it.Button = new Button(() => Send(it)) { name = name, focusable = false };
            it.Button.ClearClassList();
            it.Button.AddToClassList("trade-button");
            it.Button.AddToClassList("buy-button");
            it.Text = new Label { pickingMode = PickingMode.Ignore };
            it.Text.AddToClassList("trade-button__text");
            it.Effect = new Label { pickingMode = PickingMode.Ignore };
            it.Effect.AddToClassList("buy-effect");
            it.Reason = new Label { pickingMode = PickingMode.Ignore };
            it.Reason.AddToClassList("trade-button__short");
            it.Reason.AddToClassList("buy-reason");
            it.Button.Add(it.Text); it.Button.Add(it.Effect); it.Button.Add(it.Reason);
            rows.Add(it.Button);
            items.Add(it);
        }

        void Fill(MatchState s, GameDefs d, int player, Building b)
        {
            bool blocked = placement == null || placement.InputBlocked;
            var def = d.buildings[b.Def];
            int level = TownTech.Level(s, b);
            int maxLevel = d.tech != null ? d.tech.maxLevel : 1;
            bool levels = TownTech.Levels(d, b);
            pips.EnableInClassList("hidden", !levels);
            if (levels) pips.text = "Level " + level + "  " + Pips(level, maxLevel);

            var e = TownTech.Entry(s, b.Id);
            bool running = e != null && e.Job != TechJob.None;
            job.EnableInClassList("hidden", !running);
            if (running)
            {
                int pct = e.JobTotal > 0 ? e.JobTicks * 100 / e.JobTotal : 100;
                string text = JobName(d, e) + " — " + pct + "%";
                if (def.workers > 0 && b.Workers <= 0 && e.Job != TechJob.Tier) text += " (paused: needs workers)";
                Set(jobText, text);
                jobFill.style.width = Length.Percent(pct);
            }

            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                TechResult r;
                TechPrice price;
                string title, effect;
                int needTier = 0;
                string needResearch = null;
                switch (it.Kind)
                {
                    case Kind.Level:
                        r = TownTech.CheckLevel(s, d, player, b.Id);
                        price = TownTech.LevelPrice(d, b.Def, level + 1);
                        title = level >= maxLevel ? "Level " + level + " (top)" : "Buy level " + (level + 1) + " — " + Price(price);
                        effect = level >= maxLevel ? "" : LevelEffect(s, d, b, level);
                        needTier = level + 1;
                        break;
                    case Kind.Tier:
                    {
                        int tier = TownTech.HallTier(s, player);
                        r = TownTech.CheckTier(s, d, player);
                        price = TownTech.TierPrice(d, tier + 1);
                        title = tier >= TownTech.MaxTier(d) ? TierName(d, tier) + " (top tier)"
                            : "Become a " + TierName(d, tier + 1) + " — " + Price(price);
                        effect = "Now: " + TierName(d, tier) + ". Unlocks higher levels, research and upgrades.";
                        break;
                    }
                    case Kind.Research:
                    {
                        var rd = d.tech.research[it.What];
                        r = TownTech.CheckResearch(s, d, player, b.Id, it.What);
                        price = TownTech.ResearchPrice(d, it.What);
                        title = rd.name + " — " + Price(price);
                        effect = ResearchEffect(d, rd);
                        needTier = rd.hallTier;
                        int req = TownTech.ResearchIndex(d, rd.requires);
                        needResearch = req >= 0 ? d.tech.research[req].name : rd.requires;
                        break;
                    }
                    default:
                    {
                        var ud = d.buildings[it.What];
                        r = TownTech.CheckUpgrade(s, d, player, b.Id, it.What);
                        price = TownTech.UpgradePrice(d, it.What);
                        title = ud.name + " — " + Price(price);
                        effect = TowerEffect(ud);
                        needTier = ud.hallTier;
                        break;
                    }
                }
                Set(it.Text, title);
                Set(it.Effect, effect);
                it.Effect.EnableInClassList("hidden", effect.Length == 0);
                string why = r == TechResult.Ok ? "" : Reason(r, s, d, player, b.Id, price, needTier, needResearch);
                Set(it.Reason, why);
                it.Reason.EnableInClassList("hidden", why.Length == 0);
                bool on = r == TechResult.Ok && !blocked;
                if (it.Button.enabledSelf != on) it.Button.SetEnabled(on);
            }
        }

        void Send(Item it)
        {
            if (shownId <= 0 || runner.Match == null || placement == null || placement.InputBlocked) return;
            int p = runner.HumanPlayer;
            switch (it.Kind)
            {
                case Kind.Level: runner.Enqueue(new BuyLevel { Player = p, BuildingId = shownId }); break;
                case Kind.Tier: runner.Enqueue(new BuyHallTier { Player = p }); break;
                case Kind.Research: runner.Enqueue(new StartResearch { Player = p, BuildingId = shownId, Research = it.What }); break;
                default: runner.Enqueue(new UpgradeTower { Player = p, BuildingId = shownId, Into = it.What }); break;
            }
            shownTick = int.MinValue; // show the job at once
        }

        /// <summary>Plain words for why a tech purchase (or a fusion) is refused.</summary>
        public static string Reason(TechResult r, MatchState s, GameDefs d, int player, int buildingId, TechPrice price,
            int needTier = 0, string needResearch = null)
        {
            switch (r)
            {
                case TechResult.Ok: return "";
                case TechResult.NeedsTier: return "Needs " + TierName(d, needTier < 1 ? TownTech.HallTier(s, player) + 1 : needTier);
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
                    var p = s.Players[player];
                    int wood = price.Wood - p.Wood / 1000, gold = price.Gold - p.Gold / 1000;
                    if (wood > 0 && gold > 0) return "Needs " + wood + " more wood and " + gold + " more gold";
                    if (gold > 0) return "Needs " + gold + " more gold";
                    if (wood > 0) return "Needs " + wood + " more wood";
                    return "Not enough wood or gold";
                }
                case TechResult.AlreadyDone: return "Done";
                case TechResult.InProgressElsewhere: return "Under way at another building";
                case TechResult.MaxLevel: return "Top level";
                case TechResult.MaxTier: return "Top tier";
                case TechResult.Unfinished: return "Not finished yet";
                case TechResult.Forging: return "Another token is being forged";
                case TechResult.NoLaneTowers: return "No lane towers to reinforce";
                case TechResult.MaxStar: return "Already top star";
                case TechResult.TooFew: return "Needs 3 matching tokens";
                case TechResult.NeedsSmithy: return "Needs a staffed Smithy";
                case TechResult.NeedsSmithyLevel: return "Needs a level " + (needTier > 0 ? needTier : 2) + " Smithy";
                case TechResult.NoToken: return "Empty slot";
                default: return "Can't buy that";
            }
        }

        static string JobName(GameDefs d, BuildingTech e)
        {
            switch (e.Job)
            {
                case TechJob.Level: return "Building level " + e.JobWhat;
                case TechJob.Tier: return "Becoming a " + TierName(d, e.JobWhat);
                case TechJob.Research:
                    return "Researching " + (e.JobWhat >= 0 && e.JobWhat < d.tech.research.Count ? d.tech.research[e.JobWhat].name : "");
                case TechJob.Upgrade:
                    return "Upgrading to " + (e.JobWhat >= 0 && e.JobWhat < d.buildings.Count ? d.buildings[e.JobWhat].name : "");
                default: return "";
            }
        }

        /// <summary>The hall tier's name from the defs ("Town"), or "tier N".</summary>
        public static string TierName(GameDefs d, int tier)
        {
            var tiers = d.tech != null ? d.tech.hallTiers : null;
            if (tiers == null || tier < 1 || tier > tiers.Count) return "tier " + tier;
            return tiers[tier - 1].name;
        }

        /// <summary>"◆◆◇": filled pips up to the level.</summary>
        public static string Pips(int level, int max)
        {
            var text = "";
            for (int i = 1; i <= max; i++) text += i <= level ? "◆" : "◇";
            return text;
        }

        static string Price(TechPrice p)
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

        static string LevelEffect(MatchState s, GameDefs d, Building b, int level)
        {
            var t = d.tech;
            var def = d.buildings[b.Def];
            var parts = new List<string>();
            if (def.housing > 0)
            {
                int next = (int)((long)def.housing * (100 + t.levelHousingPercent * level) / 100);
                parts.Add("+" + (next - TownTech.Housing(s, d, b)) + " housing");
            }
            if (!string.IsNullOrEmpty(def.unlocksUnit) && t.levelTokens > 0)
            {
                int u = DefIndex.Unit(d, def.unlocksUnit);
                parts.Add("+" + t.levelTokens + " " + (u >= 0 ? d.units[u].name : def.unlocksUnit) + " token");
            }
            if (!string.IsNullOrEmpty(def.produces) && def.outputPerMinute > 0) parts.Add("+" + t.levelOutputPercent + "% output");
            if (def.towerDamage > 0) parts.Add("+" + t.levelTowerDamagePercent + "% damage");
            parts.Add("+" + t.levelHpPercent + "% health");
            return string.Join(", ", parts);
        }

        static string ResearchEffect(GameDefs d, ResearchDef r)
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
                case TownTech.LaneTowerHp: return "+" + r.amount + "% health for your lane towers";
                default: return "";
            }
        }

        static string TowerEffect(BuildingDef t)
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
