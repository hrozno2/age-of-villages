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
    // then open them all and copy the good ones to docs/screenshots. AOV_PAGE_ONLY=title,campaign,choice,town,lava,snow
    // makes only those parts. When the rules have moved a moment and a camera no longer fits, AOV_PAGE_FAN=1 adds small
    // pictures from all round every moment and in other lights (folder fan) to choose another place from.
    public class PageShotsTest
    {
        // What tells a player something and is no part of the world: no picture without the screen's parts shows it.
        static readonly string[] Marks =
        {
            "Trail marks", "Effect rings", "Hero rings", "Status marks", "Damage numbers", "Gold sack rings", "Claim rings", "Good neighbours",
            "Map event marks", "Map event ground", "Frontier ground", "Race marks", "Supply roads", "Supplied frames", "Unsupplied frames", "Freight stripe",
            "Site pointed at", "Gathering by hand", "Relic",
        };

        string folder, only, rootBefore;
        MatchRunner runner;
        MatchState s;
        RtsCamera rts;
        Camera cam;
        Atmosphere day;
        CineGrade grade;
        DepthOfField blur;
        VolumeProfile lens, plainGlass;
        Volume plainVolume;
        KeptPrefs prefs;
        float dusk, warm, side, plain;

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
            if (plainGlass != null) Object.Destroy(plainGlass);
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
            if (Wanted("choice"))
            {
                // Nobody has picked yet, so every play style can still be read.
                yield return Open(MapLayout.Badlands, 1, "", "", false);
                yield return Boards("choice");
            }
            if (Wanted("town"))
            {
                yield return Open(MapLayout.Badlands, 1, "", "");
                Light(0.4f, 0f, -50f, 0.45f);
                yield return Fight("battle", 9265, 52, Round(45f, 11f, 12f, 1.5f), Round(45f, 13f, 15f), Round(30f, 11f, 12f), Round(60f, 11f, 12f), Past(1, 1.1f, 5f, 1.7f, 36f), Past(0, 1.1f, 5f, 1.7f, 36f));
                Light(0.3f, 0f, -50f, 0.6f);
                yield return Leaving("town", 9760, 21f, 0f, Out(35f, 10f, 12.5f), Out(28f, 11f, 14f), Out(42f, 10f, 13f), Out(-35f, 10f, 13f), Out(-28f, 11f, 14f), Out(0f, 13f, 13.5f));
            }
            if (Wanted("lava"))
            {
                Light(0.25f, 0f, 55f, 0.6f);
                yield return Open(MapLayout.AshfallCaldera, 2, "human", "orc");
                yield return Shore("lava", 3635, 64, Bank(0), Bank(1), Bank(2), Bank(3));
                yield return Shore("lava-b", 5855, 48, Bank(0), Bank(1), Bank(2), Bank(3));
                yield return Open(MapLayout.AshfallCaldera, 3, "human", "orc");
                yield return Shore("lava-c", 4895, 44, Bank(0), Bank(1), Bank(2), Bank(3));
                yield return Shore("lava-d", 5555, 42, Bank(0), Bank(1), Bank(2), Bank(3));
            }
            if (Wanted("snow"))
            {
                Light(0f, 0f, 55f, 1f);
                yield return Open(MapLayout.LongwinterHollow, 3, "human", "glacian");
                yield return Leaving("snow", 8085, 18f, 0.6f, Out(0f, 13f, 13.5f), Out(-10f, 13f, 14f), Out(-18f, 13f, 14f), Out(12f, 13f, 13.5f), Out(35f, 11f, 13f));
                yield return Open(MapLayout.LongwinterHollow, 5, "human", "glacian");
                yield return Leaving("snow-b", 8005, 24f, 0.6f, Out(0f, 13f, 13.5f), Out(-10f, 13f, 14f), Out(-18f, 13f, 14f), Out(12f, 13f, 13.5f), Out(35f, 11f, 13f));
                yield return Open(MapLayout.LongwinterHollow, 6, "human", "glacian");
                yield return Fight("snow-battle", 7985, 38, Past(0, 1.9f, 8f, 2.9f), Past(1, 1.5f, 6.5f, 2.3f, 36f), Past(2, 1.5f, 6.5f, 2.3f, 36f), Round(0f, 11f, 13f));
                yield return MatchScreen("match", 0.55f);
                yield return MatchScreen("match-2", 0.8f);
                yield return Boards("shop");
            }
        }

        // ---------------- The front end ----------------

        // The title's town with the game's name over it and nothing else of the menu.
        IEnumerator Title()
        {
            MenuShot.ForcedSeed = 1000;
            yield return SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return null; yield return null;
            var doc = Object.FindAnyObjectByType<MainMenu>().GetComponent<UIDocument>();
            var tapes = Object.FindAnyObjectByType<AudiologPlayer>(); // else its box joins every screen
            if (tapes != null) tapes.enabled = false;
            doc.rootVisualElement.Clear();
            // The board under the name is cut off: the letters alone.
            var name = new VisualElement();
            name.style.position = Position.Absolute;
            name.style.left = 80f; name.style.top = 50f; name.style.width = 756f; name.style.height = 240f;
            name.style.overflow = Overflow.Hidden;
            var word = new Wordmark("Age of", "Villages", "");
            word.Q("menu-tagline").style.display = DisplayStyle.None;
            word.style.height = 311f; word.style.flexShrink = 0f;
            name.Add(word);
            doc.rootVisualElement.Add(name);
            cam = Camera.main;
            // Turned a little to the right, so that the water tower at the edge is whole.
            yield return Screen("banner", doc, 2560, 1097, 2f, 0f, 3f);
            yield return Screen("banner-2", doc, 2560, 1097, 0.1f, 0f, 5.5f);
            yield return Screen("banner-3", doc, 2560, 1097, 0.1f, 0f, 0f);
            if (tapes != null) tapes.enabled = true;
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
            for (int turn = 1; turn <= 8 && !c.Game.Over; turn++)
            {
                var near = c.Game.Targets(c.Game.Player);
                if (near.Count > 0) c.SelectRegion(near[0]);
                if (turn == 8) { yield return Screen("campaign", doc, 1920, 1080, 1f); yield break; }
                yield return Live(1f); // the map glides to the land picked
                if (near.Count > 0 && c.AttackBlock(near[0]) == null) { c.Attack(near[0]); FrontendShotsTest.CampaignFree(c); }
                c.EndTurn();
                FrontendShotsTest.CampaignFree(c);
            }
        }

        // ---------------- The match ----------------

        // A match with everything in sight, played by bots on both sides from its first tick.
        IEnumerator Open(MapLayout layout, int seed, string mine, string theirs, bool bots = true)
        {
            typeof(SkirmishSetup).GetProperty("Last").SetValue(null, new SkirmishSetup { Layout = layout, Seed = seed, PlayerRace = mine, RivalRace = theirs });
            FogOfWar.Force = false;
            MatchRunner.StartSeed = seed;
            Time.timeScale = 1f;
            if (bots) SceneManager.sceneLoaded += BotsOnBothSides;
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
            lens.Add<Bloom>(false).intensity.Override(0.3f); // white effects keep their figures readable
            var volume = new GameObject("Lens").AddComponent<Volume>();
            volume.isGlobal = true; volume.priority = 30f; volume.sharedProfile = lens;
            // Takes the warm tone off that play lays over every map, so that snow is white and shade is blue.
            plainGlass = ScriptableObject.CreateInstance<VolumeProfile>();
            plainGlass.Add<ColorAdjustments>(false).colorFilter.Override(Color.white);
            var balance = plainGlass.Add<WhiteBalance>(false);
            balance.temperature.Override(0f); balance.tint.Override(0f);
            plainVolume = new GameObject("Plain glass").AddComponent<Volume>();
            plainVolume.isGlobal = true; plainVolume.priority = 29f; plainVolume.weight = 0f; plainVolume.sharedProfile = plainGlass;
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

        // The own town at this tick.
        IEnumerator Town(string name, int tick, params Place[] places)
        {
            yield return Play(tick);
            var hall = TownLookViewTest.HallCentre(runner.Match, 0);
            rts.LookAt(hall, RtsCamera.HomeHeight);
            yield return Live(3f);
            yield return Look(name, hall, new List<Unit>(), places);
        }

        // The gate of the own town with the most own people at it and no enemy anywhere near.
        IEnumerator Leaving(string name, int from, float most, float later, params Place[] places)
        {
            yield return Play(from);
            yield return Live(3f);
            for (float ask = most; s.Winner == Winner.None; ask -= 0.02f)
            {
                foreach (var b in s.Buildings.FindAll(b => b.Hp > 0 && b.Owner == 0 && runner.Match.Defs.buildings[b.Def].id == "gate"))
                {
                    var foot = new Vec2i(b.Origin.X * Geo.Tile + Geo.Tile / 2, b.Origin.Y * Geo.Tile + Geo.Tile / 2);
                    var near = s.Units.FindAll(u => u.Hp > 0 && u.Owner < 2 && Tiles(u.Pos, foot) < 14f);
                    if (near.Exists(u => u.Owner == 1) || near.FindAll(u => Tiles(u.Pos, foot) < 6f).Count < ask) continue;
                    Debug.Log("[page] " + name + " at tick " + s.Tick + ", asked " + ask + " at " + WorldSpace.FromMilli(foot));
                    yield return Live(later); // till those in front have marched on
                    yield return Look(name, WorldSpace.FromMilli(foot), near.FindAll(u => u.IsHero), places);
                    yield break;
                }
                yield return null;
            }
        }

        // The biggest crowd of both sides close to lava: one for everybody within five tiles, two more for each soldier of the
        // smaller side and for each hero.
        IEnumerator Shore(string name, int from, float most, params Place[] places)
        {
            yield return Play(from);
            yield return Live(3f);
            for (float ask = most; s.Winner == Winner.None; ask -= 0.05f)
            {
                foreach (var u in s.Units)
                {
                    if (u.Hp <= 0 || u.Owner > 1 || !LavaNear(u.Pos)) continue;
                    var near = s.Units.FindAll(v => v.Hp > 0 && v.Owner < 2 && Tiles(v.Pos, u.Pos) < 5f);
                    var heroes = near.FindAll(v => v.IsHero);
                    int own = near.FindAll(v => v.Owner == 0).Count;
                    if (near.Count + Mathf.Min(own, near.Count - own) * 2 + heroes.Count * 2 < ask) continue;
                    var at = WorldSpace.FromMilli(u.Pos);
                    Debug.Log("[page] " + name + " at tick " + s.Tick + ", asked " + ask + ", " + heroes.Count + " heroes at " + at);
                    yield return Look(name, at, heroes, places);
                    yield break;
                }
                yield return null;
            }
        }

        bool Lava(int x, int y) { return x >= 0 && y >= 0 && x < s.Map.Width && y < s.Map.Height && s.Map.At(x, y) == AgeOfVillages.Sim.Terrain.Lava; }

        bool LavaNear(Vec2i at)
        {
            int count = 0;
            for (int y = -5; y <= 5; y++)
                for (int x = -5; x <= 5; x++)
                    if (Lava(at.X / Geo.Tile + x, at.Y / Geo.Tile + y)) count++;
            return count >= 6;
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

        // ---------------- The screen as a player has it ----------------

        // The town on one side, the fight nearest to it on the other.
        IEnumerator MatchScreen(string name, float towardFight)
        {
            Biggest(new List<Unit>(), out var at);
            rts.LookAt(Vector3.Lerp(TownLookViewTest.HallCentre(runner.Match, 0), at, towardFight), RtsCamera.HomeHeight);
            yield return Screen(name, Hud(), 1920, 1080, 0.5f, 0.8f);
        }

        // The Play Style board and the Hero Shop.
        IEnumerator Boards(string name)
        {
            rts.LookAt(TownLookViewTest.HallCentre(runner.Match, 0), RtsCamera.HomeHeight);
            BuildBoardHud.SetOpen(true);
            yield return Screen(name, Hud(), 1920, 1080, 0.5f, 0.8f);
            BuildBoardHud.SetOpen(false);
            var shop = ShopSystem.BuildingOf(s, runner.HumanPlayer);
            var hand = Object.FindAnyObjectByType<PlacementController>();
            if (shop != null) hand.Select(shop.Id);
            yield return Screen(name + "-shop", Hud(), 1920, 1080, 0.5f, 0.8f);
            hand.Select(0);
        }

        static UIDocument Hud() { return Object.FindAnyObjectByType<HudController>().GetComponent<UIDocument>(); }

        // ---------------- The camera ----------------

        // The light of the next pictures: -1 noon, 0 the day's own, 1 sundown, how much of the film scenes' warm grade, where
        // the sun stands: 0 behind the camera, 90 on its left, 180 in front of it, and how much of play's warm tone is left out.
        void Light(float sundown, float film, float sun, float cold = 0f) { dusk = sundown; warm = film; side = sun; plain = cold; }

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
            if (Env("AOV_PAGE_FAN") != "")
            {
                yield return Fan(name, at, heroes, places);
                // The same places a little later: shots, glows and strides pass within half a second.
                for (int later = 1; later <= 3; later++)
                {
                    Time.timeScale = 1f;
                    yield return Live(0.4f);
                    Time.timeScale = 0f;
                    for (int i = 0; i < places.Length; i++) yield return Take(Path.Combine("fan", name + "-later " + later + " " + (i + 1)), places[i], at, heroes, 960);
                }
            }
            Time.timeScale = 1f;
            cam.fieldOfView = fov;
            rts.enabled = true;
            cam.cullingMask = mask;
            blur.active = false;
            grade.Set(0f);
            plainVolume.weight = 0f;
            day.TurnSun(float.NaN);
            day.enabled = true;
        }

        IEnumerator Take(string name, Place place, Vector3 at, List<Unit> heroes, int wide)
        {
            place(at, heroes);
            grade.Set(warm);
            plainVolume.weight = plain;
            day.Apply(Mathf.Max(0f, -dusk), Mathf.Max(0f, dusk));
            day.TurnSun(cam.transform.eulerAngles.y + side);
            yield return null; // what always faces the camera turns to it
            foreach (var mark in Object.FindObjectsByType<Transform>())
                if (System.Array.IndexOf(Marks, mark.name) >= 0)
                    foreach (var part in mark.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = MarkNeeds.Layer;
            yield return null;
            Save(name, wide, wide * 9 / 16, null);
        }

        // Small pictures: the chosen places in other lights, from all round, and past both shoulders of every hero near. Each
        // file is named by its numbers.
        IEnumerator Fan(string name, Vector3 at, List<Unit> heroes, Place[] places)
        {
            name = Path.Combine("fan", name);
            float d = dusk, w = warm, a = side;
            for (int i = 0; i < 1; i++)
                foreach (var l in new[] { new Vector3(0f, 0f, 55f), new Vector3(0.4f, 0.3f, 110f), new Vector3(0.7f, 0f, -50f), new Vector3(0.25f, 0f, 150f) })
                {
                    Light(l.x, l.y, l.z, plain);
                    yield return Take(name + "-light " + (i + 1) + " " + l.x + " " + l.y + " " + l.z, places[i], at, heroes, 960);
                }
            Light(d, w, a, plain);
            float far = heroes == null ? 1.4f : 1f;
            for (int yaw = 0; yaw < 360; yaw += heroes == null ? 20 : 45)
                foreach (var p in new[] { new Vector2(8f, 10f), new Vector2(13f, 15f) })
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

        // From outside a gate, this far to the side of the straight line to the Town Hall.
        Place Out(float turn, float pitch, float distance)
        {
            return (at, heroes) =>
            {
                var home = TownLookViewTest.HallCentre(runner.Match, 0) - at;
                // The way through the gate: a wall runs along one of the map's sides.
                float yaw = Mathf.Abs(home.x) > Mathf.Abs(home.z) ? (home.x > 0f ? 90f : -90f) : (home.z > 0f ? 0f : 180f);
                Round(yaw + turn, pitch, distance, 0f, 38f)(at, heroes);
            };
        }

        // Low over the near bank of a lava pool, the pool in the foreground and the scene behind it. Rank 0 is the side with
        // the most lava; each next one looks from at least 40 degrees away from the ones before.
        Place Bank(int rank)
        {
            return (at, heroes) =>
            {
                var used = new List<float>();
                for (int k = 0; ; k++)
                {
                    float most = float.MinValue, yaw = 0f, far = 0f;
                    for (int turn = 0; turn < 360; turn += 10)
                        for (float distance = 7f; distance <= 15f; distance += 1f)
                        {
                            if (used.Exists(u => Mathf.Abs(Mathf.DeltaAngle(u, turn)) < 40f)) continue;
                            var ahead = Quaternion.Euler(0f, turn, 0f) * Vector3.forward;
                            var right = Quaternion.Euler(0f, turn, 0f) * Vector3.right;
                            float lava = -distance * 0.5f;
                            for (float a = 4f; a < 9f; a += 1f)
                                for (float b = -3f; b <= 3f; b += 1f)
                                {
                                    var p = at - ahead * (distance - a) + right * b;
                                    if (Lava(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.z))) lava += 1f;
                                }
                            if (lava > most) { most = lava; yaw = turn; far = distance; }
                        }
                    used.Add(yaw);
                    if (k < rank) continue;
                    Round(yaw, 11f, far, 0f, 36f)(at, heroes);
                    return;
                }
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
        IEnumerator Screen(string name, UIDocument doc, int w, int h, float seconds, float real = 0.8f, float turn = 0f)
        {
            var settings = doc.panelSettings;
            var world = new RenderTexture(w, h, 24);
            var ui = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 }; // smooth letters
            settings.targetTexture = ui;
            settings.clearColor = true;
            settings.colorClearValue = new Color(0f, 0f, 0f, 0f);
            cam.targetTexture = world; // plates and the title's scene go by the picture's own shape
            float settled = Time.realtimeSinceStartup + real;
            for (int i = 0; i < seconds * 30f || Time.realtimeSinceStartup < settled; i++) yield return null;
            cam.transform.Rotate(0f, turn, 0f, Space.World);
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
