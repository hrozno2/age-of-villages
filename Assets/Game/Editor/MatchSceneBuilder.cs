using System.Collections.Generic;
using System.IO;
using AgeOfVillages.View;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
using BlendMode = UnityEngine.Rendering.BlendMode;
using CullMode = UnityEngine.Rendering.CullMode;

namespace AgeOfVillages.EditorTools
{
    /// <summary>
    /// Generates Assets/Scenes/Match.unity and everything it draws with: the shared materials, their generated
    /// textures, the post-processing profile, and the HUD's panel settings. Re-running it replaces all of them. Batch:
    /// unity run . -- -executeMethod AgeOfVillages.EditorTools.MatchSceneBuilder.Build
    /// </summary>
    public static class MatchSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Match.unity";
        const string Folder = "Assets/Game/View/Art/Generated";
        const string UnlitShader = "AgeOfVillages/ViewUnlit";
        const string LitShader = "Universal Render Pipeline/Lit";
        const string ModelShader = "AgeOfVillages/Weathered";
        const string UiFolder = "Assets/Game/View/UI";

        [MenuItem("Age of Villages/Rebuild Match Scene")]
        public static void Build()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Game/View/Art", "Generated");

            var atlas = SaveTexture(PlaceholderTextures.Atlas(), "SwatchAtlas", TextureWrapMode.Clamp, false);
            var desert = SaveTexture(PlaceholderTextures.Desert(256), "DesertTile", TextureWrapMode.Repeat, false);
            var disc = SaveTexture(PlaceholderTextures.SoftDisc(64), "SoftDisc", TextureWrapMode.Clamp, true);
            // The HUD's stylesheet refers to these by path.
            SaveTexture(PlaceholderTextures.WoodPanel(256, 128), "HudWood", TextureWrapMode.Repeat, false);
            SaveTexture(PlaceholderTextures.Paper(256), "HudPaper", TextureWrapMode.Clamp, false);
            // A stylesheet imported before its images existed keeps a broken reference until it is imported again.
            AssetDatabase.ImportAsset(UiFolder + "/Hud.uss", ImportAssetOptions.ForceUpdate);

            var models = Weathered("Models", atlas);
            var ground = Lit("Ground", null, 0.02f);
            var hills = Lit("Hills", desert, 0.02f);
            var glow = Unlit("Glow", null, Palette.ElectricGlow, BlendMode.One, BlendMode.Zero, true, CullMode.Back, 2000, false);
            var overlay = Unlit("Overlay", null, Color.white, BlendMode.SrcAlpha, BlendMode.OneMinusSrcAlpha, false, CullMode.Off, 3000, true);
            var overlayGlow = Unlit("OverlayGlow", null, Color.white * 3.5f, BlendMode.SrcAlpha, BlendMode.One, false, CullMode.Off, 3050, true);
            var soft = Unlit("Soft", disc, Color.white, BlendMode.SrcAlpha, BlendMode.OneMinusSrcAlpha, false, CullMode.Off, 3000, true);
            var softGlow = Unlit("SoftGlow", disc, Color.white * 3f, BlendMode.SrcAlpha, BlendMode.One, false, CullMode.Off, 3050, true);
            var profile = VolumeProfileAsset();
            var panelSettings = HudPanelSettings();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Warm, low late-afternoon sun from the west-south-west, soft shadows.
            var sun = new GameObject("Sun");
            var light = sun.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = Palette.Sun;
            light.intensity = 1.55f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.82f;
            sun.transform.rotation = Quaternion.Euler(36f, 62f, 0f);

            // Tinted ambient so shadow sides are dusty blue, never black; warm haze hides the far hills' edge.
            RenderSettings.skybox = null;
            RenderSettings.sun = light;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Palette.AmbientSky;
            RenderSettings.ambientEquatorColor = Palette.AmbientEquator;
            RenderSettings.ambientGroundColor = Palette.AmbientGround;
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Palette.Haze;
            RenderSettings.fogStartDistance = 75f;
            RenderSettings.fogEndDistance = 210f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Palette.Sky;
            cam.fieldOfView = 40f;
            cam.nearClipPlane = 0.5f;
            cam.farClipPlane = 400f;
            cam.allowHDR = true;
            var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            camData.antialiasingQuality = AntialiasingQuality.High;
            camGo.AddComponent<RtsCamera>();
            camGo.AddComponent<AudioListener>();

            var volumeGo = new GameObject("Post-processing");
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 1f;
            volume.sharedProfile = profile;

            var match = new GameObject("Match");
            var art = match.AddComponent<ViewArt>();
            art.Models = models; art.Ground = ground; art.Hills = hills; art.Glow = glow;
            art.Overlay = overlay; art.OverlayGlow = overlayGlow; art.Soft = soft; art.SoftGlow = softGlow;
            match.AddComponent<MatchRunner>();
            match.AddComponent<CombatEffects>();
            match.AddComponent<MapView>();
            match.AddComponent<BuildingViews>();
            match.AddComponent<UnitViews>();
            match.AddComponent<OverlayView>();
            match.AddComponent<HeroEffects>();
            match.AddComponent<Atmosphere>();
            match.AddComponent<WeatherView>();
            match.AddComponent<AmbientLife>();
            var placement = match.AddComponent<PlacementController>();

            var hud = new GameObject("HUD");
            var doc = hud.AddComponent<UIDocument>();
            var docData = new SerializedObject(doc);
            docData.FindProperty("m_PanelSettings").objectReferenceValue = panelSettings;
            docData.FindProperty("sourceAsset").objectReferenceValue = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(UiFolder + "/Hud.uxml");
            docData.ApplyModifiedPropertiesWithoutUndo();
            var hudController = hud.AddComponent<HudController>();
            hudController.Placement = placement;
            hud.AddComponent<TargetBar>();
            hud.AddComponent<HeroPanel>();
            hud.AddComponent<WaveTimer>();
            hud.AddComponent<BoardPanel>();
            hud.AddComponent<EndScreen>();
            placement.Ui = doc;

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings();
            AssetDatabase.SaveAssets();
            Debug.Log("Match scene rebuilt at " + ScenePath);
        }

        // Scales with the screen from a 1600 x 900 reference, by whichever of width and height is the tighter fit
        // (Expand): the panel is never smaller than 1600 x 900, so nothing designed there can run out of room. A
        // 16:9 screen gets exactly 1600 x 900 (720p at 0.8, 1080p at 1.2, 4K at 2.4); an ultrawide screen keeps the
        // 16:9 scale of its height and gets a wider panel (2560 x 1080: 2133 x 900), where the HUD's centre parts keep
        // their 16:9 width (hud--wide in HudLayout.uss); a taller screen (16:10, 4:3) gets a taller panel.
        // Reuses the asset when it exists, so the scene's reference survives rebuilds.
        static PanelSettings HudPanelSettings()
        {
            string path = UiFolder + "/HudPanelSettings.asset";
            var settings = AssetDatabase.LoadAssetAtPath<PanelSettings>(path);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<PanelSettings>();
                settings.name = "HudPanelSettings";
                AssetDatabase.CreateAsset(settings, path);
            }
            settings.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(UiFolder + "/HudTheme.tss");
            settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            settings.referenceResolution = new Vector2Int(1600, 900);
            settings.screenMatchMode = PanelScreenMatchMode.Expand;
            settings.sortingOrder = 0;
            EditorUtility.SetDirty(settings);
            return settings;
        }

        static void AddToBuildSettings()
        {
            var scenes = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(ScenePath, true) };
            foreach (var s in EditorBuildSettings.scenes)
                if (s.path != ScenePath) scenes.Add(s);
            EditorBuildSettings.scenes = scenes.ToArray();
            MenuSceneBuilder.PutFirstInBuild(); // the main menu stays the first scene
        }

        static Texture2D SaveTexture(Texture2D tex, string name, TextureWrapMode wrap, bool alpha)
        {
            string path = Folder + "/" + name + ".png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.alphaSource = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            importer.alphaIsTransparency = alpha;
            importer.wrapMode = wrap;
            importer.filterMode = FilterMode.Bilinear;
            importer.mipmapEnabled = true;
            importer.anisoLevel = 4;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // The strengths are the shader's own defaults; change them on the material to tune the look.
        static Material Weathered(string name, Texture2D atlas)
        {
            var shader = Shader.Find(ModelShader);
            if (shader == null) throw new System.InvalidOperationException("Shader " + ModelShader + " was not found.");
            var mat = Replace(name, shader);
            mat.SetTexture("_BaseMap", atlas);
            mat.EnableKeyword("_WEATHERED");
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material Lit(string name, Texture2D baseMap, float smoothness)
        {
            var shader = Shader.Find(LitShader);
            var mat = Replace(name, shader);
            mat.SetColor("_BaseColor", Color.white);
            if (baseMap != null) mat.SetTexture("_BaseMap", baseMap);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_EnvironmentReflections", 0f);
            mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material Unlit(string name, Texture2D tex, Color color, BlendMode src, BlendMode dst, bool zWrite, CullMode cull,
            int queue, bool vertexColor)
        {
            var shader = Shader.Find(UnlitShader);
            if (shader == null) throw new System.InvalidOperationException("Shader " + UnlitShader + " was not found.");
            var mat = Replace(name, shader);
            if (tex != null) mat.SetTexture("_MainTex", tex);
            mat.SetColor("_Color", color);
            mat.SetFloat("_UseVertexColor", vertexColor ? 1f : 0f);
            mat.SetFloat("_SrcBlend", (float)src);
            mat.SetFloat("_DstBlend", (float)dst);
            mat.SetFloat("_ZWrite", zWrite ? 1f : 0f);
            mat.SetFloat("_ZTest", (float)CompareFunction.LessEqual);
            mat.SetFloat("_Cull", (float)cull);
            mat.renderQueue = queue;
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // Reuses the material asset when it exists, so its GUID (and every reference to it) survives rebuilds.
        static Material Replace(string name, Shader shader)
        {
            string path = Folder + "/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }
            return mat;
        }

        static VolumeProfile VolumeProfileAsset()
        {
            string path = Folder + "/MatchVolume.asset";
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "MatchVolume";
            AssetDatabase.CreateAsset(profile, path);

            var tone = profile.Add<Tonemapping>(true);
            tone.mode.value = TonemappingMode.ACES;

            // Gentle bloom: only HDR accents (electric glow, tracers, flashes) cross the threshold.
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.value = 1.05f;
            bloom.intensity.value = 0.65f;
            bloom.scatter.value = 0.62f;
            bloom.tint.value = Color.white;

            // A warm grade: lifted exposure for ACES, a touch of contrast and saturation, warm white balance,
            // and cool shadows against warm highlights.
            var color = profile.Add<ColorAdjustments>(true);
            color.postExposure.value = 0.35f;
            color.contrast.value = 10f;
            color.saturation.value = 6f;
            color.colorFilter.value = new Color(1f, 0.975f, 0.94f);
            color.hueShift.overrideState = false;

            var wb = profile.Add<WhiteBalance>(true);
            wb.temperature.value = 9f;
            wb.tint.value = 0f;

            var split = profile.Add<SplitToning>(true);
            split.shadows.value = new Color(0.44f, 0.48f, 0.56f);
            split.highlights.value = new Color(0.57f, 0.52f, 0.45f);
            split.balance.value = 0f;

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.value = 0.24f;
            vignette.smoothness.value = 0.45f;
            vignette.color.value = new Color(0.16f, 0.1f, 0.06f);
            vignette.rounded.overrideState = false;
            vignette.center.overrideState = false;

            foreach (var c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }
    }
}
