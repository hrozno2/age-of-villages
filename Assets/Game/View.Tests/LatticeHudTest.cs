using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // Ancient Elves: the poster is locked until the campaign wakes them; the panel reads the Spires and what the Lattice
    // pays; the tile pick answers with the rules' own reasons; the ground inside is tinted; Recall stands a tower up and
    // the Sweep turns figures, drawn in their new side's colour. Pictures go to ~/.cache/age-of-villages/lattice-shots.
    public class LatticeHudTest
    {
        const string Race = CampaignUnlocks.AncientElfRace;

        static string Folder { get { return Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), ".cache/age-of-villages/lattice-shots"); } }

        static readonly string[] SetupKeys = { SkirmishSetup.RaceKey, SkirmishSetup.RivalRaceKey };
        readonly Dictionary<string, string> kept = new Dictionary<string, string>();

        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            kept.Clear();
            foreach (var key in SetupKeys) if (PlayerPrefs.HasKey(key)) kept[key] = PlayerPrefs.GetString(key);
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        static void SetLast(SkirmishSetup setup) { typeof(SkirmishSetup).GetProperty("Last").SetValue(null, setup); }

        [TearDown]
        public void ForgetSetup()
        {
            SetLast(null);
            LatticeView.IgnorePointer = false;
            PlaceholderModels.SetRaces(null);
            foreach (var key in SetupKeys) if (kept.TryGetValue(key, out string was)) PlayerPrefs.SetString(key, was); else PlayerPrefs.DeleteKey(key);
        }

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
            LatticeView.IgnorePointer = true;
            SetLast(new SkirmishSetup { Layout = MapLayout.Badlands, PlayerRace = race, RivalRace = rival });
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            runner = Object.FindAnyObjectByType<MatchRunner>();
            rts = Object.FindAnyObjectByType<RtsCamera>();
            root = Object.FindAnyObjectByType<HudController>().GetComponent<UIDocument>().rootVisualElement;
            var p = runner.Match.State.Players[runner.HumanPlayer];
            p.Wood = 4000 * 1000; p.Gold = 4000 * 1000;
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
            var settings = Object.FindAnyObjectByType<UIDocument>().panelSettings;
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

        // A finished building put straight onto the ground.
        Building Add(int player, string id, TilePos origin)
        {
            var m = runner.Match; var s = m.State;
            int def = DefIndex.Building(m.Defs, id);
            var bd = m.Defs.buildings[def];
            var b = new Building { Id = s.NextEntityId++, Owner = player, Def = def, Origin = origin, Hp = bd.hp, BuildProgress = bd.buildTicks, Complete = true, HandSet = true };
            s.Buildings.Add(b);
            s.Occupancy.Set(b, bd);
            return b;
        }

        static Vec2i At(TilePos spot, int i) { return Geo.TileCenter(new TilePos(spot.X + i % 3 - 1, spot.Y + i / 3)); }

        // Runs ticks with the fighters kept where they stand, so the beam has something to cross.
        void Hold(List<Unit> foes, TilePos spot, int ticks)
        {
            for (int t = 0; t < ticks; t++)
            {
                for (int i = 0; i < foes.Count; i++) if (foes[i].Owner != runner.HumanPlayer) foes[i].Pos = At(spot, i);
                runner.DebugFastForward(1);
            }
        }

        [UnityTest, Timeout(400000)]
        public IEnumerator ALatticeTownLinksRecallsAndSweeps()
        {
            yield return Start(Race, "human");
            var m = runner.Match; var s = m.State; var d = m.Defs; int me = runner.HumanPlayer;
            Assert.IsTrue(Lattice.Plays(s, me));
            var panel = root.Q(LatticeHud.PanelName);
            Object.FindAnyObjectByType<HudController>().State.SetTown(true); // the peoples' panels stand in the town drawer
            yield return null; yield return null;
            Assert.IsNotNull(panel);
            yield return Until(() => LatticeHud.LastText.Length > 0, 5f);
            Assert.AreEqual(DisplayStyle.Flex, panel.resolvedStyle.display);
            StringAssert.StartsWith("No Spires yet", LatticeHud.LastText);
            StringAssert.Contains(d.lattice.spire.costGold + "g", root.Q<Button>("lattice-raise").text);
            StringAssert.Contains("open", LatticeText.RecallCard(s, d, me).AllText());

            // The pick: far off it says why not; the first Spire closes nothing; the third says it closes a triangle.
            var view = LatticeView.Instance;
            view.Begin(LatticeView.Pick.Spire);
            view.Ask(m, new TilePos(s.Map.Width / 2, s.Map.Height / 2));
            yield return null; yield return null;
            StringAssert.StartsWith("Too far", LatticeHud.LastReason);
            var hall = s.Map.TownHalls[me];
            var spires = new List<TilePos>();
            foreach (var way in new[] { new Vector2Int(-3, -3), new Vector2Int(6, -1), new Vector2Int(1, 7) })
            {
                var want = new TilePos(hall.X + way.x, hall.Y + way.y);
                TilePos best = default; int bestD = int.MaxValue;
                for (int y = want.Y - 4; y <= want.Y + 4; y++)
                    for (int x = want.X - 4; x <= want.X + 4; x++)
                    {
                        var t = new TilePos(x, y);
                        int dist = (x - want.X) * (x - want.X) + (y - want.Y) * (y - want.Y);
                        if (dist >= bestD || Lattice.CheckSpire(s, d, me, t) != LatticeResult.Ok) continue;
                        if (spires.Any(o => !Lattice.Linked(d.lattice, o, t))) continue;
                        best = t; bestD = dist;
                    }
                Assert.Less(bestD, int.MaxValue, "ground for a Spire");
                view.Begin(LatticeView.Pick.Spire);
                view.Ask(m, best);
                Assert.AreEqual("", view.Reason);
                if (spires.Count == 2)
                {
                    StringAssert.Contains("closes a triangle", view.Note);
                    rts.LookAt(Town(), 22f);
                    yield return HudShot("1-third-spire-pick");
                }
                view.Send();
                Assert.AreEqual(LatticeView.Pick.None, view.Mode);
                runner.DebugFastForward(d.lattice.spire.buildTicks + 4);
                spires.Add(best);
            }
            Assert.AreEqual(3, Lattice.Spires(s, d, me).Count);
            Assert.AreEqual(1, Lattice.Triangles(s, d, me));
            yield return Until(() => LatticeHud.LastText.Contains("Closed: +"), 5f);
            StringAssert.Contains("Closed: +" + Lattice.GoldPerMinute(s, d, me) + " gold a minute", LatticeHud.LastText);
            yield return null; yield return null;
            Assert.AreEqual(3, view.LinksDrawn);
            Assert.AreEqual(Lattice.TilesInside(s, d, me), view.TilesDrawn, "the ground inside is tinted");
            TextFloor(panel);

            // A town round it, so the picture shows the people's buildings; then a tower inside falls.
            int house = DefIndex.Building(d, "house");
            foreach (var id in new[] { "house", "smithy", "house", "watchtower", "saloon" }) Add(me, id, FindTile(t => Placement.Validate(s, d, me, house, t) == PlacementResult.Ok, 1));
            runner.DebugFastForward(2);
            rts.LookAt(Town(), 22f);
            yield return HudShot("2-closed-town");
            rts.LookAt(Town(), 12f);
            yield return HudShot("3-town-close");
            int tower = DefIndex.Building(d, "watchtower");
            var place = FindTile(t => Lattice.Covers(s, d, me, t.X, t.Y) && Placement.Validate(s, d, me, house, t) == PlacementResult.Ok, 1);
            Add(me, "watchtower", place).Hp = 0;
            runner.DebugFastForward(2);
            yield return Until(() => LatticeHud.LastText.Contains("fallen inside"), 5f);
            StringAssert.Contains("1 tower has fallen inside", LatticeHud.LastText);
            view.Begin(LatticeView.Pick.Recall);
            view.Ask(m, new TilePos(hall.X + 1, hall.Y + 1));
            StringAssert.Contains("No tower of yours", view.Reason);
            view.Ask(m, place);
            Assert.AreEqual("", view.Reason);
            yield return null; yield return null;
            Assert.AreEqual(view.Note, LatticeHud.LastReason);
            StringAssert.Contains(d.buildings[tower].name, view.Note);
            yield return HudShot("4-recall-pick");
            view.Send();
            runner.DebugFastForward(3);
            Assert.AreEqual(1, s.Lattice.Echoes.Count, "the echo stands");
            yield return null; yield return null;
            yield return HudShot("5-echo");
            yield return Until(() => root.Q<Button>("lattice-recall").text.Contains(":"), 5f);

            // The Sweep: five enemy fighters on the lane by a Spire; the beam passes and they are ours, figures and all.
            view.Begin(LatticeView.Pick.Sweep);
            var onLane = SupplyLine.PointAlong(s, me, 0, 14 * Geo.Tile, out _);
            var spot = new TilePos(onLane.X / Geo.Tile, onLane.Y / Geo.Tile);
            view.Ask(m, spot);
            Assert.AreEqual("", view.Reason);
            var foes = new List<Unit>();
            int foeDef = DefIndex.Unit(d, "deputy");
            for (int i = 0; i < 5; i++)
            {
                var u = new Unit { Id = s.NextEntityId++, Owner = 1 - me, Def = foeDef, Slot = i, Pos = At(spot, i), Hp = 100000, MaxHp = 100000, Damage = 1, CooldownTicks = 10, PlainMaxHp = 100000, PlainDamage = 1, Star = 1 };
                s.Units.Add(u); foes.Add(u); s.Players[1 - me].SlotUnitId[i] = u.Id;
            }
            runner.DebugFastForward(1);
            yield return null; yield return null;
            var units = Object.FindAnyObjectByType<UnitViews>();
            Assert.IsTrue(units.TryGet(foes[0].Id, out var before));
            Assert.AreEqual(1 - me, before.Owner);
            rts.LookAt(new Vector3(spot.X, 0, spot.Y), 14f);
            view.Send();
            Hold(foes, spot, d.lattice.sweepWarningTicks + d.lattice.sweepTicks / 2 - 4);
            yield return null; yield return null;
            Assert.AreEqual(1, view.BeamsDrawn);
            yield return HudShot("6-sweep-beam");
            Hold(foes, spot, d.lattice.sweepTicks / 2);
            yield return null; yield return null; yield return null;
            Assert.Greater(s.Lattice.Turned.Count, 0, "fighters turned");
            Assert.Greater(view.TurnedDrawn, 0, "and are ringed");
            int id0 = s.Lattice.Turned[0].UnitId;
            Assert.IsTrue(units.TryGet(id0, out var after));
            Assert.AreEqual(me, after.Owner, "the figure wears its new side's colour");
            yield return HudShot("7-swept");
            TextFloor(panel);

            // One Spire down opens it all again.
            Lattice.Spires(s, d, me)[0].Hp = 0;
            runner.DebugFastForward(2);
            yield return Until(() => LatticeHud.LastText.Contains("Open:"), 5f);
            StringAssert.Contains("Open:", LatticeHud.LastText);
            yield return null; yield return null;
            Assert.AreEqual(0, view.TilesDrawn);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator AMatchWithoutThemShowsNoneOfIt()
        {
            yield return Start("human", "human");
            runner.DebugFastForward(50);
            yield return null; yield return null;
            Assert.AreEqual(DisplayStyle.None, root.Q(LatticeHud.PanelName).resolvedStyle.display);
            Assert.AreEqual(0, LatticeView.Instance.TilesDrawn + LatticeView.Instance.LinksDrawn);
        }

        // The looks, close up: their buildings against the human ones, the Spire and an echo, and the figures.
        [UnityTest, Timeout(300000)]
        public IEnumerator TheirTownAndFiguresCloseUp()
        {
            yield return Start("human", "human");
            runner.Paused = true;
            PlaceholderModels.SetRaces(new[] { Race, Race });
            var camGo = new GameObject("Look camera");
            var cam = camGo.AddComponent<Camera>();
            cam.CopyFrom(Camera.main);
            cam.enabled = false;
            var rt = new RenderTexture(1600, 900, 24);
            string[] kinds = { "townhall", "house", "smithy", "saloon", "sheriff", "watchtower", "gatlingtower", "outertower", "innertower", "farm", "windmill", "latticespire", "echo_watchtower", "echo_outertower" };
            string[] people = { "deputy", "gunslinger", "rider", "sparker", "marshal" };
            var at = new Vector3(-400f, 0f, -400f);
            var made = new List<GameObject>();
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.position = at + Vector3.down * 0.01f; floor.transform.localScale = Vector3.one * 8f;
            floor.GetComponent<Renderer>().material.color = new Color(0.62f, 0.48f, 0.34f);
            made.Add(floor);
            for (int owner = 0; owner < 2; owner++)
            {
                var row = new List<GameObject>();
                for (int i = 0; i < kinds.Length; i++)
                {
                    var go = PlaceholderModels.Building(kinds[i], owner, FactionLook.Compact);
                    go.transform.position = at + new Vector3((i % 7 - 3) * 3.7f, 0f, i < 7 ? 2.4f : -2.2f);
                    row.Add(go);
                    Assert.Greater(go.GetComponent<ModelParts>().Height, 0.3f, kinds[i]);
                }
                yield return null;
                Shoot(cam, rt, at + new Vector3(0f, 15f, -17f), at + new Vector3(0f, 0.6f, 0.4f), 45f, "look-buildings-" + owner);
                Shoot(cam, rt, at + new Vector3(-8.5f, 6.5f, -7f), at + new Vector3(-7.5f, 1.3f, 2.4f), 45f, "look-hall-" + owner);
                Shoot(cam, rt, at + new Vector3(3.5f, 4.5f, -9f), at + new Vector3(3.7f, 0.8f, -2.2f), 45f, "look-spire-echo-" + owner);
                foreach (var go in row) Object.DestroyImmediate(go);
            }
            int n = 0;
            for (int i = 0; i < people.Length; i++)
            {
                for (int owner = 0; owner < 2; owner++)
                {
                    var go = PlaceholderModels.Unit(people[i], owner);
                    go.transform.position = at + new Vector3((n - 4.5f) * 1.3f, 0f, 0f);
                    go.transform.rotation = Quaternion.Euler(0f, 180f + (owner == 0 ? 25f : -25f), 0f);
                    made.Add(go); n++;
                }
            }
            Assert.Greater(n, 3, "figures to look at");
            yield return null;
            Shoot(cam, rt, at + new Vector3(0f, 2.6f, -6f), at + new Vector3(0f, 0.7f, 0f), 50f, "look-figures");
            Shoot(cam, rt, at + new Vector3(-4.6f, 1.9f, -3f), at + new Vector3(-4f, 0.8f, 0f), 45f, "look-figures-close");
            foreach (var go in made) Object.Destroy(go);
            Object.Destroy(camGo);
            rt.Release(); Object.Destroy(rt);
        }

        static void Shoot(Camera cam, RenderTexture rt, Vector3 from, Vector3 to, float fov, string name)
        {
            cam.transform.position = from; cam.transform.LookAt(to); cam.fieldOfView = fov;
            cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
            var t = Read(rt);
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(Path.Combine(Folder, name + ".png"), t.EncodeToPNG());
            Object.Destroy(t);
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator TheirPosterIsLockedUntilTheCampaignWakesThem()
        {
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            bool had = RaceUnlocks.Unlocked(Race);
            RaceUnlocks.Forget(Race);
            try
            {
                yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
                yield return null; yield return null;
                var menu = Object.FindAnyObjectByType<MainMenu>();
                var page = menu.GetComponent<UIDocument>().rootVisualElement;
                menu.NewGame();
                yield return null;
                menu.NextStep();
                yield return null;
                Assert.IsNotNull(page.Q("race-locked-" + Race), "asleep, and says so");
                menu.PickRace(Race);
                Assert.AreNotEqual(Race, menu.PlayerRace);
                yield return HudShot("poster-locked");
                Assert.IsTrue(RaceUnlocks.Unlock(Race));
                menu.PickRace(Race);
                yield return null; yield return null;
                Assert.AreEqual(Race, menu.PlayerRace);
                Assert.IsNull(page.Q("race-locked-" + Race));
                Assert.IsNotNull(page.Q("rival-race-" + Race), "and can be the rival");
                TextFloor(page.Q("race-" + Race));
                var scroll = page.Q("race-" + Race).GetFirstAncestorOfType<ScrollView>();
                if (scroll != null) scroll.ScrollTo(page.Q("race-" + Race));
                yield return HudShot("poster");
            }
            finally { if (!had) RaceUnlocks.Forget(Race); }
        }
    }
}
