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
                case HeroMode.Fight: return At(s, "Fighting", WhereOn(s, u.Pos));
                case HeroMode.Retreat: return "Falling back";
                case HeroMode.Defend: return "Guarding town";
                case HeroMode.Recall: return RosterStrip.CanBuy(s, d, h) ? "Going shopping" : "Riding home";
                case HeroMode.Heal: return RosterStrip.CanBuy(s, d, h) ? "Shopping" : "Healing up";
                case HeroMode.Rotate: return "Joining a fight";
                case HeroMode.Group: return Sim.Stream.On(s) ? Grouped(HeroNow.Of(s, d, h)) : "Awaiting wave";
                case HeroMode.Jungle: return "Clearing camp";
                default: return At(s, u.TargetEntityId != 0 ? "Pushing" : "Riding", h.Lane);
            }
        }

        // A hero on its way with others, or held up outside a tower: only the last of these stands still.
        static string Grouped(HeroTask task)
        {
            switch (task)
            {
                case HeroTask.WaitsForSoldiers: return "Waiting for soldiers";
                case HeroTask.WithSoldiers: return "Joining soldiers";
                case HeroTask.WithFriend: return "Joining a friend";
                case HeroTask.Guards: return "Guarding town";
                default: return "Riding out";
            }
        }

        const string Guards = "Guarding your town: it is under attack.";

        /// <summary>
        /// The core game's hero card: the same in one sentence, with the rules' own reason for it. "Resting at home: health
        /// fills up fast there.", "Waiting for soldiers on the North trail: the tower is too strong alone."
        /// </summary>
        public static string Line(MatchState s, GameDefs d, HeroState h)
        {
            var u = HeroSystem.HeroUnit(s, h);
            var t = TeamSystem.Of(s, h);
            if (u == null || t == null || h.Mode == HeroMode.Dead)
            {
                string back = (h.RespawnTicks + TicksPerSecond - 1) / TicksPerSecond + " s";
                return StreamPlaces.InJail(s, h) ? "In the enemy's Jail: out in " + back + ", or when friends get there." : "Down: back in " + back + ".";
            }
            string well = WellAhead(s, d, h, u);
            if (well != null) return "Stopping at the " + well + ".";
            bool attacked = HeroAi.UnderSiege(s, d, h.Owner, out _);
            string here = Trail(s, WhereOn(s, u.Pos));
            switch (h.Mode)
            {
                case HeroMode.Recall:
                case HeroMode.Retreat:
                case HeroMode.Heal:
                    bool hurt = u.Hp * 100L < (long)d.rules.heroReadyPercent * u.MaxHp, dry = StreamStats.Dry(s, d, h, u);
                    if (!hurt && !dry && ShopSystem.WantsTrip(s, d, h)) return "Going home for a new item.";
                    if (!hurt && !dry && attacked) return Guards;
                    string needs = !dry ? "health" : hurt ? "health and mana" : "mana";
                    return h.Mode != HeroMode.Heal ? "Going home for " + needs + "."
                        : "Resting at home: " + needs + (hurt && dry ? " fill" : " fills") + " up fast there.";
                case HeroMode.Defend: return Guards;
                case HeroMode.Fight: return InTown(s, d, h.Owner, u.Pos) ? "Fighting in your town." : "Fighting on " + here + ".";
                case HeroMode.Rotate: return "Going to help on " + Trail(s, WhereOn(s, t.WalkTo)) + ".";
                case HeroMode.Jungle: return "Hunting monsters near " + here + ".";
                case HeroMode.Group:
                    if (attacked && t.FollowId == 0 && InTown(s, d, h.Owner, t.WalkTo)) return Guards;
                    if (t.BlockedBy != 0)
                    {
                        var soldier = WaveForecast.FindUnit(s, t.FollowId);
                        if (soldier != null && (soldier.IsHero || soldier.Hp <= 0)) soldier = null;
                        var to = soldier != null ? soldier.Pos : t.WalkTo;
                        bool near = Geo.DistSq(u.Pos, to) <= 9L * Geo.Tile * Geo.Tile;
                        if (near) return (soldier != null ? "With the soldiers on " : "Waiting for soldiers on ") + here + ": the tower is too strong alone.";
                        if (soldier != null) return "On the way to the soldiers on " + Trail(s, WhereOn(s, to)) + ".";
                    }
                    foreach (var o in s.Heroes) if (t.FollowId != 0 && o.UnitId == t.FollowId) return "Riding with the " + HudArt.ShortName(d.heroes[o.Def].name) + ": no trail needs help now.";
                    break;
            }
            if (StreamPlaces.Carries(s, h.Index) >= 0 && StreamPlaces.Steer(s, d, h, u, out _)) return "Taking a relic home to your Monastery.";
            int siege = HeroAi.SiegeLane(s, d, h.Owner); // late in a match all go for the same trail
            return InTown(s, d, h.Owner, u.Pos) ? "Heading out to " + Trail(s, siege >= 0 ? siege : h.Lane) + "." : "On " + here + ", heading for the enemy.";
        }

        static string Trail(MatchState s, int lane) { return Lanes.Count(s.Map) == 3 && lane >= 0 ? "the " + LaneColours.Trail(s.Map, lane) : "the trail"; }

        static bool InTown(MatchState s, GameDefs d, int owner, Vec2i p)
        {
            long r = (long)d.team.pressureTownTiles * Geo.Tile;
            return Geo.DistSq(p, Defence.HallCentre(s, d, owner)) <= r * r;
        }

        // "Fighting North"; on a map with one lane there is no place to name.
        static string At(MatchState s, string verb, int lane)
        {
            return Lanes.Count(s.Map) == 3 && lane >= 0 ? verb + " " + LaneColours.Name(s.Map, lane) : verb;
        }

        static int WhereOn(MatchState s, Vec2i p)
        {
            int best = -1;
            long bestD = long.MaxValue;
            for (int l = 0; s.Map != null && s.Map.Lanes != null && l < s.Map.Lanes.Length; l++)
                foreach (var w in s.Map.Lanes[l].Waypoints)
                {
                    long dx = w.X - p.X / 1000, dy = w.Y - p.Y / 1000, dd = dx * dx + dy * dy;
                    if (dd < bestD) { bestD = dd; best = l; }
                }
            return best;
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
