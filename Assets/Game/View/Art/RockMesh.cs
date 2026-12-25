using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AgeOfVillages.View
{
    /// <summary>A rock somebody asked for on the open map: a stone, a boulder, a big one, a pile, a hoodoo.</summary>
    public enum RockKind { Stone, Boulder, Big, Pile, Hoodoo }

    /// <summary>Where one such rock stands; what it looks like is the <see cref="RockScape"/>'s business.</summary>
    public struct LooseRock
    {
        public RockKind Kind;
        public Vector3 At;
        public float Scale;
        public int Seed;
    }

    /// <summary>One big rock: its size and how it is cut. See <see cref="RockMesh.Body"/>.</summary>
    public struct RockShape
    {
        /// <summary>Half its width, its depth as a share of that, and its height above the ground.</summary>
        public float Radius, Depth, Height;
        /// <summary>Corners round it and beds of stone up it: what it costs (about sides x (layers x 3 + 1.5) x 2 triangles).</summary>
        public int Sides, Layers;
        /// <summary>How deep the upright creases cut, how far the beds stand out, and how square its shoulders are
        /// (2 a dome, 5 a block).</summary>
        public float Crease, Ledge, Square;
        /// <summary>How blocky: 0 rounded by wind, 1 broken into upright blocks with flat faces.</summary>
        public float Block;
        /// <summary>How far its head leans off its foot (world xz).</summary>
        public Vector2 Lean;
    }

    /// <summary>
    /// Rock round: the triangle lists of the map's rock (cliffs, buttresses, boulders, rubble), drawn with the one rock
    /// material (<see cref="RockLook"/>). Shared, smooth-shaded vertices: the rounding comes from the normals, the beds
    /// and grain from the shader, so a big boulder stays under a few hundred triangles. The vertex colour carries what the
    /// shape knows: r how open to the sky (dark in creases), g the stone's own tone, b gold in it (none unless painted on
    /// afterwards), a the height over its foot (the rock takes the ground's colour there). Plain numbers until
    /// <see cref="ToMesh"/>: nothing here runs per frame.
    /// </summary>
    public sealed class RockMesh
    {
        public readonly List<Vector3> Verts = new List<Vector3>(4096);
        public readonly List<Vector3> Normals = new List<Vector3>(4096);
        public readonly List<Color32> Colors = new List<Color32>(4096);
        public readonly List<int> Tris = new List<int>(8192);

        /// <summary>Set: triangles whose three corners it all calls buried are left out (the back of a buttress inside a
        /// mesa).</summary>
        public Func<Vector3, bool> Buried;

        /// <summary>The same rock in a quarter of the triangles, for the far view (null: none made).</summary>
        public RockMesh Far;

        readonly float[] crease = new float[48], lobe = new float[48];
        bool[] hidden = new bool[256];

        /// <summary>Over this height above its foot a rock has its own colour only.</summary>
        const float FootHeight = 0.55f;

        static byte B(float v) { return (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f), 0, 255); }

        public static Color32 Shade(float open, float tone, float overFoot)
        {
            return new Color32(B(open), B(tone), 0, B(overFoot / FootHeight));
        }

        public int Vertex(Vector3 p, Vector3 n, Color32 c)
        {
            Verts.Add(p); Normals.Add(n); Colors.Add(c);
            return Verts.Count - 1;
        }

        /// <summary>
        /// A weathered sandstone body: rounded columns grown together with deep creases between them, beds of stone that
        /// stand out and fall back up its sides, a worn head. foot: the ground under its middle; yaw in radians.
        /// </summary>
        public void Body(Vector3 foot, float yaw, RockShape s, int seed)
        {
            if (Far != null)
            {
                var coarse = s;
                coarse.Sides = Mathf.Max(7, s.Sides / 2);
                coarse.Layers = Mathf.Max(1, s.Layers / 2);
                Far.Buried = Buried;
                Far.Body(foot, yaw, coarse, seed);
            }
            int n = Mathf.Clamp(s.Sides, 5, 44), layers = Mathf.Max(1, s.Layers);
            // Where the creases run: a few of the corners, unevenly spaced, the rock bulging between them.
            int cuts = Mathf.Clamp(2 + (int)(Noise.Hash(seed, 1, 8801) * 3f), 2, n / 3);
            for (int i = 0; i < n; i++) { crease[i] = 0f; lobe[i] = 0f; }
            int first = (int)(Noise.Hash(seed, 2, 8801) * n), at = first, done = 0;
            for (int c = 0; c < cuts; c++)
            {
                int left = n - done, share = c == cuts - 1 ? left : Mathf.Clamp(Mathf.RoundToInt(left / (float)(cuts - c) * (0.65f + 0.7f * Noise.Hash(seed, 10 + c, 8801))), 2, left - 2 * (cuts - c - 1));
                crease[at % n] = 0.55f + 0.45f * Noise.Hash(seed, 20 + c, 8801);
                float big = 0.75f + 0.5f * Noise.Hash(seed, 30 + c, 8801);
                for (int i = 1; i < share; i++) lobe[(at + i) % n] = Mathf.Pow(Mathf.Sin(Mathf.PI * i / share), 1f - 0.65f * s.Block) * big
                    + (Noise.Hash(seed, 100 + at + i, 8801) - 0.5f) * 0.9f * s.Block;
                at += share; done += share;
            }

            int start = Verts.Count, rows = 0;
            float cy = Mathf.Cos(yaw), sy = Mathf.Sin(yaw);
            float tone = 0.35f + 0.3f * Noise.Hash(seed, 3, 8801);
            float tilt = (Noise.Hash(seed, 4, 8801) - 0.5f) * 0.28f, tiltDir = Noise.Hash(seed, 5, 8801) * 6.28f;

            // Row by row: (share of the height, how far the bed stands out, how open).
            Row(foot, s, n, -0.22f / Mathf.Max(0.2f, s.Height), 0.1f, 0.62f, seed, cy, sy, tone, tilt, tiltDir); rows++;
            float u = 0f;
            const float head = 0.86f;
            for (int l = 0; l < layers; l++)
            {
                float tall = head / layers * (0.7f + 0.6f * Noise.Hash(seed, 40 + l, 8801));
                if (l == layers - 1) tall = Mathf.Max(0.08f, head - u);
                float stand = (Noise.Hash(seed, 60 + l, 8801) - 0.45f) * s.Ledge;
                Row(foot, s, n, u + tall * 0.06f, l == 0 ? 0.06f : stand - s.Ledge, l == 0 ? 0.66f : 0.6f, seed + l, cy, sy, tone, tilt, tiltDir); rows++;
                Row(foot, s, n, u + tall * 0.34f, stand, 0.92f, seed + l, cy, sy, tone, tilt, tiltDir); rows++;
                Row(foot, s, n, u + tall * 0.9f, stand * 0.8f, 1f, seed + l, cy, sy, tone, tilt, tiltDir); rows++;
                u += tall;
            }
            Row(foot, s, n, 0.95f, 0f, 1f, seed, cy, sy, tone, tilt, tiltDir); rows++;
            int crown = Vertex(foot + new Vector3(s.Lean.x, s.Height * 1.0f, s.Lean.y), Vector3.up, Shade(1f, tone, s.Height));

            Grid(start, rows, n, crown);
        }

        /// <summary>The wide foot of a butte: fallen rock lying at its angle of rest, gullied, running out into the plain.</summary>
        public void Talus(Vector3 foot, float inner, float outer, float height, int sides, int rows, int seed)
        {
            int start = Verts.Count;
            float tone = 0.35f + 0.3f * Noise.Hash(seed, 3, 8831);
            for (int r = 0; r < rows; r++)
            {
                float t = r / (float)(rows - 1);
                for (int i = 0; i < sides; i++)
                {
                    float a = Mathf.PI * 2f * i / sides, ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                    float spur = Noise.Value(ca * 3.1f + 9f, sa * 3.1f + 9f, seed + 8832) - 0.5f, fine = Noise.Value(ca * 8f + 9f, sa * 8f + 9f + t * 3f, seed + 8833) - 0.5f;
                    float rad = Mathf.Lerp(outer * (1f + 0.5f * spur), inner, t) * (1f + 0.1f * fine);
                    float y = height * Mathf.Pow(t, 1.65f) * (1f + 0.5f * spur) + height * 0.09f * fine * Mathf.Sin(t * Mathf.PI);
                    if (r == 0) y = -0.6f;
                    Vertex(foot + new Vector3(ca * rad, y, sa * rad), Vector3.zero, Shade(0.8f + 0.35f * spur + 0.3f * fine, tone, y * 0.16f));
                }
            }
            int crown = Vertex(foot + new Vector3(0f, height, 0f), Vector3.zero, Shade(1f, tone, height));
            Grid(start, rows, sides, crown);
        }

        void Row(Vector3 foot, RockShape s, int n, float u, float stand, float open, int seed, float cy, float sy, float tone, float tilt, float tiltDir)
        {
            float v = Mathf.Clamp01(u);
            // The creases run out over the shoulder: the worn head is one uneven surface, not a star of them.
            float cutting = 1f - 0.92f * DesertZones.Step(0.74f, 0.98f, u), square = 2f + 3f * s.Block;
            float r = Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(v, s.Square)), 1f / Mathf.Min(s.Square, 2.6f));
            r *= 1f + 0.16f * Mathf.Pow(1f - v, 5f); // it spreads a little where it goes into the ground
            for (int i = 0; i < n; i++)
            {
                float a = Mathf.PI * 2f * i / n, ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                float cut = crease[i] * cutting, beside = 0.3f * cutting * Mathf.Max(crease[(i + 1) % n], crease[(i + n - 1) % n]);
                float soft = Mathf.Max(cut, beside);
                // A bed stands out on one side and dies away on another.
                float run = Noise.Value(ca * 1.3f + seed * 0.37f + 7f, sa * 1.3f + v * 2.2f + 5f, 8811);
                float lump = Noise.Value(ca * 1.1f + 3.7f, sa * 1.1f + v * 1.4f + 9.1f, seed + 8812) - 0.5f;
                float plan = s.Block <= 0f ? 1f : 0.94f * Mathf.Pow(Mathf.Pow(Mathf.Abs(ca), square) + Mathf.Pow(Mathf.Abs(sa), square), -1f / square);
                float k = r * plan * (0.86f + 0.16f * Mathf.Lerp(0.6f, lobe[i], cutting) - s.Crease * soft * (1f - 0.35f * v)) * (1f + lump * 0.42f) + stand * Mathf.Min(1f, r * 1.4f) * (0.25f + 1.3f * run);
                float x = ca * s.Radius * k, z = sa * s.Radius * s.Depth * k;
                float y = u * s.Height;
                // The head is uneven: higher to one side, a saddle in each crease.
                float up = v * v;
                y += s.Height * up * (tilt * (1f - 0.5f * s.Block) * Mathf.Cos(a - tiltDir) * k - 0.1f * soft + lump * 0.16f);
                y += (run - 0.5f) * 0.1f * s.Height * v * (1f - v);
                var p = foot + new Vector3(x * cy + z * sy + s.Lean.x * v * v, y, -x * sy + z * cy + s.Lean.y * v * v);
                float light = open * (1f - 0.62f * cut - 0.2f * (soft - cut)) * Mathf.Lerp(0.74f, 1f, Mathf.Clamp01(y / Mathf.Min(1.2f, s.Height * 0.7f)));
                Vertex(p, Vector3.zero, Shade(light, tone, y));
            }
        }

        // Joins rows of n corners into a closed skin with a crown on top, and gives the corners the smooth normals of it.
        void Grid(int start, int rows, int n, int crown)
        {
            int count = crown - start + 1;
            if (hidden.Length < count) hidden = new bool[count * 2];
            for (int i = 0; i < count; i++) hidden[i] = Buried != null && Buried(Verts[start + i]);
            for (int r = 0; r + 1 < rows; r++)
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    int a = start + r * n + i, b = start + r * n + j, c = a + n, d = b + n;
                    // Split across the shorter way, so a crease stays sharp.
                    if ((Verts[a] - Verts[d]).sqrMagnitude < (Verts[b] - Verts[c]).sqrMagnitude) { Face(start, a, d, b); Face(start, a, c, d); }
                    else { Face(start, a, c, b); Face(start, b, c, d); }
                }
            int top = start + (rows - 1) * n;
            for (int i = 0; i < n; i++) Face(start, top + i, crown, top + (i + 1) % n);
            for (int i = start; i <= crown; i++) Normals[i] = Normals[i].sqrMagnitude > 1e-12f ? Normals[i].normalized : Vector3.up;
        }

        void Face(int start, int a, int b, int c)
        {
            var n = Vector3.Cross(Verts[b] - Verts[a], Verts[c] - Verts[a]);
            Normals[a] += n; Normals[b] += n; Normals[c] += n;
            if (hidden[a - start] && hidden[b - start] && hidden[c - start]) return;
            Tris.Add(a); Tris.Add(b); Tris.Add(c);
        }

        /// <summary>A loose stone, half sunk: about 40 triangles. flat: a fallen slab rather than a cobble.</summary>
        public void Stone(Vector3 foot, float radius, int seed, bool flat = false, int sides = 7)
        {
            if (Far != null && radius > 0.13f) Far.Stone(foot, radius, seed, flat, 5);
            int start = Verts.Count;
            float tall = radius * (flat ? 0.55f : 0.95f) * (0.8f + 0.5f * Noise.Hash(seed, 1, 8821));
            float depth = 0.65f + 0.35f * Noise.Hash(seed, 2, 8821), yaw = Noise.Hash(seed, 3, 8821) * 6.28f, tone = 0.2f + 0.6f * Noise.Hash(seed, 4, 8821);
            float cy = Mathf.Cos(yaw), sy = Mathf.Sin(yaw);
            float lean = (Noise.Hash(seed, 5, 8821) - 0.5f) * 0.5f;
            for (int r = 0; r < 3; r++)
            {
                float v = r == 0 ? -0.25f : r == 1 ? 0.45f : flat ? 0.92f : 0.86f;
                float k = r == 0 ? 0.92f : r == 1 ? 1f : flat ? 0.84f : 0.72f;
                for (int i = 0; i < sides; i++)
                {
                    float a = Mathf.PI * 2f * (i + r * 0.35f) / sides;
                    float j = 0.66f + 0.56f * Noise.Hash(seed + (r == 2 ? 1 : 0), i, 8822); // broken, not rolled
                    float x = Mathf.Cos(a) * radius * k * j, z = Mathf.Sin(a) * radius * depth * k * j;
                    float y = v * tall + (r == 2 ? x * lean + (Noise.Hash(seed, i, 8823) - 0.5f) * tall * 0.3f : 0f);
                    Vertex(foot + new Vector3(x * cy + z * sy, y, -x * sy + z * cy), Vector3.zero, Shade(r == 0 ? 0.55f : r == 1 ? 0.88f : 1f, tone, y + 0.12f));
                }
            }
            int crown = Vertex(foot + new Vector3(0f, tall * (flat ? 0.94f : 0.98f), 0f), Vector3.zero, Shade(1f, tone, tall + 0.2f));
            Grid(start, 3, sides, crown);
        }

        public void Clear() { Verts.Clear(); Normals.Clear(); Colors.Clear(); Tris.Clear(); }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name, indexFormat = Verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(Verts);
            mesh.SetNormals(Normals);
            mesh.SetColors(Colors);
            mesh.SetTriangles(Tris, 0);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
