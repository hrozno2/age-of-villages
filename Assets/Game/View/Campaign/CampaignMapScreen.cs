using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Slice 3: the campaign map. Shows the Vitroseau political map as background, one marker per territory
    /// placed at its x/y percent (tinted by owner, capitals marked), and links drawn between linked regions.
    /// Markers are built once; on state change only their classes are updated.
    /// OnEndTurn fires when the player clicks the "End Turn" button. OnMarkerClick fires when a territory marker is clicked.
    /// </summary>
    public sealed class CampaignMapScreen : ICampaignScreen
    {
        VisualElement root, mapBg, markersLayer, linksLayer;
        VisualElement endTurnBtn;

        /// <summary>The active game instance. Set by the caller before Show().</summary>
        public Sim.Campaign.CampaignGame Game { get; set; }

        /// <summary>Fired when the player clicks "End Turn".</summary>
        public event Action OnEndTurn;

        /// <summary>Fired when a territory marker is clicked, with the territory index.</summary>
        public event Action<int> OnMarkerClick;

        // Per-territory marker elements (built once in Show()).
        VisualElement[] markers;

        public void Show(VisualElement host, Action back)
        {
            if (Game == null) throw new InvalidOperationException("CampaignMapScreen.Show called with null Game");

            host.Clear();
            root = new VisualElement { name = "campaign-map" };
            root.AddToClassList("fe");
            root.AddToClassList("campaign-map-screen");
            host.Add(root);

            // Map background.
            mapBg = new VisualElement();
            mapBg.AddToClassList("campaign-map__bg");
            var tex = Resources.Load<Texture2D>("campaign-map");
            if (tex != null) mapBg.style.backgroundImage = new StyleBackground(tex);
            root.Add(mapBg);

            // Links layer (drawn behind markers).
            linksLayer = new VisualElement();
            linksLayer.AddToClassList("campaign-map__links");
            linksLayer.pickingMode = PickingMode.Ignore;
            root.Add(linksLayer);

            // Markers layer.
            markersLayer = new VisualElement();
            markersLayer.AddToClassList("campaign-map__markers");
            root.Add(markersLayer);

            var defs = Game.Defs;
            markers = new VisualElement[defs.Territories.Count];

            for (int i = 0; i < defs.Territories.Count; i++)
            {
                var t = defs.Territories[i];
                var m = CreateMarker(i, t);
                markers[i] = m;
            }

            DrawLinks(defs);
            UpdateMarkers();

            // End Turn button.
            var foot = MenuUi.Box("menu-row menu-row--end", root, "campaign-map__foot");
            endTurnBtn = FrontendUi.Button("campaign-end-turn", "End Turn", () => { OnEndTurn?.Invoke(); }, false);
            foot.Add(endTurnBtn);

            // Back button.
            foot.Add(FrontendUi.Button("campaign-map-back", "Back", () => { back(); }, false));

            // Style the map root.
            root.style.flexGrow = 1;
            root.style.flexShrink = 1;
            root.style.flexBasis = Length.Percent(100);
            root.style.width = Length.Percent(100);
        }

        VisualElement CreateMarker(int index, Sim.Campaign.TerritoryDef t)
        {
            var m = new VisualElement();
            m.AddToClassList("campaign-map__marker");
            m.name = "territory-" + t.Id;
            m.style.left = new StyleLength(new Length(t.X, Length.Percent));
            m.style.top = new StyleLength(new Length(t.Y, Length.Percent));
            m.style.position = Position.Absolute;
            m.style.width = 16f;
            m.style.height = 16f;
            m.style.marginLeft = new StyleLength(new Length(-8, Length.Pixel));
            m.style.marginTop = new StyleLength(new Length(-8, Pixel));

            // Click handler.
            m.RegisterCallback<PointerDownEvent>(evt =>
            {
                OnMarkerClick?.Invoke(index);
            });

            markersLayer.Add(m);
            return m;
        }

        void DrawLinks(Sim.Campaign.CampaignDefs defs)
        {
            linksLayer.Clear();
            var drawn = new HashSet<(int, int)>();

            for (int i = 0; i < defs.Territories.Count; i++)
            {
                var t = defs.Territories[i];
                for (int j = 0; j < t.Links.Length; j++)
                {
                    int nb = t.Links[j];
                    if (nb <= i) continue; // avoid duplicates
                    var key = (Mathf.Min(i, nb), Mathf.Max(i, nb));
                    if (!drawn.Contains(key))
                    {
                        drawn.Add(key);
                        DrawLink(i, nb);
                    }
                }
            }
        }

        void DrawLink(int a, int b)
        {
            var ta = Game.Defs.Territories[a];
            var tb = Game.Defs.Territories[b];

            // Create a line element between the two territories.
            var line = new VisualElement();
            line.AddToClassList("campaign-map__link");
            line.pickingMode = PickingMode.Ignore;

            // Calculate center point and dimensions for the line.
            float x1 = ta.X, y1 = ta.Y;
            float x2 = tb.X, y2 = tb.Y;
            float cx = (x1 + x2) / 2f;
            float cy = (y1 + y2) / 2f;
            float dx = x2 - x1;
            float dy = y2 - y1;
            float length = Mathf.Sqrt(dx * dx + dy * dy);

            line.style.left = new StyleLength(new Length(cx, Length.Percent));
            line.style.top = new StyleLength(new Length(cy, Length.Percent));
            line.style.width = new StyleLength(new Length(length, Length.Percent));
            line.style.height = 2f;
            line.style.position = Position.Absolute;
            line.style.transform = new StyleTranslate(new Vector3(cx, cy, 0));

            // Rotate to align with the link direction.
            float angle = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
            line.style.rotate = new StyleRotate(new Quaternion(0, 0, angle, 1));

            linksLayer.Add(line);
        }

        public void UpdateMarkers()
        {
            var defs = Game.Defs;
            for (int i = 0; i < markers.Length; i++)
            {
                var m = markers[i];
                m.ClearClassList();
                m.AddToClassList("campaign-map__marker");

                int owner = Game.Owner(i);
                if (owner >= 0)
                {
                    var factionId = defs.Factions[owner].Id;
                    m.AddToClassList("campaign-map__marker--" + factionId);
                }
                else
                {
                    m.AddToClassList("campaign-map__marker--neutral");
                }

                if (defs.Territories[i].Capital)
                    m.AddToClassList("campaign-map__marker--capital");

                if (!Game.IsDiscovered(i))
                    m.AddToClassList("campaign-map__marker--hidden");
            }
        }

        public void Hide() { if (root != null) root.RemoveFromHierarchy(); root = null; }
    }
}
