using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Peoples round: how the bot plays the Standing Groves and the Ice Galleries. It keeps no memory and reads only what
    /// its player could see; it does nothing for a player of another race.
    /// <para>Elves: it rests a wood building whose grove would pay at least groves.botRestPercent of a worked one's
    /// wood (and puts workers back when the grove thins); it regrows between a lane tower and an enemy that has come
    /// within groves.botRegrowEnemyTiles of it, else beside a resting wood building; it strikes the camp of a support
    /// building under groves.botStrikeHpPercent health with an enemy near, for a site by the hall.</para>
    /// <para>Glacians: it keeps a mouth at the hall and digs up to galleries.botMouths more behind its forward hero,
    /// on surveyed ground; it opens a Sinkhole under an enemy wall or a crowd of enemies near a mouth; it calls Deep
    /// Winter while two of its heroes are on the enemy's half. Retreating through a mouth needs no bot: the heroes do
    /// that themselves.</para>
    /// </summary>
    public static class BotGrovesGalleries
    {
        const int SlowEvery = 50;

        public static void Think(MatchState s, GameDefs d, int player, List<Command> output)
        {
            if (d.groves != null && Groves.Plays(s, player)) Elf(s, d, player, output);
            if (d.galleries != null && Galleries.Plays(s, player)) Glacian(s, d, player, output);
        }

        // ---------------- Elves ----------------

        static void Elf(MatchState s, GameDefs d, int player, List<Command> output)
        {
            if (s.Tick % SlowEvery != 0) return;
            var r = d.groves;
            Building resting = null;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner != player || !b.Complete || b.Hp <= 0 || !Groves.GivesWood(d, b.Def)) continue;
                int pays = Math.Min(Groves.TilesNear(s, d, b), r.maxTiles) * r.woodPerTilePerMinute;
                bool rest = r.botRestPercent > 0 && pays * 100 >= r.botWorkedWoodPerMinute * r.botRestPercent;
                if (rest && (b.Assigned > 0 || !b.HandSet)) output.Add(new SetWorkers { Player = player, BuildingId = b.Id, Count = 0 });
                else if (!rest && b.HandSet && b.Assigned == 0) output.Add(new AutoWorkers { Player = player, BuildingId = b.Id });
                if (rest && resting == null) resting = b;
            }

            if (Groves.RegrowTicksLeft(s, player) == 0)
            {
                if (!RegrowAtThreat(s, d, player, output) && resting != null) RegrowBeside(s, d, player, resting, output);
            }
            StrikeThreatened(s, d, player, output);
        }

        // A hedge between a lane tower and the first enemy near it.
        static bool RegrowAtThreat(MatchState s, GameDefs d, int player, List<Command> output)
        {
            long reach = (long)d.groves.botRegrowEnemyTiles * Geo.Tile;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner != player || b.Hp <= 0) continue;
                int tier = d.buildings[b.Def].laneTier;
                if (tier != 1 && tier != 2) continue;
                var c = new Vec2i(b.Origin.X * Geo.Tile + Geo.Tile, b.Origin.Y * Geo.Tile + Geo.Tile);
                var u = EnemyNear(s, player, c, reach);
                if (u == null) continue;
                var at = new TilePos((c.X + u.Pos.X) / 2 / Geo.Tile, (c.Y + u.Pos.Y) / 2 / Geo.Tile);
                if (Groves.CheckRegrow(s, d, player, at) != RegrowResult.Ok) continue;
                output.Add(new Regrow { Player = player, At = at });
                return true;
            }
            return false;
        }

        // New forest in a resting building's grove, where the most ground is open.
        static void RegrowBeside(MatchState s, GameDefs d, int player, Building b, List<Command> output)
        {
            int best = 0;
            var at = default(TilePos);
            int reach = Math.Max(2, d.groves.groveRadius - 1);
            for (int k = 0; k < 8; k++)
            {
                var t = new TilePos(b.Origin.X + Dx8[k] * reach, b.Origin.Y + Dy8[k] * reach);
                if (Groves.CheckRegrow(s, d, player, t) != RegrowResult.Ok) continue;
                int open = 0, rad = d.groves.regrowRadius;
                for (int y = t.Y - rad; y <= t.Y + rad; y++)
                    for (int x = t.X - rad; x <= t.X + rad; x++)
                        if (Groves.Plantable(s, d, x, y)) open++;
                if (open > best) { best = open; at = t; }
            }
            if (best >= 4) output.Add(new Regrow { Player = player, At = at });
        }

        static readonly int[] Dx8 = { 1, 1, 0, -1, -1, -1, 0, 1 };
        static readonly int[] Dy8 = { 0, 1, 1, 1, 0, -1, -1, -1 };

        // A hurt support building with an enemy at the door rolls to the far side of the hall.
        static void StrikeThreatened(MatchState s, GameDefs d, int player, List<Command> output)
        {
            var r = d.groves;
            if (r.botStrikeHpPercent <= 0 || s.Players[player].Wood < r.strikeCostWood * 1000) return;
            long reach = (long)r.botStrikeEnemyTiles * Geo.Tile;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner != player || !b.Complete || b.Hp <= 0 || !Groves.Movable(s, d, b)) continue;
                if ((long)b.Hp * 100 >= (long)TownTech.MaxHp(s, d, b) * r.botStrikeHpPercent) continue;
                var def = d.buildings[b.Def];
                var c = new Vec2i(b.Origin.X * Geo.Tile + def.width * Geo.Tile / 2, b.Origin.Y * Geo.Tile + def.height * Geo.Tile / 2);
                var u = EnemyNear(s, player, c, reach);
                if (u == null) continue;
                // Sites on the side of the hall away from that enemy, nearest the hall first.
                var hall = s.Map.TownHalls[player];
                int sx = u.Pos.X / Geo.Tile >= hall.X + 1 ? -1 : 1, sy = u.Pos.Y / Geo.Tile >= hall.Y + 1 ? -1 : 1;
                for (int ring = 3; ring <= 7; ring++)
                    for (int k = 0; k < 3; k++)
                    {
                        var to = new TilePos(hall.X + 1 + sx * (k == 1 ? 0 : ring), hall.Y + 1 + sy * (k == 0 ? 0 : ring));
                        if (Groves.CheckStrike(s, d, player, b.Id, to, out _) != StrikeResult.Ok) continue;
                        output.Add(new StrikeCamp { Player = player, BuildingId = b.Id, Origin = to });
                        return;
                    }
                return; // one try a think
            }
        }

        static Unit EnemyNear(MatchState s, int player, Vec2i c, long reach)
        {
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (u.Hp <= 0 || u.Owner == Camps.Neutral || !Sides.Hostile(s, u.Owner, player)) continue;
                if (Geo.DistSq(u.Pos, c) <= reach * reach) return u;
            }
            return null;
        }

        // ---------------- Glacians ----------------

        static void Glacian(MatchState s, GameDefs d, int player, List<Command> output)
        {
            var r = d.galleries;
            var p = s.Players[player];
            long gold = p.Gold;
            long reserve = (long)r.botReserveGold * 1000;
            var hallOrigin = s.Map.TownHalls[player];
            var hall = new Vec2i(hallOrigin.X * Geo.Tile + 3 * Geo.Tile / 2, hallOrigin.Y * Geo.Tile + 3 * Geo.Tile / 2);

            if (s.Tick % SlowEvery == 0 && p.Wood >= r.mouth.costWood * 1000 && gold >= r.mouth.costGold * 1000 + reserve)
            {
                int have = Galleries.MouthCount(s, d, player);
                if (have == 0)
                {
                    if (HomeMouth(s, d, player, hallOrigin, output)) gold -= r.mouth.costGold * 1000;
                }
                else if (have < 1 + r.botMouths && have < r.maxMouths)
                {
                    if (ForwardMouth(s, d, player, hall, output)) gold -= r.mouth.costGold * 1000;
                }
            }

            if (Galleries.SinkholeTicksLeft(s, player) == 0 && gold >= r.sinkholeCostGold * 1000 + reserve && SinkholeTarget(s, d, player, out var at))
            {
                output.Add(new Sinkhole { Player = player, At = at });
                gold -= r.sinkholeCostGold * 1000;
            }

            if (Galleries.WinterTicksLeft(s, player) == 0 && gold >= r.deepWinterCostGold * 1000 + reserve)
            {
                var enemyHall = s.Map.TownHalls[Sides.Rival(s, player)];
                var far = new Vec2i(enemyHall.X * Geo.Tile + 3 * Geo.Tile / 2, enemyHall.Y * Geo.Tile + 3 * Geo.Tile / 2);
                int across = 0, first = Teams.First(s, player);
                for (int slot = 0; slot < s.TeamSize; slot++)
                {
                    var u = HeroSystem.HeroUnit(s, s.Heroes[first + slot]);
                    if (u != null && Geo.DistSq(u.Pos, far) < Geo.DistSq(u.Pos, hall)) across++;
                }
                if (across >= Math.Min(2, s.TeamSize)) output.Add(new DeepWinter { Player = player });
            }
        }

        // The first free spot three tiles off the hall, the side facing the map's middle first.
        static bool HomeMouth(MatchState s, GameDefs d, int player, TilePos hall, List<Command> output)
        {
            int sx = hall.X + 1 < s.Map.Width / 2 ? 1 : -1, sy = hall.Y + 1 < s.Map.Height / 2 ? 1 : -1;
            for (int ring = 3; ring <= 6; ring++)
                for (int k = 0; k < 8; k++)
                {
                    var at = new TilePos(hall.X + 1 + sx * Dx8[k] * ring, hall.Y + 1 + sy * Dy8[k] * ring);
                    if (Galleries.CheckMouth(s, d, player, at) != GalleryResult.Ok) continue;
                    output.Add(new DigMouth { Player = player, At = at });
                    return true;
                }
            return false;
        }

        // On the surveyed spot nearest the forward hero that lies behind it and well away from every mouth it has.
        static bool ForwardMouth(MatchState s, GameDefs d, int player, Vec2i hall, List<Command> output)
        {
            var r = d.galleries;
            Unit forward = null;
            long farthest = -1;
            int first = Teams.First(s, player);
            for (int slot = 0; slot < s.TeamSize; slot++)
            {
                var u = HeroSystem.HeroUnit(s, s.Heroes[first + slot]);
                if (u == null) continue;
                long dist = Geo.DistSq(u.Pos, hall);
                if (dist > farthest) { farthest = dist; forward = u; }
            }
            if (forward == null) return false;
            long behind = (long)r.botBehindTiles * Geo.Tile;
            long heroDist = HeroRoute.Isqrt(farthest);
            int def = Galleries.MouthDef(d);
            Survey best = null;
            long bestSq = long.MaxValue;
            var surveys = s.Galleries.Surveys;
            for (int i = 0; i < surveys.Count; i++)
            {
                var v = surveys[i];
                if (v.Owner != player) continue;
                var c = Geo.TileCenter(v.At);
                if (HeroRoute.Isqrt(Geo.DistSq(c, hall)) + behind > heroDist) continue;
                bool crowded = false;
                for (int k = 0; k < s.Buildings.Count && !crowded; k++)
                {
                    var b = s.Buildings[k];
                    crowded = b.Def == def && b.Owner == player && Math.Abs(b.Origin.X - v.At.X) <= r.minGainTiles && Math.Abs(b.Origin.Y - v.At.Y) <= r.minGainTiles;
                }
                if (crowded) continue;
                long sq = Geo.DistSq(c, forward.Pos);
                if (sq < bestSq) { bestSq = sq; best = v; }
            }
            if (best == null) return false;
            for (int ring = 0; ring <= r.surveyRadius; ring++)
                for (int dy = -ring; dy <= ring; dy++)
                    for (int dx = -ring; dx <= ring; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != ring) continue;
                        var at = new TilePos(best.At.X + dx, best.At.Y + dy);
                        if (Galleries.CheckMouth(s, d, player, at) != GalleryResult.Ok) continue;
                        output.Add(new DigMouth { Player = player, At = at });
                        return true;
                    }
            return false;
        }

        // An enemy wall piece within reach of a mouth, else the middle of a crowd of enemies there.
        static bool SinkholeTarget(MatchState s, GameDefs d, int player, out TilePos at)
        {
            at = default(TilePos);
            var r = d.galleries;
            var mouths = Galleries.Mouths(s, d, player);
            if (mouths.Count == 0) return false;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Hp <= 0 || !Sides.Hostile(s, b.Owner, player) || !Walls.IsPieceDef(s, b.Def)) continue;
                if (Galleries.CheckSinkhole(s, d, player, b.Origin) != GalleryResult.Ok) continue;
                at = b.Origin;
                return true;
            }
            for (int m = 0; m < mouths.Count; m++)
            {
                int n = 0;
                long sx = 0, sy = 0;
                for (int i = 0; i < s.Units.Count; i++)
                {
                    var u = s.Units[i];
                    if (u.Hp <= 0 || u.Owner == Camps.Neutral || !Sides.Hostile(s, u.Owner, player)) continue;
                    int tx = u.Pos.X / Geo.Tile, ty = u.Pos.Y / Geo.Tile;
                    if (Math.Abs(tx - mouths[m].Origin.X) > r.sinkholeReachTiles || Math.Abs(ty - mouths[m].Origin.Y) > r.sinkholeReachTiles) continue;
                    n++; sx += tx; sy += ty;
                }
                if (n < r.botSinkholeEnemies) continue;
                at = new TilePos((int)(sx / n), (int)(sy / n));
                if (Galleries.CheckSinkhole(s, d, player, at) == GalleryResult.Ok) return true;
            }
            return false;
        }
    }
}
