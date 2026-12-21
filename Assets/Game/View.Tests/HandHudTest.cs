using System.Collections;
using System.IO;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // The Sheriff's Hand on screen: the four powers sit in one row on the build bar, which is no taller than before and
    // covers nothing, at 1366 x 768 and 1920 x 1080; the keys aim and Escape drops the aim without opening the pause
    // menu; the line by the pointer gives the rules' reasons; a use is drawn. Pictures go to AOV_HAND_SHOTS, or
    // ~/.cache/age-of-villages/hand-shots.
    public class HandHudTest
    {
        static readonly Vector2Int[] Sizes = { new Vector2Int(1366, 768), new Vector2Int(1920, 1080) };

        static string Folder
        {
            get
            {
                string f = System.Environment.GetEnvironmentVariable("AOV_HAND_SHOTS");
                return !string.IsNullOrEmpty(f) ? f : Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), ".cache/age-of-villages/hand-shots");
            }
        }

        MatchRunner runner;
        VisualElement root;
        PanelSettings settings;
        HandView view;
        bool inputChanged;
        InputSettings.BackgroundBehavior keptBackground;
        InputSettings.EditorInputBehaviorInPlayMode keptEditor;

        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        [TearDown]
        public void PutBack()
        {
            HandView.IgnorePointer = false;
            if (settings != null) { settings.targetTexture = null; settings.clearColor = false; }
            if (!inputChanged) return;
            InputSystem.settings.backgroundBehavior = keptBackground; InputSystem.settings.editorInputBehaviorInPlayMode = keptEditor;
            inputChanged = false;
        }

        IEnumerator Open()
        {
            HandView.IgnorePointer = true;
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            runner = Object.FindAnyObjectByType<MatchRunner>();
            var hud = Object.FindAnyObjectByType<HudController>();
            root = hud.Root;
            settings = hud.GetComponent<UIDocument>().panelSettings;
            view = HandView.Instance;
            Assert.IsTrue(SheriffsHand.Plays(runner.Match.State), "a match from the game has the powers");
            Assert.IsNotNull(view);
            runner.DebugFastForward(900);
            var p = runner.Match.State.Players[runner.HumanPlayer];
            p.Food = p.Wood = p.Gold = 900 * 1000; // direct test write: the powers are affordable
            yield return SimWait.Ticks(runner, 2);
        }

        IEnumerator Press(Key key)
        {
            if (!inputChanged)
            {
                var s = InputSystem.settings; // a batch-mode run has no focused game view
                keptBackground = s.backgroundBehavior; keptEditor = s.editorInputBehaviorInPlayMode;
                s.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                s.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                inputChanged = true;
            }
            var keyboard = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
            if (!keyboard.enabled) InputSystem.EnableDevice(keyboard);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null; yield return null;
        }

        static IEnumerator Until(System.Func<bool> done, float seconds)
        {
            float giveUp = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        Unit Hero(int owner)
        {
            foreach (var u in runner.Match.State.Units) if (u.IsHero && u.Owner == owner && u.Hp > 0) return u;
            Assert.Fail("no hero of side " + owner + " is up");
            return null;
        }

        static TilePos TileOf(Unit u) { return new TilePos(u.Pos.X / Geo.Tile, u.Pos.Y / Geo.Tile); }

        // The world with the HUD over it, at this size.
        IEnumerator Shot(string name, Vector2Int size)
        {
            var ui = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32);
            settings.targetTexture = ui; settings.clearColor = true; settings.colorClearValue = new Color(0f, 0f, 0f, 0f);
            for (int f = 0; f < 5; f++) yield return null;
            var world = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32);
            var cam = Camera.main;
            var before = cam.targetTexture;
            cam.targetTexture = world; cam.Render(); cam.targetTexture = before;
            var ta = Read(world); var tb = Read(ui);
            var pa = ta.GetPixels32(); var pb = tb.GetPixels32();
            for (int i = 0; i < pa.Length; i++)
            {
                float k = 1f - pb[i].a / 255f;
                pa[i] = new Color32((byte)Mathf.Clamp(pb[i].r + pa[i].r * k, 0, 255), (byte)Mathf.Clamp(pb[i].g + pa[i].g * k, 0, 255), (byte)Mathf.Clamp(pb[i].b + pa[i].b * k, 0, 255), 255);
            }
            ta.SetPixels32(pa); ta.Apply();
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(Path.Combine(Folder, name + "-" + size.x + ".png"), ta.EncodeToPNG());
            Object.Destroy(ta); Object.Destroy(tb);
            settings.targetTexture = null; settings.clearColor = false;
            yield return null;
            world.Release(); Object.Destroy(world); ui.Release(); Object.Destroy(ui);
        }

        static Texture2D Read(RenderTexture from)
        {
            var prev = RenderTexture.active;
            RenderTexture.active = from;
            var t = new Texture2D(from.width, from.height, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, from.width, from.height), 0, 0);
            t.Apply();
            RenderTexture.active = prev;
            return t;
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TheRowSitsOnTheBuildBarAndCoversNothing()
        {
            yield return Open();
            foreach (var size in Sizes)
            {
                string at = " at " + size.x;
                var into = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32);
                settings.targetTexture = into;
                for (int f = 0; f < 4; f++) yield return null;
                // Match screen redesign: the powers are a section of their own beside the build pictures.
                var bar = root.Q(HandHud.SectionName).worldBound;
                Assert.LessOrEqual(root.Q("build-dock").worldBound.height, 165f, "the console keeps its height" + at);
                Assert.IsFalse(root.Q("build-bar").worldBound.Overlaps(bar), "the powers are beside the build pictures" + at);
                var rects = new Rect[HandHud.ButtonNames.Length];
                for (int i = 0; i < rects.Length; i++)
                {
                    var b = root.Q<Button>(HandHud.ButtonNames[i]);
                    Assert.IsNotNull(b, HandHud.ButtonNames[i]);
                    var r = rects[i] = b.worldBound;
                    Assert.IsTrue(HudOverlapTest.Shown(b), b.name + " shows" + at);
                    Assert.AreEqual("", b.text, b.name + " is a picture");
                    var status = root.Q<Label>(HandHud.StatusName + i);
                    Assert.GreaterOrEqual(status.resolvedStyle.fontSize, 13f, b.name + " keeps the text floor");
                    Assert.IsNotEmpty(status.text, b.name + " says its price or wait");
                    Assert.IsTrue(b.parent.Query<Label>().ToList().Exists(l => l.text == HandText.Keys[i]), b.name + " shows its key");
                    Assert.IsTrue(r.xMin >= bar.xMin - 1f && r.xMax <= bar.xMax + 1f && r.yMin >= bar.yMin - 1f && r.yMax <= bar.yMax + 1f, b.name + " " + r + " is inside the bar " + bar + at);
                    Assert.LessOrEqual(status.worldBound.yMax, bar.yMax + 1f, b.name + "'s words are inside" + at);
                    Assert.LessOrEqual(status.worldBound.width, 72f, b.name + " \"" + status.text + "\" fits" + at);
                    for (int k = 0; k < i; k++) Assert.IsFalse(rects[k].Overlaps(r), "two powers overlap" + at);
                    foreach (var card in root.Query<Button>(className: "build-button").ToList())
                        if (HudOverlapTest.Shown(card)) Assert.IsFalse(card.worldBound.Overlaps(r), b.name + " is clear of " + card.name + at);
                }
                settings.targetTexture = null;
                yield return null;
                into.Release(); Object.Destroy(into);
                yield return Shot("1-bar", size);
            }
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TheKeysAimAndEscapeDropsTheAim()
        {
            yield return Open();
            var rts = Object.FindAnyObjectByType<RtsCamera>();
            rts.SetWatching(false);
            yield return Press(Key.Q);
            Assert.IsTrue(view.Aiming, "Q aims");
            Assert.AreEqual(HandPower.PatchUp, view.Power);
            yield return Press(Key.Q);
            Assert.IsFalse(view.Aiming, "a second press drops it");
            var focus = rts.Focus;
            yield return Press(Key.W);
            for (int f = 0; f < 5; f++) yield return null;
            Assert.AreEqual(HandPower.Dynamite, view.Power);
            Assert.AreEqual(focus.z, rts.Focus.z, 0.001f, "W no longer moves the view");
            yield return Press(Key.E);
            Assert.IsTrue(view.Aiming);
            Assert.AreEqual(HandPower.Bugle, view.Power, "another key changes the power");
            yield return Press(Key.Escape);
            Assert.IsFalse(view.Aiming, "Escape drops the aim");
            Assert.IsFalse(runner.Paused, "and does not open the pause menu");
            for (int k = 0; k < runner.Match.State.TeamSize; k++)
                Assert.AreNotEqual(HeroMode.Dead, Teams.At(runner.Match.State, runner.HumanPlayer, k).Mode, "this early nobody is down");
            yield return Press(Key.R);
            Assert.IsFalse(view.Aiming, "nobody is down");
            Assert.AreEqual("None of your heroes is down", HandHud.LastReason);
            Assert.AreEqual("V", Cine.CineAlertChips.KeyName, "the replay card gave up R");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator AimingSaysWhyNotAndAUseIsDrawn()
        {
            yield return Open();
            var m = runner.Match; var s = m.State; var d = m.Defs; int me = runner.HumanPlayer;
            var rts = Object.FindAnyObjectByType<RtsCamera>();
            var hero = Hero(me);
            hero.Hp = hero.MaxHp / 3; // direct test write: hurt
            runner.Paused = false;

            view.Press(HandPower.PatchUp);
            view.Ask(m, s.Map.TownHalls[1 - me]);
            yield return null; yield return null;
            Assert.AreEqual("Nobody of yours can see this ground", HandHud.LastReason);
            view.Use();
            Assert.IsTrue(view.Aiming, "a refused click keeps the aim");
            view.Ask(m, TileOf(hero));
            yield return Until(() => HandHud.LastReason.StartsWith("Heals"), 4f);
            StringAssert.EndsWith(d.hand.patchUp.costFood + " food", HandHud.LastReason);
            foreach (var size in Sizes) { view.Ask(m, TileOf(hero)); rts.LookAt(WorldSpace.FromMilli(hero.Pos), 18f); yield return Shot("2-patch-aim", size); }
            int shown = view.Shown, hp = hero.Hp;
            view.Ask(m, TileOf(hero));
            view.Use();
            yield return Until(() => view.Shown > shown, 5f);
            Assert.Greater(view.Shown, shown, "the healing is drawn");
            Assert.Greater(hero.Hp, hp, "and it healed");
            for (int f = 0; f < 3; f++) yield return null;
            yield return Shot("3-patch", Sizes[1]);
            yield return null; yield return null;
            StringAssert.IsMatch("[0-9]", root.Q<Label>(HandHud.StatusName + 0).text, "the button counts down");
            view.Press(HandPower.PatchUp);
            yield return null; yield return null;
            Assert.IsFalse(view.Aiming);
            StringAssert.Contains("is ready in", HandHud.LastReason);

            // The mark lies on the ground until the blast.
            view.Press(HandPower.Dynamite);
            view.Ask(m, TileOf(hero));
            foreach (var size in Sizes) { view.Ask(m, TileOf(hero)); yield return Shot("4-dynamite-aim", size); }
            shown = view.Shown;
            view.Ask(m, TileOf(hero));
            view.Use();
            yield return Until(() => view.Marks > 0, 5f);
            Assert.AreEqual(1, view.Marks, "the mark is on the ground");
            yield return Shot("5-dynamite-mark", Sizes[1]);
            yield return Until(() => view.Shown >= shown + 2, 10f);
            Assert.AreEqual(0, view.Marks);
            Assert.GreaterOrEqual(view.Shown, shown + 2, "the throw and the blast are drawn");
            yield return Shot("6-blast", Sizes[1]);

            view.Press(HandPower.Bugle);
            view.Ask(m, TileOf(hero));
            yield return null; yield return null;
            Assert.AreEqual("", view.Reason);
            foreach (var size in Sizes) { view.Ask(m, TileOf(hero)); rts.LookAt(WorldSpace.FromMilli(hero.Pos), 26f); yield return Shot("7-bugle-aim", size); }
            view.Ask(m, TileOf(hero));
            view.Use();
            yield return Until(() => SheriffsHand.Uses(s, me, HandPower.Bugle) > 0, 5f);
            Assert.AreEqual(1, SheriffsHand.Uses(s, me, HandPower.Bugle));
            yield return Shot("8-bugle", Sizes[1]);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator LastRoundOffersTheFallenAndGetsOneUp()
        {
            yield return Open();
            var m = runner.Match; var s = m.State; int me = runner.HumanPlayer;
            var u = Hero(me);
            var h = Teams.Of(s, u);
            int slot = -1;
            for (int k = 0; k < s.TeamSize; k++) if (Teams.At(s, me, k) == h) slot = k;
            u.Hp = 0; // direct test write: the hero falls
            yield return Until(() => h.Mode == HeroMode.Dead, 5f);
            Assert.AreEqual(HeroMode.Dead, h.Mode);
            s.Players[me].Gold = 2000 * 1000;
            yield return Press(Key.R);
            Assert.IsTrue(view.Aiming, "R offers the fallen");
            var b = root.Q<Button>(HandHud.FallenName + slot);
            Assert.AreEqual(DisplayStyle.Flex, b.resolvedStyle.display);
            StringAssert.Contains(SheriffsHand.LastRoundPrice(m.Defs, h) + " gold", b.text);
            Assert.AreEqual(DisplayStyle.None, root.Q<Button>(HandHud.ButtonNames[0]).parent.resolvedStyle.display, "in the powers' place");
            foreach (var size in Sizes) yield return Shot("9-last-round", size);
            InfoCardControlsTest.Submit(b);
            yield return Until(() => h.UnitId != 0, 5f);
            Assert.AreNotEqual(0, h.UnitId, "the hero is up");
            Assert.AreEqual(1, SheriffsHand.Uses(s, me, HandPower.LastRound));
            Object.FindAnyObjectByType<RtsCamera>().LookAt(WorldSpace.FromMilli(HeroSystem.HeroUnit(s, h).Pos), 16f);
            for (int f = 0; f < 4; f++) yield return null;
            Assert.IsFalse(view.Aiming);
            yield return Shot("10-risen", Sizes[1]);
            LogAssert.NoUnexpectedReceived();
        }
    }
}
