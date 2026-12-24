using System.Collections;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    /// <summary>The help page and the keys (<see cref="HelpPage"/>, <see cref="GameKeys"/>), with the real keyboard events.</summary>
    public class HelpKeysTest
    {
        readonly CoreHudTest core = new CoreHudTest();
        KeptPrefs prefs;
        Keyboard keyboard;
        InputSettings.BackgroundBehavior keptBackground;
        InputSettings.EditorInputBehaviorInPlayMode keptEditor;

        [SetUp]
        public void Keep()
        {
            core.ForgetSetupPicks();
            prefs = new KeptPrefs(GameKeys.All.Where(k => k.Action != null).Select(k => "key." + k.Id).ToArray());
            var set = InputSystem.settings; // a batch run has no focused game view
            keptBackground = set.backgroundBehavior; keptEditor = set.editorInputBehaviorInPlayMode;
            set.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            set.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            keyboard = InputSystem.AddDevice<Keyboard>("Test keyboard");
            keyboard.MakeCurrent();
        }

        [TearDown]
        public void PutBack()
        {
            GameKeys.StopListening();
            GameKeys.Reset();
            prefs.Dispose();
            InputSystem.RemoveDevice(keyboard);
            InputSystem.settings.backgroundBehavior = keptBackground; InputSystem.settings.editorInputBehaviorInPlayMode = keptEditor;
            core.PutThingsBack();
        }

        IEnumerator Press(Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            // The Input System waits a moment for a better match when it listens for a new key.
            for (float until = Time.realtimeSinceStartup + 0.2f; Time.realtimeSinceStartup < until;) yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null; yield return null;
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator AKeyIsChangedRefusedRememberedAndReset()
        {
            yield return CoreHudTest.StartCoreGame();
            var hud = Object.FindAnyObjectByType<HudController>();
            var end = Object.FindAnyObjectByType<EndScreen>();
            var root = hud.Root;
            yield return SimWait.Ticks(Object.FindAnyObjectByType<MatchRunner>(), 5);
            yield return Press(Key.Escape);
            Assert.IsTrue(end.MenuOpen, "Esc pauses");
            CoreHudTest.Click(root.Q<Button>("pause-settings"));
            CoreHudTest.Click(root.Q<Button>("settings-keys-open"));
            Button Cap(string id) { return root.Q<Button>("help-key-" + id); }
            string Note() { return root.Q<Label>("help-key-note").text; }
            Assert.AreEqual("G", Cap("shop").text);

            CoreHudTest.Click(Cap("shop"));
            Assert.AreEqual("?", Cap("shop").text);
            yield return Press(Key.H);
            Assert.AreEqual("H", Cap("shop").text);

            CoreHudTest.Click(Cap("board"));
            yield return Press(Key.H);
            Assert.AreEqual("B", Cap("board").text, "a key does one thing");
            StringAssert.StartsWith("The key H is taken", Note());
            CoreHudTest.Click(Cap("board"));
            yield return Press(Key.Digit1);
            Assert.AreEqual("B", Cap("board").text, "the fixed keys stay theirs");

            CoreHudTest.Click(Cap("board"));
            yield return Press(Key.Escape);
            Assert.AreEqual("B", Cap("board").text);
            Assert.IsTrue(end.MenuOpen, "that Esc only stops the waiting");
            yield return Press(Key.Escape);
            Assert.IsFalse(end.MenuOpen, "the next one goes on with the match");

            yield return Press(Key.G);
            Assert.IsFalse(hud.State.ShopOpen, "the old key is free");
            yield return Press(Key.H);
            Assert.IsTrue(hud.State.ShopOpen);
            Assert.IsTrue(root.Query<Label>().ToList().Any(l => l.text == "H" && HudOverlapTest.Shown(l)), "the button says so");

            // As the game starts again.
            foreach (var k in GameKeys.All.Where(k => k.Action != null)) k.Action.RemoveAllBindingOverrides();
            Assert.AreEqual("G", GameKeys.Shop.Name);
            GameKeys.ReadStored();
            Assert.AreEqual("H", GameKeys.Shop.Name, "remembered");
            GameKeys.Reset();
            GameKeys.ReadStored();
            Assert.AreEqual("G", GameKeys.Shop.Name, "forgotten");
        }

        // The words of the help page come with names and numbers from the game's data: one that is gone would show as {this}.
        [Test]
        public void EveryWordOfTheHelpPageIsFilledIn()
        {
            var d = DefsLoader.Load();
            foreach (var c in HelpPage.Chapters())
            {
                string all = string.Join(" ", c.lines.Select(l => l.name + " " + l.text).Prepend(c.text).Select(t => HelpPage.Fill(t, d)));
                Debug.Log("[help] " + c.id + ": " + Regex.Matches(all, @"\S+").Count + " words. " + all);
                StringAssert.DoesNotMatch(@"[{}]", all, c.id);
            }
        }

        // The old game's files, which go with it, read keys of their own; the campaign's map moves with W A S D as well.
        static readonly string[] OldGame = { "HandView.cs", "BoardPanel.cs", "TownPlanPanel.cs", "TargetBar.cs", "FightCard.cs" };

        [Test]
        public void EveryKeyOfAMatchIsOnTheList()
        {
            var read = new Regex(@"\b(?![wasd]Key)([a-z]|f\d+|digit\d|backquote|minus|equals|delete|backspace)Key\.(was|is)\w+|\[(\w+\.)*Key\.\w+\]");
            foreach (var file in Directory.GetFiles(Path.Combine(Application.dataPath, "Game", "View"), "*.cs", SearchOption.AllDirectories))
                if (!OldGame.Contains(Path.GetFileName(file)))
                    Assert.IsFalse(read.IsMatch(File.ReadAllText(file)), Path.GetFileName(file) + " reads " + read.Match(File.ReadAllText(file)).Value + ": put the key into GameKeys, where the keys page lists it and the player can change it");
        }
    }
}
