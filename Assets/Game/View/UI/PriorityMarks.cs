using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>The core game: a small star over each of the player's buildings marked Priority (owner, 24 Dec). Pooled labels.</summary>
    public sealed class PriorityMarks : IHudPart
    {
        MatchRunner runner;
        VisualElement root, layer;
        readonly List<Label> labels = new List<Label>();

        /// <summary>Marks shown last frame, for tests.</summary>
        public static int Shown { get; private set; }

        public void Build(VisualElement root, MatchRunner runner)
        {
            foreach (var l in labels) l.RemoveFromHierarchy();
            labels.Clear();
            this.runner = runner;
            this.root = root;
            layer = root.Q("world-labels");
        }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            var cam = Camera.main;
            int used = 0;
            if (m != null && layer != null && cam != null && root.panel != null && AgeOfVillages.Sim.Stream.On(m.State))
                foreach (var b in m.State.Buildings)
                {
                    if (!b.Priority || b.Owner != runner.HumanPlayer) continue;
                    var def = m.Defs.buildings[b.Def];
                    var world = new Vector3(b.Origin.X + def.width * 0.5f, 0f, b.Origin.Y + def.height * 0.5f);
                    world.y = WorldGround.Height(world.x, world.z) + 3.2f;
                    if (Vector3.Dot(world - cam.transform.position, cam.transform.forward) <= 0f) continue;
                    var label = LabelAt(used++);
                    label.RemoveFromClassList("hidden");
                    var at = RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, world, cam);
                    label.style.left = at.x;
                    label.style.top = at.y;
                }
            for (int i = used; i < labels.Count; i++) labels[i].AddToClassList("hidden");
            Shown = used;
        }

        Label LabelAt(int index)
        {
            while (labels.Count <= index)
            {
                var l = new Label("★") { name = "priority-mark", pickingMode = PickingMode.Ignore };
                l.AddToClassList("world-label");
                l.AddToClassList("star-badge");
                l.AddToClassList("hidden");
                layer.Add(l);
                labels.Add(l);
            }
            return labels[index];
        }
    }
}
