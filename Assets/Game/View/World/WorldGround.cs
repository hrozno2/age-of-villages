using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The drawn ground's height, view only: flat everywhere except the arroyo, which is cut a little below the plain
    /// so it reads as a dry wash, the railway's gravel bank along it and the bridges' decks. Units sample it so they walk
    /// down into the wash, over the bank and out again. The sim never sees it.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public static partial class WorldGround
    {
        /// <summary>How deep the arroyo's bed lies below the plain, in world units.</summary>
        public const float ArroyoDepth = 0.42f;

        static MapDef map;
        static bool arroyo;
        static Match railway; // the match whose railway runs along the arroyo, else null

        /// <summary>Called by the map view when it builds a match's map; null: level ground.</summary>
        public static void Use(Match m)
        {
            map = m != null ? m.State.Map : null;
            arroyo = map != null && map.Arroyo != null && map.Arroyo.Length >= 2;
            railway = arroyo && TrainSystem.Active(m.State, m.Defs) ? m : null;
        }

        /// <summary>What feet stand on.</summary>
        public static float Height(float x, float z)
        {
            float earth = Earth(x, z);
            if (railway != null) return TrainView.BankHeight(railway, x, z, earth);
            int tx = Mathf.FloorToInt(x), ty = Mathf.FloorToInt(z);
            bool deck = map != null && map.Features != null && map.InBounds(tx, ty) && map.Features.BridgeAt[ty * map.Width + tx] >= 0;
            return deck ? earth + MapTerrainView.DeckHigh : earth;
        }

        /// <summary>The bare earth: what the ground itself, the water, the plants and stones, the bank and the decks are laid on.</summary>
        public static float Earth(float x, float z)
        {
            if (!arroyo) return 0f;
            float along = PlaceholderTextures.ArroyoAlong(x);
            if (along <= 0f) return 0f;
            float off = Mathf.Abs(PlaceholderTextures.ArroyoAcross(x, z));
            if (off >= 4.2f) return 0f;
            // Not Mathf.SmoothStep(1.9f, 4.2f, off): Unity's takes (from, to, t) and returned 1.9 to 4.2, which
            // raised the wash into a ridge with walls that buried the railway.
            float t = Mathf.Clamp01((off - 1.9f) / (4.2f - 1.9f));
            return -ArroyoDepth * along * (1f - t * t * (3f - 2f * t));
        }

        /// <summary>The point with its height set to the ground's; great: for a monster too big to pass below the railway's bridge.</summary>
        public static Vector3 On(Vector3 p, bool great = false)
        {
            p.y = Height(p.x, p.z);
            if (great && railway != null) p.y = TrainView.RailTop(railway, p.x, p.z, p.y);
            return p;
        }
    }
}
