using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>"★★" or "★★★" over every living fused creep of either side (stream C). Labels are pooled.</summary>
    public sealed class StarBadges : IHudPart
    {
        MatchRunner runner;
        UnitViews views;
        VisualElement root, layer;
        readonly List<Label> labels = new List<Label>();
        readonly List<int> shown = new List<int>();

        public void Build(VisualElement root, MatchRunner runner)
        {
            for (int i = 0; i < labels.Count; i++) labels[i].RemoveFromHierarchy();
            labels.Clear(); shown.Clear();
            this.runner = runner;
            this.root = root;
            views = runner.GetComponent<UnitViews>();
            layer = root.Q("world-labels");
        }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            var cam = Camera.main;
            if (m == null || layer == null || cam == null || root.panel == null || views == null) return;
            var s = m.State;
            int used = 0;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (u.IsHero || u.Hp <= 0 || u.Star < 2) continue;
                if (!views.TryGet(u.Id, out var v) || v == null) continue;
                var world = v.transform.position + Vector3.up * (v.Parts.Height * v.transform.localScale.y + 0.45f);
                if (Vector3.Dot(world - cam.transform.position, cam.transform.forward) <= 0f) continue;
                var label = LabelAt(used);
                if (shown[used] != u.Star)
                {
                    label.text = Stars(u.Star);
                    label.RemoveFromClassList("hidden");
                    shown[used] = u.Star;
                }
                var at = RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, world, cam);
                label.style.left = at.x;
                label.style.top = at.y;
                used++;
            }
            for (int i = used; i < labels.Count; i++)
            {
                if (shown[i] == -1) continue;
                labels[i].AddToClassList("hidden");
                shown[i] = -1;
            }
        }

        /// <summary>"★★" for 2, "★★★" for 3; "" below 2.</summary>
        public static string Stars(int star)
        {
            return star >= 3 ? "★★★" : star == 2 ? "★★" : "";
        }

        Label LabelAt(int index)
        {
            while (labels.Count <= index)
            {
                var l = new Label { pickingMode = PickingMode.Ignore };
                l.AddToClassList("world-label");
                l.AddToClassList("star-badge");
                l.AddToClassList("hidden");
                layer.Add(l);
                labels.Add(l);
                shown.Add(-1);
            }
            return labels[index];
        }
    }
}
