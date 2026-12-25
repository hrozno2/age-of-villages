using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AgeOfVillages.View.Tests
{
    // The wild animals and the tamed ones (PlaceholderModels.FourLegs.cs, UnitView.Beast.cs): one skin each, feet on the
    // ground on their way, down flat when they are dead.
    public class WildAnimalsTest
    {
        [TearDown]
        public void Reset() { FigureStyle.LevelOverride = null; }

        [UnityTest]
        public IEnumerator TheyKeepTheirFeetOnTheGroundAndLieFlatWhenDead()
        {
            yield return MatchScene.Load();
            yield return SimWait.SceneStarted();
            Object.FindAnyObjectByType<MatchRunner>().Paused = true;
            ViewClock.Follow(null);
            foreach (var level in new[] { GraphicsQuality.Level.Medium, GraphicsQuality.Level.High })
                foreach (var id in new[] { "coyote", "grizzly", "lanterneye", "mudjaw", "hollowback" })
                {
                    string who = id + " on " + level + ": ";
                    FigureStyle.LevelOverride = level;
                    var go = PlaceholderModels.Unit(id, 0);
                    var v = go.AddComponent<UnitView>();
                    v.Init(98500, 0, -1, go.GetComponent<ModelParts>(), Vector3.zero, 0);
                    v.Setup(id, true);
                    v.Render(1f, 0.02f);
                    yield return null;
                    var skin = go.GetComponentInChildren<SkinnedMeshRenderer>();
                    Assert.AreEqual(2, System.Array.FindAll(go.GetComponentsInChildren<Renderer>(), r => r.enabled).Length, who + "one skin and the mark under it");
                    var stands = Span(skin);
                    Assert.That(stands.x, Is.InRange(-0.02f, 0.02f), who + "stands on the ground");
                    // Two strides, a tenth of a stride at a time.
                    for (int i = 1; i <= 20; i++)
                    {
                        v.Step(new Vector3(0f, 0f, i * 0.1f));
                        v.Render(1f, 0.05f);
                        Assert.That(Span(skin).x, Is.InRange(-0.07f, 0.05f), who + "a foot is on the ground, step " + i);
                    }
                    v.Die();
                    float until = ViewClock.Time + 1.2f, giveUp = Time.realtimeSinceStartup + 10f;
                    while (ViewClock.Time < until && Time.realtimeSinceStartup < giveUp) { v.Render(1f, 0.02f); yield return null; }
                    var lies = Span(skin);
                    Assert.Less(lies.y, stands.y * 0.86f, who + "lies lower than it stood");
                    Assert.That(lies.x, Is.InRange(-0.12f, 0.08f), who + "lies on the ground");
                    Object.Destroy(go);
                    yield return null;
                }
            LogAssert.NoUnexpectedReceived();
        }

        // The lowest and the highest point of the skin as it is posed now, over the ground it stands on.
        static Vector2 Span(SkinnedMeshRenderer skin)
        {
            var mesh = new Mesh();
            skin.BakeMesh(mesh, true);
            float low = float.MaxValue, high = float.MinValue, ground = skin.GetComponentInParent<UnitView>().transform.position.y;
            foreach (var p in mesh.vertices) { float y = skin.transform.TransformPoint(p).y - ground; low = Mathf.Min(low, y); high = Mathf.Max(high, y); }
            Object.Destroy(mesh);
            return new Vector2(low, high);
        }
    }
}
