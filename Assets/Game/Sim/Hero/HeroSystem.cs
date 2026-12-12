namespace AgeOfVillages.Sim
{
    /// <summary>
    /// The heroes' upkeep, once a tick before movement. For each player, in this order: the respawn countdown and
    /// respawn; the passive purse (also while dead); the Saloon cooldown and heal; regeneration; then the hero's mode
    /// and goal for this tick (<see cref="HeroAi"/>). Rewards and the death itself are handled where units die, see
    /// <see cref="HeroRewards"/>.
    /// </summary>
    public static class HeroSystem
    {
        const long TicksPerMinute = 600;

        public static void Step(MatchState s, GameDefs d)
        {
            if (d.heroes == null || d.heroes.Count == 0) return;
            for (int p = 0; p < s.Heroes.Length; p++)
            {
                var h = s.Heroes[p];
                if (h.AggroTicks > 0) h.AggroTicks--;
                CountDownAndRespawn(s, d, h);
                PassivePurse(d, h);
                var hero = HeroUnit(s, p);
                if (hero == null) continue;
                Saloon(s, d, h, hero);
                Regenerate(s, d, h, hero);
                HeroAi.Decide(s, d, h);
            }
        }

        /// <summary>Ticks a hero of this level stays dead: base + perLevel x level.</summary>
        public static int RespawnTicksFor(GameDefs d, int level)
        {
            return d.rules.heroRespawnBaseTicks + d.rules.heroRespawnPerLevelTicks * level;
        }

        /// <summary>The player's living hero unit, or null while it is dead (or has no hp left).</summary>
        public static Unit HeroUnit(MatchState s, int player)
        {
            if (player < 0 || player >= s.Heroes.Length) return null;
            int id = s.Heroes[player].UnitId;
            if (id == 0) return null;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (u.Id == id) return u.IsHero && u.Hp > 0 ? u : null;
            }
            return null;
        }

        /// <summary>Sets the unit's max hp and damage for the hero's level, from the def's base. Hp is left alone.</summary>
        internal static void ApplyLevel(GameDefs d, HeroState h, Unit u)
        {
            var def = d.heroes[h.Def].unit;
            int up = h.Level - 1;
            u.MaxHp = (int)((long)def.hp * (100 + d.rules.heroHpPerLevelPercent * up) / 100);
            u.Damage = (int)((long)def.damage * (100 + d.rules.heroDamagePerLevelPercent * up) / 100);
        }

        // A dead hero's wait runs down; at 0 it stands on the free tile beside the hall, at full hp of its level.
        // Units on that tile do not stop it.
        static void CountDownAndRespawn(MatchState s, GameDefs d, HeroState h)
        {
            if (h.Mode != HeroMode.Dead || h.RespawnTicks <= 0) return;
            if (--h.RespawnTicks > 0) return;

            var def = d.heroes[h.Def].unit;
            var hall = d.buildings[DefIndex.Building(d, Placement.TownHallId)];
            var tile = Match.BuilderStart(s, s.Map.TownHalls[h.Owner], hall);
            var hero = new Unit
            {
                Id = s.NextEntityId++,
                Owner = h.Owner,
                Def = -1,
                Slot = -1,
                IsHero = true,
                Pos = Geo.TileCenter(tile),
                CooldownTicks = def.cooldownTicks > 1 ? def.cooldownTicks : 1,
            };
            ApplyLevel(d, h, hero);
            hero.Hp = hero.MaxHp;
            s.Units.Add(hero);
            h.UnitId = hero.Id;
            h.Mode = HeroMode.Lane;
            h.RegenRemainder = 0;
        }

        // heroPursePerMinute whole gold a minute, in milli-gold, carried so none is lost to rounding.
        static void PassivePurse(GameDefs d, HeroState h)
        {
            long numerator = (long)d.rules.heroPursePerMinute * 1000 + h.PurseRemainder;
            h.Purse += (int)(numerator / TicksPerMinute);
            h.PurseRemainder = (int)(numerator % TicksPerMinute);
        }

        // An own, complete, staffed Saloon within heroSaloonHealRadius tiles heals a hurt hero to full, then waits.
        static void Saloon(MatchState s, GameDefs d, HeroState h, Unit hero)
        {
            if (h.SaloonCooldown > 0) h.SaloonCooldown--;
            if (h.SaloonCooldown > 0 || hero.Hp >= hero.MaxHp) return;
            int saloon = DefIndex.Building(d, "saloon");
            long r = (long)d.rules.heroSaloonHealRadius * Geo.Tile, rSq = r * r;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner != h.Owner || b.Def != saloon || !b.Complete || b.Hp <= 0 || b.Workers < 1) continue;
                if (Geo.DistSq(MovementSystem.NearestPoint(d, b, hero.Pos), hero.Pos) > rSq) continue;
                hero.Hp = hero.MaxHp;
                h.SaloonCooldown = d.rules.heroSaloonHealCooldownTicks;
                return;
            }
        }

        // A percent of max hp a minute, slow in the field and fast inside the own build zone; the fraction is carried.
        static void Regenerate(MatchState s, GameDefs d, HeroState h, Unit hero)
        {
            if (hero.Hp >= hero.MaxHp) { h.RegenRemainder = 0; return; }
            int percent = Defence.InZone(s, d, h.Owner, hero.Pos)
                ? d.rules.heroRegenZonePercentPerMinute
                : d.rules.heroRegenFieldPercentPerMinute;
            long numerator = (long)hero.MaxHp * percent + h.RegenRemainder;
            long divisor = 100 * TicksPerMinute;
            long hp = hero.Hp + numerator / divisor;
            h.RegenRemainder = (int)(numerator % divisor);
            if (hp >= hero.MaxHp) { hp = hero.MaxHp; h.RegenRemainder = 0; }
            hero.Hp = (int)hp;
        }
    }
}
