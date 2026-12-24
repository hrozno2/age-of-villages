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
    // then open them all and copy the good ones to docs/screenshots. AOV_PAGE_ONLY=title,campaign,town,monster,snow,lava
    // makes only those parts. When the rules have moved a moment and a camera no longer fits, AOV_PAGE_FAN=1 adds small
    // pictures from all round every moment and in other lights (folder fan) to choose another place from.
    public class PageShotsTest
    {
        // What tells a player something and is no part of the world: no picture without the screen's parts shows it.
        static readonly string[] Marks =
        {
            "Trail marks", "Effect rings", "Hero rings", "Status marks", "Damage numbers", "Gold sack rings", "Claim rings", "Good neighbours",
            "Map event marks", "Map event ground", "Frontier ground", "Race marks", "Supply roads", "Supplied frames", "Unsupplied frames", "Freight stripe",
            "Site pointed at", "Gathering by hand",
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
        float dusk, warm, side;

        // A camera place, worked out from the middle of the scene and the heroes in it.
        delegate void Place(Vector3 at, List<Unit> heroes);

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
            if (Wanted("title")) yield return Title();
            if (Wanted("campaign")) yield return Campaign();
            if (Wanted("town"))
            {
                yield return Open(MapLayout.Badlands, 1, "", "");
                Light(0.6f, 0f, -50f);
                yield return Play(6900);
                yield return Gates("early");
                yield return Fight("battle-b", 7980, 36, Past(2, 0.5f, 11f, 4f), Past(2, 0f, 10f, 3f), Past(2, 1.5f, 13f, 4.5f));
                yield return MatchScreen("match");
                yield return Boards("choice");
                yield return Play(8900);
                yield return Live(2f);
                yield return Look("town", TownLookViewTest.HallCentre(runner.Match, 0), null, Round(45f, 11f, 19f), Round(340f, 13f, 21f), Round(60f, 9f, 17f), Round(20f, 13f, 21f));
                yield return Gates("late");
                yield return Fight("battle-c", 8960, 40, Past(2, -1.9f, 8f, 2.9f), Past(2, -1.6f, 6.5f, 2.3f, 36f), Past(0, -1.1f, 4.5f, 1.6f, 36f));
                yield return Fight("battle-d", 9290, 34, Round(45f, 11f, 11f, 2f), Round(45f, 13f, 10f, 3f), Round(52f, 11f, 11f, 2.5f), Round(35f, 11f, 11f, 1f), Round(45f, 9f, 9f, 1.5f));
            }
            if (Wanted("monster"))
            {
                yield return Open(MapLayout.Badlands, 2, "", "");
                Light(0.6f, 0f, -50f);
                yield return Fight("battle-e", 7480, 38, Past(2, 1.1f, 4.5f, 1.6f), Past(2, 1.3f, 5.2f, 1.7f, 36f), Past(0, -1.1f, 4.5f, 1.6f, 36f), Past(2, 1.9f, 6.5f, 2.2f));
                yield return Beast("monster-b", 10710, 5f, Past(2, 1.9f, 9.5f, 3f, 38f), Past(0, 1.9f, 9.5f, 2.6f, 40f), Past(0, 1.9f, 8f, 2f, 42f), Past(3, -1.9f, 9.5f, 2.6f, 38f));
            }
            if (Wanted("lava"))
            {
                yield return Open(MapLayout.AshfallCaldera, 2, "human", "orc");
                Light(0.4f, 0f, -50f);
                Place[] river = { Round(225f, 13f, 29f, 0f, 27f), Round(225f, 10f, 24f, 0f, 30f), Round(215f, 13f, 30f, 0f, 25f), Round(45f, 13f, 29f, 0f, 27f), Round(205f, 12f, 25f, 0f, 28f), Round(180f, 11f, 15f), Past(1, 1.1f, 5.5f, 1.8f) };
                yield return Beast("lava-a", 4330, 5f, river);
                yield return Beast("lava-c", 7790, 5f, river);
            }
            if (Wanted("snow"))
            {
                yield return Open(MapLayout.LongwinterHollow, 1, "human", "glacian");
                yield return Play(6670);
                Bring("snowfall");
                Light(-1f, 0f, 55f);
                yield return Fight("snow-a", 6680, 30, Past(0, -1.9f, 8f, 2.9f), Past(0, 1.9f, 8f, 2.9f), Past(0, -1f, 4.5f, 1.6f));
                Light(0f, 0f, -50f);
                yield return Fight("snow-c", 8290, 38, Past(3, -1.1f, 4.5f, 1.6f), Past(3, 1.1f, 5f, 1.8f, 36f), Past(1, -1.9f, 8f, 2.9f), Past(4, 1.1f, 5.5f, 1.8f, 36f));
            }
        }

        // ---------------- The front end ----------------

        // The title's town with the game's name over it and nothing else of the menu.
        IEnumerator Title()
        {
            var tapes = Object.FindAnyObjectByType<AudiologPlayer>(); // else its box joins every screen
            if (tapes != null) tapes.enabled = false;
            for (int i = 0; i < 3; i++)
                foreach (float seconds in new[] { 1.4f, 2f })
                {
                    MenuShot.ForcedSeed = 1000 + i * 7919;
                    yield return SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
                    yield return null; yield return null;
                    var doc = Object.FindAnyObjectByType<MainMenu>().GetComponent<UIDocument>();
                    doc.rootVisualElement.Clear();
                    // The board under the name is cut off: the letters alone.
                    var name = new VisualElement();
                    name.style.position = Position.Absolute;
                    name.style.left = 80f; name.style.top = 80f; name.style.width = 900f; name.style.height = 285f;
                    name.style.overflow = Overflow.Hidden;
                    var word = new Wordmark("Age of", "Villages", "");
                    word.Q("menu-tagline").style.display = DisplayStyle.None;
                    word.style.height = 370f; word.style.flexShrink = 0f;
                    name.Add(word);
                    doc.rootVisualElement.Add(name);
                    cam = Camera.main;
                    yield return Screen("banner-" + i + "-" + seconds, doc, 2560, 1097, seconds, 0f);
                }
            if (tapes != null) tapes.enabled = true;
        }

        IEnumerator Campaign()
        {
            yield return SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return null; yield return null;
            var menu = Object.FindAnyObjectByType<MainMenu>();
            var doc = menu.GetComponent<UIDocument>();
            cam = Camera.main;
            foreach (int seed in new[] { 5, 8 })
            {
                CampaignSaveSystem.Delete(); // in this test's own folder
                menu.ShowCampaign();
                var c = (CampaignScreen)menu.Campaign;
                c.StartNew("compact", seed);
                for (int turn = 1; turn <= 9 && !c.Game.Over; turn++)
                {
                    var near = c.Game.Targets(c.Game.Player);
                    if (near.Count > 0) c.SelectRegion(near[0]);
                    if (turn == 1 || turn >= 6) yield return Screen("campaign-" + seed + "-" + turn, doc, 1920, 1080, 1f);
                    if (turn == 8) { c.Map.ZoomBy(0.01f); yield return Screen("campaign-" + seed + "-whole", doc, 1920, 1080, 1.5f); }
                    if (near.Count > 0 && c.AttackBlock(near[0]) == null) { c.Attack(near[0]); FrontendShotsTest.CampaignFree(c); }
                    c.EndTurn();
                    FrontendShotsTest.CampaignFree(c);
                }
            }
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
            blur.focalLength.Override(50f);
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

        // One of the game's weathers, from now on.
        void Bring(string weather)
        {
            var w = JsonUtility.FromJson<WeatherDef>(JsonUtility.ToJson(runner.Match.Defs.weather.weather.Find(x => x.id == weather)));
            w.startTick = s.Tick + 2; w.onTicks = w.offTicks = 6000;
            s.Weather = w;
        }

        // Plays to shortly before the moment, then at normal speed, so that smoke and dust are there and the fallen are gone,
        // until the fight is as big as asked; what is asked falls slowly, so a match that went another way gives one too.
        IEnumerator Fight(string name, int from, int size, params Place[] places)
        {
            yield return Play(from);
            Vector3 at;
            var heroes = new List<Unit>();
            Biggest(heroes, out at);
            rts.LookAt(at, RtsCamera.HomeHeight); // the weather falls where the player looks
            yield return Live(3f);
            for (float ask = size; Biggest(heroes, out at) < ask && s.Winner == Winner.None; ask -= 0.05f) yield return null;
            Debug.Log("[page] " + name + " at tick " + s.Tick + ", size " + Biggest(heroes, out at) + ", " + heroes.Count + " heroes at " + at);
            yield return Look(name, at, heroes, places);
        }

        // A great monster with the most heroes round it.
        IEnumerator Beast(string name, int from, float most, params Place[] places)
        {
            yield return Play(from);
            yield return Live(3f);
            Unit beast = null;
            var heroes = new List<Unit>();
            for (float ask = most; s.Winner == Winner.None; ask -= 0.01f)
            {
                beast = s.Units.Find(u => u.Owner == Camps.Neutral && u.Hp > 0 && Camps.IsBossUnit(s, runner.Match.Defs, u));
                heroes.Clear();
                if (beast != null) heroes.AddRange(s.Units.FindAll(u => u.IsHero && u.Hp > 0 && Tiles(u.Pos, beast.Pos) < 7f));
                if (heroes.Count >= ask && beast != null) break;
                yield return null;
            }
            if (beast == null) yield break;
            Debug.Log("[page] " + name + " at tick " + s.Tick + ", " + heroes.Count + " heroes round " + UnitStats.Of(s, runner.Match.Defs, beast).id + " at " + WorldSpace.FromMilli(beast.Pos));
            yield return Look(name, WorldSpace.FromMilli(beast.Pos), heroes, places);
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

        // Every gate of the own town, from outside, with the town behind it.
        IEnumerator Gates(string name)
        {
            var hall = TownLookViewTest.HallCentre(runner.Match, 0);
            int n = 0;
            foreach (var b in s.Buildings.FindAll(b => b.Hp > 0 && b.Owner == 0 && runner.Match.Defs.buildings[b.Def].id == "gate"))
            {
                var at = new Vector3(b.Origin.X + 0.5f, 0f, b.Origin.Y + 0.5f);
                float yaw = Quaternion.LookRotation(hall - at).eulerAngles.y;
                Debug.Log("[page] gate " + n + " at " + at + ", town towards " + yaw);
                yield return Look("gate-" + name + "-" + n++, at, null, Round(yaw, 14f, 13f), Round(yaw + 30f, 14f, 13f), Round(yaw - 30f, 14f, 13f));
            }
        }

        // ---------------- The screen as a player has it ----------------

        // The town on one side, the fight nearest to it on the other.
        IEnumerator MatchScreen(string name)
        {
            Biggest(new List<Unit>(), out var at);
            rts.LookAt(Vector3.Lerp(TownLookViewTest.HallCentre(runner.Match, 0), at, 0.55f), RtsCamera.HomeHeight);
            yield return Screen(name, Hud(), 1920, 1080, 0.5f, 0.8f);
        }

        // The Play Style board and the Hero Shop.
        IEnumerator Boards(string name)
        {
            rts.LookAt(TownLookViewTest.HallCentre(runner.Match, 0), RtsCamera.HomeHeight);
            BuildBoardHud.SetOpen(true);
            yield return Screen(name + "-board", Hud(), 1920, 1080, 0.5f, 0.8f);
            BuildBoardHud.SetOpen(false);
            var shop = ShopSystem.BuildingOf(s, runner.HumanPlayer);
            var hand = Object.FindAnyObjectByType<PlacementController>();
            if (shop != null) hand.Select(shop.Id);
            yield return Screen(name + "-shop", Hud(), 1920, 1080, 0.5f, 0.8f);
            hand.Select(0);
        }

        static UIDocument Hud() { return Object.FindAnyObjectByType<HudController>().GetComponent<UIDocument>(); }

        // ---------------- The camera ----------------

        // The light of the next pictures: -1 noon, 0 the day's own, 1 sundown, how much of the film scenes' warm grade, and where
        // the sun stands: 0 behind the camera, 90 on its left, 180 in front of it.
        void Light(float sundown, float film, float sun) { dusk = sundown; warm = film; side = sun; }

        // The world stands still while the camera goes round it.
        IEnumerator Look(string name, Vector3 at, List<Unit> heroes, params Place[] places)
        {
            day.enabled = false; // the hour stands still
            blur.active = true;
            int mask = cam.cullingMask;
            cam.cullingMask &= ~(1 << MarkNeeds.Layer);
            rts.enabled = false;
            float fov = cam.fieldOfView;
            Time.timeScale = 0f;
            for (int i = 0; i < places.Length; i++) yield return Take(name + (i == 0 ? "" : "-" + (i + 1)), places[i], at, heroes, 1920);
            if (Env("AOV_PAGE_FAN") != "") yield return Fan(name, at, heroes, places);
            Time.timeScale = 1f;
            cam.fieldOfView = fov;
            rts.enabled = true;
            cam.cullingMask = mask;
            blur.active = false;
            grade.Set(0f);
            day.TurnSun(float.NaN);
            day.enabled = true;
        }

        IEnumerator Take(string name, Place place, Vector3 at, List<Unit> heroes, int wide)
        {
            place(at, heroes);
            grade.Set(warm);
            day.Apply(Mathf.Max(0f, -dusk), Mathf.Max(0f, dusk));
            day.TurnSun(cam.transform.eulerAngles.y + side);
            yield return null; // what always faces the camera turns to it
            foreach (var n in Marks)
            {
                var go = GameObject.Find(n);
                if (go != null) foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = MarkNeeds.Layer;
            }
            yield return null;
            Save(name, wide, wide * 9 / 16, null);
        }

        // Small pictures: the chosen places in other lights, from all round, and past both shoulders of every hero near. Each
        // file is named by its numbers.
        IEnumerator Fan(string name, Vector3 at, List<Unit> heroes, Place[] places)
        {
            name = Path.Combine("fan", name);
            float d = dusk, w = warm, a = side;
            for (int i = 0; i < places.Length; i++)
                foreach (var l in new[] { new Vector3(0f, 0f, 55f), new Vector3(0.4f, 0.3f, 110f), new Vector3(0.7f, 0f, -50f), new Vector3(0.25f, 0f, 150f) })
                {
                    Light(l.x, l.y, l.z);
                    yield return Take(name + "-light " + (i + 1) + " " + l.x + " " + l.y + " " + l.z, places[i], at, heroes, 960);
                }
            Light(d, w, a);
            float far = heroes == null ? 1.4f : 1f;
            for (int yaw = 0; yaw < 360; yaw += heroes == null ? 20 : 45)
                foreach (var p in new[] { new Vector2(8f, 10f), new Vector2(13f, 15f), new Vector2(20f, 22f) })
                    yield return Take(name + "-round " + yaw + " " + p.x + " " + p.y * far, Round(yaw, p.x, p.y * far), at, heroes, 960);
            for (int i = 0; heroes != null && i < heroes.Count; i++)
                foreach (float back in new[] { 4.5f, 8f })
                    foreach (float right in new[] { -0.24f * back, 0.24f * back })
                        yield return Take(name + "-past " + i + " " + right + " " + back + " " + 0.36f * back, Past(i, right, back, 0.36f * back), at, heroes, 960);
        }

        // From this side (degrees round, 0 looks north), this steeply and from this far, the middle moved this much to the right.
        Place Round(float yaw, float pitch, float distance, float right = 0f, float fov = 34f)
        {
            return (at, heroes) =>
            {
                var turn = Quaternion.Euler(pitch, yaw, 0f);
                at.y = WorldGround.Height(at.x, at.z) + 1f;
                at -= turn * Vector3.right * right;
                Stand(at - turn * Vector3.forward * distance, at, fov, distance);
            };
        }

        // Past a hero at the fight: so far to the right of them, so far behind them, so high above the ground.
        Place Past(int hero, float right, float back, float up, float fov = 32f)
        {
            return (at, heroes) =>
            {
                var who = WorldSpace.FromMilli(heroes[Mathf.Min(hero, heroes.Count - 1)].Pos);
                var ahead = at - who;
                ahead.y = 0f;
                ahead = ahead.sqrMagnitude < 0.5f ? Vector3.forward : ahead.normalized;
                who.y = WorldGround.Height(who.x, who.z);
                Stand(who - ahead * back + new Vector3(ahead.z, 0f, -ahead.x) * right + Vector3.up * up, who + ahead * 5f + Vector3.up * 0.7f, fov, back);
            };
        }

        void Stand(Vector3 eye, Vector3 at, float fov, float focus)
        {
            eye.y = Mathf.Max(eye.y, WorldGround.Height(eye.x, eye.z) + 0.8f);
            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(at - eye));
            cam.fieldOfView = fov;
            blur.focusDistance.Override(focus);
        }

        // ---------------- Writing ----------------

        // The whole screen as a player has it, after some seconds of the game and at least so many real ones (fades).
        IEnumerator Screen(string name, UIDocument doc, int w, int h, float seconds, float real = 0.8f)
        {
            var settings = doc.panelSettings;
            var world = new RenderTexture(w, h, 24);
            var ui = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            settings.targetTexture = ui;
            settings.clearColor = true;
            settings.colorClearValue = new Color(0f, 0f, 0f, 0f);
            cam.targetTexture = world; // plates and the title's scene go by the picture's own shape
            float settled = Time.realtimeSinceStartup + real;
            for (int i = 0; i < seconds * 30f || Time.realtimeSinceStartup < settled; i++) yield return null;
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
