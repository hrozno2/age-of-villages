using System;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Loop-town lines of the match log: "like_on"/"like_off" when a hero's liked building comes or goes,
    /// "quest_done" when a sidequest is done, "set_on"/"set_off" and "pair_on"/"pair_off" for the team bonuses.
    /// Compares the town plan's state with what it last saw.
    /// </summary>
    public sealed class PlanLog
    {
        bool[][] likes, sets, pairs;
        bool[] done;

        public void Step(MatchState s, GameDefs d, int t, Action<MatchLog.Line> emit)
        {
            if (!TownPlan.Active(s, d)) return;
            var st = s.Plan;
            if (done == null)
            {
                // The first look takes the state as it is, so a loaded match does not log it all again.
                done = new bool[st.Heroes.Length];
                likes = new bool[st.Heroes.Length][];
                for (int i = 0; i < st.Heroes.Length; i++) { done[i] = st.Heroes[i].Done; likes[i] = (bool[])st.Heroes[i].Likes.Clone(); }
                sets = new bool[st.Sides.Length][];
                pairs = new bool[st.Sides.Length][];
                for (int p = 0; p < st.Sides.Length; p++) { sets[p] = (bool[])st.Sides[p].Sets.Clone(); pairs[p] = (bool[])st.Sides[p].Pairs.Clone(); }
                return;
            }
            for (int i = 0; i < st.Heroes.Length && i < s.Heroes.Length; i++)
            {
                var ph = st.Heroes[i];
                var h = s.Heroes[i];
                string hero = d.heroes[h.Def].id;
                if (ph.Likes.Length != likes[i].Length) likes[i] = new bool[ph.Likes.Length];
                var e = TownPlan.Entry(d, h.Def);
                for (int k = 0; k < ph.Likes.Length; k++)
                {
                    if (ph.Likes[k] == likes[i][k]) continue;
                    likes[i][k] = ph.Likes[k];
                    emit(new MatchLog.Line(t, ph.Likes[k] ? "like_on" : "like_off").N("p", h.Owner).S("hero", hero).S("like", e.likes[k].id));
                }
                if (ph.Done && !done[i])
                {
                    done[i] = true;
                    emit(new MatchLog.Line(t, "quest_done").N("p", h.Owner).S("hero", hero).S("quest", e == null || e.quest == null ? "" : e.quest.name));
                }
            }
            for (int p = 0; p < st.Sides.Length; p++)
            {
                var side = st.Sides[p];
                for (int k = 0; k < side.Sets.Length; k++)
                {
                    if (side.Sets[k] == sets[p][k]) continue;
                    sets[p][k] = side.Sets[k];
                    emit(new MatchLog.Line(t, side.Sets[k] ? "set_on" : "set_off").N("p", p).S("set", d.plan.sets[k].id));
                }
                for (int k = 0; k < side.Pairs.Length; k++)
                {
                    if (side.Pairs[k] == pairs[p][k]) continue;
                    pairs[p][k] = side.Pairs[k];
                    emit(new MatchLog.Line(t, side.Pairs[k] ? "pair_on" : "pair_off").N("p", p).S("pair", d.plan.pairs[k].id));
                }
            }
        }
    }
}
