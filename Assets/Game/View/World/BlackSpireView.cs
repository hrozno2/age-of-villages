using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.Rendering;
using Terrain = AgeOfVillages.Sim.Terrain;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The Black Spire's own set pieces (view only): black stone fangs standing in the moat round the hags' city, and
    /// crooked posts with green lanterns along the roads, thickest on the causeways. Two merged meshes, built once with
    /// the map: the pieces in the model atlas and the lantern flames in one glowing material.
    /// </summary>
    public static class BlackSpireView
    {
        static readonly Color Flame = new Color(0.55f, 2.3f, 0.75f);
        const float Spacing = 5f;

        public static void Build(MapDef map, Transform parent, List<GameObject> built, List<Object> owned, ViewArt art)
        {
            if (MapTerrainView.LayoutOf(map) != MapLayout.BlackSpire) return;
            var pieces = new MeshKit();
            var flames = new MeshKit();
            Fangs(map, pieces);
            for (int l = 0; l < map.Lanes.Length; l++) Lanterns(map, map.Lanes[l].Waypoints, l, pieces, flames);

            var mesh = pieces.ToMesh("Black spires and lantern posts");
            owned.Add(mesh);
            built.Add(Make(parent, mesh, art.ModelMaterial, true));
            var light = new Material(art.Glow) { name = "Hag lantern (runtime)" };
            light.SetColor("_Color", Flame);
            var glow = flames.ToMesh("Hag lanterns");
            owned.Add(light);
            owned.Add(glow);
            built.Add(Make(parent, glow, light, false));
        }

        // Two fangs in each quarter of the moat, between the road and the fords, each a leaning stack of black stone.
        static void Fangs(MapDef map, MeshKit k)
        {
            var c = new Vector2(map.Width * 0.5f, map.Height * 0.5f);
            for (int i = 0; i < 8; i++)
            {
                float a = (i / 2 * 90f + (i % 2 == 0 ? 20f : 70f)) * Mathf.Deg2Rad;
                var p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 22.3f;
                if (!Wet(map, p)) continue;
                var at = new Vector3(p.x, WorldGround.Height(p.x, p.y) - 0.2f, p.y);
                float tall = 4.6f + Noise.Hash(i, 1, 9301) * 2.4f;
                var lean = new Vector2(c.x - p.x, c.y - p.y).normalized * 0.45f;
                k.Push(at, 0f);
                k.Taper(Vector3.zero, new Vector2(1.7f, 1.7f), new Vector2(1.05f, 1.05f), tall * 0.45f, Swatch.FeltBlack, Swatch.Iron, lean * 0.5f);
                k.Taper(new Vector3(lean.x * 0.5f, tall * 0.45f, lean.y * 0.5f), new Vector2(0.95f, 0.95f), new Vector2(0.08f, 0.08f), tall * 0.55f, Swatch.Iron, Swatch.FeltBlack, lean);
                for (int j = 0; j < 3; j++)
                {
                    float b = j * 2.1f + i;
                    k.Taper(new Vector3(Mathf.Cos(b) * 0.95f, 0f, Mathf.Sin(b) * 0.95f), new Vector2(0.6f, 0.6f), new Vector2(0.05f, 0.05f),
                        1f + Noise.Hash(i, j, 9302) * 1.4f, Swatch.FeltBlack, Swatch.Iron, new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * 0.25f);
                }
                k.Pop();
            }
        }

        static void Lanterns(MapDef map, TilePos[] road, int lane, MeshKit k, MeshKit flames)
        {
            float walked = 0f, next = Spacing;
            int n = lane;
            for (int w = 0; w + 1 < road.Length; w++)
            {
                var a = new Vector2(road[w].X + 0.5f, road[w].Y + 0.5f);
                var ab = new Vector2(road[w + 1].X + 0.5f, road[w + 1].Y + 0.5f) - a;
                float len = ab.magnitude;
                var dir = ab / len;
                for (; next < walked + len; next += Spacing, n++)
                {
                    var side = new Vector2(-dir.y, dir.x) * (n % 2 == 0 ? 3.3f : -3.3f);
                    var p = a + dir * (next - walked) + side;
                    if (!Room(map, p)) continue;
                    Post(k, flames, new Vector3(p.x, WorldGround.Height(p.x, p.y), p.y), Mathf.Atan2(side.y, -side.x) * Mathf.Rad2Deg, n);
                }
                walked += len;
            }
        }

        // A bent bog-oak post with its arm over the road, and the lantern on it. The arm reaches along local +x.
        static void Post(MeshKit k, MeshKit flames, Vector3 at, float yaw, int id)
        {
            float tall = 1.7f + Noise.Hash(id, 1, 9303) * 0.35f;
            k.Push(at, yaw);
            flames.Push(at, yaw);
            k.Beam(new Vector3(0f, -0.1f, 0f), new Vector3(-0.1f, tall * 0.6f, 0.05f), 0.13f, Swatch.Bark);
            k.Beam(new Vector3(-0.1f, tall * 0.6f, 0.05f), new Vector3(0.12f, tall, 0f), 0.1f, Swatch.FeltBlack);
            k.Beam(new Vector3(0.1f, tall, 0f), new Vector3(0.7f, tall + 0.08f, 0f), 0.07f, Swatch.Bark);
            k.Beam(new Vector3(0.64f, tall + 0.06f, 0f), new Vector3(0.64f, tall - 0.14f, 0f), 0.025f, Swatch.Iron);
            k.Block(new Vector3(0.64f, tall - 0.2f, 0f), new Vector3(0.24f, 0.06f, 0.24f), Swatch.Iron);
            k.Block(new Vector3(0.64f, tall - 0.5f, 0f), new Vector3(0.22f, 0.05f, 0.22f), Swatch.Iron);
            flames.Block(new Vector3(0.64f, tall - 0.45f, 0f), new Vector3(0.17f, 0.25f, 0.17f), Swatch.AllyGreen);
            k.Pop();
            flames.Pop();
        }

        static bool Wet(MapDef map, Vector2 p)
        {
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    if (At(map, p.x + dx * 0.9f, p.y + dy * 0.9f) != Terrain.Water) return false;
            return true;
        }

        // Off the towers, the towns, the gathering spots and the road itself.
        static bool Room(MapDef map, Vector2 p)
        {
            var t = At(map, p.x, p.y);
            if (t != Terrain.Grass && t != Terrain.Water && t != Terrain.Ford) return false;
            for (int i = 0; i < map.TownHalls.Length; i++)
                if ((p - new Vector2(map.TownHalls[i].X + 1.5f, map.TownHalls[i].Y + 1.5f)).magnitude < 17f) return false;
            for (int i = 0; i < map.LaneTowers.Length; i++)
                if ((p - new Vector2(map.LaneTowers[i].Origin.X + 1f, map.LaneTowers[i].Origin.Y + 1f)).magnitude < 2.6f) return false;
            for (int i = 0; i < map.ResourcePoints.Length; i++)
                if ((p - new Vector2(map.ResourcePoints[i].Pos.X + 0.5f, map.ResourcePoints[i].Pos.Y + 0.5f)).magnitude < 3f) return false;
            return true;
        }

        static Terrain At(MapDef map, float x, float y)
        {
            int tx = Mathf.FloorToInt(x), ty = Mathf.FloorToInt(y);
            return map.InBounds(tx, ty) ? map.At(tx, ty) : Terrain.Grass;
        }

        static GameObject Make(Transform parent, Mesh mesh, Material mat, bool shadows)
        {
            var go = new GameObject(mesh.name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go;
        }
    }
}
