using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>What a campaign battle does differently, beyond its goal (owner, 27 Dec 2026). Several can be on at once.</summary>
    [Flags]
    public enum BattleTwist
    {
        None = 0,
        /// <summary>The town's buildings work slowly until they thaw; a Campfire thaws them (see <see cref="BattleFrost"/>).</summary>
        Frozen = 1,
        /// <summary>The middle trail is for heroes only, the others for soldiers only.</summary>
        Split = 2,
        /// <summary>Every soldier that falls gets up once more, on both sides (see <see cref="BattleDead"/>).</summary>
        Dead = 4,
        /// <summary>The keepers' trail towers shield each other until one falls (see <see cref="BattleLights"/>).</summary>
        Lights = 8,
        /// <summary>The keepers dig holes behind the other side's front and come up there (see <see cref="BattleTunnels"/>).</summary>
        Tunnels = 16,
        /// <summary>Some of the keepers' towers are not real (see <see cref="BattleFalseTowers"/>).</summary>
        FalseTowers = 32,
        /// <summary>Frozen warriors stand on the trails and join whoever wakes them (see <see cref="BattleSleepers"/>).</summary>
        Sleepers = 64,
        /// <summary>The keepers ambush soldiers from the forest (see <see cref="BattleHunt"/>).</summary>
        Hunt = 128,
        /// <summary>A third army attacks both towns (see <see cref="BattleThird"/>).</summary>
        Third = 256,
        /// <summary>The player fought here before: the ruins still stand (see <see cref="BattleTwists.Ruins"/>).</summary>
        Scars = 512,
    }

    /// <summary>The twists' numbers: houseRules.stream.twists.</summary>
    [Serializable]
    public class TwistRules
    {
        /// <summary>Ticks until a frozen town has thawed by itself, and the percent of their speed its buildings start at.</summary>
        public int frozenTicks, frozenPercent;
        /// <summary>The Campfire: its building, how many tiles round it it warms, the percent of their usual speed buildings there work at, and the wood it burns a minute.</summary>
        public string fire;
        public int fireRadius, firePercent, fireWoodPerMinute;
        /// <summary>The restless dead: ticks a fallen soldier lies there, and the percent of its health it gets up with.</summary>
        public int deadTicks, deadPercent;
        /// <summary>The light towers: the percent of a hit they take while all of them stand.</summary>
        public int lightPercent;
        /// <summary>Tunnels: ticks between two holes, how many are open at once, ticks between two groups out of one, and soldiers in a group.</summary>
        public int tunnelTicks, tunnelMost, tunnelGroupTicks, tunnelSoldiers;
        /// <summary>The false tower's building, and the tiles an enemy may come near before it is gone.</summary>
        public string falseTower;
        public int falseTiles;
        /// <summary>Sleepers: the tiles round them that count, ticks one side must stand there alone, and who they are.</summary>
        public int sleepTiles, sleepTicks, sleepSoldiers, sleepPercent;
        public string sleepUnit;
        /// <summary>The hunt: ticks between two ambushes, the soldiers in one, and how many tiles from the forest a soldier is in danger.</summary>
        public int huntTicks, huntSoldiers, huntTiles;
        /// <summary>The third army: the tick it first rides out, ticks between two groups, how many go at each town, the most alive at once,
        /// the percent every group is stronger than the one before, and who they are.</summary>
        public int thirdTicks, thirdEveryTicks, thirdSoldiers, thirdMost, thirdGrowPercent;
        public List<string> thirdUnits;
    }

    /// <summary>What the twists remember; saved with the match.</summary>
    public sealed class TwistState
    {
        /// <summary>Building ids: thawed by a fire, fires switched off, and fires that burn now.</summary>
        public List<int> Thawed = new List<int>(), FiresOff = new List<int>(), Burning = new List<int>();
        /// <summary>The restless dead: who lies there still, and the unit ids of those who got up.</summary>
        public List<Fallen> Fallen = new List<Fallen>();
        public List<int> Risen = new List<int>();
        /// <summary>Building ids of the open holes, holes dug so far, and the tick of the next.</summary>
        public List<int> Holes = new List<int>();
        public int Dug, NextHole;
        /// <summary>Building ids of the false towers still standing.</summary>
        public List<int> False = new List<int>();
        public List<Sleeper> Sleepers = new List<Sleeper>();
        /// <summary>The tick of the next ambush, and how many there were.</summary>
        public int NextHunt, Hunts;
        /// <summary>The third army: its camps, who of it lives, and the groups that rode out so far.</summary>
        public List<Vec2i> Camps = new List<Vec2i>();
        public List<Raider> Raiders = new List<Raider>();
        public int Raids;
        /// <summary>What just happened, for the view's messages and effects only.</summary>
        [NotSaved] public List<TwistNote> Notes = new List<TwistNote>();
    }

    /// <summary>A soldier that will get up again at the tick Due.</summary>
    public sealed class Fallen { public int Owner, Lane, MaxHp, Damage, Cooldown, Due; [SaveDef(DefList.Unit)] public int Def; public Vec2i At; }

    /// <summary>Frozen warriors at a spot; Ticks: how long By (-1 nobody) has stood there alone.</summary>
    public sealed class Sleeper { public Vec2i At; public int Lane, By = -1, Ticks; }

    /// <summary>One of the third army: the trail it walks and the player whose town it goes for.</summary>
    public sealed class Raider { public int Id, Lane, Foe; }

    /// <summary>Something a twist did: for Player (whose people did it, or whom it helps), on a trail, at a place.</summary>
    public struct TwistNote { public int Tick, Player, Lane; public BattleTwist Kind; public Vec2i At; }

    /// <summary>Runs a battle's twists. Nothing here happens in a match without a mission that names one.</summary>
    public static class BattleTwists
    {
        public static TwistRules Rules(GameDefs d) { return d.houseRules.stream.twists; }

        public static bool Has(MatchState s, BattleTwist t) { return s.Mission != null && s.Mission.Spec != null && (s.Mission.Spec.Twists & t) != 0; }

        /// <summary>The twist with this name in the data; throws FormatException for none.</summary>
        public static BattleTwist Of(string name)
        {
            foreach (BattleTwist t in Enum.GetValues(typeof(BattleTwist))) if (t != BattleTwist.None && t.ToString().ToLowerInvariant() == name) return t;
            throw new FormatException("battle twist: unknown " + name);
        }

        /// <summary>The names of these twists, in order.</summary>
        public static List<string> Names(BattleTwist twists)
        {
            var list = new List<string>();
            foreach (BattleTwist t in Enum.GetValues(typeof(BattleTwist))) if (t != BattleTwist.None && (twists & t) != 0) list.Add(t.ToString().ToLowerInvariant());
            return list;
        }

        /// <summary>The player whose people brought the twists that are one side's own.</summary>
        internal static int Foe(MatchState s) { return s.Mission.Spec.Foe; }

        internal static void Note(MatchState s, BattleTwist kind, int player, int lane, Vec2i at)
        {
            s.Mission.Twist.Notes.RemoveAll(n => s.Tick - n.Tick > 50);
            s.Mission.Twist.Notes.Add(new TwistNote { Tick = s.Tick, Kind = kind, Player = player, Lane = lane, At = at });
        }

        // ---------------- Split trails ----------------

        /// <summary>The trail only heroes use, or -1 when every trail is for all.</summary>
        public static int HeroTrail(MatchState s) { return Has(s, BattleTwist.Split) && Lanes.Count(s.Map) > 2 ? Lanes.Count(s.Map) / 2 : -1; }

        /// <summary>The trail a soldier meant for this one takes: the heroes' own trail turns it to one of the others, turn about.</summary>
        internal static int SoldierTrail(MatchState s, int lane, int turn)
        {
            int heroes = HeroTrail(s);
            if (heroes < 0 || lane != heroes) return lane;
            int other = turn % (Lanes.Count(s.Map) - 1);
            return other < heroes ? other : other + 1;
        }

        // ---------------- Every tick ----------------

        internal static void Init(MatchState s, GameDefs d)
        {
            BattleFalseTowers.Init(s, d);
            BattleSleepers.Init(s, d);
            BattleThird.Init(s, d);
            s.Mission.Twist.NextHole = Rules(d).tunnelTicks;
            s.Mission.Twist.NextHunt = Rules(d).huntTicks;
        }

        internal static void Step(MatchState s, GameDefs d)
        {
            if (s.Mission.Spec.Twists == BattleTwist.None) return;
            int trail = HeroTrail(s);
            if (trail >= 0) foreach (var h in s.Heroes) h.Lane = trail;
            if (trail >= 0) foreach (var u in s.Units) if (u.IsHero) u.Lane = trail;
            BattleFrost.Step(s, d);
            BattleDead.Step(s, d);
            BattleTunnels.Step(s, d);
            BattleFalseTowers.Step(s, d);
            BattleSleepers.Step(s, d);
            BattleHunt.Step(s, d);
            BattleThird.Step(s, d);
        }

        /// <summary>Where the ruins of the last battle stand: beside every trail, at a third and at two thirds of it. Only to look at.</summary>
        public static List<TilePos> Ruins(MatchState s)
        {
            var list = new List<TilePos>();
            if (!Has(s, BattleTwist.Scars)) return list;
            for (int lane = 0; lane < Lanes.Count(s.Map); lane++)
            {
                var walk = Walk(s, 0, lane);
                for (int k = 1; k < 3; k++) if (Site(s, walk[walk.Count * k / 3], 2, out var at)) list.Add(at);
            }
            return list;
        }

        /// <summary>One of the player's working soldier buildings, another at every turn; null for none.</summary>
        internal static Building Home(MatchState s, GameDefs d, int player, int turn)
        {
            var homes = new List<Building>();
            foreach (var post in s.HouseRules.Posts)
            {
                var b = TownTech.Find(s, post.Building);
                if (b != null && b.Owner == player && Stream.Works(d, b)) homes.Add(b);
            }
            return homes.Count == 0 ? null : homes[turn % homes.Count];
        }

        /// <summary>Sends soldiers of the player's own kind from this tile down the trail; false when none could stand there.</summary>
        internal static bool Send(MatchState s, GameDefs d, int player, int lane, TilePos at, int count, int turn)
        {
            var home = Home(s, d, player, turn);
            if (home == null) return false;
            var taken = new List<TilePos>();
            int unit = DefIndex.Unit(d, d.buildings[home.Def].unlocksUnit);
            for (int i = 0; i < count; i++) if (Stream.Field(s, d, home, lane, unit, at, taken) == null) return i > 0;
            return true;
        }

        /// <summary>The trail's tiles from this player's town outward.</summary>
        internal static List<TilePos> Walk(MatchState s, int player, int lane)
        {
            var l = s.Map.Lanes[lane];
            var w = l.Waypoints;
            bool back = player == l.B && player != l.A;
            var tiles = new List<TilePos>();
            for (int i = 0; i + 1 < w.Length; i++)
            {
                var a = w[back ? w.Length - 1 - i : i];
                var b = w[back ? w.Length - 2 - i : i + 1];
                int n = Math.Max(1, Math.Max(Math.Abs(b.X - a.X), Math.Abs(b.Y - a.Y)));
                for (int k = 0; k < n; k++) tiles.Add(new TilePos(a.X + (b.X - a.X) * k / n, a.Y + (b.Y - a.Y) * k / n));
            }
            return tiles;
        }

        /// <summary>How far along <see cref="Walk"/> the player's foremost building on this trail stands.</summary>
        internal static int FrontAt(MatchState s, GameDefs d, int player, int lane, List<TilePos> walk)
        {
            var front = Lanes.Front(s, d, player, lane);
            if (front == null) return 0;
            int best = 0;
            long near = long.MaxValue;
            for (int i = 0; i < walk.Count; i++)
            {
                long dist = Geo.DistSq(Geo.TileCenter(walk[i]), Geo.TileCenter(front.Origin));
                if (dist < near) { near = dist; best = i; }
            }
            return best;
        }

        /// <summary>The open ground nearest this tile for a building this wide, with a free tile all round it, off the trail itself.</summary>
        internal static bool Site(MatchState s, TilePos near, int size, out TilePos at)
        {
            for (int ring = 2; ring < 12; ring++)
                for (int y = -ring; y <= ring; y++)
                    for (int x = -ring; x <= ring; x++)
                    {
                        at = new TilePos(near.X + x, near.Y + y);
                        if ((Math.Abs(x) == ring || Math.Abs(y) == ring) && Free(s, at, size)) return true;
                    }
            at = default(TilePos);
            return false;
        }

        static bool Free(MatchState s, TilePos at, int size)
        {
            for (int y = -1; y <= size; y++)
                for (int x = -1; x <= size; x++)
                {
                    var t = new TilePos(at.X + x, at.Y + y);
                    if (!Galleries.Open(s, t)) return false;
                    bool under = x >= 0 && y >= 0 && x < size && y < size;
                    if (under && (s.Map.At(t.X, t.Y) == Terrain.Forest || TerrainRules.Unbuildable(s.Map.At(t.X, t.Y)))) return false;
                }
            return !GrovesAndGalleries.AnyoneOn(s, at, size, size);
        }

        internal static Building Raise(MatchState s, GameDefs d, int player, int def, TilePos at, int hp)
        {
            var b = new Building { Id = s.NextEntityId++, Owner = player, Def = def, Origin = at, Hp = hp };
            s.Buildings.Add(b);
            s.Occupancy.Set(b, d.buildings[def]);
            return b;
        }

        internal static bool Apply(MatchState s, GameDefs d, Command c)
        {
            return BattleFrost.Apply(s, d, c);
        }

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            var t = s.Mission.Twist;
            foreach (var list in new[] { t.Thawed, t.FiresOff, t.Burning, t.Risen, t.Holes, t.False }) { h.Add(list.Count); foreach (int id in list) h.Add(id); }
            foreach (var f in t.Fallen) { h.Add(f.Owner); h.Add(f.Def); h.Add(f.Due); }
            foreach (var x in t.Sleepers) { h.Add(x.By); h.Add(x.Ticks); }
            foreach (var x in t.Raiders) { h.Add(x.Id); h.Add(x.Foe); }
            h.Add(t.Raids); h.Add(t.Dug); h.Add(t.NextHole); h.Add(t.NextHunt); h.Add(t.Hunts);
        }

        internal static void Validate(GameDefs d, List<string> errors)
        {
            const string at = "houseRules.stream.twists";
            var r = Rules(d);
            if (r == null) { errors.Add(at + " is missing"); return; }
            if (r.frozenTicks < 1 || r.frozenPercent < 1 || r.frozenPercent > 100 || r.fireRadius < 1 || r.firePercent < 100 || r.fireWoodPerMinute < 0) errors.Add(at + ": the frozen town's numbers are out of range");
            if (StreamPlaces.Of(d, r.fire) == null) errors.Add(at + ".fire '" + r.fire + "' is not one of stream.places");
            if (StreamPlaces.Of(d, r.falseTower) == null) errors.Add(at + ".falseTower '" + r.falseTower + "' is not one of stream.places");
            if (r.thirdUnits == null || r.thirdUnits.Count == 0 || r.thirdUnits.Exists(u => DefIndex.Unit(d, u) < 0)) errors.Add(at + ".thirdUnits must name units");
            if (DefIndex.Unit(d, r.sleepUnit) < 0) errors.Add(at + ".sleepUnit '" + r.sleepUnit + "' is no unit");
            foreach (int n in new[] { r.deadTicks, r.deadPercent, r.lightPercent, r.tunnelTicks, r.tunnelMost, r.tunnelGroupTicks, r.tunnelSoldiers, r.falseTiles, r.sleepTiles, r.sleepTicks, r.sleepSoldiers, r.sleepPercent, r.huntTicks, r.huntSoldiers, r.huntTiles, r.thirdTicks, r.thirdEveryTicks, r.thirdSoldiers, r.thirdMost })
                if (n < 1) { errors.Add(at + ": every number must be at least 1"); break; }
        }
    }
}
