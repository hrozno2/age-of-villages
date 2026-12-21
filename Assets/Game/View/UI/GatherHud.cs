using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The gathering round's screen parts, on a map with resource points: the <see cref="GatherView"/> on the match
    /// runner (points and haulers in the world), a minimap layer with every point (a dot in its resource's colour,
    /// bigger the richer, ringed in the claimer's colour) and every hauler (a speck), and on the info card of a
    /// selected camp a line with its haulers at work and out of work, its trip time and its income per minute (a
    /// Depot's line says what it is for).
    /// </summary>
    public sealed class GatherHud : IHudPart
    {
        MatchRunner runner;
        HudController hud;
        VisualElement layer;
        BuildingViews buildings;
        Label info;
        int shownTick = int.MinValue;
        readonly LandHud land = new LandHud(); // land round: what is left in a site

        public void Build(VisualElement root, MatchRunner runner)
        {
            this.runner = runner;
            if (runner.GetComponent<GatherView>() == null) runner.gameObject.AddComponent<GatherView>();
            hud = Object.FindAnyObjectByType<HudController>();
            layer = null;
            if (hud != null && hud.Minimap != null && hud.Minimap.Map != null)
            {
                layer = new VisualElement { name = "minimap-gather", pickingMode = PickingMode.Ignore };
                layer.AddToClassList("minimap__layer");
                layer.generateVisualContent += Draw;
                hud.Minimap.Map.Insert(Mathf.Min(1, hud.Minimap.Map.childCount), layer);
            }
            if (info != null) info.RemoveFromHierarchy();
            info = new Label { name = "info-gather", pickingMode = PickingMode.Ignore };
            info.AddToClassList("info-card__detail");
            info.AddToClassList("hidden");
            var card = root.Q("info-card");
            var after = root.Q("info-output-detail");
            if (card != null)
            {
                int at = after != null ? card.IndexOf(after) : -1;
                if (at >= 0) card.Insert(at + 1, info); else card.Add(info);
            }
            land.Build(root, runner);
            shownTick = int.MinValue;
        }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            land.Refresh(m, hud);
            if (m == null || !Gathering.Active(m.State, m.Defs)) { if (info != null) info.AddToClassList("hidden"); return; }
            if (m.State.Tick == shownTick) return;
            shownTick = m.State.Tick;
            if (layer != null) layer.MarkDirtyRepaint();
            if (info != null) FillInfo(m);
        }

        void FillInfo(Match m)
        {
            var placement = hud != null ? hud.Placement : null;
            int id = placement != null ? placement.SelectedBuildingId : 0;
            Building b = null;
            if (id != 0) foreach (var x in m.State.Buildings) if (x.Id == id) { b = x; break; }
            bool show = b != null && (Gathering.IsGatherBuilding(m.Defs, b.Def) || Outworks.Of(m.Defs, b.Def) != null);
            info.EnableInClassList("hidden", !show);
            if (!show) return;
            info.text = Text(m.State, m.Defs, b);
        }

        /// <summary>The info card line for a camp or Depot.</summary>
        public static string Text(MatchState s, GameDefs d, Building b)
        {
            var outwork = Outworks.Of(d, b.Def); // land round
            if (outwork != null) return outwork.text + "." + (Outworks.Stopped(s, d, b) ? "\nStopped: its Outpost is gone. Build another within " + d.land.outworks.reachTiles + " tiles." : "");
            if (Gathering.IsDepot(d, b.Def)) return "Drop-off: haulers of nearby camps hand their loads in here." + EconSystem.DepotLine(s, d, b);
            var kind = Gathering.CampResource(d, b.Def);
            int point = Gathering.PointOf(s, d, b);
            string rich = point >= 0 ? "richness " + Gathering.Richness(d, s.Map.ResourcePoints[point]) + "%" : Land.On(s) && kind == Resource.Wood ? "free forest" : "no point";
            if (Land.On(s)) rich += "\n" + LandHud.CampLeft(s, d, b);
            if (!b.Complete) return kind.ToString() + " camp, " + rich + ".";
            Gathering.Haulers(s, b.Id, out int count, out int down);
            int trip = Gathering.TripTicks(s, d, b);
            long perMin = Gathering.PerMinute(s, d, b) / 1000;
            string line = "Haulers " + (count - down) + " at work" + (down > 0 ? ", " + down + " out of work" : "")
                + "\nTrip " + (trip > 0 ? (trip / 10) + " s" : "no drop-off") + "  •  " + perMin + " " + kind.ToString().ToLowerInvariant() + "/min"
                + "\n" + rich + ", load " + Gathering.Load(s, d, b) / 1000;
            return line + EconSystem.CampLine(s, d, b, kind); // economy round: the point's yield and the storage limit
        }

        void Draw(MeshGenerationContext ctx)
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || hud == null || hud.Minimap == null) return;
            var s = m.State;
            var list = s.Map.ResourcePoints;
            if (list == null) return;
            var p = ctx.painter2D;
            float size = hud.Minimap.Map.contentRect.width;
            if (float.IsNaN(size) || size <= 0f) return;
            for (int i = 0; i < list.Length; i++)
            {
                var at = hud.Minimap.ToMinimap(WorldSpace.TileCenter(list[i].Pos));
                var camp = Gathering.ClaimedBy(s, m.Defs, i);
                var fill = Swatches.ColorOf(GatherView.ResourceSwatch(list[i].Kind));
                if (Land.On(s) && LandHud.Left(m, i) <= 0) fill = Color.Lerp(fill, new Color(0.25f, 0.22f, 0.2f), 0.75f); // land round: worked out
                if (FogOfWar.On)
                {
                    // Fog of war: a place nobody has seen is grey, and an enemy's claim shows once its camp was seen.
                    if (!FogOfWar.Seen(WorldSpace.TileCenter(list[i].Pos))) { float g = fill.grayscale * 0.8f; fill = new Color(g, g, g); }
                    if (buildings == null) buildings = runner.GetComponent<BuildingViews>();
                    if (camp != null && (buildings == null || !buildings.TryGet(camp.Id, out _))) camp = null;
                }
                p.fillColor = fill;
                p.strokeColor = camp != null ? Palette.Team(camp.Owner) : new Color(0.1f, 0.07f, 0.04f, 0.9f);
                p.lineWidth = camp != null ? 2f : 1f;
                p.BeginPath();
                p.Arc(at, 2.2f + list[i].Tier * 0.8f, 0f, 360f);
                p.Fill();
                p.Stroke();
            }
            foreach (var h in s.Gather.Haulers)
            {
                if (FogOfWar.Hides(h.Owner, h.Pos)) continue;
                var at = hud.Minimap.ToMinimap(WorldSpace.FromMilli(h.Pos));
                p.fillColor = h.State == HaulerState.Down ? new Color(0.3f, 0.3f, 0.3f) : Palette.Team(h.Owner);
                p.BeginPath();
                p.MoveTo(at + new Vector2(-1f, -1f)); p.LineTo(at + new Vector2(1f, -1f));
                p.LineTo(at + new Vector2(1f, 1f)); p.LineTo(at + new Vector2(-1f, 1f));
                p.ClosePath();
                p.Fill();
            }
        }
    }
}
