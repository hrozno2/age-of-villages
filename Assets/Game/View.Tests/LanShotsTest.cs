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

        [NUnit.Framework.TearDown]
        public void PutBack()
        {
            if (settings != null) { settings.targetTexture = null; settings.clearColor = false; }
            settings = null;
            LanGame.Clear();
            LanGame.Port = LanLink.Port;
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
            LanGame.Port = Port;
            MenuShot.ForcedSeed = 1000;
            yield return SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            for (int f = 0; f < 10; f++) yield return null;
            var menu = Object.FindAnyObjectByType<MainMenu>();
            var doc = menu.GetComponent<UIDocument>();
            menu.ShowLanJoin();
            yield return Shot(doc, "page-join");
            menu.NewGame();
            yield return null;
            menu.HostLan();
            yield return Shot(doc, "page-lobby-alone");
            var bob = LanLink.Join("127.0.0.1", out _, Port);
            bob.Send(0, "HELLO|Bob|" + LanGame.Version);
            float end = Time.realtimeSinceStartup + 5f;
            while (LanGame.Peers.Count < 2 && Time.realtimeSinceStartup < end) yield return null;
            yield return Shot(doc, "page-lobby-bob");
            LanGame.StartMatch();
            for (int f = 0; f < 2; f++) yield return null;
            yield return Shot(doc, "page-loading");
            MatchRunner runner = null;
            end = Time.realtimeSinceStartup + 20f;
            while ((runner = Object.FindAnyObjectByType<MatchRunner>()) == null && Time.realtimeSinceStartup < end) yield return null;
            for (int f = 0; f < 30; f++) yield return null;
            var hud = Object.FindAnyObjectByType<HudController>();
            Object.FindAnyObjectByType<EndScreen>().OpenMenu();
            yield return Shot(hud.GetComponent<UIDocument>(), "page-esc");
            bob.Dispose();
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
