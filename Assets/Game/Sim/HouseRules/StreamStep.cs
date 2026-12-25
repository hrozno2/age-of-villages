namespace AgeOfVillages.Sim
{
    public enum StepKind : byte { None, Build, Staff, Level, All, Buy, Hall }

    /// <summary>The most useful next thing a town in the core game can do, in one line with a button.</summary>
    public struct NextStep
    {
        public StepKind Kind;
        public string Text, Button;
        /// <summary>The building def to place, the building or trail the button is about, or how many lots of wood to buy.</summary>
        public int Subject;
        /// <summary>It cannot be paid yet: the line says what for.</summary>
        public bool Saving;
    }

    /// <summary>Finds a town's <see cref="NextStep"/>; reads the state only. Plain ASCII, one short line.</summary>
    public static partial class StreamStep
    {
        public static NextStep For(MatchState s, GameDefs d, int player)
        {
            if (!Stream.On(s)) return default(NextStep);
            var p = s.Players[player];
            var r = d.houseRules.stream;
            int posts = 0, alive = 0, room = 0;
            Building unstaffed = null, cheapest = null;
            var kinds = new System.Collections.Generic.HashSet<int>();
            foreach (var b in s.Buildings)
            {
                if (b.Owner != player || string.IsNullOrEmpty(d.buildings[b.Def].unlocksUnit)) continue;
                posts++;
                kinds.Add(b.Def);
                if (!b.Complete) continue;
                if (!Stream.Works(d, b)) { if (unstaffed == null) unstaffed = b; continue; }
                room += Stream.Room(d, b);
                if (TownTech.Level(s, b) < d.tech.maxLevel && (cheapest == null || TownTech.Level(s, b) < TownTech.Level(s, cheapest))) cheapest = b;
            }
            room += StreamNeighbours.Room(s, d, player);
            foreach (var u in s.Units) if (u.Owner == player && !u.IsHero && u.Hp > 0) alive++;

            if (posts == 0) return Place(s, d, player, "sheriff", (s.HouseRules.FreeBuilding[player] == 0 ? "Your first soldier building is free. " : "") + "A Sheriff's Office sends Deputies.");
            foreach (var id in new[] { Has(s, d, player, "farm") ? "farm" : "homestead", "lumbercamp", "mine" })
                if (!Has(s, d, player, id)) return Place(s, d, player, id, id == "homestead" ? "No food yet: people only come when they can eat." : id == "lumbercamp" ? "No wood yet: everything you build needs it." : "No gold yet: soldiers' buildings and gear need it.");
            int opens = ShopSystem.OpensAt(s, d, player);
            if (p.Population >= p.PopulationCap - 2 && (EconomySystem.FreeWorkers(s, d, player) == 0 || opens > p.PopulationCap) && !Building(s, player, d, "house"))
                return Place(s, d, player, "house", (p.Population < p.PopulationCap ? "Little" : "No") + " room for more people: " + p.Population + " of " + p.PopulationCap + "." + (opens > 0 ? " The Hero Shop opens at " + opens + "." : ""));
            var help = Unstaffed(s, d, player, unstaffed);
            if (help.Kind != StepKind.None) return help;
            var place = PlaceStep(s, d, player);
            if (place.Kind != StepKind.None) return place;
            var hall = HallStep(s, d, player, posts);
            if (hall.Kind != StepKind.None) return hall;
            if (cheapest != null && TownTech.CheckLevel(s, d, player, cheapest.Id) == TechResult.Ok)
                return new NextStep { Kind = StepKind.Level, Subject = cheapest.Id, Text = d.buildings[cheapest.Def].name + " can go up to level " + (TownTech.Level(s, cheapest) + 1) + ": its soldiers get " + r.levelPercent + "% stronger.", Button = "Upgrade" };
            if (alive >= room)
            {
                string next = null;
                foreach (var k in r.kinds)
                {
                    int def = SoldierBuilding(d, k.unit);
                    if (def < 0 || kinds.Contains(def) || BuildBoard.HallTierFor(s, d, player, def) > TownTech.HallTier(s, player) || !Stream.Offered(s, d, def, player)) continue;
                    next = d.buildings[def].id;
                    break;
                }
                if (next == null) // every kind stands: one more of the first that is not at its limit
                    foreach (int def in kinds) if (!Stream.AtCap(s, d, player, def) && Stream.Offered(s, d, def, player)) { next = d.buildings[def].id; break; }
                if (next != null) return Place(s, d, player, next, "Soldiers " + alive + " of " + room + ": another soldier building sends more.");
            }
            if (posts >= 3 && s.HouseRules.AllWait[player] == 0 && !Stream.IsHome(s, player))
            {
                int lane = Stream.WeakTrail(s, d, player);
                if (lane >= 0) return new NextStep { Kind = StepKind.All, Subject = lane, Text = PlayHints.LaneNames[lane] + " looks weakest: send everybody there for a while.", Button = "All there" };
            }
            return default(NextStep);
        }

        // The Town Hall grows after three soldier buildings, and again after six; not payable yet, the button puts it in
        // line, and one in line is always shown.
        static NextStep HallStep(MatchState s, GameDefs d, int player, int posts)
        {
            int tier = TownTech.HallTier(s, player);
            bool waits = TownTech.HallWaits(s, player);
            var can = TownTech.CheckTier(s, d, player);
            if ((posts < 3 * tier && !waits) || (can != TechResult.Ok && can != TechResult.CannotAfford)) return default(NextStep);
            var price = BountyBoard.Price(s, player, TownTech.TierPrice(d, tier + 1));
            string text = waits ? "In line, the shop waits." : can == TechResult.Ok ? "Your Town Hall can grow: more ground, higher levels, one more choice." : "Your Town Hall can grow.";
            return Save(s, d, player, new NextStep { Kind = StepKind.Hall, Subject = tier + 1, Button = can == TechResult.Ok ? "Grow" : waits ? "Take out" : "Put in line", Text = text }, price.Wood, price.Gold, TownTech.TierName(d, tier + 1) + ": ");
        }

        // A soldier building that sends nothing. None when nothing has to be pressed: the town staffs itself.
        static NextStep Unstaffed(MatchState s, GameDefs d, int player, Building b)
        {
            if (b == null) return default(NextStep);
            string name = d.buildings[b.Def].name;
            if (d.buildings[b.Def].requiresPower && !b.Powered)
            {
                int gen = DefIndex.Building(d, "generator");
                if (Building(s, player, d, "generator")) return default(NextStep); // one is going up
                if (PowerSystem.Why(s, d, b) != PowerSystem.Lack.GeneratorIdle)
                    return Place(s, d, player, "generator", name + " has no power and sends nobody: put a Generator within " + d.buildings[gen].powerRadius + " tiles.");
                int keep = d.houseRules.stream.generatorKeepsWood;
                if (s.Players[player].Wood <= keep * 1000 && !Building(s, player, d, "lumbercamp"))
                    return Place(s, d, player, "lumbercamp", "Your Generator stopped to leave you " + keep + " wood. One more Lumber Camp feeds it.");
                b = s.Buildings.Find(g => g.Owner == player && g.Complete && d.buildings[g.Def].powerRadius > 0 && g.HandSet);
                if (b == null) return default(NextStep);
                name = d.buildings[b.Def].name;
            }
            if (!b.HandSet || EconomySystem.FreeWorkers(s, d, player) == 0) return default(NextStep);
            return new NextStep { Kind = StepKind.Staff, Subject = b.Id, Text = name + ": you sent its workers away, so it does nothing.", Button = "Send one" };
        }

        static int SoldierBuilding(GameDefs d, string unit)
        {
            for (int i = 0; i < d.buildings.Count; i++) if (d.buildings[i].unlocksUnit == unit) return i;
            return -1;
        }

        static bool Has(MatchState s, GameDefs d, int player, string id)
        {
            foreach (var b in s.Buildings) if (b.Owner == player && d.buildings[b.Def].id == id) return true;
            return false;
        }

        // Whether one is going up now.
        static bool Building(MatchState s, int player, GameDefs d, string id)
        {
            foreach (var b in s.Buildings) if (b.Owner == player && !b.Complete && d.buildings[b.Def].id == id) return true;
            return false;
        }

        static NextStep Place(MatchState s, GameDefs d, int player, string id, string text)
        {
            int def = DefIndex.Building(d, id);
            FactionSystem.BuildingCost(s, d, player, def, out int wood, out int gold);
            string name = d.buildings[def].name;
            return Save(s, d, player, new NextStep { Kind = StepKind.Build, Subject = def, Text = text, Button = name }, wood, gold, name + ": ");
        }

        // The step as it is when the town can pay; else what is still to go. Only wood short: the gold left over buys it, at a Marketplace the town may have to build first.
        static NextStep Save(MatchState s, GameDefs d, int player, NextStep step, int wood, int gold, string what = "")
        {
            var p = s.Players[player];
            wood -= p.Wood / 1000; gold -= p.Gold / 1000;
            if (wood <= 0 && gold <= 0) return step;
            string missing = what + (wood > 0 ? wood + " wood" : "") + (wood > 0 && gold > 0 ? " and " : "") + (gold > 0 ? gold + " gold" : "") + " to go.";
            step.Saving = true;
            step.Text += " " + missing;
            bool first = Ready(s, d, player, MarketSystem.MarketId, 0); // the town has none: it takes wood and gold of its own
            if (first)
            {
                FactionSystem.BuildingCost(s, d, player, DefIndex.Building(d, MarketSystem.MarketId), out int marketWood, out int marketGold);
                wood += marketWood; gold += marketGold;
            }
            int lot = MarketSystem.Lot(s, d), lots = (wood + lot - 1) / lot;
            if (gold > 0 || -gold < MarketSystem.BuyPrice(s, d, player, Resource.Wood, lots)) return step;
            if (first) return Place(s, d, player, MarketSystem.MarketId, missing + " A Marketplace sells it for gold.");
            var market = MarketSystem.FirstMarket(s, d, player);
            if (market == null || MarketSystem.Check(s, d, player, market.Id, Resource.Gold, Resource.Wood) != TradeResult.Ok) return step;
            return new NextStep { Kind = StepKind.Buy, Subject = lots, Button = "Buy wood", Text = missing + " Your gold buys it." };
        }
    }
}
