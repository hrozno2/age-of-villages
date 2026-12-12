using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The handful of shared materials every view draws with, created as assets by the scene builder. At runtime the
    /// model material gets a freshly generated swatch atlas, so models and atlas never drift apart.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public sealed partial class ViewArt : MonoBehaviour
    {
        [Tooltip("URP Lit with the swatch atlas: buildings, units, trees and props.")]
        public Material Models;
        [Tooltip("URP Lit for the map ground; MapView gives an instance its generated texture.")]
        public Material Ground;
        [Tooltip("URP Lit with the tiling desert texture: the hills around the map.")]
        public Material Hills;
        [Tooltip("Opaque HDR electric blue: coils, lamps and windows of powered buildings.")]
        public Material Glow;
        [Tooltip("Alpha-blended, vertex-coloured: overlay lines, rings and bars.")]
        public Material Overlay;
        [Tooltip("Additive HDR, vertex-coloured: tracers and arcs, so they bloom.")]
        public Material OverlayGlow;
        [Tooltip("Alpha-blended soft disc, vertex-coloured: smoke, dust and contact shadows.")]
        public Material Soft;
        [Tooltip("Additive soft disc, HDR: muzzle flashes and sparks.")]
        public Material SoftGlow;

        public static ViewArt Current { get; private set; }

        Texture2D atlas;
        Material runtimeModels;

        /// <summary>The model material in use: the asset's settings with the generated atlas.</summary>
        public Material ModelMaterial
        {
            get
            {
                if (runtimeModels == null)
                {
                    atlas = PlaceholderTextures.Atlas();
                    runtimeModels = new Material(Models) { name = "Models (runtime)" };
                    runtimeModels.SetTexture("_BaseMap", atlas);
                }
                return runtimeModels;
            }
        }

        void Awake()
        {
            Current = this;
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
            if (runtimeModels != null) Destroy(runtimeModels);
            if (atlas != null) Destroy(atlas);
        }

        /// <summary>The scene's art, or an error naming the fix when the scene has none.</summary>
        public static ViewArt Require()
        {
            if (Current == null) Current = FindAnyObjectByType<ViewArt>();
            if (Current == null)
                throw new System.InvalidOperationException(
                    "No ViewArt in the scene. Rebuild it with Age of Villages > Rebuild Match Scene.");
            return Current;
        }
    }
}
