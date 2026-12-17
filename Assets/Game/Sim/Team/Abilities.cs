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
            /// <summary>The caster's AbilityPower comp bonus, in percent (0 without a comp).</summary>
            public int Power;
            /// <summary>Lasso pulls (unit index, where to) and Demolish blasts (building index, damage), this tick.</summary>
            public readonly System.Collections.Generic.List<int> PullIndex = new System.Collections.Generic.List<int>(),
                BlastIndex = new System.Collections.Generic.List<int>(), BlastDamage = new System.Collections.Generic.List<int>();
            public readonly System.Collections.Generic.List<Vec2i> PullTo = new System.Collections.Generic.List<Vec2i>();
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
                sc.Power = TeamComps.Percent(s, h.Owner, TeamComps.AbilityPower);
                sc.Power += TownPlan.HeroPercent(s, h, TownPlan.AbilityPower); // loop-town: likes, sidequest, sets
                int dealt = 0;
                switch (a.kind)
                {
                    case "Burst": dealt = Burst(s, sc, hu, a, n); break;
                    case "Hymn": dealt = Hymn(s, sc, hu, a, n); break;
                    case "Chain": dealt = Chain(s, sc, hu, a, n); break;
                    case "Stun": dealt = StunBlast(s, sc, hu, a, n); break;
                    case "Ambush": dealt = Ambush(s, sc, hu, a, t, n); break;
                    case "Lasso": dealt = Lasso(s, sc, hu, a, n); break;
                    case "Demolish": dealt = Demolish(s, d, sc, hu, a, n); break;
                }
                if (sc.HitCount == 0 && dealt == 0 && !HealedAny(sc, a)) continue;
                any = true;
                t.AbilityCooldown = TeamComps.Cooldown(s, h.Owner, ShopSystem.AbilityCooldown(d, h, a.cooldownTicks));
                t.AbilityCooldown = TownPlan.Haste(s, h, t.AbilityCooldown); // loop-town: likes, sidequest
                SupportSystem.SpendGrit(s, d, h);
                TeamSystem.NoteDealt(s, hu, dealt);
                for (int k = 0; k < sc.HitCount; k++)
                {
                    var victim = s.Units[sc.Hit[k]];
                    if (victim.IsHero) CombatSystem.MarkForTowers(s, d, hu, victim);
                }
            }
            if (!any) return;

            TownPlan.Soften(s, sc.Damage); // loop-town: heroes' HeroTough
            for (int i = 0; i < s.Units.Count; i++) s.Units[i].Hp -= sc.Damage[i];
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (sc.Heal[i] > 0 && u.Hp > 0) u.Hp = (int)System.Math.Min((long)u.MaxHp, (long)u.Hp + sc.Heal[i]);
            }
            for (int i = 0; i < s.Units.Count; i++)
                if (sc.Stun[i] > s.Units[i].StunTicks) s.Units[i].StunTicks = sc.Stun[i];
            for (int k = 0; k < sc.PullIndex.Count; k++)
                if (s.Units[sc.PullIndex[k]].Hp > 0) s.Units[sc.PullIndex[k]].Pos = sc.PullTo[k];
            // Demolish: the struck structures take the blast as CombatSystem would deal it (lane shield, structure scaling);
            // CombatSystem removes what falls this same tick.
            for (int k = 0; k < sc.BlastIndex.Count; k++)
            {
                var b = s.Buildings[sc.BlastIndex[k]];
                int dmg = sc.BlastDamage[k];
                if (LaneShield.Shielded(s, d, b)) dmg = LaneShield.ShieldedDamage(s, d, dmg);
                b.Hp -= LaneSystem.StructureDamage(s, d, b, dmg);
            }
        }

        // A Hymn "fires" with no damage hit, so a cast counts when it was queued at all: Hymn sets Stamp-marked heal.
        static bool HealedAny(Scratch sc, AbilityDef a) { return a.kind == "Hymn" && sc.HealCast; }

        static Scratch Prepare(MatchState s)
        {
            var t = s.Team;
            if (t.Abilities == null) t.Abilities = new Scratch();
            var sc = t.Abilities;
            int n = s.Units.Count;
            // A loaded save's scratch may come with lists of other lengths: all four are checked (soak round two).
            if (sc.Damage == null || sc.Damage.Length < n || sc.Heal == null || sc.Stun == null || sc.Picked == null || sc.Heal.Length != sc.Damage.Length || sc.Stun.Length != sc.Damage.Length || sc.Picked.Length != sc.Damage.Length)
            {
                sc.Damage = new int[n * 2]; sc.Heal = new int[n * 2]; sc.Stun = new int[n * 2]; sc.Picked = new int[n * 2];
                sc.Stamp = 0;
            }
            System.Array.Clear(sc.Damage, 0, n);
            System.Array.Clear(sc.Heal, 0, n);
            System.Array.Clear(sc.Stun, 0, n);
            sc.HealCast = false;
            sc.PullIndex.Clear(); sc.PullTo.Clear(); sc.BlastIndex.Clear(); sc.BlastDamage.Clear();
            return sc;
        }

        // A neutral monster the caster may not hit (it is not in the jungle).
        static bool Off(Scratch sc, Unit e) { return e.Owner == Camps.Neutral && !sc.Jungle; }

        static int Scaled(int value, int bondPercent, int n)
        {
            return (int)((long)value * (100 + (long)bondPercent * n) / 100);
        }

        static int Powered(Scratch sc, int value) { return sc.Power == 0 ? value : (int)((long)value * (100 + sc.Power) / 100); }

        static void Queue(MatchState s, Scratch sc, int index, int damage)
        {
            sc.Damage[index] += Powered(sc, damage);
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
            int heal = Powered(sc, Scaled(a.heal, a.bondPercent, n));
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
            int damage = Scaled(a.damage, a.bondPercent, n), stun = Powered(sc, Scaled(a.stunTicks, a.bondPercent, n)), dealt = 0;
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

        // Lasso: the weakest enemy hero in range takes the damage, is stunned and dragged to within radius of the caster
        // (onto a walkable tile on the line between them; else onto the caster's own spot), unless a building or wall
        // stands on the way.
        static int Lasso(MatchState s, Scratch sc, Unit hu, AbilityDef a, int n)
        {
            long rangeSq = (long)a.range * a.range;
            int pick = -1;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var e = s.Units[i];
                if (!e.IsHero || e.Owner == hu.Owner || e.Hp <= 0 || Geo.DistSq(hu.Pos, e.Pos) > rangeSq) continue;
                if (pick < 0 || e.Hp < s.Units[pick].Hp || (e.Hp == s.Units[pick].Hp && e.Id < s.Units[pick].Id)) pick = i;
            }
            if (pick < 0) return 0;
            int damage = Scaled(a.damage, a.bondPercent, n);
            Queue(s, sc, pick, damage);
            int stun = Powered(sc, Scaled(a.stunTicks, a.bondPercent, n));
            if (stun > sc.Stun[pick]) sc.Stun[pick] = stun;
            var v = s.Units[pick].Pos;
            long dist = (long)System.Math.Sqrt((double)Geo.DistSq(hu.Pos, v));
            if (dist > a.radius && dist > 0)
            {
                var to = new Vec2i(hu.Pos.X + (int)((v.X - hu.Pos.X) * (long)a.radius / dist), hu.Pos.Y + (int)((v.Y - hu.Pos.Y) * (long)a.radius / dist));
                if (!Placement.Walkable(s, to.X / Geo.Tile, to.Y / Geo.Tile)) to = hu.Pos;
                // QA 2 M2: the rope does not drag across a wall or a building: no pull when the line is blocked.
                if (MovementSystem.ClearApproach(s, v, to, 0, 0))
                {
                    sc.PullIndex.Add(pick);
                    sc.PullTo.Add(to);
                }
            }
            return Powered(sc, damage);
        }

        // Demolish: the nearest enemy tower or hall within range takes the damage; enemy units within radius of the
        // point struck take splashDamage.
        static int Demolish(MatchState s, GameDefs d, Scratch sc, Unit hu, AbilityDef a, int n)
        {
            long rangeSq = (long)a.range * a.range;
            int hallDef = DefIndex.Building(d, Placement.TownHallId), pick = -1;
            long best = 0;
            Vec2i at = hu.Pos;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner == hu.Owner || b.Hp <= 0 || (b.Owner != 0 && b.Owner != 1)) continue;
                if (d.buildings[b.Def].towerDamage <= 0 && b.Def != hallDef) continue;
                var p = MovementSystem.NearestPoint(d, b, hu.Pos);
                long dist = Geo.DistSq(hu.Pos, p);
                if (dist > rangeSq || (pick >= 0 && (dist > best || (dist == best && b.Id > s.Buildings[pick].Id)))) continue;
                pick = i; best = dist; at = p;
            }
            if (pick < 0) return 0;
            int damage = Powered(sc, Scaled(a.damage, a.bondPercent, n));
            sc.BlastIndex.Add(pick);
            sc.BlastDamage.Add(damage);
            long radiusSq = (long)a.radius * a.radius;
            for (int i = 0; i < s.Units.Count && a.splashDamage > 0; i++)
            {
                var o = s.Units[i];
                if (o.Owner == hu.Owner || o.Hp <= 0 || Off(sc, o) || Geo.DistSq(at, o.Pos) > radiusSq) continue;
                Queue(s, sc, i, a.splashDamage);
            }
            return damage;
        }
    }
}
