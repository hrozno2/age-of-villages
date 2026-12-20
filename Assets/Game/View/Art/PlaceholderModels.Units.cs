using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AgeOfVillages.View
{
    public static partial class PlaceholderModels
    {
        // Figures are about a tile tall: exaggerated heads and hats so each type reads from the RTS camera.
        const float FigureScale = 1.25f;

        /// <summary>
        /// The jointed pieces of a figure. Each is its own mesh built about its joint, so the view can swing it:
        /// Base stays with the figure's root (a horse's barrel, a rider's legs), Upper is the torso from the hips up,
        /// Head, the arms and the legs hang off it, and four-legged figures have four legs and a neck.
        /// </summary>
        public enum Limb { Base, Upper, Head, ArmL, ArmR, LegL, LegR, LegFL, LegFR, LegBL, LegBR, Neck }

        const int LimbCount = 12;

        // The parent each limb hangs from (Base hangs from the model's Body).
        static readonly Limb[] LimbParent =
        {
            Limb.Base, Limb.Base, Limb.Upper, Limb.Upper, Limb.Upper, Limb.Base, Limb.Base,
            Limb.Base, Limb.Base, Limb.Base, Limb.Base, Limb.Base,
        };

        /// <summary>
        /// Draws a figure twice at once: whole (one mesh, the Low path and menu shots) and in jointed pieces, each about
        /// its own pivot. Every shape goes to the whole mesh and to the piece currently selected with <see cref="To"/>.
        /// </summary>
        sealed class Fig
        {
            public readonly MeshKit Whole = new MeshKit(), WholeGlow = new MeshKit();
            readonly MeshKit[] kits = new MeshKit[LimbCount], glows = new MeshKit[LimbCount];
            public readonly Vector3[] Pivot = new Vector3[LimbCount];
            public readonly bool[] Used = new bool[LimbCount];
            int cur;
            float scale = 1f;

            public Fig()
            {
                for (int i = 0; i < LimbCount; i++) { kits[i] = new MeshKit(); glows[i] = new MeshKit(); }
            }

            public float Scale { get { return scale; } }

            public void Begin(float s)
            {
                scale = s;
                Whole.Clear(); WholeGlow.Clear();
                Whole.Push(Vector3.zero, 0f, s);
                WholeGlow.Push(Vector3.zero, 0f, s);
                for (int i = 0; i < LimbCount; i++) { Used[i] = false; kits[i].Clear(); glows[i].Clear(); }
                To(Limb.Base, Vector3.zero);
            }

            /// <summary>Draws into this piece from now on; the first call names its pivot (in figure space).</summary>
            public void To(Limb l, Vector3 pivot)
            {
                int i = (int)l;
                if (!Used[i])
                {
                    Used[i] = true;
                    Pivot[i] = pivot;
                    var local = Matrix4x4.Scale(Vector3.one * scale) * Matrix4x4.Translate(-pivot);
                    kits[i].Push(local);
                    glows[i].Push(local);
                }
                cur = i;
            }

            public void To(Limb l) { To(l, Vector3.zero); }

            MeshKit K { get { return kits[cur]; } }
            MeshKit G { get { return glows[cur]; } }

            public void Push(Matrix4x4 m) { Whole.Push(m); WholeGlow.Push(m); K.Push(m); G.Push(m); }
            public void Push(Vector3 p, float yaw = 0f, float s = 1f) { Push(Matrix4x4.TRS(p, Quaternion.Euler(0f, yaw, 0f), Vector3.one * s)); }
            public void Pop() { Whole.Pop(); WholeGlow.Pop(); K.Pop(); G.Pop(); }

            public void Block(Vector3 c, Vector3 size, Swatch s) { Whole.Block(c, size, s); K.Block(c, size, s); }
            public void Block(Vector3 c, Vector3 size, Swatch s, Swatch top) { Whole.Block(c, size, s, top); K.Block(c, size, s, top); }
            public void Taper(Vector3 c, Vector2 b, Vector2 t, float h, Swatch s, Swatch top, Vector2 shift = default)
            {
                Whole.Taper(c, b, t, h, s, top, shift); K.Taper(c, b, t, h, s, top, shift);
            }
            public void Beam(Vector3 a, Vector3 b, float t, Swatch s) { Whole.Beam(a, b, t, s); K.Beam(a, b, t, s); }
            public void Cylinder(Vector3 c, float r0, float r1, float h, int sides, Swatch s, Swatch cap, bool capTop = true)
            {
                Whole.Cylinder(c, r0, r1, h, sides, s, cap, capTop); K.Cylinder(c, r0, r1, h, sides, s, cap, capTop);
            }
            public void Blob(Vector3 c, Vector3 r, int sides, int rings, Swatch s) { Whole.Blob(c, r, sides, rings, s); K.Blob(c, r, sides, rings, s); }
            public void Ring(Vector3 c, float inner, float outer, int sides, Swatch s) { Whole.Ring(c, inner, outer, sides, s); K.Ring(c, inner, outer, sides, s); }
            public void Tri(Vector3 a, Vector3 b, Vector3 c, Swatch s) { Whole.Tri(a, b, c, s); K.Tri(a, b, c, s); }
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Swatch s, bool twoSided = false) { Whole.Quad(a, b, c, d, s, 0f, 1f, twoSided); K.Quad(a, b, c, d, s, 0f, 1f, twoSided); }
            public void Star(Vector3 c, float r, float depth, Swatch s) { PlaceholderModels.Star(Whole, c, r, depth, s); PlaceholderModels.Star(K, c, r, depth, s); }

            public void GlowBlob(Vector3 c, Vector3 r, Swatch s) { WholeGlow.Blob(c, r, 6, 3, s); G.Blob(c, r, 6, 3, s); }
            public void GlowBlock(Vector3 c, Vector3 size, Swatch s) { WholeGlow.Block(c, size, s); G.Block(c, size, s); }
            public void GlowBeam(Vector3 a, Vector3 b, float t, Swatch s) { WholeGlow.Beam(a, b, t, s); G.Beam(a, b, t, s); }

            public Mesh PartMesh(int i, string name) { return Used[i] && kits[i].VertexCount > 0 ? kits[i].ToMesh(name) : null; }
            public Mesh PartGlow(int i, string name) { return Used[i] && glows[i].VertexCount > 0 ? glows[i].ToMesh(name) : null; }
        }

        /// <summary>The jointed pieces of one (figure, owner): a mesh and glow mesh per limb, and each pivot (model units).</summary>
        sealed class RigSpec
        {
            public readonly Mesh[] Body = new Mesh[LimbCount], Glow = new Mesh[LimbCount];
            public readonly Vector3[] Pivot = new Vector3[LimbCount];
        }

        static readonly Fig f = new Fig();
        static readonly Dictionary<string, RigSpec> rigSpecs = new Dictionary<string, RigSpec>();

        /// <summary>Whether a figure of this id is drawn at hero scale.</summary>
        static float ScaleOf(string id)
        {
            if (IsHeroId(id)) return FigureScale * HeroScale;
            return FigureScale;
        }

        // ---------------------------------------------------------------- races round: a people's look

        static string[] races;
        static string raceNow = "";
        static Swatch skinNow = Swatch.Skin;

        /// <summary>The race id figures of this owner are drawn as; empty for human.</summary>
        public static string RaceOf(int owner) { return races != null && owner >= 0 && owner < races.Length && races[owner] != null ? races[owner] : ""; }

        /// <summary>
        /// The race of each owner's figures for the match about to be drawn (null: everyone human). A race changes a
        /// figure's skin colour, its build and one feature of its head; it adds no meshes or draw calls. Figures cached
        /// for other races are dropped, so call it before the match's figures are made.
        /// </summary>
        public static void SetRaces(string[] byOwner)
        {
            bool same = (byOwner == null ? 0 : byOwner.Length) == (races == null ? 0 : races.Length);
            for (int i = 0; same && byOwner != null && i < byOwner.Length; i++) same = (byOwner[i] ?? "") == (races[i] ?? "");
            if (same) return;
            races = byOwner == null ? null : (string[])byOwner.Clone();
            var drop = new List<string>();
            foreach (var k in specs.Keys) if (k.StartsWith("u:")) drop.Add(k);
            foreach (var k in drop) specs.Remove(k);
            rigSpecs.Clear();
        }

        static bool Animal(string id) { return id == "coyote" || id == "grizzly" || id == "thunderbird" || SwampCreature(id); }

        static float RaceScale(string race) { return race == "orc" ? 1.08f : race == "glacian" ? 0.93f : race == "elf" || race == LatticeRace ? 1.03f : race == "hag" ? 0.97f : 1f; }

        /// <summary>The one feature a race's head carries, drawn into the head limb.</summary>
        static void RaceHead(float y, float r)
        {
            switch (raceNow)
            {
                case "orc":
                    // A heavy jaw and two tusks.
                    f.Blob(new Vector3(0, y - r * 0.5f, r * 0.42f), new Vector3(r * 0.72f, r * 0.42f, r * 0.62f), 6, 3, skinNow);
                    f.Beam(new Vector3(-r * 0.34f, y - r * 0.52f, r * 0.88f), new Vector3(-r * 0.4f, y - r * 0.12f, r * 0.98f), r * 0.16f, Swatch.Canvas);
                    f.Beam(new Vector3(r * 0.34f, y - r * 0.52f, r * 0.88f), new Vector3(r * 0.4f, y - r * 0.12f, r * 0.98f), r * 0.16f, Swatch.Canvas);
                    break;
                case "elf":
                    // Long pointed ears swept out past the hat brim, and pale hair down the back.
                    f.Beam(new Vector3(-r * 0.9f, y - r * 0.1f, 0f), new Vector3(-r * 2.1f, y + r * 0.35f, -r * 0.7f), r * 0.26f, skinNow);
                    f.Beam(new Vector3(r * 0.9f, y - r * 0.1f, 0f), new Vector3(r * 2.1f, y + r * 0.35f, -r * 0.7f), r * 0.26f, skinNow);
                    f.Taper(new Vector3(0, y - r * 2.6f, -r * 0.8f), new Vector2(r * 1.0f, r * 0.3f), new Vector2(r * 1.7f, r * 0.7f), r * 3.0f, Swatch.Canvas, Swatch.Canvas);
                    break;
                case LatticeRace: LatticeHead(y, r); break;
                case "hag": HagHead(y, r); break; // Hag Covens
                case "glacian":
                    // A frost-white beard to the chest.
                    f.Taper(new Vector3(0, y - r * 1.75f, r * 0.62f), new Vector2(r * 0.5f, r * 0.3f), new Vector2(r * 1.25f, r * 0.55f), r * 1.5f, Swatch.Paint, Swatch.Paint);
                    break;
            }
        }

        static Spec BuildUnit(string id, int owner)
        {
            glow.Clear();
            var s = new Spec();
            var team = Swatches.Team(owner);
            var dark = Swatches.TeamDark(owner);
            var level = LevelKey(id);
            lite = level != "";
            raceNow = Animal(id) ? "" : RaceOf(owner);
            skinNow = raceNow == "orc" ? Swatch.SkinOrc : raceNow == "elf" || raceNow == LatticeRace ? Swatch.SkinElf : raceNow == "glacian" ? Swatch.SkinGlacian : raceNow == "hag" ? Swatch.SkinHag : Swatch.Skin;
            f.Begin(ScaleOf(id) * RaceScale(raceNow));
            float height;
            switch (id)
            {
                case "deputy": Deputy(team, dark); height = 0.86f; break;
                case "gunslinger": Gunslinger(team, dark); height = 0.88f; break;
                case "rider": Rider(team, dark); height = 1.12f; break;
                case "sparker": Sparker(team, dark); height = 0.88f; break;
                case MarshalId: Marshal(team, dark); height = 1.06f; break;
                case PreacherId: Preacher(team, dark); height = 1.1f; break;
                case TinkererId: Tinkerer(team, dark); height = 1.06f; break;
                case ProspectorId: Prospector(team, dark); height = 0.96f; break;
                case OutlawId: Outlaw(team, dark); height = 0.94f; break;
                case WranglerId: Wrangler(team, dark); height = 1.06f; break;
                case SapperId: Sapper(team, dark); height = 0.9f; break;
                case SawbonesId: Sawbones(team, dark); height = 1.1f; break;
                case BuilderId: Builder(team, dark); height = 0.84f; break;
                case "coyote": Coyote(); height = 0.42f; break;
                case "grizzly": Grizzly(); height = 0.62f; break;
                case "thunderbird": Thunderbird(s); height = 1.9f; break;
                default: if (!Swamp(id, out height)) { Deputy(team, dark); height = 0.86f; } break; // hazards round: the bayou's creatures
            }
            s.Body = f.Whole.ToMesh(id);
            s.Glow = f.WholeGlow.VertexCount > 0 ? f.WholeGlow.ToMesh(id + " glow") : null;
            s.Footprint = Vector2.one;
            s.Height = height * f.Scale;
            if (id != "thunderbird")
            {
                var rig = new RigSpec();
                for (int i = 0; i < LimbCount; i++)
                {
                    rig.Body[i] = f.PartMesh(i, id + " " + (Limb)i);
                    rig.Glow[i] = f.PartGlow(i, id + " " + (Limb)i + " glow");
                    rig.Pivot[i] = f.Pivot[i] * f.Scale;
                }
                rigSpecs[id + ":" + owner + level] = rig;
            }
            return s;
        }

        /// <summary>
        /// A unit figure in jointed pieces, for the Medium and High graphics paths: the whole body mesh is swapped for
        /// the torso-less base, and each limb is added as its own child pivoting at its joint. Returns the limbs by
        /// <see cref="Limb"/> (missing ones null), or null when the figure has no rig (the Thunderbird).
        /// </summary>
        public static Transform[] RigUnit(GameObject go, string id, int owner)
        {
            // The graphics level may have changed since the figure was made; either level's pieces fit it.
            if (!rigSpecs.TryGetValue(id + ":" + owner + LevelKey(id), out var rig) && !rigSpecs.TryGetValue(id + ":" + owner, out rig) && !rigSpecs.TryGetValue(id + ":" + owner + ":light", out rig)) return null;
            if (rig.Body[(int)Limb.Base] == null && rig.Body[(int)Limb.Upper] == null) return null;
            var parts = go.GetComponent<ModelParts>();
            var art = ViewArt.Require();
            var body = parts.Body;
            var bodyRenderer = body.GetComponent<MeshRenderer>();
            var baseMesh = rig.Body[(int)Limb.Base];
            body.GetComponent<MeshFilter>().sharedMesh = baseMesh;
            bodyRenderer.enabled = baseMesh != null;
            if (parts.Glow != null)
            {
                var baseGlow = rig.Glow[(int)Limb.Base];
                if (baseGlow != null) parts.Glow.GetComponent<MeshFilter>().sharedMesh = baseGlow;
                else parts.Glow.SetActive(false);
            }
            var limbs = new Transform[LimbCount];
            limbs[(int)Limb.Base] = body;
            for (int i = 1; i < LimbCount; i++)
            {
                if (rig.Body[i] == null && rig.Glow[i] == null) continue;
                var parentLimb = (int)LimbParent[i];
                var parent = limbs[parentLimb] != null ? limbs[parentLimb] : body;
                var parentPivot = limbs[parentLimb] != null ? rig.Pivot[parentLimb] : Vector3.zero;
                var go2 = new GameObject(((Limb)i).ToString());
                go2.transform.SetParent(parent, false);
                go2.transform.localPosition = rig.Pivot[i] - parentPivot;
                if (rig.Body[i] != null)
                {
                    go2.AddComponent<MeshFilter>().sharedMesh = rig.Body[i];
                    var r = go2.AddComponent<MeshRenderer>();
                    r.sharedMaterial = art.ModelMaterial;
                    r.shadowCastingMode = ShadowCastingMode.On;
                    r.receiveShadows = true;
                    r.lightProbeUsage = LightProbeUsage.Off;
                    r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                }
                if (rig.Glow[i] != null)
                {
                    var g = new GameObject("Glow");
                    g.transform.SetParent(go2.transform, false);
                    g.AddComponent<MeshFilter>().sharedMesh = rig.Glow[i];
                    var r = g.AddComponent<MeshRenderer>();
                    r.sharedMaterial = art.Glow;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    r.lightProbeUsage = LightProbeUsage.Off;
                    r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                }
                limbs[i] = go2.transform;
            }
            return limbs;
        }

        // ---------------------------------------------------------------- figure pieces (facing +z, figure space)

        static void Legs(float spread, float hip, float thick, Swatch trousers, Swatch boots)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * spread;
                f.To(side < 0 ? Limb.LegL : Limb.LegR, new Vector3(x, hip, 0f));
                float boot = hip * 0.3f;
                f.Taper(new Vector3(x, 0f, 0.012f), new Vector2(thick * 1.15f, thick * 1.75f), new Vector2(thick * 1.08f, thick * 1.25f), boot, boots, boots, new Vector2(0f, -0.012f));
                f.Taper(new Vector3(x, boot, 0f), new Vector2(thick, thick), new Vector2(thick * 1.22f, thick * 1.15f), hip - boot + 0.012f, trousers, trousers);
            }
            f.To(Limb.Upper, new Vector3(0f, hip, 0f));
        }

        /// <summary>An arm from the shoulder to the hand, drawn into ArmL or ArmR, which stays selected for what it holds.</summary>
        static void Arm(int side, Vector3 shoulder, Vector3 hand, float thick, Swatch sleeve, Swatch glove = Swatch.Skin)
        {
            if (glove == Swatch.Skin) glove = skinNow;
            f.To(side < 0 ? Limb.ArmL : Limb.ArmR, shoulder);
            f.Blob(shoulder, Vector3.one * thick * 0.78f, 6, 3, sleeve);
            f.Beam(shoulder, hand, thick, sleeve);
            f.Blob(hand, Vector3.one * thick * 0.72f, 5, 3, glove);
        }

        /// <summary>The head on its neck pivot; Head stays selected for the hat.</summary>
        static void Head(float neck, float y, float r)
        {
            f.To(Limb.Head, new Vector3(0f, neck, 0f));
            f.Blob(new Vector3(0, y, 0), new Vector3(r, r * 1.08f, r), 7, 4, skinNow);
            f.Blob(new Vector3(0, y - r * 0.15f, r * 0.88f), new Vector3(r * 0.22f, r * 0.2f, r * 0.22f), 4, 2, skinNow);
            RaceHead(y, r);
            // Eyes as two dark dots, so a face reads when it turns.
            f.Block(new Vector3(-r * 0.38f, y + r * 0.08f, r * 0.86f), new Vector3(r * 0.16f, r * 0.16f, r * 0.12f), Swatch.FeltBlack);
            f.Block(new Vector3(r * 0.38f, y + r * 0.08f, r * 0.86f), new Vector3(r * 0.16f, r * 0.16f, r * 0.12f), Swatch.FeltBlack);
        }

        static void Hat(float y, float brim, float crown, float crownR, Swatch s, Swatch band, bool dent = true, float upturn = 0f)
        {
            f.Cylinder(new Vector3(0, y, 0), brim, brim * 0.96f, 0.024f, 12, s, s);
            if (upturn > 0f)
            {
                // Brim edges curled up at the sides.
                f.Beam(new Vector3(-brim * 0.92f, y + 0.02f, -brim * 0.4f), new Vector3(-brim * 0.98f, y + 0.02f + upturn, brim * 0.4f), 0.03f, s);
                f.Beam(new Vector3(brim * 0.92f, y + 0.02f, -brim * 0.4f), new Vector3(brim * 0.98f, y + 0.02f + upturn, brim * 0.4f), 0.03f, s);
            }
            f.Cylinder(new Vector3(0, y + 0.024f, 0), crownR, crownR * (dent ? 0.8f : 0.95f), crown, 9, s, s);
            f.Cylinder(new Vector3(0, y + 0.024f, 0), crownR * 1.04f, crownR * 1.03f, crown * 0.26f, 9, band, band, false);
        }

        static void Bandana(float y, float r, Swatch team)
        {
            f.Cylinder(new Vector3(0, y, 0), r, r * 0.95f, 0.05f, 8, team, team);
            f.Taper(new Vector3(0, y - 0.08f, r * 0.78f), new Vector2(0.012f, 0.02f), new Vector2(0.11f, 0.03f), 0.09f, team, team);
        }

        // A sash from one shoulder across to the opposite hip, in the team colour.
        static void Sash(float hip, float shoulder, float halfWidth, float front, Swatch team)
        {
            f.Beam(new Vector3(-halfWidth, shoulder, front), new Vector3(halfWidth, hip, front), 0.055f, team);
            f.Beam(new Vector3(-halfWidth, shoulder, -front), new Vector3(halfWidth, hip, -front), 0.055f, team);
        }

        // ---------------------------------------------------------------- wave units

        static void Deputy(Swatch team, Swatch dark)
        {
            // Stocky lawman: a team shirt under a leather vest, a brass star, a wide brim, a short shotgun at the hip.
            Legs(0.075f, 0.28f, 0.088f, Swatch.Denim, Swatch.Leather);
            f.Taper(new Vector3(0, 0.27f, 0), new Vector2(0.31f, 0.21f), new Vector2(0.38f, 0.23f), 0.29f, team, team);
            f.Taper(new Vector3(0, 0.28f, -0.004f), new Vector2(0.33f, 0.22f), new Vector2(0.39f, 0.235f), 0.25f, Swatch.Leather, Swatch.Leather);
            f.Block(new Vector3(0, 0.27f, 0f), new Vector3(0.34f, 0.045f, 0.23f), Swatch.TimberDark);
            f.Block(new Vector3(0, 0.275f, 0.115f), new Vector3(0.06f, 0.04f, 0.02f), Swatch.Brass);
            f.Push(Matrix4x4.TRS(new Vector3(0.09f, 0.47f, 0.118f), Quaternion.Euler(0, 180, 0), Vector3.one));
            f.Star(Vector3.zero, 0.055f, 0.012f, Swatch.Brass);
            f.Pop();
            Bandana(0.56f, 0.09f, team);
            Arm(-1, new Vector3(-0.215f, 0.53f, 0), new Vector3(-0.1f, 0.38f, 0.2f), 0.08f, team);
            Arm(1, new Vector3(0.215f, 0.53f, 0), new Vector3(0.14f, 0.36f, 0.14f), 0.08f, team);
            // Short double barrel, stock under the arm.
            f.Beam(new Vector3(0.14f, 0.36f, 0.02f), new Vector3(0.12f, 0.4f, 0.42f), 0.04f, Swatch.Iron);
            f.Beam(new Vector3(0.155f, 0.35f, 0.02f), new Vector3(0.135f, 0.39f, 0.42f), 0.035f, Swatch.Iron);
            f.Beam(new Vector3(0.15f, 0.33f, -0.16f), new Vector3(0.14f, 0.36f, 0.06f), 0.06f, Swatch.Timber);
            Head(0.58f, 0.67f, 0.088f);
            Hat(0.73f, 0.21f, 0.09f, 0.088f, Swatch.Felt, Swatch.Leather, true, 0.04f);
            f.To(Limb.Upper);
        }

        static void Gunslinger(Swatch team, Swatch dark)
        {
            // Slim and tall in a long dark duster split at the back, a flat black hat with a team band, pistol out.
            Legs(0.05f, 0.33f, 0.066f, Swatch.FeltBlack, Swatch.Leather);
            f.Taper(new Vector3(0, 0.32f, 0), new Vector2(0.2f, 0.14f), new Vector2(0.25f, 0.15f), 0.27f, Swatch.Shirt, Swatch.Shirt);
            // The duster: shoulders to shins, open at the front.
            f.Taper(new Vector3(0, 0.08f, -0.03f), new Vector2(0.34f, 0.14f), new Vector2(0.27f, 0.12f), 0.52f, Swatch.Iron, Swatch.Iron);
            f.Taper(new Vector3(-0.1f, 0.1f, 0.03f), new Vector2(0.12f, 0.12f), new Vector2(0.08f, 0.13f), 0.5f, Swatch.Iron, Swatch.Iron);
            f.Taper(new Vector3(0.1f, 0.1f, 0.03f), new Vector2(0.12f, 0.12f), new Vector2(0.08f, 0.13f), 0.5f, Swatch.Iron, Swatch.Iron);
            f.Block(new Vector3(0, 0.6f, -0.01f), new Vector3(0.3f, 0.035f, 0.18f), Swatch.Iron);
            f.Block(new Vector3(0, 0.31f, 0.0f), new Vector3(0.22f, 0.04f, 0.16f), Swatch.Leather);
            f.Block(new Vector3(-0.12f, 0.24f, 0.04f), new Vector3(0.05f, 0.1f, 0.06f), Swatch.Leather);
            Bandana(0.61f, 0.072f, team);
            Arm(-1, new Vector3(-0.15f, 0.57f, 0), new Vector3(-0.18f, 0.36f, 0.03f), 0.06f, Swatch.Iron);
            Arm(1, new Vector3(0.15f, 0.57f, 0), new Vector3(0.16f, 0.52f, 0.3f), 0.06f, Swatch.Iron);
            f.Block(new Vector3(0.16f, 0.5f, 0.33f), new Vector3(0.035f, 0.05f, 0.13f), Swatch.Iron);
            f.Block(new Vector3(0.16f, 0.46f, 0.3f), new Vector3(0.03f, 0.06f, 0.035f), Swatch.Timber);
            Head(0.63f, 0.7f, 0.076f);
            Hat(0.755f, 0.17f, 0.065f, 0.076f, Swatch.FeltBlack, team, false);
            f.To(Limb.Upper);
        }

        static void Rider(Swatch team, Swatch dark)
        {
            RiggedHorse(team, dark);
            // The rider: legs astride on the base, a team shirt under a short leather jacket, saber up, reins in hand.
            const float seat = 0.6f;
            f.To(Limb.Base);
            f.Beam(new Vector3(-0.15f, seat, 0.02f), new Vector3(-0.18f, seat - 0.24f, 0.1f), 0.07f, Swatch.Denim);
            f.Beam(new Vector3(0.15f, seat, 0.02f), new Vector3(0.18f, seat - 0.24f, 0.1f), 0.07f, Swatch.Denim);
            f.Block(new Vector3(-0.18f, seat - 0.3f, 0.12f), new Vector3(0.06f, 0.07f, 0.11f), Swatch.Leather);
            f.Block(new Vector3(0.18f, seat - 0.3f, 0.12f), new Vector3(0.06f, 0.07f, 0.11f), Swatch.Leather);
            f.To(Limb.Upper, new Vector3(0f, seat, 0f));
            f.Taper(new Vector3(0, seat, 0), new Vector2(0.24f, 0.16f), new Vector2(0.29f, 0.17f), 0.24f, team, team);
            f.Taper(new Vector3(0, seat + 0.08f, -0.005f), new Vector2(0.26f, 0.17f), new Vector2(0.3f, 0.175f), 0.16f, Swatch.Leather, Swatch.Leather);
            Bandana(seat + 0.255f, 0.072f, team);
            Arm(-1, new Vector3(-0.16f, seat + 0.21f, 0), new Vector3(-0.07f, seat + 0.07f, 0.22f), 0.062f, Swatch.Leather);
            f.Beam(new Vector3(-0.07f, seat + 0.07f, 0.22f), new Vector3(0f, seat - 0.02f, 0.5f), 0.015f, Swatch.TimberDark);
            Arm(1, new Vector3(0.16f, seat + 0.21f, 0), new Vector3(0.22f, seat + 0.2f, 0.18f), 0.062f, Swatch.Leather);
            // A cavalry saber, curved up from the fist.
            f.Block(new Vector3(0.22f, seat + 0.18f, 0.18f), new Vector3(0.07f, 0.02f, 0.03f), Swatch.Brass);
            f.Beam(new Vector3(0.22f, seat + 0.2f, 0.18f), new Vector3(0.24f, seat + 0.48f, 0.28f), 0.025f, Swatch.Stone);
            f.Beam(new Vector3(0.24f, seat + 0.48f, 0.28f), new Vector3(0.24f, seat + 0.58f, 0.36f), 0.02f, Swatch.Stone);
            Head(seat + 0.28f, seat + 0.34f, 0.076f);
            Hat(seat + 0.395f, 0.18f, 0.085f, 0.08f, Swatch.Felt, team, true, 0.05f);
            f.To(Limb.Upper);
        }

        /// <summary>A horse facing +z with its back at about 0.55: barrel on the base, four legs, and a neck with the head.</summary>
        static void RiggedHorse(Swatch blanket, Swatch dark)
        {
            const float back = 0.55f;
            Limb[] legs = { Limb.LegBL, Limb.LegBR, Limb.LegFL, Limb.LegFR };
            float[] lz = { -0.24f, -0.24f, 0.22f, 0.22f };
            float[] lx = { -0.085f, 0.085f, -0.085f, 0.085f };
            for (int i = 0; i < 4; i++)
            {
                var top = new Vector3(lx[i] * 1.1f, back - 0.12f, lz[i] * 0.92f);
                f.To(legs[i], top);
                f.Beam(new Vector3(lx[i], 0.05f, lz[i]), top, 0.065f, Swatch.Horse);
                f.Block(new Vector3(lx[i], 0, lz[i]), new Vector3(0.075f, 0.065f, 0.085f), Swatch.HorseDark);
            }
            f.To(Limb.Base);
            f.Taper(new Vector3(0, back - 0.23f, 0), new Vector2(0.23f, 0.68f), new Vector2(0.21f, 0.62f), 0.23f, Swatch.Horse, Swatch.Horse);
            f.Beam(new Vector3(0, back - 0.05f, -0.31f), new Vector3(0, back - 0.33f, -0.42f), 0.065f, Swatch.HorseDark);
            // Team blanket hanging down both flanks, a saddle on top.
            f.Block(new Vector3(0, back - 0.17f, -0.03f), new Vector3(0.26f, 0.16f, 0.34f), blanket);
            f.Block(new Vector3(0, back - 0.02f, -0.03f), new Vector3(0.27f, 0.03f, 0.35f), dark);
            f.Block(new Vector3(0, back + 0.01f, 0.0f), new Vector3(0.17f, 0.05f, 0.2f), Swatch.Leather);
            f.To(Limb.Neck, new Vector3(0f, back - 0.05f, 0.25f));
            f.Beam(new Vector3(0, back - 0.05f, 0.25f), new Vector3(0, back + 0.22f, 0.42f), 0.13f, Swatch.Horse);
            f.Beam(new Vector3(0, back + 0.14f, 0.33f), new Vector3(0, back + 0.28f, 0.45f), 0.035f, Swatch.HorseDark);
            f.Push(Matrix4x4.TRS(new Vector3(0, back + 0.22f, 0.44f), Quaternion.Euler(55, 0, 0), Vector3.one));
            f.Taper(Vector3.zero, new Vector2(0.11f, 0.12f), new Vector2(0.08f, 0.08f), 0.24f, Swatch.Horse, Swatch.HorseDark);
            f.Pop();
            f.Block(new Vector3(-0.04f, back + 0.25f, 0.42f), new Vector3(0.025f, 0.07f, 0.03f), Swatch.HorseDark);
            f.Block(new Vector3(0.04f, back + 0.25f, 0.42f), new Vector3(0.025f, 0.07f, 0.03f), Swatch.HorseDark);
            f.To(Limb.Base);
        }

        /// <summary>A horse facing +z with its back at about 0.55: legs, barrel body, neck, head, mane and tail.</summary>
        static void HorseShape(MeshKit k, Swatch blanket, bool saddled)
        {
            const float back = 0.55f;
            float[] lx = { -0.08f, 0.08f };
            float[] lz = { -0.24f, 0.22f };
            foreach (var z in lz)
                foreach (var x in lx)
                {
                    k.Beam(new Vector3(x, 0.05f, z), new Vector3(x * 1.1f, back - 0.12f, z * 0.92f), 0.06f, Swatch.Horse);
                    k.Block(new Vector3(x, 0, z), new Vector3(0.07f, 0.06f, 0.08f), Swatch.HorseDark);
                }
            k.Taper(new Vector3(0, back - 0.22f, 0), new Vector2(0.22f, 0.66f), new Vector2(0.2f, 0.6f), 0.22f, Swatch.Horse, Swatch.Horse);
            k.Beam(new Vector3(0, back - 0.05f, 0.25f), new Vector3(0, back + 0.22f, 0.42f), 0.13f, Swatch.Horse);
            k.Beam(new Vector3(0, back + 0.14f, 0.33f), new Vector3(0, back + 0.27f, 0.45f), 0.03f, Swatch.HorseDark);
            k.Push(Matrix4x4.TRS(new Vector3(0, back + 0.22f, 0.44f), Quaternion.Euler(55, 0, 0), Vector3.one));
            k.Taper(Vector3.zero, new Vector2(0.11f, 0.12f), new Vector2(0.08f, 0.08f), 0.24f, Swatch.Horse, Swatch.HorseDark);
            k.Pop();
            k.Block(new Vector3(-0.04f, back + 0.25f, 0.42f), new Vector3(0.025f, 0.07f, 0.03f), Swatch.HorseDark);
            k.Block(new Vector3(0.04f, back + 0.25f, 0.42f), new Vector3(0.025f, 0.07f, 0.03f), Swatch.HorseDark);
            k.Beam(new Vector3(0, back - 0.05f, -0.31f), new Vector3(0, back - 0.33f, -0.4f), 0.06f, Swatch.HorseDark);
            // Team blanket over the back, with a saddle when ridden.
            k.Block(new Vector3(0, back - 0.06f, -0.02f), new Vector3(0.25f, 0.075f, 0.3f), blanket);
            if (saddled) k.Block(new Vector3(0, back, 0.0f), new Vector3(0.16f, 0.05f, 0.2f), Swatch.Leather);
        }

        static void Sparker(Swatch team, Swatch dark)
        {
            // A spark-thrower in a leather coat and goggles, a brass coil backpack humming electric blue, a team sash,
            // a copper spark rod out in front.
            Legs(0.06f, 0.29f, 0.072f, Swatch.Denim, Swatch.Leather);
            f.Taper(new Vector3(0, 0.28f, 0), new Vector2(0.25f, 0.16f), new Vector2(0.29f, 0.17f), 0.28f, Swatch.Leather, Swatch.Leather);
            f.Taper(new Vector3(0, 0.15f, 0), new Vector2(0.29f, 0.2f), new Vector2(0.26f, 0.17f), 0.17f, Swatch.Leather, Swatch.Leather);
            Sash(0.3f, 0.55f, 0.12f, 0.088f, team);
            f.Block(new Vector3(0, 0.3f, -0.17f), new Vector3(0.24f, 0.3f, 0.14f), Swatch.Brass, Swatch.Iron);
            f.Cylinder(new Vector3(0, 0.6f, -0.17f), 0.05f, 0.04f, 0.2f, 7, Swatch.Copper, Swatch.Brass);
            for (float y = 0.64f; y < 0.78f; y += 0.05f)
                f.Cylinder(new Vector3(0, y, -0.17f), 0.068f, 0.068f, 0.016f, 7, Swatch.Brass, Swatch.Brass);
            f.GlowBlob(new Vector3(0, 0.84f, -0.17f), Vector3.one * 0.065f, Swatch.Electric);
            f.GlowBlock(new Vector3(-0.07f, 0.4f, -0.245f), new Vector3(0.04f, 0.1f, 0.01f), Swatch.Electric);
            f.GlowBlock(new Vector3(0.07f, 0.4f, -0.245f), new Vector3(0.04f, 0.1f, 0.01f), Swatch.Electric);
            Bandana(0.57f, 0.076f, dark);
            Arm(-1, new Vector3(-0.17f, 0.53f, 0), new Vector3(-0.15f, 0.36f, 0.07f), 0.066f, Swatch.Leather);
            Arm(1, new Vector3(0.17f, 0.53f, 0), new Vector3(0.18f, 0.47f, 0.25f), 0.066f, Swatch.Leather);
            f.Beam(new Vector3(0.18f, 0.43f, 0.2f), new Vector3(0.2f, 0.62f, 0.44f), 0.032f, Swatch.Copper);
            f.GlowBlob(new Vector3(0.2f, 0.635f, 0.455f), Vector3.one * 0.042f, Swatch.Electric);
            Head(0.59f, 0.66f, 0.08f);
            f.Block(new Vector3(0, 0.67f, 0.065f), new Vector3(0.16f, 0.045f, 0.05f), Swatch.Brass);
            f.Block(new Vector3(-0.04f, 0.675f, 0.09f), new Vector3(0.04f, 0.035f, 0.02f), Swatch.Window);
            f.Block(new Vector3(0.04f, 0.675f, 0.09f), new Vector3(0.04f, 0.035f, 0.02f), Swatch.Window);
            Hat(0.72f, 0.14f, 0.075f, 0.08f, Swatch.Leather, team, false);
            f.To(Limb.Upper);
        }

        static void Builder(Swatch team, Swatch dark)
        {
            // The master builder: a yellow hard hat, denim overalls over a team shirt, a tool belt, a hammer, a plank.
            Legs(0.067f, 0.28f, 0.082f, Swatch.Denim, Swatch.Leather);
            f.Taper(new Vector3(0, 0.27f, 0), new Vector2(0.27f, 0.18f), new Vector2(0.32f, 0.19f), 0.28f, team, team);
            f.Taper(new Vector3(0, 0.26f, 0.005f), new Vector2(0.28f, 0.19f), new Vector2(0.25f, 0.19f), 0.2f, Swatch.Denim, Swatch.Denim);
            f.Beam(new Vector3(-0.08f, 0.45f, 0.09f), new Vector3(-0.1f, 0.55f, 0.06f), 0.032f, Swatch.Denim);
            f.Beam(new Vector3(0.08f, 0.45f, 0.09f), new Vector3(0.1f, 0.55f, 0.06f), 0.032f, Swatch.Denim);
            f.Block(new Vector3(0, 0.28f, 0), new Vector3(0.31f, 0.05f, 0.215f), Swatch.Leather);
            f.Block(new Vector3(-0.14f, 0.21f, 0.06f), new Vector3(0.065f, 0.085f, 0.075f), Swatch.Leather);
            // A plank over the left shoulder.
            f.Beam(new Vector3(-0.12f, 0.5f, -0.26f), new Vector3(-0.12f, 0.63f, 0.24f), 0.05f, Swatch.Plank);
            Bandana(0.56f, 0.08f, dark);
            Arm(-1, new Vector3(-0.18f, 0.52f, 0), new Vector3(-0.15f, 0.58f, 0.08f), 0.07f, team);
            Arm(1, new Vector3(0.18f, 0.52f, 0), new Vector3(0.21f, 0.4f, 0.16f), 0.07f, team);
            f.Beam(new Vector3(0.21f, 0.37f, 0.16f), new Vector3(0.21f, 0.62f, 0.19f), 0.032f, Swatch.Timber);
            f.Block(new Vector3(0.21f, 0.6f, 0.19f), new Vector3(0.055f, 0.065f, 0.15f), Swatch.Iron);
            Head(0.58f, 0.65f, 0.083f);
            f.Blob(new Vector3(0, 0.71f, 0), new Vector3(0.1f, 0.085f, 0.11f), 8, 2, Swatch.HardHat);
            f.Cylinder(new Vector3(0, 0.7f, 0.01f), 0.135f, 0.13f, 0.022f, 10, Swatch.HardHat, Swatch.HardHat);
            f.To(Limb.Upper);
        }

        // ---------------------------------------------------------------- neutral monsters

        static void Quadruped(float hip, float shoulderZ, float hipZ, float halfX, float thick, Swatch leg, Swatch paw)
        {
            Limb[] legs = { Limb.LegBL, Limb.LegBR, Limb.LegFL, Limb.LegFR };
            for (int i = 0; i < 4; i++)
            {
                float x = (i % 2 == 0 ? -1 : 1) * halfX, z = i < 2 ? hipZ : shoulderZ;
                f.To(legs[i], new Vector3(x, hip, z));
                f.Beam(new Vector3(x, 0.02f, z), new Vector3(x, hip, z), thick, leg);
                f.Block(new Vector3(x, 0f, z + thick * 0.2f), new Vector3(thick * 1.2f, 0.035f, thick * 1.5f), paw);
            }
            f.To(Limb.Base);
        }

        static void Coyote()
        {
            // A lean dog of the badlands: four thin legs, a long body, a pointed snout and tall ears, a bushy tail.
            Quadruped(0.21f, 0.14f, -0.14f, 0.05f, 0.036f, Swatch.RockDark, Swatch.RockDark);
            f.Blob(new Vector3(0, 0.25f, 0), new Vector3(0.08f, 0.08f, 0.2f), 7, 4, Swatch.Mesa);
            f.Beam(new Vector3(0, 0.26f, -0.18f), new Vector3(0, 0.17f, -0.36f), 0.05f, Swatch.Mesa);
            f.Blob(new Vector3(0, 0.17f, -0.37f), new Vector3(0.03f, 0.03f, 0.04f), 5, 2, Swatch.MesaLight);
            f.To(Limb.Neck, new Vector3(0f, 0.28f, 0.16f));
            f.Blob(new Vector3(0, 0.33f, 0.21f), new Vector3(0.06f, 0.06f, 0.07f), 6, 3, Swatch.MesaLight);
            f.Taper(new Vector3(0, 0.3f, 0.26f), new Vector2(0.05f, 0.05f), new Vector2(0.02f, 0.02f), 0.07f, Swatch.MesaLight, Swatch.RockDark);
            f.Block(new Vector3(-0.03f, 0.37f, 0.2f), new Vector3(0.022f, 0.06f, 0.022f), Swatch.RockDark);
            f.Block(new Vector3(0.03f, 0.37f, 0.2f), new Vector3(0.022f, 0.06f, 0.022f), Swatch.RockDark);
            f.Block(new Vector3(-0.025f, 0.34f, 0.265f), new Vector3(0.015f, 0.015f, 0.01f), Swatch.FeltBlack);
            f.Block(new Vector3(0.025f, 0.34f, 0.265f), new Vector3(0.015f, 0.015f, 0.01f), Swatch.FeltBlack);
            f.To(Limb.Base);
        }

        static void Grizzly()
        {
            // A heavy bear on all fours: a humped back, a broad head, thick legs, pale claws.
            Quadruped(0.24f, 0.17f, -0.17f, 0.1f, 0.095f, Swatch.HorseDark, Swatch.Canvas);
            f.Blob(new Vector3(0, 0.33f, 0), new Vector3(0.18f, 0.17f, 0.3f), 8, 4, Swatch.Bark);
            f.Blob(new Vector3(0, 0.45f, 0.06f), new Vector3(0.14f, 0.09f, 0.14f), 7, 3, Swatch.Bark);
            f.To(Limb.Neck, new Vector3(0f, 0.38f, 0.22f));
            f.Blob(new Vector3(0, 0.4f, 0.3f), new Vector3(0.1f, 0.09f, 0.1f), 7, 3, Swatch.Bark);
            f.Block(new Vector3(0, 0.36f, 0.38f), new Vector3(0.07f, 0.05f, 0.06f), Swatch.HorseDark);
            f.Blob(new Vector3(-0.06f, 0.49f, 0.28f), Vector3.one * 0.03f, 4, 2, Swatch.HorseDark);
            f.Blob(new Vector3(0.06f, 0.49f, 0.28f), Vector3.one * 0.03f, 4, 2, Swatch.HorseDark);
            f.Block(new Vector3(-0.035f, 0.42f, 0.385f), new Vector3(0.018f, 0.018f, 0.01f), Swatch.FeltBlack);
            f.Block(new Vector3(0.035f, 0.42f, 0.385f), new Vector3(0.018f, 0.018f, 0.01f), Swatch.FeltBlack);
            f.To(Limb.Base);
        }

        static void Thunderbird(Spec s)
        {
            // The boss: a great dark bird standing tall, crested and hook-beaked, wings spread wide with lightning
            // along their edges. The wings are their own parts, so they can beat.
            const float k = 1.8f;
            f.Push(Vector3.zero, 0f, k);
            f.Beam(new Vector3(-0.07f, 0f, 0f), new Vector3(-0.06f, 0.3f, 0f), 0.04f, Swatch.Brass);
            f.Beam(new Vector3(0.07f, 0f, 0f), new Vector3(0.06f, 0.3f, 0f), 0.04f, Swatch.Brass);
            f.Blob(new Vector3(0, 0.5f, 0), new Vector3(0.18f, 0.24f, 0.16f), 8, 4, Swatch.FeltBlack);
            f.Blob(new Vector3(0, 0.56f, 0.08f), new Vector3(0.12f, 0.14f, 0.1f), 7, 3, Swatch.Canvas);
            f.Blob(new Vector3(0, 0.82f, 0.04f), new Vector3(0.1f, 0.1f, 0.1f), 7, 3, Swatch.FeltBlack);
            f.Taper(new Vector3(0, 0.8f, 0.12f), new Vector2(0.05f, 0.05f), new Vector2(0.01f, 0.01f), 0.1f, Swatch.Brass, Swatch.Brass);
            // A crest of three swept-back plumes and a fanned tail.
            for (int i = -1; i <= 1; i++)
                f.Beam(new Vector3(i * 0.03f, 0.88f, 0.02f), new Vector3(i * 0.08f, 1.02f, -0.14f), 0.025f, Swatch.Brass);
            for (int i = -2; i <= 2; i++)
                f.Tri(new Vector3(0, 0.32f, -0.12f), new Vector3(i * 0.09f - 0.04f, 0.18f, -0.42f), new Vector3(i * 0.09f + 0.04f, 0.18f, -0.42f), Swatch.Felt);
            f.Block(new Vector3(0, 0.3f, -0.12f), new Vector3(0.16f, 0.06f, 0.18f), Swatch.FeltBlack);
            f.GlowBlob(new Vector3(-0.04f, 0.85f, 0.1f), Vector3.one * 0.02f, Swatch.Electric);
            f.GlowBlob(new Vector3(0.04f, 0.85f, 0.1f), Vector3.one * 0.02f, Swatch.Electric);
            f.Pop();
            float scale = FigureScale * k;
            for (int side = -1; side <= 1; side += 2)
            {
                // Each wing is built about its shoulder, so the flap turns it from there.
                part.Clear();
                var wingGlow = new MeshKit();
                part.Push(Vector3.zero, 0f, scale);
                wingGlow.Push(Vector3.zero, 0f, scale);
                var tip = new Vector3(side * 0.75f, 0.3f, -0.05f);
                var low = new Vector3(side * 0.5f, -0.28f, -0.05f);
                var mid = new Vector3(side * 0.95f, -0.02f, -0.1f);
                part.Tri(Vector3.zero, tip, low, Swatch.Felt);
                part.Tri(Vector3.zero, low, tip, Swatch.Felt);
                part.Tri(tip, mid, low, Swatch.FeltBlack);
                part.Tri(tip, low, mid, Swatch.FeltBlack);
                wingGlow.Beam(tip, mid, 0.025f, Swatch.Electric);
                wingGlow.Beam(mid, low, 0.025f, Swatch.Electric);
                part.Pop();
                wingGlow.Pop();
                s.Flaps.Add(new FlapPart
                {
                    Mesh = part.ToMesh("Thunderbird wing"), Glow = wingGlow.ToMesh("Thunderbird wing glow"),
                    Pivot = new Vector3(side * 0.12f, 0.66f, 0f) * scale, Side = side,
                });
            }
        }
    }
}
