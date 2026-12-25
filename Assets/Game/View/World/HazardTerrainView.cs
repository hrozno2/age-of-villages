using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Hazards round: draws the two hazard grounds on top of the map, beside <see cref="MapTerrainView"/>. Ice is a pale
    /// blue cracked sheet with blown snow along its bank; lava is a flow of cooled black plates with the melt glowing
    /// between them and scorched ground beside it, which breathes slowly on the pause-aware <see cref="ViewClock"/> (one colour set on
    /// one material per frame: <see cref="LavaGlow"/>). On a layout whose look says <see cref="MapLook.Thicket"/> the
    /// blocking tiles get a leafy crown, so they read as jungle and not as rock. Everything is built once per map
    /// into a few merged meshes; a map with no ice, lava or thicket adds nothing.
    /// </summary>
    public static class HazardTerrainView
    {
        const float Lift = 0.035f;

        static readonly Color32 IceColor = new Color32(0x9D, 0xCB, 0xE6, 255);
        static readonly Color32 SnowLip = new Color32(0xF4, 0xF8, 0xFD, 225);
        static readonly Color32 Scorch = new Color32(0x1C, 0x10, 0x0E, 215);

        /// <summary>The map preview's colour for a hazard tile (ice pale blue, lava orange so it reads at thumbnail size).</summary>
        public static Color32 PreviewColor(Sim.Terrain t)
        {
            return t == Sim.Terrain.Lava ? new Color32(0xE2, 0x62, 0x1E, 255) : IceColor;
        }

        // A coloured mesh in the making (the overlay materials read vertex colours).
        sealed class Sheet
        {
            public readonly List<Vector3> V = new List<Vector3>();
            public readonly List<Color32> C = new List<Color32>();
            public readonly List<int> T = new List<int>();

            public readonly List<Vector2> U = new List<Vector2>();

            public void Point(Vector3 p, Color32 col) { V.Add(p); C.Add(col); U.Add(new Vector2(p.x, p.z)); }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(V); mesh.SetColors(C); mesh.SetUVs(0, U); mesh.SetTriangles(T, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        public static void Build(MapDef map, Transform parent, List<GameObject> built, List<Object> owned, ViewArt art)
        {
            if (map == null || map.Features == null) return;
            var look = MapLook.Of(map);
            bool anyIce = map.Features.AnyIce, anyLava = map.Features.AnyLava;
            if (!anyIce && !anyLava && !look.Thicket) return;
            bool low = GraphicsQuality.Low;

            int perTile = low ? 2 : 3;
            if (anyIce)
            {
                // One sheet with a worn shore, cracked all over, and a lip of blown snow along the bank.
                var f = new ReliefField(map, t => t == Sim.Terrain.Ice, perTile, 1).Soften();
                var ice = new Sheet(); var bank = new Sheet();
                Fill(f, ice, Lift, Color.white);
                Rim(f, bank, -0.35f, 0.5f, 0.045f, SnowLip);
                Add(parent, built, owned, ice.ToMesh("Ice"), IceMaterial(art, owned), false);
                Add(parent, built, owned, bank.ToMesh("Ice bank"), art.Overlay, false);
            }
            if (anyLava)
            {
                // A flow: cooled black plates with the melt showing between them, hottest out in the middle; scorched
                // ground and a low red light along its banks.
                var f = new ReliefField(map, t => t == Sim.Terrain.Lava, perTile, 1).Soften();
                var crust = new Sheet(); var glow = new Sheet(); var scorch = new Sheet();
                Fill(f, crust, Lift, Color.white);
                Fill(f, glow, 0.05f, Color.white);
                Rim(f, scorch, -0.1f, 1.3f, 0.03f, Scorch);
                var plates = LavaTexture(false);
                var melt = LavaTexture(true);
                var scale = new Vector2(1f / LavaSpan, 1f / LavaSpan);
                var mat = new Material(art.Ground) { name = "Lava crust (runtime)" };
                mat.SetTexture("_BaseMap", plates);
                mat.SetTextureScale("_BaseMap", scale);
                mat.SetColor("_BaseColor", Color.white);
                mat.SetFloat("_Smoothness", 0.25f);
                var hot = new Material(art.OverlayGlow) { name = "Lava glow (runtime)" };
                hot.SetTexture("_MainTex", melt);
                hot.SetTextureScale("_MainTex", scale);
                hot.SetColor("_Color", new Color(1.3f, 1.3f, 1.3f, 1f)); // LavaGlow breathes round this
                hot.SetFloat("_Fogged", 1f); // fog of war: no orange in the black and white land
                owned.Add(plates); owned.Add(melt); owned.Add(mat); owned.Add(hot);
                Add(parent, built, owned, scorch.ToMesh("Lava scorch"), art.Overlay, false);
                Add(parent, built, owned, crust.ToMesh("Lava crust"), mat, false);
                var go = Add(parent, built, owned, glow.ToMesh("Lava glow"), hot, false);
                go.AddComponent<LavaGlow>().Glow = hot;
            }

            var solids = new MeshKit();
            for (int y = 0; y < map.Height; y++)
                for (int x = 0; x < map.Width; x++)
                {
                    var t = map.At(x, y);
                    if (t == Sim.Terrain.Lava && !low && Noise.Hash(x, y, 7318) < 0.22f)
                    {
                        // A slab of crust heaved up on edge.
                        float h = WorldGround.Height(x + 0.5f, y + 0.5f);
                        solids.Blob(new Vector3(x + 0.2f + Noise.Hash(x, y, 7319) * 0.6f, h + Lift, y + 0.2f + Noise.Hash(x, y, 7320) * 0.6f),
                            new Vector3(0.2f + Noise.Hash(x, y, 7321) * 0.2f, 0.08f + Noise.Hash(x, y, 7322) * 0.12f, 0.16f + Noise.Hash(x, y, 7323) * 0.16f), 5, 2, Swatch.Iron, 0.3f, x * 17 + y);
                    }
                    else if (t == Sim.Terrain.Mesa && look.Thicket && (!low || ((x + y) & 1) == 0))
                    {
                        // The crown of a thicket: leaves over the block MapTerrainView stands there (its height rule),
                        // in heaps of very different size, a few reaching up as a tree out of the tangle.
                        float h = WorldGround.Height(x + 0.5f, y + 0.5f);
                        float top = 1.5f + Noise.Value(x * 0.35f, y * 0.35f, 7111) * 1.1f;
                        float big = Noise.Hash(x, y, 7336);
                        bool tall = big > 0.88f;
                        float r = tall ? 0.95f : 0.6f + Noise.Hash(x, y, 7331) * 0.35f;
                        var leaf = Noise.Hash(x, y, 7335) < 0.7f ? Swatch.Pine : Swatch.Juniper;
                        solids.Blob(new Vector3(x + 0.2f + Noise.Hash(x, y, 7332) * 0.6f, h + top + (tall ? 0.8f : 0.05f), y + 0.2f + Noise.Hash(x, y, 7333) * 0.6f),
                            new Vector3(r, tall ? 0.55f : 0.35f + Noise.Hash(x, y, 7334) * 0.45f, r * (0.8f + Noise.Hash(x, y, 7337) * 0.35f)), low ? 6 : 8, low ? 3 : 4, leaf, 0.2f, x * 131 + y);
                    }
                }

            if (solids.VertexCount > 0) Add(parent, built, owned, solids.ToMesh(look.Thicket ? "Thicket crowns" : "Lava plates"), art.ModelMaterial, !low);
        }

        /// <summary>What a sheet of ice looks like, and the floes it breaks into; uv are world units.</summary>
        public static Material IceMaterial(ViewArt art, List<Object> owned)
        {
            var tex = MapRelief.IceTexture();
            var mat = new Material(art.Ground) { name = "Ice (runtime)" };
            mat.SetTexture("_BaseMap", tex);
            mat.SetTextureScale("_BaseMap", new Vector2(1f / 11f, 1f / 11f));
            mat.SetColor("_BaseColor", (Color)IceColor);
            mat.SetFloat("_Smoothness", 0.72f);
            owned.Add(tex); owned.Add(mat);
            return mat;
        }

        // The whole of a field as one flat sheet following the ground; uv are world units.
        static void Fill(ReliefField f, Sheet s, float lift, Color32 col)
        {
            f.March(0.5f, null, null, (p, count) =>
            {
                int k = s.V.Count;
                for (int i = 0; i < count; i++) s.Point(new Vector3(p[i].x, WorldGround.Height(p[i].x, p[i].z) + lift, p[i].z), col);
                // The cell's corners run anticlockwise seen from above; Unity wants them clockwise.
                for (int i = 1; i + 1 < count; i++) { s.T.Add(k); s.T.Add(k + i + 1); s.T.Add(k + i); }
            }, null);
        }

        // A soft band along a field's edge, full at the edge and gone at its two borders (inside is negative).
        static void Rim(ReliefField f, Sheet s, float inside, float outside, float lift, Color32 col)
        {
            var clear = new Color32(col.r, col.g, col.b, 0);
            f.March(0.5f, null, null, null, (a, b) =>
            {
                var na = f.Outward(a.x, a.z); var nb = f.Outward(b.x, b.z);
                int k = s.V.Count;
                for (int row = 0; row < 3; row++)
                {
                    float o = row == 0 ? inside : row == 1 ? 0f : outside;
                    s.Point(Off(a, na, o * Uneven(a), lift), row == 1 ? col : clear);
                    s.Point(Off(b, nb, o * Uneven(b), lift), row == 1 ? col : clear);
                }
                for (int row = 0; row < 2; row++)
                {
                    int i = k + row * 2;
                    s.T.Add(i); s.T.Add(i + 1); s.T.Add(i + 3); s.T.Add(i); s.T.Add(i + 3); s.T.Add(i + 2);
                }
            });
        }

        static float Uneven(Vector3 p) { return 0.55f + 0.9f * Noise.Value(p.x * 0.9f, p.z * 0.9f, 7345); }

        static Vector3 Off(Vector3 p, Vector2 way, float by, float lift)
        {
            float x = p.x + way.x * by, z = p.z + way.y * by;
            return new Vector3(x, WorldGround.Height(x, z) + lift, z);
        }

        const int LavaSpan = 12;

        // A tiling sheet (12 units) of cooled plates, or of the melt between them: alpha is how much it glows, yellow
        // where the gap is wide, red at its edges, with whole broken plates open here and there.
        static Texture2D LavaTexture(bool melt)
        {
            const int n = 256, cells = 9;
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float fx = x * cells / (float)n, fy = y * cells / (float)n;
                    fx += (Noise.Value(fx * 2f, fy * 2f, 7351, cells * 2) - 0.5f) * 0.5f;
                    fy += (Noise.Value(fx * 2f, fy * 2f, 7352, cells * 2) - 0.5f) * 0.5f;
                    int cx = Mathf.FloorToInt(fx), cy = Mathf.FloorToInt(fy), own = 0;
                    float d1 = 9f, d2 = 9f;
                    for (int oy = -1; oy <= 1; oy++)
                        for (int ox = -1; ox <= 1; ox++)
                        {
                            int gx = cx + ox, gy = cy + oy;
                            int wx = ((gx % cells) + cells) % cells, wy = ((gy % cells) + cells) % cells;
                            float qx = gx + Noise.Hash(wx, wy, 7353) - fx, qy = gy + Noise.Hash(wx, wy, 7354) - fy;
                            float d = Mathf.Sqrt(qx * qx + qy * qy);
                            if (d < d1) { d2 = d1; d1 = d; own = wy * cells + wx; } else if (d < d2) d2 = d;
                        }
                    float gap = d2 - d1;
                    float heat = Noise.Value(x * 3f / n, y * 3f / n, 7355, 3);               // reaches that run hotter
                    float wide = 0.05f + heat * 0.2f;
                    bool open = Noise.Hash(own, 3, 7356) > 0.86f && heat > 0.4f;
                    float hot = open ? 0.75f + 0.25f * Noise.Value(x * 24f / n, y * 24f / n, 7357, 24) : 1f - DesertZones.Step(wide * 0.3f, wide, gap);
                    if (melt)
                    {
                        var c = Color.Lerp(new Color(0.75f, 0.12f, 0.03f), new Color(1f, 0.42f, 0.08f), DesertZones.Step(0.1f, 0.6f, hot));
                        c = Color.Lerp(c, new Color(1f, 0.76f, 0.3f), DesertZones.Step(0.75f, 1f, hot));
                        c.a = Mathf.Clamp01(hot * (0.55f + heat * 0.5f) + 0.05f);
                        px[y * n + x] = c;
                    }
                    else
                    {
                        float v = 0.13f + Noise.Hash(own, 1, 7358) * 0.1f + Noise.Value(x * 40f / n, y * 40f / n, 7359, 40) * 0.06f;
                        if (gap > 0.1f && gap < 0.24f) v *= 1.35f; // each plate's curled edge catches the light
                        px[y * n + x] = new Color(v * 1.12f, v * 0.98f, v * 0.96f, 1f);
                    }
                }
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true)
            {
                name = melt ? "Lava melt (runtime)" : "Lava plates (runtime)", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4,
            };
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }

        static GameObject Add(Transform parent, List<GameObject> built, List<Object> owned, Mesh mesh, Material mat, bool shadows)
        {
            owned.Add(mesh);
            var go = new GameObject(mesh.name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            built.Add(go);
            return go;
        }
    }
}
