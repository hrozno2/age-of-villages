using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    [Serializable]
    public class GridNumbers
    {
        /// <summary>The people, the mechanic's name and its words on the setup's card.</summary>
        public string race, name, cardText;
        /// <summary>Buildings with at most gapTiles between them are linked; a soldier carries a spark for each link of its building, at most sparkMost.</summary>
        public int gapTiles, sparkMost;
        /// <summary>A spark jumps this far (milli-tiles) from the one that was hit, for this percent of the hit.</summary>
        public int sparkReach, sparkPercent;
    }

    /// <summary>
    /// Ancient Elves: buildings close together link, and a soldier carries a spark for each link of its building. A spark
    /// makes one hit jump to a second enemy. A razed building takes its links with it.
    /// </summary>
    public static class StreamAncients
    {
        static GridNumbers Rules(GameDefs d) { return StreamDeep.Rules(d).grid; }

        public static bool Plays(MatchState s, GameDefs d, int player) { return StreamDeep.Side(s, d, player, StreamRaces.AncientElf) != null; }

        /// <summary>Whether this kind of building links: all but houses, walls and the trails' own towers; the hall does.</summary>
        public static bool Links(MatchState s, GameDefs d, int def)
        {
            var b = d.buildings[def];
            return b.id == Placement.TownHallId || (!b.prebuilt && b.laneTier == 0 && b.id != "house" && !Walls.IsPieceDef(s, def));
        }

        /// <summary>Whether two buildings of an Ancient Elf town are linked.</summary>
        public static bool Linked(MatchState s, GameDefs d, Building a, Building b)
        {
            return a != b && a.Owner == b.Owner && a.Complete && a.Hp > 0 && Plays(s, d, a.Owner) && Joins(s, d, a.Def, a.Origin, b);
        }

        /// <summary>The finished buildings of the player that one of this kind links with on this spot, once it is finished itself.</summary>
        public static List<Building> LinksAt(MatchState s, GameDefs d, int player, int def, TilePos at)
        {
            if (!Plays(s, d, player)) return new List<Building>();
            return s.Buildings.FindAll(b => b.Owner == player && (b.Origin.X != at.X || b.Origin.Y != at.Y) && Joins(s, d, def, at, b));
        }

        // A finished building b, and one of this kind here: both of a kind that links, with at most gapTiles between them.
        static bool Joins(MatchState s, GameDefs d, int def, TilePos at, Building b)
        {
            if (!b.Complete || b.Hp <= 0 || !Links(s, d, def) || !Links(s, d, b.Def)) return false;
            var da = d.buildings[def];
            var db = d.buildings[b.Def];
            int x = Math.Max(at.X - b.Origin.X - db.width, b.Origin.X - at.X - da.width);
            int y = Math.Max(at.Y - b.Origin.Y - db.height, b.Origin.Y - at.Y - da.height);
            return Math.Max(x, y) <= Rules(d).gapTiles;
        }

        /// <summary>The sparks a soldier of a building with this many links carries: one for each, at most sparkMost, and Long Spark's on top.</summary>
        public static int Sparks(MatchState s, GameDefs d, int player, int links)
        {
            return links == 0 ? 0 : Math.Min(links, Rules(d).sparkMost) + BuildBoard.Sum(s, d, player, o => o.sparkMore);
        }

        /// <summary>The sparks a soldier of this finished building carries.</summary>
        public static int Sparks(MatchState s, GameDefs d, Building b) { return Sparks(s, d, b.Owner, LinksAt(s, d, b.Owner, b.Def, b.Origin).Count); }

        /// <summary>The sparks one more link would add to the soldiers of this building; 0 when it sends none, or they carry the most.</summary>
        public static int Gain(MatchState s, GameDefs d, Building b)
        {
            int links = LinksAt(s, d, b.Owner, b.Def, b.Origin).Count;
            return string.IsNullOrEmpty(d.buildings[b.Def].unlocksUnit) ? 0 : Sparks(s, d, b.Owner, links + 1) - Sparks(s, d, b.Owner, links);
        }

        /// <summary>A soldier just left its building: its sparks, and with Shielded Soldiers its shield.</summary>
        internal static void Sent(MatchState s, GameDefs d, Building from, Unit soldier)
        {
            if (!Plays(s, d, from.Owner)) return;
            soldier.Sparks = Sparks(s, d, from);
            int shield = soldier.Sparks > 0 ? soldier.MaxHp * BuildBoard.Sum(s, d, from.Owner, o => o.shieldPercent) / 100 : 0;
            if (shield > 0) s.Lattice.Shields.Add(new LatticeShield { UnitId = soldier.Id, Hp = shield, Full = shield });
        }

        /// <summary>The hit jumps to the enemy nearest the one that was hit; false with nobody near.</summary>
        internal static bool Jump(MatchState s, GameDefs d, Unit by, int hit, int damage, int[] unitDamage)
        {
            var from = s.Units[hit];
            int next = -1;
            long best = (long)Rules(d).sparkReach * Rules(d).sparkReach;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var e = s.Units[i];
                if (i == hit || e.Hp <= 0 || e.Owner == Camps.Neutral || !Sides.Hostile(s, e.Owner, by.Owner)) continue;
                long dist = Geo.DistSq(e.Pos, from.Pos);
                if (dist < best) { best = dist; next = i; }
            }
            if (next < 0) return false;
            unitDamage[next] += StreamStats.Hit(s, d, by, s.Units[next], Math.Max(1, damage * Rules(d).sparkPercent / 100), HitFrom.Splash);
            s.HouseRules.Deep.Zaps.Add(new Zap { Tick = s.Tick, From = from.Pos, To = s.Units[next].Pos });
            s.HouseRules.Deep.Sides[by.Owner].Uses++;
            return true;
        }

        /// <summary>Jump Attack: a soldier just out of reach of its enemy jumps up to it for one spark.</summary>
        internal static void Step(MatchState s, GameDefs d)
        {
            for (int p = 0; p < s.Players.Length; p++)
            {
                long jump = Plays(s, d, p) ? BuildBoard.Sum(s, d, p, o => o.jumpTiles) * (long)Geo.Tile : 0;
                if (jump == 0) continue;
                foreach (var u in s.Units)
                {
                    if (u.Owner != p || u.Sparks == 0 || u.TargetEntityId == 0 || u.StunTicks > 0) continue;
                    var foe = s.Units.Find(e => e.Id == u.TargetEntityId);
                    if (foe == null) continue;
                    long range = UnitStats.Of(s, d, u).range, dist = ObjectiveSystem.ISqrt(Geo.DistSq(u.Pos, foe.Pos));
                    if (dist <= range || dist > range + jump) continue;
                    var to = new Vec2i((int)(foe.Pos.X + (u.Pos.X - foe.Pos.X) * range / dist), (int)(foe.Pos.Y + (u.Pos.Y - foe.Pos.Y) * range / dist));
                    if (!Galleries.Open(s, new TilePos(to.X / Geo.Tile, to.Y / Geo.Tile))) continue;
                    s.HouseRules.Deep.Zaps.Add(new Zap { Tick = s.Tick, From = u.Pos, To = to });
                    u.Pos = to;
                    u.Sparks--;
                    s.HouseRules.Deep.Sides[p].Uses++;
                }
            }
        }
    }
}
