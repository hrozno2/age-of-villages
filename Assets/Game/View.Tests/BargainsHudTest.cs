using System.Collections;
using System.IO;
using AgeOfVillages.Sim;
using AgeOfVillages.Sim.Campaign;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // Hag Covens: the panel leads from the Ledger House to the open book; the picker shows gift and price, asks for the
    // hero and signs only what was chosen; black water is picked with the rules' own reasons and lies on the ground; the
    // beast walks as a bear; the poster is locked until the bonus campaign opens; a battle against the Elder Pact is a
    // battle against the covens. Pictures go to AOV_BARGAIN_SHOTS, or ~/.cache/age-of-villages/bargain-shots.
    public class BargainsHudTest
    {
        static string Folder
        {
            get
            {
                string f = System.Environment.GetEnvironmentVariable("AOV_BARGAIN_SHOTS");
                return !string.IsNullOrEmpty(f) ? f : Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), ".cache/age-of-villages/bargain-shots");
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
        public void ForgetSetup() { SetLast(null); BargainsView.IgnorePointer = false; CampaignBattle.Clear(); }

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
            BargainsView.IgnorePointer = true;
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

        static void Click(Button b)
        {
            using (var click = NavigationSubmitEvent.GetPooled()) { click.target = b; b.SendEvent(click); }
        }

        static Unit HeroUnit(MatchState s, HeroState h)
        {
            foreach (var u in s.Units) if (u.Id == h.UnitId) return u;
            return null;
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator ACovenTownOpensTheBookAndSigns()
        {
            bool had = RaceUnlocks.Unlocked("hag");
            RaceUnlocks.Unlock("hag");
            yield return Start("hag", "hag");
            if (!had) RaceUnlocks.Forget("hag");
            var m = runner.Match; var s = m.State; var d = m.Defs; int me = runner.HumanPlayer;
            Assert.IsTrue(Bargains.Plays(s, me));
            var panel = root.Q(BargainsHud.PanelName);
            Object.FindAnyObjectByType<HudController>().State.SetTown(true); // the peoples' panels stand in the town drawer
            yield return null; yield return null;
            yield return Until(() => BargainsHud.LastText.Length > 0, 5f);
            StringAssert.Contains("Raise a " + d.bargains.ledger.name, BargainsHud.LastText);
            Assert.IsFalse(BargainsPicker.Current.IsOpen, "no house, no book");
            Assert.AreEqual(BargainsText.Reason(d, BargainResult.NoLedger), BargainsText.ReadCard(s, d, me).Blocked);

            // The Ledger House goes up from the player's own order, and the book opens by itself.
            int def = Bargains.LedgerDef(s, d);
            var site = FindTile(t => Placement.Validate(s, d, me, def, t) == PlacementResult.Ok);
            runner.Enqueue(new PlaceBuilding { Player = me, Def = def, Origin = site });
            for (int i = 0; i < 60 && Bargains.Ledger(s, d, me) == null; i++) runner.DebugFastForward(25);
            Assert.IsNotNull(Bargains.Ledger(s, d, me), "the Ledger House stands");
            runner.DebugFastForward(3);
            yield return Until(() => BargainsPicker.Current.IsOpen, 5f);
            Assert.IsTrue(BargainsPicker.Current.IsOpen, "the book opens by itself");
            StringAssert.Contains("The book is open", BargainsHud.LastText);
            var picker = root.Q(BargainsPicker.RegionName);
            for (int k = 0; k < d.bargains.offers; k++)
            {
                var b = d.bargains.list[Bargains.Offered(s, d, me, k)];
                Assert.AreEqual(b.name, root.Q<Label>("bargains-card-name-" + k).text);
                Assert.AreEqual(b.boon, root.Q<Label>("bargains-card-boon-" + k).text);
                Assert.AreEqual(b.price, root.Q<Label>("bargains-card-price-" + k).text);
            }
            rts.LookAt(new Vector3(site.X + 1, 0, site.Y + 1), 15f);
            yield return HudShot("1-the-book");
            TextFloor(picker); TextFloor(panel);

            // Every Bargain's words must fit its card: each is shown in turn (a test only deals the page).
            var dealt = (int[])s.Bargains.Offer.Clone();
            int at = me * d.bargains.offers;
            for (int from = 0; from < d.bargains.list.Count; from += d.bargains.offers)
            {
                for (int k = 0; k < d.bargains.offers; k++) s.Bargains.Offer[at + k] = (from + k) % d.bargains.list.Count;
                yield return null; yield return null; yield return null;
                for (int k = 0; k < d.bargains.offers; k++)
                    foreach (var part in new[] { "bargains-card-boon-", "bargains-card-price-" })
                    {
                        var l = root.Q<Label>(part + k);
                        var size = l.MeasureTextSize(l.text, l.contentRect.width, VisualElement.MeasureMode.Exactly, 0, VisualElement.MeasureMode.Undefined);
                        Assert.LessOrEqual(size.y, l.contentRect.height + 1f, "the words fit the card: " + l.text);
                    }
                yield return HudShot("2-page-" + (from / d.bargains.offers + 1));
            }

            // A Bargain that binds a hero: nothing is signed by the card's click, nor without a hero.
            int bound = d.bargains.list.FindIndex(x => x.needsHero);
            s.Bargains.Offer[at] = bound;
            for (int k = 1, next = 0; k < d.bargains.offers; next++) if (next != bound) s.Bargains.Offer[at + k++] = next;
            yield return null; yield return null;
            Click(root.Q<Button>("bargains-card-0"));
            yield return null; yield return null;
            Assert.AreEqual(bound, BargainsPicker.Current.Chosen);
            Assert.IsFalse(root.Q<Button>("bargains-picker-sign").enabledSelf, "a hero has to be named first");
            Assert.AreEqual(0, Bargains.SignedCount(s, me));
            Click(root.Q<Button>("bargains-hero-0"));
            yield return null; yield return null;
            Assert.IsTrue(root.Q<Button>("bargains-picker-sign").enabledSelf);
            yield return HudShot("3-who-signs");
            TextFloor(picker);
            Click(root.Q<Button>("bargains-picker-sign"));
            runner.DebugFastForward(3);
            yield return null; yield return null;
            Assert.AreEqual(1, Bargains.SignedCount(s, me));
            Assert.AreEqual(bound, s.Bargains.Signed[0].Bargain);
            Assert.AreEqual(0, s.Bargains.Signed[0].Hero);
            Assert.IsFalse(BargainsPicker.Current.IsOpen, "the book closes on a signing");
            yield return Until(() => BargainsHud.LastText.Contains("opens again"), 5f);
            StringAssert.Contains("1 of " + d.bargains.maxBargains + " signed", BargainsHud.LastText);
            StringAssert.Contains(d.bargains.list[bound].name, BargainsHud.LastText);
            StringAssert.Contains(d.bargains.list[bound].price, BargainsText.BookCard(s, d, me).AllText());

            // Black water: the reason where it cannot lie, the note where it can, then the pool on the ground.
            var view = BargainsView.Instance;
            view.Begin();
            var h = s.Map.TownHalls[me];
            view.Ask(m, new TilePos(h.X + 1, h.Y + 1));
            yield return null; yield return null;
            Assert.AreEqual(BargainsText.Reason(d, Bargains.CheckWater(s, d, me, view.Tile)), view.Reason);
            var wet = FindTile(t => Bargains.CheckWater(s, d, me, t) == BargainResult.Ok && System.Math.Abs(t.X - site.X) + System.Math.Abs(t.Y - site.Y) > 4, 2);
            view.Ask(m, wet);
            yield return null; yield return null;
            Assert.AreEqual("", view.Reason);
            Assert.AreEqual(BargainsText.WaterNote(d), root.Q<Label>(BargainsHud.ReasonName).text);
            rts.LookAt(new Vector3(wet.X, 0, wet.Y), 15f);
            yield return HudShot("4-black-water-pick");
            view.Send();
            runner.DebugFastForward(3);
            yield return null; yield return null;
            Assert.AreEqual(1, s.Bargains.Pools.Count);
            Assert.AreEqual(1, view.PoolsShown, "the pool lies on the ground");
            yield return HudShot("5-black-water");

            // The beast sets out in place of a wave and walks as a bear.
            int beast = d.bargains.list.FindIndex(x => x.beast);
            s.Bargains.Signed.Add(new SignedBargain { Owner = me, Bargain = beast, Hero = -1, Tick = s.Tick });
            Unit bear = null;
            for (int i = 0; i < 200 && bear == null; i++)
            {
                runner.DebugFastForward(10);
                foreach (var u in s.Units) if (Bargains.IsBeast(s, u)) bear = u;
            }
            Assert.IsNotNull(bear, "the beast set out");
            runner.DebugFastForward(20);
            yield return null; yield return null;
            var bearView = GameObject.Find("grizzly #" + bear.Id);
            Assert.IsNotNull(bearView, "drawn as a bear");
            rts.LookAt(bearView.transform.position, 9f);
            yield return HudShot("6-the-beast");

            // Figures: the covens' own people, close.
            var hero = HeroUnit(s, Teams.At(s, me, 0));
            if (hero != null) { rts.LookAt(new Vector3(hero.Pos.X / (float)Geo.Tile, 0, hero.Pos.Y / (float)Geo.Tile), 7f); yield return HudShot("7-hero"); }
            Unit fighter = null;
            for (int i = 0; i < 100 && fighter == null; i++)
            {
                foreach (var u in s.Units) if (u.Owner == me && !u.IsHero && !Bargains.IsBeast(s, u)) fighter = u;
                if (fighter == null) runner.DebugFastForward(10);
            }
            if (fighter != null) { rts.LookAt(new Vector3(fighter.Pos.X / (float)Geo.Tile, 0, fighter.Pos.Y / (float)Geo.Tile), 7f); yield return HudShot("8-fighters"); }
            rts.LookAt(Town(), 13f);
            yield return HudShot("9-town");
        }

        // Buildings and people in a row, away from any match rules.
        [UnityTest, Timeout(300000)]
        public IEnumerator TheCovensLookTheirOwn()
        {
            yield return Start("human", "human");
            runner.Paused = true;
            PlaceholderModels.SetRaces(new[] { "hag", "human" });
            var stage = new GameObject("stage").transform;
            stage.position = new Vector3(0f, 60f, 0f);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.SetParent(stage, false);
            floor.transform.localScale = new Vector3(60f, 0.1f, 60f); floor.transform.localPosition = Vector3.down * 0.05f;
            floor.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.45f, 0.38f, 0.27f) };
            string[] houses = { "townhall", "ledgerhouse", "house", "smithy", "sawmill", "watchtower", "farm" };
            float x = -9f;
            foreach (var id in houses)
            {
                var go = PlaceholderModels.Building(id, 0);
                float w = go.GetComponent<ModelParts>().Footprint.x;
                go.transform.SetParent(stage, false);
                go.transform.localPosition = new Vector3(x + w * 0.5f, 0f, 2f);
                x += w + 0.9f;
            }
            x = -6f;
            var ids = new System.Collections.Generic.List<string> { "deputy", "gunslinger", "rider", "grizzly" };
            for (int k = 0; k < 8 && k < runner.Match.Defs.heroes.Count; k++) ids.Add(runner.Match.Defs.heroes[k].unit.id);
            foreach (var id in ids)
            {
                var go = PlaceholderModels.Unit(id, 0);
                go.transform.SetParent(stage, false);
                go.transform.localPosition = new Vector3(x, 0f, -1.2f);
                go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                x += 1.05f;
            }
            yield return null;
            yield return Shot("10-buildings", new Vector3(0f, 66f, -9f), new Vector3(0f, 61f, 2f), 45f);
            yield return Shot("11-ledger-house", new Vector3(-6.2f, 62.6f, -3f), new Vector3(-4.3f, 61.1f, 2f), 42f);
            yield return Shot("12-figures", new Vector3(-0.4f, 61.7f, -7f), new Vector3(-0.4f, 60.5f, -1.2f), 60f);
            yield return Shot("13-faces", new Vector3(-4.9f, 61.1f, -3.6f), new Vector3(-4.9f, 60.6f, -1.2f), 45f);
            yield return Shot("14-hero-faces", new Vector3(0.6f, 61.2f, -4.2f), new Vector3(0.6f, 60.6f, -1.2f), 50f);
            PlaceholderModels.SetRaces(null);
            Object.Destroy(stage.gameObject);
        }

        IEnumerator Shot(string name, Vector3 from, Vector3 to, float fov)
        {
            var go = new GameObject("shot camera");
            var cam = go.AddComponent<Camera>();
            cam.CopyFrom(Camera.main);
            cam.enabled = false; cam.orthographic = false; cam.fieldOfView = fov; cam.nearClipPlane = 0.1f;
            go.transform.position = from; go.transform.LookAt(to);
            var rt = new RenderTexture(1600, 900, 24);
            cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
            var t = Read(rt);
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(Path.Combine(Folder, name + ".png"), t.EncodeToPNG());
            Object.Destroy(t); rt.Release(); Object.Destroy(rt); Object.Destroy(go);
            yield return null;
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TheCovensOpenWithTheBonusCampaign()
        {
            bool race = PlayerPrefs.GetInt(RaceUnlocks.Key("hag"), 0) != 0, winter = CampaignUnlocks.LongWinter;
            string[] keys = { SkirmishSetup.WeatherKey, SkirmishSetup.WeatherForKey, SkirmishSetup.RaceKey, SkirmishSetup.RivalRaceKey };
            var kept = new string[keys.Length];
            for (int i = 0; i < keys.Length; i++) { kept[i] = PlayerPrefs.HasKey(keys[i]) ? PlayerPrefs.GetString(keys[i]) : null; PlayerPrefs.DeleteKey(keys[i]); }
            RaceUnlocks.Forget("hag"); CampaignUnlocks.ForgetLongWinter();
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            try
            {
                yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
                yield return null; yield return null;
                var menu = Object.FindAnyObjectByType<MainMenu>();
                root = menu.GetComponent<UIDocument>().rootVisualElement;
                menu.NewGame(); menu.NextStep();
                yield return null; yield return null;
                Assert.IsNotNull(root.Q("race-locked-hag"), "locked, and the poster says how to open it");
                Assert.IsNull(root.Q("rival-race-hag"));
                menu.PickRace("hag");
                Assert.AreNotEqual("hag", menu.PlayerRace);
                yield return MenuShot(menu, "15-poster-locked");
                CampaignUnlocks.UnlockLongWinter();
                menu.PickRace("hag");
                yield return null; yield return null;
                Assert.AreEqual("hag", menu.PlayerRace, "the bonus campaign opens the covens");
                Assert.IsNull(root.Q("race-locked-hag"));
                var card = root.Q("race-hag");
                string all = "";
                card.Query<Label>().ForEach(l => all += l.text + "\n");
                StringAssert.Contains(DefsLoader.Load().bargains.cardText, all, "the mechanic is on the poster");
                yield return MenuShot(menu, "16-poster");
            }
            finally
            {
                if (race) RaceUnlocks.Unlock("hag"); else RaceUnlocks.Forget("hag");
                if (winter) CampaignUnlocks.UnlockLongWinter(); else CampaignUnlocks.ForgetLongWinter();
                for (int i = 0; i < keys.Length; i++) if (kept[i] != null) PlayerPrefs.SetString(keys[i], kept[i]); else PlayerPrefs.DeleteKey(keys[i]);
            }
        }

        IEnumerator MenuShot(MainMenu menu, string name)
        {
            var settings = menu.GetComponent<UIDocument>().panelSettings;
            var ui = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32);
            var before = settings.targetTexture;
            settings.targetTexture = ui;
            for (int f = 0; f < 40; f++) yield return null;
            var t = Read(ui);
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(Path.Combine(Folder, name + ".png"), t.EncodeToPNG());
            Object.Destroy(t);
            settings.targetTexture = before;
            yield return null;
            ui.Release(); Object.Destroy(ui);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator ABattleAgainstTheElderPactIsAgainstTheCovens()
        {
            bool race = PlayerPrefs.GetInt(RaceUnlocks.Key("hag"), 0) != 0, winter = CampaignUnlocks.LongWinter;
            RaceUnlocks.Forget("hag"); CampaignUnlocks.ForgetLongWinter(); // locked for the player all the while
            var defs = DefsLoader.Load();
            Assert.IsNull(CampaignRaces.For(new BattleSetup { AttackerId = "dominion", DefenderId = "saints" }, defs, 0), "no covens in another nation's battle");
            Assert.AreEqual("hag", CampaignRaces.For(new BattleSetup { Final = true, AttackerId = "dominion", DefenderId = "elder" }, defs, 1)[0], "the final battle is theirs");
            var battle = new BattleSetup { Layout = "Badlands", Seed = 41, AttackerId = "dominion", DefenderId = "elder", PlayerAttacks = true, EnemyRace = CampaignRaces.Hags }; // the campaign names the people (CampaignBattles)
            Assert.AreEqual("elder", battle.EnemyFaction);
            CampaignBattle.Start(battle);
            float giveUp = Time.realtimeSinceStartup + 60f;
            runner = null;
            while (Time.realtimeSinceStartup < giveUp && (runner == null || runner.Match == null || runner.Seed != 41)) { yield return null; runner = Object.FindAnyObjectByType<MatchRunner>(); }
            var s = runner.Match.State;
            Assert.IsFalse(RaceUnlocks.Unlocked("hag"));
            Assert.IsTrue(Bargains.Plays(s, 1 - runner.HumanPlayer), "the enemy town is the covens'");
            Assert.IsFalse(Bargains.Plays(s, runner.HumanPlayer));
            Assert.AreEqual("hag", PlaceholderModels.BuildingRace(1 - runner.HumanPlayer), "and looks it");
            runner.DebugFastForward(4200);
            yield return null; yield return null;
            Assert.Greater(s.Bargains.Signed.Count, 0, "their captain signs");
            yield return Until(() => BargainsHud.LastText.Length > 0, 5f);
            root = Object.FindAnyObjectByType<HudController>().GetComponent<UIDocument>().rootVisualElement;
            StringAssert.Contains(defs.bargains.list[s.Bargains.Signed[0].Bargain].name, BargainsHud.LastText, "and the player is told what");
            Assert.AreEqual(DisplayStyle.None, root.Q("bargains-buttons").resolvedStyle.display);
            rts = Object.FindAnyObjectByType<RtsCamera>();
            var h = s.Map.TownHalls[1 - runner.HumanPlayer];
            rts.LookAt(new Vector3(h.X + 1.5f, 0, h.Y + 1.5f), 18f);
            yield return HudShot("17-campaign-enemy");
            CampaignBattle.Clear();
            if (race) RaceUnlocks.Unlock("hag");
            if (winter) CampaignUnlocks.UnlockLongWinter();
        }
    }
}
