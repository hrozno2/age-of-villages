using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Weather round: one line under the announcement strip, top centre, in a match that has weather. While the
    /// weather is on: its name, what it does and the time left. Between spells: its name and the time until the next.
    /// Hidden in a match without weather. The text is rebuilt only when the shown second or state changes.
    /// Weather maps round: when the weather comes on or passes, a poster says so (its name and what it does, the
    /// rules' own words); while a gust blows, a small compass beside the line points the way it pushes; and the
    /// screen's edges take a mild light at a lightning strike and close in a little in fog (neither on the Low
    /// graphics level; no light with flashes turned off). The compass and the edges are drawn, not built of elements.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class WeatherHud : IHudPart
    {
        /// <summary>The announcer's kind for the weather coming on or passing (a part's own kind, like the town plan's).</summary>
        public const MatchEventKind WeatherEvent = (MatchEventKind)101;

        /// <summary>The last line shown, empty when hidden (tests).</summary>
        public static string LastLine { get; private set; }

        /// <summary>The last announcement posted: its title and its line; empty before any (tests).</summary>
        public static string LastAnnounced { get; private set; }
        public static string LastAnnouncedSub { get; private set; }

        /// <summary>The way the compass points on screen now (x right, y up), zero when hidden (tests).</summary>
        public static Vector2 Compass { get; private set; }

        /// <summary>How strongly the screen's edges are lit (lightning) or closed (fog) now, 0 to 1 (tests).</summary>
        public static float EdgeLight { get; private set; }
        public static float EdgeFog { get; private set; }

        /// <summary>The most the edges ever show: the light of a strike and the fog's white, as alpha.</summary>
        public const float MaxEdgeLight = 0.22f, MaxEdgeFog = 0.34f;

        /// <summary>Where the line stands: just under the score's clock (HudLayout.uss: the score ends at 48), as wide as
        /// the objective's line; in a match with an objective, whose line and fight card take that place, under the
        /// announcement strip as before, a little wider.</summary>
        const float LineWidth = 440f, TopUnderClock = 51f, WideWidth = 600f, TopUnderAnnounce = 170f;

        MatchRunner runner;
        Label line;
        VisualElement objective;
        bool underObjective;
        VisualElement compass, edges, poster, rootElement;
        bool lineShown = true, compassShown;
        WeatherView view;
        Camera cam;
        int shownSeconds = -2, seekIn;
        bool shownOn, shownVisible = true, announcedOn, announceReady;
        WeatherDef shownDef;
        Match boundTo;
        Vector2 needle;
        Color32 edgeColor;

        public void Build(VisualElement root, MatchRunner matchRunner)
        {
            runner = matchRunner;
            rootElement = root;
            poster = null; lineShown = true;
            var hud = root.Q("hud") ?? root;
            foreach (var name in new[] { "weather-readout", "weather-wind", "weather-edges" })
            {
                var old = root.Q(name);
                if (old != null) old.RemoveFromHierarchy();
            }

            // The screen's edges, under every other part of the HUD.
            edges = new VisualElement { name = "weather-edges", pickingMode = PickingMode.Ignore };
            var es = edges.style;
            es.position = Position.Absolute; es.left = 0; es.top = 0; es.right = 0; es.bottom = 0;
            es.display = DisplayStyle.None;
            edges.generateVisualContent += DrawEdges;
            hud.Insert(0, edges);

            line = new Label { name = "weather-readout", pickingMode = PickingMode.Ignore };
            line.AddToClassList("caption");
            line.AddToClassList("weather-readout");
            var s = line.style;
            // Under the clock, top centre: a small dark plank with a brass edge, like the score above it.
            s.position = Position.Absolute; s.left = new Length(50, LengthUnit.Percent); s.marginLeft = -LineWidth / 2; s.width = LineWidth; s.top = TopUnderClock; s.whiteSpace = WhiteSpace.Normal;
            s.fontSize = 13; s.color = HudArt.Cream; s.unityTextAlign = TextAnchor.MiddleCenter;
            s.paddingLeft = s.paddingRight = 8; s.paddingTop = s.paddingBottom = 2;
            s.marginTop = s.marginBottom = 0;
            s.backgroundColor = new Color(0.12f, 0.075f, 0.045f, 0.9f);
            s.borderTopWidth = s.borderBottomWidth = s.borderLeftWidth = s.borderRightWidth = 1;
            s.borderTopColor = s.borderLeftColor = new Color(0.79f, 0.64f, 0.35f, 1f);
            s.borderBottomColor = s.borderRightColor = new Color(0.43f, 0.31f, 0.15f, 1f);
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = 3;
            hud.Add(line);

            // The wind's compass, left of the line: a sibling of the label, never its child.
            compass = new VisualElement { name = "weather-wind", pickingMode = PickingMode.Ignore };
            var cs = compass.style;
            cs.position = Position.Absolute; cs.left = new Length(50, LengthUnit.Percent); cs.marginLeft = -LineWidth / 2 - 30; cs.top = TopUnderClock - 3; cs.width = 26; cs.height = 26;
            cs.display = DisplayStyle.None;
            compass.generateVisualContent += DrawCompass;
            hud.Add(compass);
            objective = root.Q("objective-readout");
            underObjective = false;

            shownSeconds = -2; shownDef = null; shownVisible = true; announceReady = false; boundTo = null;
            needle = Vector2.zero; compassShown = false; edgeColor = default; view = null; seekIn = 0;
            LastLine = ""; LastAnnounced = ""; LastAnnouncedSub = "";
            Compass = Vector2.zero; EdgeLight = 0f; EdgeFog = 0f;
            Refresh();
        }

        public void Refresh()
        {
            if (line == null) return;
            var m = runner != null ? runner.Match : null;
            var w = m != null ? m.State.Weather : null;
            bool visible = w != null && m.State.Winner == Winner.None;
            if (visible != shownVisible)
            {
                shownVisible = visible;
                if (!visible) LastLine = "";
            }
            // The announcer's poster shows in the same place: the line steps aside while one is up.
            if (poster == null && visible) poster = rootElement.Q("poster");
            bool show = visible && (poster == null || poster.ClassListContains("hidden"));
            if (show != lineShown)
            {
                lineShown = show;
                line.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (show) Place();
            RefreshWorld(m, visible);
            if (!visible) return;
            bool on = WeatherSystem.Active(m.State);
            Announce(m, w, on);
            int ticks = WeatherSystem.TicksToChange(m.State);
            int seconds = ticks < 0 ? -1 : Mathf.CeilToInt(ticks * MatchRunner.TickSeconds);
            if (seconds == shownSeconds && on == shownOn && w == shownDef) return;
            shownSeconds = seconds; shownOn = on; shownDef = w;
            string clock = Clock(seconds);
            LastLine = on
                ? w.name + ": " + Effects(w, m.Defs) + (clock.Length > 0 ? "  (" + clock + " left)" : "")
                : w.name + " in " + clock;
            line.text = LastLine;
            line.style.color = on ? HudArt.Noon : HudArt.Neutral;
        }

        // Straight under the clock, or under the announcement strip while the objective's line shows; moved only when that changes.
        void Place()
        {
            bool under = objective != null && objective.resolvedStyle.display != DisplayStyle.None && !objective.ClassListContains("hidden");
            if (under == underObjective) return;
            underObjective = under;
            float top = under ? TopUnderAnnounce : TopUnderClock, width = under ? WideWidth : LineWidth;
            line.style.top = top; line.style.width = width; line.style.marginLeft = -width / 2;
            compass.style.top = top - 3; compass.style.marginLeft = -width / 2 - 30;
        }

        static string Clock(int seconds) { return seconds < 0 ? "" : (seconds / 60) + ":" + (seconds % 60).ToString("00"); }

        // A poster when the weather comes on and when it passes. A match met with its weather already on (a load,
        // a weather on from the first tick) says nothing until the next change.
        void Announce(Match m, WeatherDef w, bool on)
        {
            if (!ReferenceEquals(m, boundTo) || !announceReady) { boundTo = m; announceReady = true; announcedOn = on; return; }
            if (on == announcedOn) return;
            announcedOn = on;
            string title, sub;
            if (on) { title = w.name; sub = Effects(w, m.Defs); }
            else
            {
                int ticks = WeatherSystem.TicksToChange(m.State);
                title = w.name + " passes";
                sub = ticks < 0 ? "Clear skies" : "Clear skies. Back in " + Clock(Mathf.CeilToInt(ticks * MatchRunner.TickSeconds));
            }
            LastAnnounced = title; LastAnnouncedSub = sub;
            var events = MatchEvents.Current;
            if (events != null) events.Post(new MatchEvent { Kind = WeatherEvent, Side = -1, HeroDef = -1, Text = title, Sub = sub, AskItem = -1, AskBuilding = -1, AskUnit = -1 });
        }

        // What the world's weather shows on the screen itself: the gust's compass, the strike's light, the fog's edge.
        void RefreshWorld(Match m, bool visible)
        {
            // The weather's view is looked for when the HUD is built, then now and then (never every frame).
            if (view == null && --seekIn <= 0) { view = Object.FindAnyObjectByType<WeatherView>(); seekIn = 120; }
            Vector2 want = Vector2.zero;
            float light = 0f, fog = 0f;
            if (view != null && visible)
            {
                var dir = view.WindDirection;
                if (dir.x != 0f || dir.z != 0f)
                {
                    // The gust as the player sees the ground: along the camera's right and its forward laid flat.
                    if (cam == null) cam = Camera.main;
                    Vector3 right = Vector3.right, ahead = Vector3.forward;
                    if (cam != null)
                    {
                        right = cam.transform.right;
                        ahead = cam.transform.forward; ahead.y = 0f;
                        ahead = ahead.sqrMagnitude > 1e-6f ? ahead.normalized : cam.transform.up;
                    }
                    want = new Vector2(Vector3.Dot(dir, right), Vector3.Dot(dir, ahead)).normalized;
                }
                if (TownLife.Detail != GraphicsQuality.Level.Low)
                {
                    light = Mathf.Clamp01(view.Flash / 0.6f);
                    fog = view.BankCount > 0 ? view.Level : 0f;
                }
            }
            if (want != needle)
            {
                needle = want;
                Compass = want;
                compass.MarkDirtyRepaint();
            }
            // The compass sits beside the line and steps aside with it.
            bool dial = needle != Vector2.zero && lineShown;
            if (dial != compassShown) { compassShown = dial; compass.style.display = dial ? DisplayStyle.Flex : DisplayStyle.None; }
            EdgeLight = light; EdgeFog = fog;
            // Lightning's light over the fog's white, whichever shows more; repainted only when the colour moves.
            Color32 c = light * MaxEdgeLight >= fog * MaxEdgeFog
                ? new Color32(255, 250, 232, (byte)(255f * light * MaxEdgeLight))
                : new Color32(226, 230, 234, (byte)(255f * fog * MaxEdgeFog));
            if (c.a == edgeColor.a && c.r == edgeColor.r) return;
            if ((c.a > 0) != (edgeColor.a > 0)) edges.style.display = c.a > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            edgeColor = c;
            edges.MarkDirtyRepaint();
        }

        // A brass-rimmed dial with four ticks and an arrow that points where the gust pushes.
        void DrawCompass(MeshGenerationContext ctx)
        {
            var r = compass.contentRect;
            if (r.width <= 1f || r.height <= 1f || needle == Vector2.zero) return;
            float radius = Mathf.Min(r.width, r.height) * 0.5f - 1.5f;
            var c = r.center;
            var p = ctx.painter2D;
            p.fillColor = new Color(0.16f, 0.11f, 0.07f, 0.9f);
            p.BeginPath(); p.Arc(c, radius, 0f, 360f); p.Fill();
            p.strokeColor = HudArt.Brass; p.lineWidth = 1.6f;
            p.BeginPath(); p.Arc(c, radius, 0f, 360f); p.Stroke();
            p.lineWidth = 1.2f;
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f;
                var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                p.BeginPath(); p.MoveTo(c + d * (radius - 3.5f)); p.LineTo(c + d * (radius - 0.5f)); p.Stroke();
            }
            // Screen y runs down.
            var dir = new Vector2(needle.x, -needle.y);
            var side = new Vector2(-dir.y, dir.x);
            float len = radius - 5f;
            var tip = c + dir * len; var back = c - dir * len;
            p.strokeColor = HudArt.Noon; p.fillColor = HudArt.Noon; p.lineWidth = 2.4f; p.lineCap = LineCap.Round;
            p.BeginPath(); p.MoveTo(back); p.LineTo(c + dir * (len - 5f)); p.Stroke();
            p.BeginPath(); p.MoveTo(tip); p.LineTo(tip - dir * 8f + side * 5f); p.LineTo(tip - dir * 8f - side * 5f); p.ClosePath(); p.Fill();
        }

        // A soft frame round the screen: the colour at the very edge, nothing a sixth of the way in.
        void DrawEdges(MeshGenerationContext ctx)
        {
            var r = edges.contentRect;
            if (edgeColor.a == 0 || r.width <= 8f || r.height <= 8f) return;
            float band = Mathf.Min(r.width, r.height) * 0.17f;
            var clear = edgeColor; clear.a = 0;
            var mesh = ctx.Allocate(8, 24);
            float x0 = r.xMin, x1 = r.xMax, y0 = r.yMin, y1 = r.yMax;
            // Outer corners 0-3 (clockwise from top left), inner corners 4-7.
            mesh.SetNextVertex(new Vertex { position = new Vector3(x0, y0, Vertex.nearZ), tint = edgeColor });
            mesh.SetNextVertex(new Vertex { position = new Vector3(x1, y0, Vertex.nearZ), tint = edgeColor });
            mesh.SetNextVertex(new Vertex { position = new Vector3(x1, y1, Vertex.nearZ), tint = edgeColor });
            mesh.SetNextVertex(new Vertex { position = new Vector3(x0, y1, Vertex.nearZ), tint = edgeColor });
            mesh.SetNextVertex(new Vertex { position = new Vector3(x0 + band, y0 + band, Vertex.nearZ), tint = clear });
            mesh.SetNextVertex(new Vertex { position = new Vector3(x1 - band, y0 + band, Vertex.nearZ), tint = clear });
            mesh.SetNextVertex(new Vertex { position = new Vector3(x1 - band, y1 - band, Vertex.nearZ), tint = clear });
            mesh.SetNextVertex(new Vertex { position = new Vector3(x0 + band, y1 - band, Vertex.nearZ), tint = clear });
            for (int i = 0; i < 4; i++)
            {
                int a = i, b = (i + 1) % 4, c = 4 + (i + 1) % 4, d = 4 + i;
                mesh.SetNextIndex((ushort)a); mesh.SetNextIndex((ushort)b); mesh.SetNextIndex((ushort)c);
                mesh.SetNextIndex((ushort)a); mesh.SetNextIndex((ushort)c); mesh.SetNextIndex((ushort)d);
            }
        }

        /// <summary>What a weather does while it is on, in words with its numbers: the rules' own text (WeatherSystem.Effects), so the two cannot disagree.</summary>
        public static string Effects(WeatherDef w, GameDefs defs)
        {
            return WeatherSystem.Effects(w, defs);
        }
    }
}
