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
    /// Every twist of the campaign played on screen for some minutes, launched from its land's card, and the deals' panels.
    /// Fails on any error in the log. Pictures go to ~/.cache/age-of-villages/twist-shots.
    /// </summary>
    public class CampaignTwistShotsTest
    {
        static string Folder { get { return Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), ".cache/age-of-villages/twist-shots"); } }

        PanelSettings settings;
        KeptPrefs kept;

        [SetUp]
        public void Silence()
        {
            kept = new KeptPrefs(MatchAudio.MutedKey, GameSettings.TutorialOfferedKey);
            PlayerPrefs.SetInt(MatchAudio.MutedKey, 1); PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            AudioListener.volume = 0f; // the owner may be at the Mac
        }

        [TearDown]
        public void PutBack()
        {
            kept.Dispose();
            FogOfWar.Force = null;
            if (settings != null) { settings.targetTexture = null; settings.clearColor = false; }
            settings = null;
        }

        static IEnumerator Settle(float seconds) { for (float until = Time.realtimeSinceStartup + seconds; Time.realtimeSinceStartup < until;) yield return null; }

        // The campaign's map with one land beside the player's, everything on the trail found and the stores full.
        IEnumerator Beside(string land, System.Action<CampaignScreen, MainMenu, int> with)
        {
            CampaignSaveSystem.Delete();
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return null;
            yield return null;
            var menu = Object.FindAnyObjectByType<MainMenu>();
            menu.ShowCampaign();
            var screen = (CampaignScreen)menu.Campaign;
            screen.StartNew("compact", 5);
            yield return null;
            var g = screen.Game;
            int t = g.Defs.Territory(land), p = g.Player;
            for (int k = 1; k < g.MaxSpine; k++) { int x = g.SpineTerritory(k); if (x != t && g.State.DiscoveredBy[x] < 0) g.State.DiscoveredBy[x] = p; }
            foreach (int n in g.Defs.Territories[t].Links) { g.State.Owner[n] = p; break; }
            g.State.Factions[p].Food = g.State.Factions[p].Gold = 5000;
            screen.Refresh();
            Clear(screen);
            with(screen, menu, t);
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

        [UnityTest, Timeout(300000)]
        public IEnumerator WhatIsNewIsExplainedOnceBeforeTheBattle([Values("t02", "t19")] string land)
        {
            TrainingProgress.Prefix = "test.news.";
            BattleNewsHud.Off = false;
            var told = new System.Collections.Generic.List<string>();
            try
            {
                CampaignScreen screen = null; int t = -1;
                yield return Beside(land, (s, m, i) => { screen = s; t = i; });
                Assert.AreEqual(ActionResult.Ok, screen.Attack(t));
                screen.FightBattle();
                MatchRunner runner = null; VisualElement card = null;
                for (float end = Time.realtimeSinceStartup + 90f; Time.realtimeSinceStartup < end && (card == null || card.resolvedStyle.display == DisplayStyle.None);)
                {
                    yield return null;
                    runner = Object.FindAnyObjectByType<MatchRunner>();
                    var h = Object.FindAnyObjectByType<HudController>();
                    if (runner != null && runner.Match != null && h != null) card = h.GetComponent<UIDocument>().rootVisualElement.Q(BattleNewsHud.LayerName);
                }
                var doc = Object.FindAnyObjectByType<HudController>().GetComponent<UIDocument>();
                told = BattleNewsHud.Of(CampaignBattle.Fighting, runner.Match.State);
                Assert.Greater(told.Count, 1);
                foreach (var id in told) Assert.IsNotNull(card.Q("battle-news-" + id), id + " is explained");
                foreach (var l in card.Query<Label>().ToList()) { Assert.IsNotEmpty(l.text); StringAssert.DoesNotContain("{", l.text); }
                int tick = runner.Match.State.Tick;
                yield return Settle(1f);
                Assert.AreEqual(tick, runner.Match.State.Tick, "the match waits");
                foreach (int w in new[] { 1920, 1366 })
                    yield return Shot(doc, land + "-news-" + w, true, w, w == 1920 ? 1080 : 768, () =>
                    {
                        var c = card.Q("battle-news-card").worldBound; var all = card.worldBound;
                        Assert.IsTrue(c.yMin >= all.yMin && c.yMax <= all.yMax, "the card fits the screen");
                        Assert.LessOrEqual(card.Q("battle-news-go").worldBound.yMax, c.yMax + 1f, "its button is on it");
                    });
                using (var e = new NavigationSubmitEvent { target = card.Q("battle-news-go") }) card.Q("battle-news-go").SendEvent(e);
                yield return Settle(1f);
                Assert.AreEqual(DisplayStyle.None, card.resolvedStyle.display);
                Assert.Greater(runner.Match.State.Tick, tick, "the match goes on");
                foreach (var id in told) Assert.IsTrue(TrainingProgress.Done("campaign.news." + id), id + " is not told again");
            }
            finally
            {
                foreach (var id in told) PlayerPrefs.DeleteKey(TrainingProgress.Prefix + "done.campaign.news." + id);
                TrainingProgress.Prefix = TrainingProgress.DefaultPrefix;
                BattleNewsHud.Off = true;
                CampaignSaveSystem.Delete();
            }
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator ATwistPlaysAndShows([Values("t13", "t06", "t09", "t20", "t23", "t14", "t26", "t21", "t25")] string land)
        {
            CampaignScreen screen = null; MainMenu menu = null; int t = -1;
            yield return Beside(land, (s, m, i) => { screen = s; menu = m; t = i; });
            Assert.AreEqual(ActionResult.Ok, screen.Attack(t));
            yield return Settle(1f);
            yield return Shot(menu.GetComponent<UIDocument>(), land + "-card", false);
            screen.FightBattle();

            MatchRunner runner = null;
            float giveUp = Time.realtimeSinceStartup + 90f;
            while (Time.realtimeSinceStartup < giveUp && (runner == null || runner.Match == null)) { yield return null; runner = Object.FindAnyObjectByType<MatchRunner>(); }
            Assert.IsNotNull(runner, "the match scene loaded");
            var st = runner.Match.State; var twist = st.Mission.Twist;
            Assert.AreNotEqual(BattleTwist.None, st.Mission.Spec.Twists);
            runner.DebugBotPlaysHuman = true;
            yield return SimWait.Ticks(runner, 3);
            var doc = Object.FindAnyObjectByType<HudController>().GetComponent<UIDocument>();
            var rts = Object.FindAnyObjectByType<RtsCamera>();
            yield return Shot(doc, land + "-1-start", true);
            if (land == "t20" || land == "t23" || land == "t26") FogOfWar.Force = false; // the beams and the hole are the picture here
            if (land == "t23")
            {
                runner.DebugSpeed = 24;
                giveUp = Time.realtimeSinceStartup + 200f;
                while (twist.Holes.Count == 0 && st.Winner == Winner.None && Time.realtimeSinceStartup < giveUp) yield return null;
                runner.DebugSpeed = 1;
                Assert.Greater(twist.Holes.Count, 0, "a tunnel was dug");
                rts.LookAt(Look(st, twist), 16f);
                yield return Shot(doc, land + "-hole", true);
            }
            if (land == "t20")
            {
                Vector3 sum = Vector3.zero; int n = 0;
                foreach (var b in st.Buildings) if (b.Owner == st.Mission.Spec.Foe && b.Lane == 1 && b.Hp > 0) { sum += new Vector3(b.Origin.X, 0f, b.Origin.Y); n++; }
                Assert.Greater(n, 0, "the keepers' towers stand");
                rts.LookAt(sum / n, 26f);
                yield return Shot(doc, "t20-lights", true);
            }
            foreach (int stop in new[] { 1500, 2700, 3600 })
            {
                runner.DebugSpeed = 24;
                giveUp = Time.realtimeSinceStartup + 200f;
                while (st.Tick < stop && st.Winner == Winner.None && Time.realtimeSinceStartup < giveUp) yield return null;
                runner.DebugSpeed = 1;
                if (st.Winner != Winner.None) break;
                Assert.GreaterOrEqual(st.Tick, stop, "the match ran");
                rts.LookAt(Look(st, twist), 16f);
                yield return Shot(doc, land + "-" + stop, true);
            }
            LogAssert.NoUnexpectedReceived();
            if (st.Winner == Winner.None) { runner.Enqueue(new Resign { Player = 1 }); yield return SimWait.Ticks(runner, 10); }
            CampaignBattle.Finish(st.Winner, runner.HumanPlayer, runner.Session.Seed);
            menu = null;
            giveUp = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < giveUp && (menu == null || menu.Campaign == null)) { yield return null; menu = Object.FindAnyObjectByType<MainMenu>(); }
            Assert.IsNotNull(menu, "back on the map");
            Assert.IsNull(((CampaignScreen)menu.Campaign).Game.State.Pending, "the battle counts");
            LogAssert.NoUnexpectedReceived();
            CampaignSaveSystem.Delete();
            menu.ShowTitle();
        }

        // Where the twist is to be seen, else the player's foremost hero.
        static Vector3 Look(MatchState s, TwistState t)
        {
            foreach (var r in t.Raiders) { var u = s.Units.Find(x => x.Id == r.Id); if (u != null) return WorldSpace.FromMilli(u.Pos); }
            foreach (int id in t.Risen) { var u = s.Units.Find(x => x.Id == id); if (u != null) return WorldSpace.FromMilli(u.Pos); }
            foreach (int id in t.Holes) { var b = s.Buildings.Find(x => x.Id == id); if (b != null) return new Vector3(b.Origin.X, 0f, b.Origin.Y); }
            foreach (int id in t.False) { var b = s.Buildings.Find(x => x.Id == id); if (b != null) return new Vector3(b.Origin.X, 0f, b.Origin.Y); }
            foreach (var x in t.Sleepers) return WorldSpace.FromMilli(x.At);
            foreach (var h in s.Heroes) { var u = HeroSystem.HeroUnit(s, h); if (u != null && h.Owner == 0) return WorldSpace.FromMilli(u.Pos); }
            return new Vector3(s.Map.Width * 0.5f, 0f, s.Map.Height * 0.5f);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator ADealShowsAndCanBeMade([Values("t18", "t20", "t07", "t08", "t12")] string land)
        {
            CampaignScreen screen = null; MainMenu menu = null; int t = -1;
            yield return Beside(land, (s, m, i) => { screen = s; menu = m; t = i; });
            var doc = menu.GetComponent<UIDocument>();
            screen.SelectRegion(t);
            yield return Settle(1f);
            foreach (int wide in new[] { 1920, 1366 }) yield return Shot(doc, "deal-" + land + "-" + wide, false, wide, wide == 1920 ? 1080 : 768, () =>
            {
                var root = doc.rootVisualElement;
                float foot = root.Q("campaign-side").worldBound.yMax;
                foreach (string b in new[] { "campaign-attack", "campaign-deal" })
                    if (root.Q(b) != null) Assert.LessOrEqual(root.Q(b).worldBound.yMax, foot, b + " is inside the panel at " + wide);
                Assert.LessOrEqual(root.Q("campaign-news").worldBound.yMax, foot, "the news are inside the panel at " + wide);
            });
            var deal = screen.Game.Defs.Deal(t);
            if (deal.Kind == DealKind.Bargain)
            {
                Assert.AreEqual(ActionResult.Ok, screen.Attack(t));
                screen.TakeBargain(true);
                Assert.IsTrue(screen.Game.State.Pending.Bargain);
            }
            else if (deal.Kind != DealKind.Gift) Assert.AreEqual(ActionResult.Ok, screen.MakeDeal(t), screen.DealBlock(deal));
            yield return Settle(1f);
            yield return Shot(doc, "deal-" + land + "-made", false);
            LogAssert.NoUnexpectedReceived();
            CampaignSaveSystem.Delete();
            menu.ShowTitle();
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator AFriendsBattleIsOffered()
        {
            CampaignScreen screen = null; MainMenu menu = null;
            yield return Beside("t02", (s, m, i) => { screen = s; menu = m; });
            bool asked = false;
            for (int seed = 1; seed <= 20 && !asked; seed++)
            {
                screen.StartNew("compact", seed);
                var g = screen.Game;
                int p = g.Player, kin = g.Defs.Faction("kin");
                for (int turn = 0; turn < 40 && !g.Over && !asked; turn++)
                {
                    if (g.Alive(kin) && g.StanceOf(p, kin) == Stance.Peace) g.State.Relation[g.State.Pair(p, kin)] = g.State.Relation[g.State.Pair(kin, p)] = 40;
                    g.EndTurn();
                    while (!g.Over && g.State.Phase == CampaignPhase.Battle && !asked)
                        if (g.State.Pending.Rescue) asked = true; else g.Resolve(new BattleResult { PlayerWon = true });
                }
            }
            Assert.IsTrue(asked, "a friend was attacked");
            screen.Refresh();
            Clear(screen);
            yield return Settle(1f);
            var doc = menu.GetComponent<UIDocument>();
            Assert.IsNotNull(doc.rootVisualElement.Q("campaign-stand-aside"));
            yield return Shot(doc, "rescue", false);
            screen.StandAside();
            Assert.IsNull(screen.Game.State.Pending);
            LogAssert.NoUnexpectedReceived();
            CampaignSaveSystem.Delete();
            menu.ShowTitle();
        }

        IEnumerator Shot(UIDocument doc, string name, bool match, int w = 1920, int h = 1080, System.Action check = null)
        {
            settings = doc.panelSettings;
            var ui = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            settings.targetTexture = ui;
            settings.clearColor = true;
            settings.colorClearValue = match ? new Color(0f, 0f, 0f, 0f) : new Color(0.1f, 0.07f, 0.05f, 1f);
            yield return Settle(0.7f);
            var a = Read(ui);
            Directory.CreateDirectory(Folder);
            if (!match) File.WriteAllBytes(Path.Combine(Folder, name + ".png"), a.EncodeToPNG());
            check?.Invoke();
            var cam = match ? Camera.main : null;
            if (cam != null)
            {
                var world = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
                var before = cam.targetTexture; cam.targetTexture = world; cam.Render(); cam.targetTexture = before;
                var b = Read(world);
                var top = a.GetPixels32(); var under = b.GetPixels32();
                for (int i = 0; i < top.Length; i++)
                {
                    float k = 1f - top[i].a / 255f;
                    top[i] = new Color32((byte)Mathf.Min(255f, top[i].r + under[i].r * k), (byte)Mathf.Min(255f, top[i].g + under[i].g * k), (byte)Mathf.Min(255f, top[i].b + under[i].b * k), 255);
                }
                a.SetPixels32(top);
                Object.Destroy(b); world.Release(); Object.Destroy(world);
            }
            File.WriteAllBytes(Path.Combine(Folder, name + ".png"), a.EncodeToPNG());
            Object.Destroy(a);
            settings.targetTexture = null;
            settings.clearColor = false;
            yield return null;
            ui.Release(); Object.Destroy(ui);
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
    }
}
