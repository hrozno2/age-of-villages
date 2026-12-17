using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Maps round: draws the Badlands-family terrain on top of the ground: river water and fords (one water mesh),
    /// plank bridges, red mesa blocks, dune and salt tints, low ruin walls. Built once per map into a few merged meshes
    /// with shared materials; nothing per frame. Maps without features draw nothing. Low quality skips the ruin stones.
    /// </summary>
    public static class MapTerrainView
    {
        const float Lift = 0.03f;

        /// <summary>The layout a map was made as, so the view rebuilds when one family map follows another.</summary>
        public static MapLayout LayoutOf(MapDef map) { return map.Features != null ? map.Features.Shape : map.Layout; }

        /// <summary>The map preview's colour for a tile: the new terrain's own, else the given colour.</summary>
        public static Color32 PreviewColor(Sim.Terrain t, Color32 otherwise)
        {
            switch (t)
            {
                case Sim.Terrain.Water: return new Color32(0x4E, 0x80, 0x94, 255);
                case Sim.Terrain.Ford: return new Color32(0x86, 0xA9, 0xAE, 255);
                case Sim.Terrain.Bridge: return new Color32(0x8A, 0x63, 0x3E, 255);
                case Sim.Terrain.Mesa: return new Color32(0x9C, 0x4A, 0x2E, 255);
                case Sim.Terrain.Dune: return new Color32(0xD8, 0xB7, 0x7C, 255);
                case Sim.Terrain.Ruins: return new Color32(0x8E, 0x84, 0x78, 255);
                case Sim.Terrain.Salt: return new Color32(0xE6, 0xE0, 0xD2, 255);
                default: return otherwise;
            }
        }

        public static void Build(MapDef map, Transform parent, List<GameObject> built, List<Object> owned, ViewArt art)
        {
            if (map.Features == null) return;
            bool low = GameSettings.Quality <= 0;
            var waterMat = new Material(art.Ground) { name = "River (runtime)" };
            waterMat.SetColor("_BaseColor", Palette.Water);
            waterMat.SetFloat("_Smoothness", 0.85f);
            owned.Add(waterMat);

            var wv = new List<Vector3>(); var wn = new List<Vector3>(); var wu = new List<Vector2>(); var wt = new List<int>();
            var flats = new MeshKit();   // dune, salt and ford-bed tints, bridge planks
            var solids = new MeshKit();  // mesa blocks, ruin walls
            for (int y = 0; y < map.Height; y++)
                for (int x = 0; x < map.Width; x++)
                {
                    var t = map.At(x, y);
                    float h = WorldGround.Height(x + 0.5f, y + 0.5f);
                    switch (t)
                    {
                        case Sim.Terrain.Water:
                            WaterTile(wv, wn, wu, wt, x, y, h + Lift);
                            break;
                        case Sim.Terrain.Ford:
                            WaterTile(wv, wn, wu, wt, x, y, h + Lift);
                            if (Noise.Hash(x, y, 7101) < 0.35f)
                                solids.Block(new Vector3(x + 0.3f + Noise.Hash(x, y, 7102) * 0.4f, h, y + 0.3f + Noise.Hash(x, y, 7103) * 0.4f),
                                    new Vector3(0.28f, 0.09f, 0.24f), Swatch.Rock);
                            break;
                        case Sim.Terrain.Bridge:
                            flats.Block(new Vector3(x + 0.5f, h + Lift, y + 0.5f), new Vector3(1.02f, 0.12f, 1.02f), Swatch.TimberDark, Swatch.Plank);
                            break;
                        case Sim.Terrain.Mesa:
                        {
                            float top = 1.6f + Noise.Hash(x / 3, y / 3, 7111) * 0.9f;
                            solids.Block(new Vector3(x + 0.5f, h, y + 0.5f), new Vector3(1.01f, top, 1.01f), Swatch.Mesa, Swatch.MesaLight);
                            break;
                        }
                        case Sim.Terrain.Dune:
                            Tint(flats, x, y, h + 0.01f, Swatch.Hay);
                            break;
                        case Sim.Terrain.Salt:
                            Tint(flats, x, y, h + 0.01f, Swatch.Canvas);
                            break;
                        case Sim.Terrain.Ruins:
                            Tint(flats, x, y, h + 0.01f, Swatch.Adobe);
                            if (!low && Noise.Hash(x, y, 7121) < 0.45f)
                                solids.Block(new Vector3(x + 0.5f, h, y + 0.5f),
                                    new Vector3(0.9f, 0.3f + Noise.Hash(x, y, 7122) * 0.6f, 0.18f), Swatch.Adobe);
                            break;
                    }
                }

            if (wv.Count > 0)
            {
                var mesh = new Mesh { name = "River", indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(wv); mesh.SetNormals(wn); mesh.SetUVs(0, wu); mesh.SetTriangles(wt, 0);
                mesh.RecalculateBounds();
                owned.Add(mesh);
                built.Add(Object(parent, "River", mesh, waterMat, false));
            }
            if (flats.VertexCount > 0)
            {
                var mesh = flats.ToMesh("Terrain tints");
                owned.Add(mesh);
                built.Add(Object(parent, mesh.name, mesh, art.ModelMaterial, false));
            }
            if (solids.VertexCount > 0)
            {
                var mesh = solids.ToMesh("Mesas and ruins");
                owned.Add(mesh);
                built.Add(Object(parent, mesh.name, mesh, art.ModelMaterial, !low));
            }
        }

        static void Tint(MeshKit k, int x, int y, float h, Swatch s)
        {
            k.Quad(new Vector3(x, h, y), new Vector3(x, h, y + 1), new Vector3(x + 1, h, y + 1), new Vector3(x + 1, h, y), s, 0f, 1f, true);
        }

        static void WaterTile(List<Vector3> v, List<Vector3> n, List<Vector2> u, List<int> t, int x, int y, float h)
        {
            int k = v.Count;
            v.Add(new Vector3(x, h, y)); v.Add(new Vector3(x, h, y + 1)); v.Add(new Vector3(x + 1, h, y + 1)); v.Add(new Vector3(x + 1, h, y));
            for (int i = 0; i < 4; i++) n.Add(Vector3.up);
            u.Add(new Vector2(x, y)); u.Add(new Vector2(x, y + 1)); u.Add(new Vector2(x + 1, y + 1)); u.Add(new Vector2(x + 1, y));
            t.Add(k); t.Add(k + 1); t.Add(k + 2); t.Add(k); t.Add(k + 2); t.Add(k + 3);
        }

        static GameObject Object(Transform parent, string name, Mesh mesh, Material mat, bool shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go;
        }
    }
}
