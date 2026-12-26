using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The testing map's own window (owner, 25 Dec): a small button in the top left corner, or F8, opens it; pick another
    /// people, faction or map and restart on the spot. Not there in any other match. Also starts the test's debug log.
    /// </summary>
    public sealed class TestHud : IHudPart
    {
        public const string ButtonName = "test-button", WindowName = "test-window";

        MatchRunner runner;
        VisualElement button, window, body, noon, march;
        bool open;

        public void Build(VisualElement root, MatchRunner matchRunner)
        {
            runner = matchRunner;
            foreach (var n in new[] { ButtonName, WindowName }) { var old = root.Q(n); if (old != null) old.RemoveFromHierarchy(); }
            button = window = noon = march = null;
            open = false;
            if (!TestMatch.On) return;
            TestMatch.Load(DefsLoader.Load());
            var hud = root.Q("hud") ?? root;
            button = StreamControls.Row(hud);
            button.name = ButtonName;
            button.style.position = Position.Absolute; button.style.left = 8; button.style.top = 8;
            StreamControls.Small(button, "test-change", "Change test (F8)", Toggle);
            noon = StreamControls.Small(button, "test-noon", "High Noon", () => runner.JumpTo(Before(runner.Match.Defs.houseRules.stream.noonTicks)));
            march = StreamControls.Small(button, "test-march", "Death March", () => runner.JumpTo(Before(runner.Match.Defs.houseRules.stream.deathMarchTicks)));
            window = StreamControls.Panel(WindowName);
            WindowFrame.Attach(window);
            var w = window.style;
            w.position = Position.Absolute; w.left = 8; w.top = 40; w.width = 560; w.paddingBottom = 8; w.display = DisplayStyle.None;
            var head = StreamControls.Row(window);
            StreamControls.Word("Change the test", 18, head).style.flexGrow = 1;
            StreamControls.Small(head, "test-close", "Close (F8)", Toggle);
            body = new VisualElement();
            window.Add(body);
            hud.Add(window);
            var log = runner.GetComponent<TestLog>();
            if (log == null) log = runner.gameObject.AddComponent<TestLog>();
            log.Watch(root, runner);
        }

        // Five seconds early, so that its start is seen.
        static int Before(int tick) { return tick - 50; }

        void Toggle()
        {
            open = !open;
            window.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            if (!open) return;
            window.BringToFront();
            Fill();
        }

        void Fill()
        {
            var d = runner.Match.Defs;
            body.Clear();
            var people = Group("People");
            foreach (var r in d.races.races) Choice(people, "test-race-" + r.id, r.name, r.id == TestMatch.Race, () => TestMatch.PickRace(d, r.id));
            var factions = Group("Faction");
            foreach (var b in FactionCards.Of(d, TestMatch.Race)) Choice(factions, "test-faction-" + b.id, b.faction + ": " + b.name, b.id == TestMatch.Faction, () => TestMatch.Faction = b.id);
            var maps = Group("Map");
            var words = MenuText.Load();
            foreach (var l in MapCatalog.Picker(d)) Choice(maps, "test-map-" + l, FrontendText.Title(l, words), l == TestMatch.Map, () => TestMatch.Map = l);
            var rules = Group("Rules");
            Choice(rules, "test-rules-real", "Same as a skirmish", !TestMatch.Helpers, () => TestMatch.Helpers = false);
            Choice(rules, "test-rules-helpers", "Endless resources, fast building, everything open", TestMatch.Helpers, () => TestMatch.Helpers = true);
            var foot = StreamControls.Row(body);
            foot.style.marginTop = 10; foot.style.justifyContent = Justify.FlexEnd;
            StreamControls.Small(foot, "test-restart", "Restart with these", TestMatch.Start);
        }

        VisualElement Group(string title)
        {
            var t = StreamControls.Word(title, 14, body);
            t.style.color = HudArt.Brass; t.style.marginTop = 8;
            var row = StreamControls.Row(body);
            row.style.flexWrap = Wrap.Wrap;
            return row;
        }

        // The picked one is marked by a pointer before its name and a bright rim.
        void Choice(VisualElement row, string name, string text, bool on, System.Action pick)
        {
            var b = StreamControls.Small(row, name, on ? "> " + text : text, () => { pick(); Fill(); });
            b.style.marginBottom = 4;
            if (!on) return;
            b.style.borderTopWidth = b.style.borderBottomWidth = b.style.borderLeftWidth = b.style.borderRightWidth = 2;
            b.style.borderTopColor = b.style.borderBottomColor = b.style.borderLeftColor = b.style.borderRightColor = Color.white;
        }

        public void Refresh()
        {
            if (window == null) return;
            if (runner.Match != null)
            {
                var r = runner.Match.Defs.houseRules.stream;
                noon.SetEnabled(runner.Match.State.Tick < Before(r.noonTicks));
                march.SetEnabled(runner.Match.State.Tick < Before(r.deathMarchTicks));
            }
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.f8Key.wasPressedThisFrame) Toggle();
        }
    }
}
