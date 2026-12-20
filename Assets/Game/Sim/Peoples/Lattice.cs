using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Ancient Elves: the Lattice. The town raises Spires (a cheap, frail 1x1 building that needs no builder). Any three
    /// finished Spires that stand within lattice.linkTiles of each other close a triangle; the ground inside every closed
    /// triangle is the Lattice. Buildings inside mend, towers inside reach further, fighters that form inside march out
    /// with a small shield, and the ground pays gold by its area up to a cap. Enemies go for Spires as they would for a
    /// camp, and a triangle opens the moment one of its Spires falls. Recall stands a fallen tower inside the Lattice up
    /// again as an echo for a while; the Sweep runs a beam along a lane and the enemy fighters it touches change sides
    /// for a few seconds. The triangles and the tiles inside are cached and worked out again only when a building
    /// changes. Ints only; nothing here runs, and nothing joins the checksum, in a match without the race.
    /// </summary>
    public static class Lattice
    {
        /// <summary>An echo's def id is this and the fallen tower's id.</summary>
        public const string EchoPrefix = "echo_";

        public static bool Plays(MatchState s, int player)
        {
            var g = s.Lattice;
            return player >= 0 && player < g.Plays.Length && g.Plays[player];
        }

        public static bool Any(MatchState s) { return s.Lattice.Plays.Length > 0; }

        /// <summary>The Spire's index in the building defs, or -1.</summary>
        public static int SpireDef(GameDefs d)
        {
            return d.lattice != null && d.lattice.spire != null ? DefIndex.Building(d, d.lattice.spire.id) : -1;
        }

        public static bool IsEcho(GameDefs d, int def) { return def >= 0 && d.buildings[def].id.StartsWith(EchoPrefix, StringComparison.Ordinal); }

        /// <summary>The def of the tower's echo, or -1 when it has none (not a tower, or an echo itself).</summary>
        public static int EchoDef(GameDefs d, int def)
        {
            return def < 0 || d.buildings[def].towerDamage <= 0 || IsEcho(d, def) ? -1 : DefIndex.Building(d, EchoPrefix + d.buildings[def].id);
        }

        /// <summary>Called at the end of CreateState: the Spire and the echoes join the buildings (in every match, so a
        /// save and a new match agree on the list), and the state is sized when somebody plays the race.</summary>
        internal static void Init(MatchState s, GameDefs d)
        {
            s.Lattice = new LatticeState();
            var r = d.lattice;
            if (r == null || r.spire == null || string.IsNullOrEmpty(r.race)) return;
            if (DefIndex.Building(d, r.spire.id) < 0)
            {
                int count = d.buildings.Count;
                d.buildings.Add(r.spire);
                for (int i = 0; i < count; i++)
                {
                    var b = d.buildings[i];
                    if (b.towerDamage > 0 && b.id != Placement.TownHallId) d.buildings.Add(Echo(b, r));
                }
            }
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
            var g = s.Lattice;
            g.Plays = plays;
            g.RecallCooldown = new int[n]; g.SweepCooldown = new int[n]; g.GoldPaid = new int[n];
        }

        // The tower as an echo: the same gun on less health, worth no bounty, shielding nothing, never built by hand.
        static BuildingDef Echo(BuildingDef b, LatticeRules r)
        {
            return new BuildingDef
            {
                id = EchoPrefix + b.id, name = "Echo: " + b.name, category = b.category, width = b.width, height = b.height,
                hp = Math.Max(1, (int)((long)b.hp * r.recallHpPercent / 100)), requiresTerrain = "", produces = "", unlocksUnit = "", upgradeOf = "", focus = "",
                towerRange = b.towerRange, towerDamage = b.towerDamage, towerCooldownTicks = b.towerCooldownTicks,
                towerCreepBonusPercent = b.towerCreepBonusPercent, towerHeroBonusPercent = b.towerHeroBonusPercent, towerPrefersHeroes = b.towerPrefersHeroes,
                modifiers = new List<ModifierDef>(), prebuilt = true,
            };
        }

        // ---------------- The triangles ----------------

        static void Refresh(MatchState s, GameDefs d)
        {
            var g = s.Lattice;
            int n = s.Players.Length, len = s.Map.Tiles.Length;
            if (g.Spires == null || g.Cover == null || g.Cover.Length != len)
            {
                g.Spires = new List<Building>[n];
                for (int p = 0; p < n; p++) g.Spires[p] = new List<Building>();
                g.Cover = new byte[len];
                g.Tiles = new int[n]; g.Triangles = new int[n];
                g.SpireDef = SpireDef(d);
                g.Version = int.MinValue;
            }
            if (g.Version == s.Occupancy.Version) return;
            g.Version = s.Occupancy.Version;
            for (int p = 0; p < n; p++) { g.Spires[p].Clear(); g.Tiles[p] = 0; g.Triangles[p] = 0; }
            Array.Clear(g.Cover, 0, len);
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Def == g.SpireDef && b.Complete && b.Hp > 0 && b.Owner >= 0 && b.Owner < n) g.Spires[b.Owner].Add(b);
            }
            for (int p = 0; p < n; p++)
            {
                if (!g.Plays[p]) continue;
                var list = g.Spires[p];
                for (int i = 0; i < list.Count; i++)
                    for (int j = i + 1; j < list.Count; j++)
                        for (int k = j + 1; k < list.Count; k++)
                            if (Closes(d.lattice, list[i].Origin, list[j].Origin, list[k].Origin)) { g.Triangles[p]++; Fill(s, g, p, list[i].Origin, list[j].Origin, list[k].Origin); }
            }
            g.Drawn++;
        }

        public static bool Linked(LatticeRules r, TilePos a, TilePos b)
        {
            long dx = a.X - b.X, dy = a.Y - b.Y;
            return dx * dx + dy * dy <= (long)r.linkTiles * r.linkTiles;
        }

        /// <summary>Twice the area of the triangle, in tiles.</summary>
        public static int Area2(TilePos a, TilePos b, TilePos c)
        {
            return Math.Abs((b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X));
        }

        /// <summary>Whether Spires on these three tiles would close a triangle.</summary>
        public static bool Closes(LatticeRules r, TilePos a, TilePos b, TilePos c)
        {
            return Linked(r, a, b) && Linked(r, b, c) && Linked(r, a, c) && Area2(a, b, c) >= 2 * r.minAreaTiles;
        }

        // Marks every tile whose middle lies in the triangle or on its edge, and counts the player's new ones.
        static void Fill(MatchState s, LatticeState g, int player, TilePos a, TilePos b, TilePos c)
        {
            int x0 = Math.Min(a.X, Math.Min(b.X, c.X)), x1 = Math.Max(a.X, Math.Max(b.X, c.X));
            int y0 = Math.Min(a.Y, Math.Min(b.Y, c.Y)), y1 = Math.Max(a.Y, Math.Max(b.Y, c.Y));
            byte bit = (byte)(1 << player);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    if (!Inside(a, b, c, x, y)) continue;
                    int i = y * s.Map.Width + x;
                    if ((g.Cover[i] & bit) != 0) continue;
                    g.Cover[i] |= bit;
                    g.Tiles[player]++;
                }
        }

        /// <summary>Whether the tile's middle lies in the triangle or on its edge.</summary>
        public static bool Inside(TilePos a, TilePos b, TilePos c, int x, int y)
        {
            int u = Side(a, b, x, y), v = Side(b, c, x, y), w = Side(c, a, x, y);
            return !((u < 0 || v < 0 || w < 0) && (u > 0 || v > 0 || w > 0));
        }

        static int Side(TilePos a, TilePos b, int x, int y) { return (b.X - a.X) * (y - a.Y) - (b.Y - a.Y) * (x - a.X); }

        /// <summary>Whether the tile is inside the player's closed Lattice.</summary>
        public static bool Covers(MatchState s, GameDefs d, int player, int x, int y)
        {
            if (!Plays(s, player) || !s.Map.InBounds(x, y)) return false;
            Refresh(s, d);
            return (s.Lattice.Cover[y * s.Map.Width + x] & (1 << player)) != 0;
        }

        /// <summary>Whether the building's middle is inside its owner's Lattice.</summary>
        public static bool Covers(MatchState s, GameDefs d, Building b)
        {
            var def = d.buildings[b.Def];
            return Covers(s, d, b.Owner, b.Origin.X + def.width / 2, b.Origin.Y + def.height / 2);
        }

        /// <summary>The player's finished Spires (cached; do not keep or change the list).</summary>
        public static List<Building> Spires(MatchState s, GameDefs d, int player)
        {
            if (!Plays(s, player)) return Empty;
            Refresh(s, d);
            return s.Lattice.Spires[player];
        }

        static readonly List<Building> Empty = new List<Building>();

        /// <summary>The player's Spires, finished or going up.</summary>
        public static int SpireCount(MatchState s, GameDefs d, int player)
        {
            int def = SpireDef(d), n = 0;
            for (int i = 0; i < s.Buildings.Count; i++) if (s.Buildings[i].Def == def && s.Buildings[i].Owner == player && s.Buildings[i].Hp > 0) n++;
            return n;
        }

        public static int Triangles(MatchState s, GameDefs d, int player) { if (!Plays(s, player)) return 0; Refresh(s, d); return s.Lattice.Triangles[player]; }
        public static int TilesInside(MatchState s, GameDefs d, int player) { if (!Plays(s, player)) return 0; Refresh(s, d); return s.Lattice.Tiles[player]; }
        /// <summary>Changes whenever the triangles were worked out again, for the view.</summary>
        public static int DrawVersion(MatchState s, GameDefs d) { if (!Any(s)) return 0; Refresh(s, d); return s.Lattice.Drawn; }

        public static int GoldPerMinute(MatchState s, GameDefs d, int player)
        {
            return Plays(s, player) ? GoldFor(d.lattice, TilesInside(s, d, player)) : 0;
        }

        static int GoldFor(LatticeRules r, int tiles) { return (int)Math.Min(r.maxGoldPerMinute, (long)tiles * r.goldPer100TilesPerMinute / 100); }

        public static int RecallTicksLeft(MatchState s, int player) { var g = s.Lattice; return player >= 0 && player < g.RecallCooldown.Length ? g.RecallCooldown[player] : 0; }
        public static int SweepTicksLeft(MatchState s, int player) { var g = s.Lattice; return player >= 0 && player < g.SweepCooldown.Length ? g.SweepCooldown[player] : 0; }

        // ---------------- Step ----------------

        internal static void Step(MatchState s, GameDefs d)
        {
            var g = s.Lattice;
            if (g.Plays.Length == 0) return;
            var r = d.lattice;
            for (int p = 0; p < g.Plays.Length; p++)
            {
                if (g.RecallCooldown[p] > 0) g.RecallCooldown[p]--;
                if (g.SweepCooldown[p] > 0) g.SweepCooldown[p]--;
            }
            for (int i = g.Raising.Count - 1; i >= 0; i--) Raise(s, d, g, i);
            for (int i = g.Echoes.Count - 1; i >= 0; i--) if (s.Tick >= g.Echoes[i].EndTick || Find(s, g.Echoes[i].Id) == null) { Fade(s, d, g.Echoes[i].Id); g.Echoes.RemoveAt(i); }
            Refresh(s, d);
            if (s.Tick % r.payEveryTicks == 0)
                for (int p = 0; p < g.Plays.Length; p++)
                {
                    if (g.Tiles[p] == 0) continue;
                    int pay = (int)((long)GoldFor(r, g.Tiles[p]) * 1000 * r.payEveryTicks / 600);
                    s.Players[p].Gold += pay;
                    g.GoldPaid[p] += pay;
                }
            if (s.Tick % r.mendEveryTicks == 0) Mend(s, d, r, g);
            for (int i = g.Turned.Count - 1; i >= 0; i--) TurnBack(s, g, i);
            for (int i = g.Beams.Count - 1; i >= 0; i--) Sweep(s, d, r, g, i);
        }

        // One tick of a Spire going up: the same health curve as a builder's site, without the builder.
        static void Raise(MatchState s, GameDefs d, LatticeState g, int index)
        {
            var b = Find(s, g.Raising[index]);
            if (b == null || b.Hp <= 0 || b.Complete) { g.Raising.RemoveAt(index); return; }
            var def = d.buildings[b.Def];
            int prev = Built(def, b.BuildProgress);
            b.BuildProgress++;
            if (b.BuildProgress < def.buildTicks) { b.Hp += Built(def, b.BuildProgress) - prev; return; }
            b.Complete = true;
            b.Hp += TownTech.MaxHp(s, d, b) - prev;
            g.Raising.RemoveAt(index);
            g.Version = int.MinValue;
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

        // An echo's time is up: it leaves the field and frees its tiles, and nobody is paid for it.
        static void Fade(MatchState s, GameDefs d, int id)
        {
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Id != id) continue;
                s.Occupancy.Clear(b, d.buildings[b.Def]);
                s.Buildings.RemoveAt(i);
                return;
            }
        }

        // Finished buildings inside mend; not the Spires that hold the Lattice up, and not echoes.
        static void Mend(MatchState s, GameDefs d, LatticeRules r, LatticeState g)
        {
            if (r.mendPercent <= 0) return;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (!b.Complete || b.Hp <= 0 || b.Def == g.SpireDef || b.Owner < 0 || b.Owner >= g.Plays.Length || g.Tiles[b.Owner] == 0) continue;
                if (!Covers(s, d, b) || IsEcho(d, b.Def)) continue;
                int max = TownTech.MaxHp(s, d, b);
                if (b.Hp < max) b.Hp = Math.Min(max, b.Hp + Math.Max(1, (int)((long)max * r.mendPercent / 100)));
            }
        }

        // ---------------- What the Lattice gives ----------------

        /// <summary>Milli-tiles added to the tower's reach inside its owner's Lattice.</summary>
        public static int RangeBonus(MatchState s, GameDefs d, Building b)
        {
            if (s.Lattice.Plays.Length == 0 || !Plays(s, b.Owner) || b.Def == s.Lattice.SpireDef || !Covers(s, d, b)) return 0;
            return (int)((long)d.buildings[b.Def].towerRange * d.lattice.towerRangePercent / 100);
        }

        /// <summary>A wave fighter just fielded: a shield, when it formed inside its town's Lattice.</summary>
        public static void Spawned(MatchState s, GameDefs d, Unit u)
        {
            if (s.Lattice.Plays.Length == 0 || d.lattice.shieldPercent <= 0 || !Covers(s, d, u.Owner, u.Pos.X / Geo.Tile, u.Pos.Y / Geo.Tile)) return;
            int hp = Math.Max(1, (int)((long)u.MaxHp * d.lattice.shieldPercent / 100));
            s.Lattice.Shields.Add(new LatticeShield { UnitId = u.Id, Hp = hp, Full = hp });
        }

        /// <summary>Takes this tick's damage out of the shields before it lands. Damage is by index into s.Units.</summary>
        public static void Soak(MatchState s, int[] damage)
        {
            var list = s.Lattice.Shields;
            for (int k = list.Count - 1; k >= 0; k--)
            {
                var sh = list[k];
                int at = -1;
                for (int i = 0; i < s.Units.Count && at < 0; i++) if (s.Units[i].Id == sh.UnitId) at = i;
                if (at < 0 || s.Units[at].Hp <= 0) { list.RemoveAt(k); continue; }
                if (damage[at] <= 0) continue;
                int take = Math.Min(damage[at], sh.Hp);
                damage[at] -= take;
                sh.Hp -= take;
                if (sh.Hp <= 0) list.RemoveAt(k);
            }
        }

        /// <summary>Health left on the unit's Lattice shield, 0 for none.</summary>
        public static int ShieldOf(MatchState s, int unitId)
        {
            var list = s.Lattice.Shields;
            for (int i = 0; i < list.Count; i++) if (list[i].UnitId == unitId) return list[i].Hp;
            return 0;
        }

        /// <summary>
        /// The index in s.Buildings of the enemy Spire a unit with nothing else to fight attacks, or -1: the nearest within
        /// reach that a straight chase can reach and, for a hero keeping clear of towers, not under one.
        /// </summary>
        public static int SpireTarget(MatchState s, GameDefs d, Unit u, UnitDef def, long reach, bool defending, List<int> avoid)
        {
            var g = s.Lattice;
            if (g.Plays.Length == 0 || defending || u.Owner < 0 || u.Owner >= g.Plays.Length) return -1;
            bool any = false;
            for (int p = 0; p < g.Plays.Length; p++) any |= g.Plays[p] && Sides.Hostile(s, u.Owner, p);
            if (!any) return -1;
            if (g.SpireDef < 0) g.SpireDef = SpireDef(d);
            long reachSq = reach * reach, rangeSq = (long)def.range * def.range, bestDist = 0;
            int best = -1;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Def != g.SpireDef || b.Hp <= 0 || !Sides.Hostile(s, b.Owner, u.Owner)) continue;
                var aim = MovementSystem.NearestPoint(d, b, u.Pos);
                long dist = Geo.DistSq(u.Pos, aim);
                if (dist > reachSq || (best >= 0 && (dist > bestDist || (dist == bestDist && b.Id > s.Buildings[best].Id)))) continue;
                if (avoid != null && HeroAi.UnderTower(s, d, avoid, aim)) continue;
                if (dist > rangeSq && !MovementSystem.ClearApproach(s, u.Pos, aim, def.range, b.Id)) continue;
                best = i; bestDist = dist;
            }
            return best;
        }

        /// <summary>Remembers where a town's tower or Spire fell, its newest lattice.maxFallen.</summary>
        internal static void Fell(MatchState s, GameDefs d, Building b)
        {
            var g = s.Lattice;
            if (g.Plays.Length == 0 || !Plays(s, b.Owner) || (b.Def != SpireDef(d) && EchoDef(d, b.Def) < 0)) return;
            for (int i = g.Fallen.Count - 1; i >= 0; i--)
                if (g.Fallen[i].Owner == b.Owner && g.Fallen[i].At.X == b.Origin.X && g.Fallen[i].At.Y == b.Origin.Y) g.Fallen.RemoveAt(i);
            g.Fallen.Add(new FallenTower { Owner = b.Owner, Def = b.Def, At = b.Origin, Lane = b.Lane });
            int mine = 0;
            for (int i = g.Fallen.Count - 1; i >= 0; i--) if (g.Fallen[i].Owner == b.Owner && ++mine > d.lattice.maxFallen) g.Fallen.RemoveAt(i);
        }

        // ---------------- Spire ----------------

        // On the map, no building, and not water or mesa.
        static bool OpenTile(MatchState s, int x, int y)
        {
            return s.Map.InBounds(x, y) && s.Occupancy.BuildingAt(new TilePos(x, y)) == 0 && !TerrainRules.IsBlocking(s.Map.At(x, y));
        }

        /// <summary>
        /// Whether the player may raise a Spire on the tile: inside its build zone or within lattice.linkTiles of one of
        /// its finished Spires, outside the enemy's zone, on buildable ground with open ground all round it (so it plugs no
        /// pass), nobody standing there, fewer than lattice.maxSpires, and the price in stock.
        /// </summary>
        public static LatticeResult CheckSpire(MatchState s, GameDefs d, int player, TilePos at)
        {
            if (!Plays(s, player) || SpireDef(d) < 0) return LatticeResult.NotYours;
            Groves.Ensure(s);
            var r = d.lattice;
            if (!s.Map.InBounds(at.X, at.Y)) return LatticeResult.OutOfMap;
            if (!Placement.InZone(s, d, player, at) && !NearSpire(s, d, player, at, r.linkTiles)) return LatticeResult.TooFar;
            for (int p = 0; p < s.Players.Length; p++)
                if (p != player && Sides.Hostile(s, p, player) && Placement.InZone(s, d, p, at)) return LatticeResult.EnemyBase;
            if (s.Occupancy.BuildingAt(at) != 0) return LatticeResult.Occupied;
            var t = s.Map.At(at.X, at.Y);
            if (t == Terrain.Forest || TerrainRules.Unbuildable(t)) return LatticeResult.WrongTerrain;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    if ((dx != 0 || dy != 0) && !OpenTile(s, at.X + dx, at.Y + dy)) return LatticeResult.Cramped;
            if (GrovesAndGalleries.AnyoneOn(s, at, 1, 1)) return LatticeResult.UnitInTheWay;
            if (SpireCount(s, d, player) >= r.maxSpires) return LatticeResult.TooMany;
            var pl = s.Players[player];
            if (pl.Wood < r.spire.costWood * 1000 || pl.Gold < r.spire.costGold * 1000) return LatticeResult.CannotAfford;
            return LatticeResult.Ok;
        }

        static bool NearSpire(MatchState s, GameDefs d, int player, TilePos at, int tiles)
        {
            var list = Spires(s, d, player);
            for (int i = 0; i < list.Count; i++)
            {
                long dx = list[i].Origin.X - at.X, dy = list[i].Origin.Y - at.Y;
                if (dx * dx + dy * dy <= (long)tiles * tiles) return true;
            }
            return false;
        }

        static void ApplySpire(MatchState s, GameDefs d, int player, TilePos at)
        {
            if (CheckSpire(s, d, player, at) != LatticeResult.Ok) return;
            var r = d.lattice;
            s.Players[player].Wood -= r.spire.costWood * 1000;
            s.Players[player].Gold -= r.spire.costGold * 1000;
            var b = new Building { Id = s.NextEntityId++, Owner = player, Def = SpireDef(d), Origin = at, Hp = 1 };
            s.Buildings.Add(b);
            s.Occupancy.Set(b, r.spire);
            s.Lattice.Raising.Add(b.Id);
            for (int i = s.Lattice.Fallen.Count - 1; i >= 0; i--)
            {
                var f = s.Lattice.Fallen[i];
                if (f.Owner == player && f.Def == b.Def && Math.Abs(f.At.X - at.X) <= 2 && Math.Abs(f.At.Y - at.Y) <= 2) s.Lattice.Fallen.RemoveAt(i);
            }
        }

        // ---------------- Recall ----------------

        /// <summary>The player's fallen tower whose footprint holds the tile, or null. Spires are never recalled.</summary>
        public static FallenTower FallenAt(MatchState s, GameDefs d, int player, TilePos at)
        {
            var list = s.Lattice.Fallen;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var f = list[i];
                if (f.Owner != player || EchoDef(d, f.Def) < 0) continue;
                var def = d.buildings[f.Def];
                if (at.X >= f.At.X && at.Y >= f.At.Y && at.X < f.At.X + def.width && at.Y < f.At.Y + def.height) return f;
            }
            return null;
        }

        /// <summary>Whether the player may call back the tower that fell over the tile: one of its own, inside its closed
        /// Lattice, the ground free and nobody on it, Recall ready and the gold in stock.</summary>
        public static LatticeResult CheckRecall(MatchState s, GameDefs d, int player, TilePos at)
        {
            if (!Plays(s, player)) return LatticeResult.NotYours;
            var r = d.lattice;
            if (s.Lattice.RecallCooldown[player] > 0) return LatticeResult.Cooling;
            if (Triangles(s, d, player) == 0) return LatticeResult.Open;
            var f = FallenAt(s, d, player, at);
            if (f == null) return LatticeResult.NothingFell;
            var def = d.buildings[f.Def];
            if (!Covers(s, d, player, f.At.X + def.width / 2, f.At.Y + def.height / 2)) return LatticeResult.TooFar;
            for (int y = f.At.Y; y < f.At.Y + def.height; y++)
                for (int x = f.At.X; x < f.At.X + def.width; x++)
                    if (!OpenTile(s, x, y)) return LatticeResult.Occupied;
            if (GrovesAndGalleries.AnyoneOn(s, f.At, def.width, def.height)) return LatticeResult.UnitInTheWay;
            if (s.Players[player].Gold < r.recallCostGold * 1000) return LatticeResult.CannotAfford;
            return LatticeResult.Ok;
        }

        static void ApplyRecall(MatchState s, GameDefs d, int player, TilePos at)
        {
            if (CheckRecall(s, d, player, at) != LatticeResult.Ok) return;
            var r = d.lattice;
            var f = FallenAt(s, d, player, at);
            s.Players[player].Gold -= r.recallCostGold * 1000;
            s.Lattice.RecallCooldown[player] = r.recallCooldownTicks;
            var b = new Building { Id = s.NextEntityId++, Owner = player, Def = EchoDef(d, f.Def), Origin = f.At, Complete = true, Lane = f.Lane };
            b.Hp = TownTech.MaxHp(s, d, b);
            s.Buildings.Add(b);
            s.Occupancy.Set(b, d.buildings[b.Def]);
            s.Lattice.Echoes.Add(new TowerEcho { Id = b.Id, EndTick = s.Tick + r.recallTicks });
        }

        // ---------------- The Sweep ----------------

        /// <summary>Whether the player may Sweep from the tile: a triangle closed, the tile near a lane (any tile on a map
        /// without lanes) and within lattice.sweepReachTiles of a finished Spire, the Sweep ready and the gold in stock.</summary>
        public static LatticeResult CheckSweep(MatchState s, GameDefs d, int player, TilePos at)
        {
            if (!Plays(s, player)) return LatticeResult.NotYours;
            var r = d.lattice;
            if (s.Lattice.SweepCooldown[player] > 0) return LatticeResult.Cooling;
            if (Triangles(s, d, player) == 0) return LatticeResult.Open;
            if (!s.Map.InBounds(at.X, at.Y)) return LatticeResult.OutOfMap;
            if (!NearSpire(s, d, player, at, r.sweepReachTiles)) return LatticeResult.TooFar;
            if (s.Map.Lanes.Length > 0 && LaneAt(s, player, at, out _) < 0) return LatticeResult.NoLane;
            if (s.Players[player].Gold < r.sweepCostGold * 1000) return LatticeResult.CannotAfford;
            return LatticeResult.Ok;
        }

        const int LaneReach = 4 * Geo.Tile;

        // The lane with a point nearest the tile (LaneReach at most), and how far along it from the player's end; -1 for none.
        static int LaneAt(MatchState s, int player, TilePos at, out long along)
        {
            along = 0;
            int best = -1;
            long bestSq = (long)LaneReach * LaneReach;
            var c = Geo.TileCenter(at);
            for (int l = 0; l < s.Map.Lanes.Length; l++)
            {
                if (s.Map.Lanes[l].Waypoints == null || s.Map.Lanes[l].Waypoints.Length < 2) continue;
                long len = SupplyLine.LaneLength(s, l);
                for (long a = 0; a <= len; a += Geo.Tile)
                {
                    long sq = Geo.DistSq(SupplyLine.PointAlong(s, player, l, a, out _), c);
                    if (sq < bestSq || (best < 0 && sq == bestSq)) { bestSq = sq; best = l; along = a; }
                }
            }
            return best;
        }

        static void ApplySweep(MatchState s, GameDefs d, int player, TilePos at)
        {
            if (CheckSweep(s, d, player, at) != LatticeResult.Ok) return;
            var r = d.lattice;
            s.Players[player].Gold -= r.sweepCostGold * 1000;
            s.Lattice.SweepCooldown[player] = r.sweepCooldownTicks;
            int lane = s.Map.Lanes.Length > 0 ? LaneAt(s, player, at, out long along) : NoLane(out along);
            s.Lattice.Beams.Add(new SweepBeam { Owner = player, Lane = lane, At = Geo.TileCenter(at), From = (int)along, StartTick = s.Tick + r.sweepWarningTicks });
        }

        static int NoLane(out long along) { along = 0; return -1; }

        /// <summary>Where the beam is this many milli-tiles past the point it was called on: along its lane, or straight for the enemy's hall.</summary>
        public static Vec2i BeamPoint(MatchState s, SweepBeam b, long run)
        {
            if (b.Lane >= 0)
            {
                // Beside the lane by as much as the picked spot was, so it runs through that spot.
                var mid = SupplyLine.PointAlong(s, b.Owner, b.Lane, b.From, out _);
                var at = SupplyLine.PointAlong(s, b.Owner, b.Lane, b.From + run, out _);
                return OnMap(s, at.X + b.At.X - mid.X, at.Y + b.At.Y - mid.Y);
            }
            var o = s.Map.TownHalls[Sides.Rival(s, b.Owner)];
            var hall = new Vec2i(o.X * Geo.Tile + 3 * Geo.Tile / 2, o.Y * Geo.Tile + 3 * Geo.Tile / 2);
            long len = HeroRoute.Isqrt(Geo.DistSq(b.At, hall));
            if (len == 0 || run >= len) return hall;
            return OnMap(s, (int)(b.At.X + (hall.X - b.At.X) * run / len), (int)(b.At.Y + (hall.Y - b.At.Y) * run / len));
        }

        static Vec2i OnMap(MatchState s, int x, int y)
        {
            return new Vec2i(Math.Max(0, Math.Min(s.Map.Width * Geo.Tile - 1, x)), Math.Max(0, Math.Min(s.Map.Height * Geo.Tile - 1, y)));
        }

        /// <summary>Where the beam is at this tick against the point it was called on, in milli-tiles: it starts half its length on the
        /// caster's side (and waits there while it is only announced) and ends half its length beyond.</summary>
        public static long BeamRun(LatticeRules r, SweepBeam b, int tick)
        {
            long t = Math.Max(0, Math.Min(r.sweepTicks, tick - b.StartTick));
            return t * r.sweepLengthTiles * Geo.Tile / r.sweepTicks - r.sweepLengthTiles * Geo.Tile / 2;
        }

        static void Sweep(MatchState s, GameDefs d, LatticeRules r, LatticeState g, int index)
        {
            var b = g.Beams[index];
            if (s.Tick < b.StartTick) return;
            if (s.Tick > b.StartTick + r.sweepTicks) { g.Beams.RemoveAt(index); return; }
            var at = BeamPoint(s, b, BeamRun(r, b, s.Tick));
            long wide = (long)r.sweepHalfWidth * r.sweepHalfWidth;
            for (int i = 0; i < s.Units.Count && b.Turned < r.sweepMax; i++)
            {
                var u = s.Units[i];
                if (!WaveFighter(s, u) || !Sides.Hostile(s, u.Owner, b.Owner) || Geo.DistSq(u.Pos, at) > wide) continue;
                g.Turned.Add(new TurnedFighter { UnitId = u.Id, From = u.Owner, EndTick = s.Tick + r.sweepTurnTicks });
                SetSide(u, b.Owner);
                b.Turned++;
            }
        }

        /// <summary>A living fighter of its town's board: no hero, no hired hand, no monster, nobody already turned.</summary>
        public static bool WaveFighter(MatchState s, Unit u)
        {
            if (u.IsHero || u.Hp <= 0 || u.Owner < 0 || u.Owner >= s.Players.Length) return false;
            var slots = s.Players[u.Owner].SlotUnitId;
            return u.Slot >= 0 && u.Slot < slots.Length && slots[u.Slot] == u.Id;
        }

        static void SetSide(Unit u, int owner) { u.Owner = owner; u.TargetEntityId = 0; u.Blocker = 0; }

        // A turned fighter keeps its place on its own town's board, so that town fields no second one for it.
        static void TurnBack(MatchState s, LatticeState g, int index)
        {
            var t = g.Turned[index];
            Unit u = null;
            for (int i = 0; i < s.Units.Count && u == null; i++) if (s.Units[i].Id == t.UnitId) u = s.Units[i];
            if (u != null && s.Tick < t.EndTick) return;
            if (u != null) SetSide(u, t.From);
            g.Turned.RemoveAt(index);
        }

        // ---------------- Commands, checksum, validation ----------------

        internal static bool Apply(MatchState s, GameDefs d, Command c)
        {
            switch (c)
            {
                case RaiseSpire m: if (d.lattice != null) ApplySpire(s, d, c.Player, m.At); return true;
                case RecallTower k: if (d.lattice != null) ApplyRecall(s, d, c.Player, k.At); return true;
                case SweepLane w: if (d.lattice != null) ApplySweep(s, d, c.Player, w.At); return true;
            }
            return false;
        }

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            var g = s.Lattice;
            if (g.Plays.Length == 0) return;
            h.Add(g.Plays.Length);
            for (int p = 0; p < g.Plays.Length; p++) { h.Add(g.Plays[p]); h.Add(g.RecallCooldown[p]); h.Add(g.SweepCooldown[p]); h.Add(g.GoldPaid[p]); }
            h.Add(g.Raising.Count);
            for (int i = 0; i < g.Raising.Count; i++) h.Add(g.Raising[i]);
            h.Add(g.Fallen.Count);
            for (int i = 0; i < g.Fallen.Count; i++) { var f = g.Fallen[i]; h.Add(f.Owner); h.Add(f.Def); h.Add(f.At.X); h.Add(f.At.Y); h.Add(f.Lane); }
            h.Add(g.Echoes.Count);
            for (int i = 0; i < g.Echoes.Count; i++) { h.Add(g.Echoes[i].Id); h.Add(g.Echoes[i].EndTick); }
            h.Add(g.Shields.Count);
            for (int i = 0; i < g.Shields.Count; i++) { h.Add(g.Shields[i].UnitId); h.Add(g.Shields[i].Hp); h.Add(g.Shields[i].Full); }
            h.Add(g.Beams.Count);
            for (int i = 0; i < g.Beams.Count; i++) { var b = g.Beams[i]; h.Add(b.Owner); h.Add(b.Lane); h.Add(b.StartTick); h.Add(b.Turned); h.Add(b.At.X); h.Add(b.At.Y); h.Add(b.From); }
            h.Add(g.Turned.Count);
            for (int i = 0; i < g.Turned.Count; i++) { h.Add(g.Turned[i].UnitId); h.Add(g.Turned[i].From); h.Add(g.Turned[i].EndTick); }
        }

        internal static void Validate(GameDefs d, List<string> errors)
        {
            var r = d.lattice;
            if (r == null) return;
            if (string.IsNullOrEmpty(r.race) || RaceSystem.Index(d, r.race) < 0) errors.Add("lattice.race '" + r.race + "' is not a race");
            if (string.IsNullOrEmpty(r.name) || string.IsNullOrEmpty(r.cardText) || string.IsNullOrEmpty(r.recallName) || string.IsNullOrEmpty(r.sweepName)) errors.Add("lattice needs name, cardText, recallName and sweepName");
            if (r.spire == null || string.IsNullOrEmpty(r.spire.id)) { errors.Add("lattice.spire is missing"); return; }
            if (r.spire.width != 1 || r.spire.height != 1 || !r.spire.prebuilt || r.spire.hp < 1 || r.spire.buildTicks < 1 || r.spire.costWood < 0 || r.spire.costGold < 0 || r.spire.towerDamage != 0)
                errors.Add("lattice.spire must be a prebuilt, unarmed 1x1 building with health, build time and no negative cost");
            if (d.buildings != null)
                for (int i = 0; i < d.buildings.Count; i++)
                    if (d.buildings[i] != null && d.buildings[i].id == r.spire.id && !ReferenceEquals(d.buildings[i], r.spire)) errors.Add("lattice.spire id '" + r.spire.id + "' is already a building");
            if (r.maxSpires < 3 || r.maxSpires > 12) errors.Add("lattice.maxSpires must be 3 to 12");
            if (r.linkTiles < 3 || r.minAreaTiles < 1 || 2 * r.minAreaTiles > r.linkTiles * r.linkTiles * 86 / 100) errors.Add("lattice.linkTiles must be at least 3 and minAreaTiles 1 to what three linked Spires can hold");
            if (r.goldPer100TilesPerMinute < 0 || r.maxGoldPerMinute < 0 || r.payEveryTicks < 1) errors.Add("lattice gold must not be negative and payEveryTicks at least 1");
            if (r.mendPercent < 0 || r.mendPercent > 100 || r.mendEveryTicks < 1) errors.Add("lattice.mendPercent must be 0 to 100 and mendEveryTicks at least 1");
            if (r.towerRangePercent < 0 || r.towerRangePercent > 100 || r.shieldPercent < 0 || r.shieldPercent > 100) errors.Add("lattice.towerRangePercent and shieldPercent must be 0 to 100");
            if (r.recallTicks < 1 || r.recallHpPercent < 1 || r.recallHpPercent > 100 || r.recallCooldownTicks < 1 || r.recallCostGold < 0 || r.maxFallen < 1)
                errors.Add("lattice recall: ticks, cooldown and maxFallen at least 1, health percent 1..100, cost not negative");
            if (r.sweepReachTiles < 1 || r.sweepWarningTicks < 0 || r.sweepTicks < 1 || r.sweepLengthTiles < 1 || r.sweepHalfWidth < 1 || r.sweepMax < 1 || r.sweepTurnTicks < 1 || r.sweepCooldownTicks < 1 || r.sweepCostGold < 0)
                errors.Add("lattice sweep: reach, ticks, length, width, most, turn ticks and cooldown at least 1, warning and cost not negative");
            if (r.botSpires < 0 || r.botReserveGold < 0 || r.botRecallEnemyTiles < 1 || r.botSweepEnemies < 1) errors.Add("lattice bot numbers must not be negative (botRecallEnemyTiles and botSweepEnemies at least 1)");
        }
    }
}
