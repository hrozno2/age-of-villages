using System.Collections;
using System.Collections.Generic;
using System.IO;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // Peoples round: the row for the player's own people. An Orc town shows the Ruckus meter and the sling; a Human
    // town its supplied count and the freight buttons, and its roads and building frames are drawn on the map. Each is
    // on screen, clear of its neighbours and not cut, at 1366 x 768 and 1920 x 1080. With AOV_TEXT_SHOTS=<folder> each
    // is also written there as a PNG, the world under the HUD.
    public class PeoplesHudTest
    {
        static readonly Vector2Int[] Sizes = { new Vector2Int(1366, 768), new Vector2Int(1920, 1080) };

        PanelSettings settings;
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
            settings = null;
            typeof(SkirmishSetup).GetProperty("Last").SetValue(null, null);
            MatchRunner.StartLayout = null; MatchRunner.StartSeed = null; MatchRunner.PinComps = null;
        }

        static IEnumerator Start(string race, string rival)
        {
            MatchLaunch.StartSkirmish(new SkirmishSetup { Layout = MapLayout.Badlands, Seed = 3, PlayerRace = race, RivalRace = rival });
            yield return null;
            yield return SimWait.SceneStarted();
        }

        void Check(VisualElement root, string at)
        {
            var row = root.Q(PeoplesHud.RowName);
            if (row == null || !HudOverlapTest.Shown(row)) { problems.Add("the peoples row is not shown" + at); return; }
            var screen = root.panel.visualTree.layout;
            var r = row.worldBound;
            if (r.xMin < -0.5f || r.yMin < -0.5f || r.xMax > screen.width + 0.5f || r.yMax > screen.height + 0.5f) problems.Add("the peoples row " + r + " leaves the screen" + at);
            foreach (var name in new[] { "resource-dock", "stats-toggle", "team-column", "army-column", "score-header" })
            {
                var other = root.Q(name);
                if (other == null || !HudOverlapTest.Shown(other)) continue;
                var o = other.worldBound;
                if (new Rect(r.x + 1, r.y + 1, r.width - 2, r.height - 2).Overlaps(new Rect(o.x + 1, o.y + 1, o.width - 2, o.height - 2)))
                    problems.Add("the peoples row " + r + " overlaps " + name + " " + o + at);
            }
            foreach (var l in row.Query<Label>().ToList())
            {
                if (!HudOverlapTest.Shown(l) || string.IsNullOrEmpty(l.text)) continue;
                if (l.resolvedStyle.fontSize < 12.9f) problems.Add("\"" + l.text + "\" is smaller than 13 px" + at);
                float need = l.MeasureTextSize(l.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;
                if (l.worldBound.width < need - 1.5f) problems.Add("\"" + l.text + "\" is cut (" + l.worldBound.width + " of " + need + ")" + at);
            }
        }

        IEnumerator Shot(HudController hud, Vector2Int size, string name)
        {
            settings = hud.GetComponent<UIDocument>().panelSettings;
            var rt = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32);
            settings.targetTexture = rt;
            settings.clearColor = true;
            settings.colorClearValue = new Color(0f, 0f, 0f, 0f);
            hud.State.SetTown(true); // match screen redesign: these rows stand in the town drawer
            for (int f = 0; f < 6; f++) yield return null;
            Check(hud.Root, " (" + name + " at " + size.x + "x" + size.y + ")");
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
                    float k = pb[i].a / 255f;
                    pa[i] = new Color32((byte)Mathf.Clamp(pb[i].r + pa[i].r * (1f - k), 0, 255), (byte)Mathf.Clamp(pb[i].g + pa[i].g * (1f - k), 0, 255),
                        (byte)Mathf.Clamp(pb[i].b + pa[i].b * (1f - k), 0, 255), 255);
                }
                ta.SetPixels32(pa); ta.Apply();
                Directory.CreateDirectory(folder);
                File.WriteAllBytes(Path.Combine(folder, name + "-" + size.x + "x" + size.y + ".png"), ta.EncodeToPNG());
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

        static TilePos Site(Match m, int player, int def, TilePos near, int minGap)
        {
            for (int ring = minGap; ring <= 10; ring++)
                for (int dy = -ring; dy <= ring; dy++)
                    for (int dx = -ring; dx <= ring; dx++)
                    {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) != ring) continue;
                        var at = new TilePos(near.X + dx, near.Y + dy);
                        if (Placement.Validate(m.State, m.Defs, player, def, at) == PlacementResult.Ok) return at;
                    }
            Assert.Fail("no site for " + m.Defs.buildings[def].id);
            return default(TilePos);
        }

        [UnityTest]
        public IEnumerator AnOrcTownShowsItsRuckusMeterAndTheSling()
        {
            yield return Start("orc", "human");
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var hud = Object.FindAnyObjectByType<HudController>();
            var s = runner.Match.State; var d = runner.Match.Defs;
            int me = runner.HumanPlayer;
            Assert.AreEqual(PeopleKind.Ruckus, PeoplesSystem.Kind(s, me));
            Assert.IsNotNull(hud.Root.Q<Button>("build-" + d.peoples.ruckus.sling.building.id) ?? FindBuild(hud.Root, d.peoples.ruckus.sling.building.name), "the build bar offers the sling's post");
            Assert.IsNull(FindBuild(hud.Root, d.peoples.supply.building.name), "and not the Humans' Depot");

            s.Peoples.Ruckus.Meter[me] = 62 * 1000;
            yield return SimWait.Ticks(runner, 2);
            StringAssert.Contains(d.peoples.ruckus.name.ToUpperInvariant(), PeoplesHud.LastLine);
            StringAssert.Contains("builder +" + d.peoples.ruckus.buildPercent + "%", PeoplesHud.LastLine);
            StringAssert.Contains("Sling ready", PeoplesHud.LastLine);
            foreach (var size in Sizes) yield return Shot(hud, size, "peoples-orc-build");

            s.Peoples.Ruckus.Meter[me] = d.peoples.ruckus.max * 1000;
            yield return SimWait.Ticks(runner, 2);
            Assert.IsTrue(RuckusSystem.Roaring(s, me));
            StringAssert.Contains("ROAR", PeoplesHud.LastLine);
            yield return Shot(hud, Sizes[0], "peoples-orc-roar");

            var card = PeoplesHud.RuckusCard(s, d, me).AllText();
            StringAssert.Contains(d.peoples.ruckus.attackSpeedPercent + "% faster", card);
            StringAssert.Contains(d.peoples.ruckus.sling.name, card);
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        [UnityTest]
        public IEnumerator TheRaceCardsNameTheMechanicAndStayOnScreen()
        {
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return null;
            yield return null;
            var menu = Object.FindAnyObjectByType<MainMenu>();
            var doc = menu.GetComponent<UIDocument>();
            var root = doc.rootVisualElement;
            menu.NewGame();
            yield return null;
            menu.NextStep();
            yield return null;
            var d = DefsLoader.Load();
            foreach (var size in Sizes)
            {
                settings = doc.panelSettings;
                var rt = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32);
                settings.targetTexture = rt;
                settings.clearColor = true;
                settings.colorClearValue = new Color(0.1f, 0.07f, 0.05f, 1f);
            for (int f = 0; f < 6; f++) yield return null;
                string at = " at " + size.x + "x" + size.y;
                var screen = root.panel.visualTree.layout;
                foreach (var id in new[] { "orc", "human", "elf", "glacian" })
                {
                    var line = root.Q<Label>("race-mechanic-" + id);
                    Assert.IsNotNull(line, "the " + id + " card names its mechanic");
                    Assert.AreEqual(id == "orc" ? d.peoples.ruckus.cardText : id == "human" ? d.peoples.supply.cardText : id == "elf" ? d.groves.cardText : d.galleries.cardText, line.text);
                    var card = root.Q("race-" + id);
                    var r = card.worldBound; var l = line.worldBound;
                    if (r.yMax > screen.height + 0.5f || r.xMax > screen.width + 0.5f || r.yMin < -0.5f) problems.Add("the " + id + " card " + r + " leaves the screen" + at);
                    if (l.yMax > r.yMax + 0.5f || l.xMax > r.xMax + 0.5f) problems.Add("the " + id + " mechanic line " + l + " leaves its card " + r + at);
                    if (line.resolvedStyle.fontSize < 12.9f) problems.Add("the mechanic line is smaller than 13 px" + at);
                }
                var folder = System.Environment.GetEnvironmentVariable("AOV_TEXT_SHOTS");
                if (!string.IsNullOrEmpty(folder))
                {
                    var t = Read(rt, size.x, size.y);
                    Directory.CreateDirectory(folder);
                    File.WriteAllBytes(Path.Combine(folder, "peoples-race-cards-" + size.x + "x" + size.y + ".png"), t.EncodeToPNG());
                    Object.Destroy(t);
                }
                settings.targetTexture = null;
                settings.clearColor = false;
                yield return null;
                rt.Release(); Object.Destroy(rt);
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        static VisualElement FindBuild(VisualElement root, string buildingName)
        {
            var bar = root.Q("build-buttons");
            if (bar == null) return null;
            foreach (var l in bar.Query<Label>().ToList()) if (l.text == buildingName) return l;
            return null;
        }

        [UnityTest]
        public IEnumerator AHumanTownShowsWhatIsSuppliedItsRoadsAndTheFreight()
        {
            yield return Start("human", "orc");
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var hud = Object.FindAnyObjectByType<HudController>();
            var m = runner.Match; var s = m.State; var d = m.Defs;
            int me = runner.HumanPlayer;
            var r = d.peoples.supply;
            Assert.AreEqual(PeopleKind.Supply, PeoplesSystem.Kind(s, me));
            Assert.IsNotNull(FindBuild(hud.Root, r.building.name), "the build bar offers the Depot");
            yield return SimWait.Ticks(runner, 2);
            StringAssert.Contains("no " + r.building.name, PeoplesHud.LastLine);

            var p = s.Players[me];
            p.Wood += 5000 * 1000; p.Gold += 5000 * 1000; p.Food += 5000 * 1000;
            int depot = PeoplesSystem.DepotDef(s, d), sheriff = DefIndex.Building(d, "sheriff");
            var at = Site(m, me, depot, s.Map.TownHalls[me], 4);
            runner.Enqueue(new PlaceBuilding { Player = me, Def = depot, Origin = at });
            yield return SimWait.Ticks(runner, 2);
            runner.Enqueue(new PlaceBuilding { Player = me, Def = sheriff, Origin = Site(m, me, sheriff, at, 4) });
            yield return SimWait.Ticks(runner, 2);
            for (int i = 0; i < 40 && !SupplyLine.HasDepot(s, d, me); i++) runner.DebugFastForward(50);
            for (int i = 0; i < 40; i++)
            {
                SupplyLine.Count(s, d, me, out int supplied, out _);
                if (supplied > 0) break;
                runner.DebugFastForward(50);
            }
            yield return SimWait.Ticks(runner, 2);
            SupplyLine.Count(s, d, me, out int got, out int total);
            Assert.Greater(got, 0, "the Sheriff's office is supplied");
            StringAssert.Contains("supplied " + got + "/" + total, PeoplesHud.LastLine);
            StringAssert.Contains("Freight:", PeoplesHud.LastLine);
            var view = runner.GetComponent<PeoplesView>();
            Assert.IsNotNull(view);
            Assert.Greater(view.RoadTiles, 0, "the roads are drawn");
            Assert.Greater(view.Frames, 0, "and the supplied building framed");

            var rts = Camera.main.GetComponent<RtsCamera>();
            if (rts != null) rts.LookAt(new Vector3(at.X + 1f, 0f, at.Y + 1f), rts.Height);
            foreach (var size in Sizes) yield return Shot(hud, size, "peoples-human-supply");

            // The freight: a click on a lane's button sends it.
            var lane = hud.Root.Q<Button>("freight-lane-0");
            Assert.IsTrue(HudOverlapTest.Shown(lane), "a freight button per lane");
            InfoCardControlsTest.Submit(lane);
            yield return SimWait.Ticks(runner, r.freight.warningTicks + 12);
            Assert.AreEqual(1, s.Peoples.Supply.FreightsCalled[me]);
            Assert.Greater(view.CarsShown, 0, "the freight is on the map");
            StringAssert.Contains("Freight ", PeoplesHud.LastLine);
            var run = s.Peoples.Supply.Freights[0];
            var front = WorldSpace.FromMilli(SupplyLine.PointAlong(s, run.Owner, run.Lane, run.Front, out _));
            if (rts != null) rts.LookAt(front, rts.Height);
            yield return Shot(hud, Sizes[1], "peoples-human-freight");

            StringAssert.Contains("+" + r.fighterPercent + "% health and damage", PeoplesHud.SupplyCard(s, d, me).AllText());
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }
    }
}
