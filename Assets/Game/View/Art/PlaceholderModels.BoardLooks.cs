using UnityEngine;

namespace AgeOfVillages.View
{
    // The core game's build board (owner, 24 Dec): a town's build shows on its buildings, at a glance from the play camera.
    // TownLooks below is the whole list: one row per look, its code in one file per race (LooksHuman, LooksOrc, LooksElf...).
    // A row is what the shared shapes are painted in, what draws every gable and barn roof, and what stands on and round a
    // finished building. A look takes the place of the people's own crown (orc horns, elf spire). It is all baked into the
    // one cached body mesh: no objects (but smoke), materials or draw calls. No build, or a look not in the list: the plain town.
    public static partial class PlaceholderModels
    {
        sealed class TownLook
        {
            public string Id;
            public Swatch?[] Paint;
            public RoofMaker Roof;
            public DressMaker Dress;
        }

        delegate void RoofMaker(in LookRoof r);
        delegate void DressMaker(LookSite at);

        static TownLook[] TownLooks = // not readonly: Unity's clean-up between plays gives up on the whole view otherwise
        {
            // Humans
            new TownLook { Id = "ironroofs", Paint = LookPaint(walls: Swatch.Brick, roofs: Swatch.BlackIron, trim: Swatch.BlackIron, paint: Swatch.Brass, timber: Swatch.Brick), Roof = IronRoof, Dress = IronDress },
            new TownLook { Id = "redbarns", Paint = LookPaint(walls: Swatch.RanchRed, roofs: Swatch.RanchRed, trim: Swatch.Whitewash, paint: Swatch.Whitewash, timber: Swatch.RanchRed), Roof = BarnRoof, Dress = BarnDress },
            new TownLook { Id = "stripedcanvas", Paint = LookPaint(walls: Swatch.Whitewash, roofs: Swatch.PlumCanvas, trim: Swatch.PlumCanvas, paint: Swatch.Hay, timber: Swatch.Ochre), Roof = TentRoof, Dress = TentDress },
            // Orcs
            new TownLook { Id = "spikedhides", Paint = LookPaint(walls: Swatch.Timber, roofs: Swatch.HorseDark, trim: Swatch.TimberDark, paint: Swatch.RanchRed, boards: Swatch.Timber), Roof = SpikedRoof, Dress = SpikedDress },
            new TownLook { Id = "scrapplate", Paint = LookPaint(walls: Swatch.Tin, roofs: Swatch.Tin, trim: Swatch.BlackIron, paint: Swatch.Copper, boards: Swatch.Weathered, timber: Swatch.Mesa), Roof = ScrapRoof, Dress = ScrapDress },
            new TownLook { Id = "hidetents", Paint = LookPaint(walls: Swatch.Duster, roofs: Swatch.Leather, trim: Swatch.Timber, paint: Swatch.Brick, boards: Swatch.Plank, timber: Swatch.Duster, cloth: Swatch.Shirt), Roof = HideRoof, Dress = HideDress },
            // Elves
            new TownLook { Id = "livingwood", Paint = LookPaint(walls: Swatch.Bark, roofs: Swatch.Crop, trim: Swatch.TimberDark, paint: Swatch.Juniper, boards: Swatch.Timber, timber: Swatch.Bark, stone: Swatch.RockDark), Roof = LivingRoof, Dress = LivingDress },
            new TownLook { Id = "silverleaf", Paint = LookPaint(walls: Swatch.Birch, roofs: Swatch.IceStone, trim: Swatch.IceDark, paint: Swatch.Brass, boards: Swatch.Birch, timber: Swatch.Birch, stone: Swatch.IceStone, brick: Swatch.IceStone), Roof = SilverRoof, Dress = SilverDress },
            new TownLook { Id = "leafsails", Paint = LookPaint(walls: Swatch.Birch, roofs: Swatch.Hay, trim: Swatch.Timber, paint: Swatch.Crop, boards: Swatch.Plank, timber: Swatch.Birch), Roof = SailRoof, Dress = SailDress },
            // Glacians
            new TownLook { Id = "icegate", Paint = LookPaint(walls: Swatch.IceDark, roofs: Swatch.SkinGlacian, trim: Swatch.IceStone, timber: Swatch.IceDark, stone: Swatch.IceStone, brick: Swatch.IceStone), Roof = IceGateRoof, Dress = IceGateDress },
            new TownLook { Id = "rimewall", Paint = LookPaint(walls: Swatch.IceStone, roofs: Swatch.Snow, trim: Swatch.SkinGlacian, paint: Swatch.IceStone, stone: Swatch.IceStone, brick: Swatch.IceStone), Roof = RimeRoof, Dress = RimeDress },
            new TownLook { Id = "snowdrift", Paint = LookPaint(walls: Swatch.Timber, roofs: Swatch.Snow, trim: Swatch.TimberDark, paint: Swatch.Snow, boards: Swatch.Weathered, timber: Swatch.TimberDark, stone: Swatch.IceStone, brick: Swatch.IceStone), Roof = DriftRoof, Dress = DriftDress },
            // Ancient Elves
            new TownLook { Id = "stormcopper", Paint = LookPaint(walls: Swatch.Birch, roofs: Swatch.Copper, trim: Swatch.Copper, paint: Swatch.Snow), Roof = StormRoof, Dress = StormDress },
            new TownLook { Id = "glassgrid", Paint = LookPaint(walls: Swatch.Snow, roofs: Swatch.SkinGlacian, trim: Swatch.GoldFleck, paint: Swatch.GoldFleck), Roof = GlassRoof, Dress = GlassDress },
            new TownLook { Id = "lanternarch", Paint = LookPaint(walls: Swatch.Snow, roofs: Swatch.Lapis, trim: Swatch.IceStone, paint: Swatch.Lapis), Roof = LanternRoof, Dress = LanternDress },
            // Hags
            new TownLook { Id = "kettlesmoke", Paint = LookPaint(walls: Swatch.Iron, roofs: Swatch.Iron, trim: Swatch.FeltBlack, paint: Swatch.Copper, brick: Swatch.Iron), Roof = KettleRoof, Dress = KettleDress },
            new TownLook { Id = "crookedthatch", Paint = LookPaint(walls: Swatch.Duster, roofs: Swatch.Hay, trim: Swatch.Bark, paint: Swatch.Bark), Roof = ThatchRoof, Dress = ThatchDress },
            new TownLook { Id = "nightstalls", Paint = LookPaint(walls: Swatch.Bark, roofs: Swatch.BogWater, trim: Swatch.TimberDark, paint: Swatch.Hay, cloth: Swatch.BogWater), Roof = StallRoof, Dress = StallDress },
        };

        /// <summary>
        /// A gable a look is asked to roof. While a RoofMaker runs, the kit stands at the middle of the wall tops with the
        /// ridge along x and the slopes falling to -z and +z, and repaints nothing (say the swatch you mean).
        /// </summary>
        struct LookRoof
        {
            /// <summary>Half the ridge's length and half the depth over the walls; how high the ridge stands; the overhang.</summary>
            public float X, Z, Rise, Over;
            /// <summary>What the gable ends are boarded in, already repainted.</summary>
            public Swatch Gable;
            public int Seed;
            /// <summary>The ridge runs to the street: +x is the front end. Otherwise -z is the street side.</summary>
            public bool ToStreet;
            /// <summary>Too small for ornament (a dormer, a wing).</summary>
            public bool Small { get { return X < 0.45f || Z < 0.4f; } }
        }

        enum LookKind { Hall, Soldier, House, Plain, Tower, Field }

        /// <summary>The finished building a DressMaker dresses, in its last proportions, standing on the ground at the origin
        /// with its front towards -z. Nothing may reach further than 0.3 past the plot.</summary>
        sealed class LookSite
        {
            public Spec S;
            public LookKind Kind;
            /// <summary>1 village, 2 Town, 3 Boomtown (halls by their own model, soldier buildings by the town's; else 1).</summary>
            public int Level;
            public Swatch Team;
            /// <summary>Half the plot, and the building's height (raise it when the dress stands over it).</summary>
            public float Hx, Hz, Top;
            /// <summary>The biggest roof a look drew on it: its middle at the wall tops, its half sizes with the overhang
            /// (along x and z), and its ridge's height over the ground.</summary>
            public bool Roofed, AlongX;
            public Vector3 Eave;
            public float RoofX, RoofZ, Ridge;
            public bool Big { get { return Kind == LookKind.Hall || Kind == LookKind.Soldier; } }
            /// <summary>A hall from Town on, a soldier building in Boomtown: it gets the look's second great piece.</summary>
            public bool Grand { get { return Kind == LookKind.Hall ? Level > 1 : Level > 2; } }
            /// <summary>How high the roof stands (not its flags and towers): what stacks, masts and trees are measured by.</summary>
            public float Roofline { get { return Roofed ? Ridge : Top * 0.8f; } }
            /// <summary>Whether a spot on the ground is free of the building (up to a hand's height).</summary>
            public bool Free(float x, float z) { return body.HeightAt(x, z) < 0.22f; }
            /// <summary>A free spot at a back corner, else the back corner left; for stacks, masts and trunks.</summary>
            public Vector3 Back(float inset, float sideways = 1f)
            {
                float x = (Hx - inset) * sideways, z = Hz - inset;
                return body.HeightAt(x, z) <= body.HeightAt(-x, z) + 0.05f ? new Vector3(x, 0f, z) : new Vector3(-x, 0f, z);
            }
        }

        // ---------------------------------------------------------------- who wears what

        static readonly string[] boardLooks = new string[8];
        static readonly int[] boardLevels = new int[8];

        /// <summary>The build board's look for this owner's buildings (null for none), and how far the town has grown
        /// (1 to 3). Models made from now on wear it; the views ask for new ones (BuildingViews).</summary>
        public static void SetBoardLook(int owner, string look, int level = 1)
        {
            if (owner < 0 || owner >= boardLooks.Length) return;
            boardLooks[owner] = LookNamed(look) != null ? look : null;
            boardLevels[owner] = Mathf.Clamp(level, 1, 3);
        }

        public static string BoardLookOf(int owner) { return owner >= 0 && owner < boardLooks.Length ? boardLooks[owner] : null; }

        /// <summary>Which of its three dresses this building wears: more on a hall and on soldier buildings as the town grows.</summary>
        public static int BoardLevelOf(int owner, string id)
        {
            if (BoardLookOf(owner) == null) return 1;
            var kind = KindOf(id);
            return kind == LookKind.Hall ? HallTierOf(id) : kind == LookKind.Soldier ? boardLevels[owner] : 1;
        }

        static TownLook LookNamed(string look)
        {
            foreach (var l in TownLooks) if (l.Id == look) return l;
            return null;
        }

        /// <summary>A look's roofs, walls and paint, for the strip on its build's card; tin for a look not in the list.</summary>
        public static Color[] LookColours(string look)
        {
            var row = LookNamed(look);
            if (row == null) return new[] { Palette.Tin };
            Color Of(Swatch s) { return Swatches.ColorOf(row.Paint[(int)s] ?? s); }
            return new[] { Of(Swatch.Tin), Of(Swatch.Weathered), Of(Swatch.Paint) };
        }

        // Walls and gates meet their neighbours edge to edge, and keep the town's plain look.
        static bool BoardLooks(string id) { return id != "wall" && id != "gate" && id != "latticespire"; }

        static LookKind KindOf(string id)
        {
            if (HallTierOf(id) > 0) return LookKind.Hall;
            if (id.EndsWith("tower", System.StringComparison.Ordinal) && id != "clocktower") return LookKind.Tower; // its gun turns
            switch (id)
            {
                case "sheriff": case "range": case "stable": case "teslaworkshop":
                case "church": case "hawkhouse": case "wagonworks": case "skydock": case "cartridgeworks": case "tonicshop":
                case "gunworks": case "foundry": case "meetinghouse": case "brawlpit": case "riflelodge":
                    return LookKind.Soldier;
                case "house": return LookKind.House;
                case "farm": case "windmill": case "timbermill": case "oremill": case "stonecutter": case "outpost": case "guardpost": case "picket": case "lightningrod": case "brazier": case "gallerymouth":
                case "waterwagon": case "ammocrate": case "hitchingpost": case "scrappost": case "switchhouse": case MineSpentId: case LumberSpentId: case FieldId:
                    return LookKind.Field;
                default: return LookKind.Plain;
            }
        }

        // The cache key's look part: empty without a build, so those keys (and meshes) are the ones from before.
        static string BoardLookKey(int owner, string id)
        {
            var look = BoardLooks(id) ? BoardLookOf(owner) : null;
            if (look == null) return "";
            int level = KindOf(id) == LookKind.Soldier ? boardLevels[owner] : 1;
            return level > 1 ? ":" + look + level : ":" + look;
        }

        // ---------------------------------------------------------------- while a model is built

        // The look of the building being built now (null for none), and the biggest roof it drew on it.
        static TownLook lookNow;
        static Vector3 lookEave;
        static float lookX, lookZ, lookRidge;
        static bool lookAlongX;

        // Called first of all: the look that applies, and its paint over the people's.
        static void BeginLook(string id, int owner, string skin)
        {
            lookNow = skin != null && BoardLooks(id) ? LookNamed(BoardLookOf(owner)) : null;
            lookX = lookZ = lookRidge = 0f;
            if (lookNow == null) return;
            var map = new Swatch[Swatches.Count];
            for (int i = 0; i < map.Length; i++) map[i] = lookNow.Paint[i] ?? (body.Remap != null ? body.Remap[i] : (Swatch)i);
            body.Remap = map;
        }

        /// <summary>Which swatch the shape's own are painted in. Roofs covers tin, shingle and shakes; walls every body colour.</summary>
        static Swatch?[] LookPaint(Swatch? walls = null, Swatch? roofs = null, Swatch? trim = null, Swatch? paint = null, Swatch? boards = null,
            Swatch? timber = null, Swatch? stone = null, Swatch? brick = null, Swatch? cloth = null)
        {
            var map = new Swatch?[Swatches.Count];
            void Set(Swatch from, Swatch? to) { if (to.HasValue) map[(int)from] = to; }
            Set(Swatch.Weathered, walls); Set(Swatch.Adobe, walls);
            for (var c = Swatch.BarnRed; c <= Swatch.Sage; c++) Set(c, walls);
            Set(Swatch.Tin, roofs); Set(Swatch.Shingle, roofs); Set(Swatch.Cedar, roofs);
            Set(Swatch.TimberDark, trim); Set(Swatch.Paint, paint); Set(Swatch.Plank, boards); Set(Swatch.Timber, timber);
            Set(Swatch.Stone, stone); Set(Swatch.Brick, brick); Set(Swatch.Canvas, cloth);
            return map;
        }

        // Every gable and barn roof comes by here first. False: draw the plain one.
        static bool RoofByLook(Vector3 eave, float w, float d, float rise, float over, Swatch gable, bool alongX, int seed)
        {
            if (lookNow == null) return false;
            float x = w * 0.5f + over, z = d * 0.5f + over;
            if (x * z > lookX * lookZ) { lookEave = eave; lookX = x; lookZ = z; lookRidge = eave.y + rise; lookAlongX = alongX; }
            var paint = body.Remap;
            if (paint != null) gable = paint[(int)gable];
            body.Remap = null;
            body.Push(Matrix4x4.TRS(eave, alongX ? Quaternion.identity : Quaternion.Euler(0, 90, 0), Vector3.one));
            var look = lookNow;
            lookNow = null; // a barn look may ask for the shared barn roof
            look.Roof(new LookRoof { X = (alongX ? w : d) * 0.5f, Z = (alongX ? d : w) * 0.5f, Rise = rise, Over = over, Gable = gable, Seed = seed, ToStreet = !alongX });
            lookNow = look;
            body.Pop();
            body.Remap = paint;
            return true;
        }

        /// <summary>Closes both ends of a roof under the curve y (t from -1 at one eave to 1 at the other).</summary>
        static void Ends(in LookRoof r, System.Func<float, float> y)
        {
            const int n = 10;
            float over = r.Z / (r.Z + r.Over);
            for (int i = 0; i < n; i++)
            {
                float t0 = i * 2f / n - 1f, t1 = Mathf.Min(1f, (i + 1) * 2f / n - 1f), y0 = Mathf.Max(0f, y(t0 * over)), y1 = Mathf.Max(0f, y(t1 * over));
                body.Quad(new Vector3(r.X, 0, t0 * r.Z), new Vector3(r.X, y0, t0 * r.Z), new Vector3(r.X, y1, t1 * r.Z), new Vector3(r.X, 0, t1 * r.Z), r.Gable);
                body.Quad(new Vector3(-r.X, 0, t1 * r.Z), new Vector3(-r.X, y1, t1 * r.Z), new Vector3(-r.X, y0, t0 * r.Z), new Vector3(-r.X, 0, t0 * r.Z), r.Gable);
            }
        }

        // Where the edge of a round-cornered tent over a plot of half sizes hx and hz runs, u once round it.
        static Vector3 TentEdge(float u, float hx, float hz)
        {
            float a = u * Mathf.PI * 2f, c = Mathf.Cos(a), s = Mathf.Sin(a), m = Mathf.Lerp(1f, 1f / Mathf.Max(Mathf.Abs(c), Mathf.Abs(s)), 0.85f);
            return new Vector3(c * m * hx, 0f, s * m * hz);
        }

        /// <summary>A tent: from one point high over at down to a round-cornered edge. The higher the power, the deeper its sides hang.</summary>
        static void Tent(Vector3 at, float hx, float hz, float high, float power, int cloths, System.Func<int, Swatch> paint)
        {
            body.Drape((u, v) => at + TentEdge(u, hx, hz) * v + Vector3.up * (high * Mathf.Pow(1f - v, power) - 0.02f), cloths, body.Fine ? 6 : 4, paint, Vector3.up);
        }

        /// <summary>A round bent thing from r0 thick to r1: a tusk, a branch, a root, a crooked pipe. path runs from 0 to 1.</summary>
        static void Tube(System.Func<float, Vector3> path, float r0, float r1, Swatch s)
        {
            var chord = path(1f) - path(0f);
            var a = Vector3.Cross(chord, Mathf.Abs(chord.y) > 0.7f * chord.magnitude ? Vector3.forward : Vector3.up).normalized; var b = Vector3.Cross(chord, a).normalized;
            body.Drape((u, v) => path(v) + (a * Mathf.Cos(u * Mathf.PI * 2f) + b * Mathf.Sin(u * Mathf.PI * 2f)) * Mathf.Lerp(r0, r1, v), body.Fine ? 9 : 5, body.Fine ? 7 : 4, c => s, -a);
        }

        /// <summary>The side's colour on a pole, baked in: a hanging banner with its crest.</summary>
        static void BannerPole(LookSite at, Vector3 foot, float tall, Swatch pole)
        {
            body.Cylinder(foot, 0.035f, 0.03f, tall, 6, pole, pole);
            Banner(foot + new Vector3(0f, tall - 0.06f, -0.05f), 0.3f, Mathf.Min(0.62f, tall * 0.55f), at.Team);
        }

        // Called last of all, in the building's final proportions.
        static void DressByLook(Spec s, string id, int owner, Vector2 fp, string race, ref float h)
        {
            var look = lookNow;
            lookNow = null; // what the dress builds with the shared pieces is not roofed again
            if (look == null) return;
            var at = new LookSite
            {
                S = s, Kind = KindOf(id), Level = BoardLevelOf(owner, id), Team = Swatches.Team(owner),
                Hx = fp.x * 0.5f, Hz = fp.y * 0.5f, Top = h, Roofed = lookX > 0f, AlongX = lookAlongX,
                Eave = lookEave, RoofX = lookX, RoofZ = lookZ, Ridge = lookRidge,
            };
            if (at.Roofed && !string.IsNullOrEmpty(race))
            {
                // The people's proportions moved the walls: the roof went with them.
                at.Ridge = WarpPoint(new Vector3(lookEave.x, lookRidge, lookEave.z)).y;
                var k = WarpPoint(new Vector3(1f, lookEave.y, 1f));
                at.Eave = WarpPoint(lookEave); at.RoofX *= k.x; at.RoofZ *= k.z;
            }
            if (race == "hag") HagStand(fp, 1f, HagStilts(warpHeight)); // their houses are lifted off the ground whatever they wear
            if (race == "elf") { at.Hx *= 0.9f; at.Hz *= 0.9f; } // an elf building is slimmer than its plot
            look.Dress(at);
            h = Mathf.Min(Mathf.Max(h, at.Top), h * 1.35f);
        }
    }
}
