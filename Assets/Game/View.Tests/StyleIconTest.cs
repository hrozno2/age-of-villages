using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // The pictures of the core game's choices (StyleIcon.cs): every choice has its own, no two are alike, and they stand on
    // the cards of all six peoples. The pictures lie beside the core game's others (CoreHudTest.Shot), named
    // style-<what>-<AOV_SHOT_TAG or "after">; style-sheet.png shows every icon at 64, 32 and 24 pixels.
    public class StyleIconTest
    {
        static readonly string Tag = System.Environment.GetEnvironmentVariable("AOV_SHOT_TAG") ?? "after";

        [TearDown]
        public void ForgetSetup() { SetLast(null); }

        static void SetLast(SkirmishSetup setup) { typeof(SkirmishSetup).GetProperty("Last").SetValue(null, setup); }

        // Every play style with its later choices, the small bonuses and the University's upgrades.
        static List<(string id, string name)> Choices()
        {
            var r = DefsLoader.Load().houseRules.stream;
            var all = r.board.builds.SelectMany(b => new BoardOption[] { b }.Concat(b.town).Concat(b.boomtown)).Concat(r.board.perks).Select(o => (o.id, o.name)).ToList();
            all.AddRange(r.upgrades.Select(u => (u.id, u.name)));
            return all;
        }

        [Test]
        public void EveryChoiceHasItsOwnPicture()
        {
            var without = Choices().Where(c => !StyleIcon.Known(c.id)).Select(c => c.id + " (" + c.name + ")");
            Assert.IsEmpty(string.Join(", ", without), "draw these in StyleIcon.cs; until then a later choice shows its play style's picture and the others none");
        }

        [UnityTest]
        public IEnumerator NoTwoPicturesAreAlike()
        {
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return null;
            const int w = 1600, h = 1034; // at this width one unit of the panel is one pixel
            var doc = Object.FindAnyObjectByType<MainMenu>().GetComponent<UIDocument>();
            var sheet = new VisualElement();
            sheet.style.position = Position.Absolute; sheet.style.left = sheet.style.top = 0; sheet.style.width = w; sheet.style.height = h;
            sheet.style.flexDirection = FlexDirection.Row; sheet.style.flexWrap = Wrap.Wrap; sheet.style.backgroundColor = new Color(0.18f, 0.11f, 0.07f);
            var choices = Choices();
            var icons = new List<StyleIcon>();
            foreach (var c in choices)
            {
                var cell = new VisualElement();
                cell.style.width = 160; cell.style.height = 94; cell.style.flexDirection = FlexDirection.Row; cell.style.flexWrap = Wrap.Wrap; cell.style.paddingLeft = 6; cell.style.paddingTop = 4;
                foreach (int size in new[] { 64, 32, 24 })
                {
                    var icon = new StyleIcon(c.id);
                    icon.style.width = icon.style.height = size; icon.style.marginRight = 7;
                    cell.Add(icon);
                    if (size == 32) icons.Add(icon);
                }
                var word = new Label(c.name);
                word.style.width = 150; word.style.fontSize = 12; word.style.color = HudArt.Cream; word.style.marginLeft = 0; word.style.paddingLeft = 0;
                cell.Add(word);
                sheet.Add(cell);
            }
            doc.rootVisualElement.Add(sheet);
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            doc.panelSettings.targetTexture = rt;
            for (int f = 0; f < 10; f++) yield return null;
            var was = RenderTexture.active;
            RenderTexture.active = rt;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, w, h), 0, 0); t.Apply();
            RenderTexture.active = was;
            var folder = System.Environment.GetEnvironmentVariable("AOV_HOUSERULES_SHOTS");
            if (!string.IsNullOrEmpty(folder)) { Directory.CreateDirectory(folder); File.WriteAllBytes(Path.Combine(folder, "style-sheet.png"), t.EncodeToPNG()); }
            var looks = icons.Select(i => t.GetPixels((int)i.worldBound.x, h - (int)i.worldBound.yMax, 32, 32)).ToList();
            doc.panelSettings.targetTexture = null;
            sheet.RemoveFromHierarchy();
            yield return null;
            rt.Release(); Object.Destroy(rt); Object.Destroy(t);

            int least = int.MaxValue; string which = "";
            for (int a = 0; a < looks.Count; a++)
                for (int b = a + 1; b < looks.Count; b++)
                {
                    int differ = 0;
                    for (int i = 0; i < looks[a].Length; i++) if (Mathf.Abs(looks[a][i].grayscale - looks[b][i].grayscale) > 0.1f) differ++;
                    if (differ < least) { least = differ; which = choices[a].name + " and " + choices[b].name; }
                }
            Debug.Log("style icons: " + looks.Count + ", the two most alike are " + which + ": " + least + " of 1024 pixels differ");
            Assert.Greater(least, 60, which + " look the same");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator EveryPeoplesChoicesStandBesideTheirPictures()
        {
            MatchRunner runner = null; HudController hud = null; UIDocument doc = null;
            foreach (var race in DefsLoader.Load().races.races.Select(r => r.id).OrderBy(id => id == "human")) // the humans' match goes on below
            {
                SetLast(new SkirmishSetup { Layout = MapLayout.Badlands, PlayerRace = race, RivalRace = "human", HouseRules = "stream" });
                yield return MatchScene.Load(MapLayout.Badlands);
                yield return SimWait.SceneStarted();
                runner = Object.FindAnyObjectByType<MatchRunner>(); hud = Object.FindAnyObjectByType<HudController>(); doc = hud.GetComponent<UIDocument>();
                BuildBoardHud.SetOpen(true);
                yield return SimWait.Ticks(runner, 3);
                yield return CoreHudTest.Shot(doc, "style-start-" + race + "-" + Tag, 1366, 768);
                var board = hud.Root.Q(BuildBoardHud.WindowName);
                Assert.LessOrEqual(board.worldBound.yMax, hud.Root.Q("build-dock").worldBound.yMin + 1f, race + ": the board stands over the bottom bar");
                Assert.LessOrEqual(board.Q(className: "build-board__scroll").worldBound.yMax, board.Q("build-board-perks").worldBound.yMin + 1f, race + ": the choices stand over the small bonuses");
                if (Tag == "before") continue;
                foreach (var card in board.Query<Button>(className: "bb-option").ToList())
                {
                    var icon = card.Q<StyleIcon>();
                    Assert.IsTrue(HudOverlapTest.Shown(icon), race + ": " + card.name + " shows its picture");
                    foreach (var word in card.Query<Label>().ToList()) Assert.IsFalse(HudOverlapTest.Shown(word) && word.text != "" && word.worldBound.Overlaps(icon.worldBound), race + ": " + card.name + " writes over its picture");
                }
            }

            var s = runner.Match.State; var d = runner.Match.Defs; int me = runner.HumanPlayer;
            runner.Enqueue(new PickBuild { Player = me, Build = 0 });
            yield return SimWait.Ticks(runner, 3);
            BuildBoardHud.SetOpen(false);
            var button = hud.Root.Q<Button>(BuildBoardHud.ButtonName); var name = button.Q<Label>("build-board-button-sub");
            Assert.IsTrue(HudOverlapTest.Shown(button.Q<StyleIcon>()), "the picked play style's picture stands on the button");
            string picked = name.text;
            runner.Paused = true;
            foreach (var b in BuildBoard.Rules(d).builds)
            {
                name.text = b.name;
                yield return null; yield return null;
                Assert.IsTrue(name.worldBound.yMax <= button.worldBound.yMax && button.Q<StyleIcon>().worldBound.yMin >= button.worldBound.yMin, b.name + " fits on the button under its picture");
            }
            name.text = picked;
            runner.Paused = false;
            yield return CoreHudTest.Shot(doc, "style-button-" + Tag, 1366, 768);
            s.Tech.Players[me].HallTier = BuildBoard.Rules(d).townTier;
            BuildBoardHud.SetOpen(true);
            yield return SimWait.Ticks(runner, 3);
            yield return CoreHudTest.Shot(doc, "style-second-" + Tag, 1366, 768);
            runner.Enqueue(new PickBranch { Player = me, Step = 0, Option = 0 });
            s.HouseRules.BoardEarned[me] = 1;
            yield return SimWait.Ticks(runner, 3);
            Assert.AreEqual(BoardChoice.Perk, BuildBoard.Open(s, d, me));
            yield return CoreHudTest.Shot(doc, "style-perks-" + Tag, 1366, 768);
            BuildBoardHud.SetOpen(false);
            s.Tech.Players[me].HallTier = BuildBoard.Rules(d).boomtownTier;
            s.Players[me].Wood = s.Players[me].Gold = 5000000;
            var university = HudOverlapTest.Put(runner.Match, "university");
            Object.FindAnyObjectByType<PlacementController>().Select(university.Id);
            yield return SimWait.Ticks(runner, 5);
            yield return CoreHudTest.Shot(doc, "style-university-" + Tag, 1366, 768);
            Object.FindAnyObjectByType<PlacementController>().Select(0);
            StreamBoard.SetOpen(true);
            yield return null; yield return null;
            var tab = hud.Root.Q<Button>("board-tab-upgrades");
            using (var e = NavigationSubmitEvent.GetPooled()) { e.target = tab; tab.SendEvent(e); }
            yield return SimWait.Ticks(runner, 3);
            yield return CoreHudTest.Shot(doc, "style-upgrades-" + Tag, 1366, 768);
            StreamBoard.SetOpen(false);
        }
    }
}
