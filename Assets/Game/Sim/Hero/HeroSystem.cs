namespace AgeOfVillages.Sim
{
    /// <summary>
    /// The heroes' upkeep, once a tick before movement. For every hero of both teams, in s.Heroes order, each on its
    /// own: the respawn countdown and respawn; the passive purse (also while dead); the Saloon cooldown and heal;
    /// regeneration. The hero's mode and goal are decided by TeamSystem.Step (<see cref="HeroAi"/>). Rewards and the death itself
    /// are handled where units die, see <see cref="HeroRewards"/>.
    /// </summary>
    public static class HeroSystem
    {
        const long TicksPerMinute = 600;

        public static void Step(MatchState s, GameDefs d)
        {
            if (d.heroes == null || d.heroes.Count == 0) return;
            foreach (var h in s.Heroes)
            {
                if (h.AggroTicks > 0) h.AggroTicks--;
                CountDownAndRespawn(s, d, h);
                PassivePurse(s, d, h);
                var hero = HeroUnit(s, h);
                if (hero == null) continue;
                Saloon(s, d, h, hero);
                Regenerate(s, d, h, hero);
            }
        }

        /// <summary>Ticks a hero of this level stays dead: base + perLevel x level.</summary>
        public static int RespawnTicksFor(GameDefs d, int level)
        {
            return d.rules.heroRespawnBaseTicks + d.rules.heroRespawnPerLevelTicks * level;
        }

        /// <summary>The hero's living unit, or null while it is dead (or has no hp left), and for a null hero.</summary>
        public static Unit HeroUnit(MatchState s, HeroState h)
        {
            if (h == null) return null;
            int id = h.UnitId;
            if (id == 0) return null;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (u.Id == id) return u.IsHero && u.Hp > 0 ? u : null;
            }
            return null;
        }

        /// <summary>Sets the unit's max hp and damage for the hero's level, from the def's base, plus its shop items. Hp is left alone.</summary>
        internal static void ApplyLevel(GameDefs d, HeroState h, Unit u)
        {
            var def = d.heroes[h.Def].unit;
            int up = h.Level - 1;
            u.MaxHp = (int)((long)def.hp * (100 + d.rules.heroHpPerLevelPercent * up) / 100);
            u.Damage = (int)((long)def.damage * (100 + d.rules.heroDamagePerLevelPercent * up) / 100);
            if (h.Guard > 0) { u.MaxHp = (int)((long)u.MaxHp * (100 + h.Guard) / 100); u.Damage = (int)((long)u.Damage * (100 + h.Guard) / 100); } // the final battle's city
            // Hero Shop: the items' flat hp and damage and their attack speed (nothing changes for a hero with none).
            if (h.Items.Count == 0) return;
            u.MaxHp += ShopSystem.HpBonus(d, h);
            u.Damage += ShopSystem.DamageBonus(d, h);
            if (ShopSystem.AttackSpeedPercent(d, h) > 0) u.CooldownTicks = ShopSystem.AttackCooldown(d, h, def.cooldownTicks);
        }

        // A dead hero's wait runs down; at 0 it comes back (see Spawn).
        static void CountDownAndRespawn(MatchState s, GameDefs d, HeroState h)
        {
            if (h.Mode != HeroMode.Dead || h.RespawnTicks <= 0) return;
            if (--h.RespawnTicks > 0) return;
            Spawn(s, d, h);
        }

        /// <summary>
        /// Puts a new unit for the hero on the field, at the start of the match and on respawn: on its spawn tile
        /// (see <see cref="SpawnTile"/>), at full hp of its level, in its lane, in Lane mode.
        /// </summary>
        internal static void Spawn(MatchState s, GameDefs d, HeroState h)
        {
            var def = d.heroes[h.Def].unit;
            var hero = new Unit
            {
                Id = s.NextEntityId++,
                Owner = h.Owner,
                Def = -1,
                Slot = -1,
                IsHero = true,
                HeroIndex = h.Index,
                Lane = h.Lane,
                Pos = Geo.TileCenter(SpawnTile(s, d, h.Owner)),
                CooldownTicks = def.cooldownTicks > 1 ? def.cooldownTicks : 1,
            };
            ApplyLevel(d, h, hero);
            hero.Hp = hero.MaxHp;
            s.Units.Add(hero);
            h.UnitId = hero.Id;
            h.Mode = HeroMode.Lane;
            h.RegenRemainder = 0;
        }

        /// <summary>
        /// Where a hero of the owner's team appears: the free tile in the ring around the hall closest to the map
        /// centre, first in scan order on ties (the builder's start tile, <see cref="Match.BuilderStart"/>). In a team
        /// of one, units on that tile do not stop it, as before teams; in a larger team a tile any living unit stands
        /// on is passed over, so team-mates never share a tile, and only when every ring tile is taken does the hero
        /// fall back to the builder's start tile.
        /// </summary>
        internal static TilePos SpawnTile(MatchState s, GameDefs d, int owner)
        {
            var hall = d.buildings[DefIndex.Building(d, Placement.TownHallId)];
            var origin = s.Map.TownHalls[owner];
            var start = Match.BuilderStart(s, origin, hall);
            if (s.TeamSize <= 1 || !Match.UnitOn(s, start)) return start;
            return Match.NearestRingTile(s, origin, hall, true, out var free) ? free : start;
        }

        // heroPursePerMinute whole gold a minute, in milli-gold, carried so none is lost to rounding.
        static void PassivePurse(MatchState s, GameDefs d, HeroState h)
        {
            long numerator = GoldRush.HeroPay(s, d, d.rules.heroPursePerMinute * 1000) + (long)h.PurseRemainder;
            h.Purse += (int)(numerator / TicksPerMinute);
            h.PurseRemainder = (int)(numerator % TicksPerMinute);
        }

        // An own, complete, staffed Saloon within heroSaloonHealRadius tiles heals a hurt hero to full, then waits.
        static void Saloon(MatchState s, GameDefs d, HeroState h, Unit hero)
        {
            if (h.SaloonCooldown > 0) h.SaloonCooldown--;
            if (h.SaloonCooldown > 0 || hero.Hp >= hero.MaxHp) return;
            int saloon = DefIndex.Building(d, "saloon");
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner != h.Owner || b.Def != saloon || !b.Complete || b.Hp <= 0 || b.Workers < 1) continue;
                // Economy catch-up round: a Saloon's levels reach further and make its wait shorter (Badlands).
                long r = (long)(d.rules.heroSaloonHealRadius + EconSystem.SaloonRadiusPlus(s, d, b)) * Geo.Tile, rSq = r * r;
                if (Geo.DistSq(MovementSystem.NearestPoint(d, b, hero.Pos), hero.Pos) > rSq) continue;
                StreamStats.Heal(s, d, hero, hero.MaxHp - hero.Hp);
                h.SaloonCooldown = (int)((long)d.rules.heroSaloonHealCooldownTicks * EconSystem.SaloonCooldownPercent(s, d, b) / 100);
                return;
            }
        }

        // A percent of max hp a minute, slow in the field and fast inside the own build zone; the fraction is carried.
        static void Regenerate(MatchState s, GameDefs d, HeroState h, Unit hero)
        {
            if (hero.Hp >= hero.MaxHp) { h.RegenRemainder = 0; return; }
            bool inZone = Defence.InZone(s, d, h.Owner, hero.Pos);
            int percent = inZone ? d.rules.heroRegenZonePercentPerMinute : d.rules.heroRegenFieldPercentPerMinute;
            percent += ShopSystem.RegenPercent(d, h);
            percent += SupportSystem.FieldRegenPercent(s, d, h, inZone); // support round: Doc's Office
            percent += TownPlan.RegenPercent(s, h); // loop-town: likes, sets
            percent += EconSystem.RegenPercent(s, d, h); // economy catch-up round: provisions
            long numerator = (long)hero.MaxHp * percent + h.RegenRemainder;
            long divisor = 100 * TicksPerMinute;
            StreamStats.Heal(s, d, hero, (int)(numerator / divisor));
            h.RegenRemainder = (int)(numerator % divisor);
            if (hero.Hp >= hero.MaxHp) h.RegenRemainder = 0;
        }
    }
}
