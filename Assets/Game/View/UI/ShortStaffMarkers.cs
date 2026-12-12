using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Worker pips over each of the human's finished buildings that is short of workers (empty or part-staffed), so
    /// the state shows without selecting. Markers are pooled in the HUD's world-label layer.
    /// </summary>
    public sealed class ShortStaffMarkers
    {
        readonly VisualElement layer;
        readonly BuildingViews views;
        readonly List<VisualElement> markers = new List<VisualElement>();
        readonly List<int> shown = new List<int>(); // workers * 16 + def workers shown by each marker, -1 when hidden

        public ShortStaffMarkers(VisualElement worldLabels, BuildingViews views)
        {
            layer = worldLabels;
            this.views = views;
        }

        public void Update(Match m, int player, Camera cam, IPanel panel)
        {
            var s = m.State;
            int used = 0;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner != player || !b.Complete || b.Hp <= 0) continue;
                int max = m.Defs.buildings[b.Def].workers;
                if (max <= 0 || b.Workers >= max) continue;
                if (views == null || !views.TryGet(b.Id, out var v) || v == null) continue;
                var world = v.transform.position + Vector3.up * (v.Parts.Height * v.Parts.Body.localScale.y + 0.35f);
                if (Vector3.Dot(world - cam.transform.position, cam.transform.forward) <= 0f) continue;

                var marker = MarkerAt(used);
                int key = b.Workers * 16 + max;
                if (shown[used] != key)
                {
                    WorkerPips.Show(marker, b.Workers, max);
                    marker.EnableInClassList("empty", b.Workers == 0);
                    marker.RemoveFromClassList("hidden");
                    shown[used] = key;
                }
                var at = RuntimePanelUtils.CameraTransformWorldToPanel(panel, world, cam);
                marker.style.left = at.x;
                marker.style.top = at.y;
                used++;
            }
            for (int i = used; i < markers.Count; i++)
            {
                if (shown[i] == -1) continue;
                markers[i].AddToClassList("hidden");
                shown[i] = -1;
            }
        }

        VisualElement MarkerAt(int index)
        {
            while (markers.Count <= index)
            {
                var e = new VisualElement { pickingMode = PickingMode.Ignore };
                e.AddToClassList("world-label");
                e.AddToClassList("staff-marker");
                e.AddToClassList("hidden");
                layer.Add(e);
                markers.Add(e);
                shown.Add(-1);
            }
            return markers[index];
        }
    }
}
