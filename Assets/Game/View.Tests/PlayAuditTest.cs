using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Stream = AgeOfVillages.Sim.Stream;

namespace AgeOfVillages.View.Tests
{
    // The play audit: walks the real screens as a new player does, takes pictures at 1366x768 and 1920x1080, and writes
    // every word on screen, every hover text, every line of the message log with its minute, and what each control did.
    // Skipped unless AOV_AUDIT=<folder> is set. It asserts little: a person reads what it wrote.
    public class PlayAuditTest
    {
        static readonly Vector2Int[] Sizes = { new Vector2Int(1366, 768), new Vector2Int(1920, 1080) };
        static readonly string[] Keys = { SkirmishSetup.WeatherKey, SkirmishSetup.WeatherForKey, SkirmishSetup.RaceKey, SkirmishSetup.RivalRaceKey,
            SkirmishSetup.DifficultyKey, SkirmishSetup.FogOfWarKey, GameSettings.TutorialOfferedKey, GameSettings.EdgePanKey, GameSettings.WasdKey, GameSettings.TipsKey, GameSettings.ForemanMergeKey,
            GameSettings.ForemanHelpersKey, GameSettings.FullscreenKey, GameSettings.WidthKey, GameSettings.HeightKey, MatchAudio.MasterKey, MatchAudio.MutedKey, Cine.CineSettings.Key, Cine.CineSettings.OffersKey };

        string folder;
        StringBuilder log;
        KeptPrefs kept;
        string rootBefore;
        MatchRunner runner;
        HudController hud;
        UIDocument doc;
        Mouse mouse;
        Keyboard keys;
        InputSettings.BackgroundBehavior keptBackground;
        InputSettings.EditorInputBehaviorInPlayMode keptEditor;
        float keptStep;

        [SetUp]
        public void Ready()
        {
            folder = System.Environment.GetEnvironmentVariable("AOV_AUDIT");
            if (string.IsNullOrEmpty(folder)) Assert.Ignore("the play audit: set AOV_AUDIT to a folder");
            Directory.CreateDirectory(folder);
            log = new StringBuilder();
            kept = new KeptPrefs(Keys);
            rootBefore = SaveSlots.RootOverride;
            SaveSlots.RootOverride = Path.Combine(folder, "saves");
            if (Directory.Exists(SaveSlots.Folder)) Directory.Delete(SaveSlots.Folder, true);
            foreach (var k in Keys) PlayerPrefs.DeleteKey(k); // a new player
            FogOfWar.Force = true;
            LogAssert.ignoreFailingMessages = true;
            Application.logMessageReceived += OnLog;
            var set = InputSystem.settings;
            keptBackground = set.backgroundBehavior; keptEditor = set.editorInputBehaviorInPlayMode;
            set.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            set.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            keptStep = Time.maximumDeltaTime;
            runner = null;
        }

        [TearDown]
        public void PutBack()
        {
            if (string.IsNullOrEmpty(folder)) return;
            Time.timeScale = 1f; Time.maximumDeltaTime = keptStep;
            File.WriteAllText(Path.Combine(folder, TestContext.CurrentContext.Test.MethodName + ".txt"), log.ToString());
            Application.logMessageReceived -= OnLog;
            LogAssert.ignoreFailingMessages = false;
            if (keys != null) InputSystem.RemoveDevice(keys);
            keys = null; mouse = null;
            InputSystem.settings.backgroundBehavior = keptBackground; InputSystem.settings.editorInputBehaviorInPlayMode = keptEditor;
            SaveSlots.RootOverride = rootBefore;
            FogOfWar.Force = false; // as FogOffForOtherTests leaves it
            StreamBoard.SetOpen(false);
            BuildBoardHud.SetOpen(false);
            typeof(SkirmishSetup).GetProperty("Last").SetValue(null, null);
            typeof(MatchLaunch).GetProperty("Guided").SetValue(null, false);
            MatchRunner.StartLayout = null; MatchRunner.StartSeed = null; MatchRunner.PinComps = null;
            kept.Dispose();
        }

        void OnLog(string text, string stack, LogType type)
        {
            if (type != LogType.Log && type != LogType.Warning) Say("!! " + type + ": " + text + "\n" + stack);
        }

        void Say(string line)
        {
            int t = runner != null && runner.Match != null ? runner.Match.State.Tick : -1;
            log.Append(t >= 0 ? (t / 600) + ":" + (t / 10 % 60).ToString("00") + "  " : "").Append(line).Append('\n');
        }

        // ---------------- Hands ----------------

        static void Click(Button b) { using (var e = NavigationSubmitEvent.GetPooled()) { e.target = b; b.SendEvent(e); } }

        static bool Shown(VisualElement e)
        {
            if (e == null || e.panel == null || !(e.worldBound.width > 0f)) return false;
            for (var p = e; p != null; p = p.hierarchy.parent)
                if (p.resolvedStyle.display == DisplayStyle.None || p.resolvedStyle.visibility == Visibility.Hidden || p.resolvedStyle.opacity < 0.02f) return false;
            return true;
        }

        IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        IEnumerator Key(UnityEngine.InputSystem.Key k)
        {
            if (keys == null) { keys = InputSystem.AddDevice<Keyboard>("Audit keyboard"); if (!keys.enabled) InputSystem.EnableDevice(keys); }
            keys.MakeCurrent();
            InputSystem.QueueStateEvent(keys, new KeyboardState(k));
            yield return null; yield return null;
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            yield return null; yield return null;
        }

        IEnumerator MouseTo(Vector2 at, int button)
        {
            if (mouse == null) { mouse = Mouse.current ?? InputSystem.AddDevice<Mouse>(); if (!mouse.enabled) InputSystem.EnableDevice(mouse); }
            InputSystem.QueueStateEvent(mouse, new MouseState { position = at, buttons = (ushort)button });
            yield return null; yield return null;
        }

        IEnumerator ClickAt(Vector2 at) { yield return MouseTo(at, 0); yield return MouseTo(at, 1); yield return MouseTo(at, 0); }

        static Vector2 OnScreen(Vector3 world) { return Camera.main.WorldToScreenPoint(world); }

        // ---------------- Eyes ----------------

        // Every word on screen, and what does not fit.
        void Words(string title, VisualElement root)
        {
            Say("==== " + title);
            var screen = root.panel.visualTree.layout;
            root.Query<TextElement>().ForEach(t =>
            {
                if (string.IsNullOrEmpty(t.text) || !Shown(t)) return;
                var r = t.worldBound;
                string bad = "";
                if (r.xMin < -1f || r.yMin < -1f || r.xMax > screen.width + 1f || r.yMax > screen.height + 1f) bad += " [OFF SCREEN]";
                var c = t.contentRect;
                bool wrap = t.resolvedStyle.whiteSpace == WhiteSpace.Normal || t.resolvedStyle.whiteSpace == WhiteSpace.PreWrap;
                var need = t.MeasureTextSize(t.text, wrap ? c.width : 0f, wrap ? VisualElement.MeasureMode.Exactly : VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined);
                if (need.x > c.width + 2f && !wrap) bad += " [CUT " + (int)need.x + ">" + (int)c.width + "]";
                if (need.y > c.height + 3f) bad += " [TALL " + (int)need.y + ">" + (int)c.height + "]";
                if (t.resolvedStyle.fontSize < 11f) bad += " [SMALL " + t.resolvedStyle.fontSize + "]";
                log.Append("   ").Append(string.IsNullOrEmpty(t.name) ? "-" : t.name).Append(" | ").Append(t.text.Replace("\n", " / ")).Append(bad).Append('\n');
            });
        }

        // Every hover text of the match HUD: what a pointer resting there would read, and which controls have none.
        void Hovers(string title, VisualElement root)
        {
            Say("---- hovers: " + title);
            var f = typeof(HoverCard).GetField("waitingInfo", BindingFlags.NonPublic | BindingFlags.Static);
            root.Query<VisualElement>().ForEach(e =>
            {
                if (!Shown(e)) return;
                f.SetValue(null, null);
                using (var ev = PointerEnterEvent.GetPooled()) { ev.target = e; e.SendEvent(ev); }
                var info = f.GetValue(null) as System.Func<CardInfo>;
                bool button = e is Button;
                if (info == null) { if (button) log.Append("   (none) ").Append(e.name).Append(" \"").Append(((Button)e).text).Append("\" tooltip: ").Append(e.tooltip).Append(e.enabledInHierarchy ? "" : " [greyed]").Append('\n'); return; }
                var card = info();
                log.Append("   ").Append(e.name).Append(e.enabledInHierarchy ? "" : " [greyed]").Append(" > ").Append(card == null ? "(nothing)" : card.AllText().Replace("\n", " / ")).Append('\n');
            });
            HoverCard.Hide();
        }

        void MenuHovers(string title, VisualElement root)
        {
            Say("---- hovers: " + title);
            root.Query<VisualElement>().ForEach(e =>
            {
                if (!Shown(e) || !MenuTip.Has(e)) return;
                MenuTip.Current.Show(e);
                log.Append("   ").Append(e.name).Append(" > ").Append(root.Q<Label>("menu-tip-title").text).Append(": ").Append(root.Q<Label>("menu-tip-body").text.Replace("\n", " / ")).Append('\n');
            });
            MenuTip.Current.Hide();
        }

        IEnumerator Shot(string name)
        {
            foreach (var size in Sizes) yield return Shot(name, size.x, size.y);
        }

        IEnumerator Shot(string name, int w, int h)
        {
            var settings = doc.panelSettings;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            settings.targetTexture = rt; settings.clearColor = true; settings.colorClearValue = new Color(0f, 0f, 0f, 0f);
            float scale = Time.timeScale; Time.timeScale = Mathf.Min(1f, scale);
            var cam = Camera.main;
            var ground = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var before = cam.targetTexture;
            cam.targetTexture = ground; // the HUD places its labels by the camera's own picture size
            yield return Frames(2);
            // Unity turns the world's height into the panel's by the window's height, which is not this picture's.
            var labels = doc.rootVisualElement.Q("world-labels");
            if (labels != null) labels.style.translate = new Translate(0f, (h - UnityEngine.Screen.height) * labels.panel.visualTree.layout.height / h);
            yield return Frames(6);
            var top = Read(rt, w, h);
            if (labels != null) labels.style.translate = StyleKeyword.Null;
            cam.Render(); cam.targetTexture = before;
            var under = Read(ground, w, h);
            var a = under.GetPixels32(); var b = top.GetPixels32();
            for (int i = 0; i < a.Length; i++)
            {
                float k = 1f - b[i].a / 255f;
                b[i] = new Color32((byte)Mathf.Min(255f, b[i].r + a[i].r * k), (byte)Mathf.Min(255f, b[i].g + a[i].g * k), (byte)Mathf.Min(255f, b[i].b + a[i].b * k), 255);
            }
            top.SetPixels32(b); top.Apply();
            File.WriteAllBytes(Path.Combine(folder, name + "-" + w + ".png"), top.EncodeToPNG());
            Object.Destroy(top); Object.Destroy(under); ground.Release(); Object.Destroy(ground);
            settings.targetTexture = null; settings.clearColor = false;
            Time.timeScale = scale;
            yield return null;
            rt.Release(); Object.Destroy(rt);
        }

        static Texture2D Read(RenderTexture rt, int w, int h)
        {
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            t.Apply();
            RenderTexture.active = prev;
            return t;
        }

        // The lines of the message log not written down yet.
        readonly HashSet<object> heard = new HashSet<object>();
        int said;
        void Listen()
        {
            if (EventFeed.Current == null) return;
            var lines = (IEnumerable)typeof(EventFeed).GetField("lines", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(EventFeed.Current);
            foreach (var l in lines)
            {
                if (!heard.Add(l)) continue;
                said++;
                var t = l.GetType();
                Say("[" + t.GetField("Kind").GetValue(l) + "] " + t.GetField("Key").GetValue(l) + " | " + t.GetField("Text").GetValue(l) + (t.GetField("Button").GetValue(l) is string b ? " <" + b + ">" : ""));
            }
        }

        // ---------------- Walks ----------------

        MainMenu menu;
        IEnumerator OpenMenu()
        {
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return Frames(40);
            menu = Object.FindAnyObjectByType<MainMenu>();
            doc = menu.GetComponent<UIDocument>();
        }

        IEnumerator MatchUp()
        {
            float giveUp = Time.realtimeSinceStartup + 90f;
            runner = null;
            while (Time.realtimeSinceStartup < giveUp && (runner == null || runner.Match == null)) { yield return null; runner = Object.FindAnyObjectByType<MatchRunner>(); }
            hud = Object.FindAnyObjectByType<HudController>();
            doc = hud.GetComponent<UIDocument>();
            heard.Clear();
            yield return SimWait.Ticks(runner, 10);
        }

        IEnumerator Screen(string name)
        {
            yield return Frames(30);
            var root = doc.rootVisualElement;
            Words(name, root);
            if (menu != null && MenuTip.Current != null) MenuHovers(name, root);
            yield return Shot("menu-" + name);
        }

        [UnityTest, Timeout(1200000)]
        public IEnumerator Menus()
        {
            yield return OpenMenu();
            var root = doc.rootVisualElement;
            yield return Screen("title");
            Click(root.Q<Button>("menu-new"));
            yield return Screen("offer");
            Click(root.Q<Button>("offer-no"));
            yield return Screen("setup-1-map");
            Click(root.Q<Button>("team-continue"));
            yield return Screen("setup-2-people");
            menu.HostLan();
            yield return Screen("lan-lobby");
            Click(root.Q<Button>("lan-leave"));
            yield return Frames(5);
            Say("after leaving the lobby: " + menu.Showing);
            Click(root.Q<Button>("menu-lan"));
            yield return Screen("lan-join");
            menu.Back();
            Click(root.Q<Button>("menu-load"));
            yield return Screen("load");
            menu.Back();
            menu.ShowCredits();
            yield return Screen("credits");
            menu.ShowCredits(true);
            yield return Screen("credits-ai");
            menu.Back();
            Click(root.Q<Button>("menu-settings"));
            yield return Screen("settings");
            // Every switch: what it says and stores before and after a click, and back.
            foreach (var b in root.Query<Button>().ToList().Where(x => x.name != null && x.name.StartsWith("settings-") && x.name.EndsWith("-toggle")))
            {
                string was = b.text;
                Click(b); yield return Frames(3);
                string then = b.text;
                for (int i = 0; i < 3 && b.text != was; i++) { Click(b); yield return Frames(3); }
                Say("switch " + b.name + ": " + was + " > " + then + " > " + b.text + (was != then && b.text == was ? "  ok" : "  FAIL"));
            }
            foreach (var n in new[] { "settings-volume", "settings-resolution", "settings-quality" })
            {
                var v = root.Q<Label>(n + "-value"); string was = v.text;
                Click(root.Q<Button>(n + "-down")); yield return Frames(3);
                string then = v.text;
                Click(root.Q<Button>(n + "-up")); yield return Frames(3);
                Say("stepper " + n + ": " + was + " > " + then + " > " + v.text);
            }
            GraphicsQuality.Set(GraphicsQuality.Level.Medium);
            yield return Key(UnityEngine.InputSystem.Key.Escape);
            Say("Esc from the settings: " + menu.Showing);
            menu.ShowCampaign();
            yield return Screen("campaign");
            menu.Back();
        }

        // A new player who does what the deputy and the next-step line say, once every five seconds, and nothing else.
        [UnityTest, Timeout(3600000)]
        public IEnumerator Guided()
        {
            yield return OpenMenu();
            Click(doc.rootVisualElement.Q<Button>("menu-tutorial"));
            yield return Screen("tutorials");
            string which = System.Environment.GetEnvironmentVariable("AOV_LESSON") ?? Lessons.First;
            Click(doc.rootVisualElement.Q<Button>("lesson-" + which));
            yield return Frames(1);
            Words("loading", doc.rootVisualElement);
            menu = null;
            yield return MatchUp();
            var m = runner.Match; var s = m.State; var d = m.Defs; int me = runner.HumanPlayer;
            yield return Shot("guided-0-start");
            Words("guided start", doc.rootVisualElement);
            Time.maximumDeltaTime = 0.5f; Time.timeScale = 8f;
            string tip = null; int act = 0, minute = 0, shots = 0, chapter = -1;
            var root = doc.rootVisualElement;
            var list = LessonHud.Current;
            var lesson = Lessons.Find(which);
            var ticked = new HashSet<string>();
            // The round i: a page of a building on the map, of a button and of a hero, and the match waits.
            InfoMode.CloseOnEscape();
            Click(root.Q<Button>(InfoMode.ButtonName)); yield return Frames(3);
            Say("i pressed: on " + InfoMode.On + ", paused " + runner.Paused);
            var hallAt = WorldSpace.FromMilli(Geo.TileCenter(s.Map.TownHalls[me]));
            yield return MouseTo(OnScreen(hallAt), 0);
            InfoAt(root, RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, hallAt, Camera.main)); yield return Frames(5);
            Words("page of the hall", root.Q(InfoMode.PageName));
            yield return Shot("guided-info");
            InfoAt(root, root.Q("roster-tile-0").worldBound.center); yield return Frames(5);
            Words("page of a hero", root.Q(InfoMode.PageName));
            yield return Shot("guided-info-hero", 1366, 768);
            InfoAt(root, root.Q("trail-all-1").worldBound.center); yield return Frames(5);
            Words("page of a button", root.Q(InfoMode.PageName));
            Click(root.Q<Button>("info-page-close")); yield return Frames(3);
            Say("page closed: on " + InfoMode.On + ", paused " + runner.Paused);
            while (s.Winner == Winner.None && s.Tick < 42000)
            {
                yield return null;
                Listen();
                if (list.Chapter != chapter)
                {
                    chapter = list.Chapter;
                    Say("** chapter " + (chapter + 1) + " " + lesson.chapters[chapter].title);
                    yield return Frames(3);
                    yield return Shot("guided-chapter-" + (chapter + 1));
                }
                for (int i = 0; i < lesson.chapters[chapter].goals.Count; i++) if (list.Met(chapter, i) && ticked.Add(chapter + "." + i)) Say("   met: " + lesson.chapters[chapter].goals[i].title);
                if (list.Choosing)
                {
                    yield return Shot("guided-choice");
                    Words("choice", root.Q(LessonHud.ChoiceName));
                    Click(root.Q<Button>("lesson-go-on")); yield return Frames(3);
                    Say("goes on with the list: paused " + runner.Paused + ", chapter " + (list.Chapter + 1));
                }
                if (GuideHud.Now != tip)
                {
                    tip = GuideHud.Now;
                    if (tip != null)
                    {
                        Say("** tip " + tip);
                        yield return Frames(3);
                        yield return Shot("guided-tip-" + (++shots).ToString("00") + "-" + tip, 1366, 768);
                    }
                }
                if (s.Tick / 600 != minute) { minute = s.Tick / 600; Status(m, me); }
                if (s.Tick < act) continue;
                act = s.Tick + 50;
                yield return Goals(m, me, lesson.chapters[chapter], chapter, list);
                Follow(m, me);
            }
            Listen();
            Say("winner " + s.Winner + ", tips " + string.Join(", ", GuideHud.History) + ", lines " + said);
            Time.timeScale = 1f;
            yield return Frames(60);
            yield return Shot("guided-end");
            Words("guided end", doc.rootVisualElement);
        }

        // What the lesson's list asks for, one open goal at a time, as a player with these words in hand would do it.
        IEnumerator Goals(Match m, int me, LessonChapter ch, int chapter, LessonHud list)
        {
            var s = m.State; var d = m.Defs;
            var root = doc.rootVisualElement;
            for (int i = 0; i < ch.goals.Count; i++)
            {
                var g = ch.goals[i];
                if (list.Met(chapter, i)) continue;
                switch (g.kind)
                {
                    case "look": Click(root.Q<Button>("lesson-show-" + i)); yield return Frames(10); Object.FindAnyObjectByType<RtsCamera>().FocusOnHome(); break;
                    case "hero": Click(root.Q<Button>("roster-tile-0")); yield return Frames(5); hud.State.SetHero(false); break;
                    case "shop": Click(root.Q<Button>("lesson-show-" + i)); yield return Frames(5); Object.FindAnyObjectByType<PlacementController>().Select(0); break;
                    case "info": Click(root.Q<Button>(InfoMode.ButtonName)); yield return Frames(2); InfoAt(root, root.Q("roster-tile-0").worldBound.center); yield return Frames(2); InfoMode.CloseOnEscape(); break;
                    case "trail": case "all": Click(root.Q<Button>("trail-all-1")); yield return Frames(3); break;
                    case "hall": runner.Enqueue(new BuyHallTier { Player = me, Wait = true }); break;
                    case "level": foreach (int id in StreamOrders.SoldierBuildings(s, me)) if (TownTech.CheckLevel(s, d, me, id) == TechResult.Ok) { runner.Enqueue(new BuyLevel { Player = me, BuildingId = id }); break; } break;
                    case "gallery": for (int l = 0; l < 3; l++) if (StreamGlacians.CanOpen(s, d, me, l)) { runner.Enqueue(new OpenGallery { Player = me, Lane = l }); break; } break;
                    case "bargain": if (StreamHags.Waits(s, d, me)) runner.Enqueue(new StrikeBargain { Player = me, Place = 0 }); break;
                    case "own": foreach (var id in g.what.Split(',')) if (g.amount > 1 || !s.Buildings.Exists(b => b.Owner == me && d.buildings[b.Def].id == id)) { Put(m, me, id, false); if (ch.any) break; } break;
                    case "site": Put(m, me, g.what, true); break;
                    case "posts": case "kinds": foreach (var id in new[] { "range", "stable", "wagonworks", "teslaworkshop", "sheriff" }) if (!s.Buildings.Exists(b => b.Owner == me && d.buildings[b.Def].id == id) && Put(m, me, id, false)) break; break;
                    case "link": foreach (var id in g.what == StreamNeighbours.SoldierDamage ? new[] { "smithy" } : g.what == StreamNeighbours.Growth ? new[] { "house", "saloon" } : new[] { "windmill", "oremill", "timbermill", "stonecutter" }) PutBeside(m, me, id); break;
                }
            }
        }

        static void InfoAt(VisualElement root, Vector2 at)
        {
            using (var e = PointerDownEvent.GetPooled(new Event { type = EventType.MouseDown, mousePosition = at, button = 0 })) { e.target = root.Q(InfoMode.CatchName); root.Q(InfoMode.CatchName).SendEvent(e); }
        }

        readonly HashSet<string> refused = new HashSet<string>();
        bool Put(Match m, int me, string id, bool far)
        {
            var s = m.State; var d = m.Defs;
            int def = DefIndex.Building(d, id);
            if (def < 0 || s.Buildings.Exists(b => b.Owner == me && b.Def == def && !b.Complete)) return false;
            FactionSystem.BuildingCost(s, d, me, def, out int wood, out int gold, out int stone);
            var p = s.Players[me];
            if (!Stream.NextIsFree(s, d, me, def) && (p.Wood < wood * 1000 || p.Gold < gold * 1000 || p.Stone < stone * 1000)) return false;
            var near = s.Map.TownHalls[me];
            if (far)
            {
                var kind = Gathering.CampResource(d, def);
                var home = near;
                var points = Enumerable.Range(0, s.Map.ResourcePoints.Length).Where(i => s.Map.ResourcePoints[i].Kind == kind && !s.Buildings.Exists(b => b.Hp > 0 && Gathering.IsCamp(d, b.Def) && Gathering.PointOf(s, d, b) == i)).OrderBy(i => { var q = s.Map.ResourcePoints[i].Pos; return (q.X - home.X) * (q.X - home.X) + (q.Y - home.Y) * (q.Y - home.Y); }).ToList();
                if (points.Count == 0) return false;
                near = s.Map.ResourcePoints[points[0]].Pos;
            }
            if (TownForeman.FirstSite(s, d, me, def, near, far ? 1 : 2, far ? 12 : 30, out var at)) { runner.Enqueue(new PlaceBuilding { Player = me, Def = def, Origin = at }); Say("-> places " + d.buildings[def].name + " at " + at.X + "," + at.Y); return true; }
            if (refused.Add(id)) Say("   NO ROOM for " + id + " near " + near.X + "," + near.Y);
            return false;
        }

        void PutAt(Match m, int me, string id, TilePos near)
        {
            var s = m.State; var d = m.Defs;
            int def = DefIndex.Building(d, id);
            if (s.Buildings.Exists(b => b.Owner == me && b.Def == def && !b.Complete)) return;
            FactionSystem.BuildingCost(s, d, me, def, out int wood, out int gold, out int stone);
            var p = s.Players[me];
            if (p.Wood < wood * 1000 || p.Gold < gold * 1000 || p.Stone < stone * 1000) return;
            if (TownForeman.FirstSite(s, d, me, def, near, 1, 8, out var at)) { runner.Enqueue(new PlaceBuilding { Player = me, Def = def, Origin = at }); Say("-> places " + d.buildings[def].name + " at " + at.X + "," + at.Y); }
        }

        // Against a friend, where the gold tiles show.
        void PutBeside(Match m, int me, string id)
        {
            var s = m.State; var d = m.Defs;
            int def = DefIndex.Building(d, id);
            if (def < 0 || s.Buildings.Exists(b => b.Owner == me && b.Def == def && !b.Complete)) return;
            FactionSystem.BuildingCost(s, d, me, def, out int wood, out int gold, out int stone);
            var p = s.Players[me];
            if (p.Wood < wood * 1000 || p.Gold < gold * 1000 || p.Stone < stone * 1000) return;
            var sites = new StreamNeighbours.Sites();
            sites.Prepare(s, d, me, def);
            var links = new List<NeighbourLink>(); int best = 0; var spot = default(TilePos);
            var hall = s.Map.TownHalls[me];
            for (int y = hall.Y - 25; y <= hall.Y + 25; y++)
                for (int x = hall.X - 25; x <= hall.X + 25; x++)
                {
                    links.Clear(); sites.At(x, y, links);
                    if (links.Count > best && AgeOfVillages.Sim.Placement.Validate(s, d, me, def, new TilePos(x, y)) == PlacementResult.Ok) { best = links.Count; spot = new TilePos(x, y); }
                }
            if (best > 0) { runner.Enqueue(new PlaceBuilding { Player = me, Def = def, Origin = spot }); Say("-> places " + d.buildings[def].name + " beside " + best); }
            else if (refused.Add("beside " + id)) Say("   NO GOLD TILES for " + id);
        }

        // What the glowing Build button and the next-step line ask for, done as a click would.
        void Follow(Match m, int me)
        {
            var s = m.State; var d = m.Defs;
            if (BuildBoard.BuildOf(s, me) < 0)
            {
                for (int i = 0; i < BuildBoard.Rules(d).builds.Count; i++) if (BuildBoard.Offers(s, d, me, i)) { runner.Enqueue(new PickBuild { Player = me, Build = i }); Say("-> picks build " + BuildBoard.Rules(d).builds[i].name); break; }
                return;
            }
            for (int at = 0; at < 2; at++) if (BuildBoard.CanPickBranch(s, d, me, at)) { runner.Enqueue(new PickBranch { Player = me, Step = at, Option = 0 }); Say("-> picks branch " + at); }
            for (int i = 0; i < BuildBoard.Rules(d).perks.Count; i++) if (BuildBoard.CanPickPerk(s, d, me, i)) { runner.Enqueue(new PickPerk { Player = me, Perk = i }); Say("-> picks perk " + i); break; }
            // As the lesson says: a Depot beside every far camp; and out of food, the next field.
            foreach (var b in s.Buildings)
            {
                if (b.Owner != me || !b.Complete || b.Hp <= 0 || !Gathering.IsCamp(d, b.Def) || Land.YieldPercent(s, d, b) < 100) continue;
                var drop = Gathering.Dropoff(s, d, me, Gathering.Centre(d, b));
                if (drop == null || Geo.DistSq(Gathering.Centre(d, b), Gathering.Centre(d, drop)) < 144L * Geo.Tile * Geo.Tile) continue;
                PutAt(m, me, d.gather.depot, b.Origin); break;
            }
            if (s.Players[me].Food < 1000 && s.Players[me].Population > 0) Put(m, me, "homestead", true);
            var step = StreamStep.For(s, d, me);
            if (step.Kind == StepKind.None || step.Saving) return;
            Say("-> " + step.Kind + " " + step.Button + " (" + step.Text + ")");
            if (step.Kind == StepKind.Build)
            {
                // A Generator goes beside what waits for it, as its power circle shows.
                var cold = s.Buildings.Find(b => b.Owner == me && d.buildings[b.Def].requiresPower && !b.Powered);
                if (Gathering.IsCamp(d, step.Subject) && s.Buildings.Exists(b => b.Owner == me && b.Def == step.Subject)) { Put(m, me, d.buildings[step.Subject].id, true); return; }
                if (d.buildings[step.Subject].id == d.gather.depot) return; // it is put by the camp, above
                var near = d.buildings[step.Subject].powerRadius > 0 && cold != null ? cold.Origin : s.Map.TownHalls[me];
                if (TownForeman.FirstSite(s, d, me, step.Subject, near, 2, 30, out var at)) runner.Enqueue(new PlaceBuilding { Player = me, Def = step.Subject, Origin = at });
                else Say("   no room for " + step.Button);
            }
            else if (step.Kind == StepKind.Staff) runner.Enqueue(new AutoWorkers { Player = me, BuildingId = step.Subject });
            else if (step.Kind == StepKind.Level) runner.Enqueue(new BuyLevel { Player = me, BuildingId = step.Subject });
            else if (step.Kind == StepKind.Hall) runner.Enqueue(new BuyHallTier { Player = me });
            else if (step.Kind == StepKind.Buy) for (int i = 0; i < step.Subject; i++) runner.Enqueue(new Trade { Player = me, MarketId = MarketSystem.FirstMarket(s, d, me).Id, Give = Resource.Gold, Get = Resource.Wood });
            else if (step.Kind == StepKind.All) runner.Enqueue(new SendAll { Player = me, Lane = step.Subject });
        }

        void Status(Match m, int me)
        {
            File.WriteAllText(Path.Combine(folder, TestContext.CurrentContext.Test.MethodName + ".txt"), log.ToString()); // a run cut short leaves this much
            var s = m.State; var ev = MatchEvents.Current; int them = 1 - me;
            string Side(int p)
            {
                int soldiers = s.Units.Count(u => u.Owner == p && !u.IsHero && u.Hp > 0);
                var hall = s.Buildings.Find(b => b.Owner == p && m.Defs.buildings[b.Def].id == AgeOfVillages.Sim.Placement.TownHallId);
                return "pop " + s.Players[p].Population + "/" + s.Players[p].PopulationCap + " food " + s.Players[p].Food / 1000 + " wood " + s.Players[p].Wood / 1000 + " gold " + s.Players[p].Gold / 1000 + " buildings " + s.Buildings.Count(b => b.Owner == p)
                    + " soldiers " + soldiers + " tier " + TownTech.HallTier(s, p) + " kills " + (ev != null ? ev.Kills(p) : 0) + " towers " + (ev != null ? ev.TowersStanding(p) : 0) + " hall " + (hall != null ? hall.Hp : 0)
                    + " build " + BuildBoard.BuildOf(s, p) + " items " + s.Heroes.Where(h => h.Owner == p).Sum(h => h.Items.Count(i => i >= 0));
            }
            Say("## minute " + s.Tick / 600 + " | me " + Side(me) + " | them " + Side(them) + " | log lines so far " + said);
        }

        // A normal match: every control by its real key, click or button early on; then the bot plays our side and the
        // pictures come at minutes 5, 10 and 20 and at the end.
        [UnityTest, Timeout(3600000)]
        public IEnumerator Match()
        {
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            yield return OpenMenu();
            menu.NewGame();
            yield return Frames(3);
            menu.PickMap(MapLayout.Badlands);
            menu.StartMatch();
            menu = null;
            yield return MatchUp();
            var m = runner.Match; var s = m.State; var d = m.Defs; int me = runner.HumanPlayer;
            var root = doc.rootVisualElement;
            var placement = Object.FindAnyObjectByType<PlacementController>();
            var rig = Object.FindAnyObjectByType<RtsCamera>();
            var end = Object.FindAnyObjectByType<EndScreen>();
            Say("house rules: " + runner.Session.HouseRules + ", seed " + runner.Session.Seed);
            yield return Frames(60);
            Words("match start", root);
            Hovers("match start", root);
            yield return Shot("match-00-start");
            Listen();

            // Each tab of the build bar: every button and its hover text.
            for (int t = 0; t < 5; t++)
            {
                yield return Key(UnityEngine.InputSystem.Key.F1 + t);
                yield return Frames(5);
                Hovers("build tab " + (t + 1), root.Q("build-dock"));
                yield return Shot("match-01-tab" + (t + 1), 1366, 768);
            }
            yield return Key(UnityEngine.InputSystem.Key.F1);

            // The board by its button, Esc closes it.
            Click(root.Q<Button>(BuildBoardHud.ButtonName)); yield return Frames(5);
            Say("Build button opens the board: " + BuildBoardHud.Open);
            Words("build board", root.Q(BuildBoardHud.WindowName));
            yield return Shot("match-02-buildboard");
            yield return Key(UnityEngine.InputSystem.Key.Escape);
            Say("Esc closes it: " + !BuildBoardHud.Open + ", pause menu stays away: " + !end.MenuOpen);

            // Placing with the mouse: the ghost, a refusal, Esc, then a real one.
            var hall = WorldSpace.FromMilli(Geo.TileCenter(s.Map.TownHalls[me]));
            int sheriff = DefIndex.Building(d, "sheriff");
            rig.LookAt(hall, 26f); yield return Frames(10);
            hud.BuildBar.Reveal(sheriff); placement.Begin(sheriff);
            yield return MouseTo(OnScreen(hall), 0); yield return Frames(5);
            Say("ghost over the hall: " + placement.Result);
            Words("refused spot", root.Q("placement-reason"));
            yield return Shot("match-03-refused", 1366, 768);
            yield return ClickAt(OnScreen(hall));
            Listen();
            Say("still placing after a refused click: " + placement.Active);
            yield return Key(UnityEngine.InputSystem.Key.Escape);
            Say("Esc stops placing: " + !placement.Active + ", pause menu stays away: " + !end.MenuOpen);
            TownForeman.FirstSite(s, d, me, sheriff, s.Map.TownHalls[me], 3, 30, out var site);
            var siteAt = WorldSpace.FootprintCenter(site, 2, 2);
            rig.LookAt(siteAt, 26f); yield return Frames(10);
            placement.Begin(sheriff);
            yield return MouseTo(OnScreen(siteAt), 0); yield return Frames(5);
            yield return Shot("match-03-ghost", 1366, 768);
            yield return ClickAt(OnScreen(siteAt));
            yield return SimWait.Ticks(runner, 3);
            var first = s.Buildings.Find(b => b.Owner == me && b.Def == sheriff);
            Say("a click placed it: " + (first != null));
            if (first != null)
            {
                yield return ClickAt(OnScreen(WorldSpace.FootprintCenter(first.Origin, 2, 2)));
                yield return Frames(20);
                Say("a click selects the site: " + (placement.SelectedBuildingId == first.Id));
                Words("site card", root.Q("info-card")); Hovers("site card", root.Q("info-card"));
                yield return Shot("match-04-site");
                yield return Key(UnityEngine.InputSystem.Key.Escape);
                Say("Esc drops the selection: " + (placement.SelectedBuildingId == 0));
            }
            Click(root.Q<Button>("trail-all-1")); // greyed: nothing sends yet

            // Minute 1, then a town big enough to try the rest on.
            runner.DebugBotPlaysHuman = true;
            Time.maximumDeltaTime = 0.5f; Time.timeScale = 8f;
            yield return Until(600, me); yield return Shot("match-05-minute1"); Words("minute 1", root);
            yield return Until(3000, me); yield return Shot("match-06-minute5"); Words("minute 5", root);
            Time.timeScale = 1f;
            runner.DebugBotPlaysHuman = false;

            yield return Controls(m, me, root, placement, rig, end);

            s = runner.Match.State;
            runner.DebugBotPlaysHuman = true;
            Time.timeScale = 8f;
            yield return Until(6000, me); yield return Shot("match-20-minute10"); Words("minute 10", root); Hovers("minute 10", root);
            yield return Until(9200, me); yield return Shot("match-21-minute15");
            yield return Until(12000, me); yield return Shot("match-22-minute20");
            if (s.Winner == Winner.None)
            {
                Click(root.Q<Button>(BuildBoardHud.ButtonName)); yield return Frames(5); yield return Shot("match-23-buildboard-late"); BuildBoardHud.SetOpen(false);
                var shop = ShopSystem.BuildingOf(s, me);
                if (shop != null) { placement.Select(shop.Id); yield return Frames(20); Words("shop late", root); yield return Shot("match-24-shop-late"); placement.Select(0); }
            }
            yield return Until(24000, me);
            Say("winner " + s.Winner + ", lines " + said);
            Time.timeScale = 1f;
            yield return new WaitForSecondsRealtime(3.5f); // a Town Hall is seen to fall first
            yield return Frames(90);
            Words("end", root);
            yield return Shot("match-30-end");
            Click(root.Q<Button>("end-play-again"));
            yield return Frames(30);
            Say("Play again: tick " + runner.Match.State.Tick + ", winner " + runner.Match.State.Winner);
        }

        IEnumerator Until(int tick, int me)
        {
            var m = runner.Match; // a loaded save is a new match
            int minute = m.State.Tick / 600;
            while (m.State.Winner == Winner.None && m.State.Tick < tick)
            {
                yield return null;
                Listen();
                if (m.State.Tick / 600 != minute) { minute = m.State.Tick / 600; Status(m, me); }
            }
        }

        IEnumerator Controls(Match m, int me, VisualElement root, PlacementController placement, RtsCamera rig, EndScreen end)
        {
            var s = m.State; var d = m.Defs;
            // One of every kind we own: its card, its hover texts.
            var kinds = new HashSet<int>();
            var hall = WorldSpace.FromMilli(Geo.TileCenter(s.Map.TownHalls[me]));
            foreach (var b in s.Buildings.ToList())
            {
                if (b.Owner != me || !b.Complete || !kinds.Add(b.Def)) continue;
                placement.Select(b.Id); yield return Frames(15);
                string id = d.buildings[b.Def].id;
                Words("card " + id, root.Q("hud")?.Q("info-card") ?? root); Hovers("card " + id, root.Q("info-card"));
                rig.LookAt(WorldSpace.FootprintCenter(b.Origin, 2, 2), 24f); yield return Frames(5);
                yield return Shot("card-" + id, 1366, 768);
            }
            placement.Select(0);
            // The enemy's hall and a tower of theirs, seen or not.
            var mine = StreamOrders.SoldierBuildings(s, me);
            rig.LookAt(hall, 34f); yield return Frames(10);
            // A box over the town.
            yield return MouseTo(new Vector2(UnityEngine.Screen.width * 0.25f, UnityEngine.Screen.height * 0.85f), 0);
            yield return MouseTo(new Vector2(UnityEngine.Screen.width * 0.25f, UnityEngine.Screen.height * 0.85f), 1);
            yield return MouseTo(new Vector2(UnityEngine.Screen.width * 0.5f, UnityEngine.Screen.height * 0.5f), 1);
            Say("a drag draws a box: " + placement.Boxing);
            yield return MouseTo(new Vector2(UnityEngine.Screen.width * 0.65f, UnityEngine.Screen.height * 0.35f), 1);
            yield return MouseTo(new Vector2(UnityEngine.Screen.width * 0.65f, UnityEngine.Screen.height * 0.35f), 0);
            yield return Frames(10);
            Say("the box took " + placement.Group.Count + " buildings");
            Words("group card", root.Q("info-card")); Hovers("group card", root.Q("info-card"));
            yield return Shot("match-10-group");
            yield return Key(UnityEngine.InputSystem.Key.Escape);
            Say("Esc drops the group: " + (placement.Group.Count == 0 && placement.SelectedBuildingId == 0));
            // A double click.
            if (mine.Count > 0)
            {
                var b = s.Buildings.Find(x => x.Id == mine[0]);
                var at = WorldSpace.FootprintCenter(b.Origin, 2, 2);
                rig.LookAt(at, 26f); yield return Frames(10);
                yield return ClickAt(OnScreen(at)); yield return MouseTo(OnScreen(at), 1); yield return MouseTo(OnScreen(at), 0);
                yield return Frames(5);
                Say("a double click on " + d.buildings[b.Def].name + ": group " + placement.Group.Count + ", of that kind " + s.Buildings.Count(x => x.Owner == me && x.Def == b.Def));
                // Demolish, asked twice, and Esc.
                placement.Select(mine[mine.Count - 1]); yield return Frames(10);
                yield return Key(UnityEngine.InputSystem.Key.Delete); yield return Frames(10);
                Listen();
                Words("after Delete once", root.Q("info-card"));
                yield return Shot("match-11-demolish", 1366, 768);
                placement.Select(0);
            }
            // The trails.
            foreach (int l in new[] { 0, 1, 2, 3 })
            {
                Click(root.Q<Button>("trail-all-" + l)); yield return SimWait.Ticks(runner, 8);
                Say("trail button " + l + ": all on " + StreamOrders.SharedLane(s, mine) + ", lit " + root.Q<Button>("trail-all-" + l).ClassListContains("current"));
            }
            // The panels by their keys, each closed by Esc.
            yield return Key(UnityEngine.InputSystem.Key.B); yield return Frames(15);
            Say("B opens the town board: " + StreamBoard.Open);
            Words("town board", root.Q(StreamBoard.WindowName)); Hovers("town board", root.Q(StreamBoard.WindowName));
            yield return Shot("match-12-townboard");
            Click(root.Q<Button>("board-tab-military")); yield return Frames(15);
            Words("town board, military", root.Q(StreamBoard.WindowName)); Hovers("town board, military", root.Q(StreamBoard.WindowName));
            yield return Shot("match-13-townboard-upgrades", 1366, 768);
            yield return Key(UnityEngine.InputSystem.Key.Escape);
            Say("Esc closes it: " + !StreamBoard.Open + ", pause menu stays away: " + !end.MenuOpen);
            if (end.MenuOpen) end.Resume();
            StreamBoard.SetOpen(false);
            yield return Key(UnityEngine.InputSystem.Key.G); yield return Frames(20);
            Say("G opens the shop: " + hud.State.ShopOpen);
            Words("shop", root); Hovers("shop", root.Q("shop-panel"));
            yield return Shot("match-14-shop");
            yield return Key(UnityEngine.InputSystem.Key.Escape);
            Say("Esc closes it: " + !hud.State.ShopOpen + ", pause menu stays away: " + !end.MenuOpen);
            yield return Key(UnityEngine.InputSystem.Key.I); yield return Frames(20);
            Words("advanced stats", root.Q("stats-board") ?? root);
            yield return Shot("match-15-stats");
            yield return Key(UnityEngine.InputSystem.Key.Escape);
            Say("pause menu stays away: " + !end.MenuOpen);
            hud.State.ForceScoreboard = true; yield return Frames(20);
            Words("scoreboard", root.Q("scoreboard") ?? root);
            yield return Shot("match-16-scoreboard");
            hud.State.ForceScoreboard = false; yield return Frames(5);
            // A hero's card.
            var tile = root.Q("roster-tile-0");
            if (tile != null)
            {
                Hovers("hero squares", root.Q("team-column"));
                if (tile is Button tb) Click(tb); else { using (var e = ClickEvent.GetPooled()) { e.target = tile; tile.SendEvent(e); } }
                yield return Frames(20);
                Say("a click on a hero opens its card: " + hud.State.HeroOpen);
                Words("hero card", root.Q("hero-panel") ?? root);
                yield return Shot("match-17-hero");
                yield return Key(UnityEngine.InputSystem.Key.Escape);
                Say("Esc closes it: " + !hud.State.HeroOpen + ", pause menu stays away: " + !end.MenuOpen);
            }
            // The keys of the old game's powers do nothing here.
            foreach (var k in new[] { UnityEngine.InputSystem.Key.Q, UnityEngine.InputSystem.Key.W, UnityEngine.InputSystem.Key.E, UnityEngine.InputSystem.Key.R, UnityEngine.InputSystem.Key.Y, UnityEngine.InputSystem.Key.H, UnityEngine.InputSystem.Key.V, UnityEngine.InputSystem.Key.F, UnityEngine.InputSystem.Key.Space, UnityEngine.InputSystem.Key.Backquote })
            {
                var from = rig.Focus; int sel = placement.SelectedBuildingId; bool folded = hud.State.BuilderCollapsed;
                yield return Key(k); yield return Frames(10); Listen();
                Say("key " + k + ": camera moved " + (rig.Focus - from).magnitude.ToString("0.0") + ", selection " + sel + " > " + placement.SelectedBuildingId + ", bar folded " + folded + " > " + hud.State.BuilderCollapsed + ", hero card " + hud.State.HeroOpen);
                if (k == UnityEngine.InputSystem.Key.Backquote) { yield return Shot("match-18-folded", 1366, 768); hud.State.SetCollapsed(false); }
            }
            hud.State.SetHero(false); placement.Select(0);
            // Pause, its settings, saving, loading.
            yield return Key(UnityEngine.InputSystem.Key.Escape); yield return Frames(10);
            if (!end.MenuOpen) { yield return Key(UnityEngine.InputSystem.Key.Escape); yield return Frames(10); Say("Esc had to be pressed twice"); }
            Say("Esc pauses: " + end.MenuOpen + " " + runner.Paused);
            Words("pause", root.Q("pause-menu"));
            yield return Shot("match-19-pause");
            end.ShowSettings(); yield return Frames(10);
            Words("pause settings", root.Q("pause-menu"));
            yield return Shot("match-19-pause-settings");
            end.Resume();
            int at0 = s.Tick; ulong sum = m.Checksum();
            yield return Key(UnityEngine.InputSystem.Key.F5); yield return Frames(20);
            Say("F5: " + end.NoticeText);
            yield return SimWait.Ticks(runner, 30);
            yield return Key(UnityEngine.InputSystem.Key.F9);
            float giveUp = Time.realtimeSinceStartup + 60f;
            while (runner.IsLoading && Time.realtimeSinceStartup < giveUp) yield return null;
            yield return Frames(10);
            Say("F9: " + end.NoticeText + ", saved near tick " + at0 + ", now " + runner.Match.State.Tick + ", same match object " + ReferenceEquals(m, runner.Match) + ", build kept " + BuildBoard.BuildOf(runner.Match.State, me));
            yield return Shot("match-19-loaded", 1366, 768);
        }
    }
}
