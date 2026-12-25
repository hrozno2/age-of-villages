using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;
using Button = UnityEngine.UIElements.Button;

namespace AgeOfVillages.View.Tests
{
    /// <summary>
    /// The player of the night's matches: hands at the core screen. They press only what a player could press (shown, lit and
    /// with nothing lying over it) and put a building down with the mouse. The opening is theirs alone: a play style and a
    /// building. Then a bot runs the town and they go round and round: every window opened and closed, what the town can pay
    /// for bought, some buttons at random, and with Esc to the pause menu for a save and a load. What does not work goes to
    /// the test.
    /// </summary>
    sealed class PlayerHands
    {
        const float Patience = 30f; // seconds a window, a building or the save may take

        // Every window of the core screen: the button that opens it, the window, the button that closes it, and what is
        // pressed in it one after the other (the beginning of a name: one of the buttons that can be pressed now).
        static readonly string[][] Windows =
        {
            new[] { "build-board-button", "build-board", "build-board-close", "build-board-build-", "build-board-option-", "build-board-confirm", "build-board-perk-" },
            new[] { "board-open", "town-board", "board-close", "board-hall-up", "board-level-", "board-tab-upgrades", "board-upgrade-", "board-tab-buildings" },
            new[] { "roster-tile-1", "hero-panel", "roster-tile-1" },
            new[] { "stats-open", "stats-board", "stats-close" },
            new[] { "tool-shop", "shop-panel", "shop-close", "shop-item-", "shop-make" }, // once a Hero Shop stands
            new[] { "bargain-button", "bargain-window", "bargain-close", "bargain-card-" }, // the hags' own
        };
        const int Always = 4; // the first four are there in every match

        public int Presses { get; private set; }
        public int Loads { get; private set; }

        readonly MatchRunner runner;
        readonly Action<string> problem;
        readonly System.Random rng;
        readonly int speed;
        readonly HudController hud = UnityEngine.Object.FindAnyObjectByType<HudController>();
        readonly EndScreen end = UnityEngine.Object.FindAnyObjectByType<EndScreen>();
        readonly PlacementController placement = UnityEngine.Object.FindAnyObjectByType<PlacementController>();
        readonly RtsCamera rig = UnityEngine.Object.FindAnyObjectByType<RtsCamera>();
        readonly Dictionary<string, int> opened = new Dictionary<string, int>();
        readonly Queue<string> last = new Queue<string>();
        static Keyboard keys;

        public PlayerHands(MatchRunner runner, int seed, int speed, Action<string> problem)
        {
            this.runner = runner; this.speed = speed; this.problem = problem;
            rng = new System.Random(seed);
        }

        MatchState State { get { return runner.Match.State; } }
        int Me { get { return runner.HumanPlayer; } }
        VisualElement Root { get { return hud.Root; } }

        /// <summary>The last things pressed, for the line about something that went wrong.</summary>
        public string Last { get { return string.Join(" | ", last); } }

        public IEnumerator Play()
        {
            yield return Window(Windows[0]);
            yield return Build();
            runner.DebugBotPlaysHuman = true;
            runner.DebugSpeed = speed;
            while (State.Winner == Winner.None)
            {
                if (!runner.Fast) yield return Press("tool-speed");
                foreach (var w in Windows) yield return Window(w);
                yield return Build();
                for (int i = 0; i < 12 && State.Winner == Winner.None; i++) { PressAnything(); LookAround(); yield return new WaitForSecondsRealtime(0.5f); }
                yield return Pause();
            }
        }

        /// <summary>What the hands did in this match, and what a player does in every match but they could not.</summary>
        public string Report()
        {
            var mine = runner.Session.Recorded.Where(r => !r.AfterBots).GroupBy(r => r.Command.GetType().Name).OrderBy(g => g.Key).ToDictionary(g => g.Key, g => g.Count());
            if (!mine.ContainsKey(nameof(PickBuild))) problem("no play style was chosen by hand");
            if (!mine.ContainsKey(nameof(PlaceBuilding))) problem("no building was put down by hand");
            if (!mine.Keys.Any(k => k == nameof(BuyLevel) || k == nameof(BuyHallTier) || k == nameof(BuyUpgrade) || k == nameof(QueueCraft))) problem("nothing was bought by hand");
            for (int i = 0; i < Always; i++) if (!opened.ContainsKey(Windows[i][1])) problem(Windows[i][1] + " was never opened");
            if (Loads == 0) problem("no save was loaded");
            return Presses + " presses, orders by hand: " + string.Join(", ", mine.Select(m => m.Key + " " + m.Value)) + "; windows: " + string.Join(", ", opened.Select(o => o.Key + " " + o.Value)) + "; " + Loads + " loads";
        }

        // One window: opened, something pressed in it, closed.
        IEnumerator Window(string[] w)
        {
            if (Array.IndexOf(Windows, w) >= Always && !Lit(Find(w[0]))) yield break;
            yield return Press(w[0]);
            yield return Until(() => Stands(w[1]), w[1] + " did not open");
            if (!Stands(w[1])) yield break;
            opened.TryGetValue(w[1], out int n);
            opened[w[1]] = n + 1;
            for (int i = 3; i < w.Length && Stands(w[1]); i++)
            {
                var free = Root.Query<Button>().Where(b => b.name != null && b.name.StartsWith(w[i]) && Lit(b) && Over(b) == null).ToList();
                if (free.Count > 0) Click(free[rng.Next(free.Count)]);
                yield return new WaitForSecondsRealtime(0.3f);
            }
            if (Stands(w[1])) yield return Press(w[2]); // a bargain struck closes its window itself
            yield return Until(() => !Stands(w[1]), w[1] + " did not close");
        }

        // A building as a player puts it down: a tab of the bottom bar, a button on it, the mouse on the ground, a click.
        IEnumerator Build()
        {
            placement.Select(0);
            yield return Until(() => Root.Query<Button>(className: "build-tab").Where(Lit).ToList().Count > 0, "the building tabs did not come back");
            var tabs = Root.Query<Button>(className: "build-tab").Where(Lit).ToList();
            for (int n = 0, from = rng.Next(100); n < tabs.Count; n++)
            {
                yield return Press(tabs[(from + n) % tabs.Count].name);
                yield return new WaitForSecondsRealtime(0.2f);
                for (int i = 0; i < hud.BuildBar.Buttons.Count; i++)
                {
                    var button = hud.BuildBar.Buttons[i];
                    int def = hud.BuildBar.ButtonDefs[i];
                    if (!Lit(button) || Over(button) != null || !Spot(def, out var spot)) continue;
                    var bd = runner.Match.Defs.buildings[def];
                    Click(button);
                    yield return Until(() => placement.Active && placement.Def == def, bd.id + " did not come into the hand");
                    var ground = WorldSpace.FootprintCenter(spot, bd.width, bd.height);
                    rig.LookAt(ground, 22f);
                    yield return null; yield return null;
                    var at = (Vector2)Camera.main.WorldToScreenPoint(ground);
                    yield return Mouse(at, false);
                    yield return Mouse(at, true);
                    yield return Mouse(at, false);
                    bool alone = !runner.DebugBotPlaysHuman; // the town's bot may have taken the money or the place first
                    yield return Until(() => Mine(def, spot) || !alone, bd.id + " did not come to stand at " + spot.X + "," + spot.Y + " (" + placement.Result + ")");
                    placement.Cancel();
                    yield break;
                }
            }
        }

        // Legal ground near the town hall that the town can pay for now.
        bool Spot(int def, out TilePos spot)
        {
            var hall = State.Map.TownHalls[Me];
            spot = hall;
            for (int k = 0; k < 300; k++)
            {
                spot = new TilePos(hall.X + rng.Next(-14, 18), hall.Y + rng.Next(-14, 18));
                if (Placement.Validate(State, runner.Match.Defs, Me, def, spot) == PlacementResult.Ok) return true;
            }
            return false;
        }

        bool Mine(int def, TilePos at) { return State.Buildings.Any(b => b.Owner == Me && b.Def == def && b.Origin.X == at.X && b.Origin.Y == at.Y); }

        // The pause menu: the match stands still behind it, the settings open and close, and the save comes back as it was.
        IEnumerator Pause()
        {
            yield return Menu();
            if (!end.MenuOpen) yield break;
            int tick = State.Tick; ulong sum = runner.Match.Checksum();
            yield return Press("pause-settings");
            yield return Press("settings-back");
            yield return Press("pause-save");
            yield return new WaitForSecondsRealtime(1f);
            if (State.Tick != tick) problem("the match went on behind the pause menu");
            if (!end.NoticeText.StartsWith("Saved")) problem("the save said: " + end.NoticeText);
            string saved = SaveSlots.Newest().FirstOrDefault(); // before the next autosave
            yield return Press("pause-resume");
            yield return Until(() => State.Tick > tick + 20, "the match did not go on after the pause");
            yield return Menu();
            if (!end.MenuOpen) yield break; // the match ended first
            yield return Press("pause-load");
            yield return Press("load-" + saved);
            yield return Until(() => !runner.IsLoading, "the save did not load");
            Loads++;
            if (State.Tick != tick || runner.Match.Checksum() != sum) problem("the save from t" + tick + " came back different, at t" + State.Tick);
            yield return Until(() => State.Tick > tick, "the match did not go on after the load");
        }

        // Esc as often as it takes: it closes what is open, one thing at a time, and then brings the menu.
        IEnumerator Menu()
        {
            if (keys == null || !keys.added) keys = InputSystem.AddDevice<Keyboard>("The hands' keyboard");
            for (int k = 0; k < 20 && !end.MenuOpen && State.Winner == Winner.None; k++)
            {
                keys.MakeCurrent();
                InputSystem.QueueStateEvent(keys, new KeyboardState(Key.Escape));
                yield return null; yield return null;
                InputSystem.QueueStateEvent(keys, new KeyboardState());
                yield return new WaitForSecondsRealtime(0.5f);
            }
            if (State.Winner != Winner.None) yield break;
            if (!end.MenuOpen) problem("Esc did not bring the pause menu");
            foreach (var w in Windows) if (Stands(w[1])) problem(w[1] + " did not close with Esc");
        }

        // One button of the whole screen, whatever it does; only the speed stays as it is.
        void PressAnything()
        {
            var all = Root.Query<Button>().Where(b => Lit(b) && b.name != "tool-speed").ToList();
            for (int k = 0; k < 10 && all.Count > 0; k++)
            {
                var b = all[rng.Next(all.Count)];
                if (Over(b) != null) continue;
                Click(b);
                return;
            }
        }

        void LookAround()
        {
            var h = State.Heroes[rng.Next(State.Heroes.Length)];
            var u = State.Units.Find(x => x.Id == h.UnitId);
            if (u != null) rig.LookAt(WorldSpace.FromMilli(u.Pos), 14f + rng.Next(22));
        }

        // Presses this button as soon as a player could, and says what was in the way if that never comes.
        IEnumerator Press(string name)
        {
            yield return Until(() => Lit(Find(name)) && Over(Find(name)) == null, null);
            var b = Find(name);
            if (Lit(b) && Over(b) == null) Click(b);
            else if (State.Winner == Winner.None) problem(name + (Lit(b) ? " lies under " + Over(b) : " cannot be pressed"));
            yield return null;
        }

        // By its name on the screen: the old game's hidden buttons are there too and share some of the names.
        Button Find(string name) { return Root.Query<Button>(name).Where(HudOverlapTest.Shown).First(); }

        void Click(Button b)
        {
            Presses++;
            last.Enqueue("t" + State.Tick + " " + (string.IsNullOrEmpty(b.name) ? "\"" + b.text + "\"" : b.name));
            while (last.Count > 8) last.Dequeue();
            CoreHudTest.Click(b);
        }

        // Waits until it is so; the match's end ends every wait.
        IEnumerator Until(Func<bool> done, string otherwise)
        {
            float giveUp = Time.realtimeSinceStartup + Patience;
            while (!done() && State.Winner == Winner.None)
            {
                if (Time.realtimeSinceStartup > giveUp) { if (otherwise != null) problem(otherwise); yield break; }
                yield return null;
            }
        }

        static bool Lit(Button b)
        {
            return b != null && b.enabledInHierarchy && HudOverlapTest.Shown(b) && !b.ClassListContains("greyed") // the Shop button before there is one
                && (!b.ClassListContains("bb-option") || b.ClassListContains("bb-option--open")); // a play style's option that can be taken now
        }

        // What takes a click on the button's middle in its place; null when the button does.
        static string Over(Button b)
        {
            var e = b.panel.Pick(b.worldBound.center);
            for (var p = e; p != null; p = p.parent) if (p == b) return null;
            while (e != null && string.IsNullOrEmpty(e.name)) e = e.parent;
            return e == null ? "nothing that takes a click" : e.name;
        }

        bool Stands(string window) { var e = Root.Q(window); return e != null && HudOverlapTest.Shown(e); }

        static IEnumerator Mouse(Vector2 at, bool down)
        {
            InputSystem.QueueStateEvent(UnityEngine.InputSystem.Mouse.current, new MouseState { position = at, buttons = (ushort)(down ? 1 : 0) });
            yield return null; yield return null;
        }
    }
}
