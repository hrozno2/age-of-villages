using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// A person and worker pips over each of the human's finished buildings that is short of workers, so the state shows
    /// without selecting. Two kinds: no power (it needs power and has none; the pips show the people assigned, waiting, in
    /// the electric colour, with "needs a Generator") and no workers (part-staffed; empty: red, "no workers" for the pips). Markers are pooled in
    /// the HUD's world-label layer.
    /// </summary>
    public sealed class ShortStaffMarkers
    {
        readonly VisualElement layer;
        readonly BuildingViews views;
        readonly List<VisualElement> markers = new List<VisualElement>();
        readonly List<VisualElement> markerPips = new List<VisualElement>();
        readonly List<Label> markerWords = new List<Label>();
        // (pips filled * 16 + def workers) * 2 + (1 when no power) shown by each marker, -1 when hidden.
        readonly List<int> shown = new List<int>();

        /// <summary>The class a marker carries while its building is short because it has no power.</summary>
        public const string NoPowerClass = "no-power";

        public ShortStaffMarkers(VisualElement worldLabels, BuildingViews views)
        {
            layer = worldLabels;
            this.views = views;
        }

        public void Update(Match m, int player, Camera cam, IPanel panel)
        {
            var s = m.State;
            int used = 0, waits = ShopSystem.OpensAt(s, m.Defs, player) > 0 ? ShopSystem.BuildingOf(s, player).Id : 0; // the shop waits for more people: no sign for what is not a fault
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner != player || !b.Complete || b.Hp <= 0 || b.Id == waits) continue;
                var def = m.Defs.buildings[b.Def];
                int max = def.workers;
                if (max <= 0 || b.Workers >= max) continue;
                bool noPower = def.requiresPower && !b.Powered;
                if (views == null || !views.TryGet(b.Id, out var v) || v == null) continue;
                var world = v.transform.position + Vector3.up * (v.Parts.Height * v.Parts.Body.localScale.y + 0.35f);
                if (Vector3.Dot(world - cam.transform.position, cam.transform.forward) <= 0f) continue;

                var marker = MarkerAt(used);
                int filled = noPower ? b.Assigned : b.Workers;
                int key = (filled * 16 + max) * 2 + (noPower ? 1 : 0);
                if (shown[used] != key)
                {
                    WorkerPips.Show(markerPips[used], filled, max);
                    marker.EnableInClassList(NoPowerClass, noPower);
                    marker.EnableInClassList("empty", !noPower && b.Workers == 0);
                    markerWords[used].text = noPower ? "needs a Generator" : b.Workers == 0 ? "no workers" : "";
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
                e.Add(HudArt.Icon("icon-i-people", "staff-marker__person"));
                var row = new VisualElement { pickingMode = PickingMode.Ignore };
                row.AddToClassList("staff-marker__pips");
                e.Add(row);
                markerWords.Add(HudArt.Text("", "staff-marker__words", e));
                layer.Add(e);
                markers.Add(e);
                markerPips.Add(row);
                shown.Add(-1);
            }
            return markers[index];
        }
    }
}
