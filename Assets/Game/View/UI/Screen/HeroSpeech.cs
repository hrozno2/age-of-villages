using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// What a hero says, over its head in the world (it used to be strips in the message list): a small leather label that
    /// follows the hero for four seconds. Four at a time at most; a hero that speaks again takes its own label back. A
    /// hero off the screen or down is not heard. Fed by the chat events (<see cref="ChatStrip"/>).
    /// </summary>
    public sealed class HeroSpeech : IHudPart
    {
        const int Most = 4;
        const float Seconds = 4f, Head = 2.9f;

        sealed class Said { public Label Label; public HeroState Hero; public float Until; public Vector3 At; public bool On; }

        MatchRunner runner;
        VisualElement root;
        MatchEvents events;
        Camera cam;
        Match boundTo;
        readonly Said[] pool = new Said[Most];

        /// <summary>How many lines hang over heads now (for tests).</summary>
        public static int Showing { get; private set; }

        /// <summary>The last line a hero spoke (for tests).</summary>
        public static string Last { get; private set; } = "";

        public void Build(VisualElement root, MatchRunner runner)
        {
            this.root = root;
            this.runner = runner;
            var layer = root.Q("world-labels");
            for (int i = 0; i < Most; i++)
            {
                var old = root.Q("hero-speech-" + i);
                if (old != null) old.RemoveFromHierarchy();
                pool[i] = new Said { Label = HudArt.Text("", "hero-speech hidden", layer, "hero-speech-" + i) };
            }
            Showing = 0; Last = "";
            Listen();
        }

        void Listen()
        {
            if (events == MatchEvents.Current) return;
            if (events != null) events.Raised -= OnEvent;
            events = MatchEvents.Current;
            if (events != null) events.Raised += OnEvent;
        }

        void OnEvent(MatchEvent e)
        {
            if (e.Kind != MatchEventKind.Chat || runner == null || runner.Match == null || pool[0] == null) return;
            var s = runner.Match.State;
            HeroState who = null;
            for (int i = 0; i < s.Heroes.Length && who == null; i++)
                if (s.Heroes[i].Owner == e.Side && s.Heroes[i].Def == e.HeroDef) who = s.Heroes[i];
            if (who == null) return;
            var u = HeroSystem.HeroUnit(s, who);
            Said free = null;
            foreach (var p in pool) if (p.On && p.Hero == who) free = p;
            if (free == null) foreach (var p in pool) if (!p.On) { free = p; break; }
            if (free == null) { free = pool[0]; foreach (var p in pool) if (p.Until < free.Until) free = p; }
            // The hero is named by standing under its words.
            int colon = e.Text != null ? e.Text.IndexOf(": ") : -1;
            string words = colon > 0 && colon < 24 ? e.Text.Substring(colon + 2) : e.Text;
            Last = words;
            if (u == null) return;
            free.Hero = who;
            free.Label.text = words;
            free.Label.EnableInClassList("hero-speech--enemy", e.Side != runner.HumanPlayer);
            free.Until = ViewClock.Time + Seconds;
            free.At = WorldGround.On(WorldSpace.FromMilli(u.Pos));
            free.On = true;
        }

        public void Refresh()
        {
            Listen();
            var m = runner != null ? runner.Match : null;
            if (m == null || root == null || root.panel == null) return;
            if (boundTo != m) { boundTo = m; foreach (var p in pool) Hide(p); }
            int n = 0;
            float now = ViewClock.Time;
            foreach (var p in pool)
            {
                if (!p.On) continue;
                var u = now < p.Until ? HeroSystem.HeroUnit(m.State, p.Hero) : null;
                if (u == null) { Hide(p); continue; }
                if (cam == null) cam = Camera.main;
                if (cam == null) return;
                // The sim steps ten times a second; the words glide after it.
                p.At = Vector3.Lerp(p.At, WorldGround.On(WorldSpace.FromMilli(u.Pos)), 1f - Mathf.Exp(-12f * Mathf.Max(0f, ViewClock.Delta)));
                var world = p.At + Vector3.up * Head;
                var at = RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, world, cam);
                var size = root.panel.visualTree.layout;
                bool seen = at.x > 60f && at.x < size.width - 60f && at.y > 40f && at.y < size.height - 180f;
                p.Label.EnableInClassList("hidden", !seen);
                if (!seen) continue;
                n++;
                p.Label.style.translate = new Translate(new Length(at.x), new Length(at.y));
            }
            Showing = n;
        }

        static void Hide(Said p)
        {
            if (p == null) return;
            p.On = false;
            p.Hero = null;
            p.Label.AddToClassList("hidden");
        }
    }
}
