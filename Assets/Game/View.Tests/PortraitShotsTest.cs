using System.Collections;
using System.IO;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // Portraits round: pictures of the people screen and of the hero bar on the left of a real match, from the same
    // camera every time, at 1366 x 768 and 1920 x 1080. With AOV_PORTRAIT_SHOTS=<folder> they are written there
    // (AOV_SHOT_TAG prefixes the names, "before" or "after"); without it the test only checks that both screens come up
    // without errors.
    public class PortraitShotsTest
    {
        static readonly Vector2Int[] Sizes = { new Vector2Int(1366, 768), new Vector2Int(1920, 1080) };

        PanelSettings settings;

        static string Folder { get { return System.Environment.GetEnvironmentVariable("AOV_PORTRAIT_SHOTS"); } }

        static string Tag
        {
            get
            {
                var t = System.Environment.GetEnvironmentVariable("AOV_SHOT_TAG");
                return string.IsNullOrEmpty(t) ? "shot" : t;
            }
        }

        [UnitySetUp]
        public IEnumerator WaitForStartup() { yield return null; }

        [TearDown]
        public void PutThePanelBack()
        {
            if (settings != null) { settings.targetTexture = null; settings.clearColor = false; }
            settings = null;
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator PicturesOfThePeopleAndTheLeftBar()
        {
            MenuShot.ForcedSeed = 1000;
            yield return SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            for (int f = 0; f < 10; f++) yield return null;
            var menu = Object.FindAnyObjectByType<MainMenu>();
            string race = menu.PlayerRace;
            menu.PickMap(MapLayout.Badlands);
            menu.ShowPeople();
            menu.PickRace("human");
            yield return Shots(menu.GetComponent<UIDocument>(), "people");
            menu.PickRace("orc");
            yield return Shots(menu.GetComponent<UIDocument>(), "people-orc");
            menu.PickRace(race);
            menu.ShowTitle();

            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var hud = Object.FindAnyObjectByType<HudController>();
            runner.DebugBotPlaysHuman = true;
            while (runner.Match.State.Tick < 900 && runner.Match.State.Winner == Winner.None)
            {
                runner.DebugFastForward(100);
                yield return null;
            }
            var s = runner.Match.State;
            var rts = Camera.main.GetComponent<RtsCamera>();
            var home = s.Map.TownHalls[runner.HumanPlayer];
            if (rts != null) rts.LookAt(new Vector3(home.X + 9f, 0f, home.Y + 1f), rts.Height);
            runner.Paused = true;
            yield return Shots(hud.GetComponent<UIDocument>(), "leftbar");
            runner.Paused = false;
        }

        // Every hero's portrait comes out of the studio, in both sides' colours and in every people's look, and no two
        // heroes' portraits of a side look alike (their pictures differ in more than a few pixels' colour). With
        // AOV_PORTRAIT_SHOTS the sheets are written: <tag>-portraits.png (a row a people, the player's side; the last
        // row the other side) and <tag>-portraits-whole.png (the whole figures, to see where the faces sit).
        [UnityTest, Timeout(600000)]
        public IEnumerator EveryHeroHasItsOwnPortrait()
        {
            yield return SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            for (int f = 0; f < 5; f++) yield return null;
            string[] races = { "", "elf", "orc", "glacian", "ancient_elf", "hag" };
            var heroes = PeoplePortraits.Heroes;
            var got = new Texture2D[races.Length + 1, heroes.Length];
            for (int r = 0; r <= races.Length; r++)
                for (int i = 0; i < heroes.Length; i++)
                {
                    int rr = r, ii = i;
                    PortraitStudio.Ask(heroes[i], r == races.Length ? 1 : 0, r == races.Length ? "" : races[r], PortraitStudio.Small, t => got[rr, ii] = t);
                }
            float until = Time.realtimeSinceStartup + 60f;
            while (PortraitStudio.Left > 0 && Time.realtimeSinceStartup < until) yield return null;
            for (int r = 0; r <= races.Length; r++)
                for (int i = 0; i < heroes.Length; i++)
                    Assert.IsNotNull(got[r, i], "a portrait of the " + heroes[i] + " in row " + r);
            for (int r = 0; r <= races.Length; r++)
                for (int i = 0; i < heroes.Length; i++)
                {
                    float filled = Filled(got[r, i]);
                    Assert.Greater(filled, 0.15f, heroes[i] + " in row " + r + " fills the frame (" + filled + ")");
                    Assert.Less(filled, 0.97f, heroes[i] + " in row " + r + " stands on a clear background (" + filled + ")");
                    for (int k = i + 1; k < heroes.Length; k++)
                        Assert.Greater(Apart(got[r, i], got[r, k]), 0.04f, heroes[i] + " and " + heroes[k] + " in row " + r + " look different");
                }
            Sheet(got, "portraits");

            PortraitStudio.WholeFigure = true;
            var whole = new Texture2D[1, heroes.Length];
            for (int i = 0; i < heroes.Length; i++) { int ii = i; PortraitStudio.Ask(heroes[i], 0, "", PortraitStudio.Small + 1, t => whole[0, ii] = t); }
            while (PortraitStudio.Left > 0) yield return null;
            PortraitStudio.WholeFigure = false;
            Sheet(whole, "portraits-whole");
        }

        // The share of the picture the figure covers.
        static float Filled(Texture2D t)
        {
            var px = t.GetPixels32();
            int n = 0;
            for (int i = 0; i < px.Length; i++) if (px[i].a > 128) n++;
            return n / (float)px.Length;
        }

        // How different two pictures are: the mean colour gap, alpha included, 0 to 1.
        static float Apart(Texture2D a, Texture2D b)
        {
            var pa = a.GetPixels32(); var pb = b.GetPixels32();
            double sum = 0;
            for (int i = 0; i < pa.Length; i++)
                sum += (Mathf.Abs(pa[i].r * pa[i].a - pb[i].r * pb[i].a) + Mathf.Abs(pa[i].g * pa[i].a - pb[i].g * pb[i].a)
                    + Mathf.Abs(pa[i].b * pa[i].a - pb[i].b * pb[i].a)) / (3.0 * 255 * 255);
            return (float)(sum / pa.Length);
        }

        static void Sheet(Texture2D[,] cells, string name)
        {
            if (string.IsNullOrEmpty(Folder)) return;
            int rows = cells.GetLength(0), cols = cells.GetLength(1), n = cells[0, 0].width;
            var sheet = new Texture2D(cols * n, rows * n, TextureFormat.RGB24, false);
            var back = new Color(0.16f, 0.11f, 0.08f);
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    var px = cells[r, c].GetPixels();
                    for (int i = 0; i < px.Length; i++) px[i] = Color.Lerp(back, px[i], px[i].a);
                    sheet.SetPixels(c * n, (rows - 1 - r) * n, n, n, px);
                }
            sheet.Apply();
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(Path.Combine(Folder, Tag + "-" + name + ".png"), sheet.EncodeToPNG());
        }

        IEnumerator Shots(UIDocument doc, string name)
        {
            float wait = Time.realtimeSinceStartup + 30f; // the portraits are taken one a frame
            while (PortraitStudio.Left > 0 && Time.realtimeSinceStartup < wait) yield return null;
            settings = doc.panelSettings;
            foreach (var size in Sizes)
            {
                var rt = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32);
                settings.targetTexture = rt;
                settings.clearColor = true;
                settings.colorClearValue = new Color(0f, 0f, 0f, 0f);
                float until = Time.realtimeSinceStartup + 0.9f; // fades and transitions settle (they run in real time)
                for (int f = 0; f < 10 || Time.realtimeSinceStartup < until; f++) yield return null;
                if (!string.IsNullOrEmpty(Folder))
                {
                    Directory.CreateDirectory(Folder);
                    File.WriteAllBytes(Path.Combine(Folder, Tag + "-" + name + "-" + size.x + "x" + size.y + ".png"), HudThemeShotsTest.Compose(Camera.main, rt));
                }
                settings.targetTexture = null;
                settings.clearColor = false;
                yield return null;
                rt.Release(); Object.Destroy(rt);
            }
        }
    }
}
