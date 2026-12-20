using System;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// One objective round from warning to reward, and how each of the six kinds is fought (see
    /// <see cref="ObjectiveSystem"/>). Only heroes count at a site; creeps pass by.
    /// <list type="bullet">
    /// <item>Wells (Water Rights): two wells, captured by standing at one with no enemy hero there; each tick a side
    /// holds a well is water for it. Holding both for holdTicks ends the round; else the most water wins.</item>
    /// <item>Wagon (The Payroll Train): the side behind escorts an armoured wagon down the dry wash; it rolls while its
    /// escort is not outnumbered there. Outnumbered for captureTicks in all, it is robbed; at the far end, it is paid.</item>
    /// <item>Storm (Dust Storm): the first side to hold the beacon captureTicks steers the storm onto the other's
    /// towers.</item>
    /// <item>Outlaw (Bounty Board): a named outlaw holes up at one of the sites and shoots the nearest hero; the side
    /// whose hero brings him down hires him.</item>
    /// <item>Relic (First Landing Relic): heroes channel the dig site while no enemy hero stands there (a contested site
    /// loses decay a tick for both); captureTicks channelled fires the old machine.</item>
    /// <item>Herd (Cattle Drive): the herd drifts toward the corral of the side with more heroes round it, faster the
    /// bigger the difference; into a corral, it is that side's.</item>
    /// </list>
    /// </summary>
    internal static class ObjectiveRounds
    {
        internal static void Step(MatchState s, GameDefs d, ObjectiveDefs defs)
        {
            var st = s.Objective;
            var o = defs.objectives[st.Objective];
            var t = defs.timing;
            switch (st.Phase)
            {
                case ObjectivePhase.Idle:
                    if (t.lastStartTicks > 0 && st.NextStart > t.lastStartTicks) return;
                    if (s.Tick >= st.NextStart - t.warningTicks) Announce(s, d, defs, o);
                    break;
                case ObjectivePhase.Warning:
                    Present(s, o);
                    if (s.Tick >= st.NextStart)
                    {
                        st.Phase = ObjectivePhase.Active;
                        st.EndsAt = s.Tick + o.activeTicks;
                        ObjectiveSystem.Emit(s, ObjectiveEventKind.Start, st.Escort, o.activeTicks, MainPos(s));
                    }
                    break;
                case ObjectivePhase.Active:
                    Present(s, o);
                    int winner = Fight(s, d, o);
                    if (winner == -2 && s.Tick >= st.EndsAt) winner = Timeout(s, o);
                    if (winner != -2) Settle(s, d, defs, o, winner);
                    break;
            }
        }

        // The warning: the round's places are laid out, each side's heroes picked, and the view told.
        static void Announce(MatchState s, GameDefs d, ObjectiveDefs defs, ObjectiveDef o)
        {
            var st = s.Objective;
            st.Round++;
            st.Phase = ObjectivePhase.Warning;
            st.Zones.Clear();
            st.Score[0] = st.Score[1] = 0;
            st.Bar[0] = st.Bar[1] = 0;
            st.BothHeld = 0;
            st.Escort = -1;
            var map = s.Map;
            var kind = ObjectiveSystem.KindOf(o.kind);
            switch (kind)
            {
                case ObjectiveKind.Wells:
                    foreach (var site in o.sites) st.Zones.Add(new ObjectiveZone { Pos = ObjectiveSites.At(map, site) });
                    break;
                case ObjectiveKind.Outlaw:
                {
                    var at = ObjectiveSites.At(map, o.sites[st.Next(o.sites.Count)]);
                    int hp = ObjectiveSystem.Scale(o.hp, ObjectiveSystem.RewardPercent(defs, st.Round));
                    st.Zones.Add(new ObjectiveZone { Pos = at, Hp = hp, MaxHp = hp });
                    st.Name = o.names != null && o.names.Count > 0 ? st.Next(o.names.Count) : -1;
                    break;
                }
                case ObjectiveKind.Wagon:
                case ObjectiveKind.Herd:
                {
                    // Wagon: sites 0 and 1 are the wash's ends; the side behind escorts (ties: by round), from its own end.
                    // Herd: site 0 is where the herd grazes, 1 and 2 the corrals of players 0 and 1.
                    var z = new ObjectiveZone();
                    if (kind == ObjectiveKind.Wagon)
                    {
                        int h0 = LaneSystem.StructureHealth(s, 0, d), h1 = LaneSystem.StructureHealth(s, 1, d);
                        st.Escort = h0 < h1 ? 0 : h1 < h0 ? 1 : (st.Round + (int)(st.Rng & 1)) & 1;
                        var a = ObjectiveSites.At(map, o.sites[0]);
                        var b = ObjectiveSites.At(map, o.sites[Math.Min(1, o.sites.Count - 1)]);
                        bool flip = st.Next(2) == 1;
                        z.From = flip ? b : a; z.To = flip ? a : b;
                        z.Length = Length(z.From, z.To);
                        z.Pos = z.From;
                    }
                    else
                    {
                        z.From = ObjectiveSites.At(map, o.sites[Math.Min(1, o.sites.Count - 1)]);
                        z.To = ObjectiveSites.At(map, o.sites[Math.Min(2, o.sites.Count - 1)]);
                        z.Length = Length(z.From, z.To);
                        z.Along = z.Length / 2;
                        z.Pos = ObjectiveSystem.Lerp(z.From, z.To, z.Along, z.Length);
                    }
                    st.Zones.Add(z);
                    break;
                }
                default: // storm beacon, relic dig site
                    st.Zones.Add(new ObjectiveZone { Pos = ObjectiveSites.At(map, o.sites[0]) });
                    break;
            }
            PickHeroes(s, o);
            ObjectiveSystem.Emit(s, ObjectiveEventKind.Announce, st.Escort, Math.Max(0, st.NextStart - s.Tick), MainPos(s));
        }

        static int Length(Vec2i a, Vec2i b) { return (int)ObjectiveSystem.ISqrt(Geo.DistSq(a, b)); }

        /// <summary>Where the round is: its first zone (the view's marker and the cinematics' camera).</summary>
        internal static Vec2i MainPos(MatchState s)
        {
            var z = s.Objective.Zones;
            return z.Count > 0 ? z[0].Pos : default(Vec2i);
        }

        // Each side sends its heroes nearest the round's first place (ties to the lower slot), as many as it commits.
        static void PickHeroes(MatchState s, ObjectiveDef o)
        {
            var st = s.Objective;
            var at = MainPos(s);
            for (int p = 0; p < 2; p++)
            {
                st.Sent[p] = 0;
                int n = ObjectiveSystem.HeroesSent(s, p), first = Teams.First(s, p);
                for (int k = 0; k < n; k++)
                {
                    int pick = -1;
                    long best = 0;
                    for (int slot = 0; slot < s.TeamSize; slot++)
                    {
                        if ((st.Sent[p] & (1 << slot)) != 0) continue;
                        var h = s.Heroes[first + slot];
                        var u = ObjectiveSystem.HeroAt(s, h.Index);
                        // A dead hero counts as at home: it joins when it is back.
                        long dist = u != null ? Geo.DistSq(u.Pos, at) : Geo.DistSq(Geo.TileCenter(s.Map.TownHalls[p]), at);
                        if (pick >= 0 && dist >= best) continue;
                        pick = slot; best = dist;
                    }
                    if (pick >= 0) st.Sent[p] |= 1 << pick;
                }
            }
        }

        static void Present(MatchState s, ObjectiveDef o)
        {
            foreach (var z in s.Objective.Zones)
            {
                ObjectiveSystem.Count(s, z.Pos, o.radius, out int p0, out int p1);
                z.Present0 = p0; z.Present1 = p1;
            }
        }

        // The round's fight this tick: the winner (0, 1), -1 settled with no winner, -2 still on.
        static int Fight(MatchState s, GameDefs d, ObjectiveDef o)
        {
            var st = s.Objective;
            switch (ObjectiveSystem.KindOf(o.kind))
            {
                case ObjectiveKind.Wells:
                {
                    int owner = -2;
                    for (int i = 0; i < st.Zones.Count; i++)
                    {
                        var z = st.Zones[i];
                        Capture(s, z, o.captureTicks, i);
                        if (z.Owner >= 0) st.Score[z.Owner]++;
                        owner = owner == -2 ? z.Owner : owner == z.Owner ? owner : -1;
                    }
                    st.BothHeld = owner >= 0 ? st.BothHeld + 1 : 0;
                    int most = Math.Max(1, o.activeTicks * Math.Max(1, st.Zones.Count) / 2);
                    for (int p = 0; p < 2; p++) st.Bar[p] = Math.Min(1000, st.Score[p] * 1000 / most);
                    if (owner >= 0 && o.holdTicks > 0 && st.BothHeld >= o.holdTicks) return owner;
                    return -2;
                }
                case ObjectiveKind.Storm:
                {
                    var z = st.Zones[0];
                    Capture(s, z, o.captureTicks, 0);
                    for (int p = 0; p < 2; p++) st.Bar[p] = z.Capturer == p ? z.Progress * 1000 / Math.Max(1, o.captureTicks) : 0;
                    return z.Owner >= 0 ? z.Owner : -2;
                }
                case ObjectiveKind.Relic:
                {
                    var z = st.Zones[0];
                    if (z.Present0 > 0 && z.Present1 == 0) st.Score[0]++;
                    else if (z.Present1 > 0 && z.Present0 == 0) st.Score[1]++;
                    else if (z.Present0 > 0 && z.Present1 > 0)
                        for (int p = 0; p < 2; p++) st.Score[p] = Math.Max(0, st.Score[p] - o.decay);
                    for (int p = 0; p < 2; p++)
                    {
                        int was = st.Bar[p];
                        st.Bar[p] = Math.Min(1000, st.Score[p] * 1000 / Math.Max(1, o.captureTicks));
                        if (was < 500 && st.Bar[p] >= 500) ObjectiveSystem.Emit(s, ObjectiveEventKind.Progress, p, 500, z.Pos);
                    }
                    for (int p = 0; p < 2; p++) if (st.Score[p] >= o.captureTicks) return p;
                    return -2;
                }
                case ObjectiveKind.Wagon:
                {
                    var z = st.Zones[0];
                    int escort = st.Escort, robbers = Sides.Rival(s, escort);
                    int e = escort == 0 ? z.Present0 : z.Present1, r = escort == 0 ? z.Present1 : z.Present0;
                    if (r > e)
                    {
                        int was = z.Progress;
                        z.Progress++;
                        if (was * 2 < o.captureTicks && z.Progress * 2 >= o.captureTicks) ObjectiveSystem.Emit(s, ObjectiveEventKind.Progress, robbers, 500, z.Pos);
                    }
                    else z.Along = Math.Min(z.Length, z.Along + o.speed);
                    z.Pos = ObjectiveSystem.Lerp(z.From, z.To, z.Along, z.Length);
                    st.Bar[escort] = (int)((long)z.Along * 1000 / Math.Max(1, z.Length));
                    st.Bar[robbers] = Math.Min(1000, z.Progress * 1000 / Math.Max(1, o.captureTicks));
                    if (z.Progress >= o.captureTicks) return robbers;
                    if (z.Along >= z.Length) return escort;
                    return -2;
                }
                case ObjectiveKind.Herd:
                {
                    var z = st.Zones[0];
                    int diff = z.Present0 - z.Present1;
                    if (diff > 3) diff = 3; if (diff < -3) diff = -3;
                    z.Along = Math.Max(0, Math.Min(z.Length, z.Along - diff * o.speed));
                    z.Pos = ObjectiveSystem.Lerp(z.From, z.To, z.Along, z.Length);
                    int half = Math.Max(1, z.Length / 2);
                    st.Bar[0] = Math.Max(0, (half - z.Along) * 1000 / half);
                    st.Bar[1] = Math.Max(0, (z.Along - half) * 1000 / half);
                    if (z.Along <= 0) return 0;
                    if (z.Along >= z.Length) return 1;
                    return -2;
                }
                case ObjectiveKind.Outlaw:
                {
                    var z = st.Zones[0];
                    OutlawTakesHits(s, d, o, z);
                    for (int p = 0; p < 2; p++) st.Bar[p] = (int)Math.Min(1000L, (long)st.Score[p] * 1000 / Math.Max(1, z.MaxHp));
                    if (z.Hp > 0) return -2;
                    return z.LastHit >= 0 ? s.Heroes[z.LastHit].Owner : -1;
                }
            }
            return -1;
        }

        // Time is up: who comes out ahead, or -1.
        static int Timeout(MatchState s, ObjectiveDef o)
        {
            var st = s.Objective;
            switch (ObjectiveSystem.KindOf(o.kind))
            {
                case ObjectiveKind.Wells:
                    return st.Score[0] > st.Score[1] ? 0 : st.Score[1] > st.Score[0] ? 1 : -1;
                case ObjectiveKind.Wagon:
                    return st.Zones[0].Along * 2 >= st.Zones[0].Length ? st.Escort : -1;
                case ObjectiveKind.Relic:
                {
                    int half = o.captureTicks / 2;
                    if (st.Score[0] > st.Score[1] && st.Score[0] >= half) return 0;
                    if (st.Score[1] > st.Score[0] && st.Score[1] >= half) return 1;
                    return -1;
                }
                case ObjectiveKind.Herd:
                    return st.Bar[0] >= 500 ? 0 : st.Bar[1] >= 500 ? 1 : -1;
                default:
                    return -1; // the storm blows out; the outlaw rides off
            }
        }

        // Standing at a place with no enemy hero there takes it, captureTicks in a row; an empty place loses progress.
        static void Capture(MatchState s, ObjectiveZone z, int captureTicks, int index)
        {
            int side = z.Present0 > 0 && z.Present1 == 0 ? 0 : z.Present1 > 0 && z.Present0 == 0 ? 1 : -1;
            if (side >= 0 && side != z.Owner)
            {
                if (z.Capturer != side) { z.Capturer = side; z.Progress = 0; }
                if (++z.Progress >= Math.Max(1, captureTicks))
                {
                    z.Owner = side; z.Progress = 0; z.Capturer = -1;
                    ObjectiveSystem.Emit(s, ObjectiveEventKind.Progress, side, index, z.Pos);
                }
            }
            else if (z.Present0 == 0 && z.Present1 == 0 && z.Progress > 0) z.Progress--;
            else if (side == z.Owner && side >= 0) { z.Progress = 0; z.Capturer = -1; }
        }

        // Heroes at the outlaw's hideout not busy with another target shoot him, each on its own attack cooldown.
        static void OutlawTakesHits(MatchState s, GameDefs d, ObjectiveDef o, ObjectiveZone z)
        {
            var st = s.Objective;
            long r = (long)o.radius * o.radius;
            for (int i = 0; i < s.Heroes.Length && z.Hp > 0; i++)
            {
                var u = ObjectiveSystem.HeroAt(s, i);
                if (u == null || u.TargetEntityId != 0 || st.HeroCooldown[i] > 0 || Geo.DistSq(u.Pos, z.Pos) > r) continue;
                int dmg = ObjectiveSystem.Damage(s, d, u, u.Damage, false);
                dmg = Camps.BuffDamage(s, d, u, dmg, false);
                z.Hp -= dmg;
                st.Score[u.Owner] += dmg;
                z.LastHit = i;
                st.HeroCooldown[i] = Math.Max(1, u.CooldownTicks);
            }
        }

        /// <summary>CombatSystem: the outlaw shoots the nearest living hero in range (ties to the lowest id).</summary>
        internal static void OutlawShoots(MatchState s, GameDefs d, int[] unitDamage)
        {
            var st = s.Objective;
            if (st.Zones.Count == 0) return;
            var z = st.Zones[0];
            if (z.Hp <= 0) return;
            if (z.Cooldown > 0) { z.Cooldown--; return; }
            var o = ObjectiveSystem.Current(s);
            long range = (long)o.range * o.range, best = 0;
            int pick = -1;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (!u.IsHero || u.Hp <= 0) continue;
                long dist = Geo.DistSq(u.Pos, z.Pos);
                if (dist > range || (pick >= 0 && (dist > best || (dist == best && u.Id > s.Units[pick].Id)))) continue;
                pick = i; best = dist;
            }
            if (pick < 0) return;
            unitDamage[pick] += ObjectiveSystem.Scale(o.damage, ObjectiveSystem.RewardPercent(ObjectiveDefs.Shipped, st.Round));
            z.Cooldown = Math.Max(1, o.cooldownTicks);
        }

        static void Settle(MatchState s, GameDefs d, ObjectiveDefs defs, ObjectiveDef o, int winner)
        {
            var st = s.Objective;
            int percent = ObjectiveSystem.RewardPercent(defs, st.Round);
            var at = MainPos(s);
            if (winner >= 0) { st.Wins[winner]++; st.LastWinner = winner; }
            for (int p = 0; p < 2; p++) st.Bar[p] = winner == p ? 1000 : Math.Min(st.Bar[p], 999);
            ObjectiveSystem.Emit(s, ObjectiveEventKind.Won, winner, percent, at);
            if (winner >= 0) ObjectiveRewards.Give(s, d, o, winner, percent, at);
            st.Phase = ObjectivePhase.Idle;
            st.NextStart += defs.timing.repeatTicks;
            // A round settled before its start time (never today) still waits a full gap.
            if (st.NextStart - defs.timing.warningTicks <= s.Tick) st.NextStart = s.Tick + defs.timing.repeatTicks;
            st.Sent[0] = st.Sent[1] = 0;
            st.Zones.Clear();
        }
    }
}
