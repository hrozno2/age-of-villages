using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>One of the core game's town buildings that trains nobody: its def, the model it borrows and its card's line.</summary>
    [Serializable]
    public class StreamPlace
    {
        public string id, look, text;
        /// <summary>At most one of it a town.</summary>
        public bool single;
        public BuildingDef building;
    }

    /// <summary>The Railroad Station and the Elves' Grove (see <see cref="StreamPlaces"/>), and what a Preacher does.</summary>
    [Serializable]
    public class StreamPlaceRules
    {
        public List<StreamPlace> list;
        public string station;
        /// <summary>The Preacher: how often it turns an enemy soldier, and how near that soldier must be.</summary>
        public int convertEveryTicks, convertReach;
        /// <summary>The train: ticks between two, soldiers it brings, and how far short of the enemy's next structure they get off.</summary>
        public int trainEveryTicks, trainSoldiers, trainStopTiles;
    }

    /// <summary>Which trail the town's train goes down; -1 for the weakest enemy trail.</summary>
    public sealed class SetTrainLane : Command
    {
        public int Lane;
    }

    /// <summary>
    /// The core game's Railroad Station (a train of soldiers now and then), the Preacher, and what the town's upgrades
    /// give its towers and wall. Everything only in the core game.
    /// </summary>
    public static class StreamPlaces
    {
        static StreamPlaceRules Rules(GameDefs d) { return d.houseRules.stream.places; }

        internal static bool Has(GameDefs d) { return d.houseRules != null && d.houseRules.stream != null && d.houseRules.stream.places != null && d.houseRules.stream.places.list != null; }

        internal static void Extend(GameDefs d)
        {
            if (!Has(d)) return;
            foreach (var p in Rules(d).list)
                if (p.building != null && !string.IsNullOrEmpty(p.building.id) && DefIndex.Building(d, p.building.id) < 0) d.buildings.Add(p.building);
        }

        /// <summary>Whether the building is one of these (and so exists only in the core game).</summary>
        internal static bool Own(GameDefs d, string id)
        {
            if (!Has(d)) return false;
            foreach (var p in Rules(d).list) if (p.building != null && p.building.id == id) return true;
            return false;
        }

        /// <summary>The place with this building id, or null.</summary>
        public static StreamPlace Of(GameDefs d, string id)
        {
            if (!Has(d)) return null;
            foreach (var p in Rules(d).list) if (p.id == id) return p;
            return null;
        }

        /// <summary>Whether the town has the one it may have of a single building.</summary>
        public static bool AtCap(MatchState s, GameDefs d, int player, int def)
        {
            var p = Of(d, d.buildings[def].id);
            if (p == null || !p.single) return false;
            foreach (var b in s.Buildings) if (b.Owner == player && b.Def == def) return true;
            return false;
        }

        static bool Is(GameDefs d, Building b, string id) { return d.buildings[b.Def].id == id; }

        static bool Stands(Building b) { return b.Complete && b.Hp > 0; }

        static Building Own(MatchState s, GameDefs d, int player, string id)
        {
            foreach (var b in s.Buildings) if (b.Owner == player && Stands(b) && Is(d, b, id)) return b;
            return null;
        }

        internal static void Init(MatchState s, GameDefs d)
        {
            var st = s.HouseRules;
            int n = s.Players.Length;
            st.TrainLane = new int[n]; st.TrainWait = new int[n];
            for (int p = 0; p < n; p++) st.TrainLane[p] = -1;
        }

        internal static bool Apply(MatchState s, GameDefs d, Command c)
        {
            if (!(c is SetTrainLane t)) return false;
            if (Stream.On(s) && t.Player >= 0 && t.Player < s.Players.Length && t.Lane >= -1 && t.Lane < Lanes.Count(s.Map) && (t.Lane < 0 || t.Lane != BattleTwists.HeroTrail(s))) s.HouseRules.TrainLane[t.Player] = t.Lane;
            return true;
        }

        internal static void Step(MatchState s, GameDefs d)
        {
            if (!Has(d)) return;
            Preach(s, d);
            Trains(s, d);
        }

        // ---------------- The Preacher ----------------

        static void Preach(MatchState s, GameDefs d)
        {
            var r = Rules(d);
            long reach = (long)r.convertReach * r.convertReach;
            foreach (var u in s.Units)
            {
                if (u.Hp <= 0 || (s.Tick + u.Id) % r.convertEveryTicks != 0) continue;
                var k = StreamKinds.Of(d, u);
                if (k == null || k.help != "convert") continue;
                Unit best = null;
                long bestSq = long.MaxValue;
                foreach (var e in s.Units)
                {
                    if (e.IsHero || e.Hp <= 0 || e.Owner < 0 || e.Owner >= s.Players.Length || !Sides.Hostile(s, e.Owner, u.Owner)) continue;
                    var ek = StreamKinds.Of(d, e);
                    if (ek == null || ek.help == "convert") continue; // a soldier of the stream, and no other preacher
                    long sq = Geo.DistSq(e.Pos, u.Pos);
                    if (sq > reach || sq > bestSq || (sq == bestSq && e.Id > best.Id)) continue;
                    best = e; bestSq = sq;
                }
                if (best == null) continue;
                best.Owner = u.Owner;
                best.TargetEntityId = 0;
                best.Lane = u.Lane;
                s.HouseRules.Add(new HouseRuleEvent { Tick = s.Tick, Kind = HouseRuleEventKind.Converted, Player = u.Owner, Hero = -1, At = best.Pos });
            }
        }

        // ---------------- The train ----------------

        static void Trains(MatchState s, GameDefs d)
        {
            var r = Rules(d);
            var st = s.HouseRules;
            for (int p = 0; p < s.Players.Length; p++)
            {
                var station = Own(s, d, p, r.station);
                if (station == null || SeatSystem.IsOut(s, p)) continue;
                int every = BuildBoard.TrainTicks(s, d, p, r.trainEveryTicks); // Rail Raiders: sooner
                if (st.TrainWait[p] == 0) st.TrainWait[p] = every; // a new station: the first train after a full wait
                if ((st.TrainWait[p] -= BattleFrost.Steps(s, d, station)) > 0) continue;
                st.TrainWait[p] = every;
                int lane = TrainLane(s, d, p);
                Arrive(s, d, p, lane, station);
            }
        }

        /// <summary>The trail the player's next train goes down: its pick, else the weakest enemy trail, else the middle.</summary>
        public static int TrainLane(MatchState s, GameDefs d, int player)
        {
            int pick = s.HouseRules.TrainLane[player];
            if (pick >= 0) return pick;
            int weak = Stream.WeakTrail(s, d, player);
            return weak >= 0 ? weak : BattleTwists.SoldierTrail(s, Lanes.Count(s.Map) / 2, 0);
        }

        /// <summary>Where the train's soldiers get off: along the trail from the player's end, short of the enemy's next structure on it and
        /// never past the trail's middle: nobody arrives in the enemy's half.</summary>
        public static Vec2i Stop(MatchState s, GameDefs d, int player, int lane) { return Stop(s, d, player, lane, Rules(d).trainStopTiles); }

        internal static Vec2i Stop(MatchState s, GameDefs d, int player, int lane, int stopTiles)
        {
            var l = s.Map.Lanes[lane];
            var w = l.Waypoints;
            bool back = player == l.B && player != l.A;
            var target = Lanes.NextEnemyStructure(s, d, player, lane);
            var start = Geo.TileCenter(w[back ? w.Length - 1 : 0]);
            var aim = target != null ? MovementSystem.NearestPoint(d, target, start) : Geo.TileCenter(w[w.Length / 2]);
            long stop = (long)stopTiles * Geo.Tile, stopSq = stop * stop;
            var last = start;
            long half = 0, gone = 0;
            for (int i = 0; i + 1 < w.Length; i++) half += Geo.ISqrt(Geo.DistSq(Geo.TileCenter(w[i]), Geo.TileCenter(w[i + 1])));
            half /= 2;
            for (int i = 0; i + 1 < w.Length; i++)
            {
                var a = Geo.TileCenter(w[back ? w.Length - 1 - i : i]);
                var b = Geo.TileCenter(w[back ? w.Length - 2 - i : i + 1]);
                long len = Geo.ISqrt(Geo.DistSq(a, b));
                for (long k = 0; k < len; k += Geo.Tile)
                {
                    var at = new Vec2i((int)(a.X + (b.X - a.X) * k / len), (int)(a.Y + (b.Y - a.Y) * k / len));
                    if (gone + k > half || Geo.DistSq(at, aim) < stopSq) return last;
                    last = at;
                }
                gone += len;
            }
            return last;
        }

        static void Arrive(MatchState s, GameDefs d, int p, int lane, Building station)
        {
            var r = Rules(d);
            var mix = new List<int>();
            foreach (var post in s.HouseRules.Posts)
            {
                var b = TownTech.Find(s, post.Building);
                if (b == null || b.Owner != p || !Stream.Works(d, b)) continue;
                int unit = DefIndex.Unit(d, d.buildings[b.Def].unlocksUnit);
                var k = StreamKinds.Of(d, unit);
                if (k != null && string.IsNullOrEmpty(k.help) && !mix.Contains(unit)) mix.Add(unit);
            }
            if (mix.Count == 0) mix.Add(DefIndex.Unit(d, "deputy"));
            if (mix[0] < 0) return;
            var stop = Stop(s, d, p, lane);
            var at = new TilePos(stop.X / Geo.Tile, stop.Y / Geo.Tile);
            var claimed = new List<TilePos>();
            var t = d.houseRules.stream;
            int wide = Math.Max(1, d.rules.boardCols / Lanes.Count(s.Map)), sent = 0;
            for (int i = 0; i < r.trainSoldiers; i++)
            {
                int unit = mix[i % mix.Count];
                if (!WaveSystem.FreeTileNear(s, d, p, lane, at, claimed, out var tile)) break;
                claimed.Add(tile);
                var kind = StreamKinds.Of(d, unit);
                int better = StreamKinds.SchoolPercent(s, d, p, kind.school);
                string row = d.units[unit].preferredRow;
                int line = row == "Back" ? d.rules.boardRows - 1 : row == "Middle" ? d.rules.boardRows / 2 : 0;
                WaveSystem.Field(s, d, p, line * d.rules.boardCols + lane * wide + s.NextEntityId % wide, unit, lane, 1, tile,
                    better + StreamUpgrades.Percent(s, d, p, kind, "hp"), better + StreamUpgrades.Percent(s, d, p, kind, "damage"), 0);
                sent++;
            }
            var beside = StreamNeighbours.OnTrain(s, d, station, out int more); // the building beside the Station sends some along
            for (int i = 0; i < more; i++)
            {
                var u = Stream.Field(s, d, beside, lane, DefIndex.Unit(d, d.buildings[beside.Def].unlocksUnit), at, claimed);
                if (u == null) break;
                StreamAncients.Sent(s, d, beside, u);
                sent++;
            }
            s.HouseRules.Add(new HouseRuleEvent { Tick = s.Tick, Kind = HouseRuleEventKind.TrainIn, Player = p, Hero = lane, Gold = sent, At = stop });
        }

        // ---------------- What the town's upgrades give ----------------

        /// <summary>Percent the player's finished upgrades give this town stat (towerDamage, towerRange, towerHp, wallHp, repair).</summary>
        public static int TownPercent(MatchState s, GameDefs d, int player, string stat)
        {
            if (!Stream.On(s) || player < 0 || player >= s.Players.Length) return 0;
            var list = d.houseRules.stream.upgrades;
            int sum = 0;
            for (int i = 0; i < list.Count; i++) if (list[i].stat == stat && StreamUpgrades.Done(s, player, i)) sum += list[i].percent;
            return sum;
        }

        static bool Tower(GameDefs d, Building b) { return d.buildings[b.Def].towerDamage > 0; }

        /// <summary>Percent more a tower's shot does.</summary>
        public static int TowerDamagePercent(MatchState s, GameDefs d, Building b) { return Tower(d, b) ? TownPercent(s, d, b.Owner, "towerDamage") : 0; }

        /// <summary>Milli-tiles more a tower reaches.</summary>
        public static int TowerRangeBonus(MatchState s, GameDefs d, Building b)
        {
            return Tower(d, b) ? (int)((long)d.buildings[b.Def].towerRange * TownPercent(s, d, b.Owner, "towerRange") / 100) : 0;
        }

        /// <summary>What is left of a hit on a tower or a Town Wall section: as much less as the upgrades add health.</summary>
        public static int Taken(MatchState s, GameDefs d, Building b, int damage)
        {
            if (damage <= 0 || !Stream.On(s)) return damage;
            int percent = Walls.IsPieceDef(s, b.Def) ? TownPercent(s, d, b.Owner, "wallHp") : Tower(d, b) ? TownPercent(s, d, b.Owner, "towerHp") : 0;
            return percent <= 0 ? damage : Math.Max(1, (int)((long)damage * 100 / (100 + percent)));
        }

        /// <summary>Percent more a tower repair mends, and less the wall's repair costs.</summary>
        public static int RepairPercent(MatchState s, GameDefs d, int player) { return Math.Min(80, TownPercent(s, d, player, "repair")); }

        // ---------------- The bot ----------------

        /// <summary>The bot's next special building: the first of these it lacks and may place now, or -1.</summary>
        public static int BotNext(MatchState s, GameDefs d, int player, Func<int, bool> hasSite)
        {
            if (!Has(d)) return -1;
            foreach (var p in Rules(d).list)
            {
                int def = DefIndex.Building(d, p.id);
                if (def < 0 || !hasSite(def) || StreamElves.IsGrove(d, def) || BuildBoard.HallTierFor(s, d, player, def) > TownTech.HallTier(s, player) || !Stream.Offered(s, d, def, player)) continue;
                bool has = false;
                foreach (var b in s.Buildings) if (b.Owner == player && b.Def == def) { has = true; break; }
                if (!has) return def;
            }
            return -1;
        }

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            var st = s.HouseRules;
            for (int p = 0; p < st.TrainLane.Length; p++) { h.Add(st.TrainLane[p]); h.Add(st.TrainWait[p]); }
        }
    }
}
