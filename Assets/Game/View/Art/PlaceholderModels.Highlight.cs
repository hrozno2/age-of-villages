using System.Collections.Generic;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// What marks a hero out in a crowd without making the figure bigger: a fine ring on the ground and a thin line of
    /// light round the outline, both in the side's colour. The ring is a circle for your own side
    /// and a square with round corners for the rival, so the sides differ by shape too, and it carries a small tick the
    /// way the hero faces. One mesh and one draw for the ring.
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
            var soft = Color.Lerp(team, Color.white, 0.25f); soft.a = 0.72f;
            var none = new Color(team.r, team.g, team.b, 0f);
            var k = new Flat();
            int look = Palette.Seen(owner);
            bool round = HudArt.Team(look) == 0; // allied towns included
            // A circle for your own side, a square with soft corners for the rival, a diamond of the same for the wild.
            const int sides = 48;
            var at = new Vector2[sides];
            for (int i = 0; i < sides; i++)
            {
                float a = i * 360f / sides * Mathf.Deg2Rad, x = Mathf.Sin(a), y = Mathf.Cos(a);
                float reach = round ? 1f : 0.94f / Mathf.Pow(Mathf.Pow(Mathf.Abs(x), 7f) + Mathf.Pow(Mathf.Abs(y), 7f), 1f / 7f);
                at[i] = new Vector2(x, y) * reach;
                if (!round && look != 1) at[i] = new Vector2(at[i].x + at[i].y, at[i].y - at[i].x) * 0.7071f;
            }
            const float r = 0.58f;
            // A breath of the side's light on the ground inside, then a hair line that melts away on both sides.
            var faint = new Color(team.r, team.g, team.b, 0.13f);
            k.Band(at, 0.2f, r, none, faint);
            k.Band(at, r - 0.045f, r - 0.008f, none, soft);
            k.Band(at, r - 0.008f, r + 0.012f, soft, soft);
            k.Band(at, r + 0.012f, r + 0.055f, soft, none);
            // A small tick on the line: which way the hero faces.
            k.Tri(new Vector2(-0.065f, r + 0.05f), new Vector2(0f, r + 0.15f), new Vector2(0.065f, r + 0.05f), soft, soft, soft);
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
                rim.SetColor("_Color", Color.Lerp(Palette.Team(owner), Color.white, 0.12f));
                rims[owner] = rim;
            }
            var art = ViewArt.Require();
            var models = art.FigureMaterial;
            var worn = art.TravelMaterial; // the rounded figures' one skinned mesh
            var both = new[] { models, rim };
            var wornBoth = new[] { worn, rim };
            foreach (var r in figure.GetComponentsInChildren<Renderer>(true))
                if (r.sharedMaterial == models) r.sharedMaterials = both;
                else if (r.sharedMaterial == worn) r.sharedMaterials = wornBoth;
        }

        static Mesh bottleMesh;
        static readonly Dictionary<Color, Mesh> sparks = new Dictionary<Color, Mesh>();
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
        public static Mesh PowderSpark() { return Spark(new Color(1f, 0.42f, 0.1f)); }

        /// <summary>The same glow in another colour.</summary>
        public static Mesh Spark(Color color)
        {
            if (sparks.TryGetValue(color, out var made) && made != null) return made;
            color.a = 0.5f;
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var cols = new List<Color>(); var tris = new List<int>();
            for (int i = 0; i < 3; i++)
            {
                var a = i == 0 ? Vector3.right : i == 1 ? Vector3.up : Vector3.forward; var b = i == 0 ? Vector3.up : i == 1 ? Vector3.forward : Vector3.right;
                int n = verts.Count;
                for (int c = 0; c < 4; c++)
                {
                    float u = c == 0 || c == 1 ? -1f : 1f, v = c == 0 || c == 3 ? -1f : 1f;
                    verts.Add((a * u + b * v) * 0.17f); uvs.Add(new Vector2(u * 0.5f + 0.5f, v * 0.5f + 0.5f)); cols.Add(color);
                }
                tris.Add(n); tris.Add(n + 1); tris.Add(n + 2); tris.Add(n); tris.Add(n + 2); tris.Add(n + 3);
            }
            var sparkMesh = new Mesh { name = "Powder spark" };
            sparkMesh.SetVertices(verts); sparkMesh.SetUVs(0, uvs); sparkMesh.SetColors(cols); sparkMesh.SetTriangles(tris, 0);
            sparkMesh.RecalculateNormals(); sparkMesh.RecalculateBounds();
            color.a = 1f;
            return sparks[color] = sparkMesh;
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
