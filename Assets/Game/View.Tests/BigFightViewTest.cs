using System.Collections;
using System.IO;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // Big fights: the switch on the skirmish setup (on to start with), the one line at the top all match long, the card
    // that asks before a fight, its two keys' commands, and the match without them. Pictures go to AOV_FIGHT_SHOTS=<folder>
    // (by default ~/.cache/age-of-villages/fight-shots) at 1366 x 768 and 1920 x 1080, the HUD over the world.
    public class BigFightViewTest
    {
        static readonly Vector2Int[] Sizes = { new Vector2Int(1366, 768), new Vector2Int(1920, 1080) };
        string keptFights;

        [SetUp]
        public void Forget()
        {
            keptFights = PlayerPrefs.HasKey(ObjectiveChoice.PrefKey) ? PlayerPrefs.GetString(ObjectiveChoice.PrefKey) : null;
            PlayerPrefs.DeleteKey(ObjectiveChoice.PrefKey);
        }

        [TearDown]
        public void PutBack()
        {
            if (keptFights != null) PlayerPrefs.SetString(ObjectiveChoice.PrefKey, keptFights); else PlayerPrefs.DeleteKey(ObjectiveChoice.PrefKey);
            ObjectiveChoice.Override = null;
            typeof(SkirmishSetup).GetProperty("Last").SetValue(null, null);
            MatchRunner.StartLayout = null; MatchRunner.StartSeed = null; MatchRunner.PinComps = null;
        }

        static string Folder
        {
            get
            {
                var f = System.Environment.GetEnvironmentVariable("AOV_FIGHT_SHOTS");
                return !string.IsNullOrEmpty(f) ? f : Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), ".cache/age-of-villages/fight-shots");
            }
        }

        static Texture2D Read(RenderTexture rt)
        {
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var t = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            t.Apply();
            RenderTexture.active = prev;
            return t;
        }

        // Lays the HUD out at each size, checks it there, and writes it over the world.
        static IEnumerator At(UIDocument doc, string name, System.Action<VisualElement, string> check, bool world = true)
        {
            foreach (var size in Sizes)
            {
                var settings = doc.panelSettings;
                var rt = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32);
                settings.targetTexture = rt; settings.clearColor = true; settings.colorClearValue = new Color(0f, 0f, 0f, 0f);
                for (int f = 0; f < 6; f++) yield return null;
                string where = " at " + size.x + "x" + size.y;
                if (check != null) check(doc.rootVisualElement, where);
                var top = Read(rt);
                if (world)
                {
                    var cam = Camera.main;
                    var ground = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32);
                    var before = cam.targetTexture;
                    cam.targetTexture = ground; cam.Render(); cam.targetTexture = before;
                    var under = Read(ground);
                    var a = under.GetPixels32(); var b = top.GetPixels32();
                    for (int i = 0; i < a.Length; i++)
                    {
                        float k = 1f - b[i].a / 255f;
                        b[i] = new Color32((byte)Mathf.Min(255f, b[i].r + a[i].r * k), (byte)Mathf.Min(255f, b[i].g + a[i].g * k), (byte)Mathf.Min(255f, b[i].b + a[i].b * k), 255);
                    }
                    top.SetPixels32(b); top.Apply();
                    Object.Destroy(under); ground.Release(); Object.Destroy(ground);
                }
                Directory.CreateDirectory(Folder);
                File.WriteAllBytes(Path.Combine(Folder, name + "-" + size.x + "x" + size.y + ".png"), top.EncodeToPNG());
                Object.Destroy(top);
                settings.targetTexture = null; settings.clearColor = false;
                yield return null;
                rt.Release(); Object.Destroy(rt);
            }
        }

        static bool Shown(VisualElement e) { return e != null && e.panel != null && HudOverlapTest.Shown(e); }

        // On screen, big enough to read, whole, and clear of everything round it.
        static void Clear(VisualElement root, string name, string where)
        {
            var e = root.Q(name);
            Assert.IsTrue(Shown(e), name + " shows" + where);
            var r = e.worldBound; var screen = root.panel.visualTree.layout;
            Assert.IsTrue(r.xMin >= 0f && r.yMin >= 0f && r.xMax <= screen.width && r.yMax <= screen.height, name + " is on screen" + where + ": " + r);
            foreach (var l in e.Query<Label>().ToList())
            {
                if (!Shown(l) || string.IsNullOrEmpty(l.text)) continue;
                Assert.GreaterOrEqual(l.resolvedStyle.fontSize, 12.9f, l.text + where);
                Assert.LessOrEqual(l.worldBound.xMax, r.xMax + 1f, l.text + " runs out of " + name + where);
                Assert.LessOrEqual(l.worldBound.yMax, r.yMax + 1f, l.text + " runs out of " + name + where);
            }
            foreach (var other in new[] { "score-header", "resource-dock", "stats-toggle", "team-column", "army-column", "minimap", "build-dock", "peoples-row", "house-rules-row", "frontier-row",
                "weather-readout", "poster", "objective-readout", "fight-card" })
            {
                var o = root.Q(other);
                if (other == name || !Shown(o)) continue;
                var b = o.worldBound;
                Assert.IsFalse(new Rect(r.x + 1, r.y + 1, r.width - 2, r.height - 2).Overlaps(new Rect(b.x + 1, b.y + 1, b.width - 2, b.height - 2)), name + " " + r + " lies over " + other + " " + b + where);
            }
        }

        static void Whole(VisualElement root, string where)
        {
            var status = root.Q<Label>(className: "objective-readout__status");
            float wants = status.MeasureTextSize(status.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;
            Assert.LessOrEqual(wants, status.resolvedStyle.width + 1f, "cut short" + where + ": " + status.text);
        }

        [UnityTest, Timeout(400000)]
        public IEnumerator TheLineIsAlwaysThereAndTheCardAsksBeforeAFight()
        {
            ObjectiveChoice.Override = ObjectiveSystem.Fights;
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var hud = Object.FindAnyObjectByType<HudController>();
            var doc = hud.GetComponent<UIDocument>();
            var rig = Object.FindAnyObjectByType<RtsCamera>();
            var s = runner.Match.State;
            var st = s.Objective;
            var t = ObjectiveDefs.Shipped.fights;
            Assert.IsTrue(st.Rotates);
            yield return SimWait.Ticks(runner, 3);
            runner.Paused = true;
            var line = hud.Root.Q("objective-readout");
            var title = line.Q<Label>(className: "objective-readout__title");
            var timer = line.Q<Label>(className: "objective-readout__timer");
            StringAssert.StartsWith(ObjectiveSystem.Current(s).name, title.text, "from the first minute");
            StringAssert.StartsWith("next in ", timer.text);
            Assert.IsTrue(Shown(hud.Root.Q("objective-mark-0")), "the map marks where");
            Assert.IsFalse(Shown(hud.Root.Q("fight-card")), "no question yet");
            yield return At(doc, "1-next", (root, where) => { Clear(root, "objective-readout", where); Whole(root, where); });

            runner.DebugFastForward(t.firstStartTicks - t.warningTicks + 20 - s.Tick);
            yield return null; yield return null;
            Assert.AreEqual(ObjectivePhase.Warning, st.Phase);
            Assert.IsFalse(string.IsNullOrEmpty(hud.Root.Q("fight-ride").Q<Label>(className: "fight-card__sub").text), "what riding costs");
            yield return At(doc, "2-question", (root, where) => { Clear(root, "objective-readout", where); Clear(root, "fight-card", where); Whole(root, where); });

            var card = FindCard(hud);
            card.Answer(false);
            runner.Paused = false;
            yield return SimWait.Ticks(runner, 3);
            runner.Paused = true;
            Assert.AreEqual(0, st.Sent[runner.HumanPlayer], "they hold the lanes");
            Assert.IsFalse(Shown(hud.Root.Q("fight-card")), "answered, the card goes");
            StringAssert.Contains("you hold the lanes", ObjectiveHud.LastStatus);
            card.Answer(true);
            runner.Paused = false;
            yield return SimWait.Ticks(runner, 3);
            runner.Paused = true;
            Assert.AreNotEqual(0, st.Sent[runner.HumanPlayer], "and ride after all");

            runner.DebugFastForward(t.firstStartTicks + 60 - s.Tick);
            yield return null; yield return null;
            if (st.Phase == ObjectivePhase.Active)
            {
                using (var click = ClickEvent.GetPooled()) { click.target = line; line.SendEvent(click); }
                yield return null; yield return null;
                yield return At(doc, "3-fight", (root, where) => { Clear(root, "objective-readout", where); Whole(root, where); });
            }
            for (int i = 0; i < 200 && st.Phase != ObjectivePhase.Idle; i++) runner.DebugFastForward(10);
            yield return null; yield return null;
            Assert.AreEqual(ObjectivePhase.Idle, st.Phase);
            StringAssert.Contains("won", title.text, "who won");
            yield return At(doc, "4-won", (root, where) => { Clear(root, "objective-readout", where); Whole(root, where); });

            // Every fight's every line fits the space it has.
            foreach (var o in ObjectiveDefs.Shipped.objectives)
                Assert.LessOrEqual(("Nobody won " + o.name + o.prize + "next in 2:59").Length, 92, o.id);
            runner.Paused = false;
        }

        static FightCard FindCard(HudController hud)
        {
            var parts = (IHudPart[])typeof(HudController).GetField("parts", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(hud);
            foreach (var p in parts) if (p is FightCard c) return c;
            return null;
        }

        [UnityTest, Timeout(400000)]
        public IEnumerator ASkirmishHasBigFightsUnlessSwitchedOff()
        {
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return null; yield return null;
            var menu = Object.FindAnyObjectByType<MainMenu>();
            var doc = menu.GetComponent<UIDocument>();
            menu.NewGame();
            menu.PickMap(MapLayout.Badlands);
            yield return null;
            Assert.IsTrue(menu.BigFightsPick, "on to start with");
            yield return At(doc, "0-setup", (root, where) =>
            {
                var box = root.Q("rules-row");
                Assert.IsTrue(Shown(root.Q("fights-off")), "the Off switch" + where);
                Assert.LessOrEqual(box.worldBound.yMax, box.parent.worldBound.yMax + 1f, "the rules fit their column" + where);
            }, false);
            menu.PickBigFights(false);
            yield return null;
            StringAssert.Contains("no big fights", doc.rootVisualElement.Q<Label>("summary-rules").text);
            menu.PickMap(MapLayout.ThreeLanes);
            yield return null;
            Assert.IsNotNull(doc.rootVisualElement.Q("fights-none"), "the practice maps say they have none");
            menu.PickMap(MapLayout.Badlands);
            menu.StartMatch();
            MatchRunner runner = null;
            float giveUp = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < giveUp && (runner == null || runner.Match == null)) { yield return null; runner = Object.FindAnyObjectByType<MatchRunner>(); }
            Assert.IsFalse(runner.Match.State.Objective.On, "Off means off");
            Assert.IsTrue(runner.Match.State.Support.OpenCalls, "calls are open in every skirmish");
            yield return SimWait.SceneStarted();
            yield return null;
            Assert.IsFalse(Shown(Object.FindAnyObjectByType<HudController>().Root.Q("objective-readout")));
        }

        [Test]
        public void TheLanLineCarriesBigFightsAndBothMachinesPlayTheSame()
        {
            var setup = new LanSetup { Layout = MapLayout.Badlands, Seed = 4, BigFights = true };
            var heard = LanSetup.Parse(setup.Write());
            Assert.IsTrue(heard.BigFights);
            Assert.IsFalse(LanSetup.Parse(new LanSetup { Seed = 4 }.Write()).BigFights);
            var a = LanGame.SessionFor(setup, DefsLoader.Load()).Match;
            var b = LanGame.SessionFor(heard, DefsLoader.Load()).Match;
            Assert.IsTrue(a.State.Objective.Rotates && a.State.Support.OpenCalls);
            Assert.AreEqual(a.Checksum(), b.Checksum());
        }
    }
}
