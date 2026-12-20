using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The Campaign screen until the real one plugs in through <see cref="CampaignScreens.Factory"/>: a surveyor's sketch
    /// of the Long Dry (the continent's outline, twenty-four territory marks and the four factions in their corners),
    /// a line on what is coming, and Back.
    /// </summary>
    public sealed class CampaignPlaceholder : ICampaignScreen
    {
        VisualElement card;

        public void Show(VisualElement host, Action back)
        {
            card = MenuUi.Box("menu-card fe-sheet fe-leather fe-campaign", host, "menu-campaign");
            FrontendArt.Trim(card);
            var head = MenuUi.Box("fe-head", card);
            var headWords = MenuUi.Box("fe-head__words", head);
            MenuUi.Text("THE RACE FOR KADE", "fe-heading", headWords);
            MenuUi.Text("Campaign  -  the war for Caldera's one continent", "fe-heading__sub", headWords);
            var body = MenuUi.Box("fe-campaign__body", card);
            var sheet = MenuUi.Box("fe-campaign__map fe-paper", body);
            var sketch = new Sketch();
            sheet.Add(sketch);
            var words = MenuUi.Box("fe-campaign__words", body);
            MenuUi.Text("Caldera's one continent is all desert: salt flats, dune seas, red mesas and the rusting wrecks of the First Landing.",
                "fe-body", words);
            MenuUi.Text("Four factions start in its corners. Take a neighbour's territory by winning the battle for it, trade and make pacts between battles, and hold eighteen territories or every rival capital to rule the Long Dry.",
                "fe-body", words);
            var note = MenuUi.Box("fe-note", words);
            MenuUi.Text("SURVEYORS STILL OUT", "fe-key-label", note);
            MenuUi.Text("The campaign map is being drawn. Skirmish lets you fight on any ground with any faction meanwhile.", "fe-body fe-body--small", note, "campaign-note");
            var foot = MenuUi.Box("menu-row menu-row--end", card);
            foot.Add(FrontendUi.Button("campaign-back", "Back", () => { MenuSounds.Back(); back(); }, false));
            FrontendArt.Skin(card);
        }

        public void Hide() { if (card != null) card.RemoveFromHierarchy(); card = null; }

        sealed class Sketch : VisualElement
        {
            public Sketch()
            {
                pickingMode = PickingMode.Ignore;
                style.flexGrow = 1;
                generateVisualContent += Paint;
            }

            void Paint(MeshGenerationContext ctx)
            {
                var r = contentRect;
                if (float.IsNaN(r.width) || r.width < 40f) return;
                var p = ctx.painter2D;
                var ink = new Color(0.36f, 0.24f, 0.14f, 0.85f);
                var rng = new System.Random(24);
                // The continent: a lumpy outline traced in brown ink, filled faintly.
                var c = r.center;
                var outline = new List<Vector2>();
                for (int i = 0; i < 48; i++)
                {
                    float a = i / 48f * Mathf.PI * 2f;
                    float k = 0.86f + 0.1f * Mathf.Sin(a * 3f + 0.6f) + 0.05f * Mathf.Sin(a * 7f + 1.3f) + (float)rng.NextDouble() * 0.03f;
                    outline.Add(c + new Vector2(Mathf.Cos(a) * r.width * 0.45f * k, Mathf.Sin(a) * r.height * 0.42f * k));
                }
                p.fillColor = new Color(0.82f, 0.62f, 0.38f, 0.35f);
                p.strokeColor = ink;
                p.lineWidth = 2.2f;
                p.lineJoin = LineJoin.Round;
                p.BeginPath(); p.MoveTo(outline[0]); for (int i = 1; i < outline.Count; i++) p.LineTo(outline[i]); p.ClosePath();
                p.Fill(); p.Stroke();
                // A dry river and a rail line.
                p.strokeColor = new Color(0.25f, 0.4f, 0.5f, 0.6f);
                p.lineWidth = 2f;
                p.BeginPath();
                for (int i = 0; i <= 12; i++)
                {
                    var v = new Vector2(r.x + r.width * (0.2f + i * 0.05f), r.y + r.height * (0.2f + i * 0.055f + Mathf.Sin(i * 0.9f) * 0.03f));
                    if (i == 0) p.MoveTo(v); else p.LineTo(v);
                }
                p.Stroke();
                // Twenty-four territory marks on a rough grid.
                var marks = new List<Vector2>();
                for (int y = 0; y < 4; y++)
                    for (int x = 0; x < 6; x++)
                        marks.Add(new Vector2(r.x + r.width * (0.17f + x * 0.133f + ((float)rng.NextDouble() - 0.5f) * 0.05f),
                            r.y + r.height * (0.2f + y * 0.2f + ((float)rng.NextDouble() - 0.5f) * 0.06f)));
                p.strokeColor = new Color(0.36f, 0.24f, 0.14f, 0.35f);
                p.lineWidth = 1.2f;
                for (int i = 0; i < marks.Count; i++)
                {
                    if (i % 6 != 5) { p.BeginPath(); p.MoveTo(marks[i]); p.LineTo(marks[i + 1]); p.Stroke(); }
                    if (i + 6 < marks.Count) { p.BeginPath(); p.MoveTo(marks[i]); p.LineTo(marks[i + 6]); p.Stroke(); }
                }
                p.fillColor = ink;
                foreach (var m in marks) { p.BeginPath(); p.Arc(m, 3.4f, 0f, 360f); p.Fill(); }
                // The four factions in the corners.
                float s = Mathf.Min(r.width, r.height) * 0.2f;
                var corners = new[] { marks[0], marks[5], marks[18], marks[23] };
                for (int i = 0; i < 4; i++)
                    FactionArt.Draw(p, FactionArt.Ids[i], new Rect(corners[i].x - s * 0.5f, corners[i].y - s * 0.5f, s, s));
            }
        }
    }
}
