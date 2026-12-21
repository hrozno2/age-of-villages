using System.Collections;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // Walls round on screen: loose pieces are refused on Badlands (soak round two). Town-wall round: on Badlands the Defence tab offers the
    // Town Wall instead of loose pieces, and buying it raises a ring of section models.
    public class WallViewTest
    {
        [UnitySetUp]
        public IEnumerator WaitForStartup()
        {
            yield return null;
        }

        // Soak round two: on Badlands (the one map with wall pieces) a hand-placed piece is refused (TownWallOnly); the
        // Town Wall is bought and raised as one, and its sections get views (BuyingTheTownWallRaisesARingOfModels).
        [UnityTest]
        public IEnumerator LooseWallPiecesAreNeitherOfferedNorBuilt()
        {
            yield return MatchScene.Load(); yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            runner.Layout = MapLayout.Badlands;
            runner.Restart();
            yield return SimWait.Ticks(runner);
            var m = runner.Match;
            var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            Assert.IsNull(root.Q<Button>("build-wall"), "loose wall pieces are off the Badlands build bar");
            Assert.IsNull(root.Q<Button>("build-gate"), "and so are gates");

            int wall = Walls.WallDef(m.State), gate = Walls.GateDef(m.State);
            var p = m.State.Players[runner.HumanPlayer];
            p.Wood += 500; p.Gold += 500;
            var start = FreeRun(m, runner.HumanPlayer, wall, 5);
            var placement = Object.FindAnyObjectByType<PlacementController>();
            placement.Begin(wall);
            Assert.IsFalse(placement.Active, "asking for a wall piece does not start placing it");
            for (int k = 0; k < 4; k++) runner.Enqueue(new PlaceBuilding { Player = runner.HumanPlayer, Def = wall, Origin = new TilePos(start.X, start.Y + k) });
            runner.Enqueue(new PlaceBuilding { Player = runner.HumanPlayer, Def = gate, Origin = new TilePos(start.X, start.Y + 4) });
            yield return SimWait.Ticks(runner, 3);
            foreach (var b in m.State.Buildings)
                Assert.IsFalse(b.Owner == runner.HumanPlayer && (b.Def == wall || b.Def == gate), "no loose piece was built");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator BuyingTheTownWallRaisesARingOfModels()
        {
            yield return MatchScene.Load(); yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            runner.Layout = MapLayout.Badlands;
            runner.Restart();
            yield return SimWait.Ticks(runner);
            var m = runner.Match;
            int me = runner.HumanPlayer;
            var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            Assert.IsNotNull(root.Q<Button>("build-townwall"), "the build bar offers the Town Wall");
            var p = m.State.Players[me];
            p.Wood += 1000 * 1000; p.Gold += 1000 * 1000;
            m.State.Tech.Players[me].HallTier = 2; // direct test write: the pace opens the wall with the second act
            Assert.AreEqual(FortResult.Ok, FortSystem.CheckBuy(m.State, m.Defs, me));
            runner.Enqueue(new BuyTownWall { Player = me });
            var f = FortSystem.Side(m.State, me);
            float giveUp = Time.realtimeSinceStartup + 60f;
            while ((f.Ring.Count == 0 || f.Raise < f.Ring.Count) && Time.realtimeSinceStartup < giveUp) yield return SimWait.Ticks(runner, 10);
            Assert.AreEqual(1, f.Level, "the wall is bought");
            Assert.Greater(f.Sections, 10, "and its ring stands");
            yield return SimWait.Ticks(runner, 2);

            int seen = 0;
            foreach (var b in m.State.Buildings)
            {
                if (b.Owner != me || !Walls.IsPieceDef(m.State, b.Def)) continue;
                var go = GameObject.Find(m.Defs.buildings[b.Def].id + " #" + b.Id);
                Assert.IsNotNull(go, "section #" + b.Id + " has a view");
                Assert.IsNotEmpty(go.GetComponentsInChildren<Renderer>(), "and it draws something");
                seen++;
            }
            Assert.AreEqual(f.Sections, seen, "every raised section is on screen");
            LogAssert.NoUnexpectedReceived();
        }

        // Wall-edge round: the Town Wall is one thing to the player. Any section selects the whole wall: one panel with
        // one health, the wall's upgrade and repair (and no per-section actions); the wall button's hover shows the line.
        [UnityTest]
        public IEnumerator TheTownWallIsOneStructureWithOnePanel()
        {
            yield return MatchScene.Load(); yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            runner.Layout = MapLayout.Badlands;
            runner.Restart();
            yield return SimWait.Ticks(runner);
            var m = runner.Match;
            int me = runner.HumanPlayer;
            var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            var placement = Object.FindAnyObjectByType<PlacementController>();
            var p = m.State.Players[me];
            p.Wood += 1000 * 1000; p.Gold += 1000 * 1000;
            m.State.Tech.Players[me].HallTier = 2; // direct test write: the pace opens the wall with the second act

            // Before the purchase: the hall's wall action card says where it stands and its hover shows the line.
            placement.Select(Hall(m, me).Id);
            yield return null; yield return null;
            var buy = root.Q("cell-buy-town-wall");
            Assert.IsNotNull(buy, "the hall offers the Town Wall");
            HoverCard.Show(buy, () => new CardInfo { Title = "Town Wall" });
            Assert.AreEqual("cell-buy-town-wall", HoverCard.AnchorName, "the overlay knows to show the wall's line");
            yield return null;
            HoverCard.Hide();

            runner.Enqueue(new BuyTownWall { Player = me });
            var f = FortSystem.Side(m.State, me);
            float giveUp = Time.realtimeSinceStartup + 60f;
            while ((f.Ring.Count == 0 || f.Raise < f.Ring.Count) && Time.realtimeSinceStartup < giveUp) yield return SimWait.Ticks(runner, 10);
            Assert.AreEqual(f.Ring.Count, f.Raise, "the wall is up");
            Building section = null;
            foreach (var b in m.State.Buildings)
                if (b.Owner == me && b.Def == Walls.WallDef(m.State) && b.Origin.Y > 20) { section = b; break; }
            Assert.IsNotNull(section);
            placement.Select(section.Id);
            for (int i = 0; i < 4; i++) yield return null;
            StringAssert.StartsWith("Town Wall", root.Q<Label>("info-name").text, "a section shows the whole wall");
            FortSystem.WallHealth(m.State, m.Defs, me, out long hp, out long full, out _);
            Assert.AreEqual(hp + " / " + full, root.Q<Label>("info-hp").text, "one health for the whole wall");
            Assert.IsNotNull(root.Q("cell-buy-town-wall"), "the wall's upgrade is on its own panel");
            Assert.IsNotNull(root.Q("cell-repair-town-wall"), "and its repair");
            Assert.IsNull(root.Q("cell-buy-level"), "no per-section levels");

            if (System.Environment.GetEnvironmentVariable("AOV_HUD_SHOTS") == "1")
            {
                var cam = Camera.main;
                var rts = cam.GetComponent<RtsCamera>();
                var h = m.State.Map.TownHalls[me];
                if (rts != null) rts.LookAt(new Vector3(h.X + 9f, 0f, h.Y + 9f), 38f);
                for (int i = 0; i < 3; i++) yield return null;
                Shot(cam, "wall-edge-whole-wall");
            }
            LogAssert.NoUnexpectedReceived();
        }

        static Building Hall(Match m, int player)
        {
            foreach (var b in m.State.Buildings)
                if (b.Owner == player && m.Defs.buildings[b.Def].id == Placement.TownHallId) return b;
            return null;
        }

        static void Shot(Camera cam, string name)
        {
            var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            var before = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = before;
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(1920, 1080, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            var folder = System.IO.Path.Combine(Application.dataPath, "..", "docs", "superpowers", "mockups", "wall-edge");
            System.IO.Directory.CreateDirectory(folder);
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, name + ".png"), tex.EncodeToPNG());
            Object.Destroy(tex);
            rt.Release(); Object.Destroy(rt);
        }

        // A column of free tiles in the player's build zone where a piece could go on each but for the Town Wall rule.
        static TilePos FreeRun(Match m, int player, int def, int length)
        {
            for (int x = 2; x < 30; x++)
                for (int y = 2; y < 30; y++)
                {
                    bool ok = true;
                    for (int k = 0; k < length && ok; k++)
                        ok = Placement.Validate(m.State, m.Defs, player, def, new TilePos(x, y + k)) == PlacementResult.TownWallOnly;
                    if (ok) return new TilePos(x, y);
                }
            Assert.Fail("no free run of tiles for a wall line");
            return default;
        }
    }
}
