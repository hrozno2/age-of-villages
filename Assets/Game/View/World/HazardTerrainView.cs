using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Hazards round: draws the two hazard grounds on top of the map, beside <see cref="MapTerrainView"/>. Ice is a pale
    /// blue glossy sheet with thin white cracks; lava is a dark crust with a web of glowing orange cracks and a faint
    /// glow over the whole flow, which breathes slowly on the pause-aware <see cref="ViewClock"/> (one colour set on
    /// one material per frame: <see cref="LavaGlow"/>). On a layout whose look says <see cref="MapLook.Thicket"/> the
    /// blocking tiles get a leafy crown, so they read as jungle and not as rock. Everything is built once per map
    /// into a few merged meshes; a map with no ice, lava or thicket adds nothing.
    /// </summary>
    public static class HazardTerrainView
    {
        const float Lift = 0.035f;

        static readonly Color32 IceColor = new Color32(0x9D, 0xCB, 0xE6, 255);
        static readonly Color32 IceCrack = new Color32(0xFF, 0xFF, 0xFF, 150);
        static readonly Color32 LavaCrust = new Color32(0x2B, 0x20, 0x1C, 255);
        static readonly Color32 LavaCrack = new Color32(0xFF, 0x7A, 0x1C, 255);
        static readonly Color32 LavaHot = new Color32(0xFF, 0xC2, 0x4A, 255);
        static readonly Color32 LavaWash = new Color32(0xFF, 0x5A, 0x14, 26);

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

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 col)
            {
                int k = V.Count;
                V.Add(a); V.Add(b); V.Add(c); V.Add(d);
                for (int i = 0; i < 4; i++) C.Add(col);
                T.Add(k); T.Add(k + 1); T.Add(k + 2); T.Add(k); T.Add(k + 2); T.Add(k + 3);
            }

            /// <summary>A flat strip from a to b, half a width to each side.</summary>
            public void Line(Vector3 a, Vector3 b, float width, Color32 col)
            {
                var along = b - a; along.y = 0f;
                if (along.sqrMagnitude < 1e-6f) return;
                var side = new Vector3(-along.z, 0f, along.x).normalized * (width * 0.5f);
                Quad(a - side, b - side, b + side, a + side, col);
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(V); mesh.SetColors(C); mesh.SetTriangles(T, 0);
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
            bool low = GameSettings.Quality <= 0;

            var ice = new Sheet(); var iceCracks = new Sheet();
            var crust = new Sheet(); var glow = new Sheet();
            var solids = new MeshKit();
            for (int y = 0; y < map.Height; y++)
                for (int x = 0; x < map.Width; x++)
                {
                    var t = map.At(x, y);
                    if (t == Sim.Terrain.Ice)
                    {
                        Tile(ice, x, y, Lift, IceColor);
                        // Cracks: a sparse web from tile to tile, and a short spur now and then.
                        if (Is(map, x + 1, y, t) && Noise.Hash(x, y, 7301) < 0.3f) iceCracks.Line(Node(x, y, 0.045f), Node(x + 1, y, 0.045f), 0.035f, IceCrack);
                        if (Is(map, x, y + 1, t) && Noise.Hash(x, y, 7302) < 0.3f) iceCracks.Line(Node(x, y, 0.045f), Node(x, y + 1, 0.045f), 0.035f, IceCrack);
                        if (!low && Noise.Hash(x, y, 7303) < 0.2f)
                        {
                            var n = Node(x, y, 0.045f);
                            float a = Noise.Hash(x, y, 7304) * Mathf.PI * 2f;
                            iceCracks.Line(n, n + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.3f, 0.025f, IceCrack);
                        }
                    }
                    else if (t == Sim.Terrain.Lava)
                    {
                        Tile(crust, x, y, Lift, LavaCrust);
                        Tile(glow, x, y, 0.05f, LavaWash);
                        // The cracks join tile to tile, so a flow is one glowing web; wider where two meet a third.
                        var n = Node(x, y, 0.06f);
                        if (Is(map, x + 1, y, t) && Noise.Hash(x, y, 7311) < 0.8f) glow.Line(n, Node(x + 1, y, 0.06f), 0.07f + Noise.Hash(x, y, 7312) * 0.09f, LavaCrack);
                        if (Is(map, x, y + 1, t) && Noise.Hash(x, y, 7313) < 0.8f) glow.Line(n, Node(x, y + 1, 0.06f), 0.07f + Noise.Hash(x, y, 7314) * 0.09f, LavaCrack);
                        if (Is(map, x + 1, y + 1, t) && Noise.Hash(x, y, 7315) < 0.25f) glow.Line(n, Node(x + 1, y + 1, 0.06f), 0.06f, LavaCrack);
                        if (Noise.Hash(x, y, 7316) < 0.22f)
                        {
                            // A hot pool where the crust has broken.
                            float r = 0.14f + Noise.Hash(x, y, 7317) * 0.14f;
                            glow.Quad(n + new Vector3(-r, 0.005f, -r * 0.7f), n + new Vector3(-r * 0.6f, 0.005f, r), n + new Vector3(r, 0.005f, r * 0.7f), n + new Vector3(r * 0.7f, 0.005f, -r), LavaHot);
                        }
                        else if (!low && Noise.Hash(x, y, 7318) < 0.45f)
                        {
                            // A raised plate of cooled crust.
                            float h = WorldGround.Height(x + 0.5f, y + 0.5f);
                            solids.Block(new Vector3(x + 0.2f + Noise.Hash(x, y, 7319) * 0.6f, h + Lift, y + 0.2f + Noise.Hash(x, y, 7320) * 0.6f),
                                new Vector3(0.3f + Noise.Hash(x, y, 7321) * 0.25f, 0.05f + Noise.Hash(x, y, 7322) * 0.07f, 0.26f + Noise.Hash(x, y, 7323) * 0.25f), Swatch.RockDark, Swatch.Iron);
                        }
                    }
                    else if (t == Sim.Terrain.Mesa && look.Thicket && (!low || ((x + y) & 1) == 0))
                    {
                        // The crown of a thicket: leaves over the block MapTerrainView stands there (its height rule).
                        float h = WorldGround.Height(x + 0.5f, y + 0.5f);
                        float top = 1.6f + Noise.Hash(x / 3, y / 3, 7111) * 0.9f;
                        float r = 0.72f + Noise.Hash(x, y, 7331) * 0.3f;
                        solids.Blob(new Vector3(x + 0.3f + Noise.Hash(x, y, 7332) * 0.4f, h + top + 0.1f, y + 0.3f + Noise.Hash(x, y, 7333) * 0.4f),
                            new Vector3(r, 0.45f + Noise.Hash(x, y, 7334) * 0.4f, r), low ? 5 : 6, low ? 2 : 3,
                            Noise.Hash(x, y, 7335) < 0.5f ? Swatch.Pine : Swatch.Juniper, 0.18f, x * 131 + y);
                    }
                }

            if (ice.V.Count > 0)
            {
                var mat = new Material(art.Ground) { name = "Ice (runtime)" };
                mat.SetColor("_BaseColor", (Color)IceColor);
                mat.SetFloat("_Smoothness", 0.93f);
                owned.Add(mat);
                Add(parent, built, owned, ice.ToMesh("Ice"), mat, false);
                if (iceCracks.V.Count > 0) Add(parent, built, owned, iceCracks.ToMesh("Ice cracks"), art.Overlay, false);
            }
            if (crust.V.Count > 0)
            {
                var mat = new Material(art.Ground) { name = "Lava crust (runtime)" };
                mat.SetColor("_BaseColor", (Color)LavaCrust);
                mat.SetFloat("_Smoothness", 0.2f);
                owned.Add(mat);
                Add(parent, built, owned, crust.ToMesh("Lava crust"), mat, false);
                var hot = new Material(art.OverlayGlow) { name = "Lava glow (runtime)" };
                hot.SetColor("_Color", new Color(1.3f, 1.3f, 1.3f, 1f)); // LavaGlow breathes round this
                hot.SetFloat("_Fogged", 1f); // fog of war: no orange in the black and white land
                owned.Add(hot);
                var go = Add(parent, built, owned, glow.ToMesh("Lava glow"), hot, false);
                go.AddComponent<LavaGlow>().Glow = hot;
            }
            if (solids.VertexCount > 0) Add(parent, built, owned, solids.ToMesh(look.Thicket ? "Thicket crowns" : "Lava plates"), art.ModelMaterial, !low);
        }

        static bool Is(MapDef map, int x, int y, Sim.Terrain t) { return map.InBounds(x, y) && map.At(x, y) == t; }

        // A tile's crack node: a point near its middle, the same from whichever tile asks.
        static Vector3 Node(int x, int y, float lift)
        {
            float px = x + 0.25f + Noise.Hash(x, y, 7341) * 0.5f, pz = y + 0.25f + Noise.Hash(x, y, 7342) * 0.5f;
            return new Vector3(px, WorldGround.Height(px, pz) + lift, pz);
        }

        // One tile's quad, following the ground at its corners.
        static void Tile(Sheet s, int x, int y, float lift, Color32 col)
        {
            s.Quad(new Vector3(x, WorldGround.Height(x, y) + lift, y), new Vector3(x, WorldGround.Height(x, y + 1) + lift, y + 1),
                new Vector3(x + 1, WorldGround.Height(x + 1, y + 1) + lift, y + 1), new Vector3(x + 1, WorldGround.Height(x + 1, y) + lift, y), col);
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
