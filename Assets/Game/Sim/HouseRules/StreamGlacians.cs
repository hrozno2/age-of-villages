using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>Opens a gallery on this trail.</summary>
    public sealed class OpenGallery : Command
    {
        public int Lane;
    }

    [Serializable]
    public class GalleryNumbers
    {
        /// <summary>The people, the mechanic's name and its words on the setup's card; the buildings the people does without.</summary>
        public string race, name, cardText;
        public List<string> without;
        /// <summary>Ticks a mouth stays open and the wait after it shut (twice that after it was razed); the ticks under the ice, the last warnTicks of them with a warning, and how long soldiers stand dazed.</summary>
        public int openTicks, waitTicks, travelTicks, warnTicks, dazeTicks;
        /// <summary>The mouth stands this many tiles short of the enemy's next building; Break the Ice dazes this far round it (milli-tiles).</summary>
        public int stopTiles, breakReach;
    }

    /// <summary>
    /// Glacians: open a mouth on one trail, and for a while that trail's soldiers go under the ice and come up there
    /// together, dazed. Everybody sees the mouth and can break it, which ends it.
    /// </summary>
    public static class StreamGlacians
    {
        static GalleryNumbers Rules(GameDefs d) { return StreamDeep.Rules(d).gallery; }

        /// <summary>The player's gallery, or null for another people.</summary>
        public static DeepSide Of(MatchState s, GameDefs d, int player) { return StreamDeep.Side(s, d, player, StreamRaces.Glacian); }

        /// <summary>Whether the player is Glacian and its people does without this building.</summary>
        internal static bool Without(MatchState s, GameDefs d, int player, string building)
        {
            var without = StreamDeep.Rules(d) == null || !StreamRaces.Is(s, d, player, StreamRaces.Glacian) ? null : Rules(d).without;
            return without != null && without.Contains(building);
        }

        /// <summary>Whether the building is a mouth now open or being dug.</summary>
        public static bool IsMouth(MatchState s, Building b)
        {
            var sides = s.HouseRules.Deep.Sides;
            return b.Owner >= 0 && b.Owner < sides.Length && sides[b.Owner].Mouth == b.Id;
        }

        /// <summary>Ticks until soldiers come up, while the warning runs; else 0.</summary>
        public static int WarnLeft(MatchState s, GameDefs d, int player)
        {
            var x = Of(s, d, player);
            int left = x == null || x.Under.Count == 0 ? 0 : x.UpAt - s.Tick;
            return left <= Rules(d).warnTicks ? Math.Max(0, left) : 0;
        }

        public static bool CanOpen(MatchState s, GameDefs d, int player, int lane)
        {
            var x = Of(s, d, player);
            return x != null && x.Mouth == 0 && x.Wait == 0 && lane >= 0 && lane < Lanes.Count(s.Map) && Site(s, d, player, lane, out _);
        }

        // The open ground nearest the trail where the mouth would stand, plugging no pass.
        static bool Site(MatchState s, GameDefs d, int player, int lane, out TilePos at)
        {
            var stop = StreamPlaces.Stop(s, d, player, lane, Rules(d).stopTiles);
            int turn = Stream.Turn(s, d, player);
            for (int ring = 2; ring < 12; ring++)
                for (int y = -ring; y <= ring; y++)
                    for (int x = -ring; x <= ring; x++)
                    {
                        at = new TilePos(stop.X / Geo.Tile + x * turn, stop.Y / Geo.Tile + y * turn);
                        if ((Math.Abs(x) == ring || Math.Abs(y) == ring) && Free(s, d, at)) return true;
                    }
            at = default(TilePos);
            return false;
        }

        // Beside the railway, not on it, with room for everybody who comes up: a big wave fills the three tiles round the mouth.
        static bool Free(MatchState s, GameDefs d, TilePos at)
        {
            if (TrainSystem.Near(s, d, Geo.TileCenter(at), 3 * Geo.Tile)) return false;
            for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) if (!Galleries.Open(s, new TilePos(at.X + x, at.Y + y))) return false;
            var t = s.Map.At(at.X, at.Y);
            return t != Terrain.Forest && !TerrainRules.Unbuildable(t) && !GrovesAndGalleries.AnyoneOn(s, at, 1, 1);
        }

        internal static bool Apply(MatchState s, GameDefs d, Command c)
        {
            if (!(c is OpenGallery o)) return false;
            if (!CanOpen(s, d, o.Player, o.Lane) || !Site(s, d, o.Player, o.Lane, out var at)) return true;
            var b = new Building { Id = s.NextEntityId++, Owner = o.Player, Def = Galleries.MouthDef(d), Origin = at, Hp = 1 };
            s.Buildings.Add(b);
            s.Occupancy.Set(b, d.buildings[b.Def]);
            var x = Of(s, d, o.Player);
            x.Lane = o.Lane; x.Mouth = b.Id; x.OpenLeft = Rules(d).openTicks; x.Uses++;
            Tell(s, HouseRuleEventKind.GalleryOpen, o.Player, o.Lane, 0, Geo.TileCenter(at));
            return true;
        }

        static void Tell(MatchState s, HouseRuleEventKind kind, int player, int lane, int soldiers, Vec2i at)
        {
            s.HouseRules.Add(new HouseRuleEvent { Tick = s.Tick, Kind = kind, Player = player, Hero = lane, Gold = soldiers, At = at });
        }

        internal static void Step(MatchState s, GameDefs d)
        {
            for (int p = 0; p < s.Players.Length; p++)
            {
                var x = Of(s, d, p);
                if (x == null) continue;
                if (x.Mouth == 0) { if (x.Wait > 0) x.Wait--; continue; }
                var b = s.Buildings.Find(o => o.Id == x.Mouth);
                if (b == null || b.Hp <= 0)
                {
                    s.Units.AddRange(x.Under); // still at the door they went in by: they walk
                    x.Under.Clear();
                    x.Mouth = 0; x.Razed++;
                    x.Wait = 2 * Wait(s, d, p);
                    Tell(s, HouseRuleEventKind.GalleryRazed, p, x.Lane, 0, default(Vec2i));
                    continue;
                }
                if (!b.Complete) { BuilderSystem.Grow(s, d, b, d.buildings[b.Def]); continue; }
                if (x.OpenLeft > 0) x.OpenLeft--;
                if (x.Under.Count > 0 && s.Tick >= x.UpAt) ComeUp(s, d, p, x, b);
                if (x.OpenLeft > 0 || x.Under.Count > 0) continue;
                s.Occupancy.Clear(b, d.buildings[b.Def]);
                s.Buildings.Remove(b);
                x.Mouth = 0;
                x.Wait = Wait(s, d, p);
            }
        }

        static int Wait(MatchState s, GameDefs d, int p) { return Rules(d).waitTicks * (100 - BuildBoard.Sum(s, d, p, o => o.galleryWaitLess)) / 100; }

        static void ComeUp(MatchState s, GameDefs d, int p, DeepSide x, Building mouth)
        {
            var taken = new List<TilePos>();
            foreach (var u in x.Under)
            {
                if (WaveSystem.FreeTileNear(s, d, p, x.Lane, mouth.Origin, taken, out var tile)) { taken.Add(tile); u.Pos = Geo.TileCenter(tile); }
                u.StunTicks = StreamNeighbours.WakesUp(d, u) ? 0 : Rules(d).dazeTicks;
                s.Units.Add(u);
            }
            var at = Geo.TileCenter(mouth.Origin);
            Tell(s, HouseRuleEventKind.GalleryUp, p, x.Lane, x.Under.Count, at);
            x.Under.Clear();
            int daze = BuildBoard.Sum(s, d, p, o => o.galleryDaze);
            long reach = (long)Rules(d).breakReach * Rules(d).breakReach;
            if (daze > 0) foreach (var u in s.Units) if (BuildBoard.IsFoe(s, u, p) && Geo.DistSq(u.Pos, at) <= reach) u.StunTicks = Math.Max(u.StunTicks, daze);
        }

        /// <summary>A soldier just left its building: on the gallery's trail it goes under, unless it flies.</summary>
        internal static void Sent(MatchState s, GameDefs d, Building from, Unit soldier)
        {
            var x = Of(s, d, from.Owner);
            if (x == null || x.Mouth == 0 || x.OpenLeft == 0 || soldier.Lane != x.Lane || StreamLate.Flies(s, d, soldier)) return;
            if (!s.Buildings.Exists(b => b.Id == x.Mouth && b.Complete) || !s.Units.Remove(soldier)) return;
            if (x.Under.Count == 0) x.UpAt = s.Tick + Math.Max(Rules(d).warnTicks, Rules(d).travelTicks * (100 - BuildBoard.Sum(s, d, from.Owner, o => o.galleryTravelLess)) / 100);
            soldier.Waits = false; // it comes up together with the others, and fights at once
            x.Under.Add(soldier);
        }

        /// <summary>The bot opens a gallery whenever it may, on the trail most of its working buildings send to.</summary>
        internal static void Bot(MatchState s, GameDefs d, int player, List<Command> output)
        {
            if (Of(s, d, player) == null) return;
            int best = -1, most = 1;
            for (int lane = 0; lane < Lanes.Count(s.Map); lane++)
            {
                int n = 0;
                foreach (var post in s.HouseRules.Posts)
                    if (post.Lane == lane && s.Buildings.Exists(b => b.Id == post.Building && b.Owner == player && Stream.Works(d, b))) n++;
                if (n > most && CanOpen(s, d, player, lane)) { most = n; best = lane; }
            }
            if (best >= 0) output.Add(new OpenGallery { Player = player, Lane = best });
        }
    }
}
