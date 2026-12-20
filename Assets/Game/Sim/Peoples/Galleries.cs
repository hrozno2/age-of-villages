using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Peoples round, Glacians: the Ice Galleries. The town digs Gallery Mouths (a cheap 1x1 building it raises itself,
    /// no builder needed) inside its build zone or round any spot one of its heroes stood on for galleries.surveyTicks.
    /// Every two of a town's mouths are joined: a retreating hero, or a hauler, that comes within reach of one goes
    /// under for galleries.travelTicks and comes up beside the mouth nearest where it is going. A mouth that falls
    /// while someone is under way ends the trip where it started. Sinkhole makes a crater of slow ground near a mouth
    /// and drops enemy wall pieces on it; Deep Winter slows the enemy on its own half for a while. The mouth lists
    /// and the crater map are cached and rebuilt only when a building or a crater changes. Ints only; nothing here
    /// runs in a match without the race.
    /// </summary>
    public static class Galleries
    {
        const int SampleEvery = 10, EnterEvery = 5;

        public static bool Plays(MatchState s, int player)
        {
            var g = s.Galleries;
            return player >= 0 && player < g.Plays.Length && g.Plays[player];
        }

        public static bool Any(MatchState s) { return s.Galleries.Plays.Length > 0; }

        /// <summary>The Gallery Mouth's index in the building defs, or -1.</summary>
        public static int MouthDef(GameDefs d)
        {
            return d.galleries != null && d.galleries.mouth != null ? DefIndex.Building(d, d.galleries.mouth.id) : -1;
        }

        internal static void Init(MatchState s, GameDefs d)
        {
            var r = d.galleries;
            if (r == null || r.mouth == null || string.IsNullOrEmpty(r.race)) return;
            if (DefIndex.Building(d, r.mouth.id) < 0) d.buildings.Add(r.mouth);
            // The town plan counted the buildings before the mouth joined them: its tally takes the new length now, as its
            // own step would on the first tick (a save and a new match must agree on it).
            if (s.Plan != null && s.Plan.Owned != null && s.Plan.Owned.Length > 0 && s.Plan.Owned.Length != d.buildings.Count) s.Plan.Owned = new int[d.buildings.Count];
            int n = s.Players.Length;
            bool any = false;
            var plays = new bool[n];
            for (int p = 0; p < n; p++)
            {
                var race = RaceSystem.Def(s, d, p);
                plays[p] = race != null && race.id == r.race;
                any |= plays[p];
            }
            if (!any) return;
            var g = s.Galleries;
            g.Plays = plays;
            g.SinkholeCooldown = new int[n]; g.WinterCooldown = new int[n]; g.WinterTicks = new int[n]; g.Trips = new int[n];
            int heroes = s.Heroes.Length;
            g.StandX = new int[heroes]; g.StandY = new int[heroes]; g.Stood = new int[heroes];
            for (int i = 0; i < heroes; i++) g.StandX[i] = g.StandY[i] = -100;
        }

        // ---------------- Caches ----------------

        static void Refresh(MatchState s, GameDefs d)
        {
            var g = s.Galleries;
            int n = s.Players.Length;
            if (g.Mouths == null || g.Mouths.Length != n)
            {
                g.Mouths = new List<Building>[n];
                for (int p = 0; p < n; p++) g.Mouths[p] = new List<Building>();
                g.MouthVersion = int.MinValue;
                g.MouthDef = MouthDef(d);
                g.Halls = new Vec2i[n];
                for (int p = 0; p < n; p++) g.Halls[p] = new Vec2i(s.Map.TownHalls[p].X * Geo.Tile + 3 * Geo.Tile / 2, s.Map.TownHalls[p].Y * Geo.Tile + 3 * Geo.Tile / 2);
            }
            if (g.MouthVersion != s.Occupancy.Version)
            {
                g.MouthVersion = s.Occupancy.Version;
                for (int p = 0; p < n; p++) g.Mouths[p].Clear();
                for (int i = 0; i < s.Buildings.Count; i++)
                {
                    var b = s.Buildings[i];
                    if (b.Def == g.MouthDef && b.Complete && b.Hp > 0 && b.Owner >= 0 && b.Owner < n) g.Mouths[b.Owner].Add(b);
                }
            }
            if (g.CraterCount != g.Craters.Count || g.CraterAt == null)
            {
                int len = s.Map.Tiles.Length, w = s.Map.Width;
                if (g.CraterAt == null || g.CraterAt.Length != len) g.CraterAt = new byte[len];
                else Array.Clear(g.CraterAt, 0, len);
                int rad = Math.Max(0, d.galleries.sinkholeRadius);
                for (int i = 0; i < g.Craters.Count; i++)
                {
                    var c = g.Craters[i];
                    for (int y = c.At.Y - rad; y <= c.At.Y + rad; y++)
                        for (int x = c.At.X - rad; x <= c.At.X + rad; x++)
                            if (s.Map.InBounds(x, y) && InDisc(x - c.At.X, y - c.At.Y, rad)) g.CraterAt[y * w + x] = (byte)(c.Owner + 1);
                }
                g.CraterCount = g.Craters.Count;
            }
        }

        /// <summary>A round crater: within the radius, corners cut.</summary>
        public static bool InDisc(int dx, int dy, int radius) { return dx * dx + dy * dy <= radius * radius + radius; }

        /// <summary>The player's complete mouths (cached; do not keep or change the list).</summary>
        public static List<Building> Mouths(MatchState s, GameDefs d, int player)
        {
            if (!Plays(s, player)) return Empty;
            Refresh(s, d);
            return s.Galleries.Mouths[player];
        }

        static readonly List<Building> Empty = new List<Building>();

        /// <summary>The player's mouths, complete or still being dug.</summary>
        public static int MouthCount(MatchState s, GameDefs d, int player)
        {
            int def = MouthDef(d), n = 0;
            for (int i = 0; i < s.Buildings.Count; i++) if (s.Buildings[i].Def == def && s.Buildings[i].Owner == player && s.Buildings[i].Hp > 0) n++;
            return n;
        }

        public static int SinkholeTicksLeft(MatchState s, int player) { var g = s.Galleries; return player >= 0 && player < g.SinkholeCooldown.Length ? g.SinkholeCooldown[player] : 0; }
        public static int WinterTicksLeft(MatchState s, int player) { var g = s.Galleries; return player >= 0 && player < g.WinterCooldown.Length ? g.WinterCooldown[player] : 0; }
        /// <summary>Ticks of Deep Winter this player still has over its enemies.</summary>
        public static int WinterOn(MatchState s, int player) { var g = s.Galleries; return player >= 0 && player < g.WinterTicks.Length ? g.WinterTicks[player] : 0; }
        /// <summary>Ticks of an enemy's Deep Winter still over this player.</summary>
        public static int WinterOver(MatchState s, int player)
        {
            var g = s.Galleries;
            int most = 0;
            for (int p = 0; p < g.WinterTicks.Length; p++) if (p != player && Sides.Hostile(s, p, player) && g.WinterTicks[p] > most) most = g.WinterTicks[p];
            return most;
        }
        public static int TripCount(MatchState s, int player) { var g = s.Galleries; return player >= 0 && player < g.Trips.Length ? g.Trips[player] : 0; }

        // ---------------- Step ----------------

        internal static void Step(MatchState s, GameDefs d)
        {
            var g = s.Galleries;
            if (g.Plays.Length == 0) return;
            var r = d.galleries;
            Refresh(s, d);
            for (int p = 0; p < g.Plays.Length; p++)
            {
                if (g.SinkholeCooldown[p] > 0) g.SinkholeCooldown[p]--;
                if (g.WinterCooldown[p] > 0) g.WinterCooldown[p]--;
                if (g.WinterTicks[p] > 0) g.WinterTicks[p]--;
            }
            for (int i = g.Craters.Count - 1; i >= 0; i--) if (--g.Craters[i].TicksLeft <= 0) g.Craters.RemoveAt(i);
            for (int i = g.Digs.Count - 1; i >= 0; i--) Dig(s, d, g, i);
            if (s.Tick % SampleEvery == 0) Sample(s, r, g);
            for (int i = g.TripsNow.Count - 1; i >= 0; i--) Travel(s, d, g, i);
            if (s.Tick % EnterEvery == 0) Enter(s, d, g);
        }

        // One tick of digging: the same health curve as a builder's site, without the builder.
        static void Dig(MatchState s, GameDefs d, GalleryState g, int index)
        {
            Building b = Find(s, g.Digs[index]);
            if (b == null || b.Hp <= 0 || b.Complete) { g.Digs.RemoveAt(index); return; }
            var def = d.buildings[b.Def];
            int prev = Built(def, b.BuildProgress);
            b.BuildProgress++;
            if (b.BuildProgress < def.buildTicks) { b.Hp += Built(def, b.BuildProgress) - prev; return; }
            b.Complete = true;
            b.Hp += def.hp - prev;
            b.Hp += TownTech.MaxHp(s, d, b) - def.hp;
            g.Digs.RemoveAt(index);
            g.MouthVersion = int.MinValue;
        }

        static int Built(BuildingDef def, int progress)
        {
            if (def.buildTicks <= 0) return 1;
            long hp = (long)def.hp * progress / def.buildTicks;
            return hp < 1 ? 1 : (int)hp;
        }

        static Building Find(MatchState s, int id)
        {
            for (int i = 0; i < s.Buildings.Count; i++) if (s.Buildings[i].Id == id) return s.Buildings[i];
            return null;
        }

        // Where each gallery town's heroes have stood: a hero that keeps within a tile of one spot surveys it.
        static void Sample(MatchState s, GalleryRules r, GalleryState g)
        {
            for (int i = 0; i < s.Heroes.Length && i < g.Stood.Length; i++)
            {
                var h = s.Heroes[i];
                if (!g.Plays[h.Owner]) continue;
                var u = HeroSystem.HeroUnit(s, h);
                if (u == null) { g.Stood[i] = 0; continue; }
                int x = u.Pos.X / Geo.Tile, y = u.Pos.Y / Geo.Tile;
                if (Math.Abs(x - g.StandX[i]) > 1 || Math.Abs(y - g.StandY[i]) > 1) { g.StandX[i] = x; g.StandY[i] = y; g.Stood[i] = 0; continue; }
                g.Stood[i] += SampleEvery;
                if (g.Stood[i] < r.surveyTicks) continue;
                g.Stood[i] = 0;
                if (Surveyed(s, r, h.Owner, new TilePos(g.StandX[i], g.StandY[i]), 1)) continue;
                g.Surveys.Add(new Survey { Owner = h.Owner, At = new TilePos(g.StandX[i], g.StandY[i]) });
                int mine = 0;
                for (int k = g.Surveys.Count - 1; k >= 0; k--)
                    if (g.Surveys[k].Owner == h.Owner && ++mine > r.maxSurveys) g.Surveys.RemoveAt(k);
            }
        }

        /// <summary>Whether the tile is within `within` tiles of a spot the player's heroes surveyed.</summary>
        public static bool Surveyed(MatchState s, GalleryRules r, int player, TilePos at, int within)
        {
            var list = s.Galleries.Surveys;
            for (int i = 0; i < list.Count; i++)
                if (list[i].Owner == player && Math.Abs(list[i].At.X - at.X) <= within && Math.Abs(list[i].At.Y - at.Y) <= within) return true;
            return false;
        }

        // ---------------- Travel ----------------

        // Heroes on the way home and haulers on their rounds that are beside a mouth go under.
        static void Enter(MatchState s, GameDefs d, GalleryState g)
        {
            var r = d.galleries;
            long reach = (long)r.enterReachTiles * Geo.Tile, gain = (long)r.minGainTiles * Geo.Tile;
            for (int i = 0; i < s.Heroes.Length; i++)
            {
                var h = s.Heroes[i];
                if (!g.Plays[h.Owner] || g.Mouths[h.Owner].Count < 2) continue;
                if (h.Mode != HeroMode.Retreat && h.Mode != HeroMode.Heal) continue;
                var u = HeroSystem.HeroUnit(s, h);
                if (u == null || u.StunTicks > 0 || Under(g, 0, i)) continue;
                TryEnter(s, g, r, 0, i, h.Owner, u.Pos, g.Halls[h.Owner], reach, gain, u);
            }
            var haulers = s.Gather.Haulers;
            for (int i = 0; i < haulers.Count; i++)
            {
                var hl = haulers[i];
                if (hl.Owner < 0 || hl.Owner >= g.Plays.Length || !g.Plays[hl.Owner] || g.Mouths[hl.Owner].Count < 2) continue;
                if (hl.State != HaulerState.ToDrop && hl.State != HaulerState.ToCamp) continue;
                if (Under(g, 1, hl.Id)) continue;
                var goal = Find(s, hl.State == HaulerState.ToDrop ? hl.DropId : hl.CampId);
                if (goal == null) continue;
                TryEnter(s, g, r, 1, hl.Id, hl.Owner, hl.Pos, MovementSystem.NearestPoint(d, goal, hl.Pos), reach, gain, null);
            }
        }

        static bool Under(GalleryState g, int kind, int id)
        {
            for (int i = 0; i < g.TripsNow.Count; i++) if (g.TripsNow[i].Kind == kind && g.TripsNow[i].Id == id) return true;
            return false;
        }

        static void TryEnter(MatchState s, GalleryState g, GalleryRules r, int kind, int id, int owner, Vec2i pos, Vec2i goal, long reach, long gain, Unit hero)
        {
            var mouths = g.Mouths[owner];
            Building near = null, exit = null;
            long nearSq = reach * reach, exitSq = long.MaxValue;
            for (int i = 0; i < mouths.Count; i++)
            {
                var c = Geo.TileCenter(mouths[i].Origin);
                long a = Geo.DistSq(pos, c), b = Geo.DistSq(goal, c);
                if (a <= nearSq) { nearSq = a; near = mouths[i]; }
                if (b < exitSq) { exitSq = b; exit = mouths[i]; }
            }
            if (near == null || exit == null || near.Id == exit.Id) return;
            long walk = HeroRoute.Isqrt(Geo.DistSq(pos, goal)), after = HeroRoute.Isqrt(exitSq);
            if (walk - after < gain) return;
            g.TripsNow.Add(new GalleryTrip { Kind = kind, Id = id, Owner = owner, From = near.Id, To = exit.Id, TicksLeft = Math.Max(1, r.travelTicks) });
            if (hero != null)
            {
                hero.StunTicks = Math.Max(hero.StunTicks, r.travelTicks + 1);
                hero.TargetEntityId = 0;
            }
        }

        // One tick under way. The traveller waits at the mouth it went in by; when the time is up it comes out on a
        // free tile beside the far mouth. If either mouth is gone, or no tile beside the far one is free, the trip
        // ends where it started.
        static void Travel(MatchState s, GameDefs d, GalleryState g, int index)
        {
            var t = g.TripsNow[index];
            var from = Find(s, t.From);
            var to = Find(s, t.To);
            Unit hero = null;
            Hauler hauler = null;
            if (t.Kind == 0)
            {
                if (t.Id >= 0 && t.Id < s.Heroes.Length) hero = HeroSystem.HeroUnit(s, s.Heroes[t.Id]);
            }
            else
            {
                var list = s.Gather.Haulers;
                for (int i = 0; i < list.Count && hauler == null; i++) if (list[i].Id == t.Id) hauler = list[i];
                if (hauler != null && hauler.State != HaulerState.ToDrop && hauler.State != HaulerState.ToCamp) hauler = null;
            }
            bool gone = hero == null && hauler == null;
            bool broken = from == null || to == null || from.Hp <= 0 || to.Hp <= 0 || !from.Complete || !to.Complete;
            if (gone || broken)
            {
                if (hero != null && hero.StunTicks > 0) hero.StunTicks = 1;
                g.TripsNow.RemoveAt(index);
                return;
            }
            if (hauler != null) hauler.Pos = Beside(s, from, hauler.Pos, hauler.Pos);
            if (--t.TicksLeft > 0) return;
            g.TripsNow.RemoveAt(index);
            var goal = t.Kind == 0 ? g.Halls[t.Owner] : Geo.TileCenter(to.Origin);
            var here = hero != null ? hero.Pos : hauler.Pos;
            var come = Beside(s, to, goal, here);
            if (come.X == here.X && come.Y == here.Y) return; // nowhere to come up: stays where it is
            if (hero != null) { hero.Pos = come; hero.TargetEntityId = 0; hero.Blocker = 0; }
            else hauler.Pos = come;
            g.Trips[t.Owner]++;
        }

        // The centre of the free tile beside the mouth nearest the point (first in scan order on ties); fallback when
        // none is free.
        static Vec2i Beside(MatchState s, Building mouth, Vec2i toward, Vec2i fallback)
        {
            long best = long.MaxValue;
            var at = fallback;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0) continue;
                    var t = new TilePos(mouth.Origin.X + dx, mouth.Origin.Y + dy);
                    if (!Open(s, t)) continue;
                    var c = Geo.TileCenter(t);
                    long dist = Geo.DistSq(c, toward);
                    if (dist < best) { best = dist; at = c; }
                }
            return at;
        }

        // On the map, no building, and not water or mesa.
        static bool Open(MatchState s, TilePos t)
        {
            return s.Map.InBounds(t.X, t.Y) && s.Occupancy.BuildingAt(t) == 0 && !TerrainRules.IsBlocking(s.Map.At(t.X, t.Y));
        }

        // ---------------- Gallery Mouth ----------------

        /// <summary>
        /// Whether the player may dig a mouth on the tile: a gallery town, on the map, inside its build zone or within
        /// galleries.surveyRadius of a spot its heroes surveyed, outside the enemy's zone, on buildable ground with open
        /// ground all round it (so it plugs no pass and whoever comes up has room), nobody standing there, fewer than
        /// galleries.maxMouths, and the price in stock.
        /// </summary>
        public static GalleryResult CheckMouth(MatchState s, GameDefs d, int player, TilePos at)
        {
            if (!Plays(s, player) || MouthDef(d) < 0) return GalleryResult.NotYours;
            Groves.Ensure(s);
            var r = d.galleries;
            if (!s.Map.InBounds(at.X, at.Y)) return GalleryResult.OutOfMap;
            if (!Placement.InZone(s, d, player, at) && !Surveyed(s, r, player, at, r.surveyRadius)) return GalleryResult.NotSurveyed;
            for (int p = 0; p < s.Players.Length; p++)
                if (p != player && Sides.Hostile(s, p, player) && Placement.InZone(s, d, p, at)) return GalleryResult.EnemyBase;
            if (s.Occupancy.BuildingAt(at) != 0) return GalleryResult.Occupied;
            var t = s.Map.At(at.X, at.Y);
            if (t == Terrain.Forest || TerrainRules.Unbuildable(t)) return GalleryResult.WrongTerrain;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    if ((dx != 0 || dy != 0) && !Open(s, new TilePos(at.X + dx, at.Y + dy))) return GalleryResult.Cramped;
            if (GrovesAndGalleries.AnyoneOn(s, at, 1, 1)) return GalleryResult.UnitInTheWay;
            if (MouthCount(s, d, player) >= r.maxMouths) return GalleryResult.TooMany;
            var pl = s.Players[player];
            if (pl.Wood < r.mouth.costWood * 1000 || pl.Gold < r.mouth.costGold * 1000) return GalleryResult.CannotAfford;
            return GalleryResult.Ok;
        }

        static void ApplyMouth(MatchState s, GameDefs d, int player, TilePos at)
        {
            if (CheckMouth(s, d, player, at) != GalleryResult.Ok) return;
            var r = d.galleries;
            var pl = s.Players[player];
            pl.Wood -= r.mouth.costWood * 1000;
            pl.Gold -= r.mouth.costGold * 1000;
            int def = MouthDef(d);
            var b = new Building { Id = s.NextEntityId++, Owner = player, Def = def, Origin = at, Hp = 1 };
            s.Buildings.Add(b);
            s.Occupancy.Set(b, r.mouth);
            if (r.mouth.buildTicks <= 0) { b.Complete = true; b.Hp = TownTech.MaxHp(s, d, b); }
            else s.Galleries.Digs.Add(b.Id);
        }

        // ---------------- Sinkhole ----------------

        /// <summary>Whether the player may open a Sinkhole round the tile: ready, the gold in stock, and within
        /// galleries.sinkholeReachTiles of one of its complete mouths.</summary>
        public static GalleryResult CheckSinkhole(MatchState s, GameDefs d, int player, TilePos at)
        {
            if (!Plays(s, player)) return GalleryResult.NotYours;
            var r = d.galleries;
            if (s.Galleries.SinkholeCooldown[player] > 0) return GalleryResult.Cooling;
            if (!s.Map.InBounds(at.X, at.Y)) return GalleryResult.OutOfMap;
            if (s.Players[player].Gold < r.sinkholeCostGold * 1000) return GalleryResult.CannotAfford;
            var mouths = Mouths(s, d, player);
            for (int i = 0; i < mouths.Count; i++)
                if (Math.Abs(mouths[i].Origin.X - at.X) <= r.sinkholeReachTiles && Math.Abs(mouths[i].Origin.Y - at.Y) <= r.sinkholeReachTiles) return GalleryResult.Ok;
            return GalleryResult.TooFar;
        }

        static void ApplySinkhole(MatchState s, GameDefs d, int player, TilePos at)
        {
            if (CheckSinkhole(s, d, player, at) != GalleryResult.Ok) return;
            var r = d.galleries;
            var g = s.Galleries;
            s.Players[player].Gold -= r.sinkholeCostGold * 1000;
            g.SinkholeCooldown[player] = Math.Max(0, r.sinkholeCooldownTicks);
            g.Craters.Add(new Crater { Owner = player, At = at, TicksLeft = Math.Max(1, r.sinkholeTicks) });
            g.CraterCount = -1;
            int rad = Math.Max(0, r.sinkholeRadius);
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Hp <= 0 || !Sides.Hostile(s, b.Owner, player) || !Walls.IsPieceDef(s, b.Def)) continue;
                if (InDisc(b.Origin.X - at.X, b.Origin.Y - at.Y, rad)) b.Hp = 0; // CombatSystem clears it this tick
            }
        }

        // ---------------- Deep Winter ----------------

        public static GalleryResult CheckWinter(MatchState s, GameDefs d, int player)
        {
            if (!Plays(s, player)) return GalleryResult.NotYours;
            if (s.Galleries.WinterCooldown[player] > 0) return GalleryResult.Cooling;
            if (s.Players[player].Gold < d.galleries.deepWinterCostGold * 1000) return GalleryResult.CannotAfford;
            return GalleryResult.Ok;
        }

        static void ApplyWinter(MatchState s, GameDefs d, int player)
        {
            if (CheckWinter(s, d, player) != GalleryResult.Ok) return;
            var r = d.galleries;
            s.Players[player].Gold -= r.deepWinterCostGold * 1000;
            s.Galleries.WinterCooldown[player] = Math.Max(0, r.deepWinterCooldownTicks);
            s.Galleries.WinterTicks[player] = Math.Max(1, r.deepWinterTicks);
        }

        /// <summary>The weather Deep Winter borrows its numbers from, or null.</summary>
        public static WeatherDef WinterWeather(GameDefs d)
        {
            if (d.galleries == null || d.weather == null || d.weather.weather == null) return null;
            var list = d.weather.weather;
            for (int i = 0; i < list.Count; i++) if (list[i] != null && list[i].id == d.galleries.deepWinterWeather) return list[i];
            return null;
        }

        // The borrowed weather's move and work percents, looked up once a match.
        static void WinterNumbers(MatchState s, GameDefs d)
        {
            var g = s.Galleries;
            if (g.WinterMove != int.MinValue) return;
            var w = WinterWeather(d);
            g.WinterMove = w != null ? w.moveSpeedPercent : 0;
            g.WinterWork = w != null ? w.workSpeedPercent : 0;
        }

        // ---------------- Shared hooks ----------------

        internal static bool Apply(MatchState s, GameDefs d, Command c)
        {
            switch (c)
            {
                case DigMouth m: if (d.galleries != null) ApplyMouth(s, d, c.Player, m.At); return true;
                case Sinkhole k: if (d.galleries != null) ApplySinkhole(s, d, c.Player, k.At); return true;
                case DeepWinter _: if (d.galleries != null) ApplyWinter(s, d, c.Player); return true;
            }
            return false;
        }

        /// <summary>The percent of its speed the unit keeps for a crater under it and a Deep Winter over it (100: none).</summary>
        internal static int SpeedPercent(MatchState s, GameDefs d, Unit u, int tile)
        {
            var g = s.Galleries;
            int pct = 100;
            if (g.Craters.Count > 0)
            {
                if (g.CraterCount != g.Craters.Count || g.CraterAt == null) Refresh(s, d);
                int owner = g.CraterAt[tile] - 1;
                int slow = d.galleries.sinkholeSpeedPercent;
                if (owner >= 0 && Sides.Hostile(s, owner, u.Owner) && slow > 0 && slow < 100) pct = slow;
            }
            for (int p = 0; p < g.WinterTicks.Length; p++)
            {
                if (g.WinterTicks[p] <= 0 || !Sides.Hostile(s, p, u.Owner) || u.Owner < 0 || u.Owner >= g.WinterTicks.Length) continue;
                if (g.Halls == null) Refresh(s, d);
                if (Geo.DistSq(u.Pos, g.Halls[u.Owner]) > Geo.DistSq(u.Pos, g.Halls[p])) continue; // not on its own half
                WinterNumbers(s, d);
                if (g.WinterMove < 0 && g.WinterMove > -100) pct = pct * (100 + g.WinterMove) / 100;
                break;
            }
            return pct;
        }

        /// <summary>A hauler's speed under an enemy's Deep Winter.</summary>
        internal static int WorkSpeed(MatchState s, GameDefs d, int owner, int speed)
        {
            var g = s.Galleries;
            for (int p = 0; p < g.WinterTicks.Length; p++)
            {
                if (g.WinterTicks[p] <= 0 || !Sides.Hostile(s, p, owner)) continue;
                WinterNumbers(s, d);
                if (g.WinterWork >= 0 || g.WinterWork <= -100) return speed;
                return Math.Max(1, (int)((long)speed * (100 + g.WinterWork) / 100));
            }
            return speed;
        }

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            var g = s.Galleries;
            if (g.Plays.Length == 0) return;
            h.Add(g.Plays.Length);
            for (int p = 0; p < g.Plays.Length; p++)
            {
                h.Add(g.Plays[p]); h.Add(g.SinkholeCooldown[p]); h.Add(g.WinterCooldown[p]); h.Add(g.WinterTicks[p]); h.Add(g.Trips[p]);
            }
            h.Add(g.Stood.Length);
            for (int i = 0; i < g.Stood.Length; i++) { h.Add(g.StandX[i]); h.Add(g.StandY[i]); h.Add(g.Stood[i]); }
            h.Add(g.Surveys.Count);
            for (int i = 0; i < g.Surveys.Count; i++) { h.Add(g.Surveys[i].Owner); h.Add(g.Surveys[i].At.X); h.Add(g.Surveys[i].At.Y); }
            h.Add(g.Digs.Count);
            for (int i = 0; i < g.Digs.Count; i++) h.Add(g.Digs[i]);
            h.Add(g.TripsNow.Count);
            for (int i = 0; i < g.TripsNow.Count; i++)
            {
                var t = g.TripsNow[i];
                h.Add(t.Kind); h.Add(t.Id); h.Add(t.Owner); h.Add(t.From); h.Add(t.To); h.Add(t.TicksLeft);
            }
            h.Add(g.Craters.Count);
            for (int i = 0; i < g.Craters.Count; i++) { h.Add(g.Craters[i].Owner); h.Add(g.Craters[i].At.X); h.Add(g.Craters[i].At.Y); h.Add(g.Craters[i].TicksLeft); }
        }

        internal static void Validate(GameDefs d, List<string> errors)
        {
            var r = d.galleries;
            if (r == null) return;
            if (string.IsNullOrEmpty(r.race) || RaceSystem.Index(d, r.race) < 0) errors.Add("galleries.race '" + r.race + "' is not a race");
            if (string.IsNullOrEmpty(r.name) || string.IsNullOrEmpty(r.cardText) || string.IsNullOrEmpty(r.sinkholeName) || string.IsNullOrEmpty(r.deepWinterName)) errors.Add("galleries needs name, cardText, sinkholeName and deepWinterName");
            if (r.mouth == null || string.IsNullOrEmpty(r.mouth.id)) { errors.Add("galleries.mouth is missing"); return; }
            if (r.mouth.width != 1 || r.mouth.height != 1 || !r.mouth.prebuilt || r.mouth.hp < 1 || r.mouth.buildTicks < 0 || r.mouth.costWood < 0 || r.mouth.costGold < 0)
                errors.Add("galleries.mouth must be a prebuilt 1x1 building with health and no negative cost");
            if (d.buildings != null)
                for (int i = 0; i < d.buildings.Count; i++)
                    if (d.buildings[i] != null && d.buildings[i].id == r.mouth.id && !ReferenceEquals(d.buildings[i], r.mouth)) errors.Add("galleries.mouth id '" + r.mouth.id + "' is already a building");
            if (r.maxMouths < 2) errors.Add("galleries.maxMouths must be at least 2");
            if (r.surveyTicks < 10 || r.surveyRadius < 0 || r.maxSurveys < 1) errors.Add("galleries survey: ticks at least 10, radius not negative, at least 1 kept");
            if (r.travelTicks < 1 || r.enterReachTiles < 1 || r.minGainTiles < 1) errors.Add("galleries travel numbers must be at least 1");
            if (r.sinkholeReachTiles < 1 || r.sinkholeRadius < 0 || r.sinkholeRadius > 6 || r.sinkholeTicks < 1 || r.sinkholeSpeedPercent < 1 || r.sinkholeSpeedPercent > 100 || r.sinkholeCooldownTicks < 1 || r.sinkholeCostGold < 0)
                errors.Add("galleries sinkhole: reach, ticks and cooldown at least 1, radius 0..6, speed percent 1..100, cost not negative");
            if (r.deepWinterTicks < 1 || r.deepWinterCooldownTicks < 1 || r.deepWinterCostGold < 0) errors.Add("galleries deep winter: ticks and cooldown at least 1, cost not negative");
            if (WinterWeather(d) == null) errors.Add("galleries.deepWinterWeather '" + r.deepWinterWeather + "' is not a weather");
            if (r.botMouths < 0 || r.botBehindTiles < 0 || r.botSinkholeEnemies < 1 || r.botReserveGold < 0) errors.Add("galleries bot numbers must not be negative (botSinkholeEnemies at least 1)");
        }
    }
}
