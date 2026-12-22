using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// What a hero is doing now, in two or three words, for the line under its face: "Fighting North", "To the
    /// Bathhouse", "Shopping", "Down 0:12". Read from the state the hero already has; nothing is worked out for it
    /// that the rules do not know.
    /// </summary>
    public static class HeroDoing
    {
        const int TicksPerSecond = 10;

        public static string Words(MatchState s, GameDefs d, HeroState h)
        {
            if (h == null) return "";
            var u = HeroSystem.HeroUnit(s, h);
            if (u == null || h.Mode == HeroMode.Dead)
            {
                int left = (h.RespawnTicks + TicksPerSecond - 1) / TicksPerSecond;
                return "Down " + left / 60 + ":" + (left % 60).ToString("00");
            }
            string well = WellAhead(s, d, h, u);
            if (well != null) return "To the " + well;
            switch (h.Mode)
            {
                case HeroMode.Fight: return At(s, "Fighting", WhereOn(s, u));
                case HeroMode.Retreat: return "Falling back";
                case HeroMode.Defend: return "Guarding town";
                case HeroMode.Recall: return RosterStrip.CanBuy(s, d, h) ? "Going shopping" : "Riding home";
                case HeroMode.Heal: return RosterStrip.CanBuy(s, d, h) ? "Shopping" : "Healing up";
                case HeroMode.Rotate: return "Joining a fight";
                case HeroMode.Group: return TeamCalls(s, h) ? "Grouping up" : Sim.Stream.On(s) ? "Waiting for soldiers" : "Awaiting wave";
                case HeroMode.Jungle: return "Clearing camp";
                default: return At(s, u.TargetEntityId != 0 ? "Pushing" : "Riding", h.Lane);
            }
        }

        static bool TeamCalls(MatchState s, HeroState h) { return Sim.TeamCalls.Running(s, h.Owner, out var call) && call == TeamCallKind.GroupUp; }

        // "Fighting North"; on a map with one lane there is no place to name.
        static string At(MatchState s, string verb, int lane)
        {
            return Lanes.Count(s.Map) == 3 && lane >= 0 ? verb + " " + LaneColours.Name(s.Map, lane) : verb;
        }

        static int WhereOn(MatchState s, Unit u)
        {
            return s.Map == null || s.Map.Lanes == null || s.Map.Lanes.Length == 0 ? -1
                : AgeOfVillages.View.TeamCalls.NearestLane(s.Map, new TilePos(u.Pos.X / 1000, u.Pos.Y / 1000));
        }

        // The ready well a hero is turning aside to: the rules count the ticks it seeks one, and it takes the nearest.
        static string WellAhead(MatchState s, GameDefs d, HeroState h, Unit u)
        {
            var g = WellSystem.Hero(s, h);
            if (g == null || g.SeekTicks <= 0 || d.frontier == null || d.frontier.wells == null || g.SeekTicks >= d.frontier.wells.seekTicks) return null;
            string name = null;
            long best = long.MaxValue;
            foreach (var b in s.Buildings)
            {
                if (b.Owner != h.Owner || b.Hp <= 0) continue;
                var w = WellSystem.Of(s, d, b.Def);
                if (w == null || !WellSystem.Ready(d, b)) continue;
                long dx = b.Origin.X * 1000L - u.Pos.X, dy = b.Origin.Y * 1000L - u.Pos.Y, sq = dx * dx + dy * dy;
                if (sq < best && sq <= (w.seek + 3000L) * (w.seek + 3000L)) { best = sq; name = w.building.name; }
            }
            return name;
        }
    }
}
