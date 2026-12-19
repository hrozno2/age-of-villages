using System;
using System.Collections.Generic;
using AgeOfVillages.Sim.Campaign;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The political map: the Vitroseau image as background, links drawn between neighbouring regions, and one
    /// marker per region at its x/y percentage tinted by owner. Capitals and locked spine regions are marked.
    /// Links are painted in one pass on layout and state changes; nothing is allocated per frame.
    /// </summary>
    public sealed class CampaignMapView : VisualElement
    {
        const float ImageAspect = 2000f / 1414f;

        readonly CampaignDefs defs;
        readonly CampaignGame game;
        readonly Action<int> onPick;
        readonly VisualElement markers;
        readonly List<Button> buttons = new List<Button>();
        readonly Texture2D texture;
        readonly Func<int, string> nameOf;
        readonly Label hover;
        int selected = -1;

        public CampaignMapView(CampaignDefs defs, CampaignGame game, Action<int> onPick, Func<int, string> nameOf = null)
        {
            this.nameOf = nameOf;
            this.defs = defs;
            this.game = game;
            this.onPick = onPick;
            name = "campaign-map-view";
            AddToClassList("campaign-map-view");
            pickingMode = PickingMode.Ignore;
            style.aspectRatio = new StyleRatio(new Ratio(ImageAspect));
            texture = LoadTexture();
            if (texture != null)
            {
                style.backgroundImage = new StyleBackground(texture);
                AddToClassList("campaign-map-view--image");
            }
            generateVisualContent += PaintLinks;

            markers = MenuUi.Box("campaign-markers", this, "campaign-markers");
            markers.pickingMode = PickingMode.Ignore;
            BuildMarkers();
            hover = MenuUi.Text("", "campaign-map-hover hidden", this, "campaign-map-hover");
            hover.pickingMode = PickingMode.Ignore;
            Refresh();
        }

        void Hover(int index)
        {
            if (hover == null || nameOf == null) return;
            if (index < 0) { hover.AddToClassList("hidden"); return; }
            hover.text = nameOf(index);
            hover.RemoveFromClassList("hidden");
        }

        static Texture2D LoadTexture()
        {
            try { return Resources.Load<Texture2D>("campaign-map"); }
            catch (Exception e) { Debug.LogWarning("campaign-map: " + e.Message); return null; }
        }

        void BuildMarkers()
        {
            for (int i = 0; i < defs.Territories.Count; i++)
            {
                int index = i;
                var t = defs.Territories[i];
                var b = new Button(() => onPick?.Invoke(index)) { name = "campaign-marker-" + t.Id, focusable = false, text = "" };
                b.ClearClassList();
                b.AddToClassList("campaign-marker");
                b.AddToClassList("campaign-owner-neutral");
                b.style.left = Length.Percent(t.X);
                b.style.top = Length.Percent(t.Y);
                b.style.translate = new Translate(Length.Percent(-50f), Length.Percent(-50f));
                if (t.Capital) b.AddToClassList("campaign-marker--capital");
                if (t.Unknown) b.AddToClassList("campaign-marker--unknown");
                if (t.Spine > 0) b.AddToClassList("campaign-marker--spine");
                var label = MenuUi.Text((i + 1).ToString(), "campaign-marker__label", b);
                label.pickingMode = PickingMode.Ignore;
                b.RegisterCallback<PointerEnterEvent>(_ => { if (b.enabledInHierarchy) MenuSounds.Hover(); Hover(index); });
                b.RegisterCallback<PointerLeaveEvent>(_ => Hover(-1));
                b.clicked += MenuSounds.Press;
                buttons.Add(b);
                markers.Add(b);
            }
        }

        /// <summary>Re-reads ownership, fort and spine locks into the markers and repaints the links.</summary>
        public void Refresh()
        {
            for (int i = 0; i < buttons.Count; i++)
            {
                var b = buttons[i];
                int owner = game.Owner(i);
                string ownerClass = owner < 0 ? "campaign-owner-neutral" : "campaign-owner-" + defs.Factions[owner].Id;
                for (int f = 0; f < defs.Factions.Count; f++)
                {
                    string id = "campaign-owner-" + defs.Factions[f].Id;
                    if (id != ownerClass) b.RemoveFromClassList(id);
                }
                b.AddToClassList(ownerClass);
                b.EnableInClassList("campaign-marker--selected", i == selected);
                bool locked = game.SpineLocked(i, out _);
                b.EnableInClassList("campaign-marker--locked", locked);
                if (!locked) b.RemoveFromClassList("campaign-marker--locked");
                var colours = FactionArt.Of(owner < 0 ? "" : defs.Factions[owner].Id);
                // The white lands: unknown and unheld regions stay pale until someone takes them.
                bool white = owner < 0 && defs.Territories[i].Unknown;
                b.style.backgroundColor = white ? new Color(0.93f, 0.90f, 0.82f, 1f) : colours.Primary;
                var label = b.Q<Label>(className: "campaign-marker__label");
                if (label != null) label.style.color = white ? colours.Ink : colours.Secondary;
            }
            MarkDirtyRepaint();
        }

        /// <summary>Highlights one region (-1 for none).</summary>
        public void Select(int territory)
        {
            selected = territory;
            Refresh();
        }

        public int Selected { get { return selected; } }

        void PaintLinks(MeshGenerationContext ctx)
        {
            var r = contentRect;
            if (float.IsNaN(r.width) || r.width < 2f || r.height < 2f) return;
            var p = ctx.painter2D;
            p.lineWidth = 1.5f;
            p.lineCap = LineCap.Round;
            var n = defs.Territories.Count;
            for (int i = 0; i < n; i++)
            {
                var a = defs.Territories[i];
                foreach (int k in a.Links)
                {
                    if (k < i) continue;
                    var b = defs.Territories[k];
                    var pa = new Vector2(r.x + r.width * a.X / 100f, r.y + r.height * a.Y / 100f);
                    var pb = new Vector2(r.x + r.width * b.X / 100f, r.y + r.height * b.Y / 100f);
                    bool near = selected >= 0 && (i == selected || k == selected);
                    p.strokeColor = near ? new Color(0.92f, 0.78f, 0.42f, 0.85f) : new Color(0.22f, 0.15f, 0.08f, 0.42f);
                    p.lineWidth = near ? 2.4f : 1.4f;
                    p.BeginPath();
                    p.MoveTo(pa);
                    p.LineTo(pb);
                    p.Stroke();
                }
            }
        }
    }
}
