namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Haulers (the gathering round), just before CombatSystem each tick on a map with resource points. Each complete camp
    /// has one hauler per staffed worker (a hit hauler still counts). A hauler fills a load at its camp for
    /// gather.loadTicks, walks it straight to its owner's nearest drop-off and hands it in (the town gets it then),
    /// and walks back. Any enemy unit off cooldown that has a hauler within its range spends its shot on it: the
    /// hauler drops what it carries and is out of work for gather.downTicks, then walks back to its camp. Camps and
    /// Depots are fought as buildings (see <see cref="Gathering.RaidTarget"/>); a destroyed camp takes its haulers
    /// with it and frees its point.
    /// </summary>
    public static class GatherSystem
    {
        public static void Step(MatchState s, GameDefs d)
        {
            if (!Gathering.Active(s, d)) return;
            var g = s.Gather;
            SyncHaulers(s, d, g);
            Raids(s, d, g);
            for (int i = 0; i < g.Haulers.Count; i++) Act(s, d, g, g.Haulers[i]);
        }

        // Haulers of a camp that is gone leave; each camp then gets one per staffed worker, the newest leaving first.
        static void SyncHaulers(MatchState s, GameDefs d, GatherState g)
        {
            var list = g.Haulers;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var camp = Find(s, list[i].CampId);
                if (camp == null || camp.Hp <= 0 || !camp.Complete) list.RemoveAt(i);
            }
            for (int b = 0; b < s.Buildings.Count; b++)
            {
                var camp = s.Buildings[b];
                var kind = Gathering.CampResource(d, camp.Def);
                if (kind == Resource.None || !camp.Complete || camp.Hp <= 0) continue;
                int have = 0;
                for (int i = 0; i < list.Count; i++) if (list[i].CampId == camp.Id) have++;
                for (int i = list.Count - 1; i >= 0 && have > camp.Workers; i--)
                    if (list[i].CampId == camp.Id) { list.RemoveAt(i); have--; }
                for (; have < camp.Workers; have++)
                    list.Add(new Hauler
                    {
                        Id = g.NextHaulerId++, Owner = camp.Owner, CampId = camp.Id, Kind = kind,
                        Pos = Gathering.Centre(d, camp), State = HaulerState.Loading, Timer = d.gather.loadTicks,
                    });
            }
        }

        // Each hauler at work, in list order, is hit by the first enemy unit (in unit order) off cooldown and not
        // stunned that has it within range; a hero only while it is out fighting (not retreating, recalling or healing).
        static void Raids(MatchState s, GameDefs d, GatherState g)
        {
            for (int i = 0; i < g.Haulers.Count; i++)
            {
                var h = g.Haulers[i];
                if (h.State == HaulerState.Down) continue;
                for (int k = 0; k < s.Units.Count; k++)
                {
                    var u = s.Units[k];
                    if (u.Owner != 1 - h.Owner || u.Hp <= 0 || u.Cooldown > 0 || u.StunTicks > 0) continue;
                    if (u.IsHero)
                    {
                        var hs = Teams.Of(s, u);
                        if (hs == null || hs.Mode == HeroMode.Retreat || hs.Mode == HeroMode.Recall || hs.Mode == HeroMode.Heal) continue;
                    }
                    long range = UnitStats.Of(s, d, u).range;
                    if (Geo.DistSq(u.Pos, h.Pos) > range * range) continue;
                    u.Cooldown = u.CooldownTicks;
                    h.Carry = 0;
                    h.DropId = 0;
                    h.State = HaulerState.Down;
                    h.Timer = d.gather.downTicks;
                    if (h.Owner >= 0 && h.Owner < g.Drops.Length) g.Drops[h.Owner]++;
                    break;
                }
            }
        }

        static void Act(MatchState s, GameDefs d, GatherState g, Hauler h)
        {
            var r = d.gather;
            var camp = Find(s, h.CampId);
            if (camp == null) return;
            switch (h.State)
            {
                case HaulerState.Down:
                    if (--h.Timer <= 0) h.State = HaulerState.ToCamp;
                    return;
                case HaulerState.Loading:
                {
                    if (h.Timer > 0) h.Timer--;
                    if (h.Timer > 0) return;
                    var drop = Gathering.Dropoff(s, d, h.Owner, h.Pos);
                    if (drop == null) return;
                    h.Carry = Gathering.Load(s, d, camp);
                    h.DropId = drop.Id;
                    h.State = HaulerState.ToDrop;
                    return;
                }
                case HaulerState.ToDrop:
                {
                    var drop = Find(s, h.DropId);
                    if (drop == null || drop.Hp <= 0 || !drop.Complete)
                    {
                        drop = Gathering.Dropoff(s, d, h.Owner, h.Pos);
                        if (drop == null) return;
                        h.DropId = drop.Id;
                    }
                    if (!Walk(d, h, drop, r)) return;
                    Hand(s, g, h);
                    h.State = HaulerState.ToCamp;
                    return;
                }
                case HaulerState.ToCamp:
                    if (!Walk(d, h, camp, r)) return;
                    h.State = HaulerState.Loading;
                    h.Timer = r.loadTicks;
                    return;
            }
        }

        // The load goes into the owner's stock now.
        static void Hand(MatchState s, GatherState g, Hauler h)
        {
            var p = s.Players[h.Owner];
            switch (h.Kind)
            {
                case Resource.Food: p.Food += h.Carry; break;
                case Resource.Wood: p.Wood += h.Carry; break;
                case Resource.Gold: p.Gold += h.Carry; break;
            }
            int slot = h.Owner * 3 + (int)h.Kind - 1;
            if (slot >= 0 && slot < g.Delivered.Length) g.Delivered[slot] += h.Carry;
            if (h.Owner < g.Loads.Length) g.Loads[h.Owner]++;
            h.Carry = 0;
            h.DropId = 0;
        }

        // One tick's walk, straight, toward the nearest point of the building's footprint; true once within
        // gather.deliverReach of it (on the tick it gets there).
        static bool Walk(GameDefs d, Hauler h, Building b, GatherRules r)
        {
            var aim = MovementSystem.NearestPoint(d, b, h.Pos);
            long dist = Gathering.Sqrt(Geo.DistSq(h.Pos, aim));
            if (dist <= r.deliverReach) return true;
            long step = dist - r.deliverReach;
            if (step > r.haulerSpeed) step = r.haulerSpeed;
            long dx = aim.X - h.Pos.X, dy = aim.Y - h.Pos.Y;
            h.Pos = new Vec2i(h.Pos.X + (int)(dx * step / dist), h.Pos.Y + (int)(dy * step / dist));
            return Gathering.Sqrt(Geo.DistSq(h.Pos, aim)) <= r.deliverReach + 1;
        }

        static Building Find(MatchState s, int id)
        {
            if (id == 0) return null;
            for (int i = 0; i < s.Buildings.Count; i++)
                if (s.Buildings[i].Id == id) return s.Buildings[i];
            return null;
        }

        /// <summary>Adds all of the gathering round's mutable state to the match checksum.</summary>
        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            var g = s.Gather;
            h.Add(g.NextHaulerId);
            h.Add(g.Haulers.Count);
            foreach (var x in g.Haulers)
            {
                h.Add(x.Id); h.Add(x.Owner); h.Add(x.CampId); h.Add(x.DropId); h.Add(x.Carry); h.Add(x.Timer);
                h.Add((int)x.Kind); h.Add(x.Pos.X); h.Add(x.Pos.Y); h.Add((int)x.State);
            }
            for (int i = 0; i < g.Delivered.Length; i++) h.Add(g.Delivered[i]);
            for (int i = 0; i < g.Loads.Length; i++) { h.Add(g.Loads[i]); h.Add(g.Drops[i]); }
        }
    }
}
