using System.Collections;
using System.Collections.Generic;
using System.IO;
using AgeOfVillages.Sim;
using AgeOfVillages.View.Cine;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // The pictures of the public page (docs/screenshots), all drawn by the game itself from the same seeds. To take them
    // again for a release:
    //   AOV_PAGE_SHOTS=<folder> bash Tools/unity-test.sh page "PageShotsTest" 600
    // then open them all and copy the good ones to docs/screenshots. AOV_PAGE_ONLY=title,campaign,badlands,snow,lava makes
    // only those parts. When the rules have moved a moment and a camera no longer fits, AOV_PAGE_FAN=1 adds small pictures
    // from all round every moment (folder fan) to choose another place from.
    public class PageShotsTest
    {
        // What tells a player something and is no part of the world: no picture without the screen's parts shows it.
        static readonly string[] Marks =
        {
            "Trail marks", "Effect rings", "Hero rings", "Status marks", "Damage numbers", "Gold sack rings", "Claim rings", "Good neighbours",
            "Map event marks", "Map event ground", "Frontier ground", "Race marks", "Supply roads", "Supplied frames", "Unsupplied frames", "Freight stripe",
        };

        string folder, only, rootBefore;
        MatchRunner runner;
        MatchState s;
        RtsCamera rts;
        Camera cam;
        Atmosphere day;
        CineGrade grade;
        DepthOfField blur;
        VolumeProfile lens;
        KeptPrefs prefs;

        static string Env(string name) { return System.Environment.GetEnvironmentVariable(name) ?? ""; }

        [UnitySetUp]
        public IEnumerator WaitForStartup() { yield return null; }

        [TearDown]
        public void PutBack()
        {
            if (prefs == null) return;
            prefs.Dispose();
            SaveSlots.RootOverride = rootBefore;
            Foreman.Force = null;
            typeof(SkirmishSetup).GetProperty("Last").SetValue(null, null);
            FogOfWar.Force = null;
            Time.captureDeltaTime = 0f;
            Time.timeScale = 1f;
            GraphicsQuality.EndPlay();
            if (lens != null) Object.Destroy(lens);
        }

        bool Wanted(string part) { return only == "" || System.Array.IndexOf(only.Split(','), part) >= 0; }

        [UnityTest, Timeout(1500000)]
        public IEnumerator ThePicturesOfThePublicPage()
        {
            folder = Env("AOV_PAGE_SHOTS");
            if (folder == "") Assert.Ignore("set AOV_PAGE_SHOTS to a folder");
            Directory.CreateDirectory(Path.Combine(folder, "fan"));
            LogAssert.ignoreFailingMessages = true;
            only = Env("AOV_PAGE_ONLY");
            prefs = new KeptPrefs(); // the campaign notes what was found
            rootBefore = SaveSlots.RootOverride;
            SaveSlots.RootOverride = Path.Combine(folder, "saves");
            Foreman.Force = false;
            Time.captureDeltaTime = 1f / 30f;
            GraphicsQuality.Apply(GraphicsQuality.Level.High);
            if (Wanted("badlands"))
            {
                yield return Open(MapLayout.Badlands, 1, "", "");
                yield return Boards("choice-start");
                yield return Fight("battle-a", 7280, 34);
                yield return MatchScreen("match-a");
                yield return Fight("battle-b", 7980, 36);
                yield return MatchScreen("match-b");
                yield return Boards("choice-late");
                yield return Play(8980);
                yield return Live(3f);
                yield return Look("town", TownLookViewTest.HallCentre(runner.Match, 0), null, 0.55f);
                yield return Fight("battle-c", 9000, 40);
                yield return Fight("battle-d", 9310, 34);
                yield return Beast("monster-a", 10100);
            }
            if (Wanted("lava"))
            {
                yield return Open(MapLayout.AshfallCaldera, 2, "human", "orc");
                yield return Beast("lava-a", 4330);
                yield return Fight("lava-b", 7150, 40);
                yield return Beast("lava-c", 7790);
            }
            if (Wanted("snow"))
            {
                yield return Open(MapLayout.LongwinterHollow, 1, "human", "glacian");
                yield return Fight("snow-a", 6680, 30);
                yield return Fight("snow-b", 7940, 32);
                yield return Fight("snow-c", 8290, 38);
            }
            if (Wanted("title")) yield return Title();
            if (Wanted("campaign")) yield return Campaign();
        }

        // ---------------- The front end ----------------

        // The title's town with the game's name over it and nothing else of the menu.
        IEnumerator Title()
        {
            for (int i = 0; i < 4; i++)
            {
                MenuShot.ForcedSeed = 1000 + i * 7919;
                yield return SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
                yield return null; yield return null;
                var doc = Object.FindAnyObjectByType<MainMenu>().GetComponent<UIDocument>();
                foreach (var e in doc.rootVisualElement.Children()) e.style.display = DisplayStyle.None;
                // The board under the name is cut off: the letters alone.
                var name = new VisualElement();
                name.style.position = Position.Absolute;
                name.style.left = Length.Percent(4.5f); name.style.top = Length.Percent(20f); name.style.width = Length.Percent(37f);
                name.style.overflow = Overflow.Hidden;
                var word = new Wordmark("Age of", "Villages", "");
                word.Q("menu-tagline").style.display = DisplayStyle.None;
                word.style.marginBottom = 0f;
                name.Add(word);
                doc.rootVisualElement.Add(name);
                yield return null;
                float wide = name.resolvedStyle.width;
                word.style.height = wide * 0.42f; name.style.height = wide * 0.42f * 0.785f;
                cam = Camera.main;
                foreach (float seconds in new[] { 2.5f, 7f }) yield return Screen("banner-" + (char)('a' + i) + (seconds > 5f ? "2" : "1"), doc, 2560, 1097, seconds);
            }
        }

        IEnumerator Campaign()
        {
            yield return SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return null; yield return null;
            var menu = Object.FindAnyObjectByType<MainMenu>();
            var doc = menu.GetComponent<UIDocument>();
            cam = Camera.main;
            CampaignSaveSystem.Delete(); // in this test's own folder
            menu.ShowCampaign();
            var c = (CampaignScreen)menu.Campaign;
            c.StartNew("compact", 5);
            c.SelectRegion(c.Game.Targets(c.Game.Player)[0]);
            yield return Screen("campaign-a", doc, 1920, 1080, 2f);
            for (int n = 0; n < 6 && !c.Game.Over; n++) { c.EndTurn(); FrontendShotsTest.CampaignFree(c); }
            c.SelectRegion(c.Game.Capital(c.Game.Player));
            yield return Screen("campaign-b", doc, 1920, 1080, 2f);
            for (int n = 0; n < 8 && !c.Game.Over; n++) { c.EndTurn(); FrontendShotsTest.CampaignFree(c); }
            if (c.Game.Targets(c.Game.Player).Count > 0) c.SelectRegion(c.Game.Targets(c.Game.Player)[0]);
            yield return Screen("campaign-c", doc, 1920, 1080, 2f);
        }

        // ---------------- The match ----------------

        // A match that bots play on both sides from its first tick, everything in sight.
        IEnumerator Open(MapLayout layout, int seed, string mine, string theirs)
        {
            typeof(SkirmishSetup).GetProperty("Last").SetValue(null, new SkirmishSetup { Layout = layout, Seed = seed, PlayerRace = mine, RivalRace = theirs });
            FogOfWar.Force = false;
            MatchRunner.StartSeed = seed;
            Time.timeScale = 1f;
            SceneManager.sceneLoaded += BotsOnBothSides;
            yield return MatchScene.Load(layout);
            SceneManager.sceneLoaded -= BotsOnBothSides;
            yield return SimWait.SceneStarted();
            runner = Object.FindAnyObjectByType<MatchRunner>();
            s = runner.Match.State;
            rts = Object.FindAnyObjectByType<RtsCamera>();
            cam = Camera.main;
            day = Object.FindAnyObjectByType<Atmosphere>();
            if (CineDirector.Current != null) CineDirector.Current.Skip();
            grade = new CineGrade(day.transform, CineData.File.look);
            // A lens: what is far behind the picture's middle goes soft.
            lens = ScriptableObject.CreateInstance<VolumeProfile>();
            blur = lens.Add<DepthOfField>(false);
            blur.mode.Override(DepthOfFieldMode.Bokeh);
            blur.focalLength.Override(60f);
            blur.aperture.Override(5.6f);
            blur.focusDistance.Override(10f);
            blur.active = false;
            var volume = new GameObject("Lens").AddComponent<Volume>();
            volume.isGlobal = true; volume.priority = 30f; volume.sharedProfile = lens;
            GraphicsQuality.ReachShadows(110f);
        }

        static void BotsOnBothSides(Scene scene, LoadSceneMode mode) { Object.FindAnyObjectByType<MatchRunner>().DebugBotPlaysHuman = true; }

        IEnumerator Play(int tick)
        {
            while (s.Tick < tick && s.Winner == Winner.None) { runner.DebugFastForward(Mathf.Min(100, tick - s.Tick)); yield return null; }
        }

        static IEnumerator Live(float seconds) { for (int i = 0; i < seconds * 30f; i++) yield return null; }

        // Plays to shortly before the moment, then at normal speed, so that smoke and dust are there and the fallen are gone,
        // until the fight is as big as asked; what is asked falls slowly, so a match that went another way gives one too.
        IEnumerator Fight(string name, int from, int size)
        {
            yield return Play(from);
            yield return Live(3f);
            Vector3 at;
            var heroes = new List<Unit>();
            for (float ask = size; Biggest(heroes, out at) < ask && s.Winner == Winner.None; ask -= 0.05f) yield return null;
            Debug.Log("[page] " + name + " at tick " + s.Tick + ", size " + Biggest(heroes, out at) + ", " + heroes.Count + " heroes at " + at);
            yield return Look(name, at, heroes, 0.8f);
        }

        // A great monster with the most heroes round it.
        IEnumerator Beast(string name, int from)
        {
            yield return Play(from);
            yield return Live(3f);
            Unit beast = null;
            var heroes = new List<Unit>();
            for (float ask = 5f; s.Winner == Winner.None; ask -= 0.01f)
            {
                beast = s.Units.Find(u => u.Owner == Camps.Neutral && u.Hp > 0 && Camps.IsBossUnit(s, runner.Match.Defs, u));
                heroes.Clear();
                if (beast != null) heroes.AddRange(s.Units.FindAll(u => u.IsHero && u.Hp > 0 && Tiles(u.Pos, beast.Pos) < 7f));
                if (heroes.Count >= ask && beast != null) break;
                yield return null;
            }
            if (beast == null) yield break;
            Debug.Log("[page] " + name + " at tick " + s.Tick + ", " + heroes.Count + " heroes round " + UnitStats.Of(s, runner.Match.Defs, beast).id + " at " + WorldSpace.FromMilli(beast.Pos));
            yield return Look(name, WorldSpace.FromMilli(beast.Pos), heroes, 0.6f);
        }

        static float Tiles(Vec2i a, Vec2i b) { return (WorldSpace.FromMilli(a) - WorldSpace.FromMilli(b)).magnitude; }

        // The tower with the best fight round it: two for each soldier of the smaller side (nine at most), two for each hero,
        // eight more for each pair of enemy heroes, six for a tower that still stands. Gives the middle of the fight and its heroes.
        int Biggest(List<Unit> heroes, out Vector3 at)
        {
            int best = 0;
            at = Vector3.zero;
            foreach (var t in s.Map.LaneTowers)
            {
                var foot = new Vec2i((t.Origin.X + 1) * Geo.Tile, (t.Origin.Y + 1) * Geo.Tile);
                var near = s.Units.FindAll(u => u.Hp > 0 && u.Owner < 2 && Tiles(u.Pos, foot) < 9f);
                int Count(int owner, bool hero) { return near.FindAll(u => u.Owner == owner && u.IsHero == hero).Count; }
                int size = Mathf.Min(Count(0, false), Count(1, false), 9) * 2 + Mathf.Min(Count(0, true), Count(1, true)) * 8 + (Count(0, true) + Count(1, true)) * 2
                    + (s.Buildings.Exists(b => b.Hp > 0 && b.Origin.X == t.Origin.X && b.Origin.Y == t.Origin.Y) ? 6 : 0);
                if (size <= best) continue;
                best = size;
                heroes.Clear(); heroes.AddRange(near.FindAll(u => u.IsHero));
                at = Vector3.zero;
                foreach (var u in near) at += WorldSpace.FromMilli(u.Pos) / near.Count;
            }
            return best;
        }

        // ---------------- The camera ----------------

        // The world stands still in this light (0 the day's own, 1 sundown) while the camera goes round it.
        IEnumerator Look(string name, Vector3 at, List<Unit> heroes, float dusk)
        {
            day.enabled = false;
            day.Apply(0f, dusk);
            grade.Set(0.5f);
            blur.active = true;
            foreach (var n in Marks)
            {
                var go = GameObject.Find(n);
                if (go != null) foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = MarkNeeds.Layer;
            }
            int mask = cam.cullingMask;
            cam.cullingMask &= ~(1 << MarkNeeds.Layer);
            rts.enabled = false;
            float fov = cam.fieldOfView;
            Time.timeScale = 0f;
            if (Env("AOV_PAGE_FAN") != "") yield return Fan(name, at, heroes);
            Time.timeScale = 1f;
            cam.fieldOfView = fov;
            rts.enabled = true;
            cam.cullingMask = mask;
            blur.active = false;
            grade.Set(0f);
            day.TurnSun(float.NaN);
            day.enabled = true;
        }

        // ---------------- The screen as a player has it ----------------

        // The town on one side, the fight nearest to it on the other.
        IEnumerator MatchScreen(string name)
        {
            Biggest(new List<Unit>(), out var at);
            rts.LookAt(Vector3.Lerp(TownLookViewTest.HallCentre(runner.Match, 0), at, 0.55f), RtsCamera.HomeHeight);
            yield return Screen(name, Hud(), 1920, 1080, 0.5f);
        }

        // The Play Style board and the Hero Shop.
        IEnumerator Boards(string name)
        {
            rts.LookAt(TownLookViewTest.HallCentre(runner.Match, 0), RtsCamera.HomeHeight);
            BuildBoardHud.SetOpen(true);
            yield return Screen(name + "-board", Hud(), 1920, 1080, 0.5f);
            BuildBoardHud.SetOpen(false);
            var shop = ShopSystem.BuildingOf(s, runner.HumanPlayer);
            var hand = Object.FindAnyObjectByType<PlacementController>();
            if (shop != null) hand.Select(shop.Id);
            yield return Screen(name + "-shop", Hud(), 1920, 1080, 0.5f);
            hand.Select(0);
        }

        static UIDocument Hud() { return Object.FindAnyObjectByType<HudController>().GetComponent<UIDocument>(); }

        // Small pictures from all round, and over both shoulders of every hero near.
        IEnumerator Fan(string name, Vector3 at, List<Unit> heroes)
        {
            bool town = heroes == null;
            for (int yaw = 0; yaw < 360; yaw += 45)
                foreach (float pitch in new[] { 11f, 20f })
                {
                    From(at, yaw, pitch, (pitch < 15f ? 13f : 19f) * (town ? 1.5f : 1f), 34f);
                    yield return Small(name + "-round" + yaw + "-" + pitch);
                }
            for (int i = 0; !town && i < heroes.Count; i++)
                foreach (float side in new[] { -1f, 1f })
                    foreach (float back in new[] { 4.5f, 8f })
                    {
                        Behind(WorldSpace.FromMilli(heroes[i].Pos), at, side * back * 0.24f, back, back * 0.36f, 32f);
                        yield return Small(name + "-hero" + i + (side < 0f ? "left" : "right") + back);
                    }
        }

        IEnumerator Small(string name)
        {
            yield return null; yield return null; // what always faces the camera turns to it
            Save(Path.Combine("fan", name), 960, 540, null);
        }

        // At this spot from this side (degrees round, 0 looks north), this steeply and from this far.
        void From(Vector3 at, float yaw, float pitch, float distance, float fov)
        {
            at.y = WorldGround.Height(at.x, at.z) + 1f;
            Place(at - Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward * distance, at, fov, distance);
        }

        // Behind a hero and beside them, looking past them at the fight.
        void Behind(Vector3 hero, Vector3 at, float side, float back, float up, float fov)
        {
            var ahead = at - hero;
            ahead.y = 0f;
            ahead = ahead.sqrMagnitude < 0.5f ? Vector3.forward : ahead.normalized;
            hero.y = WorldGround.Height(hero.x, hero.z);
            var eye = hero - ahead * back + new Vector3(ahead.z, 0f, -ahead.x) * side + Vector3.up * up;
            Place(eye, hero + ahead * 5f + Vector3.up * 0.7f, fov, back);
        }

        void Place(Vector3 eye, Vector3 at, float fov, float focus)
        {
            eye.y = Mathf.Max(eye.y, WorldGround.Height(eye.x, eye.z) + 0.8f);
            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(at - eye));
            cam.fieldOfView = fov;
            blur.focusDistance.Override(focus);
            day.TurnSun(cam.transform.eulerAngles.y + 55f); // low, from behind the camera's left shoulder
        }

        // ---------------- Writing ----------------

        // The whole screen as a player has it, after some seconds of it.
        IEnumerator Screen(string name, UIDocument doc, int w, int h, float seconds)
        {
            var settings = doc.panelSettings;
            var world = new RenderTexture(w, h, 24);
            var ui = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            settings.targetTexture = ui;
            settings.clearColor = true;
            settings.colorClearValue = new Color(0f, 0f, 0f, 0f);
            cam.targetTexture = world; // plates and the title's scene go by the picture's own shape
            float settle = Time.realtimeSinceStartup + 0.8f; // fades run in real time
            for (int i = 0; i < seconds * 30f || Time.realtimeSinceStartup < settle; i++) yield return null;
            Save(name, w, h, ui);
            cam.targetTexture = null;
            settings.targetTexture = null;
            settings.clearColor = false;
            yield return null;
            Object.Destroy(ui); Object.Destroy(world);
        }

        // The camera's picture drawn at twice the size and scaled down, the screen's parts over it if there are any, as a JPEG
        // under 800 KB.
        void Save(string name, int w, int h, RenderTexture ui)
        {
            var big = new RenderTexture(w * 2, h * 2, 24);
            var small = new RenderTexture(w, h, 0);
            TownLookViewTest.Render(cam, big);
            Graphics.Blit(big, small);
            var tex = Read(small);
            if (ui != null)
            {
                var over = Read(ui);
                var a = tex.GetPixels32(); var b = over.GetPixels32();
                for (int i = 0; i < a.Length; i++)
                {
                    int k = 255 - b[i].a;
                    a[i] = new Color32((byte)Mathf.Min(255, b[i].r + a[i].r * k / 255), (byte)Mathf.Min(255, b[i].g + a[i].g * k / 255), (byte)Mathf.Min(255, b[i].b + a[i].b * k / 255), 255);
                }
                tex.SetPixels32(a);
                Object.Destroy(over);
            }
            byte[] jpg = null;
            for (int quality = 90; quality > 60 && (jpg == null || jpg.Length > 800000); quality -= 4) jpg = tex.EncodeToJPG(quality);
            File.WriteAllBytes(Path.Combine(folder, name + ".jpg"), jpg);
            Object.Destroy(tex); Object.Destroy(big); Object.Destroy(small);
        }

        static Texture2D Read(RenderTexture rt)
        {
            var before = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            RenderTexture.active = before;
            return tex;
        }
    }
}
