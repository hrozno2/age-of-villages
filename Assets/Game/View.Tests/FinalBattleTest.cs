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
    /// <summary>
    /// The campaign's final battle on screen: launched from the campaign's card onto the five-town map, its HUD and
    /// minimap, a stretch of play, and the win carried back. Pictures go to ~/.cache/age-of-villages/teams-shots.
    /// </summary>
    public class FinalBattleTest
    {
        static string Folder { get { return Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), ".cache/age-of-villages/teams-shots"); } }

        PanelSettings settings;

        [TearDown]
        public void PutThePanelBack()
        {
            if (settings != null) { settings.targetTexture = null; settings.clearColor = false; }
            settings = null;
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator TheFinalBattleIsFoughtAndReportedBack()
        {
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            bool hadWinter = CampaignUnlocks.LongWinter;
            CampaignSaveSystem.Delete();
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return null;
            yield return null;
            var menu = Object.FindAnyObjectByType<MainMenu>();
            menu.ShowCampaign();
            var screen = (CampaignScreen)menu.Campaign;
            screen.StartNew("compact", 5);
            yield return null;
            ToTheSpire(screen.Game);
            screen.Refresh();
            Clear(screen);
            Assert.AreEqual(ActionResult.Ok, screen.Attack(screen.Game.Spire));
            var battle = screen.Game.State.Pending;
            Assert.IsTrue(battle.Final);
            int seed = battle.Seed;
            StringAssert.Contains("(sworn): ", menu.GetComponent<UIDocument>().rootVisualElement.Q<Label>("campaign-battle-joined").text, "the card says what each nation brings");
            for (float until = Time.realtimeSinceStartup + 1f; Time.realtimeSinceStartup < until;) yield return null; // the card fades in
            yield return Shot(menu.GetComponent<UIDocument>(), "card");
            screen.FightBattle();

            MatchRunner runner = null;
            float giveUp = Time.realtimeSinceStartup + 90f;
            while (Time.realtimeSinceStartup < giveUp && (runner == null || runner.Match == null)) { yield return null; runner = Object.FindAnyObjectByType<MatchRunner>(); }
            Assert.IsNotNull(runner, "the match scene loaded");
            var s = runner.Match.State;
            Assert.AreEqual(MapLayout.BlackSpire, runner.Layout);
            Assert.AreEqual(5, s.Players.Length);
            Assert.AreEqual(seed, runner.Session.Seed);
            Assert.IsNotNull(CampaignBattle.Fighting);
            Assert.AreEqual("compact", runner.Session.Factions[0]);
            Assert.AreEqual("dominion", runner.Session.Factions[2], "the first nation under the Banner");
            Assert.AreEqual(SiegeTowns.CityRace(runner.Match.Defs), runner.Session.Races[BlackSpire.City]);

            runner.DebugBotPlaysHuman = true;
            yield return SimWait.Ticks(runner, 3);
            var hud = Object.FindAnyObjectByType<HudController>();
            var doc = hud.GetComponent<UIDocument>();
            var readout = hud.Root.Q("siege-readout");
            Assert.AreEqual(DisplayStyle.Flex, readout.resolvedStyle.display, "the towns' readout shows");
            StringAssert.Contains("5%", hud.Root.Q<Label>("siege-ward").text);
            Assert.AreEqual("Brass Dominion", hud.Root.Q("siege-town-2").Q<Label>().text, "an ally is called by its nation");
            Assert.AreEqual("dominion", FactionLook.Of(s, 2), "and its town wears that nation's houses");
            Assert.IsNotNull(hud.Minimap, "the minimap is there");
            var rts = Object.FindAnyObjectByType<RtsCamera>();
            var map = s.Map;
            var hall = new Vector3(map.TownHalls[0].X + 5f, 0, map.TownHalls[0].Y + 5f);
            var city = new Vector3(map.Width * 0.5f, 0, map.Height * 0.5f);
            rts.LookAt(hall, 24f);
            yield return Shot(doc, "1-home");
            rts.LookAt(new Vector3(map.TownHalls[2].X + 1f, 0, map.TownHalls[2].Y + 1f), 24f);
            yield return Shot(doc, "1-ally");
            rts.LookAt(city, 30f);
            yield return Shot(doc, "2-city");
            rts.LookAt(new Vector3(46f, 0, 45f), 20f);
            yield return Shot(doc, "3-causeway");
            Above(map);

            // Four minutes at speed, the player's town played by a bot, then a look at the fight.
            runner.DebugSpeed = 24;
            giveUp = Time.realtimeSinceStartup + 300f;
            while (s.Tick < 2400 && s.Winner == Winner.None && Time.realtimeSinceStartup < giveUp) yield return null;
            runner.DebugSpeed = 1;
            Assert.GreaterOrEqual(s.Tick, 2400, "four minutes ran");
            Assert.AreEqual(Winner.None, s.Winner);
            var front = city;
            foreach (var h in s.Heroes) { var u = HeroSystem.HeroUnit(s, h); if (u != null && h.Owner == 0) { front = WorldSpace.FromMilli(u.Pos); break; } }
            rts.LookAt(front, 20f);
            yield return Shot(doc, "4-front");

            runner.Enqueue(new Resign { Player = BlackSpire.City });
            giveUp = Time.realtimeSinceStartup + 30f;
            while (s.Winner == Winner.None && Time.realtimeSinceStartup < giveUp) yield return null;
            Assert.AreEqual(Winner.Player0, s.Winner, "the city gone, the four towns win");
            for (int f = 0; f < 20; f++) yield return null;
            yield return Shot(doc, "5-won");

            CampaignBattle.Finish(s.Winner, runner.HumanPlayer, runner.Session.Seed);
            menu = null;
            giveUp = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < giveUp && (menu == null || menu.Campaign == null)) { yield return null; menu = Object.FindAnyObjectByType<MainMenu>(); }
            Assert.IsNotNull(menu, "back in the menu");
            screen = (CampaignScreen)menu.Campaign;
            Assert.IsNull(CampaignBattle.Fighting);
            Assert.AreEqual(screen.Game.Player, screen.Game.Owner(screen.Game.Spire), "the Spire is taken");
            Assert.IsTrue(screen.Game.Over, "and the campaign won");
            LogAssert.NoUnexpectedReceived();
            if (!hadWinter) CampaignUnlocks.ForgetLongWinter();
            CampaignSaveSystem.Delete();
            menu.ShowTitle();
        }

        // The other ending: all four towns fall, the end screen says so, and the campaign is still there to try again.
        [UnityTest, Timeout(600000)]
        public IEnumerator ALostFinalBattleGoesBackToTheCampaign()
        {
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            CampaignSaveSystem.Delete();
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return null;
            yield return null;
            var menu = Object.FindAnyObjectByType<MainMenu>();
            menu.ShowCampaign();
            var screen = (CampaignScreen)menu.Campaign;
            screen.StartNew("compact", 5);
            yield return null;
            ToTheSpire(screen.Game);
            screen.Refresh();
            Clear(screen);
            Assert.AreEqual(ActionResult.Ok, screen.Attack(screen.Game.Spire));
            screen.FightBattle();
            MatchRunner runner = null;
            float giveUp = Time.realtimeSinceStartup + 90f;
            while (Time.realtimeSinceStartup < giveUp && (runner == null || runner.Match == null)) { yield return null; runner = Object.FindAnyObjectByType<MatchRunner>(); }
            Assert.IsNotNull(runner, "the match scene loaded");
            var s = runner.Match.State;
            yield return SimWait.Ticks(runner, 10);
            // The player's own town first: the others fight on without it.
            runner.Enqueue(new Resign { Player = 0 });
            yield return SimWait.Ticks(runner, 30);
            Assert.IsTrue(SeatSystem.IsOut(s, 0));
            Assert.AreEqual(Winner.None, s.Winner, "three towns still stand");
            foreach (int p in new[] { 2, 3, 4 }) runner.Enqueue(new Resign { Player = p });
            giveUp = Time.realtimeSinceStartup + 30f;
            while (s.Winner == Winner.None && Time.realtimeSinceStartup < giveUp) yield return null;
            Assert.AreEqual(Winner.Player1, s.Winner, "the city has outlasted all four");
            for (int f = 0; f < 20; f++) yield return null;
            var lost = Object.FindAnyObjectByType<HudController>().GetComponent<UIDocument>();
            Assert.AreEqual(6, lost.rootVisualElement.Q("end-summary-table").childCount, "a head and five towns");
            yield return Shot(lost, "6-lost");

            CampaignBattle.Finish(s.Winner, runner.HumanPlayer, runner.Session.Seed);
            menu = null;
            giveUp = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < giveUp && (menu == null || menu.Campaign == null)) { yield return null; menu = Object.FindAnyObjectByType<MainMenu>(); }
            Assert.IsNotNull(menu, "back in the menu");
            screen = (CampaignScreen)menu.Campaign;
            Assert.IsNull(CampaignBattle.Fighting);
            Assert.IsNull(screen.Game.State.Pending, "the battle is settled");
            Assert.AreEqual(screen.Game.Elder, screen.Game.Owner(screen.Game.Spire), "the hags keep the Spire");
            Assert.IsFalse(screen.Game.Over, "and the campaign goes on");
            LogAssert.NoUnexpectedReceived();
            CampaignSaveSystem.Delete();
            menu.ShowTitle();
        }

        // Act III set down by hand: the Kin sworn, the two others taken, the Spire open.
        static void ToTheSpire(CampaignGame game)
        {
            int p = game.Player, elder = game.Elder;
            for (int i = 1; i < game.MaxSpine; i++) if (game.State.DiscoveredBy[game.SpineTerritory(i)] < 0) game.State.DiscoveredBy[game.SpineTerritory(i)] = game.Defs.Faction("saints");
            game.State.ElderEntered = true;
            game.State.Factions[elder].Alive = true;
            foreach (int h in game.Homes(elder)) game.State.Owner[h] = elder;
            game.State.Owner[game.Defs.Territory("t31")] = p;
            game.State.Factions[p].Food = 5000; game.State.Factions[p].Gold = 5000;
            int kin = game.Defs.Faction("kin");
            game.State.Stances[game.State.Pair(p, kin)] = game.State.Stances[game.State.Pair(kin, p)] = Stance.Pact;
            game.State.Relation[game.State.Pair(p, kin)] = game.State.Relation[game.State.Pair(kin, p)] = 60;
            Assert.AreEqual(ActionResult.Ok, game.Swear(kin));
            game.State.Owner[game.Capital(game.Defs.Faction("dominion"))] = p;
            game.State.Owner[game.Capital(game.Defs.Faction("saints"))] = p;
        }

        static void Clear(CampaignScreen s)
        {
            for (int guard = 0; guard < 40; guard++)
            {
                if (s.CardShown == CampaignScreen.Card.Discovery) s.ReadDiscovery();
                else if (s.CardShown == CampaignScreen.Card.Story) s.ReadStory();
                else return;
            }
        }

        IEnumerator Shot(UIDocument doc, string name)
        {
            settings = doc.panelSettings;
            var ui = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            settings.targetTexture = ui;
            settings.clearColor = true;
            settings.colorClearValue = new Color(0f, 0f, 0f, 0f);
            for (int f = 0; f < 12; f++) yield return null;
            var world = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            var cam = Camera.main;
            if (cam != null) { var before = cam.targetTexture; cam.targetTexture = world; cam.Render(); cam.targetTexture = before; }
            var a = Read(world); var b = Read(ui);
            var pa = a.GetPixels32(); var pb = b.GetPixels32();
            for (int i = 0; i < pa.Length; i++)
            {
                float k = 1f - pb[i].a / 255f;
                pa[i] = new Color32((byte)Mathf.Min(255f, pb[i].r + pa[i].r * k), (byte)Mathf.Min(255f, pb[i].g + pa[i].g * k), (byte)Mathf.Min(255f, pb[i].b + pa[i].b * k), 255);
            }
            a.SetPixels32(pa);
            Save(a, name);
            Object.Destroy(a); Object.Destroy(b);
            settings.targetTexture = null;
            settings.clearColor = false;
            yield return null;
            ui.Release(); Object.Destroy(ui);
            world.Release(); Object.Destroy(world);
        }

        static void Above(MapDef map)
        {
            var go = new GameObject("Above");
            var cam = go.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = map.Width * 0.52f;
            cam.transform.SetPositionAndRotation(new Vector3(map.Width * 0.5f, 120f, map.Height * 0.5f), Quaternion.Euler(90f, 0f, 0f));
            cam.farClipPlane = 400f;
            var rt = new RenderTexture(1024, 1024, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = null;
            var t = Read(rt);
            Save(t, "0-above");
            Object.Destroy(t); Object.Destroy(go);
            rt.Release(); Object.Destroy(rt);
        }

        static Texture2D Read(RenderTexture rt)
        {
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var t = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            t.Apply();
            RenderTexture.active = prev;
            return t;
        }

        static void Save(Texture2D t, string name)
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(Path.Combine(Folder, name + ".png"), t.EncodeToPNG());
        }
    }
}
