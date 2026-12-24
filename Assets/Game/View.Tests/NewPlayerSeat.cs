#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using AgeOfVillages.Sim;
using AgeOfVillages.View.Cine;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Button = UnityEngine.UIElements.Button;
using Key = UnityEngine.InputSystem.Key;
using MouseButton = UnityEngine.InputSystem.LowLevel.MouseButton;
using Object = UnityEngine.Object;

namespace AgeOfVillages.View.Tests
{
    /// <summary>
    /// The player's seat: somebody who has never seen the game plays the real one from the title screen on. They get a
    /// picture and answer with mouse and keys, through files (Tools/new-player-seat.sh says how). The game stands still
    /// while they think. What the researchers want to know goes to log/, never to the player.
    /// Skipped unless AOV_SEAT=&lt;folder&gt; is set.
    /// </summary>
    public class NewPlayerSeat
    {
        const int W = 1366, H = 768;
        const float Beat = 0.07f, AfterAct = 1f, AfterOrder = 3f, MostWait = 60f; // seconds of play
        const double IdleMinutes = 40, MostMinutes = 225; // the script stops Unity after four hours: be done before
        const string SeatName = " (new player's seat)";

        [Serializable] class Act { public float[] click, rightclick, doubleclick, drag, hover; public float scroll, seconds, wait; public string key, hold, with; }
        [Serializable] class Order { public Act[] @do; public bool end, restart; }

        [Serializable] class Side { public int people, room, food, wood, gold, hall, soldiers, soldiersSent, towers; public List<string> buildings = new List<string>(), items = new List<string>(); }
        [Serializable] class Done { public string act, under, button; public bool greyed, reacted; public List<string> changed; }
        [Serializable] class Note
        {
            public int order, player; public string screen, clock, card, result; public float minute;
            public List<Done> did;
            public Side me = new Side(), them = new Side();
            public List<string> picks = new List<string>(), orders = new List<string>(), tips, log;
        }

        // Buttons that lead out of the game. They are not pressed; the player is told what a person would see happen.
        const string Closed = "The game closed itself. It has been started again.", Web = "A page opened outside the game, in the web browser. It has been closed again.";
        static readonly Dictionary<string, string> Outside = new Dictionary<string, string>
        {
            { "menu-quit", Closed }, { "end-quit", Closed }, { "menu-bug", Web }, { "pause-bug", Web }, { "pause-sendlog", Web }, { "end-sendlog", Web }, { "menu-update-go", Web },
        };

        string folder, rootBefore, productBefore, wentOut;
        DateTime started, asked;
        Order next;
        int player, orderNo;
        Vector2 pointer; // from the top left, as in the picture
        Mouse mouse;
        Keyboard keys;
        RenderTexture screen, ground;
        PanelSettings panelSettings;
        VisualElement root; // of the panel all screens share
        VisualElement row; // the clicked button's, and its look before the click
        string rowLook;
        MatchRunner runner;
        List<string> said, tips;
        readonly List<string> tell = new List<string>();
        readonly List<Done> did = new List<Done>();
        readonly HashSet<object> heard = new HashSet<object>();
        readonly HashSet<int>[] sent = { new HashSet<int>(), new HashSet<int>() };
        InputSettings.BackgroundBehavior keptBackground;
        InputSettings.EditorInputBehaviorInPlayMode keptEditor;

        // ---------------- The seat ----------------

        [UnityTest, Timeout(5 * 3600 * 1000)]
        public IEnumerator Play()
        {
            yield return NewPlayer();
            yield return Pass(AfterOrder);
            Assert.AreEqual(new Vector2Int(W, H), new Vector2Int(UnityEngine.Screen.width, UnityEngine.Screen.height), "the game's screen is as large as the picture");
            Answer();
            while (true)
            {
                orderNo++;
                did.Clear(); tell.Clear();
                next = null; asked = DateTime.UtcNow;
                float before = Time.unscaledTime;
                EditorApplication.update += Wait;
                EditorApplication.isPaused = true;
                yield return null;
                HoldOffers(Time.unscaledTime - before);
                if (next == null) { Write("out/closed.txt", "Nobody played for a long time: the game is closed.\n"); yield break; }
                if (next.restart) yield return NewPlayer();
                foreach (var a in next.@do ?? new Act[0]) yield return Do(a);
                yield return Pass(AfterOrder);
                Answer();
                if (next.end) yield break;
            }
        }

        // While the game is paused, as by the editor's pause button: no frame is drawn and no tick passes. Goes on with the
        // next command, or without one when nobody is there any more.
        void Wait()
        {
            Thread.Sleep(50);
            string path = Path.Combine(folder, "in", orderNo.ToString("000") + ".json");
            if (File.Exists(path))
            {
                try { next = JsonUtility.FromJson<Order>(File.ReadAllText(path)); }
                catch (ArgumentException) { }
                // Unreadable: half written, or wrong for good.
                if (next == null && (DateTime.UtcNow - File.GetLastWriteTimeUtc(path)).TotalSeconds > 3) { next = new Order(); tell.Add("Your command could not be read."); }
            }
            if (next == null && (DateTime.UtcNow - asked).TotalMinutes < IdleMinutes && (DateTime.UtcNow - started).TotalMinutes < MostMinutes) return;
            EditorApplication.update -= Wait;
            EditorApplication.isPaused = false;
        }

        // One clock (Time.unscaledTime) runs on through a pause. What it counts away are notices already in the player's
        // picture, but for the Watch cards, which take a click for twelve seconds: those are held.
        static void HoldOffers(float seconds)
        {
            if (CineMoments.Current == null) return;
            foreach (var a in (CineAlert[])typeof(CineMoments).GetField("pool", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(CineMoments.Current)) if (a != null) a.Born += seconds;
        }

        // The title screen as somebody sees it who starts the game for the first time.
        IEnumerator NewPlayer()
        {
            yield return SceneManager.LoadSceneAsync(MatchLaunch.MenuScene); // the last player's match is gone
            player++;
            PlayerPrefs.DeleteAll();
            SaveSlots.RootOverride = Path.Combine(folder, "player-" + player);
            if (AudiologPlayer.Instance != null) Object.Destroy(AudiologPlayer.Instance.gameObject);
            foreach (var t in new[] { typeof(MatchLaunch), typeof(SkirmishSetup), typeof(CampaignBattle), typeof(Banners), typeof(FactionPicker), typeof(LanGame), typeof(GuideHud), typeof(AdvancedStats), typeof(AudiologPlayer), typeof(GroundMarks), typeof(SoundSettings), typeof(BuildBoardHud) })
                t.GetMethod("ResetStatics", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
            StreamBoard.SetOpen(false);
            MatchWiring.OldGame = false; // as the app ships
            GraphicsQuality.Set(GraphicsQuality.Level.Medium);
            said = new List<string>(); tips = new List<string>(); heard.Clear(); sent[0].Clear(); sent[1].Clear();
            yield return SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return Point(new Vector2(W * 0.5f, H * 0.5f));
        }

        IEnumerator Do(Act a)
        {
            var done = new Done();
            var was = Look();
            row = null; wentOut = null;
            if (!string.IsNullOrEmpty(a.with)) Press(a.with, true);
            float after = AfterAct;
            if (Has(a.click, 2)) { done.act = "click " + Said(a.click); yield return Click(done, At(a.click, 0), MouseButton.Left, 1); }
            else if (Has(a.rightclick, 2)) { done.act = "right click " + Said(a.rightclick); yield return Click(done, At(a.rightclick, 0), MouseButton.Right, 1); }
            else if (Has(a.doubleclick, 2)) { done.act = "double click " + Said(a.doubleclick); yield return Click(done, At(a.doubleclick, 0), MouseButton.Left, 2); }
            else if (Has(a.drag, 4)) { done.act = "drag " + Said(a.drag); yield return Drag(done, At(a.drag, 0), At(a.drag, 2)); }
            else if (Has(a.hover, 2)) { done.act = "hover " + Said(a.hover); yield return Point(At(a.hover, 0)); Under(done); }
            else if (a.scroll != 0f) { done.act = "scroll " + a.scroll; Under(done); yield return Scroll(a.scroll); }
            else if (!string.IsNullOrEmpty(a.key)) { done.act = "key " + a.key; yield return Hold(a.key, Beat); }
            else if (!string.IsNullOrEmpty(a.hold)) { done.act = "hold " + a.hold + " " + a.seconds + " s"; yield return Hold(a.hold, Mathf.Clamp(a.seconds, Beat, MostWait)); }
            else if (a.wait > 0f) { done.act = "wait " + a.wait; yield return Pass(Mathf.Min(a.wait, MostWait)); after = 0f; }
            else { done.act = "not understood"; tell.Add("One of your actions was not understood."); }
            if (!string.IsNullOrEmpty(a.with)) { done.act += " with " + a.with; Press(a.with, false); }
            yield return Pass(after);
            done.changed = Changed(was, Look());
            if (row != null && (row.panel == null || LookOf(row) != rowLook)) done.changed.Add("the look of the button or its row");
            done.reacted = wentOut != null || done.changed.Count > 0;
            did.Add(done);
            if (wentOut == null) yield break;
            tell.Add(wentOut);
            if (wentOut == Closed) { yield return SceneManager.LoadSceneAsync(MatchLaunch.MenuScene); yield return Pass(AfterAct); }
        }

        static bool Has(float[] p, int n) { return p != null && p.Length >= n; }
        static string Said(float[] p) { return string.Join(",", p); }
        static Vector2 At(float[] p, int i) { return new Vector2(Mathf.Clamp(p[i], 0f, W - 1), Mathf.Clamp(p[i + 1], 0f, H - 1)); }

        // Lets the game run.
        IEnumerator Pass(float seconds) { for (float until = Time.time + seconds; Time.time < until;) { yield return null; Listen(); } }

        // ---------------- Hands ----------------

        void Send(MouseButton? down = null, float scroll = 0f)
        {
            var state = new MouseState { position = new Vector2(pointer.x, H - pointer.y), scroll = new Vector2(0f, scroll) };
            InputSystem.QueueStateEvent(mouse, down.HasValue ? state.WithButton(down.Value) : state);
        }

        IEnumerator Point(Vector2 at) { pointer = at; Send(); yield return Pass(Beat); }

        IEnumerator Click(Done done, Vector2 at, MouseButton button, int times)
        {
            yield return Point(at);
            Under(done);
            for (int i = 0; i < times; i++) { Send(button); yield return Pass(Beat); Send(); yield return Pass(Beat); }
        }

        IEnumerator Drag(Done done, Vector2 from, Vector2 to)
        {
            yield return Point(from);
            Under(done);
            for (int i = 0; i <= 10; i++) { pointer = Vector2.Lerp(from, to, i / 10f); Send(MouseButton.Left); yield return Pass(Beat); }
            Send(); yield return Pass(Beat);
        }

        // Notches of the wheel; up, away from the hand, is positive.
        IEnumerator Scroll(float notches)
        {
            for (int i = 0; i < Mathf.Clamp(Mathf.RoundToInt(Mathf.Abs(notches)), 1, 30); i++) { Send(null, Mathf.Sign(notches)); yield return Pass(Beat); }
        }

        IEnumerator Hold(string name, float seconds)
        {
            var menu = Object.FindAnyObjectByType<MainMenu>();
            var ring = menu != null && menu.Nav != null && menu.Nav.Current != null ? menu.Nav.Current.name : "";
            var list = KeysOf(name);
            if ((list.Contains(Key.Enter) || list.Contains(Key.Space)) && Outside.TryGetValue(ring, out wentOut)) yield break;
            Press(name, true); yield return Pass(seconds);
            Press(name, false); yield return Pass(Beat);
        }

        void Press(string name, bool down)
        {
            var list = KeysOf(name);
            if (list.Length == 0 && down) tell.Add("There is no key called \"" + name + "\".");
            keys.MakeCurrent();
            InputSystem.QueueStateEvent(keys, down ? new KeyboardState(list) : new KeyboardState());
            if (down) Type(name.ToLowerInvariant());
        }

        // Into the text field being written in: its letters come from the system, not from the simulated keyboard.
        void Type(string name)
        {
            if (!(root.panel.focusController.focusedElement is TextField field) || !(field.textEdition is VisualElement into)) return;
            string last = name.Substring(name.LastIndexOf('+') + 1).Trim();
            char letter = last == "space" ? ' ' : last.Length != 1 ? '\0' : name.StartsWith("shift") ? char.ToUpperInvariant(last[0]) : last[0];
            var code = last == "backspace" ? KeyCode.Backspace : last == "delete" ? KeyCode.Delete : KeyCode.None;
            if (letter == '\0' && code == KeyCode.None) return;
            using (var e = KeyDownEvent.GetPooled(letter, code, EventModifiers.None)) { e.target = into; into.SendEvent(e); }
        }

        static readonly Dictionary<string, Key> Names = new Dictionary<string, Key>
        {
            { "esc", Key.Escape }, { "return", Key.Enter }, { "up", Key.UpArrow }, { "down", Key.DownArrow }, { "left", Key.LeftArrow }, { "right", Key.RightArrow },
            { "shift", Key.LeftShift }, { "ctrl", Key.LeftCtrl }, { "alt", Key.LeftAlt }, { "`", Key.Backquote }, { "-", Key.Minus }, { "=", Key.Equals },
        };

        // "b", "7", "f1", "esc", "shift+tab".
        static Key[] KeysOf(string name)
        {
            var list = new List<Key>();
            foreach (var part in name.ToLowerInvariant().Split('+').Select(p => p.Trim()))
            {
                if (Names.TryGetValue(part, out var k)) list.Add(k);
                else if (part.All(char.IsDigit) ? part.Length == 1 && Enum.TryParse("Digit" + part, out k) : Enum.TryParse(part, true, out k)) list.Add(k); // a bare number would be read as a place in the list of keys
            }
            return list.ToArray();
        }

        // ---------------- Eyes ----------------

        // The researchers' note, the picture, and last the lines that say it is there.
        void Answer()
        {
            string name = orderNo.ToString("000");
            Write("log/" + name + ".json", JsonUtility.ToJson(Describe(), true));
            var cam = Camera.main;
            if (cam != null) { cam.targetTexture = ground; cam.Render(); cam.targetTexture = null; }
            var under = Read(ground); var top = Read(screen);
            var a = under.GetPixels32(); var b = top.GetPixels32();
            for (int i = 0; i < a.Length; i++)
            {
                float k = 1f - b[i].a / 255f;
                b[i] = new Color32((byte)Mathf.Min(255f, b[i].r + a[i].r * k), (byte)Mathf.Min(255f, b[i].g + a[i].g * k), (byte)Mathf.Min(255f, b[i].b + a[i].b * k), 255);
            }
            DrawPointer(b);
            top.SetPixels32(b);
            File.WriteAllBytes(Path.Combine(folder, "out", name + ".png"), top.EncodeToPNG());
            Object.Destroy(under); Object.Destroy(top);
            if (runner != null && runner.Match.State.Winner != Winner.None) tell.Add("match over");
            Write("out/" + name + ".txt", "The picture is ready.\n" + string.Concat(tell.Select(t => t + "\n")));
        }

        // Whole or not at all: whoever waits for the file never reads half of it.
        void Write(string name, string text)
        {
            string path = Path.Combine(folder, name);
            File.WriteAllText(path + ".part", text);
            File.Move(path + ".part", path);
        }

        static Texture2D Read(RenderTexture from)
        {
            var before = RenderTexture.active;
            RenderTexture.active = from;
            var t = new Texture2D(W, H, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            RenderTexture.active = before;
            return t;
        }

        // A batch picture has no mouse pointer of its own. The arrow's tip is the pixel a click lands on.
        static readonly string[] Arrow =
        {
            "#", "##", "#.#", "#..#", "#...#", "#....#", "#.....#", "#......#", "#.......#", "#........#", "#.........#", "#..........#", "#......#####",
            "#...#..#", "#..##..#", "#.#  #..#", "##   #..#", "#     #..#", "      #..#", "       ##",
        };

        void DrawPointer(Color32[] pixels)
        {
            for (int down = 0; down < Arrow.Length; down++)
                for (int right = 0; right < Arrow[down].Length; right++)
                {
                    int x = (int)pointer.x + right, y = (int)pointer.y + down;
                    if (Arrow[down][right] != ' ' && x < W && y < H) pixels[(H - 1 - y) * W + x] = Arrow[down][right] == '#' ? new Color32(0, 0, 0, 255) : new Color32(255, 255, 255, 255);
                }
        }

        // ---------------- The researchers' note ----------------

        // Every frame: what a new scene needs from us, and the lines, tips and soldiers that came.
        void Listen()
        {
            var doc = Object.FindAnyObjectByType<UIDocument>();
            var panel = doc != null && doc.rootVisualElement != null ? doc.rootVisualElement.panel : null;
            if (panel != null && panel.visualTree != root)
            {
                root = panel.visualTree;
                root.RegisterCallback<PointerDownEvent>(StayInside, TrickleDown.TrickleDown);
                root.RegisterCallback<PointerUpEvent>(StayInside, TrickleDown.TrickleDown);
                panelSettings = doc.panelSettings;
                panelSettings.targetTexture = screen; panelSettings.clearColor = true; panelSettings.colorClearValue = Color.clear;
                panelSettings.SetScreenToPanelSpaceFunction(p => p); // clicks go on as if it were drawn on the screen
            }
            var rig = Object.FindAnyObjectByType<RtsCamera>();
            if (rig != null) rig.EdgePanUnfocused = true; // no window has the focus in a batch run
            // The opening scene and the recordings start by themselves, as in the app.
            CineSettings.ForceAuto = CineSettings.Current != CineSettings.Mode.Off;
            AudiologPlayer.ForceAuto = Audiologs.On;
            runner = Object.FindAnyObjectByType<MatchRunner>();
            if (runner == null) return;
            foreach (var u in runner.Match.State.Units) if (!u.IsHero && (u.Owner == 0 || u.Owner == 1)) sent[u.Owner].Add(u.Id);
            if (GuideHud.Now != null && !tips.Contains(GuideHud.Now)) tips.Add(GuideHud.Now);
            if (EventFeed.Current == null) return;
            foreach (var l in (IEnumerable)typeof(EventFeed).GetField("lines", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(EventFeed.Current))
                if (heard.Add(l)) said.Add(Clock(runner.Match.State.Tick) + " [" + l.GetType().GetField("Kind").GetValue(l) + "] " + l.GetType().GetField("Text").GetValue(l));
        }

        void StayInside(EventBase e)
        {
            var b = ButtonOf(e.target as VisualElement);
            if (b == null || b.name == null || !Outside.TryGetValue(b.name, out var what)) return;
            wentOut = what;
            e.StopImmediatePropagation();
        }

        static Button ButtonOf(VisualElement e) { return e == null ? null : e as Button ?? e.GetFirstAncestorOfType<Button>(); }

        static string Clock(int tick) { return tick / 600 + ":" + (tick / 10 % 60).ToString("00"); }

        // What lies under the pointer.
        void Under(Done done)
        {
            var e = root.panel.Pick(RuntimePanelUtils.ScreenToPanel(root.panel, pointer));
            var b = ButtonOf(e);
            if (b != null) { done.button = b.name + " \"" + Words(b) + "\""; done.greyed = !b.enabledInHierarchy; row = b.parent; rowLook = LookOf(row); }
            if (e != null)
            {
                while (e.parent != null && string.IsNullOrEmpty(e.name)) e = e.parent;
                done.under = e.name;
                return;
            }
            var placement = Object.FindAnyObjectByType<PlacementController>();
            if (placement == null || !placement.PointerGround(out var at)) { done.under = "nothing"; return; }
            int id = placement.BuildingUnderPointer();
            done.under = (id != 0 ? NameOf(id) + " on " : "") + "the ground at " + (int)at.x + "," + (int)at.z;
        }

        string NameOf(int building)
        {
            var b = runner.Match.State.Buildings.Find(x => x.Id == building);
            return b == null ? "nothing" : (b.Owner == runner.HumanPlayer ? "my " : "their ") + runner.Match.Defs.buildings[b.Def].name;
        }

        static string LookOf(VisualElement e) { return string.Join("|", e.Query<VisualElement>().ToList().Select(x => string.Join(" ", x.GetClasses()) + (x is TextElement t ? t.text : ""))); }

        static string Words(VisualElement e) { return string.Join(" / ", e.Query<TextElement>().ToList().Where(t => !string.IsNullOrEmpty(t.text) && Shown(t)).Select(t => t.text.Replace("\n", " "))); }

        static bool Shown(VisualElement e)
        {
            for (var p = e; p != null; p = p.hierarchy.parent) if (p.resolvedStyle.display == DisplayStyle.None) return false;
            return true;
        }

        // What an action may change: compared before and after, it says whether the game reacted.
        Dictionary<string, string> Look()
        {
            var at = new Dictionary<string, string> { { "screen", ScreenName() } };
            Named(root, "", at);
            if (runner == null) { at["words"] = Words(root); return at; } // in a match the numbers never rest
            var placement = Object.FindAnyObjectByType<PlacementController>();
            var rig = Object.FindAnyObjectByType<RtsCamera>();
            at["selected"] = placement.Group.Count > 1 ? placement.Group.Count + " buildings" : NameOf(placement.SelectedBuildingId);
            at["placing"] = placement.Active ? runner.Match.Defs.buildings[placement.Def].name : "nothing";
            at["view"] = Mathf.Round(rig.Focus.x) + "," + Mathf.Round(rig.Focus.z) + " from " + Mathf.Round(rig.Height);
            at["paused"] = runner.Paused.ToString();
            at["speed"] = runner.Speed.ToString();
            at["orders"] = runner.Session.Recorded.Count(r => r.Command.Player == runner.HumanPlayer).ToString();
            return at;
        }

        // The named parts of the screen that show, by their path; not those that come and go by themselves.
        static readonly string[] Restless = { "event-feed", "world-labels", "minimap", "resource-strip", "score-header" };
        static void Named(VisualElement e, string path, Dictionary<string, string> into)
        {
            if (e.resolvedStyle.display == DisplayStyle.None || Restless.Contains(e.name)) return;
            if (!string.IsNullOrEmpty(e.name)) into[path += "/" + e.name] = "shows";
            for (int i = 0; i < e.hierarchy.childCount; i++) Named(e.hierarchy[i], path, into);
        }

        static List<string> Changed(Dictionary<string, string> was, Dictionary<string, string> now)
        {
            var list = new List<string>();
            foreach (var k in was.Keys.Union(now.Keys))
            {
                was.TryGetValue(k, out var a); now.TryGetValue(k, out var b);
                if (a == b) continue;
                if (k == "words") { list.Add("the words on the screen"); continue; }
                int slash = k.LastIndexOf('/');
                if (slash < 0) { list.Add(k + ": " + a + " > " + b); continue; }
                // A window that opens counts once, not with everything in it.
                string parent = k.Substring(0, slash);
                if (parent == "" || (was.ContainsKey(parent) && now.ContainsKey(parent))) list.Add(k.Substring(slash + 1) + (a == null ? " opened" : " closed"));
            }
            return list;
        }

        string ScreenName()
        {
            if (CineDirector.Current != null && CineDirector.Current.Playing) return "Cutscene";
            var menu = Object.FindAnyObjectByType<MainMenu>();
            return menu != null ? "Menu: " + menu.Showing : runner != null ? "Match" : "Loading";
        }

        Note Describe()
        {
            var note = new Note { order = orderNo, player = player, screen = ScreenName(), did = did, log = said, tips = tips };
            if (HoverCard.Open) note.card = Words(HoverCard.Card);
            else if (MenuTip.Current != null && Shown(MenuTip.Current.Card)) note.card = Words(MenuTip.Current.Card);
            if (runner == null) return note;
            var s = runner.Match.State; var d = runner.Match.Defs; int me = runner.HumanPlayer;
            note.clock = Clock(s.Tick); note.minute = s.Tick / 600f;
            if (s.Winner != Winner.None) note.result = s.Winner == Winner.Draw ? "draw" : s.Winner == (me == 0 ? Winner.Player0 : Winner.Player1) ? "won" : "lost";
            Fill(note.me, s, d, me); Fill(note.them, s, d, 1 - me);
            foreach (var r in runner.Session.Recorded) if (r.Command.Player == me) note.orders.Add(Clock(r.Tick) + " " + r.Command.GetType().Name + (r.Command is PlaceBuilding p ? " " + d.buildings[p.Def].name : ""));
            if (!BuildBoard.On(s, d) || BuildBoard.BuildOf(s, me) < 0) return note;
            var rules = BuildBoard.Rules(d); var build = rules.builds[BuildBoard.BuildOf(s, me)];
            int town = BuildBoard.BranchOf(s, me, 0), boom = BuildBoard.BranchOf(s, me, 1);
            note.picks.Add("build: " + build.name);
            if (town >= 0) note.picks.Add("town: " + build.town[town].name);
            if (boom >= 0) note.picks.Add("boomtown: " + build.boomtown[boom].name);
            for (int i = 0; i < rules.perks.Count; i++) if (BuildBoard.HasPerk(s, me, i)) note.picks.Add("perk: " + rules.perks[i].name);
            return note;
        }

        void Fill(Side to, MatchState s, GameDefs d, int p)
        {
            var town = s.Players[p];
            to.people = town.Population; to.room = town.PopulationCap; to.food = town.Food / 1000; to.wood = town.Wood / 1000; to.gold = town.Gold / 1000;
            to.hall = TownTech.HallTier(s, p);
            to.soldiers = s.Units.Count(u => u.Owner == p && !u.IsHero && u.Hp > 0); to.soldiersSent = sent[p].Count;
            to.towers = MatchEvents.Current != null ? MatchEvents.Current.TowersStanding(p) : 0;
            foreach (var kind in s.Buildings.Where(b => b.Owner == p && b.Hp > 0).GroupBy(b => d.buildings[b.Def].name + (b.Complete ? "" : " (site)"))) to.buildings.Add(kind.Count() + " " + kind.Key);
            foreach (var h in s.Heroes) if (h.Owner == p) foreach (int i in h.Items) if (i >= 0) to.items.Add(d.heroes[h.Def].name + ": " + d.shop.items[i].name);
        }

        void OnLog(string text, string stack, LogType type) { if (type != LogType.Log && type != LogType.Warning && said != null) said.Add("!! " + type + ": " + text + " @ " + stack.Split('\n')[0]); }

        // ---------------- Before and after ----------------

        [SetUp]
        public void Ready()
        {
            folder = Environment.GetEnvironmentVariable("AOV_SEAT");
            if (string.IsNullOrEmpty(folder)) Assert.Ignore("the player's seat: Tools/new-player-seat.sh <folder>");
            started = DateTime.UtcNow;
            // The settings of a game by another name: this Mac's own are neither read nor written, even if the run is killed.
            productBefore = PlayerSettings.productName;
            PlayerSettings.productName = productBefore + SeatName;
            PlayerPrefs.SetInt(SeatName, 1);
            PlayerSettings.productName = productBefore;
            bool apart = !PlayerPrefs.HasKey(SeatName);
            if (!apart) PlayerPrefs.DeleteKey(SeatName);
            Assert.IsTrue(apart, "a new player needs settings of their own: this Mac's would be lost");
            PlayerSettings.productName = productBefore + SeatName;
            rootBefore = SaveSlots.RootOverride;
            SetScreenSize();
            FogOfWar.Force = null; Foreman.Force = null; CampaignMapView.Instant = false; // as the app ships, not as tests want it
            TerrainDetail.Force = GraphicsQuality.Level.Medium;
            Application.targetFrameRate = 60;
            LogAssert.ignoreFailingMessages = true;
            Application.logMessageReceived += OnLog;
            var set = InputSystem.settings;
            keptBackground = set.backgroundBehavior; keptEditor = set.editorInputBehaviorInPlayMode;
            set.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            set.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            FocusNeeded(false);
            mouse = Mouse.current ?? InputSystem.AddDevice<Mouse>(); if (!mouse.enabled) InputSystem.EnableDevice(mouse);
            keys = InputSystem.AddDevice<Keyboard>("The seat's keyboard"); if (!keys.enabled) InputSystem.EnableDevice(keys);
            screen = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32); ground = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        }

        [TearDown]
        public void PutBack()
        {
            if (screen == null) return;
            if (panelSettings != null) { panelSettings.targetTexture = null; panelSettings.clearColor = false; }
            screen.Release(); ground.Release();
            FocusNeeded(true);
            InputSystem.RemoveDevice(keys);
            InputSystem.settings.backgroundBehavior = keptBackground; InputSystem.settings.editorInputBehaviorInPlayMode = keptEditor;
            Application.logMessageReceived -= OnLog;
            LogAssert.ignoreFailingMessages = false;
            Application.targetFrameRate = -1;
            GraphicsQuality.EndPlay();
            TerrainDetail.Force = null; FogOfWar.Force = false; Foreman.Force = false; CampaignMapView.Instant = true;
            CineSettings.ForceAuto = null; AudiologPlayer.ForceAuto = null; MatchWiring.OldGame = true;
            SaveSlots.RootOverride = rootBefore;
            PlayerPrefs.DeleteAll();
            PlayerSettings.productName = productBefore;
        }

        // Other programs take the focus from a batch run, and UI Toolkit keeps every click for later while it is away.
        static void FocusNeeded(bool on)
        {
            var mode = typeof(VisualElement).Assembly.GetType("UnityEngine.UIElements.UIElementsRuntimeUtility").GetProperty("eventSystemUpdateMode", BindingFlags.NonPublic | BindingFlags.Static);
            mode.SetValue(null, Enum.Parse(mode.PropertyType, on ? "IgnoreIfAppNotFocused" : "Always"));
        }

        // A batch run's screen is 640x480, and what a picture of another size shows is not where the game thinks it is: signs
        // stand off their buildings and clicks land elsewhere. So the game view takes its own entry of the picture's size, or
        // the entry given. Returns the entry it had.
        internal static int SetScreenSize(int entry = -1)
        {
            var editor = typeof(EditorWindow).Assembly;
            var view = EditorWindow.GetWindow(editor.GetType("UnityEditor.GameView"));
            var sizes = editor.GetType("UnityEditor.GameViewSizes");
            var group = sizes.GetProperty("currentGroup").GetValue(sizes.BaseType.GetProperty("instance").GetValue(null));
            int Of(object size, string what) { return (int)size.GetType().GetProperty(what).GetValue(size); }
            int before = (int)view.GetType().GetProperty("selectedSizeIndex", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).GetValue(view);
            for (int i = (int)group.GetType().GetMethod("GetTotalCount").Invoke(group, null) - 1; i >= 0 && entry < 0; i--)
            {
                var size = group.GetType().GetMethod("GetGameViewSize").Invoke(group, new object[] { i });
                if (Of(size, "width") == W && Of(size, "height") == H) entry = i;
            }
            view.GetType().GetMethod("SizeSelectionCallback").Invoke(view, new object[] { entry, null });
            return before;
        }
    }
}
#endif
