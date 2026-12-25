using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Hazards round: draws the two hazard grounds on top of the map, beside <see cref="MapTerrainView"/>. Ice is a pale
    /// blue cracked sheet with blown snow along its bank; lava is a broad melt with
    /// rafts of black crust drifting on it (Lava.shader, on the pause-aware <see cref="ViewClock"/>), a burnt lip where it
    /// ends, and its light on the ground and on whoever stands near. On a layout whose look says <see cref="MapLook.Thicket"/> the
    /// blocking tiles get a leafy crown, so they read as jungle and not as rock. Everything is built once per map
    /// into a few merged meshes; a map with no ice, lava or thicket adds nothing.
    /// </summary>
    public static class HazardTerrainView
    {
        const float Lift = 0.035f;

        static readonly Color32 IceColor = new Color32(0x9D, 0xCB, 0xE6, 255);
        static readonly Color32 SnowLip = new Color32(0xF4, 0xF8, 0xFD, 225);
        static readonly Color32 Scorch = new Color32(0x12, 0x0B, 0x0A, 235);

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
                // Not softened: that rounded one burning tile in eight away, so it looked safe.
                var f = new ReliefField(map, t => t == Sim.Terrain.Lava, perTile, 1);
                var melt = new Sheet(); var lip = new Sheet(); var light = new Sheet();
                Fill(f, melt, 0.05f, Color.white);
                for (int i = 0; i < melt.V.Count; i++) melt.U[i] = new Vector2(Mathf.Clamp01((f.At(melt.V[i].x, melt.V[i].z) - 0.5f) * 2.2f), 0f);
                Rim(f, lip, -0.1f, 0.4f, 0.03f, Scorch); // black against the melt: what burns ends here
                GroundLight(map, light);
                var hot = new Material(Resources.Load<Shader>("Lava")) { name = "Lava (runtime)" };
                hot.SetTexture("_NoiseMap", DesertTextures.NoiseMap);
                // Light, not paint: it multiplies the ground, so stones and ash stay to be seen in it. Low has no HDR and
                // cuts off at 1.
                var warm = new Material(art.Overlay) { name = "Lava light (runtime)" };
                warm.SetFloat("_SrcBlend", (float)BlendMode.DstColor);
                warm.SetFloat("_DstBlend", (float)BlendMode.One);
                warm.SetColor("_Color", new Color(1f, 0.28f, 0.05f) * (low ? 1f : 3.2f));
                warm.SetFloat("_Fogged", 1f); // fog of war: no orange in the black and white land
                owned.Add(hot); owned.Add(warm);
                Add(parent, built, owned, melt.ToMesh("Lava"), hot, false);
                Add(parent, built, owned, lip.ToMesh("Lava lip"), art.Overlay, false);
                Add(parent, built, owned, light.ToMesh("Lava light"), warm, false);
                if (!low) Lamps(map, parent, built);
            }

            var solids = new MeshKit();
            for (int y = 0; y < map.Height; y++)
                for (int x = 0; x < map.Width; x++)
                {
                    var t = map.At(x, y);
                    if (t == Sim.Terrain.Mesa && look.Thicket && (!low || ((x + y) & 1) == 0))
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

            if (solids.VertexCount > 0) Add(parent, built, owned, solids.ToMesh("Thicket crowns"), art.ModelMaterial, !low);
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

        const int LightReach = 4;

        // The light the lava throws on the ground: at each tile corner the more, the more lava lies near.
        static void GroundLight(MapDef map, Sheet s)
        {
            int wide = map.Width + 1;
            var sum = new float[wide * (map.Height + 1)];
            for (int y = 0; y < map.Height; y++)
                for (int x = 0; x < map.Width; x++)
                {
                    if (map.At(x, y) != Sim.Terrain.Lava) continue;
                    for (int cy = Mathf.Max(0, y - LightReach + 1); cy <= Mathf.Min(map.Height, y + LightReach); cy++)
                        for (int cx = Mathf.Max(0, x - LightReach + 1); cx <= Mathf.Min(map.Width, x + LightReach); cx++)
                        {
                            float dx = cx - x - 0.5f, dy = cy - y - 0.5f;
                            float near = Mathf.Max(0f, 1f - (dx * dx + dy * dy) / (LightReach * LightReach));
                            sum[cy * wide + cx] += near * near / 7f;
                        }
                }
            for (int y = 0; y < map.Height; y++)
                for (int x = 0; x < map.Width; x++)
                {
                    int i = y * wide + x;
                    if (sum[i] + sum[i + 1] + sum[i + wide] + sum[i + wide + 1] <= 0f) continue;
                    int k = s.V.Count;
                    for (int c = 0; c < 4; c++)
                    {
                        int cx = x + (c & 1), cy = y + (c >> 1);
                        float v = Mathf.Min(1f, sum[cy * wide + cx]);
                        s.Point(new Vector3(cx, WorldGround.Height(cx, cy) + 0.04f, cy), new Color(v, v, v, 1f));
                    }
                    s.T.Add(k); s.T.Add(k + 2); s.T.Add(k + 3); s.T.Add(k); s.T.Add(k + 3); s.T.Add(k + 1);
                }
        }

        // Low lamps along the lava, 4 tiles apart, so figures and stones beside it catch its light (the ground does not
        // take lamps: it has GroundLight).
        static void Lamps(MapDef map, Transform parent, List<GameObject> built)
        {
            var at = new List<Vector2>();
            for (int y = 0; y < map.Height; y++)
                for (int x = 0; x < map.Width; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    if (map.At(x, y) != Sim.Terrain.Lava || at.Exists(o => (o - p).sqrMagnitude < 16f)) continue;
                    at.Add(p);
                    var go = new GameObject("Lava lamp");
                    go.transform.SetParent(parent, false);
                    go.transform.position = new Vector3(p.x, WorldGround.Height(p.x, p.y) + 0.9f, p.y);
                    var lamp = go.AddComponent<Light>();
                    lamp.type = LightType.Point;
                    lamp.color = new Color(1f, 0.4f, 0.12f);
                    lamp.intensity = 6f;
                    lamp.range = 5f;
                    lamp.shadows = LightShadows.None;
                    built.Add(go);
                }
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
