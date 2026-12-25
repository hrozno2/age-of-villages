namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Starting and running the jobs a building does for its town's tech. A job is paid in full when it starts and
    /// gains one tick per step while its building is complete and (its def takes no workers, or it has some).
    /// </summary>
    internal static class TechJobs
    {
        /// <summary>Pays for the next hall tier and starts it on the hall. The caller has checked it with CheckTier.</summary>
        internal static void StartTier(MatchState s, GameDefs d, int player)
        {
            var hall = TownTech.HallOf(s, d, player);
            int tier = TownTech.HallTier(s, player) + 1;
            s.Tech.Players[player].HallWaits = false;
            Start(s, d, hall, TechJob.Tier, tier, TownTech.TierPrice(d, tier));
        }

        /// <summary>Pays for the building's next level and starts it. The caller has checked it with CheckLevel.</summary>
        internal static void StartLevel(MatchState s, GameDefs d, int buildingId)
        {
            var b = TownTech.Find(s, buildingId);
            if (s.Tech.LineOf != null) { TownLines.Start(s, d, b.Owner, TownLines.LineOf(s, b.Def)); return; }
            int level = TownTech.Level(s, b) + 1;
            Start(s, d, b, TechJob.Level, level, TownTech.LevelPrice(d, b.Def, level));
        }

        /// <summary>Pays for the research and starts it at the building. The caller has checked it with CheckResearch.</summary>
        internal static void StartResearch(MatchState s, GameDefs d, int buildingId, int research)
        {
            Start(s, d, TownTech.Find(s, buildingId), TechJob.Research, research, TownTech.ResearchPrice(d, research));
        }

        /// <summary>Pays for the upgrade and starts it on the tower. The caller has checked it with CheckUpgrade.</summary>
        internal static void StartUpgrade(MatchState s, GameDefs d, int buildingId, int intoDef)
        {
            Start(s, d, TownTech.Find(s, buildingId), TechJob.Upgrade, intoDef, TownTech.UpgradePrice(d, intoDef));
        }

        static void Start(MatchState s, GameDefs d, Building b, TechJob job, int what, TechPrice price)
        {
            price = BountyBoard.Spend(s, b.Owner, price); // house rules: a bounty's free step
            Purse.Pay(s, d, b.Owner, price.Wood, price.Gold);
            var e = EntryFor(s, b.Id);
            e.Job = job;
            e.JobWhat = what;
            e.JobTicks = 0;
            e.JobTotal = price.Ticks;
        }

        // The building's entry, added at the end of the list when it has none.
        static BuildingTech EntryFor(MatchState s, int buildingId)
        {
            var e = TownTech.Entry(s, buildingId);
            if (e != null) return e;
            e = new BuildingTech { BuildingId = buildingId };
            s.Tech.Buildings.Add(e);
            return e;
        }

        /// <summary>Drops the entries of buildings no longer in the match: a lost building's level and job go with it, unrefunded.</summary>
        internal static void Prune(MatchState s)
        {
            var list = s.Tech.Buildings;
            for (int i = list.Count - 1; i >= 0; i--)
                if (TownTech.Find(s, list[i].BuildingId) == null) list.RemoveAt(i);
        }

        /// <summary>Advances every running job by one tick and finishes those that reach their total.</summary>
        internal static void Step(MatchState s, GameDefs d)
        {
            var list = s.Tech.Buildings;
            for (int i = 0; i < list.Count; i++)
            {
                var e = list[i];
                if (e.Job == TechJob.None) continue;
                var b = TownTech.Find(s, e.BuildingId);
                var def = d.buildings[b.Def];
                if (!b.Complete || (def.workers > 0 && b.Workers <= 0)) continue;
                e.JobTicks++;
                if (e.JobTicks >= e.JobTotal) Finish(s, d, b, e);
            }
        }

        static void Finish(MatchState s, GameDefs d, Building b, BuildingTech e)
        {
            switch (e.Job)
            {
                case TechJob.Level:
                    e.Level = e.JobWhat;
                    b.Hp += d.buildings[b.Def].hp * (d.tech == null ? 0 : d.tech.levelHpPercent) / 100;
                    break;
                case TechJob.Tier:
                    s.Tech.Players[b.Owner].HallTier = e.JobWhat;
                    MatchStats.Note(s, MomentKind.HallGrown, b.Owner, e.JobWhat);
                    TownGrowth.Grown(s, d); // land round: the town's ground grows
                    break;
                case TechJob.Research:
                    FinishResearch(s, d, b.Owner, e.JobWhat);
                    break;
                case TechJob.Upgrade:
                    int hp = d.buildings[e.JobWhat].hp - d.buildings[b.Def].hp;
                    b.Def = e.JobWhat;
                    b.Hp += hp;
                    if (b.Hp < 1) b.Hp = 1;
                    break;
            }
            e.Job = TechJob.None;
            e.JobWhat = 0;
            e.JobTicks = 0;
            e.JobTotal = 0;
        }
    
        // Marks the research done and applies it to what already stands: the player's living creeps are rescaled from
        // their plain stats (a unit with none takes its present ones as plain), and LaneTowerHp raises each standing
        // outer and inner lane tower's hp by its share of the def's hp. Heroes are untouched.
        static void FinishResearch(MatchState s, GameDefs d, int player, int research)
        {
            s.Tech.Players[player].Done[research] = true;
            TownTech.RebuildEffective(s, d, player);
            var r = d.tech.research[research];

            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (u.Owner != player || u.IsHero || u.Hp <= 0) continue;
                if (u.PlainMaxHp == 0) { u.PlainMaxHp = u.MaxHp; u.PlainDamage = u.Damage; }
                int maxHp = Scale(u.PlainMaxHp, TownTech.ResearchPercent(s, d, player, TownTech.CreepHp, u.Def));
                u.Hp += maxHp - u.MaxHp;
                u.MaxHp = maxHp;
                if (u.Hp > u.MaxHp) u.Hp = u.MaxHp;
                if (u.Hp < 1) u.Hp = 1;
                u.Damage = Scale(u.PlainDamage, TownTech.ResearchPercent(s, d, player, TownTech.CreepDamage, u.Def));
            }

            if (r.stat != TownTech.LaneTowerHp) return;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                var def = d.buildings[b.Def];
                if (b.Owner != player || b.Hp <= 0 || (def.laneTier != 1 && def.laneTier != 2)) continue;
                b.Hp += (int)((long)def.hp * r.amount / 100);
            }
        }

        // max(1, value x (100 + percent) / 100).
        static int Scale(int value, int percent)
        {
            long v = (long)value * (100 + percent) / 100;
            return v < 1 ? 1 : (int)v;
        }
    }
}
