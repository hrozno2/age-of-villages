namespace AgeOfVillages.Sim
{
    /// <summary>
    /// wiring: kills and assists between heroes. Every hit by a hero on an enemy hero (a basic attack or an ability,
    /// the same moments that draw tower aggro) stamps the tick on the victim. When the hero is killed, the enemy hero
    /// that hit it last within team.assistWindowTicks gets the kill (ties to the lower hero index) and every other
    /// enemy hero that hit it within the window an assist; a hero finished off by creeps or towers still credits the
    /// heroes that hurt it in the window. The train credits nobody. Badlands-neutral: on every map, only heroes hit heroes.
    /// </summary>
    public static class KillCredit
    {
        public static int Kills(MatchState s, HeroState h) { var t = TeamSystem.Of(s, h); return t != null ? t.Kills : 0; }
        public static int Assists(MatchState s, HeroState h) { var t = TeamSystem.Of(s, h); return t != null ? t.Assists : 0; }
        /// <summary>QA 2 M5: the hero's deaths so far (0 on a map without the team round).</summary>
        public static int Deaths(MatchState s, HeroState h) { var t = TeamSystem.Of(s, h); return t != null ? t.Deaths : 0; }

        internal static void NoteHit(MatchState s, Unit attacker, Unit victim)
        {
            if (!attacker.IsHero || !victim.IsHero || !Sides.Hostile(s, attacker.Owner, victim.Owner)) return;
            var a = Teams.Of(s, attacker);
            var v = Teams.Of(s, victim);
            var t = v != null ? TeamSystem.Of(s, v) : null;
            if (a == null || t == null) return;
            if (t.HitTick.Length != s.Heroes.Length)
            {
                t.HitTick = new int[s.Heroes.Length];
                for (int i = 0; i < t.HitTick.Length; i++) t.HitTick[i] = -1;
            }
            t.HitTick[a.Index] = s.Tick;
        }

        /// <summary>The hero was killed in a fight: pays out the kill and assists, then forgets the hits.</summary>
        internal static void Credit(MatchState s, GameDefs d, HeroState dead)
        {
            var t = TeamSystem.Of(s, dead);
            if (t == null) return;
            t.LastKiller = -1;
            int window = d.team != null ? d.team.assistWindowTicks : 0;
            if (window <= 0 || t.HitTick.Length == 0) return;
            int best = -1;
            for (int i = 0; i < t.HitTick.Length; i++)
            {
                if (t.HitTick[i] < 0 || s.Tick - t.HitTick[i] > window) continue;
                if (best < 0 || t.HitTick[i] > t.HitTick[best]) best = i;
            }
            for (int i = 0; i < t.HitTick.Length; i++)
            {
                if (t.HitTick[i] < 0 || s.Tick - t.HitTick[i] > window) continue;
                var c = TeamSystem.Of(s, s.Heroes[i]);
                if (c == null) continue;
                if (i == best) c.Kills++; else c.Assists++;
            }
            t.LastKiller = best;
            Forget(t);
        }

        internal static void Forget(TeamHero t)
        {
            for (int i = 0; i < t.HitTick.Length; i++) t.HitTick[i] = -1;
        }
    }
}
