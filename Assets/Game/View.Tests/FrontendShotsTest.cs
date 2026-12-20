using System.Collections;
using System.Collections.Generic;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // The front end at the three sizes the game is checked at (1366 x 768, 1920 x 1080 and the owner's 3456 x 2234):
    // every screen stays on screen and nothing inside a card leaves it. With AOV_TEXT_SHOTS=<folder> each screen is also
    // written there as a PNG, the menu's 3D backdrop under the UI.
    public class FrontendShotsTest
    {
        // Scaling round: with 720p, a Steam Deck (1280 x 800), 1600 x 900, 1440p, 4K and two ultrawide screens.
        static readonly Vector2Int[] Sizes =
        {
            new Vector2Int(1366, 768), new Vector2Int(1920, 1080), new Vector2Int(3456, 2234),
            new Vector2Int(1280, 720), new Vector2Int(1280, 800), new Vector2Int(1600, 900), new Vector2Int(2560, 1440),
            new Vector2Int(3840, 2160), new Vector2Int(2560, 1080), new Vector2Int(3440, 1440),
        };

        PanelSettings settings;
        readonly Dictionary<string, int> savedInts = new Dictionary<string, int>();

        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
            savedInts.Clear();
            if (PlayerPrefs.HasKey(GameSettings.TutorialOfferedKey)) savedInts[GameSettings.TutorialOfferedKey] = PlayerPrefs.GetInt(GameSettings.TutorialOfferedKey);
        }

        [TearDown]
        public void PutBack()
        {
            if (settings != null) { settings.targetTexture = null; settings.clearColor = false; }
            settings = null;
            if (savedInts.TryGetValue(GameSettings.TutorialOfferedKey, out int v)) PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, v);
            else PlayerPrefs.DeleteKey(GameSettings.TutorialOfferedKey);
        }

        static string Folder { get { return System.Environment.GetEnvironmentVariable("AOV_TEXT_SHOTS"); } }

        [UnityTest, Timeout(900000)]
        public IEnumerator EveryFrontEndScreenFitsAtEverySize()
        {
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 0);
            MenuShot.ForcedSeed = 1000;
            yield return SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            for (int f = 0; f < 10; f++) yield return null;
            var menu = Object.FindAnyObjectByType<MainMenu>();
            var doc = menu.GetComponent<UIDocument>();
            settings = doc.panelSettings;
            var root = doc.rootVisualElement;
            var problems = new List<string>();
            string faction = menu.PlayerFaction, rival = menu.RivalFaction;
            var screens = new List<KeyValuePair<string, System.Action>>
            {
                new KeyValuePair<string, System.Action>("1-title", menu.ShowTitle),
                new KeyValuePair<string, System.Action>("2-load", menu.ShowLoad),
                new KeyValuePair<string, System.Action>("3-settings", menu.ShowSettings),
                new KeyValuePair<string, System.Action>("4-offer", () => { PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 0); menu.NewGame(); }),
                new KeyValuePair<string, System.Action>("5-maps", menu.ShowMaps),
                new KeyValuePair<string, System.Action>("6-team", () => { menu.PickMap(MapLayout.Badlands); menu.ShowTeam(); }),
                new KeyValuePair<string, System.Action>("7-oneLane", () => { menu.ShowMaps(); menu.PickMap(MapLayout.OneLane); }),
                new KeyValuePair<string, System.Action>("8-saints", () => { menu.PickMap(MapLayout.Badlands); menu.PickFaction(FactionArt.Saints); menu.PickRival(FactionArt.Kin); menu.PickComp("powdergang"); }),
                new KeyValuePair<string, System.Action>("9-loading", () => { menu.ShowLoadingPreview(); }),
                new KeyValuePair<string, System.Action>("2-campaign", () => { CampaignSaveSystem.Delete(); menu.ShowCampaign(); }),
                new KeyValuePair<string, System.Action>("2b-campaign-map", () => { var c = (CampaignScreen)menu.Campaign; c.StartNew("compact", 5); c.SelectRegion(c.Game.Targets(c.Game.Player)[0]); c.Map.ShowTip(c.Game.Capital(c.Game.Player)); }),
                new KeyValuePair<string, System.Action>("2c-campaign-battle", () => { var c = (CampaignScreen)menu.Campaign; c.Attack(c.SelectedTerritory); }),
                new KeyValuePair<string, System.Action>("2d-campaign-leaders", () => { var c = (CampaignScreen)menu.Campaign; CampaignFree(c); Press(root, "campaign-leaders"); }),
                new KeyValuePair<string, System.Action>("2e-campaign-supplies", () => { var c = (CampaignScreen)menu.Campaign; c.CloseCard(); Press(root, "campaign-supplies"); }),
                new KeyValuePair<string, System.Action>("2f-campaign-journal", () => { var c = (CampaignScreen)menu.Campaign; c.CloseCard(); Press(root, "campaign-journal"); }),
                new KeyValuePair<string, System.Action>("2g-campaign-later", () => { var c = (CampaignScreen)menu.Campaign; c.CloseCard(); for (int n = 0; n < 6 && !c.Game.Over; n++) { c.EndTurn(); CampaignFree(c); } c.SelectRegion(c.Game.Capital(c.Game.Player)); }),
                new KeyValuePair<string, System.Action>("2h-campaign-zoomed", () => { var c = (CampaignScreen)menu.Campaign; c.Map.ZoomBy(2f); if (c.Game.Targets(c.Game.Player).Count > 0) c.Map.ShowTip(c.Game.Targets(c.Game.Player)[0]); }),
                new KeyValuePair<string, System.Action>("3a-lan-join", () => { LanGame.Clear(); menu.ShowLanJoin(); }),
                new KeyValuePair<string, System.Action>("3b-lan-lobby", () => { LanGame.Port = 47796; menu.ShowMaps(); menu.HostLan(); }),
            };
            foreach (var size in Sizes)
            {
                var rt = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32);
                settings.targetTexture = rt;
                settings.clearColor = true;
                settings.colorClearValue = new Color(0, 0, 0, 0);
                foreach (var s in screens)
                {
                    s.Value();
                    float settle = Time.realtimeSinceStartup + 0.8f; // fades and transitions settle (they run in real time)
                    for (int f = 0; f < 10 || Time.realtimeSinceStartup < settle; f++) yield return null;
                    Fits(root, s.Key + " at " + size.x + "x" + size.y, problems);
                    Centred(root, s.Key + " at " + size.x + "x" + size.y, problems);
                    if (!string.IsNullOrEmpty(Folder)) Write(Shoot(rt), s.Key + "-" + size.x + "x" + size.y);
                }
                settings.targetTexture = null;
                yield return null;
                rt.Release(); Object.Destroy(rt);
            }
            settings.targetTexture = null;
            settings.clearColor = false;
            LanGame.Clear();
            LanGame.Port = LanLink.Port;
            menu.ShowTitle();
            CampaignSaveSystem.Delete();
            menu.PickFaction(faction); menu.PickRival(rival); menu.PickComp(null);
            Assert.IsEmpty(problems, string.Join("\n", problems));
            LogAssert.NoUnexpectedReceived();
        }

        // Settles battles and reads discoveries until the campaign map is free.
        static void CampaignFree(CampaignScreen c)
        {
            for (int guard = 0; guard < 40; guard++)
            {
                if (c.CardShown == CampaignScreen.Card.Discovery) c.ReadDiscovery();
                else if (c.CardShown == CampaignScreen.Card.Battle) c.SettleBattle();
                else return;
            }
        }

        static void Press(VisualElement root, string name)
        {
            var b = root.Q<Button>(name);
            Assert.IsNotNull(b, name);
            using (var e = NavigationSubmitEvent.GetPooled()) { e.target = b; b.SendEvent(e); }
        }

        static bool Shown(VisualElement e)
        {
            for (var p = e; p != null; p = p.parent)
                if (p.resolvedStyle.display == DisplayStyle.None || p.resolvedStyle.visibility == Visibility.Hidden) return false;
            return e.worldBound.width >= 1f && e.worldBound.height >= 1f;
        }

        // Scaling round: the panel is never smaller than the 1600 x 900 the screens are drawn for, and on a wider or
        // taller screen every sheet (the card in the middle of a screen) keeps its size and stays in the middle while
        // the backdrop fills the screen.
        static void Centred(VisualElement root, string where, List<string> problems)
        {
            var screen = root.panel.visualTree.layout;
            if (screen.width < 1599f || screen.height < 899f) problems.Add(where + ": the panel " + screen.size + " is smaller than 1600 x 900");
            var menu = root.Q("menu") ?? root;
            menu.Query<VisualElement>(className: "menu-center").ForEach(center =>
            {
                if (!Shown(center)) return;
                var c = center.worldBound;
                if (c.xMin > 1f || c.yMin > 1f || c.xMax < screen.width - 1f || c.yMax < screen.height - 1f)
                    problems.Add(where + ": the backdrop " + c + " does not fill the screen " + screen.size);
                foreach (var sheet in center.Children())
                {
                    if (!Shown(sheet) || sheet.resolvedStyle.position == Position.Absolute) continue;
                    var r = sheet.worldBound;
                    if (Mathf.Abs(r.center.x - screen.width * 0.5f) > 2f) problems.Add(where + ": " + Name(sheet) + " " + r + " is not in the middle of " + screen.size);
                    if (r.width > 1540f) problems.Add(where + ": " + Name(sheet) + " is " + r.width + " wide: a sheet keeps its 16:9 width");
                }
            });
        }

        // Every shown element stays on screen; every label that does not wrap shows all of its text.
        static void Fits(VisualElement root, string where, List<string> problems)
        {
            var screen = root.panel.visualTree.layout;
            var menu = root.Q("menu") ?? root;
            menu.Query<VisualElement>().ForEach(e =>
            {
                if (!Shown(e) || e.ClassListContains("fe-bleed")) return;
                var r = e.worldBound;
                // What a scroll view holds is clipped to it, so it may run past the screen's edge unseen.
                bool scrolled = false;
                for (var q = e.parent; q != null && !scrolled; q = q.parent) scrolled = q is ScrollView;
                if (!scrolled && (r.xMin < -1f || r.yMin < -1f || r.xMax > screen.width + 1f || r.yMax > screen.height + 1f))
                    problems.Add(where + ": " + Name(e) + " " + r + " leaves the screen " + screen.size);
                if (e is Label l && !string.IsNullOrEmpty(l.text) && l.resolvedStyle.whiteSpace != WhiteSpace.Normal)
                {
                    float need = l.MeasureTextSize(l.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;
                    if (l.worldBound.width < need - 1.5f) problems.Add(where + ": \"" + l.text + "\" is cut (" + l.worldBound.width + " of " + need + ")");
                }
            });
        }

        static string Name(VisualElement e)
        {
            return (string.IsNullOrEmpty(e.name) ? e.GetType().Name + "." + string.Join(".", e.GetClasses()) : e.name) + (e is TextElement t ? " \"" + t.text + "\"" : "");
        }

        static void Write(byte[] png, string name)
        {
            System.IO.Directory.CreateDirectory(Folder);
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(Folder, name + ".png"), png);
        }

        // The menu's camera at the panel's size, the panel's texture over it.
        static byte[] Shoot(RenderTexture ui)
        {
            int w = ui.width, h = ui.height;
            var cam = Camera.main;
            var world = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            if (cam != null) { var before = cam.targetTexture; cam.targetTexture = world; cam.Render(); cam.targetTexture = before; }
            var a = ReadBack(world, w, h);
            var b = ReadBack(ui, w, h);
            var pa = a.GetPixels32(); var pb = b.GetPixels32();
            for (int i = 0; i < pa.Length; i++)
            {
                float k = pb[i].a / 255f;
                pa[i] = new Color32((byte)Mathf.Clamp(pb[i].r + pa[i].r * (1f - k), 0, 255), (byte)Mathf.Clamp(pb[i].g + pa[i].g * (1f - k), 0, 255),
                    (byte)Mathf.Clamp(pb[i].b + pa[i].b * (1f - k), 0, 255), 255);
            }
            a.SetPixels32(pa); a.Apply();
            var png = a.EncodeToPNG();
            Object.Destroy(a); Object.Destroy(b); world.Release(); Object.Destroy(world);
            return png;
        }

        static Texture2D ReadBack(RenderTexture rt, int w, int h)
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
