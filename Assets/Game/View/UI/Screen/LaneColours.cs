using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The three trails' names and colours, the same wherever a trail is meant: the board's columns, the wave's cards, the
    /// lines on the minimap and on the ground. North is brass gold, the middle red clay, the south teal. The colour is
    /// always beside the name or the place, never alone.
    /// </summary>
    public static class LaneColours
    {
        static readonly Color[] Colours = { new Color(0.89f, 0.69f, 0.26f), new Color(0.80f, 0.35f, 0.25f), new Color(0.29f, 0.66f, 0.62f) };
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
    /// While the board is open, each trail is drawn on the ground and on the minimap in its colour, so the board's columns
    /// can be seen for what they are. The ground strips are one mesh, built when the board first opens on a map and only
    /// switched on and off after that; the minimap layer is drawn once per opening.
    /// </summary>
    public sealed class LaneMarks
    {
        const float Half = 0.55f, Step = 0.5f, Lift = 0.06f;

        GameObject holder;
        VisualElement layer;
        Minimap minimap;
        MapDef builtFor;
        Match match;
        bool shown;

        /// <summary>Whether the trails are marked now (for tests).</summary>
        public bool Shown { get { return shown; } }

        public void Set(bool on, MatchRunner runner, Minimap mini)
        {
            if (on == shown && (!on || (runner.Match.State.Map == builtFor && mini == minimap))) return;
            shown = on;
            if (on)
            {
                match = runner.Match;
                if (builtFor != match.State.Map) Ground(runner);
                if (mini != null && (mini != minimap || layer == null || layer.parent != mini.Map))
                {
                    if (layer != null) layer.RemoveFromHierarchy();
                    minimap = mini;
                    layer = new VisualElement { name = "minimap-trails", pickingMode = PickingMode.Ignore };
                    layer.style.position = Position.Absolute;
                    layer.style.left = layer.style.top = layer.style.right = layer.style.bottom = 0;
                    layer.generateVisualContent += Draw;
                    mini.Map.Add(layer);
                }
                if (layer != null) layer.MarkDirtyRepaint();
            }
            if (holder != null) holder.SetActive(on);
            if (layer != null) layer.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
        }

        void Draw(MeshGenerationContext ctx)
        {
            if (match == null || minimap == null) return;
            var p = ctx.painter2D;
            p.lineWidth = 4f;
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
            var batch = new QuadBatch("Trails", holder.transform, ViewArt.Require().Overlay);
            batch.Begin();
            for (int l = 0; l < map.Lanes.Length; l++)
            {
                var way = map.Lanes[l].Waypoints;
                var colour = LaneColours.Of(l);
                colour.a = 0.5f;
                for (int i = 0; i + 1 < way.Length; i++)
                {
                    Vector3 a = WorldSpace.TileCenter(way[i]), b = WorldSpace.TileCenter(way[i + 1]);
                    float len = Vector3.Distance(a, b);
                    if (len < 0.01f) continue;
                    var dir = (b - a) / len;
                    var side = new Vector3(dir.z, 0f, -dir.x) * Half;
                    for (float t = 0f; t < len; t += Step)
                    {
                        Vector3 p = a + dir * t, q = a + dir * Mathf.Min(len, t + Step);
                        batch.Quad(Up(p - side), Up(q - side), Up(q + side), Up(p + side), colour);
                    }
                }
            }
            batch.End();
        }

        static Vector3 Up(Vector3 p)
        {
            p = WorldGround.On(p);
            p.y += Lift;
            return p;
        }
    }
}
