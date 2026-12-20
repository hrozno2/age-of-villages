using System.Collections.Generic;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The boardwalk from one porch to the next. Looks only: it lies flat on the ground and the rules never hear of it.
    /// </summary>
    public static partial class PlaceholderModels
    {
        static readonly Dictionary<string, Mesh> walkMeshes = new Dictionary<string, Mesh>();

        /// <summary>A boardwalk over a gap of so many tiles to the next building on the right, as a child of this building's
        /// view so it comes and goes with it.</summary>
        public static GameObject WalkTo(Transform building, Vector2 footprint, int gap, int seed, string skin)
        {
            seed &= 3;
            string key = footprint.x + "x" + footprint.y + ":" + gap + ":" + seed;
            if (!walkMeshes.TryGetValue(key, out var mesh) || mesh == null)
            {
                body.Clear();
                float hx = footprint.x * 0.5f;
                WalkBoards(hx - 0.16f, hx + gap + 0.16f, -footprint.y * 0.5f + 0.36f, seed);
                mesh = body.ToMesh("Boardwalk");
                body.Clear();
                walkMeshes[key] = mesh;
            }
            return NewMeshObject("Boardwalk", building, mesh, SkinAtlas.For(skin), true);
        }

        // Boards laid side by side on the earth from x0 to x1, no two ending in line.
        static void WalkBoards(float x0, float x1, float z, int seed)
        {
            int n = Mathf.Max(2, Mathf.RoundToInt((x1 - x0) / 0.2f));
            float w = (x1 - x0) / n;
            for (int i = 0; i < n; i++)
            {
                float q = Noise.Hash(i, seed, 81);
                body.Push(new Vector3(x0 + (i + 0.5f) * w, 0.012f, z + (q - 0.5f) * 0.09f), (Noise.Hash(i, seed, 83) - 0.5f) * 5f);
                body.Block(Vector3.zero, new Vector3(w - 0.015f, 0.04f + 0.012f * q, 0.6f), q > 0.85f ? Swatch.Weathered : Swatch.Plank);
                body.Pop();
            }
        }
    }
}
