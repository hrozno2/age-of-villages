using AgeOfVillages.Sim;
using AgeOfVillages.Sim.Campaign;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// A campaign battle's goal in words while it is fought: the line at the start, what changed since, and how it
    /// ended. The words come from campaign-text.json by territory; the numbers from the match's own mission.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class CampaignGoal
    {
        static MatchState seen;
        static int mine, theirs, troops, loanSeen, noted, notedThen;
        static bool toldTime, lit;

        /// <summary>The goal as the player reads it: what to do, or what to hold when defending.</summary>
        public static string Goal(BattleSetup b)
        {
            if (b == null || b.Mission == null) return "";
            var text = CampaignText.Load();
            string goal = b.PlayerAttacks ? text.Battle(b.TerritoryId).Goal : text.DefendGoal;
            // The difficulty may have stretched or cut the clock, so the number is never in the text.
            return b.Mission.Goal == MissionGoal.Hold ? goal + " Hold for " + Minutes(b.Mission.Limit) + " minutes." : goal;
        }

        static int Minutes(int ticks) { return Mathf.RoundToInt(ticks * MatchRunner.TickSeconds / 60f); }

        /// <summary>A line about a deal with the deal's own numbers in it.</summary>
        public static string Fill(string line, DealDef d)
        {
            return line.Replace("{gold}", d.Gold.ToString()).Replace("{food}", d.Food.ToString()).Replace("{back}", d.Back.ToString()).Replace("{turns}", d.Turns.ToString())
                .Replace("{trades}", d.Trades.ToString()).Replace("{count}", d.Count.ToString()).Replace("{minute}", Minutes(d.At).ToString()).Replace("{every}", Minutes(d.Every).ToString());
        }

        // The bargain's gold: a word a minute before it is taken back, and when it has been. Null for nothing new.
        static string LoanNews(MatchState s, BattleSetup b, int human)
        {
            var m = s.Mission.Spec;
            if (m.LoanAt <= 0 || m.LoanPlayer != human) return null;
            int stage = s.Tick >= m.LoanAt ? 2 : s.Tick >= m.LoanAt - Mathf.RoundToInt(60f / MatchRunner.TickSeconds) ? 1 : 0;
            if (stage == loanSeen) return null;
            loanSeen = stage;
            return CampaignText.Load().Deal(b.TerritoryId, stage == 2 ? "paid" : "soon").Replace("{back}", m.LoanBack.ToString());
        }

        /// <summary>Where the goal stands now ("2 of 4, 11 minutes left"); empty without a mission.</summary>
        public static string Standing(MatchRunner runner)
        {
            var s = runner.Match.State;
            var m = s.Mission.Spec;
            if (m == null) return "";
            string line = "";
            if (m.Goal != MissionGoal.Hall && m.Goal != MissionGoal.Hold)
            {
                int human = runner.HumanPlayer, me = BattleMissions.Progress(s, runner.Match.Defs, human), them = BattleMissions.Progress(s, runner.Match.Defs, 1 - human);
                if (m.Goal == MissionGoal.Points) line = "You " + me * 100 / Mathf.Max(1, m.Count) + "%, they " + them * 100 / Mathf.Max(1, m.Count) + "%";
                else if (m.Goal == MissionGoal.Drive && (m.Side == human ? me : them) >= m.Count) line = m.Side == human ? "Their towers are down. Now reach the edge of their town" : "Your towers are down. Keep them out of your town";
                else line = (m.Side == human || m.Race ? "You " + me : "They " + them) + " of " + m.Count + (m.Race ? ", they " + them : "");
            }
            int left = BattleMissions.TicksLeft(s);
            if (left >= 0) line += (line.Length > 0 ? ". " : "") + Minutes(left) + " minutes left";
            return line;
        }

        /// <summary>The goal and where it stands, in one line for the screen (<see cref="GoalHud"/>); empty in any other match.</summary>
        public static string Line(MatchRunner runner)
        {
            var b = CampaignBattle.Fighting;
            var s = runner.Match.State;
            if (b == null || b.Mission == null || s.Mission.Spec == null || s.Winner != Winner.None) return "";
            string standing = Standing(runner);
            string goal = b.PlayerAttacks ? Goal(b) : "Bring down " + b.Mission.Count + " of their towers, then reach the edge of their town.";
            if (standing.StartsWith("Their towers are down")) return standing + ".";
            return goal + (standing.Length > 0 ? " " + standing + "." : "");
        }

        /// <summary>Something new to tell the player since the last call, or null: the goal itself first, then every step.</summary>
        public static string News(MatchRunner runner)
        {
            var b = CampaignBattle.Fighting;
            if (b == null || runner == null || runner.Match == null) return null;
            var s = runner.Match.State;
            var m = s.Mission.Spec;
            if (m == null || s.Winner != Winner.None) return null;
            var d = runner.Match.Defs;
            int human = runner.HumanPlayer, me = BattleMissions.Progress(s, d, human), them = BattleMissions.Progress(s, d, 1 - human);
            if (seen != s)
            {
                seen = s; mine = me; theirs = them; troops = s.Mission.LastTroopsTick; toldTime = false; loanSeen = 0; noted = s.Tick; notedThen = int.MaxValue; lit = BattleLights.Lit(s, d);
                LoanNews(s, b, human); // a loaded battle is not told again
                return (CampaignBattle.StartedOver ? "This battle was saved under the old rules, so it starts over. " : "") + "Goal: " + Goal(b)
                    + (BattleFrost.On(s) ? " Your buildings are frozen and slow: build a Campfire, under Special in the build bar." : "");
            }
            bool counted = m.Goal == MissionGoal.Towers || m.Goal == MissionGoal.Heroes || m.Goal == MissionGoal.Drive;
            bool moved = counted && ((me != mine && (m.Race || m.Side == human)) || (them != theirs && (m.Race || m.Side != human)));
            mine = me; theirs = them;
            if (moved) return "Goal: " + Standing(runner);
            if (s.Mission.LastTroopsTick != troops)
            {
                troops = s.Mission.LastTroopsTick;
                bool ours = m.Troops[s.Mission.LastTroops].Player == human;
                return ours ? "Help has arrived at your town hall." : "Fresh enemies have arrived at their town hall.";
            }
            string loan = LoanNews(s, b, human);
            if (loan != null) return loan;
            if (lit && !BattleLights.Lit(s, d)) { lit = false; return "The light is broken: their towers no longer shield each other."; }
            int then = 0; // several may come in one tick: how many of the last tick's have been told
            foreach (var n in s.Mission.Twist.Notes)
            {
                if (n.Tick < noted || (n.Tick == noted && then++ < notedThen)) continue;
                if (n.Tick > noted) { noted = n.Tick; notedThen = 0; }
                notedThen++;
                string trail = StreamActions.LaneName(n.Lane);
                bool ours = n.Player == human;
                switch (n.Kind)
                {
                    case BattleTwist.Tunnels: return ours ? null : "They are digging a tunnel behind your front, beside the " + trail + ". Break it!";
                    case BattleTwist.FalseTowers: return ours ? null : "That tower on the " + trail + " was never real.";
                    case BattleTwist.Sleepers: return ours ? "You woke the sleepers on the " + trail + ". They fight for you." : "The enemy woke the sleepers on the " + trail + ".";
                    case BattleTwist.Third: return "Outlaws ride out of their camp on the " + trail + ". They go for both towns.";
                    case BattleTwist.Hunt: return ours ? null : "Ambush! They came out of the forest on the " + trail + ".";
                }
            }
            int left = BattleMissions.TicksLeft(s);
            if (!toldTime && left >= 0 && left <= 1200) { toldTime = true; return "Two minutes left."; }
            return null;
        }

        /// <summary>How a mission ended the match, for the end screen; null when the hall or sundown decided.</summary>
        public static string EndLine(MatchState s, int human)
        {
            var m = s.Mission.Spec;
            if (m == null || s.Mission.End == MissionEnd.None) return null;
            bool won = Sides.Won(s, human);
            if (m.Goal == MissionGoal.Hold) return won ? "You held out." : "They held out, and the day is theirs.";
            if (m.Goal == MissionGoal.Drive) return won ? "You drove them back to their own town, and they have gone home." : "They drove you back to your own town.";
            return won ? "You reached the goal." : "The other side reached the goal first.";
        }
    }
}
