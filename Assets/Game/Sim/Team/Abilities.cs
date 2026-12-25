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
            /// <summary>The core game (see StreamStats): what the caster's items add to each hit and healing, and what the cast did after resists.</summary>
            [NotSaved] public int Bonus, Landed;
            /// <summary>How far the caster can aim it now.</summary>
            [NotSaved] public long Range;
            /// <summary>Hero paths round: the caster's signature (null for none), its unit index, and the stun every
            /// hit of an ability without its own stun gives.</summary>
            [NotSaved] public SigMods Mods;
            public int Caster, StunAll;
            /// <summary>Hero paths round: heroes whose cast may give back its cooldown on a kill (hero index, hit unit index).</summary>
            public readonly System.Collections.Generic.List<int> ResetHero = new System.Collections.Generic.List<int>(),
                ResetHit = new System.Collections.Generic.List<int>();
            public int Second;
            /// <summary>Lasso pulls (unit index, where to) and Demolish blasts (building index, damage), this tick.</summary>
            public readonly System.Collections.Generic.List<int> PullIndex = new System.Collections.Generic.List<int>(),
                BlastIndex = new System.Collections.Generic.List<int>(), BlastDamage = new System.Collections.Generic.List<int>();
            public readonly System.Collections.Generic.List<Vec2i> PullTo = new System.Collections.Generic.List<Vec2i>();
        }

        internal static void Fire(MatchState s, GameDefs d)
        {
            if (s.Map.Lanes == null || s.Map.Lanes.Length == 0 || d.heroes == null) return;
            var sc = Prepare(s);
            if (s.Shop != null) s.Shop.Casts.Clear();
            bool any = false, stats = StreamStats.On(s, d);
            for (int i = 0; i < s.Heroes.Length; i++)
            {
                var h = s.Heroes[i];
                var t = TeamSystem.Of(s, h);
                var hu = HeroSystem.HeroUnit(s, h);
                if (t == null || hu == null || hu.Hp <= 0 || hu.StunTicks > 0 || t.AbilityCooldown > 0 || StreamStats.Shut(s, d, hu)) continue;
                if (!CanFireIn(h.Mode) || h.Def < 0 || h.Def >= d.heroes.Count) continue;
                if (!SupportSystem.HasGrit(s, d, h)) continue; // support round: no grit, no ability
                var a = d.heroes[h.Def].ability;
                if (a == null) continue;
                // Hero paths round: the signature changes the ability's numbers and adds its own touches.
                sc.Mods = s.Shop != null && s.Shop.Players.Length > 0 ? Signatures.Mods(s, d, h) : null;
                if (sc.Mods != null)
                {
                    a = sc.Mods.Ability;
                    sc.Caster = s.Units.IndexOf(hu);
                }
                sc.StunAll = sc.Mods != null && a.kind != "Stun" && a.kind != "Lasso" ? a.stunTicks : 0;
                sc.Second = 0;
                int n = a.bondCap > 0 ? Bonds.CountNear(s, d, h, hu, a.bondCap) : 0;
                sc.HitCount = 0;
                sc.HealCast = false;
                sc.Jungle = h.Mode == HeroMode.Jungle;
                sc.Power = TeamComps.Percent(s, h.Owner, TeamComps.AbilityPower);
                sc.Power += TownPlan.HeroPercent(s, h, TownPlan.AbilityPower); // loop-town: likes, sidequest, sets
                sc.Bonus = StreamStats.AbilityBonus(s, d, h);
                sc.Landed = 0;
                sc.Range = WeatherSystem.Aims(s, d, a.range);
                int dealt = 0;
                switch (a.kind)
                {
                    case "Burst": dealt = Burst(s, d, sc, hu, a, n); break;
                    case "Hymn": dealt = Hymn(s, d, sc, hu, a, n); break;
                    case "Chain": dealt = Chain(s, d, sc, hu, a, n); break;
                    case "Stun": dealt = StunBlast(s, d, sc, hu, a, n); break;
                    case "Ambush": dealt = Ambush(s, d, sc, hu, a, t, n); break;
                    case "Lasso": dealt = Lasso(s, d, sc, hu, a, n); break;
                    case "Demolish": dealt = Demolish(s, d, sc, hu, a, n); break;
                }
                if (sc.HitCount == 0 && dealt == 0 && !HealedAny(sc, a)) continue;
                any = true;
                t.AbilityCooldown = TeamComps.Cooldown(s, h.Owner, stats ? StreamStats.Hasted(a.cooldownTicks, StreamStats.Haste(d, h)) : ShopSystem.AbilityCooldown(d, h, a.cooldownTicks));
                t.AbilityCooldown = TownPlan.Haste(s, h, t.AbilityCooldown); // loop-town: likes, sidequest
                SupportSystem.SpendGrit(s, d, h);
                TeamSystem.NoteDealt(s, hu, stats ? sc.Landed : dealt);
                if (sc.Mods != null)
                {
                    Signatures.AfterCast(s, d, h, hu, sc.Mods);
                    s.Shop.Casts.Add(new SigCast { Hero = h.Index, Stage = sc.Mods.Stage, Second = sc.Second });
                    if (sc.Mods.ResetOnKill > 0)
                        for (int k = 0; k < sc.HitCount; k++) { sc.ResetHero.Add(i); sc.ResetHit.Add(sc.Hit[k]); }
                }
                for (int k = 0; k < sc.HitCount; k++)
                {
                    var victim = s.Units[sc.Hit[k]];
                    if (victim.IsHero) CombatSystem.MarkForTowers(s, d, hu, victim);
                }
            }
            // Between ticks the scratch is as a new match has it (it is saved with the match): a hit list grown by a
            // wide cast goes back to its first size, and no signature stays attached.
            if (sc.Hit.Length != 8) sc.Hit = new int[8];
            sc.Mods = null;
            if (!any) return;

            TownPlan.Soften(s, sc.Damage); // loop-town: heroes' HeroTough
            Signatures.Soften(s, sc.Damage); // hero paths round: Armor buffs
            for (int i = 0; i < s.Units.Count; i++) s.Units[i].Hp -= sc.Damage[i];
            // Hero paths round: a cast that killed gives back part of its cooldown (ResetOnKill).
            for (int k = 0; k < sc.ResetHero.Count; k++)
            {
                if (sc.ResetHero[k] < 0 || s.Units[sc.ResetHit[k]].Hp > 0) continue;
                var rh = s.Heroes[sc.ResetHero[k]];
                var rt = TeamSystem.Of(s, rh);
                var rm = Signatures.Mods(s, d, rh);
                if (rt == null || rm == null) continue;
                rt.AbilityCooldown = (int)((long)rt.AbilityCooldown * (100 - System.Math.Min(100, rm.ResetOnKill)) / 100);
                for (int j = k + 1; j < sc.ResetHero.Count; j++) if (sc.ResetHero[j] == sc.ResetHero[k]) sc.ResetHero[j] = -1;
            }
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (sc.Heal[i] > 0 && u.Hp > 0) StreamStats.Heal(s, d, u, sc.Heal[i]);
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
                b.Hp -= Stream.On(s) ? CombatSystem.StructureTakes(s, d, b, DefIndex.Building(d, Placement.TownHallId), dmg) : LaneSystem.StructureDamage(s, d, b, dmg);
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
            sc.ResetHero.Clear(); sc.ResetHit.Clear(); sc.Mods = null;
            return sc;
        }

        // A neutral monster the caster may not hit (it is not in the jungle).
        static bool Off(Scratch sc, Unit e) { return e.Owner == Camps.Neutral && !sc.Jungle; }

        static int Scaled(int value, int bondPercent, int n)
        {
            return (int)((long)value * (100 + (long)bondPercent * n) / 100);
        }

        static int Powered(Scratch sc, int value) { return sc.Power == 0 ? value : (int)((long)value * (100 + sc.Power) / 100); }

        // Queues one hit; false when it did nothing at all (a spell shield, a stasis), and then it stuns nobody either.
        static bool Queue(MatchState s, GameDefs d, Scratch sc, Unit hu, int index, int damage)
        {
            var m = sc.Mods;
            bool first = sc.HitCount == 0;
            damage += sc.Bonus;
            // Hero paths round: first-hit bonus and stun, bonus on heroes, the stun of an ability without its own, and the
            // caster's heal per hit.
            if (m != null && first && m.FirstHit > 0) damage = (int)((long)damage * (100 + m.FirstHit) / 100);
            if (m != null && m.VsHeroes > 0 && s.Units[index].IsHero) damage = (int)((long)damage * (100 + m.VsHeroes) / 100);
            damage = Powered(sc, damage);
            int hit = StreamStats.Hit(s, d, hu, s.Units[index], damage, HitFrom.Ability);
            sc.Damage[index] += hit;
            sc.Landed += hit;
            if (sc.HitCount == sc.Hit.Length) System.Array.Resize(ref sc.Hit, sc.Hit.Length * 2);
            sc.Hit[sc.HitCount++] = index;
            if (hit <= 0 && damage > 0) return false;
            if (m == null) return true;
            int stun = sc.StunAll > 0 ? Powered(sc, sc.StunAll) : 0;
            if (first && m.FirstStun > stun) stun = m.FirstStun;
            if (stun > sc.Stun[index]) sc.Stun[index] = stun;
            if (m.HealOnHit > 0 && sc.Caster >= 0) sc.Heal[sc.Caster] += (int)((long)s.Units[sc.Caster].MaxHp * m.HealOnHit / 100);
            return true;
        }

        static void QueueBlast(MatchState s, GameDefs d, Scratch sc, Unit hu, int building, int damage)
        {
            if (Stream.On(s)) damage = LaneSystem.LoneHeroDamage(s, d, hu, s.Buildings[building], damage); // one road: a keg needs soldiers beside it too
            damage = StreamStats.HitBuilding(s, d, hu, s.Buildings[building], damage, HitFrom.Ability);
            sc.BlastIndex.Add(building);
            sc.BlastDamage.Add(damage);
            sc.Landed += damage;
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
                if (!Sides.Hostile(s, e.Owner, owner) || e.Hp <= 0 || Off(sc, e)) continue;
                if (skipPicked && sc.Picked[i] == sc.Stamp) continue;
                long dist = Geo.DistSq(from, e.Pos);
                if (dist > maxSq) continue;
                if (best >= 0 && (dist > bestDist || (dist == bestDist && e.Id > s.Units[best].Id))) continue;
                best = i; bestDist = dist;
            }
            return best;
        }

        static int Burst(MatchState s, GameDefs d, Scratch sc, Unit hu, AbilityDef a, int n)
        {
            int damage = Scaled(a.damage, a.bondPercent, n), dealt = 0;
            sc.Stamp++;
            for (int k = 0; k < a.targets; k++)
            {
                int i = NearestEnemy(s, sc, hu.Owner, hu.Pos, sc.Range, true);
                if (i < 0) break;
                sc.Picked[i] = sc.Stamp;
                Queue(s, d, sc, hu, i, damage);
                dealt += damage;
            }
            return dealt;
        }

        static int Chain(MatchState s, GameDefs d, Scratch sc, Unit hu, AbilityDef a, int n)
        {
            int total = a.targets + a.bondExtraTargets * n, dealt = 0;
            sc.Stamp++;
            var from = hu.Pos;
            long reach = sc.Range;
            for (int k = 0; k < total; k++)
            {
                int i = NearestEnemy(s, sc, hu.Owner, from, reach, true);
                if (i < 0) break;
                sc.Picked[i] = sc.Stamp;
                Queue(s, d, sc, hu, i, a.damage);
                dealt += a.damage;
                from = s.Units[i].Pos;
                reach = a.radius;
            }
            return dealt;
        }

        static int Hymn(MatchState s, GameDefs d, Scratch sc, Unit hu, AbilityDef a, int n)
        {
            long radiusSq = (long)a.radius * a.radius;
            bool hurt = false;
            for (int i = 0; i < s.Units.Count && !hurt; i++)
            {
                var u = s.Units[i];
                hurt = !Sides.Hostile(s, u.Owner, hu.Owner) && u.Hp > 0 && Geo.DistSq(hu.Pos, u.Pos) <= radiusSq
                    && (long)u.Hp * 100 < (long)u.MaxHp * a.belowPercent;
            }
            if (!hurt) return 0;
            int heal = Powered(sc, Scaled(a.heal, a.bondPercent, n) + sc.Bonus);
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (!Sides.Hostile(s, u.Owner, hu.Owner) && u.Hp > 0 && Geo.DistSq(hu.Pos, u.Pos) <= radiusSq) sc.Heal[i] += heal;
            }
            sc.HealCast = true;
            return 0;
        }

        // Hero paths round: the nearest enemy tower or hall within range (as Demolish picks), for a blast with no troops.
        static bool NearestStructure(MatchState s, GameDefs d, Unit hu, long range, out Vec2i at)
        {
            at = hu.Pos;
            int hallDef = DefIndex.Building(d, Placement.TownHallId), pick = -1;
            long best = 0, rangeSq = range * range;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (!Sides.Hostile(s, b.Owner, hu.Owner) || b.Hp <= 0 || b.Owner < 0 || b.Owner >= s.Players.Length) continue;
                if (d.buildings[b.Def].towerDamage <= 0 && b.Def != hallDef) continue;
                var p = MovementSystem.NearestPoint(d, b, hu.Pos);
                long dist = Geo.DistSq(hu.Pos, p);
                if (dist > rangeSq || (pick >= 0 && (dist > best || (dist == best && b.Id > s.Buildings[pick].Id)))) continue;
                pick = i; best = dist; at = p;
            }
            return pick >= 0;
        }

        static int StunBlast(MatchState s, GameDefs d, Scratch sc, Unit hu, AbilityDef a, int n)
        {
            long rangeSq = sc.Range * sc.Range, radiusSq = (long)a.radius * a.radius;
            int centre = -1, bestCount = 0;
            long bestDist = 0;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var e = s.Units[i];
                if (!Sides.Hostile(s, e.Owner, hu.Owner) || e.Hp <= 0 || Off(sc, e)) continue;
                long dist = Geo.DistSq(hu.Pos, e.Pos);
                if (dist > rangeSq) continue;
                int count = 0;
                for (int k = 0; k < s.Units.Count; k++)
                {
                    var o = s.Units[k];
                    if (Sides.Hostile(s, o.Owner, hu.Owner) && o.Hp > 0 && !Off(sc, o) && Geo.DistSq(e.Pos, o.Pos) <= radiusSq) count++;
                }
                bool better = centre < 0 || count > bestCount
                    || (count == bestCount && (dist < bestDist || (dist == bestDist && e.Id < s.Units[centre].Id)));
                if (better) { centre = i; bestCount = count; bestDist = dist; }
            }
            int vsBuildings = sc.Mods != null ? sc.Mods.VsBuildings : 0;
            Vec2i at;
            if (centre >= 0) at = s.Units[centre].Pos;
            else if (vsBuildings <= 0 || !NearestStructure(s, d, hu, sc.Range, out at)) return 0;
            int damage = Scaled(a.damage, a.bondPercent, n), stun = Powered(sc, Scaled(a.stunTicks, a.bondPercent, n)), dealt = 0;
            // Hero paths round (Rockfall): the blast also strikes enemy buildings in its radius, harder.
            if (vsBuildings > 0)
                for (int i = 0; i < s.Buildings.Count; i++)
                {
                    var b = s.Buildings[i];
                    if (!Sides.Hostile(s, b.Owner, hu.Owner) || b.Hp <= 0 || b.Owner < 0 || b.Owner >= s.Players.Length) continue;
                    if (Geo.DistSq(at, MovementSystem.NearestPoint(d, b, at)) > radiusSq) continue;
                    int hit = Powered(sc, (int)((long)(damage + sc.Bonus) * (100 + vsBuildings) / 100));
                    QueueBlast(s, d, sc, hu, i, hit);
                    dealt += hit;
                }
            for (int i = 0; i < s.Units.Count; i++)
            {
                var o = s.Units[i];
                if (!Sides.Hostile(s, o.Owner, hu.Owner) || o.Hp <= 0 || Off(sc, o) || Geo.DistSq(at, o.Pos) > radiusSq) continue;
                bool took = Queue(s, d, sc, hu, i, damage);
                dealt += damage;
                if (took && stun > sc.Stun[i]) sc.Stun[i] = stun;
            }
            return dealt;
        }

        static int Ambush(MatchState s, GameDefs d, Scratch sc, Unit hu, AbilityDef a, TeamHero t, int n)
        {
            if (t.QuietTicks < a.quietTicks) return 0;
            long rangeSq = sc.Range * sc.Range;
            int hero = -1, any = -1;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var e = s.Units[i];
                if (!Sides.Hostile(s, e.Owner, hu.Owner) || e.Hp <= 0 || Off(sc, e) || Geo.DistSq(hu.Pos, e.Pos) > rangeSq) continue;
                if (any < 0 || e.Hp < s.Units[any].Hp || (e.Hp == s.Units[any].Hp && e.Id < s.Units[any].Id)) any = i;
                if (e.IsHero && (hero < 0 || e.Hp < s.Units[hero].Hp || (e.Hp == s.Units[hero].Hp && e.Id < s.Units[hero].Id))) hero = i;
            }
            int pick = hero >= 0 ? hero : any;
            if (pick < 0) return 0;
            int damage = Scaled(a.damage, a.bondPercent, n);
            Queue(s, d, sc, hu, pick, damage);
            return damage;
        }

        // Lasso: the weakest enemy hero in range takes the damage, is stunned and dragged to within radius of the caster
        // (onto a walkable tile on the line between them; else onto the caster's own spot), unless a building or wall
        // stands on the way.
        static int Lasso(MatchState s, GameDefs d, Scratch sc, Unit hu, AbilityDef a, int n)
        {
            long rangeSq = sc.Range * sc.Range;
            int pick = -1;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var e = s.Units[i];
                if (!e.IsHero || !Sides.Hostile(s, e.Owner, hu.Owner) || e.Hp <= 0 || Geo.DistSq(hu.Pos, e.Pos) > rangeSq) continue;
                if (pick < 0 || e.Hp < s.Units[pick].Hp || (e.Hp == s.Units[pick].Hp && e.Id < s.Units[pick].Id)) pick = i;
            }
            if (pick < 0) return 0;
            int damage = Scaled(a.damage, a.bondPercent, n);
            bool took = Queue(s, d, sc, hu, pick, damage);
            int stun = Powered(sc, Scaled(a.stunTicks, a.bondPercent, n));
            if (took && stun > sc.Stun[pick]) sc.Stun[pick] = stun;
            int extra = sc.Mods != null ? sc.Mods.ExtraTarget : 0;
            int total = Powered(sc, damage);
            if (extra > 0)
            {
                // Hero paths round (Lasso Hand): the rope jumps to a second target, the next weakest enemy hero in range,
                // else the nearest other enemy; at extra percent of the damage and stun, pulled too at 100.
                int second = -1;
                for (int i = 0; i < s.Units.Count; i++)
                {
                    var e = s.Units[i];
                    if (i == pick || !e.IsHero || !Sides.Hostile(s, e.Owner, hu.Owner) || e.Hp <= 0 || Geo.DistSq(hu.Pos, e.Pos) > rangeSq) continue;
                    if (second < 0 || e.Hp < s.Units[second].Hp || (e.Hp == s.Units[second].Hp && e.Id < s.Units[second].Id)) second = i;
                }
                if (second < 0)
                {
                    sc.Stamp++;
                    sc.Picked[pick] = sc.Stamp;
                    second = NearestEnemy(s, sc, hu.Owner, hu.Pos, sc.Range, true);
                }
                if (second >= 0)
                {
                    int d2 = (int)((long)damage * extra / 100);
                    bool hit2 = Queue(s, d, sc, hu, second, d2);
                    total += Powered(sc, d2);
                    int st2 = (int)((long)stun * extra / 100);
                    if (hit2 && st2 > sc.Stun[second]) sc.Stun[second] = st2;
                    sc.Second = s.Units[second].Id;
                    if (hit2 && extra >= 100) Pull(s, sc, hu, a, second);
                }
            }
            if (took) Pull(s, sc, hu, a, pick);
            return total;
        }

        static void Pull(MatchState s, Scratch sc, Unit hu, AbilityDef a, int pick)
        {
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
        }

        // Demolish: the nearest enemy tower or hall within range takes the damage; enemy units within radius of the
        // point struck take splashDamage.
        static int Demolish(MatchState s, GameDefs d, Scratch sc, Unit hu, AbilityDef a, int n)
        {
            long rangeSq = sc.Range * sc.Range;
            int hallDef = DefIndex.Building(d, Placement.TownHallId), pick = -1;
            long best = 0;
            Vec2i at = hu.Pos;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (!Sides.Hostile(s, b.Owner, hu.Owner) || b.Hp <= 0 || b.Owner < 0 || b.Owner >= s.Players.Length) continue;
                if (d.buildings[b.Def].towerDamage <= 0 && b.Def != hallDef) continue;
                var p = MovementSystem.NearestPoint(d, b, hu.Pos);
                long dist = Geo.DistSq(hu.Pos, p);
                if (dist > rangeSq || (pick >= 0 && (dist > best || (dist == best && b.Id > s.Buildings[pick].Id)))) continue;
                pick = i; best = dist; at = p;
            }
            if (pick < 0) return 0;
            int damage = Powered(sc, Scaled(a.damage, a.bondPercent, n) + sc.Bonus);
            if (sc.Mods != null && sc.Mods.VsBuildings > 0) damage = (int)((long)damage * (100 + sc.Mods.VsBuildings) / 100); // hero paths round
            QueueBlast(s, d, sc, hu, pick, damage);
            long radiusSq = (long)a.radius * a.radius;
            for (int i = 0; i < s.Units.Count && a.splashDamage > 0; i++)
            {
                var o = s.Units[i];
                if (!Sides.Hostile(s, o.Owner, hu.Owner) || o.Hp <= 0 || Off(sc, o) || Geo.DistSq(at, o.Pos) > radiusSq) continue;
                Queue(s, d, sc, hu, i, a.splashDamage);
            }
            return damage;
        }
    }
}
