using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// HUD v2: the map sits bottom left; heroes are 14 px heads (a ring for your side, a square for theirs, hidden while
    /// dead), lane towers 12 px glyphs that grey out with a cross when they fall, camps a tent with a bone ring filling
    /// while they respawn, the Thunderbird pit a bird (brass while up) with its timer; team calls are pins with the
    /// call's glyph and one expanding ring; Alt+click raises <see cref="AltClicked"/> (a call there); the camera frame
    /// is cream. Colours follow <see cref="HudArt"/> (yours orange, theirs sky blue, neutral bone).
    /// The minimap in the HUD's top-left corner (Hud.uxml "minimap"). A terrain layer (ground, forest, fertile soil,
    /// gold veins, the roads, both build zones outlined) is a texture made once per map; over it, redrawn a few times
    /// a second from the match state, buildings as team-coloured squares (town halls larger), units as dots, capture
    /// points as rings in their owner's colour, the human's march target, alert pings, and the camera's view as a
    /// white outline (redrawn when the camera moves). A press or drag on it moves the camera there; it takes the
    /// pointer, so the click never reaches the world. Read-only over the match.
    /// Playtest ("on minimap my heroes should always be visible", "towers fall and I did not notice"): the viewing
    /// side's hero heads are the last glyphs drawn (over the enemy's heads, the towers, the camps and the pins) and a
    /// little larger, and a hero of yours that is down stays on the map, dimmed, where it fell; over everything, heads
    /// included, sits the alert layer: a red dot with a pulsing ring where one of your buildings is under attack
    /// (<see cref="Alert"/>, fed by <see cref="TownAlert"/>).
    /// </summary>
    public sealed class Minimap
    {
        const float MarksEverySeconds = 0.2f;
        const float PingSeconds = 2f;
        const int PixelsPerTile = 2;
        const int MaxPings = 4;

        readonly MatchRunner runner;
        readonly VisualElement map, marks, view;
        readonly VisualElement[] hallMarks = new VisualElement[Sides.MaxSeats];
        Texture2D terrain;
        MapDef terrainFor;
        // Land round: the terrain picture's own pixels, and the state of the woods drawn on it.
        Color32[] terrainPixels;
        int landVersion;
        int zoneKey; // land round: the towns' sizes drawn on it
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
        const float CallSeconds = 4f;
        readonly Vector3[] callAt = new Vector3[MaxPings];
        readonly float[] callTime = new float[MaxPings];
        readonly VisualElement[] callPins = new VisualElement[MaxPings];
        readonly string[] callGlyph = new string[MaxPings];
        int callNext;
        readonly System.Collections.Generic.List<VisualElement> heads = new System.Collections.Generic.List<VisualElement>();
        readonly System.Collections.Generic.List<string> headFace = new System.Collections.Generic.List<string>();
        readonly System.Collections.Generic.List<VisualElement> towerMarks = new System.Collections.Generic.List<VisualElement>();
        readonly System.Collections.Generic.List<VisualElement> campMarks = new System.Collections.Generic.List<VisualElement>();
        readonly System.Collections.Generic.List<Vector3> headAt = new System.Collections.Generic.List<Vector3>();
        readonly System.Collections.Generic.List<bool> headSeen = new System.Collections.Generic.List<bool>();
        Label bossTime;
        VisualElement glyphs, fog;
        Texture2D unseen;
        int unseenLook = -1, unseenRow;
        bool unseenOn;
        BuildingViews buildingViews;

        /// <summary>How many under-attack markers can show at once (the oldest gives way).</summary>
        public const int MaxAlerts = 6;
        /// <summary>How long a marker pulses for a building under attack, and for one that fell.</summary>
        public const float AlertSeconds = 5f, FellSeconds = 8f;
        const float AlertPulseSeconds = 0.9f, AlertSide = 20f;
        VisualElement alertLayer;
        readonly VisualElement[] alertMarks = new VisualElement[MaxAlerts];
        readonly VisualElement[] alertRings = new VisualElement[MaxAlerts];
        readonly Vector3[] alertAt = new Vector3[MaxAlerts];
        readonly float[] alertTime = new float[MaxAlerts], alertFor = new float[MaxAlerts];
        readonly bool[] alertLive = new bool[MaxAlerts];
        int alertsLive;

        /// <summary>How many under-attack markers are showing.</summary>
        public int LiveAlerts { get { return alertsLive; } }

        /// <summary>Alt+click on the map: the ground point, for a team call there.</summary>
        public event System.Action<Vector3> AltClicked;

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
            // Fog of war: the land in black and white, over the coloured one and under every mark.
            fog = new VisualElement { name = "minimap-fog", pickingMode = PickingMode.Ignore };
            fog.AddToClassList("minimap__layer");
            fog.style.display = DisplayStyle.None;
            map.Insert(0, fog);
            view = new VisualElement { name = "minimap-view", pickingMode = PickingMode.Ignore };
            view.AddToClassList("minimap__layer");
            view.generateVisualContent += DrawView;
            map.Add(view);
            for (int i = 0; i < hallMarks.Length; i++)
            {
                var hall = new VisualElement { name = "minimap-hall-" + i, pickingMode = PickingMode.Ignore };
                hall.AddToClassList("minimap__hall");
                hall.style.backgroundColor = HudArt.Side(i, runner.HumanPlayer);
                map.Add(hall);
                hallMarks[i] = hall;
            }
            glyphs = new VisualElement { name = "minimap-glyphs", pickingMode = PickingMode.Ignore };
            glyphs.AddToClassList("minimap__layer");
            map.Add(glyphs);
            for (int i = 0; i < MaxPings; i++)
            {
                var pin = new VisualElement { pickingMode = PickingMode.Ignore };
                pin.AddToClassList("minimap__pin");
                pin.AddToClassList("hidden");
                glyphs.Add(pin);
                callPins[i] = pin;
            }
            // The alert layer: the last child, so it draws over the heads and everything else.
            alertLayer = new VisualElement { name = "minimap-alerts", pickingMode = PickingMode.Ignore };
            alertLayer.AddToClassList("minimap__layer");
            map.Add(alertLayer);
            for (int i = 0; i < MaxAlerts; i++)
            {
                var mark = new VisualElement { name = "minimap-alert-" + i, pickingMode = PickingMode.Ignore };
                mark.AddToClassList("minimap__alert");
                mark.AddToClassList("hidden");
                var ring = new VisualElement { pickingMode = PickingMode.Ignore };
                ring.AddToClassList("minimap__alert-ring");
                mark.Add(ring);
                var dot = new VisualElement { pickingMode = PickingMode.Ignore };
                dot.AddToClassList("minimap__alert-dot");
                mark.Add(dot);
                alertLayer.Add(mark);
                alertMarks[i] = mark;
                alertRings[i] = ring;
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

        /// <summary>Puts another part's mark on the map: over the land and the painted marks, under the towers, the
        /// heads and the alerts, so nothing covers a hero.</summary>
        public void AddMark(VisualElement mark) { map.Insert(map.IndexOf(glyphs), mark); }

        /// <summary>The element that takes clicks and shows the map.</summary>
        public VisualElement Map { get { return map; } }

        /// <summary>Marks a spot on the minimap with a short expanding ring (the town-under-attack alert).</summary>
        public void Ping(Vector3 world)
        {
            pingAt[pingNext] = world;
            pingTime[pingNext] = ViewClock.Time;
            pingNext = (pingNext + 1) % MaxPings;
        }

        /// <summary>
        /// One of the viewer's buildings is under attack there (fell: it has just fallen): a red dot with a pulsing
        /// ring, over everything else on the map, for <see cref="AlertSeconds"/> (<see cref="FellSeconds"/> for a
        /// fall). A spot already marked is marked afresh instead of twice; with every marker in use the oldest gives
        /// way. How often a building may raise one is <see cref="Sim.AttackAlerts"/>'s business.
        /// </summary>
        public void Alert(Vector3 world, bool fell = false)
        {
            int slot = -1;
            float oldest = float.MaxValue;
            for (int i = 0; i < MaxAlerts; i++)
            {
                if (alertLive[i] && (alertAt[i] - world).sqrMagnitude < 0.25f) { slot = i; break; }
                float t = alertLive[i] ? alertTime[i] : float.MinValue;
                if (t < oldest) { oldest = t; slot = i; }
            }
            if (!alertLive[slot]) { alertLive[slot] = true; alertsLive++; }
            alertAt[slot] = world;
            alertTime[slot] = Time.unscaledTime;
            alertFor[slot] = fell ? FellSeconds : AlertSeconds;
            alertMarks[slot].EnableInClassList("fell", fell);
            alertMarks[slot].RemoveFromClassList("hidden");
            float size = map.contentRect.width;
            if (!float.IsNaN(size) && size > 0f && runner.Match != null) Put(alertMarks[slot], ToMinimap(world), AlertSide);
        }

        /// <summary>Whether a marker is showing within a tile of this spot (for tests).</summary>
        public bool AlertShownAt(Vector3 world)
        {
            for (int i = 0; i < MaxAlerts; i++)
                if (alertLive[i] && (alertAt[i] - world).sqrMagnitude < 1f) return true;
            return false;
        }

        // Per frame, and only while a marker shows: the ring grows and fades once every AlertPulseSeconds. Scale and
        // opacity only (no layout, nothing allocated); a marker past its time is hidden.
        void PulseAlerts()
        {
            float now = Time.unscaledTime;
            for (int i = 0; i < MaxAlerts; i++)
            {
                if (!alertLive[i]) continue;
                float age = now - alertTime[i];
                if (age < 0f || age > alertFor[i])
                {
                    alertLive[i] = false;
                    alertsLive--;
                    alertMarks[i].AddToClassList("hidden");
                    continue;
                }
                float f = Mathf.Repeat(age, AlertPulseSeconds) / AlertPulseSeconds;
                float k = 0.5f + f * 1.5f;
                alertRings[i].style.scale = new Scale(new Vector3(k, k, 1f));
                alertRings[i].style.opacity = 1f - f * f;
            }
        }

        /// <summary>A team call: a pin with the call's glyph and one expanding ring, for 4 s.</summary>
        public void PingCall(Vector3 world, string glyphClass)
        {
            int i = callNext;
            callNext = (callNext + 1) % MaxPings;
            callAt[i] = world;
            callTime[i] = ViewClock.Time;
            if (callGlyph[i] != null) callPins[i].RemoveFromClassList(callGlyph[i]);
            callGlyph[i] = glyphClass;
            callPins[i].AddToClassList(glyphClass);
            callPins[i].RemoveFromClassList("hidden");
            marksAt = -1f;
        }

        public void Update(Match m, Camera camera)
        {
            var s = m.State;
            if (camera != cam) { cam = camera; rts = cam != null ? cam.GetComponent<RtsCamera>() : null; }
            if (terrainFor != s.Map || zoneKey != TownGrowth.Key(s, m.Defs)) BuildTerrain(m);
            else if (landVersion != s.Land.Version) DrawFelled(s);
            float size = map.contentRect.width;
            if (float.IsNaN(size) || size <= 0f) return;
            if (alertsLive > 0) PulseAlerts();
            PaintUnseen(s.Map);

            if (Time.unscaledTime >= marksAt + MarksEverySeconds || size != shownSize)
            {
                marksAt = Time.unscaledTime;
                marks.MarkDirtyRepaint();
                PlaceHalls(m, size);
                PlaceGlyphs(m, size);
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
            if (e.altKey)
            {
                if (AltClicked != null && runner.Match != null) AltClicked(ToWorld(e.localPosition));
                e.StopPropagation();
                return;
            }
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
            zoneKey = TownGrowth.Key(m.State, m.Defs);
            DestroyTerrain();
            int w = mapDef.Width * PixelsPerTile, h = mapDef.Height * PixelsPerTile;
            terrain = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "Minimap terrain", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[w * h];
            bool bog = MapTerrainView.LayoutOf(mapDef) == MapLayout.BlackSpire;
            for (int py = 0; py < h; py++)
                for (int px = 0; px < w; px++)
                    pixels[py * w + px] = Land.Stump(m.State, px / PixelsPerTile, py / PixelsPerTile) ? TileColour(Sim.Terrain.Grass, bog) : TileColour(mapDef.At(px / PixelsPerTile, py / PixelsPerTile), bog);

            var roads = MapView.RoadLines(mapDef);
            var road = (Color32)Palette.Road;
            for (int i = 0; i + 1 < roads.Length; i += 2) Line(pixels, w, h, roads[i] * PixelsPerTile, roads[i + 1] * PixelsPerTile, 1.6f, road);
            if (FrontierView.Railed(mapDef)) // content wave: the rail beds
                for (int i = 0; i + 1 < roads.Length; i += 2) Line(pixels, w, h, roads[i] * PixelsPerTile, roads[i + 1] * PixelsPerTile, 0.8f, (Color32)Palette.Iron);

            // Zone outlines: a pixel inside a zone with a neighbour outside it.
            for (int player = 0; player < m.State.Players.Length; player++)
            {
                var edge = (Color32)Color.Lerp(HudArt.Side(player, runner.HumanPlayer), Color.white, 0.35f);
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
            terrain.Apply(false, !Land.On(m.State));
            terrainPixels = pixels; landVersion = m.State.Land.Version;
            BuildUnseen(pixels, w, h);
            map.style.backgroundImage = new StyleBackground(terrain);
        }

        // Land round: felled forest turns from pine to open ground; roads and zone edges drawn over it stay.
        void DrawFelled(MatchState s)
        {
            landVersion = s.Land.Version;
            if (terrain == null || terrainPixels == null || !Land.On(s)) return;
            int w = s.Map.Width * PixelsPerTile;
            Color32 pine = Palette.Pine, open = TileColour(Sim.Terrain.Grass, MapTerrainView.LayoutOf(s.Map) == MapLayout.BlackSpire);
            bool changed = false;
            foreach (int tile in s.Land.Cut)
            {
                int tx = tile % s.Map.Width, ty = tile / s.Map.Width;
                bool stump = Land.Stump(s, tx, ty);
                Color32 from = stump ? pine : open, to = stump ? open : pine;
                for (int k = 0; k < PixelsPerTile * PixelsPerTile; k++)
                {
                    int i = (ty * PixelsPerTile + k / PixelsPerTile) * w + tx * PixelsPerTile + k % PixelsPerTile;
                    var c = terrainPixels[i];
                    if (c.r != from.r || c.g != from.g || c.b != from.b) continue;
                    terrainPixels[i] = to;
                    changed = true;
                }
            }
            if (!changed) return;
            terrain.SetPixels32(terrainPixels);
            terrain.Apply(false, false);
        }

        // The land in black and white, as clear as the coloured one under it but darker; PaintUnseen lays it on by how
        // little is seen.
        void BuildUnseen(Color32[] land, int w, int h)
        {
            unseen = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "Minimap unseen", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = unseen.GetRawTextureData<Color32>();
            for (int i = 0; i < land.Length; i++)
            {
                var c = land[i];
                byte g = (byte)(((c.r * 54 + c.g * 183 + c.b * 19) >> 8) * 62 / 100);
                px[i] = new Color32(g, g, g, 255);
            }
            unseen.Apply(false);
            fog.style.backgroundImage = new StyleBackground(unseen);
            unseenLook = -1; unseenRow = 0;
        }

        // After every look of the fog's, a quarter of the picture a frame. Nothing is allocated.
        void PaintUnseen(MapDef mapDef)
        {
            bool on = FogOfWar.On && unseen != null;
            if (on != unseenOn) { unseenOn = on; fog.style.display = on ? DisplayStyle.Flex : DisplayStyle.None; unseenLook = -1; unseenRow = 0; }
            if (!on) return;
            int look = FogOfWar.Current.Looks;
            if (unseenRow == 0 && look == unseenLook) return;
            bool whole = unseenLook < 0;
            if (unseenRow == 0) unseenLook = look;
            var dark = FogOfWar.Dark;
            var px = unseen.GetRawTextureData<Color32>();
            int tw = mapDef.Width, th = mapDef.Height, w = tw * PixelsPerTile, h = th * PixelsPerTile;
            int end = whole ? h : Mathf.Min(h, unseenRow + (h + 3) / 4);
            for (int y = unseenRow; y < end; y++)
            {
                // Two pixels a tile: each lies a quarter of the way to the next tile on its side.
                int ty = y / PixelsPerTile, ny = Mathf.Clamp((y & 1) == 0 ? ty - 1 : ty + 1, 0, th - 1);
                for (int x = 0; x < w; x++)
                {
                    int tx = x / PixelsPerTile, nx = (x & 1) == 0 ? tx - 1 : tx + 1;
                    if (nx < 0) nx = 0; else if (nx >= tw) nx = tw - 1;
                    int a = 9 * dark[ty * tw + tx] + 3 * (dark[ty * tw + nx] + dark[ny * tw + tx]) + dark[ny * tw + nx];
                    int i = y * w + x;
                    var c = px[i];
                    c.a = (byte)(a >> 4);
                    px[i] = c;
                }
            }
            unseenRow = end >= h ? 0 : end;
            if (unseenRow == 0) unseen.Apply(false);
        }

        // Set structures nobody has seen yet: there, but in no side's colour.
        static readonly Color Unscouted = new Color(0.78f, 0.78f, 0.78f);

        void DestroyTerrain()
        {
            if (terrain != null) Object.Destroy(terrain);
            terrain = null;
            if (unseen != null) Object.Destroy(unseen);
            unseen = null;
        }

        static bool InZone(Match m, int player, int x, int y)
        {
            return m.State.Map.InBounds(x, y) && Sim.Placement.InZone(m.State, m.Defs, player, new TilePos(x, y));
        }

        static Color32 TileColour(Sim.Terrain t, bool bog)
        {
            if (bog && t != Sim.Terrain.GoldVein && t != Sim.Terrain.Fertile && t != Sim.Terrain.Forest) return MapTerrainView.PreviewColor(MapLayout.BlackSpire, t, Palette.Terrain(t)); // the final battle: black water in a dark bog
            switch (t)
            {
                case Sim.Terrain.Forest: return Palette.Pine;
                case Sim.Terrain.GoldVein: return Palette.GoldFleck;
                case Sim.Terrain.Fertile: return Palette.FertileSoil;
                case Sim.Terrain.Ice: case Sim.Terrain.Lava: return HazardTerrainView.PreviewColor(t); // hazards round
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
                bool known = HudArt.Friend(i, runner.HumanPlayer) || FogOfWar.Seen(WorldSpace.TileCenter(s.Map.TownHalls[i])); // fog of war
                hallMarks[i].style.backgroundColor = known ? HudArt.Side(i, runner.HumanPlayer) : Unscouted;
                var at = ToMinimap(WorldSpace.FootprintCenter(s.Map.TownHalls[i], hallDef.width, hallDef.height));
                float side = Mathf.Max(7f, hallDef.width * px + 2f);
                hallMarks[i].style.left = at.x - side * 0.5f;
                hallMarks[i].style.top = at.y - side * 0.5f;
                hallMarks[i].style.width = side;
                hallMarks[i].style.height = side;
            }
        }

        // Heads, tower and camp glyphs, the boss pit and the call pins: small elements over the painted marks.
        void PlaceGlyphs(Match m, float size)
        {
            var s = m.State;
            var d = m.Defs;
            int me = runner.HumanPlayer;
            // Heroes: one head per hero, the silhouette in a ring (yours) or a square (theirs). An enemy's head hides
            // while it is dead; yours stays, dimmed, where it fell. Yours are restacked to the front of the glyphs
            // whenever heads are made, so nothing but an alert ever covers them.
            bool made = heads.Count < s.Heroes.Length;
            while (heads.Count < s.Heroes.Length)
            {
                var head = new VisualElement { name = "minimap-head-" + heads.Count, pickingMode = PickingMode.Ignore };
                head.AddToClassList("minimap__head");
                head.Add(HudArt.Icon(null, "minimap__face"));
                glyphs.Add(head);
                heads.Add(head);
                headFace.Add(null);
                headAt.Add(Vector3.zero);
                headSeen.Add(false);
            }
            if (made)
                for (int i = 0; i < heads.Count && i < s.Heroes.Length; i++)
                    if (HudArt.Friend(s.Heroes[i].Owner, me)) heads[i].BringToFront();
            for (int i = 0; i < heads.Count; i++)
            {
                var h = i < s.Heroes.Length ? s.Heroes[i] : null;
                var u = h != null ? HeroSystem.HeroUnit(s, h) : null;
                bool mine = h != null && HudArt.Friend(h.Owner, me);
                if (u != null && FogOfWar.Hides(h.Owner, u.Pos)) u = null; // fog of war: an enemy's head only in sight
                if (u != null) { headAt[i] = WorldSpace.FromMilli(u.Pos); headSeen[i] = true; }
                bool down = u == null && mine && headSeen[i];
                heads[i].EnableInClassList("hidden", u == null && !down);
                heads[i].EnableInClassList("down", down);
                if (u == null && !down) continue;
                string face = HudArt.Portrait(d, h.Def);
                if (face != headFace[i])
                {
                    var f = heads[i][0];
                    if (headFace[i] != null) f.RemoveFromClassList(headFace[i]);
                    f.AddToClassList(face);
                    headFace[i] = face;
                }
                heads[i].EnableInClassList("ally", mine);
                heads[i].EnableInClassList("enemy", !mine);
                if (!mine || down) Put(heads[i], ToMinimap(headAt[i]), mine ? HeadSide : 14f);
            }
            SpreadHeads(s, me, size);

            // Lane towers, standing or fallen (a fallen tower stays on the map, grey with a cross).
            var ev = MatchEvents.Current;
            int nTowers = ev != null ? ev.Towers.Count : 0;
            while (towerMarks.Count < nTowers)
            {
                var t = HudArt.Icon("icon-i-tower", "minimap__tower");
                var cross = HudArt.Icon("icon-i-x", "minimap__cross");
                t.Add(cross);
                glyphs.Insert(0, t);
                towerMarks.Add(t);
            }
            for (int i = 0; i < towerMarks.Count; i++)
            {
                bool shown = i < nTowers;
                towerMarks[i].EnableInClassList("hidden", !shown);
                if (!shown) continue;
                var tm = ev.Towers[i];
                towerMarks[i].EnableInClassList("fallen", !tm.Standing);
                towerMarks[i].style.unityBackgroundImageTintColor = !tm.Standing ? HudArt.Fallen : HudArt.Friend(tm.Owner, me) || FogOfWar.Seen(tm.At) ? HudArt.Side(tm.Owner, me) : Unscouted; // fog of war
                Put(towerMarks[i], ToMinimap(tm.At), 12f);
            }

            // Camps: a tent; the Thunderbird's pit a bird, grey with the time under it, brass while it is up.
            int nCamps = s.Lane != null ? s.Lane.Camps.Length : 0;
            while (campMarks.Count < nCamps)
            {
                var c = HudArt.Icon(null, "minimap__camp");
                glyphs.Insert(0, c);
                campMarks.Add(c);
            }
            NoteCamps(s);
            for (int i = 0; i < campMarks.Count; i++)
            {
                bool shown = i < nCamps;
                if (shown && !Camps.IsBoss(s, d, i) && !FogOfWar.Seen(WorldSpace.TileCenter(s.Lane.Camps[i].Pos))) shown = false;
                campMarks[i].EnableInClassList("hidden", !shown);
                if (!shown) continue;
                var camp = s.Lane.Camps[i];
                bool boss = Camps.IsBoss(s, d, i);
                campMarks[i].EnableInClassList("icon-i-boss", boss);
                campMarks[i].EnableInClassList("icon-i-camp", !boss);
                campMarks[i].EnableInClassList("minimap__boss", boss);
                campMarks[i].EnableInClassList("up", boss ? camp.Up : CampUp(s, i));
                var at = ToMinimap(WorldSpace.TileCenter(camp.Pos));
                Put(campMarks[i], at, boss ? 16f : 12f);
                if (!boss) continue;
                if (bossTime == null)
                {
                    bossTime = new Label { name = "minimap-boss-time", pickingMode = PickingMode.Ignore };
                    bossTime.AddToClassList("minimap__boss-time");
                    glyphs.Insert(glyphs.IndexOf(callPins[0]), bossTime); // under the pins and the heads
                }
                // wiring: the timer needs a working Telegraph Office (where the match has support buildings).
                bool wired = SupportSystem.Side(s, me) == null || SupportSystem.Has(s, d, me, SupportSystem.Telegraph);
                bossTime.EnableInClassList("hidden", camp.Up || !wired);
                if (!camp.Up && wired)
                {
                    bossTime.text = HudArt.Clock(HudArt.Seconds(camp.RespawnTicks));
                    bossTime.style.left = at.x - 20f;
                    bossTime.style.top = at.y + 8f;
                }
            }
            if (bossTime != null && nCamps == 0) bossTime.AddToClassList("hidden");

            // Call pins: up for 4 s.
            float now = ViewClock.Time;
            for (int i = 0; i < MaxPings; i++)
            {
                bool live = callTime[i] > 0f && now - callTime[i] <= CallSeconds;
                callPins[i].EnableInClassList("hidden", !live);
                if (live) Put(callPins[i], ToMinimap(callAt[i]) + new Vector2(0f, -8f), 16f);
            }

            // Alert markers follow the map's size.
            if (alertsLive > 0)
                for (int i = 0; i < MaxAlerts; i++)
                    if (alertLive[i]) Put(alertMarks[i], ToMinimap(alertAt[i]), AlertSide);
        }

        // ---------------- Own heads, each in view ----------------

        const float HeadSide = 16f, HeadApart = 10f;
        Vector2[] headSpot = new Vector2[10];

        // Playtest ("on minimap my heroes should always be visible"): heroes standing together sat exactly on top of
        // each other and only the last showed. Each living head of ours keeps its place if it is clear of those before
        // it (and of the fallen), else takes the nearest clear spot on a ring round it.
        void SpreadHeads(MatchState s, int me, float size)
        {
            if (headSpot.Length < heads.Count) headSpot = new Vector2[heads.Count];
            int placed = 0;
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < heads.Count && i < s.Heroes.Length; i++)
                {
                    if (s.Heroes[i].Owner != me || !headSeen[i]) continue;
                    bool up = HeroSystem.HeroUnit(s, s.Heroes[i]) != null;
                    if (up != (pass == 1)) continue;
                    var at = ToMinimap(headAt[i]);
                    if (up)
                    {
                        at = ClearSpot(at, placed, size);
                        Put(heads[i], at, HeadSide);
                    }
                    headSpot[placed++] = at;
                }
        }

        Vector2 ClearSpot(Vector2 at, int placed, float size)
        {
            if (IsClear(at, placed)) return at;
            for (int ring = 1; ring <= 2; ring++)
                for (int k = 0; k < 8; k++)
                {
                    float a = (k * 0.25f + (ring - 1) * 0.125f) * Mathf.PI, r = ring * (HeadApart + 1f);
                    var p = at + new Vector2(Mathf.Cos(a), -Mathf.Sin(a)) * r;
                    if (p.x < HeadSide * 0.5f || p.y < HeadSide * 0.5f || p.x > size - HeadSide * 0.5f || p.y > size - HeadSide * 0.5f) continue;
                    if (IsClear(p, placed)) return p;
                }
            return at;
        }

        bool IsClear(Vector2 p, int placed)
        {
            for (int i = 0; i < placed; i++) if ((headSpot[i] - p).sqrMagnitude < HeadApart * HeadApart) return false;
            return true;
        }

        // ---------------- Fog of war: the camps as last seen ----------------

        bool[] campDown = new bool[0];
        Match campsOf;

        // A camp somebody cleared out of our sight still shows as up until one of ours looks; one we saw down comes
        // back on its clock, which we know from then.
        void NoteCamps(MatchState s)
        {
            int n = s.Lane != null ? s.Lane.Camps.Length : 0;
            if (campDown.Length != n || campsOf != runner.Match) { campDown = new bool[n]; campsOf = runner.Match; }
            for (int i = 0; i < n; i++)
            {
                var c = s.Lane.Camps[i];
                if (c.Up) campDown[i] = false;
                else if (FogOfWar.Sees(WorldSpace.TileCenter(c.Pos))) campDown[i] = true;
            }
        }

        bool CampUp(MatchState s, int i) { return s.Lane.Camps[i].Up || (FogOfWar.On && (i >= campDown.Length || !campDown[i])); }

        static void Put(VisualElement e, Vector2 at, float side)
        {
            e.style.left = at.x - side * 0.5f;
            e.style.top = at.y - side * 0.5f;
            e.style.width = side;
            e.style.height = side;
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
            if (buildingViews == null) buildingViews = runner.GetComponent<BuildingViews>();
            var views = buildingViews;

            // Capture points: a ring in the owner's colour (neutral grey), filled faintly.
            for (int i = 0; i < s.Points.Length; i++)
            {
                var c = s.Points[i];
                var at = ToMinimap(WorldSpace.TileCenter(c.Pos));
                var colour = c.Owner >= 0 ? HudArt.Side(c.Owner, runner.HumanPlayer) : new Color(0.82f, 0.8f, 0.76f);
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
                if (def.laneTier > 0) continue; // a tower glyph of its own
                bool complete = b.Complete;
                if (FogOfWar.On && !HudArt.Friend(b.Owner, runner.HumanPlayer))
                {
                    // Fog of war: theirs once seen, and as it was then.
                    if (views == null || !views.TryGet(b.Id, out var v) || v == null) continue;
                    complete = v.Complete;
                }
                var colour = HudArt.Side(b.Owner, runner.HumanPlayer);
                if (Sim.Walls.IsPieceDef(s, b.Def)) colour = Color.Lerp(colour, Palette.Stone, 0.5f); // walls round: stone-tinted line
                if (!complete) colour = Color.Lerp(colour, Color.white, 0.45f);
                p.fillColor = colour;
                var at = ToMinimap(new Vector3(b.Origin.X, 0f, b.Origin.Y + def.height));
                Rect(p, at.x, at.y, Mathf.Max(2.5f, def.width * px), Mathf.Max(2.5f, def.height * px));
            }

            if (FogOfWar.On && views != null)
                for (int i = 0; i < views.Remembered.Count; i++)
                {
                    var v = views.Remembered[i];
                    if (v == null || v.Def == hallDef) continue;
                    var foot = v.Parts.Footprint;
                    p.fillColor = HudArt.Side(v.Owner, runner.HumanPlayer);
                    var at = ToMinimap(v.transform.localPosition + new Vector3(-foot.x * 0.5f, 0f, foot.y * 0.5f));
                    Rect(p, at.x, at.y, Mathf.Max(2.5f, foot.x * px), Mathf.Max(2.5f, foot.y * px));
                }

            // Units: dots with a dark rim, so red and blue both read on the ground.
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (u.Hp <= 0 || u.IsHero || FogOfWar.Hides(u.Owner, u.Pos)) continue;
                var at = ToMinimap(WorldSpace.FromMilli(u.Pos));
                p.fillColor = new Color(0.08f, 0.05f, 0.03f, 0.9f);
                if (Camps.IsNeutral(u)) continue; // camps and the Thunderbird have glyphs of their own
                var team = HudArt.Side(u.Owner, runner.HumanPlayer);
                if (HudArt.Friend(u.Owner, runner.HumanPlayer))
                {
                    // Your creeps are round, theirs square (team never depends on hue alone).
                    p.BeginPath(); p.Arc(at, 2.4f, 0f, 360f); p.Fill();
                    p.fillColor = team;
                    p.BeginPath(); p.Arc(at, 1.6f, 0f, 360f); p.Fill();
                    continue;
                }
                Rect(p, at.x - 2.2f, at.y - 2.2f, 4.4f, 4.4f);
                p.fillColor = team;
                Rect(p, at.x - 1.4f, at.y - 1.4f, 2.8f, 2.8f);
            }

            // Camps respawning: a bone ring that fills as they come back.
            if (s.Lane != null)
                for (int i = 0; i < s.Lane.Camps.Length; i++)
                {
                    var camp = s.Lane.Camps[i];
                    if (CampUp(s, i) || Camps.IsBoss(s, d, i)) continue;
                    var kind = d.lane.campKinds[camp.Kind];
                    float full = Mathf.Max(1, kind.respawnTicks);
                    float done = Mathf.Clamp01(1f - camp.RespawnTicks / full);
                    var at = ToMinimap(WorldSpace.TileCenter(camp.Pos));
                    p.strokeColor = HudArt.Neutral;
                    p.lineWidth = 1.6f;
                    p.BeginPath();
                    p.Arc(at, 7.5f, -90f, -90f + 360f * done);
                    p.Stroke();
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

            FrontierView.DrawOnMinimap(p, s, d, this); // content wave: the Night Freight, or the bed it is whistled for

            // Loop-shop round: supply wagons on the road, a brass diamond round the team colour.
            if (s.Shop != null)
                for (int w = 0; w < s.Shop.Players.Length; w++)
                {
                    var cart = s.Shop.Players[w].Wagon.Cart;
                    if (cart == null || FogOfWar.Hides(w, cart.Pos)) continue;
                    var at = ToMinimap(WorldSpace.FromMilli(cart.Pos));
                    p.fillColor = HudArt.Brass;
                    p.BeginPath(); p.MoveTo(at + new Vector2(0f, -5f)); p.LineTo(at + new Vector2(5f, 0f)); p.LineTo(at + new Vector2(0f, 5f)); p.LineTo(at + new Vector2(-5f, 0f)); p.ClosePath(); p.Fill();
                    p.fillColor = HudArt.Side(w, runner.HumanPlayer);
                    p.BeginPath(); p.MoveTo(at + new Vector2(0f, -2.8f)); p.LineTo(at + new Vector2(2.8f, 0f)); p.LineTo(at + new Vector2(0f, 2.8f)); p.LineTo(at + new Vector2(-2.8f, 0f)); p.ClosePath(); p.Fill();
                }
            // House rules: a coin for each gold sack on the ground, a brass ring and four ticks round a hero with a bounty on it.
            var rules = s.HouseRules;
            for (int i = 0; i < rules.Sacks.Count; i++)
            {
                if (!FogOfWar.Sees(WorldSpace.FromMilli(rules.Sacks[i].Pos))) continue;
                var at = ToMinimap(WorldSpace.FromMilli(rules.Sacks[i].Pos));
                p.fillColor = new Color(0.08f, 0.05f, 0.03f, 0.95f);
                p.BeginPath(); p.Arc(at, 4.6f, 0f, 360f); p.Fill();
                p.fillColor = new Color(1f, 0.82f, 0.28f);
                p.BeginPath(); p.Arc(at, 3.2f, 0f, 360f); p.Fill();
            }
            for (int w = 0; w < rules.Marked.Length; w++)
            {
                var hero = rules.Marked[w] >= 0 ? HeroSystem.HeroUnit(s, s.Heroes[rules.Marked[w]]) : null;
                if (hero == null || FogOfWar.Hides(hero.Owner, hero.Pos)) continue;
                var at = ToMinimap(WorldSpace.FromMilli(hero.Pos));
                p.strokeColor = new Color(1f, 0.82f, 0.28f);
                p.lineWidth = 2f;
                p.BeginPath(); p.Arc(at, 12f, 0f, 360f); p.Stroke();
                p.BeginPath(); p.MoveTo(at + new Vector2(0f, -16f)); p.LineTo(at + new Vector2(0f, -12f)); p.Stroke();
                p.BeginPath(); p.MoveTo(at + new Vector2(0f, 16f)); p.LineTo(at + new Vector2(0f, 12f)); p.Stroke();
                p.BeginPath(); p.MoveTo(at + new Vector2(-16f, 0f)); p.LineTo(at + new Vector2(-12f, 0f)); p.Stroke();
                p.BeginPath(); p.MoveTo(at + new Vector2(16f, 0f)); p.LineTo(at + new Vector2(12f, 0f)); p.Stroke();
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
                int hallOf = target == s.Points.Length ? Sides.Rival(s, player) : player;
                if (hallOf < 0 || hallOf >= s.Map.TownHalls.Length) return;
                world = WorldSpace.FootprintCenter(s.Map.TownHalls[hallOf], hallDef.width, hallDef.height);
                radius = hallDef.width * 0.5f + 2.5f;
            }
            p.strokeColor = Color.Lerp(HudArt.Side(player, player), Color.white, 0.25f);
            p.lineWidth = 2f;
            p.BeginPath();
            p.Arc(ToMinimap(world), radius * px, 0f, 360f);
            p.Stroke();
        }

        void DrawPings(Painter2D p, float px)
        {
            float now = ViewClock.Time;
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
            for (int i = 0; i < MaxPings; i++)
            {
                float age = now - callTime[i];
                if (callTime[i] <= 0f || age < 0f || age > CallSeconds) continue;
                float f = Mathf.Repeat(age, 1.3f) / 1.3f;
                p.strokeColor = new Color(HudArt.Ally.r, HudArt.Ally.g, HudArt.Ally.b, 1f - f);
                p.lineWidth = 2f;
                p.BeginPath();
                p.Arc(ToMinimap(callAt[i]), 5f + f * 12f, 0f, 360f);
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
            p.strokeColor = new Color(0.96f, 0.91f, 0.79f, 0.95f); // cream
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
