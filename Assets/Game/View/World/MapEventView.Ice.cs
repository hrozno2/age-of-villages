using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The breaking ice: the sheet cut into crooked pieces. In the warning their edges are the cracks; while the ice is
    /// open, dark water fills the whole shape of the sheet and the pieces lie in it as floes, which drift apart, rock, and
    /// close up again before it freezes over. The floes are one mesh, moved by its blend shapes.
    /// </summary>
    public sealed partial class MapEventView
    {
        SkinnedMeshRenderer floes; // blend shapes: 0 adrift, 1 and 2 rocking
        GameObject openWater;
        Material iceWater;
        QuadBatch shore;

        void BuildIce(MatchState s, ViewArt art, Transform parent)
        {
            // The sheet as HazardTerrainView draws it.
            var ice = new ReliefField(s.Map, t => t == Sim.Terrain.Ice, GraphicsQuality.Low ? 2 : 3, 1).Soften();
            var at = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            var over = new Material(art.Overlay) { name = "Shore (runtime)", renderQueue = art.Overlay.renderQueue + 1 }; // over the snow's lip
            shore = new QuadBatch("Map event shore", parent, over);
            shore.Begin();
            ice.March(0.5f, null, null, (p, n) =>
            {
                int k = at.Count;
                for (int i = 0; i < n; i++) { at.Add(Ground(p[i])); uv.Add(new Vector2(ice.At(p[i].x, p[i].z) * 2f - 1f, 0f)); }
                for (int i = 1; i + 1 < n; i++) { tris.Add(k); tris.Add(k + i + 1); tris.Add(k + i); }
            }, (a, b) => shore.GroundLine(Ground(a), Ground(b), 0.22f, Ink()));
            shore.End();
            shore.Fade(0f);
            var sheet = new Mesh { name = "Open water", indexFormat = IndexFormat.UInt32 };
            sheet.SetVertices(at); sheet.SetUVs(0, uv); sheet.SetTriangles(tris, 0);
            sheet.RecalculateNormals(); sheet.RecalculateBounds();
            iceWater = DesertWater.Body(MapLook.Of(s.Map)) ?? new Material(art.Ground) { name = "Open water (runtime)" };
            iceWater.SetColor("_BaseColor", new Color(0.05f, 0.12f, 0.17f)); // Low's plain sheet
            iceWater.SetFloat("_Smoothness", 0.85f);
            iceWater.SetColor("_Shallow", new Color(0.15f, 0.27f, 0.32f));
            iceWater.SetColor("_Deep", new Color(0.03f, 0.09f, 0.14f));
            openWater = MeshObject("Open water", sheet, iceWater, parent);
            openWater.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            still.Begin();
            var mesh = Floes(ice);
            still.End();
            still.Fade(0f);
            var go = new GameObject("Floes");
            go.transform.SetParent(parent, false);
            floes = go.AddComponent<SkinnedMeshRenderer>();
            floes.sharedMesh = mesh;
            floes.sharedMaterial = HazardTerrainView.IceMaterial(art, owned);
            floes.localBounds = new Bounds(mesh.bounds.center, mesh.bounds.size + Vector3.one);
            floes.shadowCastingMode = ShadowCastingMode.Off;
            go.SetActive(false);
            owned.Add(over); owned.Add(sheet); owned.Add(iceWater); owned.Add(mesh);
        }

        // The pieces, and in the still batch the cracks between them. Neighbours share the shaken corners of a grid and the
        // kink in the edge between two of them, so that they fit.
        Mesh Floes(ReliefField ice)
        {
            const float Size = 1.6f;
            int side = Mathf.CeilToInt(Mathf.Max(ice.Tw, ice.Th) / Size) + 1;
            var corner = new Vector3[side * side];
            var on = new bool[side * side];
            for (int k = 0; k < corner.Length; k++)
            {
                corner[k] = new Vector3(k % side + Noise.Hash(k, 1, 61) * 0.62f, 0f, k / side + Noise.Hash(k, 2, 61) * 0.62f) * Size;
                on[k] = OntoIce(ice, ref corner[k]);
            }
            var at = new List<Vector3>(); var normal = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            var adrift = new List<Vector3>(); var turned = new List<Vector3>();
            var rock = new[] { new List<Vector3>(), new List<Vector3>() };
            void Add(Vector3 p, Vector3 n) { at.Add(p); normal.Add(n); uv.Add(new Vector2(p.x, p.z)); }
            var rim = new List<Vector3>();
            for (int k = 0; k < side * (side - 1); k++)
            {
                if (k % side == side - 1) continue;
                rim.Clear();
                var c = Vector3.zero;
                int[] around = { k, k + 1, k + 1 + side, k + side };
                for (int i = 0; i < 4; i++)
                {
                    int p = around[i];
                    if (!on[p]) continue;
                    rim.Add(corner[p]);
                    int q = around[(i + 1) % 4];
                    if (!on[q]) q = around[(i + 2) % 4];
                    int lo = Mathf.Min(p, q), hi = Mathf.Max(p, q);
                    var along = corner[hi] - corner[lo];
                    if (!on[q] || along.magnitude < 0.35f) continue;
                    var kink = corner[lo] + along * (0.3f + 0.4f * Noise.Hash(lo, hi, 62)) + new Vector3(-along.z, 0f, along.x) * ((Noise.Hash(lo, hi, 63) - 0.5f) * 0.34f);
                    if (OntoIce(ice, ref kink)) rim.Add(kink);
                }
                float area = 0f;
                for (int i = 0; i < rim.Count; i++) { var p = rim[i]; var q = rim[(i + 1) % rim.Count]; area += (p.x * q.z - q.x * p.z) * 0.5f; c += p / rim.Count; }
                if (area < 0.45f) continue;

                // The top with a worn edge round it, and the sides down through the water.
                int first = at.Count, n = rim.Count;
                c.y = WorldGround.Height(c.x, c.z) + 0.08f;
                Add(c, Vector3.up);
                for (int i = 0; i < n; i++) { rim[i] = new Vector3(rim[i].x, c.y - 0.035f, rim[i].z); Add(Vector3.Lerp(new Vector3(rim[i].x, c.y, rim[i].z), c, 0.1f), Vector3.up); }
                for (int i = 0; i < n; i++) Add(rim[i], (Vector3.up + (rim[i] - c).normalized).normalized);
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n, inner = first + 1, outer = inner + n, wall = at.Count;
                    var away = Vector3.Cross(Vector3.up, rim[j] - rim[i]).normalized;
                    Add(rim[i], away); Add(rim[j], away); Add(rim[j] + Vector3.down * 0.7f, away); Add(rim[i] + Vector3.down * 0.7f, away);
                    tris.AddRange(new[] { first, inner + j, inner + i, inner + i, inner + j, outer + j, inner + i, outer + j, outer + i, wall, wall + 1, wall + 2, wall, wall + 2, wall + 3 });
                    still.GroundLine(Ground(rim[i]), Ground(rim[j]), 0.07f, new Color32(25, 55, 85, 220));
                }

                // Adrift: worn smaller, turned a little, proud of the water; some go under.
                float H(int what) { return Noise.Hash(k, what, 64); }
                bool sinks = H(0) < 0.3f;
                float size = sinks ? 0.2f : 0.5f + 0.32f * H(1);
                var turn = Quaternion.Euler(8f * (H(2) - 0.5f), 28f * (H(3) - 0.5f), 8f * (H(4) - 0.5f));
                var to = c + new Vector3(H(3) - 0.5f, 0f, H(4) - 0.5f) * 0.35f + Vector3.up * (sinks ? -0.5f : 0.1f + 0.12f * H(5));
                for (int v = first; v < at.Count; v++)
                {
                    var arm = turn * ((at[v] - c) * size);
                    adrift.Add(to + arm - at[v]);
                    turned.Add(turn * normal[v] - normal[v]);
                    for (int r = 0; r < 2; r++) rock[r].Add(Vector3.Cross(new Vector3(H(6 + r) - 0.5f, 0f, H(8 + r) - 0.5f), arm) * 0.3f + Vector3.up * (0.05f * (H(10 + r) - 0.5f)));
                }
            }
            var mesh = new Mesh { name = "Floes", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(at); mesh.SetNormals(normal); mesh.SetUVs(0, uv); mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mesh.AddBlendShapeFrame("Adrift", 100f, adrift.ToArray(), turned.ToArray(), null);
            for (int r = 0; r < 2; r++) mesh.AddBlendShapeFrame("Rock " + r, 100f, rock[r].ToArray(), null, null);
            return mesh;
        }

        // A point beyond the drawn ice is drawn back a little way inside its edge; one far from any ice is no part of it.
        static bool OntoIce(ReliefField ice, ref Vector3 p)
        {
            for (int step = 0; step < 14; step++)
            {
                if (ice.At(p.x, p.z) >= 0.6f) return true;
                var way = ice.Outward(p.x, p.z);
                if (way == Vector2.zero) return false;
                p -= new Vector3(way.x, 0f, way.y) * 0.12f;
            }
            return false;
        }

        void DrawIce(MatchState s, MapEventSiteState st, float alpha)
        {
            bool warning = st.Phase == MapEventPhase.Warning, open = st.Phase == MapEventPhase.Active;
            float left = ((warning ? st.NextStart : st.EndsAt) - s.Tick - alpha) * MatchRunner.TickSeconds;
            // More and more cracks, and the shore beats faster as the time comes.
            still.Fade(warning ? 1.1f - left * 0.08f : 0f);
            shore.Fade(warning ? 0.7f + 0.3f * Mathf.Sin(ViewClock.Time * (left < 3f ? 14f : 6f)) : 0f);
            if (warning) quads++;
            if (openWater.activeSelf != open) { openWater.SetActive(open); floes.gameObject.SetActive(open); }
            if (!open) return;
            float since = def.activeTicks * MatchRunner.TickSeconds - left;
            float apart = Mathf.SmoothStep(0f, 1f, since / 1.4f) * Mathf.SmoothStep(0f, 1f, left / 1.8f);
            floes.SetBlendShapeWeight(0, 100f * apart);
            for (int r = 0; r < 2; r++) floes.SetBlendShapeWeight(1 + r, apart * (50f + 50f * Mathf.Sin(ViewClock.Time * (1.3f + 0.4f * r) + r * 2f)));
            iceWater.SetFloat("_Alpha", 0.96f * Mathf.Clamp01(left * 2f)); // freezing over
            if (since > 0.9f) return;
            // A breath of ice dust where it broke.
            for (int i = 0; i < zone.Count; i += Low ? 16 : 6)
                Puff(soft, zone[i] + Vector3.up * (0.2f + since * 0.6f), 0.5f + since * 0.6f, new Color32(235, 243, 248, (byte)(120f * (1f - since / 0.9f))));
        }
    }
}
