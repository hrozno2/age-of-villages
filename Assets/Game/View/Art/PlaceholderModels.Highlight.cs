using System.Collections.Generic;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// What marks a hero out in a crowd without making the figure bigger: a broad ring on the ground and a thin line of
    /// light round the outline, both in the side's colour. The ring is a spur's rowel (a circle with points) for the first
    /// side and a square with corner brackets for the second, so the sides differ by shape too, and it carries an
    /// arrowhead the way the hero faces. One mesh and one draw for the ring.
    /// </summary>
    public static partial class PlaceholderModels
    {
        static readonly Dictionary<int, Mesh> heroMarkers = new Dictionary<int, Mesh>();

        sealed class Flat
        {
            public readonly List<Vector3> Verts = new List<Vector3>();
            public readonly List<Color> Colors = new List<Color>();
            public readonly List<int> Tris = new List<int>();

            int Point(Vector2 p, Color c) { Verts.Add(new Vector3(p.x, 0.035f, p.y)); Colors.Add(c); return Verts.Count - 1; }

            public void Tri(Vector2 a, Vector2 b, Vector2 c, Color ca, Color cb, Color cc)
            {
                Tris.Add(Point(a, ca)); Tris.Add(Point(b, cb)); Tris.Add(Point(c, cc));
            }

            /// <summary>A band between two distances from the centre, round a polygon of these corners (unit length).</summary>
            public void Band(Vector2[] corners, float inner, float outer, Color ci, Color co)
            {
                int start = Verts.Count;
                foreach (var d in corners) { Point(d * inner, ci); Point(d * outer, co); }
                int n = corners.Length;
                for (int i = 0; i < n; i++)
                {
                    int a = start + i * 2, b = start + (i + 1) % n * 2;
                    Tris.Add(a); Tris.Add(a + 1); Tris.Add(b + 1);
                    Tris.Add(a); Tris.Add(b + 1); Tris.Add(b);
                }
            }
        }

        static Mesh HeroMarker(int owner)
        {
            if (heroMarkers.TryGetValue(owner, out var mesh) && mesh != null) return mesh;
            var team = Palette.Team(owner);
            var line = new Color(team.r, team.g, team.b, 1f);
            var pale = Color.Lerp(line, Color.white, 0.55f);
            var ink = new Color(0.07f, 0.05f, 0.04f, 0.6f);
            var none = new Color(team.r, team.g, team.b, 0f);
            var k = new Flat();
            bool round = owner == 0;
            int sides = round ? 24 : 4;
            var at = new Vector2[sides];
            for (int i = 0; i < sides; i++)
            {
                float a = ((owner == 1 ? 45f : 0f) + i * 360f / sides) * Mathf.Deg2Rad;
                at[i] = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
            }
            // Distances are to a corner: the square's corners reach further for the same width of ring.
            float r = round ? 0.6f : 0.8f, w = round ? 1f : 1.414f;
            // A pool of the side's light inside, brightest at the ring; the dark edge that lifts it off any ground; the band.
            k.Band(at, 0.12f, r - 0.05f * w, none, new Color(team.r, team.g, team.b, 0.42f));
            k.Band(at, r - 0.085f * w, r + 0.085f * w, ink, ink);
            k.Band(at, r - 0.055f * w, r + 0.055f * w, line, line);
            k.Band(at, r - 0.012f * w, r + 0.018f * w, pale, pale);
            if (round)
            {
                // The rowel's points, all but the front one.
                for (int i = 1; i < 8; i++)
                {
                    float a = i * Mathf.PI * 0.25f;
                    var d = new Vector2(Mathf.Sin(a), Mathf.Cos(a)); var across = new Vector2(d.y, -d.x);
                    k.Tri(d * (r + 0.06f) - across * 0.1f, d * (r + 0.27f), d * (r + 0.06f) + across * 0.1f, ink, ink, ink);
                    k.Tri(d * (r + 0.04f) - across * 0.07f, d * (r + 0.21f), d * (r + 0.04f) + across * 0.07f, line, line, line);
                }
            }
            else
            {
                // Corner brackets standing off the square (or the neutral diamond).
                foreach (var d in at)
                {
                    var across = new Vector2(d.y, -d.x);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        // Each arm runs back along the side of the square it belongs to.
                        var along = (-d + across * s) * 0.7071f; var tip = d * (r + 0.24f); var inner = d * (r + 0.14f);
                        Vector2 a = tip, b = tip + along * 0.34f, c = inner + along * 0.34f - along * 0.07f;
                        if (s > 0) { k.Tri(a, b, c, line, line, line); k.Tri(a, c, inner, line, line, line); }
                        else { k.Tri(a, c, b, line, line, line); k.Tri(a, inner, c, line, line, line); }
                    }
                }
            }
            // The arrowhead: which way the hero faces.
            float front = round ? r + 0.1f : 0.8f * 0.7071f + 0.12f;
            k.Tri(new Vector2(-0.21f, front - 0.04f), new Vector2(0f, front + 0.33f), new Vector2(0.21f, front - 0.04f), ink, ink, ink);
            k.Tri(new Vector2(-0.15f, front), new Vector2(0f, front + 0.26f), new Vector2(0.15f, front), pale, line, pale);
            mesh = new Mesh { name = "Hero marker " + owner };
            mesh.SetVertices(k.Verts);
            mesh.SetColors(k.Colors);
            mesh.SetUVs(0, k.Verts.ConvertAll(v => new Vector2(0.5f, 0.5f)));
            mesh.SetTriangles(k.Tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            heroMarkers[owner] = mesh;
            return mesh;
        }

        static readonly Dictionary<int, Material> rims = new Dictionary<int, Material>();

        /// <summary>Puts the line of light in the side's colour round every piece of a hero's figure. It is a second material
        /// on the same renderers: no new objects.</summary>
        public static void AddRim(GameObject figure, int owner)
        {
            if (!rims.TryGetValue(owner, out var rim) || rim == null)
            {
                var shader = Resources.Load<Shader>("HeroRim");
                if (shader == null) return;
                rim = new Material(shader) { name = "Hero rim " + owner };
                rim.SetColor("_Color", Color.Lerp(Palette.Team(owner), Color.white, 0.22f));
                rims[owner] = rim;
            }
            var models = ViewArt.Require().FigureMaterial;
            var both = new[] { models, rim };
            foreach (var r in figure.GetComponentsInChildren<MeshRenderer>(true))
                if (r.sharedMaterial == models) r.sharedMaterials = both;
        }

        static Mesh bottleMesh, sparkMesh;
        static readonly Mesh[] pips = new Mesh[2];

        /// <summary>The bottle a hero carries from the Saloon, on the belt: its cork at the top, about a hand long.</summary>
        public static Mesh BeltBottle()
        {
            if (bottleMesh != null) return bottleMesh;
            var k = new MeshKit();
            k.Cylinder(new Vector3(0f, -0.1f, 0f), 0.06f, 0.06f, 0.13f, 7, Swatch.Cactus, Swatch.Cactus);
            k.Cylinder(new Vector3(0f, 0.03f, 0f), 0.06f, 0.024f, 0.04f, 7, Swatch.Cactus, Swatch.Cactus, false);
            k.Cylinder(new Vector3(0f, 0.07f, 0f), 0.024f, 0.024f, 0.06f, 5, Swatch.Plank, Swatch.Plank);
            k.Cylinder(new Vector3(0f, -0.07f, 0f), 0.063f, 0.063f, 0.06f, 7, Swatch.Canvas, Swatch.Canvas, false);
            bottleMesh = k.ToMesh("Belt bottle");
            return bottleMesh;
        }

        /// <summary>A warm glow seen the same from every side: three soft discs through each other.</summary>
        public static Mesh PowderSpark()
        {
            if (sparkMesh != null) return sparkMesh;
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var cols = new List<Color>(); var tris = new List<int>();
            for (int i = 0; i < 3; i++)
            {
                var a = i == 0 ? Vector3.right : i == 1 ? Vector3.up : Vector3.forward; var b = i == 0 ? Vector3.up : i == 1 ? Vector3.forward : Vector3.right;
                int n = verts.Count;
                for (int c = 0; c < 4; c++)
                {
                    float u = c == 0 || c == 1 ? -1f : 1f, v = c == 0 || c == 3 ? -1f : 1f;
                    verts.Add((a * u + b * v) * 0.5f); uvs.Add(new Vector2(u * 0.5f + 0.5f, v * 0.5f + 0.5f)); cols.Add(new Color(1f, 0.5f, 0.14f, 0.8f));
                }
                tris.Add(n); tris.Add(n + 1); tris.Add(n + 2); tris.Add(n); tris.Add(n + 2); tris.Add(n + 3);
            }
            sparkMesh = new Mesh { name = "Powder spark" };
            sparkMesh.SetVertices(verts); sparkMesh.SetUVs(0, uvs); sparkMesh.SetColors(cols); sparkMesh.SetTriangles(tris, 0);
            sparkMesh.RecalculateNormals(); sparkMesh.RecalculateBounds();
            return sparkMesh;
        }

        /// <summary>The small mark beside a hero's bar: 0 a flame (fresh powder), 1 a green bottle (carried). Flat, about a
        /// quarter unit tall, standing on its base.</summary>
        public static Mesh HeroPip(int kind)
        {
            if (pips[kind] != null) return pips[kind];
            var k = new MeshKit();
            const float z = -0.004f;
            if (kind == 0)
            {
                Kite(k, 0f, -0.03f, 0.13f, 0.27f, 0f, Swatch.FeltBlack);
                Kite(k, 0f, 0f, 0.1f, 0.21f, z, Swatch.HardHat);
                Kite(k, 0f, 0.01f, 0.055f, 0.11f, z * 2f, Swatch.GoldFleck);
            }
            else
            {
                Plate(k, 0f, -0.03f, 0.1f, 0.17f, 0f, Swatch.FeltBlack); Plate(k, 0f, 0.1f, 0.055f, 0.15f, 0f, Swatch.FeltBlack);
                Plate(k, 0f, 0f, 0.07f, 0.12f, z, Swatch.Leaf); Plate(k, 0f, 0.1f, 0.028f, 0.09f, z, Swatch.Leaf);
                Plate(k, 0f, 0.18f, 0.028f, 0.04f, z * 2f, Swatch.Canvas);
            }
            pips[kind] = k.ToMesh(kind == 0 ? "Powder pip" : "Bottle pip");
            return pips[kind];
        }

        static void Plate(MeshKit k, float x, float y, float half, float h, float z, Swatch s)
        {
            k.Quad(new Vector3(x - half, y, z), new Vector3(x - half, y + h, z), new Vector3(x + half, y + h, z), new Vector3(x + half, y, z), s, 0.8f, 1f, true);
        }

        static void Kite(MeshKit k, float x, float y, float half, float h, float z, Swatch s)
        {
            k.Quad(new Vector3(x, y, z), new Vector3(x - half, y + h * 0.36f, z), new Vector3(x, y + h, z), new Vector3(x + half, y + h * 0.36f, z), s, 0.8f, 1f, true);
        }
    }
}
