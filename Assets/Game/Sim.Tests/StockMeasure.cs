using System;
using System.Collections.Generic;
using System.Linq;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>
    /// What both towns have in stock over a core match, how long a store stands full and what is bought from minute 10 on:
    /// one line of JSON a match in the balance batch, read by Tools/stock-table.py. Taken off the state, so a refused
    /// command does not count.
    /// </summary>
    public sealed class StockMeasure
    {
        const int Late = 6000;
        static readonly Resource[] Kinds = { Resource.Food, Resource.Wood, Resource.Gold };

        // Town * 3 + food, wood or gold: whole units each minute, and ticks from minute 10 on with that store full.
        readonly List<int>[] stock = Enumerable.Range(0, 6).Select(_ => new List<int>()).ToArray();
        readonly int[] full = new int[6];
        // The tick each town had everything it can have once (0: never).
        readonly int[] done = new int[2];
        // The ticks each town's full stores sent a column of wagons.
        readonly List<int>[] columns = { new List<int>(), new List<int>() };
        readonly SortedDictionary<string, int[]> bought = new SortedDictionary<string, int[]>(StringComparer.Ordinal);
        readonly HashSet<string> seen = new HashSet<string>();
        int[] was = new int[6];

        /// <summary>After every tick of a core match.</summary>
        public void After(MatchState s, GameDefs d)
        {
            var now = s.Players.Take(2).SelectMany(p => new[] { p.Food, p.Wood, p.Gold }).ToArray();
            var gone = new int[6]; // what left a store at once this tick: eating and burning take only crumbs
            for (int k = 0; k < 6; k++) gone[k] = Math.Max(0, was[k] - now[k]) / 1000;
            was = now;
            foreach (var b in s.Buildings) if (seen.Add("b" + b.Id)) Bought(s, gone, "buildings", b.Owner, 0, b.PaidWood, b.PaidGold);
            foreach (var e in s.Tech.Buildings)
            {
                if (e.Job == TechJob.None || !seen.Add(e.Job + " " + e.BuildingId + " " + e.JobWhat)) continue;
                var b = s.Buildings.Find(x => x.Id == e.BuildingId);
                if (b == null) continue; // it fell in the tick its level was bought
                var price = e.Job == TechJob.Tier ? TownTech.TierPrice(d, e.JobWhat) : TownTech.LevelPrice(d, b.Def, e.JobWhat);
                Bought(s, gone, e.Job == TechJob.Tier ? "town hall" : "levels", b.Owner, 0, price.Wood, price.Gold);
            }
            foreach (var j in s.HouseRules.Researching)
                if (seen.Add("u" + j.Player + " " + j.Upgrade)) Bought(s, gone, "upgrades", j.Player, 0, d.houseRules.stream.upgrades[j.Upgrade].costWood, d.houseRules.stream.upgrades[j.Upgrade].costGold);
            foreach (var e in s.HouseRules.Events)
            {
                if (e.Kind != HouseRuleEventKind.Column || !seen.Add("c" + e.Player + " " + e.Tick)) continue;
                columns[e.Player].Add(e.Tick);
                int cost = d.houseRules.stream.column.cost, from = Enumerable.Range(0, 3).OrderByDescending(k => gone[e.Player * 3 + k]).First();
                Bought(s, gone, "wagon columns", e.Player, from == 0 ? cost : 0, from == 1 ? cost : 0, from == 2 ? cost : 0);
            }
            for (int p = 0; p < 2; p++)
            {
                if (seen.Add("r" + p + " " + s.Econ.Sides[p].Repairs) && s.Econ.Sides[p].Repairs > 0) Bought(s, gone, "tower repairs", p, 0, d.econ.helps.repairWood, 0);
                if (seen.Add("f" + p + " " + s.Econ.Sides[p].Feasts) && s.Econ.Sides[p].Feasts > 0) Bought(s, gone, "feasts", p, d.econ.helps.feastFood, 0, 0);
                if (gone[p * 3] + gone[p * 3 + 1] + gone[p * 3 + 2] >= 10) Bought(s, gone, "gear, market, the rest", p, gone[p * 3], gone[p * 3 + 1], gone[p * 3 + 2]);
                if (done[p] == 0 && s.Tick % 50 == 0 && !Lacks(s, d, p)) done[p] = s.Tick;
                for (int k = 0; k < 3; k++)
                {
                    if (s.Tick % 600 == 0) stock[p * 3 + k].Add(now[p * 3 + k] / 1000);
                    if (s.Tick > Late && EconSystem.Full(s, d, p, Kinds[k])) full[p * 3 + k]++;
                }
            }
        }

        void Bought(MatchState s, int[] gone, string what, int player, int food, int wood, int gold)
        {
            if (player < 0 || player > 1) return;
            var price = new[] { food, wood, gold };
            for (int k = 0; k < 3; k++) gone[player * 3 + k] = Math.Max(0, gone[player * 3 + k] - price[k]);
            if (s.Tick <= Late) return;
            if (!bought.TryGetValue(what, out var sum)) bought[what] = sum = new int[6];
            for (int k = 0; k < 3; k++) sum[player * 3 + k] += price[k];
        }

        // Whether the town still lacks something it can have once: a Town Hall level, a kind of building it has room for, a level or an upgrade.
        static bool Lacks(MatchState s, GameDefs d, int p)
        {
            if (TownTech.HallTier(s, p) < TownTech.MaxTier(d)) return true;
            if (s.Buildings.Exists(b => b.Owner == p && b.Complete && TownTech.CheckLevel(s, d, p, b.Id) is var r && r != TechResult.MaxLevel && r != TechResult.NoLevels)) return true;
            for (int u = 0; u < d.houseRules.stream.upgrades.Count; u++) if (!StreamUpgrades.Done(s, p, u)) return true;
            return SeatPlayer.Missing(s, d, p).Any();
        }

        /// <summary>The match as one line of JSON after "STOCK ".</summary>
        public string Line(BalanceHarness.Match1 r)
        {
            string List(IEnumerable<int> xs) { return "[" + string.Join(",", xs) + "]"; }
            return "STOCK {\"seed\":" + r.Seed + ",\"levels\":[\"" + r.Levels[0] + "\",\"" + r.Levels[1] + "\"],\"races\":[\"" + r.Race[0] + "\",\"" + r.Race[1] + "\"],\"ticks\":" + r.Tick
                + ",\"winner\":" + r.WinnerSide + ",\"sundown\":" + (r.Sundown ? 1 : 0) + ",\"ahead8\":" + BalanceHarness.Ahead(r, BalanceHarness.EarlyMinute) + ",\"changes\":" + BalanceHarness.LeadChanges(r)
                + ",\"done\":" + List(done) + ",\"columns\":[" + string.Join(",", columns.Select(List)) + "],\"full\":" + List(full) + ",\"stock\":[" + string.Join(",", stock.Select(List)) + "],\"bought\":{"
                + string.Join(",", bought.Select(b => "\"" + b.Key + "\":" + List(b.Value))) + "}}";
        }
    }

    /// <summary>
    /// Who plays a seat: the computer at this level, or at level "once" a person who wants one of everything and no second
    /// copy: every five seconds one press, of the next-step line while it has something to pay for, else of what the town
    /// still lacks, the Town Hall first.
    /// </summary>
    public sealed class SeatPlayer
    {
        readonly int player;
        readonly BotController bot;

        public SeatPlayer(int player, int botSeed, string level)
        {
            this.player = player;
            if (level != "once") bot = new BotController(player, botSeed) { Level = level };
        }

        /// <summary>The kinds of building the town may have now, has none of and has room for.</summary>
        public static IEnumerable<int> Missing(MatchState s, GameDefs d, int p)
        {
            for (int def = 0; def < d.buildings.Count; def++)
                if (Stream.Offered(s, d, def, p) && string.IsNullOrEmpty(d.buildings[def].upgradeOf) && BuildBoard.HallTierFor(s, d, p, def) <= TownTech.HallTier(s, p) && !s.Buildings.Exists(b => b.Owner == p && b.Def == def)
                    && TownForeman.FirstSite(s, d, p, def, s.Map.TownHalls[p], 3, 30, out _)) yield return def;
        }

        public void Think(Match m, List<Command> output)
        {
            if (bot != null) { bot.Think(m, output); return; }
            var s = m.State; var d = m.Defs;
            if (s.Tick % 50 != 0) return;
            if (BuildBoard.CanPickBuild(s, d, player)) for (int i = 0; i < BuildBoard.Rules(d).builds.Count; i++) if (BuildBoard.Offers(s, d, player, i)) { output.Add(new PickBuild { Player = player, Build = i }); break; }
            for (int i = 0; i < 2; i++) if (BuildBoard.CanPickBranch(s, d, player, i)) output.Add(new PickBranch { Player = player, Step = i, Option = 0 });
            for (int i = 0; i < BuildBoard.Rules(d).perks.Count; i++) if (BuildBoard.CanPickPerk(s, d, player, i)) { output.Add(new PickPerk { Player = player, Perk = i }); break; }
            var press = Press(s, d);
            if (press != null) output.Add(press);
        }

        Command Press(MatchState s, GameDefs d)
        {
            var step = StreamStep.For(s, d, player);
            if (!step.Saving)
                switch (step.Kind)
                {
                    case StepKind.Build when d.buildings[step.Subject].housing > 0 || !s.Buildings.Exists(b => b.Owner == player && b.Def == step.Subject):
                        if (Place(s, d, step.Subject) is Command built) return built;
                        break; // no room for it: something else
                    case StepKind.Staff: return new AutoWorkers { Player = player, BuildingId = step.Subject };
                    case StepKind.Level: return new BuyLevel { Player = player, BuildingId = step.Subject };
                    case StepKind.Hall: return new BuyHallTier { Player = player };
                    case StepKind.All: return new SendAll { Player = player, Lane = step.Subject };
                    case StepKind.Buy: return new Trade { Player = player, MarketId = MarketSystem.FirstMarket(s, d, player).Id, Give = Resource.Gold, Get = Resource.Wood };
                }
            if (s.Builders[player].Queue.Count > 1) return null;
            if (EconomySystem.FreeWorkers(s, d, player) > 3) return Place(s, d, new[] { "homestead", "lumbercamp", "mine" }.Select(id => DefIndex.Building(d, id)).OrderBy(def => s.Buildings.Count(b => b.Owner == player && b.Def == def)).First()); // idle people: one more camp
            foreach (int def in Missing(s, d, player).OrderBy(def => d.buildings[def].costWood + d.buildings[def].costGold)) return Place(s, d, def);
            if (TownTech.CheckTier(s, d, player) == TechResult.Ok) return new BuyHallTier { Player = player };
            var level = s.Buildings.Where(b => b.Owner == player && TownTech.CheckLevel(s, d, player, b.Id) == TechResult.Ok).OrderBy(b => TownTech.Level(s, b)).FirstOrDefault();
            if (level != null) return new BuyLevel { Player = player, BuildingId = level.Id };
            return Enumerable.Range(0, d.houseRules.stream.upgrades.Count).Select(u => StreamOrders.BuyUpgrade(s, d, player, u)).FirstOrDefault(c => c != null);
        }

        Command Place(MatchState s, GameDefs d, int def)
        {
            var cold = s.Buildings.Find(b => b.Owner == player && d.buildings[b.Def].requiresPower && !b.Powered);
            var near = d.buildings[def].powerRadius > 0 && cold != null ? cold.Origin : s.Map.TownHalls[player];
            return TownForeman.FirstSite(s, d, player, def, near, 2, 30, out var at) ? new PlaceBuilding { Player = player, Def = def, Origin = at } : null;
        }
    }
}
