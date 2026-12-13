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
            Start(s, hall, TechJob.Tier, tier, TownTech.TierPrice(d, tier));
        }

        /// <summary>Pays for the building's next level and starts it. The caller has checked it with CheckLevel.</summary>
        internal static void StartLevel(MatchState s, GameDefs d, int buildingId)
        {
            var b = TownTech.Find(s, buildingId);
            int level = TownTech.Level(s, b) + 1;
            Start(s, b, TechJob.Level, level, TownTech.LevelPrice(d, b.Def, level));
        }

        static void Start(MatchState s, Building b, TechJob job, int what, TechPrice price)
        {
            var p = s.Players[b.Owner];
            p.Wood -= price.Wood * 1000;
            p.Gold -= price.Gold * 1000;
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
                    break;
            }
            e.Job = TechJob.None;
            e.JobWhat = 0;
            e.JobTicks = 0;
            e.JobTotal = 0;
        }
    }
}
