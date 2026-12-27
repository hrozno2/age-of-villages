using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// What a living hero is doing and where it heads, decided once a tick by HeroSystem after regeneration. Modes, in
    /// this order: Retreat (hp below the stance's heroRetreatPercent, or already retreating and below
    /// heroReadyPercent); Defend (focus Guard, or a living enemy unit in the own build zone while the hero stands in
    /// it); Fight (combat gave it a target last tick); otherwise Lane. A dead hero is left alone: its mode stays Dead
    /// until it respawns. MovementSystem walks the hero toward its Goal and CombatSystem picks its targets by mode,
    /// stance and focus.
    /// </summary>
    public static class HeroAi
    {
        public static void Decide(MatchState s, GameDefs d, HeroState h)
        {
            var hero = HeroSystem.HeroUnit(s, h);
            if (hero == null) return;
            // Stream B: on maps with lanes one scorer picks the mode; the old layouts keep the rules above unchanged.
            var t = TeamSystem.Of(s, h);
            if (s.Map.Lanes.Length > 0 && t != null && HasScores(d))
            {
                DecideOnLanes(s, d, h, hero, t);
                return;
            }
            h.Mode = ModeOf(s, d, h, hero);
            h.Goal = GoalFor(s, d, h);
        }

        /// <summary>
        /// The target id the hero heads for (see <see cref="Targets"/>): home while retreating, defending or on focus
        /// Guard; for Push and Hunt the enemy town; for Take points the point its town does not own nearest its hall
        /// centre (ties to the lowest id), else the enemy town.
        /// </summary>
        public static int GoalFor(MatchState s, GameDefs d, HeroState h)
        {
            if (h.Mode == HeroMode.Retreat || h.Mode == HeroMode.Defend || h.Focus == HeroFocus.Guard
                || h.Mode == HeroMode.Recall || h.Mode == HeroMode.Heal) return Targets.Home(s);
            if (h.Mode == HeroMode.Rotate || h.Mode == HeroMode.Group || h.Mode == HeroMode.Jungle)
            {
                var t = TeamSystem.Of(s, h);
                if (t != null) return HeroRoute.FallbackGoal(s, d, h.Owner, t.WalkTo);
            }
            if (h.Focus == HeroFocus.Points)
            {
                int point = NearestOpenPoint(s, d, h.Owner);
                if (point >= 0) return point;
            }
            return Targets.EnemyTown(s);
        }

        /// <summary>
        /// The indexes into s.Buildings of the standing, complete enemy towers (watchtowers and lane towers) that have
        /// none of the player's own creeps (heroes do not count) within towerRange of their footprint: the towers a
        /// Steady or Careful hero does not fight under. A list reused by every call, in building order.
        /// </summary>
        internal static List<int> UnguardedTowers(MatchState s, GameDefs d, int player)
        {
            if (s.HeroAvoid == null) s.HeroAvoid = new List<int>();
            var into = s.HeroAvoid;
            into.Clear();
            if (LaneSystem.DeathMarch(s, d)) return into; // the towers are chained up
            // On maps with lanes, team.diveHeroes heroes together count as guarding a tower (they dive it as a group).
            // In the core game only once they push as one (stream.lateTicks).
            int dive = s.Map.Lanes.Length > 0 && d.team != null && (!Stream.On(s) || s.Tick >= d.houseRules.stream.lateTicks || BattleTwists.HeroTrail(s) >= 0) ? d.team.diveHeroes : 0; // no soldiers there to hide behind
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                var def = d.buildings[b.Def];
                if (!Sides.Hostile(s, b.Owner, player) || def.towerDamage <= 0 || !b.Complete || b.Hp <= 0) continue;
                bool covered = false;
                long range = TowerRange(s, d, b);
                for (int k = 0; k < s.Units.Count && !covered; k++)
                {
                    var c = s.Units[k];
                    covered = !Sides.Hostile(s, c.Owner, player) && !c.IsHero && c.Hp > 0 && InRange(d, b, c.Pos, range);
                }
                if (!covered && dive > 0) covered = HeroesNear(s, d, player, b) >= dive;
                if (!covered) into.Add(i);
            }
            return into;
        }

        // The player's living heroes at or above team.diveHpPercent hp within the tower's range plus team.diveReach.
        static int HeroesNear(MatchState s, GameDefs d, int player, Building tower)
        {
            long reach = TowerRange(s, d, tower) + d.team.diveReach;
            int n = 0;
            for (int k = 0; k < s.Units.Count; k++)
            {
                var c = s.Units[k];
                if (Sides.Hostile(s, c.Owner, player) || !c.IsHero || c.Hp <= 0) continue;
                if ((long)c.Hp * 100 < (long)d.team.diveHpPercent * c.MaxHp) continue;
                if (Geo.DistSq(MovementSystem.NearestPoint(d, tower, c.Pos), c.Pos) <= reach * reach) n++;
            }
            return n;
        }

        /// <summary>Whether the point is within towerRange of one of the listed towers' footprints.</summary>
        internal static bool UnderTower(MatchState s, GameDefs d, List<int> towers, Vec2i p)
        {
            for (int i = 0; i < towers.Count; i++)
                if (InTowerRange(s, d, s.Buildings[towers[i]], p)) return true;
            return false;
        }

        /// <summary>How near a tower heroes think is dangerous: in the core game as far as it shoots, before that its def's range.</summary>
        internal static long TowerRange(MatchState s, GameDefs d, Building tower) { return Stream.On(s) ? CombatSystem.TowerReach(s, d, tower) : d.buildings[tower.Def].towerRange; }

        static bool InTowerRange(MatchState s, GameDefs d, Building tower, Vec2i p) { return InRange(d, tower, p, TowerRange(s, d, tower)); }

        static bool InRange(GameDefs d, Building tower, Vec2i p, long range)
        {
            return Geo.DistSq(MovementSystem.NearestPoint(d, tower, p), p) <= range * range;
        }

        static HeroMode ModeOf(MatchState s, GameDefs d, HeroState h, Unit hero)
        {
            long hp = (long)hero.Hp * 100;
            if (hp < (long)RuckusSystem.RetreatPercent(s, d, h, RetreatPercent(d, h.Stance)) * hero.MaxHp // peoples round: a roaring town's hero fights on
                || (h.Mode == HeroMode.Retreat && hp < (long)d.rules.heroReadyPercent * hero.MaxHp))
                return HeroMode.Retreat;
            if (h.Focus == HeroFocus.Guard) return HeroMode.Defend;
            if (Defence.InZone(s, d, h.Owner, hero.Pos) && Defence.EnemyInZone(s, d, h.Owner, out _)) return HeroMode.Defend;
            return hero.TargetEntityId != 0 ? HeroMode.Fight : HeroMode.Lane;
        }

        // heroRetreatPercent[stance] (Bold, Steady, Careful); 0, never retreating, when the rules leave it out.
        static int RetreatPercent(GameDefs d, HeroStance stance)
        {
            var table = d.rules.heroRetreatPercent;
            int i = (int)stance;
            return table != null && i < table.Count ? table[i] : 0;
        }

        // Index of the capture point the player does not own nearest the centre of its hall, or -1 when it owns all.
        static int NearestOpenPoint(MatchState s, GameDefs d, int player)
        {
            var hall = Defence.HallCentre(s, d, player);
            int best = -1;
            long bestDist = 0;
            for (int i = 0; i < s.Points.Length; i++)
            {
                var p = s.Points[i];
                if (!Sides.Hostile(s, p.Owner, player)) continue;
                long dist = Geo.DistSq(hall, Geo.TileCenter(p.Pos));
                if (best >= 0 && (dist > bestDist || (dist == bestDist && p.Id > s.Points[best].Id))) continue;
                best = i; bestDist = dist;
            }
            return best;
        }
    
        // ---- Stream B: the scorer, used on maps with lanes ----

        struct Plan
        {
            public bool Walk;
            public Vec2i To;
            public int Follow;
            /// <summary>The lane a roamer takes with this plan; -1 to keep its lane.</summary>
            public int Lane;
        }

        static readonly HeroMode[] Options =
        {
            HeroMode.Recall, HeroMode.Retreat, HeroMode.Heal, HeroMode.Defend, HeroMode.Fight,
            HeroMode.Rotate, HeroMode.Group, HeroMode.Jungle, HeroMode.Lane,
        };

        static bool HasScores(GameDefs d)
        {
            return d.team != null && d.team.optionScores != null && d.team.optionScores.Count > (int)HeroMode.Group;
        }

        /// <summary>The option's score for this hero now; 0 when its condition fails.</summary>
        internal static int Score(MatchState s, GameDefs d, HeroState h, Unit hero, HeroMode option)
        {
            var t = TeamSystem.Of(s, h);
            if (t == null || hero == null || !HasScores(d)) return 0;
            int score = Evaluate(s, d, h, hero, t, option, out _);
            return score < 0 ? 0 : score;
        }

        static void DecideOnLanes(MatchState s, GameDefs d, HeroState h, Unit hero, TeamHero t)
        {
            UpdateBlocked(s, d, h, hero, t);
            UpdateWait(s, d, h, hero, t);
            var best = HeroMode.Lane;
            int bestScore = -1;
            var plan = default(Plan);
            foreach (var option in Options)
            {
                int score = Evaluate(s, d, h, hero, t, option, out var p);
                if (score > bestScore) { best = option; bestScore = score; plan = p; }
            }
            // On Badlands a hero stays team.modeDwellTicks in a calm mode before it turns to another calm mode; it keeps
            // the mode's plan while that holds, else last tick's walk. Urgent modes (and Group on a block) switch at once.
            if (s.Map.Layout == MapLayout.Badlands && best != h.Mode && Calm(best) && Calm(h.Mode)
                && !(best == HeroMode.Group && t.BlockedBy != 0) && t.ModeTicks < d.team.modeDwellTicks)
            {
                if (Evaluate(s, d, h, hero, t, h.Mode, out var keep) < 0)
                    keep = new Plan { Walk = t.HasWalk, To = t.WalkTo, Follow = t.FollowId, Lane = -1 };
                best = h.Mode;
                plan = keep;
            }
            // Hero-first: a town under attack pulls the side's heroes home together (a player's own focus opts out).
            bool ordered = false;
            if (s.Map.Layout == MapLayout.Badlands && h.Focus == HeroFocus.Push && !(ordered = Defend(s, d, h, hero, t, ref best, ref plan)))
                Finish(s, d, h, hero, t, ref best, ref plan);
            // Support round: a team call the hero answers steers it, unless the scorer picked something more urgent.
            if (TeamCalls.Steer(s, d, h, hero, best, out var called, out var callTo)) { ordered = true; best = called; plan = new Plan { Walk = true, To = callTo, Lane = -1 }; }
            // Balance3: an enemy supply wagon on the road near a hero that is not pulling back is worth a detour.
            if (s.Map.Layout == MapLayout.Badlands && Calm(best) && WagonNear(s, d, h, hero, out var cartAt)) plan = new Plan { Walk = true, To = cartAt, Lane = -1 };
            if (WellSystem.Steer(s, d, h, hero, best, ordered, out var wellAt)) plan = new Plan { Walk = true, To = wellAt, Lane = -1 }; // a ready well it needs
            if (SheriffsHand.Steer(s, h, best, out var rideMode, out var rideTo)) { best = rideMode; plan = new Plan { Walk = true, To = rideTo, Lane = -1 }; } // the Sheriff's Hand: a bugle
            if (best != h.Mode) t.ModeTicks = 0; else if (t.ModeTicks < 10000) t.ModeTicks++;
            if (best == HeroMode.Recall && t.RecallTicks <= 0)
            {
                t.RecallTicks = d.team.recallChannelTicks;
                ShopSystem.NoteRecall(s, h, !Withdrawing(s, d, h, hero));
            }
            t.HasWalk = plan.Walk;
            t.WalkTo = plan.Walk ? plan.To : default(Vec2i);
            t.FollowId = plan.Follow;
            if (Stream.On(s) && t.Roams && plan.Lane >= 0 && plan.Lane != h.Lane) { t.BlockedBy = 0; t.BlockedWait = 0; } // the old trail's tower is none of its business now
            if (t.Roams && plan.Lane >= 0) { h.Lane = plan.Lane; hero.Lane = plan.Lane; }
            h.Mode = best;
            h.Goal = GoalFor(s, d, h);
        }

        // The enemy's wagon within the hero's seek range (wider for a raider hero), with the hero healthy enough.
        static bool WagonNear(MatchState s, GameDefs d, HeroState h, Unit hero, out Vec2i at)
        {
            at = default(Vec2i);
            var r = d.shopLoop != null ? d.shopLoop.wagon : null;
            if (r == null || (r.seekRange <= 0 && r.raidSeekRange <= 0)) return false;
            if ((long)hero.Hp * 100 < (long)r.seekHpPercent * hero.MaxHp) return false;
            long range = Gathering.Raider(s, hero) ? Math.Max(r.seekRange, r.raidSeekRange) : r.seekRange;
            var cart = SupplyWagons.EnemyCartNear(s, h.Owner, hero.Pos, WeatherSystem.Sees(s, range));
            if (cart == null) return false;
            at = cart.Pos;
            return true;
        }

        static bool Calm(HeroMode m)
        {
            return m == HeroMode.Lane || m == HeroMode.Rotate || m == HeroMode.Group || m == HeroMode.Jungle;
        }

        // -1 when the option's condition fails, else its score and plan.
        static int Evaluate(MatchState s, GameDefs d, HeroState h, Unit hero, TeamHero t, HeroMode option, out Plan plan)
        {
            var team = d.team;
            plan = new Plan { Lane = -1 };
            int score = (int)option < team.optionScores.Count ? team.optionScores[(int)option] : -1;
            switch (option)
            {
                case HeroMode.Recall:
                    if (t.RecallTicks > 0) return score;
                    return (Withdrawing(s, d, h, hero) || ShopSystem.WantsTrip(s, d, h)) && Safe(s, d, h, hero, t)
                        && !Defence.InZone(s, d, h.Owner, hero.Pos) ? score : -1;
                case HeroMode.Retreat:
                    return Withdrawing(s, d, h, hero) && !HeroRoute.OnPlaza(s, d, h.Owner, hero.Pos) ? score : -1;
                case HeroMode.Heal:
                    return Withdrawing(s, d, h, hero) && HeroRoute.OnPlaza(s, d, h.Owner, hero.Pos) ? score : -1;
                case HeroMode.Defend:
                {
                    if (h.Focus == HeroFocus.Guard) return score;
                    if (!Defence.EnemyInZone(s, d, h.Owner, out _)) return -1;
                    if (Defence.InZone(s, d, h.Owner, hero.Pos)) return score;
                    if (s.Map.Layout == MapLayout.Badlands && team.defendNearest > 0 && GuardsIntruder(s, d, h, hero)) return score;
                    long reach = (long)team.defendReachTiles * Geo.Tile;
                    return Lanes.Count(s.Map) > 1 && Geo.DistSq(hero.Pos, Defence.HallCentre(s, d, h.Owner)) <= reach * reach ? score : -1;
                }
                case HeroMode.Fight:
                    // A neutral monster is the jungle's business, not a fight.
                    return hero.TargetEntityId != 0 && Camps.NeutralById(s, hero.TargetEntityId) == null ? score : -1;
                case HeroMode.Jungle:
                {
                    if (team.optionScores.Count <= (int)HeroMode.Jungle) return -1;
                    int camp = Camps.JungleCamp(s, d, h, hero, t);
                    if (camp < 0) return -1;
                    // Hero-first: a side clearly behind does not send its roamer off to farm camps alone.
                    if (!Camps.IsBoss(s, d, camp) && s.Map.Layout == MapLayout.Badlands && Behind(s, d, h.Owner)) return -1;
                    plan.Walk = true;
                    plan.To = Camps.Centre(s, camp);
                    return Camps.IsBoss(s, d, camp) ? d.lane.bossScore : score;
                }
                case HeroMode.Rotate:
                {
                    int lane = RotateLane(s, d, h, hero, t, out int need);
                    if (lane < 0) return -1;
                    plan.Walk = true;
                    plan.To = TeamSystem.FightAt(s, h.Owner, lane);
                    if (t.Roams) plan.Lane = lane;
                    long sum = score + (long)team.rotateNeedScore * need;
                    return sum > team.rotateScoreCap ? team.rotateScoreCap : (int)sum;
                }
                case HeroMode.Group:
                {
                    if (h.Stance != HeroStance.Bold && t.BlockedBy != 0)
                    {
                        plan.Walk = true;
                        plan.To = WaitPoint(s, d, h, hero, t.BlockedBy, out plan.Follow);
                        if (plan.Follow == 0 && GaveUp(s, d, t)) plan.To = GiveUpPoint(s, d, h, hero, out plan.Follow);
                        return score;
                    }
                    if (!t.Roams || RotateLane(s, d, h, hero, t, out _) >= 0) return -1;
                    var mate = NearestMate(s, h, hero, out var mateState);
                    if (mate == null) return -1;
                    plan.Walk = true;
                    plan.To = mate.Pos;
                    plan.Follow = mate.Id;
                    plan.Lane = mateState.Lane;
                    return score;
                }
                default: // Lane
                {
                    int lane = h.Lane;
                    if (t.Roams && NearestMate(s, h, hero, out _) == null)
                        plan.Lane = lane = Lanes.Nth(s, h.Owner, s.Map.Lanes.Length > 1 ? 1 : 0);
                    // With the Thunderbird's buff the whole side pushes one lane together.
                    if (Camps.Buffed(s, h.Owner)) { int push = Camps.PushLane(s, d, h.Owner); if (push >= 0) lane = push; }
                    else lane = WalkLane(s, d, h, lane);
                    plan.Walk = true;
                    plan.To = WalkTarget(s, d, h, hero, lane);
                    // Balance3: ahead of its lane's creeps, a hero waits for the wave coming up behind it and then
                    // pushes with it (see Formations) instead of walking on alone.
                    if (s.Map.Layout == MapLayout.Badlands && h.Focus == HeroFocus.Push && !Camps.Buffed(s, h.Owner) && WaitsForWave(s, d, h, hero, lane))
                        plan.To = hero.Pos;
                    // Hero-first: a side clearly behind holds its lanes at its own front structure unless heroes go in together.
                    if (s.Map.Layout == MapLayout.Badlands && h.Focus == HeroFocus.Push && !Camps.Buffed(s, h.Owner) && Behind(s, d, h.Owner)
                        && MatesNear(s, h, hero, d.team.dangerRange) + 1 < d.team.pressureRallyHeroes)
                    {
                        var own = Lanes.Front(s, d, h.Owner, lane);
                        if (own != null) plan.To = MovementSystem.NearestPoint(d, own, hero.Pos);
                    }
                    return score;
                }
            }
        }

        // Balance3: none of the side's creeps of the lane is within plan.leash of the hero, and the nearest of them that
        // is further from the lane's next enemy structure than the hero is within plan.waitReach: the wave is coming.
        static bool WaitsForWave(MatchState s, GameDefs d, HeroState h, Unit hero, int lane)
        {
            var r = d.plan;
            if (r == null || r.waitReach <= 0 || !TownPlan.Active(s, d) || lane != h.Lane) return false;
            var goal = Lanes.NextEnemyStructure(s, d, h.Owner, lane);
            if (goal == null || Defence.InZone(s, d, h.Owner, hero.Pos)) return false;
            var gp = Geo.TileCenter(goal.Origin);
            long heroToGoal = Geo.DistSq(hero.Pos, gp), leashSq = (long)r.leash * r.leash, best = long.MaxValue;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var c = s.Units[i];
                if (c.IsHero || c.Owner != h.Owner || c.Lane != lane || c.Hp <= 0) continue;
                long dist = Geo.DistSq(c.Pos, hero.Pos);
                if (dist <= leashSq) return false;
                if (Geo.DistSq(c.Pos, gp) > heroToGoal && dist < best) best = dist;
            }
            return best <= (long)r.waitReach * r.waitReach;
        }

        // Withdrawing: below the stance's retreat percent, or already on the way back (Retreat, Recall, Heal) and
        // not yet at heroReadyPercent.
        static bool Withdrawing(MatchState s, GameDefs d, HeroState h, Unit hero)
        {
            long hp = (long)hero.Hp * 100;
            // Morale: the hero's personality and mood move its retreat threshold a little (0 off Badlands).
            if (hp < (long)RuckusSystem.RetreatPercent(s, d, h, RetreatPercent(d, h.Stance) + MoraleSystem.RetreatShift(s, d, h)) * hero.MaxHp) return true; // peoples round: a roaring town's hero fights on
            bool back = h.Mode == HeroMode.Retreat || h.Mode == HeroMode.Recall || h.Mode == HeroMode.Heal;
            if (back && hp < (long)d.rules.heroReadyPercent * hero.MaxHp) return true;
            if (StreamStats.Dry(s, d, h, hero)) return true; // the core game: out of mana
            // Hero-first: outmatched by the enemy heroes around it, a hero pulls out sooner (no stance overrides this).
            return s.Map.Layout == MapLayout.Badlands && d.team.outmatchRetreatPercent > 0
                && hp < (long)d.team.outmatchRetreatPercent * hero.MaxHp && Outmatched(s, d, h, hero);
        }

        /// <summary>
        /// Hero-first (Badlands): whether the enemy heroes within team.dangerRange of this hero outweigh its own side's
        /// heroes there (itself included) by team.dangerPercent; each living hero weighs hp x (dangerLevelWeight + level).
        /// </summary>
        public static bool Outmatched(MatchState s, GameDefs d, HeroState h, Unit hero)
        {
            var team = d.team;
            if (team == null || team.dangerRange <= 0 || hero == null) return false;
            long r = team.dangerRange, rSq = r * r, mine = 0, theirs = 0;
            foreach (var other in s.Heroes)
            {
                var u = HeroSystem.HeroUnit(s, other);
                if (u == null || u.Hp <= 0 || Geo.DistSq(u.Pos, hero.Pos) > rSq) continue;
                long w = (long)u.Hp * (team.dangerLevelWeight + other.Level);
                if (!Sides.Hostile(s, other.Owner, h.Owner)) mine += w; else theirs += w;
            }
            return theirs * 100 > mine * team.dangerPercent;
        }

        // Safe to channel a recall: quiet for recallQuietTicks, no living enemy unit within recallSafeRange, and out
        // of range of every standing enemy tower.
        static bool Safe(MatchState s, GameDefs d, HeroState h, Unit hero, TeamHero t)
        {
            if (t.QuietTicks < d.team.recallQuietTicks) return false;
            long r = d.team.recallSafeRange, rSq = r * r;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var e = s.Units[i];
                if (Sides.Hostile(s, e.Owner, h.Owner) && e.Owner != Camps.Neutral && e.Hp > 0 && Geo.DistSq(e.Pos, hero.Pos) <= rSq) return false;
            }
            for (int i = 0; i < s.Buildings.Count && !LaneSystem.DeathMarch(s, d); i++)
            {
                var b = s.Buildings[i];
                if (!Sides.Hostile(s, b.Owner, h.Owner) || b.Hp <= 0 || !b.Complete || d.buildings[b.Def].towerDamage <= 0) continue;
                if (InTowerRange(s, d, b, hero.Pos)) return false;
            }
            return true;
        }

        // The lane the hero should rotate to (highest need, then lowest index), or -1. A roamer takes any lane at
        // rotateMinNeedRoamer; a laner only another lane at rotateMinNeedLaner while its own needs nothing.
        static int RotateLane(MatchState s, GameDefs d, HeroState h, Unit hero, TeamHero t, out int need)
        {
            need = 0;
            int lanes = s.Map.Lanes.Length;
            if (Lanes.Count(s.Map) <= 1 || BattleTwists.HeroTrail(s) >= 0) return -1;
            var team = d.team;
            int own = TeamSystem.LaneNeed(s, h.Owner, h.Lane);
            int eager = MoraleSystem.RotateNeedShift(s, d, h);
            // Hero-first: a temperament lowers the need a hero waits for, never to an empty lane (need 0).
            int floor = s.Map.Layout == MapLayout.Badlands ? team.rotateNeedFloor : 0;
            int minRoamer = Math.Max(floor, team.rotateMinNeedRoamer + eager), minLaner = Math.Max(floor, team.rotateMinNeedLaner + eager);
            long range = team.rotateRange, rangeSq = range * range;
            List<int> unguarded = null;
            int best = -1;
            for (int lane = 0; lane < lanes; lane++)
            {
                int n = TeamSystem.LaneNeed(s, h.Owner, lane);
                // On Badlands the hero does not cancel the need it came to answer: its own -3 is added back.
                if (s.Map.Layout == MapLayout.Badlands && Covers(s, d, h.Owner, lane, hero.Pos)) n += 3;
                if (t.Roams ? n < minRoamer : lane == h.Lane || n < minLaner || own > 0) continue;
                if (best >= 0 && n <= need) continue;
                var at = TeamSystem.FightAt(s, h.Owner, lane);
                if (Geo.DistSq(at, hero.Pos) > rangeSq) continue;
                if (h.Stance != HeroStance.Bold)
                {
                    if (unguarded == null) unguarded = UnguardedTowers(s, d, h.Owner);
                    if (UnderTower(s, d, unguarded, at)) continue;
                }
                best = lane; need = n;
            }
            return best;
        }

        // Whether LanePressure counts a hero of the owner at p on this lane (within threatRange of the lane's front).
        static bool Covers(MatchState s, GameDefs d, int owner, int lane, Vec2i p)
        {
            var front = Lanes.Front(s, d, owner, lane);
            long r = d.team.threatRange;
            return front != null && Geo.DistSq(MovementSystem.NearestPoint(d, front, p), p) <= r * r;
        }

        // Where the lane walk heads: on Hunt the nearest enemy hero within huntSeekRange (not under an unguarded
        // tower unless Bold), else the lane's next point toward the next enemy structure.
        static Vec2i WalkTarget(MatchState s, GameDefs d, HeroState h, Unit hero, int lane)
        {
            if (h.Focus == HeroFocus.Hunt)
            {
                long r = d.team.huntSeekRange, bestDist = r * r;
                Unit best = null;
                List<int> unguarded = h.Stance != HeroStance.Bold ? UnguardedTowers(s, d, h.Owner) : null;
                for (int i = 0; i < s.Units.Count; i++)
                {
                    var e = s.Units[i];
                    if (!e.IsHero || !Sides.Hostile(s, e.Owner, h.Owner) || e.Hp <= 0) continue;
                    long dist = Geo.DistSq(e.Pos, hero.Pos);
                    if (dist > bestDist || (best != null && dist == bestDist && e.Id > best.Id)) continue;
                    if (unguarded != null && UnderTower(s, d, unguarded, e.Pos)) continue;
                    best = e; bestDist = dist;
                }
                if (best != null) return best.Pos;
            }
            return HeroRoute.LanePoint(s, d, h.Owner, lane, hero.Pos, Lanes.NextEnemyStructure(s, d, h.Owner, lane));
        }

        // Blocked: the point towerLookAhead toward the lane walk's next point lies under an unguarded enemy tower. The
        // tower is kept (BlockedBy) until it is guarded, falls, or the hero turns Bold, so the hero keeps walking back to
        // meet its wave instead of stepping in and out of the tower's range.
        static void UpdateBlocked(MatchState s, GameDefs d, HeroState h, Unit hero, TeamHero t)
        {
            if (h.Stance == HeroStance.Bold) { t.BlockedBy = 0; return; }
            var unguarded = UnguardedTowers(s, d, h.Owner);
            if (t.BlockedBy != 0)
            {
                for (int i = 0; i < unguarded.Count; i++)
                    if (s.Buildings[unguarded[i]].Id == t.BlockedBy) return;
                t.BlockedBy = 0;
            }
            var to = WalkTarget(s, d, h, hero, WalkLane(s, d, h, h.Lane));
            unguarded = UnguardedTowers(s, d, h.Owner);
            long dx = to.X - hero.Pos.X, dy = to.Y - hero.Pos.Y;
            long dist = HeroRoute.Isqrt(dx * dx + dy * dy);
            if (dist == 0) return;
            long ahead = d.team.towerLookAhead;
            var look = new Vec2i(hero.Pos.X + (int)(dx * ahead / dist), hero.Pos.Y + (int)(dy * ahead / dist));
            for (int i = 0; i < unguarded.Count; i++)
            {
                var b = s.Buildings[unguarded[i]];
                if (InTowerRange(s, d, b, look)) { t.BlockedBy = b.Id; return; }
            }
        }

        // Soak round two (Badlands): a blocked hero holding at the tower with no creep of its lane to follow counts the
        // ticks; at team.blockedWaitTicks it gives the tower up for now. With creeps of its lane alive somewhere it walks
        // back to meet them (GiveUpPoint); with none there but some on another lane, it takes that lane; with none at
        // all it goes home. Following a creep up to the tower again ends the wait.
        static void UpdateWait(MatchState s, GameDefs d, HeroState h, Unit hero, TeamHero t)
        {
            int limit = d.team.blockedWaitTicks;
            if (s.Map.Layout != MapLayout.Badlands || limit <= 0 || t.BlockedBy == 0 || h.Stance == HeroStance.Bold) { t.BlockedWait = 0; return; }
            WaitPoint(s, d, h, hero, t.BlockedBy, out int follow);
            if (follow != 0) { t.BlockedWait = 0; return; }
            if (t.BlockedWait >= limit || !NearTower(s, d, hero, t.BlockedBy) || ++t.BlockedWait < limit) return;
            int lane = WalkLane(s, d, h, h.Lane);
            if (BattleTwists.HeroTrail(s) >= 0 || CreepsOn(s, h.Owner, lane) > 0) return;
            int best = -1, most = 0;
            for (int l = 0; l < s.Map.Lanes.Length; l++)
            {
                if (l == lane) continue;
                int n = CreepsOn(s, h.Owner, l);
                if (n > most) { best = l; most = n; }
            }
            if (best < 0) return;
            h.Lane = best;
            hero.Lane = best;
            t.BlockedBy = 0;
            t.BlockedWait = 0;
        }

        // Within the distance WaitPoint holds at (the tower's range plus twice towerLookAhead) of the tower.
        static bool NearTower(MatchState s, GameDefs d, Unit hero, int towerId)
        {
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Id != towerId) continue;
                long wait = TowerRange(s, d, b) + 2L * d.team.towerLookAhead;
                return Geo.DistSq(MovementSystem.NearestPoint(d, b, hero.Pos), hero.Pos) <= wait * wait;
            }
            return false;
        }

        static bool GaveUp(MatchState s, GameDefs d, TeamHero t)
        {
            return s.Map.Layout == MapLayout.Badlands && d.team.blockedWaitTicks > 0 && t.BlockedWait >= d.team.blockedWaitTicks;
        }

        static int CreepsOn(MatchState s, int owner, int lane)
        {
            int n = 0;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var c = s.Units[i];
                if (c.Owner == owner && !c.IsHero && c.Hp > 0 && c.Lane == lane) n++;
            }
            return n;
        }

        // Where a hero that gave its tower up goes: to the creep of its lane nearest it (ties lowest id), following it;
        // with none, to its own front structure on the lane; with none of those, home.
        static Vec2i GiveUpPoint(MatchState s, GameDefs d, HeroState h, Unit hero, out int follow)
        {
            follow = 0;
            int lane = WalkLane(s, d, h, h.Lane);
            Unit best = null;
            long bestDist = 0;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var c = s.Units[i];
                if (c.Owner != h.Owner || c.IsHero || c.Hp <= 0 || c.Lane != lane) continue;
                long dist = Geo.DistSq(c.Pos, hero.Pos);
                if (best != null && (dist > bestDist || (dist == bestDist && c.Id > best.Id))) continue;
                best = c; bestDist = dist;
            }
            if (best != null) { follow = best.Id; return best.Pos; }
            // No creep of the lane anywhere (none on another lane either, or UpdateWait would have moved it there): home,
            // to heal and shop, rather than standing at a front tower for as long as the lanes stay empty.
            return Defence.HallCentre(s, d, h.Owner);
        }

        // Integration pass: where a blocked hero waits. It follows its lane's creep nearest the tower when that creep is
        // ahead of it (nearer the tower); otherwise it walks up the lane to just outside the tower's range and holds
        // there for the wave to come up, stepping straight back out of the range when it finds itself inside.
        static Vec2i WaitPoint(MatchState s, GameDefs d, HeroState h, Unit hero, int towerId, out int follow)
        {
            follow = 0;
            Building tower = null;
            for (int i = 0; i < s.Buildings.Count; i++) if (s.Buildings[i].Id == towerId) { tower = s.Buildings[i]; break; }
            if (tower == null) return hero.Pos;
            var escort = EscortFor(s, d, h, towerId);
            long heroDist = Geo.DistSq(MovementSystem.NearestPoint(d, tower, hero.Pos), hero.Pos);
            if (escort != null && Geo.DistSq(MovementSystem.NearestPoint(d, tower, escort.Pos), escort.Pos) <= heroDist)
            {
                follow = escort.Id;
                return escort.Pos;
            }
            long range = TowerRange(s, d, tower), wait = range + 2L * d.team.towerLookAhead;
            if (heroDist > wait * wait) return WalkTarget(s, d, h, hero, WalkLane(s, d, h, h.Lane)); // far back (a recall, a respawn): walk up
            if (heroDist > range * range) return hero.Pos;
            // Inside the range: step straight back out to the waiting distance.
            var near = MovementSystem.NearestPoint(d, tower, hero.Pos);
            long dx = hero.Pos.X - near.X, dy = hero.Pos.Y - near.Y, len = HeroRoute.Isqrt(dx * dx + dy * dy);
            if (len == 0) return Defence.HallCentre(s, d, h.Owner);
            long back = range + d.team.towerLookAhead;
            return new Vec2i(near.X + (int)(dx * back / len), near.Y + (int)(dy * back / len));
        }

        // The own living creep of the hero's lane nearest the blocking tower (ties lowest id), or null.
        static Unit EscortFor(MatchState s, GameDefs d, HeroState h, int towerId)
        {
            Building tower = null;
            for (int i = 0; i < s.Buildings.Count; i++) if (s.Buildings[i].Id == towerId) { tower = s.Buildings[i]; break; }
            if (tower == null) return null;
            Unit best = null;
            long bestDist = 0;
            int lane = WalkLane(s, d, h, h.Lane);
            for (int i = 0; i < s.Units.Count; i++)
            {
                var c = s.Units[i];
                if (c.Owner != h.Owner || c.IsHero || c.Hp <= 0 || c.Lane != lane) continue;
                long dist = Geo.DistSq(MovementSystem.NearestPoint(d, tower, c.Pos), c.Pos);
                if (best != null && (dist > bestDist || (dist == bestDist && c.Id > best.Id))) continue;
                best = c; bestDist = dist;
            }
            return best;
        }

        /// <summary>
        /// Balance 2 (Badlands): the lane the side's heroes siege together, or -1. From team.siegeStartTicks, the lane
        /// where at least team.siegeTowersDown of the enemy's towers have fallen, the most fallen first, then the
        /// weakest next structure, then the lowest lane. Derived from the buildings, so nothing to save.
        /// </summary>
        public static int SiegeLane(MatchState s, GameDefs d, int owner)
        {
            var team = d.team;
            bool core = Stream.On(s) && !SeatSystem.Active(s); // the core game: by its own phases, on every map
            if ((!core && s.Map.Layout != MapLayout.Badlands) || team == null || team.siegeTowersDown <= 0) return -1;
            var phases = d.houseRules == null ? null : d.houseRules.stream;
            if (s.Tick < (core ? phases.groupTicks : team.siegeStartTicks)) return -1;
            int needed = core && s.Tick >= phases.lateTicks ? 0 : team.siegeTowersDown;
            int best = -1, bestDown = 0, bestHp = 0;
            for (int lane = 0; lane < s.Map.Lanes.Length; lane++)
            {
                var b = Lanes.NextEnemyStructure(s, d, owner, lane);
                if (b == null || (BattleTwists.HeroTrail(s) >= 0 && lane != BattleTwists.HeroTrail(s))) continue;
                int down = d.buildings[b.Def].laneTier - 1;
                if (down < needed) continue;
                if (best >= 0 && (down < bestDown || (down == bestDown && b.Hp >= bestHp))) continue;
                best = lane; bestDown = down; bestHp = b.Hp;
            }
            return best;
        }

        // The lane the hero's lane walk follows: the siege lane while there is one, else its own.
        static int WalkLane(MatchState s, GameDefs d, HeroState h, int lane)
        {
            if (BattleTwists.HeroTrail(s) >= 0) return BattleTwists.HeroTrail(s);
            int muster = Siege.MusterLane(s, d, h.Owner); // the final battle: the allies ride together
            if (muster >= 0) return muster;
            int siege = SiegeLane(s, d, h.Owner);
            return siege >= 0 ? siege : lane;
        }

        // Hero-first (Badlands): whether the hero is one of team.defendNearest living heroes of its side nearest the
        // intruder (heroes already defending first, then by distance, ties to the lower slot); what the bot used to set
        // as focus Guard. Derived from the units and modes, so nothing to save.
        static bool GuardsIntruder(MatchState s, GameDefs d, HeroState h, Unit hero)
        {
            if (!Defence.EnemyInZone(s, d, h.Owner, out var at)) return false;
            bool mine = h.Mode == HeroMode.Defend;
            long dist = Geo.DistSq(hero.Pos, at);
            int ahead = 0, first = Teams.First(s, h.Owner);
            for (int slot = 0; slot < s.TeamSize; slot++)
            {
                var m = s.Heroes[first + slot];
                if (m == h) continue;
                var mu = HeroSystem.HeroUnit(s, m);
                if (mu == null || mu.Hp <= 0) continue;
                bool theirs = m.Mode == HeroMode.Defend;
                long md = Geo.DistSq(mu.Pos, at);
                if (theirs != mine ? theirs : (md < dist || (md == dist && m.Slot < h.Slot))) ahead++;
            }
            return ahead < d.team.defendNearest;
        }

        // ---- Hero-first: pressure (a town under attack, a side clearly behind) ----

        /// <summary>
        /// Whether the player's town is under attack, and where (the attacker nearest the hall, ties lowest id): enemy
        /// units within team.pressureTownTiles of the hall centre weigh team.pressureHeroWeight a hero and 1 a creep,
        /// and an enemy hitting the hall or an inner (tier 2) lane tower counts as the whole team.pressureTownWeight;
        /// under attack from that weight. Derived from the units, so nothing to save. Off when the weight is 0.
        /// </summary>
        public static bool UnderSiege(MatchState s, GameDefs d, int player, out Vec2i at)
        {
            at = default(Vec2i);
            var team = d.team;
            if (team == null || team.pressureTownWeight <= 0 || player < 0 || player >= s.Map.TownHalls.Length) return false;
            var hall = Defence.HallCentre(s, d, player);
            long r = (long)team.pressureTownTiles * Geo.Tile, rSq = r * r, best = 0;
            int weight = 0, bestId = 0;
            // The hall and inner towers, at most a handful: their ids first, so each attacker is one short check.
            int c0 = 0, c1 = 0, c2 = 0, c3 = 0, c4 = 0, cores = 0;
            for (int i = 0; i < s.Buildings.Count && cores < 5; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner != player || b.Hp <= 0 || !(d.buildings[b.Def].laneTier >= 2 || d.buildings[b.Def].id == Placement.TownHallId)) continue;
                if (cores == 0) c0 = b.Id; else if (cores == 1) c1 = b.Id; else if (cores == 2) c2 = b.Id; else if (cores == 3) c3 = b.Id; else c4 = b.Id;
                cores++;
            }
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (!Sides.Hostile(s, u.Owner, player) || u.Owner == Camps.Neutral || u.Hp <= 0) continue;
                long dist = Geo.DistSq(u.Pos, hall);
                int tid = u.TargetEntityId;
                bool hits = tid != 0 && (tid == c0 || tid == c1 || tid == c2 || tid == c3 || tid == c4);
                if (dist > rSq && !hits) continue;
                weight += hits ? team.pressureTownWeight : u.IsHero ? team.pressureHeroWeight : team.pressureCreepWeight;
                if (bestId != 0 && (dist > best || (dist == best && u.Id > bestId))) continue;
                best = dist; bestId = u.Id; at = u.Pos;
            }
            return weight >= team.pressureTownWeight;
        }

        /// <summary>
        /// Whether the player is clearly behind: its heroes' mean level team.pressureLevelGap or more below the enemy's,
        /// or team.pressureLanesDown of its lanes with their outer tower fallen. Off when pressureLevelGap is 0.
        /// </summary>
        public static bool Behind(MatchState s, GameDefs d, int player)
        {
            var team = d.team;
            if (team == null || team.pressureLevelGap <= 0 || s.TeamSize <= 0) return false;
            int mine = 0, theirs = 0;
            // Summed over each side's towns and compared per town (one each with two seats).
            int ours = 0, others = 0;
            for (int p = 0; p < s.Players.Length; p++)
                if (!SeatSystem.IsOut(s, p)) { if (Sides.Hostile(s, p, player)) others++; else ours++; }
            foreach (var h in s.Heroes)
                if (!SeatSystem.IsOut(s, h.Owner)) { if (!Sides.Hostile(s, h.Owner, player)) mine += h.Level; else theirs += h.Level; }
            if (theirs * ours - mine * others >= team.pressureLevelGap * s.TeamSize * ours * others) return true;
            int down = 0;
            for (int lane = 0; lane < s.Map.Lanes.Length; lane++)
            {
                if (!Lanes.Ends(s, lane, player)) continue;
                var front = Lanes.Front(s, d, player, lane);
                if (front == null || d.buildings[front.Def].laneTier != 1) down++;
            }
            return team.pressureLanesDown > 0 && down >= team.pressureLanesDown;
        }

        // The town under attack: heroes far out recall when safe, the rest walk home and gather at the hall until
        // team.pressureRallyHeroes stand in the town, then go for the attackers together. A fight in the town, and the
        // urgent modes (retreat, recall, heal, defend), stand.
        static bool Defend(MatchState s, GameDefs d, HeroState h, Unit hero, TeamHero t, ref HeroMode best, ref Plan plan)
        {
            if (best == HeroMode.Retreat || best == HeroMode.Recall || best == HeroMode.Heal || best == HeroMode.Defend) return false;
            if (!UnderSiege(s, d, h.Owner, out var threat)) return false;
            var team = d.team;
            var hall = Defence.HallCentre(s, d, h.Owner);
            long town = (long)team.pressureTownTiles * Geo.Tile, far = (long)team.pressureRecallTiles * Geo.Tile;
            long dist = Geo.DistSq(hero.Pos, hall);
            bool inTown = dist <= town * town;
            if (best == HeroMode.Fight && inTown) return true;
            // Only as many answer as the attack needs: one more than the enemy heroes in the town, at least
            // team.pressureMinDefenders, nearest the attack first (ties to the lower slot).
            int enemies = 0;
            foreach (var e in s.Heroes)
            {
                if (!Sides.Hostile(s, e.Owner, h.Owner)) continue;
                var eu = HeroSystem.HeroUnit(s, e);
                if (eu != null && eu.Hp > 0 && Geo.DistSq(eu.Pos, hall) <= town * town) enemies++;
            }
            int answer = Math.Max(team.pressureMinDefenders, enemies + 1), ahead = 0;
            long mine = Geo.DistSq(hero.Pos, threat);
            int head = Teams.First(s, h.Owner);
            for (int slot = 0; slot < s.TeamSize; slot++)
            {
                var m = s.Heroes[head + slot];
                var mu = m == h ? null : HeroSystem.HeroUnit(s, m);
                if (mu == null || mu.Hp <= 0) continue;
                long md = Geo.DistSq(mu.Pos, threat);
                if (md < mine || (md == mine && m.Slot < h.Slot)) ahead++;
            }
            if (ahead >= answer) return false;
            // A hero over in the enemy's half keeps up its own push there (a counter-push), so only the near ones come.
            if (Geo.DistSq(hero.Pos, Defence.HallCentre(s, d, Sides.Rival(s, h.Owner))) < dist) return false;
            if (dist > far * far && Safe(s, d, h, hero, t))
            {
                best = HeroMode.Recall;
                plan = new Plan { Lane = -1 };
                return true;
            }
            int there = inTown ? 1 : 0, first = Teams.First(s, h.Owner);
            for (int slot = 0; slot < s.TeamSize; slot++)
            {
                var m = s.Heroes[first + slot];
                var mu = m == h ? null : HeroSystem.HeroUnit(s, m);
                if (mu != null && mu.Hp > 0 && Geo.DistSq(mu.Pos, hall) <= town * town) there++;
            }
            best = HeroMode.Group;
            plan = new Plan { Walk = true, To = there >= team.pressureRallyHeroes ? threat : hall, Lane = -1 };
            return true;
        }

        // Once the side has a siege lane (HeroAi.SiegeLane), every hero not busy with something urgent, the roamer
        // included, pushes it together instead of farming camps or other lanes (team.pressureFinish 0: off).
        static void Finish(MatchState s, GameDefs d, HeroState h, Unit hero, TeamHero t, ref HeroMode best, ref Plan plan)
        {
            if (d.team.pressureFinish <= 0 || !Calm(best) || Camps.Buffed(s, h.Owner) || (!Stream.On(s) && t.Roams && best == HeroMode.Jungle && s.Tick < LaneSystem.HighNoonStart(s, d))) return;
            if (best == HeroMode.Jungle && plan.Walk && IsBossAt(s, d, plan.To)) return;
            int lane = SiegeLane(s, d, h.Owner);
            if (lane < 0) return;
            best = HeroMode.Lane;
            plan = new Plan { Walk = true, To = WaitsForMates(s, d, h, hero) ? hero.Pos : WalkTarget(s, d, h, hero, lane), Lane = t.Roams ? lane : -1 };
        }

        // The core game's late push: one after another the heroes died on the way and no match ended (26 Dec); so those at home
        // wait until enough of the side live, then all leave at once.
        static bool WaitsForMates(MatchState s, GameDefs d, HeroState h, Unit hero)
        {
            if (!Stream.On(s) || s.Tick < d.houseRules.stream.lateTicks) return false;
            long town = (long)d.team.pressureTownTiles * Geo.Tile;
            if (Geo.DistSq(hero.Pos, Defence.HallCentre(s, d, h.Owner)) > town * town) return false;
            int live = 0, first = Teams.First(s, h.Owner);
            for (int slot = 0; slot < s.TeamSize; slot++)
            {
                var u = HeroSystem.HeroUnit(s, s.Heroes[first + slot]);
                if (u != null && u.Hp > 0) live++;
            }
            return live < Math.Min(d.houseRules.stream.groupHeroes, s.TeamSize);
        }

        static bool IsBossAt(MatchState s, GameDefs d, Vec2i p)
        {
            int boss = TeamCalls.BossCamp(s, d);
            return boss >= 0 && Camps.Centre(s, boss).X == p.X && Camps.Centre(s, boss).Y == p.Y;
        }

        /// <summary>
        /// Hero-first: the unit (index into s.Units) a hero standing in its own town under attack goes for first, or -1:
        /// the enemy hero within reach that has dealt the most damage this match (ties lowest id), else the nearest enemy
        /// creep within reach hitting one of the player's buildings.
        /// </summary>
        public static int SiegeTarget(MatchState s, GameDefs d, Unit hero, long reach)
        {
            var h = Teams.Of(s, hero);
            if (h == null || s.Map.Layout != MapLayout.Badlands || h.Focus != HeroFocus.Push || d.team == null) return -1;
            var hall = Defence.HallCentre(s, d, h.Owner);
            long town = (long)d.team.pressureTownTiles * Geo.Tile;
            if (Geo.DistSq(hero.Pos, hall) > town * town || !UnderSiege(s, d, h.Owner, out _)) return -1;
            long reachSq = reach * reach, bestDist = 0;
            int bestHero = -1, bestDealt = -1, bestCreep = -1;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var e = s.Units[i];
                if (!Sides.Hostile(s, e.Owner, h.Owner) || e.Owner == Camps.Neutral || e.Hp <= 0) continue;
                long dist = Geo.DistSq(e.Pos, hero.Pos);
                if (dist > reachSq) continue;
                if (e.IsHero)
                {
                    var et = TeamSystem.Of(s, Teams.Of(s, e));
                    int dealt = et == null ? 0 : et.Dealt;
                    if (dealt > bestDealt || (dealt == bestDealt && e.Id < s.Units[bestHero].Id)) { bestHero = i; bestDealt = dealt; }
                    continue;
                }
                if (e.TargetEntityId == 0 || !OwnBuilding(s, h.Owner, e.TargetEntityId)) continue;
                if (bestCreep >= 0 && (dist > bestDist || (dist == bestDist && e.Id > s.Units[bestCreep].Id))) continue;
                bestCreep = i; bestDist = dist;
            }
            return bestHero >= 0 ? bestHero : bestCreep;
        }

        static bool OwnBuilding(MatchState s, int player, int id)
        {
            for (int i = 0; i < s.Buildings.Count; i++)
                if (s.Buildings[i].Id == id) return s.Buildings[i].Owner == player;
            return false;
        }

        // Living team-mates within range of the hero.
        static int MatesNear(MatchState s, HeroState h, Unit hero, long range)
        {
            int n = 0, first = Teams.First(s, h.Owner);
            for (int slot = 0; slot < s.TeamSize; slot++)
            {
                var m = s.Heroes[first + slot];
                if (m == h) continue;
                var mu = HeroSystem.HeroUnit(s, m);
                if (mu != null && mu.Hp > 0 && Geo.DistSq(mu.Pos, hero.Pos) <= range * range) n++;
            }
            return n;
        }

        // The nearest living team-mate that does not roam (ties lowest slot), or null.
        static Unit NearestMate(MatchState s, HeroState h, Unit hero, out HeroState mateState)
        {
            mateState = null;
            Unit best = null;
            long bestDist = 0;
            int first = Teams.First(s, h.Owner);
            for (int slot = 0; slot < s.TeamSize; slot++)
            {
                var m = s.Heroes[first + slot];
                if (m == h) continue;
                var mt = TeamSystem.Of(s, m);
                if (mt == null || mt.Roams) continue;
                var mu = HeroSystem.HeroUnit(s, m);
                if (mu == null) continue;
                long dist = Geo.DistSq(mu.Pos, hero.Pos);
                if (best != null && dist >= bestDist) continue;
                best = mu; bestDist = dist; mateState = m;
            }
            return best;
        }
    }
}
