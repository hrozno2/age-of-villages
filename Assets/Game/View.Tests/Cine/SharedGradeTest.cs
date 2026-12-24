using System.Collections;
using System.Collections.Generic;
using System.IO;
using AgeOfVillages.Sim;
using AgeOfVillages.View.Cine;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;

namespace AgeOfVillages.View.Tests
{
    // Play has the opening scene's colours (owner, 24 Dec). With AOV_GRADE_SHOTS=<folder> the same views are saved as
    // the scene shows them and as play does, at 1366x768: <map>-<view>-scene.png and <map>-<view>-play.png.
    public class SharedGradeTest
    {
        static string Folder { get { return System.Environment.GetEnvironmentVariable("AOV_GRADE_SHOTS"); } }

        [TearDown]
        public void PutThingsBack()
        {
            typeof(SkirmishSetup).GetProperty("Last").SetValue(null, null);
            Time.timeScale = 1f;
        }

        // The colours the camera is graded with now: filter, saturation, contrast, exposure, warmth and tint.
        static float[] Colours(Camera cam)
        {
            var stack = VolumeManager.instance.CreateStack();
            VolumeManager.instance.Update(stack, cam.transform, cam.GetUniversalAdditionalCameraData().volumeLayerMask);
            var c = stack.GetComponent<ColorAdjustments>();
            var w = stack.GetComponent<WhiteBalance>();
            var f = c.colorFilter.value;
            var all = new[] { f.r, f.g, f.b, c.saturation.value, c.contrast.value, c.postExposure.value, w.temperature.value, w.tint.value };
            VolumeManager.instance.DestroyStack(stack);
            return all;
        }

        static void Save(Camera cam, string name)
        {
            if (string.IsNullOrEmpty(Folder)) return;
            var rt = new RenderTexture(1366, 768, 24);
            cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
            RenderTexture.active = rt;
            var t = new Texture2D(1366, 768, TextureFormat.RGB24, false);
            t.ReadPixels(new Rect(0, 0, 1366, 768), 0, 0);
            RenderTexture.active = null;
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(Path.Combine(Folder, name + ".png"), t.EncodeToPNG());
            Object.Destroy(t);
            rt.Release(); Object.Destroy(rt);
        }

        // One frame of the match as play shows it and as a scene would.
        static void SavePair(Camera cam, Transform parent, string name)
        {
            Save(cam, name + "-play");
            var scene = new CineGrade(parent, CineData.File.look);
            scene.Set(1f);
            Save(cam, name + "-scene");
            scene.Set(0f);
            scene.Destroy();
        }

        [UnityTest, Timeout(400000)]
        public IEnumerator PlayHasTheOpeningScenesColours([Values(MapLayout.Badlands, MapLayout.Splitwater, MapLayout.HoarfrostPass, MapLayout.HangmossBayou)] MapLayout layout)
        {
            string weather = layout == MapLayout.HoarfrostPass ? "snowfall" : "rain";
            typeof(SkirmishSetup).GetProperty("Last").SetValue(null, new SkirmishSetup { Layout = layout, Weather = weather });
            yield return MatchScene.Load(layout);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var cam = Camera.main;
            var director = CineDirector.Current;
            var play = Colours(cam);

            // The opening scene, half a tenth of a second a frame: a view of each of its shots.
            director.StepOverride = 0.05f;
            Assert.IsTrue(director.PlayIntro());
            float[] scene = null;
            var views = new List<(string name, Vector3 at, Quaternion rot, float fov)>();
            int seen = -1;
            float shotStart = 0f;
            while (director.Playing && !director.Returning && views.Count < 4)
            {
                yield return null;
                int shot = director.ShotNow;
                if (shot != seen) { seen = shot; shotStart = director.SceneTime; }
                if (shot != views.Count || director.SceneTime - shotStart < 1.2f) continue;
                scene = Colours(cam);
                string name = layout + "-opening" + shot;
                Save(cam, name + "-scene");
                views.Add((name, cam.transform.position, cam.transform.rotation, cam.fieldOfView));
            }
            director.Skip();
            director.StepOverride = 0f;
            runner.Paused = true;
            yield return null;
            Assert.AreEqual(4, views.Count, "every shot of the opening was looked at");
            float fov = cam.fieldOfView;
            foreach (var v in views)
            {
                cam.transform.SetPositionAndRotation(v.at, v.rot);
                cam.fieldOfView = v.fov;
                Save(cam, v.name + "-play");
            }
            cam.fieldOfView = fov;
            for (int i = 0; i < play.Length; i++) Assert.AreEqual(scene[i], play[i], 0.001f, "colour setting " + i + " in play is the scene's");
            Assert.AreEqual(scene, Colours(cam), "and after the scene");
        }

        // Pictures of play itself: a fight, dusk, bad weather, and the fight on Low and Medium.
        [UnityTest, Timeout(400000)]
        public IEnumerator PicturesOfPlay([Values(MapLayout.Badlands, MapLayout.Splitwater, MapLayout.HoarfrostPass, MapLayout.HangmossBayou)] MapLayout layout)
        {
            if (string.IsNullOrEmpty(Folder)) Assert.Ignore("only for pictures");
            string weather = layout == MapLayout.HoarfrostPass ? "snowfall" : "rain";
            typeof(SkirmishSetup).GetProperty("Last").SetValue(null, new SkirmishSetup { Layout = layout, Weather = weather });
            yield return MatchScene.Load(layout);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var rts = Object.FindAnyObjectByType<RtsCamera>();
            var atmosphere = Object.FindAnyObjectByType<Atmosphere>();
            var cam = Camera.main;
            var s = runner.Match.State;
            Assert.IsNotNull(s.Weather, "the match has " + weather);
            var def = s.Weather;
            s.Weather = Timetable(def, int.MaxValue / 2);
            runner.DebugFastForward(1500);
            runner.Paused = true;

            rts.FocusOnHome();
            for (int i = 0; i < 4; i++) yield return null;
            SavePair(cam, runner.transform, layout + "-town");
            rts.LookAt(Meeting(s), 17f);
            for (int i = 0; i < 4; i++) yield return null;
            SavePair(cam, runner.transform, layout + "-fight");
            foreach (var level in new[] { GraphicsQuality.Level.Low, GraphicsQuality.Level.Medium })
            {
                GraphicsQuality.Apply(level);
                yield return null; yield return null;
                SavePair(cam, runner.transform, layout + "-fight" + level);
            }
            GraphicsQuality.EndPlay();
            yield return null;
            atmosphere.enabled = false;
            atmosphere.Apply(1f, 1f);
            SavePair(cam, runner.transform, layout + "-dusk");
            atmosphere.enabled = true;

            s.Weather = Timetable(def, s.Tick + 5);
            runner.DebugFastForward(WeatherSystem.TicksToChange(s));
            runner.Paused = false;
            var view = Object.FindAnyObjectByType<WeatherView>();
            float giveUp = Time.realtimeSinceStartup + 10f;
            while (view.Level < 1f && Time.realtimeSinceStartup < giveUp) yield return null;
            Assert.AreEqual(1f, view.Level, weather + " is on");
            runner.Paused = true;
            rts.LookAt(Meeting(s), 17f);
            for (int i = 0; i < 4; i++) yield return null;
            SavePair(cam, runner.transform, layout + "-" + weather);
        }

        static WeatherDef Timetable(WeatherDef def, int startTick)
        {
            var copy = JsonUtility.FromJson<WeatherDef>(JsonUtility.ToJson(def));
            copy.startTick = startTick; copy.onTicks = 600; copy.offTicks = 6000;
            return copy;
        }

        // Halfway between the two units of different sides that stand closest.
        static Vector3 Meeting(MatchState s)
        {
            float best = float.MaxValue;
            var at = Vector3.zero;
            foreach (var a in s.Units)
                foreach (var b in s.Units)
                {
                    if (a == null || b == null || a.Hp <= 0 || b.Hp <= 0 || a.Owner != 0 || b.Owner != 1) continue;
                    Vector3 p = WorldSpace.FromMilli(a.Pos), q = WorldSpace.FromMilli(b.Pos);
                    float d = (p - q).sqrMagnitude;
                    if (d < best) { best = d; at = (p + q) * 0.5f; }
                }
            return at;
        }
    }
}
