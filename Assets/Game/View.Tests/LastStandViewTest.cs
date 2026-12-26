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
    // The powers of Death March on screen: the button that comes with it, the window, and what each people's two powers
    // look like. Pictures go to ~/.cache/age-of-villages/last-stand-shots.
    public class LastStandViewTest
    {
        static readonly string Folder = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), ".cache/age-of-villages/last-stand-shots");

        MatchRunner runner;
        RtsCamera rig;
        VisualElement root;
        LastStandView view;

        KeptPrefs kept;

        [SetUp]
        public void Keep() { kept = new KeptPrefs(MatchAudio.MutedKey); PlayerPrefs.SetInt(MatchAudio.MutedKey, 1); AudioListener.volume = 0f; } // silent: the owner may be at the Mac

        [TearDown]
        public void PutBack() { kept.Dispose(); SetLast(null); }

        static void SetLast(SkirmishSetup setup) { typeof(SkirmishSetup).GetProperty("Last").SetValue(null, setup); }

        // Five minutes played by the bots, then everyone is rich; Death March has not come yet.
        IEnumerator Start(string race)
        {
            var builds = BuildBoard.Rules(DefsLoader.Load()).builds;
            SetLast(new SkirmishSetup { Layout = MapLayout.Badlands, PlayerRace = race, PlayerFaction = (builds.FirstOrDefault(b => b.race == race) ?? builds[0]).id, RivalRace = "human", HouseRules = "stream" });
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            runner = Object.FindAnyObjectByType<MatchRunner>();
            rig = Object.FindAnyObjectByType<RtsCamera>();
            root = Object.FindAnyObjectByType<HudController>().Root;
            view = runner.GetComponent<LastStandView>();
            Assert.IsNotNull(view);
            runner.DebugBotPlaysHuman = true;
            runner.DebugFastForward(3600);
            runner.DebugBotPlaysHuman = false;
            foreach (var p in runner.Match.State.Players) p.Gold = p.Wood = p.Stone = p.Food = 90000000;
            yield return SimWait.Ticks(runner, 2);
        }

        IEnumerator March()
        {
            runner.Match.Defs.houseRules.stream.deathMarchTicks = runner.Match.State.Tick;
            yield return SimWait.Ticks(runner, 8);
        }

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

        [UnityTest, Timeout(900000)]
        public IEnumerator EachPeoplesTwoPowersCanBeBoughtAndSeen([Values("human", "orc", "elf", "glacian", "ancient_elf", "hag")] string race)
        {
            yield return Start(race);
            var s = runner.Match.State; var d = runner.Match.Defs; int me = runner.HumanPlayer;
            Assert.IsFalse(HudOverlapTest.Shown(root.Q(LastStandHud.BlockName)), "no button before Death March");
            yield return March();
            Assert.IsTrue(HudOverlapTest.Shown(root.Q(LastStandHud.BlockName)));
            Assert.IsFalse(LastStandHud.Open, "it never opens by itself");
            Click(root.Q<Button>(LastStandHud.ButtonName));
            yield return SimWait.Ticks(runner, 5);
            Assert.IsTrue(HudOverlapTest.Shown(root.Q(LastStandHud.WindowName)));
            yield return Shot(race + "-1-window");
            Click(root.Q<Button>(LastStandHud.BuyName));
            yield return SimWait.Ticks(runner, 4);
            Assert.IsTrue(StreamLastStand.Side(s, me).Buff);
            var trails = Enumerable.Range(0, 3).Select(l => s.Units.Count(u => !u.IsHero && u.Lane == l && u.Owner != me && u.Owner >= 0)).ToList();
            int lane = StreamLastStand.Of(s, d, me).spell.trail ? trails.IndexOf(trails.Max()) : 0;
            Click(root.Q<Button>(LastStandHud.CastName + lane));
            yield return SimWait.Ticks(runner, 4);
            Assert.AreEqual(1, StreamLastStand.Side(s, me).Casts);
            LastStandHud.Toggle();
            var hall = Defence.HallCentre(s, d, 1 - me);
            var st = s.HouseRules.LastStand;
            for (int i = 0; i < 600 && st.Movers.Any(x => x.Owner == me) && !st.Movers.Any(x => x.Owner == me && Geo.DistSq(x.Pos, hall) < 9000L * 9000); i++) runner.DebugFastForward(1);
            yield return SimWait.Ticks(runner, 6);
            var mover = st.Movers.Find(x => x.Owner == me);
            if (mover != null) { Assert.Greater(view.Bodies, 0); rig.LookAt(WorldSpace.FromMilli(mover.Pos), 15f); }
            else if (st.Turned.Count > 0) rig.LookAt(WorldSpace.FromMilli(s.Units.First(u => u.Id == st.Turned[0].Unit).Pos), 13f);
            else rig.LookAt(WorldSpace.FromMilli(hall), 18f);
            yield return null;
            if (race == "glacian") Assert.Greater(view.FrozenDrawn, 0);
            yield return Shot(race + "-2-spell");
            // The soldiers' power, in the thick of a fight: beside the foremost of ours with an enemy near.
            Unit At() { return s.Units.Where(u => u.Owner == me && !u.IsHero && u.Hp > 0).OrderBy(u => s.Units.Where(e => e.Owner == 1 - me && !e.IsHero && e.Hp > 0).Select(e => Geo.DistSq(e.Pos, u.Pos)).DefaultIfEmpty(long.MaxValue).Min()).FirstOrDefault(); }
            bool Showy() { return race == "hag" ? st.Ghosts.Count > 0 : race == "orc" ? st.Fires.Count > 0 : race == "ancient_elf" ? s.HouseRules.Deep.Zaps.Any(z => s.Tick - z.Tick < 2) : st.Flashes.Any(f => f.Owner == me && s.Tick - f.Tick < 2); }
            if (race == "orc") // our soldiers beside an enemy tower, whatever the bots are up to
            {
                var post = s.Buildings.First(b => b.Owner == 1 - me && b.Hp > 0);
                var near = Geo.TileCenter(new TilePos(post.Origin.X - 1, post.Origin.Y));
                foreach (var u in s.Units.Where(u => u.Owner == me && !u.IsHero).Take(6)) { u.Pos = near; u.Hp = u.MaxHp = 5000; }
            }
            for (int i = 0; i < 1500 && !Showy() && s.Winner == Winner.None; i++) runner.DebugFastForward(1);
            Assert.IsTrue(Showy(), "the soldiers' power never showed");
            Vec2i spot = race == "hag" ? s.Units.First(u => st.Ghosts.Contains(u.Id)).Pos : race == "orc" ? Geo.TileCenter(s.Buildings.First(b => b.Id == st.Fires[0].Building).Origin)
                : race == "ancient_elf" ? s.HouseRules.Deep.Zaps.Last().To : st.Flashes.Last(f => f.Owner == me).At;
            rig.LookAt(WorldSpace.FromMilli(spot), 11f);
            yield return SimWait.Ticks(runner, 1);
            yield return Shot(race + "-3-soldiers");
        }
    }
}
