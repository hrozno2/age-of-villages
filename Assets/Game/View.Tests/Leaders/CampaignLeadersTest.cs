using System.Collections;
using System.Collections.Generic;
using System.IO;
using AgeOfVillages.Sim.Campaign;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    /// <summary>
    /// The campaign's leaders: whoever speaks has a picture, and the cards hold face and words at the small sizes. With
    /// AOV_LEADERS=&lt;folder&gt; the pictures are first taken anew, from the clay (LeaderBusts) through the game's portrait
    /// studio into Resources/leaders, and a sheet of them and the cards are written to that folder.
    /// </summary>
    public class CampaignLeadersTest
    {
        const string Pictures = "Assets/Game/View/Campaign/Resources/leaders/";
        const int Size = 256, Finer = 4;
        const float Unit = 1f / 43f, Tall = 82f * Unit, Eyes = 0.75f, Frame = 36f; // centimetres in the studio's figure

        static readonly Vector2Int[] Sizes = { new Vector2Int(1366, 768), new Vector2Int(1280, 720) };

        static string Folder { get { return System.Environment.GetEnvironmentVariable("AOV_LEADERS"); } }

        string saves, savesBefore;
        PanelSettings settings;
        KeptPrefs prefs;
        readonly List<string> problems = new List<string>();

        [SetUp]
        public void ASaveFolderOfItsOwn()
        {
            prefs = new KeptPrefs(GameSettings.TutorialOfferedKey, "audiolog.found");
            savesBefore = SaveSlots.RootOverride;
            saves = Path.Combine(Path.GetTempPath(), "aov-leaders-" + System.Guid.NewGuid().ToString("N"));
            SaveSlots.RootOverride = saves;
        }

        [TearDown]
        public void PutBack()
        {
            if (settings != null) { settings.targetTexture = null; settings.clearColor = false; }
            settings = null;
            SaveSlots.RootOverride = savesBefore;
            if (Directory.Exists(saves)) Directory.Delete(saves, true);
            prefs.Dispose();
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator EveryLeaderHasAFaceAndTheCardsHoldIt()
        {
            yield return null;
            if (!string.IsNullOrEmpty(Folder)) TakeAll();
            foreach (var one in CampaignText.Load().Leaders)
                Assert.IsNotNull(Resources.Load<Texture2D>("leaders/" + one.Key), "a picture of " + one.Value.Name);

            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            for (int f = 0; f < 5; f++) yield return null;
            var menu = Object.FindAnyObjectByType<MainMenu>();
            var doc = menu.GetComponent<UIDocument>();
            var root = doc.rootVisualElement;
            menu.ShowCampaign();
            var screen = (CampaignScreen)menu.Campaign;
            screen.StartNew("compact", 5);
            var game = screen.Game;
            int p = game.Player, saints = game.Defs.Faction("saints"), kin = game.Defs.Faction("kin"), dominion = game.Defs.Faction("dominion");
            game.State.Stances[game.State.Pair(p, saints)] = game.State.Stances[game.State.Pair(saints, p)] = Stance.War;
            game.State.Stances[game.State.Pair(p, kin)] = game.State.Stances[game.State.Pair(kin, p)] = Stance.Pact;
            game.MemoryOf(dominion, p).Broken = 1;

            settings = doc.panelSettings;
            settings.clearColor = true;
            settings.colorClearValue = Color.black;
            foreach (var size in Sizes)
            {
                string at = " at " + size.x + "x" + size.y;
                var rt = Screen(size);
                // Six turns bring round the lines each of them may say.
                for (int turn = 1; turn <= 6; turn++)
                {
                    game.State.Turn = turn;
                    if (screen.CardShown == CampaignScreen.Card.Leaders) screen.CloseCard();
                    Press(root, "campaign-leaders");
                    for (int f = 0; f < 4; f++) yield return null;
                    foreach (var id in new[] { "saints", "kin", "dominion" })
                    {
                        var row = root.Q("campaign-leader-" + id);
                        Assert.IsNotNull(row.Q("campaign-face-" + id), "the face of " + id);
                        Assert.IsNotEmpty(row.Q<Label>("campaign-leader-says-" + id).text, "a line of " + id);
                        Tidy(row, id + ", turn " + turn + at);
                    }
                    var list = root.Q<ScrollView>("campaign-leaders-list");
                    float high = list.contentContainer.layout.height, room = list.contentViewport.layout.height;
                    if (high > room + 1f) problems.Add("the leaders need scrolling, turn " + turn + at + ": " + high + " of " + room);
                    if (turn == 1) yield return Shot(rt, "leaders-stances-" + size.x);
                }
                screen.CloseCard();
                yield return Close(rt);
            }

            game.State.Turn = 1;
            Assert.AreEqual(ActionResult.Ok, screen.Attack(game.Targets(p)[0]));
            yield return BattleCard(root, "battle");

            // The fullest card there is: the last battle, tried once before, with the longest words under the Banner.
            screen.StartNew("dominion", 5);
            game = screen.Game;
            game.State.ElderEntered = true;
            game.State.Factions[game.Defs.Elder].Alive = true;
            foreach (int home in game.Homes(game.Defs.Elder)) game.State.Owner[home] = game.Defs.Elder;
            foreach (var id in new[] { "compact", "saints", "kin" }) game.State.Factions[game.Defs.Faction(id)].Sworn = true;
            for (int k = 1; k < game.MaxSpine; k++) game.State.DiscoveredBy[game.SpineTerritory(k)] = game.Defs.Faction("saints");
            game.State.Dread = game.Rules.DreadCap; // the road to the Spire is open
            game.State.Tries[game.Spire] = 1;
            game.State.Factions[game.Player].Food = game.State.Factions[game.Player].Gold = 5000;
            Assert.AreEqual(ActionResult.Ok, screen.Attack(game.Spire));
            for (int guard = 0; guard < 20 && screen.CardShown != CampaignScreen.Card.Battle; guard++)
                if (screen.CardShown == CampaignScreen.Card.Story) screen.ReadStory();
                else if (screen.CardShown == CampaignScreen.Card.Discovery) screen.ReadDiscovery();
                else yield return null;
            Assert.AreEqual("The final battle", root.Q<Label>("campaign-card-title").text);
            Assert.AreEqual(3, root.Q<Label>("campaign-battle-joined").text.Split(new[] { "(sworn)" }, System.StringSplitOptions.None).Length - 1, "three nations sworn");
            Assert.IsNotNull(root.Q("campaign-battle-help"), "a lost try helps");
            yield return BattleCard(root, "final");
            menu.ShowTitle();
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        // The battle card that is open: its leader face to face, everything inside and apart.
        IEnumerator BattleCard(VisualElement root, string name)
        {
            foreach (var size in Sizes)
            {
                string at = " at " + size.x + "x" + size.y;
                var rt = Screen(size);
                for (int f = 0; f < 4; f++) yield return null;
                var said = root.Q("campaign-battle-leader");
                Assert.IsNotNull(said, "a leader speaks before the battle");
                Assert.IsNotNull(said.parent.parent.Q(className: "campaign-face"), "face to face");
                Tidy(said.parent.parent, name + ", the leader" + at);
                Tidy(root.Q("campaign-card"), name + ", the card" + at, false);
                yield return Shot(rt, name + "-" + size.x);
                yield return Close(rt);
            }
        }

        RenderTexture Screen(Vector2Int size)
        {
            var rt = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32);
            settings.targetTexture = rt;
            return rt;
        }

        IEnumerator Close(RenderTexture rt)
        {
            settings.targetTexture = null;
            yield return null;
            rt.Release();
            Object.Destroy(rt);
        }

        // What a box holds stays inside it and apart (ornaments, which are laid over it, aside).
        void Tidy(VisualElement box, string where, bool deep = true)
        {
            var frame = box.worldBound;
            for (int i = 0; i < box.childCount; i++)
            {
                var a = box[i].worldBound;
                if (!Placed(box[i])) continue;
                if (a.xMin < frame.xMin - 1f || a.yMin < frame.yMin - 1f || a.xMax > frame.xMax + 1f || a.yMax > frame.yMax + 1f)
                    problems.Add(where + ": " + box[i].name + " " + a + " leaves " + frame);
                // A card that is too full squeezes its texts: they keep their place and run over the next one.
                if (box[i] is Label words)
                {
                    float needs = words.MeasureTextSize(words.text, words.contentRect.width, VisualElement.MeasureMode.Exactly, 0f, VisualElement.MeasureMode.Undefined).y;
                    if (needs > words.contentRect.height + 1f) problems.Add(where + ": " + words.name + " needs " + needs + " and has " + words.contentRect.height);
                }
                for (int k = i + 1; k < box.childCount; k++)
                {
                    var b = box[k].worldBound;
                    if (Placed(box[k]) && Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin) > 1f && Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin) > 1f)
                        problems.Add(where + ": " + box[i].name + " " + a + " lies over " + box[k].name + " " + b);
                }
                if (deep && !(box[i] is TextElement)) Tidy(box[i], where);
            }
        }

        static bool Placed(VisualElement e)
        {
            return e.resolvedStyle.position != Position.Absolute && e.worldBound.width >= 1f && e.worldBound.height >= 1f;
        }

        static void Press(VisualElement root, string name)
        {
            var b = root.Q<Button>(name);
            Assert.IsNotNull(b, name);
            using (var e = NavigationSubmitEvent.GetPooled()) { e.target = b; b.SendEvent(e); }
        }

        static IEnumerator Shot(RenderTexture ui, string name)
        {
            if (string.IsNullOrEmpty(Folder)) yield break;
            float settle = Time.realtimeSinceStartup + 0.8f; // the fades run in real time
            while (Time.realtimeSinceStartup < settle) yield return null;
            var before = RenderTexture.active;
            RenderTexture.active = ui;
            var picture = new Texture2D(ui.width, ui.height, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, ui.width, ui.height), 0, 0);
            RenderTexture.active = before;
            File.WriteAllBytes(Path.Combine(Folder, name + ".png"), picture.EncodeToPNG());
            Object.Destroy(picture);
        }

        // ---------------- The pictures ----------------

        static void TakeAll()
        {
            Directory.CreateDirectory(Folder);
            Directory.CreateDirectory(Pictures);
            int n = LeaderClay.Everyone.Length;
            var sheet = new Texture2D(n * (Size + 8) + 8, Size + 64 + 24, TextureFormat.RGB24, false);
            for (int i = 0; i < n; i++)
            {
                string id = LeaderClay.Everyone[i];
                var picture = Take(id);
                File.WriteAllBytes(Pictures + id + ".png", picture.EncodeToPNG());
#if UNITY_EDITOR
                UnityEditor.AssetDatabase.ImportAsset(Pictures + id + ".png", UnityEditor.ImportAssetOptions.ForceUpdate);
#endif
                sheet.SetPixels(8 + i * (Size + 8), 64 + 16, Size, Size, picture.GetPixels());
                sheet.SetPixels(8 + i * (Size + 8) + (Size - 64) / 2, 8, 64, 64, Smaller(picture.GetPixels(), Size, 4));
                Object.Destroy(picture);
            }
            File.WriteAllBytes(Path.Combine(Folder, "leaders-sheet.png"), sheet.EncodeToPNG());
            Object.Destroy(sheet);
        }

        // The bust in the studio, four times finer than needed, over its people's or its nation's backdrop.
        static Texture2D Take(string id)
        {
            var figure = new GameObject(id);
            var bust = new GameObject("Bust");
            bust.transform.SetParent(figure.transform, false);
            bust.transform.localPosition = Vector3.up * (Tall * Eyes);
            var mesh = LeaderClay.Cast(id, 0.16f, Unit);
            bust.AddComponent<MeshFilter>().sharedMesh = mesh;
            var material = new Material(Shader.Find("Hidden/AgeOfVillages/LeaderClay"));
            bust.AddComponent<MeshRenderer>().sharedMaterial = material;
#if UNITY_EDITOR
            bool wait = UnityEditor.ShaderUtil.allowAsyncCompilation;
            UnityEditor.ShaderUtil.allowAsyncCompilation = false;
#endif
            // The studio looks well below the eyes; under a hat it has to look higher.
            var fine = PortraitStudio.Take(figure, Tall, Eyes + 0.023f, Frame * Unit / Tall / 0.9f, Size * Finer);
#if UNITY_EDITOR
            UnityEditor.ShaderUtil.allowAsyncCompilation = wait;
#endif
            var back = id == "hags" ? PortraitStudio.Homeland("hag") : id == "glacians" ? PortraitStudio.Homeland("glacian")
                : id == "elves" ? PortraitStudio.Homeland("ancient_elf") : PortraitStudio.Backdrop(FactionArt.Of(id).Primary);
            var rt = RenderTexture.GetTemporary(Size * Finer, Size * Finer, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var before = RenderTexture.active;
            // The middle square of a wide backdrop.
            float part = back.height / (float)back.width;
            Graphics.Blit(back, rt, new Vector2(part, 1f), new Vector2((1f - part) * 0.5f, 0f));
            RenderTexture.active = rt;
            var ground = new Texture2D(Size * Finer, Size * Finer, TextureFormat.RGBA32, false);
            ground.ReadPixels(new Rect(0, 0, Size * Finer, Size * Finer), 0, 0);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(rt);

            var over = fine.GetPixels();
            var under = ground.GetPixels();
            for (int i = 0; i < over.Length; i++)
            {
                // The studio's edges are already dimmed by how much of the pixel they fill.
                var c = over[i].linear + under[i].linear * (1f - over[i].a);
                over[i] = c.gamma;
            }
            var picture = new Texture2D(Size, Size, TextureFormat.RGB24, false);
            picture.SetPixels(Smaller(over, Size * Finer, Finer));
            picture.Apply();
            Object.Destroy(ground); Object.Destroy(fine); Object.Destroy(material); Object.Destroy(mesh);
            return picture;
        }

        // Every by x by pixels become one, as light adds up.
        static Color[] Smaller(Color[] px, int n, int by)
        {
            int m = n / by;
            var small = new Color[m * m];
            for (int y = 0; y < m; y++)
                for (int x = 0; x < m; x++)
                {
                    var sum = new Color(0f, 0f, 0f, 0f);
                    for (int v = 0; v < by; v++)
                        for (int u = 0; u < by; u++) sum += px[(y * by + v) * n + x * by + u].linear;
                    sum /= by * by;
                    sum.a = 1f;
                    small[y * m + x] = sum.gamma;
                }
            return small;
        }
    }
}
