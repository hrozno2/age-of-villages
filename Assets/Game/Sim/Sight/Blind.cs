using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>What a side believes about an enemy hero's place.</summary>
    public enum HeroWhere : byte { Home, Seen, Near, Missing, Dead }

    /// <summary>What a side knows and guesses of one enemy hero. In the checksum.</summary>
    public sealed class SeenHero
    {
        public HeroWhere Where;
        /// <summary>The tick of the last sight of it (or of its last known return to its hall).</summary>
        public int Tick;
        /// <summary>Where it was then; for Near, where it is believed to stand.</summary>
        public Vec2i Pos;
        public int UnitId, Hp, MaxHp, Damage, Lane;
        [SaveDef(DefList.Item)] public List<int> Items = new List<int>();
    }

    /// <summary>What a side last saw of one lane.</summary>
    public sealed class SeenLane
    {
        /// <summary>The last tick the lane's middle was in sight.</summary>
        public int Tick;
        /// <summary>Enemy soldiers of the lane at the last sight of any, and when that was.</summary>
        public int Soldiers, SoldiersTick;
    }

    /// <summary>A wild camp as a side knows it: up or down when last seen, and when it reckons a fallen one is back.</summary>
    public sealed class SeenCamp
    {
        public bool Up;
        public int BackAt;
    }

    /// <summary>One side's knowledge: what it sees now, what it remembers, and its dice. In the save and the checksum.</summary>
    public sealed class BlindSide
    {
        /// <summary>The first seat of the side.</summary>
        public int Seat;
        /// <summary>The level (index into blind.levels) that says how well it remembers and guesses.</summary>
        public int Level;
        /// <summary>The side's own dice, seeded from the match: nothing the other side does moves them.</summary>
        public SimRandom Rng = new SimRandom(1);
        /// <summary>Ids of the enemy and wild units in sight at the last look, in the units' order.</summary>
        public List<int> Units = new List<int>();
        /// <summary>The enemy buildings it knows of, as last seen, by rising id.</summary>
        public List<Building> Buildings = new List<Building>();
        /// <summary>By hero index; the side's own heroes' entries are not used.</summary>
        public SeenHero[] Heroes = new SeenHero[0];
        public SeenLane[] Lanes = new SeenLane[0];
        public SeenCamp[] Camps = new SeenCamp[0];
        /// <summary>What was left at each resource point when last seen.</summary>
        public int[] PointLeft = new int[0];
        /// <summary>Seats whose supply wagon was in sight at the last look, a bit each.</summary>
        public int Wagons;
        /// <summary>Whether the side thinks of the heroes it cannot see just now (see BlindLevel.guessPercent).</summary>
        public bool Thinks;
        /// <summary>The version of the side's own grid of buildings, and the sum it stands for.</summary>
        public int GridVersion, GridSum;
        /// <summary>How often the set of known buildings changed, and what GridSum was last worked out from.</summary>
        [NotSaved] internal int KnownChanges, FromVersion = int.MinValue, FromKnown;
        [NotSaved] internal ulong FromRest;
    }

    /// <summary>The bots' blindness in this match (see <see cref="Blind"/>); off, and out of the checksum, without fog.</summary>
    public sealed class BlindState
    {
        public bool On;
        /// <summary>One per team, and per seat the index of its team's.</summary>
        public BlindSide[] Sides = new BlindSide[0];
        public int[] SideOf = new int[0];

        [NotSaved] internal BlindEyes Eyes;
        [NotSaved] internal BlindView[] Views;
        [NotSaved] internal HashSet<int>[] InSight;
        [NotSaved] internal Vec2i[] Middles;
    }

    /// <summary>
    /// Blind bots: in a match with fog a bot, and a hero that acts by itself on either side, knows what the player of its
    /// side would. The rules look round for each side as the fog's picture does (<see cref="Sight"/>, every blind.lookTicks),
    /// keep what was seen (<see cref="BlindSide"/>), and hand the deciding code a <see cref="BlindView"/>: a match state with
    /// nothing in it the side does not know. That code (BotController, HeroAi and all they call) reads only the state it is
    /// given, so it cannot cheat by accident. Told to everybody, and so known: hero levels, kills and deaths, how far a town's ground reaches, fallen lane
    /// towers and halls, the boss, the objectives, trains, weather, and the ground itself.
    /// </summary>
    public static class Blind
    {
        public static bool On(MatchState s) { return s.Blind.On; }

        /// <summary>Whether this map plays blind when the setup has fog: all but the two small old ones.</summary>
        public static bool Fits(MapDef map)
        {
            return map.Lanes.Length > 0 && map.Layout != MapLayout.OneLane && map.Layout != MapLayout.ThreeLanes;
        }

        internal static void Init(MatchState s, GameDefs d, MatchSetup setup)
        {
            if (!setup.Fog || d.sight == null || d.blind == null || d.blind.levels == null || d.blind.levels.Count == 0 || !Fits(s.Map) || s.Training.Mission >= 0) return;
            var b = s.Blind;
            b.On = true;
            int seats = s.Players.Length;
            b.SideOf = new int[seats];
            var sides = new List<BlindSide>();
            for (int p = 0; p < seats; p++)
            {
                int known = -1;
                for (int k = 0; k < sides.Count && known < 0; k++) if (!Sides.Hostile(s, sides[k].Seat, p)) known = k;
                if (known < 0)
                {
                    known = sides.Count;
                    string level = setup.SightLevels != null && p < setup.SightLevels.Length ? setup.SightLevels[p] : null;
                    sides.Add(new BlindSide { Seat = p, Level = BlindRules.LevelIndex(d, level), Rng = new SimRandom(unchecked((uint)setup.Seed * 2654435761u ^ (uint)(p + 1) * 0x85EBCA6Bu)) });
                }
                b.SideOf[p] = known;
            }
            b.Sides = sides.ToArray();
            foreach (var side in b.Sides) Start(s, d, side);
            Look(s, d);
            foreach (var side in b.Sides) Settle(s, d, side);
        }

        // What everybody knows before the first soldier marches: the map with its halls and lane towers, and who plays.
        static void Start(MatchState s, GameDefs d, BlindSide side)
        {
            foreach (var b in s.Buildings) if (Sides.Hostile(s, b.Owner, side.Seat) && Told(d, b.Def)) side.Buildings.Add(Copy(b, new Building()));
            side.Heroes = new SeenHero[s.Heroes.Length];
            for (int i = 0; i < side.Heroes.Length; i++)
            {
                var h = s.Heroes[i];
                var k = side.Heroes[i] = new SeenHero { Lane = h.Lane, Pos = Defence.HallCentre(s, d, h.Owner), Where = HeroWhere.Home };
                var u = HeroSystem.HeroUnit(s, h);
                if (u != null) { k.UnitId = u.Id; k.Hp = u.Hp; k.MaxHp = u.MaxHp; k.Damage = u.Damage; }
            }
            side.Lanes = new SeenLane[s.Map.Lanes.Length];
            for (int i = 0; i < side.Lanes.Length; i++) side.Lanes[i] = new SeenLane();
            var camps = s.Lane.Camps;
            side.Camps = new SeenCamp[camps.Length];
            for (int i = 0; i < camps.Length; i++) side.Camps[i] = new SeenCamp { Up = camps[i].Up, BackAt = s.Tick + camps[i].RespawnTicks };
            side.PointLeft = (int[])s.Land.PointLeft.Clone();
        }

        /// <summary>A fallen hall or lane tower is told to everybody, and where they stand is on everybody's map.</summary>
        internal static bool Told(GameDefs d, int def) { return d.buildings[def].laneTier > 0; }

        internal static Building Copy(Building from, Building to)
        {
            to.Id = from.Id; to.Owner = from.Owner; to.Def = from.Def; to.Origin = from.Origin; to.Hp = from.Hp;
            to.BuildProgress = from.BuildProgress; to.Complete = from.Complete; to.Powered = from.Powered; to.Lane = from.Lane;
            return to;
        }

        /// <summary>Which of BlindState.Sides this seat is on, or -1.</summary>
        public static int SideIndex(MatchState s, int player)
        {
            var of = s.Blind.SideOf;
            return (uint)player < (uint)of.Length ? of[player] : -1;
        }

        // ---------------- The look round, inside the tick ----------------

        /// <summary>At the end of a tick: every side looks round, remembers and guesses.</summary>
        public static void Step(MatchState s, GameDefs d)
        {
            if (!s.Blind.On) return;
            if (s.Tick % d.blind.lookTicks == 0) Look(s, d);
            foreach (var side in s.Blind.Sides) Settle(s, d, side);
        }

        /// <summary>
        /// Moves the side's own building-grid version on when what it knows of the grid changed: a building of its own, one
        /// of the enemy's it knows, its town's size or the ground. Called inside the tick (at its end and before the heroes
        /// decide), so a bot that reads between ticks finds it settled and every machine counts alike.
        /// </summary>
        internal static void Settle(MatchState s, GameDefs d, BlindSide side)
        {
            // The few numbers first, every time: a sum left standing when one of them moved would come out otherwise after a load.
            var h = Match.Fnv.Start();
            for (int p = 0; p < s.Players.Length; p++) { h.Add(SeatSystem.IsOut(s, p)); h.Add(TownTech.HallTier(s, p)); }
            h.Add(s.Land.Version);
            h.Add(s.Groves.Regrown.Count);
            var sites = s.Lane.Events.Sites;
            for (int i = 0; i < sites.Length; i++) h.Add(sites[i].Phase == MapEventPhase.Active);
            if (side.FromVersion == s.Occupancy.Version && side.FromKnown == side.KnownChanges && side.FromRest == h.Value) return;
            side.FromVersion = s.Occupancy.Version; side.FromKnown = side.KnownChanges; side.FromRest = h.Value;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (!Sides.Hostile(s, b.Owner, side.Seat)) { h.Add(b.Id); h.Add(b.Origin.X); h.Add(b.Origin.Y); }
            }
            foreach (var b in side.Buildings) { h.Add(b.Id); h.Add(b.Origin.X); h.Add(b.Origin.Y); }
            int sum = (int)(h.Value ^ (h.Value >> 32));
            if (sum == side.GridSum) return;
            side.GridSum = sum;
            side.GridVersion++;
        }

        static void Look(MatchState s, GameDefs d)
        {
            var b = s.Blind;
            if (b.Eyes == null || !b.Eyes.Fits(s, d)) b.Eyes = new BlindEyes(s, d);
            var middles = Middles(s);
            for (int k = 0; k < b.Sides.Length; k++)
            {
                var side = b.Sides[k];
                b.Eyes.Open(s, side.Seat);
                LookAtUnits(s, side, b.Eyes);
                LookAtBuildings(s, d, side, b.Eyes);
                LookAtHeroes(s, d, side, b.Eyes);
                for (int l = 0; l < side.Lanes.Length; l++) if (b.Eyes.Sees(middles[l])) side.Lanes[l].Tick = s.Tick;
                LookAtLand(s, d, side, b.Eyes);
                if (s.Tick % d.blind.guessEveryTicks < d.blind.lookTicks) side.Thinks = side.Rng.Next(100) < d.blind.levels[side.Level].guessPercent;
                if (b.InSight != null && b.InSight[k] != null) Fill(b.InSight[k], side.Units);
            }
        }

        static void LookAtUnits(MatchState s, BlindSide side, BlindEyes eyes)
        {
            side.Units.Clear();
            for (int l = 0; l < side.Lanes.Length; l++) eyes.Count[l] = 0;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (u.Hp <= 0 || !Sides.Hostile(s, u.Owner, side.Seat) || !eyes.Sees(u.Pos)) continue;
                side.Units.Add(u.Id);
                if (!u.IsHero && u.Owner != Camps.Neutral && u.Lane >= 0 && u.Lane < side.Lanes.Length) eyes.Count[u.Lane]++;
            }
            for (int l = 0; l < side.Lanes.Length; l++)
                if (eyes.Count[l] > 0) { side.Lanes[l].Soldiers = eyes.Count[l]; side.Lanes[l].SoldiersTick = s.Tick; }
        }

        static void LookAtBuildings(MatchState s, GameDefs d, BlindSide side, BlindEyes eyes)
        {
            // Both lists run by rising id (a building keeps its place in the match's list for as long as it stands).
            var known = side.Buildings;
            var next = eyes.Next;
            next.Clear();
            int k = 0;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (!Sides.Hostile(s, b.Owner, side.Seat)) continue;
                while (k < known.Count && known[k].Id < b.Id) KeepGone(s, d, known[k++], eyes);
                bool had = k < known.Count && known[k].Id == b.Id;
                var mine = had ? known[k++] : null;
                if (eyes.SeesAny(d, b)) next.Add(Copy(b, mine ?? new Building()));
                else if (mine != null)
                {
                    if (b.Hp <= 0 && Told(d, b.Def)) mine.Hp = 0; // a fallen hall stays in the list
                    next.Add(mine);
                }
            }
            while (k < known.Count) KeepGone(s, d, known[k++], eyes);
            bool same = next.Count == known.Count;
            for (int i = 0; i < next.Count && same; i++) same = next[i] == known[i];
            if (same) { next.Clear(); return; }
            side.KnownChanges++;
            known.Clear();
            known.AddRange(next);
            next.Clear();
        }

        /// <summary>
        /// A building order was refused: the player at the screen would see the ghost red, so the side learns what stands (or
        /// is claimed, or used up) round there unseen. Without this a bot would order the same spot for ever.
        /// </summary>
        internal static void Refused(MatchState s, GameDefs d, int player, int def, TilePos at)
        {
            int k = SideIndex(s, player);
            if (!s.Blind.On || k < 0 || def < 0 || def >= d.buildings.Count) return;
            var side = s.Blind.Sides[k];
            int reach = 2 + (d.gather != null ? d.gather.claimRadius : 0);
            int x0 = at.X - reach, y0 = at.Y - reach, x1 = at.X + d.buildings[def].width + reach, y1 = at.Y + d.buildings[def].height + reach;
            foreach (var b in s.Buildings)
            {
                if (!Sides.Hostile(s, b.Owner, player) || Knows(s, player, b)) continue;
                var bd = d.buildings[b.Def];
                if (b.Origin.X >= x1 || b.Origin.Y >= y1 || b.Origin.X + bd.width <= x0 || b.Origin.Y + bd.height <= y0) continue;
                int i = 0;
                while (i < side.Buildings.Count && side.Buildings[i].Id < b.Id) i++;
                side.Buildings.Insert(i, Copy(b, new Building()));
                side.KnownChanges++;
            }
            var points = s.Map.ResourcePoints;
            for (int i = 0; i < side.PointLeft.Length && i < s.Land.PointLeft.Length; i++)
                if (points[i].Pos.X >= x0 && points[i].Pos.Y >= y0 && points[i].Pos.X < x1 && points[i].Pos.Y < y1) side.PointLeft[i] = s.Land.PointLeft[i];
        }

        // A building that is there no more: forgotten once its place is in sight or its fall was told.
        static void KeepGone(MatchState s, GameDefs d, Building gone, BlindEyes eyes)
        {
            if (!Told(d, gone.Def) && !eyes.SeesAny(d, gone)) eyes.Next.Add(gone);
        }

        static void LookAtHeroes(MatchState s, GameDefs d, BlindSide side, BlindEyes eyes)
        {
            var r = d.blind;
            var level = r.levels[side.Level];
            for (int i = 0; i < s.Heroes.Length; i++)
            {
                var h = s.Heroes[i];
                if (!Sides.Hostile(s, h.Owner, side.Seat)) continue;
                var k = side.Heroes[i];
                var u = HeroSystem.HeroUnit(s, h);
                if (u == null) { k.Where = HeroWhere.Dead; k.Tick = s.Tick; continue; }
                if (eyes.Sees(u.Pos))
                {
                    k.Where = HeroWhere.Seen; k.Tick = s.Tick; k.Pos = u.Pos; k.UnitId = u.Id;
                    k.Hp = u.Hp; k.MaxHp = u.MaxHp; k.Damage = u.Damage; k.Lane = h.Lane;
                    if (k.Items.Count != h.Items.Count || !Same(k.Items, h.Items)) { k.Items.Clear(); k.Items.AddRange(h.Items); }
                    continue;
                }
                switch (k.Where)
                {
                    case HeroWhere.Dead: // the scoreboard says it is back: at its hall, whole
                        AtHome(s, d, h, k);
                        k.UnitId = u.Id; k.Tick = s.Tick;
                        break;
                    case HeroWhere.Seen: // just lost
                        if ((long)k.Hp * 100 < (long)r.homeHpPercent * k.MaxHp && side.Rng.Next(100) < level.readsRetreatPercent) { AtHome(s, d, h, k); break; }
                        k.Where = HeroWhere.Near;
                        int off = level.errorTiles * Geo.Tile;
                        if (off > 0) k.Pos = OnMap(s, new Vec2i(k.Pos.X + side.Rng.Next(2 * off + 1) - off, k.Pos.Y + side.Rng.Next(2 * off + 1) - off));
                        break;
                    case HeroWhere.Near:
                        if (s.Tick - k.Tick > level.heroTicks || eyes.Sees(k.Pos)) k.Where = HeroWhere.Missing; // faded, or plainly not there
                        break;
                    case HeroWhere.Home:
                        if (s.Tick - k.Tick > r.homeTicks) k.Where = HeroWhere.Missing;
                        break;
                }
            }
        }

        static void AtHome(MatchState s, GameDefs d, HeroState h, SeenHero k)
        {
            k.Where = HeroWhere.Home;
            k.Pos = Defence.HallCentre(s, d, h.Owner);
            k.Hp = k.MaxHp;
        }

        static Vec2i OnMap(MatchState s, Vec2i p)
        {
            return new Vec2i(Math.Max(0, Math.Min(p.X, s.Map.Width * Geo.Tile - 1)), Math.Max(0, Math.Min(p.Y, s.Map.Height * Geo.Tile - 1)));
        }

        static bool Same(List<int> a, List<int> b)
        {
            for (int i = 0; i < a.Count; i++) if (a[i] != b[i]) return false;
            return true;
        }

        static void LookAtLand(MatchState s, GameDefs d, BlindSide side, BlindEyes eyes)
        {
            var camps = s.Lane.Camps;
            for (int i = 0; i < side.Camps.Length && i < camps.Length; i++)
            {
                var k = side.Camps[i];
                // The boss shows on everybody's map.
                if (Camps.IsBoss(s, d, i) || eyes.Sees(Geo.TileCenter(camps[i].Pos)))
                {
                    if (!camps[i].Up && k.Up) k.BackAt = s.Tick + Math.Max(1, d.lane.campKinds[camps[i].Kind].respawnTicks);
                    k.Up = camps[i].Up;
                }
                else if (!k.Up && s.Tick >= k.BackAt) k.Up = true; // it should be back by now
            }
            var points = s.Map.ResourcePoints;
            var left = s.Land.PointLeft;
            for (int i = 0; i < side.PointLeft.Length && i < left.Length; i++)
                if (side.PointLeft[i] != left[i] && eyes.Sees(Geo.TileCenter(points[i].Pos))) side.PointLeft[i] = left[i];
            side.Wagons = 0;
            for (int p = 0; p < s.Shop.Players.Length; p++)
            {
                var cart = s.Shop.Players[p].Wagon.Cart;
                if (cart != null && Sides.Hostile(s, p, side.Seat) && eyes.Sees(cart.Pos)) side.Wagons |= 1 << p;
            }
        }

        /// <summary>The middle of each lane: what a scout goes to look at.</summary>
        internal static Vec2i[] Middles(MatchState s)
        {
            var b = s.Blind;
            if (b.Middles != null) return b.Middles;
            var lanes = s.Map.Lanes;
            var all = new Vec2i[lanes.Length];
            for (int l = 0; l < lanes.Length; l++)
            {
                var w = lanes[l].Waypoints;
                long total = 0;
                for (int i = 1; i < w.Length; i++) total += HeroRoute.Isqrt(Geo.DistSq(Geo.TileCenter(w[i - 1]), Geo.TileCenter(w[i])));
                long go = total / 2;
                all[l] = w.Length > 0 ? Geo.TileCenter(w[w.Length / 2]) : default(Vec2i);
                for (int i = 1; i < w.Length; i++)
                {
                    Vec2i a = Geo.TileCenter(w[i - 1]), c = Geo.TileCenter(w[i]);
                    long len = HeroRoute.Isqrt(Geo.DistSq(a, c));
                    if (len > 0 && go <= len) { all[l] = new Vec2i((int)(a.X + (c.X - a.X) * go / len), (int)(a.Y + (c.Y - a.Y) * go / len)); break; }
                    go -= len;
                }
            }
            return b.Middles = all;
        }

        // ---------------- What the deciding code is given ----------------

        /// <summary>
        /// The match as this seat's side knows it, for code that decides: the state itself in a match without fog. Reading
        /// it changes nothing that is saved or summed, so a bot may ask outside the tick.
        /// </summary>
        public static MatchState For(MatchState s, GameDefs d, int player)
        {
            if (!s.Blind.On) return s;
            int k = SideIndex(s, player);
            if (k < 0) return s;
            var b = s.Blind;
            if (b.Views == null) b.Views = new BlindView[b.Sides.Length];
            var v = b.Views[k] ?? (b.Views[k] = new BlindView(s, d, b.Sides[k]));
            return v.Read(s, d);
        }

        /// <summary>Works out a view's lane needs, which the heroes of its side decide by (the tick does this for each side before they do).</summary>
        public static void MeasureLanes(MatchState view, GameDefs d) { LanePressure.Measure(view, d); }

        /// <summary>The view For made last in this tick's hero decisions; only for the systems that run after them.</summary>
        internal static MatchState Last(MatchState s, GameDefs d, int player)
        {
            if (!s.Blind.On) return s;
            int k = SideIndex(s, player);
            var v = k >= 0 && s.Blind.Views != null ? s.Blind.Views[k] : null;
            return v != null ? v.State : For(s, d, player);
        }

        /// <summary>Ids of the enemy and wild units this seat's side had in sight at the last look; null without fog.</summary>
        public static HashSet<int> InSight(MatchState s, int player)
        {
            var b = s.Blind;
            if (!b.On) return null;
            int k = SideIndex(s, player);
            if (k < 0) return null;
            if (b.InSight == null) b.InSight = new HashSet<int>[b.Sides.Length];
            if (b.InSight[k] == null) Fill(b.InSight[k] = new HashSet<int>(), b.Sides[k].Units);
            return b.InSight[k];
        }

        static void Fill(HashSet<int> set, List<int> ids)
        {
            set.Clear();
            for (int i = 0; i < ids.Count; i++) set.Add(ids[i]);
        }

        /// <summary>Whether the seat's side knows of this building (its own, or an enemy's it has seen).</summary>
        internal static bool Knows(MatchState s, int player, Building b)
        {
            if (!s.Blind.On || !Sides.Hostile(s, b.Owner, player)) return true;
            int k = SideIndex(s, player);
            if (k < 0) return true;
            var known = s.Blind.Sides[k].Buildings;
            int lo = 0, hi = known.Count - 1;
            while (lo <= hi)
            {
                int mid = (lo + hi) >> 1;
                if (known[mid].Id == b.Id) return true;
                if (known[mid].Id < b.Id) lo = mid + 1; else hi = mid - 1;
            }
            return false;
        }

        // ---------------- Checksum ----------------

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            var b = s.Blind;
            if (!b.On) return;
            h.Add(20261221);
            foreach (var side in b.Sides)
            {
                h.Add(side.Seat); h.Add(side.Level); h.Add((int)side.Rng.State); h.Add(side.Wagons); h.Add(side.Thinks); h.Add(side.GridVersion); h.Add(side.GridSum);
                h.Add(side.Units.Count); foreach (int id in side.Units) h.Add(id);
                h.Add(side.Buildings.Count);
                foreach (var o in side.Buildings) { h.Add(o.Id); h.Add(o.Def); h.Add(o.Origin.X); h.Add(o.Origin.Y); h.Add(o.Hp); h.Add(o.Complete); h.Add(o.Powered); }
                foreach (var k in side.Heroes)
                {
                    h.Add((int)k.Where); h.Add(k.Tick); h.Add(k.Pos.X); h.Add(k.Pos.Y); h.Add(k.UnitId); h.Add(k.Hp); h.Add(k.MaxHp); h.Add(k.Damage); h.Add(k.Lane);
                    h.Add(k.Items.Count); foreach (int it in k.Items) h.Add(it);
                }
                foreach (var l in side.Lanes) { h.Add(l.Tick); h.Add(l.Soldiers); h.Add(l.SoldiersTick); }
                foreach (var c in side.Camps) { h.Add(c.Up); h.Add(c.BackAt); }
                foreach (int p in side.PointLeft) h.Add(p);
            }
        }
    }
}
