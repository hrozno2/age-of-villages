using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The flash flood's water: for each line it can take, one still mesh over the river's bed, exactly as wide as the river
    /// is drawn. The shader (FloodWater) lifts it behind the front and thins it out behind the tail, so that a frame only
    /// says where the front is.
    /// </summary>
    public sealed partial class MapEventView
    {
        const float FloodDrains = 16f; // tiles behind the flood's tail until the bed is empty again
        static readonly int FrontId = Shader.PropertyToID("_Front"), WayId = Shader.PropertyToID("_Way");
        GameObject[] floods; // one a line; null on a map without a flood
        Material floodWater;
        int floodLine;
        float floodFront = float.MaxValue; // tiles along its line

        void BuildFloods(MatchState s, Transform parent)
        {
            // The river as MapTerrainView draws it, and how near a bridge's deck is: the flood stays under those.
            int perTile = GraphicsQuality.Low ? 2 : 3;
            var bed = new ReliefField(s.Map, t => t == Sim.Terrain.Water || t == Sim.Terrain.Ford || t == Sim.Terrain.Bridge, perTile, MapRelief.Margin).Soften();
            var decks = new ReliefField(s.Map, t => t == Sim.Terrain.Bridge, perTile, MapRelief.Margin);
            floodWater = new Material(Resources.Load<Shader>("FloodWater")) { name = "Flood water (runtime)" };
            floodWater.SetTexture("_NoiseMap", DesertTextures.NoiseMap);
            floodWater.SetFloat("_Length", def.length / (float)Geo.Tile);
            floodWater.SetFloat("_Drain", FloodDrains);
            owned.Add(floodWater);
            floods = new GameObject[site.Lines.Length];
            for (int l = 0; l < floods.Length; l++)
            {
                var mesh = FloodBed(l, bed, decks);
                owned.Add(mesh);
                floods[l] = MeshObject("Flood", mesh, floodWater, parent);
                floods[l].GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        // A row of points across the river every half tile down the line, from bank to bank and a little past them.
        Mesh FloodBed(int l, ReliefField bed, ReliefField decks)
        {
            const int Across = 12;
            const float Step = 0.5f, Past = 0.4f;
            Line(l, out var a, out var dir, out var perp, out float len);
            float hw = def.halfWidth / (float)Geo.Tile;
            var at = new List<Vector3>(); var deeper = new List<Vector3>(); var uv = new List<Vector4>(); var tris = new List<int>();
            for (float along = 0f; along < len + Step; along += Step)
            {
                float lo = 0f, hi = 0f;
                bool wet = false;
                for (float x = -hw; x <= hw; x += 0.25f)
                {
                    var p = a + dir * along + perp * x;
                    if (bed.At(p.x, p.z) < 0.5f) continue;
                    if (!wet) lo = x;
                    wet = true;
                    hi = x;
                }
                for (int i = 0; i <= Across; i++)
                {
                    float x = Mathf.Lerp(lo - Past, hi + Past, i / (float)Across);
                    var p = a + dir * along + perp * x;
                    p.y = 0.05f; // rivers run on level ground; just over their sheet
                    at.Add(p);
                    deeper.Add(new Vector3(bed.At(p.x + 0.4f, p.z) - bed.At(p.x - 0.4f, p.z), 0f, bed.At(p.x, p.z + 0.4f) - bed.At(p.x, p.z - 0.4f)) / 0.4f);
                    uv.Add(new Vector4(bed.At(p.x, p.z) * 2f - 1f, along, x, 1f - Mathf.Clamp01(decks.At(p.x, p.z) * 2f)));
                    int k = at.Count - 1;
                    if (along == 0f || i == 0) continue;
                    int back = k - Across - 1;
                    tris.Add(back - 1); tris.Add(back); tris.Add(k);
                    tris.Add(back - 1); tris.Add(k); tris.Add(k - 1);
                }
            }
            var mesh = new Mesh { name = "Flood", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(at); mesh.SetNormals(deeper); mesh.SetUVs(0, uv); mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        // The front is where the rules have it while the flood runs; after that the last of it runs off by itself.
        void ShowFlood(MapEventSiteState st, float alpha)
        {
            if (st.Phase == MapEventPhase.Active)
            {
                floodLine = st.Runs % floods.Length;
                floodFront = (st.Front + def.speed * alpha) / Geo.Tile;
            }
            else floodFront += def.speed / (float)Geo.Tile / MatchRunner.TickSeconds * ViewClock.Delta;
            Line(floodLine, out _, out var dir, out _, out float len);
            bool wet = floodFront < len + def.length / (float)Geo.Tile + FloodDrains;
            for (int l = 0; l < floods.Length; l++) if (floods[l].activeSelf != (wet && l == floodLine)) floods[l].SetActive(wet && l == floodLine);
            floodWater.SetFloat(FrontId, floodFront);
            floodWater.SetVector(WayId, dir);
        }
    }
}
