using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The drawn ground's height, view only: flat everywhere except the arroyo, which is cut a little below the plain
    /// so it reads as a dry wash. Units sample it so they walk down into the wash and out again. The sim never sees it.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public static partial class WorldGround
    {
        /// <summary>How deep the arroyo's bed lies below the plain, in world units.</summary>
        public const float ArroyoDepth = 0.42f;

        static bool arroyo;

        /// <summary>Called by the map view when it builds a map.</summary>
        public static void Use(MapDef map)
        {
            arroyo = map != null && map.Arroyo != null && map.Arroyo.Length >= 2;
        }

        public static float Height(float x, float z)
        {
            if (!arroyo) return 0f;
            float along = PlaceholderTextures.ArroyoAlong(x);
            if (along <= 0f) return 0f;
            float off = Mathf.Abs(PlaceholderTextures.ArroyoAcross(x, z));
            if (off >= 4.2f) return 0f;
            return -ArroyoDepth * along * (1f - Mathf.SmoothStep(1.9f, 4.2f, off));
        }

        /// <summary>The point with its height set to the ground's.</summary>
        public static Vector3 On(Vector3 p)
        {
            p.y = Height(p.x, p.z);
            return p;
        }
    }
}
