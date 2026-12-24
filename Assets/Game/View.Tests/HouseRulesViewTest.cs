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
    // House rules: picked on the skirmish setup (none to start with), carried into the match, and shown there: the row,
    // the sack a fallen hero leaves, the Wanted bill, the free upgrade's price, the night. With
    // AOV_HOUSERULES_SHOTS=<folder> (or by default ~/.cache/age-of-villages/houserules-shots) each is written as a PNG.
    public class HouseRulesViewTest
    {
        const string All = "gold_rush+bounty_board+eclipse";
        static readonly string[] SetupKeys = { SkirmishSetup.HouseRulesKey, SkirmishSetup.WeatherKey, SkirmishSetup.WeatherForKey, SkirmishSetup.RaceKey, SkirmishSetup.RivalRaceKey };
        readonly System.Collections.Generic.Dictionary<string, string> kept = new System.Collections.Generic.Dictionary<string, string>();

        [SetUp]
        public void ForgetSetupPicks()
        {
            kept.Clear();
            foreach (var key in SetupKeys)
            {
                if (PlayerPrefs.HasKey(key)) kept[key] = PlayerPrefs.GetString(key);
                PlayerPrefs.DeleteKey(key);
            }
        }

        [TearDown]
        public void PutThingsBack()
        {
            foreach (var key in SetupKeys)
                if (kept.TryGetValue(key, out string was)) PlayerPrefs.SetString(key, was); else PlayerPrefs.DeleteKey(key);
            typeof(SkirmishSetup).GetProperty("Last").SetValue(null, null);
            MatchRunner.StartLayout = null; MatchRunner.StartSeed = null; MatchRunner.PinComps = null;
        }

        static string Folder
        {
            get
            {
                var f = System.Environment.GetEnvironmentVariable("AOV_HOUSERULES_SHOTS");
                return !string.IsNullOrEmpty(f) ? f : Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), ".cache/age-of-villages/houserules-shots");
            }
        }

        // The panel over the world (the menu: over black) at this size.
        static IEnumerator Shot(UIDocument doc, string name, int w, int h, bool world)
        {
            var settings = doc.panelSettings;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            settings.targetTexture = rt; settings.clearColor = true; settings.colorClearValue = new Color(0f, 0f, 0f, 0f);
            for (int f = 0; f < 6; f++) yield return null;
            var top = Read(rt, w, h);
            if (world)
            {
                var cam = Camera.main;
                var ground = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
                var before = cam.targetTexture;
                cam.targetTexture = ground; cam.Render(); cam.targetTexture = before;
                var under = Read(ground, w, h);
                var a = under.GetPixels32(); var b = top.GetPixels32();
                for (int i = 0; i < a.Length; i++)
                {
                    float k = 1f - b[i].a / 255f;
                    b[i] = new Color32((byte)Mathf.Min(255f, b[i].r + a[i].r * k), (byte)Mathf.Min(255f, b[i].g + a[i].g * k), (byte)Mathf.Min(255f, b[i].b + a[i].b * k), 255);
                }
                top.SetPixels32(b); top.Apply();
                Object.Destroy(under); ground.Release(); Object.Destroy(ground);
            }
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(Path.Combine(Folder, name + "-" + w + "x" + h + ".png"), top.EncodeToPNG());
            Object.Destroy(top);
            settings.targetTexture = null; settings.clearColor = false;
            yield return null;
            rt.Release(); Object.Destroy(rt);
        }

        // The world alone, as the camera sees it.
        static IEnumerator WorldShot(string name)
        {
            yield return null;
            var cam = Camera.main;
            var rt = new RenderTexture(1366, 768, 24, RenderTextureFormat.ARGB32);
            var before = cam.targetTexture;
            cam.targetTexture = rt; cam.Render(); cam.targetTexture = before;
            var t = Read(rt, 1366, 768);
            File.WriteAllBytes(Path.Combine(Folder, name + ".png"), t.EncodeToPNG());
            Object.Destroy(t); rt.Release(); Object.Destroy(rt);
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

        static void InsideParent(VisualElement e, string where)
        {
            var r = e.worldBound; var p = e.parent.worldBound;
            Assert.LessOrEqual(r.yMax, p.yMax + 1f, e.name + " runs out of its column " + where);
        }

        [Test]
        public void TheLanLineCarriesTheRulesAndAnOldLineHasNone()
        {
            var line = new LanSetup { Layout = MapLayout.Badlands, Seed = 4, HouseRules = All }.Write();
            Assert.AreEqual(All, LanSetup.Parse(line).HouseRules);
            Assert.AreEqual("", LanSetup.Parse(string.Join(",", line.Split(','), 0, 8)).HouseRules);
        }

        [UnityTest, Timeout(400000)]
        public IEnumerator TheRulesArePickedOnTheSetupAndShowInTheMatch()
        {
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return null;
            yield return null;
            var menu = Object.FindAnyObjectByType<MainMenu>();
            var doc = menu.GetComponent<UIDocument>();
            var root = doc.rootVisualElement;
            menu.NewGame();
            yield return null;
            Assert.AreEqual("", menu.HouseRulePick, "none to start with");
            Assert.AreEqual("None", root.Q<Label>("summary-rules").text);
            Assert.IsTrue(root.Q<Button>("rule-none").ClassListContains("fe-seg--on"));
            yield return Shot(doc, "setup-none", 1366, 768, false);
            menu.ToggleHouseRule("eclipse");
            menu.ToggleHouseRule("gold_rush");
            yield return null;
            Assert.AreEqual("gold_rush+eclipse", menu.HouseRulePick);
            Assert.AreEqual("Gold Rush, Eclipse", root.Q<Label>("summary-rules").text);
            menu.ToggleHouseRule("bounty_board");
            yield return null;
            yield return Shot(doc, "setup-all", 1366, 768, false);
            yield return Shot(doc, "setup-all", 1920, 1080, false);
            foreach (var l in MainMenu.Layouts())
            {
                menu.PickMap(l); // each map comes with its own weather
                yield return null; yield return null;
                InsideParent(root.Q("rules-row"), "on " + l + " in " + menu.Weather);
            }
            menu.PickMap(MapLayout.Badlands);
            menu.ToggleHouseRule("");
            Assert.AreEqual("", menu.HouseRulePick, "None takes them all off");
            foreach (var id in All.Split('+')) menu.ToggleHouseRule(id);
            menu.StartMatch();

            MatchRunner runner = null;
            float giveUp = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < giveUp && (runner == null || runner.Match == null)) { yield return null; runner = Object.FindAnyObjectByType<MatchRunner>(); }
            Assert.IsNotNull(runner);
            Assert.AreEqual(All, runner.Session.HouseRules, "the pick reaches the match");
            var s = runner.Match.State; var d = runner.Match.Defs;
            int me = runner.HumanPlayer;
            var hud = Object.FindAnyObjectByType<HudController>();
            var hudDoc = hud.GetComponent<UIDocument>();
            var rig = Object.FindAnyObjectByType<RtsCamera>();
            yield return SimWait.Ticks(runner, 3);
            Assert.AreSame(MapSky.Night, Object.FindAnyObjectByType<Atmosphere>().Sky);
            var row = hud.Root.Q(HouseRulesHud.RowName);
            hud.State.SetTown(true); // match screen redesign: the row stands in the town drawer
            yield return null; yield return null;
            Assert.IsTrue(HudOverlapTest.Shown(row));
            StringAssert.Contains("Next bounty", HouseRulesHud.LastLine);
            yield return Shot(hudDoc, "match-night-town", 1366, 768, true);

            runner.DebugFastForward(d.houseRules.bounty.firstTick - s.Tick + 2);
            yield return SimWait.Ticks(runner, 3);
            int wanted = BountyBoard.Marked(s, 1 - me), ours = BountyBoard.Marked(s, me);
            Assert.GreaterOrEqual(wanted, 0); Assert.GreaterOrEqual(ours, 0);
            StringAssert.Contains("|Wanted: ", HouseRulesHud.LastLine);
            StringAssert.Contains("|Guard: ", HouseRulesHud.LastLine);
            StringAssert.StartsWith("Wanted", HouseRulesHud.LastAnnounced);
            var prey = HeroSystem.HeroUnit(s, s.Heroes[wanted]);
            Assert.IsNotNull(prey);
            rig.LookAt(WorldSpace.FromMilli(prey.Pos), 14f);
            yield return null; yield return null;
            Assert.IsTrue(Object.FindObjectsByType<HeroBars>().Any(b => b.Wanted), "the bill hangs over the hero");
            yield return Shot(hudDoc, "match-wanted", 1366, 768, true);
            yield return WorldShot("world-wanted");

            // The wanted hero falls to one of ours: a sack on the ground, a free upgrade for the town.
            var t = TeamSystem.Of(s, s.Heroes[wanted]);
            t.HitTick = Enumerable.Repeat(-1, s.Heroes.Length).ToArray();
            t.HitTick[ours] = s.Tick;
            s.Heroes[wanted].Purse = 400000;
            var fell = prey.Pos;
            prey.Hp = 0;
            yield return SimWait.Ticks(runner, 4);
            Assert.AreEqual(1, BountyBoard.FreeSteps(s, me));
            Assert.GreaterOrEqual(s.HouseRules.Sacks.Count + s.HouseRules.Errands.Count, 1);
            Assert.AreEqual("Bounty claimed", HouseRulesHud.LastAnnounced);
            StringAssert.Contains("Next upgrade free", HouseRulesHud.LastLine);
            StringAssert.Contains("Free: paid by the bounty", GameCards.ForTier(s, d, me).AllText());
            if (s.HouseRules.Sacks.Count > 0) Assert.AreEqual(s.HouseRules.Sacks.Count, Object.FindAnyObjectByType<HouseRulesView>().SacksShown);
            rig.LookAt(WorldSpace.FromMilli(fell), 12f);
            yield return null; yield return null;
            yield return Shot(hudDoc, "match-sack", 1366, 768, true);
            yield return Shot(hudDoc, "match-sack", 1920, 1080, true);
            yield return WorldShot("world-sack");

            // The row is on screen, its text whole and clear of its neighbours.
            var bounds = row.worldBound; var screen = hud.Root.panel.visualTree.layout;
            Assert.LessOrEqual(bounds.xMax, screen.width);
            foreach (var l in row.Query<Label>().ToList())
                if (HudOverlapTest.Shown(l)) Assert.GreaterOrEqual(l.resolvedStyle.fontSize, 12.9f);
            foreach (var name in new[] { "resource-dock", "stats-toggle", "team-column", "army-column", "score-header", "peoples-row", "weather-readout", "objective-readout" })
            {
                var other = hud.Root.Q(name);
                if (other == null || !HudOverlapTest.Shown(other)) continue;
                var o = other.worldBound;
                Assert.IsFalse(new Rect(bounds.x + 1, bounds.y + 1, bounds.width - 2, bounds.height - 2).Overlaps(new Rect(o.x + 1, o.y + 1, o.width - 2, o.height - 2)), "the row " + bounds + " lies over " + name + " " + o);
            }
        }

        [UnityTest, Timeout(400000)]
        public IEnumerator TheCoreGamePlaysAndItsTrailIsPickedOnTheCard()
        {
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return null; yield return null;
            var menu = Object.FindAnyObjectByType<MainMenu>();
            menu.NewGame();
            yield return null;
            menu.PickMap(MapLayout.Badlands);
            menu.ToggleHouseRule("stream");
            yield return null; yield return null;
            var menuDoc = menu.GetComponent<UIDocument>();
            InsideParent(menuDoc.rootVisualElement.Q("rules-row"), "with the core game");
            yield return Shot(menuDoc, "core-setup", 1366, 768, false);
            menu.StartMatch();
            MatchRunner runner = null;
            float giveUp = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < giveUp && (runner == null || runner.Match == null)) { yield return null; runner = Object.FindAnyObjectByType<MatchRunner>(); }
            Assert.AreEqual("stream", runner.Session.HouseRules);
            var s = runner.Match.State; int me = runner.HumanPlayer;
            var hud = Object.FindAnyObjectByType<HudController>();
            var hudDoc = hud.GetComponent<UIDocument>();
            var rig = Object.FindAnyObjectByType<RtsCamera>();
            yield return SimWait.Ticks(runner, 3);
            Assert.AreEqual(DisplayStyle.None, hud.Root.Q("wave-timer").resolvedStyle.display, "no wave clock");
            Object.FindAnyObjectByType<BoardPanel>().SetOpen(true);
            Assert.IsFalse(Object.FindAnyObjectByType<BoardPanel>().Open, "no board");
            Assert.IsNull(runner.Session.Objective, "no big fights");
            Assert.IsFalse(runner.Session.Hand, "no powers");
            for (int f = 0; f < 6; f++) yield return null;
            // The core screen (owner, 23 Dec): the next step is a line in the one message list, not a box under the score.
            string step = hud.Root.Q<Label>("next-step-text").text;
            Assert.IsTrue(EventFeed.Current.Log, "the core game's list is a log");
            Assert.IsTrue(Enumerable.Range(0, EventFeed.Current.Count).Any(i => EventFeed.Current.TextOf(i) == step), "the next step is said from the start: " + step);
            Assert.IsFalse(HudOverlapTest.Shown(hud.Root.Q(StreamHud.RowName)), "not under the score");
            Assert.IsFalse(HudOverlapTest.Shown(hud.Root.Q("team-calls")), "no team calls in the core game (Push here, Fall back, Take the boss, Guard here)");
            foreach (var call in new[] { "call-push", "call-back", "call-boss", "call-guard" }) Assert.IsFalse(HudOverlapTest.Shown(hud.Root.Q(call)), call);
            StringAssert.Contains("free", hud.Root.Q<Label>("next-step-text").text);
            yield return Shot(hudDoc, "core-start", 1366, 768, true);
            var bar = hud.BuildBar;
            foreach (int def in bar.ButtonDefs) Assert.IsTrue(AgeOfVillages.Sim.Stream.Offered(s, runner.Match.Defs, def), runner.Match.Defs.buildings[def].id);
            bar.SelectTab(2);
            for (int f = 0; f < 40; f++) yield return null;
            yield return Shot(hudDoc, "core-soldiers", 1920, 1080, true);
            bar.SelectTab(4);
            for (int f = 0; f < 40; f++) yield return null;
            yield return Shot(hudDoc, "core-support", 1366, 768, true);
            bar.SelectTab(0);

            runner.DebugBotPlaysHuman = true;
            runner.DebugFastForward(6000);
            runner.DebugBotPlaysHuman = false;
            yield return SimWait.Ticks(runner, 3);
            var post = s.HouseRules.Posts.First(p => s.Buildings.Any(b => b.Id == p.Building && b.Owner == me && b.Complete));
            var home = s.Buildings.First(b => b.Id == post.Building);
            rig.LookAt(WorldSpace.FromMilli(Geo.TileCenter(home.Origin)), 18f);
            Object.FindAnyObjectByType<PlacementController>().Select(home.Id);
            for (int f = 0; f < 12; f++) yield return null;
            int other = (post.Lane + 1) % 3;
            var button = hud.Root.Q<Button>("send-lane-" + other);
            Assert.IsNotNull(button, "the trail buttons stand on the card");
            Assert.IsTrue(HudOverlapTest.Shown(button));
            Assert.IsNotNull(hud.Root.Q<Button>("send-all"));
            Assert.IsTrue(HudOverlapTest.Shown(hud.Root.Q<Button>("send-split")), "or down all of them");
            // The build board took the soldiers' stat research (owner, 24 Dec): only the University has upgrades now.
            Assert.IsFalse(hud.Root.Query<Button>().ToList().Any(x => x.name.StartsWith("upgrade-") && HudOverlapTest.Shown(x)), "no stat research on a soldier building");
            Assert.IsFalse(hud.Root.Query(className: "action-group__caption").ToList().Any(x => x is Label l && l.text == "Upgrades" && HudOverlapTest.Shown(x)), "and no empty Upgrades row");
            yield return Shot(hudDoc, "core-card", 1366, 768, true);
            yield return Shot(hudDoc, "core-card", 1920, 1080, true);
            using (var e = NavigationSubmitEvent.GetPooled()) { e.target = button; button.SendEvent(e); }
            yield return SimWait.Ticks(runner, 3);
            Assert.AreEqual(other, post.Lane, "pressing it sends the soldiers there");

            // Only the electric buildings need a Generator: an unpowered Tesla Workshop's card says why it sends nothing.
            {
                var dd = runner.Match.Defs;
                int tesla = DefIndex.Building(dd, "teslaworkshop");
                s.Players[me].Wood = s.Players[me].Gold = 5000000;
                var gens = s.Buildings.Where(b => b.Owner == me && dd.buildings[b.Def].powerRadius > 0).ToList();
                var hallAt = s.Map.TownHalls[me];
                TilePos site = default; bool found = false;
                for (int r = 3; r < 20 && !found; r++)
                    for (int y = -r; y <= r && !found; y++)
                        for (int x = -r; x <= r && !found; x++)
                        {
                            var at = new TilePos(hallAt.X + x, hallAt.Y + y);
                            if (gens.Any(g => System.Math.Abs(at.X - g.Origin.X) <= dd.buildings[g.Def].powerRadius + 4 && System.Math.Abs(at.Y - g.Origin.Y) <= dd.buildings[g.Def].powerRadius + 4)) continue;
                            if (Placement.Validate(s, dd, me, tesla, at) == PlacementResult.Ok) { site = at; found = true; }
                        }
                Building unpowered = null;
                if (found)
                {
                    runner.Enqueue(new PlaceBuilding { Player = me, Def = tesla, Origin = site });
                    yield return SimWait.Ticks(runner, 2);
                    unpowered = s.Buildings.FirstOrDefault(b => b.Owner == me && b.Def == tesla && b.Origin.X == site.X && b.Origin.Y == site.Y);
                    if (unpowered != null)
                    {
                        unpowered.BuildProgress = dd.buildings[tesla].buildTicks; unpowered.Complete = true; unpowered.Hp = dd.buildings[tesla].hp;
                        s.Builders[me].Queue.RemoveAll(o => o.BuildingId == unpowered.Id);
                    }
                }
                bool cold = unpowered == null; // no room or at the cap: an electric building of ours with the Generators out of wood
                if (cold) unpowered = s.Buildings.First(b => b.Owner == me && b.Complete && dd.buildings[b.Def].requiresPower);
                for (int i = 0; i < 40 && !(unpowered.Complete && !unpowered.Powered); i++)
                {
                    if (cold) s.Players[me].Wood = 0;
                    yield return SimWait.Ticks(runner, 1);
                }
                Debug.Log("unpowered test building " + dd.buildings[unpowered.Def].id + " complete " + unpowered.Complete + " powered " + unpowered.Powered + " progress " + unpowered.BuildProgress + " cold " + cold + " site " + found);
                Assert.IsTrue(unpowered.Complete && !unpowered.Powered, "an unpowered electric building (cold: " + cold + ")");
                rig.LookAt(WorldSpace.FromMilli(Geo.TileCenter(unpowered.Origin)), 18f);
                Object.FindAnyObjectByType<PlacementController>().Select(unpowered.Id);
                for (int f = 0; f < 12; f++) yield return null;
                var powerLine = hud.Root.Q<Label>("info-power");
                Debug.Log("unpowered " + dd.buildings[unpowered.Def].id + " card: " + powerLine.text);
                Assert.IsTrue(powerLine.text == "No Generator near" || powerLine.text == "Generator idle", "the card says why it sends nothing: " + powerLine.text);
                Debug.Log("next step with it unpowered: " + hud.Root.Q<Label>("next-step-text").text);
                yield return Shot(hudDoc, "core-tesla-unpowered", 1366, 768, true);
                s.Players[me].Wood = 5000000;
            }

            // What the monsters leave, and one of every soldier side by side.
            s.HouseRules.Spoils[me].Stock[2] = 1;
            s.HouseRules.Spoils[me].Brew = -1; // whatever the computer brewed for us while it played
            foreach (var h in s.Heroes) if (h.Owner == me) s.HouseRules.BuffOf[h.Index] = -1;
            s.HouseRules.Spoils[me].LegendWon = true;
            var shop = ShopSystem.BuildingOf(s, me);
            Object.FindAnyObjectByType<PlacementController>().Select(shop.Id);
            for (int f = 0; f < 12; f++) yield return null;
            Assert.IsTrue(HudOverlapTest.Shown(hud.Root.Q("shop-by-item")), "one page of items");
            Assert.IsFalse(HudOverlapTest.Shown(hud.Root.Q("shop-view-hero")), "no layout by hero");
            yield return Shot(hudDoc, "core-shop", 1920, 1080, true);
            Assert.IsTrue(ShopSystem.Of(s, me).Auto, "crafts by itself");
            var columns = hud.Root.Q("shop-by-item").GetFirstAncestorOfType<ScrollView>();
            foreach (var size in new[] { new Vector2Int(1366, 768), new Vector2Int(1920, 1080) })
            {
                columns.scrollOffset = Vector2.zero;
                yield return Shot(hudDoc, "core-shop", size.x, size.y, true);
                columns.scrollOffset = new Vector2(0f, 100000f);
                yield return Shot(hudDoc, "core-shop-items", size.x, size.y, true);
            }
            columns.scrollOffset = Vector2.zero;
            int slot = 0;
            while (slot < 4 && StreamSpoils.CheckBrew(s, runner.Match.Defs, me, 2, slot) != SpoilResult.Ok) slot++;
            var brew = hud.Root.Q<Button>("brew-2-" + slot);
            Assert.IsTrue(HudOverlapTest.Shown(brew), "a buff can be given from the shop");
            using (var e = NavigationSubmitEvent.GetPooled()) { e.target = brew; brew.SendEvent(e); }
            yield return SimWait.Ticks(runner, 3);
            Assert.AreEqual(2, s.HouseRules.Spoils[me].Brew);

            Object.FindAnyObjectByType<PlacementController>().Select(0);
            var kinds = runner.Match.Defs.houseRules.stream.kinds;
            var spot = Geo.TileCenter(s.Map.TownHalls[me]);
            for (int k = 0; k < kinds.Count; k++)
                s.Units.Add(new Unit { Id = 800000 + k, Owner = me, Def = DefIndex.Unit(runner.Match.Defs, kinds[k].unit), Slot = 0, Lane = 1, Pos = new Vec2i(spot.X + 9000 + k * 1300, spot.Y + 3000), Hp = 500, MaxHp = 500, Damage = 1, CooldownTicks = 10 });
            yield return SimWait.Ticks(runner, 2);
            rig.LookAt(WorldSpace.FromMilli(new Vec2i(spot.X + 14500, spot.Y + 3000)), 12f);
            for (int f = 0; f < 20; f++) yield return null;
            yield return Shot(hudDoc, "core-kinds", 1920, 1080, true);
            var mine = s.Units.Where(u => u.Owner == me && !u.IsHero).ToList();
            Assert.Greater(mine.Count, 10);
            rig.LookAt(WorldSpace.FromMilli(mine[mine.Count / 2].Pos), 24f);
            for (int f = 0; f < 30; f++) yield return null;
            yield return Shot(hudDoc, "core-fight", 1920, 1080, true);
            Debug.Log("core game soldiers " + mine.Count + " / " + s.Units.Count(u => u.Owner == 1 - me && !u.IsHero));

            // The Red Ghost rises and charges, said across the screen; a hawk circles over our soldiers.
            var said = new List<string>();
            System.Action<MatchEvent> listen = e => said.Add(e.Text);
            MatchEvents.Current.Raised += listen;
            var d = runner.Match.Defs;
            int ghostKind = d.lane.campKinds.FindIndex(k => k.id == d.houseRules.stream.ghost);
            var camp = s.Lane.Camps.First(c => d.lane.campKinds[c.Kind].boss);
            s.Units.RemoveAll(u => u.Owner == Camps.Neutral && u.Slot == System.Array.IndexOf(s.Lane.Camps, camp));
            camp.Kind = ghostKind; camp.Up = false; camp.RespawnTicks = 20; s.HouseRules.GhostCame = true;
            yield return SimWait.Ticks(runner, 25);
            Assert.AreNotEqual(0, s.HouseRules.GhostId, "the Red Ghost has risen");
            s.HouseRules.GhostStill = d.houseRules.stream.ghostChargeTicks - 1;
            yield return SimWait.Ticks(runner, 3);
            Assert.IsTrue(StreamLate.GhostCharges(s), "and charges");
            for (int f = 0; f < 6; f++) yield return null;
            MatchEvents.Current.Raised -= listen;
            Assert.IsTrue(said.Any(x => x.Contains("has risen")), string.Join(" | ", said));
            Assert.IsTrue(said.Any(x => x.Contains("charges")), string.Join(" | ", said));
            yield return Shot(hudDoc, "core-ghost-charges", 1920, 1080, true);
            var ghost = s.Units.First(u => u.Id == s.HouseRules.GhostId);
            var near = new Vec2i(spot.X + 12000, spot.Y + 3000);
            ghost.Pos = near;
            s.HouseRules.Hawks.Insert(0, new Hawk { Owner = me, Food = 600, Pos = near });
            s.HouseRules.Hawks.Insert(0, new Hawk { Owner = me, Food = 600, Pos = new Vec2i(near.X - 3000, near.Y + 1500) });
            yield return SimWait.Ticks(runner, 2);
            rig.LookAt(WorldSpace.FromMilli(near), 14f);
            for (int f = 0; f < 20; f++) yield return null;
            var hawks = runner.GetComponent<HawkView>();
            Assert.IsNotNull(hawks, "hawks are drawn");
            Assert.GreaterOrEqual(hawks.Shown, 1, "a hawk circles in the sky");
            yield return Shot(hudDoc, "core-ghost-hawk", 1920, 1080, true);
        }

        // The core game's camp: a tent where the last tower fell, its flag up while soldiers of ours hold the spot; the log says what it gives.
        [UnityTest, Timeout(300000)]
        public IEnumerator TheCoreGameShowsTheCampWhereATowerFell()
        {
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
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
            var s = runner.Match.State; var d = runner.Match.Defs; int me = runner.HumanPlayer;
            var hudDoc = Object.FindAnyObjectByType<HudController>().GetComponent<UIDocument>();
            yield return SimWait.Ticks(runner, 30);
            var tower = s.Buildings.First(b => b.Owner == 1 - me && b.Lane == 1 && d.buildings[b.Def].laneTier == 1);
            Object.FindAnyObjectByType<RtsCamera>().LookAt(WorldSpace.FromMilli(Geo.TileCenter(tower.Origin)), 18f);
            for (int f = 0; f < 60; f++) yield return null;
            yield return Shot(hudDoc, "core-camp-before", 1366, 768, true);
            tower.Hp = 0;
            yield return SimWait.Ticks(runner, 10);
            var tent = Object.FindAnyObjectByType<HouseRulesView>().GetComponentsInChildren<MeshFilter>().First(x => x.name == "Camp").transform;
            var flag = tent.GetChild(0).gameObject;
            Assert.IsFalse(flag.activeSelf, "nobody holds it yet");
            Assert.IsTrue(Enumerable.Range(0, EventFeed.Current.Count).Any(i => EventFeed.Current.TextOf(i).Contains("hold the spot")), "the log says what it gives");
            var at = Geo.TileCenter(tower.Origin);
            for (int k = 0; k < 6; k++)
                s.Units.Add(new Unit { Id = 830000 + k, Owner = me, Def = DefIndex.Unit(d, "deputy"), Slot = 0, Lane = 1, Pos = new Vec2i(at.X - 3000 + k * 1200, at.Y - 2500), Hp = 50000, MaxHp = 50000, Damage = 1, CooldownTicks = 10, StunTicks = 1000 });
            yield return SimWait.Ticks(runner, 80);
            Assert.IsTrue(flag.activeSelf, "its flag is up");
            Assert.IsTrue(Enumerable.Range(0, EventFeed.Current.Count).Any(i => EventFeed.Current.TextOf(i).Contains("start there now")), "the log says it is won");
            for (int f = 0; f < 60; f++) yield return null;
            yield return Shot(hudDoc, "core-camp-after", 1366, 768, true);
            s.Units.RemoveAll(u => u.Id >= 830000 && u.Id < 830006);
            yield return SimWait.Ticks(runner, 80);
            Assert.IsFalse(flag.activeSelf, "and down again");
            Assert.IsTrue(Enumerable.Range(0, EventFeed.Current.Count).Any(i => EventFeed.Current.TextOf(i).Contains("start at home again")), "the log says it is lost");
        }

        // The core game's heroes: the second ability bursts over a crowd of enemy soldiers, the hero's card names it, and
        // a charge of our own lies marked on the ground until an enemy steps on it.
        [UnityTest, Timeout(300000)]
        public IEnumerator TheCoreGamePlaysAHerosAreaAttack()
        {
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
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
            var s = runner.Match.State; var d = runner.Match.Defs; int me = runner.HumanPlayer;
            var hud = Object.FindAnyObjectByType<HudController>();
            var hudDoc = hud.GetComponent<UIDocument>();
            var rig = Object.FindAnyObjectByType<RtsCamera>();
            yield return SimWait.Ticks(runner, 30);
            var h = s.Heroes.First(x => x.Owner == me && x.Slot == 0);
            var area = StreamHeroes.AreaOf(d, h.Def);
            Assert.IsNotNull(area);
            for (int f = 0; f < 10; f++) yield return null;
            StringAssert.Contains(area.name, hud.Root.Q<Label>("hero-ability-name").text, "the card names the second ability");
            // The hero's sheet open with the longest pair of names any hero has: nothing cut off or over the state.
            hud.State.SetHero(true);
            for (int f = 0; f < 6; f++) yield return null;
            var abilityName = hud.Root.Q<Label>("hero-ability-name");
            string longest = abilityName.text;
            foreach (var hd in d.heroes)
            {
                var ar = StreamHeroes.AreaOf(d, d.heroes.IndexOf(hd));
                string pair = (hd.ability != null ? hd.ability.name + " · " : "") + (ar != null ? ar.name : "");
                if (ar != null && pair.Length > longest.Length) longest = pair;
            }
            abilityName.text = longest;
            yield return Shot(hudDoc, "core-hero-panel", 1366, 768, true);
            yield return Shot(hudDoc, "core-hero-panel", 1920, 1080, true);
            var heroRt = new RenderTexture(1366, 768, 24);
            hudDoc.panelSettings.targetTexture = heroRt;
            for (int f = 0; f < 4; f++) yield return null;
            var nameBox = abilityName.worldBound; var stateBox = hud.Root.Q("hero-ability-state").worldBound;
            var words = abilityName.parent.parent.worldBound;
            Debug.Log("core game ability name '" + longest + "' at " + nameBox + ", state at " + stateBox + ", words " + words);
            Assert.LessOrEqual(nameBox.xMax, words.xMax + 1f, "the ability names run out of the sheet");
            Assert.LessOrEqual(nameBox.xMax, stateBox.xMin + 1f, "the ability names run over its state");
            Assert.GreaterOrEqual(abilityName.MeasureTextSize(longest, nameBox.width, VisualElement.MeasureMode.AtMost, 0f, VisualElement.MeasureMode.Undefined).y, 1f);
            Assert.LessOrEqual(abilityName.MeasureTextSize(longest, nameBox.width, VisualElement.MeasureMode.AtMost, 0f, VisualElement.MeasureMode.Undefined).y, nameBox.height + 1f, "the ability names are cut off");
            hudDoc.panelSettings.targetTexture = null;
            yield return null;
            heroRt.Release(); Object.Destroy(heroRt);
            hud.State.SetHero(false);

            var lane = s.Map.Lanes[1].Waypoints;
            var spot = Geo.TileCenter(lane[lane.Length / 3]);
            int soldier = DefIndex.Unit(d, "deputy");
            int seen = s.HouseRules.Total;
            bool cast = false;
            for (int tries = 0; tries < 60 && !cast; tries++)
            {
                var hu = HeroSystem.HeroUnit(s, h);
                if (hu == null) { yield return SimWait.Ticks(runner, 1); continue; }
                if (tries == 0 || tries % 10 == 0)
                {
                    hu.Pos = spot;
                    s.Units.RemoveAll(u => !u.IsHero && u.Owner == 1 - me && u.Id >= 810000);
                    for (int k = 0; k < 8; k++)
                        s.Units.Add(new Unit { Id = 810000 + tries * 10 + k, Owner = 1 - me, Def = soldier, Slot = 0, Lane = 1, Pos = new Vec2i(spot.X + 2500 + (k % 4) * 500, spot.Y + (k / 4) * 600 - 300), Hp = 400, MaxHp = 400, Damage = 1, CooldownTicks = 10 });
                    rig.LookAt(WorldSpace.FromMilli(new Vec2i(spot.X + 2000, spot.Y)), 16f);
                }
                yield return SimWait.Ticks(runner, 1);
                for (; seen < s.HouseRules.Total; seen++)
                {
                    var e = s.HouseRules.Events[seen - s.HouseRules.Dropped];
                    if (e.Kind == HouseRuleEventKind.HeroArea && e.Hero == h.Index) cast = true;
                }
            }
            Assert.IsTrue(cast, area.name + " was cast on the crowd");
            yield return null; yield return null;
            yield return Shot(hudDoc, "core-area-" + area.look, 1920, 1080, true);
            Debug.Log("core game area attack " + area.name + " (" + area.look + ") by " + d.heroes[h.Def].name);
            // Each look alone beside our hall, where nothing else is going on: dust (the Outlaw's and the Wrangler's) is
            // earthy, not a white cloud; the spark burst for comparison.
            {
                var fx = Object.FindAnyObjectByType<HeroEffects>();
                Assert.IsNotNull(fx);
                var home = Geo.TileCenter(s.Map.TownHalls[me]); // seen for sure
                var lookAt = new Vec2i(home.X + 6000, home.Y + 6000);
                foreach (var look in new[] { "dust", "spark" })
                {
                    yield return new WaitForSecondsRealtime(3f); // what went before clears
                    rig.LookAt(WorldSpace.FromMilli(lookAt), 14f);
                    for (int f = 0; f < 4; f++) yield return null;
                    fx.Area(look, me, null, WorldGround.On(WorldSpace.FromMilli(lookAt)), area.radius / (float)Geo.Tile);
                    yield return new WaitForSecondsRealtime(0.35f);
                    yield return Shot(hudDoc, "core-area-alone-" + look, 1920, 1080, true);
                }
            }

            // A charge of our own, marked; then an enemy walks onto it.
            var at = new Vec2i(spot.X - 6000, spot.Y);
            s.HouseRules.Traps.Add(new HeroTrap { Owner = me, Hero = h.Index, Ticks = 900, Pos = at });
            rig.LookAt(WorldSpace.FromMilli(at), 10f);
            for (int f = 0; f < 20; f++) yield return null;
            yield return Shot(hudDoc, "core-charge", 1366, 768, true);
            s.Units.Add(new Unit { Id = 819999, Owner = 1 - me, Def = soldier, Slot = 0, Lane = 1, Pos = at, Hp = 400, MaxHp = 400, Damage = 1, CooldownTicks = 10 });
            yield return SimWait.Ticks(runner, 2);
            Assert.IsFalse(s.HouseRules.Traps.Any(k => k.Pos.X == at.X && k.Pos.Y == at.Y), "it went off");
            yield return null; yield return null;
            yield return Shot(hudDoc, "core-charge-blast", 1366, 768, true);
            // The University, the Monastery, the Jail and the Railroad Station, the train's trail on its card, and a relic.
            var dd = runner.Match.Defs;
            s.Tech.Players[me].HallTier = 3;
            s.Players[me].Wood = s.Players[me].Gold = 5000000;
            var hall = s.Map.TownHalls[me];
            foreach (var id in new[] { "university", "monastery", "jail", "railstation" })
            {
                if (s.Buildings.Any(b => b.Owner == me && dd.buildings[b.Def].id == id)) continue;
                int def = DefIndex.Building(dd, id);
                bool put = false;
                for (int r = 5; r < 24 && !put; r++)
                    for (int y = -r; y <= r && !put; y++)
                        for (int x = -r; x <= r && !put; x++)
                        {
                            var site = new TilePos(hall.X + x, hall.Y + y);
                            if (Placement.Validate(s, dd, me, def, site) != PlacementResult.Ok) continue;
                            runner.Enqueue(new PlaceBuilding { Player = me, Def = def, Origin = site });
                            put = true;
                        }
                yield return SimWait.Ticks(runner, 2);
                Assert.IsTrue(put, "room for the " + id);
            }
            foreach (var b in s.Buildings.Where(b => b.Owner == me && !b.Complete)) { b.BuildProgress = dd.buildings[b.Def].buildTicks; b.Complete = true; b.Hp = TownTech.MaxHp(s, dd, b); }
            s.Builders[me].Queue.Clear();
            yield return SimWait.Ticks(runner, 3);
            var news = s.Buildings.Where(b => b.Owner == me && new[] { "university", "monastery", "jail", "railstation" }.Contains(dd.buildings[b.Def].id)).ToList();
            Assert.AreEqual(4, news.Count, "all four stand");
            var mid = new Vec2i((int)news.Average(b => Geo.TileCenter(b.Origin).X), (int)news.Average(b => Geo.TileCenter(b.Origin).Y));
            rig.LookAt(WorldSpace.FromMilli(mid), 20f);
            for (int f = 0; f < 30; f++) yield return null;
            yield return Shot(hudDoc, "core-places", 1920, 1080, true);
            foreach (var b in news)
            {
                var def = dd.buildings[b.Def];
                rig.LookAt(WorldSpace.FromMilli(new Vec2i(b.Origin.X * Geo.Tile + def.width * Geo.Tile / 2, b.Origin.Y * Geo.Tile + def.height * Geo.Tile / 2)), 8f);
                for (int f = 0; f < 20; f++) yield return null;
                yield return WorldShot("core-place-" + def.id);
            }
            var station = news.First(b => dd.buildings[b.Def].id == "railstation");
            Object.FindAnyObjectByType<PlacementController>().Select(station.Id);
            for (int f = 0; f < 12; f++) yield return null;
            var train = hud.Root.Q<Button>("train-lane-0");
            Assert.IsNotNull(train, "the train's trail is picked on the Station's card");
            Assert.IsTrue(HudOverlapTest.Shown(train));
            yield return Shot(hudDoc, "core-station", 1366, 768, true);
            using (var e = NavigationSubmitEvent.GetPooled()) { e.target = train; train.SendEvent(e); }
            yield return SimWait.Ticks(runner, 3);
            Assert.AreEqual(0, s.HouseRules.TrainLane[me]);
            var uni = news.First(b => dd.buildings[b.Def].id == "university");
            Object.FindAnyObjectByType<PlacementController>().Select(uni.Id);
            for (int f = 0; f < 12; f++) yield return null;
            var ups = dd.houseRules.stream.upgrades;
            Assert.IsTrue(hud.Root.Query<Button>().ToList().Any(x => x.name.StartsWith("upgrade-") && HudOverlapTest.Shown(x)) || Enumerable.Range(0, ups.Count).Where(i => ups[i].building == "university").All(i => StreamUpgrades.Done(s, me, i)), "tower and wall upgrades at the University");
            yield return Shot(hudDoc, "core-university", 1366, 768, true);
            Object.FindAnyObjectByType<PlacementController>().Select(0);
            var relic = s.HouseRules.Relics.FirstOrDefault(x => x.Home == 0) ?? s.HouseRules.Relics[0];
            rig.LookAt(WorldSpace.FromMilli(relic.Pos), 10f);
            for (int f = 0; f < 30; f++) yield return null;
            yield return Shot(hudDoc, "core-relic", 1366, 768, true);
        }

        // The core game's hero paths come from the build board (owner, 24 Dec): the squad never asks, the three-card pick
        // stays shut, and picking a build puts all five heroes on its card.
        [UnityTest, Timeout(300000)]
        public IEnumerator TheCoreGameSquadRidesItsBuildsCard()
        {
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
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
            var s = runner.Match.State; var d = runner.Match.Defs; int me = runner.HumanPlayer;
            var hud = Object.FindAnyObjectByType<HudController>();
            Assert.IsTrue(BuildBoard.On(s, d), "the core game plays the build board");
            runner.DebugFastForward(d.shopLoop.pick.askTicks + 5 - s.Tick);
            yield return SimWait.Ticks(runner, 2);
            Assert.AreEqual(-1, StreamSquadPath.CardOf(s, me), "no card before a build");
            Assert.IsFalse(EventFeed.Shows("path:squad"), "the squad does not ask");
            var picker = PathPicker.Current;
            picker.Open(0);
            for (int f = 0; f < 6; f++) yield return null;
            Assert.IsFalse(picker.IsOpen, "the three-card pick is gone from the core game");
            int build = 1;
            var b = hud.Root.Q<Button>("build-board-build-" + build);
            BuildBoardHud.SetOpen(true);
            for (int f = 0; f < 3; f++) yield return null;
            using (var e = NavigationSubmitEvent.GetPooled()) { e.target = b; b.SendEvent(e); }
            yield return SimWait.Ticks(runner, 3);
            Assert.AreEqual(build, BuildBoard.BuildOf(s, me));
            int card = StreamSquadPath.Cards(d).FindIndex(c => c.id == BuildBoard.Rules(d).builds[build].card);
            Assert.GreaterOrEqual(card, 0, "the build names a card");
            Assert.AreEqual(card, StreamSquadPath.CardOf(s, me), "the build set the squad's card");
            var sp = ShopSystem.Of(s, me);
            for (int k = 0; k < 5; k++) Assert.AreEqual(StreamSquadPath.PathFor(d, card, Teams.At(s, me, k).Def), sp.Path[k], "hero " + k + " rides the card");
            for (int f = 0; f < 6; f++) yield return null;
            Assert.IsFalse(picker.IsOpen);
        }
    }
}
