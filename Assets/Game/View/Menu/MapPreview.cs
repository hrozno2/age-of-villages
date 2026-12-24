using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// A small picture of a map for the map picker, drawn from the same generator the match uses: terrain, the lane
    /// roads, the arroyo's railway, camps, lane towers and the two town halls in the side colours.
    /// </summary>
    public static class MapPreview
    {
        public static Texture2D Make(MapLayout layout, int seed, int size = 192)
        {
            var map = MapGenerator.Create(layout, seed);
            Woods.Grow(map, seed); // as the match does
            float scale = size / (float)Mathf.Max(map.Width, map.Height);
            int w = Mathf.Max(1, Mathf.RoundToInt(map.Width * scale)), h = Mathf.Max(1, Mathf.RoundToInt(map.Height * scale));
            float sx = map.Width / (float)w, sy = map.Height / (float)h;
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int tx = Mathf.Min(map.Width - 1, (int)(x * sx)), ty = Mathf.Min(map.Height - 1, (int)(y * sy));
                    px[y * w + x] = Tile(layout, map.At(tx, ty));
                }

            var roads = MapView.RoadLines(map);
            var road = (Color32)Palette.Road;
            for (int i = 0; i + 1 < roads.Length; i += 2) Line(px, w, h, roads[i] * scale, roads[i + 1] * scale, 1.6f * scale + 0.6f, road);

            // Content wave: where every lane is a rail bed, the rails are drawn down it.
            if (FrontierView.Railed(map))
                for (int i = 0; i + 1 < roads.Length; i += 2) Line(px, w, h, roads[i] * scale, roads[i + 1] * scale, 0.7f, (Color32)Palette.Iron);

            if (map.Arroyo != null && map.Arroyo.Length > 1)
            {
                var bed = (Color32)Palette.TimberDark;
                var rail = (Color32)Palette.Iron;
                for (int i = 0; i + 1 < map.Arroyo.Length; i++)
                {
                    var a = Center(map.Arroyo[i], scale); var b = Center(map.Arroyo[i + 1], scale);
                    Line(px, w, h, a, b, 1.6f, bed);
                    Line(px, w, h, a, b, 0.6f, rail);
                }
            }

            if (map.Camps != null)
                foreach (var c in map.Camps) Dot(px, w, h, Center(c.Pos, scale), 2.2f, new Color32(120, 70, 140, 255));
            foreach (var t in map.LaneTowers)
                Dot(px, w, h, Center(t.Origin, scale) + Vector2.one * scale, 2f, Side(t.Owner, true));
            for (int p = 0; p < map.TownHalls.Length; p++)
            {
                var c = Center(map.TownHalls[p], scale) + Vector2.one * 1.5f * scale;
                Dot(px, w, h, c, 6f, new Color32(30, 20, 12, 255));
                Dot(px, w, h, c, 4.6f, Side(p, false));
            }

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "Map preview " + layout, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        static Color32 Side(int owner, bool light)
        {
            if (owner > 1) return Palette.Team(owner); // an allied town of the final battle
            var c = owner == 0 ? (light ? HudArt.AllyLight : HudArt.Ally) : (light ? HudArt.EnemyLight : HudArt.Enemy);
            return c;
        }

        static Vector2 Center(TilePos t, float scale) { return new Vector2((t.X + 0.5f) * scale, (t.Y + 0.5f) * scale); }

        static Color32 Tile(MapLayout layout, Sim.Terrain t)
        {
            switch (t)
            {
                case Sim.Terrain.Forest: return Palette.Pine;
                case Sim.Terrain.GoldVein: return Palette.GoldFleck;
                case Sim.Terrain.Fertile: return Palette.FertileSoil;
                case Sim.Terrain.Ice: case Sim.Terrain.Lava: return HazardTerrainView.PreviewColor(t); // hazards round
                default: return MapTerrainView.PreviewColor(layout, t, Palette.Terrain(t));
            }
        }

        static void Dot(Color32[] px, int w, int h, Vector2 c, float r, Color32 col)
        {
            for (int y = Mathf.Max(0, (int)(c.y - r)); y <= Mathf.Min(h - 1, (int)(c.y + r)); y++)
                for (int x = Mathf.Max(0, (int)(c.x - r)); x <= Mathf.Min(w - 1, (int)(c.x + r)); x++)
                    if ((new Vector2(x + 0.5f, y + 0.5f) - c).sqrMagnitude <= r * r) px[y * w + x] = col;
        }

        static void Line(Color32[] px, int w, int h, Vector2 a, Vector2 b, float half, Color32 c)
        {
            float x0 = Mathf.Min(a.x, b.x) - half, x1 = Mathf.Max(a.x, b.x) + half;
            float y0 = Mathf.Min(a.y, b.y) - half, y1 = Mathf.Max(a.y, b.y) + half;
            var ab = b - a;
            float len2 = Mathf.Max(1e-4f, ab.sqrMagnitude);
            for (int y = Mathf.Max(0, (int)y0); y <= Mathf.Min(h - 1, (int)y1); y++)
                for (int x = Mathf.Max(0, (int)x0); x <= Mathf.Min(w - 1, (int)x1); x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
                    if ((a + ab * t - p).sqrMagnitude <= half * half) px[y * w + x] = c;
                }
        }
    }
}
