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
    /// CAMPAIGN_LEVELS=easy only that difficulty, CAMPAIGN_DEFEND=1 the attacks on the player's own land instead.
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
                var g = CampaignGame.New(d, seed + n, d.Factions[(seed + n) % 4].Id, difficulty);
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
        internal static MatchSession Session(BattleSetup b)
        {
            var defs = TestWorld.LoadDefs();
            if (!b.Final) return b.ToSession(defs);
            var plan = SiegeTowns.Plan(defs, b.PlayerFaction, b.PlayerBonus.ToMatch(), b.Joined, b.JoinedSworn, b.EnemyFaction, b.EnemyBonus.ToMatch());
            plan.Races[BlackSpire.City] = "hag";
            return new MatchSession(MapLayout.BlackSpire, b.Seed, defs.siege.teamSize, 0, defs, null, plan.Bonuses,
                botLevel: string.IsNullOrEmpty(defs.siege.cityBotLevel) ? null : defs.siege.cityBotLevel, races: plan.Races, weather: defs.siege.weather, houseRules: Stream.Id, mission: b.MatchMission(0));
        }

        static string Pair(int mine, int theirs) { return mine + ":" + theirs; }

        // One battle to its end, as a line: battle, difficulty, seed, goal, limit, map, minutes, who won, what ended it, and how both sides stood.
        static string Play(string id, string difficulty, int seed, bool attack)
        {
            var b = attack ? Reached(id, difficulty, seed) : Attacked(id, difficulty, seed);
            string head = id + "\t" + (attack ? "" : "defend ") + difficulty + "\t" + seed + "\t" + b.Mission.Goal + "\t" + (b.Mission.Limit / 600f).ToString("0.0") + "\t" + b.Layout + "\t";
            MatchSession s = null;
            try
            {
                s = Session(b);
                s.BotPlaysHuman = true;
                var st = s.Match.State;
                while (st.Winner == Winner.None && st.Tick < LongestTicks) s.Step();
                var d = s.Match.Defs;
                int foe = Sides.Rival(st, 0);
                string end = st.Winner == Winner.None ? "nobody" : st.Mission.End != MissionEnd.None ? st.Mission.End.ToString() : st.Lane != null && st.Lane.Sundown ? "sundown" : "hall";
                int Towers(int p) { return st.Buildings.FindAll(x => x.Owner == p && x.Hp > 0 && d.buildings[x.Def].laneTier % 3 > 0).Count; }
                int Hall(int p) { var h = st.Buildings.Find(x => x.Owner == p && d.buildings[x.Def].id == Placement.TownHallId); return h == null ? 0 : (int)(100L * h.Hp / TownTech.MaxHp(st, d, h)); }
                int Deaths(int p) { int n = 0; foreach (var h in st.Heroes) if (h.Owner == p) n += KillCredit.Deaths(st, h); return n; }
                return head + (st.Tick / 600f).ToString("0.0") + "\t" + (BattleResult.From(st.Winner, 0, b.PlayerAttacks).PlayerWon ? "won" : "lost") + "\t" + end
                    + "\tprogress " + Pair(BattleMissions.Progress(st, d, 0), BattleMissions.Progress(st, d, foe)) + " of " + b.Mission.Count
                    + "\ttowers " + Pair(Towers(0), Towers(foe)) + "\thall " + Pair(Hall(0), Hall(foe)) + "\theroes lost " + Pair(Deaths(0), Deaths(foe))
                    + "\tsoldiers " + Pair(st.HouseRules.BoardSent[0], st.HouseRules.BoardSent[foe])
                    + "\tgold " + Pair(b.PlayerBonus.StartGold, b.EnemyBonus.StartGold) + "\tfirst " + Pair(b.PlayerBonus.WavePercent, b.EnemyBonus.WavePercent)
                    + "\tfree " + Pair(b.PlayerBonus.FreeBuildings.Count, b.EnemyBonus.FreeBuildings.Count) + "\t" + b.PlayerFaction + " against " + b.EnemyFaction + " " + b.EnemyRace + " " + b.BotLevel;
            }
            catch (Exception e)
            {
                return head + (s == null ? "0" : (s.Match.State.Tick / 600f).ToString("0.0")) + "\tlost\tCRASH\t" + e.GetType().Name + " " + e.Message + " " + string.Join(" / ", (e.StackTrace ?? "").Split('\n'), 0, Math.Min(4, (e.StackTrace ?? "").Split('\n').Length)).Replace("\t", " ");
            }
        }

        [Test, Explicit("long: half an hour on sixteen machines")] public void EveryBattleToItsEnd()
        {
            int seeds = int.Parse(Env("CAMPAIGN_SEEDS", "4")), from = int.Parse(Env("CAMPAIGN_FROM", "1")), part = int.Parse(Env("PART", "0")), parts = int.Parse(Env("PARTS", "1"));
            bool attack = Env("CAMPAIGN_DEFEND", "0") != "1";
            var only = Env("CAMPAIGN_ONLY", "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            var jobs = new List<Func<string>>();
            int k = 0;
            foreach (var t in Defs().Territories)
                foreach (var level in Env("CAMPAIGN_LEVELS", "easy,normal,hard").Split(','))
                    for (int seed = from; seed < from + seeds; seed++)
                    {
                        if ((only.Length > 0 && Array.IndexOf(only, t.Id) < 0) || (!attack && t.Id == "t32")) continue;
                        if (k++ % parts != part) continue;
                        string id = t.Id, dif = level;
                        int n = seed;
                        jobs.Add(() => Play(id, dif, n, attack));
                    }
            string report = Env("CAMPAIGN_REPORT", null);
            Parallel.ForEach(jobs, new ParallelOptions { MaxDegreeOfParallelism = int.Parse(Env("CAMPAIGN_THREADS", "4")) }, job =>
            {
                string line = job();
                TestContext.Out.WriteLine(line);
                if (report != null) lock (jobs) File.AppendAllText(report, line + "\n"); // at once: a machine that runs out of time still reports these
            });
        }
    }
}
