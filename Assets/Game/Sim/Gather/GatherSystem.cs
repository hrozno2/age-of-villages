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
                int have = 0, crew = camp.Workers + Outworks.ExtraCrew(s, d, camp); // land round: a Bunkhouse's people
                for (int i = 0; i < list.Count; i++) if (list[i].CampId == camp.Id) have++;
                for (int i = list.Count - 1; i >= 0 && have > crew; i--)
                    if (list[i].CampId == camp.Id) { list.RemoveAt(i); have--; }
                for (; have < crew; have++)
                    list.Add(new Hauler
                    {
                        Id = g.NextHaulerId++, Owner = camp.Owner, CampId = camp.Id, Kind = kind,
                        Pos = Gathering.Centre(d, camp), State = kind == Resource.Wood && Land.On(s) ? HaulerState.ToCamp : HaulerState.Loading, Timer = d.gather.loadTicks,
                    });
            }
        }

        // Each hauler at work, in list order, is hit by the first enemy unit (in unit order) off cooldown and not
        // stunned that has it within range; a hero only while it is out fighting (not retreating, recalling or healing).
        static void Raids(MatchState s, GameDefs d, GatherState g)
        {
            if (g.Haulers.Count == 0) return;
            if (s.RaidSq == null || s.RaidSq.Length < s.Units.Count) s.RaidSq = new long[s.Units.Count * 2];
            for (int k = 0; k < s.Units.Count; k++) s.RaidSq[k] = RaidSq(s, d, s.Units[k]);
            var at = s.Places();
            for (int i = 0; i < g.Haulers.Count; i++)
            {
                var h = g.Haulers[i];
                if (h.State == HaulerState.Down) continue;
                for (int k = 0; k < s.Units.Count; k++)
                {
                    if (Geo.DistSq(at[k], h.Pos) > s.RaidSq[k] || !Sides.Hostile(s, s.Units[k].Owner, h.Owner)) continue;
                    var u = s.Units[k];
                    u.Cooldown = u.CooldownTicks;
                    if (u.Cooldown > 0) s.RaidSq[k] = -1; // its shot is spent
                    h.Carry = 0;
                    h.DropId = 0;
                    h.Tree = 0;
                    h.State = HaulerState.Down;
                    h.Timer = FortSystem.EscortHit(s, d, h.Owner, u, d.gather.downTicks); // town-wall round: the deputy shoots back
                    if (h.Owner >= 0 && h.Owner < g.Drops.Length) g.Drops[h.Owner]++;
                    break;
                }
            }
        }

        // How far the unit can hit a hauler this tick, squared; -1 for one that cannot shoot now.
        static long RaidSq(MatchState s, GameDefs d, Unit u)
        {
            if (u.Owner == Camps.Neutral || u.Hp <= 0 || u.Cooldown > 0 || u.StunTicks > 0) return -1;
            if (u.IsHero)
            {
                var hs = Teams.Of(s, u);
                if (hs == null || hs.Mode == HeroMode.Retreat || hs.Mode == HeroMode.Recall || hs.Mode == HeroMode.Heal) return -1;
            }
            long range = WeatherSystem.Aims(s, d, UnitStats.Of(s, d, u).range);
            return range * range;
        }

        static void Act(MatchState s, GameDefs d, GatherState g, Hauler h)
        {
            var r = d.gather;
            var camp = Find(s, h.CampId);
            if (camp == null) return;
            if (GoldRush.Act(s, d, h, camp)) return; // house rules: out for a fallen hero's gold
            switch (h.State)
            {
                case HaulerState.Down:
                    if (--h.Timer <= 0) h.State = HaulerState.ToCamp;
                    return;
                case HaulerState.Loading:
                {
                    if (h.Timer > 0) h.Timer = System.Math.Max(0, h.Timer - WeatherSystem.WorkSteps(s, d, h.Pos)); // weather mechanics round: heat and snow
                    if (h.Timer > 0) return;
                    if (h.Tree > 0 && Land.WoodAt(s, (h.Tree - 1) % s.Map.Width, (h.Tree - 1) / s.Map.Width) <= 0) { h.Tree = 0; h.State = HaulerState.ToCamp; return; } // land round: somebody else felled it
                    var drop = Gathering.Dropoff(s, d, h.Owner, h.Pos);
                    if (drop == null) return;
                    if (!EconSystem.TakeLoad(s, d, h, camp)) return; // economy catch-up round: storage full, or the point is worked out for now
                    h.Carry = Gathering.Load(s, d, camp);
                    if (Land.On(s))
                    {
                        // Land round: the load leaves the ground; a tree's last load may be a small one.
                        int point = Gathering.PointOf(s, d, camp), need = EconSystem.BaseLoad(s, d, camp, point);
                        int got = Land.TakeLoad(s, d, h, camp, point, need);
                        if (got < need && need > 0) h.Carry = (int)((long)h.Carry * got / need);
                        h.Tree = 0;
                    }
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
                    if (!Walk(s, d, h, drop, camp, r)) return;
                    Hand(s, g, h);
                    h.State = HaulerState.ToCamp;
                    return;
                }
                case HaulerState.ToCamp:
                    if (h.Kind == Resource.Wood && Land.On(s) && ToTree(s, d, h, camp, r)) return; // land round
                    if (!Walk(s, d, h, camp, camp, r)) return;
                    h.State = HaulerState.Loading;
                    h.Timer = r.loadTicks;
                    return;
            }
        }

        // Land round: a Lumber camp's hauler walks to the tree nearest its camp with wood for it, and cuts there. False when
        // no tree is in reach, or no way leads to it: then it gathers what brush there is at the camp, as before.
        static bool ToTree(MatchState s, GameDefs d, Hauler h, Building camp, GatherRules r)
        {
            int w = s.Map.Width;
            if (h.Tree > 0 && Land.WoodAt(s, (h.Tree - 1) % w, (h.Tree - 1) / w) <= 0) h.Tree = 0;
            if (h.Tree == 0)
            {
                int need = EconSystem.BaseLoad(s, d, camp, Gathering.PointOf(s, d, camp));
                int tree = Land.NearestTree(s, d, h.Owner, Gathering.Centre(d, camp), d.land.chopReach, need, h);
                if (tree < 0) tree = Land.NearestTree(s, d, h.Owner, Gathering.Centre(d, camp), d.land.chopReach, 0, h); // the last tree: share it
                if (tree < 0) return false;
                h.Tree = tree + 1;
            }
            var aim = Geo.TileCenter(new TilePos((h.Tree - 1) % w, (h.Tree - 1) / w));
            // Round buildings by way of the camp, whose path all its people share.
            bool there = Geo.DistSq(h.Pos, aim) <= (long)TreeReach * TreeReach;
            if (!there)
            {
                // The way round buildings comes from the flow field to the tree (a detour by the camp first sent the
                // hauler back and forth between the camp and the first step of that way for good).
                var before = h.Pos;
                there = WalkTo(s, d, h, null, aim, TreeReach, camp.Id);
                // No way to the tree from here (buildings or forest all round it): this trip cuts at the camp instead of
                // standing still for good.
                if (!there && h.Pos.X == before.X && h.Pos.Y == before.Y) return false;
            }
            if (!there) return true;
            h.State = HaulerState.Loading;
            h.Timer = r.loadTicks;
            return true;
        }

        const int TreeReach = 700;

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

        // One tick's walk toward the nearest point of the building's footprint; true once within gather.deliverReach of
        // it (on the tick it gets there). QA 2 I2: straight while nothing stands in the way (its own camp, the goal and
        // the owner's gates aside), else one step along the hauler field round walls and buildings, through the gates.
        static bool Walk(MatchState s, GameDefs d, Hauler h, Building b, Building camp, GatherRules r)
        {
            int reach = r.deliverReach + (b.Id == camp.Id ? 0 : FactionSystem.GatherReach(s, d, h.Owner)); // factions round: Kin hand over from further away
            return WalkTo(s, d, h, b, MovementSystem.NearestPoint(d, b, h.Pos), reach, camp.Id);
        }

        /// <summary>House rules: the same walk for a hauler on an errand, to one of its town's drop-offs.</summary>
        internal static bool WalkTo(MatchState s, GameDefs d, Hauler h, Building b, Building camp) { return Walk(s, d, h, b, camp, d.gather); }

        /// <summary>House rules: the same walk to a spot on the ground.</summary>
        internal static bool WalkTo(MatchState s, GameDefs d, Hauler h, Vec2i aim, int reach, int camp) { return WalkTo(s, d, h, null, aim, reach, camp); }

        // To the aim: a point of building b, or of the open ground when b is null.
        static bool WalkTo(MatchState s, GameDefs d, Hauler h, Building b, Vec2i aim, int reach, int camp)
        {
            int speed = WeatherSystem.WorkSpeed(s, d, h.Pos, d.gather.haulerSpeed); // weather mechanics round: heat and snow
            speed = GrovesAndGalleries.HaulerSpeed(s, d, h.Owner, speed); // peoples round, Glacians: an enemy's Deep Winter
            speed = Bargains.HaulerSpeed(s, d, h.Owner, speed); // peoples round, Hag Covens
            int goal = b != null ? b.Id : 0;
            long dist = Gathering.Sqrt(Geo.DistSq(h.Pos, aim));
            if (dist <= reach) return true;
            if (!Clear(s, h, h.Pos, aim, goal, camp))
            {
                var field = b != null ? FlowField.GetHaul(s, d, h.Owner, b) : FlowField.GetHaulPoint(s, d, h.Owner, new TilePos(aim.X / Geo.Tile, aim.Y / Geo.Tile));
                var tile = new TilePos(h.Pos.X / Geo.Tile, h.Pos.Y / Geo.Tile);
                var next = field != null ? field.Next(tile) : tile;
                if (next.X != tile.X || next.Y != tile.Y)
                {
                    // Cut the field's corners: aim at the farthest of the next few tiles in a clear straight line.
                    var to = Geo.TileCenter(next);
                    var ahead = next;
                    for (int k = 0; k < LookAheadTiles; k++)
                    {
                        var after = field.Next(ahead);
                        if (after.X == ahead.X && after.Y == ahead.Y) break;
                        ahead = after;
                        var c = Geo.TileCenter(ahead);
                        if (!Clear(s, h, h.Pos, c, goal, camp)) break;
                        to = c;
                    }
                    long left = Gathering.Sqrt(Geo.DistSq(h.Pos, to));
                    long move = left < speed ? left : speed;
                    if (left > 0) h.Pos = new Vec2i(h.Pos.X + (int)((to.X - h.Pos.X) * move / left), h.Pos.Y + (int)((to.Y - h.Pos.Y) * move / left));
                    return false;
                }
                // No way round (or still inside its own camp): straight on, as before.
            }
            long step = dist - reach;
            if (step > speed) step = speed;
            long dx = aim.X - h.Pos.X, dy = aim.Y - h.Pos.Y;
            h.Pos = new Vec2i(h.Pos.X + (int)(dx * step / dist), h.Pos.Y + (int)(dy * step / dist));
            return Gathering.Sqrt(Geo.DistSq(h.Pos, aim)) <= reach + 1;
        }

        // Whether the straight walk crosses no building other than the goal, its own camp and the owner's gates
        // (sampled every 100 milli-tiles, corners included).
        const int LookAheadTiles = 6;

        static bool Clear(MatchState s, Hauler h, Vec2i from, Vec2i aim, int goal, int camp)
        {
            const int Sample = 100;
            long dx = aim.X - from.X, dy = aim.Y - from.Y;
            long dist = Gathering.Sqrt(dx * dx + dy * dy);
            if (dist <= 0) return true;
            var prev = new TilePos(from.X / Geo.Tile, from.Y / Geo.Tile);
            for (long t = Sample; ; t += Sample)
            {
                if (t > dist) t = dist;
                var p = new Vec2i(from.X + (int)(dx * t / dist), from.Y + (int)(dy * t / dist));
                var tile = new TilePos(p.X / Geo.Tile, p.Y / Geo.Tile);
                if (tile.X != prev.X || tile.Y != prev.Y)
                {
                    if (Blocks(s, h, tile, goal, camp) || TerrainRules.BlocksStep(s, prev, tile)) return false; // maps round: water and mesa
                    if (TerrainRules.Lava(s, tile)) return false; // hazards round: round the lava where there is a way
                    if (tile.X != prev.X && tile.Y != prev.Y
                        && (Blocks(s, h, new TilePos(tile.X, prev.Y), goal, camp) || Blocks(s, h, new TilePos(prev.X, tile.Y), goal, camp)))
                        return false;
                    prev = tile;
                }
                if (t == dist) return true;
            }
        }

        static bool Blocks(MatchState s, Hauler h, TilePos t, int goal, int camp)
        {
            int id = s.Occupancy.BuildingAt(t);
            if (id == 0 || id == goal || id == camp) return false;
            var b = Find(s, id);
            return b == null || b.Owner != h.Owner || !Walls.IsGateDef(s, b.Def);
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
                if (Land.On(s)) h.Add(x.Tree);
            }
            for (int i = 0; i < g.Delivered.Length; i++) h.Add(g.Delivered[i]);
            for (int i = 0; i < g.Loads.Length; i++) { h.Add(g.Loads[i]); h.Add(g.Drops[i]); }
        }
    }
}
