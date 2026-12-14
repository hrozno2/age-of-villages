using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The four call buttons beside the minimap (Hud.uxml "team-calls"): Push here, Fall back, Take the boss, Guard
    /// here. A click pings the middle of the camera's view; Alt+click on the minimap pings that spot with the last
    /// call chosen. A ping is a pin with the call's glyph and one expanding ring on the minimap for 4 s, and a feed
    /// line ("You: take the boss"). View only: the bots do not hear these yet; the chat branch's sim calls go in the
    /// "team-call-slot" under the buttons.
    /// </summary>
    public sealed class TeamCalls : IHudPart
    {
        public static readonly string[] Names = { "Push here", "Fall back", "Take the boss", "Guard here" };
        public static readonly string[] Glyphs = { "icon-g-push", "icon-g-back", "icon-g-boss", "icon-g-guard" };
        static readonly string[] Keys = { "push", "back", "boss", "guard" };

        MatchRunner runner;
        HudController hud;
        VisualElement column;
        int armed;

        public void Build(VisualElement root, MatchRunner runner)
        {
            this.runner = runner;
            column = root.Q("team-calls");
            for (int i = 0; i < Keys.Length; i++)
            {
                var old = column.Q("call-" + Keys[i]);
                if (old != null) old.RemoveFromHierarchy();
            }
            var slot = column.Q("team-call-slot");
            for (int i = 0; i < Keys.Length; i++)
            {
                int call = i;
                var b = new Button(() => CallAtView(call)) { name = "call-" + Keys[i], focusable = false, text = "", tooltip = Names[i] + " (Alt+click the map)" };
                b.ClearClassList();
                b.AddToClassList("call-button");
                b.Add(HudArt.Icon(Glyphs[i], "call-button__icon"));
                if (slot != null) column.Insert(column.IndexOf(slot), b); else column.Add(b);
            }
        }

        public void Refresh()
        {
            if (hud == null) hud = Object.FindAnyObjectByType<HudController>();
            if (hud == null || hud.Minimap == null) return;
            hud.Minimap.AltClicked -= OnMapAlt;
            hud.Minimap.AltClicked += OnMapAlt;
        }

        void OnMapAlt(Vector3 world) { Call(armed, world); }

        void CallAtView(int call)
        {
            var cam = Camera.main;
            if (cam == null) return;
            var ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            var plane = new Plane(Vector3.up, Vector3.zero);
            if (!plane.Raycast(ray, out float dist)) return;
            Call(call, ray.GetPoint(dist));
        }

        /// <summary>Pings a call at a ground point: the minimap pin and the feed line.</summary>
        public void Call(int call, Vector3 world)
        {
            if (call < 0 || call >= Names.Length) return;
            armed = call;
            if (hud == null) hud = Object.FindAnyObjectByType<HudController>();
            if (hud != null && hud.Minimap != null) hud.Minimap.PingCall(world, Glyphs[call]);
            var ev = MatchEvents.Current;
            if (ev != null && runner != null)
                ev.Post(new MatchEvent { Kind = MatchEventKind.Call, Side = runner.HumanPlayer, HeroDef = -1, Text = "You: " + Names[call].ToLowerInvariant(), Sub = Glyphs[call], At = world });
        }
    }
}
