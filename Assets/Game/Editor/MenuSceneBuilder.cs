using System.Collections.Generic;
using AgeOfVillages.View;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace AgeOfVillages.EditorTools
{
    /// <summary>
    /// Generates Assets/Scenes/MainMenu.unity (the first scene in the build): a camera, a sun, the match's
    /// post-processing, the shared art (<see cref="ViewArt"/>), the hero shot and the menu document. It reuses the
    /// materials the Match scene builder made. Batch:
    /// unity run . -- -executeMethod AgeOfVillages.EditorTools.MenuSceneBuilder.Build
    /// </summary>
    [InitializeOnLoad]
    public static class MenuSceneBuilder
    {
        // ProjectSettings are not committed, so every editor load makes sure the menu is the first build scene.
        static MenuSceneBuilder() => EditorApplication.delayCall += () =>
        {
            var scenes = EditorBuildSettings.scenes;
            if (scenes.Length == 0 || scenes[0].path != ScenePath) PutFirstInBuild();
        };

        public const string ScenePath = "Assets/Scenes/MainMenu.unity";
        const string Generated = "Assets/Game/View/Art/Generated/";

        [MenuItem("Age of Villages/Rebuild Main Menu Scene")]
        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var sunGo = new GameObject("Sun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = Palette.Sun;
            sun.intensity = 1.6f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;
            sunGo.transform.rotation = Quaternion.Euler(12f, 200f, 0f);
            RenderSettings.skybox = null;
            RenderSettings.sun = sun;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Palette.Sky;
            cam.fieldOfView = 34f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 400f;
            cam.allowHDR = true;
            var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            camData.antialiasingQuality = AntialiasingQuality.High;
            camGo.AddComponent<AudioListener>();

            var volumeGo = new GameObject("Post-processing");
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 1f;
            volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(Generated + "MatchVolume.asset");

            var menu = new GameObject("Menu");
            var art = menu.AddComponent<ViewArt>();
            art.Models = Mat("Models"); art.Ground = Mat("Ground"); art.Hills = Mat("Hills"); art.Glow = Mat("Glow");
            art.Overlay = Mat("Overlay"); art.OverlayGlow = Mat("OverlayGlow"); art.Soft = Mat("Soft"); art.SoftGlow = Mat("SoftGlow");
            menu.AddComponent<MenuShot>();

            var ui = new GameObject("Menu UI");
            var doc = ui.AddComponent<UIDocument>();
            var docData = new SerializedObject(doc);
            docData.FindProperty("m_PanelSettings").objectReferenceValue = AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/Game/View/UI/HudPanelSettings.asset");
            docData.FindProperty("sourceAsset").objectReferenceValue = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/Game/View/Menu/Menu.uxml");
            docData.ApplyModifiedPropertiesWithoutUndo();
            ui.AddComponent<MainMenu>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            PutFirstInBuild();
            AssetDatabase.SaveAssets();
            Debug.Log("Main menu scene rebuilt at " + ScenePath);
        }

        static Material Mat(string name)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(Generated + name + ".mat");
            if (m == null) throw new System.InvalidOperationException(name + ".mat is missing: run Age of Villages > Rebuild Match Scene first.");
            return m;
        }

        /// <summary>The main menu first, then every other scene in its old order.</summary>
        public static void PutFirstInBuild()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null) return;
            var scenes = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(ScenePath, true) };
            foreach (var s in EditorBuildSettings.scenes)
                if (s.path != ScenePath) scenes.Add(s);
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
