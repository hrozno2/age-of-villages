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
        KeptPrefs textSize;

        [UnitySetUp]
        public IEnumerator WaitForStartup()
        {
            yield return null;
            savedInts.Clear();
            textSize = new KeptPrefs(GameSettings.TextSizeKey, TextSizeTest.Recordings);
            PlayerPrefs.SetInt(TextSizeTest.Recordings, 0);
            if (PlayerPrefs.HasKey(GameSettings.TutorialOfferedKey)) savedInts[GameSettings.TutorialOfferedKey] = PlayerPrefs.GetInt(GameSettings.TutorialOfferedKey);
            if (PlayerPrefs.HasKey(GraphicsQuality.Key)) savedInts[GraphicsQuality.Key] = PlayerPrefs.GetInt(GraphicsQuality.Key);
            // A picture round shows the menu as a player on High sees it (the fine figures and textures), whatever level
            // this machine last saved.
            if (!string.IsNullOrEmpty(Folder))
            {
                PlayerPrefs.SetInt(GraphicsQuality.Key, (int)GraphicsQuality.Level.High);
                GraphicsQuality.Apply(GraphicsQuality.Level.High);
            }
        }

        [TearDown]
        public void PutBack()
        {
            GameSettings.SetTextSize(0);
            textSize.Dispose();
            if (settings != null) { settings.targetTexture = null; settings.clearColor = false; }
            settings = null;
            if (savedInts.TryGetValue(GameSettings.TutorialOfferedKey, out int v)) PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, v);
            else PlayerPrefs.DeleteKey(GameSettings.TutorialOfferedKey);
            if (!string.IsNullOrEmpty(Folder))
            {
                if (savedInts.TryGetValue(GraphicsQuality.Key, out int g)) PlayerPrefs.SetInt(GraphicsQuality.Key, g);
                else PlayerPrefs.DeleteKey(GraphicsQuality.Key);
                GraphicsQuality.Apply(GraphicsQuality.Current);
            }
        }

        static string Folder { get { return System.Environment.GetEnvironmentVariable("AOV_TEXT_SHOTS"); } }

        [UnityTest, Timeout(900000)]
        public IEnumerator EveryFrontEndScreenFitsAtEverySize()
        {
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 0);
            // AOV_SHOTS_SEED=<n> shows another title shot (its heroes and time of day).
            MenuShot.ForcedSeed = int.TryParse(System.Environment.GetEnvironmentVariable("AOV_SHOTS_SEED"), out int shotSeed) ? shotSeed : 1000;
            yield return SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            for (int f = 0; f < 10; f++) yield return null;
            var menu = Object.FindAnyObjectByType<MainMenu>();
            var doc = menu.GetComponent<UIDocument>();
            settings = doc.panelSettings;
            var root = doc.rootVisualElement;
            var problems = new List<string>();
            string logo = menu.BannerLogo;
            bool hadWinter = CampaignUnlocks.LongWinter;
            var screens = new List<KeyValuePair<string, System.Action>>
            {
                new KeyValuePair<string, System.Action>("1-title", menu.ShowTitle),
                new KeyValuePair<string, System.Action>("2-load", menu.ShowLoad),
                new KeyValuePair<string, System.Action>("3-settings", menu.ShowSettings),
                new KeyValuePair<string, System.Action>("4-offer", () => { PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 0); menu.NewGame(); }),
                new KeyValuePair<string, System.Action>("5-maps", menu.ShowMaps),
                new KeyValuePair<string, System.Action>("5a-longwinter", () => { menu.ShowMaps(); menu.PickMap(MapLayout.LongwinterHollow); }),
                new KeyValuePair<string, System.Action>("5b-people", () => { menu.PickMap(MapLayout.Badlands); menu.ShowPeople(); }),
                new KeyValuePair<string, System.Action>("5c-people-tip", () => { menu.ShowPeople(); MenuTip.Current.Show(root.Q("race-elf")); }),
                new KeyValuePair<string, System.Action>("5d-map-tip", () => { menu.ShowMaps(); MenuTip.Current.Show(root.Q("map-" + MapLayout.BitterFlats)); }),
                new KeyValuePair<string, System.Action>("6-team", () => { menu.PickMap(MapLayout.Badlands); menu.ShowTeam(); }),
                new KeyValuePair<string, System.Action>("6b-difficulty-tip", () => { menu.ShowTeam(); MenuTip.Current.Show(root.Q("difficulty-hardcase")); }),
                new KeyValuePair<string, System.Action>("7-ashfall", () => { menu.ShowMaps(); menu.PickMap(MapLayout.AshfallCaldera); }),
                new KeyValuePair<string, System.Action>("8-cactus", () => { menu.PickMap(MapLayout.Badlands); menu.PickLogo(FactionArt.Cactus); }),
                new KeyValuePair<string, System.Action>("9-loading", () => { menu.ShowLoadingPreview(); }),
                new KeyValuePair<string, System.Action>("9b-loading-tutorial", () => { menu.ShowTitle(); menu.StartGuided(); menu.StopAllCoroutines(); }), // stays on its loading screen
                new KeyValuePair<string, System.Action>("2-campaign", () => { CampaignSaveSystem.Delete(); menu.ShowCampaign(); }),
                new KeyValuePair<string, System.Action>("2b-campaign-map", () => { var c = (CampaignScreen)menu.Campaign; c.StartNew("compact", 5); c.SelectRegion(c.Game.Targets(c.Game.Player)[0]); c.Map.ShowTip(c.Game.Capital(c.Game.Player)); }),
                new KeyValuePair<string, System.Action>("2c-campaign-battle", () => { var c = (CampaignScreen)menu.Campaign; c.Attack(c.SelectedTerritory); }),
                new KeyValuePair<string, System.Action>("2d-campaign-leaders", () => { var c = (CampaignScreen)menu.Campaign; CampaignFree(c); Press(root, "campaign-leaders"); }),
                new KeyValuePair<string, System.Action>("2e-campaign-supplies", () => { var c = (CampaignScreen)menu.Campaign; c.CloseCard(); Press(root, "campaign-supplies"); }),
                new KeyValuePair<string, System.Action>("2f-campaign-journal", () => { var c = (CampaignScreen)menu.Campaign; c.CloseCard(); Press(root, "campaign-journal"); }),
                new KeyValuePair<string, System.Action>("2g-campaign-later", () => { var c = (CampaignScreen)menu.Campaign; c.CloseCard(); for (int n = 0; n < 6 && !c.Game.Over; n++) { c.EndTurn(); CampaignFree(c); } c.SelectRegion(c.Game.Capital(c.Game.Player)); }),
                new KeyValuePair<string, System.Action>("2h-campaign-zoomed", () => { var c = (CampaignScreen)menu.Campaign; c.Map.ZoomBy(2f); if (c.Game.Targets(c.Game.Player).Count > 0) c.Map.ShowTip(c.Game.Targets(c.Game.Player)[0]); }),
                new KeyValuePair<string, System.Action>("2i-campaign-act3", () => { var c = (CampaignScreen)menu.Campaign; c.Map.ZoomBy(0.5f); CampaignActThree(c); c.SelectRegion(c.Game.Spire); }),
                new KeyValuePair<string, System.Action>("2j-campaign-banner", () => { Press(root, "campaign-banner"); }),
                new KeyValuePair<string, System.Action>("2k-campaign-relics", () => { var c = (CampaignScreen)menu.Campaign; c.CloseCard(); Press(root, "campaign-supplies"); }),
                new KeyValuePair<string, System.Action>("2l-campaign-story", () => { var c = (CampaignScreen)menu.Campaign; c.CloseCard(); c.ShowStory(AgeOfVillages.Sim.Campaign.StoryBeat.Pact); }),
                new KeyValuePair<string, System.Action>("2m-campaign-journal-story", () => { var c = (CampaignScreen)menu.Campaign; c.ReadStory(); Press(root, "campaign-journal"); }),
                new KeyValuePair<string, System.Action>("2n-campaign-final", () => { var c = (CampaignScreen)menu.Campaign; c.CloseCard(); CampaignBanner(c); c.Attack(c.Game.Spire); }),
                new KeyValuePair<string, System.Action>("2o-campaign-ending", () => { var c = (CampaignScreen)menu.Campaign; c.Game.Resolve(new AgeOfVillages.Sim.Campaign.BattleResult { PlayerWon = true }); c.Refresh(); if (c.CardShown == CampaignScreen.Card.Discovery) c.ReadDiscovery(); }),
                new KeyValuePair<string, System.Action>("3a-lan-join", () => { LanGame.Clear(); menu.ShowLanJoin(); }),
                new KeyValuePair<string, System.Action>("3b-lan-lobby", () => { LanGame.Port = 47796; menu.ShowMaps(); menu.HostLan(); }),
                new KeyValuePair<string, System.Action>("3c-credits", () => { LanGame.Clear(); menu.ShowCredits(); }),
            };
            foreach (var c in HelpPage.Chapters()) screens.Add(new KeyValuePair<string, System.Action>("3d-help-" + c.id, () => menu.ShowHelp(c.id)));
            // AOV_SHOTS_ONLY=5,6,7,8 keeps only the screens whose name starts with one of these (a quick look at a few
            // screens; the campaign's build on each other, so name them all or none).
            string only = System.Environment.GetEnvironmentVariable("AOV_SHOTS_ONLY");
            if (!string.IsNullOrEmpty(only))
                screens.RemoveAll(sc => !System.Array.Exists(only.Split(','), o => o.Length > 0 && sc.Key.StartsWith(o)));
            // AOV_SHOTS_SIZES=1366x768,1920x1080 keeps only those sizes (a picture round; the full list is the check).
            string sizesOnly = System.Environment.GetEnvironmentVariable("AOV_SHOTS_SIZES");
            // Then the larger texts: nothing cut or covered that is not so at Normal.
            var looks = new List<(Vector2Int size, int text)>();
            foreach (var size in Sizes) looks.Add((size, 0));
            foreach (var (text, w, h) in TextSizeTest.Looks) if (text > 0) looks.Add((new Vector2Int(w, h), text));
            var normal = new Dictionary<string, Dictionary<string, string>>();
            foreach (var (size, text) in looks)
            {
                if (!string.IsNullOrEmpty(sizesOnly) && System.Array.IndexOf(sizesOnly.Split(','), size.x + "x" + size.y) < 0) continue;
                GameSettings.SetTextSize(text);
                var rt = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32);
                settings.targetTexture = rt;
                settings.clearColor = true;
                settings.colorClearValue = new Color(0, 0, 0, 0);
                foreach (var s in screens)
                {
                    s.Value();
                    float settle = Time.realtimeSinceStartup + 0.8f; // fades and transitions settle (they run in real time)
                    for (int f = 0; f < 10 || Time.realtimeSinceStartup < settle; f++) yield return null;
                    string where = s.Key + "-" + size.x + "x" + size.y + (text > 0 ? "-text" + text : "");
                    Fits(root, where, problems);
                    Centred(root, where, problems);
                    var faults = TextSizeTest.Faults(root);
                    if (!normal.ContainsKey(s.Key)) normal[s.Key] = faults;
                    if (text > 0) foreach (var f in faults) if (!normal[s.Key].ContainsKey(f.Key)) problems.Add(where + ": " + f.Value);
                    if (!string.IsNullOrEmpty(Folder)) Write(Shoot(rt), where);
                    // AOV_SHOTS_STRIP=<n>,<seconds>: more pictures of the title that far apart, to see what moves in it.
                    string strip = System.Environment.GetEnvironmentVariable("AOV_SHOTS_STRIP");
                    if (!string.IsNullOrEmpty(Folder) && !string.IsNullOrEmpty(strip) && s.Key == "1-title")
                        for (int n = 1; n <= int.Parse(strip.Split(',')[0]); n++)
                        {
                            float next = Time.time + float.Parse(strip.Split(',')[1], System.Globalization.CultureInfo.InvariantCulture);
                            while (Time.time < next) yield return null;
                            Write(Shoot(rt), "strip-" + n);
                        }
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
            if (!hadWinter) CampaignUnlocks.ForgetLongWinter();
            menu.PickLogo(logo);
            Assert.IsEmpty(problems, string.Join("\n", problems));
            LogAssert.NoUnexpectedReceived();
        }

        // Act III set down by hand for the pictures: the Elder Pact on its four regions, the Dread half full, relics
        // carried, one rival sworn, one taken, one apart with a pact in place.
        static void CampaignActThree(CampaignScreen c)
        {
            var g = c.Game;
            var d = g.Defs;
            int p = g.Player, e = g.Elder;
            CampaignFree(c);
            for (int s = 1; s < g.MaxSpine; s++)
            {
                int t = g.SpineTerritory(s);
                if (g.State.DiscoveredBy[t] < 0) { g.State.DiscoveredBy[t] = p; g.State.DiscoveredOrder.Add(t); }
            }
            foreach (var tr in d.Treasures) if (g.State.DiscoveredBy[tr.Index] == p && tr.Index != g.Spire) g.State.Treasure[tr.Index] = p;
            g.State.Beats.Clear();
            for (int b = 0; b <= 5; b++) g.State.Beats.Add(b);
            g.State.ElderEntered = true;
            g.State.Factions[e].Alive = true;
            foreach (int h in g.Homes(e)) g.State.Owner[h] = e;
            g.State.Owner[d.Territory("t28")] = p; g.State.Owner[d.Territory("t31")] = p;
            g.State.Dread = 54;
            g.State.Factions[p].Gold = 900; g.State.Factions[p].Food = 2400;
            int kin = d.Faction("kin"), saints = d.Faction("saints"), dominion = d.Faction("dominion");
            foreach (int f in new[] { kin, dominion })
            {
                g.State.Stances[g.State.Pair(p, f)] = g.State.Stances[g.State.Pair(f, p)] = AgeOfVillages.Sim.Campaign.Stance.Pact;
                g.State.Relation[g.State.Pair(p, f)] = g.State.Relation[g.State.Pair(f, p)] = 55;
            }
            g.State.Factions[kin].Sworn = true;
            g.State.Owner[g.Capital(saints)] = p;
            c.Refresh();
            CampaignFree(c);
        }

        // The last rival comes under the Banner, so the Spire can be attacked.
        static void CampaignBanner(CampaignScreen c)
        {
            var g = c.Game;
            g.State.Factions[g.Defs.Faction("dominion")].Sworn = true;
            c.Refresh();
            CampaignFree(c);
        }

        // Settles battles and reads discoveries until the campaign map is free.
        static void CampaignFree(CampaignScreen c)
        {
            for (int guard = 0; guard < 40; guard++)
            {
                if (c.CardShown == CampaignScreen.Card.Discovery) c.ReadDiscovery();
                else if (c.CardShown == CampaignScreen.Card.Story) c.ReadStory();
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
            if (screen.width * GameSettings.TextScale < 1599f || screen.height * GameSettings.TextScale < 899f) problems.Add(where + ": the panel " + screen.size + " is smaller than 1600 x 900 at Normal text");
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
