using System.Collections;
using System.IO;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // Peoples round, Elves and Glacians: the panel says what the grove pays and how the mouths stand, the tile pick
    // answers with the rules' own reasons, regrown forest stands as trees and the mouths are joined on the ground.
    // Pictures go to AOV_PEOPLES_SHOTS, or ~/.cache/age-of-villages/groves-galleries-shots.
    public class GrovesGalleriesHudTest
    {
        static string Folder
        {
            get
            {
                string f = System.Environment.GetEnvironmentVariable("AOV_PEOPLES_SHOTS");
                return !string.IsNullOrEmpty(f) ? f : Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), ".cache/age-of-villages/groves-galleries-shots");
            }
        }

        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        static void SetLast(SkirmishSetup setup) { typeof(SkirmishSetup).GetProperty("Last").SetValue(null, setup); }

        [TearDown]
        public void ForgetSetup() { SetLast(null); GrovesGalleriesView.IgnorePointer = false; }

        static IEnumerator Until(System.Func<bool> done, float seconds)
        {
            float giveUp = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        MatchRunner runner;
        RtsCamera rts;
        VisualElement root;

        IEnumerator Start(string race, string rival)
        {
            GrovesGalleriesView.IgnorePointer = true;
            SetLast(new SkirmishSetup { Layout = MapLayout.Badlands, PlayerRace = race, RivalRace = rival });
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            runner = Object.FindAnyObjectByType<MatchRunner>();
            rts = Object.FindAnyObjectByType<RtsCamera>();
            root = Object.FindAnyObjectByType<HudController>().GetComponent<UIDocument>().rootVisualElement;
            var p = runner.Match.State.Players[runner.HumanPlayer];
            p.Wood = 2000 * 1000; p.Gold = 2000 * 1000;
            yield return null;
        }

        Vector3 Town()
        {
            var h = runner.Match.State.Map.TownHalls[runner.HumanPlayer];
            return new Vector3(h.X + 1.5f, 0, h.Y + 1.5f);
        }

        // The first tile round the hall, nearest first, that the check accepts.
        TilePos FindTile(System.Func<TilePos, bool> ok, int from = 4)
        {
            var h = runner.Match.State.Map.TownHalls[runner.HumanPlayer];
            for (int r = from; r < 30; r++)
                for (int y = h.Y - r; y <= h.Y + 3 + r; y++)
                    for (int x = h.X - r; x <= h.X + 3 + r; x++)
                    {
                        if (x != h.X - r && x != h.X + 3 + r && y != h.Y - r && y != h.Y + 3 + r) continue;
                        var t = new TilePos(x, y);
                        if (ok(t)) return t;
                    }
            Assert.Fail("no tile found");
            return default;
        }

        IEnumerator HudShot(string name)
        {
            var hud = Object.FindAnyObjectByType<HudController>();
            var settings = hud.GetComponent<UIDocument>().panelSettings;
            var ui = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32);
            settings.targetTexture = ui;
            settings.clearColor = true;
            settings.colorClearValue = new Color(0f, 0f, 0f, 0f);
            for (int f = 0; f < 6; f++) yield return null;
            var world = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32);
            var cam = Camera.main;
            var before = cam.targetTexture;
            cam.targetTexture = world; cam.Render(); cam.targetTexture = before;
            var ta = Read(world); var tb = Read(ui);
            var pa = ta.GetPixels32(); var pb = tb.GetPixels32();
            for (int i = 0; i < pa.Length; i++)
            {
                float k = pb[i].a / 255f;
                pa[i] = new Color32(
                    (byte)Mathf.Clamp(pb[i].r + pa[i].r * (1f - k), 0, 255),
                    (byte)Mathf.Clamp(pb[i].g + pa[i].g * (1f - k), 0, 255),
                    (byte)Mathf.Clamp(pb[i].b + pa[i].b * (1f - k), 0, 255), 255);
            }
            ta.SetPixels32(pa); ta.Apply();
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(Path.Combine(Folder, name + ".png"), ta.EncodeToPNG());
            Object.Destroy(ta); Object.Destroy(tb);
            settings.targetTexture = null;
            settings.clearColor = false;
            yield return null;
            world.Release(); Object.Destroy(world);
            ui.Release(); Object.Destroy(ui);
        }

        static Texture2D Read(RenderTexture from)
        {
            var prev = RenderTexture.active;
            RenderTexture.active = from;
            var t = new Texture2D(from.width, from.height, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, from.width, from.height), 0, 0);
            t.Apply();
            RenderTexture.active = prev;
            return t;
        }

        static void TextFloor(VisualElement panel)
        {
            panel.Query<TextElement>().ForEach(t =>
            {
                if (t.resolvedStyle.display == DisplayStyle.None || string.IsNullOrEmpty(t.text)) return;
                Assert.GreaterOrEqual(t.resolvedStyle.fontSize, 13f, t.name + " keeps the text floor");
                Assert.Greater(t.resolvedStyle.height, 8f, t.name + " has not collapsed");
            });
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator AGroveTownReadsItsGroveAndRegrows()
        {
            yield return Start("elf", "human");
            var m = runner.Match; var s = m.State; var d = m.Defs; int me = runner.HumanPlayer;
            Assert.IsTrue(Groves.Plays(s, me));
            var panel = root.Q(GrovesGalleriesHud.PanelName);
            Object.FindAnyObjectByType<HudController>().State.SetTown(true); // the peoples' panels stand in the town drawer
            yield return null; yield return null;
            Assert.IsNotNull(panel);
            yield return Until(() => GrovesGalleriesHud.LastText.Length > 0, 5f);
            Assert.AreEqual(DisplayStyle.Flex, panel.resolvedStyle.display);
            StringAssert.Contains("Grove:", GrovesGalleriesHud.LastText);
            Assert.AreEqual(d.groves.regrowName, root.Q<Button>("peoples-regrow").text);
            Assert.AreEqual(DisplayStyle.None, root.Q<Button>("peoples-dig").resolvedStyle.display, "no gallery buttons for a grove town");
            StringAssert.Contains(d.groves.name, GrovesGalleriesText.CardLine(d, "elf"));
            StringAssert.Contains(d.galleries.name, GrovesGalleriesText.CardLine(d, "glacian"));
            Assert.AreEqual("", GrovesGalleriesText.CardLine(d, "human"));
            StringAssert.Contains(d.groves.woodPerTilePerMinute + " wood a minute", GrovesGalleriesText.GroveCard(s, d, me).AllText());

            // The pick: far from town it says why not; near town it says what the click does; the click plants trees.
            var view = GrovesGalleriesView.Instance;
            view.Begin(GrovesGalleriesView.Pick.Regrow);
            var enemyHall = s.Map.TownHalls[1 - me];
            view.Ask(m, new TilePos(enemyHall.X + 1, enemyHall.Y + 5));
            yield return null; yield return null;
            Assert.AreEqual(GrovesGalleriesText.Reason(d, Groves.CheckRegrow(s, d, me, view.Tile)), view.Reason);
            Assert.Greater(view.Reason.Length, 0);
            Assert.AreEqual(view.Reason, GrovesGalleriesHud.LastReason, "the line by the pointer gives the reason");
            var spot = FindTile(t => Groves.CheckRegrow(s, d, me, t) == RegrowResult.Ok && Groves.Plantable(s, d, t.X, t.Y), 6);
            view.Ask(m, spot);
            yield return null; yield return null;
            Assert.AreEqual("", view.Reason);
            Assert.AreEqual(GrovesGalleriesText.RegrowNote(d), GrovesGalleriesHud.LastReason);
            rts.LookAt(new Vector3(spot.X, 0, spot.Y), 16f);
            yield return HudShot("elf-1-regrow-pick");
            view.Send(m);
            runner.DebugFastForward(3);
            yield return null; yield return null;
            Assert.Greater(s.Groves.Regrown.Count, 0, "forest was regrown");
            Assert.AreEqual(s.Groves.Regrown.Count, view.TreeTiles, "and stands as trees");
            Assert.AreEqual(GrovesGalleriesView.Pick.None, view.Mode);
            yield return Until(() => root.Q<Button>("peoples-regrow").text != d.groves.regrowName, 3f);
            StringAssert.StartsWith(d.groves.regrowName + " ", root.Q<Button>("peoples-regrow").text, "the button counts down");

            // A resting sawmill beside forest: the grove pays, and the panel says how much.
            // The wood building of this map: a lumber camp on a wood point where the map has points, else a sawmill.
            int sawmill = Gathering.Active(s, d) ? DefIndex.Building(d, "lumbercamp") : DefIndex.Building(d, "sawmill");
            Assert.IsTrue(Groves.GivesWood(d, sawmill));
            var site = FindTile(t => Placement.Validate(s, d, me, sawmill, t) == PlacementResult.Ok);
            runner.Enqueue(new PlaceBuilding { Player = me, Def = sawmill, Origin = site });
            Building mill = null;
            for (int i = 0; i < 80 && (mill == null || !mill.Complete); i++)
            {
                runner.DebugFastForward(50);
                foreach (var b in s.Buildings) if (b.Owner == me && b.Def == sawmill) mill = b;
            }
            Assert.IsNotNull(mill, "the sawmill was placed");
            Assert.IsTrue(mill.Complete, "and built");
            if (Groves.TilesNear(s, d, mill) == 0)
            {
                // No forest near this town's mill: the town regrows some beside it (the wait is skipped here).
                s.Groves.RegrowCooldown[me] = 0;
                TilePos beside = default; bool found = false;
                for (int y = mill.Origin.Y - 3; y <= mill.Origin.Y + 4 && !found; y++)
                    for (int x = mill.Origin.X - 3; x <= mill.Origin.X + 4 && !found; x++)
                        if (Groves.Plantable(s, d, x, y) && Groves.CheckRegrow(s, d, me, new TilePos(x, y)) == RegrowResult.Ok) { beside = new TilePos(x, y); found = true; }
                Assert.IsTrue(found, "open ground beside the mill");
                runner.Enqueue(new Regrow { Player = me, At = beside });
                runner.DebugFastForward(3);
            }
            Assert.Greater(Groves.TilesNear(s, d, mill), 0, "forest stands near the mill");
            runner.Enqueue(new SetWorkers { Player = me, BuildingId = mill.Id, Count = 0 });
            runner.DebugFastForward(60);
            yield return Until(() => GrovesGalleriesHud.LastText.Contains("resting wood camp"), 5f);
            Assert.Greater(Groves.WoodPerMinute(s, d, me), 0, "the grove pays");
            StringAssert.Contains("+" + Groves.WoodPerMinute(s, d, me) + " wood a minute", GrovesGalleriesHud.LastText);
            TextFloor(panel);
            rts.LookAt(Town(), 22f);
            yield return HudShot("elf-2-grove-pays");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator AGalleryTownDigsLinksAndCollapses()
        {
            yield return Start("glacian", "human");
            var m = runner.Match; var s = m.State; var d = m.Defs; int me = runner.HumanPlayer;
            Assert.IsTrue(Galleries.Plays(s, me));
            var panel = root.Q(GrovesGalleriesHud.PanelName);
            Object.FindAnyObjectByType<HudController>().State.SetTown(true); // the peoples' panels stand in the town drawer
            yield return null; yield return null;
            yield return Until(() => GrovesGalleriesHud.LastText.Length > 0, 5f);
            StringAssert.Contains("No Gallery Mouths yet", GrovesGalleriesHud.LastText);
            Assert.AreEqual(DisplayStyle.None, root.Q<Button>("peoples-regrow").resolvedStyle.display);
            StringAssert.Contains(d.galleries.mouth.costGold + "g", root.Q<Button>("peoples-dig").text);

            var view = GrovesGalleriesView.Instance;
            view.Begin(GrovesGalleriesView.Pick.Mouth);
            var enemyHall = s.Map.TownHalls[1 - me];
            view.Ask(m, new TilePos((enemyHall.X + s.Map.TownHalls[me].X) / 2, (enemyHall.Y + s.Map.TownHalls[me].Y) / 2));
            yield return null; yield return null;
            StringAssert.StartsWith("Not surveyed", GrovesGalleriesHud.LastReason);
            var first = FindTile(t => Galleries.CheckMouth(s, d, me, t) == GalleryResult.Ok);
            view.Ask(m, first);
            view.Send(m);
            runner.DebugFastForward(2);
            var second = FindTile(t => Galleries.CheckMouth(s, d, me, t) == GalleryResult.Ok && System.Math.Abs(t.X - first.X) + System.Math.Abs(t.Y - first.Y) > 5, 5);
            view.Begin(GrovesGalleriesView.Pick.Mouth);
            view.Ask(m, second);
            yield return null; yield return null;
            Assert.AreEqual(GrovesGalleriesText.MouthNote(s, d, me), GrovesGalleriesHud.LastReason);
            view.Send(m);
            runner.DebugFastForward(d.galleries.mouth.buildTicks + 5);
            Assert.AreEqual(2, Galleries.MouthCount(s, d, me), "both mouths dug themselves");
            yield return Until(() => GrovesGalleriesHud.LastText.Contains("linked"), 5f);
            StringAssert.Contains("2 Gallery Mouths of " + d.galleries.maxMouths + ", linked", GrovesGalleriesHud.LastText);
            yield return null; yield return null;
            Assert.AreEqual(1, view.LinksDrawn, "the two mouths are joined on the ground");

            // Sinkhole: the pick, then the crater; Deep Winter from its button.
            view.Begin(GrovesGalleriesView.Pick.Sinkhole);
            view.Ask(m, new TilePos(second.X + 2, second.Y + 1));
            yield return null; yield return null;
            Assert.AreEqual(GrovesGalleriesText.SinkholeNote(d), GrovesGalleriesHud.LastReason);
            rts.LookAt(new Vector3((first.X + second.X) * 0.5f, 0, (first.Y + second.Y) * 0.5f), 16f);
            yield return HudShot("glacian-1-sinkhole-pick");
            view.Send(m);
            runner.DebugFastForward(2);
            Assert.AreEqual(1, s.Galleries.Craters.Count);
            using (var click = NavigationSubmitEvent.GetPooled()) { click.target = root.Q<Button>("peoples-winter"); root.Q<Button>("peoples-winter").SendEvent(click); }
            runner.DebugFastForward(2);
            Assert.Greater(Galleries.WinterOn(s, me), 0, "Deep Winter is on");
            yield return Until(() => root.Q<Button>("peoples-winter").text.EndsWith("snowing"), 5f);
            StringAssert.Contains(d.galleries.deepWinterName + " over the enemy", GrovesGalleriesHud.LastText);
            StringAssert.StartsWith(d.galleries.sinkholeName + " ", root.Q<Button>("peoples-sinkhole").text);
            TextFloor(panel);
            yield return HudShot("glacian-2-linked-crater-winter");
        }
    }
}
