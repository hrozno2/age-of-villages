using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>A hero's second ability in the core game: a blow on every enemy soldier in a circle (see <see cref="StreamHeroes"/>).</summary>
    [Serializable]
    public class StreamArea
    {
        /// <summary>The hero it belongs to, its name and words, and how the view draws it.</summary>
        public string hero, name, blurb, look;
        /// <summary>Ticks between two; how far from the hero the circle's middle may be, and its radius (milli-tiles).</summary>
        public int cooldownTicks, range, radius;
        /// <summary>The hit on each soldier and what each hero level adds; the soldiers that must stand in the circle first.</summary>
        public int damage, perLevel, least;
        /// <summary>What every friend in the circle gets back (0: none).</summary>
        public int heal;
    }

    /// <summary>The hidden charges one hero lays on its trail in the core game.</summary>
    [Serializable]
    public class StreamTrapRules
    {
        public string hero, name, blurb;
        /// <summary>Ticks between two charges, the most a hero has down, and the ticks one lasts.</summary>
        public int everyTicks, most, lifeTicks;
        /// <summary>How near an enemy sets it off, how far the blast reaches (milli-tiles), its hit and what each hero level adds.</summary>
        public int trigger, radius, damage, perLevel;
        /// <summary>How far apart two of a hero's charges lie at least (milli-tiles).</summary>
        public int apart;
    }

    /// <summary>A charge on the ground; only its own side sees it.</summary>
    public sealed class HeroTrap
    {
        public int Owner, Hero, Ticks;
        public Vec2i Pos;
    }

    /// <summary>
    /// The core game's heroes: each has a second ability that hits every enemy soldier in a circle, used by itself when
    /// enough of them stand close together, so a hero clears a crowd. One hero also lays hidden charges on its trail; the
    /// first enemy that walks onto one sets it off. Heroes are never commanded, so the computer's use them alike.
    /// </summary>
    public static class StreamHeroes
    {
        /// <summary>The second ability of this hero def in the core game, or null.</summary>
        public static StreamArea AreaOf(GameDefs d, int heroDef)
        {
            var r = d.houseRules == null ? null : d.houseRules.stream;
            if (r == null || r.heroAreas == null || heroDef < 0 || d.heroes == null || heroDef >= d.heroes.Count) return null;
            foreach (var a in r.heroAreas) if (a.hero == d.heroes[heroDef].id) return a;
            return null;
        }

        /// <summary>Whether this hero def lays charges in the core game.</summary>
        public static bool LaysTraps(GameDefs d, int heroDef)
        {
            var t = d.houseRules == null || d.houseRules.stream == null ? null : d.houseRules.stream.heroTrap;
            return t != null && !string.IsNullOrEmpty(t.hero) && heroDef >= 0 && heroDef < d.heroes.Count && d.heroes[heroDef].id == t.hero;
        }

        internal static void Init(MatchState s)
        {
            s.HouseRules.HeroHelp = new int[s.Heroes.Length];
            s.HouseRules.AreaWait = new int[s.Heroes.Length];
            s.HouseRules.TrapWait = new int[s.Heroes.Length];
        }

        /// <summary>A hit in the core game: a hero's with the help of the soldiers beside it, a soldier's with a hero to lead it.</summary>
        internal static int Damage(MatchState s, GameDefs d, Unit u, int damage)
        {
            if (!Stream.On(s)) return damage;
            damage = StreamHags.Damage(s, d, u, damage);
            int percent = u.IsHero ? s.HouseRules.HeroHelp[Teams.Of(s, u).Index] : Captained(s, d, u) ? d.houseRules.stream.captainPercent : 0;
            return (int)((long)damage * (100 + percent) / 100);
        }

        /// <summary>Whether a living hero of the soldier's side leads it: near by, on its trail.</summary>
        public static bool Captained(MatchState s, GameDefs d, Unit u)
        {
            if (u.IsHero || u.Owner < 0 || u.Owner >= s.Players.Length) return false;
            long reach = (long)d.houseRules.stream.captainReach * d.houseRules.stream.captainReach;
            foreach (var h in s.Heroes)
            {
                if (h.Owner != u.Owner || h.UnitId == 0) continue;
                var hu = HeroSystem.HeroUnit(s, h);
                if (hu != null && hu.Hp > 0 && Geo.DistSq(hu.Pos, u.Pos) <= reach) return true;
            }
            return false;
        }

        // A soldier of a town hostile to the player (no monster, no hero).
        static bool EnemySoldier(MatchState s, Unit u, int player)
        {
            return !u.IsHero && u.Hp > 0 && u.Owner >= 0 && u.Owner < s.Players.Length && Sides.Hostile(s, u.Owner, player);
        }

        // Any unit of a town hostile to the player, hero or soldier.
        static bool Enemy(MatchState s, Unit u, int player)
        {
            return u.Hp > 0 && u.Owner >= 0 && u.Owner < s.Players.Length && Sides.Hostile(s, u.Owner, player);
        }

        /// <summary>Once a tick, from Stream.Step (public so the rules' tests can take one step of it alone).</summary>
        public static void Step(MatchState s, GameDefs d)
        {
            var st = s.HouseRules;
            if (st.AreaWait.Length != s.Heroes.Length) Init(s); // a save from before the heroes' second abilities
            var r = d.houseRules.stream;
            for (int i = 0; i < s.Heroes.Length; i++)
            {
                if (st.AreaWait[i] > 0) st.AreaWait[i]--;
                if (st.TrapWait[i] > 0) st.TrapWait[i]--;
                var h = s.Heroes[i];
                var hu = HeroSystem.HeroUnit(s, h);
                if (hu == null || hu.Hp <= 0 || hu.StunTicks > 0 || StreamStats.Shut(s, d, hu) || !Abilities.CanFireIn(h.Mode)) continue;
                var a = AreaOf(d, h.Def);
                if (a != null && st.AreaWait[i] == 0 && SupportSystem.HasGrit(s, d, h, StreamStats.AreaMana(d, h) * 1000) && Cast(s, d, h, hu, a)) // only with mana left for its first ability
                {
                    st.AreaWait[i] = StreamStats.Hasted(a.cooldownTicks, StreamStats.Haste(d, h));
                    SupportSystem.Of(s, h).Grit -= StreamStats.AreaMana(d, h) * 1000;
                }
                if (r.heroTrap != null && st.TrapWait[i] == 0 && LaysTraps(d, h.Def) && Lay(s, h, hu, r.heroTrap)) st.TrapWait[i] = r.heroTrap.everyTicks;
            }
            Traps(s, d, r.heroTrap);
        }

        /// <summary>The middle of the best circle for this hero: the enemy soldier in range with the most others round it, if at least `least`.</summary>
        public static bool Aim(MatchState s, GameDefs d, Unit hu, StreamArea a, out Vec2i at)
        {
            at = hu.Pos;
            long range = WeatherSystem.Aims(s, d, a.range), rangeSq = range * range, radiusSq = (long)a.radius * a.radius;
            int best = -1, bestCount = 0;
            long bestDist = 0;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var e = s.Units[i];
                if (!EnemySoldier(s, e, hu.Owner)) continue;
                long dist = Geo.DistSq(hu.Pos, e.Pos);
                if (dist > rangeSq) continue;
                int count = 0;
                for (int k = 0; k < s.Units.Count; k++)
                    if (EnemySoldier(s, s.Units[k], hu.Owner) && Geo.DistSq(e.Pos, s.Units[k].Pos) <= radiusSq) count++;
                if (best >= 0 && (count < bestCount || (count == bestCount && dist >= bestDist))) continue;
                best = i; bestCount = count; bestDist = dist;
            }
            if (best < 0 || bestCount < Math.Max(1, a.least)) return false;
            at = s.Units[best].Pos;
            return true;
        }

        static bool Cast(MatchState s, GameDefs d, HeroState h, Unit hu, StreamArea a)
        {
            if (!Aim(s, d, hu, a, out var at)) return false;
            int bonus = StreamStats.AbilityBonus(s, d, h);
            Blast(s, d, hu.Owner, at, a.radius, a.damage + a.perLevel * (h.Level - 1) + bonus, false, hu);
            if (a.heal > 0)
            {
                long radiusSq = (long)a.radius * a.radius;
                foreach (var u in s.Units)
                    if (u.Hp > 0 && u.Owner == hu.Owner && Geo.DistSq(at, u.Pos) <= radiusSq) StreamStats.Heal(s, d, u, a.heal + bonus);
            }
            s.HouseRules.Add(new HouseRuleEvent { Tick = s.Tick, Kind = HouseRuleEventKind.HeroArea, Player = hu.Owner, Hero = h.Index, At = at });
            return true;
        }

        // Every enemy in the circle takes the hit: soldiers only, or heroes too.
        static void Blast(MatchState s, GameDefs d, int player, Vec2i at, int radius, int damage, bool heroes, Unit by)
        {
            long radiusSq = (long)radius * radius;
            foreach (var u in s.Units)
            {
                if (!(heroes ? Enemy(s, u, player) : EnemySoldier(s, u, player)) || Geo.DistSq(at, u.Pos) > radiusSq) continue;
                u.Hp -= StreamStats.Hit(s, d, by, u, damage, HitFrom.Ability);
                if (u.IsHero && by != null) KillCredit.NoteHit(s, by, u);
            }
        }

        // A charge goes down where the hero stands, when no enemy is near and none of its own lies close.
        static bool Lay(MatchState s, HeroState h, Unit hu, StreamTrapRules t)
        {
            int mine = 0;
            long apartSq = (long)t.apart * t.apart, clearSq = (long)t.radius * t.radius;
            foreach (var k in s.HouseRules.Traps)
            {
                if (k.Hero != h.Index) continue;
                mine++;
                if (Geo.DistSq(k.Pos, hu.Pos) < apartSq) return false;
            }
            if (mine >= t.most || hu.Lane < 0 || hu.Lane >= s.Map.Lanes.Length) return false;
            foreach (var u in s.Units) if (Enemy(s, u, hu.Owner) && Geo.DistSq(u.Pos, hu.Pos) <= clearSq) return false;
            s.HouseRules.Traps.Add(new HeroTrap { Owner = hu.Owner, Hero = h.Index, Ticks = t.lifeTicks, Pos = hu.Pos });
            return true;
        }

        // Charges age; the first enemy within trigger of one sets it off, and it is gone.
        static void Traps(MatchState s, GameDefs d, StreamTrapRules t)
        {
            var list = s.HouseRules.Traps;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var k = list[i];
                bool hit = false;
                long triggerSq = (long)t.trigger * t.trigger;
                foreach (var u in s.Units) if (Enemy(s, u, k.Owner) && Geo.DistSq(u.Pos, k.Pos) <= triggerSq) { hit = true; break; }
                if (hit)
                {
                    var h = k.Hero >= 0 && k.Hero < s.Heroes.Length ? s.Heroes[k.Hero] : null;
                    int level = h != null ? h.Level : 1;
                    int bonus = h != null ? StreamStats.AbilityBonus(s, d, h) : 0;
                    Blast(s, d, k.Owner, k.Pos, t.radius, t.damage + t.perLevel * (level - 1) + bonus, true, h != null ? HeroSystem.HeroUnit(s, h) : null);
                    s.HouseRules.Add(new HouseRuleEvent { Tick = s.Tick, Kind = HouseRuleEventKind.TrapBlast, Player = k.Owner, Hero = k.Hero, At = k.Pos });
                    list.RemoveAt(i);
                    continue;
                }
                if (--k.Ticks <= 0) list.RemoveAt(i);
            }
        }

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            var st = s.HouseRules;
            foreach (int n in st.HeroHelp) h.Add(n);
            foreach (int w in st.AreaWait) h.Add(w);
            foreach (int w in st.TrapWait) h.Add(w);
            h.Add(st.Traps.Count);
            foreach (var k in st.Traps) { h.Add(k.Owner); h.Add(k.Hero); h.Add(k.Ticks); h.Add(k.Pos.X); h.Add(k.Pos.Y); }
        }
    }
}
