namespace AgeOfVillages.Sim
{
    /// <summary>
    /// "Follow the hero" (loop-town round, Badlands): while a hero walks its lane toward the enemy and at least
    /// plan.minBonded of its liked creeps (see <see cref="Bonds"/>) are among the side's creeps of that lane within
    /// plan.leash of it that have nothing to fight, those creeps take places round it by its style (see <see cref="PlanStyle"/>):
    /// melee bodies first, so a line or a wedge puts them in front. A creep more than plan.slack ahead of its place
    /// keeps walking its lane, so the formation never holds a push back; one whose way to its place is not clear walks
    /// its lane too. One leader per side and lane: the first such hero in MatchState.Heroes order. Worked out once a
    /// tick before movement, in list order; integers only.
    /// </summary>
    public static class Formations
    {
        // Twelve directions, x1000: cos and sin of k x 30 degrees.
        static readonly int[] Cos = { 1000, 866, 500, 0, -500, -866, -1000, -866, -500, 0, 500, 866 };
        static readonly int[] Sin = { 0, 500, 866, 1000, 866, 500, 0, -500, -866, -1000, -866, -500 };
        const int MeleeRange = 2 * Geo.Tile;

        /// <summary>The place this creep walks to this tick, if it follows a hero in formation.</summary>
        public static bool PlaceOf(MatchState s, Unit u, out Vec2i place)
        {
            place = default(Vec2i);
            return s.Plan != null && s.Plan.Places.Count > 0 && s.Plan.Places.TryGetValue(u.Id, out place);
        }

        /// <summary>The hero unit index (into s.Units) a side's lane follows this tick, or -1.</summary>
        public static int Leader(MatchState s, int owner, int lane)
        {
            var st = s.Plan;
            int lanes = s.Map.Lanes == null ? 0 : s.Map.Lanes.Length;
            int i = owner * lanes + lane;
            return st == null || lanes == 0 || lane < 0 || lane >= lanes || i < 0 || i >= st.Leader.Length ? -1 : st.Leader[i];
        }

        /// <summary>Once a tick, first in MovementSystem.Step: the leaders and their creeps' places.</summary>
        public static void Prepare(MatchState s, GameDefs d)
        {
            var st = s.Plan;
            if (st == null) return;
            st.Places.Clear();
            if (!TownPlan.Active(s, d) || s.Map.Lanes == null || s.Map.Lanes.Length == 0) return;
            var r = d.plan;
            int lanes = s.Map.Lanes.Length;
            if (st.Leader.Length != s.Players.Length * lanes) st.Leader = new int[s.Players.Length * lanes];
            for (int i = 0; i < st.Leader.Length; i++) st.Leader[i] = -1;
            for (int i = 0; i < s.Heroes.Length; i++)
            {
                var h = s.Heroes[i];
                if (h.Lane < 0 || h.Lane >= lanes || st.Leader[h.Owner * lanes + h.Lane] >= 0) continue;
                int at = Eligible(s, d, h);
                if (at >= 0 && Arrange(s, d, r, h, s.Units[at])) st.Leader[h.Owner * lanes + h.Lane] = at;
            }
        }

        // The hero's index in s.Units when it may lead its lane now: alive, unstunned, walking its lane far enough
        // toward the enemy, its side not defending, with a style. Else -1.
        static int Eligible(MatchState s, GameDefs d, HeroState h)
        {
            if (h.Mode != HeroMode.Lane || h.UnitId == 0) return -1;
            if (s.Players[h.Owner].TargetId == Targets.Home(s)) return -1;
            var t = TeamSystem.Of(s, h);
            if (t == null || !t.HasWalk || TownPlan.Style(d, h.Def) == null) return -1;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var hu = s.Units[i];
                if (hu.Id != h.UnitId) continue;
                if (!hu.IsHero || hu.Hp <= 0 || hu.StunTicks > 0) return -1;
                long walk = d.plan.minWalk;
                if (Geo.DistSq(hu.Pos, t.WalkTo) < walk * walk) return -1;
                // Only a walk toward the enemy leads; a hero heading home never pulls its wave back.
                var goal = Lanes.NextEnemyStructure(s, d, h.Owner, h.Lane);
                if (goal == null) return -1;
                var gp = Geo.TileCenter(goal.Origin);
                return Geo.DistSq(t.WalkTo, gp) >= Geo.DistSq(hu.Pos, gp) ? -1 : i;
            }
            return -1;
        }

        // The free creeps of the hero's lane within leash take their places, when at least plan.minBonded of them are
        // creeps the hero's bond likes. False (no places) otherwise.
        static bool Arrange(MatchState s, GameDefs d, PlanRules r, HeroState h, Unit hero)
        {
            var st = s.Plan;
            int owner = h.Owner, lane = h.Lane;
            var style = TownPlan.Style(d, h.Def);
            var t = TeamSystem.Of(s, h);
            long dx = t.WalkTo.X - hero.Pos.X, dy = t.WalkTo.Y - hero.Pos.Y;
            long len = Isqrt(dx * dx + dy * dy);
            if (len <= 0) return false;
            long fx = dx * 1000 / len, fy = dy * 1000 / len; // forward, x1000
            long lx = -fy, ly = fx;                          // to the left of forward, x1000
            long leash = r.leash;
            var members = st.Members;
            members.Clear();
            int bonded = 0;
            // Melee bodies first (they take the front places), then the rest, each in list order.
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < s.Units.Count; i++)
                {
                    var u = s.Units[i];
                    if (u.IsHero || u.Owner != owner || u.Lane != lane || u.Hp <= 0 || u.StunTicks > 0 || u.TargetEntityId != 0) continue;
                    if (u.Def < 0 || u.Def >= d.units.Count) continue;
                    bool melee = d.units[u.Def].range < MeleeRange;
                    if (melee != (pass == 0)) continue;
                    if (Geo.DistSq(u.Pos, hero.Pos) > leash * leash) continue;
                    members.Add(i);
                    if (Bonds.IsBonded(d, d.heroes[h.Def], u)) bonded++;
                }
            if (bonded < (r.minBonded > 0 ? r.minBonded : 1)) return false;
            int n = members.Count;
            int maxX = s.Map.Width * Geo.Tile - 1, maxY = s.Map.Height * Geo.Tile - 1;
            for (int k = 0; k < n; k++)
            {
                Offset(style, k, n, out long f, out long l);
                long px = hero.Pos.X + (fx * f + lx * l) / 1000, py = hero.Pos.Y + (fy * f + ly * l) / 1000;
                var place = new Vec2i((int)(px < 0 ? 0 : px > maxX ? maxX : px), (int)(py < 0 ? 0 : py > maxY ? maxY : py));
                var u = s.Units[members[k]];
                // A creep already well ahead of its place keeps its lane's pace.
                long along = ((place.X - u.Pos.X) * fx + (place.Y - u.Pos.Y) * fy) / 1000;
                if (along < -r.slack) continue;
                st.Places[u.Id] = place;
            }
            return true;
        }

        /// <summary>The k-th place of n for a style: f forward of the hero, l to its left, in milli-tiles.</summary>
        public static void Offset(PlanStyle style, int k, int n, out long f, out long l)
        {
            f = 0; l = 0;
            switch (style.shape)
            {
                case "Line":
                {
                    int per = style.perRow > 0 ? style.perRow : 3;
                    int row = k / per, col = k % per;
                    int inRow = System.Math.Min(per, n - row * per);
                    l = (2L * col - (inRow - 1)) * style.spacing / 2;
                    f = style.forward - (long)row * style.rowGap;
                    break;
                }
                case "Wedge":
                {
                    if (k == 0) { f = style.forward; break; }
                    int rank = (k + 1) / 2;
                    l = (k % 2 == 1 ? -1L : 1L) * rank * style.spacing;
                    f = style.forward - (long)rank * style.rowGap;
                    break;
                }
                case "Ring":
                {
                    int dir = (int)((long)k * 12 / System.Math.Max(1, n)) % 12;
                    f = (long)style.radius * Cos[dir] / 1000;
                    l = (long)style.radius * Sin[dir] / 1000;
                    break;
                }
                case "Flanks":
                {
                    int rank = k / 2;
                    l = (k % 2 == 0 ? 1L : -1L) * style.side;
                    f = style.forward - (long)rank * style.spacing;
                    break;
                }
            }
        }

        static long Isqrt(long v)
        {
            if (v <= 0) return 0;
            long r = (long)System.Math.Sqrt(v);
            while (r * r > v) r--;
            while ((r + 1) * (r + 1) <= v) r++;
            return r;
        }
    }
}
