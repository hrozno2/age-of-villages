using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// How the bot plays the Lattice. It keeps no memory of its own. A lost Spire goes up again first, once no enemy stands by it; the first three
    /// stand in a triangle round the hall; each one after that closes a new triangle toward the
    /// map's middle, over one of its lane towers when it can. It recalls
    /// a fallen tower when an enemy is near it, and Sweeps a crowd of enemy fighters.
    /// </summary>
    public static class BotLattice
    {
        const int SlowEvery = 50, HallLast = 3, TowerWorth = 80;
        // The triangle round the hall, from its middle; the long side faces the map's middle.
        static readonly int[] HomeX = { 5, -6, 4 }, HomeY = { -5, 1, 6 };

        public static void Think(MatchState s, GameDefs d, int player, List<Command> output)
        {
            if (d.lattice == null || !Lattice.Plays(s, player)) return;
            var r = d.lattice;
            var p = s.Players[player];
            int gold = p.Gold / 1000;
            if (s.Tick % SlowEvery == 0 && p.Wood >= r.spire.costWood * 1000 && gold >= r.spire.costGold)
            {
                int have = Lattice.SpireCount(s, d, player);
                if (have < Math.Min(r.botSpires, r.maxSpires) && s.Lattice.Raising.Count == 0 && (have < HallLast || gold >= r.spire.costGold + r.botReserveGold)
                    && (Rebuild(s, d, player, out var at) || (have < HallLast ? Home(s, d, player, have, out at) : Outward(s, d, player, out at))))
                {
                    output.Add(new RaiseSpire { Player = player, At = at });
                    gold -= r.spire.costGold;
                }
            }
            if (Lattice.RecallTicksLeft(s, player) == 0 && gold >= r.recallCostGold && s.Lattice.Fallen.Count > 0 && Threatened(s, d, player, out var fell))
            {
                output.Add(new RecallTower { Player = player, At = fell });
                gold -= r.recallCostGold;
            }
            if (Lattice.SweepTicksLeft(s, player) == 0 && gold >= r.sweepCostGold + r.botReserveGold && Crowd(s, d, player, out var lane))
                output.Add(new SweepLane { Player = player, At = lane });
        }

        static bool Rebuild(MatchState s, GameDefs d, int player, out TilePos at)
        {
            int def = Lattice.SpireDef(d);
            for (int i = s.Lattice.Fallen.Count - 1; i >= 0; i--)
            {
                var f = s.Lattice.Fallen[i];
                if (f.Owner == player && f.Def == def && !EnemyNear(s, player, f.At, 6) && Near(s, d, player, f.At, 2, false, out at)) return true;
            }
            at = default(TilePos);
            return false;
        }

        static bool Home(MatchState s, GameDefs d, int player, int have, out TilePos at)
        {
            var hall = s.Map.TownHalls[player];
            int sx = hall.X + 1 < s.Map.Width / 2 ? 1 : -1, sy = hall.Y + 1 < s.Map.Height / 2 ? 1 : -1;
            return Near(s, d, player, new TilePos(hall.X + 1 + sx * HomeX[have], hall.Y + 1 + sy * HomeY[have]), 4, true, out at);
        }

        // The free site nearest the tile, in growing rings; linked: within reach of every Spire that stands.
        static bool Near(MatchState s, GameDefs d, int player, TilePos want, int rings, bool linked, out TilePos at)
        {
            var spires = Lattice.Spires(s, d, player);
            for (int ring = 0; ring <= rings; ring++)
                for (int dy = -ring; dy <= ring; dy++)
                    for (int dx = -ring; dx <= ring; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != ring) continue;
                        at = new TilePos(want.X + dx, want.Y + dy);
                        bool ok = true;
                        if (linked) for (int i = 0; i < spires.Count && ok; i++) ok = Lattice.Linked(d.lattice, at, spires[i].Origin);
                        if (ok && linked && spires.Count == 2) ok = Lattice.Closes(d.lattice, at, spires[0].Origin, spires[1].Origin);
                        if (ok && Lattice.CheckSpire(s, d, player, at) == LatticeResult.Ok) return true;
                    }
            at = default(TilePos);
            return false;
        }

        // The site that closes the biggest new triangle furthest toward the map's middle.
        static bool Outward(MatchState s, GameDefs d, int player, out TilePos at)
        {
            at = default(TilePos);
            var r = d.lattice;
            var spires = Lattice.Spires(s, d, player);
            if (spires.Count < 2) return false;
            int mx = s.Map.Width / 2, my = s.Map.Height / 2, best = 0;
            for (int i = 0; i < spires.Count; i++)
                for (int j = i + 1; j < spires.Count; j++)
                {
                    TilePos a = spires[i].Origin, b = spires[j].Origin;
                    if (!Lattice.Linked(r, a, b)) continue;
                    int cx = (a.X + b.X) / 2, cy = (a.Y + b.Y) / 2;
                    for (int y = cy - r.linkTiles; y <= cy + r.linkTiles; y += 2)
                        for (int x = cx - r.linkTiles; x <= cx + r.linkTiles; x += 2)
                        {
                            var t = new TilePos(x, y);
                            if (Lattice.Covers(s, d, player, x, y) || !Lattice.Closes(r, a, b, t)) continue;
                            int gain = (int)(HeroRoute.Isqrt(Geo.DistSq(Geo.TileCenter(new TilePos(cx, cy)), Geo.TileCenter(new TilePos(mx, my))))
                                - HeroRoute.Isqrt(Geo.DistSq(Geo.TileCenter(t), Geo.TileCenter(new TilePos(mx, my))))) / 100;
                            int score = Lattice.Area2(a, b, t) + gain + TowerWorth * TowersIn(s, d, player, a, b, t);
                            if (score <= 0 || gain <= -20 || score <= best || Lattice.CheckSpire(s, d, player, t) != LatticeResult.Ok) continue;
                            best = score; at = t;
                        }
                }
            return best > 0;
        }

        // The player's lane towers, standing or fallen, that the triangle would newly take in.
        static int TowersIn(MatchState s, GameDefs d, int player, TilePos a, TilePos b, TilePos c)
        {
            int n = 0;
            for (int i = 0; i < s.Buildings.Count; i++)
                if (s.Buildings[i].Owner == player && New(s, d, player, s.Buildings[i].Def, s.Buildings[i].Origin, a, b, c)) n++;
            for (int i = 0; i < s.Lattice.Fallen.Count; i++)
                if (s.Lattice.Fallen[i].Owner == player && New(s, d, player, s.Lattice.Fallen[i].Def, s.Lattice.Fallen[i].At, a, b, c)) n++;
            return n;
        }

        static bool New(MatchState s, GameDefs d, int player, int def, TilePos o, TilePos a, TilePos b, TilePos c)
        {
            var bd = d.buildings[def];
            if (bd.laneTier != 1 && bd.laneTier != 2) return false;
            int x = o.X + bd.width / 2, y = o.Y + bd.height / 2;
            return Lattice.Inside(a, b, c, x, y) && !Lattice.Covers(s, d, player, x, y);
        }

        static bool EnemyNear(MatchState s, int player, TilePos at, int tiles)
        {
            long reach = (long)tiles * Geo.Tile;
            var c = Geo.TileCenter(at);
            for (int k = 0; k < s.Units.Count; k++)
            {
                var u = s.Units[k];
                if (u.Hp > 0 && u.Owner != Camps.Neutral && Sides.Hostile(s, u.Owner, player) && Geo.DistSq(u.Pos, c) <= reach * reach) return true;
            }
            return false;
        }

        static bool Threatened(MatchState s, GameDefs d, int player, out TilePos at)
        {
            for (int i = s.Lattice.Fallen.Count - 1; i >= 0; i--)
            {
                var f = s.Lattice.Fallen[i];
                if (f.Owner != player || Lattice.CheckRecall(s, d, player, f.At) != LatticeResult.Ok) continue;
                if (!EnemyNear(s, player, f.At, d.lattice.botRecallEnemyTiles)) continue;
                at = f.At;
                return true;
            }
            at = default(TilePos);
            return false;
        }

        // An enemy fighter with enough others about it, where a Sweep may start.
        static bool Crowd(MatchState s, GameDefs d, int player, out TilePos at)
        {
            at = default(TilePos);
            if (Lattice.Triangles(s, d, player) == 0) return false;
            const long about = 3L * Geo.Tile * 3 * Geo.Tile;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (!Sides.Hostile(s, u.Owner, player) || !Lattice.WaveFighter(s, u)) continue;
                int n = 0;
                for (int k = 0; k < s.Units.Count; k++)
                    if (Sides.Hostile(s, s.Units[k].Owner, player) && Geo.DistSq(u.Pos, s.Units[k].Pos) <= about && Lattice.WaveFighter(s, s.Units[k])) n++;
                if (n < d.lattice.botSweepEnemies) continue;
                at = new TilePos(u.Pos.X / Geo.Tile, u.Pos.Y / Geo.Tile);
                if (Lattice.CheckSweep(s, d, player, at) == LatticeResult.Ok) return true;
            }
            return false;
        }
    }
}
