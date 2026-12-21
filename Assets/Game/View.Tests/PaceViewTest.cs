using System.Collections;
using System.Collections.Generic;
using System.IO;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using WheelEvent = AgeOfVillages.Sim.WheelEvent;

namespace AgeOfVillages.View.Tests
{
    // Pace: the row under the resource strip through a match's three acts, the siege engine, the posse and the four
    // landmarks, on screen at 1366 x 768 and 1920 x 1080. With AOV_TEXT_SHOTS=<folder> each is written there as a PNG.
    [Ignore("Pace is off in defs.json until the seats are fair with it: turn both on together. The test needs the shipped defs to have it on")]
    public class PaceViewTest
    {
        static readonly Vector2Int[] Sizes = { new Vector2Int(1366, 768), new Vector2Int(1920, 1080) };

        PanelSettings settings;
        MatchRunner runner;
        HudController hud;
        RtsCamera rts;
        readonly List<string> problems = new List<string>();

        [UnitySetUp]
        public IEnumerator WaitForStartup()
        {
            yield return null;
        }

        [TearDown]
        public void PutThingsBack()
        {
            if (settings != null) { settings.targetTexture = null; settings.clearColor = false; }
            settings = null; problems.Clear();
            typeof(SkirmishSetup).GetProperty("Last").SetValue(null, null);
            MatchRunner.StartLayout = null; MatchRunner.StartSeed = null; MatchRunner.PinComps = null;
        }

        IEnumerator Start(MapLayout layout, string weather = null)
        {
            MatchLaunch.StartSkirmish(new SkirmishSetup { Layout = layout, Seed = 3, Weather = weather });
            yield return null;
            yield return SimWait.SceneStarted();
            runner = Object.FindAnyObjectByType<MatchRunner>();
            hud = Object.FindAnyObjectByType<HudController>();
            rts = Object.FindAnyObjectByType<RtsCamera>();
            // The plain Badlands map has no Features (only its family's maps have): there Map.Layout is the whole answer.
            var map = runner.Match.State.Map;
            Assert.AreEqual(layout, map.Features != null ? map.Features.Shape : map.Layout);
            Assert.IsTrue(PaceSystem.On(runner.Match.State), "pace is on in the shipped defs");
            yield return SimWait.Ticks(runner, 3);
        }

        // A finished building of the player's, put up by the rules' own construction.
        IEnumerator Build(string id, TilePos near, int from)
        {
            var m = runner.Match; var s = m.State; int me = runner.HumanPlayer;
            int def = DefIndex.Building(m.Defs, id);
            s.Players[me].Gold = s.Players[me].Wood = 900000;
            TilePos at = default; bool found = false;
            var why = PlacementResult.Ok;
            for (int ring = from; ring <= 12 && !found; ring++)
                for (int dy = -ring; dy <= ring && !found; dy++)
                    for (int dx = -ring; dx <= ring && !found; dx++)
                    {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) != ring) continue;
                        var p = new TilePos(near.X + dx, near.Y + dy);
                        why = Placement.Validate(s, m.Defs, me, def, p);
                        if (why == PlacementResult.Ok) { at = p; found = true; }
                    }
            Assert.IsTrue(found, "a site for " + id + ": " + why);
            runner.Enqueue(new PlaceBuilding { Player = me, Def = def, Origin = at });
            yield return SimWait.Ticks(runner, 3);
            Building b = null;
            foreach (var x in s.Buildings) if (x.Def == def && x.Owner == me) b = x;
            Assert.IsNotNull(b, id + " was placed");
            for (int i = 0; i < 40 && !b.Complete; i++) runner.DebugFastForward(50);
            Assert.IsTrue(b.Complete, id + " was built");
            yield return SimWait.Ticks(runner, 2);
            built = at;
        }
        TilePos built;

        void Check(VisualElement root, string at)
        {
            var row = root.Q(PaceHud.RowName);
            if (row == null || !HudOverlapTest.Shown(row)) { problems.Add("the row is not shown" + at); return; }
            var screen = root.panel.visualTree.layout;
            var r = row.worldBound;
            if (r.xMin < -0.5f || r.yMin < -0.5f || r.xMax > screen.width + 0.5f || r.yMax > screen.height + 0.5f) problems.Add("the row " + r + " leaves the screen" + at);
            foreach (var name in new[] { "resource-dock", "stats-toggle", "team-column", "army-column", "score-header", PeoplesHud.RowName, FrontierHud.RowName, "weather-readout", "poster" })
            {
                var other = root.Q(name);
                if (other == null || !HudOverlapTest.Shown(other)) continue;
                var o = other.worldBound;
                if (new Rect(r.x + 1, r.y + 1, r.width - 2, r.height - 2).Overlaps(new Rect(o.x + 1, o.y + 1, o.width - 2, o.height - 2))) problems.Add("the row " + r + " overlaps " + name + " " + o + at);
            }
            foreach (var l in row.Query<Label>().ToList())
            {
                if (!HudOverlapTest.Shown(l) || string.IsNullOrEmpty(l.text)) continue;
                if (l.resolvedStyle.fontSize < 12.9f) problems.Add("\"" + l.text + "\" is smaller than 13 px" + at);
                float need = l.MeasureTextSize(l.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;
                if (l.worldBound.width < need - 1.5f) problems.Add("\"" + l.text + "\" is cut (" + l.worldBound.width + " of " + need + ")" + at);
            }
        }

        IEnumerator Shot(Vector3 at, float height, string name, bool big = true, bool check = true, bool worldOnly = false)
        {
            rts.LookAt(at, height);
            var size = Sizes[big ? 1 : 0];
            settings = hud.GetComponent<UIDocument>().panelSettings;
            var rt = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32);
            settings.targetTexture = rt;
            settings.clearColor = true;
            settings.colorClearValue = new Color(0f, 0f, 0f, 0f);
            for (int f = 0; f < 6; f++) yield return null;
            if (check) Check(hud.Root, " (" + name + " at " + size.x + "x" + size.y + ")");
            var folder = System.Environment.GetEnvironmentVariable("AOV_TEXT_SHOTS");
            if (!string.IsNullOrEmpty(folder))
            {
                var cam = Camera.main;
                var world = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32);
                var before = cam.targetTexture;
                cam.targetTexture = world; cam.Render(); cam.targetTexture = before;
                var ta = Read(world, size.x, size.y); var tb = Read(rt, size.x, size.y);
                var pa = ta.GetPixels32(); var pb = tb.GetPixels32();
                for (int i = 0; i < pa.Length; i++)
                {
                    if (worldOnly) break;
                    float k = 1f - pb[i].a / 255f;
                    pa[i] = new Color32((byte)Mathf.Clamp(pb[i].r + pa[i].r * k, 0, 255), (byte)Mathf.Clamp(pb[i].g + pa[i].g * k, 0, 255), (byte)Mathf.Clamp(pb[i].b + pa[i].b * k, 0, 255), 255);
                }
                ta.SetPixels32(pa); ta.Apply();
                Directory.CreateDirectory(folder);
                File.WriteAllBytes(Path.Combine(folder, name + "-" + size.x + ".png"), ta.EncodeToPNG());
                Object.Destroy(ta); Object.Destroy(tb);
                world.Release(); Object.Destroy(world);
            }
            settings.targetTexture = null;
            settings.clearColor = false;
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

        static Vector3 At(TilePos p) { return new Vector3(p.X + 0.5f, 0f, p.Y + 0.5f); }

        [UnityTest, Timeout(600000)]
        public IEnumerator TheRowFollowsTheActsAndOffersWhatIsReady()
        {
            yield return Start(MapLayout.Badlands);
            var s = runner.Match.State; var d = runner.Match.Defs; int me = runner.HumanPlayer;
            var home = At(s.Map.TownHalls[me]);
            StringAssert.Contains("found the town", PaceHud.LastLine);
            foreach (bool big in new[] { false, true }) yield return Shot(home, 22f, "pace-settle", big);
            yield return Build("sheriff", new TilePos(s.Map.TownHalls[me].X + 1, s.Map.TownHalls[me].Y + 1), 3);
            yield return SimWait.Ticks(runner, 10);
            StringAssert.Contains("Sheriff", PaceHud.LastLine);
            StringAssert.Contains("Raise the hall", PaceHud.LastLine);
            foreach (bool big in new[] { false, true }) yield return Shot(home, 22f, "pace-hall-offer", big);

            s.Tech.Players[me].HallTier = 3;
            var h = Teams.At(s, me, 0);
            s.Shop.Players[me].Path[0] = 0;
            foreach (int i in BuildPaths.Items(s, d, h.Def, 0)) if (!h.Items.Contains(i)) h.Items.Add(i);
            h.Purse = 9000000;
            yield return SimWait.Ticks(runner, 12);
            StringAssert.Contains("masterwork", PaceHud.LastLine);
            foreach (bool big in new[] { false, true }) yield return Shot(home, 22f, "pace-masterwork", big);
            int work = -1;
            for (int w = 0; w < d.pace.masterworks.list.Count && work < 0; w++) if (Masterworks.Check(s, d, h, w) == WorkResult.Ok) work = w;
            runner.Enqueue(new MakeMasterwork { Player = me, Hero = 0, Work = work });
            s.Players[me].Wood = s.Players[me].Gold = 900000;
            yield return SimWait.Ticks(runner, 12);
            StringAssert.Contains("siege train", PaceHud.LastLine);
            foreach (bool big in new[] { false, true }) yield return Shot(home, 22f, "pace-train-offer", big);
            runner.Enqueue(new SendSiegeTrain { Player = me, Lane = 1 });
            yield return SimWait.Ticks(runner, 3);
            StringAssert.Contains("siege train in", PaceHud.LastLine);
            while (SiegeTrain.Engine(s, me) == null && s.Winner == Winner.None) runner.DebugFastForward(20);
            runner.DebugFastForward(60);
            yield return SimWait.Ticks(runner, 2);
            yield return Shot(WorldSpace.FromMilli(SiegeTrain.Engine(s, me).Pos), 9f, "pace-engine", true, false);
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator EachLandmarkStandsInTown()
        {
            foreach (var l in new[] { "hospital", "ironworks", "trophylodge", "citadel" })
            {
                yield return Start(MapLayout.Badlands);
                var s = runner.Match.State; int me = runner.HumanPlayer;
                s.Tech.Players[me].HallTier = 3;
                yield return Build(l, s.Map.TownHalls[me], 3);
                Assert.IsNotNull(TownLandmarks.Of(s, runner.Match.Defs, me));
                yield return Shot(At(built), 10f, "landmark-" + l, true, false, true);
            }
        }
    }
}
