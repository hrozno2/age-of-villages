using System.Collections;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AgeOfVillages.View.Tests
{
    // Playtest: "sometimes heroes walk backwards". A figure driven by hand, the way UnitViews drives it (a Step per
    // tick, an Aim while it holds a target, an Attacked per shot, Render per frame): walking, it faces its walk
    // whatever it fights; standing, it faces its target; a shove from its neighbours does not turn it.
    public class FacingViewTest
    {
        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        static UnitView Figure(Vector3 at)
        {
            var go = PlaceholderModels.Unit("marshal", 0);
            go.name = "Facing test figure";
            var view = go.AddComponent<UnitView>();
            view.Init(900001, 0, -1, go.GetComponent<ModelParts>(), at, 0);
            view.Setup("marshal", false);
            return view;
        }

        // One tick: the new position, where its target is (if it holds one), then four frames of 25 ms.
        static void Tick(UnitView view, Vector3 at, Vector3? target)
        {
            view.Step(at);
            if (target.HasValue) view.Aim(target.Value);
            for (int f = 1; f <= 4; f++) view.Render(f / 4f, 0.025f);
        }

        static float Heading(Vector3 from, Vector3 to) { return Mathf.Atan2(to.x - from.x, to.z - from.z) * Mathf.Rad2Deg; }

        static void AssertFaces(UnitView view, float heading, string why)
        {
            Assert.Less(Mathf.Abs(Mathf.DeltaAngle(view.Yaw, heading)), 8f, why + " (yaw " + view.Yaw + ", wanted " + heading + ")");
            Assert.Less(Mathf.Abs(Mathf.DeltaAngle(view.transform.eulerAngles.y, heading)), 8f, why + ": the transform is turned too");
        }

        [UnityTest]
        public IEnumerator AWalkingFigureFacesItsWalkAndAStandingOneItsTarget()
        {
            yield return MatchScene.Load(); yield return SimWait.SceneStarted();
            var at = new Vector3(30f, 0f, 30f);
            var view = Figure(at);
            try
            {
                // It shoots at something to the north, then walks east past it, still in the fight (the fight lasts
                // 1.6 s past a shot; no game time passes inside this loop). The old rule kept it facing north.
                var target = at + new Vector3(0.5f, 0f, 4f);
                view.Attacked(target);
                for (int t = 0; t < 12; t++) { at += Vector3.right * 0.22f; Tick(view, at, null); }
                AssertFaces(view, 90f, "walking east in a fight it faces east");

                // Closing on a target it holds, off to one side of its walk: still its walk.
                for (int t = 0; t < 12; t++) { at += Vector3.back * 0.22f; Tick(view, at, at + new Vector3(3f, 0f, -0.5f)); }
                AssertFaces(view, 180f, "walking south with a target to the east it faces south");

                // It stops and fights: now it turns to the target.
                target = at + new Vector3(3f, 0f, 1f);
                view.Attacked(target);
                for (int t = 0; t < 12; t++) Tick(view, at, target);
                AssertFaces(view, Heading(at, target), "standing to fight it faces its target");

                // Its own creeps shove it back a little each tick (the sim's separation, 40 milli-tiles): it keeps aiming.
                for (int t = 0; t < 6; t++) { at += Vector3.left * 0.04f; Tick(view, at, target); }
                AssertFaces(view, Heading(at, target), "a shove does not turn it from its target");

                // And it walks away west: it turns round to its walk at once, not backing off face to the enemy.
                for (int t = 0; t < 12; t++) { at += Vector3.left * 0.22f; Tick(view, at, null); }
                AssertFaces(view, -90f, "walking away it faces away");
            }
            finally { Object.Destroy(view.gameObject); }
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator BeforeItsFirstShotAFigureWithATargetDoesNotTurnToTheMapsCorner()
        {
            yield return MatchScene.Load(); yield return SimWait.SceneStarted();
            var at = new Vector3(30f, 0f, 30f);
            var view = Figure(at);
            try
            {
                // A target held and the blow near (the wind-up counts as a fight) but no shot yet and no Aim: the old
                // rule turned it toward the world's origin. It keeps the heading of its walk north.
                for (int t = 0; t < 12; t++) { at += Vector3.forward * 0.22f; view.WindUp(0.1f); Tick(view, at, null); }
                AssertFaces(view, 0f, "walking north");
                for (int t = 0; t < 12; t++) { view.WindUp(0.1f); Tick(view, at, null); }
                AssertFaces(view, 0f, "standing with nothing to aim at it keeps its heading");
            }
            finally { Object.Destroy(view.gameObject); }
            LogAssert.NoUnexpectedReceived();
        }

        // The real thing: in a Badlands match no hero figure that covered a stride in the last tick is turned more
        // than a quarter turn from that stride (the turn is smoothed, so a hero that has just reversed gets a moment).
        [UnityTest]
        public IEnumerator InAMatchNoHeroWalksBackwards()
        {
            yield return MatchScene.Load(MapLayout.Badlands); yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var views = Object.FindAnyObjectByType<UnitViews>();
            runner.DebugFastForward(600); // out of the towns and into the lanes
            yield return null;
            int checkedStrides = 0;
            var backwards = new int[runner.Match.State.Heroes.Length];
            float until = Time.realtimeSinceStartup + 15f;
            int lastTick = -1;
            while (Time.realtimeSinceStartup < until && runner.Match.State.Winner == Winner.None)
            {
                yield return null;
                var s = runner.Match.State;
                if (s.Tick == lastTick) continue;
                lastTick = s.Tick;
                for (int i = 0; i < s.Heroes.Length; i++)
                {
                    var u = HeroSystem.HeroUnit(s, s.Heroes[i]);
                    if (u == null || !views.TryGet(u.Id, out var v) || v == null) { backwards[i] = 0; continue; }
                    var step = v.Current - v.Previous;
                    step.y = 0f;
                    if (step.magnitude < 0.1f || step.magnitude > 2f) { backwards[i] = 0; continue; }
                    checkedStrides++;
                    float off = Mathf.Abs(Mathf.DeltaAngle(v.Yaw, Mathf.Atan2(step.x, step.z) * Mathf.Rad2Deg));
                    backwards[i] = off > 90f ? backwards[i] + 1 : 0;
                    Assert.Less(backwards[i], 5, "hero " + i + " has walked five ticks facing more than a quarter turn off its walk (tick " + s.Tick + ")");
                }
            }
            Assert.Greater(checkedStrides, 100, "the heroes walked");
            LogAssert.NoUnexpectedReceived();
        }
    }
}
