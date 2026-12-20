using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using AgeOfVillages.Sim.Campaign;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Explicit measuring harness for the campaign economy: N seeded campaigns per player faction, every battle settled
    // by the rule, played by a simple scripted player (best-odds attack each turn, fortify what a war borders, buy a
    // battle bonus when it can pay) or by CampaignAutoPlayer. Prints one table row per variant.
    //
    // Targets the numbers in campaign.json were tuned to (state the count with every percentage):
    //   the scripted player wins 55 to 75% of campaigns; median length 20 to 35 turns; no run of more than 3 turns with
    //   nothing affordable and no attack over 30%; no AI leader wins more than twice as often as another; neither gold
    //   nor food left unspent past about 3 turns of income at the median; the trail's last territory found in at least
    //   80% of won campaigns. Food misses its target while an attack has a flat price (rules.attackFoodPerTerritory 0).
    //
    //   bash Tools/sim-test.sh --filter "FullyQualifiedName=AgeOfVillages.Sim.Tests.CampaignEconomyReport.Report"
    //
    // Environment:
    //   CAMP_SEEDS     seeds per player faction (default 100; seeds 1..N, the same for every faction and variant)
    //   CAMP_POLICY    simple (default), auto (CampaignAutoPlayer) or both
    //   CAMP_VARIANTS  variants split by '|', each "name:change;change". A change is one of
    //                    rules.fortifyGold=90        temper.fickle.aggression+=10     temper.*.aggression*=80 (percent)
    //                    terr.t21.discoveryFood=40   terr.*.discoveryGold*=50         terrain.volcano.defence=20
    //                    special.well.food=15
    //                  The shipped campaign.json is always measured first as "shipped".
    //   REPORT_OUT     also write the report to this file
    public class CampaignEconomyReport
    {
        const string CampaignPath = "Assets/Game/Data/Resources/campaign.json";
        const int StuckOdds = 300;      // an attack at or under this chance (tenths of a percent) does not count as a move
        const int EnoughOdds = 750;     // the scripted player stops buying once its attack is this likely
        const int SpineOdds = 500;      // it takes the story trail's next step at this chance or better

        sealed class Run
        {
            public int Faction, Turns, Winner, MaxStuck, StuckTurns;
            public bool Won, TimeUp, Eliminated, FinalSpine, FinalSpineByPlayer, ByCapitals;
            public int Attacks, AttackWins, Defences, DefenceWins, Forts, Buys, Trades, NoTargetTurns;
            public int FoodShortTurns, GoldShortTurns, PlayerTurns, Strongest;
            public readonly List<int> GoldBank = new List<int>(), FoodBank = new List<int>(); // unspent / income, percent, per turn
            public int PeakHeld;
        }

        // ---- the scripted player ---------------------------------------------------------------------------------

        static void ResolvePending(CampaignGame g, Run r)
        {
            while (!g.Over && g.State.Phase == CampaignPhase.Battle && g.State.Pending != null)
            {
                var b = g.State.Pending;
                var res = g.AutoResolve(b);
                if (r != null)
                {
                    if (b.PlayerAttacks) { r.Attacks++; if (res.PlayerWon) r.AttackWins++; }
                    else { r.Defences++; if (res.PlayerWon) r.DefenceWins++; }
                }
                g.Resolve(res);
            }
        }

        static int Chance(CampaignGame g, int territory)
        {
            return g.AttackChance(g.MakeBattle(g.Player, territory, 0, g.State.Factions[g.Player].Helper, -1));
        }

        // Best-odds target (never a pact partner's land); the story trail's next step first when it is a fair fight.
        static int PickTarget(CampaignGame g, out int chance)
        {
            int p = g.Player, best = -1, bestChance = -1, bestWorth = -1;
            foreach (int i in g.Targets(p))
            {
                int o = g.Owner(i);
                if (o >= 0 && g.StanceOf(p, o) == Stance.Pact) continue;
                int c = Chance(g, i);
                var t = g.Defs.Territories[i];
                if (t.Spine > 0 && !g.IsDiscovered(i) && c >= SpineOdds) { chance = c; return i; }
                int worth = t.Gold + t.Food;
                if (c > bestChance || (c == bestChance && worth > bestWorth)) { best = i; bestChance = c; bestWorth = worth; }
            }
            chance = bestChance;
            return best;
        }

        static int ThreatenedToFortify(CampaignGame g)
        {
            int p = g.Player, best = -1, bestScore = -1;
            for (int i = 0; i < g.TerritoryCount; i++)
            {
                if (g.Owner(i) != p || g.FortLevel(i) >= g.Rules.FortifyMax) continue;
                int threat = 0;
                foreach (int k in g.Defs.Territories[i].Links)
                {
                    int o = g.Owner(k);
                    if (o >= 0 && o != p && g.StanceOf(p, o) == Stance.War) threat++;
                }
                if (threat == 0) continue;
                int score = threat * 10 + (i == g.Capital(p) ? 100 : 0) + g.Defs.Territories[i].Gold - g.FortLevel(i) * 20;
                if (score > bestScore) { bestScore = score; best = i; }
            }
            return best;
        }

        static int CheapestBuy(CampaignGame g)
        {
            int a = g.Price(BuyKind.StartGold), b = g.Price(BuyKind.FirstWave), c = g.Price(BuyKind.FreeBuilding);
            return Math.Min(a, Math.Min(b, c));
        }

        static void SimpleTurn(CampaignGame g, Run r)
        {
            ResolvePending(g, r);
            if (g.Over || g.State.Phase != CampaignPhase.PlayerTurn) return;
            int p = g.Player;
            var rules = g.Rules;
            r.PlayerTurns++;
            if (g.Held(p) > r.PeakHeld) r.PeakHeld = g.Held(p);

            for (int i = g.Offers.Count - 1; i >= 0; i--)
            {
                var o = g.Offers[i];
                // A pact with a neighbour closes a front for good (its land is never a target), so only far leaders get one.
                bool take = o.Kind == OfferKind.Pact ? !g.Neighbours(p, o.From) : o.Kind != OfferKind.Trade
                    || (o.Deal != null && g.Gold(p) >= o.Deal.AskGold && g.Food(p) >= o.Deal.AskFood
                        && o.Deal.GiveGold + o.Deal.GiveFood >= (o.Deal.AskGold + o.Deal.AskFood) * 3 / 4);
                if (take) g.AcceptOffer(i); else g.DeclineOffer(i);
            }
            for (int f = 0; f < g.FactionCount; f++)
                if (f != p && g.Alive(f) && g.StanceOf(p, f) == Stance.War) g.ProposePeace(f);

            bool wantedGold = false, goldShort = false;

            // Fortify what a war borders, the capital first: one level a turn.
            int fort = ThreatenedToFortify(g);
            if (fort >= 0)
            {
                wantedGold = true;
                if (g.Fortify(fort) == ActionResult.Ok) r.Forts++; else goldShort = true;
            }

            int target = PickTarget(g, out int chance);
            int cost = g.AttackFoodCost(p);
            bool food = g.Food(p) >= cost;
            if (target < 0) r.NoTargetTurns++;

            // Short of food with a target in reach: buy an attack's worth from a leader not at war.
            if (target >= 0 && !food && g.Gold(p) >= (cost - g.Food(p)) * 2)
                for (int f = 0; f < g.FactionCount && !food; f++)
                {
                    if (f == p || !g.Alive(f) || g.StanceOf(p, f) == Stance.War) continue;
                    int need = cost - g.Food(p);
                    if (g.OfferTrade(f, new TradeDeal { GiveGold = need * 2, AskFood = need }) == ActionResult.Ok)
                    {
                        r.Trades++;
                        food = g.Food(p) >= cost;
                    }
                }

            // Buy a battle bonus while the fight is not yet a likely win and the gold is there.
            if (target >= 0 && food)
            {
                var kinds = new[] { BuyKind.FirstWave, BuyKind.StartGold, BuyKind.FreeBuilding };
                bool bought = true;
                while (chance < EnoughOdds && bought)
                {
                    bought = false;
                    wantedGold = true;
                    foreach (var k in kinds)
                        if (g.Buy(k) == ActionResult.Ok) { r.Buys++; bought = true; chance = Chance(g, target); break; }
                    if (!bought && g.Gold(p) < CheapestBuy(g)) goldShort = true;
                }
            }

            bool attacks = target >= 0 && chance > StuckOdds && food;
            bool wantsAttack = target >= 0 && chance > StuckOdds;
            if (wantsAttack && !food) r.FoodShortTurns++;
            if (wantedGold && goldShort) r.GoldShortTurns++;

            // Stuck: no attack worth making (or no food for it) and not the gold for anything on sale.
            bool canFortifyAny = false;
            for (int i = 0; i < g.TerritoryCount && !canFortifyAny; i++)
                if (g.Owner(i) == p && g.FortLevel(i) < rules.FortifyMax) canFortifyAny = true;
            int cheapest = CheapestBuy(g);
            if (canFortifyAny && rules.FortifyGold < cheapest) cheapest = rules.FortifyGold;
            bool didSomething = r.Forts + r.Buys + r.Trades > _spentBefore;
            _spentBefore = r.Forts + r.Buys + r.Trades;
            bool stuck = !attacks && !didSomething && g.Gold(p) < cheapest;
            if (stuck) { r.StuckTurns++; _streak++; if (_streak > r.MaxStuck) r.MaxStuck = _streak; }
            else _streak = 0;

            if (attacks && g.Attack(target) == ActionResult.Ok) ResolvePending(g, r);
            if (g.Over) return;

            // What is left unspent as the turn ends, against a turn's income.
            g.Income(p, out int gi, out int fi);
            r.GoldBank.Add(g.Gold(p) * 100 / Math.Max(1, gi));
            r.FoodBank.Add(g.Food(p) * 100 / Math.Max(1, fi));

            g.EndTurn();
            ResolvePending(g, r);
        }

        static readonly StringBuilder Brief = new StringBuilder();
        [ThreadStatic] static int _streak;
        [ThreadStatic] static int _spentBefore;

        static void AutoTurn(CampaignGame g, Run r)
        {
            int p = g.Player;
            if (!g.Over && g.State.Phase == CampaignPhase.PlayerTurn)
            {
                r.PlayerTurns++;
                if (g.Held(p) > r.PeakHeld) r.PeakHeld = g.Held(p);
                g.Income(p, out int gi, out int fi);
                r.GoldBank.Add(g.Gold(p) * 100 / Math.Max(1, gi));
                r.FoodBank.Add(g.Food(p) * 100 / Math.Max(1, fi));
            }
            CampaignAutoPlayer.PlayTurn(g);
        }

        static Run Play(CampaignDefs d, int seed, int faction, bool auto)
        {
            var g = CampaignGame.New(d, seed, d.Factions[faction].Id);
            var r = new Run { Faction = faction };
            _streak = 0; _spentBefore = 0;
            int guard = 0, limit = (d.Rules.MaxTurns + 5) * 4;
            while (!g.Over && g.State.Turn <= d.Rules.MaxTurns + 5 && guard++ < limit)
            {
                if (auto) AutoTurn(g, r); else SimpleTurn(g, r);
            }
            r.Turns = g.State.Turn;
            r.Winner = g.State.Winner;
            r.Won = g.PlayerWon;
            r.TimeUp = r.Turns > d.Rules.MaxTurns;
            r.Eliminated = !g.Alive(g.Player);
            int last = g.SpineTerritory(g.MaxSpine);
            r.FinalSpine = last >= 0 && g.IsDiscovered(last);
            r.FinalSpineByPlayer = last >= 0 && g.DiscoveredBy(last) == g.Player;
            r.ByCapitals = r.Won && g.Held(g.Player) < d.Rules.WinTerritories;
            int best = -1;
            for (int f = 0; f < g.FactionCount; f++)
                if (f != g.Player && g.Alive(f) && (best < 0 || g.Held(f) > g.Held(best))) best = f;
            r.Strongest = best;
            return r;
        }

        // ---- variants --------------------------------------------------------------------------------------------

        static void Apply(CampaignDefs d, string change)
        {
            change = change.Trim();
            if (change.Length == 0) return;
            string op = change.Contains("+=") ? "+=" : change.Contains("*=") ? "*=" : "=";
            int at = change.IndexOf(op, StringComparison.Ordinal);
            string path = change.Substring(0, at).Trim();
            int value = int.Parse(change.Substring(at + op.Length).Trim());
            var parts = path.Split('.');
            var targets = new List<object>();
            string field;
            if (parts[0] == "rules") { targets.Add(d.Rules); field = parts[1]; }
            else
            {
                field = parts[2];
                string id = parts[1];
                if (parts[0] == "temper") foreach (var t in d.Temperaments) { if (id == "*" || t.Id == id) targets.Add(t); }
                else if (parts[0] == "terr") foreach (var t in d.Territories) { if (id == "*" || t.Id == id) targets.Add(t); }
                else if (parts[0] == "terrain") foreach (var t in d.Terrains) { if (id == "*" || t.Id == id) targets.Add(t); }
                else if (parts[0] == "special") foreach (var t in d.Specials) { if (id == "*" || t.Id == id) targets.Add(t); }
                else throw new ArgumentException("unknown variant path " + path);
            }
            if (targets.Count == 0) throw new ArgumentException("variant matches nothing: " + change);
            foreach (var o in targets)
            {
                var f = o.GetType().GetField(field, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
                if (f == null || f.FieldType != typeof(int)) throw new ArgumentException("no int field " + field + " in " + change);
                int v = (int)f.GetValue(o);
                f.SetValue(o, op == "=" ? value : op == "+=" ? v + value : v * value / 100);
            }
        }

        // ---- the table -------------------------------------------------------------------------------------------

        static int Median(List<int> v)
        {
            if (v.Count == 0) return 0;
            var s = new List<int>(v);
            s.Sort();
            return s[s.Count / 2];
        }

        static string Pct(int n, int of) { return of == 0 ? "-" : (n * 100.0 / of).ToString("0") + "% (" + n + "/" + of + ")"; }
        static string X(int percent) { return (percent / 100.0).ToString("0.0"); }

        static void Measure(StringBuilder sb, string name, string spec, int seeds, bool auto)
        {
            var d = CampaignDefs.Parse(File.ReadAllText(CampaignPath));
            foreach (var c in spec.Split(';')) Apply(d, c);
            int nf = d.Factions.Count;
            var runs = new List<Run>();
            for (int f = 0; f < nf; f++)
                for (int seed = 1; seed <= seeds; seed++) runs.Add(Play(d, seed, f, auto));

            int n = runs.Count, won = 0, timeUps = 0, elim = 0, stuckOver3 = 0, maxStuck = 0, lastInWon = 0, lastByPlayerInWon = 0, byCapitals = 0;
            int foodBound = 0, goldBound = 0, attacks = 0, attackWins = 0, defences = 0, defenceWins = 0, forts = 0, buys = 0, trades = 0;
            int foodShort = 0, goldShort = 0, playerTurns = 0, stuckTurns = 0, noTarget = 0;
            var wonBy = new int[nf];
            var aiWins = new int[nf];
            var aiStrongest = new int[nf];
            var turns = new List<int>();
            var wonTurns = new List<int>();
            var lostTurns = new List<int>();
            var gold = new List<int>();
            var food = new List<int>();
            var goldEarly = new List<int>(); var goldMid = new List<int>(); var goldLate = new List<int>();
            var foodEarly = new List<int>(); var foodMid = new List<int>(); var foodLate = new List<int>();
            var peak = new List<int>();
            foreach (var r in runs)
            {
                turns.Add(r.Turns);
                peak.Add(r.PeakHeld);
                if (r.Won) { won++; wonBy[r.Faction]++; wonTurns.Add(r.Turns); if (r.FinalSpine) lastInWon++; if (r.FinalSpineByPlayer) lastByPlayerInWon++; if (r.ByCapitals) byCapitals++; }
                else
                {
                    lostTurns.Add(r.Turns);
                    if (r.Winner >= 0) aiWins[r.Winner]++;
                    if (r.Strongest >= 0) aiStrongest[r.Strongest]++;
                }
                if (r.TimeUp) timeUps++;
                if (r.Eliminated) elim++;
                if (r.MaxStuck > 3) stuckOver3++;
                if (r.MaxStuck > maxStuck) maxStuck = r.MaxStuck;
                if (r.FoodShortTurns > 0) foodBound++;
                if (r.GoldShortTurns > 0) goldBound++;
                attacks += r.Attacks; attackWins += r.AttackWins; defences += r.Defences; defenceWins += r.DefenceWins;
                forts += r.Forts; buys += r.Buys; trades += r.Trades;
                foodShort += r.FoodShortTurns; goldShort += r.GoldShortTurns; playerTurns += r.PlayerTurns; stuckTurns += r.StuckTurns; noTarget += r.NoTargetTurns;
                for (int i = 0; i < r.GoldBank.Count; i++)
                {
                    gold.Add(r.GoldBank[i]); food.Add(r.FoodBank[i]);
                    (i < 8 ? goldEarly : i < 20 ? goldMid : goldLate).Add(r.GoldBank[i]);
                    (i < 8 ? foodEarly : i < 20 ? foodMid : foodLate).Add(r.FoodBank[i]);
                }
            }
            int aiMin = int.MaxValue, aiMax = 0;
            for (int f = 0; f < nf; f++) { if (aiWins[f] < aiMin) aiMin = aiWins[f]; if (aiWins[f] > aiMax) aiMax = aiWins[f]; }

            // One line per variant, for before/after tables (CAMP_BRIEF=1 prints only these).
            var row = new StringBuilder((auto ? "auto " : "script ") + name.PadRight(34) + " | win " + Pct(won, n) + " [");
            for (int f = 0; f < nf; f++) row.Append((f > 0 ? " " : "") + wonBy[f]);
            row.Append("] | turns " + Median(turns) + " (won " + Median(wonTurns) + ") | wiped " + elim + " timeup " + timeUps + " | stuck>3 " + stuckOver3 + " max " + maxStuck + " | AI wins [");
            for (int f = 0; f < nf; f++) row.Append((f > 0 ? " " : "") + aiWins[f]);
            row.Append("] x" + (aiMin == 0 ? "inf" : (aiMax / (double)aiMin).ToString("0.0")) + " | bank gold " + X(Median(gold)) + " food " + X(Median(food))
                + " (early " + X(Median(foodEarly)) + " late " + X(Median(foodLate)) + ") | food-short " + foodBound + " camp, " + (playerTurns == 0 ? "0" : (foodShort * 100.0 / playerTurns).ToString("0.0")) + "% turns | trail "
                + lastInWon + "/" + won);
            Brief.AppendLine(row.ToString());
            if (Environment.GetEnvironmentVariable("CAMP_BRIEF") == "1") return;

            sb.AppendLine("## " + name + (auto ? " [auto-player]" : " [scripted]") + (spec.Length > 0 ? "  (" + spec + ")" : ""));
            sb.AppendLine("  campaigns: " + n + " (" + seeds + " seeds x " + nf + " player factions)");
            var w = new StringBuilder("  player wins: " + Pct(won, n) + "   by faction:");
            for (int f = 0; f < nf; f++) w.Append(" " + d.Factions[f].Id + " " + Pct(wonBy[f], seeds));
            sb.AppendLine(w.ToString());
            sb.AppendLine("  length (turns): median " + Median(turns) + ", won " + Median(wonTurns) + ", lost " + Median(lostTurns)
                + "; time-ups " + timeUps + "; player wiped out " + Pct(elim, n) + "; won by capitals " + byCapitals + "; median peak holdings " + Median(peak));
            sb.AppendLine("  stuck (nothing affordable and no attack over 30%): longest run " + maxStuck + " turns; campaigns with a run over 3: "
                + Pct(stuckOver3, n) + "; stuck turns " + Pct(stuckTurns, playerTurns) + "; turns with no target at all " + Pct(noTarget, playerTurns));
            var a = new StringBuilder("  AI wins (as a rival, of " + (seeds * (nf - 1)) + " each):");
            for (int f = 0; f < nf; f++) a.Append(" " + d.Factions[f].Id + " " + aiWins[f]);
            a.Append("   max/min " + (aiMin == 0 ? "inf" : (aiMax / (double)aiMin).ToString("0.00")) + ";   strongest rival when the player lost:");
            for (int f = 0; f < nf; f++) a.Append(" " + d.Factions[f].Id + " " + aiStrongest[f]);
            sb.AppendLine(a.ToString());
            for (int f = 0; f < nf; f++)
            {
                int wiped = 0, timeUp = 0; var by = new int[nf]; var len = new List<int>();
                foreach (var r in runs)
                {
                    if (r.Faction != f || r.Won) continue;
                    len.Add(r.Turns);
                    if (r.Winner >= 0) by[r.Winner]++; else if (r.Eliminated) wiped++;
                    if (r.TimeUp) timeUp++;
                }
                var l = new StringBuilder("  losses as " + d.Factions[f].Id + ": " + len.Count + " (median turn " + Median(len) + "), wiped out " + wiped + ", at the turn limit " + timeUp + ", beaten by");
                for (int k = 0; k < nf; k++) if (k != f) l.Append(" " + d.Factions[k].Id + " " + by[k]);
                sb.AppendLine(l.ToString());
            }
            sb.AppendLine("  unspent at end of turn, in turns of income (median): gold " + X(Median(gold)) + " (turns 1-8 " + X(Median(goldEarly)) + ", 9-20 " + X(Median(goldMid)) + ", 21+ " + X(Median(goldLate))
                + "); food " + X(Median(food)) + " (turns 1-8 " + X(Median(foodEarly)) + ", 9-20 " + X(Median(foodMid)) + ", 21+ " + X(Median(foodLate)) + ")");
            sb.AppendLine("  binding: food short for a wanted attack in " + Pct(foodBound, n) + " of campaigns (" + Pct(foodShort, playerTurns) + " of turns); gold short for a wanted fort or bonus in "
                + Pct(goldBound, n) + " of campaigns (" + Pct(goldShort, playerTurns) + " of turns)");
            sb.AppendLine("  per campaign: attacks " + (attacks / (double)n).ToString("0.0") + " (won " + Pct(attackWins, attacks) + "), defences " + (defences / (double)n).ToString("0.0")
                + " (held " + Pct(defenceWins, defences) + "), forts " + (forts / (double)n).ToString("0.0") + ", bonuses bought " + (buys / (double)n).ToString("0.0") + ", food trades " + (trades / (double)n).ToString("0.0"));
            sb.AppendLine("  final trail territory discovered in won campaigns: " + Pct(lastInWon, won) + " (by the player " + Pct(lastByPlayerInWon, won) + ")");
            sb.AppendLine();
        }

        [Test, Explicit]
        public void Report()
        {
            int seeds = int.TryParse(Environment.GetEnvironmentVariable("CAMP_SEEDS"), out int s) && s > 0 ? s : 100;
            string policy = Environment.GetEnvironmentVariable("CAMP_POLICY") ?? "simple";
            string variants = Environment.GetEnvironmentVariable("CAMP_VARIANTS") ?? "";
            var sb = new StringBuilder();
            sb.AppendLine("=== Campaign economy report ===");
            var list = new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>("shipped", "") };
            foreach (var v in variants.Split('|'))
            {
                if (v.Trim().Length == 0) continue;
                int c = v.IndexOf(':');
                list.Add(c < 0 ? new KeyValuePair<string, string>(v.Trim(), v.Trim()) : new KeyValuePair<string, string>(v.Substring(0, c).Trim(), v.Substring(c + 1).Trim()));
            }
            foreach (var v in list)
            {
                if (policy != "auto") Measure(sb, v.Key, v.Value, seeds, false);
                if (policy == "auto" || policy == "both") Measure(sb, v.Key, v.Value, seeds, true);
            }
            sb.AppendLine("Rows (player wins and AI wins are listed per faction in campaign.json order; n = " + seeds + " seeds per player faction):");
            sb.Append(Brief);
            Brief.Clear();
            string report = sb.ToString();
            TestContext.Out.WriteLine(report);
            string outPath = Environment.GetEnvironmentVariable("REPORT_OUT");
            if (!string.IsNullOrEmpty(outPath)) File.WriteAllText(outPath, report);
        }
    }
}
