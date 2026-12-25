using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>One line of the town board (stream.lines in defs.json): the buildings one press raises together.</summary>
    [Serializable]
    public class TownLine
    {
        public string id, name;
        public List<string> buildings;
        /// <summary>The prices of level 2 and 3: percent of the first building's own price, or wood and gold as they stand.
        /// Neither for a line without levels, the Town Hall (tech.hallTiers) and the wall (fort.wallLevels).</summary>
        public List<int> percent, wood, gold;
        /// <summary>What level 2 and 3 bring, in a few words.</summary>
        public List<string> gains;
    }

    /// <summary>What the town board shows of one line now (<see cref="TownLines.Of"/>).</summary>
    public struct LineNow
    {
        /// <summary>A complete building of the line, or null: then the board does not show it.</summary>
        public Building At;
        public int Level;
        /// <summary>A next level the Town Hall allows, its price and whether it can be bought now (Ok, CannotAfford, Busy).</summary>
        public bool Next;
        public TechPrice Price;
        public TechResult Check;
        /// <summary>While the line is being raised: ticks left and in all.</summary>
        public int Left, Total;
        /// <summary>The order that raises it.</summary>
        public Command Buy;
    }

    /// <summary>
    /// The core game's lines: every kind of building belongs to one, and one press raises all of it, those built later
    /// too. A town keeps one level and one running job per line (<see cref="TechPlayer.Raised"/>), so a burnt building
    /// takes neither with it. The Town Hall and the Town Wall are lines as well and keep their own rules and prices.
    /// </summary>
    public static class TownLines
    {
        public const string Hall = "hall", Wall = "wall";

        public static List<TownLine> List(GameDefs d) { return d.houseRules.stream.lines; }

        public static int Index(GameDefs d, string id)
        {
            for (int i = 0; i < List(d).Count; i++) if (List(d)[i].id == id) return i;
            return -1;
        }

        internal static void Init(MatchState s, GameDefs d)
        {
            var of = new int[d.buildings.Count];
            for (int b = 0; b < of.Length; b++) of[b] = List(d).FindIndex(l => l.buildings.Contains(d.buildings[b].id));
            s.Tech.LineOf = d.houseRules.stream.lineOf = of;
            foreach (var p in s.Tech.Players) { p.Raised = new int[List(d).Count]; p.RaiseTicks = new int[List(d).Count]; }
        }

        /// <summary>The line of this kind of building, or -1 (also in every match that is not the core game).</summary>
        public static int LineOf(MatchState s, int def)
        {
            var of = s.Tech.LineOf;
            return of == null || def < 0 || def >= of.Length ? -1 : of[def];
        }

        /// <summary>The level of the building's line in its town.</summary>
        internal static int Level(MatchState s, Building b)
        {
            int line = LineOf(s, b.Def);
            return line < 0 || b.Owner < 0 || b.Owner >= s.Tech.Players.Length ? 1 : 1 + s.Tech.Players[b.Owner].Raised[line];
        }

        internal static TechPrice Price(GameDefs d, int line, int level)
        {
            var l = List(d)[line];
            var first = d.buildings[DefIndex.Building(d, l.buildings[0])];
            int i = level - 2;
            int ticks = i < 0 || i + 1 >= d.tech.levelTicksPercent.Count ? 0 : first.buildTicks * d.tech.levelTicksPercent[i + 1] / 100;
            if (i >= 0 && l.wood != null && i < l.wood.Count) return new TechPrice { Wood = l.wood[i], Gold = l.gold[i], Ticks = ticks };
            if (i >= 0 && l.percent != null && i < l.percent.Count) return new TechPrice { Wood = first.costWood * l.percent[i] / 100, Gold = first.costGold * l.percent[i] / 100, Ticks = ticks };
            return new TechPrice();
        }

        static int Most(TownLine l) { return 1 + Math.Max(l.wood == null ? 0 : l.wood.Count, l.percent == null ? 0 : l.percent.Count); }

        /// <summary>Whether the player can raise this line now, one of its buildings standing.</summary>
        internal static TechResult Check(MatchState s, GameDefs d, int player, int line)
        {
            if (line < 0 || Most(List(d)[line]) == 1) return TechResult.NoLevels;
            var t = s.Tech.Players[player];
            int next = t.Raised[line] + 2;
            if (next > Most(List(d)[line])) return TechResult.MaxLevel;
            if (t.HallTier < next) return TechResult.NeedsTier;
            if (t.RaiseTicks[line] > 0) return TechResult.Busy;
            return TownTech.Affords(s.Players[player], Price(d, line, next)) ? TechResult.Ok : TechResult.CannotAfford;
        }

        /// <summary>Pays for the line's next level and starts it. The caller has checked it.</summary>
        internal static void Start(MatchState s, GameDefs d, int player, int line)
        {
            var t = s.Tech.Players[player];
            var price = Price(d, line, t.Raised[line] + 2);
            s.Players[player].Wood -= price.Wood * 1000;
            s.Players[player].Gold -= price.Gold * 1000;
            t.RaiseTicks[line] = Math.Max(1, price.Ticks);
        }

        internal static void Step(MatchState s, GameDefs d)
        {
            if (s.Tech.LineOf == null) return;
            for (int p = 0; p < s.Tech.Players.Length; p++)
            {
                var t = s.Tech.Players[p];
                for (int line = 0; line < t.RaiseTicks.Length; line++)
                {
                    if (t.RaiseTicks[line] == 0 || --t.RaiseTicks[line] > 0) continue;
                    t.Raised[line]++;
                    foreach (var b in s.Buildings)
                        if (b.Owner == p && b.Complete && b.Hp > 0 && LineOf(s, b.Def) == line) b.Hp += d.buildings[b.Def].hp * d.tech.levelHpPercent / 100;
                }
            }
        }

        /// <summary>What the board says of this line in the player's town.</summary>
        public static LineNow Of(MatchState s, GameDefs d, int player, int line)
        {
            var now = new LineNow { Level = 1 };
            foreach (var b in s.Buildings)
                if (b.Owner == player && b.Complete && b.Hp > 0 && LineOf(s, b.Def) == line && !Demolition.TearingDown(s, b.Id)) { now.At = b; break; }
            string id = List(d)[line].id;
            if (id == Wall)
            {
                var f = FortSystem.Side(s, player);
                if (f == null || f.Level == 0) { now.At = null; return now; }
                now.Level = f.Level;
                now.Price = FortSystem.LevelPrice(d, f.Pending != 0 ? f.Pending : f.Level + 1);
                if (f.Pending != 0) { now.Left = f.JobTicks; now.Total = now.Price.Ticks; }
                var r = FortSystem.CheckUpgrade(s, d, player);
                now.Check = r == FortResult.Ok ? TechResult.Ok : r == FortResult.CannotAfford ? TechResult.CannotAfford : r == FortResult.Busy ? TechResult.Busy : TechResult.MaxLevel;
                now.Buy = new UpgradeTownWall { Player = player };
            }
            else if (id == Hall)
            {
                now.Level = TownTech.HallTier(s, player);
                now.Price = TownTech.TierPrice(d, now.Level + 1);
                now.Check = TownTech.CheckTier(s, d, player);
                var job = now.At == null ? null : TownTech.Entry(s, now.At.Id);
                if (job != null && job.Job == TechJob.Tier) { now.Left = job.JobTotal - job.JobTicks; now.Total = job.JobTotal; }
                now.Buy = new BuyHallTier { Player = player };
            }
            else
            {
                now.Level = 1 + s.Tech.Players[player].Raised[line];
                now.Price = Price(d, line, now.Level + 1);
                now.Check = Check(s, d, player, line);
                now.Left = s.Tech.Players[player].RaiseTicks[line];
                now.Total = now.Price.Ticks;
                if (now.At != null) now.Buy = new BuyLevel { Player = player, BuildingId = now.At.Id };
            }
            now.Next = now.At != null && (now.Check == TechResult.Ok || now.Check == TechResult.CannotAfford || now.Check == TechResult.Busy);
            return now;
        }

        /// <summary>Orders for every line the stock pays for, cheapest first; the Town Hall and the wall too.</summary>
        public static List<Command> BuyAll(MatchState s, GameDefs d, int player)
        {
            var ready = new List<LineNow>();
            for (int i = 0; i < List(d).Count; i++)
            {
                var now = Of(s, d, player, i);
                if (now.Next && now.Check == TechResult.Ok) ready.Add(now);
            }
            var list = new List<Command>();
            long wood = s.Players[player].Wood, gold = s.Players[player].Gold;
            while (ready.Count > 0)
            {
                int k = 0;
                for (int i = 1; i < ready.Count; i++) if (ready[i].Price.Wood + ready[i].Price.Gold < ready[k].Price.Wood + ready[k].Price.Gold) k = i;
                var p = ready[k].Price;
                if (wood >= p.Wood * 1000L && gold >= p.Gold * 1000L) { wood -= p.Wood * 1000L; gold -= p.Gold * 1000L; list.Add(ready[k].Buy); }
                ready.RemoveAt(k);
            }
            return list;
        }

        /// <summary>The player's towers whose kind is not chosen yet and may be: the one choice the board sends the player to a building for.</summary>
        public static void OpenChoices(MatchState s, GameDefs d, int player, List<Building> into)
        {
            into.Clear();
            if (s.Tech.LineOf == null) return;
            foreach (var b in s.Buildings) if (b.Owner == player && ChoiceOpen(s, d, b)) into.Add(b);
        }

        /// <summary>Whether this tower waits for its owner to choose its kind.</summary>
        public static bool ChoiceOpen(MatchState s, GameDefs d, Building b)
        {
            if (!b.Complete || b.Hp <= 0 || d.buildings[b.Def].towerDamage <= 0 || Demolition.TearingDown(s, b.Id)) return false;
            string id = d.buildings[b.Def].id;
            for (int i = 0; i < d.buildings.Count; i++)
            {
                if (d.buildings[i].upgradeOf != id) continue;
                var r = TownTech.CheckUpgrade(s, d, b.Owner, b.Id, i);
                if (r == TechResult.Ok || r == TechResult.CannotAfford) return true;
            }
            return false;
        }

        /// <summary>The computer: the cheapest line it can pay with something to spare. The Town Hall and the wall it plans elsewhere.</summary>
        internal static void Bot(MatchState s, GameDefs d, int player, List<Command> output)
        {
            var best = new LineNow();
            for (int i = 0; i < List(d).Count; i++)
            {
                if (List(d)[i].id == Hall || List(d)[i].id == Wall) continue;
                var now = Of(s, d, player, i);
                if (now.Next && now.Check == TechResult.Ok && (best.Buy == null || now.Price.Wood + now.Price.Gold < best.Price.Wood + best.Price.Gold)) best = now;
            }
            if (best.Buy != null) output.Add(best.Buy);
        }

        // Saves from before the lines: each line takes the highest level that stands, and its furthest job.
        internal static void FromBuildings(MatchState s)
        {
            foreach (var e in s.Tech.Buildings)
            {
                var b = TownTech.Find(s, e.BuildingId);
                int line = b == null ? -1 : LineOf(s, b.Def);
                if (line < 0 || (e.Level == 1 && e.Job != TechJob.Level)) continue;
                var t = s.Tech.Players[b.Owner];
                if (e.Level - 1 > t.Raised[line]) { t.Raised[line] = e.Level - 1; t.RaiseTicks[line] = 0; }
                if (e.Job == TechJob.Level)
                {
                    int left = Math.Max(1, e.JobTotal - e.JobTicks);
                    if (e.JobWhat - 1 == t.Raised[line] + 1 && (t.RaiseTicks[line] == 0 || left < t.RaiseTicks[line])) t.RaiseTicks[line] = left;
                    e.Job = TechJob.None; e.JobWhat = e.JobTicks = e.JobTotal = 0;
                }
                e.Level = 1;
            }
        }

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            if (s.Tech.LineOf == null) return;
            foreach (var p in s.Tech.Players)
                for (int i = 0; i < p.Raised.Length; i++) { h.Add(p.Raised[i]); h.Add(p.RaiseTicks[i]); }
        }

        internal static void Validate(GameDefs d, List<string> errors)
        {
            var seen = new HashSet<string>();
            if (List(d) == null || List(d).Count == 0) { errors.Add("houseRules.stream.lines is empty"); return; }
            foreach (var l in List(d))
            {
                if (l.buildings == null || l.buildings.Count == 0) { errors.Add("houseRules.stream.lines '" + l.id + "' has no buildings"); continue; }
                foreach (var b in l.buildings) if (!seen.Add(b)) errors.Add("houseRules.stream.lines: '" + b + "' is in two lines");
                int wood = l.wood == null ? 0 : l.wood.Count, gold = l.gold == null ? 0 : l.gold.Count;
                if (wood != gold) errors.Add("houseRules.stream.lines '" + l.id + "' needs as many gold prices as wood prices");
                if (Most(l) > d.tech.maxLevel || Most(l) > d.tech.levelTicksPercent.Count) errors.Add("houseRules.stream.lines '" + l.id + "' has more levels than tech.maxLevel");
            }
            foreach (var u in d.houseRules.stream.upgrades) if (Index(d, u.line) < 0) errors.Add("houseRules.stream.upgrades '" + u.id + "' is in no line");
        }
    }
}
