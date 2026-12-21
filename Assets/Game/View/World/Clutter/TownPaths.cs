using System.Collections.Generic;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The ground a town wears down (view only): the trodden paths of the <see cref="ClutterPlan"/>, a worn patch before
    /// every door and grime along the walls. Kept in one small mask over the whole ground (red: how trodden, green: how
    /// near a wall), painted again only when a building appears or goes, and drawn by the desert ground shader, which
    /// frays its edges. Medium and High graphics; Low keeps the worn earth under each building.
    /// </summary>
    public sealed class TownPaths
    {
        const int PerTile = 4;
        static readonly int PathMap = Shader.PropertyToID("_PathMap"), PathColor = Shader.PropertyToID("_PathColor");

        readonly int n;
        readonly float min;
        readonly byte[] px;
        readonly Texture2D tex;

        public Texture2D Mask { get { return tex; } }

        public TownPaths(float min, float span)
        {
            this.min = min;
            n = Mathf.RoundToInt(span * PerTile);
            px = new byte[n * n * 2];
            tex = new Texture2D(n, n, TextureFormat.RG16, false, true) { name = "Town paths", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        }

        /// <summary>Gives the mask to a ground material; false when its shader has no use for it (Low).</summary>
        public bool Wear(Material ground, Color trail)
        {
            if (ground == null || !ground.HasProperty(PathMap)) return false;
            if (ground.GetTexture(PathMap) != tex) { ground.SetTexture(PathMap, tex); ground.SetColor(PathColor, trail); }
            return true;
        }

        /// <summary>Paints the mask in memory only, so it may run on another thread; <see cref="Show"/> puts it on the ground.</summary>
        public void Paint(List<ClutterSite> sites, ClutterPlan plan, List<Vector4> wild)
        {
            System.Array.Clear(px, 0, px.Length);
            for (int i = 0; i < sites.Count; i++)
            {
                Skirt(sites[i].Plot);
                if (float.IsNaN(sites[i].Door)) continue;
                var d = ClutterPlan.Doorstep(sites[i]);
                Line(d + new Vector2(-0.3f, -0.1f), d + new Vector2(0.3f, -0.2f), 0.8f, 1f);
            }
            for (int i = 0; i < plan.Trails.Count; i++)
            {
                var t = plan.Trails[i];
                int use = Mathf.Min(4, plan.TrailUse[i]);
                Line(new Vector2(t.x, t.y), new Vector2(t.z, t.w), 0.44f + 0.09f * use, 0.72f + 0.07f * use);
            }
            for (int i = 0; i < wild.Count; i++) Line(new Vector2(wild[i].x, wild[i].y), new Vector2(wild[i].z, wild[i].w), 0.6f, 0.75f);
        }

        public void Show()
        {
            tex.SetPixelData(px, 0);
            tex.Apply(false, false);
        }

        // Grime and scuffed earth within a tile and a bit of the walls.
        void Skirt(RectInt p)
        {
            const float reach = 1.2f;
            int x0 = Cell(p.xMin - reach), x1 = Cell(p.xMax + reach), y0 = Cell(p.yMin - reach), y1 = Cell(p.yMax + reach);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float wx = min + (x + 0.5f) / PerTile, wy = min + (y + 0.5f) / PerTile;
                    float dx = Mathf.Max(0f, Mathf.Max(p.xMin - wx, wx - p.xMax)), dy = Mathf.Max(0f, Mathf.Max(p.yMin - wy, wy - p.yMax));
                    Raise((y * n + x) * 2 + 1, 1f - Mathf.Sqrt(dx * dx + dy * dy) / reach);
                }
        }

        void Line(Vector2 a, Vector2 b, float half, float strength)
        {
            float wide = half * 1.5f;
            int x0 = Cell(Mathf.Min(a.x, b.x) - wide), x1 = Cell(Mathf.Max(a.x, b.x) + wide);
            int y0 = Cell(Mathf.Min(a.y, b.y) - wide), y1 = Cell(Mathf.Max(a.y, b.y) + wide);
            var ab = b - a;
            float len = Mathf.Max(1e-4f, ab.sqrMagnitude);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    var w = new Vector2(min + (x + 0.5f) / PerTile, min + (y + 0.5f) / PerTile);
                    float t = Mathf.Clamp01(Vector2.Dot(w - a, ab) / len);
                    float far = (a + ab * t - w).magnitude / (half * (0.75f + 0.6f * Noise.Value(w.x * 0.8f, w.y * 0.8f, 8803)));
                    Raise((y * n + x) * 2, strength * (1f - far));
                }
        }

        int Cell(float v) { return Mathf.Clamp(Mathf.FloorToInt((v - min) * PerTile), 0, n - 1); }

        void Raise(int i, float v)
        {
            if (v <= 0f) return;
            byte b = (byte)(Mathf.Min(1f, v) * 255f);
            if (b > px[i]) px[i] = b;
        }

        public void Release() { if (tex != null) Object.Destroy(tex); }
    }
}
