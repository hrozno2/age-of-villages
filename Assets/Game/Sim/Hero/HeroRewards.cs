namespace AgeOfVillages.Sim
{
    /// <summary>
    /// What a hero earns from deaths near it, and what its own death costs. CombatSystem calls these for each unit
    /// and building it removes, before removal, so positions are still valid. Rewards are proximity-based: every
    /// enemy hero that is alive and within heroXpRadius tiles of the dead unit (or of the nearest point of the
    /// destroyed building) is paid; nobody tracks last hits. A hero never rewards itself, and a hero dying this
    /// tick is not alive for rewards.
    /// </summary>
    public static class HeroRewards
    {
        /// <summary>
        /// A unit has died. A hero starts its respawn wait (it keeps its level, xp and purse); every other unit, or
        /// a hero, pays the enemy heroes nearby xp and purse by what it was.
        /// </summary>
        public static void UnitDied(MatchState s, GameDefs d, Unit dead)
        {
            FactionSystem.UnitDied(s, d, dead); // factions round: scrap, bounties, Salvage Blessing
            Bargains.UnitDied(s, d, dead); // peoples round, Hag Covens: bound debtors
            if (Stream.On(s)) BuildBoard.UnitDied(s, d, dead); // the build board: Revival Tent
            if (dead.Owner == Camps.Neutral) { Camps.MonsterDied(s, d, dead); return; }
            if (dead.Owner < 0 || dead.Owner >= s.Players.Length || d.heroes == null || d.heroes.Count == 0) return;
            var r = d.rules;
            int xp = dead.IsHero ? r.heroXpHero : r.heroXpCreep;
            int purse = WheelSystem.Purse(s, d, dead.IsHero ? r.heroPurseHero : r.heroPurseCreep); // content wave: Double Stakes
            int percent = !dead.IsHero && Stream.On(s) ? d.houseRules.stream.rewardPercent : 100;
            foreach (var h in s.Heroes)
            {
                if (!Sides.Hostile(s, h.Owner, dead.Owner)) continue;
                var hero = HeroSystem.HeroUnit(s, h);
                if (hero == null || !Near(d, hero.Pos, dead.Pos)) continue;
                h.Purse += purse * (1000 + 10 * EconSystem.BountyPercent(s, d, h.Owner)) * percent / 100; // economy catch-up round: bounty posters
                AddXp(s, d, h, xp * percent / 100);
            }

            if (!dead.IsHero) return;
            var own = Teams.Of(s, dead);
            if (own == null || own.UnitId != dead.Id) return;
            own.Mode = HeroMode.Dead;
            own.UnitId = 0;
            own.RespawnTicks = HeroSystem.RespawnTicksFor(d, own.Level);
            FactionSystem.HeroDown(s, d, own); // factions round: Posse Law
            SupplyLine.HeroDown(s, d, own); // peoples round: a supplied hero building
            SheriffsHand.HeroDown(s, own); // the Sheriff's Hand: the longer wait after a Last Round
            TownLandmarks.HeroDown(s, d, own); // pace: the hospital
            Bargains.HeroDown(s, d, own); // peoples round, Hag Covens
            MatchStats.HeroDied(s, own); // loss-feedback round
            BattleMissions.HeroDied(s, own); // campaign
            KillCredit.Credit(s, d, own); // wiring
            HouseRules.HeroDown(s, d, own, dead.Pos); // house rules: the sack it leaves, the bounty on it
            TeamSystem.HeroDied(s, own);
        }

        /// <summary>A building has been destroyed: every enemy hero alive within heroXpRadius tiles of it gains heroXpBuilding.</summary>
        public static void BuildingDestroyed(MatchState s, GameDefs d, Building b)
        {
            FactionSystem.BuildingDestroyed(s, d, b); // factions round: Saints scrap
            if (Stream.On(s) && StreamElves.IsGrove(d, b.Def)) s.HouseRules.GrovesFelled[b.Owner]++;
            if (d.heroes == null || d.heroes.Count == 0) return;
            if (Walls.IsPieceDef(s, b.Def)) return; // walls round: breaking a wall piece earns no xp
            foreach (var h in s.Heroes)
            {
                if (!Sides.Hostile(s, h.Owner, b.Owner)) continue;
                var hero = HeroSystem.HeroUnit(s, h);
                if (hero == null) continue;
                if (!Near(d, hero.Pos, MovementSystem.NearestPoint(d, b, hero.Pos))) continue;
                AddXp(s, d, h, d.rules.heroXpBuilding);
            }
        }

        /// <summary>
        /// An enemy lane tower fell: every hero of the team of town p gets heroPurseTower gold in its purse,
        /// wherever it stands and even while dead.
        /// </summary>
        public static void TowerFell(MatchState s, GameDefs d, int p)
        {
            if (d.heroes == null || d.heroes.Count == 0) return;
            for (int slot = 0; slot < s.TeamSize; slot++)
            {
                var h = Teams.At(s, p, slot);
                if (h == null) return;
                h.Purse += WheelSystem.Purse(s, d, d.rules.heroPurseTower) * (1000 + 10 * EconSystem.BountyPercent(s, d, p)); // economy catch-up round: bounty posters
            }
        }

        /// <summary>
        /// Adds xp and steps through every level threshold it crosses (never past the last level). Each level sets max
        /// hp and damage from the hero def's base (+heroHpPerLevelPercent / +heroDamagePerLevelPercent of base per
        /// level above 1, never compounding) and heals heroLevelHealPercent of the new max hp once.
        /// </summary>
        public static void AddXp(MatchState s, GameDefs d, HeroState h, int xp)
        {
            if (xp <= 0) return;
            xp = FactionSystem.Xp(s, d, h, xp); // factions round: favoured heroes
            xp = RaceSystem.Xp(s, d, h, xp); // races round
            xp = Bargains.Xp(s, d, h, xp); // peoples round, Hag Covens
            xp = WeatherSystem.Xp(s, xp); // weather round
            h.Xp += xp;
            var table = d.rules.heroLevelXp;
            int max = table == null ? 1 : table.Count;
            var unit = HeroSystem.HeroUnit(s, h);
            while (h.Level < max && h.Xp >= table[h.Level])
            {
                h.Level++;
                if (unit == null) continue;
                HeroSystem.ApplyLevel(d, h, unit);
                unit.Hp = System.Math.Min(unit.MaxHp, unit.Hp + (int)((long)unit.MaxHp * d.rules.heroLevelHealPercent / 100));
            }
        }

        static bool Near(GameDefs d, Vec2i a, Vec2i b)
        {
            long r = (long)d.rules.heroXpRadius * Geo.Tile;
            return Geo.DistSq(a, b) <= r * r;
        }
    }
}
