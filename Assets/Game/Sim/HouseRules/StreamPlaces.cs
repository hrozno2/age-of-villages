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

    /// <summary>The University, the Monastery, the Railroad Station and the Jail (see <see cref="StreamPlaces"/>).</summary>
    [Serializable]
    public class StreamPlaceRules
    {
        public List<StreamPlace> list;
        public string university, monastery, station, jail;
        /// <summary>Relics: spots as pairs of permille along and across the line between the halls (each but the first
        /// mirrored), how near a hero picks one up and hands it in, how far a hero turns aside for one, and the gold each
        /// relic at home pays every relicEveryTicks.</summary>
        public List<int> relicSpots;
        public int relicReach, relicSeek, relicGold, relicEveryTicks;
        /// <summary>The Preacher: how often it turns an enemy soldier, and how near that soldier must be.</summary>
        public int convertEveryTicks, convertReach;
        /// <summary>The train: ticks between two, soldiers it brings, and how far short of the enemy's next structure they get off.</summary>
        public int trainEveryTicks, trainSoldiers, trainStopTiles;
        /// <summary>The Jail: percent of the usual wait a held hero waits, how near breakers must come, how many soldiers
        /// break it without a hero, the share of its health a break costs, and how far a hero rides to free a friend.</summary>
        public int jailPercent, breakReach, breakSoldiers, breakDamagePercent, rescueSeek;
    }

    /// <summary>A relic: on the ground, carried by a hero (index), or at home in a Monastery (building id).</summary>
    public sealed class Relic
    {
        public int Carrier = -1, Home, Owner = -1;
        public Vec2i Pos;
    }

    /// <summary>A hero held in a Jail (indexes into Heroes, the Jail's building id).</summary>
    public sealed class Jailed
    {
        public int Hero, Jail;
    }

    /// <summary>Which trail the town's train goes down; -1 for the weakest enemy trail.</summary>
    public sealed class SetTrainLane : Command
    {
        public int Lane;
    }

    /// <summary>
    /// The core game's University (tower and wall upgrades), Monastery (relics and the Preacher), Railroad Station (a
    /// train of soldiers now and then) and Jail (an enemy hero that falls in town waits longer, unless its side breaks
    /// it out). Everything only in the core game.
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
            if (!Has(d) || s.Map.TownHalls.Length < 2) return;
            var r = Rules(d);
            Vec2i a = Defence.HallCentre(s, d, 0), b = Defence.HallCentre(s, d, 1);
            long cx = (a.X + b.X) / 2, cy = (a.Y + b.Y) / 2, dx = b.X - a.X, dy = b.Y - a.Y;
            for (int i = 0; i + 1 < r.relicSpots.Count; i += 2)
            {
                long along = r.relicSpots[i], across = r.relicSpots[i + 1];
                bool middle = along == 0 && across == 0;
                long x = cx + (dx * along - dy * across) / 1000, y = cy + (dy * along + dx * across) / 1000;
                var at = Open(s, new TilePos((int)(x / Geo.Tile) - (middle ? 1 : 0), (int)(y / Geo.Tile))); // the middle is a corner of four tiles: one as far from both halls
                st.Relics.Add(new Relic { Pos = Geo.TileCenter(at) });
                if (!middle) st.Relics.Add(new Relic { Pos = new Vec2i(a.X + b.X - Geo.TileCenter(at).X, a.Y + b.Y - Geo.TileCenter(at).Y) }); // its mirror, as far for the other town
            }
        }

        // The nearest tile to this one a hero can stand on.
        static TilePos Open(MatchState s, TilePos at)
        {
            for (int ring = 0; ring < 20; ring++)
                for (int y = at.Y - ring; y <= at.Y + ring; y++)
                    for (int x = at.X - ring; x <= at.X + ring; x++)
                    {
                        if (Math.Abs(x - at.X) != ring && Math.Abs(y - at.Y) != ring) continue;
                        if (!Placement.Walkable(s, x, y) || TerrainRules.Blocks(s, new TilePos(x, y))) continue;
                        var t = s.Map.At(x, y);
                        if (t == Terrain.Forest || t == Terrain.Water || t == Terrain.Mesa || t == Terrain.Lava) continue;
                        return new TilePos(x, y);
                    }
            return at;
        }

        internal static bool Apply(MatchState s, GameDefs d, Command c)
        {
            if (!(c is SetTrainLane t)) return false;
            if (Stream.On(s) && t.Player >= 0 && t.Player < s.Players.Length && t.Lane >= -1 && t.Lane < Lanes.Count(s.Map)) s.HouseRules.TrainLane[t.Player] = t.Lane;
            return true;
        }

        internal static void Step(MatchState s, GameDefs d)
        {
            if (!Has(d)) return;
            Relics(s, d);
            Preach(s, d);
            Trains(s, d);
            Jails(s, d);
        }

        // ---------------- Relics ----------------

        static void Relics(MatchState s, GameDefs d)
        {
            var r = Rules(d);
            var st = s.HouseRules;
            long reach = (long)r.relicReach * r.relicReach;
            for (int i = 0; i < st.Relics.Count; i++)
            {
                var relic = st.Relics[i];
                if (relic.Home != 0)
                {
                    var home = TownTech.Find(s, relic.Home);
                    if (home != null && home.Hp > 0) continue;
                    relic.Home = 0; relic.Owner = -1; // its Monastery fell: it lies in the ruins for anyone
                    continue;
                }
                if (relic.Carrier >= 0)
                {
                    var h = s.Heroes[relic.Carrier];
                    var hu = HeroSystem.HeroUnit(s, h);
                    if (hu == null || hu.Hp <= 0) { relic.Carrier = -1; continue; } // dropped where it fell
                    relic.Pos = hu.Pos;
                    bool home = Defence.InZone(s, d, h.Owner, hu.Pos); // in its own town the relic goes to the Monastery
                    foreach (var b in s.Buildings)
                    {
                        if (b.Owner != h.Owner || !Stands(b) || !Is(d, b, r.monastery)) continue;
                        if (!home && Geo.DistSq(MovementSystem.NearestPoint(d, b, hu.Pos), hu.Pos) > reach) continue;
                        relic.Carrier = -1; relic.Home = b.Id; relic.Owner = h.Owner;
                        var def = d.buildings[b.Def];
                        relic.Pos = new Vec2i(b.Origin.X * Geo.Tile + def.width * Geo.Tile / 2, b.Origin.Y * Geo.Tile + def.height * Geo.Tile / 2);
                        st.Add(new HouseRuleEvent { Tick = s.Tick, Kind = HouseRuleEventKind.RelicHome, Player = h.Owner, Hero = h.Index, At = relic.Pos });
                        break;
                    }
                    continue;
                }
                var under = new TilePos(relic.Pos.X / Geo.Tile, relic.Pos.Y / Geo.Tile);
                if (!Placement.Walkable(s, under.X, under.Y)) relic.Pos = Geo.TileCenter(Open(s, under)); // somebody built on it
                HeroState taker = null;
                long nearest = reach;
                foreach (var h in s.Heroes)
                {
                    if (Carries(s, h.Index) >= 0) continue;
                    var hu = HeroSystem.HeroUnit(s, h);
                    if (hu == null || hu.Hp <= 0) continue;
                    long far = Geo.DistSq(hu.Pos, relic.Pos);
                    if (far > nearest || (far == nearest && taker != null && (s.Tick + i) % 2 == 0)) continue; // the nearest; a tie is not always the first town's
                    taker = h; nearest = far;
                }
                if (taker == null) continue;
                relic.Carrier = taker.Index;
                st.Add(new HouseRuleEvent { Tick = s.Tick, Kind = HouseRuleEventKind.RelicTaken, Player = taker.Owner, Hero = taker.Index, At = relic.Pos });
            }
            if (s.Tick == 0 || s.Tick % r.relicEveryTicks != 0) return;
            foreach (var relic in st.Relics)
                if (relic.Home != 0 && relic.Owner >= 0) s.Players[relic.Owner].Gold += r.relicGold * 1000;
        }

        /// <summary>The relic this hero carries (an index into Relics), or -1.</summary>
        public static int Carries(MatchState s, int hero)
        {
            var list = s.HouseRules.Relics;
            for (int i = 0; i < list.Count; i++) if (list[i].Carrier == hero) return i;
            return -1;
        }

        /// <summary>How many relics the player has at home.</summary>
        public static int AtHome(MatchState s, int player)
        {
            int n = 0;
            foreach (var relic in s.HouseRules.Relics) if (relic.Home != 0 && relic.Owner == player) n++;
            return n;
        }

        /// <summary>
        /// Where a calm hero turns aside to: home to its Monastery with a relic, to a relic lying close to its path, or to an
        /// enemy Jail near by that holds a friend. False when none of that.
        /// </summary>
        public static bool Steer(MatchState s, GameDefs d, HeroState h, Unit hero, out Vec2i to)
        {
            to = default(Vec2i);
            if (!Stream.On(s) || !Has(d)) return false;
            var r = Rules(d);
            if (Carries(s, h.Index) >= 0)
            {
                long best = long.MaxValue;
                foreach (var b in s.Buildings)
                {
                    if (b.Owner != h.Owner || !Stands(b) || !Is(d, b, r.monastery)) continue;
                    var at = MovementSystem.NearestPoint(d, b, hero.Pos);
                    long sq = Geo.DistSq(at, hero.Pos);
                    if (sq < best) { best = sq; to = at; }
                }
                return best != long.MaxValue;
            }
            if ((long)hero.Hp * 100 < 60L * hero.MaxHp) return false;
            var towers = h.Stance == HeroStance.Bold ? null : HeroAi.UnguardedTowers(s, d, h.Owner); // only a bold hero goes in there alone
            long seek = (long)r.relicSeek * r.relicSeek, near = long.MaxValue;
            foreach (var relic in s.HouseRules.Relics)
            {
                if (relic.Carrier >= 0 || relic.Home != 0 || (towers != null && HeroAi.UnderTower(s, d, towers, relic.Pos))) continue;
                long sq = Geo.DistSq(relic.Pos, hero.Pos);
                if (sq <= seek && sq < near) { near = sq; to = relic.Pos; }
            }
            if (near != long.MaxValue) return true;
            if ((long)hero.Hp * 100 < 80L * hero.MaxHp) return false;
            long rescue = (long)r.rescueSeek * r.rescueSeek;
            foreach (var j in s.HouseRules.Jailed)
            {
                if (Sides.Hostile(s, s.Heroes[j.Hero].Owner, h.Owner)) continue;
                var jail = TownTech.Find(s, j.Jail);
                if (jail == null) continue;
                var at = MovementSystem.NearestPoint(d, jail, hero.Pos);
                if (Geo.DistSq(at, hero.Pos) > rescue || (towers != null && HeroAi.UnderTower(s, d, towers, at))) continue;
                to = at;
                return true;
            }
            return false;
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
                if (--st.TrainWait[p] > 0) continue;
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
            return weak >= 0 ? weak : Lanes.Count(s.Map) / 2;
        }

        /// <summary>Where the train's soldiers get off: along the trail from the player's end, just short of the enemy's next structure on it.</summary>
        public static Vec2i Stop(MatchState s, GameDefs d, int player, int lane) { return Stop(s, d, player, lane, Rules(d).trainStopTiles); }

        internal static Vec2i Stop(MatchState s, GameDefs d, int player, int lane, int stopTiles)
        {
            var w = Lanes.Way(s.Map, lane);
            bool back = Lanes.Backwards(s, lane, player);
            var target = Lanes.NextEnemyStructure(s, d, player, lane);
            var start = Geo.TileCenter(w[back ? w.Length - 1 : 0]);
            var aim = target != null ? MovementSystem.NearestPoint(d, target, start) : Geo.TileCenter(w[w.Length / 2]);
            long stop = (long)stopTiles * Geo.Tile, stopSq = stop * stop;
            var last = start;
            for (int i = 0; i + 1 < w.Length; i++)
            {
                var a = Geo.TileCenter(w[back ? w.Length - 1 - i : i]);
                var b = Geo.TileCenter(w[back ? w.Length - 2 - i : i + 1]);
                long len = ObjectiveSystem.ISqrt(Geo.DistSq(a, b));
                for (long k = 0; k < len; k += Geo.Tile)
                {
                    var at = new Vec2i((int)(a.X + (b.X - a.X) * k / len), (int)(a.Y + (b.Y - a.Y) * k / len));
                    if (Geo.DistSq(at, aim) < stopSq) return last;
                    last = at;
                }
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

        // ---------------- The Jail ----------------

        /// <summary>A hero fell in a fight: in the ground of an enemy town with a Jail, it is held there and waits longer.</summary>
        public static void HeroDown(MatchState s, GameDefs d, HeroState h, Vec2i at)
        {
            if (!Has(d) || h.RespawnTicks <= 0) return;
            var r = Rules(d);
            foreach (var b in s.Buildings)
            {
                if (!Stands(b) || !Is(d, b, r.jail) || !Sides.Hostile(s, b.Owner, h.Owner) || !Defence.InZone(s, d, b.Owner, at)) continue;
                h.RespawnTicks = Math.Max(1, (int)((long)h.RespawnTicks * r.jailPercent / 100));
                s.HouseRules.Jailed.Add(new Jailed { Hero = h.Index, Jail = b.Id });
                s.HouseRules.Add(new HouseRuleEvent { Tick = s.Tick, Kind = HouseRuleEventKind.InJail, Player = b.Owner, Hero = h.Index, At = at });
                StreamNeighbours.Extra(s, d, b.Owner, StreamNeighbours.Jail, b);
                return;
            }
        }

        /// <summary>Whether this hero sits in a Jail now.</summary>
        public static bool InJail(MatchState s, HeroState h)
        {
            if (!Stream.On(s)) return false;
            foreach (var j in s.HouseRules.Jailed) if (j.Hero == h.Index) return true;
            return false;
        }

        static void Jails(MatchState s, GameDefs d)
        {
            var r = Rules(d);
            var list = s.HouseRules.Jailed;
            long reach = (long)r.breakReach * r.breakReach;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var j = list[i];
                var h = s.Heroes[j.Hero];
                if (h.Mode != HeroMode.Dead || h.UnitId != 0 || h.RespawnTicks <= 0) { list.RemoveAt(i); continue; } // out, the long way
                var jail = TownTech.Find(s, j.Jail);
                bool broken = jail == null || jail.Hp <= 0;
                if (!broken && s.Tick % 10 == 0)
                {
                    int soldiers = 0;
                    foreach (var u in s.Units)
                    {
                        if (u.Hp <= 0 || u.Owner < 0 || u.Owner >= s.Players.Length || Sides.Hostile(s, u.Owner, h.Owner)) continue;
                        if (Geo.DistSq(MovementSystem.NearestPoint(d, jail, u.Pos), u.Pos) > reach) continue;
                        if (u.IsHero) { broken = true; break; }
                        if (StreamKinds.Helps(s, d, u)) continue;
                        if (++soldiers >= r.breakSoldiers) { broken = true; break; }
                    }
                    if (broken) jail.Hp = Math.Max(1, jail.Hp - (int)((long)TownTech.MaxHp(s, d, jail) * r.breakDamagePercent / 100));
                }
                if (!broken) continue;
                h.RespawnTicks = 1;
                list.RemoveAt(i);
                s.HouseRules.Add(new HouseRuleEvent { Tick = s.Tick, Kind = HouseRuleEventKind.PrisonBreak, Player = h.Owner, Hero = h.Index, At = jail != null ? Geo.TileCenter(jail.Origin) : default(Vec2i) });
            }
        }

        // ---------------- The University ----------------

        /// <summary>Percent the player's finished University upgrades give this town stat (towerDamage, towerRange, towerHp, wallHp, repair).</summary>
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

        /// <summary>The bot's next special building: the first of these (or only the one named) it lacks and may place now, or -1.</summary>
        public static int BotNext(MatchState s, GameDefs d, int player, Func<int, bool> hasSite, string only = null)
        {
            if (!Has(d)) return -1;
            foreach (var p in Rules(d).list)
            {
                if (only != null && p.id != only) continue;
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
            h.Add(st.Relics.Count);
            foreach (var r in st.Relics) { h.Add(r.Carrier); h.Add(r.Home); h.Add(r.Owner); h.Add(r.Pos.X); h.Add(r.Pos.Y); }
            h.Add(st.Jailed.Count);
            foreach (var j in st.Jailed) { h.Add(j.Hero); h.Add(j.Jail); }
            for (int p = 0; p < st.TrainLane.Length; p++) { h.Add(st.TrainLane[p]); h.Add(st.TrainWait[p]); }
        }
    }
}
