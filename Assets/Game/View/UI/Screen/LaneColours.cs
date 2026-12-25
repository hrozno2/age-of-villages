using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The three trails' names and colours, the same wherever a trail is meant: the board's columns, the wave's cards, the
    /// lines on the minimap and on the ground. North is yellow, the middle violet, the south green
    /// (HudCore.uss has the same three on the big control's buttons). The colour is
    /// always beside the name or the place, never alone.
    /// </summary>
    public static class LaneColours
    {
        // None of them a town's orange or blue, nor the red of danger.
        static readonly Color[] Colours = { new Color32(0xF2, 0xC9, 0x3C, 255), new Color32(0x9F, 0x5F, 0xD6, 255), new Color32(0x3D, 0xA8, 0x5C, 255) };
        static readonly string[] Short = { "North", "Middle", "South" };

        public static Color Of(int lane) { return Colours[Mathf.Clamp(lane, 0, Colours.Length - 1)]; }

        /// <summary>"North", "Middle", "South"; on a map without three trails "Trail 1" and so on, and "Trail" for the only one.</summary>
        public static string Name(MapDef map, int lane)
        {
            int n = Lanes.Count(map);
            return n == Short.Length && lane >= 0 && lane < n ? Short[lane] : n == 1 ? "Trail" : "Trail " + (lane + 1);
        }

        /// <summary>"North trail" and so on.</summary>
        public static string Trail(MapDef map, int lane) { return Lanes.Count(map) == Short.Length ? Name(map, lane) + " trail" : Name(map, lane); }

        /// <summary>The viewer's hero that rides this trail: its def, or -1.</summary>
        public static int Rider(MatchState s, int player, int lane)
        {
            for (int slot = 0; slot < s.TeamSize; slot++)
            {
                var h = Teams.At(s, player, slot);
                var plan = h != null ? TeamSystem.Of(s, h) : null;
                if (h != null && h.Lane == lane && (plan == null || !plan.Roams)) return h.Def;
            }
            return -1;
        }

        /// <summary>"The Wrangler", or "The Marshal and the Preacher"; "nobody" without one.</summary>
        public static string Riders(MatchState s, GameDefs d, int player, int lane)
        {
            string text = "";
            for (int slot = 0; slot < s.TeamSize; slot++)
            {
                var h = Teams.At(s, player, slot);
                var plan = h != null ? TeamSystem.Of(s, h) : null;
                if (h == null || h.Lane != lane || (plan != null && plan.Roams) || h.Def < 0 || h.Def >= d.heroes.Count) continue;
                string name = d.heroes[h.Def].name;
                text += text.Length == 0 ? name : ", " + (name.StartsWith("The ") ? "the " + name.Substring(4) : name);
            }
            return text.Length == 0 ? "No hero here" : text;
        }
    }

    /// <summary>
    /// The trails in their colours on the ground and on the minimap. While the board is open: the whole trails, strong.
    /// In the core game also all the time, quietly: a thin line on the minimap with each name, and on the ground the
    /// first stretch outside the own town with the name lying on it. Built once per map, then only switched on and off.
    /// </summary>
    public sealed class LaneMarks
    {
        const float Half = 0.55f, Step = 0.5f, Lift = 0.06f;
        // The stretch near the own town, tiles from its hall, and where in it the name lies.
        const float NearFrom = 9f, NearTo = 30f, NameAt = 13f;

        GameObject holder, whole, near;
        VisualElement layer;
        Minimap minimap;
        MapDef builtFor;
        Match match;
        bool shown;
        int player;

        /// <summary>Whether the whole trails are marked now (for tests).</summary>
        public bool Shown { get { return shown; } }

        public void Set(bool on, MatchRunner runner, Minimap mini)
        {
            var map = runner.Match.State.Map;
            bool always = CoreScreen.On(runner);
            if (on == shown && map == builtFor && mini == minimap && (layer == null || layer.panel != null)) return;
            if (!on && !always && builtFor == null) return; // nothing to put away yet
            shown = on;
            match = runner.Match;
            player = runner.HumanPlayer;
            if (builtFor != map) Ground(runner);
            if (mini != null && (mini != minimap || layer == null || layer.panel == null)) Layer(mini, map);
            if (holder != null) { whole.SetActive(on); near.SetActive(always && !on); }
            if (layer == null) return;
            layer.style.display = on || always ? DisplayStyle.Flex : DisplayStyle.None;
            layer.style.opacity = on ? 1f : 0.8f;
            layer.MarkDirtyRepaint();
        }

        void Layer(Minimap mini, MapDef map)
        {
            if (layer != null) layer.RemoveFromHierarchy();
            minimap = mini;
            layer = new VisualElement { name = "minimap-trails", pickingMode = PickingMode.Ignore };
            layer.AddToClassList("minimap__layer");
            layer.generateVisualContent += Draw;
            // Over the land and its fog, under every mark: a dot is never covered.
            mini.Map.Insert(1, layer);
            for (int l = 0; l < map.Lanes.Length && map.Lanes.Length > 1; l++)
            {
                var way = map.Lanes[l].Waypoints;
                if (way == null || way.Length < 2) continue;
                var name = HudArt.Text(LaneColours.Name(map, l), "minimap__trail", layer, "minimap-trail-" + l);
                name.style.color = Color.Lerp(LaneColours.Of(l), Color.white, 0.45f);
                var at = Home(map, way, 0.35f * Length(way)); // clear of the corners and of the middle
                name.RegisterCallback<GeometryChangedEvent>(_ =>
                {
                    var p = mini.ToMinimap(at);
                    name.style.left = Mathf.Clamp(p.x - name.layout.width * 0.5f, 0f, layer.layout.width - name.layout.width);
                    name.style.top = Mathf.Clamp(p.y - name.layout.height * 0.5f, 0f, layer.layout.height - name.layout.height);
                });
            }
        }

        void Draw(MeshGenerationContext ctx)
        {
            if (match == null || minimap == null) return;
            var p = ctx.painter2D;
            p.lineWidth = shown ? 4f : 2.5f;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            var lanes = match.State.Map.Lanes;
            for (int l = 0; l < lanes.Length; l++)
            {
                var way = lanes[l].Waypoints;
                if (way == null || way.Length < 2) continue;
                p.strokeColor = LaneColours.Of(l);
                p.BeginPath();
                for (int i = 0; i < way.Length; i++)
                {
                    var at = minimap.ToMinimap(WorldSpace.TileCenter(way[i]));
                    if (i == 0) p.MoveTo(at); else p.LineTo(at);
                }
                p.Stroke();
            }
        }

        void Ground(MatchRunner runner)
        {
            if (holder != null) Object.Destroy(holder);
            holder = null;
            var map = builtFor = match.State.Map;
            if (map.Lanes.Length < 2) return;
            holder = new GameObject("Trail marks");
            holder.transform.SetParent(runner.transform, false);
            whole = new GameObject("Whole trails");
            near = new GameObject("Trails near the town");
            foreach (var g in new[] { whole, near }) g.transform.SetParent(holder.transform, false);
            var all = new QuadBatch("Trails", whole.transform, ViewArt.Require().Overlay);
            var start = new QuadBatch("Trail starts", near.transform, ViewArt.Require().Overlay);
            all.Begin(); start.Begin();
            for (int l = 0; l < map.Lanes.Length; l++)
            {
                var way = map.Lanes[l].Waypoints;
                if (way == null || way.Length < 2) continue;
                float length = Length(way);
                bool back = Back(map, way);
                Color strong = LaneColours.Of(l), quiet = strong;
                strong.a = 0.55f; quiet.a = 0.42f;
                for (float t = 0f; t < length; t += Step)
                {
                    float home = back ? length - t : t; // how far from the own end
                    Vector3 p = Along(way, t, out var dir), q = Along(way, Mathf.Min(length, t + Step), out _);
                    var side = new Vector3(dir.z, 0f, -dir.x) * Half;
                    Vector3 a = Up(p - side), b = Up(q - side), c = Up(q + side), d = Up(p + side);
                    all.Quad(a, b, c, d, strong);
                    if (home >= NearFrom && home <= NearTo) start.Quad(a, b, c, d, quiet);
                }
                Name(LaneColours.Name(map, l), Home(map, way, NameAt), LaneColours.Of(l));
            }
            all.End(); start.End();
        }

        // The trail's name, flat on the ground and upright to the player: the camera never turns.
        void Name(string word, Vector3 at, Color colour)
        {
            var go = new GameObject("Trail " + word);
            go.transform.SetParent(near.transform, false);
            go.transform.SetPositionAndRotation(Up(at) + Vector3.up * 0.1f, Quaternion.Euler(90f, 0f, 0f));
            var t = go.AddComponent<TextMesh>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            go.GetComponent<MeshRenderer>().sharedMaterial = HeroBars.LabelMaterial(t.font);
            t.anchor = TextAnchor.MiddleCenter;
            t.fontSize = 48; t.characterSize = 0.22f; t.fontStyle = FontStyle.Bold;
            t.color = Color.Lerp(colour, Color.white, 0.25f);
            t.text = word;
        }

        // Whether the trail is written down from their end to ours.
        bool Back(MapDef map, TilePos[] way)
        {
            var hall = WorldSpace.TileCenter(map.TownHalls[Mathf.Clamp(player, 0, map.TownHalls.Length - 1)]);
            return Vector3.Distance(WorldSpace.TileCenter(way[0]), hall) > Vector3.Distance(WorldSpace.TileCenter(way[way.Length - 1]), hall);
        }

        // The point this far from the own end of the trail.
        Vector3 Home(MapDef map, TilePos[] way, float far) { return Along(way, Back(map, way) ? Length(way) - far : far, out _); }

        static float Length(TilePos[] way)
        {
            float sum = 0f;
            for (int i = 0; i + 1 < way.Length; i++) sum += Vector3.Distance(WorldSpace.TileCenter(way[i]), WorldSpace.TileCenter(way[i + 1]));
            return sum;
        }

        // The point this far along the trail, and the way it goes there.
        static Vector3 Along(TilePos[] way, float far, out Vector3 dir)
        {
            dir = Vector3.forward;
            for (int i = 0; i + 1 < way.Length; i++)
            {
                Vector3 a = WorldSpace.TileCenter(way[i]), b = WorldSpace.TileCenter(way[i + 1]);
                float len = Vector3.Distance(a, b);
                if (len < 0.01f) continue;
                dir = (b - a) / len;
                if (far <= len) return a + dir * far;
                far -= len;
            }
            return WorldSpace.TileCenter(way[way.Length - 1]);
        }

        static Vector3 Up(Vector3 p)
        {
            p = WorldGround.On(p);
            p.y += Lift;
            return p;
        }
    }
}
