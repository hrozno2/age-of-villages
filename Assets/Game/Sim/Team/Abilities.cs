namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Hero abilities and the stun (stream B). Each hero has one automatic ability on a cooldown. Like CombatSystem it
    /// works in two phases so index order never decides who fires first: every ready hero queues its damage, heals and
    /// stuns into a scratch, then all of it lands at once. Abilities exist only on maps with lanes.
    /// </summary>
    public static class Abilities
    {
        /// <summary>Whether a hero in this mode may fire its ability (the other conditions are checked by Fire).</summary>
        public static bool CanFireIn(HeroMode mode)
        {
            return mode == HeroMode.Lane || mode == HeroMode.Fight || mode == HeroMode.Defend || mode == HeroMode.Jungle
                || mode == HeroMode.Rotate || mode == HeroMode.Group || mode == HeroMode.Heal;
        }

        /// <summary>Every stun and every ability cooldown above 0 goes down by one, dead heroes' cooldowns too.</summary>
        internal static void CountDown(MatchState s)
        {
            for (int i = 0; i < s.Units.Count; i++)
                if (s.Units[i].StunTicks > 0) s.Units[i].StunTicks--;
            var all = s.Team.Heroes;
            for (int i = 0; i < all.Length; i++)
                if (all[i].AbilityCooldown > 0) all[i].AbilityCooldown--;
        }

        /// <summary>Scratch reused every tick, by index into s.Units. Not part of the checksum: it is empty between ticks.</summary>
        internal sealed class Scratch
        {
            public int[] Damage = new int[0], Heal = new int[0], Stun = new int[0], Picked = new int[0];
            public int Stamp;
            public bool HealCast;
            /// <summary>True while the caster is in Jungle mode: only then do neutral monsters count as its enemies.</summary>
            public bool Jungle;
            public int[] Hit = new int[8];
            public int HitCount;
        }

        internal static void Fire(MatchState s, GameDefs d)
        {
            if (s.Map.Lanes == null || s.Map.Lanes.Length == 0 || d.heroes == null) return;
            var sc = Prepare(s);
            bool any = false;
            for (int i = 0; i < s.Heroes.Length; i++)
            {
                var h = s.Heroes[i];
                var t = TeamSystem.Of(s, h);
                var hu = HeroSystem.HeroUnit(s, h);
                if (t == null || hu == null || hu.Hp <= 0 || hu.StunTicks > 0 || t.AbilityCooldown > 0) continue;
                if (!CanFireIn(h.Mode) || h.Def < 0 || h.Def >= d.heroes.Count) continue;
                if (!SupportSystem.HasGrit(s, d, h)) continue; // support round: no grit, no ability
                var a = d.heroes[h.Def].ability;
                if (a == null) continue;
                int n = a.bondCap > 0 ? Bonds.CountNear(s, d, h, hu, a.bondCap) : 0;
                sc.HitCount = 0;
                sc.HealCast = false;
                sc.Jungle = h.Mode == HeroMode.Jungle;
                int dealt = 0;
                switch (a.kind)
                {
                    case "Burst": dealt = Burst(s, sc, hu, a, n); break;
                    case "Hymn": dealt = Hymn(s, sc, hu, a, n); break;
                    case "Chain": dealt = Chain(s, sc, hu, a, n); break;
                    case "Stun": dealt = StunBlast(s, sc, hu, a, n); break;
                    case "Ambush": dealt = Ambush(s, sc, hu, a, t, n); break;
                }
                if (sc.HitCount == 0 && dealt == 0 && !HealedAny(sc, a)) continue;
                any = true;
                t.AbilityCooldown = ShopSystem.AbilityCooldown(d, h, a.cooldownTicks);
                SupportSystem.SpendGrit(s, d, h);
                TeamSystem.NoteDealt(s, hu, dealt);
                for (int k = 0; k < sc.HitCount; k++)
                {
                    var victim = s.Units[sc.Hit[k]];
                    if (victim.IsHero) CombatSystem.MarkForTowers(s, d, hu, victim);
                }
            }
            if (!any) return;

            for (int i = 0; i < s.Units.Count; i++) s.Units[i].Hp -= sc.Damage[i];
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (sc.Heal[i] > 0 && u.Hp > 0) u.Hp = (int)System.Math.Min((long)u.MaxHp, (long)u.Hp + sc.Heal[i]);
            }
            for (int i = 0; i < s.Units.Count; i++)
                if (sc.Stun[i] > s.Units[i].StunTicks) s.Units[i].StunTicks = sc.Stun[i];
        }

        // A Hymn "fires" with no damage hit, so a cast counts when it was queued at all: Hymn sets Stamp-marked heal.
        static bool HealedAny(Scratch sc, AbilityDef a) { return a.kind == "Hymn" && sc.HealCast; }

        static Scratch Prepare(MatchState s)
        {
            var t = s.Team;
            if (t.Abilities == null) t.Abilities = new Scratch();
            var sc = t.Abilities;
            int n = s.Units.Count;
            if (sc.Damage.Length < n)
            {
                sc.Damage = new int[n * 2]; sc.Heal = new int[n * 2]; sc.Stun = new int[n * 2]; sc.Picked = new int[n * 2];
                sc.Stamp = 0;
            }
            System.Array.Clear(sc.Damage, 0, n);
            System.Array.Clear(sc.Heal, 0, n);
            System.Array.Clear(sc.Stun, 0, n);
            sc.HealCast = false;
            return sc;
        }

        // A neutral monster the caster may not hit (it is not in the jungle).
        static bool Off(Scratch sc, Unit e) { return e.Owner == Camps.Neutral && !sc.Jungle; }

        static int Scaled(int value, int bondPercent, int n)
        {
            return (int)((long)value * (100 + (long)bondPercent * n) / 100);
        }

        static void Queue(MatchState s, Scratch sc, int index, int damage)
        {
            sc.Damage[index] += damage;
            if (sc.HitCount == sc.Hit.Length) System.Array.Resize(ref sc.Hit, sc.Hit.Length * 2);
            sc.Hit[sc.HitCount++] = index;
        }

        // Index of the living enemy of `owner` nearest `from` within maxDist, skipping units picked in this stamp; ties
        // go to the lowest id. -1 for none.
        static int NearestEnemy(MatchState s, Scratch sc, int owner, Vec2i from, long maxDist, bool skipPicked)
        {
            int best = -1;
            long bestDist = 0, maxSq = maxDist * maxDist;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var e = s.Units[i];
                if (e.Owner == owner || e.Hp <= 0 || Off(sc, e)) continue;
                if (skipPicked && sc.Picked[i] == sc.Stamp) continue;
                long dist = Geo.DistSq(from, e.Pos);
                if (dist > maxSq) continue;
                if (best >= 0 && (dist > bestDist || (dist == bestDist && e.Id > s.Units[best].Id))) continue;
                best = i; bestDist = dist;
            }
            return best;
        }

        static int Burst(MatchState s, Scratch sc, Unit hu, AbilityDef a, int n)
        {
            int damage = Scaled(a.damage, a.bondPercent, n), dealt = 0;
            sc.Stamp++;
            for (int k = 0; k < a.targets; k++)
            {
                int i = NearestEnemy(s, sc, hu.Owner, hu.Pos, a.range, true);
                if (i < 0) break;
                sc.Picked[i] = sc.Stamp;
                Queue(s, sc, i, damage);
                dealt += damage;
            }
            return dealt;
        }

        static int Chain(MatchState s, Scratch sc, Unit hu, AbilityDef a, int n)
        {
            int total = a.targets + a.bondExtraTargets * n, dealt = 0;
            sc.Stamp++;
            var from = hu.Pos;
            long reach = a.range;
            for (int k = 0; k < total; k++)
            {
                int i = NearestEnemy(s, sc, hu.Owner, from, reach, true);
                if (i < 0) break;
                sc.Picked[i] = sc.Stamp;
                Queue(s, sc, i, a.damage);
                dealt += a.damage;
                from = s.Units[i].Pos;
                reach = a.radius;
            }
            return dealt;
        }

        static int Hymn(MatchState s, Scratch sc, Unit hu, AbilityDef a, int n)
        {
            long radiusSq = (long)a.radius * a.radius;
            bool hurt = false;
            for (int i = 0; i < s.Units.Count && !hurt; i++)
            {
                var u = s.Units[i];
                hurt = u.Owner == hu.Owner && u.Hp > 0 && Geo.DistSq(hu.Pos, u.Pos) <= radiusSq
                    && (long)u.Hp * 100 < (long)u.MaxHp * a.belowPercent;
            }
            if (!hurt) return 0;
            int heal = Scaled(a.heal, a.bondPercent, n);
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (u.Owner == hu.Owner && u.Hp > 0 && Geo.DistSq(hu.Pos, u.Pos) <= radiusSq) sc.Heal[i] += heal;
            }
            sc.HealCast = true;
            return 0;
        }

        static int StunBlast(MatchState s, Scratch sc, Unit hu, AbilityDef a, int n)
        {
            long rangeSq = (long)a.range * a.range, radiusSq = (long)a.radius * a.radius;
            int centre = -1, bestCount = 0;
            long bestDist = 0;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var e = s.Units[i];
                if (e.Owner == hu.Owner || e.Hp <= 0 || Off(sc, e)) continue;
                long dist = Geo.DistSq(hu.Pos, e.Pos);
                if (dist > rangeSq) continue;
                int count = 0;
                for (int k = 0; k < s.Units.Count; k++)
                {
                    var o = s.Units[k];
                    if (o.Owner != hu.Owner && o.Hp > 0 && !Off(sc, o) && Geo.DistSq(e.Pos, o.Pos) <= radiusSq) count++;
                }
                bool better = centre < 0 || count > bestCount
                    || (count == bestCount && (dist < bestDist || (dist == bestDist && e.Id < s.Units[centre].Id)));
                if (better) { centre = i; bestCount = count; bestDist = dist; }
            }
            if (centre < 0) return 0;
            int damage = Scaled(a.damage, a.bondPercent, n), stun = Scaled(a.stunTicks, a.bondPercent, n), dealt = 0;
            var at = s.Units[centre].Pos;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var o = s.Units[i];
                if (o.Owner == hu.Owner || o.Hp <= 0 || Off(sc, o) || Geo.DistSq(at, o.Pos) > radiusSq) continue;
                Queue(s, sc, i, damage);
                dealt += damage;
                if (stun > sc.Stun[i]) sc.Stun[i] = stun;
            }
            return dealt;
        }

        static int Ambush(MatchState s, Scratch sc, Unit hu, AbilityDef a, TeamHero t, int n)
        {
            if (t.QuietTicks < a.quietTicks) return 0;
            long rangeSq = (long)a.range * a.range;
            int hero = -1, any = -1;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var e = s.Units[i];
                if (e.Owner == hu.Owner || e.Hp <= 0 || Off(sc, e) || Geo.DistSq(hu.Pos, e.Pos) > rangeSq) continue;
                if (any < 0 || e.Hp < s.Units[any].Hp || (e.Hp == s.Units[any].Hp && e.Id < s.Units[any].Id)) any = i;
                if (e.IsHero && (hero < 0 || e.Hp < s.Units[hero].Hp || (e.Hp == s.Units[hero].Hp && e.Id < s.Units[hero].Id))) hero = i;
            }
            int pick = hero >= 0 ? hero : any;
            if (pick < 0) return 0;
            int damage = Scaled(a.damage, a.bondPercent, n);
            Queue(s, sc, pick, damage);
            return damage;
        }
    }
}
