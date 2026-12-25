using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// The sites one building def fits on in a bot's town, and what each is worth to the bot: the sum of the placement's
    /// synergy preview, the neighbour pairs it would make and the Supply Line's roads. Everything that is the same for
    /// every site is worked out once, in Prepare, so that a site costs only the few buildings that matter to it.
    /// </summary>
    internal sealed class SiteScorer
    {
        struct Partner { public int Pair; public Building With; }

        readonly Modifiers.PreviewSum preview = new Modifiers.PreviewSum();
        readonly SupplyLine.SiteScorer supply = new SupplyLine.SiteScorer();
        readonly StreamNeighbours.Sites neighbours = new StreamNeighbours.Sites(); // the core game
        // In pair order, so all of a pair's partners follow each other.
        readonly List<Partner> partners = new List<Partner>();
        readonly List<Building> found = new List<Building>();
        readonly List<Building> generators = new List<Building>();
        GameDefs d;
        BuildingDef b;
        int def, pairWeight;
        // The tiles of the box round the town a site may cover.
        bool[] good = new bool[0];
        int boxX, boxY, boxW, boxH;

        /// <summary>For this def, over the tiles from (x0, y0) to (x1, y1). Off the corridor of corridorHalfWidth tiles
        /// from the hall toward the map centre, unless the building needs its own terrain.</summary>
        public void Prepare(MatchState s, GameDefs d, int player, int def, int x0, int y0, int x1, int y1, int corridorHalfWidth, int pairWeight)
        {
            this.d = d; this.def = def; this.pairWeight = pairWeight;
            b = d.buildings[def];
            preview.Prepare(s, d, player, def);
            supply.Prepare(s, d, player, def);
            neighbours.Prepare(s, d, player, def);
            partners.Clear();
            if (TownPlan.Counts(s, d) && d.plan.pairs != null)
                for (int k = 0; k < d.plan.pairs.Count; k++)
                {
                    found.Clear();
                    TownPlan.PairPartners(s, d, player, k, def, found);
                    foreach (var o in found) partners.Add(new Partner { Pair = k, With = o });
                }
            generators.Clear();
            if (b.requiresPower)
                for (int i = 0; i < s.Buildings.Count; i++)
                {
                    var g = s.Buildings[i];
                    if (g.Owner == player && d.buildings[g.Def].powerRadius > 0) generators.Add(g);
                }
            MarkGround(s, player, x0, y0, x1, y1, corridorHalfWidth);
        }

        // On the map, in the zone, free and of the right terrain, off the corridor. Buildings that need no terrain stay
        // off fertile soil and gold veins; buildings that do are let into the corridor, as their ground is where it is.
        void MarkGround(MatchState s, int player, int x0, int y0, int x1, int y1, int corridorHalfWidth)
        {
            var map = s.Map;
            boxX = Math.Max(0, x0); boxY = Math.Max(0, y0);
            boxW = Math.Max(0, Math.Min(map.Width - 1, x1) - boxX + 1); boxH = Math.Max(0, Math.Min(map.Height - 1, y1) - boxY + 1);
            if (good.Length < boxW * boxH) good = new bool[boxW * boxH];
            Terrain required = Terrain.Dirt;
            bool needsTerrain = !string.IsNullOrEmpty(b.requiresTerrain) && Enum.TryParse(b.requiresTerrain, out required);
            var zone = Placement.Zone.Of(s, d, player);
            // All in half-tiles from the hall centre: ahead of it toward the map centre, and near that line.
            long hx = zone.Hall.X * 2L + zone.Hall.W, hy = zone.Hall.Y * 2L + zone.Hall.H;
            long vx = map.Width - hx, vy = map.Height - hy, half = corridorHalfWidth * 2L, near = half * half * (vx * vx + vy * vy);
            for (int j = 0, i = 0; j < boxH; j++)
                for (int k = 0; k < boxW; k++, i++)
                {
                    int x = boxX + k, y = boxY + j;
                    good[i] = false;
                    if (!zone.Contains(x, y) || s.Occupancy.BuildingAt(new TilePos(x, y)) != 0) continue;
                    var terrain = map.At(x, y);
                    if (terrain == Terrain.Forest) continue;
                    if (needsTerrain) { good[i] = terrain == required; continue; }
                    if (terrain == Terrain.Fertile || terrain == Terrain.GoldVein) continue;
                    long tx = x * 2L + 1 - hx, ty = y * 2L + 1 - hy, cross = tx * vy - ty * vx;
                    good[i] = tx * vx + ty * vy <= 0 || cross * cross > near;
                }
        }

        /// <summary>Every tile of the footprint is good ground, and one of the player's generators, built or still a site,
        /// has it in range when the building needs power.</summary>
        public bool Fits(int x, int y)
        {
            int left = x - boxX, top = y - boxY;
            if (left < 0 || top < 0 || left + b.width > boxW || top + b.height > boxH) return false;
            for (int j = top; j < top + b.height; j++)
                for (int k = left; k < left + b.width; k++)
                    if (!good[j * boxW + k]) return false;
            if (!b.requiresPower) return true;
            for (int i = 0; i < generators.Count; i++)
            {
                var g = generators[i];
                var gd = d.buildings[g.Def];
                if (Modifiers.Gap(x, b.width, g.Origin.X, gd.width) <= gd.powerRadius
                    && Modifiers.Gap(y, b.height, g.Origin.Y, gd.height) <= gd.powerRadius) return true;
            }
            return false;
        }

        public int Score(int x, int y)
        {
            int score = preview.At(x, y) + supply.At(x, y) + neighbours.At(x, y), paired = -1;
            for (int i = 0; i < partners.Count; i++)
            {
                if (partners[i].Pair == paired || !TownPlan.Pairs(d, partners[i].Pair, def, x, y, partners[i].With)) continue;
                paired = partners[i].Pair; // a pair counts once
                score += pairWeight;
            }
            return score;
        }
    }
}
