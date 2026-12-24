using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// The wells: buildings a hero walks up to for a strong effect at once, after which the building recharges. Town
    /// wells stand on main street, in few places; the small ones stand by the lane towers.
    /// </summary>
    [Serializable]
    public class WellRules
    {
        /// <summary>Main street's places at hall tier 1, 2, 3, and how many of one kind a town may have.</summary>
        public List<int> placesByTier;
        public int perKind;
        /// <summary>Posts an outer and an inner lane tower have room for, and how far from the tower they may stand, in tiles.</summary>
        public int outerPlaces, innerPlaces, towerReach;
        /// <summary>A hero stops looking for a well it has not reached after this many ticks, until it next leaves every well's range.</summary>
        public int seekTicks;
        /// <summary>A hero turns to a healing well below this percent of health or grit (the core game's mana), and drinks its bottle below drinkHpPercent.</summary>
        public int seekHpPercent, seekGritPercent, drinkHpPercent;
        public int botFromTicks, botTowerFromTicks;
        /// <summary>The town foreman (<see cref="TownForeman"/>) leaves this much wood and gold in stock, and waits while enemies stand within this many tiles of the tower.</summary>
        public int foremanWood, foremanGold, foremanClear;
        public List<WellDef> kinds;
    }

    /// <summary>One kind of well. Each list has a number per building level (the last one holds for higher levels); a missing list means it does not do that.</summary>
    [Serializable]
    public class WellDef
    {
        public BuildingDef building;
        /// <summary>True: a small post by a lane tower. False: a main street building.</summary>
        public bool byTower;
        /// <summary>One line for the build bar.</summary>
        public string text;
        /// <summary>A hero this near uses it, and one this near that needs it walks to it (milli-tiles).</summary>
        public int reach, seek;
        public List<int> rechargeTicks;
        /// <summary>At once: percent of full health, points of grit (the core game: percent of the mana pool), and percent off the ability's remaining cooldown.</summary>
        public List<int> hpPercent, grit, readyPercent;
        /// <summary>A bottle to carry: it gives back this percent of full health when the hero is nearly down.</summary>
        public List<int> bottleHpPercent;
        /// <summary>For a while: percent more speed until the hero is hit or fights, and percent more damage.</summary>
        public List<int> speedPercent, damagePercent;
        public int speedTicks, damageTicks;
    }

    public sealed class WellHero
    {
        /// <summary>The carried bottle's percent of health, 0 for none.</summary>
        public int Bottle;
        public int MountTicks, MountPercent, DamageTicks, DamagePercent;
        public int LastHp, SeekTicks;
        /// <summary>Wells used and bottles drunk so far, for the summary.</summary>
        public int Used, Drunk;
    }

    public sealed class WellState
    {
        /// <summary>True once any well has stood complete; until then nothing of this is in the checksum.</summary>
        public bool Live;
        public WellHero[] Heroes = new WellHero[0];
        // For each building def its kind, or -1; null until looked up.
        [NotSaved] internal int[] Kinds;
    }

    /// <summary>Heroes use wells by themselves: the player decides which stand and where.</summary>
    public static class WellSystem
    {
        static WellRules Rules(GameDefs d) { return d.frontier != null ? d.frontier.wells : null; }

        /// <summary>Wells exist where the Meeting House does.</summary>
        public static bool On(MatchState s, GameDefs d) { return Rules(d) != null && SupportSystem.HouseOn(s, d); }

        internal static void Init(MatchState s, GameDefs d)
        {
            if (!On(s, d)) return;
            s.Frontier.Wells.Heroes = new WellHero[s.Heroes.Length];
            for (int i = 0; i < s.Heroes.Length; i++) s.Frontier.Wells.Heroes[i] = new WellHero();
        }

        /// <summary>The well this building def is, or null.</summary>
        public static WellDef Of(MatchState s, GameDefs d, int def)
        {
            var r = Rules(d);
            if (r == null || def < 0 || def >= d.buildings.Count) return null;
            var st = s.Frontier.Wells;
            if (st.Kinds == null || st.Kinds.Length != d.buildings.Count)
            {
                st.Kinds = new int[d.buildings.Count];
                for (int i = 0; i < st.Kinds.Length; i++)
                {
                    st.Kinds[i] = -1;
                    for (int k = 0; k < r.kinds.Count; k++) if (r.kinds[k].building.id == d.buildings[i].id) st.Kinds[i] = k;
                }
            }
            return st.Kinds[def] < 0 ? null : r.kinds[st.Kinds[def]];
        }

        public static WellHero Hero(MatchState s, HeroState h)
        {
            var list = s.Frontier == null ? null : s.Frontier.Wells.Heroes;
            return list == null || h == null || h.Index >= list.Length ? null : list[h.Index];
        }

        /// <summary>The list's number for a building level.</summary>
        public static int At(List<int> list, int level) { return list == null || list.Count == 0 ? 0 : list[Math.Min(Math.Max(level, 1), list.Count) - 1]; }

        // ---- Places ----

        public static int Places(MatchState s, GameDefs d, int player) { return At(Rules(d).placesByTier, TownTech.HallTier(s, player)); }

        /// <summary>Main street places taken, with the ones the builder still has to raise.</summary>
        public static int Taken(MatchState s, GameDefs d, int player, int onlyDef = -1)
        {
            int n = 0;
            foreach (var b in s.Buildings) if (b.Owner == player && b.Hp > 0 && Street(s, d, b.Def, onlyDef)) n++;
            foreach (var o in s.Builders[player].Queue) if (Street(s, d, o.Def, onlyDef) && !Stands(s, player, o.Def, o.Origin)) n++;
            return n;
        }

        static bool Street(MatchState s, GameDefs d, int def, int only)
        {
            if (only >= 0 && def != only) return false;
            var w = Of(s, d, def);
            return w != null && !w.byTower;
        }

        // Whether the queued building already has its site on the map (then it was counted there).
        static bool Stands(MatchState s, int player, int def, TilePos at)
        {
            foreach (var b in s.Buildings) if (b.Owner == player && b.Def == def && b.Origin.X == at.X && b.Origin.Y == at.Y) return true;
            return false;
        }

        /// <summary>The player's standing lane tower nearest the tile within reach that a post there would belong to, or null.</summary>
        public static Building TowerAt(MatchState s, GameDefs d, int player, TilePos at)
        {
            int reach = Rules(d).towerReach, best = int.MaxValue;
            Building tower = null;
            foreach (var b in s.Buildings)
            {
                int tier = d.buildings[b.Def].laneTier;
                if (b.Owner != player || b.Hp <= 0 || tier < 1 || tier > 2) continue;
                int far = Math.Max(Math.Abs(b.Origin.X - at.X), Math.Abs(b.Origin.Y - at.Y));
                if (far <= reach && far < best) { best = far; tower = b; }
            }
            return tower;
        }

        /// <summary>Posts still free by this tower.</summary>
        public static int FreeBy(MatchState s, GameDefs d, Building tower)
        {
            var r = Rules(d);
            int free = d.buildings[tower.Def].laneTier == 1 ? r.outerPlaces : r.innerPlaces;
            foreach (var b in s.Buildings) if (b.Hp > 0 && Post(s, d, tower, b.Owner, b.Def, b.Origin)) free--;
            foreach (var o in s.Builders[tower.Owner].Queue)
                if (Post(s, d, tower, tower.Owner, o.Def, o.Origin) && !Stands(s, tower.Owner, o.Def, o.Origin)) free--;
            return free;
        }

        static bool Post(MatchState s, GameDefs d, Building tower, int owner, int def, TilePos at)
        {
            var w = Of(s, d, def);
            return w != null && w.byTower && owner == tower.Owner && TowerAt(s, d, owner, at) == tower;
        }

        internal static PlacementResult CheckPlace(MatchState s, GameDefs d, int player, int def, TilePos origin)
        {
            var w = Of(s, d, def);
            if (w == null) return PlacementResult.Ok;
            if (!On(s, d)) return PlacementResult.UnknownBuilding;
            if (!w.byTower)
            {
                if (Taken(s, d, player, def) >= Rules(d).perKind) return PlacementResult.PostCap;
                return Taken(s, d, player) >= Places(s, d, player) ? PlacementResult.StreetFull : PlacementResult.Ok;
            }
            var tower = TowerAt(s, d, player, origin);
            if (tower == null) return PlacementResult.NeedsLaneTower;
            return FreeBy(s, d, tower) < 1 ? PlacementResult.TowerPostsFull : PlacementResult.Ok;
        }

        internal static bool SkipsZone(MatchState s, GameDefs d, int def) { var w = Of(s, d, def); return w != null && w.byTower; }

        // ---- Using them ----

        /// <summary>Complete, staffed and recharged.</summary>
        public static bool Ready(GameDefs d, Building b) { return Works(d, b) && b.Cooldown <= 0; }

        static bool Works(GameDefs d, Building b) { return b.Complete && b.Hp > 0 && (d.buildings[b.Def].workers < 1 || b.Workers > 0); }

        // Whether the hero would gain enough from this well to use it now.
        static bool Needs(MatchState s, GameDefs d, HeroState h, Unit hero, WellHero g, WellDef w, int level)
        {
            var r = Rules(d);
            if (At(w.hpPercent, level) > 0 && (long)hero.Hp * 100 < (long)hero.MaxHp * r.seekHpPercent) return true;
            if (At(w.grit, level) > 0 && SupportSystem.GritOn(s, d))
            {
                var grit = SupportSystem.Of(s, h);
                if (grit != null && (long)grit.Grit * 100 < (long)SupportSystem.GritMax(s, d, h) * r.seekGritPercent) return true;
            }
            if (At(w.readyPercent, level) > 0)
            {
                var t = TeamSystem.Of(s, h);
                if (t != null && t.AbilityCooldown > TicksWorthSkipping) return true;
            }
            if (At(w.bottleHpPercent, level) > g.Bottle) return true;
            bool fights = h.Mode == HeroMode.Fight || h.Mode == HeroMode.Defend;
            if (At(w.speedPercent, level) > 0 && g.MountTicks <= 0 && !fights && h.Mode != HeroMode.Heal && h.Mode != HeroMode.Recall) return true;
            return At(w.damagePercent, level) > 0 && g.DamageTicks <= 0 && h.Mode != HeroMode.Heal;
        }

        // An ability this close to ready is not worth a clock's charge.
        const int TicksWorthSkipping = 50;

        static void Use(MatchState s, GameDefs d, HeroState h, Unit hero, WellHero g, WellDef w, Building b, int level)
        {
            int hp = At(w.hpPercent, level), grit = At(w.grit, level), ready = At(w.readyPercent, level), bottle = At(w.bottleHpPercent, level);
            if (hp > 0) Heal(s, d, hero, hp);
            var sup = SupportSystem.Of(s, h);
            if (grit > 0 && sup != null && SupportSystem.GritOn(s, d))
            {
                int max = SupportSystem.GritMax(s, d, h);
                sup.Grit = (int)Math.Min(max, sup.Grit + (StreamStats.On(s, d) ? (long)max * grit / 100 : grit * 1000L));
            }
            var t = TeamSystem.Of(s, h);
            if (ready > 0 && t != null) t.AbilityCooldown = (int)((long)t.AbilityCooldown * (100 - Math.Min(100, ready)) / 100);
            if (bottle > g.Bottle) g.Bottle = bottle;
            if (At(w.speedPercent, level) > 0) { g.MountTicks = w.speedTicks; g.MountPercent = At(w.speedPercent, level); }
            if (At(w.damagePercent, level) > 0) { g.DamageTicks = w.damageTicks; g.DamagePercent = At(w.damagePercent, level); }
            b.Cooldown = Math.Max(1, At(w.rechargeTicks, level));
            g.Used++;
            g.SeekTicks = 0;
            s.Frontier.Add(new FrontierEvent { Tick = s.Tick, Kind = FrontierEventKind.WellUsed, Player = h.Owner, Lane = h.Index, A = b.Id, B = b.Def });
        }

        static void Heal(MatchState s, GameDefs d, Unit hero, int percent) { StreamStats.Heal(s, d, hero, (int)((long)hero.MaxHp * percent / 100)); }

        public static void Step(MatchState s, GameDefs d)
        {
            var st = s.Frontier.Wells;
            if (st.Heroes.Length == 0) return;
            for (int i = 0; i < s.Heroes.Length; i++)
            {
                var g = st.Heroes[i];
                var hero = HeroSystem.HeroUnit(s, s.Heroes[i]);
                if (hero == null || hero.Hp <= 0)
                {
                    // The bottle outlives its hero; the horse and the fresh powder do not.
                    g.MountTicks = g.DamageTicks = g.SeekTicks = g.LastHp = 0;
                    continue;
                }
                bool road = g.MountTicks > 0 && Outworks.OnRoad(s, d, s.Heroes[i].Owner, hero.Pos); // land round: the Relay station keeps horses fresh
                if (g.MountTicks > 0 && !road) g.MountTicks--;
                if (g.DamageTicks > 0) g.DamageTicks--;
                if (!road && (hero.Hp < g.LastHp || s.Heroes[i].Mode == HeroMode.Fight)) g.MountTicks = 0;
                if (g.Bottle > 0 && (long)hero.Hp * 100 < (long)hero.MaxHp * Rules(d).drinkHpPercent)
                {
                    Heal(s, d, hero, g.Bottle);
                    g.Bottle = 0;
                    g.Drunk++;
                    s.Frontier.Add(new FrontierEvent { Tick = s.Tick, Kind = FrontierEventKind.BottleDrunk, Player = s.Heroes[i].Owner, Lane = i, A = hero.Pos.X, B = hero.Pos.Y });
                }
            }
            for (int k = 0; k < s.Buildings.Count; k++)
            {
                var b = s.Buildings[k];
                var w = Of(s, d, b.Def);
                if (w == null || !b.Complete || b.Hp <= 0) continue;
                st.Live = true;
                if (b.Cooldown > 0) b.Cooldown--;
                if (!Ready(d, b) || b.Owner < 0 || b.Owner >= s.Players.Length) continue;
                // The nearest hero that needs it; the lower slot on a tie.
                int level = TownTech.Level(s, b), first = Teams.First(s, b.Owner);
                long best = (long)w.reach * w.reach + 1;
                HeroState who = null;
                for (int slot = 0; slot < s.TeamSize; slot++)
                {
                    var h = s.Heroes[first + slot];
                    var hero = HeroSystem.HeroUnit(s, h);
                    if (hero == null || hero.Hp <= 0) continue;
                    long sq = Geo.DistSq(MovementSystem.NearestPoint(d, b, hero.Pos), hero.Pos);
                    if (sq < best && Needs(s, d, h, hero, st.Heroes[h.Index], w, level)) { best = sq; who = h; }
                }
                if (who != null) Use(s, d, who, HeroSystem.HeroUnit(s, who), st.Heroes[who.Index], w, b, level);
            }
            if (!st.Live) return;
            for (int i = 0; i < s.Heroes.Length; i++)
            {
                var hero = HeroSystem.HeroUnit(s, s.Heroes[i]);
                if (hero != null) st.Heroes[i].LastHp = hero.Hp;
            }
        }

        /// <summary>
        /// A hero with time for it turns aside to a ready well it needs. One that is pulling back does so only for a
        /// well that heals; one on its way to a siege or a team call (ordered) does not turn aside.
        /// </summary>
        public static bool Steer(MatchState s, GameDefs d, HeroState h, Unit hero, HeroMode best, bool ordered, out Vec2i to)
        {
            to = default(Vec2i);
            var g = Hero(s, h);
            if (g == null || !s.Frontier.Wells.Live) return false;
            bool hurt = best == HeroMode.Retreat || best == HeroMode.Heal;
            if (ordered && !hurt) return false;
            if (!hurt && best != HeroMode.Lane && best != HeroMode.Rotate && best != HeroMode.Group && best != HeroMode.Jungle) return false;
            long bestSq = long.MaxValue;
            for (int k = 0; k < s.Buildings.Count; k++)
            {
                var b = s.Buildings[k];
                if (b.Owner != h.Owner) continue;
                var w = Of(s, d, b.Def);
                if (w == null || !Ready(d, b)) continue;
                int level = TownTech.Level(s, b);
                if (hurt && At(w.hpPercent, level) < 1) continue;
                var at = MovementSystem.NearestPoint(d, b, hero.Pos);
                long sq = Geo.DistSq(at, hero.Pos);
                if (sq > (long)w.seek * w.seek || sq >= bestSq || !Needs(s, d, h, hero, g, w, level)) continue;
                if (Stream.On(s) && !MovementSystem.CanWalkTo(s, d, hero, at)) continue; // houses shut it in
                bestSq = sq; to = at;
            }
            if (bestSq == long.MaxValue) { g.SeekTicks = 0; return false; }
            if (g.SeekTicks >= Rules(d).seekTicks) return false;
            g.SeekTicks++;
            return true;
        }

        /// <summary>The fresh horse's speed percent, 0 on foot.</summary>
        public static int MountPercent(MatchState s, HeroState h) { var g = Hero(s, h); return g == null || g.MountTicks <= 0 ? 0 : g.MountPercent; }

        /// <summary>Percent more damage the hero's attacks do now.</summary>
        public static int DamagePercent(MatchState s, HeroState h) { var g = Hero(s, h); return g == null || g.DamageTicks <= 0 ? 0 : g.DamagePercent; }

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            var st = s.Frontier.Wells;
            if (!st.Live) return;
            h.Add(991);
            foreach (var g in st.Heroes)
            {
                h.Add(g.Bottle); h.Add(g.MountTicks); h.Add(g.MountPercent); h.Add(g.DamageTicks); h.Add(g.DamagePercent);
                h.Add(g.LastHp); h.Add(g.SeekTicks); h.Add(g.Used); h.Add(g.Drunk);
            }
        }

        /// <summary>One line: what the well gives at a level and how long it recharges.</summary>
        public static string Describe(WellDef w, int level)
        {
            var parts = new List<string>();
            int v;
            if ((v = At(w.hpPercent, level)) > 0) parts.Add(v + "% health");
            if ((v = At(w.grit, level)) > 0) parts.Add(v + "% mana");
            if ((v = At(w.readyPercent, level)) > 0) parts.Add(v >= 100 ? "ability ready at once" : v + "% off the ability's wait");
            if ((v = At(w.bottleHpPercent, level)) > 0) parts.Add("a bottle, drunk when nearly down: " + v + "% health");
            if ((v = At(w.speedPercent, level)) > 0) parts.Add("a fresh horse, " + v + "% faster until hit");
            if ((v = At(w.damagePercent, level)) > 0) parts.Add(v + "% more damage for " + w.damageTicks / 10 + " s");
            return string.Join(" and ", parts) + ". Recharges in " + At(w.rechargeTicks, level) / 10 + " s.";
        }

        internal static void Validate(WellRules r, List<string> errors)
        {
            const string who = "frontier.wells";
            if (r.placesByTier == null || r.placesByTier.Count == 0 || r.perKind < 1 || r.outerPlaces < 0 || r.innerPlaces < 0 || r.towerReach < 1 || r.seekTicks < 1)
                errors.Add(who + ": placesByTier must have entries, perKind, towerReach and seekTicks be at least 1, the tower places 0 or more");
            if (r.foremanWood < 0 || r.foremanGold < 0 || r.foremanClear < 0) errors.Add(who + ": the foreman's numbers must be 0 or more");
            if (r.kinds == null || r.kinds.Count == 0) { errors.Add(who + " has no kinds"); return; }
            foreach (var w in r.kinds)
            {
                if (w == null || w.building == null) { errors.Add(who + ": a kind has no building"); continue; }
                FrontierDefs.Building(w.building, who, errors);
                if (w.reach < 1 || w.seek < w.reach || w.rechargeTicks == null || w.rechargeTicks.Count == 0)
                    errors.Add(who + " '" + w.building.id + "': reach must be at least 1, seek no less than reach, and it needs rechargeTicks");
                if (At(w.speedPercent, 1) > 0 && w.speedTicks < 1 || At(w.damagePercent, 1) > 0 && w.damageTicks < 1)
                    errors.Add(who + " '" + w.building.id + "': a speed or damage effect needs its ticks");
            }
        }
    }
}
