using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// What a hero says, over its head in the world (it used to be strips in the message list): a small leather label that
    /// follows the hero for four seconds. Four at a time at most; a hero that speaks again takes its own label back. A
    /// hero off the screen or down is not heard. Words never stand on the left rail (the faces, the next wave, the
    /// messages): a hero of yours whose words would land there says them in its own row instead (<see cref="RosterStrip.Speak"/>).
    /// Fed by the chat events (<see cref="ChatStrip"/>).
    /// </summary>
    public sealed class HeroSpeech : IHudPart
    {
        const int Most = 4;
        const float Seconds = 4f, Head = 2.9f;

        sealed class Said { public Label Label; public HeroState Hero; public float Until; public Vector3 At; public bool On, Mine, InRow; public string Words; }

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
            teamColumn = eventFeed = null; railFrame = -1;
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
            if (u == null || (CoreScreen.On(runner) && e.Side != runner.HumanPlayer)) return; // the core game: only yours
            free.Hero = who;
            free.Label.text = words;
            free.Words = words;
            free.Mine = e.Side == runner.HumanPlayer;
            free.InRow = false;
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
                if (seen && OnRail(p, at))
                {
                    seen = false;
                    // Said once in the row, for what is left of its time; the label waits hidden.
                    if (p.Mine && !p.InRow) { p.InRow = true; RosterStrip.Speak(p.Hero.Slot, p.Words, p.Until - now); }
                }
                p.Label.EnableInClassList("hidden", !seen);
                if (!seen) continue;
                n++;
                p.Label.style.translate = new Translate(new Length(at.x), new Length(at.y));
            }
            Showing = n;
        }

        // The words' box, centred over the hero and standing on its point, would cover the faces, the wave or the messages.
        bool OnRail(Said p, Vector2 at)
        {
            float w = p.Label.resolvedStyle.width;
            float h = p.Label.resolvedStyle.height;
            if (float.IsNaN(w) || w < 1f) w = 240f;
            if (float.IsNaN(h) || h < 1f) h = 40f;
            var box = new Rect(at.x - w * 0.5f - 8f, at.y - h - 8f, w + 16f, h + 16f);
            if (railFrame != Time.frameCount)
            {
                railFrame = Time.frameCount;
                faces = Part(ref teamColumn, "team-column", false);
                messages = Part(ref eventFeed, "event-feed", true);
            }
            return Over(box, faces) || Over(box, messages);
        }

        // The rail's two parts, found once (a search through the whole screen's tree each frame cost more than all the
        // rest here), and where they stood when last asked, once a frame for all the labels.
        VisualElement teamColumn, eventFeed;
        Rect faces, messages;
        int railFrame = -1;

        Rect Part(ref VisualElement e, string name, bool rowsOnly)
        {
            if (e == null || e.panel != root.panel) e = root.Q(name);
            return e == null || e.resolvedStyle.display == DisplayStyle.None ? new Rect() : rowsOnly ? Filled(e) : e.worldBound;
        }

        static bool Over(Rect box, Rect r) { return r.width >= 1f && r.height >= 1f && box.Overlaps(r); }

        // The message list's region reaches down to the minimap; only its shown rows are in the way.
        static Rect Filled(VisualElement feed)
        {
            var r = new Rect();
            bool any = false;
            for (int i = 0; i < feed.childCount; i++)
            {
                var c = feed[i];
                if (c.resolvedStyle.display == DisplayStyle.None) continue;
                var b = c.worldBound;
                r = any ? Rect.MinMaxRect(Mathf.Min(r.xMin, b.xMin), Mathf.Min(r.yMin, b.yMin), Mathf.Max(r.xMax, b.xMax), Mathf.Max(r.yMax, b.yMax)) : b;
                any = true;
            }
            return any ? r : new Rect();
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
