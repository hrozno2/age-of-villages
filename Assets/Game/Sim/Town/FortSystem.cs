using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>Town-wall round numbers, the "fort" block of defs.json. A missing or empty block turns the round off.</summary>
    [Serializable]
    public class FortRules
    {
        /// <summary>The Town Wall's levels, 1 first: price, hall tier, upgrade ticks and each section's health.</summary>
        public List<WallLevelDef> wallLevels;
        /// <summary>Ticks between two sections rising; percent of the levels' price a full repair costs.</summary>
        public int raiseTicksPerSection, repairPercent;
        /// <summary>Balance3: while the whole Town Wall stands, the hall and the inner lane towers take this percent of
        /// the damage dealt to them, fading from High noon (100 or 0: no shield); each fallen section gives back its share.</summary>
        public int wallShieldPercent;
        /// <summary>How many times each lane gate grows by the ring tiles touching it (0 keeps single-tile gates).</summary>
        public int gateWidenTiles;
        /// <summary>Wall-edge round: the Town Wall's preset outline at the town's outer edge, wallGap tiles out from the
        /// hall's edge with its corner cut by wallChamfer, and a road gate toward each near holding of tier 1 to
        /// wallRoadGateTier (BotWalls.TownWallOutline). 0 falls back to the walls block's botRingGap / botChamfer.</summary>
        public int wallGap, wallChamfer, wallRoadGateTier;
        /// <summary>The level from which units and turrets inside take cover, and from which the walkway gives towers range.</summary>
        public int coverLevel, walkwayLevel;
        /// <summary>The watchtower family: capped per town, and stronger by the two percents (Badlands only).</summary>
        public List<string> towerIds;
        public int towerCap, towerHpPercent, towerDamagePercent;
        /// <summary>The guard turret a fortified camp gets, and the Outpost; both defs are in <see cref="buildings"/>.</summary>
        public string guardId, outpostId;
        public List<BuildingDef> buildings;
        public int fortifyCostWood, fortifyCostGold, fortifyHpPercent;
        public int outpostCap, outpostReachTiles, outpostAlertTiles, outpostAlertCooldownTicks;
        /// <summary>Hauler escorts: the building they need, their wage, the damage they deal a raider, a hit hauler's down time.</summary>
        public string escortBuilding;
        public int escortGoldPerMinute, escortDamage, escortDownPercent;
        // The bot (BotWalls, BotHoldings).
        public int botWallStartTicks, botWallReserveWood, botWallReserveGold;
        public string botFocus;
        public int botFocusLevel, botOtherPercent, botOtherTier, botOutposts, botOutpostFromTicks, botEscortDrops, botReserveWood, botReserveGold;
    }

    [Serializable]
    public class WallLevelDef
    {
        public string name, text;
        public int costWood, costGold, hallTier, ticks, sectionHp;
    }

    public enum FortResult : byte { Ok, Unavailable, Unknown, NotOwned, HasWall, NoWall, MaxLevel, NeedsTier, Busy, CannotAfford, NothingToRepair, NotACamp, Fortified, NoRoom, NeedsBuilding }

    public enum FortEventKind : byte { WallBought, WallUp, WallUpgraded, WallBreached, WallRepaired, Fortified, RaidersNear }

    /// <summary>A town-wall round event for the feed: RaidersNear carries the outpost (BuildingId) and the raider's tile.</summary>
    public struct FortEvent
    {
        public int Tick, Player, BuildingId, X, Y, Level;
        public FortEventKind Kind;
    }

    /// <summary>One town's wall, escorts and tallies.</summary>
    public sealed class FortSide
    {
        /// <summary>The Town Wall's level, 0 before it is bought.</summary>
        public int Level;
        /// <summary>The level being built up to (Level + 1) and the ticks left; 0 when idle.</summary>
        public int Pending, JobTicks;
        /// <summary>The ring worked out at purchase: gates first, then walls nearest a gate first.</summary>
        public List<TilePos> Ring = new List<TilePos>();
        public List<bool> Gate = new List<bool>();
        /// <summary>Ring index of the next section to raise (Ring.Count when every section is up), and ticks to it.</summary>
        public int Raise, RaiseTimer;
        /// <summary>Standing sections at the last step, and sections lost so far.</summary>
        public int Sections, Lost;
        /// <summary>Wall-edge round: breaches, ring tiles already passed by the raising that stand empty (a fallen section,
        /// or the spot of a fallen building the line ran through). A tile another building holds is part of the line.</summary>
        public int Gaps;
        /// <summary>Land round: the hall tier whose edge the ring follows; 0 before the wall is bought.</summary>
        public int RingTier;
        /// <summary>Land round: the ring going up further out while the old one stands (NextTier above 0), in Ring's order.
        /// When its last section is up it becomes the ring and the old one comes down.</summary>
        public int NextTier, NextRaise;
        public List<TilePos> NextRing = new List<TilePos>();
        public List<bool> NextGate = new List<bool>();
        /// <summary>Hauler escorts on, and their wage carried between ticks (milli-gold x 600).</summary>
        public bool Escorts;
        public int EscortRemainder;
        public int Fortifies, EscortHits;
    }

    /// <summary>The town-wall round's state; everything but the derived lookups is in the checksum.</summary>
    public sealed class FortState
    {
        public FortSide[] Sides = { new FortSide(), new FortSide() };
        /// <summary>Ids of fortified camps and Depots, in order fortified.</summary>
        public List<int> Fortified = new List<int>();
        /// <summary>Per outpost id: the first tick it may raise its next alert.</summary>
        public List<int> AlertIds = new List<int>(), AlertNext = new List<int>();
        /// <summary>Recent events, bounded like ShopState.Events: event n is Events[n - Dropped] while n >= Dropped.</summary>
        public List<FortEvent> Events = new List<FortEvent>();
        public int Dropped;
        /// <summary>The wall lines no building may cover, per side and town size (FortSystem.WallLine); worked out again after a load.</summary>
        [NotSaved] internal HashSet<int>[] Lines;
        /// <summary>The core game: per side, the tiles inside its wall's line (FortSystem.InsideWall); worked out again after a load.</summary>
        [NotSaved] internal bool[][] Inside;
        public const int Keep = 128;
        public int Total => Dropped + Events.Count;

        public void Add(FortEvent e)
        {
            Events.Add(e);
            if (Events.Count < 2 * Keep) return;
            Events.RemoveRange(0, Events.Count - Keep);
            Dropped += Keep;
        }
    }

    /// <summary>
    /// Town-wall round (Badlands only). The Town Wall: one purchase at the hall (BuyTownWall) raises a premade ring of
    /// wall sections round the town, with gates where the lanes leave it, one section every raiseTicksPerSection; a tile
    /// a building already holds is left to that building, and a tile a unit stands on waits. Levels (UpgradeTownWall)
    /// give every section more health plus one benefit each (cover inside from coverLevel, the walkway's tower range
    /// from walkwayLevel); RepairTownWall heals every section and raises the lost ones again for a share of the price.
    /// The sections are the walls round's wall and gate pieces, so routing, siege and cover work as for placed walls.
    /// Outside the town: FortifyBuilding gives a camp or Depot more health and a guard post; Outposts (placed near
    /// resource points) shoot and raise RaidersNear; SetHaulerEscort sends a deputy with every hauler for a wage, who
    /// shoots back at whoever hits it. Watchtowers are capped per town and stronger.
    /// </summary>
    public static class FortSystem
    {
        /// <summary>How many turrets a town may build: more in the core game, with its many soldiers.</summary>
        public static int TowerCap(MatchState s, GameDefs d) { return Stream.On(s) ? d.houseRules.stream.towerCap : d.fort.towerCap; }
        const int TicksPerMinute = 600;

        /// <summary>True on Badlands with a fort block and the walls round's pieces.</summary>
        public static bool Active(MatchState s, GameDefs d)
        {
            return s.Map.Layout == MapLayout.Badlands && d.fort != null && d.fort.wallLevels != null && d.fort.wallLevels.Count > 0 && Walls.Active(s);
        }

        public static FortSide Side(MatchState s, int player)
        {
            return s.Fort != null && player >= 0 && player < s.Fort.Sides.Length ? s.Fort.Sides[player] : null;
        }

        public static int WallLevel(MatchState s, int player) { var f = Side(s, player); return f == null ? 0 : f.Level; }

        public static int MaxLevel(GameDefs d) { return d.fort != null && d.fort.wallLevels != null ? d.fort.wallLevels.Count : 0; }

        internal static void Init(MatchState s, GameDefs d)
        {
            if (!Active(s, d) || d.fort.buildings == null) return;
            foreach (var b in d.fort.buildings)
                if (b != null && DefIndex.Building(d, b.id) < 0) d.buildings.Add(b);
        }

        // ---------------- Queries ----------------

        public static int GuardDef(GameDefs d) { return d.fort == null ? -1 : DefIndex.Building(d, d.fort.guardId); }

        public static int OutpostDef(GameDefs d) { return d.fort == null ? -1 : DefIndex.Building(d, d.fort.outpostId); }

        /// <summary>A watchtower, Gatling or Sharpshooter tower: capped and strengthened on Badlands.</summary>
        public static bool IsCappedTower(MatchState s, GameDefs d, int def)
        {
            return Active(s, d) && d.fort.towerIds != null && def >= 0 && def < d.buildings.Count && d.fort.towerIds.Contains(d.buildings[def].id);
        }

        public static bool IsFortified(MatchState s, int buildingId) { return s.Fort != null && s.Fort.Fortified.Contains(buildingId); }

        /// <summary>Towers of the capped family the player has, sites included.</summary>
        public static int Towers(MatchState s, GameDefs d, int player)
        {
            int n = 0;
            foreach (var b in s.Buildings) if (b.Owner == player && b.Hp > 0 && IsCappedTower(s, d, b.Def)) n++;
            return n;
        }

        public static int Outposts(MatchState s, GameDefs d, int player)
        {
            int def = OutpostDef(d), n = 0;
            if (def < 0) return 0;
            foreach (var b in s.Buildings) if (b.Owner == player && b.Hp > 0 && b.Def == def) n++;
            return n;
        }

        /// <summary>A section's full health at the player's level; 0 without a Town Wall.</summary>
        public static int SectionHp(GameDefs d, int level)
        {
            if (level <= 0 || d.fort == null || d.fort.wallLevels == null) return 0;
            return d.fort.wallLevels[Math.Min(level, d.fort.wallLevels.Count) - 1].sectionHp;
        }

        /// <summary>The full health of a Town Wall section (the owner's level), else 0: TownTech.MaxHp uses it.</summary>
        public static int SectionMaxHp(MatchState s, GameDefs d, Building b)
        {
            if (!Walls.IsPieceDef(s, b.Def)) return 0;
            return SectionHp(d, WallLevel(s, b.Owner));
        }

        /// <summary>Extra health percent: a fortified camp's, or a capped tower's on Badlands.</summary>
        public static int HpPercent(MatchState s, GameDefs d, Building b)
        {
            if (d.fort == null || s.Fort == null) return 0;
            if (IsCappedTower(s, d, b.Def)) return d.fort.towerHpPercent;
            if (IsFortified(s, b.Id)) return d.fort.fortifyHpPercent;
            return 0;
        }

        /// <summary>Extra damage percent of a capped tower on Badlands.</summary>
        public static int TowerDamagePercent(MatchState s, GameDefs d, Building b)
        {
            return IsCappedTower(s, d, b.Def) ? d.fort.towerDamagePercent : 0;
        }

        /// <summary>Whether cover inside the ring applies for this player: always with placed walls (no Town Wall), else from coverLevel.</summary>
        public static bool CoverOn(MatchState s, GameDefs d, int player)
        {
            int level = WallLevel(s, player);
            return level == 0 || d.fort == null || level >= d.fort.coverLevel;
        }

        /// <summary>Whether the walkway's tower range applies: always with placed walls, else from walkwayLevel.</summary>
        public static bool WalkwayOn(MatchState s, GameDefs d, int player)
        {
            int level = WallLevel(s, player);
            return level == 0 || d.fort == null || level >= d.fort.walkwayLevel;
        }

        /// <summary>The Town Wall's price for this level (1-based).</summary>
        public static TechPrice LevelPrice(GameDefs d, int level)
        {
            if (level <= 0 || level > MaxLevel(d)) return new TechPrice();
            var l = d.fort.wallLevels[level - 1];
            return new TechPrice { Wood = l.costWood, Gold = l.costGold, Ticks = l.ticks };
        }

        // ---------------- Checks ----------------

        public static FortResult CheckBuy(MatchState s, GameDefs d, int player)
        {
            var f = Side(s, player);
            if (!Active(s, d) || f == null) return FortResult.Unavailable;
            if (f.Level > 0) return FortResult.HasWall;
            var price = LevelPrice(d, 1);
            if (TownTech.HallTier(s, player) < d.fort.wallLevels[0].hallTier) return FortResult.NeedsTier;
            return Affords(s, d, player, price) ? FortResult.Ok : FortResult.CannotAfford;
        }

        public static FortResult CheckUpgrade(MatchState s, GameDefs d, int player)
        {
            var f = Side(s, player);
            if (!Active(s, d) || f == null) return FortResult.Unavailable;
            if (f.Level == 0) return FortResult.NoWall;
            if (f.Level >= MaxLevel(d)) return FortResult.MaxLevel;
            if (f.Pending != 0 || f.NextTier != 0) return FortResult.Busy;
            if (TownTech.HallTier(s, player) < d.fort.wallLevels[f.Level].hallTier) return FortResult.NeedsTier;
            return Affords(s, d, player, LevelPrice(d, f.Level + 1)) ? FortResult.Ok : FortResult.CannotAfford;
        }

        /// <summary>What a repair costs now: repairPercent of the levels' price, times the share of the ring's health missing.</summary>
        public static TechPrice RepairPrice(MatchState s, GameDefs d, int player)
        {
            var f = Side(s, player);
            if (!Active(s, d) || f == null || f.Level == 0 || f.Ring.Count == 0) return new TechPrice();
            long full = (long)f.Ring.Count * SectionHp(d, f.Level), missing = Missing(s, d, player, f);
            if (missing <= 0 || full <= 0) return new TechPrice();
            long wood = 0, gold = 0;
            for (int l = 1; l <= f.Level; l++) { wood += d.fort.wallLevels[l - 1].costWood; gold += d.fort.wallLevels[l - 1].costGold; }
            long div = full * 100 * 100 / (100 - StreamPlaces.RepairPercent(s, d, player)); // the core game: Repair Crews make repairs cheaper
            return new TechPrice
            {
                Wood = (int)((wood * d.fort.repairPercent * missing + div - 1) / div),
                Gold = (int)((gold * d.fort.repairPercent * missing + div - 1) / div),
            };
        }

        public static FortResult CheckRepair(MatchState s, GameDefs d, int player)
        {
            var f = Side(s, player);
            if (!Active(s, d) || f == null) return FortResult.Unavailable;
            if (f.Level == 0) return FortResult.NoWall;
            if (Missing(s, d, player, f) <= 0) return FortResult.NothingToRepair;
            if (Stream.On(s) && s.HouseRules.WallWait[player] > 0) return FortResult.Busy; // the core game: a broken wall stays open for a while
            return Affords(s, d, player, RepairPrice(s, d, player)) ? FortResult.Ok : FortResult.CannotAfford;
        }

        /// <summary>Health the ring is short of: damage on standing sections, plus full health per lost section.</summary>
        public static long Missing(MatchState s, GameDefs d, int player, FortSide f)
        {
            int hp = SectionHp(d, f.Level);
            long missing = 0;
            for (int i = 0; i < f.Ring.Count; i++)
            {
                var b = BuildingOn(s, f.Ring[i]);
                if (b == null) { if (i < f.Raise) missing += hp; continue; } // those not raised yet are paid for
                if (b.Owner == player && Walls.IsPieceDef(s, b.Def) && b.Hp < hp) missing += hp - b.Hp;
            }
            return missing;
        }

        public static FortResult CheckFortify(MatchState s, GameDefs d, int player, int buildingId)
        {
            if (!Active(s, d) || Stream.On(s)) return FortResult.Unavailable; // the core game has no fortified camps
            var b = Find(s, buildingId);
            if (b == null) return FortResult.Unknown;
            if (b.Owner != player) return FortResult.NotOwned;
            if (!Gathering.IsGatherBuilding(d, b.Def) || !b.Complete) return FortResult.NotACamp;
            if (IsFortified(s, b.Id)) return FortResult.Fortified;
            if (GuardDef(d) < 0 || !GuardSpot(s, d, b, out _)) return FortResult.NoRoom;
            var p = s.Players[player];
            if (p.Wood < d.fort.fortifyCostWood * 1000L || p.Gold < d.fort.fortifyCostGold * 1000L) return FortResult.CannotAfford;
            return FortResult.Ok;
        }

        public static FortResult CheckEscort(MatchState s, GameDefs d, int player, bool on)
        {
            if (!Active(s, d) || Side(s, player) == null) return FortResult.Unavailable;
            if (!on) return FortResult.Ok;
            return HasEscortBuilding(s, d, player) ? FortResult.Ok : FortResult.NeedsBuilding;
        }

        /// <summary>The Placement checks of the round: the tower cap, and where an Outpost may stand. Ok for anything else.</summary>
        public static PlacementResult CheckPlace(MatchState s, GameDefs d, int player, int def, TilePos origin)
        {
            if (!Active(s, d)) return PlacementResult.Ok;
            if (OnWallLine(s, d, player, def, origin)) return PlacementResult.OnWallLine;
            // A tutorial mission has no tower limit: a player who built towers in the wrong places can still build the one it shows.
            if (IsCappedTower(s, d, def) && !TrainingSystem.On(s) && Towers(s, d, player) >= TowerCap(s, d)) return PlacementResult.TowerCap;
            if (def != OutpostDef(d)) return PlacementResult.Ok;
            if (Outposts(s, d, player) >= Outworks.Cap(s, d, player)) return PlacementResult.OutpostCap;
            if (Placement.Reserved(s, d, player, origin)) return PlacementResult.OutpostInTown;
            if (Gathering.InOthersZone(s, d, player, origin)) return PlacementResult.EnemyBase;
            int r = d.fort.outpostReachTiles;
            foreach (var p in s.Map.ResourcePoints ?? new ResourcePoint[0])
                if (Math.Abs(p.Pos.X - origin.X) <= r && Math.Abs(p.Pos.Y - origin.Y) <= r) return PlacementResult.Ok;
            if (Land.On(s)) // land round: or by a Lumber camp of one's own, wherever that stands
                foreach (var c in s.Buildings)
                    if (c.Owner == player && c.Hp > 0 && Gathering.CampResource(d, c.Def) == Resource.Wood && Math.Abs(Gathering.Centre(d, c).X - Geo.TileCenter(origin).X) <= r * Geo.Tile && Math.Abs(Gathering.Centre(d, c).Y - Geo.TileCenter(origin).Y) <= r * Geo.Tile) return PlacementResult.Ok;
            return PlacementResult.NeedsPoint;
        }

        /// <summary>
        /// Glue round: whether a building of this def at origin would cover a tile of the player's Town Wall outline
        /// (the wall would take it in as a section). Wall pieces themselves may go there. False off Badlands.
        /// </summary>
        public static bool OnWallLine(MatchState s, GameDefs d, int player, int def, TilePos origin)
        {
            if (!Active(s, d) || def < 0 || def >= d.buildings.Count || Walls.IsPieceDef(s, def) || player < 0 || player >= s.Players.Length) return false;
            // Land round: the line of the wall as it stands (or would be bought now), and those it moves out to later.
            var f = Side(s, player);
            int first = f != null && f.RingTier > 0 ? f.RingTier : TownGrowth.WallStep(s, d, player), last = TownGrowth.Tiers(s, d);
            var b = d.buildings[def];
            for (int y = origin.Y; y < origin.Y + b.height; y++)
                for (int x = origin.X; x < origin.X + b.width; x++)
                    for (int t = first; t <= last; t++) if (WallLine(s, d, player, t).Contains(y * s.Map.Width + x)) return true;
            return false;
        }

        // The outline depends only on the map and the defs, so each side's line is worked out once per match and size.
        static HashSet<int> WallLine(MatchState s, GameDefs d, int player, int tier)
        {
            int tiers = TownGrowth.Tiers(s, d), k = player * tiers + tier - 1;
            var lines = s.Fort.Lines;
            if (lines == null || lines.Length != s.Players.Length * tiers) lines = s.Fort.Lines = new HashSet<int>[s.Players.Length * tiers];
            if (lines[k] != null) return lines[k];
            var set = new HashSet<int>();
            var f = Side(s, player);
            if (f != null && f.RingTier == tier) foreach (var t in f.Ring) set.Add(t.Y * s.Map.Width + t.X); // the wall as it stands: an older save's keeps its line
            else foreach (var kv in BotWalls.TownWallOutline(s, d, player, tier)) set.Add(kv.Key.Y * s.Map.Width + kv.Key.X);
            return lines[k] = set;
        }

        /// <summary>The core game: which tiles lie inside the player's wall line, by tile index: what a walk from the hall
        /// reaches without crossing it. Null outside the core game and off Badlands.</summary>
        internal static bool[] InsideWall(MatchState s, GameDefs d, int player)
        {
            if (player < 0 || player >= s.Players.Length || !Stream.On(s) || !Active(s, d)) return null;
            var all = s.Fort.Inside;
            if (all == null || all.Length != s.Players.Length) all = s.Fort.Inside = new bool[s.Players.Length][];
            if (all[player] != null) return all[player];
            return all[player] = Within(s.Map, s.Map.TownHalls[player], WallLine(s, d, player, TownGrowth.Tiers(s, d)));
        }

        /// <summary>The tiles a walk from the hall reaches without crossing the line, by tile index.</summary>
        internal static bool[] Within(MapDef map, TilePos hall, HashSet<int> line)
        {
            var inside = new bool[map.Width * map.Height];
            var open = new Stack<TilePos>();
            open.Push(hall);
            while (open.Count > 0)
            {
                var t = open.Pop();
                int i = t.Y * map.Width + t.X;
                if (!map.InBounds(t.X, t.Y) || inside[i] || line.Contains(i)) continue;
                inside[i] = true;
                for (int k = 0; k < 4; k++) open.Push(new TilePos(t.X + Placement.Dx[k], t.Y + Placement.Dy[k]));
            }
            return inside;
        }

        /// <summary>An Outpost is placed by the resource points, not inside the build zone.</summary>
        public static bool SkipsZone(MatchState s, GameDefs d, int def) { return Active(s, d) && def >= 0 && def == OutpostDef(d); }

        // ---------------- Commands ----------------

        internal static bool Apply(MatchState s, GameDefs d, Command c)
        {
            switch (c)
            {
                case BuyTownWall _: Buy(s, d, c.Player); return true;
                case UpgradeTownWall _: Upgrade(s, d, c.Player); return true;
                case RepairTownWall _: Repair(s, d, c.Player); return true;
                case FortifyBuilding fb: Fortify(s, d, c.Player, fb.BuildingId); return true;
                case SetHaulerEscort e:
                    if (CheckEscort(s, d, c.Player, e.On) == FortResult.Ok) Side(s, c.Player).Escorts = e.On;
                    return true;
                default: return false;
            }
        }

        static void Buy(MatchState s, GameDefs d, int player)
        {
            if (CheckBuy(s, d, player) != FortResult.Ok) return;
            var f = Side(s, player);
            Pay(s, d, player, LevelPrice(d, 1));
            f.Level = 1;
            f.RingTier = TownGrowth.WallStep(s, d, player);
            Plan(s, d, player, f.RingTier, f.Ring, f.Gate);
            f.Raise = 0; f.RaiseTimer = 0;
            // A wall piece already standing (an older save's hand-built one) becomes a section: never above its health.
            ClampPieces(s, d, player, SectionHp(d, 1));
            Event(s, FortEventKind.WallBought, player, 0, new TilePos(0, 0), 1);
        }

        // The wall's line for a town of this tier, with its gates widened.
        static void Plan(MatchState s, GameDefs d, int player, int tier, List<TilePos> ring, List<bool> gate)
        {
            ring.Clear(); gate.Clear();
            foreach (var kv in BotWalls.TownWallOutline(s, d, player, tier))
            {
                ring.Add(kv.Key);
                gate.Add(kv.Value);
            }
            // Each lane gate is widened by fort.gateWidenTiles ring tiles that touch it (edge or corner), so waves file out.
            for (int pass = 0; pass < d.fort.gateWidenTiles; pass++)
            {
                var widen = new List<int>();
                for (int i = 0; i < ring.Count; i++)
                {
                    if (gate[i]) continue;
                    for (int j = 0; j < ring.Count; j++)
                        if (gate[j] && Math.Abs(ring[i].X - ring[j].X) <= 1 && Math.Abs(ring[i].Y - ring[j].Y) <= 1) { widen.Add(i); break; }
                }
                foreach (int i in widen) gate[i] = true;
            }
        }

        // Land round: the town has grown since this wall was planned, so a wall goes up at the new edge, section by section.
        static void StartMove(MatchState s, GameDefs d, int player, FortSide f)
        {
            int tier = TownGrowth.Step(s, d, player);
            if (f.NextTier != 0 || tier <= f.RingTier || TownGrowth.Reach(s, d, tier) <= TownGrowth.Reach(s, d, f.RingTier)) return;
            f.NextTier = tier; f.NextRaise = 0; f.RaiseTimer = 0;
            Plan(s, d, player, tier, f.NextRing, f.NextGate);
        }

        // The last section at the new edge is up: it is the wall now, and the old ring comes down, its ground free again.
        static void FinishMove(MatchState s, GameDefs d, int player, FortSide f)
        {
            var old = new HashSet<int>();
            foreach (var t in f.Ring) old.Add(t.Y * s.Map.Width + t.X);
            foreach (var t in f.NextRing) old.Remove(t.Y * s.Map.Width + t.X);
            int kept = 0;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner != player || !Walls.IsPieceDef(s, b.Def) || !old.Contains(b.Origin.Y * s.Map.Width + b.Origin.X)) { s.Buildings[kept++] = b; continue; }
                s.Occupancy.Clear(b, d.buildings[b.Def]);
            }
            s.Buildings.RemoveRange(kept, s.Buildings.Count - kept);
            f.Ring.Clear(); f.Ring.AddRange(f.NextRing);
            f.Gate.Clear(); f.Gate.AddRange(f.NextGate);
            f.NextRing.Clear(); f.NextGate.Clear();
            f.RingTier = f.NextTier; f.Raise = f.Ring.Count;
            f.NextTier = 0; f.NextRaise = 0; f.RaiseTimer = 0;
            f.Sections = Standing(s, player, f);
            Event(s, FortEventKind.WallUp, player, 0, new TilePos(0, 0), f.Level);
        }

        // The ring's own pieces standing (soak round two: a piece off the ring is not part of the wall).
        static int Standing(MatchState s, int player, FortSide f)
        {
            int sections = 0;
            for (int i = 0; i < f.Ring.Count; i++) { var on = BuildingOn(s, f.Ring[i]); if (on != null && on.Owner == player && on.Hp > 0 && Walls.IsPieceDef(s, on.Def)) sections++; }
            return sections;
        }

        /// <summary>The final battle's city: the whole Town Wall standing at this level, paid for by nobody.</summary>
        public static void RaiseAll(MatchState s, GameDefs d, int player, int level)
        {
            if (!Active(s, d) || Side(s, player) == null) return;
            var p = s.Players[player];
            int wood = p.Wood, gold = p.Gold;
            p.Wood = p.Gold = 100000 * 1000;
            Buy(s, d, player);
            p.Wood = wood; p.Gold = gold;
            var f = Side(s, player);
            if (f.Level == 0) return;
            f.Level = Math.Min(level, MaxLevel(d));
            for (int i = 0; i <= f.Ring.Count && f.Raise < f.Ring.Count; i++) RaiseNext(s, d, player, f, f.Ring, f.Gate, ref f.Raise);
            s.Fort.Events.Clear();
        }

        static void Upgrade(MatchState s, GameDefs d, int player)
        {
            if (CheckUpgrade(s, d, player) != FortResult.Ok) return;
            var f = Side(s, player);
            var price = LevelPrice(d, f.Level + 1);
            Pay(s, d, player, price);
            f.Pending = f.Level + 1;
            f.JobTicks = Math.Max(1, price.Ticks);
        }

        static void Repair(MatchState s, GameDefs d, int player)
        {
            if (CheckRepair(s, d, player) != FortResult.Ok) return;
            var f = Side(s, player);
            Pay(s, d, player, RepairPrice(s, d, player));
            int hp = SectionHp(d, f.Level);
            foreach (var b in s.Buildings)
                if (b.Owner == player && b.Hp > 0 && Walls.IsPieceDef(s, b.Def) && b.Hp < hp) b.Hp = hp;
            f.Raise = 0;
            Event(s, FortEventKind.WallRepaired, player, 0, new TilePos(0, 0), f.Level);
        }

        /// <summary>The core game: the wall is repaired by itself (see EconSystem.Mend) once no enemy is near any of it.</summary>
        internal static void Mend(MatchState s, GameDefs d, int player)
        {
            var f = Side(s, player);
            if (f == null || f.Raise < f.Ring.Count || CheckRepair(s, d, player) != FortResult.Ok) return;
            var price = RepairPrice(s, d, player);
            if (!EconSystem.Spares(s, d, player, price.Wood) || s.Players[player].Gold < price.Gold * 1000L) return;
            foreach (var t in f.Ring) if (!EconSystem.Quiet(s, d, player, t)) return;
            Repair(s, d, player);
        }

        static void Fortify(MatchState s, GameDefs d, int player, int buildingId)
        {
            if (CheckFortify(s, d, player, buildingId) != FortResult.Ok) return;
            var b = Find(s, buildingId);
            var p = s.Players[player];
            p.Wood -= d.fort.fortifyCostWood * 1000;
            p.Gold -= d.fort.fortifyCostGold * 1000;
            GuardSpot(s, d, b, out var at);
            s.Fort.Fortified.Add(b.Id);
            b.Hp += (int)((long)d.buildings[b.Def].hp * d.fort.fortifyHpPercent / 100);
            b.Hp = Math.Min(b.Hp, TownTech.MaxHp(s, d, b)); // rounding with a lowered max must not leave it above
            int gd = GuardDef(d);
            var g = d.buildings[gd];
            var post = new Building { Id = s.NextEntityId++, Owner = player, Def = gd, Origin = at, Hp = g.hp, BuildProgress = g.buildTicks, Complete = true };
            post.Hp = TownTech.MaxHp(s, d, post); // rain or ash: a new post stands at the lowered max, not the def's hp
            s.Buildings.Add(post);
            s.Occupancy.Set(post, g);
            Side(s, player).Fortifies++;
            Event(s, FortEventKind.Fortified, player, b.Id, b.Origin, 0);
        }

        // ---------------- Step ----------------

        public static void Step(MatchState s, GameDefs d)
        {
            if (!Active(s, d)) return;
            var r = d.fort;
            for (int p = 0; p < s.Fort.Sides.Length && p < s.Players.Length; p++)
            {
                var f = s.Fort.Sides[p];
                if (f.Pending != 0 && --f.JobTicks <= 0)
                {
                    int before = SectionHp(d, f.Level);
                    f.Level = f.Pending; f.Pending = 0; f.JobTicks = 0;
                    int gain = SectionHp(d, f.Level) - before;
                    foreach (var b in s.Buildings) if (b.Owner == p && b.Hp > 0 && Walls.IsPieceDef(s, b.Def)) b.Hp += gain;
                    ClampPieces(s, d, p, SectionHp(d, f.Level));
                    Event(s, FortEventKind.WallUpgraded, p, 0, new TilePos(0, 0), f.Level);
                    StartMove(s, d, p, f);
                }
                if (f.Level > 0 && f.Raise < f.Ring.Count) { if (--f.RaiseTimer <= 0) RaiseNext(s, d, p, f, f.Ring, f.Gate, ref f.Raise); }
                else if (f.NextTier != 0 && --f.RaiseTimer <= 0)
                {
                    if (f.NextRaise < f.NextRing.Count) RaiseNext(s, d, p, f, f.NextRing, f.NextGate, ref f.NextRaise);
                    if (f.NextRaise >= f.NextRing.Count) FinishMove(s, d, p, f);
                }

                int sections = f.Level > 0 ? Standing(s, p, f) : 0;
                int gaps = 0;
                if (f.Level > 0)
                    for (int i = 0; i < f.Raise && i < f.Ring.Count; i++) { var on = BuildingOn(s, f.Ring[i]); if (on == null || on.Hp <= 0) gaps++; }
                f.Gaps = gaps;
                if (sections < f.Sections)
                {
                    f.Lost += f.Sections - sections;
                    if (Stream.On(s)) s.HouseRules.WallWait[p] = d.houseRules.stream.brokenWallTicks;
                    Event(s, FortEventKind.WallBreached, p, 0, new TilePos(0, 0), f.Level);
                }
                f.Sections = sections;

                if (f.Escorts)
                {
                    if (!HasEscortBuilding(s, d, p)) f.Escorts = false;
                    else
                    {
                        f.EscortRemainder += r.escortGoldPerMinute * 1000;
                        int take = f.EscortRemainder / TicksPerMinute;
                        f.EscortRemainder -= take * TicksPerMinute;
                        if (s.Players[p].Gold < take) f.Escorts = false;
                        else s.Players[p].Gold -= take;
                    }
                }
            }
            for (int i = s.Fort.Fortified.Count - 1; i >= 0; i--) if (Find(s, s.Fort.Fortified[i]) == null) s.Fort.Fortified.RemoveAt(i);
            Alerts(s, d);
        }

        // The next section that can rise now: gates before any wall (a ring must never close without its gates), a tile
        // something else stands on is left to it, a tile a unit or builder stands on waits while a later tile of the same
        // kind can rise instead.
        static void RaiseNext(MatchState s, GameDefs d, int player, FortSide f, List<TilePos> ring, List<bool> gates, ref int raise)
        {
            while (raise < ring.Count && BuildingOn(s, ring[raise]) != null) raise++;
            // Soak fix: the timer stays at 0, not below, until a repair restarts the raise.
            if (raise >= ring.Count) { if (f.RaiseTimer < 0) f.RaiseTimer = 0; if (ring == f.Ring) Event(s, FortEventKind.WallUp, player, 0, new TilePos(0, 0), f.Level); return; }
            bool gate = gates[raise];
            for (int j = raise; j < ring.Count && gates[j] == gate; j++)
            {
                var t = ring[j];
                if (Stream.On(s)) StepAside(s, d, player, t);
                if (BuildingOn(s, t) != null || Match.UnitOn(s, t) || BuilderOn(s, t)) continue;
                if (j != raise)
                {
                    var tt = ring[j]; ring[j] = ring[raise]; ring[raise] = tt;
                }
                // A wall section that would shut the builder in (no way out of town, or no way back to the hall) goes
                // up as a gate instead, so the ring never blocks the town's own paths.
                if (!gate && ShutsIn(s, d, player, t)) gates[raise] = true;
                int def = gates[raise] ? Walls.GateDef(s) : Walls.WallDef(s);
                var bd = d.buildings[def];
                Land.ClearNow(s, t); // land round: the tree in the way comes down
                var b = new Building { Id = s.NextEntityId++, Owner = player, Def = def, Origin = t, Hp = SectionHp(d, f.Level), BuildProgress = bd.buildTicks, Complete = true };
                s.Buildings.Add(b);
                s.Occupancy.Set(b, bd);
                if (ring == f.Ring) f.Sections++;
                raise++;
                f.RaiseTimer = Math.Max(1, d.fort.raiseTicksPerSection);
                if (raise >= ring.Count && ring == f.Ring) Event(s, FortEventKind.WallUp, player, 0, new TilePos(0, 0), f.Level);
                return;
            }
            f.RaiseTimer = 1;
        }

        // With a building on t, the builder's 4-connected walk over free tiles and gates reaches no tile far outside
        // the town (see Walls.Far) or no tile beside the hall.
        static bool ShutsIn(MatchState s, GameDefs d, int player, TilePos t)
        {
            var map = s.Map;
            int w = map.Width;
            var bp = s.Builders[player].Pos;
            int bx = bp.X / Geo.Tile, by = bp.Y / Geo.Tile;
            if (!map.InBounds(bx, by) || (bx == t.X && by == t.Y)) return false;
            var hallDef = d.buildings[DefIndex.Building(d, Placement.TownHallId)];
            var h = map.TownHalls[player];
            var reached = new bool[w * map.Height];
            var queue = new int[reached.Length];
            int head = 0, tail = 0;
            reached[by * w + bx] = true; queue[tail++] = by * w + bx;
            bool far = false, hall = false;
            while (head < tail && !(far && hall))
            {
                int c = queue[head++];
                int cx = c % w, cy = c / w;
                if (!far && Walls.Far(s, d, player, cx, cy)) far = true;
                if (!hall && cx >= h.X - 1 && cx <= h.X + hallDef.width && cy >= h.Y - 1 && cy <= h.Y + hallDef.height) hall = true;
                for (int k = 0; k < 4; k++)
                {
                    int nx = cx + Placement.Dx[k], ny = cy + Placement.Dy[k];
                    if ((nx == t.X && ny == t.Y) || !Placement.Walkable(s, nx, ny)) continue;
                    int n = ny * w + nx;
                    if (reached[n]) continue;
                    reached[n] = true;
                    queue[tail++] = n;
                }
            }
            return !(far && hall);
        }

        // Each complete Outpost raises RaidersNear when a living enemy (not a neutral monster) is within outpostAlertTiles,
        // then waits outpostAlertCooldownTicks.
        static void Alerts(MatchState s, GameDefs d)
        {
            int def = OutpostDef(d);
            if (def < 0) return;
            var r = d.fort;
            long reach = (long)r.outpostAlertTiles * Geo.Tile, reachSq = reach * reach;
            var st = s.Fort;
            for (int i = st.AlertIds.Count - 1; i >= 0; i--)
                if (Find(s, st.AlertIds[i]) == null) { st.AlertIds.RemoveAt(i); st.AlertNext.RemoveAt(i); }
            foreach (var b in s.Buildings)
            {
                if (b.Def != def || !b.Complete || b.Hp <= 0) continue;
                int k = st.AlertIds.IndexOf(b.Id);
                if (k >= 0 && s.Tick < st.AlertNext[k]) continue;
                var c = Gathering.Centre(d, b);
                Unit near = null;
                long best = 0;
                foreach (var u in s.Units)
                {
                    if (!Sides.Hostile(s, u.Owner, b.Owner) || u.Owner == Camps.Neutral || u.Hp <= 0) continue;
                    long dist = Geo.DistSq(u.Pos, c);
                    if (dist > reachSq || (near != null && dist >= best)) continue;
                    near = u; best = dist;
                }
                if (near == null) continue;
                if (k < 0) { st.AlertIds.Add(b.Id); st.AlertNext.Add(0); k = st.AlertIds.Count - 1; }
                st.AlertNext[k] = s.Tick + r.outpostAlertCooldownTicks;
                Event(s, FortEventKind.RaidersNear, b.Owner, b.Id, new TilePos(near.Pos.X / Geo.Tile, near.Pos.Y / Geo.Tile), 0);
            }
        }

        /// <summary>
        /// GatherSystem: an escorted hauler was hit by this unit. The deputy shoots back for escortDamage (never below 1
        /// health left) and the hauler is down for escortDownPercent of the usual time. Returns the down ticks.
        /// </summary>
        public static int EscortHit(MatchState s, GameDefs d, int owner, Unit raider, int downTicks)
        {
            var f = Side(s, owner);
            if (f == null || !f.Escorts || !Active(s, d)) return downTicks;
            int dmg = d.fort.escortDamage;
            if (dmg > 0) raider.Hp = Math.Max(1, raider.Hp - dmg);
            f.EscortHits++;
            return downTicks * d.fort.escortDownPercent / 100;
        }

        /// <summary>
        /// Balance3: the damage the owner's hall or inner lane tower takes when its Town Wall stands: wallShieldPercent of
        /// it with every raised section up, rising back to the full damage as sections fall and as High noon goes on.
        /// </summary>
        public static int WallShield(MatchState s, GameDefs d, Building b, int damage)
        {
            if (damage <= 0 || !Active(s, d) || d.fort.wallShieldPercent <= 0 || d.fort.wallShieldPercent >= 100) return damage;
            // From High noon the shield fades by lane.highNoonShieldStepPercent a step, so matches still end.
            long fade = 100L - (long)LaneSystem.HighNoonSteps(s, d) * (d.lane == null ? 100 : d.lane.highNoonShieldStepPercent);
            if (fade <= 0) return damage;
            int tier = d.buildings[b.Def].laneTier;
            if (tier < 2) return damage;
            var f = Side(s, b.Owner);
            if (f == null || f.Level <= 0 || f.Raise <= 0 || f.Sections <= 0) return damage;
            // Wall-edge round: the share standing is sections over sections plus breaches, so a ring of any length (and
            // one whose line runs through other buildings) gives the full shield when whole.
            long standing = f.Sections;
            long cut = (100L - d.fort.wallShieldPercent) * standing * fade / ((standing + f.Gaps) * 100L);
            int scaled = (int)((long)damage * (100 - cut) / 100);
            return scaled < 1 ? 1 : scaled;
        }

        /// <summary>
        /// Wall-edge round: the whole Town Wall as one structure, for the panel: health of the standing sections, the
        /// full health of every section the line needs (tiles other buildings hold excluded), and the breaches.
        /// </summary>
        public static void WallHealth(MatchState s, GameDefs d, int player, out long hp, out long full, out int breaches)
        {
            hp = 0; full = 0; breaches = 0;
            var f = Side(s, player);
            if (!Active(s, d) || f == null || f.Level == 0) return;
            int each = SectionHp(d, f.Level);
            for (int i = 0; i < f.Ring.Count; i++)
            {
                var b = BuildingOn(s, f.Ring[i]);
                if (b == null) { full += each; if (i < f.Raise) breaches++; continue; }
                if (b.Owner != player || !Walls.IsPieceDef(s, b.Def)) continue;
                full += each;
                hp += Math.Min(b.Hp, each);
            }
        }

        /// <summary>Wall-edge round: whether the building is a section of its owner's Town Wall (one structure to the player).</summary>
        public static bool IsTownWallSection(MatchState s, GameDefs d, Building b)
        {
            return b != null && Active(s, d) && Walls.IsPieceDef(s, b.Def) && WallLevel(s, b.Owner) > 0;
        }

        // ---------------- Helpers ----------------

        // The player's wall pieces never above the section's full health.
        static void ClampPieces(MatchState s, GameDefs d, int player, int hp)
        {
            if (hp <= 0) return;
            foreach (var b in s.Buildings) if (b.Owner == player && Walls.IsPieceDef(s, b.Def) && b.Hp > hp) b.Hp = hp;
        }

        static bool HasEscortBuilding(MatchState s, GameDefs d, int player)
        {
            if (Stream.On(s)) return false; // the core game has no escorts (an older save's go home)
            int def = DefIndex.Building(d, d.fort.escortBuilding);
            if (def < 0) return true;
            foreach (var b in s.Buildings) if (b.Owner == player && b.Def == def && b.Complete && b.Hp > 0) return true;
            return false;
        }

        // A free tile beside the building's footprint (not forest, no unit), first in scan order, for its guard post.
        static bool GuardSpot(MatchState s, GameDefs d, Building b, out TilePos at)
        {
            var def = d.buildings[b.Def];
            for (int y = b.Origin.Y - 1; y <= b.Origin.Y + def.height; y++)
                for (int x = b.Origin.X - 1; x <= b.Origin.X + def.width; x++)
                {
                    bool inside = x >= b.Origin.X && x < b.Origin.X + def.width && y >= b.Origin.Y && y < b.Origin.Y + def.height;
                    var t = new TilePos(x, y);
                    if (inside || !s.Map.InBounds(x, y) || s.Map.At(x, y) == Terrain.Forest) continue;
                    if (s.Occupancy.BuildingAt(t) != 0 || Match.UnitOn(s, t) || BuilderOn(s, t)) continue;
                    at = t;
                    return true;
                }
            at = new TilePos(-1, -1);
            return false;
        }

        // The core game: the town's own builder, with nothing to build, steps off the wall's line to the nearest free tile
        // inside it. Before, it stood where its last camp left it and the wall never closed.
        static void StepAside(MatchState s, GameDefs d, int player, TilePos t)
        {
            var inside = InsideWall(s, d, player);
            if (inside == null) return;
            foreach (var b in s.Builders)
            {
                if (b.Owner != player || b.Queue.Count > 0 || b.Pos.X / Geo.Tile != t.X || b.Pos.Y / Geo.Tile != t.Y) continue;
                for (int reach = 1; reach <= 4; reach++)
                    for (int y = t.Y - reach; y <= t.Y + reach; y++)
                        for (int x = t.X - reach; x <= t.X + reach; x++)
                        {
                            if (!Placement.Walkable(s, x, y) || !inside[y * s.Map.Width + x]) continue;
                            b.Pos = Geo.TileCenter(new TilePos(x, y));
                            b.Path = null;
                            return;
                        }
            }
        }

        static bool BuilderOn(MatchState s, TilePos t)
        {
            foreach (var b in s.Builders) if (b.Pos.X / Geo.Tile == t.X && b.Pos.Y / Geo.Tile == t.Y) return true;
            return false;
        }

        static Building BuildingOn(MatchState s, TilePos t)
        {
            int id = s.Occupancy.BuildingAt(t);
            return id == 0 ? null : Find(s, id);
        }

        static Building Find(MatchState s, int id)
        {
            for (int i = 0; i < s.Buildings.Count; i++) if (s.Buildings[i].Id == id) return s.Buildings[i];
            return null;
        }

        static bool Affords(MatchState s, GameDefs d, int player, TechPrice price) { return Purse.CanPay(s, d, player, price.Wood, price.Gold); }

        static void Pay(MatchState s, GameDefs d, int player, TechPrice price) { Purse.Pay(s, d, player, price.Wood, price.Gold); }

        static void Event(MatchState s, FortEventKind kind, int player, int building, TilePos at, int level)
        {
            s.Fort.Add(new FortEvent { Tick = s.Tick, Player = player, BuildingId = building, X = at.X, Y = at.Y, Level = level, Kind = kind });
        }

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            var st = s.Fort;
            if (st == null) return;
            foreach (var f in st.Sides)
            {
                h.Add(f.Level); h.Add(f.Pending); h.Add(f.JobTicks); h.Add(f.Raise); h.Add(f.RaiseTimer); h.Add(f.Sections); h.Add(f.Lost);
                h.Add(f.Escorts); h.Add(f.EscortRemainder); h.Add(f.Fortifies); h.Add(f.EscortHits);
                h.Add(f.Ring.Count);
                if (f.Level > 0) h.Add(f.Gaps); // wall-edge round; never set without a Town Wall (old maps hash as before)
                for (int i = 0; i < f.Ring.Count; i++) { h.Add(f.Ring[i].X); h.Add(f.Ring[i].Y); h.Add(f.Gate[i]); }
                if (f.RingTier > 1 || f.NextTier != 0) // land round: only once a wall stands, or rises, further out
                {
                    h.Add(f.RingTier); h.Add(f.NextTier); h.Add(f.NextRaise); h.Add(f.NextRing.Count);
                    for (int i = 0; i < f.NextRing.Count; i++) { h.Add(f.NextRing[i].X); h.Add(f.NextRing[i].Y); h.Add(f.NextGate[i]); }
                }
            }
            h.Add(st.Fortified.Count); foreach (int id in st.Fortified) h.Add(id);
            h.Add(st.AlertIds.Count); for (int i = 0; i < st.AlertIds.Count; i++) { h.Add(st.AlertIds[i]); h.Add(st.AlertNext[i]); }
            h.Add(st.Dropped); h.Add(st.Events.Count);
        }
    }
}
