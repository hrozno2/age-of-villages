using System.Collections;
using System.Collections.Generic;
using System.IO;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace AgeOfVillages.View.Tests
{
    // The rope round the player's building land lies on the rule's own border, before the Town Wall is bought and after
    // (then along its inside face). With AOV_BORDER_SHOTS=<folder> it saves the town from above, 1366x768.
    public class TownBorderViewTest
    {
        KeptPrefs prefs;
        InputSettings.BackgroundBehavior keptBackground;
        InputSettings.EditorInputBehaviorInPlayMode keptEditor;

        // The mouse works though the window has no focus.
        [SetUp]
        public void MouseWithoutFocus()
        {
            var s = InputSystem.settings;
            keptBackground = s.backgroundBehavior; keptEditor = s.editorInputBehaviorInPlayMode;
            s.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            s.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        }

        [TearDown]
        public void PutBack() { typeof(SkirmishSetup).GetProperty("Last").SetValue(null, null); GroundMarks.SetAlways(false); prefs.Dispose(); InputSystem.settings.backgroundBehavior = keptBackground; InputSystem.settings.editorInputBehaviorInPlayMode = keptEditor; }

        [UnityTest, Timeout(600000)]
        public IEnumerator TheRopeLiesOnTheBorderOfTheLandAndMovesToTheWall()
        {
            prefs = new KeptPrefs(SkirmishSetup.HouseRulesKey, SkirmishSetup.WeatherKey, SkirmishSetup.WeatherForKey, GroundMarks.Key);
            PlayerPrefs.DeleteKey(SkirmishSetup.HouseRulesKey); // the toggle below turns the core game on, whatever was played last
            GroundMarks.SetAlways(true);
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return null; yield return null;
            var menu = Object.FindAnyObjectByType<MainMenu>();
            menu.NewGame();
            yield return null;
            menu.PickMap(MapLayout.Badlands);
            menu.ToggleHouseRule("stream");
            yield return null; yield return null;
            menu.StartMatch();
            MatchRunner runner = null;
            float giveUp = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < giveUp && (runner == null || runner.Match == null)) { yield return null; runner = Object.FindAnyObjectByType<MatchRunner>(); }
            var m = runner.Match;
            Assert.IsTrue(AgeOfVillages.Sim.Stream.On(m.State), "the core game");
            Object.FindAnyObjectByType<RtsCamera>().EdgePan = false;
            yield return SimWait.Ticks(runner, 10);
            var cam = Camera.main;
            var hall = TownLookViewTest.HallCentre(m, runner.HumanPlayer);
            // A camp on each gathering spot by the wall's line, as near the spot's middle as it is allowed.
            int me = runner.HumanPlayer;
            var ring = BotWalls.TownWallOutline(m.State, m.Defs, me);
            var spots = new List<ResourcePoint>();
            foreach (var p in m.State.Map.ResourcePoints)
                if (ring.Exists(t => Apart(t.Key, p.Pos) <= m.Defs.gather.claimRadius + 1)) spots.Add(p);
            Assert.AreEqual(2, spots.Count, "Badlands: the wood and the food by the wall");
            m.State.Players[me].Wood = m.State.Players[me].Gold = 90000000;
            foreach (var p in spots)
            {
                int def = DefIndex.Building(m.Defs, p.Kind == Resource.Wood ? "lumbercamp" : "homestead");
                var at = new TilePos(p.Pos.X - 1, p.Pos.Y - 1);
                foreach (var t in new[] { p.Pos, new TilePos(p.Pos.X - 2, p.Pos.Y - 1), new TilePos(p.Pos.X - 1, p.Pos.Y - 2), new TilePos(p.Pos.X - 2, p.Pos.Y - 2) })
                    if (Placement.Validate(m.State, m.Defs, me, def, at) != PlacementResult.Ok) at = t;
                var camp = new Building { Id = m.State.NextEntityId++, Owner = me, Def = def, Origin = at, Hp = m.Defs.buildings[def].hp, Complete = true };
                m.State.Buildings.Add(camp);
                m.State.Occupancy.Set(camp, m.Defs.buildings[def]);
            }
            var rts = Object.FindAnyObjectByType<RtsCamera>();
            var kept = new[] { cam.transform.position, cam.transform.eulerAngles };
            foreach (string name in new[] { "no-wall", "wall" })
            {
                if (name == "wall") FortSystem.RaiseAll(m.State, m.Defs, runner.HumanPlayer, 1);
                yield return SimWait.Ticks(runner, 5);
                for (int i = 0; i < 40; i++) yield return null;
                Shot(name + "-play");
                foreach (var p in spots)
                {
                    rts.LookAt(WorldSpace.TileCenter(p.Pos), 20f);
                    for (int i = 0; i < 20; i++) yield return null;
                    Shot(name + "-camp-" + p.Kind);
                }
                if (name == "no-wall") yield return ARefusalShowsTheWallsLine(runner, ring[ring.Count / 2].Key);
                rts.LookAt(hall, 26f);
                for (int i = 0; i < 20; i++) yield return null;
                // Straight down over the town, so the rope and the wall can be compared all the way round.
                cam.transform.SetPositionAndRotation(hall + Vector3.up * 62f, Quaternion.Euler(90f, 0f, 0f));
                Shot(name + "-above");
                cam.transform.SetPositionAndRotation(kept[0], Quaternion.Euler(kept[1]));
                CollectionAssert.AreEquivalent(Border(m, runner.HumanPlayer), Drawn(runner), name + ": the rope is the rule's border");
            }
        }

        static int Apart(TilePos a, TilePos b) { return Mathf.Max(Mathf.Abs(a.X - b.X), Mathf.Abs(a.Y - b.Y)); }

        // A turret held over the line of a wall not bought yet: refused, and the whole line shows while it is held there.
        static IEnumerator ARefusalShowsTheWallsLine(MatchRunner runner, TilePos at)
        {
            Object.FindAnyObjectByType<RtsCamera>().LookAt(WorldSpace.TileCenter(at), 20f);
            for (int i = 0; i < 20; i++) yield return null;
            var mouse = Mouse.current ?? InputSystem.AddDevice<Mouse>();
            if (!mouse.enabled) InputSystem.EnableDevice(mouse);
            var placement = Object.FindAnyObjectByType<PlacementController>();
            var overlay = Object.FindAnyObjectByType<OverlayView>();
            placement.Begin(DefIndex.Building(runner.Match.Defs, "watchtower"));
            for (int i = 0; i < 5; i++)
            {
                InputSystem.QueueStateEvent(mouse, new MouseState { position = Camera.main.WorldToScreenPoint(WorldSpace.TileCenter(at)) });
                yield return null;
            }
            Assert.AreEqual(PlacementResult.OnWallLine, placement.Result);
            Assert.IsTrue(overlay.ShowWallLine, "the line shows");
            Shot("line-shown");
            placement.Cancel();
            Assert.IsFalse(overlay.ShowWallLine, "and goes with the building");
        }

        // Every edge between a tile of the town's land and one that is not, by its middle in half tiles.
        static HashSet<Vector2Int> Border(Match m, int me)
        {
            var map = m.State.Map;
            var set = new HashSet<Vector2Int>();
            for (int y = 0; y < map.Height; y++)
                for (int x = 0; x < map.Width; x++)
                {
                    if (!Placement.InZone(m.State, m.Defs, me, new TilePos(x, y))) continue;
                    foreach (var way in new[] { Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down })
                    {
                        var next = new TilePos(x + way.x, y + way.y);
                        if (!map.InBounds(next.X, next.Y) || !Placement.InZone(m.State, m.Defs, me, next)) set.Add(new Vector2Int(2 * x + 1 + way.x, 2 * y + 1 + way.y));
                    }
                }
            return set;
        }

        static HashSet<Vector2Int> Drawn(MatchRunner runner)
        {
            var set = new HashSet<Vector2Int>();
            var v = runner.transform.Find("Build zone").GetComponent<MeshFilter>().sharedMesh.vertices;
            for (int i = 0; i + 3 < v.Length; i += 4)
            {
                var mid = (v[i] + v[i + 1] + v[i + 2] + v[i + 3]) * 0.5f;
                set.Add(new Vector2Int(Mathf.RoundToInt(mid.x), Mathf.RoundToInt(mid.z)));
            }
            return set;
        }

        static void Shot(string name)
        {
            string folder = System.Environment.GetEnvironmentVariable("AOV_BORDER_SHOTS");
            if (string.IsNullOrEmpty(folder)) return;
            var rt = new RenderTexture(1366, 768, 24) { antiAliasing = 4 };
            for (int i = 0; i < 3; i++) TownLookViewTest.Render(Camera.main, rt);
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            RenderTexture.active = null;
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), tex.EncodeToPNG());
            Object.Destroy(tex);
            rt.Release();
        }
    }
}
