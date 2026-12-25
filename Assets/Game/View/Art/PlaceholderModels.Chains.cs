using System.Collections.Generic;
using UnityEngine;

namespace AgeOfVillages.View
{
    public sealed partial class MeshKit
    {
        /// <summary>
        /// How far the model reaches at evenly spaced heights: for each of levels slices, bottom to top, the distance from
        /// the middle to its outer edge in each of sides directions. Gaps between legs count as closed, as a rope would.
        /// </summary>
        public float[] Outline(int levels, int sides, out float top)
        {
            Extent(out top, out _);
            var reach = new float[levels * sides];
            if (top <= 0f) return reach;
            float step = top / levels;
            for (int t = 0; t + 2 < tris.Count; t += 3)
                for (int e = 0; e < 3; e++)
                {
                    var a = verts[tris[t + e]]; var b = verts[tris[t + (e + 1) % 3]];
                    if (a.y > b.y) { var swap = a; a = b; b = swap; }
                    int last = Mathf.Min(levels - 1, Mathf.FloorToInt(b.y / step - 0.5f));
                    for (int l = Mathf.Max(0, Mathf.CeilToInt(a.y / step - 0.5f)); l <= last; l++)
                    {
                        float k = b.y - a.y < 1e-5f ? 0f : ((l + 0.5f) * step - a.y) / (b.y - a.y);
                        float x = Mathf.Lerp(a.x, b.x, k), z = Mathf.Lerp(a.z, b.z, k);
                        for (int i = 0; i < sides; i++)
                        {
                            float w = i * Mathf.PI * 2f / sides;
                            reach[l * sides + i] = Mathf.Max(reach[l * sides + i], x * Mathf.Cos(w) + z * Mathf.Sin(w));
                        }
                    }
                }
            // From the furthest reach in each direction to the edge itself: a rope pulled tight round the slice.
            var edge = new float[reach.Length];
            for (int l = 0; l < levels; l++)
                for (int i = 0; i < sides; i++)
                {
                    float best = float.MaxValue;
                    for (int j = 0; j < sides; j++)
                    {
                        float c = Mathf.Cos((i - j) * Mathf.PI * 2f / sides);
                        if (c > 0.05f) best = Mathf.Min(best, reach[l * sides + j] / c);
                    }
                    edge[l * sides + i] = best;
                }
            return edge;
        }
    }

    /// <summary>Death March: the chains round a tower (the owner's idea, 26 Dec 2026), drawn to its own outline.</summary>
    public static partial class PlaceholderModels
    {
        const int ChainLevels = 14, ChainSides = 16;

        /// <summary>A tower's outline, for its chains.</summary>
        internal sealed class Outline
        {
            public float[] Edge;
            public float Top;
            public Mesh Chains;

            // How far out a chain lies here: over the widest of the slices just below and above, so it never cuts in.
            public float At(float angle, float y)
            {
                float l = Mathf.Clamp(y / Top * ChainLevels - 0.5f, 0f, ChainLevels - 1f);
                int l0 = (int)l, l1 = Mathf.Min(l0 + 1, ChainLevels - 1);
                float i = Mathf.Repeat(angle / (Mathf.PI * 2f), 1f) * ChainSides;
                int i0 = (int)i % ChainSides, i1 = (i0 + 1) % ChainSides;
                float Row(int row) { return Mathf.Max(Edge[row * ChainSides + i0], Edge[row * ChainSides + i1]); }
                float low = Row(l0), high = Row(l1);
                return Mathf.Max(Mathf.Lerp(low, high, l - l0), Mathf.Min(low, high) + 0.5f * Mathf.Abs(high - low));
            }

            /// <summary>The height up to which it is thick enough to chain: not the flag pole.</summary>
            public float Thick()
            {
                for (int l = ChainLevels - 1; l > 0; l--)
                {
                    float sum = 0f;
                    for (int i = 0; i < ChainSides; i++) sum += Edge[l * ChainSides + i];
                    if (sum / ChainSides > 0.18f) return (l + 0.5f) * Top / ChainLevels;
                }
                return Top;
            }
        }

        static Outline OutlineOf(string id)
        {
            if (KindOf(id) != LookKind.Tower && id != "guardpost" && id != "outpost" && id != "picket" && id != "scrappost") return null; // everything that shoots
            var o = new Outline();
            o.Edge = body.Outline(ChainLevels, ChainSides, out o.Top);
            return o;
        }

        /// <summary>The chains round this tower, hidden until asked for; null when its model has no outline.</summary>
        public static GameObject Chains(ModelParts parts)
        {
            var o = parts.Outline;
            if (o == null || o.Top <= 0f) return null;
            if (o.Chains == null) o.Chains = ChainMesh(o);
            return NewMeshObject("Chains", parts.Body, o.Chains, ViewArt.Require().ModelMaterial, true);
        }

        // Two chains wound round it against each other, crossing at the front, and a great padlock where they cross.
        static Mesh ChainMesh(Outline o)
        {
            const float turns = 1.5f, link = 0.19f, front = -Mathf.PI * 0.5f;
            var k = part.Clear();
            float low = o.Thick() * 0.14f, high = o.Thick() * 0.86f;
            Vector3 On(float t, int way)
            {
                float a = front + way * (t - 0.5f) * turns * Mathf.PI * 2f, y = Mathf.Lerp(low, high, t), r = o.At(a, y) + 0.045f;
                return new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
            }
            for (int way = -1; way <= 1; way += 2)
            {
                var from = On(0f, way);
                int n = 0;
                for (int i = 1; i <= 400; i++)
                {
                    var to = On(i / 400f, way);
                    if ((to - from).magnitude < link) continue;
                    ChainLink(k, from, to, n++ % 2 == 0);
                    from = to;
                }
            }
            var mid = On(0.5f, 1);
            k.Block(new Vector3(mid.x, mid.y - 0.2f, mid.z - 0.06f), new Vector3(0.26f, 0.24f, 0.11f), Swatch.Brass, Swatch.Brass, true);
            k.Block(new Vector3(mid.x, mid.y - 0.13f, mid.z - 0.12f), new Vector3(0.05f, 0.1f, 0.02f), Swatch.FeltBlack, Swatch.FeltBlack, true);
            for (int side = -1; side <= 1; side += 2)
                k.Beam(new Vector3(mid.x + side * 0.08f, mid.y, mid.z - 0.06f), new Vector3(mid.x + side * 0.08f, mid.y + 0.13f, mid.z - 0.06f), 0.04f, Swatch.Iron);
            k.Beam(new Vector3(mid.x - 0.1f, mid.y + 0.13f, mid.z - 0.06f), new Vector3(mid.x + 0.1f, mid.y + 0.13f, mid.z - 0.06f), 0.04f, Swatch.Iron);
            return k.ToMesh("Tower chains");
        }

        // One link: every other one lies flat against the wall, open in the middle; the ones between stand on edge.
        static void ChainLink(MeshKit k, Vector3 a, Vector3 b, bool flat)
        {
            const float thick = 0.045f, wide = 0.06f;
            var along = (b - a).normalized;
            var across = Vector3.Cross(along, new Vector3(a.x + b.x, 0f, a.z + b.z).normalized).normalized * wide;
            a -= along * 0.03f; b += along * 0.03f;
            if (!flat) { k.Beam(a, b, thick, Swatch.Iron); return; }
            k.Beam(a + across, b + across, thick, Swatch.Iron);
            k.Beam(a - across, b - across, thick, Swatch.Iron);
            k.Beam(a - across, a + across, thick, Swatch.Iron);
            k.Beam(b - across, b + across, thick, Swatch.Iron);
        }
    }
}
