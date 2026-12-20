using System.Collections;
using System.IO;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // Weather maps round: the weather is seen and felt. Each weather map starts under its own sky; its weather,
    // forced on early, shows what the rules do: every lightning strike of the rules is drawn where it landed, at
    // its radius; the gust's direction turns the streaks, the compass and the figures it shoves; fog, heavy snow
    // and the plain dust storm have their looks; the weather's coming is announced with its effects. With
    // AOV_WEATHER_SHOTS=<folder> pictures are saved (the sky alone, the weather, a strike, the HUD).
    public class WeatherMapsViewTest
    {
        static string Folder { get { return System.Environment.GetEnvironmentVariable("AOV_WEATHER_SHOTS"); } }

        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        static void SetLast(SkirmishSetup setup)
        {
            typeof(SkirmishSetup).GetProperty("Last").SetValue(null, setup);
        }

        [TearDown]
        public void ForgetSetup() { SetLast(null); }

        static IEnumerator Until(System.Func<bool> done, float seconds)
        {
            float giveUp = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        MatchRunner runner;
        WeatherView view;
        Atmosphere atmosphere;
        RtsCamera rts;
        RenderTexture rt;
        Vector3 open;

        // Loads a skirmish on the layout with its weather picked, and plays on until fighters stand in the open.
        IEnumerator Start(MapLayout layout, string weather)
        {
            SetLast(new SkirmishSetup { Layout = layout, Weather = weather });
            yield return MatchScene.Load(layout);
            yield return SimWait.SceneStarted();
            runner = Object.FindAnyObjectByType<MatchRunner>();
            view = Object.FindAnyObjectByType<WeatherView>();
            atmosphere = Object.FindAnyObjectByType<Atmosphere>();
            rts = Object.FindAnyObjectByType<RtsCamera>();
            Assert.IsNotNull(view, "the scene draws weather");
            Assert.IsNotNull(atmosphere);
            var s = runner.Match.State;
            Assert.IsNotNull(s.Weather, layout + " has weather");
            Assert.AreEqual(weather, s.Weather.id);
            // The weather is held off (its timetable moved far away) while the match plays on to a fight in the open.
            s.Weather = Copy(s.Weather, int.MaxValue / 2);
            bool found = false;
            for (int i = 0; i < 40 && !found; i++)
            {
                runner.DebugFastForward(100);
                found = InTheOpen(runner.Match, out open);
            }
            Assert.IsTrue(found, "fighters reach the open ground");
            yield return null;
            yield return null;
        }

        static bool InTheOpen(Match m, out Vector3 at)
        {
            var s = m.State;
            at = Vector3.zero;
            foreach (var u in s.Units)
            {
                if (u == null || u.Hp <= 0 || u.Owner == Camps.Neutral) continue;
                bool zone = false;
                for (int p = 0; p < s.Map.TownHalls.Length; p++) zone |= Defence.InZone(s, m.Defs, p, u.Pos);
                if (zone) continue;
                at = WorldSpace.FromMilli(u.Pos);
                return true;
            }
            return false;
        }

        // The same weather on another timetable: its first spell starts at the tick given and lasts a good while.
        static WeatherDef Copy(WeatherDef def, int startTick)
        {
            var copy = JsonUtility.FromJson<WeatherDef>(JsonUtility.ToJson(def));
            copy.startTick = startTick; copy.onTicks = 600; copy.offTicks = 6000;
            return copy;
        }

        static WeatherDef Find(GameDefs d, string id)
        {
            foreach (var w in d.weather.weather) if (w != null && w.id == id) return w;
            return null;
        }

        // Brings the weather on now and waits for its look to fade all the way in.
        IEnumerator BringOn(WeatherDef def)
        {
            var s = runner.Match.State;
            Assert.IsFalse(WeatherSystem.Active(s));
            s.Weather = Copy(def, s.Tick + 5);
            runner.DebugFastForward(WeatherSystem.TicksToChange(s));
            Assert.IsTrue(WeatherSystem.Active(s), def.id + " has started");
            yield return Until(() => view.Level >= 1f, 10f);
            Assert.AreEqual(1f, view.Level, def.id + " faded all the way in");
            Assert.AreEqual(def.id, view.WeatherId);
            Assert.LessOrEqual(view.QuadCount, WeatherView.MaxQuads);
        }

        IEnumerator Shot(Vector3 at, float height, string name, bool hold = true)
        {
            if (string.IsNullOrEmpty(Folder)) yield break;
            bool was = runner.Paused;
            if (hold) runner.Paused = true;
            rts.LookAt(at, height);
            for (int i = 0; i < 4; i++) yield return null;
            if (rt == null) rt = new RenderTexture(1600, 900, 24);
            var cam = Camera.main;
            var old = cam.targetTexture;
            cam.targetTexture = rt; cam.Render(); cam.targetTexture = old;
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var t = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            t.Apply();
            RenderTexture.active = prev;
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(Path.Combine(Folder, name + ".png"), t.EncodeToPNG());
            Object.Destroy(t);
            if (hold) runner.Paused = was;
        }

        // The world with the HUD over it (the announcement, the weather's line, the compass, the edges).
        IEnumerator HudShot(string name)
        {
            if (string.IsNullOrEmpty(Folder)) yield break;
            var hud = Object.FindAnyObjectByType<HudController>();
            var settings = hud.GetComponent<UIDocument>().panelSettings;
            var ui = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32);
            settings.targetTexture = ui;
            settings.clearColor = true;
            settings.colorClearValue = new Color(0f, 0f, 0f, 0f);
            for (int f = 0; f < 6; f++) yield return null;
            var world = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32);
            var cam = Camera.main;
            var before = cam.targetTexture;
            cam.targetTexture = world; cam.Render(); cam.targetTexture = before;
            var ta = Read(world); var tb = Read(ui);
            var pa = ta.GetPixels32(); var pb = tb.GetPixels32();
            for (int i = 0; i < pa.Length; i++)
            {
                float k = pb[i].a / 255f;
                pa[i] = new Color32(
                    (byte)Mathf.Clamp(pb[i].r + pa[i].r * (1f - k), 0, 255),
                    (byte)Mathf.Clamp(pb[i].g + pa[i].g * (1f - k), 0, 255),
                    (byte)Mathf.Clamp(pb[i].b + pa[i].b * (1f - k), 0, 255), 255);
            }
            ta.SetPixels32(pa); ta.Apply();
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(Path.Combine(Folder, name + ".png"), ta.EncodeToPNG());
            Object.Destroy(ta); Object.Destroy(tb);
            settings.targetTexture = null;
            settings.clearColor = false;
            yield return null;
            world.Release(); Object.Destroy(world);
            ui.Release(); Object.Destroy(ui);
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

        Vector3 Town()
        {
            var hall = runner.Match.State.Map.TownHalls[0];
            return new Vector3(hall.X + 5.5f, 0f, hall.Y + 5.5f);
        }

        // The sky a map starts under, pictured before any weather, then its weather brought on and pictured.
        IEnumerator SkyThenWeather(MapLayout layout, string weather)
        {
            yield return Start(layout, weather);
            var sky = MapSky.For(layout);
            Assert.AreNotSame(MapSky.None, sky, layout + " has a sky of its own");
            Assert.AreSame(sky, atmosphere.Sky, "the match is lit by its map's sky");
            Assert.AreEqual(0f, view.Level, "no weather yet");
            // The sky's haze is the far colour, and its ambient keeps figures lit: never darker than a third grey.
            var ambient = RenderSettings.ambientSkyColor;
            Assert.Greater(ambient.r + ambient.g + ambient.b, 1.2f, "the ambient light keeps figures readable");
            yield return Shot(Town(), 24f, layout + "-1-sky-town");
            yield return Shot(open, 15f, layout + "-2-sky-fight");
            yield return BringOn(Find(runner.Match.Defs, weather));
            InTheOpen(runner.Match, out open);
        }

        void EndShots()
        {
            if (rt != null) { rt.Release(); Object.Destroy(rt); rt = null; }
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator ThunderheadStrandIsDarkAndEveryStrikeIsDrawnWhereItLanded()
        {
            yield return SkyThenWeather(MapLayout.ThunderheadStrand, "thunder");
            var s = runner.Match.State;
            Assert.AreEqual("anvil", atmosphere.Sky.Name);
            Assert.Greater(view.ParticleCount, 0, "rain falls");
            Assert.Greater(view.SheetCount, 0, "in sheets");
            yield return Shot(open, 15f, MapLayout.ThunderheadStrand + "-3-weather-fight");

            // The announcement: the weather's name and the rules' own words for what it does.
            yield return Until(() => WeatherHud.LastAnnounced == s.Weather.name, 3f);
            Assert.AreEqual(s.Weather.name, WeatherHud.LastAnnounced);
            Assert.AreEqual(WeatherSystem.Effects(s.Weather, runner.Match.Defs), WeatherHud.LastAnnouncedSub);
            var root = Object.FindAnyObjectByType<HudController>().GetComponent<UIDocument>().rootVisualElement;
            // Match screen redesign: a line of the one message list; the middle of the screen is for four moments only.
            bool told = false;
            yield return Until(() => { for (int i = 0; i < EventFeed.MaxLines; i++) told |= EventFeed.Current.TextOf(i).StartsWith(s.Weather.name); return told; }, 5f);
            Assert.IsTrue(told, "the message list announces the weather");
            yield return HudShot(MapLayout.ThunderheadStrand + "-6-hud-announcement");

            // No strike of the view's own making: nothing is drawn until the rules strike. The match is held so the
            // view and the rules are compared at the same tick, and the strike stands still to be looked at.
            runner.Paused = true;
            yield return null;
            yield return null;
            int shown = view.StrikesShown;
            int total = s.Storm.Total;
            for (int i = 0; i < 80 && s.Storm.Total == total; i++) runner.DebugFastForward(1);
            Assert.Greater(s.Storm.Total, total, "the rules struck");
            var e = s.Storm.Events[s.Storm.Total - 1 - s.Storm.Dropped];
            yield return null;
            yield return null;
            Assert.AreEqual(shown + (s.Storm.Total - total), view.StrikesShown, "one bolt for each strike of the rules, and no other");
            var at = WorldSpace.FromMilli(new Vec2i(e.X, e.Y));
            Assert.AreEqual(at.x, view.LastStrikeAt.x, 0.001f, "the bolt lands where the rules struck");
            Assert.AreEqual(at.z, view.LastStrikeAt.z, 0.001f);
            Assert.AreEqual(e.Radius / 1000f, view.LastStrikeRadius, 0.001f, "the ring is the rules' radius");
            Assert.GreaterOrEqual(view.BoltCount, 1, "a bolt");
            Assert.GreaterOrEqual(view.RingCount, 1, "a ring on the ground");
            Assert.GreaterOrEqual(view.ScorchCount, 1, "a scorch mark");
            yield return Shot(at, 14f, MapLayout.ThunderheadStrand + "-4-strike", false);
            runner.Paused = false;
            float flash = 0f, edge = 0f;
            for (int i = 0; i < 4; i++) { yield return null; flash = Mathf.Max(flash, view.Flash); edge = Mathf.Max(edge, WeatherHud.EdgeLight); }
            runner.Paused = true;
            yield return null;
            Assert.LessOrEqual(flash, 0.6f, "the sky's brightening stays mild");
            yield return Shot(at, 14f, MapLayout.ThunderheadStrand + "-5-strike-ring", false);
            runner.Paused = false;
            // The scorch mark outlives the bolt and the ring, then fades too.
            yield return Until(() => view.BoltCount == 0 && view.RingCount == 0, 6f);
            Assert.AreEqual(0, view.BoltCount);
            Assert.GreaterOrEqual(view.ScorchCount, 1, "the scorch mark stays a while");
            Debug.Log("weather shots: flash " + flash + ", edge light " + edge);
            EndShots();
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator WindscourPrairieShowsWhichWayTheGustBlows()
        {
            yield return SkyThenWeather(MapLayout.WindscourPrairie, "twister");
            var s = runner.Match.State;
            Assert.AreEqual("yellow haze", atmosphere.Sky.Name);
            int wx = WeatherSystem.WindX(s), wy = WeatherSystem.WindY(s);
            Assert.IsTrue(wx != 0 || wy != 0, "a gust blows");
            var gust = new Vector3(wx, 0f, wy).normalized;
            Assert.Less((view.WindDirection - gust).magnitude, 0.001f, "the view's wind is the rules' gust");
            Assert.Less((view.StreakDirection - gust).magnitude, 0.001f, "the streaks run along it");
            Assert.Greater(view.GroundStreaks, 0, "streaks along the ground");
            Assert.Greater(view.ParticleCount, view.GroundStreaks, "and debris in the air");

            // The compass points the same way on the screen (the camera looks along +z: right is +x, up is +z).
            yield return Until(() => WeatherHud.Compass != Vector2.zero, 3f);
            Assert.Less((WeatherHud.Compass - new Vector2(gust.x, gust.z).normalized).magnitude, 0.01f, "the compass points down the gust");
            var compass = Object.FindAnyObjectByType<HudController>().GetComponent<UIDocument>().rootVisualElement.Q("weather-wind");
            Assert.IsNotNull(compass);
            // The announcement's poster stands where the weather's line is for three seconds; then line and compass show.
            var poster = compass.parent.panel.visualTree.Q("poster");
            yield return Until(() => poster.ClassListContains("hidden") && compass.resolvedStyle.display == DisplayStyle.Flex, 12f);
            Assert.AreEqual(DisplayStyle.Flex, compass.resolvedStyle.display, "the compass shows while the gust blows");

            // Figures in the open lean with it; inside a town nothing is pushed, so nothing leans.
            Assert.Greater(WeatherView.LeanAt(open).magnitude, 0.9f, "the gust reaches the open ground");
            var hall = s.Map.TownHalls[0];
            Assert.AreEqual(Vector3.zero, WeatherView.LeanAt(new Vector3(hall.X + 1.5f, 0f, hall.Y + 1.5f)), "but not the town");
            UnitView leaning = null;
            yield return Until(() =>
            {
                foreach (var v in Object.FindObjectsByType<UnitView>(FindObjectsSortMode.None))
                    if (v.WindLean.magnitude > 0.5f) { leaning = v; return true; }
                return false;
            }, 8f);
            Assert.IsNotNull(leaning, "a figure in the open leans");
            Assert.Greater(Vector3.Dot(leaning.WindLean.normalized, gust), 0.99f, "the way the gust blows");
            Assert.Greater(Vector3.Dot(leaning.transform.up, gust), 0.05f, "its body tilts that way");
            InTheOpen(runner.Match, out open);
            yield return Shot(leaning.transform.position, 13f, MapLayout.WindscourPrairie + "-3-weather-fight");
            yield return Shot(Town(), 24f, MapLayout.WindscourPrairie + "-4-weather-town");
            rts.LookAt(leaning.transform.position, 15f);
            yield return HudShot(MapLayout.WindscourPrairie + "-6-hud-compass");

            // The spell passes: the compass goes, the figures straighten, the passing is announced.
            runner.DebugFastForward(WeatherSystem.TicksToChange(s));
            Assert.IsFalse(WeatherSystem.Active(s));
            yield return Until(() => view.Level <= 0f, 10f);
            yield return Until(() => WeatherHud.Compass == Vector2.zero && WeatherHud.LastAnnounced.EndsWith("passes"), 3f);
            Assert.AreEqual(Vector3.zero, view.WindDirection);
            Assert.AreEqual(Vector2.zero, WeatherHud.Compass);
            Assert.AreEqual(s.Weather.name + " passes", WeatherHud.LastAnnounced);
            EndShots();
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator HoarfrostPassIsOvercastAndSnowsIn()
        {
            yield return SkyThenWeather(MapLayout.HoarfrostPass, "snow");
            Assert.AreEqual("overcast", atmosphere.Sky.Name);
            Assert.Greater(view.ParticleCount, 0, "snow falls");
            Assert.Greater(view.GroundStreaks, 0, "and blows along the ground");
            Assert.AreEqual(Vector3.zero, view.WindDirection, "a blizzard pushes nobody: no gust, no compass");
            yield return Shot(open, 15f, MapLayout.HoarfrostPass + "-3-weather-fight");
            yield return Shot(Town(), 24f, MapLayout.HoarfrostPass + "-4-weather-town");
            EndShots();
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator AshfallCalderaIsRedLitAndEmbersFall()
        {
            yield return Start(MapLayout.AshfallCaldera, "ash");
            Assert.AreEqual("red smoke", atmosphere.Sky.Name);
            Assert.AreEqual(0f, view.Level, "no weather yet");
            Assert.Greater(view.EmberCount, 0, "embers fall whatever the weather");
            Assert.LessOrEqual(view.EmberCount, 40);
            Assert.AreEqual(0, view.ParticleCount);
            yield return Shot(Town(), 24f, MapLayout.AshfallCaldera + "-1-sky-town");
            yield return Shot(open, 15f, MapLayout.AshfallCaldera + "-2-sky-fight");
            // Fewer embers on the Low graphics level.
            int high = view.EmberCount;
            TownLife.Forced = GraphicsQuality.Level.Low;
            yield return Until(() => view.EmberCount < high, 5f);
            Assert.Less(view.EmberCount, high, "fewer on Low");
            TownLife.Forced = null;
            yield return BringOn(Find(runner.Match.Defs, "ash"));
            Assert.Greater(view.ParticleCount, 0, "ash falls");
            InTheOpen(runner.Match, out open);
            yield return Shot(open, 15f, MapLayout.AshfallCaldera + "-3-weather-fight");
            EndShots();
        }

        [TearDown]
        public void UnforceDetail() { TownLife.Forced = null; }

        [UnityTest, Timeout(300000)]
        public IEnumerator BitterFlatsGlaresWhite()
        {
            yield return SkyThenWeather(MapLayout.BitterFlats, "heat");
            Assert.AreEqual("glare", atmosphere.Sky.Name);
            yield return Shot(open, 15f, MapLayout.BitterFlats + "-3-weather-fight");
            EndShots();
        }

        // The maps without a weather of their own keep the day they had; fog, heavy snow and the dust storm each
        // have a look, one after the other in the same match.
        [UnityTest, Timeout(300000)]
        public IEnumerator FogSnowfallAndDustHaveTheirLooksAndBadlandsKeepsItsSky()
        {
            Assert.AreSame(MapSky.None, MapSky.For(MapLayout.Badlands));
            // Ground and light round: every other map has a mood of its own.
            foreach (var other in BadlandsFamily.Layouts) Assert.AreNotSame(MapSky.None, MapSky.For(other), other + " has its own light");
            Assert.AreNotSame(MapSky.None, MapSky.For(MapLayout.OneLane));
            Assert.AreNotSame(MapSky.None, MapSky.For(MapLayout.ThreeLanes));
            yield return Start(MapLayout.Badlands, "fog");
            Assert.AreSame(MapSky.None, atmosphere.Sky, "Badlands keeps the day it had");
            var d = runner.Match.Defs;
            var s = runner.Match.State;
            float fogEnd = RenderSettings.fogEndDistance;
            yield return Shot(open, 15f, "Badlands-1-clear-fight");

            yield return BringOn(Find(d, "fog"));
            Assert.Greater(view.BankCount, 0, "fog banks drift over the ground");
            Assert.AreEqual(0, view.ParticleCount, "nothing falls in fog");
            Assert.Less(RenderSettings.fogEndDistance, fogEnd * 0.5f, "the far ground is lost");
            yield return Until(() => WeatherHud.EdgeFog > 0.9f, 3f);
            Assert.Greater(WeatherHud.EdgeFog, 0.9f, "the screen's edges close in");
            Assert.LessOrEqual(WeatherHud.MaxEdgeFog, 0.45f, "but never hide what stands there");
            InTheOpen(runner.Match, out open);
            yield return Shot(open, 15f, "Badlands-2-fog-fight");
            yield return Shot(open, 30f, "Badlands-3-fog-wide");
            rts.LookAt(open, 20f);
            yield return HudShot("Badlands-4-fog-hud");
            // Low graphics: fewer banks, and nothing over the screen.
            int banks = view.BankCount;
            TownLife.Forced = GraphicsQuality.Level.Low;
            yield return Until(() => view.BankCount < banks && WeatherHud.EdgeFog == 0f, 5f);
            Assert.Less(view.BankCount, banks, "fewer banks on Low");
            Assert.AreEqual(0f, WeatherHud.EdgeFog, "no screen effect on Low");
            TownLife.Forced = null;
            yield return Pass();

            yield return BringOn(Find(d, "snowfall"));
            Assert.Greater(view.ParticleCount, 0, "heavy snow falls");
            Assert.AreEqual(0, view.GroundStreaks, "straight down: nothing blows along the ground");
            Assert.AreEqual(0, view.BankCount);
            InTheOpen(runner.Match, out open);
            yield return Shot(open, 15f, "Badlands-5-snowfall-fight");
            yield return Pass();

            yield return BringOn(Find(d, "dust"));
            Assert.Greater(view.GroundStreaks, 0, "dust runs along the ground");
            Assert.AreEqual(Vector3.zero, view.WindDirection, "a dust storm pushes nobody");
            Assert.AreEqual(Vector3.zero, WeatherView.LeanAt(open), "so nobody leans");
            int dust = view.GroundStreaks;
            InTheOpen(runner.Match, out open);
            yield return Shot(open, 15f, "Badlands-6-dust-fight");
            yield return Pass();

            // Twister season is the harder wind: more of it along the ground than the dust storm.
            yield return BringOn(Find(d, "twister"));
            Assert.Greater(view.GroundStreaks, dust, "the twister tears more along the ground than the dust storm");
            Assert.AreNotEqual(Vector3.zero, view.WindDirection);
            InTheOpen(runner.Match, out open);
            yield return Shot(open, 15f, "Badlands-7-twister-fight");
            EndShots();
        }

        // Ends the spell and waits for its look to fade out.
        IEnumerator Pass()
        {
            var s = runner.Match.State;
            runner.DebugFastForward(WeatherSystem.TicksToChange(s));
            Assert.IsFalse(WeatherSystem.Active(s));
            yield return Until(() => view.Level <= 0f, 10f);
            Assert.AreEqual(0f, view.Level, "faded all the way out");
        }
    }
}
