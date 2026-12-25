using System.Collections;
using System.IO;
using System.Linq;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // The core game's Glacians, Ancient Elves and Hag Covens on screen: the gallery's buttons and mouth, the grid's links
    // and jumps, the bargains behind their glowing button. Pictures go to ~/.cache/age-of-villages/deep-races-shots.
    public class DeepRacesViewTest
    {
        static readonly string Folder = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), ".cache/age-of-villages/deep-races-shots");

        MatchRunner runner;
        RtsCamera rig;
        VisualElement root;

        [TearDown]
        public void ForgetSetup() { SetLast(null); }

        static void SetLast(SkirmishSetup setup) { typeof(SkirmishSetup).GetProperty("Last").SetValue(null, setup); }

        IEnumerator Start(string race, int build)
        {
            SetLast(new SkirmishSetup { Layout = MapLayout.Badlands, PlayerRace = race, RivalRace = "human", HouseRules = "stream" });
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            runner = Object.FindAnyObjectByType<MatchRunner>();
            rig = Object.FindAnyObjectByType<RtsCamera>();
            root = Object.FindAnyObjectByType<HudController>().Root;
            var s = runner.Match.State;
            Assert.AreEqual(race, StreamRaces.Of(s, runner.Match.Defs, runner.HumanPlayer));
            int first = BuildBoard.Rules(runner.Match.Defs).builds.FindIndex(b => b.race == race);
            runner.Enqueue(new PickBuild { Player = runner.HumanPlayer, Build = first + build });
            yield return SimWait.Ticks(runner, 2);
            Assert.AreEqual(first + build, BuildBoard.BuildOf(s, runner.HumanPlayer));
        }

        // The bot plays our town for this long.
        IEnumerator Play(int ticks)
        {
            runner.DebugBotPlaysHuman = true;
            runner.DebugFastForward(ticks);
            runner.DebugBotPlaysHuman = false;
            yield return SimWait.Ticks(runner, 2);
        }

        void LookAt(Vec2i at, float height) { rig.LookAt(WorldSpace.FromMilli(at), height); }

        IEnumerator Shot(string name)
        {
            const int w = 1366, h = 768;
            runner.Paused = true; // a spark's jump lasts three ticks
            for (int f = 0; f < 10; f++) yield return null;
            var settings = Object.FindAnyObjectByType<HudController>().GetComponent<UIDocument>().panelSettings;
            var ui = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            settings.targetTexture = ui; settings.clearColor = true; settings.colorClearValue = new Color(0f, 0f, 0f, 0f);
            for (int f = 0; f < 6; f++) yield return null;
            var world = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var cam = Camera.main;
            var before = cam.targetTexture;
            cam.targetTexture = world; cam.Render(); cam.targetTexture = before;
            var under = Read(world); var over = Read(ui);
            var a = under.GetPixels32(); var b = over.GetPixels32();
            for (int i = 0; i < a.Length; i++)
            {
                float k = 1f - b[i].a / 255f;
                a[i] = new Color32((byte)Mathf.Min(255f, b[i].r + a[i].r * k), (byte)Mathf.Min(255f, b[i].g + a[i].g * k), (byte)Mathf.Min(255f, b[i].b + a[i].b * k), 255);
            }
            under.SetPixels32(a); under.Apply();
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(Path.Combine(Folder, name + ".png"), under.EncodeToPNG());
            Object.Destroy(under); Object.Destroy(over);
            settings.targetTexture = null; settings.clearColor = false;
            runner.Paused = false;
            yield return null;
            world.Release(); Object.Destroy(world); ui.Release(); Object.Destroy(ui);
        }

        static Texture2D Read(RenderTexture from)
        {
            var was = RenderTexture.active;
            RenderTexture.active = from;
            var t = new Texture2D(from.width, from.height, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, from.width, from.height), 0, 0);
            t.Apply();
            RenderTexture.active = was;
            return t;
        }

        static void Click(Button b) { using (var e = NavigationSubmitEvent.GetPooled()) { e.target = b; b.SendEvent(e); } }

        [UnityTest, Timeout(600000)]
        public IEnumerator AGalleryIsOpenedFromTheBarAndSoldiersComeUp()
        {
            yield return Start("glacian", 0);
            BuildBoardHud.SetOpen(true);
            yield return Shot("glacian-board");
            BuildBoardHud.SetOpen(false);
            yield return Play(2500);
            var s = runner.Match.State; var d = runner.Match.Defs; int me = runner.HumanPlayer;
            var side = StreamGlacians.Of(s, d, me);
            for (int i = 0; i < 40 && !Enumerable.Range(0, 3).Any(l => StreamGlacians.CanOpen(s, d, me, l)); i++) { runner.DebugFastForward(100); yield return null; }
            int lane = s.HouseRules.Posts.First(p => s.Buildings.Any(b => b.Id == p.Building && b.Owner == me && Sim.Stream.Works(d, b)) && p.Lane < 3).Lane;
            yield return SimWait.Ticks(runner, 8);
            Assert.IsTrue(HudOverlapTest.Shown(root.Q(DeepRacesHud.GalleryName)));
            Click(root.Q<Button>("gallery-trail-" + lane));
            yield return SimWait.Ticks(runner, 3);
            Assert.AreNotEqual(0, side.Mouth, "pressing a trail opens the gallery there");
            var mouth = s.Buildings.First(b => b.Id == side.Mouth);
            Assert.IsTrue(FogOfWar.SeesBuilding(mouth, d.buildings[mouth.Def]));
            for (int i = 0; i < 600 && StreamGlacians.WarnLeft(s, d, me) == 0; i++) runner.DebugFastForward(1);
            Assert.Greater(StreamGlacians.WarnLeft(s, d, me), 0);
            LookAt(Geo.TileCenter(mouth.Origin), 14f);
            yield return Shot("glacian-warning");
            for (int i = 0; i < 100 && side.Under.Count > 0; i++) runner.DebugFastForward(1);
            runner.DebugFastForward(5);
            yield return Shot("glacian-up");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator TheGridIsDrawnAndSparksJump()
        {
            yield return Start("ancient_elf", 1);
            yield return Play(3000);
            var s = runner.Match.State; int me = runner.HumanPlayer;
            LookAt(Geo.TileCenter(s.Map.TownHalls[me]), 22f);
            yield return Shot("ancient-grid");
            var view = Object.FindAnyObjectByType<DeepRacesView>();
            Assert.Greater(view.LinksDrawn, 2);
            int most = StreamDeep.Rules(runner.Match.Defs).grid.sparkMost;
            foreach (var a in s.Buildings)
            {
                int linked = s.Buildings.Count(b => StreamAncients.Linked(s, runner.Match.Defs, a, b));
                view.Wired.TryGetValue(a.Id, out int drawn);
                Assert.AreEqual(Mathf.Min(linked, most), Mathf.Min(drawn, most), "a building shows a link for each spark its soldiers carry");
            }
            for (int i = 0; i < 3000 && s.HouseRules.Deep.Zaps.Count(z => z.Tick >= s.Tick - 1) == 0; i++) runner.DebugFastForward(1);
            var zap = s.HouseRules.Deep.Zaps.Last();
            LookAt(zap.From, 13f);
            yield return Shot("ancient-spark");
            Assert.Greater(view.JumpsDrawn, 0);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator ABargainWaitsBehindItsButtonAndIsStruckOnACard()
        {
            yield return Start("hag", 0);
            var s = runner.Match.State; var d = runner.Match.Defs; int me = runner.HumanPlayer;
            runner.DebugFastForward(d.houseRules.stream.deep.covens.firstTick - s.Tick + 2);
            yield return SimWait.Ticks(runner, 6);
            Assert.IsTrue(StreamHags.Waits(s, d, me));
            Assert.IsFalse(HudOverlapTest.Shown(root.Q(DeepRacesHud.WindowName)), "it never opens by itself");
            Assert.IsTrue(root.Q(DeepRacesHud.ButtonName).ClassListContains(BuildBoardHud.ReadyClass), "but it glows");
            Click(root.Q<Button>(DeepRacesHud.ButtonName));
            for (int f = 0; f < 6; f++) yield return null;
            Assert.IsTrue(HudOverlapTest.Shown(root.Q(DeepRacesHud.WindowName)));
            yield return Shot("hag-offer");
            Click(root.Q<Button>("bargain-card-0"));
            yield return SimWait.Ticks(runner, 8);
            Assert.IsNotNull(StreamHags.Running(s, d, me));
            Assert.IsFalse(HudOverlapTest.Shown(root.Q(DeepRacesHud.WindowName)));
            yield return Shot("hag-struck");
        }
    }
}
