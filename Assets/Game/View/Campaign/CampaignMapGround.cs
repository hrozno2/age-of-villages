using System;
using System.Collections.Generic;
using AgeOfVillages.Sim.Campaign;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The ground of the campaign's war-table map: one texture made in code from the owner's world picture. The picture
    /// is read once for its coastline only (land or sea); its own colours and lettering are thrown away. Every piece of
    /// land then belongs to the nearest region on its own landmass, and is washed in the colour of whoever holds that
    /// region, on worn parchment with a faded sea, inked borders, a bright brass line round the player's land and a
    /// burnt edge. The slow part (reading the picture, the coast, the regions) runs once; <see cref="Paint"/> only
    /// re-inks the land and runs when a region changes hands.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class CampaignMapGround
    {
        public const int W = 1024, H = 724;

        const byte Sea = 255, Wild = 254;
        const short Far = 30000;
        const int Open = 4;             // strokes thinner than twice this (the picture's lettering) are not land
        const int BandPixels = 7;       // the strong wash along a holder's border
        const float MaxReach = 0.105f;  // land further than this share of the width from every region is nobody's

        static readonly Color32 Ink = new Color32(52, 36, 22, 255);
        static readonly Color32 SeaColour = new Color32(150, 160, 146, 255);
        static readonly Color32 Parchment = new Color32(226, 208, 168, 255);
        static readonly Color32 Unclaimed = new Color32(205, 190, 155, 255);
        static readonly Color32 Unknown = new Color32(240, 232, 212, 255);
        static readonly Color32 WildColour = new Color32(222, 214, 196, 255);
        static readonly Color32 Burnt = new Color32(70, 45, 22, 255);
        static readonly Color32 BrassLine = new Color32(255, 226, 120, 255);

        CampaignDefs defs;
        readonly byte[] region = new byte[W * H];   // the region a pixel belongs to, or Sea, or Wild
        readonly bool[] line = new bool[W * H];     // a thin line between two regions
        readonly byte[] shade = new byte[W * H];    // paper mottling, 128 = none
        readonly byte[] edge = new byte[W * H];     // burnt edge, 0..255
        readonly short[] dist = new short[W * H];   // scratch: distance (in thirds of a pixel) to the holder's border
        readonly byte[] code = new byte[W * H];     // scratch: who holds a pixel
        readonly Color32[] pixels = new Color32[W * H];
        readonly int[] land;                        // the land pixels, in raster order
        readonly int[] owners;                      // the holders painted last (to skip a repaint that changes nothing)
        int paintedPlayer = -2;

        /// <summary>The finished ground: set as a background image.</summary>
        public readonly Texture2D Texture;
        /// <summary>True when the coastline came from the picture; false when it had to be made up round the regions.</summary>
        public readonly bool FromPicture;

        /// <summary>The map's wash for a faction: its own colour, pushed apart from the others so two reds do not blur.</summary>
        public static Color32 Tint(string faction)
        {
            switch (faction)
            {
                case FactionArt.Compact: return new Color32(0x2B, 0x5C, 0x94, 255);
                case FactionArt.Saints: return new Color32(0xC0, 0x58, 0x1E, 255);
                case FactionArt.Kin: return new Color32(0xE0, 0xA8, 0x30, 255);
                case FactionArt.Dominion: return new Color32(0x6E, 0x16, 0x34, 255);
                case FactionArt.Elder: return new Color32(0x5B, 0x3F, 0x8C, 255);
                default: return FactionArt.Of(faction).Primary;
            }
        }

        static CampaignMapGround kept;
        static int keptKey;
        static Texture2D keptPicture;

        /// <summary>
        /// The ground for these regions and this picture. Reading the coast takes a moment, so the last one made is
        /// kept and handed back when the same map is opened again (after a battle, or from the menu).
        /// </summary>
        public static CampaignMapGround For(CampaignDefs defs, Texture2D picture)
        {
            int key = 17;
            unchecked
            {
                key = key * 31 + defs.Factions.Count;
                for (int i = 0; i < defs.Territories.Count; i++) key = (key * 31 + defs.Territories[i].X) * 31 + defs.Territories[i].Y;
            }
            if (kept != null && kept.Texture != null && keptKey == key && ReferenceEquals(keptPicture, picture) && kept.owners.Length == defs.Territories.Count)
            {
                kept.defs = defs;
                return kept;
            }
            if (kept != null) kept.Dispose();
            kept = new CampaignMapGround(defs, picture);
            keptKey = key;
            keptPicture = picture;
            return kept;
        }

        CampaignMapGround(CampaignDefs defs, Texture2D picture)
        {
            this.defs = defs;
            owners = new int[defs.Territories.Count];
            for (int i = 0; i < owners.Length; i++) owners[i] = int.MinValue;
            Texture = new Texture2D(W, H, TextureFormat.RGBA32, false)
            {
                name = "Campaign map ground", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };
            var isLand = new bool[W * H];
            FromPicture = ReadCoast(picture, isLand);
            if (!FromPicture) MakeCoast(isLand);
            var seaDist = new short[W * H];
            Regions(isLand, seaDist);
            int n = 0;
            for (int i = 0; i < region.Length; i++) if (region[i] != Sea) n++;
            land = new int[n];
            n = 0;
            for (int i = 0; i < region.Length; i++) if (region[i] != Sea) land[n++] = i;
            Paper(seaDist);
        }

        public void Dispose()
        {
            if (Texture != null) UnityEngine.Object.Destroy(Texture);
        }

        // Texture rows run bottom-up, the campaign's y runs top-down.
        int SiteX(int i) { return Mathf.Clamp(Mathf.RoundToInt(defs.Territories[i].X * W / 100f), 0, W - 1); }
        int SiteY(int i) { return Mathf.Clamp(Mathf.RoundToInt((100 - defs.Territories[i].Y) * H / 100f), 0, H - 1); }

        // ---------------- Once: the coast and the regions ----------------

        // The picture drawn small and read back. Its commonest colour is the sea; everything else is land.
        static bool ReadCoast(Texture2D picture, bool[] isLand)
        {
            if (picture == null || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return false;
            Color32[] px;
            try
            {
                var rt = RenderTexture.GetTemporary(W, H, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                var before = RenderTexture.active;
                Graphics.Blit(picture, rt);
                RenderTexture.active = rt;
                var copy = new Texture2D(W, H, TextureFormat.RGBA32, false);
                copy.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                RenderTexture.active = before;
                RenderTexture.ReleaseTemporary(rt);
                px = copy.GetPixels32();
                UnityEngine.Object.Destroy(copy);
            }
            catch (Exception e)
            {
                Debug.LogWarning("Campaign map picture: " + e.Message);
                return false;
            }
            if (px == null || px.Length != W * H) return false;

            var bins = new int[4096];
            for (int i = 0; i < px.Length; i++) bins[((px[i].r >> 4) << 8) | ((px[i].g >> 4) << 4) | (px[i].b >> 4)]++;
            int top = 0;
            for (int i = 1; i < bins.Length; i++) if (bins[i] > bins[top]) top = i;
            // A picture with no flat sea (a photograph, a blank) gives no coast worth drawing.
            if (bins[top] < px.Length / 12) return false;
            long r = 0, g = 0, b = 0;
            for (int i = 0; i < px.Length; i++)
            {
                if ((((px[i].r >> 4) << 8) | ((px[i].g >> 4) << 4) | (px[i].b >> 4)) != top) continue;
                r += px[i].r; g += px[i].g; b += px[i].b;
            }
            int sr = (int)(r / bins[top]), sg = (int)(g / bins[top]), sb = (int)(b / bins[top]);
            int landCount = 0;
            for (int i = 0; i < px.Length; i++)
            {
                bool sea = Math.Abs(px[i].r - sr) < 24 && Math.Abs(px[i].g - sg) < 24 && Math.Abs(px[i].b - sb) < 24;
                isLand[i] = !sea;
                if (!sea) landCount++;
            }
            return landCount > px.Length / 50 && landCount < px.Length * 9 / 10;
        }

        // No picture to read: a rough island round every region, so the map still shows who holds what.
        void MakeCoast(bool[] isLand)
        {
            int r = Mathf.RoundToInt(W * 0.035f);
            for (int i = 0; i < defs.Territories.Count; i++)
            {
                int cx = SiteX(i), cy = SiteY(i);
                for (int y = Math.Max(0, cy - r); y <= Math.Min(H - 1, cy + r); y++)
                    for (int x = Math.Max(0, cx - r); x <= Math.Min(W - 1, cx + r); x++)
                    {
                        int dx = x - cx, dy = y - cy;
                        float wob = 0.78f + 0.22f * Hash(x / 9, y / 9, 5);
                        if (dx * dx + dy * dy <= r * r * wob * wob) isLand[y * W + x] = true;
                    }
            }
        }

        // Distance to the nearest zero, in thirds of a pixel (3 across, 4 diagonally), two sweeps.
        static void Chamfer(short[] d)
        {
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    int v = d[i];
                    if (v == 0) continue;
                    if (x > 0 && d[i - 1] + 3 < v) v = d[i - 1] + 3;
                    if (y > 0)
                    {
                        if (d[i - W] + 3 < v) v = d[i - W] + 3;
                        if (x > 0 && d[i - W - 1] + 4 < v) v = d[i - W - 1] + 4;
                        if (x < W - 1 && d[i - W + 1] + 4 < v) v = d[i - W + 1] + 4;
                    }
                    d[i] = (short)v;
                }
            for (int y = H - 1; y >= 0; y--)
                for (int x = W - 1; x >= 0; x--)
                {
                    int i = y * W + x;
                    int v = d[i];
                    if (v == 0) continue;
                    if (x < W - 1 && d[i + 1] + 3 < v) v = d[i + 1] + 3;
                    if (y < H - 1)
                    {
                        if (d[i + W] + 3 < v) v = d[i + W] + 3;
                        if (x < W - 1 && d[i + W + 1] + 4 < v) v = d[i + W + 1] + 4;
                        if (x > 0 && d[i + W - 1] + 4 < v) v = d[i + W - 1] + 4;
                    }
                    d[i] = (short)v;
                }
        }

        void Regions(bool[] isLand, short[] seaDist)
        {
            int count = W * H;
            // Thin strokes (the picture's own place names lying over the sea) are worn away: land must be wide.
            var d = dist;
            for (int i = 0; i < count; i++) d[i] = isLand[i] ? Far : (short)0;
            Chamfer(d);
            for (int i = 0; i < count; i++) d[i] = d[i] > Open * 3 ? (short)0 : Far;
            Chamfer(d);
            for (int i = 0; i < count; i++) isLand[i] = d[i] <= Open * 3 + 1;

            for (int i = 0; i < count; i++) seaDist[i] = isLand[i] ? (short)0 : Far;
            Chamfer(seaDist);

            // Landmasses.
            var mass = new int[count];
            var stack = new int[count];
            int masses = 0;
            for (int start = 0; start < count; start++)
            {
                if (!isLand[start] || mass[start] != 0) continue;
                masses++;
                int top = 0;
                stack[top++] = start;
                mass[start] = masses;
                while (top > 0)
                {
                    int i = stack[--top];
                    int x = i % W;
                    if (x > 0 && isLand[i - 1] && mass[i - 1] == 0) { mass[i - 1] = masses; stack[top++] = i - 1; }
                    if (x < W - 1 && isLand[i + 1] && mass[i + 1] == 0) { mass[i + 1] = masses; stack[top++] = i + 1; }
                    if (i >= W && isLand[i - W] && mass[i - W] == 0) { mass[i - W] = masses; stack[top++] = i - W; }
                    if (i < count - W && isLand[i + W] && mass[i + W] == 0) { mass[i + W] = masses; stack[top++] = i + W; }
                }
            }

            // Each region's home is the landmass nearest its mark.
            int n = defs.Territories.Count;
            var home = new int[n];
            var sx = new int[n];
            var sy = new int[n];
            int reach = Mathf.RoundToInt(W * 0.07f);
            for (int t = 0; t < n; t++)
            {
                sx[t] = SiteX(t); sy[t] = SiteY(t);
                int best = int.MaxValue;
                for (int y = Math.Max(0, sy[t] - reach); y <= Math.Min(H - 1, sy[t] + reach); y++)
                    for (int x = Math.Max(0, sx[t] - reach); x <= Math.Min(W - 1, sx[t] + reach); x++)
                    {
                        int i = y * W + x;
                        if (!isLand[i]) continue;
                        int dx = x - sx[t], dy = y - sy[t], dd = dx * dx + dy * dy;
                        if (dd < best) { best = dd; home[t] = mass[i]; }
                    }
            }
            var homed = new List<int>[masses + 1];
            for (int t = 0; t < n; t++)
            {
                if (home[t] <= 0) continue;
                if (homed[home[t]] == null) homed[home[t]] = new List<int>();
                homed[home[t]].Add(t);
            }

            // Land goes to the nearest region at home on its landmass; a landmass with none goes to the nearest of all
            // when one is close, and is left wild otherwise (the ice at the map's edges).
            float far = W * MaxReach;
            int farSq = (int)(far * far);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    if (!isLand[i]) { region[i] = Sea; continue; }
                    var own = homed[mass[i]];
                    int best = int.MaxValue, pick = -1;
                    if (own != null)
                    {
                        for (int k = 0; k < own.Count; k++)
                        {
                            int t = own[k], dx = x - sx[t], dy = y - sy[t], dd = dx * dx + dy * dy;
                            if (dd < best) { best = dd; pick = t; }
                        }
                    }
                    else
                    {
                        for (int t = 0; t < n; t++)
                        {
                            int dx = x - sx[t], dy = y - sy[t], dd = dx * dx + dy * dy;
                            if (dd < best) { best = dd; pick = t; }
                        }
                        if (best > farSq) pick = -1;
                    }
                    region[i] = pick < 0 ? Wild : (byte)pick;
                }

            for (int y = 0; y < H - 1; y++)
                for (int x = 0; x < W - 1; x++)
                {
                    int i = y * W + x;
                    byte a = region[i];
                    if (a == Sea) continue;
                    byte b = region[i + 1], c = region[i + W];
                    line[i] = (b != Sea && b != a) || (c != Sea && c != a);
                }
        }

        // The parts that never change: the paper's mottling, the burnt edge and the whole sea.
        void Paper(short[] seaDist)
        {
            for (int y = 0; y < H; y++)
            {
                float v = (y / (float)(H - 1) - 0.5f) * 2f;
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    float u = (x / (float)(W - 1) - 0.5f) * 2f;
                    float blotch = Fbm(x / (float)W, y / (float)W, 7, 3, 11);
                    float grain = Hash(x, y, 3);
                    float s = 0.88f + 0.2f * blotch + 0.035f * (grain - 0.5f);
                    shade[i] = (byte)Mathf.Clamp(Mathf.RoundToInt(s * 128f), 0, 255);
                    float m = Mathf.Max(Mathf.Abs(u), Mathf.Abs(v));
                    float m2 = m * m, r2 = u * u + v * v;
                    float e = m2 * m2 * m2 * 0.5f + r2 * Mathf.Sqrt(r2) * 0.12f;
                    edge[i] = (byte)Mathf.Clamp(Mathf.RoundToInt(e * 255f), 0, 153);

                    if (region[i] != Sea) continue;
                    // The sea: darker against the coast, with three faint tide lines following it.
                    float dc = seaDist[i] / 3f;
                    float r = SeaColour.r, g = SeaColour.g, b = SeaColour.b;
                    float k = 1f - 0.22f * Mathf.Clamp01(1f - dc / 14f);
                    r *= k; g *= k; b *= k;
                    float tide = Mathf.Max(Mathf.Clamp01(1f - Mathf.Abs(dc - 5f)) * 0.28f, Mathf.Clamp01(1f - Mathf.Abs(dc - 10f)) * 0.28f);
                    tide = Mathf.Max(tide, Mathf.Clamp01(1f - Mathf.Abs(dc - 16f)) * 0.17f);
                    if (tide > 0f)
                    {
                        r = r * (1f - tide * 0.6f) + Ink.r * tide * 0.6f;
                        g = g * (1f - tide * 0.6f) + Ink.g * tide * 0.6f;
                        b = b * (1f - tide * 0.6f) + Ink.b * tide * 0.6f;
                    }
                    pixels[i] = Finish(r, g, b, i);
                }
            }
        }

        Color32 Finish(float r, float g, float b, int i)
        {
            float s = shade[i] / 128f, e = edge[i] / 255f;
            r = r * s * (1f - e) + Burnt.r * e;
            g = g * s * (1f - e) + Burnt.g * e;
            b = b * s * (1f - e) + Burnt.b * e;
            return new Color32((byte)(r > 255f ? 255 : r), (byte)(g > 255f ? 255 : g), (byte)(b > 255f ? 255 : b), 255);
        }

        // ---------------- On change: who holds what ----------------

        /// <summary>
        /// Washes the land in its holders' colours. <paramref name="owner"/> gives a region's holder (-1 for none),
        /// <paramref name="hidden"/> whether an unheld region is still unknown land. Does nothing when nothing changed.
        /// </summary>
        public void Paint(Func<int, int> owner, Func<int, bool> hidden, int player)
        {
            int n = defs.Territories.Count, f = defs.Factions.Count;
            bool same = player == paintedPlayer;
            for (int t = 0; t < n; t++)
            {
                int o = owner(t);
                int v = o >= 0 ? o : hidden(t) ? -2 : -1;
                if (owners[t] != v) { owners[t] = v; same = false; }
            }
            if (same) return;
            paintedPlayer = player;

            // Codes: a faction's index, then unclaimed, unknown, wild; the sea is its own.
            int unclaimed = f, unknown = f + 1, wild = f + 2;
            for (int k = 0; k < land.Length; k++)
            {
                int i = land[k];
                byte r = region[i];
                code[i] = (byte)(r == Wild ? wild : owners[r] >= 0 ? owners[r] : owners[r] == -2 ? unknown : unclaimed);
            }
            // Distance from each land pixel to the border of its holder's land (the coast counts).
            for (int k = 0; k < land.Length; k++)
            {
                int i = land[k];
                int x = i % W, y = i / W;
                byte c = code[i];
                bool border = (x > 0 && Differs(i - 1, c)) || (x < W - 1 && Differs(i + 1, c)) || (y > 0 && Differs(i - W, c)) || (y < H - 1 && Differs(i + W, c));
                dist[i] = border ? (short)0 : Far;
            }
            for (int k = 0; k < land.Length; k++)
            {
                int i = land[k];
                int v = dist[i];
                if (v == 0) continue;
                int x = i % W;
                if (x > 0 && region[i - 1] != Sea && dist[i - 1] + 3 < v) v = dist[i - 1] + 3;
                if (i >= W)
                {
                    if (region[i - W] != Sea && dist[i - W] + 3 < v) v = dist[i - W] + 3;
                    if (x > 0 && region[i - W - 1] != Sea && dist[i - W - 1] + 4 < v) v = dist[i - W - 1] + 4;
                    if (x < W - 1 && region[i - W + 1] != Sea && dist[i - W + 1] + 4 < v) v = dist[i - W + 1] + 4;
                }
                dist[i] = (short)v;
            }
            int last = W * H - W;
            for (int k = land.Length - 1; k >= 0; k--)
            {
                int i = land[k];
                int v = dist[i];
                if (v == 0) continue;
                int x = i % W;
                if (x < W - 1 && region[i + 1] != Sea && dist[i + 1] + 3 < v) v = dist[i + 1] + 3;
                if (i < last)
                {
                    if (region[i + W] != Sea && dist[i + W] + 3 < v) v = dist[i + W] + 3;
                    if (x < W - 1 && region[i + W + 1] != Sea && dist[i + W + 1] + 4 < v) v = dist[i + W + 1] + 4;
                    if (x > 0 && region[i + W - 1] != Sea && dist[i + W - 1] + 4 < v) v = dist[i + W - 1] + 4;
                }
                dist[i] = (short)v;
            }

            var fill = new Color32[f + 3];
            var strong = new Color32[f + 3];
            for (int k = 0; k < f; k++)
            {
                var c = Tint(defs.Factions[k].Id);
                fill[k] = Mix(Parchment, c, 0.70f);
                strong[k] = Mix(Parchment, c, 0.93f);
            }
            fill[unclaimed] = strong[unclaimed] = Unclaimed;
            fill[unknown] = strong[unknown] = Unknown;
            fill[wild] = strong[wild] = WildColour;

            for (int k = 0; k < land.Length; k++)
            {
                int i = land[k];
                int c = code[i];
                float d = dist[i] / 3f;
                float band = c < f ? 1f - d / BandPixels : 0f;
                if (band < 0f) band = 0f;
                float r = fill[c].r + (strong[c].r - fill[c].r) * band;
                float g = fill[c].g + (strong[c].g - fill[c].g) * band;
                float b = fill[c].b + (strong[c].b - fill[c].b) * band;
                if (c == unknown)
                {
                    // Unknown land is stippled, like a blank on an old chart.
                    int x = i % W, y = i / W;
                    if ((x % 6 == 0 && y % 6 == 0) || ((x + 3) % 6 == 0 && (y + 3) % 6 == 0)) { r *= 0.72f; g *= 0.72f; b *= 0.72f; }
                }
                if (line[i]) { r += (Ink.r - r) * 0.35f; g += (Ink.g - g) * 0.35f; b += (Ink.b - b) * 0.35f; }
                float ink = 1.6f - d;
                if (ink > 0f)
                {
                    if (ink > 1f) ink = 1f;
                    ink *= 0.85f;
                    r += (Ink.r - r) * ink; g += (Ink.g - g) * ink; b += (Ink.b - b) * ink;
                }
                if (c == player)
                {
                    // The player's land wears a bright brass line just inside its border.
                    float t = 1f - Math.Abs(d - 3.4f) / 1.7f;
                    if (t > 0f) { r += (BrassLine.r - r) * t; g += (BrassLine.g - g) * t; b += (BrassLine.b - b) * t; }
                }
                pixels[i] = Finish(r, g, b, i);
            }
            Texture.SetPixels32(pixels);
            Texture.Apply(false, false);
        }

        bool Differs(int i, byte c) { return region[i] == Sea || code[i] != c; }

        static Color32 Mix(Color32 a, Color32 b, float t)
        {
            return new Color32((byte)(a.r + (b.r - a.r) * t), (byte)(a.g + (b.g - a.g) * t), (byte)(a.b + (b.b - a.b) * t), 255);
        }

        // ---------------- Noise ----------------

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xffffff) / 16777215f;
            }
        }

        static float Noise(float x, float y, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            float a = Mathf.Lerp(Hash(x0, y0, seed), Hash(x0 + 1, y0, seed), fx);
            float b = Mathf.Lerp(Hash(x0, y0 + 1, seed), Hash(x0 + 1, y0 + 1, seed), fx);
            return Mathf.Lerp(a, b, fy);
        }

        static float Fbm(float u, float v, int cells, int octaves, int seed)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (int o = 0; o < octaves; o++)
            {
                sum += Noise(u * cells, v * cells, seed + o * 31) * amp;
                norm += amp; amp *= 0.5f; cells *= 2;
            }
            return sum / norm;
        }
    }
}
