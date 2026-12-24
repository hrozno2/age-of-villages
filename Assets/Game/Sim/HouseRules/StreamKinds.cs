using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>One kind of soldier in the core game: who makes it, what strengthens it and which heroes it helps.</summary>
    [Serializable]
    public class StreamKind
    {
        public string unit;
        /// <summary>body, magic or help: the workshop that strengthens it.</summary>
        public string school;
        /// <summary>Ticks between two of them; 0 takes stream.everyTicks.</summary>
        public int everyTicks;
        /// <summary>heal (mends the most hurt friend), hawk (flies out hawks), ammo or grit (damage or mana for heroes near by); empty for a fighter.</summary>
        public string help;
        /// <summary>It flies: only what shoots from afar can hit it.</summary>
        public bool flies;
        /// <summary>The hero roles it makes stronger while it walks beside them.</summary>
        public List<string> heroes;
        /// <summary>What it does, for the building's card.</summary>
        public string text;
        /// <summary>For a kind the normal game does not have: its stats, its building and the models both borrow.</summary>
        public UnitDef soldier;
        public BuildingDef building;
        public string look;
    }

    /// <summary>A building whose every level makes all soldiers of one school stronger.</summary>
    [Serializable]
    public class StreamWorkshop
    {
        public string id, school, look;
        public int percent;
        public BuildingDef building;
    }

    /// <summary>A hawk in the air: it sees round it.</summary>
    public sealed class Hawk
    {
        public int Owner;
        public Vec2i Pos;
    }

    /// <summary>The core game's kinds of soldiers (see <see cref="Stream"/>).</summary>
    public static class StreamKinds
    {
        static StreamRules Rules(GameDefs d) { return d.houseRules.stream; }

        /// <summary>Adds the kinds' own units and buildings to the defs: only for a match that plays the core game.</summary>
        internal static void Extend(GameDefs d)
        {
            var r0 = Rules(d);
            if (!r0.boosted && d.heroes != null) // the core game: heroes' abilities do more (once for these defs)
            {
                r0.boosted = true;
                foreach (var h in d.heroes) if (h.ability != null) { h.ability.damage = h.ability.damage * r0.abilityPercent / 100; h.ability.heal = h.ability.heal * r0.abilityPercent / 100; }
            }
            foreach (var k in Rules(d).kinds)
            {
                if (New(k.soldier) && DefIndex.Unit(d, k.soldier.id) < 0) d.units.Add(k.soldier);
                if (New(k.building) && DefIndex.Building(d, k.building.id) < 0) d.buildings.Add(k.building);
            }
            foreach (var w in Rules(d).workshops) if (New(w.building) && DefIndex.Building(d, w.building.id) < 0) d.buildings.Add(w.building);
        }

        static bool New(UnitDef u) { return u != null && !string.IsNullOrEmpty(u.id); }
        static bool New(BuildingDef b) { return b != null && !string.IsNullOrEmpty(b.id); }

        /// <summary>Whether the building exists only in the core game.</summary>
        internal static bool Own(GameDefs d, string id)
        {
            if (d.houseRules == null || d.houseRules.stream == null) return false;
            foreach (var k in Rules(d).kinds) if (New(k.building) && k.building.id == id) return true;
            foreach (var w in Rules(d).workshops) if (New(w.building) && w.building.id == id) return true;
            return StreamPlaces.Own(d, id);
        }

        /// <summary>The kind of this unit def, or null.</summary>
        public static StreamKind Of(GameDefs d, int unit)
        {
            if (unit < 0 || unit >= d.units.Count) return null;
            var r = Rules(d);
            if (r.byUnit == null || r.byUnit.Length != d.units.Count)
            {
                var by = new StreamKind[d.units.Count];
                foreach (var k in r.kinds) { int i = DefIndex.Unit(d, k.unit); if (i >= 0) by[i] = k; }
                r.byUnit = by;
            }
            return r.byUnit[unit];
        }

        internal static StreamKind Of(GameDefs d, Unit u) { return u.IsHero || u.Owner == Camps.Neutral ? null : Of(d, u.Def); }

        /// <summary>Whether the soldier helps instead of fighting: it keeps its distance and does no damage.</summary>
        internal static bool Helps(MatchState s, GameDefs d, Unit u)
        {
            if (!Stream.On(s)) return false;
            var k = Of(d, u);
            return k != null && !string.IsNullOrEmpty(k.help);
        }

        /// <summary>Whether this attacker cannot reach the target because it flies.</summary>
        internal static bool OutOfReach(MatchState s, GameDefs d, UnitDef attacker, Unit target)
        {
            if (!Stream.On(s) || attacker.range >= Rules(d).shootsUp) return false;
            var k = Of(d, target);
            return k != null && k.flies;
        }

        /// <summary>Percent the player's workshops add to this school: each working one gives its percent for every level.</summary>
        public static int SchoolPercent(MatchState s, GameDefs d, int player, string school)
        {
            int percent = 0;
            foreach (var w in Rules(d).workshops)
            {
                if (w.school != school) continue;
                foreach (var b in s.Buildings)
                    if (b.Owner == player && d.buildings[b.Def].id == w.id && Stream.Works(d, b)) percent = Math.Max(percent, w.percent * TownTech.Level(s, b));
            }
            return percent;
        }

        // ---- The helpers, every stream.helpEveryTicks ----

        internal static void Step(MatchState s, GameDefs d)
        {
            var r = Rules(d);
            var st = s.HouseRules;
            Hawks(s, d, r, st);
            if (s.Tick % r.helpEveryTicks != 0) return;
            long near = (long)r.helpReach * r.helpReach;
            for (int i = 0; i < st.HeroHelp.Length; i++) st.HeroHelp[i] = 0;
            foreach (var u in s.Units)
            {
                if (u.Hp <= 0) continue;
                var k = Of(d, u);
                if (k == null) continue;
                if (k.help == "heal") Heal(s, d, u, near);
                foreach (var h in s.Heroes)
                {
                    if (h.Owner != u.Owner || h.UnitId == 0) continue;
                    bool his = k.heroes != null && k.heroes.Contains(RoleOf(s, d, h));
                    if (!his && k.help != "ammo" && k.help != "grit") continue;
                    var hu = HeroSystem.HeroUnit(s, h);
                    if (hu == null || hu.Hp <= 0 || Geo.DistSq(hu.Pos, u.Pos) > near) continue;
                    if (his) st.HeroHelp[h.Index] += r.helpPercent;
                    if (k.help == "ammo") st.HeroHelp[h.Index] += r.ammoPercent;
                    if (k.help == "grit" && s.Support != null && h.Index < s.Support.Heroes.Length) s.Support.Heroes[h.Index].Grit += r.gritMilli;
                }
            }
            for (int i = 0; i < st.HeroHelp.Length; i++) st.HeroHelp[i] = Math.Min(st.HeroHelp[i], r.helpMost);
        }

        static string RoleOf(MatchState s, GameDefs d, HeroState h) { return d.heroes[h.Def].role; }

        static void Heal(MatchState s, GameDefs d, Unit medic, long near)
        {
            Unit worst = null;
            foreach (var u in s.Units)
            {
                if (u.Owner != medic.Owner || u == medic || u.Hp <= 0 || u.Hp >= u.MaxHp || Geo.DistSq(u.Pos, medic.Pos) > near) continue;
                if (worst == null || (long)u.Hp * worst.MaxHp < (long)worst.Hp * u.MaxHp) worst = u;
            }
            if (worst != null) StreamStats.Heal(s, d, worst, medic.Damage);
        }

        // Every working Hawk House has a hawk at every hawkApart of its trail, outside the towns.
        static void Hawks(MatchState s, GameDefs d, StreamRules r, HouseRuleState st)
        {
            if (s.Tick % 20 != 0) return;
            st.Hawks.Clear();
            foreach (var post in st.Posts)
            {
                var b = s.Buildings.Find(x => x.Id == post.Building);
                if (!Stream.Works(d, b)) continue;
                var k = r.kinds.Find(x => x.unit == d.buildings[b.Def].unlocksUnit);
                if (k == null || k.help != "hawk") continue;
                for (int lane = 0; lane < s.Map.Lanes.Length; lane++)
                    if (post.Lane == lane || post.Lane == s.Map.Lanes.Length) HawksAlong(s, d, r, st, b.Owner, s.Map.Lanes[lane].Waypoints);
            }
        }

        static void HawksAlong(MatchState s, GameDefs d, StreamRules r, HouseRuleState st, int owner, TilePos[] way)
        {
            long apart = (long)r.hawkApart * r.hawkApart;
            for (int i = 0; i + 1 < way.Length; i++)
            {
                Vec2i a = Geo.TileCenter(way[i]), b = Geo.TileCenter(way[i + 1]);
                long len = ObjectiveSystem.ISqrt(Geo.DistSq(a, b));
                for (long k = 0; k < len; k += Geo.Tile)
                {
                    var at = new Vec2i((int)(a.X + (b.X - a.X) * k / len), (int)(a.Y + (b.Y - a.Y) * k / len));
                    if (st.Hawks.Exists(h => h.Owner == owner && Geo.DistSq(h.Pos, at) < apart) || InATown(s, d, at)) continue;
                    st.Hawks.Add(new Hawk { Owner = owner, Pos = at });
                }
            }
        }

        static bool InATown(MatchState s, GameDefs d, Vec2i at)
        {
            for (int p = 0; p < s.Map.TownHalls.Length; p++) if (Defence.InZone(s, d, p, at)) return true;
            return false;
        }
    }
}
