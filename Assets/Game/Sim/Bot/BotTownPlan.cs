using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Loop-town round: the bot builds toward its town plan. From plan.botFromTicks, at most one building per
    /// plan.botGapTicks and only with the build queue empty and plan.botReserve* left over (and the next hall tier's
    /// price, as the build order keeps), it places the missing building its heroes want most: a sidequest's building
    /// part, a liked building (one point per hero that likes it) or the missing piece of a half-built set. Its site
    /// scoring adds the neighbour pairs (<see cref="PairSiteScore"/>) and its Meeting House boon pick the heroes that
    /// like a boon. Liked creeps reach a hero's lane through the bond asks the bot already answers.
    /// </summary>
    public sealed partial class BotController
    {
        /// <summary>Whether the bot builds toward the town plan (Badlands with the plan only). Default true.</summary>
        public bool FollowsPlan = true;
        int planNextTick;
        [SaveDerived] readonly Dictionary<int, int> planWant = new Dictionary<int, int>();

        const int QuestWeight = 3, SetWeight = 2, PairSiteWeight = 30, BoonLikeWeight = 15;

        /// <summary>The bot's current wish list: building def to how much its heroes want it (0 when off). For tests.</summary>
        public int PlanWant(Match m, int def)
        {
            Wants(m.State, m.Defs);
            return planWant.TryGetValue(def, out int w) ? w : 0;
        }

        // True when it placed a building (the build order waits this think).
        bool PlanBuild(MatchState s, GameDefs d, List<Command> output)
        {
            if (!FollowsPlan || !TownPlan.Active(s, d)) return false;
            var r = d.plan;
            if (s.Tick < r.botFromTicks || s.Tick < planNextTick || s.Builders[player].Queue.Count > 0) return false;
            Wants(s, d);
            int best = -1, bestWant = 0;
            foreach (var kv in planWant)
            {
                if (kv.Value > bestWant || (kv.Value == bestWant && best >= 0 && kv.Key < best)) { best = kv.Key; bestWant = kv.Value; }
            }
            best = PowerFirst(s, d, best); // economy round: a generator before a building that needs power
            if (best < 0 || !MaySite(s, best)) return false;
            var b = d.buildings[best];
            var p = s.Players[player];
            var save = BotGathering.Saving(s, d, player);
            if (p.Wood < (b.costWood + r.botReserveWood + save.Wood) * 1000L || p.Gold < (b.costGold + r.botReserveGold + save.Gold) * 1000L) return false;
            if (!FindSite(s, d, best, out TilePos origin)) { noSiteVersion[best] = s.Occupancy.Version; return false; }
            output.Add(new PlaceBuilding { Player = player, Def = best, Origin = origin });
            planNextTick = s.Tick + r.botGapTicks;
            return true;
        }

        // What the heroes want built: each missing liked building, sidequest building part and missing set piece.
        // Camps, windmills and the Meeting House are left to the bot's own gathering and support code.
        void Wants(MatchState s, GameDefs d)
        {
            planWant.Clear();
            if (!TownPlan.Active(s, d)) return;
            var r = d.plan;
            var owned = new HashSet<int>();
            foreach (var b in s.Buildings) if (b.Owner == player && b.Hp > 0) owned.Add(b.Def);
            for (int slot = 0; slot < s.TeamSize; slot++)
            {
                var h = Teams.At(s, player, slot);
                var e = h == null ? null : TownPlan.Entry(d, h.Def);
                if (e == null) continue;
                if (e.likes != null)
                    foreach (var like in e.likes) Want(d, owned, DefIndex.Building(d, like.id), 1);
                var ph = TownPlan.Of(s, h);
                if (e.quest != null && e.quest.parts != null && ph != null && !ph.Done)
                    foreach (var part in e.quest.parts)
                        if (part.kind == "Building" && part.ids != null && part.ids.Count > 0 && !TownPlan.PartMet(s, d, player, part))
                            Want(d, owned, DefIndex.Building(d, part.ids[0]), QuestWeight);
            }
            if (r.sets != null)
                foreach (var set in r.sets)
                {
                    if (set.ids == null) continue;
                    int have = 0;
                    foreach (var id in set.ids) if (owned.Contains(DefIndex.Building(d, id))) have++;
                    if (have * 2 < set.ids.Count) continue;
                    foreach (var id in set.ids) Want(d, owned, DefIndex.Building(d, id), SetWeight);
                }
        }

        void Want(GameDefs d, HashSet<int> owned, int def, int weight)
        {
            if (def < 0 || owned.Contains(def)) return;
            var b = d.buildings[def];
            if (Gathering.IsCamp(d, def) || b.id == d.mills?.millId || def == SupportSystem.HouseDef(d)) return;
            planWant.TryGetValue(def, out int w);
            planWant[def] = w + weight;
        }

        /// <summary>Site score for the neighbour pairs placing def at origin would make (loop-town).</summary>
        int PairSiteScore(MatchState s, GameDefs d, int def, TilePos origin)
        {
            if (!TownPlan.Active(s, d) || d.plan.pairs == null) return 0;
            int score = 0;
            for (int k = 0; k < d.plan.pairs.Count; k++)
                if (TownPlan.WouldPair(s, d, player, k, def, origin)) score += PairSiteWeight;
            return score;
        }

        /// <summary>Boon pick weight: the bot's heroes that like this boon (loop-town).</summary>
        int BoonLikeScore(MatchState s, GameDefs d, string boonId)
        {
            if (!TownPlan.Active(s, d)) return 0;
            int n = 0;
            for (int slot = 0; slot < s.TeamSize; slot++)
            {
                var h = Teams.At(s, player, slot);
                var e = h == null ? null : TownPlan.Entry(d, h.Def);
                if (e == null || e.likes == null) continue;
                foreach (var like in e.likes) if (like.id == boonId) n++;
            }
            return n * BoonLikeWeight;
        }
    }
}
