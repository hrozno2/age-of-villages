using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The minimap in the HUD's top-left corner (Hud.uxml "minimap"). A terrain layer (ground, forest, fertile soil,
    /// gold veins, the roads, both build zones outlined) is a texture made once per map; over it, redrawn a few times
    /// a second from the match state, buildings as team-coloured squares (town halls larger), units as dots, capture
    /// points as rings in their owner's colour, the human's march target, alert pings, and the camera's view as a
    /// white outline (redrawn when the camera moves). A press or drag on it moves the camera there; it takes the
    /// pointer, so the click never reaches the world. Read-only over the match.
    /// </summary>
    public sealed class Minimap
    {
        const float MarksEverySeconds = 0.2f;
        const float PingSeconds = 2f;
        const int PixelsPerTile = 2;
        const int MaxPings = 4;

        readonly MatchRunner runner;
        readonly VisualElement map, marks, view;
        readonly VisualElement[] hallMarks = new VisualElement[2];
        Texture2D terrain;
        MapDef terrainFor;
        float marksAt = -1f;
        Camera cam;
        RtsCamera rts;
        readonly Vector2[] viewCorners = new Vector2[4];
        Vector3 shownCamPos;
        Quaternion shownCamRot;
        float shownSize = -1f;
        int dragPointer = -1;
        readonly Vector3[] pingAt = new Vector3[MaxPings];
        readonly float[] pingTime = new float[MaxPings];
        int pingNext;

        public Minimap(VisualElement frame, MatchRunner runner)
        {
            this.runner = runner;
            frame.Clear();
            frame.pickingMode = PickingMode.Position;

            map = new VisualElement { name = "minimap-map", pickingMode = PickingMode.Position };
            map.AddToClassList("minimap__map");
            frame.Add(map);
            marks = new VisualElement { name = "minimap-marks", pickingMode = PickingMode.Ignore };
            marks.AddToClassList("minimap__layer");
            marks.generateVisualContent += DrawMarks;
            map.Add(marks);
            view = new VisualElement { name = "minimap-view", pickingMode = PickingMode.Ignore };
            view.AddToClassList("minimap__layer");
            view.generateVisualContent += DrawView;
            map.Add(view);
            for (int i = 0; i < hallMarks.Length; i++)
            {
                var hall = new VisualElement { name = "minimap-hall-" + i, pickingMode = PickingMode.Ignore };
                hall.AddToClassList("minimap__hall");
                hall.style.backgroundColor = Palette.Team(i);
                map.Add(hall);
                hallMarks[i] = hall;
            }

            map.RegisterCallback<PointerDownEvent>(OnDown);
            map.RegisterCallback<PointerMoveEvent>(OnMove);
            map.RegisterCallback<PointerUpEvent>(OnUp);
            map.RegisterCallback<PointerCaptureOutEvent>(e => dragPointer = -1);
        }

        /// <summary>Frees the terrain texture; the HUD calls it before it builds a new minimap and when it goes away.</summary>
        public void Dispose()
        {
            DestroyTerrain();
            terrainFor = null;
        }

        /// <summary>The element that takes clicks and shows the map.</summary>
        public VisualElement Map { get { return map; } }

        /// <summary>Marks a spot on the minimap with a short expanding ring (the town-under-attack alert).</summary>
        public void Ping(Vector3 world)
        {
            pingAt[pingNext] = world;
            pingTime[pingNext] = Time.unscaledTime;
            pingNext = (pingNext + 1) % MaxPings;
        }

        public void Update(Match m, Camera camera)
        {
            var s = m.State;
            if (camera != cam) { cam = camera; rts = cam != null ? cam.GetComponent<RtsCamera>() : null; }
            if (terrainFor != s.Map) BuildTerrain(m);
            float size = map.contentRect.width;
            if (float.IsNaN(size) || size <= 0f) return;

            if (Time.unscaledTime >= marksAt + MarksEverySeconds || size != shownSize)
            {
                marksAt = Time.unscaledTime;
                marks.MarkDirtyRepaint();
                PlaceHalls(m, size);
            }
            if (cam != null && (cam.transform.position != shownCamPos || cam.transform.rotation != shownCamRot || size != shownSize))
            {
                shownCamPos = cam.transform.position;
                shownCamRot = cam.transform.rotation;
                view.MarkDirtyRepaint();
            }
            shownSize = size;
        }

        // ---------------- Coordinates ----------------

        /// <summary>A point on the minimap (local to <see cref="Map"/>, top-left origin) as a ground point in the world.</summary>
        public Vector3 ToWorld(Vector2 local)
        {
            var mapDef = runner.Match.State.Map;
            float size = Mathf.Max(1f, map.contentRect.width);
            return new Vector3(local.x / size * mapDef.Width, 0f, (1f - local.y / size) * mapDef.Height);
        }

        /// <summary>A ground point in the world as a point on the minimap (local to <see cref="Map"/>).</summary>
        public Vector2 ToMinimap(Vector3 world)
        {
            var mapDef = runner.Match.State.Map;
            float size = map.contentRect.width;
            return new Vector2(world.x / mapDef.Width * size, (1f - world.z / mapDef.Height) * size);
        }

        // ---------------- Input ----------------

        void OnDown(PointerDownEvent e)
        {
            if (e.button != 0) return;
            dragPointer = e.pointerId;
            map.CapturePointer(e.pointerId);
            LookAt(e.localPosition);
            e.StopPropagation();
        }

        void OnMove(PointerMoveEvent e)
        {
            if (e.pointerId != dragPointer || !map.HasPointerCapture(e.pointerId)) return;
            LookAt(e.localPosition);
            e.StopPropagation();
        }

        void OnUp(PointerUpEvent e)
        {
            if (e.pointerId != dragPointer) return;
            if (map.HasPointerCapture(e.pointerId)) map.ReleasePointer(e.pointerId);
            dragPointer = -1;
            e.StopPropagation();
        }

        void LookAt(Vector2 local)
        {
            if (rts == null)
            {
                var main = Camera.main;
                rts = main != null ? main.GetComponent<RtsCamera>() : null;
            }
            if (rts == null || runner.Match == null) return;
            rts.LookAt(ToWorld(local), rts.Height);
        }

        // ---------------- Terrain layer ----------------

        void BuildTerrain(Match m)
        {
            var mapDef = m.State.Map;
            terrainFor = mapDef;
            DestroyTerrain();
            int w = mapDef.Width * PixelsPerTile, h = mapDef.Height * PixelsPerTile;
            terrain = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "Minimap terrain", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[w * h];
            for (int py = 0; py < h; py++)
                for (int px = 0; px < w; px++)
                    pixels[py * w + px] = TileColour(mapDef.At(px / PixelsPerTile, py / PixelsPerTile));

            var roads = MapView.RoadLines(mapDef);
            var road = (Color32)Palette.Road;
            for (int i = 0; i + 1 < roads.Length; i += 2) Line(pixels, w, h, roads[i] * PixelsPerTile, roads[i + 1] * PixelsPerTile, 1.6f, road);

            // Zone outlines: a pixel inside a zone with a neighbour outside it.
            for (int player = 0; player < m.State.Players.Length; player++)
            {
                var edge = (Color32)Color.Lerp(Palette.Team(player), Color.white, 0.35f);
                for (int ty = 0; ty < mapDef.Height; ty++)
                    for (int tx = 0; tx < mapDef.Width; tx++)
                    {
                        if (!InZone(m, player, tx, ty)) continue;
                        bool l = !InZone(m, player, tx - 1, ty), r = !InZone(m, player, tx + 1, ty);
                        bool d = !InZone(m, player, tx, ty - 1), u = !InZone(m, player, tx, ty + 1);
                        for (int k = 0; k < PixelsPerTile; k++)
                        {
                            if (l) pixels[(ty * PixelsPerTile + k) * w + tx * PixelsPerTile] = edge;
                            if (r) pixels[(ty * PixelsPerTile + k) * w + tx * PixelsPerTile + PixelsPerTile - 1] = edge;
                            if (d) pixels[(ty * PixelsPerTile) * w + tx * PixelsPerTile + k] = edge;
                            if (u) pixels[(ty * PixelsPerTile + PixelsPerTile - 1) * w + tx * PixelsPerTile + k] = edge;
                        }
                    }
            }
            terrain.SetPixels32(pixels);
            terrain.Apply(false, true);
            map.style.backgroundImage = new StyleBackground(terrain);
        }

        void DestroyTerrain()
        {
            if (terrain != null) Object.Destroy(terrain);
            terrain = null;
        }

        static bool InZone(Match m, int player, int x, int y)
        {
            return m.State.Map.InBounds(x, y) && Sim.Placement.InZone(m.State, m.Defs, player, new TilePos(x, y));
        }

        static Color32 TileColour(Sim.Terrain t)
        {
            switch (t)
            {
                case Sim.Terrain.Forest: return Palette.Pine;
                case Sim.Terrain.GoldVein: return Palette.GoldFleck;
                case Sim.Terrain.Fertile: return Palette.FertileSoil;
                default: return Palette.Terrain(t);
            }
        }

        // A thick line of the given half-width in texture pixels (texture rows run bottom-up, like the map's y).
        static void Line(Color32[] pixels, int w, int h, Vector2 a, Vector2 b, float halfWidth, Color32 c)
        {
            float x0 = Mathf.Min(a.x, b.x) - halfWidth, x1 = Mathf.Max(a.x, b.x) + halfWidth;
            float y0 = Mathf.Min(a.y, b.y) - halfWidth, y1 = Mathf.Max(a.y, b.y) + halfWidth;
            var ab = b - a;
            float len2 = Mathf.Max(1e-4f, ab.sqrMagnitude);
            for (int y = Mathf.Max(0, (int)y0); y <= Mathf.Min(h - 1, (int)y1); y++)
                for (int x = Mathf.Max(0, (int)x0); x <= Mathf.Min(w - 1, (int)x1); x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
                    if ((a + ab * t - p).sqrMagnitude <= halfWidth * halfWidth) pixels[y * w + x] = c;
                }
        }

        // ---------------- Marks ----------------

        void PlaceHalls(Match m, float size)
        {
            var s = m.State;
            var hallDef = m.Defs.buildings[DefIndex.Building(m.Defs, Sim.Placement.TownHallId)];
            float px = size / s.Map.Width;
            for (int i = 0; i < hallMarks.Length; i++)
            {
                bool shown = i < s.Map.TownHalls.Length;
                hallMarks[i].EnableInClassList("hidden", !shown);
                if (!shown) continue;
                var at = ToMinimap(WorldSpace.FootprintCenter(s.Map.TownHalls[i], hallDef.width, hallDef.height));
                float side = Mathf.Max(7f, hallDef.width * px + 2f);
                hallMarks[i].style.left = at.x - side * 0.5f;
                hallMarks[i].style.top = at.y - side * 0.5f;
                hallMarks[i].style.width = side;
                hallMarks[i].style.height = side;
            }
        }

        void DrawMarks(MeshGenerationContext ctx)
        {
            var m = runner.Match;
            if (m == null) return;
            var s = m.State;
            var d = m.Defs;
            float size = map.contentRect.width;
            if (float.IsNaN(size) || size <= 0f) return;
            float px = size / s.Map.Width;
            var p = ctx.painter2D;
            int hallDef = DefIndex.Building(d, Sim.Placement.TownHallId);

            // Capture points: a ring in the owner's colour (neutral grey), filled faintly.
            for (int i = 0; i < s.Points.Length; i++)
            {
                var c = s.Points[i];
                var at = ToMinimap(WorldSpace.TileCenter(c.Pos));
                var colour = c.Owner >= 0 ? Palette.Team(c.Owner) : new Color(0.82f, 0.8f, 0.76f);
                p.fillColor = new Color(colour.r, colour.g, colour.b, 0.3f);
                p.strokeColor = colour;
                p.lineWidth = 2f;
                p.BeginPath();
                p.Arc(at, (d.rules.capturePointRadius + 0.5f) * px, 0f, 360f);
                p.Fill();
                p.Stroke();
            }

            // Buildings other than the halls (those are their own marks): squares the size of their footprint.
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Def == hallDef || b.Hp <= 0) continue;
                var def = d.buildings[b.Def];
                var colour = Palette.Team(b.Owner);
                if (!b.Complete) colour = Color.Lerp(colour, Color.white, 0.45f);
                p.fillColor = colour;
                var at = ToMinimap(new Vector3(b.Origin.X, 0f, b.Origin.Y + def.height));
                Rect(p, at.x, at.y, Mathf.Max(2.5f, def.width * px), Mathf.Max(2.5f, def.height * px));
            }

            // Units: dots with a dark rim, so red and blue both read on the ground.
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (u.Hp <= 0 || u.IsHero) continue;
                var at = ToMinimap(WorldSpace.FromMilli(u.Pos));
                p.fillColor = new Color(0.08f, 0.05f, 0.03f, 0.9f);
                if (Camps.IsBossUnit(s, d, u))
                {
                    // The Thunderbird: a big amber square.
                    Rect(p, at.x - 4.5f, at.y - 4.5f, 9f, 9f);
                    p.fillColor = Palette.Team(u.Owner);
                    Rect(p, at.x - 3.4f, at.y - 3.4f, 6.8f, 6.8f);
                    continue;
                }
                Rect(p, at.x - 2.2f, at.y - 2.2f, 4.4f, 4.4f);
                p.fillColor = Palette.Team(u.Owner);
                Rect(p, at.x - 1.4f, at.y - 1.4f, 2.8f, 2.8f);
            }

            // The Badlands train while it runs: a dark bar with a hot core along the track it covers.
            if (TrainSystem.Body(s, d, out long trainLo, out long trainHi))
            {
                long len = TrainSystem.Length(s);
                var a = ToMinimap(WorldSpace.FromMilli(TrainSystem.PointAt(s, System.Math.Max(0, trainLo), 0)));
                var b = ToMinimap(WorldSpace.FromMilli(TrainSystem.PointAt(s, System.Math.Min(len, trainHi), 0)));
                p.lineCap = LineCap.Round;
                p.strokeColor = new Color(0.08f, 0.05f, 0.03f, 0.95f);
                p.lineWidth = 6f;
                p.BeginPath(); p.MoveTo(a); p.LineTo(b); p.Stroke();
                p.strokeColor = new Color(1f, 0.78f, 0.3f);
                p.lineWidth = 3f;
                p.BeginPath(); p.MoveTo(a); p.LineTo(b); p.Stroke();
            }

            // Heroes on top: a larger dot with a ring in the owner's colour.
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (u.Hp <= 0 || !u.IsHero) continue;
                var at = ToMinimap(WorldSpace.FromMilli(u.Pos));
                p.fillColor = new Color(0.08f, 0.05f, 0.03f, 0.95f);
                Rect(p, at.x - 3.6f, at.y - 3.6f, 7.2f, 7.2f);
                p.fillColor = Palette.Team(u.Owner);
                Rect(p, at.x - 2.6f, at.y - 2.6f, 5.2f, 5.2f);
                p.strokeColor = Color.Lerp(Palette.Team(u.Owner), Color.white, 0.2f);
                p.lineWidth = 1.8f;
                p.BeginPath();
                p.Arc(at, 6.5f, 0f, 360f);
                p.Stroke();
            }

            DrawTarget(m, p, px);
            DrawPings(p, px);
        }

        // The human's march target: a ring in the team colour round the point or hall, as on the map.
        void DrawTarget(Match m, Painter2D p, float px)
        {
            var s = m.State;
            int player = runner.HumanPlayer;
            int target = s.Players[player].TargetId;
            var hallDef = m.Defs.buildings[DefIndex.Building(m.Defs, Sim.Placement.TownHallId)];
            Vector3 world;
            float radius;
            if (target >= 0 && target < s.Points.Length)
            {
                world = WorldSpace.TileCenter(s.Points[target].Pos);
                radius = m.Defs.rules.capturePointRadius + 2f;
            }
            else
            {
                int hallOf = target == s.Points.Length ? 1 - player : player;
                if (hallOf < 0 || hallOf >= s.Map.TownHalls.Length) return;
                world = WorldSpace.FootprintCenter(s.Map.TownHalls[hallOf], hallDef.width, hallDef.height);
                radius = hallDef.width * 0.5f + 2.5f;
            }
            p.strokeColor = Color.Lerp(Palette.Team(player), Color.white, 0.25f);
            p.lineWidth = 2f;
            p.BeginPath();
            p.Arc(ToMinimap(world), radius * px, 0f, 360f);
            p.Stroke();
        }

        void DrawPings(Painter2D p, float px)
        {
            float now = Time.unscaledTime;
            for (int i = 0; i < MaxPings; i++)
            {
                float age = now - pingTime[i];
                if (pingTime[i] <= 0f || age < 0f || age > PingSeconds) continue;
                float f = age / PingSeconds;
                p.strokeColor = new Color(1f, 0.25f, 0.18f, 1f - f);
                p.lineWidth = 2.5f;
                p.BeginPath();
                p.Arc(ToMinimap(pingAt[i]), (2f + f * 7f) * px, 0f, 360f);
                p.Stroke();
            }
        }

        static void Rect(Painter2D p, float x, float y, float w, float h)
        {
            p.BeginPath();
            p.MoveTo(new Vector2(x, y));
            p.LineTo(new Vector2(x + w, y));
            p.LineTo(new Vector2(x + w, y + h));
            p.LineTo(new Vector2(x, y + h));
            p.ClosePath();
            p.Fill();
        }

        // The camera's view: where the screen's corners meet the ground.
        void DrawView(MeshGenerationContext ctx)
        {
            if (cam == null || runner.Match == null) return;
            var plane = new Plane(Vector3.up, Vector3.zero);
            for (int i = 0; i < 4; i++)
            {
                var vp = new Vector3(i == 1 || i == 2 ? 1f : 0f, i >= 2 ? 1f : 0f, 0f);
                var ray = cam.ViewportPointToRay(vp);
                float dist;
                if (!plane.Raycast(ray, out dist)) dist = cam.farClipPlane * 0.5f;
                viewCorners[i] = ToMinimap(ray.GetPoint(Mathf.Min(dist, cam.farClipPlane)));
            }
            var p = ctx.painter2D;
            p.strokeColor = new Color(1f, 1f, 1f, 0.95f);
            p.lineWidth = 1.6f;
            p.BeginPath();
            p.MoveTo(viewCorners[0]);
            p.LineTo(viewCorners[1]);
            p.LineTo(viewCorners[2]);
            p.LineTo(viewCorners[3]);
            p.ClosePath();
            p.Stroke();
        }
    }
}
