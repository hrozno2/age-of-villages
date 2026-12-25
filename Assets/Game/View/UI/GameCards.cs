using System.Collections.Generic;
using AgeOfVillages.Sim;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Hover-card contents read from the defs and the match: buildings (the build menu), Hero Shop items, research,
    /// building levels, the hall tier and tower upgrades, and a hero's need. Every number is the defs' own, worded
    /// as the player gains it ("+110 health", "towers +20% damage").
    /// </summary>
    public static class GameCards
    {
        // The core game: the name, what it does, when to use it, its good neighbours, the price.
        static CardInfo ForCoreBuilding(MatchState s, GameDefs d, int player, int def)
        {
            var bd = d.buildings[def];
            var c = new CardInfo { Title = bd.name, Icon = BuildingIcons.Key(d, def), Ticks = bd.buildTicks };
            c.From.AddRange(StyleTag.Openers(s, d, player, def));
            FactionSystem.BuildingCost(s, d, player, def, out c.Wood, out c.Gold, out c.Stone);
            var about = d.houseRules.stream.about.Find(a => a.id == bd.id);
            if (about != null) { c.Effects.Add(about.does); c.Effects.Add(about.use); }
            if (bd.housing > 0) c.Effects.Add("Room for " + bd.housing + " people");
            bool free = Stream.NextIsFree(s, d, player, def);
            if (free) c.Effects.Add(Gathering.IsCamp(d, def) ? "Your first camp is free: this one or another" : "Your first soldier building is free: this one or another");
            int dearer = Stream.CopyPercent(s, d, player, def);
            if (dearer > 0 && !free) c.Effects.Add("Costs " + dearer + "% more than the first one");
            var friends = StreamNeighbours.Friends(s, d, player, def);
            foreach (int friend in friends) c.BesideIcons.Add(BuildingIcons.Key(d, friend));
            c.Beside = NeighbourText.Beside(s, d, player, def, friends);
            var p = s.Players[player];
            int tier = BuildBoard.HallTierFor(s, d, player, def);
            if (Stream.AtCap(s, d, player, def)) c.Blocked = StreamPlaces.AtCap(s, d, player, def) ? "A town has only one" : "You have as many as a town may have: build another kind";
            else if (tier > TownTech.HallTier(s, player)) c.Blocked = "Needs " + TownTech.TierName(d, tier);
            else if (p.Wood < c.Wood * 1000 || p.Stone < c.Stone * 1000 || p.Gold < c.Gold * 1000) c.Blocked = Short(p, c.Wood, c.Gold, c.Stone);
            return c;
        }

        public static CardInfo ForBuilding(MatchState s, GameDefs d, int player, int def)
        {
            if (Stream.On(s)) return ForCoreBuilding(s, d, player, def);
            var bd = d.buildings[def];
            var c = new CardInfo { Title = bd.name, Icon = BuildingIcons.Key(d, def), Wood = bd.costWood, Stone = bd.costStone, Gold = bd.costGold, Ticks = bd.buildTicks };
            if (!string.IsNullOrEmpty(bd.produces) && bd.outputPerMinute > 0) c.Effects.Add("+" + bd.outputPerMinute + " " + bd.produces.ToLowerInvariant() + " a minute, staffed");
            if (bd.housing > 0) c.Effects.Add("Houses " + bd.housing + " people");
            if (!string.IsNullOrEmpty(bd.unlocksUnit))
            {
                int u = DefIndex.Unit(d, bd.unlocksUnit);
                if (u >= 0) c.Effects.Add("Trains " + HudController.Plural(d.units[u].name) + " (" + d.units[u].hp + " health, " + d.units[u].damage + " damage)");
            }
            if (bd.towerDamage > 0) c.Effects.Add(bd.towerDamage * (100 + FortSystem.TowerDamagePercent(s, d, new Building { Def = def })) / 100 + " damage a shot, range " + (bd.towerRange / 1000f).ToString("0.#"));
            if (bd.powerRadius > 0) c.Effects.Add("Powers buildings within " + bd.powerRadius + "; burns " + bd.woodBurnPerMinute + " wood a minute");
            if (bd.modifiers != null)
                foreach (var mod in bd.modifiers)
                    if (mod.source != "Powered") // the electric bonus is said with the Generator, not as a neighbour
                    c.Effects.Add(Signed(mod.percentEach) + " " + StatWord(mod.stat) + " next to " + SourceWord(d, mod));
            if (bd.id == MarketSystem.MarketId && MarketSystem.Live(s, d))
                c.Effects.Add("Buy and sell wood and food from the resource bar: " + d.market.lot + " for " + d.market.buyWoodGold + " gold to start");
            if (d.shop != null && d.shop.families != null)
                foreach (var f in d.shop.families)
                    if (f.building == bd.id) c.Effects.Add("Lets the Hero Shop make " + f.id + " items");
            // Peoples round: what the Depot's roads give, and the thrown post's terms.
            if (d.peoples != null && d.peoples.supply != null && d.peoples.supply.building != null && bd.id == d.peoples.supply.building.id)
            {
                var k = d.peoples.supply;
                c.Effects.Add("Lays roads to training and hero buildings within " + k.roadReach + " tiles");
                c.Effects.Add("Supplied: fighters +" + k.fighterPercent + "% health and damage, heroes back " + k.respawnPercent + "% sooner");
                c.Effects.Add("An enemy on a road cuts it for " + HudArt.Seconds(k.cutTicks) + " seconds");
                if (k.freight != null) c.Effects.Add("Lets you call the " + k.freight.name + " (" + k.freight.costGold + " gold) down a trail");
            }
            if (d.peoples != null && d.peoples.ruckus != null && d.peoples.ruckus.sling != null && d.peoples.ruckus.sling.building != null && bd.id == d.peoples.ruckus.sling.building.id)
            {
                var k = d.peoples.ruckus.sling;
                c.Effects.Add(k.name + ": lands ready-built within " + k.campReach + " tiles of a camp your fighters can see");
                c.Effects.Add("Falls apart after " + HudArt.Clock(HudArt.Seconds(k.lifeTicks)) + "; one throw every " + HudArt.Clock(HudArt.Seconds(k.cooldownTicks)));
                int wait = RuckusSystem.SlingWait(s, player);
                if (wait > 0) c.Blocked = "The sling is ready in " + HudArt.Clock(HudArt.Seconds(wait));
            }
            BargainsText.AddTo(c, d, bd); // Hag Covens
            if (bd.workers > 0) c.Needs.Add("Staff: " + bd.workers + (bd.workers == 1 ? " worker" : " workers"));
            if (!string.IsNullOrEmpty(bd.requiresTerrain)) c.Needs.Add("Build on " + (bd.requiresTerrain == "GoldVein" ? "a gold vein" : bd.requiresTerrain.ToLowerInvariant() + " ground"));
            if (bd.requiresPower) c.Needs.Add("Needs power: a Generator close by (Economy)");
            Want(c, d, HeroNeeds.WantBuilding(s, d, player, def));
            var p = s.Players[player];
            int tier = BuildBoard.HallTierFor(s, d, player, def);
            if (c.Blocked.Length > 0) { } // at its limit: nothing to save up for
            else if (p.Wood < c.Wood * 1000 || p.Stone < c.Stone * 1000 || p.Gold < c.Gold * 1000) c.Blocked = Short(p, c.Wood, c.Gold, c.Stone);
            else if (tier > TownTech.HallTier(s, player)) c.Blocked = "Needs " + TownTech.TierName(d, tier);
            TownPlanLines.AddTo(c, s, d, player, def); // loop-town: liked by, sets
            return c;
        }

        public static CardInfo ForItem(MatchState s, GameDefs d, int player, int item)
        {
            var it = d.shop.items[item];
            var c = new CardInfo { Title = it.name, Icon = CoreShop.Glyph(it), Wood = it.costWood, Gold = Stream.On(s) ? StreamItems.Total(d, item) : it.costGold, Ticks = it.ticks };
            if (StyleTag.Item(s, d, player, item) != null) c.From.Add(StyleTag.Own(s, d, player));
            if (Stream.On(s)) c.Effects.Add(it.job);
            c.Effects.AddRange(ShopPanel.EffectLines(it));
            var sp = ShopSystem.Of(s, player);
            int paid = sp != null ? ShopSystem.PriceGold(d, sp, item) : it.price;
            if (!Stream.On(s)) c.Effects.Add("A hero pays " + paid + " gold for it" + (paid != it.price ? " (" + it.price + ", " + sp.Discount + "% catch-up discount)" : ""));
            if (it.parts != null && it.parts.Count > 0)
            {
                var names = new List<string>();
                foreach (var id in it.parts) { int k = ShopSystem.ItemIndex(d, id); names.Add(k >= 0 ? d.shop.items[k].name : id); }
                c.Needs.Add("Built from " + string.Join(" + ", names));
            }
            var into = new List<string>();
            for (int k = 0; k < d.shop.items.Count; k++)
                if (d.shop.items[k].parts != null && d.shop.items[k].parts.Contains(it.id)) into.Add(d.shop.items[k].name);
            if (into.Count > 0) c.Needs.Add("Builds into " + string.Join(", ", into));
            if (StreamItems.HallTier(d, it) > 1) c.Needs.Add("Needs " + TownTech.TierName(d, StreamItems.HallTier(d, it)));
            string fb = ShopSystem.FamilyBuilding(d, it.family);
            int b = DefIndex.Building(d, fb);
            if (b >= 0) c.Needs.Add("Needs a " + d.buildings[b].name);
            Want(c, d, HeroNeeds.WantItem(s, d, player, item));
            var r = ShopSystem.CheckCraft(s, d, player, item);
            c.Blocked = ShopPanel.Reason(r, s, d, player, it);
            return c;
        }

        // House rules: while the town has a bounty's free upgrade waiting, the card says who pays.
        static string FreeNote(MatchState s, int player) { return BountyBoard.FreeSteps(s, player) > 0 ? "Free: paid by the bounty" : null; }

        public static CardInfo ForResearch(MatchState s, GameDefs d, int player, int buildingId, int research)
        {
            var rd = d.tech.research[research];
            var price = BountyBoard.Price(s, player, TownTech.ResearchPrice(d, research));
            var c = new CardInfo { CostNote = FreeNote(s, player), Title = rd.name, Icon = "research", Wood = price.Wood, Stone = price.Stone, Gold = price.Gold, Ticks = price.Ticks };
            c.Effects.Add(BuyPanel.ResearchEffect(d, rd));
            if (rd.hallTier > 1) c.Needs.Add("Needs " + TownTech.TierName(d, rd.hallTier));
            if (!string.IsNullOrEmpty(rd.requires))
            {
                int req = TownTech.ResearchIndex(d, rd.requires);
                c.Needs.Add("After " + (req >= 0 ? d.tech.research[req].name : rd.requires));
            }
            var r = TownTech.CheckResearch(s, d, player, buildingId, research);
            int reqIdx = TownTech.ResearchIndex(d, rd.requires);
            c.Blocked = BuyPanel.Reason(r, s, d, player, buildingId, price, rd.hallTier, reqIdx >= 0 ? d.tech.research[reqIdx].name : rd.requires);
            return c;
        }

        public static CardInfo ForLevel(MatchState s, GameDefs d, int player, Building b)
        {
            int level = TownTech.Level(s, b);
            int max = d.tech != null ? d.tech.maxLevel : 1;
            var price = BountyBoard.Price(s, player, TownTech.LevelPrice(d, b.Def, level + 1));
            var c = new CardInfo { CostNote = level >= max ? null : FreeNote(s, player), Title = level >= max ? "Level " + level + " (top)" : "Level " + (level + 1), Icon = "level" };
            if (level < max)
            {
                c.Wood = price.Wood; c.Stone = price.Stone; c.Gold = price.Gold; c.Ticks = price.Ticks;
                foreach (var e in BuyPanel.LevelEffect(s, d, b, level).Split(new[] { ", " }, System.StringSplitOptions.None)) if (e.Length > 0) c.Effects.Add(e);
            }
            var r = TownTech.CheckLevel(s, d, player, b.Id);
            c.Blocked = BuyPanel.Reason(r, s, d, player, b.Id, price, level + 1);
            return c;
        }

        public static CardInfo ForTier(MatchState s, GameDefs d, int player)
        {
            int tier = TownTech.HallTier(s, player);
            var price = BountyBoard.Price(s, player, TownTech.TierPrice(d, tier + 1));
            bool top = tier >= TownTech.MaxTier(d);
            var c = new CardInfo { CostNote = top ? null : FreeNote(s, player), Title = top ? TownTech.TierName(d, tier) + ", the last one" : "Grow to " + TownTech.TierName(d, tier + 1), Icon = "tier" };
            if (!top)
            {
                c.Wood = price.Wood; c.Stone = price.Stone; c.Gold = price.Gold; c.Ticks = price.Ticks;
                c.Effects.Add("Buildings can go up to level " + (tier + 1));
                bool core = Stream.On(s);
                if (core) c.Effects.Add("More ground to build on, and one more perk to pick");
                int items = 0, buildings = 0, research = 0;
                if (d.shop != null) foreach (var it in d.shop.items) if (it.tier == tier + 1) items++;
                for (int i = 0; i < d.buildings.Count; i++) if (d.buildings[i].hallTier == tier + 1 && (!core || Stream.Offered(s, d, i, player))) buildings++;
                if (!core && d.tech != null && d.tech.research != null) foreach (var rd in d.tech.research) if (rd.hallTier == tier + 1) research++;
                if (items > 0) c.Effects.Add(core ? "Better gear in the Hero Shop" : items + " Hero Shop items unlock");
                if (buildings > 0) c.Effects.Add(buildings + (buildings == 1 ? " new building" : " new buildings"));
                if (research > 0) c.Effects.Add(research + " research unlocks");
            }
            Want(c, d, HeroNeeds.WantBuilding(s, d, player, -2));
            c.Blocked = BuyPanel.HallBlocked(s, d, player);
            c.Hint = BuyPanel.HallHint(s, d, player);
            return c;
        }

        public static CardInfo ForUpgrade(MatchState s, GameDefs d, int player, Building b, int into)
        {
            var ud = d.buildings[into];
            var price = BountyBoard.Price(s, player, TownTech.UpgradePrice(d, into));
            var c = new CardInfo { CostNote = FreeNote(s, player), Title = ud.name, Icon = "upgrade", Wood = price.Wood, Stone = price.Stone, Gold = price.Gold, Ticks = price.Ticks };
            var from = d.buildings[b.Def];
            if (from.towerDamage > 0 && ud.towerDamage != from.towerDamage)
                c.Effects.Add("Damage " + from.towerDamage + " → " + ud.towerDamage + " (" + Signed((ud.towerDamage - from.towerDamage) * 100 / from.towerDamage) + ")");
            foreach (var e in BuyPanel.TowerEffect(ud).Split(new[] { ", " }, System.StringSplitOptions.None)) c.Effects.Add(e);
            if (ud.hallTier > 1) c.Needs.Add("Needs " + TownTech.TierName(d, ud.hallTier));
            var r = TownTech.CheckUpgrade(s, d, player, b.Id, into);
            c.Blocked = BuyPanel.Reason(r, s, d, player, b.Id, price, ud.hallTier);
            return c;
        }

        public static CardInfo ForNeed(MatchState s, GameDefs d, int player, HeroNeed n)
        {
            switch (n.Kind)
            {
                case NeedKind.Building: return ForBuilding(s, d, player, n.Subject);
                case NeedKind.Item: return ForItem(s, d, player, n.Subject);
                case NeedKind.Tier: return ForTier(s, d, player);
                case NeedKind.Bond:
                {
                    var u = d.units[n.Subject];
                    var c = new CardInfo { Title = u.name + "s on " + ScriptedChatVoice.LaneName(d, n.Lane), Icon = "board" };
                    c.Effects.Add("Bonded creeps beside the hero: it fights harder");
                    c.Effects.Add(u.name + ": " + u.hp + " health, " + u.damage + " damage");
                    c.CostNote = "Cost a wave: " + u.costFood + " food" + (u.costGold > 0 ? ", " + u.costGold + " gold" : "");
                    c.Hint = "Opens the board (B): put them in that trail's columns";
                    return c;
                }
                default: return null;
            }
        }

        static void Want(CardInfo c, GameDefs d, List<HeroState> heroes)
        {
            var line = HeroNeeds.WantLine(d, heroes);
            if (line != null) c.WantedBy.Add(line);
        }

        /// <summary>"Needs 40 more wood, 20 more stone and 60 more gold".</summary>
        public static string Short(PlayerState p, int wood, int gold, int stone) { return "Needs " + Lacks(p, wood, gold, stone); }

        /// <summary>What is still missing for a price: "40 more wood and 60 more gold"; empty when it can be paid.</summary>
        public static string Lacks(PlayerState p, int wood, int gold, int stone, string more = " more ")
        {
            var parts = new List<string>();
            if (wood > p.Wood / 1000) parts.Add(wood - p.Wood / 1000 + more + "wood");
            if (stone > p.Stone / 1000) parts.Add(stone - p.Stone / 1000 + more + "stone");
            if (gold > p.Gold / 1000) parts.Add(gold - p.Gold / 1000 + more + "gold");
            if (parts.Count < 2) return parts.Count == 0 ? "" : parts[0];
            return string.Join(", ", parts.GetRange(0, parts.Count - 1)) + " and " + parts[parts.Count - 1];
        }

        public static string Signed(int pct) { return pct >= 0 ? "+" + pct + "%" : "−" + (-pct) + "%"; }

        static string StatWord(string stat)
        {
            switch (stat)
            {
                case "Output": return "output";
                case "Growth": return "growth";
                case "UnitDamage": return "unit damage";
                case "TowerDamage": return "tower damage";
                default: return stat != null ? stat.ToLowerInvariant() : "";
            }
        }

        static string SourceWord(GameDefs d, ModifierDef mod)
        {
            int b = DefIndex.Building(d, mod.sourceId);
            string name = b >= 0 ? d.buildings[b].name : mod.sourceId == "@industry" ? "noisy workplace" : mod.sourceId;
            return mod.radius > 0 ? "each " + name + " within " + mod.radius : "a " + name;
        }
    }
}
