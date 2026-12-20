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
    // Content wave: Ironhorse Cut's railway and Night Freight, the Wheelhouse's floor and wheels, the storm answers'
    // looks, and the HUD row for each, on screen, clear of its neighbours and not cut at 1366 x 768 and 1920 x 1080.
    // With AOV_TEXT_SHOTS=<folder> each is written there as a PNG, the world under the HUD.
    public class FrontierViewTest
    {
        static readonly Vector2Int[] Sizes = { new Vector2Int(1366, 768), new Vector2Int(1920, 1080) };

        PanelSettings settings;
        MatchRunner runner;
        HudController hud;
        RtsCamera rts;
        readonly List<string> problems = new List<string>();

        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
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
            Assert.AreEqual(layout, runner.Match.State.Map.Features.Shape);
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
            var row = root.Q(FrontierHud.RowName);
            if (row == null || !HudOverlapTest.Shown(row)) { problems.Add("the row is not shown" + at); return; }
            var screen = root.panel.visualTree.layout;
            var r = row.worldBound;
            if (r.xMin < -0.5f || r.yMin < -0.5f || r.xMax > screen.width + 0.5f || r.yMax > screen.height + 0.5f) problems.Add("the row " + r + " leaves the screen" + at);
            foreach (var name in new[] { "resource-dock", "stats-toggle", "team-column", "army-column", "score-header", PeoplesHud.RowName, "weather-readout", "poster" })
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
            hud.State.SetTown(true); // match screen redesign: these rows stand in the town drawer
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
        public IEnumerator TheNightFreightRunsTheBedTheSwitchSendsItDown()
        {
            yield return Start(MapLayout.IronhorseCut);
            var m = runner.Match; var s = m.State; var d = m.Defs; var st = s.Frontier.Freight;
            var view = runner.GetComponent<FrontierView>();
            Assert.Greater(view.RailLength, 400f, "track down all three lanes");
            StringAssert.Contains("NIGHT FREIGHT", FrontierHud.LastLine);
            yield return Build("switchhouse", new TilePos(18, 23), 0);
            StringAssert.Contains("send it", FrontierHud.LastLine);
            yield return Shot(At(built), 15f, "ironhorse-switchhouse");
            yield return Shot(At(built), 24f, "ironhorse-town", false);
            runner.Enqueue(new ThrowSwitch { Player = runner.HumanPlayer, Lane = 0 });
            yield return SimWait.Ticks(runner, 3);
            Assert.AreEqual(0, st.NextLane);
            st.NextRun = s.Tick + d.frontier.freight.warningTicks + 2;
            yield return SimWait.Ticks(runner, 4);
            Assert.AreEqual(TrainPhase.Warning, st.Phase);
            yield return Shot(new Vector3(20f, 0f, 64f), 22f, "ironhorse-warning", true, false);
            StringAssert.Contains(d.frontier.freight.name, FrontierHud.LastAnnounced);
            runner.DebugFastForward(d.frontier.freight.warningTicks);
            for (int i = 0; i < 60 && st.Front < 72000; i++) runner.DebugFastForward(1);
            runner.Paused = true;
            for (int i = 0; i < 4; i++) yield return null;
            Assert.Greater(view.CarsShown, 5, "the train is on the map");
            var front = SupplyLine.PointAlong(s, st.From, st.Lane, st.Front - 6000, out _);
            yield return Shot(new Vector3(front.X / 1000f, 0f, front.Y / 1000f), 18f, "ironhorse-freight");
            yield return Shot(new Vector3(front.X / 1000f, 0f, front.Y / 1000f), 11f, "ironhorse-freight-close");
            runner.Paused = false;
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator TheWheelTurnsForABossKillAndAPostStrikesAnEventOut()
        {
            yield return Start(MapLayout.Wheelhouse);
            var m = runner.Match; var s = m.State; var d = m.Defs;
            var view = runner.GetComponent<FrontierView>();
            Assert.AreEqual(2, view.Wheels);
            yield return Shot(new Vector3(64f, 0f, 62f), 26f, "wheelhouse-floor");
            yield return Shot(new Vector3(53f, 0f, 72f), 14f, "wheelhouse-wheel");
            yield return Build("croupierspost", new TilePos(18, 22), 0);
            StringAssert.Contains("strike one out", FrontierHud.LastLine);
            foreach (bool big in new[] { false, true }) yield return Shot(At(built), 14f, "wheelhouse-post", big);
            runner.Enqueue(new StrikeWheelEvent { Player = runner.HumanPlayer, Slot = 0, Event = (int)WheelEvent.DeadCalm });
            yield return SimWait.Ticks(runner, 3);
            Assert.IsFalse(FrontierHud.LastLine.Contains("strike"), FrontierHud.LastLine);
            s.Lane.BossKills[0]++;
            yield return SimWait.Ticks(runner, 5);
            Assert.AreNotEqual(WheelEvent.None, WheelSystem.Now(s));
            Assert.AreNotEqual(WheelEvent.DeadCalm, WheelSystem.Now(s));
            StringAssert.Contains(WheelSystem.Words(d, s.Frontier.Wheel.Event).name, FrontierHud.LastLine);
            Assert.AreEqual(WheelSystem.Words(d, s.Frontier.Wheel.Event).name, FrontierHud.LastAnnounced);
            yield return new WaitForSeconds(5f);
            yield return Shot(new Vector3(60f, 0f, 68f), 20f, "wheelhouse-event", true, false);
            yield return Shot(new Vector3(60f, 0f, 68f), 20f, "wheelhouse-event", false, false);
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator TheStormAnswersStandByTheLaneTowers()
        {
            yield return Start(MapLayout.AshfallCaldera, "ash");
            StringAssert.Contains("BUCKET BRIGADE", FrontierHud.LastLine);
            yield return Shot(At(runner.Match.State.Map.TownHalls[0]), 22f, "brigade", false);
            runner.Match.State.Players[runner.HumanPlayer].Gold = runner.Match.State.Players[runner.HumanPlayer].Wood = 900000;
            runner.Enqueue(new HireBrigade { Player = runner.HumanPlayer });
            yield return SimWait.Ticks(runner, 3);
            StringAssert.Contains("standing by", FrontierHud.LastLine);

            // The widest rows, with a weather's line beside them.
            yield return Start(MapLayout.Wheelhouse, "dust");
            yield return Build("croupierspost", new TilePos(18, 22), 0);
            foreach (bool big in new[] { false, true }) yield return Shot(At(built), 14f, "wheelhouse-weather", big);
            yield return Start(MapLayout.IronhorseCut, "dust");
            yield return Build("switchhouse", new TilePos(18, 23), 0);
            foreach (bool big in new[] { false, true }) yield return Shot(At(built), 15f, "ironhorse-weather", big);

            yield return Start(MapLayout.ThunderheadStrand, "thunder");
            yield return Build("lightningrod", Tower(), 2);
            yield return Shot(At(built), 11f, "rod", true, false);
            yield return Start(MapLayout.LongwinterHollow, "snowfall");
            yield return Build("brazier", Tower(), 2);
            runner.DebugFastForward(Mathf.Max(0, runner.Match.State.Weather.startTick - runner.Match.State.Tick) + 5);
            yield return new WaitForSeconds(1f);
            yield return Shot(At(built), 11f, "brazier", true, false, true);
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        TilePos Tower()
        {
            foreach (var t in runner.Match.State.Map.LaneTowers) if (t.Owner == runner.HumanPlayer && t.Tier == 2) return t.Origin;
            return default;
        }
    }
}
