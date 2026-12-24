using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Maps round: draws the Badlands-family terrain on top of the ground, in the layout's colours (<see cref="MapLook"/>;
    /// salt, and drifts on the newer maps, are painted into the ground texture instead). Landscape round: nothing is a
    /// tile-sized box any more. The mesas are one smoothed rock mass with cliffs (<see cref="MapRelief"/>), the water
    /// has a rounded bank with a dark wet strip (ice on the snow map), fords are pale gravel beds with stones, dune and
    /// ruin tints are rounded patches, and ruins are low broken walls that run on from one ruin tile into the next.
    /// Built once per map into three merged meshes (water; rock, banks and walls; bridge planks) with three materials;
    /// nothing per frame. Maps without features draw nothing. Low graphics casts no shadows.
    /// </summary>
    public static class MapTerrainView
    {
        const float Lift = 0.03f;
        /// <summary>How high the top of a bridge's planks lies over the earth (every other one a finger higher or lower).</summary>
        public const float DeckHigh = 0.14f;

        /// <summary>The layout a map was made as, so the view rebuilds when one family map follows another.</summary>
        public static MapLayout LayoutOf(MapDef map) { return map.Features != null ? map.Features.Shape : map.Layout; }

        /// <summary>The map preview's colour for a tile on a layout: that layout's ground, drift, rock and water tones.</summary>
        public static Color32 PreviewColor(MapLayout layout, Sim.Terrain t, Color32 otherwise)
        {
            var look = MapLook.For(layout);
            if (ReferenceEquals(look, MapLook.Default)) return PreviewColor(t, otherwise);
            switch (t)
            {
                case Sim.Terrain.Grass: return look.Grass;
                case Sim.Terrain.Water: return look.Water;
                case Sim.Terrain.Ford: return Color.Lerp(look.Water, look.Grass, 0.45f);
                case Sim.Terrain.Mesa: return Swatches.ColorOf(look.MesaSide);
                case Sim.Terrain.Dune: return look.DriftInGround ? (Color32)look.Drift : PreviewColor(t, otherwise);
                case Sim.Terrain.Salt: return look.Salt;
                case Sim.Terrain.Dirt: return look.WashDirt > 0f ? (Color32)Color.Lerp(otherwise, look.Wash, look.WashDirt) : otherwise;
                default: return PreviewColor(t, otherwise);
            }
        }

        /// <summary>The map preview's colour for a tile: the new terrain's own, else the given colour.</summary>
        public static Color32 PreviewColor(Sim.Terrain t, Color32 otherwise)
        {
            switch (t)
            {
                case Sim.Terrain.Water: return new Color32(0x4E, 0x80, 0x94, 255);
                case Sim.Terrain.Ford: return new Color32(0x86, 0xA9, 0xAE, 255);
                case Sim.Terrain.Bridge: return new Color32(0x8A, 0x63, 0x3E, 255);
                case Sim.Terrain.Mesa: return new Color32(0x9C, 0x4A, 0x2E, 255);
                case Sim.Terrain.Dune: return new Color32(0xD8, 0xB7, 0x7C, 255);
                case Sim.Terrain.Ruins: return new Color32(0x8E, 0x84, 0x78, 255);
                case Sim.Terrain.Salt: return new Color32(0xE6, 0xE0, 0xD2, 255);
                default: return otherwise;
            }
        }

        public static void Build(MapDef map, Transform parent, List<GameObject> built, List<Object> owned, ViewArt art)
        {
            MapRelief.ForgetTop();
            if (map.Features == null) return;
            bool low = GraphicsQuality.Low;
            int perTile = low ? 2 : 3;
            var look = MapLook.Of(map); // weather maps round: the layout's swatches and water tone
            var relief = MapRelief.For(LayoutOf(map));

            var planks = new MeshKit();      // bridge decks and ford stones, in the model atlas
            var solid = new ReliefMesh();    // rock, banks, ford beds, tints, ruin walls, in the relief texture
            bool water = false, ford = false, mesa = false, dune = false;
            for (int y = 0; y < map.Height; y++)
                for (int x = 0; x < map.Width; x++)
                {
                    float h = WorldGround.Height(x + 0.5f, y + 0.5f);
                    switch (map.At(x, y))
                    {
                        case Sim.Terrain.Water: water = true; break;
                        case Sim.Terrain.Ford:
                            water = ford = true;
                            FordStones(planks, x, y, h);
                            break;
                        case Sim.Terrain.Mesa: mesa = true; break;
                        // Painted into the ground texture with soft edges where the look says so; else a tint patch.
                        case Sim.Terrain.Dune: dune |= !look.DriftInGround; break;
                        // Salt is painted into the ground texture (PlaceholderTextures), at every graphics level.
                        case Sim.Terrain.Ruins:
                            RuinWalls(solid, map, x, y, h, low);
                            break;
                    }
                }

            foreach (var c in map.Features.Crossings) if (c.Bridge) Deck(planks, map, c);

            var capShader = mesa && relief.GroundCaps && TerrainDetail.Tuning.groundShader ? Resources.Load<Shader>("DesertGround") : null;
            var caps = capShader != null && capShader.isSupported ? new ReliefMesh() : solid; // the tops, as open country
            if (mesa) relief.BuildRock(map, low, solid, caps);
            if (dune) Patch(solid, map, t => t == Sim.Terrain.Dune, perTile, 0.012f, MapRelief.DuneV);
            if (water)
            {
                var flowing = relief.Ice ? null : DesertWater.Body(look);
                if (flowing != null) owned.Add(flowing);
                var mesh = Water(solid, map, perTile, flowing != null);
                if (mesh != null)
                {
                    var waterMat = flowing ?? new Material(art.Ground) { name = "River (runtime)" };
                    if (flowing == null) waterMat.SetColor("_BaseColor", relief.Ice ? Color.Lerp(look.Water, new Color(0.86f, 0.94f, 0.98f), 0.5f) : look.Water);
                    if (flowing == null) waterMat.SetFloat("_Smoothness", relief.Ice ? 0.6f : 0.85f);
                    if (relief.Ice)
                    {
                        var ice = MapRelief.IceTexture();
                        waterMat.SetTexture("_BaseMap", ice);
                        waterMat.SetTextureScale("_BaseMap", new Vector2(1f / 11f, 1f / 11f));
                        owned.Add(ice);
                    }
                    if (flowing == null) owned.Add(waterMat);
                    owned.Add(mesh);
                    built.Add(Object(parent, "River", mesh, waterMat, false));
                }
                // The fords: a pale gravel bed, so the crossing reads from afar: just under clear shallow water, or over the plain sheet on Low.
                if (ford) Patch(solid, map, t => t == Sim.Terrain.Ford, perTile, Lift + (flowing != null ? -0.01f : 0.014f), MapRelief.FordV);
            }

            if (planks.VertexCount > 0)
            {
                var mesh = planks.ToMesh("Terrain tints");
                owned.Add(mesh);
                built.Add(Object(parent, mesh.name, mesh, art.ModelMaterial, false));
            }
            if (solid.VertexCount > 0)
            {
                var tex = relief.Texture(look);
                var mat = new Material(art.Ground) { name = "Relief (runtime)" };
                mat.SetTexture("_BaseMap", tex);
                mat.SetColor("_BaseColor", Color.white);
                mat.SetFloat("_Smoothness", 0.06f);
                var mesh = solid.ToMesh("Mesas and ruins");
                owned.Add(tex); owned.Add(mat); owned.Add(mesh);
                built.Add(Object(parent, mesh.name, mesh, mat, !low));
                if (caps != solid && caps.VertexCount > 0)
                {
                    // Sand, worn rock, scrub and loose stones from world noise, the same country as the ground below.
                    var top = new Material(capShader) { name = "Mesa tops (runtime)" };
                    var wind = TerrainTuning.Current.Wind;
                    top.SetTexture("_BaseMap", tex);
                    top.SetTexture("_NoiseMap", DesertTextures.NoiseMap);
                    top.SetVector("_WindDir", new Vector4(wind.x, wind.z, 0, 0));
                    top.SetFloat("_MaskMode", 1f);
                    top.SetFloat("_HillWild", 0.72f);
                    look.Apply(top);
                    GroundMaterials.Dress(top, look);
                    var capMesh = caps.ToMesh("Mesa tops");
                    owned.Add(top); owned.Add(capMesh);
                    built.Add(Object(parent, capMesh.name, capMesh, top, !low));
                }
            }
        }

        // The water surface with a rounded bank (water, fords and the tiles under bridges), and into the solid mesh a
        // thin dark wet strip along the bank.
        static Mesh Water(ReliefMesh solid, MapDef map, int perTile, bool flowing)
        {
            var f = new ReliefField(map, t => t == Sim.Terrain.Water || t == Sim.Terrain.Ford || t == Sim.Terrain.Bridge, perTile, MapRelief.Margin).Soften();
            if (!f.Any) return null;
            // Flowing water reads its depth from uv.x: 0 at the bank, 1 out in the stream, and shallow over a ford.
            var fords = flowing ? new ReliefField(map, t => t == Sim.Terrain.Ford, perTile, MapRelief.Margin) : null;
            Vector2 Uv(Vector3 p)
            {
                if (!flowing) return new Vector2(p.x, p.z);
                float x = Mathf.Clamp(p.x, 0.5f, map.Width - 0.5f), z = Mathf.Clamp(p.z, 0.5f, map.Height - 0.5f);
                return new Vector2(Mathf.Clamp01(f.At(x, z) * 2f - 1f) * (1f - 0.72f * fords.At(x, z)), 0f);
            }
            var v = new List<Vector3>(); var n = new List<Vector3>(); var u = new List<Vector2>(); var tris = new List<int>();
            var bank = new Vector2(0.5f, MapRelief.BankV);
            f.March(0.5f, null, null,
                (p, count) =>
                {
                    int k = v.Count;
                    for (int i = 0; i < count; i++)
                    {
                        v.Add(new Vector3(p[i].x, WorldGround.Earth(p[i].x, p[i].z) + Lift, p[i].z));
                        n.Add(Vector3.up);
                        u.Add(Uv(p[i]));
                    }
                    // The cell's corners run anticlockwise seen from above; Unity wants them clockwise.
                    for (int i = 1; i + 1 < count; i++) { tris.Add(k); tris.Add(k + i + 1); tris.Add(k + i); }
                },
                (a, b) =>
                {
                    var na = f.Outward(a.x, a.z); var nb = f.Outward(b.x, b.z);
                    solid.Quad(Shore(a, na, -0.08f, Lift - 0.012f), Shore(b, nb, -0.08f, Lift - 0.012f),
                        Shore(b, nb, BankWidth(b), 0.014f), Shore(a, na, BankWidth(a), 0.014f), bank, bank, bank, bank, Vector3.up);
                });
            if (v.Count == 0) return null;
            var mesh = new Mesh { name = "River", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, u); mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static float BankWidth(Vector3 p) { return 0.13f + 0.14f * Noise.Value(p.x * 1.3f, p.z * 1.3f, 7141); }

        static Vector3 Shore(Vector3 p, Vector2 outward, float reach, float lift)
        {
            float x = p.x + outward.x * reach, z = p.z + outward.y * reach;
            return new Vector3(x, WorldGround.Earth(x, z) + lift, z);
        }

        // A flat patch with a rounded outline over the tiles of one kind, in one row of the relief texture.
        static void Patch(ReliefMesh solid, MapDef map, System.Func<Sim.Terrain, bool> isOn, int perTile, float lift, float row)
        {
            var f = new ReliefField(map, isOn, perTile, 1).Soften();
            f.March(0.5f, null, null,
                (p, count) =>
                {
                    for (int i = 0; i < count; i++) p[i].y = WorldGround.Earth(p[i].x, p[i].z) + lift;
                    for (int i = 1; i + 1 < count; i++)
                        solid.Tri(p[0], p[i], p[i + 1], PatchUV(p[0], row), PatchUV(p[i], row), PatchUV(p[i + 1], row), Vector3.up);
                }, null);
        }

        static Vector2 PatchUV(Vector3 p, float row) { return new Vector2(p.x * 0.37f + p.z * 0.11f, row); }

        // A wet boulder in some of a ford's tiles.
        static void FordStones(MeshKit kit, int x, int y, float h)
        {
            if (Noise.Hash(x, y, 7101) > 0.4f) return;
            float s = 0.14f + Noise.Hash(x, y, 7104) * 0.16f;
            kit.Blob(new Vector3(x + 0.2f + Noise.Hash(x, y, 7102) * 0.6f, h + Lift, y + 0.2f + Noise.Hash(x, y, 7103) * 0.6f),
                new Vector3(s, s * 0.6f, s * 0.8f), 7, 4, Swatch.RockDark, 0.25f, x * 31 + y);
        }

        // A bridge: planks laid across the way its lane runs, as long and wide as its tiles reach, a rail down each side.
        // One that carries no lane (a pier, a cross of walks) is planked tile by tile. The river runs on under it.
        static void Deck(MeshKit kit, MapDef map, Crossing c)
        {
            var mid = WorldSpace.TileCenter(c.Centre);
            float top = WorldGround.Earth(mid.x, mid.z) + Lift;
            if (c.Lane < 0)
            {
                foreach (int t in c.Tiles) kit.Block(new Vector3(t % map.Width + 0.5f, top, t / map.Width + 0.5f), new Vector3(1.02f, 0.12f, 1.02f), Swatch.TimberDark, Swatch.Plank);
                return;
            }
            var along = Vector3.forward;
            float best = float.MaxValue;
            var way = map.Lanes[c.Lane].Waypoints;
            for (int i = 0; i + 1 < way.Length; i++)
            {
                Vector3 a = WorldSpace.TileCenter(way[i]), ab = WorldSpace.TileCenter(way[i + 1]) - a;
                float off = (a + ab * Mathf.Clamp01(Vector3.Dot(mid - a, ab) / ab.sqrMagnitude) - mid).sqrMagnitude;
                if (off < best) { best = off; along = ab.normalized; }
            }
            var across = new Vector3(along.z, 0f, -along.x);
            float a0 = 0f, a1 = 0f, w0 = 0f, w1 = 0f;
            foreach (int t in c.Tiles)
            {
                var p = WorldSpace.TileCenter(new TilePos(t % map.Width, t / map.Width)) - mid;
                float u = Vector3.Dot(p, along), v = Vector3.Dot(p, across);
                a0 = Mathf.Min(a0, u); a1 = Mathf.Max(a1, u); w0 = Mathf.Min(w0, v); w1 = Mathf.Max(w1, v);
            }
            a0 -= 0.5f; a1 += 0.5f; w0 -= 0.5f; w1 += 0.5f;
            const float Plank = 0.42f;
            float half = (w1 - w0) * 0.5f;
            kit.Push(mid + across * ((w0 + w1) * 0.5f), Mathf.Atan2(along.x, along.z) * Mathf.Rad2Deg);
            int n = 0;
            for (float u = a0; u < a1; u += Plank, n++)
                kit.Block(new Vector3(0f, top, u + Plank * 0.5f), new Vector3(half * 2f + Noise.Hash(n, c.Lane, 7105) * 0.3f, 0.1f + n % 2 * 0.02f, Plank - 0.04f), Swatch.TimberDark, n % 3 == 0 ? Swatch.Timber : Swatch.Plank);
            for (int side = -1; side <= 1; side += 2)
            {
                kit.Beam(new Vector3(side * half, top + 0.6f, a0), new Vector3(side * half, top + 0.6f, a1), 0.1f, Swatch.TimberDark);
                for (float u = a0 + 0.1f; u < a1; u += 1.6f) kit.Beam(new Vector3(side * half, top, u), new Vector3(side * half, top + 0.68f, u), 0.13f, Swatch.Timber);
            }
            kit.Pop();
        }

        const float WallThick = 0.2f, WallTallest = 0.85f;

        static bool Ruin(MapDef map, int x, int y)
        {
            return x >= 0 && y >= 0 && x < map.Width && y < map.Height && map.At(x, y) == Sim.Terrain.Ruins;
        }

        // Whether a wall runs from this ruin tile into its eastern (or northern) neighbour: most do, some are gaps.
        static bool JoinsEast(MapDef map, int x, int y) { return Ruin(map, x, y) && Ruin(map, x + 1, y) && Noise.Hash(x, y, 7131) < 0.7f; }
        static bool JoinsNorth(MapDef map, int x, int y) { return Ruin(map, x, y) && Ruin(map, x, y + 1) && Noise.Hash(x, y, 7132) < 0.45f; }

        // One ruin tile's share of the walls: a broken post in its middle and an arm toward each ruin neighbour the
        // wall runs on into (the neighbour builds the other half, at its own height, so the top steps). A tile with no
        // such neighbour keeps a short stub of wall.
        static void RuinWalls(ReliefMesh solid, MapDef map, int x, int y, float h, bool low)
        {
            bool e = JoinsEast(map, x, y), w = JoinsEast(map, x - 1, y), n = JoinsNorth(map, x, y), s = JoinsNorth(map, x, y - 1);
            float cx = x + 0.5f, cz = y + 0.5f;
            float tall = 0.28f + Noise.Hash(x, y, 7133) * 0.45f;
            if (!(e || w || n || s))
            {
                // Alone: a stub along one axis, off-centre, and sometimes a return at its end.
                bool alongX = Noise.Hash(x, y, 7134) < 0.5f;
                float len = 0.55f + Noise.Hash(x, y, 7135) * 0.35f;
                Wall(solid, cx, cz, h, alongX, -len * 0.5f, len * 0.5f, tall, x + y, low);
                if (Noise.Hash(x, y, 7136) < 0.4f) Wall(solid, cx + (alongX ? len * 0.5f - WallThick * 0.5f : 0f), cz + (alongX ? 0f : len * 0.5f - WallThick * 0.5f), h, !alongX, 0f, 0.4f, tall * 0.7f, x - y, low);
                return;
            }
            if (e) Wall(solid, cx, cz, h, true, 0f, 0.5f, tall, x * 3 + y, low);
            if (w) Wall(solid, cx, cz, h, true, -0.5f, 0f, tall * (0.7f + Noise.Hash(x, y, 7137) * 0.3f), x * 5 + y, low);
            if (n) Wall(solid, cx, cz, h, false, 0f, 0.5f, tall * (0.75f + Noise.Hash(x, y, 7138) * 0.25f), x + y * 3, low);
            if (s) Wall(solid, cx, cz, h, false, -0.5f, 0f, tall * (0.65f + Noise.Hash(x, y, 7139) * 0.35f), x + y * 5, low);
            // The post where the arms meet stands a little proud.
            float post = Mathf.Min(WallTallest, tall + 0.1f);
            solid.Box(new Vector3(cx, h, cz), new Vector3(WallThick + 0.08f, post, WallThick + 0.08f),
                MapRelief.RuinV(0f), MapRelief.RuinV(post / WallTallest), MapRelief.RuinV(1f), x * 0.41f + y * 0.13f, 0.37f);
            if (!low && Noise.Hash(x, y, 7140) < 0.5f)
            {
                // Fallen stones beside it.
                float rx = cx + (Noise.Hash(x, y, 7142) - 0.5f) * 0.7f, rz = cz + (Noise.Hash(x, y, 7143) - 0.5f) * 0.7f;
                solid.Box(new Vector3(rx, h, rz), new Vector3(0.2f, 0.12f, 0.16f), MapRelief.RuinV(0.1f), MapRelief.RuinV(0.3f), MapRelief.RuinV(0.75f), rx, 0.37f);
            }
        }

        // A length of wall through (cx, cz) along x or z, from offset a to b, its top broken into two steps.
        static void Wall(ReliefMesh solid, float cx, float cz, float h, bool alongX, float a, float b, float tall, int seed, bool low)
        {
            int pieces = low ? 1 : 2;
            for (int i = 0; i < pieces; i++)
            {
                float p0 = Mathf.Lerp(a, b, (float)i / pieces), p1 = Mathf.Lerp(a, b, (float)(i + 1) / pieces);
                float t = Mathf.Min(WallTallest, tall * (i == 0 ? 1f : 0.55f + Noise.Hash(seed, i, 7144) * 0.5f));
                float mid = (p0 + p1) * 0.5f, len = p1 - p0;
                var at = alongX ? new Vector3(cx + mid, h, cz) : new Vector3(cx, h, cz + mid);
                var size = alongX ? new Vector3(len, t, WallThick) : new Vector3(WallThick, t, len);
                solid.Box(at, size, MapRelief.RuinV(0f), MapRelief.RuinV(t / WallTallest), MapRelief.RuinV(1f), (cx + cz) * 0.37f + i * 0.23f, 0.37f);
            }
        }

        static GameObject Object(Transform parent, string name, Mesh mesh, Material mat, bool shadows)
        {
            var go = new GameObject(name);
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
