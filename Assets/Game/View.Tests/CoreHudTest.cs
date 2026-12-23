using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // The core game's screen (owner, 23 Dec): the top middle row, the stocks in the corner, the heroes as squares over the
    // minimap with one message list over them, and one bottom bar with everything else. Pictures of the start and of a
    // busy late moment (a building chosen, warnings in the list) from the same camera at 1366x768 and 1920x1080, named
    // core-hud-<moment>-<AOV_SHOT_TAG or "after">-<size>.png in AOV_HOUSERULES_SHOTS (or ~/.cache/age-of-villages/houserules-shots).
    public class CoreHudTest
    {
        static readonly string[] SetupKeys = { SkirmishSetup.HouseRulesKey, SkirmishSetup.WeatherKey, SkirmishSetup.WeatherForKey, SkirmishSetup.RaceKey, SkirmishSetup.RivalRaceKey };
        readonly Dictionary<string, string> kept = new Dictionary<string, string>();

        [SetUp]
        public void ForgetSetupPicks()
        {
            kept.Clear();
            foreach (var key in SetupKeys) { if (PlayerPrefs.HasKey(key)) kept[key] = PlayerPrefs.GetString(key); PlayerPrefs.DeleteKey(key); }
        }

        [TearDown]
        public void PutThingsBack()
        {
            foreach (var key in SetupKeys)
                if (kept.TryGetValue(key, out string was)) PlayerPrefs.SetString(key, was); else PlayerPrefs.DeleteKey(key);
            typeof(SkirmishSetup).GetProperty("Last").SetValue(null, null);
        }

        static string Folder
        {
            get
            {
                var f = System.Environment.GetEnvironmentVariable("AOV_HOUSERULES_SHOTS");
                return !string.IsNullOrEmpty(f) ? f : Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), ".cache/age-of-villages/houserules-shots");
            }
        }

        static string Tag { get { var t = System.Environment.GetEnvironmentVariable("AOV_SHOT_TAG"); return string.IsNullOrEmpty(t) ? "after" : t; } }

        [UnityTest, Timeout(400000)]
        public IEnumerator TheCoreGameScreenHasThreePlacesForItsParts()
        {
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return null; yield return null;
            var menu = Object.FindAnyObjectByType<MainMenu>();
            menu.NewGame();
            yield return null;
            menu.PickMap(MapLayout.Badlands);
            menu.ToggleHouseRule("stream");
            yield return null; yield return null;
            menu.StartMatch();
            MatchRunner runner = null;
            float giveUp = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < giveUp && (runner == null || runner.Match == null)) { yield return null; runner = Object.FindAnyObjectByType<MatchRunner>(); }
            var s = runner.Match.State; var d = runner.Match.Defs; int me = runner.HumanPlayer;
            var hud = Object.FindAnyObjectByType<HudController>();
            var hudDoc = hud.GetComponent<UIDocument>();
            var rig = Object.FindAnyObjectByType<RtsCamera>();
            var hall = WorldSpace.FromMilli(Geo.TileCenter(s.Map.TownHalls[me]));
            yield return SimWait.Ticks(runner, 30);
            rig.LookAt(hall, 26f);
            for (int f = 0; f < 60; f++) yield return null;
            yield return Shot(hudDoc, "core-hud-early-" + Tag, 1366, 768);
            yield return Shot(hudDoc, "core-hud-early-" + Tag, 1920, 1080);

            // Late and busy: a soldier building chosen, warnings coming in.
            runner.DebugBotPlaysHuman = true;
            runner.DebugFastForward(6000);
            runner.DebugBotPlaysHuman = false;
            yield return SimWait.Ticks(runner, 3);
            var post = s.HouseRules.Posts.First(p => s.Buildings.Any(b => b.Id == p.Building && b.Owner == me && b.Complete));
            var home = s.Buildings.First(b => b.Id == post.Building);
            EventFeed.Post(NewsKind.Red, "test:south", "Your south tower is under attack", "Look", () => MatchNews.Look(hall), "icon-i-tower");
            EventFeed.Post(NewsKind.Red, "test:wagon", "Supply wagon lost", null, null, "icon-i-alert");
            EventFeed.Post(NewsKind.Brass, "test:gen", "Tesla Workshop has no power: a Generator within 6 tiles runs it", "Generator", () => { }, "icon-i-alert");
            Object.FindAnyObjectByType<PlacementController>().Select(home.Id);
            rig.LookAt(hall, 26f);
            for (int f = 0; f < 30; f++) yield return null;
            yield return Shot(hudDoc, "core-hud-late-" + Tag, 1366, 768);
            yield return Shot(hudDoc, "core-hud-late-" + Tag, 1920, 1080);
            Object.FindAnyObjectByType<PlacementController>().Select(0);
            for (int f = 0; f < 10; f++) yield return null;
            yield return Shot(hudDoc, "core-hud-build-" + Tag, 1366, 768);
        }

        // The panel over the world at this size.
        static IEnumerator Shot(UIDocument doc, string name, int w, int h)
        {
            var settings = doc.panelSettings;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            settings.targetTexture = rt; settings.clearColor = true; settings.colorClearValue = new Color(0f, 0f, 0f, 0f);
            for (int f = 0; f < 6; f++) yield return null;
            var top = Read(rt, w, h);
            var cam = Camera.main;
            var ground = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var before = cam.targetTexture;
            cam.targetTexture = ground; cam.Render(); cam.targetTexture = before;
            var under = Read(ground, w, h);
            var a = under.GetPixels32(); var b = top.GetPixels32();
            for (int i = 0; i < a.Length; i++)
            {
                float k = 1f - b[i].a / 255f;
                b[i] = new Color32((byte)Mathf.Min(255f, b[i].r + a[i].r * k), (byte)Mathf.Min(255f, b[i].g + a[i].g * k), (byte)Mathf.Min(255f, b[i].b + a[i].b * k), 255);
            }
            top.SetPixels32(b); top.Apply();
            Object.Destroy(under); ground.Release(); Object.Destroy(ground);
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(Path.Combine(Folder, name + "-" + w + "x" + h + ".png"), top.EncodeToPNG());
            Object.Destroy(top);
            settings.targetTexture = null; settings.clearColor = false;
            yield return null;
            rt.Release(); Object.Destroy(rt);
        }

        static Texture2D Read(RenderTexture rt, int w, int h)
        {
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            t.Apply();
            RenderTexture.active = prev;
            return t;
        }
    }
}
