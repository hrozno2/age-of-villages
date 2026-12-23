using System;

namespace AgeOfVillages.Sim
{
    public enum TeamCallKind : byte { GroupUp, BackOff, Thunderbird }

    /// <summary>
    /// A team call from the player (support round): Group up on lane Lane, Back off to the lanes' own towers, or Take
    /// the Thunderbird. Needs an active Telegraph Office,
    /// or a match with open calls (every skirmish), where the office makes the cooldowns shorter instead; each kind has its cooldown and any call starts a shared one.
    /// </summary>
    public sealed class TeamCall : Command
    {
        public TeamCallKind Call;
        public int Lane;
    }

    public enum CallResult : byte { Ok, NotHere, NoTelegraph, Cooldown, BadLane, NoBoss }

    /// <summary>
    /// Team calls. When a call is issued, each living hero of the side decides once whether it answers (by its hp and
    /// stance); an answering hero lets the call steer it, through one branch in HeroAi, whenever its scorer did not
    /// pick something more urgent (retreat, recall, heal, defend). The call runs for its callTicks.
    /// </summary>
    public static class TeamCalls
    {
        public const int Kinds = 3;

        /// <summary>Whether the side may call at all: open calls, or a working Telegraph Office; never in the core game.</summary>
        public static bool Allowed(MatchState s, GameDefs d, int player)
        {
            if (Stream.On(s)) return false; // the core game: the heroes act on their own
            return (s.Support != null && s.Support.OpenCalls) || SupportSystem.Has(s, d, player, SupportSystem.Telegraph);
        }

        /// <summary>Whether the player may make this call now, and if not why.</summary>
        public static CallResult Check(MatchState s, GameDefs d, int player, TeamCallKind kind, int lane)
        {
            var side = SupportSystem.Side(s, player);
            var r = SupportSystem.Rules(d);
            if (side == null || s.Map.Lanes.Length == 0 || (int)kind >= Kinds || r.callTicks == null || r.callTicks.Count < Kinds)
                return CallResult.NotHere;
            if (!Allowed(s, d, player)) return CallResult.NoTelegraph;
            if (side.Shared > 0 || side.Cooldown[(int)kind] > 0) return CallResult.Cooldown;
            if (kind == TeamCallKind.GroupUp && (lane < 0 || lane >= s.Map.Lanes.Length)) return CallResult.BadLane;
            if (kind == TeamCallKind.Thunderbird && BossCamp(s, d) < 0) return CallResult.NoBoss;
            return CallResult.Ok;
        }

        /// <summary>The cooldown, in ticks, this call kind gets with the player's Telegraph Office now.</summary>
        public static int CooldownFor(MatchState s, GameDefs d, int player, TeamCallKind kind)
        {
            var r = SupportSystem.Rules(d);
            int baseTicks = r.callCooldownTicks != null && (int)kind < r.callCooldownTicks.Count ? r.callCooldownTicks[(int)kind] : 0;
            // The per-level list is a cooldown percent, so depth does not scale it (it would lengthen the cooldown).
            int level = SupportSystem.LevelOf(s, d, player, SupportSystem.Telegraph);
            var list = r.telegraphCooldownPercent;
            int pct = level > 0 && list != null && list.Count > 0 ? list[Math.Min(level, list.Count) - 1] : 100;
            if (level == 0 && s.Support.OpenCalls && r.openCallCooldownPercent > 0) pct = r.openCallCooldownPercent;
            return (int)((long)baseTicks * pct / 100);
        }

        internal static void Issue(MatchState s, GameDefs d, int player, TeamCallKind kind, int lane)
        {
            if (Check(s, d, player, kind, lane) != CallResult.Ok) return;
            var r = SupportSystem.Rules(d);
            var side = s.Support.Sides[player];
            side.Call = (int)kind + 1;
            side.CallTicks = r.callTicks[(int)kind];
            side.CallLane = kind == TeamCallKind.GroupUp ? lane : 0;
            side.Cooldown[(int)kind] = CooldownFor(s, d, player, kind);
            side.Shared = r.callSharedTicks;
            int answered = 0, first = Teams.First(s, player);
            for (int slot = 0; slot < s.TeamSize; slot++)
            {
                var h = s.Heroes[first + slot];
                var g = SupportSystem.Of(s, h);
                if (g == null) continue;
                g.Answering = Answers(s, d, h, kind);
                if (g.Answering) answered++;
            }
            side.CallsIssued++;
            side.LastAnswered = answered;
        }

        // Morale stands in for personality: a hero answers Group up and the Thunderbird when healthy enough for its
        // stance; every hero answers Back off except a Bold one that still feels fine.
        static bool Answers(MatchState s, GameDefs d, HeroState h, TeamCallKind kind)
        {
            var hero = HeroSystem.HeroUnit(s, h);
            if (hero == null) return false;
            var r = SupportSystem.Rules(d);
            long pct = (long)hero.Hp * 100 / Math.Max(1, hero.MaxHp);
            if (kind == TeamCallKind.BackOff) return !(h.Stance == HeroStance.Bold && pct >= r.backOffBoldStayPercent);
            var table = r.callAnswerHpPercent;
            int need = table != null && (int)h.Stance < table.Count ? table[(int)h.Stance] : 0;
            return pct >= need;
        }

        /// <summary>Cooldowns run down; a call ends when its time is up (the Thunderbird's also when the boss is gone).</summary>
        internal static void Step(MatchState s, GameDefs d)
        {
            for (int p = 0; p < s.Support.Sides.Length; p++)
            {
                var side = s.Support.Sides[p];
                for (int k = 0; k < side.Cooldown.Length; k++) if (side.Cooldown[k] > 0) side.Cooldown[k]--;
                if (side.Shared > 0) side.Shared--;
                if (side.Call == 0) continue;
                if (side.CallTicks > 0) side.CallTicks--;
                bool over = side.CallTicks == 0
                    || (side.Call == (int)TeamCallKind.Thunderbird + 1 && BossCamp(s, d) < 0);
                if (!over) continue;
                side.Call = 0;
                side.CallTicks = 0;
                int first = Teams.First(s, p);
                for (int slot = 0; slot < s.TeamSize; slot++)
                {
                    var g = SupportSystem.Of(s, s.Heroes[first + slot]);
                    if (g != null) g.Answering = false;
                }
            }
        }

        /// <summary>The call the player's side is running now, or false.</summary>
        public static bool Running(MatchState s, int player, out TeamCallKind kind)
        {
            kind = TeamCallKind.GroupUp;
            var side = SupportSystem.Side(s, player);
            if (side == null || side.Call == 0) return false;
            kind = (TeamCallKind)(side.Call - 1);
            return true;
        }

        /// <summary>
        /// Whether a call steers this hero now, and into which mode and toward which point. Never over the scorer's
        /// Retreat, Recall, Heal or Defend.
        /// </summary>
        public static bool Steer(MatchState s, GameDefs d, HeroState h, Unit hero, HeroMode picked, out HeroMode mode, out Vec2i to)
        {
            mode = picked;
            to = default(Vec2i);
            var g = SupportSystem.Of(s, h);
            if (g == null || !g.Answering || hero == null || !Running(s, h.Owner, out var kind)) return false;
            if (picked == HeroMode.Retreat || picked == HeroMode.Recall || picked == HeroMode.Heal || picked == HeroMode.Defend)
                return false;
            var side = s.Support.Sides[h.Owner];
            switch (kind)
            {
                case TeamCallKind.GroupUp:
                    mode = HeroMode.Group;
                    to = TeamSystem.FightAt(s, h.Owner, side.CallLane);
                    return true;
                case TeamCallKind.BackOff:
                {
                    var front = Lanes.Front(s, d, h.Owner, h.Lane);
                    if (front == null) return false;
                    to = MovementSystem.NearestPoint(d, front, hero.Pos);
                    // QA 2 I1: a hero already backing off walks all the way in to the hold range; one holding there backs
                    // off again only once it has drifted backOffBufferRange beyond it (no flip-flop at the edge).
                    long hold = SupportSystem.Rules(d).backOffHoldRange;
                    if (h.Mode != HeroMode.Retreat) hold += SupportSystem.Rules(d).backOffBufferRange;
                    mode = Geo.DistSq(to, hero.Pos) > hold * hold ? HeroMode.Retreat : HeroMode.Group;
                    return true;
                }
                default:
                {
                    int boss = BossCamp(s, d);
                    if (boss < 0) return false;
                    mode = HeroMode.Jungle;
                    to = Camps.Centre(s, boss);
                    return true;
                }
            }
        }

        /// <summary>QA 2 I1: whether the hero is answering its side's Back off call now.</summary>
        public static bool BackingOff(MatchState s, HeroState h)
        {
            var g = SupportSystem.Of(s, h);
            return g != null && g.Answering && Running(s, h.Owner, out var kind) && kind == TeamCallKind.BackOff;
        }

        /// <summary>The standing Thunderbird camp's index, or -1.</summary>
        public static int BossCamp(MatchState s, GameDefs d)
        {
            var camps = s.Lane != null ? s.Lane.Camps : null;
            if (camps == null || d.lane == null || d.lane.campKinds == null) return -1;
            for (int c = 0; c < camps.Length; c++)
                if (camps[c].Up && camps[c].Kind >= 0 && camps[c].Kind < d.lane.campKinds.Count && d.lane.campKinds[camps[c].Kind].boss) return c;
            return -1;
        }
    }
}
