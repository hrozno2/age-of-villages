using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// The core game's late game: from High noon the soldiers march faster with every step; the risen Red Ghost, left
    /// alone long enough, charges down one trail at the town that is ahead and tramples what it meets; and airships fly
    /// straight along their trail over walls and buildings.
    /// </summary>
    public static class StreamLate
    {
        static StreamRules Rules(GameDefs d) { return d.houseRules.stream; }

        // ---- The quicker march ----

        /// <summary>Percent faster a core-game soldier marches now: noonSpeedPercent for each High noon step, at most noonSpeedMost.</summary>
        public static int NoonSpeedPercent(MatchState s, GameDefs d)
        {
            if (!Stream.On(s)) return 0;
            return Math.Min(Rules(d).noonSpeedMost, Rules(d).noonSpeedPercent * LaneSystem.HighNoonSteps(s, d));
        }

        /// <summary>The soldier's def with its High noon pace (a cached copy); heroes, monsters and the normal game keep theirs.</summary>
        internal static UnitDef Hasty(MatchState s, GameDefs d, Unit u, UnitDef def)
        {
            if (def == null || u.IsHero || u.Owner == Camps.Neutral || !Stream.On(s)) return def;
            int pct = NoonSpeedPercent(s, d);
            if (pct <= 0) return def;
            var st = s.HouseRules;
            if (st.Haste == null || st.HastePercent != pct || st.Haste.Count > 256) { st.Haste = new Dictionary<UnitDef, UnitDef>(); st.HastePercent = pct; }
            if (st.Haste.TryGetValue(def, out var copy)) return copy;
            copy = new UnitDef
            {
                id = def.id, name = def.name, hp = def.hp, damage = def.damage, range = def.range, cooldownTicks = def.cooldownTicks,
                speed = (int)((long)def.speed * (100 + pct) / 100), splashRadius = def.splashRadius, costFood = def.costFood,
                costGold = def.costGold, targeting = def.targeting, preferredRow = def.preferredRow, traits = def.traits,
            };
            st.Haste.Add(def, copy);
            return copy;
        }

        // ---- The last act ----

        /// <summary>The damage a building takes: from crackTick towers, walls and halls crack, crackPercent more every minute.</summary>
        internal static int Cracked(MatchState s, GameDefs d, int damage)
        {
            if (!Stream.On(s) || Rules(d).crackPercent <= 0 || s.Tick < Rules(d).crackTick) return damage;
            return (int)((long)damage * (100 + Rules(d).crackPercent * ((s.Tick - Rules(d).crackTick) / 600 + 1)) / 100);
        }

        // ---- The Red Ghost's charge ----

        /// <summary>Whether this unit is the Red Ghost on its charge.</summary>
        public static bool Charging(MatchState s, Unit u)
        {
            return u != null && u.Owner == Camps.Neutral && Stream.On(s) && s.HouseRules.GhostLane >= 0 && u.Id == s.HouseRules.GhostId;
        }

        /// <summary>Whether a charging Red Ghost is out now (for the view).</summary>
        public static bool GhostCharges(MatchState s) { return Stream.On(s) && s.HouseRules.GhostLane >= 0 && s.HouseRules.GhostId != 0; }

        /// <summary>Whether this camp's monster is off on its charge, so heroes do not wait at an empty camp for it.</summary>
        public static bool Away(MatchState s, GameDefs d, int camp)
        {
            return GhostCharges(s) && d.lane.campKinds[s.Lane.Camps[camp].Kind].id == Rules(d).ghost;
        }

        static Unit Ghost(MatchState s, GameDefs d)
        {
            if (s.Lane == null || s.Lane.Camps == null) return null;
            string id = Rules(d).ghost;
            foreach (var u in s.Units)
            {
                if (u.Owner != Camps.Neutral || u.Hp <= 0 || u.Slot < 0 || u.Slot >= s.Lane.Camps.Length) continue;
                if (d.lane.campKinds[s.Lane.Camps[u.Slot].Kind].id == id) return u;
            }
            return null;
        }

        internal static void Step(MatchState s, GameDefs d)
        {
            var st = s.HouseRules;
            var ghost = Ghost(s, d);
            if (ghost == null) { st.GhostId = 0; st.GhostStill = 0; st.GhostLane = -1; st.GhostFoe = -1; return; }
            if (st.GhostId != ghost.Id) { st.GhostId = ghost.Id; st.GhostStill = 0; st.GhostLane = -1; st.GhostFoe = -1; }
            if (st.GhostLane >= 0) return;
            if (ghost.Hp < ghost.MaxHp) { st.GhostStill = 0; return; } // being fought
            if (++st.GhostStill < Rules(d).ghostChargeTicks) return;
            st.GhostFoe = Ahead(s, d);
            st.GhostLane = NearestTrail(s, ghost.Pos);
        }

        /// <summary>The side that is ahead: the most health left on its towers and hall, then the higher heroes, then the lower seat.</summary>
        public static int Ahead(MatchState s, GameDefs d)
        {
            int best = -1;
            long bestScore = 0;
            for (int p = 0; p < s.Players.Length; p++)
            {
                if (SeatSystem.IsOut(s, p)) continue;
                long score = (long)LaneSystem.StructureHealth(s, p, d) * 1000;
                foreach (var h in s.Heroes) if (h.Owner == p) score += h.Level;
                if (best < 0 || score > bestScore) { best = p; bestScore = score; }
            }
            return best < 0 ? 0 : best;
        }

        // The trail with a waypoint nearest this point.
        internal static int NearestTrail(MatchState s, Vec2i at)
        {
            int best = 0;
            long bestDist = long.MaxValue;
            for (int lane = 0; lane < s.Map.Lanes.Length; lane++)
                foreach (var w in s.Map.Lanes[lane].Waypoints)
                {
                    long dist = Geo.DistSq(Geo.TileCenter(w), at);
                    if (dist < bestDist) { bestDist = dist; best = lane; }
                }
            return best;
        }

        /// <summary>Where the charging ghost heads next on its trail: on toward the hall of the town it charges.</summary>
        internal static Vec2i TrailPoint(MatchState s, GameDefs d, Unit u)
        {
            int foe = s.HouseRules.GhostFoe;
            return HeroRoute.LanePoint(s, d, Sides.Rival(s, foe), s.HouseRules.GhostLane, u.Pos, null);
        }

        /// <summary>
        /// The charging ghost's turn in combat: it hits the nearest soldier, hero, tower or building of any town within
        /// its reach, soldiers and heroes first, with splash on the soldiers round it. False for any other unit.
        /// </summary>
        internal static bool GhostTurn(MatchState s, GameDefs d, Unit u, int[] unitDamage, int[] buildingDamage)
        {
            if (!Charging(s, u)) return false;
            var def = Camps.DefOf(d, u);
            long reach = def.range + 3L * Geo.Tile, reachSq = reach * reach, rangeSq = (long)def.range * def.range;
            int target = -1, building = -1;
            long best = 0;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var e = s.Units[i];
                if (e.Owner == Camps.Neutral || e.Hp <= 0) continue;
                long dist = Geo.DistSq(e.Pos, u.Pos);
                if (dist > reachSq || (target >= 0 && dist >= best)) continue;
                target = i; best = dist;
            }
            Vec2i aim;
            if (target >= 0) { aim = s.Units[target].Pos; u.TargetEntityId = s.Units[target].Id; }
            else
            {
                for (int i = 0; i < s.Buildings.Count; i++)
                {
                    var b = s.Buildings[i];
                    if (b.Hp <= 0) continue;
                    long dist = Geo.DistSq(MovementSystem.NearestPoint(d, b, u.Pos), u.Pos);
                    if (dist > reachSq || (building >= 0 && dist >= best)) continue;
                    building = i; best = dist;
                }
                if (building < 0) { u.TargetEntityId = 0; return true; }
                aim = MovementSystem.NearestPoint(d, s.Buildings[building], u.Pos);
                u.TargetEntityId = s.Buildings[building].Id;
            }
            if (u.Cooldown > 0 || Geo.DistSq(u.Pos, aim) > rangeSq) return true;
            u.Cooldown = u.CooldownTicks;
            if (building >= 0) { buildingDamage[building] += StreamStats.HitBuilding(s, d, u, s.Buildings[building], u.Damage, HitFrom.Attack); return true; }
            unitDamage[target] += StreamStats.Hit(s, d, u, s.Units[target], u.Damage, HitFrom.Attack);
            if (def.splashRadius <= 0) return true;
            long splash = (long)def.splashRadius * def.splashRadius;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var e = s.Units[i];
                if (i != target && e.Owner != Camps.Neutral && e.Hp > 0 && Geo.DistSq(e.Pos, aim) <= splash) unitDamage[i] += StreamStats.Hit(s, d, u, e, u.Damage, HitFrom.Splash);
            }
            return true;
        }

        /// <summary>
        /// The side that gets the charging ghost when no hero stood near it as it fell: the one with the most of its own
        /// near by, else the town it charged. -1 for any other monster (nobody, as before).
        /// </summary>
        internal static int Killer(MatchState s, GameDefs d, Unit dead)
        {
            if (!Charging(s, dead)) return -1;
            var near = new int[s.Players.Length];
            long r = (long)d.lane.campRewardRadius * Geo.Tile, rSq = r * r;
            foreach (var u in s.Units)
                if (u.Owner >= 0 && u.Owner < near.Length && u.Hp > 0 && Geo.DistSq(u.Pos, dead.Pos) <= rSq) near[u.Owner]++;
            int best = s.HouseRules.GhostFoe;
            for (int p = 0; p < near.Length; p++) if (near[p] > (best >= 0 ? near[best] : 0)) best = p;
            return best;
        }

        // ---- Airships ----

        /// <summary>Whether this unit flies (an airship): it goes over walls and buildings, straight along its trail.</summary>
        public static bool Flies(MatchState s, GameDefs d, Unit u)
        {
            if (u.IsHero || u.Owner == Camps.Neutral || !Stream.On(s)) return false;
            var k = StreamKinds.Of(d, u.Def);
            return k != null && k.flies;
        }

        /// <summary>A flying soldier's step: straight on to its target until in range, else on along its trail; nothing on the ground stops it.</summary>
        internal static void Fly(MatchState s, GameDefs d, Unit u, UnitDef def, Vec2i aim, bool hasTarget)
        {
            int range = hasTarget ? def.range : 0;
            var to = hasTarget ? aim : HeroRoute.LanePoint(s, d, u.Owner, u.Lane, u.Pos, null);
            long dx = to.X - u.Pos.X, dy = to.Y - u.Pos.Y;
            long dist = MovementSystem.CeilSqrt(dx * dx + dy * dy);
            long step = Math.Min(def.speed, dist - range);
            if (dist == 0 || step <= 0) return;
            int x = u.Pos.X + (int)(dx * step / dist), y = u.Pos.Y + (int)(dy * step / dist);
            x = Math.Max(0, Math.Min(s.Map.Width * Geo.Tile - 1, x));
            y = Math.Max(0, Math.Min(s.Map.Height * Geo.Tile - 1, y));
            u.Pos = new Vec2i(x, y);
        }

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            var st = s.HouseRules;
            h.Add(st.GhostId); h.Add(st.GhostStill); h.Add(st.GhostLane); h.Add(st.GhostFoe);
        }
    }
}
