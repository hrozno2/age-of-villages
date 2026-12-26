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
        [Tooltip("Weathered.shader with the swatch atlas: buildings, units, trees and props. How strong the wear and the light from the ground are is set here.")]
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

        Material runtimeFigures, runtimeTravel, runtimeWrecks, runtimeGhosts;
        Texture2D table;

        /// <summary>The model material in use: the asset's settings with the generated atlas. It weathers: for what stands on
        /// the map. People use <see cref="FigureMaterial"/>, wagons and trains <see cref="TravelMaterial"/>.</summary>
        public Material ModelMaterial
        {
            get
            {
                if (runtimeModels == null)
                {
                    atlas = PlaceholderTextures.Atlas();
                    runtimeModels = new Material(Models) { name = "Models (runtime)" };
                    runtimeModels.SetTexture("_BaseMap", atlas);
                    runtimeModels.SetTexture("_WearMap", DesertTextures.NoiseMap);
                    runtimeModels.SetVector("_Cells", new Vector4(PlaceholderTextures.AtlasColumns, PlaceholderTextures.AtlasRows, 0f, 0f));
                    table = SurfaceLayers.Table();
                    runtimeModels.SetTexture("_SwatchTable", table);
                    SurfaceLayers.Bind();
                }
                return runtimeModels;
            }
        }

        /// <summary>The same atlas without any wear: people, heroes, beasts of a side, bars. Always clear and saturated.</summary>
        public Material FigureMaterial
        {
            get
            {
                if (runtimeFigures == null)
                {
                    runtimeFigures = new Material(ModelMaterial) { name = "Figures (runtime)" };
                    runtimeFigures.DisableKeyword("_WEATHERED");
                }
                return runtimeFigures;
            }
        }

        /// <summary>Weathered, for things that travel (trains, wagons, herds): the stains stay on the body as it moves.</summary>
        public Material TravelMaterial
        {
            get
            {
                if (runtimeTravel == null)
                {
                    runtimeTravel = new Material(ModelMaterial) { name = "Travellers (runtime)" };
                    runtimeTravel.SetFloat("_Rooted", 0f);
                }
                return runtimeTravel;
            }
        }

        /// <summary>The figures' material gone pale and green: a soldier that got up as a ghost.</summary>
        public Material GhostMaterial
        {
            get
            {
                if (runtimeGhosts == null)
                {
                    runtimeGhosts = new Material(FigureMaterial) { name = "Ghosts (runtime)" };
                    runtimeGhosts.SetColor("_BaseColor", new Color(0.7f, 1.5f, 1.05f));
                }
                return runtimeGhosts;
            }
        }

        /// <summary>The travellers' material burnt black: what is left of a machine.</summary>
        public Material WreckMaterial
        {
            get
            {
                if (runtimeWrecks == null)
                {
                    runtimeWrecks = new Material(TravelMaterial) { name = "Wrecks (runtime)" };
                    runtimeWrecks.SetColor("_BaseColor", new Color(0.26f, 0.21f, 0.18f));
                }
                return runtimeWrecks;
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
            if (runtimeFigures != null) Destroy(runtimeFigures);
            if (runtimeTravel != null) Destroy(runtimeTravel);
            if (runtimeWrecks != null) Destroy(runtimeWrecks);
            if (runtimeGhosts != null) Destroy(runtimeGhosts);
            if (atlas != null) Destroy(atlas);
            if (table != null) Destroy(table);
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
