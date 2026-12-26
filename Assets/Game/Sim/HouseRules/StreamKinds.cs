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
        /// <summary>What a people calls its own one of these buildings (it works the same); the building's own name for the others.</summary>
        public List<PeopleName> peoples;
        [NonSerialized] public string plainName; // the view's: the building's name before a people's own
    }

    [Serializable]
    public class PeopleName { public string race, name, icon; }

    /// <summary>A building whose every level makes all soldiers of its schools stronger.</summary>
    [Serializable]
    public class StreamWorkshop
    {
        public string id;
        public List<string> schools;
        public int percent;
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
        }

        static bool New(UnitDef u) { return u != null && !string.IsNullOrEmpty(u.id); }
        static bool New(BuildingDef b) { return b != null && !string.IsNullOrEmpty(b.id); }

        /// <summary>Whether the building exists only in the core game.</summary>
        internal static bool Own(GameDefs d, string id)
        {
            if (d.houseRules == null || d.houseRules.stream == null) return false;
            foreach (var k in Rules(d).kinds) if (New(k.building) && k.building.id == id) return true;
            return StreamPlaces.Own(d, id) || StreamStone.Own(d, id);
        }

        /// <summary>The first building that fits, those only the core game has among them (for the menus, before a match has added them); null for none.</summary>
        public static BuildingDef Building(GameDefs d, System.Predicate<BuildingDef> fits)
        {
            var b = d.buildings.Find(fits);
            if (b != null) return b;
            foreach (var k in Rules(d).kinds) if (New(k.building) && fits(k.building)) return k.building;
            foreach (var p in Rules(d).places.list) if (New(p.building) && fits(p.building)) return p.building;
            return null;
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
                if (!w.schools.Contains(school)) continue;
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
            Hawks(s, d);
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

        // Hawks fly over every trail a working Hawk House of the town sends to; a second house there adds none.
        static void Hawks(MatchState s, GameDefs d)
        {
            if (s.Tick % 20 != 0) return;
            s.HouseRules.Hawks.Clear();
            for (int p = 0; p < s.Players.Length; p++)
                for (int lane = 0; lane < s.Map.Lanes.Length; lane++)
                    if (HasHawks(s, d, p, lane)) HawksAlong(s, d, p, lane);
        }

        static bool HasHawks(MatchState s, GameDefs d, int player, int lane)
        {
            foreach (var post in s.HouseRules.Posts)
            {
                if (post.Lane != lane && post.Lane != s.Map.Lanes.Length) continue; // the last choice: every trail in turn
                var b = TownTech.Find(s, post.Building);
                if (b == null || b.Owner != player || !Stream.Works(d, b)) continue;
                var k = Of(d, DefIndex.Unit(d, d.buildings[b.Def].unlocksUnit));
                if (k != null && k.help == "hawk") return true;
            }
            return false;
        }

        // From the town's own end: the first hawk where the trail leaves its land, then one every hawkApart, none over a town.
        static void HawksAlong(MatchState s, GameDefs d, int player, int lane)
        {
            var way = s.Map.Lanes[lane].Waypoints;
            bool back = Lanes.Backwards(s, lane, player);
            long next = 0; // from this waypoint to the next hawk
            for (int i = 1; i < way.Length; i++)
            {
                Vec2i a = Geo.TileCenter(way[back ? way.Length - i : i - 1]), b = Geo.TileCenter(way[back ? way.Length - 1 - i : i]);
                long len = Geo.ISqrt(Geo.DistSq(a, b));
                while (next < len)
                {
                    var at = new Vec2i((int)(a.X + (b.X - a.X) * next / len), (int)(a.Y + (b.Y - a.Y) * next / len));
                    bool town = InATown(s, d, at);
                    if (!town) s.HouseRules.Hawks.Add(new Hawk { Owner = player, Pos = at });
                    next += town ? Geo.Tile : Rules(d).hawkApart;
                }
                next -= len;
            }
        }

        static bool InATown(MatchState s, GameDefs d, Vec2i at)
        {
            for (int p = 0; p < s.Map.TownHalls.Length; p++) if (Defence.InZone(s, d, p, at)) return true;
            return false;
        }
    }
}
