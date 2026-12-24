using System.Collections;
using System.IO;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // LAN: with AOV_LAN_SHOTS=<folder>, pictures of what a person at the second town sees (the ground, the panels and the
    // minimap in one picture) and of the LAN pages, at 1366 x 768. Without the folder it takes none.
    public class LanShotsTest
    {
        const int Port = 47798;
        static string Folder { get { return System.Environment.GetEnvironmentVariable("AOV_LAN_SHOTS"); } }
        PanelSettings settings;
        KeptPrefs kept;

        [NUnit.Framework.SetUp]
        public void Keep() { kept = new KeptPrefs(LanTest.Picks); }

        [NUnit.Framework.TearDown]
        public void PutBack()
        {
            if (settings != null) { settings.targetTexture = null; settings.clearColor = false; }
            settings = null;
            LanGame.Clear();
            LanGame.Port = LanLink.Port;
            kept.Dispose();
        }

        [UnityTest, NUnit.Framework.Timeout(400000)]
        public IEnumerator FromTheSecondTown()
        {
            if (string.IsNullOrEmpty(Folder)) yield break;
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var hud = Object.FindAnyObjectByType<HudController>();
            runner.HumanPlayer = 1;
            runner.DebugBotPlaysHuman = true;
            runner.Restart();
            while (runner.Match.State.Tick < 5000) { runner.DebugFastForward(100); yield return null; }
            var s = runner.Match.State;
            var rts = Camera.main.GetComponent<RtsCamera>();
            var home = s.Map.TownHalls[1];
            rts.LookAt(new Vector3(home.X - 7f, 0f, home.Y - 1f), rts.Height);
            yield return SimWait.Ticks(runner, 12);
            yield return Shot(hud.GetComponent<UIDocument>(), "seat-town");
            // Where the most soldiers of both towns stand together.
            Unit best = null; int most = -1;
            foreach (var u in s.Units)
            {
                if (u.Hp <= 0 || u.Owner != 1) continue;
                int own = 0, other = 0;
                foreach (var v in s.Units)
                {
                    if (v.Hp <= 0 || v.Owner < 0 || v.Owner > 1) continue;
                    long dx = v.Pos.X - u.Pos.X, dy = v.Pos.Y - u.Pos.Y;
                    if (dx * dx + dy * dy < 81L * 1000 * 1000) { if (v.Owner == 1) own++; else other++; }
                }
                int score = Mathf.Min(own, other) * 10 + own + other;
                if (score > most) { most = score; best = u; }
            }
            if (best != null) rts.LookAt(WorldSpace.FromMilli(best.Pos), rts.Height * 0.8f);
            Debug.Log("[lan shots] fight picture score " + most + " at tick " + s.Tick);
            yield return SimWait.Ticks(runner, 2);
            yield return Shot(hud.GetComponent<UIDocument>(), "seat-fight");
        }

        [UnityTest, NUnit.Framework.Timeout(400000)]
        public IEnumerator ThePages()
        {
            if (string.IsNullOrEmpty(Folder)) yield break;
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            PlayerPrefs.SetString(MainMenu.LanNameKey, "Ann");
            LanGame.Port = Port;
            MenuShot.ForcedSeed = 1000;
            yield return SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            for (int f = 0; f < 10; f++) yield return null;
            var menu = Object.FindAnyObjectByType<MainMenu>();
            var doc = menu.GetComponent<UIDocument>();
            menu.ShowLanJoin();
            yield return Shot(doc, "page-join");
            using (new LanSearch(Port + 1, "9|2|" + (int)MapLayout.AshfallCaldera + "|Hosty"))
            using (var hosty = LanLink.Host(out _, Port))
            {
                yield return Within(6f, () => doc.rootVisualElement.Q("lan-game-0") != null);
                yield return Shot(doc, "page-join-found");
                LanGame.Join("127.0.0.1", "Ann");
                yield return Within(5f, () => hosty.TryRead(out _, out _));
                hosty.SendAll("WELCOME|1|77");
                hosty.SendAll("LOBBY|" + new LanSetup { Layout = MapLayout.AshfallCaldera, Weather = "ash", BotLevel = "normal", Races = new[] { "orc", "elf" }, Banners = new[] { Banners.Logos[0] + ":Coyote Gang", Banners.Logos[4] + ":Night Riders" } }.Write() + "|0:1:Hosty:0;1:1:Ann:0");
                yield return Within(5f, () => LanGame.State == LanGame.Phase.Lobby);
                yield return Shot(doc, "page-lobby-joined");
                LanGame.Clear();
            }
            menu.NewGame();
            yield return null;
            menu.HostLan();
            yield return Shot(doc, "page-lobby-alone");
            var bob = Joiner("Bob", "elf", Banners.Logos[4] + ":Night Riders");
            var cyd = Joiner("Cyd", "orc", Banners.Logos[0] + ":Late");
            yield return Within(5f, () => LanGame.Peers.Count == 3);
            cyd.Send(0, "SIDE|1");
            yield return Within(5f, () => LanGame.Peers[2].Side == 1 && LanGame.Setup.Races[1] == "elf");
            yield return Shot(doc, "page-lobby-bob");
            // Here the page lives for two frames only: it is held for its picture.
            LanGame.LoadScene = false;
            LanGame.StartMatch();
            LanGame.LoadScene = true;
            menu.RideOutLan();
            menu.StopAllCoroutines();
            yield return Shot(doc, "page-loading");
            MatchLaunch.StartLan(LanGame.Setup);
            MatchRunner runner = null;
            yield return Within(20f, () => (runner = Object.FindAnyObjectByType<MatchRunner>()) != null && runner.Match != null);
            for (int f = 0; f < 30; f++) yield return null;
            var hud = Object.FindAnyObjectByType<HudController>().GetComponent<UIDocument>();
            bob.Dispose();
            yield return Within(10f, () => LanGame.Status != null && LanGame.Status.Contains("come back"));
            yield return Shot(hud, "page-waiting");
            Object.FindAnyObjectByType<EndScreen>().OpenMenu();
            yield return Shot(hud, "page-esc");
            cyd.Dispose();
        }

        static LanLink Joiner(string name, string race, string banner)
        {
            var link = LanLink.Join("127.0.0.1", out _, Port);
            link.Send(0, "HELLO|" + name + "|" + LanGame.Version + "|0");
            link.Send(0, "MINE|" + race + "|" + banner + "|" + name);
            return link;
        }

        static IEnumerator Within(float seconds, System.Func<bool> done)
        {
            for (float end = Time.realtimeSinceStartup + seconds; !done() && Time.realtimeSinceStartup < end;) yield return null;
        }

        IEnumerator Shot(UIDocument doc, string name)
        {
            if (doc == null) yield break; // the page is gone: this version has no such moment
            settings = doc.panelSettings;
            var rt = new RenderTexture(1366, 768, 24, RenderTextureFormat.ARGB32);
            settings.targetTexture = rt;
            settings.clearColor = true;
            settings.colorClearValue = new Color(0f, 0f, 0f, 0f);
            float until = Time.realtimeSinceStartup + 0.8f;
            for (int f = 0; f < 8 || Time.realtimeSinceStartup < until; f++) yield return null;
            Directory.CreateDirectory(Folder);
            if (Camera.main != null) File.WriteAllBytes(Path.Combine(Folder, name + ".png"), HudThemeShotsTest.Compose(Camera.main, rt));
            settings.targetTexture = null;
            settings.clearColor = false;
            yield return null;
            rt.Release(); Object.Destroy(rt);
        }
    }
}
