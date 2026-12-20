using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Hazards round: the slow breathing of a map's lava glow. One colour set on one material per frame, on the
    /// pause-aware <see cref="ViewClock"/> (so it holds still while the match is held). Added by
    /// <see cref="HazardTerrainView"/>; maps without lava have none.
    /// </summary>
    public sealed class LavaGlow : MonoBehaviour
    {
        static readonly int ColorId = Shader.PropertyToID("_Color");

        /// <summary>The additive glow material of this map's lava (owned by the map view).</summary>
        public Material Glow;

        void Update()
        {
            if (Glow == null) return;
            float t = ViewClock.Time;
            // Two slow waves, so the pulse never looks like a metronome.
            float k = 1.3f + 0.3f * Mathf.Sin(t * 1.3f) + 0.12f * Mathf.Sin(t * 3.1f + 1.7f);
            Glow.SetColor(ColorId, new Color(k, k, k, 1f));
        }
    }
}
