using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// HUD v2: the map sits bottom left; heroes are 14 px heads (a ring for your side, a square for theirs, hidden while
    /// dead), lane towers 12 px glyphs that grey out with a cross when they fall, camps a small grey tent
    /// while somebody is there, the Thunderbird pit a bird (brass while up) with its timer; team calls are pins with the
    /// call's glyph and one expanding ring; Alt+click raises <see cref="AltClicked"/> (a call there); the camera frame
    /// is cream. Colours follow <see cref="HudArt"/> (yours orange, theirs sky blue, neutral bone).
    /// The minimap in the HUD's top-left corner (Hud.uxml "minimap"). A terrain layer (ground, forest, fertile soil,
    /// gold veins, the roads, both build zones outlined) is a texture made once per map; over it, redrawn a few times
    /// a second from the match state (each sign says at the pointer what it is, see <see cref="NameAt"/>), buildings as small grey squares (town halls large, in their colour), units as dots, capture
    /// points as rings in their owner's colour, the human's march target, alert pings, and the camera's view as a
    /// white outline (redrawn when the camera moves). A press or drag on it moves the camera there; it takes the
    /// pointer, so the click never reaches the world. Read-only over the match.
    /// Playtest ("on minimap my heroes should always be visible", "towers fall and I did not notice"): the viewing
    /// side's hero heads are the last glyphs drawn (over the enemy's heads, the towers, the camps and the pins) and a
    /// little larger, and a hero of yours that is down stays on the map, dimmed, where it fell. Under the glyphs lie the
    /// big marks of an attack (<see cref="Alert"/>, fed by <see cref="TownAlert"/>): a red disc round what is ours, a
    /// gold diamond round what is theirs, larger for our Town Hall and for a tower that falls; its place stays broken.
    /// </summary>
    public sealed class Minimap
    {
        const float MarksEverySeconds = 0.2f;
        const float PingSeconds = 2f;
        const int PixelsPerTile = 3;
        const int MaxPings = 4;

        readonly MatchRunner runner;
        readonly VisualElement map, marks, view;
        readonly VisualElement[] hallMarks = new VisualElement[Sides.MaxSeats];
        Texture2D terrain;
        MapDef terrainFor;
        // Land round: the terrain picture's own pixels, and the state of the woods drawn on it.
        Color32[] terrainPixels;
        // Land round: the colours a felled tile and a wooded one are drawn in, and what each tile of Land.Cut shows now (1 felled, 2 woods).
        Color felledColour, woodsColour;
        byte[] felledShown;
        int landVersion;
        int zoneKey; // land round: the towns' sizes drawn on it
        // The picture without the zones' outlines, each town's outline (pixels) and the size it was drawn for: a town
        // that grows has its own outline moved, and nothing else is painted again.
        Color32[] ground;
        List<int>[] zoneEdge = new List<int>[0];
        int[] zoneShape = new int[0];
        bool[] zoneTiles;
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
        readonly List<VisualElement> heads = new List<VisualElement>();
        readonly List<string> headFace = new List<string>();
        readonly List<VisualElement> towerMarks = new List<VisualElement>();
        readonly List<VisualElement> campMarks = new List<VisualElement>();
        readonly List<Vector3> headAt = new List<Vector3>();
        readonly List<bool> headSeen = new List<bool>();
        Label bossTime;
        VisualElement glyphs, fog;
        Texture2D unseen;
        int unseenLook = -1, unseenRow;
        bool unseenOn;
        BuildingViews buildingViews;

        /// <summary>How many attack marks can show at once.</summary>
        public const int MaxAlerts = 4;
        /// <summary>How long a mark stays after the last word of an attack, and after a fall.</summary>
        public const float AlertSeconds = 5f, FellSeconds = 8f;
        const float AlertPulseSeconds = 1.2f, AlertSide = 38f, HallSide = 48f, FellSide = 56f;
        readonly VisualElement[] alertMarks = new VisualElement[MaxAlerts];
        readonly Vector3[] alertAt = new Vector3[MaxAlerts];
        readonly float[] alertEnd = new float[MaxAlerts];
        /// <summary>What a mark tells, the most important last.</summary>
        public enum Alarm { None, Theirs, MyBuilding, MyTower, Fell, MyHall }
        readonly Alarm[] alertRank = new Alarm[MaxAlerts];

        /// <summary>Alt+click on the map: the ground point, for a team call there.</summary>
        public event System.Action<Vector3> AltClicked;

        // The core game's minimap: a touch more colour (Unlit, DrawEdge).
        readonly bool tinted;

        public Minimap(VisualElement frame, MatchRunner runner)
        {
            this.runner = runner;
            tinted = CoreScreen.On(runner);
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
            // Under the halls, towers and heads, so a mark hides none of them.
            var alertLayer = new VisualElement { name = "minimap-alerts", pickingMode = PickingMode.Ignore };
            alertLayer.AddToClassList("minimap__layer");
            map.Add(alertLayer);
            for (int i = 0; i < MaxAlerts; i++)
            {
                // The ring that goes out from it, the coloured shape, its dark middle.
                var mark = new VisualElement { name = "minimap-alert-" + i, pickingMode = PickingMode.Ignore };
                mark.AddToClassList("minimap__alert");
                mark.AddToClassList("hidden");
                foreach (var part in new[] { "ring", "shape", "middle" })
                {
                    var e = new VisualElement { pickingMode = PickingMode.Ignore };
                    e.AddToClassList("minimap__alert-" + part);
                    mark.Add(e);
                }
                alertLayer.Add(mark);
                alertMarks[i] = mark;
                Says(mark, () => mark.ClassListContains("theirs") ? "Their side is under attack here" : "Your side is under attack here");
            }
            for (int i = 0; i < hallMarks.Length; i++)
            {
                var hall = new VisualElement { name = "minimap-hall-" + i, pickingMode = PickingMode.Ignore };
                hall.AddToClassList("minimap__hall");
                hall.style.backgroundColor = HudArt.Side(i, runner.HumanPlayer);
                map.Add(hall);
                hallMarks[i] = hall;
                int seat = i;
                Says(hall, () => HudArt.Friend(seat, runner.HumanPlayer) ? "Your Town Hall" : "Enemy Town Hall");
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
            map.RegisterCallback<PointerDownEvent>(OnDown);
            map.RegisterCallback<PointerMoveEvent>(OnMove);
            map.RegisterCallback<PointerMoveEvent>(e => Rest(e.target == map ? NameAt(e.localPosition) : null));
            map.RegisterCallback<PointerLeaveEvent>(e => Rest(null));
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

        /// <summary>Marks a spot on the minimap with a short expanding ring (an event on the map).</summary>
        public void Ping(Vector3 world)
        {
            pingAt[pingNext] = world;
            pingTime[pingNext] = ViewClock.Time;
            pingNext = (pingNext + 1) % MaxPings;
        }

        /// <summary>
        /// A building of ours or theirs is attacked there, or a tower has just fallen. One place (half a mark) has one mark,
        /// the most important; with every mark in use a less important one gives way, else nothing new shows.
        /// </summary>
        public void Alert(Vector3 world, bool ours, Alarm rank)
        {
            float size = map.contentRect.width;
            if (float.IsNaN(size) || size <= 0f) return;
            int slot = -1;
            float nearest = AlertSide * 0.5f;
            var at = ToMinimap(world);
            for (int i = 0; i < MaxAlerts; i++)
            {
                float apart = (ToMinimap(alertAt[i]) - at).magnitude;
                if (alertRank[i] == Alarm.None || apart >= nearest) continue;
                nearest = apart;
                slot = i;
            }
            if (slot < 0)
            {
                slot = 0;
                for (int i = 1; i < MaxAlerts; i++) if (alertRank[i] < alertRank[slot]) slot = i;
                if (alertRank[slot] >= rank) return;
            }
            if (rank < alertRank[slot]) return;
            alertEnd[slot] = ViewClock.Time + (rank == Alarm.Fell ? FellSeconds : AlertSeconds);
            if (rank == alertRank[slot] && rank != Alarm.Fell) return; // it goes on
            alertRank[slot] = rank;
            alertAt[slot] = world;
            alertMarks[slot].EnableInClassList("theirs", !ours);
            alertMarks[slot].EnableInClassList("hall", rank == Alarm.MyHall);
            alertMarks[slot].RemoveFromClassList("hidden");
            Put(alertMarks[slot], at, SideOf(rank));
            for (var r = Alarm.Theirs; r <= Alarm.MyHall; r++)
                for (int i = 0; i < MaxAlerts; i++) if (alertRank[i] == r) alertMarks[i].BringToFront();
        }

        static float SideOf(Alarm rank) { return rank == Alarm.Fell ? FellSide : rank == Alarm.MyHall ? HallSide : AlertSide; }

        // Per frame: the ring goes out from each mark. Scale and opacity only (no layout, nothing allocated).
        void PulseAlerts()
        {
            float f = Mathf.Repeat(ViewClock.Time, AlertPulseSeconds) / AlertPulseSeconds, k = 1f + f * 0.9f;
            for (int i = 0; i < MaxAlerts; i++)
            {
                if (alertRank[i] == Alarm.None) continue;
                if (ViewClock.Time > alertEnd[i])
                {
                    alertRank[i] = Alarm.None;
                    alertMarks[i].AddToClassList("hidden");
                    continue;
                }
                alertMarks[i][0].style.scale = new Scale(new Vector3(k, k, 1f));
                alertMarks[i][0].style.opacity = 1f - f;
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
            if (terrainFor != s.Map) BuildTerrain(m);
            else
            {
                bool drawn = zoneKey != TownGrowth.Key(s, m.Defs) && MoveZones(m);
                if (landVersion != s.Land.Version) drawn |= DrawFelled(s);
                if (drawn) { terrain.SetPixels32(terrainPixels); terrain.Apply(false, false); }
            }
            float size = map.contentRect.width;
            if (float.IsNaN(size) || size <= 0f) return;
            PulseAlerts();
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

        // A pointer resting on a sign says what it is; a click on it still lands on the map, its parent.
        static void Says(VisualElement sign, System.Func<string> word)
        {
            sign.pickingMode = PickingMode.Position;
            HoverCard.Attach(sign, () => PanelKit.Words(word(), "board"));
        }

        // The painted signs of the last drawing: where, how far round, what each is.
        readonly List<(Vector2 At, float Round, string Word)> painted = new List<(Vector2, float, string)>();
        string resting;

        /// <summary>What the painted signs say, for tests.</summary>
        public IEnumerable<string> PaintedWords { get { foreach (var x in painted) yield return x.Word; } }

        /// <summary>The painted sign nearest to this place on the map, or null.</summary>
        public string NameAt(Vector2 at)
        {
            string word = null;
            float best = float.MaxValue;
            foreach (var x in painted)
            {
                float far = (x.At - at).magnitude;
                if (far > x.Round || far >= best) continue;
                best = far; word = x.Word;
            }
            if (word == null && runner.Match != null && runner.Match.State.Map.ResourcePoints != null)
                foreach (var spot in runner.Match.State.Map.ResourcePoints) // drawn by GatherHud
                    if ((ToMinimap(WorldSpace.TileCenter(spot.Pos)) - at).magnitude < 5f) return spot.Kind + " spot";
            return word;
        }

        void Rest(string word)
        {
            if (word == resting) return;
            resting = word;
            if (word == null) HoverCard.Leave(map);
            else HoverCard.Wait(map, () => resting == null ? null : PanelKit.Words(resting, "board"));
        }

        void OnDown(PointerDownEvent e)
        {
            if (e.button == 1 && runner.Match != null) StreamControls.NobodyIsSteered(runner.Match.State);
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

        // Owner: "lets also redo the minimaps to reflect the new graphics style." The terrain is a small painted map
        // in the world's look, made once per map: the layout's own ground (MapLook: red earth, sage scrub, snow, salt,
        // ash, bayou), broad and fine grain, woods darker in clumps, rock and cliffs in their stone with a light from
        // the upper left (a soft height field), water deepening from its shore, the lanes as worn tracks with darker
        // ruts, the rail beds as thin iron lines, the dry wash, both build zones outlined, and a darkened edge.
        void BuildTerrain(Match m)
        {
            var mapDef = m.State.Map;
            terrainFor = mapDef;
            zoneKey = TownGrowth.Key(m.State, m.Defs);
            DestroyTerrain();
            var layout = MapTerrainView.LayoutOf(mapDef);
            var look = MapLook.Of(mapDef);
            int mw = mapDef.Width, mh = mapDef.Height;
            int w = mw * PixelsPerTile, h = mh * PixelsPerTile;
            terrain = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "Minimap terrain", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[w * h];

            // Per tile: height (rock 1, woods a little, water below) and wetness, sampled smoothly per pixel.
            var height = new float[mw * mh];
            var wet = new float[mw * mh];
            var trees = new float[mw * mh];
            for (int ty = 0; ty < mh; ty++)
                for (int tx = 0; tx < mw; tx++)
                {
                    var t = mapDef.At(tx, ty);
                    height[ty * mw + tx] = t == Sim.Terrain.Mesa ? 1f : t == Sim.Terrain.Forest ? 0.22f : t == Sim.Terrain.Water ? -0.25f : t == Sim.Terrain.Dune ? 0.18f : 0f;
                    wet[ty * mw + tx] = t == Sim.Terrain.Water ? 1f : t == Sim.Terrain.Ford ? 0.5f : 0f;
                    trees[ty * mw + tx] = t == Sim.Terrain.Forest && !Land.Stump(m.State, tx, ty) ? 1f : 0f; // land round: felled woods are open ground
                }

            trees = Blur(trees, mw, mh, 2); // scattered forest tiles read as woods, not a checkerboard
            var rockBlur = Blur(height, mw, mh, 1);
            Color mesaSide = Swatches.ColorOf(look.MesaSide), mesaTop = Swatches.ColorOf(look.MesaTop);
            Color open = look.Grass, openDark = look.GrassDark, earth = look.Earth, earthDark = look.EarthDark;
            Color sand = look.Recolour ? look.Sand : look.GrassPatch, redRock = look.Recolour ? look.Rock : Palette.Mesa;
            Color woods = Color.Lerp(look.ForestFloor, Palette.Pine, 0.62f) * 0.78f, woodsDeep = Color.Lerp(Palette.Pine, Palette.Bark, 0.35f) * 0.62f;
            Color water = look.Water, deep = Color.Lerp(look.Water, new Color(0.10f, 0.16f, 0.20f), 0.45f), foam = Color.Lerp(look.Water, Color.white, 0.35f);
            Color stone = (Color)MapTerrainView.PreviewColor(layout, Sim.Terrain.Mesa, Palette.Mesa);
            Color stoneTop = Color.Lerp(stone, look.Recolour ? look.Dune : Palette.Canvas, 0.22f);
            float seed = (int)layout * 17.3f + mw * 0.71f;
            felledColour = Color.Lerp(open, earth, 0.45f); woodsColour = Color.Lerp(open, woods, 0.6f);
            felledShown = new byte[mw * mh];

            for (int py = 0; py < h; py++)
                for (int px = 0; px < w; px++)
                {
                    float fx = (px + 0.5f) / PixelsPerTile, fy = (py + 0.5f) / PixelsPerTile; // in tiles
                    int tx = Mathf.Min(mw - 1, (int)fx), ty = Mathf.Min(mh - 1, (int)fy);
                    var t = mapDef.At(tx, ty);
                    if (t == Sim.Terrain.Forest && Land.Stump(m.State, tx, ty)) t = Sim.Terrain.Grass; // land round: felled
                    float broad = Mathf.PerlinNoise(seed + fx * 0.07f, seed * 0.5f + fy * 0.07f);
                    float mid = Mathf.PerlinNoise(seed * 1.3f + fx * 0.32f, 7.1f + fy * 0.32f);
                    float grain = Grain(px, py);
                    Color c;
                    switch (t)
                    {
                        case Sim.Terrain.Fertile:
                            c = Color.Lerp(Palette.FertileSoil, Palette.Crop, 0.25f + 0.25f * mid);
                            if (py % 3 == 0) c = Color.Lerp(c, Palette.FertileFurrow, 0.45f);
                            break;
                        case Sim.Terrain.GoldVein:
                            c = Color.Lerp(Palette.VeinRock, Palette.VeinRockDark, mid);
                            if (grain > 0.82f) c = Color.Lerp(c, Palette.GoldFleck, 0.85f);
                            break;
                        case Sim.Terrain.Water: case Sim.Terrain.Ford:
                        {
                            float depth = Sample(wet, mw, mh, fx, fy);
                            c = depth < 0.55f ? Color.Lerp(foam, water, Mathf.InverseLerp(0.3f, 0.55f, depth)) : Color.Lerp(water, deep, Mathf.InverseLerp(0.55f, 1f, depth));
                            if (t == Sim.Terrain.Ford) c = Color.Lerp(c, earth, 0.4f);
                            c = Color.Lerp(c, c * 1.12f, mid * 0.5f);
                            break;
                        }
                        case Sim.Terrain.Bridge: c = (py % 2 == 0) ? Palette.Plank : Palette.Timber; break;
                        case Sim.Terrain.Mesa:
                        {
                            // The cliff face in the side's stone, the top in its own (snow on the frost maps).
                            float up = Mathf.SmoothStep(0.55f, 0.95f, Sample(rockBlur, mw, mh, fx, fy));
                            c = Color.Lerp(Color.Lerp(stone, mesaSide, 0.5f), Color.Lerp(stoneTop, mesaTop, 0.45f), up);
                            c = Color.Lerp(c, c * 0.88f, mid * 0.6f);
                            break;
                        }
                        case Sim.Terrain.Dune: c = (Color)MapTerrainView.PreviewColor(layout, t, Palette.Desert); c = Color.Lerp(c, c * 0.9f, mid); break;
                        case Sim.Terrain.Ruins: c = Color.Lerp((Color)MapTerrainView.PreviewColor(layout, t, Palette.Adobe), earth, 0.3f); if (grain > 0.8f) c *= 0.8f; break;
                        case Sim.Terrain.Salt:
                            c = look.Salt;
                            if (Mathf.Abs(mid - 0.5f) < 0.025f) c = look.SaltCrack;
                            break;
                        case Sim.Terrain.Ice: case Sim.Terrain.Lava: c = (Color)HazardTerrainView.PreviewColor(t); break;
                        case Sim.Terrain.Dirt:
                            c = Color.Lerp(earth, earthDark, mid * 0.6f);
                            if (look.WashDirt > 0f) c = Color.Lerp(c, look.Wash, look.WashDirt);
                            break;
                        default:
                        {
                            // Open ground: scrub over earth, the red earth and sand showing through in broad patches.
                            c = Color.Lerp(open, openDark, mid * 0.55f);
                            c = Color.Lerp(c, earth, Mathf.SmoothStep(0.4f, 0.7f, broad) * 0.55f);
                            c = Color.Lerp(c, sand, Mathf.SmoothStep(0.62f, 0.8f, mid) * 0.35f);
                            if (look.Recolour) c = Color.Lerp(c, redRock, Mathf.SmoothStep(0.7f, 0.9f, broad) * 0.35f);
                            if (look.DetailShare > 0f && grain > 1f - look.DetailShare * 0.3f) c = Color.Lerp(c, look.Detail, 0.5f);
                            break;
                        }
                    }
                    // Woods: the forest tiles' density, smoothed (they stand scattered), darkens the ground under them and
                    // gathers into clumps of crowns where they stand thick, as the trees do on the world's red earth.
                    if (t != Sim.Terrain.Water && t != Sim.Terrain.Mesa && t != Sim.Terrain.Bridge)
                    {
                        float dens = Sample(trees, mw, mh, fx, fy);
                        if (dens > 0.02f)
                        {
                            c = Color.Lerp(c, woods, Mathf.SmoothStep(0.1f, 0.6f, dens) * 0.3f); // Badlands is mostly scattered woods: red earth must still read
                            float crowns = Mathf.PerlinNoise(fx * 1.7f + seed, fy * 1.7f - seed);
                            float k = Mathf.SmoothStep(0.62f, 0.78f, crowns * 0.8f + dens * 0.4f);
                            c = Color.Lerp(c, woodsDeep, k * 0.6f);
                            if (k > 0.5f && grain > 0.9f) c = Color.Lerp(c, Palette.PineLight, 0.3f);
                        }
                    }
                    // Light from the upper left over the soft height field (texture rows run bottom-up).
                    float gx = Sample(height, mw, mh, fx + 0.45f, fy) - Sample(height, mw, mh, fx - 0.45f, fy);
                    float gy = Sample(height, mw, mh, fx, fy + 0.45f) - Sample(height, mw, mh, fx, fy - 0.45f);
                    float light = Mathf.Clamp(1f + 0.85f * (gx - gy), 0.5f, 1.3f);
                    c *= light * (0.94f + 0.12f * grain);
                    // The frame's edge: a soft darkening, like an old print.
                    float ex = Mathf.Abs(px / (float)w - 0.5f) * 2f, ey = Mathf.Abs(py / (float)h - 0.5f) * 2f;
                    float edge = Mathf.Max(ex, ey);
                    c *= 1f - 0.3f * Mathf.SmoothStep(0.72f, 1f, edge);
                    if (tinted) // the core screen: the map's own colours a touch stronger
                    {
                        float l = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
                        c = new Color(l + (c.r - l) * 1.45f, l + (c.g - l) * 1.45f, l + (c.b - l) * 1.45f);
                    }
                    c.a = 1f;
                    pixels[py * w + px] = c;
                }

            // The dry wash, then the lanes: darker ruts as the track's bed, the packed trail down the middle.
            if (mapDef.Arroyo != null)
                for (int i = 0; i + 1 < mapDef.Arroyo.Length; i++)
                    Line(pixels, w, h, Tile(mapDef.Arroyo[i]), Tile(mapDef.Arroyo[i + 1]), 2.2f, Palette.ArroyoBed, 0.45f);
            // The Badlands railway down the arroyo, end to end: a dark bed, sleepers across it, the iron along it.
            if (mapDef.Arroyo != null && mapDef.Arroyo.Length > 1 && TrainSystem.Active(m.State, m.Defs))
            {
                Vector2 ra = Tile(mapDef.Arroyo[0]), rb = Tile(mapDef.Arroyo[mapDef.Arroyo.Length - 1]);
                Line(pixels, w, h, ra, rb, 1.9f, Palette.TimberDark, 0.55f);
                var along = (rb - ra).normalized;
                var across = new Vector2(-along.y, along.x) * 1.7f;
                float len = (rb - ra).magnitude;
                for (float k = 1.5f; k < len; k += 3f)
                {
                    var at = ra + along * k;
                    Line(pixels, w, h, at - across, at + across, 0.45f, Palette.Timber, 0.85f);
                }
                Line(pixels, w, h, ra, rb, 0.6f, Palette.Iron, 0.95f);
            }
            var roads = MapView.RoadLines(mapDef);
            for (int i = 0; i + 1 < roads.Length; i += 2) Line(pixels, w, h, roads[i] * PixelsPerTile, roads[i + 1] * PixelsPerTile, 2.3f, look.TrailRut, 0.55f);
            for (int i = 0; i + 1 < roads.Length; i += 2) Line(pixels, w, h, roads[i] * PixelsPerTile, roads[i + 1] * PixelsPerTile, 1.3f, look.Trail, 0.8f);
            if (FrontierView.Railed(mapDef)) // content wave: the rail beds, a thin iron line on each
                for (int i = 0; i + 1 < roads.Length; i += 2) Line(pixels, w, h, roads[i] * PixelsPerTile, roads[i + 1] * PixelsPerTile, 0.7f, Palette.Iron, 1f);

            // Zone outlines: a pixel inside a zone with a neighbour outside it.
            ground = (Color32[])pixels.Clone();
            int players = m.State.Players.Length;
            zoneEdge = new List<int>[players]; zoneShape = new int[players]; zoneTiles = new bool[mw * mh];
            for (int player = 0; player < players; player++)
            {
                zoneEdge[player] = new List<int>();
                zoneShape[player] = TownGrowth.Shape(m.State, m.Defs, player);
                FindEdge(m, player);
                DrawEdge(player, pixels);
            }
            terrain.SetPixels32(pixels);
            terrain.Apply(false, !Land.On(m.State) && !TownGrowth.On(m.State, m.Defs));
            terrainPixels = pixels; landVersion = m.State.Land.Version;
            BuildUnseen(pixels, w, h);
            map.style.backgroundImage = new StyleBackground(terrain);
        }

        // The pixels of a town's outline: along the inside of its zone's edge.
        void FindEdge(Match m, int player)
        {
            int mw = m.State.Map.Width, mh = m.State.Map.Height, w = mw * PixelsPerTile;
            var to = zoneEdge[player];
            to.Clear();
            // No town is wider than this round its hall.
            var hall = m.State.Map.TownHalls[player];
            int reach = TownGrowth.Radius(m.State, m.Defs, player) + 8;
            int x0 = Mathf.Max(0, hall.X - reach), x1 = Mathf.Min(mw - 1, hall.X + reach), y0 = Mathf.Max(0, hall.Y - reach), y1 = Mathf.Min(mh - 1, hall.Y + reach);
            System.Array.Clear(zoneTiles, 0, zoneTiles.Length);
            for (int ty = y0; ty <= y1; ty++)
                for (int tx = x0; tx <= x1; tx++) zoneTiles[ty * mw + tx] = Sim.Placement.InZone(m.State, m.Defs, player, new TilePos(tx, ty));
            for (int ty = y0; ty <= y1; ty++)
                for (int tx = x0; tx <= x1; tx++)
                {
                    int i = ty * mw + tx, at = ty * PixelsPerTile * w + tx * PixelsPerTile;
                    if (!zoneTiles[i]) continue;
                    bool l = tx == 0 || !zoneTiles[i - 1], r = tx == mw - 1 || !zoneTiles[i + 1];
                    bool d = ty == 0 || !zoneTiles[i - mw], u = ty == mh - 1 || !zoneTiles[i + mw];
                    for (int k = 0; k < PixelsPerTile; k++)
                    {
                        if (l) to.Add(at + k * w);
                        if (r) to.Add(at + k * w + PixelsPerTile - 1);
                        if (d) to.Add(at + k);
                        if (u) to.Add(at + (PixelsPerTile - 1) * w + k);
                    }
                }
        }

        void DrawEdge(int player, Color32[] pixels)
        {
            var edge = (Color32)Color.Lerp(HudArt.Side(player, runner.HumanPlayer), Color.white, tinted ? 0.12f : 0.35f); // the core screen: the towns' colours a bit stronger
            foreach (int i in zoneEdge[player]) pixels[i] = edge;
        }

        // Land round: a town has grown: its outline moves out. Returns whether the picture changed.
        bool MoveZones(Match m)
        {
            zoneKey = TownGrowth.Key(m.State, m.Defs);
            bool moved = false;
            for (int player = 0; player < zoneEdge.Length; player++)
            {
                int shape = TownGrowth.Shape(m.State, m.Defs, player);
                if (shape == zoneShape[player]) continue;
                zoneShape[player] = shape;
                moved = true;
                foreach (int i in zoneEdge[player]) { terrainPixels[i] = ground[i]; Grey(i); }
                FindEdge(m, player);
            }
            if (!moved) return false;
            // Every outline afresh, in the towns' order: where two cross, the later lies on top.
            for (int player = 0; player < zoneEdge.Length; player++)
            {
                DrawEdge(player, terrainPixels);
                foreach (int i in zoneEdge[player]) Grey(i);
            }
            return true;
        }

        // The black and white picture's pixel after the coloured one's; it goes to the graphics card with the fog's next look.
        void Grey(int i)
        {
            if (unseen == null) return;
            var px = unseen.GetRawTextureData<Color32>();
            var c = Unlit(terrainPixels[i]);
            c.a = px[i].a;
            px[i] = c;
        }

        // Unseen land: grey, darker than the land. The core screen keeps a touch of its colour (owner, 23 Dec: "add some
        // color back into the minimap, just a touch"): half the land's own colour under the grey, still darker than seen land.
        Color32 Unlit(Color32 c)
        {
            byte g = (byte)(((c.r * 54 + c.g * 183 + c.b * 19) >> 8) * 62 / 100);
            if (!tinted) return new Color32(g, g, g, 255);
            return new Color32((byte)((g * 42 + c.r * 52) / 100), (byte)((g * 42 + c.g * 52) / 100), (byte)((g * 42 + c.b * 52) / 100), 255);
        }

        // Land round: felled forest turns from pine to open ground; the zones' edges drawn over it stay. Returns whether
        // the picture changed.
        bool DrawFelled(MatchState s)
        {
            landVersion = s.Land.Version;
            if (terrain == null || terrainPixels == null || felledShown == null || !Land.On(s)) return false;
            int w = s.Map.Width * PixelsPerTile;
            bool changed = false;
            foreach (int tile in s.Land.Cut)
            {
                if (tile < 0 || tile >= felledShown.Length) continue;
                int tx = tile % s.Map.Width, ty = tile / s.Map.Width;
                byte look = (byte)(Land.Stump(s, tx, ty) ? 1 : 2);
                if (felledShown[tile] == look) continue;
                felledShown[tile] = look;
                Color baseColour = look == 1 ? felledColour : woodsColour;
                for (int k = 0; k < PixelsPerTile * PixelsPerTile; k++)
                {
                    int px = tx * PixelsPerTile + k % PixelsPerTile, py = ty * PixelsPerTile + k / PixelsPerTile;
                    var c = baseColour * (0.92f + 0.12f * Grain(px, py));
                    c.a = 1f;
                    ground[py * w + px] = terrainPixels[py * w + px] = c;
                }
                changed = true;
            }
            if (changed)
                for (int player = 0; player < zoneEdge.Length; player++) DrawEdge(player, terrainPixels);
            return changed;
        }

        // The land in black and white, as clear as the coloured one under it but darker; PaintUnseen lays it on by how
        // little is seen.
        void BuildUnseen(Color32[] land, int w, int h)
        {
            unseen = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "Minimap unseen", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = unseen.GetRawTextureData<Color32>();
            for (int i = 0; i < land.Length; i++)
            {
                px[i] = Unlit(land[i]);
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

        // A box blur of a per-tile field over (2r+1) squared tiles, clamped at the edge. Once per map.
        static float[] Blur(float[] field, int mw, int mh, int r)
        {
            var o = new float[field.Length];
            for (int y = 0; y < mh; y++)
                for (int x = 0; x < mw; x++)
                {
                    float sum = 0f; int n = 0;
                    for (int dy = -r; dy <= r; dy++)
                        for (int dx = -r; dx <= r; dx++)
                        {
                            int xx = x + dx, yy = y + dy;
                            if (xx < 0 || yy < 0 || xx >= mw || yy >= mh) continue;
                            sum += field[yy * mw + xx]; n++;
                        }
                    o[y * mw + x] = sum / n;
                }
            return o;
        }

        static Vector2 Tile(TilePos t) { return new Vector2((t.X + 0.5f) * PixelsPerTile, (t.Y + 0.5f) * PixelsPerTile); }

        // A fixed per-pixel grain in 0..1 (a hash, the same every build).
        static float Grain(int x, int y)
        {
            uint hsh = (uint)(x * 374761393 + y * 668265263);
            hsh = (hsh ^ (hsh >> 13)) * 1274126177u;
            return ((hsh ^ (hsh >> 16)) & 0xFFFF) / 65535f;
        }

        // A per-tile field sampled between tile centres (bilinear), clamped at the map's edge.
        static float Sample(float[] field, int mw, int mh, float fx, float fy)
        {
            float x = Mathf.Clamp(fx - 0.5f, 0f, mw - 1.001f), y = Mathf.Clamp(fy - 0.5f, 0f, mh - 1.001f);
            int x0 = (int)x, y0 = (int)y;
            float ax = x - x0, ay = y - y0;
            float a = field[y0 * mw + x0], b = field[y0 * mw + x0 + 1], c = field[(y0 + 1) * mw + x0], d = field[(y0 + 1) * mw + x0 + 1];
            return Mathf.Lerp(Mathf.Lerp(a, b, ax), Mathf.Lerp(c, d, ax), ay);
        }

        void DestroyTerrain()
        {
            if (terrain != null) Object.Destroy(terrain);
            terrain = null;
            if (unseen != null) Object.Destroy(unseen);
            unseen = null;
        }

        // A line of the given half-width in texture pixels, laid over what is there at the given strength with a soft
        // edge (texture rows run bottom-up, like the map's y).
        static void Line(Color32[] pixels, int w, int h, Vector2 a, Vector2 b, float halfWidth, Color c, float strength)
        {
            float x0 = Mathf.Min(a.x, b.x) - halfWidth - 1f, x1 = Mathf.Max(a.x, b.x) + halfWidth + 1f;
            float y0 = Mathf.Min(a.y, b.y) - halfWidth - 1f, y1 = Mathf.Max(a.y, b.y) + halfWidth + 1f;
            var ab = b - a;
            float len2 = Mathf.Max(1e-4f, ab.sqrMagnitude);
            for (int y = Mathf.Max(0, (int)y0); y <= Mathf.Min(h - 1, (int)y1); y++)
                for (int x = Mathf.Max(0, (int)x0); x <= Mathf.Min(w - 1, (int)x1); x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
                    float dist = (a + ab * t - p).magnitude;
                    float k = Mathf.Clamp01(halfWidth + 0.5f - dist) * strength;
                    if (k <= 0f) continue;
                    var under = (Color)pixels[y * w + x];
                    var shadeK = 0.92f + 0.16f * Grain(x, y);
                    var mixed = Color.Lerp(under, c * shadeK, k);
                    mixed.a = 1f;
                    pixels[y * w + x] = mixed;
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
            // whenever heads are made, so nothing ever covers them.
            bool made = heads.Count < s.Heroes.Length;
            bool posters = BuildBoard.SeesEnemyHeroes(s, d, me); // the build board's See Enemy Heroes: theirs through the fog
            while (heads.Count < s.Heroes.Length)
            {
                var head = new VisualElement { name = "minimap-head-" + heads.Count, pickingMode = PickingMode.Ignore };
                head.AddToClassList("minimap__head");
                head.Add(HudArt.Icon(null, "minimap__face"));
                glyphs.Add(head);
                int hero = heads.Count;
                heads.Add(head);
                Says(head, () => (heads[hero].ClassListContains("ally") ? "Your hero: " : "Enemy hero: ") + MatchEvents.HeroName(runner.Match.Defs, runner.Match.State.Heroes[hero].Def));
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
                if (u != null && !posters && FogOfWar.Hides(h.Owner, u.Pos)) u = null; // fog of war: an enemy's head only in sight (See Enemy Heroes: always)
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

            // Lane towers, standing or fallen (a fallen tower's place stays: a cross on its side's colour, round for ours, square for theirs).
            var ev = MatchEvents.Current;
            int nTowers = ev != null ? ev.Towers.Count : 0;
            while (towerMarks.Count < nTowers)
            {
                var t = HudArt.Icon("icon-i-tower", "minimap__tower");
                var cross = HudArt.Icon("icon-i-x", "minimap__cross");
                t.Add(cross);
                glyphs.Insert(0, t);
                towerMarks.Add(t);
                Says(t, () =>
                {
                    var tm = MatchEvents.Current.Towers[towerMarks.IndexOf(t)];
                    bool ours = HudArt.Friend(tm.Owner, runner.HumanPlayer);
                    var start = tm.Standing && Stream.On(runner.Match.State) ? Stream.StartTower(runner.Match.State, runner.Match.Defs, tm.Owner, tm.Lane) : null;
                    if (start != null && start.Id == tm.Id) return (ours ? "Your tower" : "Enemy tower") + ": soldiers for this trail start here";
                    return tm.Standing ? ours ? "Your tower" : "Enemy tower" : ours ? "Your tower, lost" : "Enemy tower, destroyed";
                });
            }
            for (int i = 0; i < towerMarks.Count; i++)
            {
                bool shown = i < nTowers;
                towerMarks[i].EnableInClassList("hidden", !shown);
                if (!shown) continue;
                var tm = ev.Towers[i];
                towerMarks[i].EnableInClassList("fallen", !tm.Standing);
                towerMarks[i].EnableInClassList("ally", HudArt.Friend(tm.Owner, me));
                towerMarks[i].EnableInClassList("enemy", !HudArt.Friend(tm.Owner, me));
                towerMarks[i].style.unityBackgroundImageTintColor = !tm.Standing ? HudArt.Fallen : HudArt.Friend(tm.Owner, me) || FogOfWar.Seen(tm.At) ? HudArt.Side(tm.Owner, me) : Unscouted; // fog of war
                Put(towerMarks[i], ToMinimap(tm.At), tm.Standing ? 12f : 18f);
            }

            // Camps: a tent; the Thunderbird's pit a bird, grey with the time under it, brass while it is up.
            int nCamps = s.Lane != null ? s.Lane.Camps.Length : 0;
            while (campMarks.Count < nCamps)
            {
                var c = HudArt.Icon(null, "minimap__camp");
                glyphs.Insert(0, c);
                campMarks.Add(c);
                Says(c, () => !c.ClassListContains("minimap__boss") ? "Wild animals" : "Monster" + (c.ClassListContains("up") ? "" : ", not there now"));
            }
            NoteCamps(s);
            for (int i = 0; i < campMarks.Count; i++)
            {
                bool shown = i < nCamps;
                if (shown && !Camps.IsBoss(s, d, i) && (!CampUp(s, i) || !FogOfWar.Seen(WorldSpace.TileCenter(s.Lane.Camps[i].Pos)))) shown = false; // only while there is something there
                campMarks[i].EnableInClassList("hidden", !shown);
                if (!shown) continue;
                var camp = s.Lane.Camps[i];
                bool boss = Camps.IsBoss(s, d, i);
                campMarks[i].EnableInClassList("icon-i-boss", boss);
                campMarks[i].EnableInClassList("icon-i-camp", !boss);
                campMarks[i].EnableInClassList("minimap__boss", boss);
                campMarks[i].EnableInClassList("up", !boss || camp.Up);
                var at = ToMinimap(WorldSpace.TileCenter(camp.Pos));
                Put(campMarks[i], at, boss ? 16f : 9f);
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

            // Attack marks follow the map's size.
            for (int i = 0; i < MaxAlerts; i++)
                if (alertRank[i] != Alarm.None) Put(alertMarks[i], ToMinimap(alertAt[i]), SideOf(alertRank[i]));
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
            painted.Clear();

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
                painted.Add((at, 7f, "A point to hold"));
            }

            // Buildings other than the halls and towers (those have marks of their own): small and grey, theirs as last seen.
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                var def = d.buildings[b.Def];
                if (b.Def == hallDef || b.Hp <= 0 || def.laneTier > 0) continue;
                bool mine = HudArt.Friend(b.Owner, runner.HumanPlayer);
                if (FogOfWar.On && !mine && (views == null || !views.TryGet(b.Id, out var v) || v == null)) continue;
                Plain(p, new Vector3(b.Origin.X, 0f, b.Origin.Y + def.height), def.width * px, def.height * px, mine);
            }
            if (FogOfWar.On && views != null)
                for (int i = 0; i < views.Remembered.Count; i++)
                {
                    var v = views.Remembered[i];
                    if (v == null || v.Def == hallDef) continue;
                    var foot = v.Parts.Footprint;
                    Plain(p, v.transform.localPosition + new Vector3(-foot.x * 0.5f, 0f, foot.y * 0.5f), foot.x * px, foot.y * px, false);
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
                bool ours = HudArt.Friend(u.Owner, runner.HumanPlayer);
                painted.Add((at, 5f, ours ? "Your soldiers" : "Enemy soldiers"));
                if (ours)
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

            if (TrainSystem.Body(s, d, out long trainLo, out long trainHi))
            {
                var a = ToMinimap(WorldSpace.FromMilli(TrainSystem.PointAt(s, System.Math.Max(0, trainLo), 0)));
                var b = ToMinimap(WorldSpace.FromMilli(TrainSystem.PointAt(s, System.Math.Min(TrainSystem.Length(s), trainHi), 0)));
                bool on = s.Lane.Train.Dir > 0;
                DrawTrain(p, on ? a : b, on ? b : a);
            }

            FrontierView.DrawOnMinimap(p, s, d, this); // content wave: the Night Freight, or the bed it is whistled for

            // Loop-shop round: supply wagons on the road, a brass diamond round the team colour.
            if (s.Shop != null)
                for (int w = 0; w < s.Shop.Players.Length; w++)
                {
                    var cart = s.Shop.Players[w].Wagon.Cart;
                    if (cart == null || FogOfWar.Hides(w, cart.Pos)) continue;
                    var at = ToMinimap(WorldSpace.FromMilli(cart.Pos));
                    painted.Add((at, 6f, HudArt.Friend(w, runner.HumanPlayer) ? "Your carrier, with gear for your heroes" : "Enemy carrier, with gear for their heroes"));
                    p.fillColor = Dim;
                    p.BeginPath(); p.Arc(at, 2.2f, 0f, 360f); p.Fill();
                }
            // House rules: a coin for each gold sack on the ground, a brass ring and four ticks round a hero with a bounty on it.
            var rules = s.HouseRules;
            for (int i = 0; i < rules.Sacks.Count; i++)
            {
                if (!FogOfWar.Sees(WorldSpace.FromMilli(rules.Sacks[i].Pos))) continue;
                var at = ToMinimap(WorldSpace.FromMilli(rules.Sacks[i].Pos));
                painted.Add((at, 6f, "A sack of gold on the ground"));
                p.fillColor = new Color(0.08f, 0.05f, 0.03f, 0.95f);
                p.BeginPath(); p.Arc(at, 4.6f, 0f, 360f); p.Fill();
                p.fillColor = new Color(1f, 0.82f, 0.28f);
                p.BeginPath(); p.Arc(at, 3.2f, 0f, 360f); p.Fill();
            }
            for (int c = 0; Stream.On(s) && c < s.Players.Length * Lanes.Count(s.Map); c++) // the core game: a ring in the side's colour round the tower a trail's soldiers start from
            {
                int side = c / Lanes.Count(s.Map);
                var tower = Stream.StartTower(s, d, side, c % Lanes.Count(s.Map));
                if (tower == null) continue;
                p.strokeColor = HudArt.Side(side, runner.HumanPlayer);
                p.lineWidth = 2f;
                p.BeginPath(); p.Arc(ToMinimap(WorldSpace.FootprintCenter(tower.Origin, 2, 2)), 9f, 0f, 360f); p.Stroke();
            }
            for (int w = 0; w < rules.Marked.Length; w++)
            {
                var hero = rules.Marked[w] >= 0 ? HeroSystem.HeroUnit(s, s.Heroes[rules.Marked[w]]) : null;
                if (hero == null || FogOfWar.Hides(hero.Owner, hero.Pos)) continue;
                var at = ToMinimap(WorldSpace.FromMilli(hero.Pos));
                painted.Add((at, 13f, "There is a price on this hero"));
                p.strokeColor = new Color(1f, 0.82f, 0.28f);
                p.lineWidth = 2f;
                p.BeginPath(); p.Arc(at, 12f, 0f, 360f); p.Stroke();
            }
            if (!Stream.On(s)) DrawTarget(m, p, px); // the core game's soldiers go by trail
            DrawPings(p, px);
        }

        internal static readonly Color Dim = new Color(0.66f, 0.62f, 0.55f), Ink = new Color(0.08f, 0.05f, 0.03f, 0.95f);

        void Plain(Painter2D p, Vector3 corner, float w, float h, bool mine)
        {
            var at = ToMinimap(corner);
            w = Mathf.Max(2.5f, w); h = Mathf.Max(2.5f, h);
            p.fillColor = Dim;
            Rect(p, at.x, at.y, w, h);
            painted.Add((at + new Vector2(w, h) * 0.5f, Mathf.Max(w, h) * 0.5f + 1f, mine ? "Your building" : "Enemy building"));
        }

        /// <summary>A small train from above, from its tail to its front: cars with gaps between them, the engine red with a smoking chimney.</summary>
        internal void DrawTrain(Painter2D p, Vector2 tail, Vector2 front)
        {
            const float Car = 7f, Gap = 2f;
            var way = (tail - front).normalized;
            float length = (tail - front).magnitude;
            p.lineCap = LineCap.Butt;
            for (float along = 0f; along < length; along += Car + Gap)
            {
                float end = Mathf.Min(along + Car, length);
                if (end - along < 2f) break;
                Piece(p, front + way * (along - 0.8f), front + way * (end + 0.8f), 7f, Ink);
                Piece(p, front + way * along, front + way * end, 5f, along == 0f ? new Color(0.78f, 0.2f, 0.13f) : new Color(0.62f, 0.42f, 0.24f));
                if (along > 0f) continue;
                p.fillColor = Color.white;
                p.BeginPath(); p.Arc(front + way * 2f, 1.5f, 0f, 360f); p.Fill();
            }
            painted.Add(((tail + front) * 0.5f, Mathf.Max(8f, length * 0.5f), "The train: stay off its track"));
        }

        static void Piece(Painter2D p, Vector2 a, Vector2 b, float width, Color colour)
        {
            p.strokeColor = colour; p.lineWidth = width;
            p.BeginPath(); p.MoveTo(a); p.LineTo(b); p.Stroke();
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
                painted.Add((ToMinimap(pingAt[i]), 10f, "Something happens here"));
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
                painted.Add((ToMinimap(callAt[i]), 10f, "Your call to the team"));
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
