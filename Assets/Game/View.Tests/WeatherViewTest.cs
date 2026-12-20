using System.Collections;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AgeOfVillages.View.Tests
{
    // Weather round: the weather is drawn. A skirmish with Heavy Rain: nothing shows before the spell, rain and a
    // cool tint fade in when it starts and out when it ends, all in one renderer; a lightning strike draws a bolt.
    public class WeatherViewTest
    {
        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        static void SetLast(SkirmishSetup setup)
        {
            typeof(SkirmishSetup).GetProperty("Last").SetValue(null, setup);
        }

        [TearDown]
        public void ForgetSetup() { SetLast(null); }

        static IEnumerator Until(System.Func<bool> done, float seconds)
        {
            float giveUp = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        static bool Neutral(Color c)
        {
            return Mathf.Abs(c.r - 1f) < 0.01f && Mathf.Abs(c.g - 1f) < 0.01f && Mathf.Abs(c.b - 1f) < 0.01f;
        }

        [UnityTest]
        public IEnumerator RainFadesInAndOutInOneRenderer()
        {
            // The skirmish's route: the setup the menu leaves behind is what the runner starts the match from.
            SetLast(new SkirmishSetup { Layout = MapLayout.OneLane, Weather = "rain" });
            yield return MatchScene.Load();
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var s = runner.Match.State;
            Assert.IsNotNull(s.Weather, "the match has weather");
            Assert.AreEqual("rain", s.Weather.id);

            var view = Object.FindAnyObjectByType<WeatherView>();
            Assert.IsNotNull(view, "the scene draws weather");
            Assert.AreEqual(1, Object.FindObjectsByType<WeatherView>(FindObjectsSortMode.None).Length, "one weather view");
            var atmosphere = Object.FindAnyObjectByType<Atmosphere>();
            Assert.IsNotNull(atmosphere);

            // Before the first spell: nothing drawn, the day untouched.
            Assert.IsFalse(view.Active);
            Assert.AreEqual(0f, view.Level);
            Assert.AreEqual(0, view.ParticleCount);
            Assert.IsTrue(Neutral(view.Tint), "no tint before the rain");
            Assert.AreEqual(0f, atmosphere.WeatherWeight);
            float fogEnd = RenderSettings.fogEndDistance;

            // The same weather on a short timetable (the real one starts eight minutes in), set while it is off, so
            // the test does not depend on the match lasting that long.
            var real = s.Weather;
            s.Weather = new WeatherDef
            {
                id = real.id, name = real.name, blurb = real.blurb,
                startTick = s.Tick + 20, onTicks = 300, offTicks = 3000,
                fighterHpPercent = real.fighterHpPercent, heroXpPercent = real.heroXpPercent, buildingHpPercent = real.buildingHpPercent,
            };
            Assert.IsFalse(WeatherSystem.Active(s));
            runner.DebugFastForward(WeatherSystem.TicksToChange(s));
            Assert.IsTrue(WeatherSystem.Active(s), "the rain has started");

            yield return Until(() => view.Level >= 1f, 10f);
            Assert.IsTrue(view.Active, "the view knows the weather is on");
            Assert.AreEqual("rain", view.WeatherId);
            Assert.AreEqual(1f, view.Level, "faded all the way in");
            Assert.Greater(view.ParticleCount, 0, "rain is falling");
            Assert.LessOrEqual(view.QuadCount, WeatherView.MaxQuads);
            Assert.IsFalse(Neutral(view.Tint), "the rain tints the picture");
            Assert.Less(view.Tint.r, view.Tint.b, "a cool tint");
            Assert.AreEqual(1f, atmosphere.WeatherWeight, 0.001f, "the tint goes through the light of the day");
            Assert.Less(RenderSettings.fogEndDistance, fogEnd, "the haze closes in");

            // One renderer for all of it.
            Assert.IsNotNull(view.Root);
            Assert.AreEqual(1, view.Root.GetComponentsInChildren<Renderer>(true).Length, "one renderer");
            int named = 0;
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (r.name.StartsWith("Weather")) named++;
            Assert.AreEqual(1, named, "and no other weather renderer in the scene");
            Assert.IsTrue(view.Root.GetComponent<Renderer>().enabled);

            // Paused: the rain stands still.
            runner.Paused = true;
            yield return null;
            var mesh = view.Root.GetComponent<MeshFilter>().sharedMesh;
            var before = mesh.vertices[0];
            yield return null;
            yield return null;
            Assert.AreEqual(before, mesh.vertices[0], "frozen while paused");
            runner.Paused = false;

            // A lightning strike: a bolt in the same mesh, and at most one brightening for two strikes.
            int quads = view.QuadCount;
            var cam = Object.FindAnyObjectByType<RtsCamera>();
            view.Strike(cam != null ? cam.Focus : new Vector3(20f, 0f, 20f));
            view.Strike(cam != null ? cam.Focus + Vector3.right * 3f : new Vector3(23f, 0f, 20f));
            yield return null;
            Assert.Greater(view.QuadCount, quads, "the bolts are drawn");
            Assert.LessOrEqual(view.QuadCount, WeatherView.MaxQuads);
            Assert.Greater(view.Flash, 0f, "the sky brightens");
            Assert.LessOrEqual(view.Flash, 0.6f, "but not by much");
            yield return Until(() => view.Flash <= 0f, 3f);
            Assert.AreEqual(0f, view.Flash, "and only briefly");

            // The spell ends: everything fades out and the renderer is switched off.
            Assert.IsTrue(WeatherSystem.Active(s), "still raining");
            runner.DebugFastForward(WeatherSystem.TicksToChange(s));
            Assert.IsFalse(WeatherSystem.Active(s), "the rain has stopped");
            yield return Until(() => view.Level <= 0f, 10f);
            yield return null;
            Assert.IsFalse(view.Active);
            Assert.AreEqual(0f, view.Level, "faded all the way out");
            Assert.AreEqual(0, view.ParticleCount);
            Assert.IsTrue(Neutral(view.Tint));
            // The two strikes' scorch marks fade a few seconds later; then nothing is left to draw.
            yield return Until(() => view.ScorchCount == 0 && !view.Root.GetComponent<Renderer>().enabled, 20f);
            Assert.AreEqual(0, view.ScorchCount, "the scorch marks have faded");
            Assert.IsFalse(view.Root.GetComponent<Renderer>().enabled, "nothing drawn after the rain");
            Assert.AreEqual(0f, atmosphere.WeatherWeight);
            Assert.AreEqual(fogEnd, RenderSettings.fogEndDistance, 0.01f, "the haze is back where it was");
        }
    }
}
