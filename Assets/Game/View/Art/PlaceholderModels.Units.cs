using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AgeOfVillages.View
{
    public static partial class PlaceholderModels
    {
        // Figures are about a tile tall: exaggerated heads and hats so each type reads from the RTS camera.
        const float FigureScale = 1.25f;

        // People stand in natural proportions: the figures are drawn compact, and these draw them out. Legs about half the
        // height, a small head under a modest hat, a light frame. (Beasts and horses are drawn as they are.)
        const float PeopleScale = 1.06f;

        // How much longer than drawn the legs of this people are: the dwarfish glacians stay short, the orcs heavy.
        static float LegStretch(string race) { return race == "glacian" ? 1.3f : race == "orc" ? 1.5f : race == "" ? 1.65f : 1.7f; }

        /// <summary>
        /// The jointed pieces of a figure. Each is its own mesh built about its joint, so the view can swing it:
        /// Base stays with the figure's root (a horse's barrel, a rider's legs), Upper is the torso from the hips up,
        /// Head, the arms and the legs hang off it, and four-legged figures have four legs and a neck.
        /// </summary>
        public enum Limb { Base, Upper, Head, ArmL, ArmR, LegL, LegR, LegFL, LegFR, LegBL, LegBR, Neck, ShinL, ShinR, ShinFL, ShinFR, ShinBL, ShinBR }

        const int LimbCount = 18;

        // The parent each limb hangs from (Base hangs from the model's Body).
        static readonly Limb[] LimbParent =
        {
            Limb.Base, Limb.Base, Limb.Upper, Limb.Upper, Limb.Upper, Limb.Base, Limb.Base,
            Limb.Base, Limb.Base, Limb.Base, Limb.Base, Limb.Base,
            Limb.LegL, Limb.LegR, Limb.LegFL, Limb.LegFR, Limb.LegBL, Limb.LegBR,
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
            /// <summary>Set while a limb this figure does not have is selected: a rider's walking legs are not drawn.</summary>
            bool Mute;
            Vector3 lift;

            public Fig()
            {
                for (int i = 0; i < LimbCount; i++) { kits[i] = new MeshKit(); glows[i] = new MeshKit(); }
            }

            public float Scale { get { return scale; } }
            /// <summary>How far the figure has been lifted by <see cref="Seat"/>.</summary>
            public float Lift { get { return lift.y; } }

            /// <summary>legs: how much longer than drawn the walking legs are (all above the hip stands higher for it);
            /// headSize: the head and hat against what is drawn.</summary>
            public void Begin(float s, float legs = 1f, float headSize = 1f)
            {
                scale = s;
                legStretch = legs;
                headScale = headSize;
                wrapped = false;
                lift = Vector3.zero;
                Mute = false;
                Whole.Clear(); WholeGlow.Clear();
                Whole.Push(Vector3.zero, 0f, s);
                WholeGlow.Push(Vector3.zero, 0f, s);
                for (int i = 0; i < LimbCount; i++) { Used[i] = false; kits[i].Clear(); glows[i].Clear(); bends[i] = default; Pivot[i] = Vector3.zero; }
                To(Limb.Base, Vector3.zero);
            }

            /// <summary>Draws into this piece from now on; the first call names its pivot (in figure space).</summary>
            public void To(Limb l, Vector3 pivot)
            {
                int i = (int)l;
                Mute = false;
                bool leg = (l == Limb.LegL || l == Limb.LegR) && legStretch != 1f;
                if (leg && lift.y == 0f) lift = new Vector3(0f, pivot.y * (legStretch - 1f), 0f);
                var size = leg ? new Vector3(1f, legStretch, 1f) : Vector3.one * (l == Limb.Head ? headScale : 1f);
                if (!Used[i])
                {
                    Used[i] = true;
                    joint[i] = pivot;
                    Pivot[i] = leg ? Vector3.Scale(pivot, size) : pivot + lift;
                    var local = Matrix4x4.Scale(size * scale) * Matrix4x4.Translate(-pivot);
                    kits[i].Push(local);
                    glows[i].Push(local);
                }
                cur = i;
                // The whole figure gets the same: the piece moved to its joint and sized there. (Never inside a Push.)
                if (wrapped) { Whole.Pop(); WholeGlow.Pop(); }
                wrapped = l != Limb.Base && (lift.y != 0f || size != Vector3.one);
                if (!wrapped) return;
                var place = Matrix4x4.TRS(Pivot[i], Quaternion.identity, size) * Matrix4x4.Translate(-joint[i]);
                Whole.Push(place); WholeGlow.Push(place);
            }

            /// <summary>The limb begun last bends here (a knee, in figure space): what is below follows the shin.</summary>
            public void Bends(Limb shin, Vector3 at, float soft)
            {
                int i = (int)shin;
                bool leg = cur == (int)Limb.LegL || cur == (int)Limb.LegR;
                var size = new Vector3(1f, leg ? legStretch : 1f, 1f);
                var away = Vector3.Scale(at - joint[cur], size);
                bends[cur] = new MeshKit.Bend { Bone = i, At = away * scale, Soft = soft * size.y * scale };
                Used[i] = true;
                Pivot[i] = Pivot[cur] + away;
            }

            readonly MeshKit.Bend[] bends = new MeshKit.Bend[LimbCount];

            /// <summary>The whole figure as one mesh that its limbs bend.</summary>
            public Mesh SkinMesh(string name, bool outlined)
            {
                var pivots = new Vector3[LimbCount];
                for (int i = 0; i < LimbCount; i++) pivots[i] = Pivot[i] * scale;
                return MeshKit.Skinned(name, kits, pivots, bends, pivots, outlined);
            }

            readonly Vector3[] joint = new Vector3[LimbCount];
            float legStretch = 1f, headScale = 1f;
            bool wrapped;

            /// <summary>Back to a piece already begun. One that was never begun swallows what is drawn until the next call.</summary>
            public void To(Limb l)
            {
                if (Used[(int)l]) To(l, Vector3.zero);
                else Mute = true;
            }

            /// <summary>Everything begun from here on sits this much higher: a figure put in the saddle.</summary>
            public void Seat(float up)
            {
                lift = new Vector3(0f, up, 0f);
            }

            MeshKit K { get { return kits[cur]; } }
            MeshKit G { get { return glows[cur]; } }

            public void Push(Matrix4x4 m) { Whole.Push(m); WholeGlow.Push(m); K.Push(m); G.Push(m); }
            public void Push(Vector3 p, float yaw = 0f, float s = 1f) { Push(Matrix4x4.TRS(p, Quaternion.Euler(0f, yaw, 0f), Vector3.one * s)); }
            public void Pop() { Whole.Pop(); WholeGlow.Pop(); K.Pop(); G.Pop(); }

            /// <summary>A smooth surface (see <see cref="MeshKit.Sheet"/>).</summary>
            public void Sheet(Vector3[] p, int cols, int rows, bool wrap, bool flip, Swatch[] bands, float v0 = 0f, float v1 = 1f, float[] v = null)
            {
                if (Mute) return;
                Whole.Smooth(p, cols, rows, wrap, flip, bands, v0, v1, v); K.Smooth(p, cols, rows, wrap, flip, bands, v0, v1, v);
            }

            readonly Vector3[] soft = new Vector3[8];

            // A box with its edges taken off.
            void SoftBox(Vector3 c, Vector2 b, Vector2 t, float h, Swatch s, Swatch top, Vector2 shift)
            {
                for (int i = 0; i < 8; i++)
                {
                    var half = (i < 4 ? b : t) * 0.5f;
                    float x = i % 4 == 1 || i % 4 == 2 ? half.x : -half.x, z = i % 4 >= 2 ? half.y : -half.y;
                    soft[i] = c + new Vector3(x + (i < 4 ? 0f : shift.x), i < 4 ? 0f : h, z + (i < 4 ? 0f : shift.y));
                }
                float bevel = Mathf.Min(0.014f, Mathf.Min(h, Mathf.Min(Mathf.Max(b.x, t.x), Mathf.Max(b.y, t.y))) * 0.28f);
                Whole.SoftHexa(soft, bevel, s, top); K.SoftHexa(soft, bevel, s, top);
            }

            static Vector3[] Ball(Vector3 c, Vector3 r, int cols, int rows)
            {
                var p = new Vector3[cols * rows];
                for (int row = 0; row < rows; row++)
                    for (int i = 0; i < cols; i++)
                    {
                        float b = Mathf.PI * (row / (rows - 1f) - 0.5f), a = i * Mathf.PI * 2f / cols;
                        p[row * cols + i] = c + new Vector3(Mathf.Cos(a) * Mathf.Cos(b) * r.x, Mathf.Sin(b) * r.y, Mathf.Sin(a) * Mathf.Cos(b) * r.z);
                    }
                return p;
            }

            // A turned post or drum, its rims rounded over.
            void Turned(Vector3 c, float r0, float r1, float h, int sides, Swatch s, Swatch cap, bool closed)
            {
                int cols = Detail(Mathf.Max(10, sides * 3 / 2));
                float soften = Mathf.Min(0.016f, Mathf.Min(h * 0.25f, Mathf.Max(r0, r1) * 0.3f));
                int rows = closed ? 6 : 4, at = 0;
                var p = new Vector3[cols * rows]; var bands = new Swatch[rows - 1];
                for (int i = 0; i < bands.Length; i++) bands[i] = closed && i == rows - 2 ? cap : s;
                void Add(float r, float y)
                {
                    for (int i = 0; i < cols; i++) { float a = i * Mathf.PI * 2f / cols; p[at * cols + i] = c + new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r); }
                    at++;
                }
                if (closed) Add(0f, 0f);
                Add(Mathf.Max(0f, r0 - soften * (closed ? 1f : 0.4f)), 0f); Add(r0, soften); Add(r1, h - soften); Add(Mathf.Max(0f, r1 - soften * (closed ? 1f : 0.4f)), h);
                if (closed) Add(0f, h);
                Whole.Smooth(p, cols, rows, true, false, bands, 0.1f, 0.95f); K.Smooth(p, cols, rows, true, false, bands, 0.1f, 0.95f);
            }

            public void Block(Vector3 c, Vector3 size, Swatch s) { if (Mute) return; if (fine) { SoftBox(c, new Vector2(size.x, size.z), new Vector2(size.x, size.z), size.y, s, s, Vector2.zero); return; } Whole.Block(c, size, s); K.Block(c, size, s); }
            public void Block(Vector3 c, Vector3 size, Swatch s, Swatch top) { if (Mute) return; if (fine) { SoftBox(c, new Vector2(size.x, size.z), new Vector2(size.x, size.z), size.y, s, top, Vector2.zero); return; } Whole.Block(c, size, s, top); K.Block(c, size, s, top); }
            public void Taper(Vector3 c, Vector2 b, Vector2 t, float h, Swatch s, Swatch top, Vector2 shift = default)
            {
                if (Mute) return;
                if (fine) { SoftBox(c, b, t, h, s, top, shift); return; }
                Whole.Taper(c, b, t, h, s, top, shift); K.Taper(c, b, t, h, s, top, shift);
            }
            public void Beam(Vector3 a, Vector3 b, float t, Swatch s)
            {
                if (Mute) return;
                if (fine)
                {
                    var axis = b - a; float len = axis.magnitude;
                    if (len < 1e-5f) return;
                    Push(Matrix4x4.TRS(a, Quaternion.FromToRotation(Vector3.up, axis / len), Vector3.one));
                    SoftBox(Vector3.zero, new Vector2(t, t), new Vector2(t, t), len, s, s, Vector2.zero);
                    Pop();
                    return;
                }
                Whole.Beam(a, b, t, s); K.Beam(a, b, t, s); }
            public void Cylinder(Vector3 c, float r0, float r1, float h, int sides, Swatch s, Swatch cap, bool capTop = true)
            {
                if (Mute) return;
                if (fine) { Turned(c, r0, r1, h, sides, s, cap, capTop); return; }
                Whole.Cylinder(c, r0, r1, h, sides, s, cap, capTop); K.Cylinder(c, r0, r1, h, sides, s, cap, capTop);
            }
            public void Blob(Vector3 c, Vector3 r, int sides, int rings, Swatch s)
            {
                if (Mute) return;
                if (fine)
                {
                    bool small = Mathf.Max(r.x, Mathf.Max(r.y, r.z)) < 0.05f;
                    int cols = small ? 7 : Detail(13), rows = small ? 5 : Detail(9);
                    var p = Ball(c, r, cols, rows);
                    Whole.Smooth(p, cols, rows, true, false, One(s), 0.15f, 0.95f); K.Smooth(p, cols, rows, true, false, One(s), 0.15f, 0.95f);
                    return;
                }
                Whole.Blob(c, r, sides, rings, s); K.Blob(c, r, sides, rings, s); }
            public void Ring(Vector3 c, float inner, float outer, int sides, Swatch s) { if (Mute) return; Whole.Ring(c, inner, outer, sides, s); K.Ring(c, inner, outer, sides, s); }
            public void Tri(Vector3 a, Vector3 b, Vector3 c, Swatch s) { if (Mute) return; Whole.Tri(a, b, c, s); K.Tri(a, b, c, s); }
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Swatch s, bool twoSided = false) { if (Mute) return; Whole.Quad(a, b, c, d, s, 0f, 1f, twoSided); K.Quad(a, b, c, d, s, 0f, 1f, twoSided); }
            public void Star(Vector3 c, float r, float depth, Swatch s) { if (Mute) return; PlaceholderModels.Star(Whole, c, r, depth, s); PlaceholderModels.Star(K, c, r, depth, s); }

            public void GlowBlob(Vector3 c, Vector3 r, Swatch s) { if (Mute) return; WholeGlow.Blob(c, r, 6, 3, s); G.Blob(c, r, 6, 3, s); }
            public void GlowBlock(Vector3 c, Vector3 size, Swatch s) { if (Mute) return; WholeGlow.Block(c, size, s); G.Block(c, size, s); }
            /// <summary>A flat glowing pane facing the front, half wide w and half high h.</summary>
            public void GlowPane(Vector3 c, float w, float h, Swatch s)
            {
                if (Mute) return;
                Vector3 a = c + new Vector3(w, -h, 0f), b = c + new Vector3(w, h, 0f), d = c + new Vector3(-w, h, 0f), e = c + new Vector3(-w, -h, 0f);
                WholeGlow.Quad(a, b, d, e, s); G.Quad(a, b, d, e, s);
            }
            /// <summary>A small glowing crystal of eight faces: a spark that costs next to nothing.</summary>
            public void GlowGem(Vector3 c, float r, Swatch s) { if (Mute) return; WholeGlow.Blob(c, Vector3.one * r, 4, 2, s); G.Blob(c, Vector3.one * r, 4, 2, s); }
            /// <summary>The same crystal in plain colour: an eye. The glow material is electric blue whatever the swatch.</summary>
            public void Gem(Vector3 c, float r, Swatch s) { Blob(c, Vector3.one * r, 4, 2, s); }
            public void QuadV(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Swatch s, float v0, float v1) { if (Mute) return; Whole.Quad(a, b, c, d, s, v0, v1); K.Quad(a, b, c, d, s, v0, v1); }
            public void GlowBeam(Vector3 a, Vector3 b, float t, Swatch s) { if (Mute) return; WholeGlow.Beam(a, b, t, s); G.Beam(a, b, t, s); }

            public Mesh PartMesh(int i, string name, bool outlined) { return Used[i] && kits[i].VertexCount > 0 ? kits[i].ToMesh(name, outlined) : null; }
            public Mesh PartGlow(int i, string name) { return Used[i] && glows[i].VertexCount > 0 ? glows[i].ToMesh(name) : null; }
        }

        /// <summary>The jointed pieces of one (figure, owner): a mesh and glow mesh per limb, and each pivot (model units).</summary>
        sealed class RigSpec
        {
            public readonly Mesh[] Body = new Mesh[LimbCount], Glow = new Mesh[LimbCount];
            public readonly Vector3[] Pivot = new Vector3[LimbCount];
            public readonly bool[] Used = new bool[LimbCount];
            /// <summary>The rounded figures: one mesh for the whole body, bent by the limbs.</summary>
            public Mesh Skin;
        }

        static readonly Fig f = new Fig();
        static readonly Dictionary<string, RigSpec> rigSpecs = new Dictionary<string, RigSpec>();

        /// <summary>Whether a figure of this id is drawn at hero scale.</summary>
        static float ScaleOf(string id)
        {
            if (IsHeroId(id)) return PeopleScale * HeroScale;
            return Animal(id) ? FigureScale : PeopleScale;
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
            System.Array.Clear(fallenHats, 0, fallenHats.Length);
            for (int i = 0; i < wagonBed.Length; i++) wagonBed[i] = null; // its driver is one of them
        }

        static bool Animal(string id) { return id == "coyote" || id == "grizzly" || id == "thunderbird" || id == "redghost" || SwampCreature(id); }

        static float RaceScale(string race) { return race == "orc" ? 1.08f : race == "glacian" ? 0.93f : race == "elf" || race == LatticeRace ? 1.03f : race == "hag" ? 0.97f : 1f; }

        /// <summary>The one feature a race's head carries, drawn into the head limb.</summary>
        static void RaceHead(float y, float r)
        {
            switch (raceNow)
            {
                case "orc":
                    // A heavy jaw and two tusks.
                    f.Blob(new Vector3(0, y - r * 0.5f, r * 0.42f), new Vector3(r * 0.72f, r * 0.42f, r * 0.62f), 6, 3, skinNow);
                    Rod(new Vector3(-r * 0.34f, y - r * 0.52f, r * 0.88f), new Vector3(-r * 0.44f, y + r * 0.02f, r * 1.02f), r * 0.24f, r * 0.06f, Swatch.Canvas);
                    Rod(new Vector3(r * 0.34f, y - r * 0.52f, r * 0.88f), new Vector3(r * 0.44f, y + r * 0.02f, r * 1.02f), r * 0.24f, r * 0.06f, Swatch.Canvas);
                    break;
                case "elf":
                    // Long pointed ears swept out past the hat brim, and pale hair down the back.
                    Rod(new Vector3(-r * 0.8f, y - r * 0.1f, 0f), new Vector3(-r * 2.2f, y + r * 0.4f, -r * 0.7f), r * 0.42f, r * 0.04f, skinNow);
                    Rod(new Vector3(r * 0.8f, y - r * 0.1f, 0f), new Vector3(r * 2.2f, y + r * 0.4f, -r * 0.7f), r * 0.42f, r * 0.04f, skinNow);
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

        static Swatch SkinOf(string race) { return race == "orc" ? Swatch.SkinOrc : race == "elf" || race == LatticeRace ? Swatch.SkinElf : race == "glacian" ? Swatch.SkinGlacian : race == "hag" ? Swatch.SkinHag : Swatch.Skin; }

        const float HeroLegStretch = 1.15f, HeroHead = 0.78f, HeroTrim = 0.93f;

        static Spec BuildUnit(string id, int owner)
        {
            if (id == "siegetrain") return SiegeEngine(owner); // pace (View/Pace)
            glow.Clear();
            var s = new Spec();
            // People wear the side's colour as faded cloth; the rings, bars and buildings keep the strong paint.
            var team = Animal(id) ? Swatches.Team(owner) : Swatches.Cloth(owner);
            var dark = Animal(id) ? Swatches.TeamDark(owner) : Swatches.ClothDark(owner);
            var level = LevelKey(id);
            lite = level == ":light" && IsHeroId(id);
            SetFine(IsHeroId(id));
            // The camps' creatures are rounded too on Medium and High (Low keeps their simple shapes), finer than the
            // soldiers, since their bodies are big round barrels and a camp has a handful of them, never hundreds.
            if (Animal(id) && fine) detail = FigureStyle.High ? 0.82f : 0.66f;
            raceNow = Animal(id) ? "" : RaceOf(owner);
            skinNow = SkinOf(raceNow);
            Clothe(raceNow);
            string model = id;
            bool hero = IsHeroId(id);
            id = OnFoot(id);
            mounted = id != model;
            sideNow = team;
            if (fine && hero)
            {
                // A rounded hero dresses in worn, natural cloth; the side's colour is left to the hat band, the
                // neckerchief and the ring.
                team = HeroCloth(OnFoot(id)); dark = Swatch.TimberDark;
            }
            teamNow = team; teamDarkNow = dark;
            if (Animal(id)) f.Begin(ScaleOf(id));
            else if (fine && hero && !mounted)
            {
                // A rounded hero has a grown-up's build: longer legs and a smaller head, the whole a little smaller so
                // that it stands as tall on the map as before.
                f.Begin(ScaleOf(id) * RaceScale(raceNow) * HeroTrim, LegStretch(raceNow) * HeroLegStretch, HeroHead);
            }
            else f.Begin(ScaleOf(id) * RaceScale(raceNow), LegStretch(raceNow), hero ? 0.88f : fine ? 0.7f : 0.8f);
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
                case "redghost": RedGhost(); height = 1.45f * GhostK; break; // the core game's great monster
                // The core game's soldiers: a known figure with what it is for on its back, a wagon and an airship.
                case "medic": Deputy(team, dark); f.Block(new Vector3(0f, 0.5f, -0.17f), new Vector3(0.26f, 0.28f, 0.12f), Swatch.Canvas); f.Block(new Vector3(0f, 0.5f, -0.24f), new Vector3(0.06f, 0.2f, 0.03f), Swatch.BarnRed); f.Block(new Vector3(0f, 0.5f, -0.24f), new Vector3(0.2f, 0.06f, 0.03f), Swatch.BarnRed); height = 0.86f; break;
                case "hawker": Deputy(team, dark); f.Blob(new Vector3(0.2f, 0.78f, 0f), new Vector3(0.06f, 0.09f, 0.11f), 7, 4, Swatch.TimberDark); f.Block(new Vector3(0.2f, 0.8f, -0.02f), new Vector3(0.34f, 0.02f, 0.1f), Swatch.TimberDark); height = 0.95f; break;
                case "ammomule": Rider(team, dark); f.Block(new Vector3(0.2f, 0.52f, -0.2f), new Vector3(0.16f, 0.2f, 0.26f), Swatch.Plank); f.Block(new Vector3(-0.2f, 0.52f, -0.2f), new Vector3(0.16f, 0.2f, 0.26f), Swatch.Plank); height = 1.12f; break;
                case "tonicseller": Gunslinger(team, dark); f.Blob(new Vector3(0f, 0.56f, -0.2f), new Vector3(0.11f, 0.2f, 0.11f), 8, 5, Swatch.Canvas); height = 0.9f; break;
                case "ironwagon":
                    f.Block(new Vector3(0f, 0.42f, 0f), new Vector3(0.62f, 0.4f, 1.05f), Swatch.Iron, team);
                    f.Block(new Vector3(0f, 0.72f, 0.1f), new Vector3(0.36f, 0.22f, 0.5f), Swatch.Iron, dark);
                    f.Block(new Vector3(0f, 0.72f, 0.55f), new Vector3(0.09f, 0.09f, 0.5f), Swatch.TimberDark);
                    for (int w = 0; w < 4; w++) f.Blob(new Vector3(w % 2 == 0 ? 0.36f : -0.36f, 0.2f, w < 2 ? 0.34f : -0.34f), new Vector3(0.06f, 0.2f, 0.2f), 10, 5, Swatch.TimberDark);
                    height = 0.95f; break;
                case "gatlingwagon":
                    f.Block(new Vector3(0f, 0.34f, 0f), new Vector3(0.56f, 0.24f, 0.9f), Swatch.Plank, team);
                    for (int g = -1; g <= 1; g++) f.Block(new Vector3(g * 0.05f, 0.56f, 0.32f), new Vector3(0.035f, 0.035f, 0.5f), Swatch.Iron);
                    f.Block(new Vector3(0f, 0.5f, 0.05f), new Vector3(0.2f, 0.16f, 0.2f), Swatch.Iron);
                    for (int w = 0; w < 4; w++) f.Blob(new Vector3(w % 2 == 0 ? 0.32f : -0.32f, 0.18f, w < 2 ? 0.3f : -0.3f), new Vector3(0.05f, 0.18f, 0.18f), 10, 5, Swatch.TimberDark);
                    height = 0.75f; break;
                case "fieldcannon":
                    f.Block(new Vector3(0f, 0.22f, -0.15f), new Vector3(0.16f, 0.1f, 0.6f), Swatch.TimberDark);
                    f.Block(new Vector3(0f, 0.36f, 0.12f), new Vector3(0.14f, 0.14f, 0.8f), Swatch.Iron);
                    for (int w = -1; w <= 1; w += 2) f.Blob(new Vector3(w * 0.26f, 0.26f, 0.05f), new Vector3(0.05f, 0.26f, 0.26f), 12, 5, Swatch.Timber);
                    height = 0.6f; break;
                case "airship":
                    f.Blob(new Vector3(0f, 2.65f, 0f), new Vector3(0.36f, 0.34f, 0.85f), 12, 8, Swatch.Canvas);
                    f.Blob(new Vector3(0f, 2.65f, 0f), new Vector3(0.375f, 0.355f, 0.16f), 12, 6, team);
                    f.Block(new Vector3(0f, 2.14f, 0.05f), new Vector3(0.24f, 0.16f, 0.5f), Swatch.Plank);
                    f.Block(new Vector3(0f, 2.7f, -0.8f), new Vector3(0.04f, 0.5f, 0.24f), dark);
                    height = 3f; break;
                default: if (!Swamp(id, out height)) { Deputy(team, dark); height = 0.86f; } break; // hazards round: the bayou's creatures
            }
            mounted = false;
            height += f.Lift;
            s.Body = f.Whole.ToMesh(model, hero);
            s.Glow = f.WholeGlow.VertexCount > 0 ? f.WholeGlow.ToMesh(id + " glow") : null;
            s.Footprint = Vector2.one;
            s.Height = height * f.Scale;
            if (id != "thunderbird")
            {
                var rig = new RigSpec();
                for (int i = 0; i < LimbCount; i++)
                {
                    rig.Used[i] = f.Used[i];
                    if (!fine) rig.Body[i] = f.PartMesh(i, model + " " + (Limb)i, hero);
                    rig.Glow[i] = f.PartGlow(i, id + " " + (Limb)i + " glow");
                    rig.Pivot[i] = f.Pivot[i] * f.Scale;
                }
                if (fine) rig.Skin = f.SkinMesh(model + " skin", hero);
                rigSpecs[model + ":" + owner + level] = rig;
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
            id = Figure(id);
            // The graphics level may have changed since the figure was made; either level's pieces fit it.
            string key = id + ":" + owner;
            if (!rigSpecs.TryGetValue(key + LevelKey(id), out var rig) && !rigSpecs.TryGetValue(key, out rig) && !rigSpecs.TryGetValue(key + ":high", out rig) && !rigSpecs.TryGetValue(key + ":light", out rig)) return null;
            if (rig.Skin != null) return RigSkin(go, rig);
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
                    r.sharedMaterial = art.FigureMaterial;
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

        // The rounded figure: limbs without a renderer of their own move one skinned mesh.
        static Transform[] RigSkin(GameObject go, RigSpec rig)
        {
            var parts = go.GetComponent<ModelParts>();
            var art = ViewArt.Require();
            var body = parts.Body;
            body.GetComponent<MeshRenderer>().enabled = false;
            if (parts.Glow != null)
            {
                var baseGlow = rig.Glow[(int)Limb.Base];
                if (baseGlow != null) parts.Glow.GetComponent<MeshFilter>().sharedMesh = baseGlow;
                else parts.Glow.SetActive(false);
            }
            var limbs = new Transform[LimbCount];
            var bones = new Transform[LimbCount];
            limbs[(int)Limb.Base] = body;
            for (int i = 1; i < LimbCount; i++)
            {
                if (!rig.Used[i]) continue;
                int up = (int)LimbParent[i];
                var parent = limbs[up] != null ? limbs[up] : body;
                var t = new GameObject(((Limb)i).ToString()).transform;
                t.SetParent(parent, false);
                t.localPosition = rig.Pivot[i] - (limbs[up] != null ? rig.Pivot[up] : Vector3.zero);
                limbs[i] = t;
                if (rig.Glow[i] != null) NewMeshObject("Glow", t, rig.Glow[i], art.Glow, false);
            }
            for (int i = 0; i < LimbCount; i++) bones[i] = limbs[i] != null ? limbs[i] : body;
            var skin = new GameObject("Skin");
            skin.transform.SetParent(body, false);
            var r = skin.AddComponent<SkinnedMeshRenderer>();
            r.sharedMesh = rig.Skin;
            r.bones = bones;
            r.rootBone = body;
            r.quality = SkinQuality.Bone2;
            r.updateWhenOffscreen = false;
            var box = rig.Skin.bounds;
            box.Expand(box.size.y * 0.5f); // a raised arm, a stride
            r.localBounds = box;
            r.sharedMaterial = art.TravelMaterial;
            r.shadowCastingMode = ShadowCastingMode.On;
            r.receiveShadows = true;
            r.skinnedMotionVectors = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return limbs;
        }

        // ---------------------------------------------------------------- figure pieces (facing +z, figure space)

        static void Legs(float spread, float hip, float thick, Swatch trousers, Swatch boots)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * spread;
                f.To(side < 0 ? Limb.LegL : Limb.LegR, new Vector3(x, hip, 0f));
                if (fine) { FineLeg(side < 0 ? Limb.LegL : Limb.LegR, side < 0 ? Limb.ShinL : Limb.ShinR, x, hip, thick * 1.15f, 0.3f, trousers, boots, boots, false); continue; }
                float boot = hip * 0.24f;
                f.Taper(new Vector3(x, 0f, 0.012f), new Vector2(thick * 1.15f, thick * 1.75f), new Vector2(thick * 1.08f, thick * 1.25f), boot, boots, boots, new Vector2(0f, -0.012f));
                f.Taper(new Vector3(x, boot, 0f), new Vector2(thick, thick), new Vector2(thick * 1.22f, thick * 1.15f), hip - boot + 0.012f, trousers, trousers);
            }
            f.To(Limb.Upper, new Vector3(0f, hip, 0f));
        }

        /// <summary>The head on its neck pivot; Head stays selected for the hat.</summary>
        static void Head(float neck, float y, float r) { SoldierHead(neck, y, r); }

        /// <summary>A standing horse facing +z with its back at about 0.63, in a blanket: the one the riders sit.</summary>
        const float PropHorse = 0.36f;

        static void HorseShape(MeshKit k, Swatch blanket, bool saddled)
        {
            SetFine(true);
            fine = k.Fine; // a horse at a rail is drawn as close as the building it stands at,
            if (fine) detail = PropHorse; // and more coarsely than a ridden one: it stands among a building's triangles
            propHorse = fine;
            f.Begin(1f);
            try { RiggedHorse(blanket, blanket, saddled); }
            finally { propHorse = false; }
            k.Add(f.Whole);
        }

        // ---------------------------------------------------------------- neutral monsters

        static readonly Vector3[] wingSheet = new Vector3[11 * 5];
        static readonly Swatch[] wingBands = { Swatch.FeltBlack, Swatch.FeltBlack, Swatch.Felt, Swatch.Felt };

        // On Medium and High a wing is one curved sheet, cupped under, from the leading edge back to the flight
        // feathers; between each feather's tip and the next the trailing edge is cut in, so the fingers still show.
        static void SmoothWing(Vector3[] edge, Vector3[] tips, Vector3 back, int side)
        {
            const int cols = 11, rows = 5;
            for (int c = 0; c < cols; c++)
            {
                float u = c / (cols - 1f) * (edge.Length - 1);
                int i = Mathf.Min((int)u, edge.Length - 2); float t = u - i;
                var lead = Vector3.Lerp(edge[i], edge[i + 1], t);
                // The trailing edge: the root at the back, then each feather tip, with a notch half way between.
                float w = u - 0.5f; int j = Mathf.Clamp(Mathf.FloorToInt(w), -1, tips.Length - 1);
                Vector3 from = j < 0 ? back : tips[j], to = tips[Mathf.Min(j + 1, tips.Length - 1)];
                float k = Mathf.Clamp01(w - j);
                var trail = Vector3.Lerp(from, to, k);
                float notch = j >= 0 && j < tips.Length - 1 ? Mathf.Sin(k * Mathf.PI) * 0.35f : 0f;
                trail = Vector3.Lerp(trail, lead, notch);
                for (int r = 0; r < rows; r++)
                {
                    float d = r / (rows - 1f);
                    var p = Vector3.Lerp(lead, trail, d);
                    p.y -= Mathf.Sin(d * Mathf.PI) * 0.045f * (1f - c / (cols - 1f) * 0.5f); // cupped under
                    wingSheet[r * cols + c] = p;
                }
            }
            part.Smooth(wingSheet, cols, rows, false, side < 0, wingBands, 0.2f, 0.9f);
            part.Smooth(wingSheet, cols, rows, false, side > 0, wingBands, 0.2f, 0.9f);
        }

        static void Thunderbird(Spec s)
        {
            // The boss: a great dark bird standing tall, crested and hook-beaked, wings spread wide with lightning
            // along their edges. The wings are their own parts, so they can beat.
            const float k = 1.8f;
            f.Push(Vector3.zero, 0f, k);
            for (int side = -1; side <= 1; side += 2)
            {
                // Feathered thighs, scaled shanks, three claws forward.
                Rod(new Vector3(side * 0.08f, 0.4f, -0.02f), new Vector3(side * 0.09f, 0.2f, 0.02f), 0.13f, 0.05f, Swatch.FeltBlack);
                Rod(new Vector3(side * 0.09f, 0.22f, 0.02f), new Vector3(side * 0.09f, 0.02f, -0.02f), 0.035f, 0.03f, Swatch.MesaLight);
                for (int c = -1; c <= 1; c++) Rod(new Vector3(side * 0.09f, 0.03f, -0.02f), new Vector3(side * 0.09f + c * 0.06f, 0.01f, 0.13f), 0.03f, 0.008f, Swatch.FeltBlack);
            }
            // The body leans forward from a broad tail to the shoulders; a pale ruff at the throat.
            Loft(new[] { new Vector3(0f, 0.34f, -0.2f), new Vector3(0f, 0.42f, -0.06f), new Vector3(0f, 0.58f, 0.03f), new Vector3(0f, 0.74f, 0.07f) },
                new[] { new Vector2(0.06f, 0.05f), new Vector2(0.15f, 0.15f), new Vector2(0.185f, 0.15f), new Vector2(0.09f, 0.085f) }, 8, new[] { Swatch.FeltBlack, Swatch.Felt, Swatch.FeltBlack });
            f.Blob(new Vector3(0, 0.68f, 0.1f), new Vector3(0.115f, 0.09f, 0.1f), 7, 3, Swatch.Canvas);
            f.Blob(new Vector3(0, 0.83f, 0.1f), new Vector3(0.09f, 0.085f, 0.11f), 7, 4, Swatch.FeltBlack);
            // A heavy hooked beak.
            Rod(new Vector3(0f, 0.83f, 0.17f), new Vector3(0f, 0.815f, 0.29f), 0.085f, 0.055f, Swatch.MesaLight);
            Rod(new Vector3(0f, 0.835f, 0.28f), new Vector3(0f, 0.74f, 0.31f), 0.055f, 0.008f, Swatch.Canvas);
            // A crest of three swept-back plumes and a fanned tail, seen from above and below.
            for (int i = -1; i <= 1; i++)
            {
                var root = new Vector3(i * 0.03f, 0.89f, 0.07f); var plume = new Vector3(i * 0.1f, 1.06f - Mathf.Abs(i) * 0.03f, -0.16f);
                var wide = Vector3.Lerp(root, plume, 0.6f) + new Vector3(0f, 0.045f, 0.02f);
                if (fine) { Tube(new[] { root, wide, plume }, new[] { 0.03f, 0.026f, 0.004f }, 6, One(Swatch.Leather), 2); continue; }
                f.Tri(root, wide, plume, Swatch.Leather); f.Tri(root, plume, wide, Swatch.Leather);
            }
            for (int i = -2; i <= 2; i++)
            {
                var root = new Vector3(i * 0.02f, 0.42f, -0.14f); var l = new Vector3(i * 0.11f - 0.055f, 0.3f - Mathf.Abs(i) * 0.02f, -0.56f + Mathf.Abs(i) * 0.04f); var r = l + new Vector3(0.11f, 0f, 0f); var tip = (l + r) * 0.5f + new Vector3(i * 0.015f, -0.03f, -0.1f);
                var shade = i % 2 == 0 ? Swatch.Felt : Swatch.FeltBlack;
                f.Tri(root, l, r, shade); f.Tri(root, r, l, shade);
                f.Tri(l, tip, r, Swatch.Canvas); f.Tri(r, tip, l, Swatch.Canvas);
            }
            f.GlowGem(new Vector3(-0.06f, 0.86f, 0.17f), 0.026f, Swatch.Electric);
            f.GlowGem(new Vector3(0.06f, 0.86f, 0.17f), 0.026f, Swatch.Electric);
            f.Pop();
            float scale = FigureScale * k;
            for (int side = -1; side <= 1; side += 2)
            {
                // Each wing is built about its shoulder, so the flap turns it from there.
                part.Clear();
                var wingGlow = new MeshKit();
                part.Push(Vector3.zero, 0f, scale);
                wingGlow.Push(Vector3.zero, 0f, scale);
                // Five broad feathers hang off the leading edge and sweep back, so the wing is wide from above too.
                Vector3[] edge = { Vector3.zero, new Vector3(side * 0.3f, 0.2f, 0.02f), new Vector3(side * 0.58f, 0.3f, 0f), new Vector3(side * 0.82f, 0.27f, -0.04f), new Vector3(side * 1.0f, 0.16f, -0.1f), new Vector3(side * 1.1f, 0.02f, -0.16f) };
                Vector3[] tips = { new Vector3(side * 0.12f, -0.2f, -0.2f), new Vector3(side * 0.36f, -0.27f, -0.32f), new Vector3(side * 0.62f, -0.28f, -0.38f), new Vector3(side * 0.88f, -0.22f, -0.38f), new Vector3(side * 1.1f, -0.16f, -0.34f) };
                // The wing's root runs along the back, so it does not hang from a point.
                var back = new Vector3(side * -0.02f, -0.12f, -0.2f);
                if (fine) SmoothWing(edge, tips, back, side);
                else part.Tri(edge[0], tips[0], back, Swatch.FeltBlack);
                if (!fine) part.Tri(tips[0], edge[0], back, Swatch.FeltBlack);
                for (int i = 0; i < tips.Length; i++)
                {
                    var shade = i % 2 == 0 ? Swatch.Felt : Swatch.FeltBlack;
                    if (fine) { if (i > 0) wingGlow.Beam(edge[i], edge[i + 1], 0.028f, Swatch.Electric); continue; }
                    part.Tri(edge[i], edge[i + 1], tips[i], shade);
                    part.Tri(edge[i + 1], edge[i], tips[i], shade);
                    if (i > 0)
                    {
                        // The dark webbing between one feather and the next.
                        var mid = Vector3.Lerp(tips[i - 1], tips[i], 0.5f) + new Vector3(0f, 0.16f, 0.1f);
                        part.Tri(edge[i], tips[i - 1], mid, Swatch.FeltBlack); part.Tri(tips[i - 1], edge[i], mid, Swatch.FeltBlack);
                        part.Tri(edge[i], mid, tips[i], Swatch.FeltBlack); part.Tri(mid, edge[i], tips[i], Swatch.FeltBlack);
                        wingGlow.Beam(edge[i], edge[i + 1], 0.028f, Swatch.Electric);
                    }
                }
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
