using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using AgeOfVillages.Sim;
using AgeOfVillages.View.Cine;
using NUnit.Framework;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Terrain = AgeOfVillages.Sim.Terrain;

namespace AgeOfVillages.View.Tests
{
    // The graphics audit's fixed set of pictures: a core game on each map the setup offers, seen by the play camera at
    // the start, in the middle of the match and late, under a fair sky and under the map's own weather. The same seed,
    // ticks and spots every time (time runs at a fixed step), so a round can be laid beside the one before. It also
    // writes what is alive (meshes, materials, textures, objects) and the garbage a frame makes at each moment.
    //   AOV_AUDIT_SHOTS=<folder> (skipped without it), AOV_AUDIT_MAPS=Badlands,... , AOV_AUDIT_TICKS=6000,15000
    public class AuditShotsTest
    {
        string folder;
        MatchRunner runner;
        RtsCamera rts;
        Camera cam;
        UIDocument hud;
        readonly StringBuilder notes = new StringBuilder();

        static string Env(string name, string fallback)
        {
            string v = System.Environment.GetEnvironmentVariable(name);
            return string.IsNullOrEmpty(v) ? fallback : v;
        }

        static void SetLast(SkirmishSetup setup) { typeof(SkirmishSetup).GetProperty("Last").SetValue(null, setup); }

        [TearDown]
        public void PutBack()
        {
            SetLast(null);
            FogOfWar.Force = false;
            Time.captureDeltaTime = 0f;
            GraphicsQuality.EndPlay();
        }

        [UnityTest, Timeout(3600000)]
        public IEnumerator EveryOfferedMapAsThePlayerSeesIt()
        {
            folder = Env("AOV_AUDIT_SHOTS", null);
            if (folder == null) Assert.Ignore("set AOV_AUDIT_SHOTS to a folder");
            Directory.CreateDirectory(folder);
            LogAssert.ignoreFailingMessages = true;
            var defs = DefsLoader.Load();
            var ticks = Env("AOV_AUDIT_TICKS", "6000,15000").Split(',');
            foreach (var name in Env("AOV_AUDIT_MAPS", string.Join(",", defs.maps.offered)).Split(','))
            {
                yield return Open(name);
                var s = runner.Match.State;
                var own = s.Weather;
                s.Weather = null; // a fair sky until the weather is asked for

                yield return Play(80);
                var hall = TownLookViewTest.HallCentre(runner.Match, 0);
                yield return Screen(name + "-1start-home", hall, 24f);
                FogOfWar.Force = false;
                yield return Look(name + "-1start-middle", new Vector3(s.Map.Width * 0.5f, 0f, s.Map.Height * 0.5f), 24f);
                foreach (var kind in new[] { Resource.Wood, Resource.Gold, Resource.Food })
                    if (ActionShotsTest.Nearest(s.Map, kind, hall, out var site)) yield return Look(name + "-1start-" + kind.ToString().ToLowerInvariant(), site, 20f);
                if (s.Map.LaneTowers.Length > 0) yield return Look(name + "-1start-tower", WorldSpace.TileCenter(s.Map.LaneTowers[0].Origin), 18f);
                yield return Terrains(name, s.Map, hall);
                yield return Count(name + " start");

                for (int i = 0; i < ticks.Length; i++)
                {
                    int tick = int.Parse(ticks[i], CultureInfo.InvariantCulture);
                    string when = name + (i == 0 ? "-2mid" : "-3late");
                    s.Weather = null;
                    FogOfWar.Force = true;
                    yield return Play(tick);
                    if (s.Winner != Winner.None) { Note(when + ": the match ended at tick " + s.Tick); break; }
                    // To the next fight worth a picture.
                    Vector3 at = hall;
                    for (int n = 0; n < 60 && ActionShotsTest.Biggest(s, out at) < 10 && s.Winner == Winner.None; n++) { runner.DebugFastForward(20); yield return null; }
                    if (at == Vector3.zero) at = hall;
                    Note(when + ": tick " + s.Tick + ", units " + s.Units.Count + ", buildings " + s.Buildings.Count);
                    yield return Live(120); // what fell while time ran fast has sunk away
                    ActionShotsTest.Biggest(s, out at);
                    if (at == Vector3.zero) at = hall;
                    yield return Screen(when + "-fight", at, 24f);
                    yield return Look(when + "-close", at, 15f, 1);
                    yield return Screen(when + "-town", hall, 24f);
                    if (own != null)
                    {
                        s.Weather = Later(own, s.Tick + 5);
                        runner.DebugFastForward(WeatherSystem.TicksToChange(s));
                        yield return Live(150);
                        ActionShotsTest.Biggest(s, out at);
                        if (at == Vector3.zero) at = hall;
                        yield return Screen(when + "-weather-fight", at, 24f);
                        yield return Look(when + "-weather-town", hall, 24f, 1);
                    }
                    if (s.Lane.Camps.Length > 0)
                    {
                        FogOfWar.Force = false;
                        int up = 0;
                        for (int c = 0; c < s.Lane.Camps.Length && up < 2; c++)
                            if (s.Lane.Camps[c].Up) yield return Look(when + "-camp" + ++up, WorldSpace.TileCenter(s.Lane.Camps[c].Pos), 15f);
                    }
                    yield return Count(when);
                }
                File.WriteAllText(Path.Combine(folder, "notes.txt"), notes.ToString());
            }
        }

        // A core game on this map, at Medium, bots on both sides.
        IEnumerator Open(string name)
        {
            var defs = DefsLoader.Load();
            var layout = (MapLayout)System.Enum.Parse(typeof(MapLayout), name);
            SetLast(new SkirmishSetup { Layout = layout, Seed = 7, Weather = MapCatalog.Weather(defs, layout), HouseRules = "stream", BigFights = false });
            FogOfWar.Force = true;
            Time.captureDeltaTime = 1f / 30f;
            MatchRunner.StartSeed = 7;
            GraphicsQuality.Apply(GraphicsQuality.Level.Medium); // before the land is made
            yield return MatchScene.Load(layout);
            yield return SimWait.SceneStarted();
            runner = Object.FindAnyObjectByType<MatchRunner>();
            rts = Object.FindAnyObjectByType<RtsCamera>();
            hud = Object.FindAnyObjectByType<HudController>().GetComponent<UIDocument>();
            cam = Camera.main;
            if (CineDirector.Current != null) CineDirector.Current.Skip();
            runner.DebugBotPlaysHuman = true;
        }

        /// <summary>The cliffs round every offered map, and Badlands' town at noon, at dusk and by night.</summary>
        [UnityTest, Timeout(900000)]
        public IEnumerator CliffsAndTheHoursOfTheDay()
        {
            folder = Env("AOV_CLIFF_SHOTS", null);
            if (folder == null) Assert.Ignore("set AOV_CLIFF_SHOTS to a folder");
            Directory.CreateDirectory(folder);
            LogAssert.ignoreFailingMessages = true;
            foreach (var name in DefsLoader.Load().maps.offered)
            {
                yield return Open(name);
                FogOfWar.Force = false;
                var map = runner.Match.State.Map;
                var hall = TownLookViewTest.HallCentre(runner.Match, 0);
                yield return Look(name + "-cliff-west", new Vector3(5f, 0f, hall.z), 20f);
                yield return Look(name + "-cliff-north", new Vector3(map.Width * 0.3f, 0f, map.Height - 5f), 24f);
                if (name != "Badlands") continue;
                TownLookViewTest.FillTown(runner.Match, 0);
                yield return Live(60);
                var light = Object.FindAnyObjectByType<Atmosphere>();
                light.enabled = false; // the hour stands still
                light.Apply(1f, 0f);
                yield return Look("hour-noon", hall, 24f);
                light.Apply(0f, 1f);
                yield return Look("hour-dusk", hall, 24f);
                light.SetSky(MapSky.Night);
                light.Apply(0f, 0f);
                yield return Look("hour-night", hall, 24f);
            }
        }

        // One picture of each kind of special ground the map has, the nearest to the town.
        IEnumerator Terrains(string name, MapDef map, Vector3 hall)
        {
            foreach (var kind in new[] { Terrain.Water, Terrain.Ford, Terrain.Bridge, Terrain.Mesa, Terrain.Dune, Terrain.Ruins, Terrain.Salt, Terrain.Ice, Terrain.Lava })
            {
                float best = float.MaxValue;
                Vector3 at = hall;
                for (int y = 4; y < map.Height - 4; y++)
                    for (int x = 4; x < map.Width - 4; x++)
                    {
                        if (map.At(x, y) != kind) continue;
                        float d = (new Vector3(x, 0f, y) - hall).sqrMagnitude;
                        if (d < best) { best = d; at = new Vector3(x + 0.5f, 0f, y + 0.5f); }
                    }
                if (best < float.MaxValue) yield return Look(name + "-1start-ground-" + kind.ToString().ToLowerInvariant(), at, 18f);
            }
        }

        static WeatherDef Later(WeatherDef def, int startTick)
        {
            if (def == null) return null;
            var copy = JsonUtility.FromJson<WeatherDef>(JsonUtility.ToJson(def));
            copy.startTick = startTick; copy.onTicks = 600; copy.offTicks = 6000;
            return copy;
        }

        IEnumerator Play(int tick)
        {
            var s = runner.Match.State;
            while (s.Tick < tick && s.Winner == Winner.None) { runner.DebugFastForward(Mathf.Min(100, tick - s.Tick)); yield return null; }
        }

        static IEnumerator Live(int frames) { for (int i = 0; i < frames; i++) yield return null; }

        // What is alive, and the bytes a running frame allocates, averaged over 150 frames.
        IEnumerator Count(string when)
        {
            using (var gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame"))
            {
                yield return Live(3);
                long total = 0, worst = 0;
                for (int i = 0; i < 150; i++) { yield return null; total += gc.LastValue; worst = System.Math.Max(worst, gc.LastValue); }
                Note(when + ": meshes " + Resources.FindObjectsOfTypeAll<Mesh>().Length + ", materials " + Resources.FindObjectsOfTypeAll<Material>().Length
                    + ", textures " + Resources.FindObjectsOfTypeAll<Texture>().Length + ", objects " + Resources.FindObjectsOfTypeAll<GameObject>().Length
                    + ", garbage a frame " + total / 150 + " (worst " + worst + ")");
            }
        }

        void Note(string line) { notes.AppendLine(line); Debug.Log("[audit] " + line); }

        IEnumerator Look(string name, Vector3 at, float height, int settle = 12)
        {
            var rt = new RenderTexture(1366, 768, 24);
            rts.LookAt(at, height);
            for (int i = 0; i < settle; i++) { TownLookViewTest.Render(cam, rt); yield return null; }
            TownLookViewTest.Render(cam, rt);
            var before = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            RenderTexture.active = before;
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), tex.EncodeToPNG());
            Object.Destroy(tex);
            rt.Release(); Object.Destroy(rt);
        }

        // The whole screen, world and HUD, at both sizes the owner asks for.
        IEnumerator Screen(string name, Vector3 at, float height)
        {
            rts.LookAt(at, height);
            foreach (var size in new[] { new Vector2Int(1366, 768), new Vector2Int(1920, 1080) })
            {
                var world = new RenderTexture(size.x, size.y, 24);
                var ui = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32);
                var settings = hud.panelSettings;
                settings.targetTexture = ui;
                settings.clearColor = true;
                settings.colorClearValue = new Color(0f, 0f, 0f, 0f);
                cam.targetTexture = world; // the HUD places its plates by the camera's own picture size
                yield return Live(6);
                TownLookViewTest.Render(cam, world);
                File.WriteAllBytes(Path.Combine(folder, name + "-" + size.x + ".png"), HudThemeShotsTest.Compose(cam, ui));
                cam.targetTexture = null;
                settings.targetTexture = null;
                settings.clearColor = false;
                ui.Release(); Object.Destroy(ui);
                world.Release(); Object.Destroy(world);
            }
        }
    }
}
