using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using AgeOfVillages.Sim.Campaign;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    /// <summary>
    /// The campaign's war table in its states: opening, mid-way, late, close up, with the hags' blight, at Low graphics,
    /// and how long it takes. With AOV_TEXT_SHOTS=folder it writes each state as a picture there, and the times to table-times.txt.
    /// </summary>
    public class CampaignTableTest
    {
        MainMenu menu;
        VisualElement root;
        PanelSettings settings;
        RenderTexture target;
        bool instant;
        int quality;
        readonly List<string> times = new List<string>();

        static string Folder { get { return System.Environment.GetEnvironmentVariable("AOV_TEXT_SHOTS"); } }

        [SetUp] public void Keep() { instant = CampaignMapView.Instant; quality = PlayerPrefs.GetInt(GraphicsQuality.Key, -1); }

        [TearDown]
        public void PutBack()
        {
            CampaignMapView.Instant = instant;
            if (quality < 0) PlayerPrefs.DeleteKey(GraphicsQuality.Key); else PlayerPrefs.SetInt(GraphicsQuality.Key, quality);
            Size(0, 0);
            CampaignSaveSystem.Delete();
        }

        void Size(int w, int h)
        {
            if (settings == null) return;
            settings.targetTexture = null; settings.clearColor = false;
            if (target != null) { target.Release(); Object.Destroy(target); target = null; }
            if (w == 0) return;
            target = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            settings.targetTexture = target; settings.clearColor = true; settings.colorClearValue = new Color(0.1f, 0.07f, 0.05f, 1f);
        }

        static IEnumerator Settle(float seconds = 0.7f)
        {
            float until = Time.realtimeSinceStartup + seconds;
            for (int f = 0; f < 8 || Time.realtimeSinceStartup < until; f++) yield return null;
        }

        IEnumerator Shot(string name, bool settle = true)
        {
            if (settle) yield return Settle(); else yield return null;
            if (string.IsNullOrEmpty(Folder) || target == null) yield break;
            var keep = RenderTexture.active;
            RenderTexture.active = target;
            var t = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            t.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); t.Apply();
            RenderTexture.active = keep;
            System.IO.Directory.CreateDirectory(Folder);
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(Folder, name + ".png"), t.EncodeToPNG());
            Object.Destroy(t);
        }

        static void Free(CampaignScreen s)
        {
            for (int guard = 0; guard < 60; guard++)
            {
                if (s.CardShown == CampaignScreen.Card.Discovery) s.ReadDiscovery();
                else if (s.CardShown == CampaignScreen.Card.Story) s.ReadStory();
                else if (s.CardShown == CampaignScreen.Card.Battle) s.EndBattle(s.Game.AutoResolve(s.Game.State.Pending));
                else return;
            }
        }

        // The last part of a campaign set down by hand: four nations grown into each other, the hags on their homes.
        static void Late(CampaignScreen s)
        {
            var g = s.Game; var d = g.Defs; int p = g.Player;
            for (int k = 1; k < g.MaxSpine; k++) { int t = g.SpineTerritory(k); if (g.State.DiscoveredBy[t] < 0) { g.State.DiscoveredBy[t] = p; g.State.DiscoveredOrder.Add(t); } }
            for (int pass = 0; pass < 4; pass++)
                for (int i = 0; i < d.Territories.Count; i++)
                {
                    if (g.State.Owner[i] >= 0 || d.Territories[i].Unknown && !g.IsDiscovered(i) || i % 7 == 3) continue;
                    foreach (int n in d.Territories[i].Links) if (g.State.Owner[n] >= 0) { g.State.Owner[i] = g.State.Owner[n]; break; }
                }
            g.State.ElderEntered = true; g.State.Factions[g.Elder].Alive = true;
            foreach (int h in g.Homes(g.Elder)) g.State.Owner[h] = g.Elder;
            for (int b = 0; b <= 5; b++) if (!g.State.Beats.Contains(b)) g.State.Beats.Add(b);
            for (int i = 0; i < d.Territories.Count; i++) if (g.State.Owner[i] >= 0) g.State.Fort[i] = i % 4;
            foreach (int h in g.Homes(g.Elder))
            {
                g.State.Blight[h] = 100;
                foreach (int n in d.Territories[h].Links) if (g.State.Owner[n] != g.Elder && g.State.Owner[n] >= 0) g.State.Blight[n] = 60;
            }
            s.Refresh();
            Free(s);
        }

        IEnumerator Open(string faction)
        {
            menu.ShowTitle();
            CampaignSaveSystem.Delete();
            menu.ShowCampaign();
            var screen = (CampaignScreen)menu.Campaign;
            screen.StartNew(faction, 5);
            yield return null;
            Free(screen);
        }

        // How long one picture takes, the graphics card's part included (one point is read back, which waits for it).
        void Measure(CampaignScreen s, string what)
        {
            var table = s.Map.Table;
            var one = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            var watch = new Stopwatch();
            double worst = 0, sum = 0; const int frames = 60;
            for (int f = -10; f < frames; f++)
            {
                watch.Restart();
                table.Hover = f & 1; // so that Low draws every time as well
                table.Frame(10f + f / 60f, 1f / 60f, false);
                var keep = RenderTexture.active; RenderTexture.active = table.Picture; one.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); RenderTexture.active = keep;
                if (f < 0) continue;
                double ms = watch.Elapsed.TotalMilliseconds; sum += ms; if (ms > worst) worst = ms;
            }
            Object.Destroy(one);
            times.Add(what + ": " + table.Picture.width + "x" + table.Picture.height + ", one picture " + (sum / frames).ToString("0.00") + " ms, worst " + worst.ToString("0.00") + " ms");
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator TheTableShowsEveryStateOfTheWar()
        {
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            PlayerPrefs.SetInt(GraphicsQuality.Key, (int)GraphicsQuality.Level.High);
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return null; yield return null;
            menu = Object.FindAnyObjectByType<MainMenu>();
            root = menu.GetComponent<UIDocument>().rootVisualElement;
            settings = menu.GetComponent<UIDocument>().panelSettings;
            Size(1920, 1080);
            var watch = Stopwatch.StartNew();
            yield return Open("compact");
            times.Add("opening the map, all at once: " + watch.ElapsedMilliseconds + " ms");
            var screen = (CampaignScreen)menu.Campaign;
            var map = screen.Map; var game = screen.Game; int p = game.Player;
            Assert.IsTrue(map.Table.Ready, "the land is built");
            yield return Shot("1-start-1920");
            Assert.IsNotNull(root.Q("campaign-map-content").resolvedStyle.backgroundImage.renderTexture, "and shown");
            int pick = game.Targets(p)[0];
            screen.SelectRegion(pick); map.ShowTip(pick);
            yield return Shot("2-picked-1920");
            map.HideTip();
            Size(1366, 768);
            yield return Shot("2-picked-1366");
            Size(1920, 1080);
            yield return Settle();
            Measure(screen, "High, whole table");

            map.ZoomBy(3.2f); map.Table.LookAt(game.Capital(p));
            yield return Shot("3-close-home-1920");
            Measure(screen, "High, close up");
            map.ZoomBy(0.01f);

            for (int n = 0; n < 9 && !game.Over; n++)
            {
                var targets = game.Targets(p);
                if (targets.Count > 0 && screen.AttackBlock(targets[n % targets.Count]) == null) screen.Attack(targets[n % targets.Count]);
                Free(screen); screen.EndTurn(); Free(screen);
            }
            yield return Shot("4-mid-1920");

            Late(screen);
            screen.SelectRegion(game.Capital(p));
            yield return Shot("5-late-1920");
            map.ZoomBy(2.6f); map.Table.LookAt(game.Homes(game.Elder)[0]);
            yield return Shot("6-close-hags-1920");
            map.Table.LookAt(game.Capital(game.Defs.Faction("kin")));
            yield return Shot("7-close-kin-1920");
            map.Table.LookAt(game.Capital(game.Defs.Faction("dominion")));
            yield return Shot("8-close-dominion-1920");
            map.Table.LookAt(game.Capital(game.Defs.Faction("saints")));
            yield return Shot("9-close-saints-1920");
            map.Table.Dusk = 1f;
            yield return Shot("10-dusk-1920");
            map.Table.Dusk = -1f;
            map.ZoomBy(0.01f);
            Size(1366, 768);
            yield return Shot("11-late-1366");

            PlayerPrefs.SetInt(GraphicsQuality.Key, (int)GraphicsQuality.Level.Low);
            yield return Open("kin");
            screen = (CampaignScreen)menu.Campaign;
            yield return Shot("12-low-1366");
            Measure(screen, "Low, whole table");

            // Built over several frames, as the player gets it.
            CampaignMapView.Instant = false;
            PlayerPrefs.SetInt(GraphicsQuality.Key, (int)GraphicsQuality.Level.High);
            watch.Restart();
            yield return Open("saints");
            screen = (CampaignScreen)menu.Campaign;
            long longest = 0; var one = new Stopwatch();
            int frames = 0;
            for (; watch.ElapsedMilliseconds < 60000 && !screen.Map.Table.Ready; frames++) { one.Restart(); yield return null; longest = System.Math.Max(longest, one.ElapsedMilliseconds); }
            times.Add("opening in the background: " + watch.ElapsedMilliseconds + " ms over " + frames + " frames, longest frame " + longest + " ms");
            if (!string.IsNullOrEmpty(Folder)) System.IO.File.WriteAllLines(System.IO.Path.Combine(Folder, "table-times.txt"), times);
            Assert.IsTrue(screen.Map.Table.Ready, "the land is built in the background");
            var table = screen.Map.Table;
            map = screen.Map; game = screen.Game; p = game.Player;
            yield return Settle(1.2f);
            Size(1920, 1080);
            yield return Settle();

            // Turns with the marches on show: pictures on the way, none longer than eight seconds, one skipped with Esc.
            float longestShow = 0f; int shows = 0, taken = 0;
            for (int n = 0; n < 12 && !game.Over && shows < 5; n++)
            {
                var targets = game.Targets(p);
                if (targets.Count > 0 && screen.AttackBlock(targets[0]) == null) { screen.Attack(targets[0]); screen.EndBattle(screen.Game.AutoResolve(screen.Game.State.Pending)); if (!map.Playing) Free(screen); }
                if (map.Playing) { map.Skip(); Free(screen); }
                if (game.Over) break;
                screen.EndTurn();
                if (!map.Playing) { Free(screen); continue; }
                Assert.AreEqual(CampaignScreen.Card.None, screen.CardShown, "no card over the marches");
                shows++;
                float from = Time.time;
                if (shows == 3)
                {
                    yield return null;
                    menu.Back();
                    Assert.IsFalse(map.Playing, "Esc skips the marches");
                    Assert.AreEqual(MainMenu.Screen.Campaign, menu.Showing, "and stays on the map");
                }
                else
                {
                    int f = 0;
                    while (map.Playing && Time.time - from < 12f)
                    {
                        yield return null;
                        if (taken < 24 && ++f % 14 == 8) { yield return Shot("march-" + shows + "-" + f.ToString("000"), false); taken++; }
                    }
                    longestShow = Mathf.Max(longestShow, Time.time - from);
                }
                Assert.IsFalse(map.Playing, "the marches end");
                Free(screen);
                if (map.Playing) { map.Skip(); Free(screen); }
                for (int i = 0; i < game.TerritoryCount; i++) Assert.AreEqual(game.Owner(i), map.Table.Region(i).Holder, "the table shows the rules' map, region " + i);
                if (shows == 2) yield return Shot("13-threats-1920");
            }
            Assert.Greater(shows, 2, "rivals marched");
            Assert.Less(longestShow, 8.5f, "a round's marches are over within eight seconds");
            times.Add("longest round of marches on show: " + longestShow.ToString("0.0") + " s");
            map.ZoomBy(2.5f); map.Table.LookAt(game.Capital(p));
            yield return Settle(1.5f);
            yield return Shot("14-alive-1920");
            menu.ShowTitle();
            yield return null; yield return null;
            Assert.IsNull(table.Picture, "closing the map frees its picture");
            foreach (var m in Resources.FindObjectsOfTypeAll<Mesh>()) Assert.IsFalse(m.name.StartsWith("War table"), "left behind: " + m.name);
            LogAssert.NoUnexpectedReceived();
            foreach (string t in times) UnityEngine.Debug.Log("War table: " + t);
            if (!string.IsNullOrEmpty(Folder)) System.IO.File.WriteAllLines(System.IO.Path.Combine(Folder, "table-times.txt"), times);
        }
    }
}
