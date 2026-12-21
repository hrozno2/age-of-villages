using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// The match as one side knows it, in the shape of a <see cref="MatchState"/>, so that the bots and the heroes' own
    /// brain read it with the same code they read the match with. The side's own things in it ARE the match's (a hero's
    /// orders written here reach the match); the enemy's are copies holding only what was seen or told; everything else of
    /// the enemy's is blank, as a new match has it. Made again from the state and the side's memory each time it is asked
    /// for: nothing of it is saved or summed. BlindBotTests holds every field to "the match's own" or "withheld", so a new
    /// field in the state has to be decided on here.
    /// </summary>
    internal sealed class BlindView
    {
        public readonly MatchState State;
        readonly BlindSide side;
        readonly bool[] mine; // per seat
        readonly int teamSize;
        readonly HeroState[] foes;
        readonly Unit[] ghosts;
        readonly Camp[] camps;
        readonly HashSet<int> ownIds = new HashSet<int>();
        int grid = int.MinValue;

        // The enemy's blank entries, made once from the shape of the real ones.
        readonly Blanks<PlayerState> players = new Blanks<PlayerState>();
        readonly Blanks<Builder> builders = new Blanks<Builder>();
        readonly Blanks<TeamHero> teamHeroes = new Blanks<TeamHero>();
        readonly Blanks<CompSide> comps = new Blanks<CompSide>();
        readonly Blanks<TechPlayer> tech = new Blanks<TechPlayer>();
        readonly Blanks<SupportHero> supportHeroes = new Blanks<SupportHero>();
        readonly Blanks<SupportSide> supportSides = new Blanks<SupportSide>();
        readonly Blanks<ShopPlayer> shops = new Blanks<ShopPlayer>();
        readonly Blanks<MoraleHero> moods = new Blanks<MoraleHero>();
        readonly Blanks<FortSide> forts = new Blanks<FortSide>();
        readonly Blanks<PlanSide> planSides = new Blanks<PlanSide>();
        readonly Blanks<PlanHeroState> planHeroes = new Blanks<PlanHeroState>();
        readonly Blanks<EconSide> econSides = new Blanks<EconSide>();
        readonly Blanks<EconHero> econHeroes = new Blanks<EconHero>();
        readonly Blanks<PaceSide> paceSides = new Blanks<PaceSide>();
        readonly Blanks<PaceHero> paceHeroes = new Blanks<PaceHero>();
        readonly Blanks<WellHero> wellHeroes = new Blanks<WellHero>();
        readonly Blanks<SideStats> stats = new Blanks<SideStats>();

        /// <summary>One blank entry per enemy place of a list with an entry per seat or per hero.</summary>
        sealed class Blanks<T> where T : class
        {
            T[] blank = new T[0], shown = new T[0];

            /// <summary>The list with the side's own entries as they are and blanks for the enemy's.</summary>
            public T[] Of(T[] real, bool[] mine, int perSeat)
            {
                if (real == null) return null;
                if (shown.Length != real.Length) { shown = new T[real.Length]; blank = new T[real.Length]; }
                for (int i = 0; i < real.Length; i++)
                    shown[i] = i / perSeat < mine.Length && mine[i / perSeat] ? real[i] : blank[i] ?? (blank[i] = Blank(real[i]));
                return shown;
            }

            public T At(int i) { return blank[i]; }

            // A new T whose lists have the real one's lengths and nothing in them.
            static T Blank(T real)
            {
                if (real == null) return null;
                var made = Activator.CreateInstance<T>();
                foreach (var f in typeof(T).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                {
                    if (!f.FieldType.IsArray || f.IsInitOnly || f.IsDefined(typeof(NotSavedAttribute), false)) continue;
                    var from = f.GetValue(real) as Array;
                    if (from != null) f.SetValue(made, Array.CreateInstance(f.FieldType.GetElementType(), from.Length));
                }
                return made;
            }
        }

        public BlindView(MatchState real, GameDefs d, BlindSide side)
        {
            this.side = side;
            teamSize = Math.Max(1, real.TeamSize);
            mine = new bool[real.Players.Length];
            for (int p = 0; p < mine.Length; p++) mine[p] = !Sides.Hostile(real, p, side.Seat);
            foes = new HeroState[real.Heroes.Length];
            ghosts = new Unit[real.Heroes.Length];
            camps = new Camp[real.Lane.Camps.Length];
            for (int i = 0; i < camps.Length; i++) camps[i] = new Camp();
            State = new MatchState
            {
                Known = side,
                Units = new List<Unit>(), Buildings = new List<Building>(), Heroes = new HeroState[real.Heroes.Length],
                Occupancy = new Occupancy(real.Map.Width, real.Map.Height),
                Lane = new LaneState(), Team = new TeamState(), Tech = new TechState(), Support = new SupportState(), Shop = new ShopState(), Morale = new MoraleState(),
                Map = real.Map,
            };
            State.Peoples.Ruckus = new RuckusState();
        }

        /// <summary>The view as things stand now.</summary>
        public MatchState Read(MatchState s, GameDefs d)
        {
            var v = State;
            // Told to everybody, or the ground itself.
            v.Tick = s.Tick; v.Winner = s.Winner; v.TeamSize = s.TeamSize; v.Map = s.Map; v.Points = s.Points; v.Seats = s.Seats; v.Weather = s.Weather;
            v.Storm = s.Storm; v.Faction = s.Faction; v.Races = s.Races; v.Boost = s.Boost; v.Mission = s.Mission; v.Training = s.Training; v.WeatherDefs = s.WeatherDefs;
            // Scratch the systems fill for themselves before every use.
            v.Economy = s.Economy; v.Running = s.Running;
            v.Rng = side.Rng;
            v.NextEntityId = 0;

            v.Players = players.Of(s.Players, mine, 1);
            v.Builders = builders.Of(s.Builders, mine, 1);
            for (int p = 0; p < mine.Length; p++)
            {
                if (mine[p]) continue;
                var b = v.Builders[p];
                if (b.Queue == null) b.Queue = new List<BuildOrder>();
                b.Owner = p;
                b.Pos = Defence.HallCentre(s, d, p);
                v.Players[p].Resigned = s.Players[p].Resigned;
                v.Players[p].TargetId = s.Points.Length;
                var slots = v.Players[p].BoardSlots;
                for (int i = 0; i < slots.Length; i++) slots[i] = -1;
            }
            ReadUnits(s, d);
            ReadBuildings(s, d);
            ReadParts(s, d);
            return v;
        }

        // The side's own people and what it had in sight at the last look, in the match's order, then the heroes it
        // believes to be about without seeing them.
        void ReadUnits(MatchState s, GameDefs d)
        {
            var units = State.Units;
            units.Clear();
            var seen = Blind.InSight(s, side.Seat);
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (Mine(u.Owner) || seen.Contains(u.Id)) units.Add(u);
            }
            for (int i = 0; i < s.Heroes.Length; i++)
            {
                var h = s.Heroes[i];
                if (mine[h.Owner]) { State.Heroes[i] = h; continue; }
                var know = side.Heroes[i];
                var f = foes[i] ?? (foes[i] = new HeroState { Owner = h.Owner, Index = i, Slot = h.Slot, Goal = Targets.EnemyTown(s) });
                f.Def = h.Def; f.Level = h.Level; f.RespawnTicks = h.RespawnTicks; f.Guard = h.Guard;
                f.Lane = know.Lane;
                f.Items = know.Items;
                f.UnitId = 0;
                f.Mode = HeroMode.Lane;
                if (h.UnitId == 0 || know.Where == HeroWhere.Dead && h.Mode == HeroMode.Dead) f.Mode = HeroMode.Dead;
                else if (know.Where == HeroWhere.Seen) { f.UnitId = know.UnitId; f.Mode = h.Mode; }
                else if (know.Where == HeroWhere.Near)
                {
                    f.UnitId = know.UnitId;
                    var g = ghosts[i] ?? (ghosts[i] = new Unit { Def = -1, Slot = -1, IsHero = true, HeroIndex = i, Owner = h.Owner, CooldownTicks = 1 });
                    g.Id = know.UnitId; g.Pos = know.Pos; g.Hp = know.Hp; g.MaxHp = know.MaxHp; g.Damage = know.Damage; g.Lane = know.Lane;
                    units.Add(g);
                }
                State.Heroes[i] = f;
            }
        }

        void ReadBuildings(MatchState s, GameDefs d)
        {
            var list = State.Buildings;
            list.Clear();
            ownIds.Clear();
            var known = side.Buildings;
            int k = 0;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (!mine[b.Owner]) continue;
                while (k < known.Count && known[k].Id < b.Id) list.Add(known[k++]);
                list.Add(b);
                ownIds.Add(b.Id);
            }
            while (k < known.Count) list.Add(known[k++]);

            State.Land = LandOf(s);
            Blind.Settle(s, d, side);
            var grid = State.Occupancy;
            if (this.grid != side.GridSum)
            {
                this.grid = side.GridSum;
                Array.Clear(grid.Ids, 0, grid.Ids.Length);
                for (int i = 0; i < known.Count; i++) grid.Set(known[i], d.buildings[known[i].Def]);
                for (int i = 0; i < list.Count; i++) if (mine[list[i].Owner]) grid.Set(list[i], d.buildings[list[i].Def]);
            }
            grid.Version = side.GridVersion;
            if (State.WallGrid == null && s.WallGrid != null) Walls.Init(State, d);
        }

        readonly LandState land = new LandState();

        LandState LandOf(MatchState s)
        {
            var from = s.Land;
            land.On = from.On; land.PointLeft = side.PointLeft; land.PointFull = from.PointFull; land.TreeWood = from.TreeWood;
            land.Cut = from.Cut; land.Taken = from.Taken; land.Fallen = from.Fallen; land.ClearTimer = from.ClearTimer; land.Hash = from.Hash;
            land.Felled = from.Felled; land.Version = from.Version; land.Record = from.Record; land.Full = from.Full;
            land.Home = Own(from.Home, land.Home); land.Away = Own(from.Away, land.Away);
            return land;
        }

        // A list with the same number of entries per seat: the side's own, 0 for the enemy's.
        int[] Own(int[] from, int[] into)
        {
            if (from == null) return null;
            if (into == null || into.Length != from.Length || ReferenceEquals(into, from)) into = new int[from.Length];
            int per = Math.Max(1, from.Length / mine.Length);
            for (int i = 0; i < from.Length; i++) into[i] = i / per < mine.Length && mine[i / per] ? from[i] : 0;
            return into;
        }

        bool[] Own(bool[] from, bool[] into)
        {
            if (into == null || into.Length != from.Length || ReferenceEquals(into, from)) into = new bool[from.Length];
            int per = Math.Max(1, from.Length / mine.Length);
            for (int i = 0; i < from.Length; i++) into[i] = i / per < mine.Length && mine[i / per] && from[i];
            return into;
        }

        void OwnIds(List<int> from, List<int> into)
        {
            into.Clear();
            for (int i = 0; i < from.Count; i++) if (ownIds.Contains(from[i])) into.Add(from[i]);
        }

        // Two lists side by side, the first of building ids.
        void OwnIds(List<int> from, List<int> with, List<int> into, List<int> intoWith)
        {
            into.Clear(); intoWith.Clear();
            for (int i = 0; i < from.Count && i < with.Count; i++) if (ownIds.Contains(from[i])) { into.Add(from[i]); intoWith.Add(with[i]); }
        }

        bool Mine(int owner) { return (uint)owner < (uint)mine.Length && mine[owner]; }

        // Each system's part of the state, field by field.
        void ReadParts(MatchState s, GameDefs d)
        {
            var v = State;

            var lane = v.Lane;
            lane.Sundown = s.Lane.Sundown; lane.BuffTicks = s.Lane.BuffTicks; lane.CampsCleared = Own(s.Lane.CampsCleared, lane.CampsCleared);
            lane.BossKills = s.Lane.BossKills; lane.Train = s.Lane.Train; lane.Events = s.Lane.Events;
            lane.Camps = camps;
            for (int i = 0; i < camps.Length; i++)
            {
                var c = s.Lane.Camps[i];
                camps[i].Kind = c.Kind; camps[i].Pos = c.Pos; camps[i].FirstId = side.Camps[i].Up && c.Up ? c.FirstId : 0;
                camps[i].Up = side.Camps[i].Up; camps[i].RespawnTicks = side.Camps[i].Up ? 0 : Math.Max(0, side.Camps[i].BackAt - s.Tick);
            }

            var team = v.Team;
            team.Heroes = teamHeroes.Of(s.Team.Heroes, mine, teamSize);
            team.Comp.Sides = comps.Of(s.Team.Comp.Sides, mine, 1);
            team.Comp.PinImmune = s.Team.Comp.PinImmune;
            for (int i = 0; i < s.Team.Heroes.Length; i++)
            {
                if (Mine(i / teamSize)) continue;
                TeamHero to = team.Heroes[i], from = s.Team.Heroes[i];
                to.Kills = from.Kills; to.Assists = from.Assists; to.Deaths = from.Deaths; to.Roams = from.Roams; // the scoreboard and the cards
            }
            for (int p = 0; p < team.Comp.Sides.Length; p++) if (!Mine(p) && team.Comp.Sides[p] != null) team.Comp.Sides[p].Comp = s.Team.Comp.Sides[p].Comp;

            v.Tech.Players = tech.Of(s.Tech.Players, mine, 1);
            v.Tech.Buildings.Clear();
            for (int i = 0; i < s.Tech.Buildings.Count; i++) if (ownIds.Contains(s.Tech.Buildings[i].BuildingId)) v.Tech.Buildings.Add(s.Tech.Buildings[i]);
            for (int p = 0; p < mine.Length; p++)
            {
                if (mine[p]) continue;
                v.Tech.Players[p].HallTier = s.Tech.Players[p].HallTier; // how far its ground reaches is drawn on everybody's map
                for (int i = 0; i < v.Tech.Players[p].Stars.Length; i++) v.Tech.Players[p].Stars[i] = 1;
            }

            var g = v.Gather;
            g.NextHaulerId = s.Gather.NextHaulerId;
            g.Haulers.Clear();
            for (int i = 0; i < s.Gather.Haulers.Count; i++) if (Mine(s.Gather.Haulers[i].Owner)) g.Haulers.Add(s.Gather.Haulers[i]);
            g.Delivered = Own(s.Gather.Delivered, g.Delivered); g.Loads = Own(s.Gather.Loads, g.Loads); g.Drops = Own(s.Gather.Drops, g.Drops);

            var sup = v.Support;
            sup.Heroes = supportHeroes.Of(s.Support.Heroes, mine, teamSize); sup.Sides = supportSides.Of(s.Support.Sides, mine, 1);
            sup.OpenCalls = s.Support.OpenCalls; sup.Level = s.Support.Level; sup.DepthPct = s.Support.DepthPct;

            var shop = v.Shop;
            shop.Players = shops.Of(s.Shop.Players, mine, 1);
            shop.Placed = s.Shop.Placed; shop.Buffs = s.Shop.Buffs;
            for (int p = 0; p < shop.Players.Length; p++)
            {
                if (Mine(p)) continue;
                var sp = shop.Players[p];
                for (int i = 0; i < sp.Path.Length; i++) sp.Path[i] = -1;
                sp.Wagon.Cart = (side.Wagons & (1 << p)) != 0 ? s.Shop.Players[p].Wagon.Cart : null;
            }

            var mood = v.Morale;
            mood.Heroes = moods.Of(s.Morale.Heroes, mine, teamSize);
            mood.Towers = Own(s.Morale.Towers, mood.Towers); mood.Bosses = s.Morale.Bosses;
            mood.SideChat = s.Morale.SideChat; mood.CheerCooldown = s.Morale.CheerCooldown; mood.LaneCall = s.Morale.LaneCall; mood.ShopCursor = s.Morale.ShopCursor;

            v.Fort.Sides = forts.Of(s.Fort.Sides, mine, 1);
            OwnIds(s.Fort.Fortified, v.Fort.Fortified);
            OwnIds(s.Fort.AlertIds, s.Fort.AlertNext, v.Fort.AlertIds, v.Fort.AlertNext);

            var plan = v.Plan;
            plan.Sides = planSides.Of(s.Plan.Sides, mine, 1); plan.Heroes = planHeroes.Of(s.Plan.Heroes, mine, teamSize);
            plan.LikeDefs = s.Plan.LikeDefs; plan.SetDefs = s.Plan.SetDefs; plan.PairA = s.Plan.PairA; plan.PairB = s.Plan.PairB;

            v.Econ.Sides = econSides.Of(s.Econ.Sides, mine, 1); v.Econ.Heroes = econHeroes.Of(s.Econ.Heroes, mine, teamSize);
            v.Econ.PointBank = s.Econ.PointBank;
            OwnIds(s.Econ.RepairIds, s.Econ.RepairReady, v.Econ.RepairIds, v.Econ.RepairReady);

            v.Stats.Sides = stats.Of(s.Stats.Sides, mine, 1);

            ReadObjective(s.Objective, v.Objective);

            var ruck = v.Peoples.Ruckus;
            var rf = s.Peoples.Ruckus;
            v.Peoples.Kind = s.Peoples.Kind; v.Peoples.Named = s.Peoples.Named;
            ruck.Meter = Own(rf.Meter, ruck.Meter); ruck.Roar = Own(rf.Roar, ruck.Roar); ruck.BuildCarry = Own(rf.BuildCarry, ruck.BuildCarry);
            ruck.Roars = Own(rf.Roars, ruck.Roars); ruck.Slings = Own(rf.Slings, ruck.Slings); ruck.SlingCooldown = Own(rf.SlingCooldown, ruck.SlingCooldown);
            OwnIds(rf.PostIds, rf.PostEnds, ruck.PostIds, ruck.PostEnds);
            var road = v.Peoples.Supply;
            var sf = s.Peoples.Supply;
            road.Depots = sf.Depots; road.Freights = sf.Freights; // the freight whistles before it comes
            road.FreightCooldown = Own(sf.FreightCooldown, road.FreightCooldown); road.FreightsCalled = Own(sf.FreightsCalled, road.FreightsCalled);
            OwnIds(sf.CutIds, sf.CutUntil, road.CutIds, road.CutUntil);

            var fr = v.Frontier;
            fr.Freight = s.Frontier.Freight; fr.Wheel = s.Frontier.Wheel; fr.Storm = s.Frontier.Storm; // the timetable, the Wheel and the fires show on every screen
            fr.Wells.Live = s.Frontier.Wells.Live; fr.Wells.Heroes = wellHeroes.Of(s.Frontier.Wells.Heroes, mine, teamSize);

            var pace = v.Pace;
            pace.On = s.Pace.On;
            pace.Sides = paceSides.Of(s.Pace.Sides, mine, 1); pace.Heroes = paceHeroes.Of(s.Pace.Heroes, mine, teamSize);
            for (int p = 0; p < pace.Sides.Length; p++)
                if (!Mine(p)) { pace.Sides[p].TrainId = s.Pace.Sides[p].TrainId; pace.Sides[p].Posse = s.Pace.Sides[p].Posse; } // what a unit in sight is

            var gr = v.Groves;
            var gf = s.Groves;
            gr.Plays = gf.Plays; gr.Regrown = gf.Regrown; gr.Applied = gf.Applied; gr.TerrainVersion = gf.TerrainVersion; gr.Thicket = gf.Thicket;
            gr.RegrowCooldown = Own(gf.RegrowCooldown, gr.RegrowCooldown); gr.WoodRemainder = Own(gf.WoodRemainder, gr.WoodRemainder); gr.FoodRemainder = Own(gf.FoodRemainder, gr.FoodRemainder);
            gr.WoodPaid = Own(gf.WoodPaid, gr.WoodPaid); gr.FoodPaid = Own(gf.FoodPaid, gr.FoodPaid);
            gr.Moves.Clear();
            foreach (var m in gf.Moves) if (Mine(m.Owner)) gr.Moves.Add(m);

            var ga = v.Galleries;
            var af = s.Galleries;
            ga.Plays = af.Plays;
            ga.SinkholeCooldown = Own(af.SinkholeCooldown, ga.SinkholeCooldown); ga.WinterCooldown = Own(af.WinterCooldown, ga.WinterCooldown);
            ga.WinterTicks = af.WinterTicks; ga.Trips = Own(af.Trips, ga.Trips);
            ga.StandX = Own(af.StandX, ga.StandX); ga.StandY = Own(af.StandY, ga.StandY); ga.Stood = Own(af.Stood, ga.Stood);
            ga.Surveys.Clear();
            foreach (var y in af.Surveys) if (Mine(y.Owner)) ga.Surveys.Add(y);
            OwnIds(af.Digs, ga.Digs);
            ga.TripsNow.Clear();
            foreach (var t in af.TripsNow) if (Mine(t.Owner)) ga.TripsNow.Add(t);
            ga.Craters.Clear();
            foreach (var c in af.Craters) if (Mine(c.Owner)) ga.Craters.Add(c);
            if (ga.Craters.Count > 0) ga.CraterCount = -1; // the count alone would not tell a new one from an old one

            var la = v.Lattice;
            var lf = s.Lattice;
            la.Plays = lf.Plays; la.Echoes = lf.Echoes; la.Shields = lf.Shields; la.Beams = lf.Beams; la.Turned = lf.Turned;
            la.RecallCooldown = Own(lf.RecallCooldown, la.RecallCooldown); la.SweepCooldown = Own(lf.SweepCooldown, la.SweepCooldown); la.GoldPaid = Own(lf.GoldPaid, la.GoldPaid);
            OwnIds(lf.Raising, la.Raising);
            la.Fallen.Clear();
            foreach (var f in lf.Fallen) if (Mine(f.Owner)) la.Fallen.Add(f);

            var ha = v.Hand;
            var hf = s.Hand;
            ha.On = hf.On; ha.Cooldown = Own(hf.Cooldown, ha.Cooldown); ha.Uses = Own(hf.Uses, ha.Uses); ha.BugleTicks = Own(hf.BugleTicks, ha.BugleTicks);
            ha.Riders = Own(hf.Riders, ha.Riders); ha.BugleAt = hf.BugleAt; ha.Owed = Own(hf.Owed, ha.Owed);
            ha.Fuses.Clear();
            foreach (var f in hf.Fuses) if (Mine(f.Owner)) ha.Fuses.Add(f);

            var ba = v.Bargains;
            var bf = s.Bargains;
            ba.Plays = bf.Plays; ba.Offer = Own(bf.Offer, ba.Offer); ba.PageTicks = Own(bf.PageTicks, ba.PageTicks); ba.SignWait = Own(bf.SignWait, ba.SignWait);
            ba.WaterWait = Own(bf.WaterWait, ba.WaterWait); ba.CallWait = Own(bf.CallWait, ba.CallWait); ba.Extra = Own(bf.Extra, ba.Extra);
            ba.BeastId = Own(bf.BeastId, ba.BeastId); ba.BeastWait = Own(bf.BeastWait, ba.BeastWait); ba.Called = Own(bf.Called, ba.Called);
            ba.Signed.Clear();
            foreach (var b in bf.Signed) if (Mine(b.Owner)) ba.Signed.Add(b);
            ba.Pools.Clear();
            foreach (var b in bf.Pools) if (Mine(b.Owner)) ba.Pools.Add(b);
            if (ba.Pools.Count > 0) ba.PoolsDrawn = -1;

            var ho = v.HouseRules;
            var of = s.HouseRules;
            ho.On = of.On; ho.Banked = of.Banked; ho.NextPosting = of.NextPosting; ho.Marked = of.Marked; ho.MarkTicks = of.MarkTicks;
            ho.FreeSteps = Own(of.FreeSteps, ho.FreeSteps); ho.Claimed = of.Claimed; ho.Lit = of.Lit; ho.LitKey = of.LitKey;

            v.Demolish.Ids.Clear(); v.Demolish.Ends.Clear(); v.Demolish.Wood.Clear(); v.Demolish.Gold.Clear();
            for (int i = 0; i < s.Demolish.Ids.Count; i++)
                if (ownIds.Contains(s.Demolish.Ids[i]))
                {
                    v.Demolish.Ids.Add(s.Demolish.Ids[i]); v.Demolish.Ends.Add(s.Demolish.Ends[i]);
                    v.Demolish.Wood.Add(s.Demolish.Wood[i]); v.Demolish.Gold.Add(s.Demolish.Gold[i]);
                }
        }

        // The objective is on every screen; what the other side sends to it, and what comes later, is not.
        void ReadObjective(ObjectiveState from, ObjectiveState to)
        {
            to.On = from.On; to.Objective = from.Objective; to.EventsOn = from.EventsOn; to.Phase = from.Phase; to.Round = from.Round;
            to.NextStart = from.NextStart; to.EndsAt = from.EndsAt; to.Rng = from.Rng;
            to.Commit = Own(from.Commit, to.Commit); to.Sent = Own(from.Sent, to.Sent);
            to.Wins = from.Wins; to.Bar = from.Bar; to.Score = from.Score; to.Escort = from.Escort; to.Name = from.Name; to.BothHeld = from.BothHeld;
            to.LastWinner = from.LastWinner; to.Rotates = from.Rotates; to.NextSite = from.NextSite; to.Last = from.Last; to.LastPercent = from.LastPercent; to.SettledAt = from.SettledAt;
            to.Zones = from.Zones; to.Effects = from.Effects; to.Spawned = from.Spawned;
            to.HeroCooldown = Own(from.HeroCooldown, to.HeroCooldown);
            to.SeenUnitId = from.SeenUnitId;
            to.Schedule.Clear();
            for (int i = 0; i < from.Schedule.Count; i++) if (from.Schedule[i].Started) to.Schedule.Add(from.Schedule[i]);
            to.HeroUnitsTick = -1; // its own list of heroes, of those it knows
        }
    }
}
