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
    // HUD v2 (docs/superpowers/mockups/hud-layout-v2-notes.md): in every state, at 1920 x 1080 and 1366 x 768, no
    // two docked regions overlap, nothing spills out of its region, and nothing leaves the screen. The panel renders
    // into a texture of each size, so the check does not depend on the test runner's window. With AOV_HUD_SHOTS=1 it
    // also writes each state, world and HUD together, to docs/superpowers/mockups/hud-built/.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class HudLayoutTest
    {
        static Building MeetingHouse(Match m)
        {
            var s = m.State;
            int def = SupportSystem.HouseDef(m.Defs);
            Assert.GreaterOrEqual(def, 0, "Badlands has the Meeting House");
            var spot = MatchSceneSmokeTest.FindValidSpot(m, 0, def);
            var bd = m.Defs.buildings[def];
            var b = new Building { Id = s.NextEntityId++, Owner = 0, Def = def, Origin = spot, Hp = bd.hp, BuildProgress = bd.buildTicks, Complete = true, Assigned = 1, HandSet = true, Opened = true };
            s.Buildings.Add(b);
            s.Occupancy.Set(b, bd);
            return b;
        }

        static readonly string[] Regions =
        {
            "team-column", "event-feed", "minimap", "team-calls", "score-header", "announce", "army-column",
            "selection-slot", "shop-slot", "enemy-column", "build-dock", "scoreboard",
            // Hero-first round: the you-against-them strip and the one warning line.
            "compare-strip", "resource-warning",
            "hero-prompt", // loss-feedback round: the loud prompt, in the warning line's place
            "town-plan", // loop-town: the Town plan checklist, when open
            "tools-row", "stats-board", "town-drawer", "objective-readout", // UI declutter round: the Advanced stats button and its board, when open
            "resource-dock", // HUD theme round: the resource strip, moved under the score header
        };

        PanelSettings settings;
        readonly List<string> problems = new List<string>();

        void Check(bool ok, string what)
        {
            if (!ok && problems.Count < 40) problems.Add(what);
        }
        RenderTexture shownInto;

        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        [TearDown]
        public void PutThePanelBack()
        {
            if (settings != null) { settings.targetTexture = null; settings.clearColor = false; }
            if (shownInto != null) { shownInto.Release(); Object.Destroy(shownInto); }
            settings = null; shownInto = null;
        }

        [UnityTest]
        public IEnumerator NoRegionOverlapsAnotherInAnyStateAtEitherSize()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var hud = Object.FindAnyObjectByType<HudController>();
            var placement = Object.FindAnyObjectByType<PlacementController>();
            var board = Object.FindAnyObjectByType<BoardPanel>();
            var doc = hud.GetComponent<UIDocument>();
            settings = doc.panelSettings;
            var root = hud.Root;

            // A few minutes in, so heroes are out, some items bought, the feed has lines.
            runner.DebugFastForward(1500);
            yield return SimWait.Ticks(runner, 2);
            var cam = Camera.main;
            var rts = cam.GetComponent<RtsCamera>();
            var s = runner.Match.State;
            if (rts != null) rts.LookAt(new Vector3(s.Map.Width * 0.5f, 0f, s.Map.Height * 0.5f), rts.Height);
            var ev = MatchEvents.Current;
            Assert.IsNotNull(ev, "the HUD has its match diff");

            bool shots = System.Environment.GetEnvironmentVariable("AOV_HUD_SHOTS") == "1";
            // Meeting House round: a finished, staffed Meeting House with its first boon pick open (direct test write).
            var mh = MeetingHouse(runner.Match);
            // HUD theme round: and a Retina laptop, taller than 16:9. Scaling round: two ultrawide screens (the centre
            // regions keep their 16:9 width there) and a small 16:10 one (a Steam Deck).
            foreach (var size in new[] { new Vector2Int(1920, 1080), new Vector2Int(1366, 768), new Vector2Int(3456, 2234), new Vector2Int(2560, 1080), new Vector2Int(3440, 1440), new Vector2Int(1280, 800) })
            {
                shownInto = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32);
                settings.targetTexture = shownInto;
                settings.clearColor = true;
                settings.colorClearValue = new Color(0f, 0f, 0f, 0f);

                for (int state = 0; state < 17; state++) // 13 the Town plan open, 14 the build paths and the shelf, 15 the stats board, 16 the Defence tab, 17 the glue round
                {
                    placement.Select(0);
                    board.SetOpen(false);
                    hud.State.SetHero(false); hud.State.SetTown(false); hud.State.SetCalls(false);
                    AdvancedStats.Current.SetOpen(false); // UI declutter round
                    hud.BuildBar.SelectTab(0);
                    hud.State.SetCollapsed(false);
                    hud.State.ForceScoreboard = false;
                    HoverCard.Hide();
                    if (state == 0 && rts != null) rts.LookAt(new Vector3(s.Map.Width * 0.5f, 0f, s.Map.Height * 0.5f), rts.Height);
                    string name;
                    switch (state)
                    {
                        case 0:
                            name = "1-default";
                            // Hero-first round: a refused purchase names what is missing over the resource bar.
                            ResourceWarning.Report("the hall upgrade", 9000, 0, 9000);
                            break;
                        case 1: name = "2-collapsed"; hud.State.SetCollapsed(true); break;
                        case 2:
                            name = "3-hero-selected";
                            hud.State.SetHero(true);
                            break;
                        case 3:
                            name = "4-building-and-board";
                            placement.Select(HallId(s));
                            board.SetOpen(true);
                            break;
                        case 4:
                            name = "5-hero-shop";
                            var shop = ShopSystem.BuildingOf(s, 0);
                            Assert.IsNotNull(shop);
                            placement.Select(shop.Id);
                            break;
                        case 5: name = "6-scoreboard"; hud.State.ForceScoreboard = true; break;
                        case 7:
                            // wiring: the camera on a fight, so the shots show the world labels, numbers and ruts.
                            name = "8-fight";
                            if (rts != null) rts.LookAt(FightSpot(s), 20f);
                            break;
                        case 8:
                            // Hero-first round: the building panel's action row with a hover card open on it.
                            name = "9-action-hover";
                            placement.Select(HallId(s));
                            break;
                        case 9:
                            name = "10-shop-by-item";
                            placement.Select(ShopSystem.BuildingOf(s, 0).Id);
                            break;
                        case 10:
                            name = "11-build-hover";
                            break;
                        case 11:
                            name = "12-meeting-house-pick";
                            placement.Select(mh.Id);
                            if (rts != null) rts.LookAt(new Vector3(mh.Origin.X + 1.5f, 0f, mh.Origin.Y + 1.5f), 14f);
                            break;
                        case 12: name = "13-town-plan"; break; // loop-town: opened below, a line's card shown
                        // UI declutter round: the Advanced stats board open, and the Defence tab (six buttons, the longest titles).
                        case 14: name = "15-stats-board"; AdvancedStats.Current.SetOpen(true); break;
                        case 15: name = "16-defence-tab"; hud.BuildBar.SelectTab(3); break;
                        case 16:
                            // Glue round: gold at the storage limit (its card open), a bounty running, provisions on, the
                            // catch-up discount on, and the enemy's Group up call on the hint line (direct test writes).
                            name = "17-glue";
                            Glue(runner.Match);
                            CompareStrip.Moments.Reset();
                            yield return SimWait.Ticks(runner, 6);
                            var them = SupportSystem.Side(s, 1);
                            them.CallsIssued++; them.Call = (int)TeamCallKind.GroupUp + 1; them.CallLane = 0; them.CallTicks = 300;
                            yield return SimWait.Ticks(runner, 6);
                            break;
                        case 13:
                            // Loop-shop round: the build paths and the shelf with items waiting for heroes in the field.
                            name = "14-shop-paths-shelf";
                            ShelfForTheLayout(runner.Match);
                            placement.Select(ShopSystem.BuildingOf(s, 0).Id);
                            InfoCardControlsTest.Submit(root.Q<Button>("shop-view-hero")); // state 10 left it by item
                            break;
                        default:
                            name = "7-tower-falls";
                            ev.Post(new MatchEvent { Kind = MatchEventKind.TowerFell, Side = 1, HeroDef = -1, Text = "Tower destroyed", Sub = "South trail: their tower fell" });
                            for (int i = 0; i < 7; i++)
                                ev.Post(new MatchEvent { Kind = MatchEventKind.HeroDied, Side = i % 2, HeroDef = i % 5, Text = MatchEvents.HeroName(runner.Match.Defs, i % 5) + " fell", Sub = "" });
                            break;
                    }
                    for (int f = 0; f < 4; f++) yield return null;
                    if (state == 8)
                    {
                        var cell = root.Q("cell-buy-tier");
                        Assert.IsNotNull(cell, "the hall shows its tier action");
                        HoverCard.Show(cell, () => GameCards.ForTier(s, runner.Match.Defs, 0));
                    }
                    if (state == 9) { InfoCardControlsTest.Submit(root.Q<Button>("shop-view-item")); }
                    if (state == 16)
                    {
                        Glue(runner.Match); // again: the heroes may have spent gold under the limit meanwhile
                        for (int f = 0; f < 3; f++) yield return null;
                        Check(Shown(root.Q("storage-max-gold")), "the gold stat shows max at the limit at " + size.x);
                        Check(Shown(root.Q("roster-discount")), "the faces carry the discount at " + size.x);
                        Check(CompareStrip.Hint.StartsWith("They are grouping on the North trail"), "the hint line names the enemy call at " + size.x + ": " + CompareStrip.Hint);
                        VisualElement gold = root.Q("gold-value");
                        while (gold != null && !gold.ClassListContains("stat")) gold = gold.parent;
                        HoverCard.Show(gold, () => StorageMarks.Current.Card(2));
                    }
                    if (state == 10)
                    {
                        var card = root.Q<Button>(className: "build-button");
                        int def = DefIndex.Building(runner.Match.Defs, "house");
                        HoverCard.Show(card, () => GameCards.ForBuilding(s, runner.Match.Defs, 0, def));
                    }
                    if (state == 11)
                    {
                        var cell = root.Q("cell-pick-boon-chapel");
                        Assert.IsNotNull(cell, "the Meeting House offers its boons");
                        HoverCard.Show(cell, () => BoonActions.Card(s, runner.Match.Defs, 0, mh, (int)Boon.Chapel, false));
                    }
                    if (state == 12) // loop-town
                    {
                        InfoCardControlsTest.Submit(root.Q<Button>(TownPlanPanel.ToggleName));
                        for (int f = 0; f < 3; f++) yield return null;
                        // Balance3: folded, one summary line a group, the whole plan fits without scrolling.
                        var line = root.Q("town-plan-group-" + TownPlanLines.Heroes);
                        Assert.IsNotNull(line, "the Town plan lists its groups");
                        Check(root.Q("town-plan-line-0") == null, "the Town plan groups start folded at " + size.x);
                        var planBody = root.Q<ScrollView>("town-plan-body");
                        Check(planBody.contentContainer.layout.height <= planBody.contentViewport.layout.height + 0.5f,
                            "the folded Town plan fits without scrolling at " + size.x + " (" + planBody.contentContainer.layout.height + " in " + planBody.contentViewport.layout.height + ")");
                        var first = TownPlanLines.Lines(s, runner.Match.Defs, 0)[0];
                        HoverCard.Show(line, () => first.Card);
                    }
                    if (state == 13)
                    {
                        var send = root.Q<Button>("shop-send-wagon");
                        Assert.IsNotNull(send, "the shelf strip has its wagon button");
                        Check(root.Q("shop-path-0-1") != null, "the shop shows each hero's paths at " + size.x);
                        // Balance3: a hero card that names an item names the one its path (and the shop row) says is next,
                        // also while the hero's chat ask is for that item (direct test write of the ask).
                        var dd = runner.Match.Defs;
                        var h0 = Teams.At(s, 0, 0);
                        var mh0 = MoraleSystem.Of(s, h0);
                        int next0 = ShopSystem.NextWanted(s, dd, h0, false);
                        if (mh0 != null && next0 >= 0) { mh0.Ask = AskKind.Item; mh0.AskSubject = next0; mh0.AskItem = -1; mh0.AskLane = -1; }
                        for (int k = 0; k < s.TeamSize; k++)
                        {
                            var hk = Teams.At(s, 0, k);
                            var nk = HeroNeeds.Of(s, dd, hk);
                            if (nk.Kind == NeedKind.Item)
                                Check(nk.Subject == ShopSystem.NextWanted(s, dd, hk, false), "hero " + k + "'s card names " + dd.shop.items[nk.Subject].name + ", its path's next item is another");
                        }
                        if (mh0 != null && next0 >= 0) Check(HeroNeeds.Of(s, dd, h0).Kind == NeedKind.Item && HeroNeeds.Of(s, dd, h0).Subject == next0, "an ask for the next item shows as that item");
                        HoverCard.Show(send, () => ShelfStrip.WagonCard(runner.Match, 0));
                    }
                    for (int f = 0; f < 3; f++) yield return null;
                    CheckLayout(root, name + " at " + size.x);
                    if (state == 12) // loop-town
                    {
                        var r = HoverCard.Card.worldBound;
                        var screen = root.panel.visualTree.layout;
                        Check(Shown(HoverCard.Card) && r.xMin >= 0 && r.yMin >= 0 && r.xMax <= screen.width && r.yMax <= screen.height,
                            name + ": the hover card " + r + " is on the screen at " + size.x);
                    }
                    if (state == 0) Check(EventFeed.Current.Count > 0 && EventFeed.Current.Count <= EventFeed.MaxLines, "the refusal is in the message list at " + size.x);
                    if (state == 8 || state == 10 || state == 11 || state == 13 || state == 16)
                    {
                        var card = HoverCard.Card;
                        var r = card.worldBound;
                        var screen = root.panel.visualTree.layout;
                        Check(Shown(card) && r.xMin >= 0 && r.yMin >= 0 && r.xMax <= screen.width && r.yMax <= screen.height,
                            name + ": the hover card " + r + " is on the screen at " + size.x);
                    }
                    if (state == 6) Assert.IsNotEmpty(root.Q<Label>("poster-title").text, "a banner shows");
                    if (shots)
                    {
                        // The capture first, then a check that text draws at all: a capture without text is never written.
                        var png = Shoot(cam, shownInto);
                        yield return TextPixels.AssertDraws(doc, "in the HUD shot " + name + " at " + size.x);
                        Write(png, name + "-" + size.x);
                    }
                    if (state == 12) InfoCardControlsTest.Submit(root.Q<Button>(TownPlanPanel.ToggleName)); // loop-town: closed again
                    if (state == 16)
                    {
                        Unglue(runner.Match); // the next size's shots start plain
                        yield return SimWait.Ticks(runner, 6); // past the hint line's five-tick refresh
                    }
                }
                placement.Select(0);
                board.SetOpen(false);
                AdvancedStats.Current.SetOpen(false);
                hud.BuildBar.SelectTab(0);
                hud.State.ForceScoreboard = false;
                HoverCard.Hide();
                var byHero = root.Q<Button>("shop-view-hero");
                if (byHero != null) InfoCardControlsTest.Submit(byHero);
                settings.targetTexture = null;
                yield return null;
                shownInto.Release();
                Object.Destroy(shownInto);
                shownInto = null;
            }
            if (savedCheckTicks >= 0) { runner.Match.Defs.econ.discount.checkTicks = savedCheckTicks; savedCheckTicks = -1; }
            savedGold = -1;
            Assert.IsEmpty(problems, string.Join("\n", problems));

            // After every state at both sizes and every character the game writes, the text still draws and the
            // game's sheets hold every one of those characters with room to spare.
            string chars = GameFontTest.GameCharacters();
            var flood = new Label(chars);
            flood.style.whiteSpace = WhiteSpace.Normal;
            root.Add(flood);
            for (int f = 0; f < 4; f++) yield return null;
            flood.RemoveFromHierarchy();
            Assert.IsEmpty(GameFontTest.NotOnOurSheets(chars), "every character the game writes is on the game's own sheets");
            GameFontTest.AssertRoom(GameFont.Asset);
            GameFontTest.AssertRoom(GameFont.SymbolAsset);
            yield return TextPixels.AssertDraws(doc, "after every HUD state");
            LogAssert.NoUnexpectedReceived();
        }

        // Glue round: gold at the storage limit, a bounty running, provisions on, the catch-up discount open and on.
        static void Glue(Match m)
        {
            var s = m.State;
            if (savedGold < 0) savedGold = s.Players[0].Gold;
            s.Players[0].Gold = EconSystem.StorageCap(s, m.Defs, 0) * 1000;
            var side = EconSystem.Side(s, 0);
            side.BountyTicks = 900; side.HireCooldown = 400; side.Provisions = true;
            side.Step = 2; side.DiscountOn = true;
            // The sim re-checks the step every discount.checkTicks (and before discount.startTicks closes it): no check
            // while the shot is taken; put back after the test.
            if (savedCheckTicks < 0) savedCheckTicks = m.Defs.econ.discount.checkTicks;
            m.Defs.econ.discount.checkTicks = 1000000;
        }

        static int savedCheckTicks = -1;
        static int savedGold = -1;

        static void Unglue(Match m)
        {
            var side = EconSystem.Side(m.State, 0);
            side.BountyTicks = 0; side.HireCooldown = 0; side.Provisions = false; side.DiscountOn = false;
            if (savedGold >= 0) m.State.Players[0].Gold = savedGold;
            var them = SupportSystem.Side(m.State, 1);
            if (them != null) { them.Call = 0; them.CallTicks = 0; }
            CompareStrip.Moments.Reset();
        }

        // Loop-shop round: three crafted items on player 0's shelf, made for its first heroes (direct test write).
        static void ShelfForTheLayout(Match m)
        {
            var s = m.State; var d = m.Defs;
            var sp = ShopSystem.Of(s, 0);
            if (sp.Shelf.Count > 0) return;
            for (int slot = 0; slot < 3 && slot < s.TeamSize; slot++)
            {
                // Hero paths round: a hero still without a build takes its default (direct test write of the pick).
                if (sp.Path[slot] < 0) sp.Path[slot] = BuildPaths.DefaultFor(s, d, Teams.At(s, 0, slot));
                var path = BuildPaths.ChosenItems(s, d, Teams.At(s, 0, slot));
                int item = -1;
                foreach (int it in path) if (!Teams.At(s, 0, slot).Items.Contains(it)) { item = it; break; }
                if (item < 0) continue;
                sp.Shelf.Add(item); sp.ShelfIdle.Add(0); sp.ShelfFor.Add(slot); sp.ShelfAt.Add(s.Tick);
            }
        }

        // The living hero nearest an enemy hero (else the middle of the map).
        static Vector3 FightSpot(MatchState s)
        {
            Vector3 best = new Vector3(s.Map.Width * 0.5f, 0f, s.Map.Height * 0.5f);
            long bestD = long.MaxValue;
            foreach (var a in s.Heroes)
                foreach (var b in s.Heroes)
                {
                    if (a.Owner == b.Owner) continue;
                    var ua = HeroSystem.HeroUnit(s, a); var ub = HeroSystem.HeroUnit(s, b);
                    if (ua == null || ub == null) continue;
                    long dd = Geo.DistSq(ua.Pos, ub.Pos);
                    if (dd < bestD) { bestD = dd; best = (WorldSpace.FromMilli(ua.Pos) + WorldSpace.FromMilli(ub.Pos)) * 0.5f; }
                }
            return best;
        }

        static int HallId(MatchState s)
        {
            return s.Occupancy.BuildingAt(s.Map.TownHalls[0]);
        }

        static bool Shown(VisualElement e)
        {
            for (var p = e; p != null; p = p.parent)
                if (p.resolvedStyle.display == DisplayStyle.None || p.resolvedStyle.visibility == Visibility.Hidden) return false;
            return true;
        }

        void CheckLayout(VisualElement root, string where)
        {
            var screen = root.panel.visualTree.layout;
            var shown = new List<VisualElement>();
            foreach (var name in Regions)
            {
                var e = root.Q(name);
                Assert.IsNotNull(e, name);
                if (!Shown(e) || e.worldBound.width < 1f || e.worldBound.height < 1f) continue;
                // An empty banner region holds nothing on screen.
                if (name == "announce" && e.Q("poster") != null && !Shown(e.Q("poster"))) continue;
                shown.Add(e);
                var r = e.worldBound;
                Check(r.xMin >= -0.5f && r.yMin >= -0.5f && r.xMax <= screen.width + 0.5f && r.yMax <= screen.height + 0.5f,
                    where + ": " + name + " " + r + " is on the screen " + screen.size);
                Spill(e, r, name, where);
            }
            for (int i = 0; i < shown.Count; i++)
                for (int j = i + 1; j < shown.Count; j++)
                {
                    var a = Shrink(shown[i].worldBound);
                    var b = Shrink(shown[j].worldBound);
                    Check(!a.Overlaps(b), where + ": " + shown[i].name + " " + shown[i].worldBound + " overlaps " + shown[j].name + " " + shown[j].worldBound);
                }
        }

        // Every shown descendant stays inside its region (scroll views clip theirs, so their content is skipped).
        void Spill(VisualElement e, Rect region, string name, string where)
        {
            foreach (var child in e.Children())
            {
                if (child.resolvedStyle.display == DisplayStyle.None) continue;
                var r = child.worldBound;
                if (r.width >= 1f && r.height >= 1f)
                    Check(r.xMin >= region.xMin - 1f && r.yMin >= region.yMin - 1f && r.xMax <= region.xMax + 1f && r.yMax <= region.yMax + 1f,
                        where + ": in " + name + ", " + Describe(child) + " " + r + " spills out of " + region);
                if (child is ScrollView) continue; // its content scrolls under its own clip
                if (child.ClassListContains("portrait") || child.ClassListContains("minimap__map")) continue; // badges hang over the frame by design
                Spill(child, region, name, where);
            }
        }

        static string Describe(VisualElement e)
        {
            string text = e is Label l ? " \"" + l.text + "\"" : "";
            return (string.IsNullOrEmpty(e.name) ? e.GetType().Name : e.name) + "." + string.Join(".", e.GetClasses()) + text;
        }

        static Rect Shrink(Rect r) { return new Rect(r.x + 0.5f, r.y + 0.5f, r.width - 1f, r.height - 1f); }

        static byte[] Shoot(Camera cam, RenderTexture ui)
        {
            int w = ui.width, h = ui.height;
            var world = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var before = cam.targetTexture;
            cam.targetTexture = world;
            cam.Render();
            cam.targetTexture = before;
            var a = Read(world, w, h);
            var b = Read(ui, w, h);
            var pa = a.GetPixels32();
            var pb = b.GetPixels32();
            for (int i = 0; i < pa.Length; i++)
            {
                float k = pb[i].a / 255f;
                pa[i] = new Color32(
                    (byte)Mathf.Clamp(pb[i].r + pa[i].r * (1f - k), 0, 255),
                    (byte)Mathf.Clamp(pb[i].g + pa[i].g * (1f - k), 0, 255),
                    (byte)Mathf.Clamp(pb[i].b + pa[i].b * (1f - k), 0, 255), 255);
            }
            a.SetPixels32(pa);
            a.Apply();
            var png = a.EncodeToPNG();
            Object.Destroy(a); Object.Destroy(b);
            world.Release(); Object.Destroy(world);
            return png;
        }

        static void Write(byte[] png, string name)
        {
            // HUD theme round: AOV_TEXT_SHOTS=<folder> writes there instead.
            var folder = System.Environment.GetEnvironmentVariable("AOV_TEXT_SHOTS");
            if (string.IsNullOrEmpty(folder)) folder = Path.Combine(Application.dataPath, "..", "docs", "superpowers", "mockups", "hud-built");
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), png);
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
    }
}
