using System.Collections;
using System.Text;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AgeOfVillages.View.Tests
{
    /// <summary>
    /// The background stays calm (owner, 24 Dec: "theres sometimes too many eagles flying by"). A real core match on Badlands
    /// is watched for a minute of game time at each of three camera heights: a quarter of it each over the own town, a
    /// trail, the middle of the map and the place where a buzzard flies. What is inside the picture is counted, at High,
    /// which draws the most. With AOV_TOWN_SHOTS=folder it leaves a picture of every place.
    /// </summary>
    public class CalmBackgroundTest
    {
        const int Frames = 150; // of a tenth of a second each, at each place
        static readonly string[] Kinds = { "Buzzard", "Tumbleweed", "Lizard", "Dust devil", "Hawk" };
        // At the height the game is played at: the most at once, the most on average, and the least share of the time with
        // none at all. The hawks belong to the players' own Hawk Houses: they are counted, not limited.
        static readonly float[] Most = { 2, 2, 3, 1, 99 }, Average = { 0.6f, 1f, 3f, 0.5f, 99f }, Free = { 0.5f, 0.2f, 0f, 0.5f, 0f };

        [SetUp] public void AsInTheApp() { MatchWiring.OldGame = false; }

        [TearDown]
        public void PutBack()
        {
            MatchWiring.OldGame = true;
            Time.captureDeltaTime = 0f;
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator SomethingSmallNowAndThenNeverACrowd()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            runner.DebugBotPlaysHuman = true;
            var rts = Object.FindAnyObjectByType<RtsCamera>();
            var cam = Camera.main;
            var rt = new RenderTexture(1366, 768, 24);
            cam.aspect = 1366f / 768f;
            var map = runner.Match.State.Map;
            var trail = map.Lanes[0].Waypoints;
            var places = new[] { rts.Focus, WorldSpace.TileCenter(trail[trail.Length / 2]), new Vector3(map.Width * 0.5f, 0f, map.Height * 0.5f), Vector3.zero };
            var life = Object.FindAnyObjectByType<DesertLife>();
            var report = new StringBuilder();
            var wrong = new StringBuilder();
            Time.captureDeltaTime = 0.1f;
            foreach (float height in new[] { 12f, 24f, 45f })
            {
                int[] sum = new int[Kinds.Length], most = new int[Kinds.Length], none = new int[Kinds.Length];
                float near = float.MaxValue;
                for (int p = 0; p < places.Length; p++)
                {
                    rts.LookAt(p < 3 ? places[p] : GameObject.Find("Buzzard").transform.position, height);
                    for (int f = 0; f < Frames; f++)
                    {
                        yield return null;
                        var seen = new int[Kinds.Length];
                        foreach (Transform t in life.transform)
                            for (int k = 0; k < Kinds.Length; k++)
                            {
                                if (!t.name.StartsWith(Kinds[k]) || !t.gameObject.activeInHierarchy || !InPicture(cam, t.position)) continue;
                                if (t.TryGetComponent<ParticleSystem>(out var dust) && dust.particleCount == 0) continue;
                                seen[k]++;
                                if (k == 0) near = Mathf.Min(near, Vector3.Distance(t.position, cam.transform.position) / height);
                            }
                        for (int i = 0; i < life.LiveLizards; i++) if (InPicture(cam, life.LizardAt(i))) seen[2]++;
                        for (int k = 0; k < Kinds.Length; k++)
                        {
                            sum[k] += seen[k];
                            most[k] = Mathf.Max(most[k], seen[k]);
                            if (seen[k] == 0) none[k]++;
                        }
                    }
                    TownLookViewTest.Save(cam, rt, "calm-" + height + "-" + p);
                }
                float all = Frames * places.Length;
                for (int k = 0; k < Kinds.Length; k++)
                {
                    string line = $"height {height}, {Kinds[k]}: {sum[k] / all:0.00} on average, {most[k]} at most, none {none[k] / all:P0} of the time\n";
                    report.Append(line);
                    if (height == 24f && (most[k] > Most[k] || sum[k] / all > Average[k] || none[k] / all < Free[k])) wrong.Append(line);
                }
                report.Append($"height {height}, the nearest buzzard: {near:0.00} of the camera's height from the lens\n");
                if (near < 0.5f) wrong.Append($"height {height}: a buzzard passed at {near:0.00} of the camera's height from the lens\n");
            }
            Debug.Log("[calm]\n" + report);
            rt.Release();
            Object.Destroy(rt);
            Assert.IsEmpty(wrong.ToString(), "too much:\n" + wrong + "\nall of it:\n" + report);
        }

        [UnityTest, Timeout(200000)]
        public IEnumerator NoDesertLifeInTheSnow()
        {
            yield return MatchScene.Load(MapLayout.HoarfrostPass);
            yield return SimWait.SceneStarted();
            var life = Object.FindAnyObjectByType<DesertLife>();
            Time.captureDeltaTime = 0.25f;
            for (int f = 0; f < 480; f++) // two minutes
            {
                yield return null;
                Assert.AreEqual(0, life.LiveLizards, "a lizard in the snow");
                foreach (Transform t in life.transform)
                    if (t.name.StartsWith("Tumbleweed")) Assert.IsFalse(t.gameObject.activeInHierarchy, "a tumbleweed in the snow");
                    else if (t.name.StartsWith("Dust devil")) Assert.AreEqual(0, t.GetComponent<ParticleSystem>().particleCount, "a dust devil in the snow");
            }
        }

        static bool InPicture(Camera cam, Vector3 at)
        {
            var v = cam.WorldToViewportPoint(at);
            return v.z > 0f && v.x >= 0f && v.x <= 1f && v.y >= 0f && v.y <= 1f;
        }
    }
}
