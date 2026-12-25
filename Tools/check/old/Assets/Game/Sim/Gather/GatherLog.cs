using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// The gathering round's lines in the match log (see <see cref="MatchLog"/>), read from the state after each tick:
    /// camp_built / camp_destroyed and depot_built / depot_destroyed, raid (haulers of a side hit this tick), and every
    /// minute a gather line per player with what was handed in so far, loads in and dropped, and haulers at work.
    /// </summary>
    public sealed class GatherLog
    {
        readonly Dictionary<int, bool> known = new Dictionary<int, bool>();
        readonly Dictionary<int, int> owner = new Dictionary<int, int>(), def = new Dictionary<int, int>();
        readonly List<int> gone = new List<int>();
        readonly HashSet<int> present = new HashSet<int>();
        readonly int[] drops = new int[Sides.MaxSeats];
        bool ended;

        public void Step(MatchState s, GameDefs d, int t, Action<MatchLog.Line> emit)
        {
            if (!Gathering.Active(s, d) || ended) return;
            present.Clear();
            foreach (var b in s.Buildings)
            {
                if (!Gathering.IsGatherBuilding(d, b.Def)) continue;
                present.Add(b.Id);
                if (!known.ContainsKey(b.Id)) { known[b.Id] = false; owner[b.Id] = b.Owner; def[b.Id] = b.Def; }
                if (b.Complete && !known[b.Id])
                {
                    known[b.Id] = true;
                    emit(Line(t, Gathering.IsDepot(d, b.Def) ? "depot_built" : "camp_built", d, b.Owner, b.Def, b.Id)
                        .N("point", Gathering.PointOf(s, d, b)));
                }
            }
            gone.Clear();
            foreach (var kv in known) if (!present.Contains(kv.Key)) gone.Add(kv.Key);
            gone.Sort();
            foreach (var id in gone)
            {
                int dd = def[id];
                emit(Line(t, Gathering.IsDepot(d, dd) ? "depot_destroyed" : "camp_destroyed", d, owner[id], dd, id).S("built", known[id] ? "yes" : "no"));
                known.Remove(id); owner.Remove(id); def.Remove(id);
            }

            var g = s.Gather;
            for (int p = 0; p < drops.Length && p < g.Drops.Length; p++)
            {
                if (g.Drops[p] > drops[p]) emit(new MatchLog.Line(t, "raid").N("p", p).N("hit", g.Drops[p] - drops[p]).N("total", g.Drops[p]));
                drops[p] = g.Drops[p];
            }

            if (t % MatchLog.SnapshotTicks != 0 && s.Winner == Winner.None) return;
            ended = s.Winner != Winner.None;
            for (int p = 0; p < s.Players.Length; p++)
            {
                int haulers = 0, down = 0;
                foreach (var h in g.Haulers)
                {
                    if (h.Owner != p) continue;
                    haulers++;
                    if (h.State == HaulerState.Down) down++;
                }
                emit(new MatchLog.Line(t, "gather").N("p", p)
                    .N("food", g.Delivered[p * 3] / 1000).N("wood", g.Delivered[p * 3 + 1] / 1000).N("gold", g.Delivered[p * 3 + 2] / 1000)
                    .N("loads", g.Loads[p]).N("dropped", g.Drops[p]).N("haulers", haulers).N("down", down));
            }
        }

        static MatchLog.Line Line(int t, string kind, GameDefs d, int p, int def, int id)
        {
            return new MatchLog.Line(t, kind).N("p", p).S("def", d.buildings[def].id).N("id", id);
        }
    }
}
