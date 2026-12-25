using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AgeOfVillages.Sim;
using AgeOfVillages.View;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    /// <summary>The play style board as one path (BuildBoardHud), in the running game, with a picture of every state (CoreHudTest.Folder).</summary>
    public class StylePathTest
    {
        MatchRunner runner;
        MatchState s;
        GameDefs d;
        int me;
        UIDocument doc;
        VisualElement root;

        InputSettings.BackgroundBehavior keptBackground;
        InputSettings.EditorInputBehaviorInPlayMode keptEditor;
        Keyboard keys;
        readonly List<string> bad = new List<string>(); // every word outside its place, said together at the end
        readonly Dictionary<string, string> kept = new Dictionary<string, string>(); // the setup's own picks, put back afterwards

        [SetUp]
        public void KeysReachTheGame()
        {
            kept.Clear(); bad.Clear();
            foreach (var key in CoreHudTest.SetupKeys) { if (PlayerPrefs.HasKey(key)) kept[key] = PlayerPrefs.GetString(key); PlayerPrefs.DeleteKey(key); }
            var st = InputSystem.settings;
            keptBackground = st.backgroundBehavior; keptEditor = st.editorInputBehaviorInPlayMode;
            st.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            st.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            keys = InputSystem.AddDevice<Keyboard>("Test keyboard");
            if (!keys.enabled) InputSystem.EnableDevice(keys);
        }

        [TearDown]
        public void PutThingsBack()
        {
            if (keys != null) InputSystem.RemoveDevice(keys);
            InputSystem.settings.backgroundBehavior = keptBackground;
            InputSystem.settings.editorInputBehaviorInPlayMode = keptEditor;
            foreach (var key in CoreHudTest.SetupKeys)
                if (kept.TryGetValue(key, out string was)) PlayerPrefs.SetString(key, was); else PlayerPrefs.DeleteKey(key);
            typeof(SkirmishSetup).GetProperty("Last").SetValue(null, null);
            BuildBoardHud.SetOpen(false);
        }

        void Bind()
        {
            runner = Object.FindAnyObjectByType<MatchRunner>();
            s = runner.Match.State; d = runner.Match.Defs; me = runner.HumanPlayer;
            doc = Object.FindAnyObjectByType<HudController>().GetComponent<UIDocument>();
            root = doc.rootVisualElement;
        }

        IEnumerator Press(Key key)
        {
            keys.MakeCurrent();
            InputSystem.QueueStateEvent(keys, new KeyboardState(key));
            for (int f = 0; f < 3; f++) yield return null;
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            for (int f = 0; f < 3; f++) yield return null;
        }

        static IEnumerator Frames(int n) { for (int f = 0; f < n; f++) yield return null; }

        // The board drawn at both sizes, and at the largest text: inside the screen, over the bottom bar, right of the
        // heroes, and every word inside its card.
        IEnumerator Picture(string name, bool sizes = true)
        {
            for (float until = Time.realtimeSinceStartup + 10f; PortraitStudio.Left > 0 && Time.realtimeSinceStartup < until;) yield return null;
            yield return new WaitForSecondsRealtime(0.8f); // the trail has grown
            yield return Fits(name, 1366, 768, 1f);
            yield return CoreHudTest.Shot(doc, "style-path-" + name, 1366, 768);
            if (!sizes) yield break;
            yield return Fits(name, 1920, 1080, 1f);
            yield return CoreHudTest.Shot(doc, "style-path-" + name, 1920, 1080);
            yield return Fits(name, 1366, 768, 1.25f);
            doc.panelSettings.scale = 1.25f;
            yield return CoreHudTest.Shot(doc, "style-path-" + name + "-large-text", 1366, 768);
            doc.panelSettings.scale = 1f;
        }

        IEnumerator Fits(string name, int w, int h, float scale)
        {
            var settings = doc.panelSettings;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            settings.targetTexture = rt; settings.scale = scale;
            yield return Frames(6);
            var board = root.Q(BuildBoardHud.WindowName);
            var r = board.worldBound;
            string at = name + " at " + w + "x" + h + " x" + scale + ": ";
            var screen = root.panel.visualTree.layout;
            float dock = root.Q("build-dock").worldBound.yMin;
            if (r.xMin < 0f || r.yMin < 0f || r.xMax > screen.width || r.yMax > dock + 1f) bad.Add(at + "the board " + r + " in " + screen + ", the bar from " + dock);
            foreach (var l in board.Query<Label>().ToList())
            {
                if (l.text.Length == 0) continue;
                var words = l.MeasureTextSize(l.text, l.contentRect.width + 1f, VisualElement.MeasureMode.AtMost, 0f, VisualElement.MeasureMode.Undefined);
                float line = l.MeasureTextSize(l.text, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined).x;
                if (l.resolvedStyle.whiteSpace == WhiteSpace.NoWrap && line > l.contentRect.width + 2f) bad.Add(at + "'" + l.text + "' is cut off");
                var inner = l.worldBound; var box = l.parent.worldBound;
                if (inner.yMax > box.yMax + 1f || inner.xMax > box.xMax + 1f || inner.xMin < box.xMin - 1f || words.y > l.contentRect.height + 2f || words.x > l.contentRect.width + 2f) bad.Add(at + "'" + l.text + "' " + inner + " leaves " + box + ", needs " + words);
            }
            foreach (var fact in board.Query(className: "bb-fact").ToList())
                if (fact.worldBound.yMax > fact.parent.worldBound.yMax - 1f) bad.Add(at + "a card's last line " + fact.worldBound + " leaves " + fact.parent.worldBound);
            settings.targetTexture = null; settings.scale = 1f;
            yield return null;
            rt.Release(); Object.Destroy(rt);
        }

        void AllFits() { Assert.IsEmpty(bad, string.Join("\n", bad)); }

        string Sub { get { return root.Q<Label>("build-board-button-sub").text; } }

        // Owner, 24 Dec: the basic setup first, then one path. The whole way: nothing asks at the start, six buildings and the
        // button glows, three cards, one path, back, another one, taken; two cards twice; the own path; the small bonus.
        [UnityTest, Timeout(600000)]
        public IEnumerator ThePlayStyleIsOnePathFromThreeCardsToTheOwnTrail()
        {
            yield return CoreHudTest.StartCoreGame();
            Bind();
            yield return SimWait.Ticks(runner, 10);
            var button = root.Q<Button>(BuildBoardHud.ButtonName);
            var board = root.Q(BuildBoardHud.WindowName);
            Assert.IsTrue(HudOverlapTest.Shown(button));
            Assert.IsFalse(BuildBoardHud.Current.Ready, "nothing asks at the start");
            Assert.AreEqual("No hurry", Sub);
            foreach (var id in new[] { "homestead", "lumbercamp", "mine", "house", "house", "sheriff" }) HudOverlapTest.Put(runner.Match, id);
            yield return SimWait.Ticks(runner, 3);
            yield return Frames(3);
            Assert.IsTrue(button.ClassListContains(BuildBoardHud.ReadyClass), "six buildings stand: it glows");
            Assert.AreEqual("Choose one", Sub);
            yield return Frames(60);
            Assert.IsFalse(BuildBoardHud.Open || HudOverlapTest.Shown(board), "nothing opens by itself");

            // First look: three cards, one of them the easiest, and nothing else to press.
            CoreHudTest.Click(button);
            yield return Frames(4);
            Assert.IsTrue(HudOverlapTest.Shown(board));
            Assert.AreEqual(3, board.Query<Button>(className: "bb-card--open").ToList().Count);
            Assert.AreEqual(1, board.Query<Label>().ToList().Count(l => l.text.StartsWith("Easiest")));
            Assert.IsNull(board.Q("build-board-confirm"), "nothing to confirm yet");
            yield return Picture("1-first-look");

            // One click opens a path and picks nothing; Esc and the button lead back; the other two are folded, one click away.
            CoreHudTest.Click(board.Q<Button>("build-board-build-0"));
            yield return Frames(4);
            Assert.AreEqual(-1, BuildBoard.BuildOf(s, me), "the first click only looks");
            Assert.AreEqual(2, board.Query<Button>(className: "bb-fold").ToList().Count);
            yield return Picture("2-one-path");
            Assert.IsTrue(BuildBoardHud.CloseOnEscape(Time.frameCount));
            yield return Frames(3);
            Assert.IsTrue(BuildBoardHud.Open && board.Q("build-board-confirm") == null, "Esc goes back to the three");
            yield return Press(Key.Digit2);
            StringAssert.Contains(BuildBoard.Rules(d).builds[1].name, board.Q<Label>("build-board-title").text, "2 opens the second");
            Assert.IsFalse(Object.FindAnyObjectByType<PlacementController>().Active, "and takes no building in hand");
            CoreHudTest.Click(board.Q<Button>("build-board-build-0"));
            yield return Frames(3);
            CoreHudTest.Click(board.Q<Button>("build-board-confirm"));
            yield return SimWait.Ticks(runner, 3);
            yield return Frames(3);
            Assert.AreEqual(0, BuildBoard.BuildOf(s, me), "the second click takes it");
            Assert.IsFalse(BuildBoardHud.Open || BuildBoardHud.Current.Ready);
            Assert.AreEqual(BuildBoard.Rules(d).builds[0].name, Sub);

            // Between the choices: the own path only.
            CoreHudTest.Click(button);
            yield return Frames(4);
            Assert.IsEmpty(board.Query<Button>(className: "bb-card--open").ToList(), "nothing to take");
            Assert.IsFalse(board.Query<Label>().ToList().Any(l => l.text == BuildBoard.Rules(d).builds[1].name), "nothing of the other two");
            yield return Picture("3-between");
            BuildBoardHud.SetOpen(false);

            // The second choice: two cards, taken by keys alone. It does not glow while the town is being hit.
            s.Tech.Players[me].HallTier = 2; // direct test write, as below
            yield return SimWait.Ticks(runner, 3);
            yield return Frames(2);
            Assert.IsTrue(BuildBoardHud.Current.Ready);
            s.Buildings.First(b => b.Owner == me && d.buildings[b.Def].laneTier > 0).Hp -= 50;
            yield return SimWait.Ticks(runner, 3);
            yield return Frames(2);
            Assert.IsFalse(BuildBoardHud.Current.Ready, "a tower is hit: no glow");
            yield return SimWait.Ticks(runner, 60); yield return SimWait.Ticks(runner, 60);
            yield return Frames(2);
            Assert.IsTrue(BuildBoardHud.Current.Ready || MatchNews.Attacked(s), "quiet again");
            yield return Press(Key.P);
            Assert.IsFalse(BuildBoardHud.Open, "P is not its key");
            CoreHudTest.Click(button);
            yield return Frames(3);
            Assert.IsTrue(BuildBoardHud.Open);
            yield return Picture("4-second-choice");
            yield return Press(Key.Digit1);
            Assert.AreEqual(-1, BuildBoard.BranchOf(s, me, 0));
            yield return Picture("5-second-choice-picked");
            yield return Press(Key.Enter);
            yield return SimWait.Ticks(runner, 3);
            Assert.AreEqual(0, BuildBoard.BranchOf(s, me, 0), "Enter takes it");
            Assert.IsFalse(BuildBoardHud.Open);

            s.Tech.Players[me].HallTier = 3;
            yield return SimWait.Ticks(runner, 3);
            BuildBoardHud.SetOpen(true);
            yield return Frames(3);
            yield return Picture("6-third-choice", false);
            CoreHudTest.Click(board.Q<Button>("build-board-option-1"));
            yield return Frames(3);
            CoreHudTest.Click(board.Q<Button>("build-board-confirm"));
            yield return SimWait.Ticks(runner, 3);
            Assert.AreEqual(1, BuildBoard.BranchOf(s, me, 1));
            if (BuildBoard.Open(s, d, me) == BoardChoice.None)
            {
                BuildBoardHud.SetOpen(true);
                yield return Frames(3);
                yield return Picture("7-whole-path");
                BuildBoardHud.SetOpen(false);
            }

            // A small bonus: its own small window, two cards, one click.
            s.HouseRules.BoardEarned[me] = 2;
            yield return SimWait.Ticks(runner, 1);
            yield return Frames(3);
            Assert.AreEqual("Small bonus", Sub);
            BuildBoardHud.SetOpen(true);
            yield return Frames(3);
            var two = board.Query<Button>(className: "bb-card--open").ToList();
            Assert.AreEqual(2, two.Count);
            yield return Picture("8-small-bonus");
            CoreHudTest.Click(board.Query<Button>(className: "bb-card--open").First());
            yield return SimWait.Ticks(runner, 3);
            Assert.AreEqual(1, BuildBoard.PerkCount(s, me));
            Assert.IsFalse(BuildBoardHud.Open);
            AllFits();
        }

        // Every people's three cards, paths and pairs: all words inside their cards, a picture of the first look and of each path.
        [UnityTest, Timeout(1200000)]
        public IEnumerator EveryPeoplesCardsHoldTheirWords([Values("human", "orc", "elf", "glacian", "ancient_elf", "hag")] string race)
        {
            PlayerPrefs.SetString(SkirmishSetup.RaceKey, race);
            yield return CoreHudTest.StartCoreGame();
            Bind();
            yield return SimWait.Ticks(runner, 10);
            BuildBoardHud.SetOpen(true);
            yield return Frames(3);
            yield return Picture(race + "-cards", false);
            var mine = Enumerable.Range(0, BuildBoard.Rules(d).builds.Count).Where(i => BuildBoard.Offers(s, d, me, i)).ToList();
            Assert.AreEqual(3, mine.Count);
            foreach (int b in mine)
            {
                CoreHudTest.Click(root.Q<Button>("build-board-build-" + b));
                yield return Frames(3);
                yield return Picture(race + "-" + BuildBoard.Rules(d).builds[b].id, false);
            }
            foreach (int b in mine)
                for (int step = 0; step < 3; step++)
                {
                    BuildBoardHud.SetOpen(false);
                    s.HouseRules.BoardPick[me] = b;
                    s.HouseRules.BoardEarned[me] = 0;
                    s.HouseRules.BoardTown[me] = step == 0 ? -1 : 1; s.HouseRules.BoardBoom[me] = step == 2 ? 1 : -1; // direct test writes
                    s.Tech.Players[me].HallTier = step == 0 ? 2 : 3;
                    yield return Frames(2);
                    BuildBoardHud.SetOpen(true);
                    yield return Frames(3);
                    yield return Picture(race + "-" + BuildBoard.Rules(d).builds[b].id + "-" + (step + 2), false);
                }
            AllFits();
        }
    }
}
