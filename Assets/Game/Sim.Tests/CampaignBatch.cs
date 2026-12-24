using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using AgeOfVillages.Sim.Campaign;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>
    /// Every battle of the campaign played to its end with the computer in the player's chair, one line a battle. In
    /// the cloud, each machine its share: Tools/cloud-rules.sh BRANCH --filter "FullyQualifiedName~CampaignBatch"
    /// --parts 16 --set "CAMPAIGN_SEEDS=4 CAMPAIGN_REPORT=out/battles.txt". CAMPAIGN_ONLY=t05,t19 plays only those,
    /// CAMPAIGN_LEVELS=easy only that difficulty, CAMPAIGN_DEFEND=1 the attacks on the player's own land instead,
    /// CAMPAIGN_SEAT=1 puts the player in the far corner. To size a goal: CAMPAIGN_OPEN=1 plays on past goal and limit
    /// to the fall of a hall, and the line ends with the minutes at which each side made each step of the goal.
    /// </summary>
    public class CampaignBatch
    {
        const int LongestTicks = 36000;

        static string Env(string name, string fallback) { var v = Environment.GetEnvironmentVariable(name); return string.IsNullOrEmpty(v) ? fallback : v; }

        internal static CampaignDefs Defs() { return CampaignDefs.Parse(File.ReadAllText("Assets/Game/Data/Resources/campaign.json")); }

        /// <summary>The territory's battle as a campaign comes to it, with what the player has gathered by then: the map is played by the book until the player may march there. As a new campaign has it when none of them does.</summary>
        internal static BattleSetup Reached(string id, string difficulty, int seed)
        {
            var d = Defs();
            int t = d.Territory(id);
            for (int n = 0; n < 12; n++)
            {
                var g = CampaignGame.New(d, seed * 12 + n, d.Factions[(seed + n) % 4].Id, difficulty); // no two seeds share a campaign
                while (!g.Over && g.State.Turn < 150)
                {
                    if (g.State.Phase == CampaignPhase.PlayerTurn && g.Targets(g.Player).Contains(t) && g.Attack(t) == ActionResult.Ok) return g.State.Pending;
                    CampaignAutoPlayer.PlayTurn(g);
                }
            }
            var fresh = CampaignGame.New(d, seed, d.Factions[seed % 4].Id, difficulty);
            if (fresh.State.Owner[t] == fresh.Player) fresh.State.Owner[t] = (fresh.Player + 1) % 4;
            return fresh.MakeBattle(fresh.Player, t, 1000 * seed + t, -1, -1);
        }

        // A rival's march on the player's land there: the nations' own regions by a neighbour, the unknown lands by the Elder Pact.
        static BattleSetup Attacked(string id, string difficulty, int seed)
        {
            var d = Defs();
            int t = d.Territory(id);
            var g = CampaignGame.New(d, seed, d.Factions[seed % 4].Id, difficulty);
            g.State.Owner[t] = g.Player;
            return g.MakeBattle(d.Battle(t).Tier >= 4 ? g.Elder : (g.Player + 1) % 4, t, 2000 * seed + t, -1, -1);
        }

        /// <summary>The match as the game starts it: the final battle with its five towns (the view's FinalBattle), any other from its setup.</summary>
        internal static MatchSession Session(BattleSetup b, int seat = 0)
        {
            var defs = TestWorld.LoadDefs();
            if (!b.Final) return b.ToSession(defs, seat);
            var plan = SiegeTowns.Plan(defs, b.PlayerFaction, b.PlayerBonus.ToMatch(), b.Joined, b.JoinedSworn, b.EnemyFaction, b.EnemyBonus.ToMatch());
            plan.Races[BlackSpire.City] = "hag";
            return new MatchSession(MapLayout.BlackSpire, b.Seed, defs.siege.teamSize, 0, defs, null, plan.Bonuses,
                botLevel: string.IsNullOrEmpty(defs.siege.cityBotLevel) ? null : defs.siege.cityBotLevel, races: plan.Races, weather: defs.siege.weather, houseRules: Stream.Id, mission: b.MatchMission(0));
        }

        static string Pair(int mine, int theirs) { return mine + ":" + theirs; }

        // One battle to its end, as a line: battle, difficulty, seed, goal, limit, map, minutes, who won, what ended it, and how both sides stood.
        static string Play(BattleSetup b, string difficulty, int seed, out BattleResult result)
        {
            result = new BattleResult();
            string head = b.TerritoryId + "\t" + (b.PlayerAttacks ? "" : "defend ") + difficulty + "\t" + seed + "\t" + b.Mission.Goal + "\t" + (b.Mission.Limit / 600f).ToString("0.0") + "\t" + b.Layout + "\t";
            MatchSession s = null;
            var goal = b.Mission.Goal;
            int count = b.Mission.Count, me = b.Final ? 0 : int.Parse(Env("CAMPAIGN_SEAT", "0"));
            if (Env("CAMPAIGN_OPEN", "0") == "1") { b.Mission.Count = int.MaxValue; b.Mission.Limit = goal == MissionGoal.Hold ? LongestTicks : 0; }
            try
            {
                s = Session(b, me);
                s.BotPlaysHuman = true;
                var st = s.Match.State;
                var d = s.Match.Defs;
                int foe = Sides.Rival(st, me);
                int Done(int p) { return BattleMissions.Progress(st, d, p); }
                var steps = new[] { new List<string>(), new List<string>() }; // per side: the minute of every step (500 for a stock, else 1)
                while (st.Winner == Winner.None && st.Tick < LongestTicks)
                {
                    s.Step();
                    for (int p = 0; p < 2; p++) while (steps[p].Count < Done(p == 0 ? me : foe) / (goal == MissionGoal.Stock ? 500 : 1)) steps[p].Add((st.Tick / 600f).ToString("0.0"));
                }
                string end = st.Winner == Winner.None ? "nobody" : st.Mission.End != MissionEnd.None ? st.Mission.End.ToString() : st.Lane != null && st.Lane.Sundown ? "sundown" : "hall";
                int Towers(int p) { return st.Buildings.FindAll(x => x.Owner == p && x.Hp > 0 && d.buildings[x.Def].laneTier % 3 > 0).Count; }
                int Hall(int p) { var h = st.Buildings.Find(x => x.Owner == p && d.buildings[x.Def].id == Placement.TownHallId); return h == null ? 0 : (int)(100L * h.Hp / TownTech.MaxHp(st, d, h)); }
                int Deaths(int p) { int n = 0; foreach (var h in st.Heroes) if (h.Owner == p) n += KillCredit.Deaths(st, h); return n; }
                result = BattleResult.From(st.Winner, me, b.PlayerAttacks);
                return head + (st.Tick / 600f).ToString("0.0") + "\t" + (result.PlayerWon ? "won" : "lost") + "\t" + end
                    + "\tprogress " + Pair(Done(me), Done(foe)) + " of " + count
                    + "\ttowers " + Pair(Towers(me), Towers(foe)) + "\thall " + Pair(Hall(me), Hall(foe)) + "\theroes lost " + Pair(Deaths(me), Deaths(foe))
                    + "\tsoldiers " + Pair(st.HouseRules.BoardSent[me], st.HouseRules.BoardSent[foe])
                    + "\tgold " + Pair(b.PlayerBonus.StartGold, b.EnemyBonus.StartGold) + "\tfirst " + Pair(b.PlayerBonus.WavePercent, b.EnemyBonus.WavePercent)
                    + "\tfree " + Pair(b.PlayerBonus.FreeBuildings.Count, b.EnemyBonus.FreeBuildings.Count) + "\t" + b.PlayerFaction + " against " + b.EnemyFaction + " " + b.EnemyRace + " " + b.BotLevel
                    + "\tsteps " + string.Join(",", steps[0]) + ":" + string.Join(",", steps[1]);
            }
            catch (Exception e)
            {
                return head + (s == null ? "0" : (s.Match.State.Tick / 600f).ToString("0.0")) + "\tlost\tCRASH\t" + e.GetType().Name + " " + e.Message + " " + string.Join(" / ", (e.StackTrace ?? "").Split('\n'), 0, Math.Min(4, (e.StackTrace ?? "").Split('\n').Length)).Replace("\t", " ");
            }
        }

        [Test, Explicit("long: half an hour on sixteen machines")] public void EveryBattleToItsEnd()
        {
            bool attack = Env("CAMPAIGN_DEFEND", "0") != "1";
            var only = Env("CAMPAIGN_ONLY", "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            Share(new List<string>(Array.ConvertAll(Defs().Territories.ToArray(), t => t.Id)).FindAll(id => (only.Length == 0 || Array.IndexOf(only, id) >= 0) && (attack || id != "t32")),
                "easy,normal,hard", (id, level, seed) => Report(Play(attack ? Reached(id, level, seed) : Attacked(id, level, seed), level, seed, out _)));
        }

        /// <summary>Whole campaigns, every battle fought to its end from the save: a line a battle, then how it ended. CAMPAIGN_SEEDS=1 --parts 4 is one for each nation.</summary>
        [Test, Explicit("long: an hour on four machines")] public void WholeCampaignsFought()
        {
            Share(new List<string> { "dominion", "saints", "compact", "kin" }, "easy", (who, level, seed) =>
            {
                var g = CampaignGame.New(Defs(), seed, who, level);
                int won = 0, lost = 0;
                while (!g.Over && g.State.Turn < 100)
                {
                    CampaignAutoPlayer.PlayTurn(g, waiting =>
                    {
                        string line = Play(CampaignGame.Load(Defs(), g.Save()).State.Pending, level, seed, out var result);
                        if (result.PlayerWon) won++; else lost++;
                        Report(who + " turn " + g.State.Turn + "\t" + line);
                        return result;
                    });
                    g = CampaignGame.Load(Defs(), g.Save());
                }
                Report(who + " " + level + " " + seed + "\tEND " + g.Ending + " on turn " + g.State.Turn + ", " + won + " battles won and " + lost + " lost, " + g.Held(g.Player) + " regions, " + g.Treasures(g.Player) + " relics");
            });
        }

        // This machine's share of every name on every difficulty with every seed, four at a time.
        static void Share(List<string> names, string levels, Action<string, string, int> play)
        {
            int seeds = int.Parse(Env("CAMPAIGN_SEEDS", "4")), from = int.Parse(Env("CAMPAIGN_FROM", "1")), part = int.Parse(Env("PART", "0")), parts = int.Parse(Env("PARTS", "1")), k = 0;
            var jobs = new List<Action>();
            foreach (var name in names)
                foreach (var level in Env("CAMPAIGN_LEVELS", levels).Split(','))
                    for (int seed = from; seed < from + seeds; seed++)
                    {
                        int n = seed;
                        if (k++ % parts == part) jobs.Add(() => play(name, level, n));
                    }
            Parallel.ForEach(jobs, new ParallelOptions { MaxDegreeOfParallelism = int.Parse(Env("CAMPAIGN_THREADS", "4")) }, job => job());
        }

        // At once: a machine that runs out of time still reports what it played.
        static void Report(string line)
        {
            TestContext.Out.WriteLine(line);
            string file = Env("CAMPAIGN_REPORT", null);
            if (file != null) lock (typeof(CampaignBatch)) File.AppendAllText(file, line + "\n");
        }
    }
}
