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

        static readonly TownLook[] TownLooks =
        {
            // Humans
            new TownLook { Id = "ironroofs", Paint = LookPaint(), Roof = IronRoof, Dress = IronDress },
            new TownLook { Id = "redbarns", Paint = LookPaint(), Roof = BarnRoof, Dress = BarnDress },
            new TownLook { Id = "stripedcanvas", Paint = LookPaint(), Roof = TentRoof, Dress = TentDress },
            // Orcs
            new TownLook { Id = "spikedhides", Paint = LookPaint(), Roof = SpikedRoof, Dress = SpikedDress },
            new TownLook { Id = "scrapplate", Paint = LookPaint(), Roof = ScrapRoof, Dress = ScrapDress },
            new TownLook { Id = "hidetents", Paint = LookPaint(), Roof = HideRoof, Dress = HideDress },
            // Elves
            new TownLook { Id = "livingwood", Paint = LookPaint(), Roof = LivingRoof, Dress = LivingDress },
            new TownLook { Id = "silverleaf", Paint = LookPaint(), Roof = SilverRoof, Dress = SilverDress },
            new TownLook { Id = "leafsails", Paint = LookPaint(), Roof = SailRoof, Dress = SailDress },
            // Glacians
            new TownLook { Id = "icegate", Paint = LookPaint(walls: Swatch.IceDark, roofs: Swatch.SkinGlacian, trim: Swatch.IceStone, timber: Swatch.IceDark), Roof = IceGateRoof, Dress = IceGateDress },
            new TownLook { Id = "rimewall", Paint = LookPaint(walls: Swatch.IceStone, roofs: Swatch.Snow, trim: Swatch.SkinGlacian, paint: Swatch.IceStone), Roof = RimeRoof, Dress = RimeDress },
            new TownLook { Id = "snowdrift", Paint = LookPaint(walls: Swatch.Timber, roofs: Swatch.Snow, trim: Swatch.TimberDark, paint: Swatch.Snow, boards: Swatch.Weathered, timber: Swatch.TimberDark), Roof = DriftRoof, Dress = DriftDress },
            // Ancient Elves
            new TownLook { Id = "stormcopper", Paint = LookPaint(walls: Swatch.Birch, roofs: Swatch.Copper, trim: Swatch.Copper, paint: Swatch.Snow), Roof = StormRoof, Dress = StormDress },
            new TownLook { Id = "glassgrid", Paint = LookPaint(walls: Swatch.Snow, roofs: Swatch.SkinGlacian, trim: Swatch.GoldFleck, paint: Swatch.GoldFleck), Roof = GlassRoof, Dress = GlassDress },
            new TownLook { Id = "lanternarch", Paint = LookPaint(walls: Swatch.Snow, roofs: Swatch.Lapis, trim: Swatch.IceStone, paint: Swatch.Lapis), Roof = LanternRoof, Dress = LanternDress },
            // Hags
            new TownLook { Id = "kettlesmoke", Paint = LookPaint(walls: Swatch.TimberDark, roofs: Swatch.Iron, trim: Swatch.FeltBlack, paint: Swatch.Juniper), Roof = KettleRoof, Dress = KettleDress },
            new TownLook { Id = "crookedthatch", Paint = LookPaint(walls: Swatch.Duster, roofs: Swatch.Hay, trim: Swatch.Bark, paint: Swatch.Bark), Roof = ThatchRoof, Dress = ThatchDress },
            new TownLook { Id = "nightstalls", Paint = LookPaint(walls: Swatch.Bark, roofs: Swatch.HagShawl, trim: Swatch.TimberDark, paint: Swatch.HagShawl, cloth: Swatch.HagShawl), Roof = StallRoof, Dress = StallDress },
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
        /// with its front towards -z. Nothing may reach further than 0.15 past the plot (0.3 at the front).</summary>
        sealed class LookSite
        {
            public Spec S;
            public string Id;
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
                case "gunworks": case "foundry": case "meetinghouse": case "monastery":
                case "chapel": case "telegraph": case "stagecoach": case "clocktower": case "powderhouse": case "apothecary": // the models those are drawn as (LandView.Look)
                    return LookKind.Soldier;
                case "house": return LookKind.House;
                case "farm": case "windmill": case "outpost": case "guardpost": case "picket": case "lightningrod": case "brazier": case "gallerymouth":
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
            lookNow.Roof(new LookRoof { X = (alongX ? w : d) * 0.5f, Z = (alongX ? d : w) * 0.5f, Rise = rise, Over = over, Gable = gable, Seed = seed, ToStreet = !alongX });
            body.Pop();
            body.Remap = paint;
            return true;
        }

        // Called last of all, in the building's final proportions.
        static void DressByLook(Spec s, string id, int owner, Vector2 fp, string race, ref float h)
        {
            var look = lookNow;
            lookNow = null; // what the dress builds with the shared pieces is not roofed again
            if (look == null) return;
            var at = new LookSite
            {
                S = s, Id = id, Kind = KindOf(id), Level = BoardLevelOf(owner, id), Team = Swatches.Team(owner),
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
            look.Dress(at);
            h = Mathf.Min(Mathf.Max(h, at.Top), h * 1.35f);
        }
    }
}
