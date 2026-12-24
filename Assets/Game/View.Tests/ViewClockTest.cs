using System.Collections;
using System.Collections.Generic;
using AgeOfVillages.Sim;
using AgeOfVillages.View.Cine;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AgeOfVillages.View.Tests
{
    // The owner: "some animations play when game is paused". Everything that moves in the world reads ViewClock,
    // which stands still while the match is paused or loading: figures, flags, smoke, the water, shots and the
    // minimap's pings hold where they are, and go on from there when the match does.
    public class ViewClockTest
    {
        [UnitySetUp]
        public IEnumerator WaitForStartup()
        {
            yield return null;
        }

        // Every transform of every figure and model: limbs, bodies, spinners, flags.
        static void Collect(List<Transform> into)
        {
            into.Clear();
            foreach (var v in Object.FindObjectsByType<UnitView>()) into.AddRange(v.GetComponentsInChildren<Transform>(true));
            foreach (var p in Object.FindObjectsByType<ModelParts>()) into.AddRange(p.GetComponentsInChildren<Transform>(true));
        }

        static void Snapshot(List<Transform> of, List<Vector3> pos, List<Quaternion> rot)
        {
            pos.Clear(); rot.Clear();
            foreach (var t in of) { pos.Add(t.position); rot.Add(t.rotation); }
        }

        static int Moved(List<Transform> of, List<Vector3> pos, List<Quaternion> rot, out string first)
        {
            int n = 0; first = null;
            for (int i = 0; i < of.Count; i++)
            {
                if (of[i] == null) continue;
                if (of[i].position == pos[i] && of[i].rotation == rot[i]) continue;
                if (first == null) first = of[i].name + " under " + of[i].root.name;
                n++;
            }
            return n;
        }

        static IEnumerator Wait(float seconds, int frames)
        {
            float until = Time.realtimeSinceStartup + seconds;
            for (int f = 0; f < frames || Time.realtimeSinceStartup < until; f++) yield return null;
        }

        [UnityTest]
        public IEnumerator APausedMatchHoldsTheWorldStillAndItGoesOnAfter()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            if (CineDirector.Current != null && CineDirector.Current.Playing) CineDirector.Current.Skip();
            // Some minutes in, so heroes, creeps and haulers are out and walking.
            runner.DebugFastForward(600);
            yield return SimWait.Ticks(runner, 5);
            var effects = Object.FindAnyObjectByType<CombatEffects>();
            Assert.IsNotNull(effects);
            Assert.IsFalse(ViewClock.Frozen, "the clock runs with the match");
            float before = ViewClock.Time;
            yield return null;
            Assert.Greater(ViewClock.Time, before, "and advances every frame");

            // Pause. One frame for the clock to see it, then nothing in the world may change.
            runner.Paused = true;
            yield return null; yield return null;
            Assert.IsTrue(ViewClock.Frozen, "a paused match holds the view clock");
            Assert.AreEqual(0f, ViewClock.Delta);
            var where = runner.transform.position + new Vector3(3f, 0f, 3f);
            effects.Ring(where, 2f, Color.white, 0.3f);
            yield return null; yield return null;
            int heldLive = effects.Live;
            Assert.GreaterOrEqual(heldLive, 1, "the ring is drawn");
            float held = ViewClock.Time;
            var all = new List<Transform>(); var pos = new List<Vector3>(); var rot = new List<Quaternion>();
            Collect(all);
            Assert.Greater(all.Count, 20, "figures and models are on the map");
            Snapshot(all, pos, rot);
            var smoke = Object.FindObjectsByType<ParticleSystem>();
            var smokeTime = new float[smoke.Length];
            for (int i = 0; i < smoke.Length; i++) smokeTime[i] = smoke[i].time;

            yield return Wait(0.8f, 30);

            Assert.AreEqual(held, ViewClock.Time, "the clock stood still for the whole pause");
            Assert.AreEqual(held, Shader.GetGlobalFloat(ViewClock.ShaderName), "and so did the water's and the haze's copy of it");
            int moved = Moved(all, pos, rot, out string first);
            Assert.AreEqual(0, moved, moved + " parts moved while paused, the first: " + first);
            Assert.AreEqual(heldLive, effects.Live, "a shot's effect neither ages nor ends while paused (0.3 s of life, 0.8 s waited)");
            for (int i = 0; i < smoke.Length; i++)
            {
                if (smoke[i] == null) continue;
                Assert.AreEqual(0f, smoke[i].main.simulationSpeed, smoke[i].name + " (smoke or dust) is held");
                Assert.AreEqual(smokeTime[i], smoke[i].time, smoke[i].name + " did not run on");
            }

            // Unpause: the same things move again.
            runner.Paused = false;
            float giveUp = Time.realtimeSinceStartup + 5f;
            bool movedAgain = false;
            while (Time.realtimeSinceStartup < giveUp && !movedAgain)
            {
                yield return null;
                movedAgain = Moved(all, pos, rot, out _) > 0;
            }
            Assert.IsFalse(ViewClock.Frozen);
            Assert.Greater(ViewClock.Time, held, "the clock goes on from where it stood");
            Assert.IsTrue(movedAgain, "figures and models move again");
            foreach (var ps in smoke)
                if (ps != null) Assert.AreEqual(1f, ps.main.simulationSpeed, ps.name + " runs again");
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void NothingInTheWorldRunsOnUnitysOwnClock()
        {
            // The trees went on swaying in the pause: their shader read _Time. The menu's sky may, no match holds it.
            var free = new[] { "ViewClock.cs", "MenuShot.cs", "MenuSky.shader" };
            var wrong = new List<string>();
            foreach (var path in System.IO.Directory.GetFiles(Application.dataPath + "/Game/View", "*.*", System.IO.SearchOption.AllDirectories))
            {
                bool shader = path.EndsWith(".shader") || path.EndsWith(".hlsl");
                if (!shader && !path.EndsWith(".cs")) continue;
                string name = System.IO.Path.GetFileName(path);
                if (System.Array.IndexOf(free, name) >= 0) continue;
                string code = System.Text.RegularExpressions.Regex.Replace(System.IO.File.ReadAllText(path), "//.*", "");
                if (System.Text.RegularExpressions.Regex.IsMatch(code, shader ? @"\b_Time\b" : @"\bTime\.time\b")) wrong.Add(name);
            }
            CollectionAssert.IsEmpty(wrong, "these read Unity's clock and move while the match is paused; use ViewClock (_ViewTime in a shader)");
        }

        [UnityTest]
        public IEnumerator FlagsHoldTheirPoseWhilePaused()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            if (CineDirector.Current != null && CineDirector.Current.Playing) CineDirector.Current.Skip();
            Transform flag = null;
            foreach (var p in Object.FindObjectsByType<ModelParts>())
                if (p.isActiveAndEnabled && p.Flags != null && p.Flags.Length > 0) { flag = p.Flags[0]; break; }
            if (flag == null) Assert.Ignore("no model with a flag on this map");
            runner.Paused = true;
            yield return null; yield return null;
            var pose = flag.localRotation;
            yield return Wait(0.3f, 10);
            Assert.AreEqual(pose, flag.localRotation, "a paused flag does not wave");
            runner.Paused = false;
            yield return Wait(0.3f, 10);
            Assert.AreNotEqual(pose, flag.localRotation, "it waves again after");
        }

        [UnityTest]
        public IEnumerator TheClockRunsFreeOnceThePausedMatchLetsGo()
        {
            yield return MatchScene.Load();
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            runner.Paused = true;
            yield return null; yield return null;
            Assert.IsTrue(ViewClock.Frozen);
            // The runner lets go of the clock when it is disabled or destroyed (leaving for the menu from the pause menu).
            runner.enabled = false;
            yield return null; yield return null;
            Assert.IsFalse(ViewClock.Frozen, "with no match to hold it (the menu), the clock runs");
            float t = ViewClock.Time;
            yield return null;
            Assert.Greater(ViewClock.Time, t);
            runner.enabled = true;
            yield return null; yield return null;
            Assert.IsTrue(ViewClock.Frozen, "and the match's pause holds it again");
            runner.Paused = false;
        }
    }
}
