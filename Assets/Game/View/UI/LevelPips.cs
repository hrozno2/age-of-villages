using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// "◆◆◇" over every finished building of either side at level 2 or more (stream C), just below its worker
    /// markers; not in the core game. Labels are pooled in the HUD's world-label layer.
    /// </summary>
    public sealed class LevelPips : IHudPart
    {
        MatchRunner runner;
        BuildingViews views;
        VisualElement root, layer;
        readonly List<Label> labels = new List<Label>();
        readonly List<int> shown = new List<int>();

        public void Build(VisualElement root, MatchRunner runner)
        {
            for (int i = 0; i < labels.Count; i++) labels[i].RemoveFromHierarchy();
            labels.Clear(); shown.Clear();
            this.runner = runner;
            this.root = root;
            views = runner.GetComponent<BuildingViews>();
            layer = root.Q("world-labels");
        }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            var cam = Camera.main;
            if (m == null || layer == null || cam == null || root.panel == null || views == null) return;
            var s = m.State;
            if (AgeOfVillages.Sim.Stream.On(s)) return; // the core game's town board says the levels
            int max = m.Defs.tech != null ? m.Defs.tech.maxLevel : 1;
            int used = 0;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (!b.Complete || b.Hp <= 0) continue;
                int level = TownTech.Level(s, b);
                if (level < 2) continue;
                if (!views.TryGetSeen(b.Id, out var v)) continue;
                var world = v.transform.position + Vector3.up * (v.Parts.Height * v.Parts.Body.localScale.y + 0.35f);
                if (Vector3.Dot(world - cam.transform.position, cam.transform.forward) <= 0f) continue;
                var label = LabelAt(used);
                int key = level * 16 + max;
                if (shown[used] != key)
                {
                    label.text = BuyPanel.Pips(level, max);
                    label.RemoveFromClassList("hidden");
                    shown[used] = key;
                }
                var at = RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, world, cam);
                label.style.left = at.x;
                label.style.top = at.y + 22f;
                used++;
            }
            for (int i = used; i < labels.Count; i++)
            {
                if (shown[i] == -1) continue;
                labels[i].AddToClassList("hidden");
                shown[i] = -1;
            }
        }

        Label LabelAt(int index)
        {
            while (labels.Count <= index)
            {
                var l = new Label { pickingMode = PickingMode.Ignore };
                l.AddToClassList("world-label");
                l.AddToClassList("level-pips");
                l.AddToClassList("hidden");
                layer.Add(l);
                labels.Add(l);
                shown.Add(-1);
            }
            return labels[index];
        }
    }
}
