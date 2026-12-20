using System.Collections.Generic;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The finished clutter models, apart from where they stand: four of each kind, made once per map look and graphics
    /// level and then only copied into the merged meshes. This is the one place to change when a kind gets a better
    /// model: anything that can be put into a <see cref="MeshKit"/> standing at the origin, its back to +z, will do.
    /// </summary>
    public static class ClutterLibrary
    {
        const int Variants = 4;
        static readonly Dictionary<int, MeshKit> made = new Dictionary<int, MeshKit>();

        /// <summary>The model of this kind: 800 triangles or so on High, rounder than square on Medium, plain on Low.</summary>
        public static MeshKit Get(Clutter kind, int seed, MapLook look, GraphicsQuality.Level level)
        {
            int variant = (int)(Noise.Hash(seed, 7, 8940) * Variants), key = ((int)look.Biome * 64 + (int)kind) * 16 + variant * 4 + (int)level;
            if (!made.TryGetValue(key, out var kit))
            {
                made[key] = kit = new MeshKit();
                PlaceholderModels.ClutterModel(kit, kind, (int)kind * 101 + variant * 37 + 5, look, level == GraphicsQuality.Level.High ? 2f : level == GraphicsQuality.Level.Medium ? 1.5f : 1f);
            }
            return kit;
        }

        /// <summary>Adds one piece to a merged mesh, at its place on the drawn ground.</summary>
        public static void Add(MeshKit into, in ClutterPiece p, MapLook look, GraphicsQuality.Level level)
        {
            into.Push(Matrix4x4.TRS(new Vector3(p.At.x, WorldGround.Height(p.At.x, p.At.y), p.At.y), Quaternion.Euler(p.Pitch, p.Yaw, p.Roll), Vector3.one * p.Scale));
            into.Add(Get(p.Kind, p.Seed, look, level));
            into.Pop();
        }
    }
}
