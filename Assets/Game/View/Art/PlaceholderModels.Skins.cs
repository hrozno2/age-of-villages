using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AgeOfVillages.View
{
    // Buildings lane: faction skins and the live parts of buildings. A building is built once per (id, owner, skin):
    // the shared model, then the skin's dressing (the Saints' hull plates, lamps and scrap masts; the Kin's lodge
    // poles, hides and bright cloth; the Dominion's brass pipes, gauges and steam stacks), drawn on the skin's own
    // atlas material (SkinAtlas). Some kinds get their own shape per skin (a Kin house is a hide tent, a Saints house a
    // salvaged hull, a Dominion house a brick row house), and each faction's unique building has a placeholder look.
    public static partial class PlaceholderModels
    {
        sealed class LifeSpec
        {
            public readonly List<LivePart> Swings = new List<LivePart>();
            public readonly List<LivePart> Rockers = new List<LivePart>();
            public readonly List<LivePart> Heads = new List<LivePart>();
            public LivePart Turret;
            public bool HasTurret;
            public Vector3 Muzzle;
            public readonly List<Vector3> Forges = new List<Vector3>(), Sparks = new List<Vector3>(), Lamps = new List<Vector3>();
            public Mesh Frame, Boards, Rubble;
        }

        struct LivePart
        {
            public Mesh Mesh;
            public Vector3 Pivot;
        }

        // The live parts of the model being built now (reset by BuildBuilding), and of every built one by its key.
        static LifeSpec life = new LifeSpec();
        static readonly Dictionary<string, LifeSpec> lifeSpecs = new Dictionary<string, LifeSpec>();
        static readonly Dictionary<Vector3, Mesh> frameMeshes = new Dictionary<Vector3, Mesh>();
        static readonly Dictionary<Vector3, Mesh> rubbleMeshes = new Dictionary<Vector3, Mesh>(), boardMeshes = new Dictionary<Vector3, Mesh>();

        /// <summary>The four faction buildings (any skin may show them; each is drawn in its own faction's look).</summary>
        public static readonly string[] UniqueIds = { "courthouse", "reliquary", "waystation", "boilerhouse" };

        /// <summary>
        /// Building ids (any case, spaces, '_' or '-' ignored) that draw as a unique faction building, by the model
        /// they use. Configurable: the factions lane can add its own id strings here ("Boiler House" already matches).
        /// </summary>
        public static readonly Dictionary<string, string> UniqueAliases = new Dictionary<string, string>
        {
            { "courthouse", "courthouse" }, { "reliquary", "reliquary" }, { "waystation", "waystation" }, { "boilerhouse", "boilerhouse" },
        };

        /// <summary>The model id a building id draws as: a unique faction building's canonical id, else the id itself.</summary>
        public static string ModelId(string id)
        {
            if (string.IsNullOrEmpty(id)) return id;
            if (UniqueAliases.TryGetValue(id, out var c)) return c;
            var n = id.ToLowerInvariant().Replace(" ", "").Replace("_", "").Replace("-", "");
            return UniqueAliases.TryGetValue(n, out c) ? c : id;
        }

        /// <summary>The skin a faction's unique building is always drawn in, or null for any other id.</summary>
        public static string UniqueSkin(string id)
        {
            switch (ModelId(id))
            {
                case "courthouse": return FactionLook.Compact;
                case "reliquary": return FactionLook.Saints;
                case "waystation": return FactionLook.Kin;
                case "boilerhouse": case "boiler_house": case "boiler-house": return FactionLook.Dominion;
                default: return null;
            }
        }

        /// <summary>
        /// A finished building of this def id for this owner in a faction skin, with its live parts
        /// (<see cref="BuildingLife"/>), its root at the footprint centre on the ground.
        /// </summary>
        public static GameObject Building(string id, int owner, string skin) { return Building(id, owner, skin, 0); }

        /// <summary>The same in one of the building's looks (see <see cref="Looks"/>).</summary>
        public static GameObject Building(string id, int owner, string skin, int look)
        {
            string key = SkinnedKey(ref id, owner, ref skin, ref look);
            var spec = BuildingSpec(key, id, owner, Maker(key, id, owner, skin, look));
            var go = Assemble(spec, "Building " + id, owner, true);
            lifeSpecs.TryGetValue(CloseKey(key), out var ls);
            Dress(go, spec, ls, skin);
            return go;
        }

        static string SkinnedKey(ref string id, int owner, ref string skin, ref int look)
        {
            id = ModelId(id);
            skin = UniqueSkin(id) ?? (FactionLook.Known(skin) ? skin : FactionLook.Default);
            look = Looks(id) > 1 ? look % Looks(id) : 0;
            return "bs:" + id + ":" + owner + ":" + skin + RaceKey(owner) + BoardLookKey(owner, id) + (look > 0 ? ":" + look : "");
        }

        static System.Func<Spec> Maker(string key, string id, int owner, string skin, int look)
        {
            return () =>
            {
                variant = look;
                var sp = BuildBuilding(id, owner, skin);
                variant = 0;
                lifeSpecs[body.Fine ? CloseKey(key) : key] = life;
                return sp;
            };
        }

        /// <summary>Whether this building's model is made already, so that <see cref="Building(string,int,string,int)"/>
        /// only puts it together. The first of a kind takes many milliseconds.</summary>
        public static bool BuildingMade(string id, int owner, string skin, int look)
        {
            return Made(CloseKey(SkinnedKey(ref id, owner, ref skin, ref look)));
        }

        /// <summary>Makes one step of the model (the plain twin some peoples' roofs need, then the model itself), for a
        /// frame of its own. Returns whether it is done.</summary>
        public static bool MakeBuilding(string id, int owner, string skin, int look)
        {
            string key = SkinnedKey(ref id, owner, ref skin, ref look);
            if (Made(CloseKey(key))) return true;
            var make = Maker(key, id, owner, skin, look);
            if (DrawsCloseUp && NeedsTwin(id, owner) && !Made(key)) { SpecFor(key, make); return false; }
            BuildingSpec(key, id, owner, make);
            return true;
        }

        /// <summary>A section of a town wall in a faction skin (see <see cref="WallSection(bool,int,int,int,int)"/>).</summary>
        public static GameObject WallSection(bool gate, int owner, int links, int gateLinks, int level, string skin)
        {
            skin = FactionLook.Known(skin) ? skin : FactionLook.Default;
            var go = WallSection(gate, owner, links, gateLinks, level);
            var parts = go.GetComponent<ModelParts>();
            var bl = go.AddComponent<BuildingLife>();
            bl.Skin = skin;
            bl.Rubble = NewMeshObject("Rubble", go.transform, RubbleMesh(parts.Footprint), ViewArt.Require().ModelMaterial, true);
            ContactShadow(bl.Rubble.transform, parts.Footprint, NoDoor, ViewArt.Require().Soft, true);
            bl.Rubble.SetActive(false);
            ApplySkin(go, parts, skin);
            return go;
        }

        // The skin's material on the model, and its live parts as child objects.
        static void Dress(GameObject go, Spec spec, LifeSpec ls, string skin)
        {
            var art = ViewArt.Require();
            var parts = go.GetComponent<ModelParts>();
            var bl = go.AddComponent<BuildingLife>();
            bl.Skin = skin;
            var mat = SkinAtlas.For(skin);
            if (ls != null)
            {
                bl.Swings = LiveParts(ls.Swings, parts.Body, "Swing", mat);
                bl.Rockers = LiveParts(ls.Rockers, parts.Body, "Rocker", mat);
                bl.Heads = LiveParts(ls.Heads, parts.Body, "Head", mat);
                if (ls.HasTurret)
                {
                    var t = LiveParts(new List<LivePart> { ls.Turret }, parts.Body, "Turret", mat);
                    bl.Turret = t[0];
                    bl.Muzzle = ls.Muzzle;
                }
                bl.Forges = ls.Forges.ToArray();
                bl.Sparks = ls.Sparks.ToArray();
                bl.Lamps = ls.Lamps.ToArray();
                if (ls.Frame == null) ls.Frame = FrameMesh(spec.Footprint, spec.Height);
                if (ls.Boards == null) ls.Boards = BoardsMesh(spec.Footprint, spec.Height);
                bl.Frame = NewMeshObject("Frame", go.transform, ls.Frame, art.ModelMaterial, true);
                bl.Frame.SetActive(false);
                bl.Boards = NewMeshObject("Loose boards", parts.Body, ls.Boards, mat, true);
                bl.Boards.SetActive(false);
            }
            bl.Rubble = NewMeshObject("Rubble", go.transform, RubbleMesh(spec.Footprint), mat, true);
            ContactShadow(bl.Rubble.transform, spec.Footprint, NoDoor, ViewArt.Require().Soft, true);
            bl.Rubble.SetActive(false);
            ApplySkin(go, parts, skin);
        }

        static Transform[] LiveParts(List<LivePart> list, Transform parent, string name, Material mat)
        {
            var t = new Transform[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                var go = NewMeshObject(name, parent, list[i].Mesh, mat, true);
                go.transform.localPosition = list[i].Pivot;
                t[i] = go.transform;
            }
            return t;
        }

        // Every part drawn on the shared model material switches to the skin's (the scaffold and frame stay timber).
        static void ApplySkin(GameObject go, ModelParts parts, string skin)
        {
            var mat = SkinAtlas.For(skin);
            var plain = ViewArt.Require().ModelMaterial;
            if (mat == plain) return;
            var renderers = parts.Body.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
                if (renderers[i].sharedMaterial == plain) renderers[i].sharedMaterial = mat;
        }

        // ---------------------------------------------------------------- live part helpers (used while building)

        static void AddSwing(Vector3 pivot, string name) { life.Swings.Add(new LivePart { Mesh = part.ToMesh(name), Pivot = pivot }); }
        static void AddRocker(Vector3 pivot, string name) { life.Rockers.Add(new LivePart { Mesh = part.ToMesh(name), Pivot = pivot }); }
        static void AddHead(Vector3 pivot, string name) { life.Heads.Add(new LivePart { Mesh = part.ToMesh(name), Pivot = pivot }); }

        static void SetTurret(Vector3 pivot, Vector3 muzzle, string name)
        {
            life.Turret = new LivePart { Mesh = part.ToMesh(name), Pivot = pivot };
            life.HasTurret = true;
            life.Muzzle = muzzle;
        }

        /// <summary>A sign board hanging from a bracket at pivot (its top), facing -z, swinging about x.</summary>
        static void HangingSign(Vector3 pivot, float width, float height, Swatch board, Swatch emblem, float armOut = 0f)
        {
            if (armOut > 0f) body.Beam(pivot + new Vector3(0, 0, armOut), pivot + new Vector3(0, 0.02f, -0.02f), 0.035f, Swatch.TimberDark);
            var k = part.Clear();
            k.Beam(new Vector3(-width * 0.38f, 0f, 0f), new Vector3(-width * 0.38f, -0.1f, 0f), 0.012f, Swatch.Iron);
            k.Beam(new Vector3(width * 0.38f, 0f, 0f), new Vector3(width * 0.38f, -0.1f, 0f), 0.012f, Swatch.Iron);
            k.Block(new Vector3(0, -0.1f - height, 0f), new Vector3(width, height, 0.035f), board, board);
            k.Block(new Vector3(0, -0.1f - height * 0.78f, -0.02f), new Vector3(width * 0.7f, height * 0.56f, 0.012f), emblem, emblem);
            AddSwing(pivot, "Sign");
        }

        /// <summary>A lantern hanging from pivot; its flame is a lamp that lights at dusk.</summary>
        static void Lantern(Vector3 pivot, float scale = 1f)
        {
            var k = part.Clear();
            k.Beam(Vector3.zero, new Vector3(0, -0.08f * scale, 0), 0.01f, Swatch.Iron);
            k.Block(new Vector3(0, -0.2f * scale, 0), new Vector3(0.09f, 0.12f, 0.09f) * scale, Swatch.Brass, Swatch.Iron);
            k.Cylinder(new Vector3(0, -0.08f * scale, 0), 0.06f * scale, 0.01f, 0.05f * scale, 4, Swatch.Iron, Swatch.Iron, false, 45f);
            AddSwing(pivot, "Lantern");
            life.Lamps.Add(pivot + new Vector3(0, -0.14f * scale, 0));
        }

        // ---------------------------------------------------------------- skin dressing

        // Faction details added on top of a shared model, sized from its footprint and height.
        static void SkinDressing(Spec s, string id, string skin, Vector2 fp, float h, Swatch team)
        {
            if (skin == null || skin == FactionLook.Compact) return;
            switch (id)
            {
                case "farm": case "homestead": case "wall": case "gate": case "outertower": case "innertower":
                case "watchtower": case "gatlingtower": case "sharpshootertower": case "guardpost": case "outpost":
                case "picket": case MineSpentId: case LumberSpentId: case FieldId:
                    return;
            }
            float hx = fp.x * 0.5f - 0.18f, hz = fp.y * 0.5f - 0.18f;
            float wall = Mathf.Min(h * 0.55f, 1.4f);
            switch (skin)
            {
                case FactionLook.Saints:
                    // Old hull plates leaned and welded against the sides.
                    for (int side = -1; side <= 1; side += 2)
                    {
                        body.Push(Matrix4x4.TRS(new Vector3(side * (hx + 0.02f), 0.05f, hz * 0.25f), Quaternion.Euler(0f, 0f, side * -9f), Vector3.one));
                        body.Block(Vector3.zero, new Vector3(0.06f, wall * 0.8f, hz * 0.9f), Swatch.Weathered, Swatch.Iron);
                        body.Pop();
                    }
                    body.Push(Matrix4x4.TRS(new Vector3(-hx * 0.45f, 0.03f, -hz - 0.05f), Quaternion.Euler(-8f, 12f, 4f), Vector3.one));
                    body.Block(Vector3.zero, new Vector3(0.42f, 0.34f, 0.05f), Swatch.Paint, Swatch.Iron);
                    body.Pop();
                    // A scrap mast at the back with a signal lamp, and a ring of an old machine half in the ground.
                    var mast = new Vector3(hx * 0.75f, 0f, hz * 0.7f);
                    body.Beam(mast, mast + Vector3.up * (h * 0.8f + 0.2f), 0.05f, Swatch.Timber);
                    body.Beam(mast + new Vector3(-0.15f, h * 0.8f, 0), mast + new Vector3(0.15f, h * 0.8f, 0), 0.03f, Swatch.Iron);
                    body.Block(mast + Vector3.up * (h * 0.8f + 0.2f), new Vector3(0.12f, 0.1f, 0.12f), Swatch.Brass, Swatch.Iron);
                    life.Lamps.Add(mast + Vector3.up * (h * 0.8f + 0.25f));
                    body.Push(Matrix4x4.TRS(new Vector3(-hx - 0.1f, 0.18f, hz * 0.55f), Quaternion.Euler(0f, 0f, 90f), Vector3.one));
                    body.Ring(Vector3.zero, 0.16f, 0.3f, 10, Swatch.Iron);
                    body.Pop();
                    // Lamps hung at the front corners.
                    Lantern(new Vector3(-hx + 0.05f, wall * 0.9f, -hz - 0.12f));
                    Lantern(new Vector3(hx - 0.05f, wall * 0.9f, -hz - 0.12f));
                    body.Beam(new Vector3(-hx + 0.05f, wall * 0.9f, -hz + 0.05f), new Vector3(-hx + 0.05f, wall * 0.9f, -hz - 0.14f), 0.025f, Swatch.Iron);
                    body.Beam(new Vector3(hx - 0.05f, wall * 0.9f, -hz + 0.05f), new Vector3(hx - 0.05f, wall * 0.9f, -hz - 0.14f), 0.025f, Swatch.Iron);
                    break;
                case FactionLook.Kin:
                    // Lodge poles lashed together and poking above the roof, streamers of bright cloth on two of them.
                    var top = new Vector3(0f, h + 0.5f, hz * 0.15f);
                    for (int i = 0; i < 4; i++)
                    {
                        float a = Mathf.PI * 0.25f + i * Mathf.PI * 0.5f;
                        var foot = new Vector3(Mathf.Cos(a) * hx * 0.55f, h * 0.55f, hz * 0.15f + Mathf.Sin(a) * hz * 0.55f);
                        body.Beam(foot, top + (top - foot) * 0.12f, 0.045f, Swatch.Timber);
                    }
                    body.Cylinder(top + Vector3.down * 0.08f, 0.07f, 0.07f, 0.08f, 6, Swatch.Leather, Swatch.Leather);
                    FlagPole(s, new Vector3(-hx, 0f, -hz + 0.1f), h * 0.5f + 0.5f);
                    // A bright cloth swag across the front and a hide flap over the door.
                    for (int i = 0; i < 4; i++)
                    {
                        float x0 = -hx + i * hx * 0.5f, x1 = x0 + hx * 0.5f;
                        body.Beam(new Vector3(x0, wall, -hz - 0.1f), new Vector3((x0 + x1) * 0.5f, wall - 0.16f, -hz - 0.12f), 0.05f, Swatch.Paint);
                        body.Beam(new Vector3((x0 + x1) * 0.5f, wall - 0.16f, -hz - 0.12f), new Vector3(x1, wall, -hz - 0.1f), 0.05f, Swatch.Paint);
                    }
                    if (fp.x >= 3f) body.Block(new Vector3(-hx * 0.6f, 0.02f, -hz - 0.2f), new Vector3(0.36f, 0.015f, 0.26f), Swatch.Brick);
                    Barrel(new Vector3(hx * 0.8f, 0.02f, -hz - 0.22f), 0.7f);
                    break;
                case FactionLook.Dominion:
                    // Brass pipes up the side into the wall, a pressure gauge, and a steam stack on the roof.
                    for (int i = 0; i < 2; i++)
                    {
                        float z = -hz * 0.3f + i * 0.16f;
                        var p0 = new Vector3(hx + 0.07f, 0f, z);
                        var p1 = new Vector3(hx + 0.07f, wall * (0.8f + i * 0.15f), z);
                        body.Cylinder(p0, 0.04f, 0.04f, p1.y, 6, Swatch.Brass, Swatch.Brass);
                        body.Beam(p1, p1 + new Vector3(-0.12f, 0f, 0f), 0.07f, Swatch.Brass);
                        body.Cylinder(p0 + Vector3.up * (p1.y * 0.5f), 0.06f, 0.06f, 0.04f, 6, Swatch.Iron, Swatch.Iron);
                    }
                    body.Push(Matrix4x4.TRS(new Vector3(hx + 0.12f, wall * 0.5f, -hz * 0.3f + 0.08f), Quaternion.Euler(0f, 0f, -90f), Vector3.one));
                    body.Cylinder(Vector3.zero, 0.09f, 0.09f, 0.04f, 10, Swatch.Brass, Swatch.Canvas);
                    body.Pop();
                    var stack = new Vector3(-hx * 0.55f, h * 0.5f, hz * 0.55f);
                    float sh = h * 0.3f + 0.35f;
                    body.Cylinder(stack, 0.08f, 0.07f, sh, 8, Swatch.TimberDark, Swatch.Iron);
                    body.Cylinder(stack + Vector3.up * (sh * 0.6f), 0.09f, 0.09f, 0.04f, 8, Swatch.Brass, Swatch.Brass, false);
                    body.Cylinder(stack + Vector3.up * sh, 0.1f, 0.08f, 0.06f, 8, Swatch.Brass, Swatch.Iron);
                    s.Smoke.Add(stack + Vector3.up * (sh + 0.12f));
                    // A brick plinth line and a brass lamp post at the front corner.
                    body.Block(new Vector3(0f, 0f, -hz - 0.02f), new Vector3(hx * 2f + 0.1f, 0.13f, 0.06f), Swatch.Brick, Swatch.Stone);
                    var post = new Vector3(-hx - 0.12f, 0f, -hz - 0.25f);
                    body.Cylinder(post, 0.035f, 0.03f, 1.0f, 6, Swatch.TimberDark, Swatch.Brass);
                    body.Blob(post + Vector3.up * 1.04f, new Vector3(0.07f, 0.09f, 0.07f), 6, 3, Swatch.Brass);
                    life.Lamps.Add(post + Vector3.up * 1.04f);
                    break;
            }
        }

        // ---------------------------------------------------------------- whole-shape skin variants

        /// <summary>True when this skin draws its own shape for this building (replacing the shared model).</summary>
        static bool SkinShape(Spec s, string id, string skin, Swatch team, ref Vector2 fp, ref float h)
        {
            if (skin == null) return false;
            if (id == "house")
            {
                if (skin == FactionLook.Kin) { KinTent(s, team); fp = new Vector2(2, 2); h = 2.3f; return true; }
                if (skin == FactionLook.Saints) { SaintsHull(s, team); fp = new Vector2(2, 2); h = 1.7f; return true; }
                if (skin == FactionLook.Dominion) { DominionRow(s, team); fp = new Vector2(2, 2); h = 2.6f; return true; }
            }
            int tier = HallTierOf(id);
            if (tier > 0 && skin == FactionLook.Kin) { KinLodge(s, team); if (tier > 1) LodgeGrowth(s, team, tier); fp = new Vector2(3, 3); h = 3.6f; return true; }
            switch (id)
            {
                case "courthouse": Courthouse(s, team); fp = new Vector2(3, 3); h = 4.2f; return true;
                case "reliquary": Reliquary(s, team); fp = new Vector2(2, 2); h = 2.8f; return true;
                case "waystation": Waystation(s, team); Reshape(s, v => v * 0.67f); fp = new Vector2(2, 2); h = 1.8f; return true;
                case "boilerhouse": case "boiler_house": case "boiler-house": BoilerHouse(s, team); Reshape(s, v => v * 1.4f); fp = new Vector2(3, 3); h = 4.3f; return true;
            }
            return false;
        }

        // A Kin family tent: a cone of sewn hides on poles, a bright band round it, the door flap tied back.
        static void KinTent(Spec s, Swatch team)
        {
            body.Block(Vector3.zero, new Vector3(1.75f, 0.03f, 1.75f), Swatch.Stone, Swatch.Stone);
            const float r = 0.82f, hh = 1.75f;
            body.Cylinder(new Vector3(0, 0.03f, 0.05f), r, 0.12f, hh, 9, Swatch.Weathered, Swatch.Weathered, false, 10f);
            body.Cylinder(new Vector3(0, 0.45f, 0.05f), r * 0.81f, r * 0.74f, 0.16f, 9, Swatch.Paint, Swatch.Paint, false, 10f);
            body.Cylinder(new Vector3(0, 1.05f, 0.05f), r * 0.56f, r * 0.48f, 0.14f, 9, team, team, false, 10f);
            for (int i = 0; i < 7; i++)
            {
                float a = i * Mathf.PI * 2f / 7f + 0.3f;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                body.Beam(new Vector3(0, 0.03f, 0.05f) + d * (r * 0.92f), new Vector3(0, hh + 0.55f, 0.05f) - d * 0.12f, 0.035f, Swatch.Timber);
            }
            // The door: a dark opening with its flap folded back.
            body.Push(Matrix4x4.TRS(new Vector3(0, 0.03f, -0.62f), Quaternion.Euler(-24f, 0f, 0f), Vector3.one));
            body.Block(Vector3.zero, new Vector3(0.36f, 0.6f, 0.04f), Swatch.Window, Swatch.Window);
            body.Pop();
            body.Push(Matrix4x4.TRS(new Vector3(0.28f, 0.03f, -0.66f), Quaternion.Euler(-24f, -30f, 0f), Vector3.one));
            body.Block(Vector3.zero, new Vector3(0.22f, 0.62f, 0.03f), Swatch.Shingle, Swatch.Shingle);
            body.Pop();
            // Smoke hole at the top, a drying rack, and a woven rug by the door.
            s.Smoke.Add(new Vector3(0, hh + 0.15f, 0.05f));
            body.Beam(new Vector3(-0.85f, 0f, 0.55f), new Vector3(-0.85f, 0.7f, 0.55f), 0.035f, Swatch.Timber);
            body.Beam(new Vector3(-0.85f, 0f, -0.15f), new Vector3(-0.85f, 0.7f, -0.15f), 0.035f, Swatch.Timber);
            body.Beam(new Vector3(-0.85f, 0.66f, 0.6f), new Vector3(-0.85f, 0.66f, -0.2f), 0.03f, Swatch.Timber);
            body.Block(new Vector3(-0.86f, 0.3f, 0.2f), new Vector3(0.02f, 0.36f, 0.5f), Swatch.Shingle, Swatch.Shingle);
            body.Block(new Vector3(0.1f, 0.03f, -0.88f), new Vector3(0.6f, 0.015f, 0.3f), Swatch.Brick, Swatch.Brick);
            FlagPole(s, new Vector3(0, hh + 0.1f, 0.05f), 0.6f);
        }

        // A Saints house: a salvaged hull section lying on its side, plated ends, round ports, a stovepipe.
        static void SaintsHull(Spec s, Swatch team)
        {
            Foundation(1.7f, 1.6f, 0.08f);
            const float r = 0.68f, len = 1.45f;
            body.Push(Matrix4x4.TRS(new Vector3(-len * 0.5f, 0.32f, 0.08f), Quaternion.Euler(0f, 0f, -90f), Vector3.one));
            body.Cylinder(Vector3.zero, r, r, len, 10, Swatch.Weathered, Swatch.Paint, true, 18f);
            body.Pop();
            // Ribs round the hull and the front bulkhead with a door and two round ports.
            for (int i = 0; i < 3; i++)
            {
                body.Push(Matrix4x4.TRS(new Vector3(-len * 0.5f + 0.2f + i * 0.52f, 0.32f, 0.08f), Quaternion.Euler(0f, 0f, -90f), Vector3.one));
                body.Cylinder(Vector3.zero, r + 0.03f, r + 0.03f, 0.06f, 10, Swatch.Iron, Swatch.Iron, false, 18f);
                body.Pop();
            }
            body.Block(new Vector3(0, 0.08f, -0.62f), new Vector3(1.3f, 0.12f, 0.2f), Swatch.Plank, Swatch.Plank);
            body.Block(new Vector3(0.62f, 0.08f, -0.3f), new Vector3(0.28f, 0.9f, 0.6f), Swatch.Plank, Swatch.Iron);
            Opening(0.62f, 0.12f, -0.61f, 0.22f, 0.5f, Swatch.TimberDark, Swatch.Iron);
            for (int i = 0; i < 2; i++)
            {
                var c = new Vector3(-0.45f + i * 0.45f, 0.55f, -0.62f);
                body.Push(Matrix4x4.TRS(c, Quaternion.Euler(-90f, 0f, 0f), Vector3.one));
                body.Cylinder(Vector3.zero, 0.12f, 0.12f, 0.05f, 8, Swatch.Brass, Swatch.Brass);
                body.Pop();
                lit.Push(Matrix4x4.TRS(c + new Vector3(0, 0, -0.055f), Quaternion.Euler(-90f, 0f, 0f), Vector3.one));
                lit.Cylinder(Vector3.zero, 0.085f, 0.085f, 0.01f, 8, Swatch.Hay, Swatch.Hay);
                lit.Pop();
            }
            body.Block(new Vector3(0, 0.9f, -0.62f), new Vector3(0.5f, 0.14f, 0.03f), team, team);
            body.Cylinder(new Vector3(-0.35f, 0.9f, 0.3f), 0.06f, 0.06f, 0.75f, 6, Swatch.Iron, Swatch.Iron);
            body.Cylinder(new Vector3(-0.35f, 1.62f, 0.3f), 0.1f, 0.0f, 0.1f, 6, Swatch.Iron, Swatch.Iron);
            s.Smoke.Add(new Vector3(-0.35f, 1.7f, 0.3f));
            Lantern(new Vector3(0.62f, 0.98f, -0.72f));
            body.Beam(new Vector3(0.62f, 0.98f, -0.58f), new Vector3(0.62f, 0.98f, -0.74f), 0.02f, Swatch.Iron);
            Barrel(new Vector3(-0.72f, 0.08f, -0.7f), 0.8f);
        }

        // A Dominion row house: two storeys of brick under a slate roof, chimney stacks at both gables, sash windows,
        // a stone stoop and a brass knocker plate in the team colour.
        static void DominionRow(Spec s, Swatch team)
        {
            Foundation(1.75f, 1.6f, 0.14f);
            const float b = 0.14f, wh = 1.45f;
            body.Block(new Vector3(0, b, 0.1f), new Vector3(1.5f, wh, 1.2f), Swatch.Weathered, Swatch.Shingle);
            body.Gable(new Vector3(0, b + wh, 0.1f), 1.5f, 1.2f, 0.5f, 0.06f, Swatch.Shingle, Swatch.Weathered, true);
            body.Block(new Vector3(0, b + 0.72f, -0.52f), new Vector3(1.54f, 0.06f, 0.04f), Swatch.Plank, Swatch.Plank);
            body.Block(new Vector3(0, b + wh - 0.06f, -0.52f), new Vector3(1.56f, 0.08f, 0.05f), team, team);
            for (int side = -1; side <= 1; side += 2)
            {
                body.Block(new Vector3(side * 0.62f, b + wh, 0.1f), new Vector3(0.26f, 0.9f, 0.34f), Swatch.Weathered, Swatch.Stone);
                for (int k = 0; k < 2; k++)
                    body.Cylinder(new Vector3(side * 0.62f + (k - 0.5f) * 0.1f, b + wh + 0.9f, 0.1f), 0.04f, 0.035f, 0.14f, 6, Swatch.Brick, Swatch.Iron);
                s.Smoke.Add(new Vector3(side * 0.62f, b + wh + 1.1f, 0.1f));
            }
            Opening(-0.4f, b, -0.51f, 0.3f, 0.6f, team, Swatch.Plank);
            Opening(0.35f, b + 0.22f, -0.51f, 0.3f, 0.4f, Swatch.Window, Swatch.Plank);
            Opening(-0.4f, b + 0.88f, -0.51f, 0.26f, 0.4f, Swatch.Window, Swatch.Plank);
            Opening(0.35f, b + 0.88f, -0.51f, 0.26f, 0.4f, Swatch.Window, Swatch.Plank);
            for (int i = 0; i < 3; i++) body.Block(new Vector3(-0.4f, b - 0.14f + i * 0.05f, -0.62f - (2 - i) * 0.07f), new Vector3(0.5f, 0.05f, 0.14f), Swatch.Plank, Swatch.Plank);
            var post = new Vector3(0.75f, 0f, -0.78f);
            body.Cylinder(post, 0.03f, 0.025f, 1.0f, 6, Swatch.TimberDark, Swatch.Brass);
            body.Blob(post + Vector3.up * 1.04f, new Vector3(0.07f, 0.09f, 0.07f), 6, 3, Swatch.Brass);
            life.Lamps.Add(post + Vector3.up * 1.04f);
        }

        // The Kin's hall: a great round lodge of hides on a drum wall, a ring of poles, a totem in the team colour,
        // banners of bright cloth and a fire pit at the door.
        static void KinLodge(Spec s, Swatch team)
        {
            body.Block(Vector3.zero, new Vector3(2.8f, 0.04f, 2.8f), Swatch.Stone, Swatch.Stone);
            const float r = 1.2f;
            body.Cylinder(new Vector3(0, 0.04f, 0.15f), r, r * 0.97f, 0.9f, 12, Swatch.Weathered, Swatch.Weathered, false);
            body.Cylinder(new Vector3(0, 0.62f, 0.15f), r * 0.985f, r * 0.98f, 0.18f, 12, Swatch.Paint, Swatch.Paint, false);
            body.Cylinder(new Vector3(0, 0.94f, 0.15f), r + 0.12f, 0.25f, 1.4f, 12, Swatch.Shingle, Swatch.Shingle, false);
            body.Cylinder(new Vector3(0, 1.5f, 0.15f), r * 0.72f, r * 0.66f, 0.12f, 12, team, team, false);
            for (int i = 0; i < 10; i++)
            {
                float a = i * Mathf.PI * 2f / 10f;
                var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                body.Beam(new Vector3(0, 0.9f, 0.15f) + d * (r + 0.05f), new Vector3(0, 2.75f, 0.15f) - d * 0.12f, 0.05f, Swatch.Timber);
            }
            s.Smoke.Add(new Vector3(0, 2.5f, 0.15f));
            // Door porch of poles with a hide awning.
            body.Block(new Vector3(0, 0.04f, -1.06f), new Vector3(0.6f, 0.78f, 0.06f), Swatch.Window, Swatch.Window);
            body.Beam(new Vector3(-0.42f, 0.04f, -1.3f), new Vector3(-0.38f, 1.05f, -1.1f), 0.05f, Swatch.Timber);
            body.Beam(new Vector3(0.42f, 0.04f, -1.3f), new Vector3(0.38f, 1.05f, -1.1f), 0.05f, Swatch.Timber);
            body.Taper(new Vector3(0, 0.98f, -1.2f), new Vector2(1.0f, 0.5f), new Vector2(1.0f, 0.3f), 0.06f, Swatch.Shingle, Swatch.Shingle, new Vector2(0f, 0.1f));
            // The totem: stacked carved blocks, a team band, outspread arms.
            var t = new Vector3(-1.05f, 0f, -0.95f);
            body.Cylinder(t, 0.15f, 0.13f, 2.6f, 6, Swatch.Timber, Swatch.Timber);
            body.Block(t + Vector3.up * 0.7f, new Vector3(0.34f, 0.3f, 0.3f), Swatch.Paint, Swatch.Paint);
            body.Block(t + Vector3.up * 1.4f, new Vector3(0.32f, 0.26f, 0.3f), team, team);
            body.Block(t + Vector3.up * 2.05f, new Vector3(0.9f, 0.12f, 0.16f), Swatch.Timber, Swatch.Timber);
            body.Block(t + Vector3.up * 2.2f, new Vector3(0.36f, 0.3f, 0.32f), Swatch.Brick, Swatch.Brick);
            FlagPole(s, t + Vector3.up * 2.6f, 0.8f);
            FlagPole(s, new Vector3(1.15f, 0f, -0.95f), 2.0f);
            FlagPole(s, new Vector3(1.2f, 0f, 1.1f), 1.6f);
            // Fire pit with a glow, a hide rack and rugs.
            body.Ring(new Vector3(0.7f, 0.03f, -1.15f), 0.1f, 0.22f, 8, Swatch.Rock);
            body.Blob(new Vector3(0.7f, 0.03f, -1.15f), new Vector3(0.1f, 0.05f, 0.1f), 6, 3, Swatch.FeltBlack);
            life.Forges.Add(new Vector3(0.7f, 0.15f, -1.15f));
            body.Block(new Vector3(-0.3f, 0.04f, -1.32f), new Vector3(0.5f, 0.015f, 0.32f), Swatch.Brick, Swatch.Brick);
        }

        // The Compact's courthouse: two storeys of whitewash behind a columned portico with a pediment, a clock tower
        // with a bell and the team flag, wide steps and a pair of lamp posts.
        static void Courthouse(Spec s, Swatch team)
        {
            Foundation(2.85f, 2.85f, 0.22f);
            const float b = 0.22f, wh = 1.9f;
            body.Block(new Vector3(0, b, 0.25f), new Vector3(2.3f, wh, 1.9f), Swatch.Paint, Swatch.Shingle);
            body.Block(new Vector3(0, b + 0.95f, -0.71f), new Vector3(2.34f, 0.07f, 0.04f), Swatch.TimberDark, Swatch.TimberDark);
            Roof(new Vector3(0, b + wh, 0.25f), 2.3f, 1.9f, 0.6f, 0.12f, Swatch.Shingle, Swatch.Paint, true, Swatch.TimberDark, 37);
            // The portico: four columns, an entablature, and a pediment with the team in its tympanum.
            const float pz = -1.12f;
            for (int i = 0; i < 4; i++)
            {
                float x = -0.75f + i * 0.5f;
                body.Cylinder(new Vector3(x, b, pz), 0.09f, 0.08f, 1.62f, 8, Swatch.Paint, Swatch.Paint);
                body.Block(new Vector3(x, b, pz), new Vector3(0.22f, 0.08f, 0.22f), Swatch.Stone, Swatch.Stone);
            }
            body.Block(new Vector3(0, b + 1.62f, pz + 0.2f), new Vector3(1.85f, 0.18f, 0.62f), Swatch.Paint, Swatch.Paint);
            body.Gable(new Vector3(0, b + 1.8f, pz + 0.2f), 1.85f, 0.62f, 0.42f, 0.06f, Swatch.Shingle, Swatch.Paint, false);
            body.Push(Matrix4x4.TRS(new Vector3(0, b + 1.86f, pz - 0.13f), Quaternion.identity, Vector3.one));
            body.Tri(new Vector3(-0.6f, 0, 0), new Vector3(0, 0.3f, 0), new Vector3(0.6f, 0, 0), team);
            body.Pop();
            for (int i = 0; i < 3; i++) body.Block(new Vector3(0, i * 0.075f, pz - 0.3f + i * 0.1f), new Vector3(1.9f, 0.075f, 0.3f), Swatch.Stone, Swatch.Stone);
            Opening(0f, b, -0.7f, 0.5f, 0.9f, Swatch.TimberDark, Swatch.TimberDark);
            for (int i = -1; i <= 1; i += 2)
            {
                Opening(i * 0.8f, b + 0.25f, -0.71f, 0.3f, 0.55f);
                Opening(i * 0.8f, b + 1.15f, -0.71f, 0.3f, 0.5f);
                Opening(i * 0.3f, b + 1.15f, -0.71f, 0.26f, 0.42f);
            }
            // The clock tower on the ridge: a square shaft, a clock face each way, an open belfry, a spire.
            const float tz = 0.45f, tb = b + wh + 0.35f;
            body.Block(new Vector3(0, tb - 0.4f, tz), new Vector3(0.6f, 1.0f, 0.6f), Swatch.Paint, Swatch.Plank);
            body.Push(Matrix4x4.TRS(new Vector3(0, tb + 0.25f, tz - 0.31f), Quaternion.Euler(-90f, 0f, 0f), Vector3.one));
            body.Cylinder(Vector3.zero, 0.22f, 0.22f, 0.03f, 12, Swatch.Brass, Swatch.Canvas);
            body.Pop();
            body.Beam(new Vector3(0, tb + 0.25f, tz - 0.35f), new Vector3(0, tb + 0.41f, tz - 0.35f), 0.025f, Swatch.FeltBlack);
            body.Beam(new Vector3(0, tb + 0.25f, tz - 0.35f), new Vector3(0.11f, tb + 0.22f, tz - 0.35f), 0.025f, Swatch.FeltBlack);
            for (int i = 0; i < 4; i++)
            {
                float x = (i % 2 == 0 ? -1 : 1) * 0.25f, z = tz + (i < 2 ? -1 : 1) * 0.25f;
                body.Beam(new Vector3(x, tb + 0.6f, z), new Vector3(x, tb + 1.05f, z), 0.06f, Swatch.Paint);
            }
            body.Cylinder(new Vector3(0, tb + 0.68f, tz), 0.14f, 0.07f, 0.26f, 8, Swatch.Brass, Swatch.Brass);
            body.Block(new Vector3(0, tb + 1.05f, tz), new Vector3(0.7f, 0.08f, 0.7f), Swatch.Paint, Swatch.Paint);
            body.Cylinder(new Vector3(0, tb + 1.13f, tz), 0.42f, 0f, 0.62f, 4, Swatch.Shingle, Swatch.Shingle, false, 45f);
            FlagPole(s, new Vector3(0, tb + 1.72f, tz), 0.7f);
            for (int i = -1; i <= 1; i += 2)
            {
                var post = new Vector3(i * 1.15f, 0f, -1.32f);
                body.Cylinder(post, 0.035f, 0.03f, 1.05f, 6, Swatch.FeltBlack, Swatch.Brass);
                body.Blob(post + Vector3.up * 1.09f, new Vector3(0.07f, 0.09f, 0.07f), 6, 3, Swatch.Brass);
                life.Lamps.Add(post + Vector3.up * 1.09f);
            }
            Banner(new Vector3(-1.0f, b + 1.7f, -0.76f), 0.28f, 0.8f, team);
            Banner(new Vector3(1.0f, b + 1.7f, -0.76f), 0.28f, 0.8f, team);
            HangingSign(new Vector3(0.72f, b + 1.5f, pz - 0.15f), 0.42f, 0.22f, Swatch.TimberDark, team);
        }

        // The Saints' reliquary: a great ring from a First Landing machine stood upright and half buried, braced in
        // scaffold, an altar of plates before it with candles, lamps hung on chains and a glow in the ring's heart.
        static void Reliquary(Spec s, Swatch team)
        {
            body.Block(Vector3.zero, new Vector3(1.85f, 0.06f, 1.85f), Swatch.Stone, Swatch.Stone);
            const float r = 0.85f;
            var c = new Vector3(0, 0.95f, 0.25f);
            body.Push(Matrix4x4.TRS(c, Quaternion.Euler(-90f, 0f, 0f), Vector3.one));
            body.Ring(new Vector3(0, -0.12f, 0), r - 0.2f, r, 14, Swatch.Weathered);
            body.Ring(new Vector3(0, 0.12f, 0), r, r - 0.2f, 14, Swatch.Weathered);
            body.Cylinder(new Vector3(0, -0.12f, 0), r, r, 0.24f, 14, Swatch.Iron, Swatch.Iron, false);
            body.Cylinder(new Vector3(0, 0.12f, 0), r - 0.2f, r - 0.2f, -0.24f, 14, Swatch.Iron, Swatch.Iron, false);
            body.Pop();
            glow.Blob(c, new Vector3(0.2f, 0.2f, 0.06f), 8, 4, Swatch.Electric);
            life.Sparks.Add(c);
            // Braces and the altar.
            body.Beam(new Vector3(-0.9f, 0.06f, -0.1f), c + new Vector3(-0.6f, 0.3f, 0f), 0.06f, Swatch.Timber);
            body.Beam(new Vector3(0.9f, 0.06f, -0.1f), c + new Vector3(0.6f, 0.3f, 0f), 0.06f, Swatch.Timber);
            body.Block(new Vector3(0, 0.06f, -0.45f), new Vector3(0.8f, 0.42f, 0.36f), Swatch.Paint, Swatch.Iron);
            body.Block(new Vector3(0, 0.3f, -0.64f), new Vector3(0.5f, 0.12f, 0.02f), team, team);
            for (int i = 0; i < 4; i++)
            {
                var at = new Vector3(-0.3f + i * 0.2f, 0.48f, -0.45f);
                body.Cylinder(at, 0.025f, 0.025f, 0.08f + (i % 2) * 0.04f, 5, Swatch.Canvas, Swatch.Hay);
                life.Lamps.Add(at + Vector3.up * (0.12f + (i % 2) * 0.04f));
            }
            // Gantry over the ring with two hanging lamps, banners on poles.
            body.Beam(new Vector3(-0.85f, 0.06f, 0.6f), new Vector3(-0.85f, 2.1f, 0.25f), 0.06f, Swatch.TimberDark);
            body.Beam(new Vector3(0.85f, 0.06f, 0.6f), new Vector3(0.85f, 2.1f, 0.25f), 0.06f, Swatch.TimberDark);
            body.Beam(new Vector3(-0.9f, 2.08f, 0.25f), new Vector3(0.9f, 2.08f, 0.25f), 0.07f, Swatch.TimberDark);
            Lantern(new Vector3(-0.5f, 2.04f, 0.22f), 1.2f);
            Lantern(new Vector3(0.5f, 2.04f, 0.22f), 1.2f);
            FlagPole(s, new Vector3(-0.85f, 2.1f, 0.25f), 0.55f);
            FlagPole(s, new Vector3(0.85f, 2.1f, 0.25f), 0.55f);
            body.Blob(new Vector3(0.7f, 0.0f, -0.7f), new Vector3(0.22f, 0.12f, 0.18f), 6, 3, Swatch.Iron, 0.2f, 4);
            body.Blob(new Vector3(-0.7f, 0.0f, -0.65f), new Vector3(0.16f, 0.1f, 0.2f), 6, 3, Swatch.Copper, 0.2f, 8);
        }

        // The Kin's waystation: a stone well with a hoist and bucket, two small tents, a tall pole of streamers, a trough
        // and a horse at the rail.
        static void Waystation(Spec s, Swatch team)
        {
            body.Block(Vector3.zero, new Vector3(2.8f, 0.03f, 2.8f), Swatch.Stone, Swatch.Stone);
            var w = new Vector3(0, 0.03f, -0.1f);
            body.Cylinder(w, 0.5f, 0.48f, 0.45f, 10, Swatch.Stone, Swatch.Stone, false);
            body.Cylinder(w + Vector3.up * 0.44f, 0.42f, 0.42f, -0.4f, 10, Swatch.Rock, Swatch.Rock, false);
            body.Ring(w + Vector3.up * 0.45f, 0.4f, 0.52f, 10, Swatch.Rock);
            body.Cylinder(w + Vector3.up * 0.05f, 0.4f, 0.4f, 0.05f, 10, Swatch.Window, Swatch.Denim);
            body.Beam(w + new Vector3(-0.55f, 0f, 0f), w + new Vector3(0f, 1.45f, 0f), 0.06f, Swatch.Timber);
            body.Beam(w + new Vector3(0.55f, 0f, 0f), w + new Vector3(0f, 1.45f, 0f), 0.06f, Swatch.Timber);
            var k = part.Clear();
            k.Beam(Vector3.zero, new Vector3(0, -0.6f, 0), 0.012f, Swatch.Leather);
            k.Cylinder(new Vector3(0, -0.8f, 0), 0.09f, 0.11f, 0.18f, 7, Swatch.Timber, Swatch.Denim);
            AddSwing(w + new Vector3(0, 1.42f, 0f), "Bucket");
            for (int i = -1; i <= 1; i += 2)
            {
                var t = new Vector3(i * 0.85f, 0.03f, 0.75f);
                body.Cylinder(t, 0.45f, 0.06f, 1.1f, 8, Swatch.Weathered, Swatch.Weathered, false, 20f);
                body.Cylinder(t + Vector3.up * 0.25f, 0.36f, 0.33f, 0.1f, 8, Swatch.Paint, Swatch.Paint, false, 20f);
                for (int j = 0; j < 4; j++)
                {
                    float a = j * Mathf.PI * 0.5f + 0.4f;
                    var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    body.Beam(t + d * 0.4f, t + Vector3.up * 1.4f - d * 0.05f, 0.03f, Swatch.Timber);
                }
                body.Block(t + new Vector3(0, 0, -0.38f), new Vector3(0.2f, 0.36f, 0.03f), Swatch.Window, Swatch.Window);
            }
            var pole = new Vector3(1.1f, 0f, -0.9f);
            body.Cylinder(pole, 0.06f, 0.04f, 2.3f, 6, Swatch.Timber, Swatch.Brass);
            FlagPole(s, pole + Vector3.up * 2.3f, 0.3f);
            FlagPole(s, pole + Vector3.up * 1.2f, 0.5f);
            for (int i = 0; i < 3; i++)
                body.Beam(pole + Vector3.up * (2.2f - i * 0.12f), pole + new Vector3(0.12f, 1.4f - i * 0.2f, -0.12f), 0.04f, i == 1 ? team : Swatch.Paint);
            // Trough and rail with a horse.
            body.Block(new Vector3(-0.9f, 0.03f, -0.95f), new Vector3(0.8f, 0.2f, 0.26f), Swatch.TimberDark, Swatch.Denim);
            body.Beam(new Vector3(-1.3f, 0f, -0.65f), new Vector3(-1.3f, 0.4f, -0.65f), 0.05f, Swatch.Timber);
            body.Beam(new Vector3(-0.3f, 0f, -0.65f), new Vector3(-0.3f, 0.4f, -0.65f), 0.05f, Swatch.Timber);
            body.Beam(new Vector3(-1.35f, 0.38f, -0.65f), new Vector3(-0.25f, 0.38f, -0.65f), 0.04f, Swatch.Timber);
            HitchedHorse(new Vector3(-0.8f, 0f, -0.35f), 180f, team);
            body.Block(new Vector3(0.3f, 0.03f, 1.15f), new Vector3(0.7f, 0.02f, 0.4f), Swatch.Brick, Swatch.Brick);
        }

        // The Dominion's boiler house: a brick shed beside a great riveted boiler drum on cradles, a brass steam dome,
        // a tall stack, pipes and a gauge, the firebox glowing and a flywheel turning.
        static void BoilerHouse(Spec s, Swatch team)
        {
            Foundation(1.85f, 1.85f, 0.12f);
            const float b = 0.12f;
            body.Block(new Vector3(-0.42f, b, 0.3f), new Vector3(0.9f, 1.2f, 1.1f), Swatch.Weathered, Swatch.Shingle);
            body.Gable(new Vector3(-0.42f, b + 1.2f, 0.3f), 0.9f, 1.1f, 0.4f, 0.06f, Swatch.Shingle, Swatch.Weathered, false);
            Opening(-0.42f, b, -0.26f, 0.36f, 0.6f, Swatch.Iron, Swatch.Plank);
            body.Block(new Vector3(-0.42f, b + 0.75f, -0.27f), new Vector3(0.7f, 0.14f, 0.03f), team, team);
            // The boiler drum lying along z on two cradles.
            var drum = new Vector3(0.48f, b + 0.62f, -0.75f);
            body.Push(Matrix4x4.TRS(drum, Quaternion.Euler(90f, 0f, 0f), Vector3.one));
            body.Cylinder(Vector3.zero, 0.38f, 0.38f, 1.5f, 10, Swatch.Iron, Swatch.Iron);
            for (int i = 0; i < 4; i++) body.Cylinder(new Vector3(0, 0.18f + i * 0.36f, 0), 0.4f, 0.4f, 0.05f, 10, Swatch.Brass, Swatch.Brass, false);
            body.Pop();
            for (int i = 0; i < 2; i++) body.Block(new Vector3(0.48f, b, -0.45f + i * 0.9f), new Vector3(0.6f, 0.3f, 0.12f), Swatch.Weathered, Swatch.Stone);
            body.Cylinder(drum + new Vector3(0, 0.33f, 0.75f), 0.14f, 0.1f, 0.22f, 8, Swatch.Brass, Swatch.Brass);
            body.Blob(drum + new Vector3(0, 0.56f, 0.75f), new Vector3(0.11f, 0.09f, 0.11f), 7, 3, Swatch.Brass);
            // The firebox door at the front end, glowing.
            body.Push(Matrix4x4.TRS(drum + new Vector3(0, -0.05f, 0.0f), Quaternion.Euler(-90f, 0f, 0f), Vector3.one));
            body.Cylinder(Vector3.zero, 0.16f, 0.16f, 0.04f, 8, Swatch.FeltBlack, Swatch.FeltBlack);
            body.Pop();
            life.Forges.Add(drum + new Vector3(0, -0.05f, -0.07f));
            // The stack and its steam, a brass pipe from dome to shed, a gauge.
            var stack = new Vector3(0.48f, b + 0.95f, 0.72f);
            body.Cylinder(stack, 0.15f, 0.12f, 1.9f, 8, Swatch.Weathered, Swatch.Iron);
            body.Cylinder(stack + Vector3.up * 1.9f, 0.18f, 0.15f, 0.1f, 8, Swatch.Brass, Swatch.Iron);
            s.Smoke.Add(stack + Vector3.up * 2.05f);
            body.Beam(drum + new Vector3(0, 0.45f, 0.75f), new Vector3(0.02f, b + 1.0f, 0.75f), 0.06f, Swatch.Brass);
            body.Beam(new Vector3(0.02f, b + 1.0f, 0.75f), new Vector3(0.02f, b + 0.3f, 0.75f), 0.06f, Swatch.Brass);
            body.Push(Matrix4x4.TRS(new Vector3(0.02f, b + 0.75f, -0.27f), Quaternion.Euler(-90f, 0f, 0f), Vector3.one));
            body.Cylinder(Vector3.zero, 0.1f, 0.1f, 0.04f, 10, Swatch.Brass, Swatch.Canvas);
            body.Pop();
            var k = part.Clear();
            k.Push(Matrix4x4.Rotate(Quaternion.Euler(0, 0, 90)));
            k.Cylinder(new Vector3(0, -0.03f, 0), 0.32f, 0.32f, 0.06f, 12, Swatch.Iron, Swatch.Brass);
            for (int i = 0; i < 3; i++)
            {
                k.Push(Matrix4x4.Rotate(Quaternion.Euler(0, i * 60f, 0)));
                k.Block(new Vector3(0, -0.02f, 0), new Vector3(0.6f, 0.04f, 0.04f), Swatch.Iron);
                k.Pop();
            }
            k.Pop();
            AddSpinner(s, new Vector3(-0.92f, b + 0.4f, -0.2f), Vector3.zero, Vector3.right, 140f, "Flywheel");
            body.Beam(new Vector3(-0.92f, b + 0.4f, -0.2f), new Vector3(-0.85f, b + 0.4f, -0.2f), 0.08f, Swatch.Iron);
        }

        // A horse standing at a rail, its head a live part that nods.
        static void HitchedHorse(Vector3 at, float yaw, Swatch blanket)
        {
            if (body.Fine) { RoundHitchedHorse(at, yaw, blanket); return; }
            body.Push(at, yaw, 0.9f);
            const float back = 0.55f;
            float[] lx = { -0.08f, 0.08f };
            float[] lz = { -0.24f, 0.22f };
            foreach (var z in lz)
                foreach (var x in lx)
                {
                    body.Beam(new Vector3(x, 0.05f, z), new Vector3(x * 1.1f, back - 0.12f, z * 0.92f), 0.06f, Swatch.Horse);
                    body.Block(new Vector3(x, 0, z), new Vector3(0.07f, 0.06f, 0.08f), Swatch.HorseDark);
                }
            body.Taper(new Vector3(0, back - 0.22f, 0), new Vector2(0.22f, 0.66f), new Vector2(0.2f, 0.6f), 0.22f, Swatch.Horse, Swatch.Horse);
            body.Beam(new Vector3(0, back - 0.05f, -0.31f), new Vector3(0, back - 0.33f, -0.4f), 0.06f, Swatch.HorseDark);
            body.Block(new Vector3(0, back - 0.06f, -0.02f), new Vector3(0.25f, 0.075f, 0.3f), blanket);
            body.Pop();
            // The neck and head, pivoting at the withers.
            var k = part.Clear();
            k.Push(Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0f, yaw, 0f), Vector3.one * 0.9f));
            k.Beam(new Vector3(0, -0.05f, 0f), new Vector3(0, 0.22f, 0.17f), 0.13f, Swatch.Horse);
            k.Beam(new Vector3(0, 0.14f, 0.08f), new Vector3(0, 0.27f, 0.2f), 0.03f, Swatch.HorseDark);
            k.Push(Matrix4x4.TRS(new Vector3(0, 0.22f, 0.19f), Quaternion.Euler(55, 0, 0), Vector3.one));
            k.Taper(Vector3.zero, new Vector2(0.11f, 0.12f), new Vector2(0.08f, 0.08f), 0.24f, Swatch.Horse, Swatch.HorseDark);
            k.Pop();
            k.Block(new Vector3(-0.04f, 0.25f, 0.17f), new Vector3(0.025f, 0.07f, 0.03f), Swatch.HorseDark);
            k.Block(new Vector3(0.04f, 0.25f, 0.17f), new Vector3(0.025f, 0.07f, 0.03f), Swatch.HorseDark);
            k.Pop();
            var neck = Quaternion.Euler(0f, yaw, 0f) * new Vector3(0, back * 0.9f, 0.25f * 0.9f);
            AddHead(at + neck, "Horse head");
        }

        // The close-up one: the rounded horse of the figures, its neck and head the part that nods.
        static void RoundHitchedHorse(Vector3 at, float yaw, Swatch blanket)
        {
            SetFine(true);
            fine = true;
            detail = PropHorse;
            propHorse = true;
            f.Begin(1f);
            HorseLeg(Limb.LegBL, -0.085f, -0.265f, -0.045f);
            HorseLeg(Limb.LegBR, 0.085f, -0.265f, -0.045f);
            HorseLeg(Limb.LegFL, -0.08f, 0.235f, 0.02f);
            HorseLeg(Limb.LegFR, 0.08f, 0.235f, 0.02f);
            f.To(Limb.Base);
            HorseTrunk(blanket, blanket, false);
            body.Push(at, yaw, 0.9f);
            body.Add(f.Whole);
            body.Pop();
            f.Begin(1f);
            HorseNeck(false);
            propHorse = false;
            var k = part.Clear();
            k.Push(Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0f, yaw, 0f), Vector3.one * 0.9f));
            k.Push(Matrix4x4.Translate(new Vector3(0f, -0.55f, -0.25f)));
            k.Add(f.Whole);
            k.Pop();
            k.Pop();
            AddHead(at + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0, 0.55f * 0.9f, 0.25f * 0.9f), "Horse head");
        }

        // ---------------------------------------------------------------- construction, damage and ruin meshes

        // The timber frame of a building going up: sills, studs round the footprint, plates and a few rafters.
        static Mesh FrameMesh(Vector2 footprint, float height)
        {
            var key = new Vector3(footprint.x, footprint.y, Mathf.Round(height * 10f));
            if (frameMeshes.TryGetValue(key, out var mesh) && mesh != null) return mesh;
            var k = part.Clear();
            float hx = footprint.x * 0.5f - 0.25f, hz = footprint.y * 0.5f - 0.25f;
            float top = Mathf.Clamp(height * 0.55f, 0.7f, 1.8f);
            const float t = 0.052f;
            k.Block(Vector3.zero, new Vector3(hx * 2f + 0.1f, 0.1f, hz * 2f + 0.1f), Swatch.Stone, Swatch.Stone);
            for (int side = -1; side <= 1; side += 2)
            {
                k.Beam(new Vector3(-hx, 0.12f, side * hz), new Vector3(hx, 0.12f, side * hz), t, Swatch.Plank);
                k.Beam(new Vector3(side * hx, 0.12f, -hz), new Vector3(side * hx, 0.12f, hz), t, Swatch.Plank);
                k.Beam(new Vector3(-hx, top, side * hz), new Vector3(hx, top, side * hz), t, Swatch.Plank);
                k.Beam(new Vector3(side * hx, top, -hz), new Vector3(side * hx, top, hz), t, Swatch.Plank);
            }
            int nx = Mathf.Max(2, Mathf.RoundToInt(hx * 2f / 0.6f)), nz = Mathf.Max(2, Mathf.RoundToInt(hz * 2f / 0.6f));
            for (int i = 0; i <= nx; i++)
            {
                float x = -hx + 2f * hx * i / nx;
                k.Beam(new Vector3(x, 0.1f, -hz), new Vector3(x, top, -hz), t * 0.8f, Swatch.Plank);
                k.Beam(new Vector3(x, 0.1f, hz), new Vector3(x, top, hz), t * 0.8f, Swatch.Plank);
            }
            for (int i = 1; i < nz; i++)
            {
                float z = -hz + 2f * hz * i / nz;
                k.Beam(new Vector3(-hx, 0.1f, z), new Vector3(-hx, top, z), t * 0.8f, Swatch.Plank);
                k.Beam(new Vector3(hx, 0.1f, z), new Vector3(hx, top, z), t * 0.8f, Swatch.Plank);
            }
            for (int i = 0; i <= 2; i++)
            {
                float z = -hz + hz * i;
                k.Beam(new Vector3(-hx, top, z), new Vector3(0, top + hx * 0.6f, z), t, Swatch.Timber);
                k.Beam(new Vector3(hx, top, z), new Vector3(0, top + hx * 0.6f, z), t, Swatch.Timber);
            }
            k.Beam(new Vector3(0, top + hx * 0.6f, -hz), new Vector3(0, top + hx * 0.6f, hz), t, Swatch.Timber);
            // Cross braces and a lumber pile.
            k.Beam(new Vector3(-hx, 0.12f, -hz - 0.02f), new Vector3(0, top, -hz - 0.02f), t * 0.7f, Swatch.Weathered);
            for (int i = 0; i < 5; i++)
                k.Block(new Vector3(-hx + 0.3f, i * 0.05f, -hz - 0.35f), new Vector3(0.6f, 0.05f, 0.2f), i % 2 == 0 ? Swatch.Plank : Swatch.Timber);
            mesh = k.ToMesh("Frame");
            frameMeshes[key] = mesh;
            return mesh;
        }

        // Boards knocked loose on a damaged building: hanging askew from the front wall and fallen at its foot.
        static Mesh BoardsMesh(Vector2 footprint, float height)
        {
            var key = new Vector3(footprint.x, footprint.y, DrawsCloseUp ? 1f : 0f);
            if (boardMeshes.TryGetValue(key, out var mesh) && mesh != null) return mesh;
            return boardMeshes[key] = CloseUp(() => MakeBoards(footprint, height));
        }

        static Mesh MakeBoards(Vector2 footprint, float height)
        {
            var k = part.Clear();
            float hx = footprint.x * 0.5f - 0.2f, hz = footprint.y * 0.5f - 0.2f;
            float y = Mathf.Clamp(height * 0.35f, 0.4f, 1.2f);
            for (int i = 0; i < 3; i++)
            {
                float x = -hx * 0.6f + i * hx * 0.6f;
                k.Push(Matrix4x4.TRS(new Vector3(x, y, -hz - 0.1f), Quaternion.Euler(0f, 0f, 25f - i * 22f), Vector3.one));
                k.Block(new Vector3(0, -0.5f, 0), new Vector3(0.11f, 0.55f, 0.03f), Swatch.Plank, Swatch.Plank);
                k.Pop();
            }
            for (int i = 0; i < 4; i++)
            {
                k.Push(Matrix4x4.TRS(new Vector3(-hx + i * hx * 0.55f, 0.02f, -hz - 0.3f - (i % 2) * 0.12f), Quaternion.Euler(0f, 20f + i * 37f, 3f), Vector3.one));
                k.Block(Vector3.zero, new Vector3(0.55f, 0.03f, 0.1f), i % 2 == 0 ? Swatch.Weathered : Swatch.Plank, Swatch.Plank);
                k.Pop();
            }
            var mesh = k.ToMesh("Loose boards");
            return mesh;
        }

        // What a building leaves: a scorched heap of beams, boards, stones and ash on its footprint.
        static Mesh RubbleMesh(Vector2 footprint)
        {
            var key = new Vector3(footprint.x, footprint.y, DrawsCloseUp ? 1f : 0f);
            if (rubbleMeshes.TryGetValue(key, out var mesh) && mesh != null) return mesh;
            return rubbleMeshes[key] = CloseUp(() => MakeRubble(footprint));
        }

        static Mesh MakeRubble(Vector2 footprint)
        {
            var k = part.Clear();
            float hx = footprint.x * 0.5f - 0.1f, hz = footprint.y * 0.5f - 0.1f;
            int seed = (int)(footprint.x * 7 + footprint.y * 13);
            // Ash in broken patches: many low heaps, smaller towards the edge, none of them black. The burnt ground itself is
            // a soft stain under the ruin (ContactShadow).
            for (int i = 0; i < 9; i++)
            {
                float a = i * 2.4f + seed, far = Mathf.Sqrt(i / 9f) * 0.85f, r = (0.36f - 0.2f * far) * (0.7f + 0.6f * Noise.Hash(i, 3, seed)) * hx;
                k.Blob(new Vector3(Mathf.Cos(a) * far * hx, -0.02f, Mathf.Sin(a) * far * hz), new Vector3(r, 0.05f + 0.09f * (1f - far), r * 0.8f), 6, 3, i % 3 == 0 ? Swatch.Rock : i % 3 == 1 ? Swatch.Dirt : Swatch.RockDark, 0.35f, seed + i);
            }
            // The sill it stood on, broken in places.
            k.Block(new Vector3(-hx * 0.3f, 0, hz * 0.86f), new Vector3(hx * 1.3f, 0.1f, 0.14f), Swatch.Stone, Swatch.Stone);
            k.Block(new Vector3(-hx * 0.9f, 0, hz * 0.1f), new Vector3(0.14f, 0.1f, hz * 1.4f), Swatch.Stone, Swatch.Stone);
            k.Block(new Vector3(hx * 0.9f, 0, hz * 0.35f), new Vector3(0.14f, 0.08f, hz * 0.7f), Swatch.Stone, Swatch.Stone);
            // Half a wall at the back, its boards burnt off at every height, and a corner post.
            int boards = Mathf.RoundToInt(hx * 1.2f / 0.13f);
            for (int i = 0; i < boards; i++)
            {
                float high = 0.22f + 0.6f * (1f - i / (float)boards) * (0.5f + 0.5f * Noise.Hash(i, 7, seed));
                var foot = new Vector3(-hx * 0.88f + i * 0.13f, 0.08f, hz * 0.84f);
                k.Block(foot, new Vector3(0.12f, high, 0.045f), Swatch.Timber, Swatch.FeltBlack);
                k.Taper(foot + Vector3.up * high, new Vector2(0.12f, 0.045f), new Vector2(0.03f, 0.03f), 0.09f, Swatch.FeltBlack, Swatch.FeltBlack);
            }
            k.Beam(new Vector3(-hx * 0.88f, 0f, hz * 0.8f), new Vector3(-hx * 0.86f, 1.05f, hz * 0.8f), 0.09f, Swatch.TimberDark);
            k.Beam(new Vector3(hx * 0.8f, 0f, -hz * 0.6f), new Vector3(hx * 0.84f, 0.5f, -hz * 0.62f), 0.085f, Swatch.TimberDark);
            // Charred roof beams fallen against it and across each other.
            for (int i = 0; i < 6; i++)
            {
                float u = (i / 5f * 2f - 1f) * hx * 0.75f, r = Noise.Hash(i, 8, seed);
                k.Beam(new Vector3(Mathf.Clamp(u + (r - 0.5f) * 2.2f, -hx, hx), 0.06f, -hz * (0.3f + 0.6f * r)), new Vector3(u, 0.18f + 0.55f * Noise.Hash(i, 9, seed) * (i < 4 ? 1f : 0.3f), hz * (0.75f - 0.5f * r)), 0.075f, i % 3 == 1 ? Swatch.TimberDark : Swatch.FeltBlack);
            }
            // Broken boards and bricks lying about.
            int n = Mathf.RoundToInt(footprint.x * footprint.y * 4f) + 4;
            for (int i = 0; i < n; i++)
            {
                var at = new Vector3((Noise.Hash(i, 11, seed) * 2f - 1f) * hx, 0.02f, (Noise.Hash(i, 12, seed) * 2f - 1f) * hz);
                k.Push(Matrix4x4.TRS(at, Quaternion.Euler((Noise.Hash(i, 14, seed) - 0.5f) * 24f, Noise.Hash(i, 13, seed) * 360f, 0f), Vector3.one));
                if (i % 2 == 0) k.Block(Vector3.zero, new Vector3(0.11f, 0.06f, 0.07f), i % 4 == 0 ? Swatch.Brick : Swatch.Stone);
                else k.Block(Vector3.zero, new Vector3(0.3f + 0.3f * Noise.Hash(i, 15, seed), 0.03f, 0.08f), i % 3 == 0 ? Swatch.Weathered : Swatch.Timber);
                k.Pop();
            }
            var mesh = k.ToMesh("Rubble");
            return mesh;
        }
    }
}
