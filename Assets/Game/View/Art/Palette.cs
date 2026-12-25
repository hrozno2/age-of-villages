using AgeOfVillages.Sim;
using UnityEngine;
using Terrain = AgeOfVillages.Sim.Terrain;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The art bible, and the one source of every colour the view draws.
    /// Style: stylised low-poly Wild West frontier town; faceted shapes, gradient-shaded swatches, no outlines.
    /// Palette: dusty earth, sun-bleached and weathered timber, brass and canvas. The only saturated accents are the
    /// two team colours and electric blue for anything powered.
    /// Mood: warm, low late-afternoon sun from the west; dusty blue sky bounce keeps shadow sides alive.
    /// </summary>
    public static class Palette
    {
        // Ground
        public static readonly Color DirtDust = Hex(0xB89A72);
        public static readonly Color DirtDark = Hex(0x8E7352);
        public static readonly Color GrassDry = Hex(0xA99D5E);
        public static readonly Color GrassDark = Hex(0x7C7843);
        public static readonly Color FertileSoil = Hex(0x6A4C34);
        public static readonly Color FertileFurrow = Hex(0x43301F);
        public static readonly Color VeinRock = Hex(0x8C7D6C);
        public static readonly Color VeinRockDark = Hex(0x655749);
        public static readonly Color GoldFleck = Hex(0xF4C64E);
        public static readonly Color ForestFloor = Hex(0x585A36);
        public static readonly Color Desert = Hex(0xC3A47C);
        public static readonly Color Road = Hex(0xC8AB82);
        /// <summary>A lane trail's packed surface, its wagon ruts, and the hoof-worn strip between them.</summary>
        public static readonly Color Trail = Hex(0xD6BC90);
        public static readonly Color TrailRut = Hex(0x7E6146);
        public static readonly Color TrailHoof = Hex(0xB99C74);
        /// <summary>The arroyo: its dry bed, the wet sand along the trickle, its red-rock banks, and the water.</summary>
        public static readonly Color ArroyoBed = Hex(0x8F6E50);
        public static readonly Color ArroyoWet = Hex(0x5E4935);
        public static readonly Color ArroyoBank = Hex(0xA4583A);
        public static readonly Color Water = Hex(0x5E8C98);
        /// <summary>A town's packed caliche ground inside its build zone.</summary>
        public static readonly Color TownGround = Hex(0xB9A88E);
        /// <summary>A monster camp's trampled earth and the bones scattered on it.</summary>
        public static readonly Color CampGround = Hex(0x6F5A43);
        public static readonly Color Bone = Hex(0xE9DFC6);

        // Timber, metal, masonry and cloth
        public static readonly Color Timber = Hex(0x74492E);
        public static readonly Color TimberDark = Hex(0x4A3020);
        public static readonly Color Weathered = Hex(0xA8987F);
        public static readonly Color Plank = Hex(0xBB9464);
        public static readonly Color Shingle = Hex(0xB39474);
        /// <summary>Earth worn bare round a doorstep: darker than the town's packed ground.</summary>
        public static readonly Color WornEarth = Hex(0x9C8058);
        /// <summary>Roof shakes the sun has silvered.</summary>
        public static readonly Color Cedar = Hex(0x989289);
        /// <summary>The body colours, one to a kind of building: faded, and never a side's colour. Tin is bare; its rust is painted on.</summary>
        public static readonly Color Tin = Hex(0x9C9A92);
        public static readonly Color BarnRed = Hex(0x944E3C);
        public static readonly Color Ochre = Hex(0xC69C58);
        public static readonly Color Whitewash = Hex(0xDDD6C6);
        public static readonly Color Sage = Hex(0x84906F);
        public static readonly Color SignBoard = Hex(0x4C3526);
        public static readonly Color SignLetters = Hex(0xEBD9AE);
        public static readonly Color Canvas = Hex(0xE3D3B0);
        public static readonly Color Brass = Hex(0xC9A043);
        public static readonly Color Iron = Hex(0x403B36);
        public static readonly Color Stone = Hex(0x9C8F7E);
        public static readonly Color Adobe = Hex(0xCB9C70);
        public static readonly Color Brick = Hex(0x93503A);
        public static readonly Color Paint = Hex(0xE6DCC6);
        public static readonly Color Window = Hex(0x2E2A27);
        public static readonly Color Hay = Hex(0xD7B45E);
        public static readonly Color Crop = Hex(0x8F9C42);
        public static readonly Color Copper = Hex(0xB06B3E);

        // Nature
        public static readonly Color Pine = Hex(0x4D603F);
        public static readonly Color PineLight = Hex(0x687A4A);
        public static readonly Color Juniper = Hex(0x7A8650);
        public static readonly Color Bark = Hex(0x5A4230);
        public static readonly Color Cactus = Hex(0x6E8A56);
        public static readonly Color Rock = Hex(0xA48F78);
        public static readonly Color RockDark = Hex(0x786656);
        public static readonly Color Mesa = Hex(0xA8714F);
        public static readonly Color MesaLight = Hex(0xC08D66);
        public static readonly Color Tuft = Hex(0xB5A35E);

        // People and horses
        public static readonly Color Skin = Hex(0xD6A07A);
        // Races round: orc olive, elf pale, glacian ice blue.
        public static readonly Color SkinOrc = Hex(0x7F9A4E), SkinElf = Hex(0xEBD6BC), SkinGlacian = Hex(0xA8C8DA);
        // Hag Covens: their skin, the lantern flame, the bog under their houses and their shawls.
        public static readonly Color SkinHag = Hex(0x9DAA86), HagGlow = Hex(0x8FF0A8), BogWater = Hex(0x18231F), HagShawl = Hex(0x5C3A5E);
        public static readonly Color Shirt = Hex(0xD9CCB0);
        public static readonly Color Denim = Hex(0x4D5B6E);
        public static readonly Color Leather = Hex(0x7A4E2E);
        public static readonly Color Felt = Hex(0x4B3B2D);
        public static readonly Color FeltBlack = Hex(0x2D2824);
        public static readonly Color Duster = Hex(0x8C7A5E);
        public static readonly Color Horse = Hex(0x7B4A2D);
        public static readonly Color HorseDark = Hex(0x3E2A1C);
        public static readonly Color HardHat = Hex(0xD9A93A);

        public static readonly Color OldBone = Hex(0xD9C8A0);

        // The wild animals' coats, each a run of colours from the belly to the back (the last ones for tips, stripes and noses).
        static readonly Color[] coyoteCoat = { Hex(0xE8DCC4), Hex(0xCDB694), Hex(0xA8855F), Hex(0x8C7A62), Hex(0x625850), Hex(0x2B2522) };
        static readonly Color[] bearCoat = { Hex(0x3D2D20), Hex(0x503B28), Hex(0x5F462F), Hex(0x7B5E40), Hex(0x9B7D57), Hex(0xC2A57A) };
        static readonly Color[] catCoat = { Hex(0x1E1B1B), Hex(0x2C2828), Hex(0x3F3A39), Hex(0x5B5452), Hex(0x7A716C), Hex(0xA39585) };
        static readonly Color[] gatorHide = { Hex(0xD9CFA4), Hex(0xACA673), Hex(0x767A4D), Hex(0x53583A), Hex(0x3A4030), Hex(0x23271E) };
        static readonly Color[] stumpHide = { Hex(0x7E7A4C), Hex(0x8C7C60), Hex(0x6F5842), Hex(0x54412F), Hex(0x3C2E23), Hex(0x1B1512) };
        static readonly Color[] hangMoss = { Hex(0xA8A985), Hex(0x8B8F68), Hex(0x70764F), Hex(0x575D3D), Hex(0x41462E), Hex(0x2C2F21) };

        /// <summary>The colours of an animal's coat, from the bottom of its cell to the top; null for a swatch of one colour.</summary>
        public static Color[] Coat(Swatch s)
        {
            switch (s)
            {
                case Swatch.CoyoteCoat: return coyoteCoat;
                case Swatch.BearCoat: return bearCoat;
                case Swatch.CatCoat: return catCoat;
                case Swatch.GatorHide: return gatorHide;
                case Swatch.StumpHide: return stumpHide;
                case Swatch.HangMoss: return hangMoss;
                default: return null;
            }
        }

        /// <summary>The colour at t (0 to 1) of a coat.</summary>
        public static Color Along(Color[] coat, float t)
        {
            t = Mathf.Clamp01(t) * (coat.Length - 1);
            int i = Mathf.Min((int)t, coat.Length - 2);
            return Color.Lerp(coat[i], coat[i + 1], t - i);
        }

        // Towns of the peoples: an elf town's birch-white boards and deep green trim; a glacian town's snow, its
        // blue-grey ice stone and the darker stone of its footings and slates. All kept well short of the team blue.
        public static readonly Color Birch = Hex(0xEFE9DA), Leaf = Hex(0x2E6B45);
        public static readonly Color Snow = Hex(0xF3F6FA), IceStone = Hex(0x8798AA), IceDark = Hex(0x5B6B7C);
        /// <summary>The Ancient Elves' deep blue: darker and more violet than the team blue, so a roof never reads as a side.</summary>
        public static readonly Color Lapis = Hex(0x274088);

        // Accents
        // Team colours, picked to stay apart for every common colour-vision type: a hot vermilion for your own town and a
        // cavalry blue for the rival's differ in hue for red-green and blue-yellow deficiencies and in lightness for all;
        // neutrals are a pale sun-yellow, far lighter than either. Used on structure trim, unit accents, ground rings,
        // health bars and minimap dots alike.
        // The two sides, the same shades on the ground, on the minimap and in the panels (HudArt, Theme.uss, Wood.uss).
        public static readonly Color TeamRed = Hex(0xE0702E);
        public static readonly Color TeamRedDark = Hex(0x9E3B1C);
        public static readonly Color TeamBlue = Hex(0x3D86D6);
        public static readonly Color TeamBlueDark = Hex(0x1D528F);
        /// <summary>The allied towns of the final battle (seats 2, 3, 4): bottle green, plum and bone.</summary>
        public static readonly Color AllyGreen = Hex(0x62B04A), AllyPlum = Hex(0xB36BC4), AllyBone = Hex(0xF1E6CF);
        // The sides' colours as people wear them: the same hues dyed into worn cloth and faded by sun and dust, so a
        // figure carries its side on one garment without the paint-box loudness of the rings and bars.
        public static readonly Color ClothRed = Hex(0xB23C2C), ClothRedDark = Hex(0x7A2A20);
        public static readonly Color ClothBlue = Hex(0x416590), ClothBlueDark = Hex(0x2B4462);
        /// <summary>The build looks: a railway's black iron, without rust, the medicine show's plum canvas and a ranch's barn paint.</summary>
        public static readonly Color BlackIron = Hex(0x3C434B), PlumCanvas = Hex(0x74407A), RanchRed = Hex(0xA62A22);
        public static readonly Color Electric = Hex(0x4FC3F7);
        /// <summary>Neutral monsters (camps and the Thunderbird): bars and minimap dots.</summary>
        public static readonly Color Wild = Hex(0xF2D04E);
        /// <summary>
        /// The HDR colour the glow material is given so that, after the warm grade, ACES tonemapping and bloom, powered
        /// parts read on screen as <see cref="Electric"/> rather than washing out to white.
        /// </summary>
        public static readonly Color ElectricGlow = new Color(0.02f, 0.5f, 1.8f, 1f);
        /// <summary>Muzzle flashes and tracers: hot canvas white.</summary>
        public static readonly Color Flash = Hex(0xFFE7B8);

        // Light and atmosphere
        public static readonly Color Sun = Hex(0xFFD5A2);
        public static readonly Color AmbientSky = Hex(0x93A8BC);
        public static readonly Color AmbientEquator = Hex(0xB39A7C);
        public static readonly Color AmbientGround = Hex(0x5C4836);
        public static readonly Color Haze = Hex(0xD7BE9A);
        public static readonly Color Sky = Hex(0xD9C6A6);

        // Overlays
        public static readonly Color ZoneRope = Hex(0xF0E2C0);
        public static readonly Color BarBack = Hex(0x2A221B);
        public static readonly Color ContactShadow = Hex(0x2A1E14);
        /// <summary>Trodden earth round a building, laid over the ground as a stain.</summary>
        /// <summary>What a fire leaves on the ground: pale burnt earth, not black.</summary>
        public static readonly Color BurntEarth = new Color(0.4f, 0.34f, 0.28f, 0.8f);
        public static readonly Color TroddenEarth = new Color(0.3f, 0.2f, 0.11f, 0.5f);
        public static readonly Color Smoke = Hex(0xBDB2A3);
        public static readonly Color Dust = Hex(0xC9B08A);
        /// <summary>Placement ghost tints: a spot the building can go, and one it cannot.</summary>
        public static readonly Color GhostOk = Hex(0x6FD35A);
        public static readonly Color GhostBad = Hex(0xE02A22);
        /// <summary>The reach of a radius-based synergy (a saloon's, a sawmill's forest) while placing.</summary>
        public static readonly Color Reach = Hex(0xE8C66A);
        /// <summary>Tiles a building needs (fertile ground, gold veins) while placing it.</summary>
        public static readonly Color NeededGround = Hex(0x9BE07A);

        /// <summary>The town of the person at this screen, 0 or 1 (set by <see cref="PlaceholderModels.SetViewer"/>).</summary>
        public static int Viewer;

        /// <summary>
        /// Whose look an owner wears on this screen: your own town always the first (orange, round marks, long pennants),
        /// the rival the second (blue, square), whichever of the two you play. The one place that decides it.
        /// </summary>
        public static int Seen(int owner) { return Viewer == 1 && (owner == 0 || owner == 1) ? 1 - owner : owner; }

        public static Color Team(int owner)
        {
            owner = Seen(owner);
            return owner == 1 ? TeamBlue : owner == 0 ? TeamRed : owner == Sim.Camps.Neutral ? Wild : owner == 2 ? AllyGreen : owner == 3 ? AllyPlum : owner == 4 ? AllyBone : Canvas;
        }

        public static Color TeamDark(int owner)
        {
            owner = Seen(owner);
            return owner == 1 ? TeamBlueDark : owner == 0 ? TeamRedDark : owner >= 2 && owner <= 4 ? Color.Lerp(Team(owner), Color.black, 0.35f) : Weathered;
        }

        /// <summary>The colour a terrain type reads as from a distance (the ground texture adds grain on top).</summary>
        public static Color Terrain(Sim.Terrain t)
        {
            switch (t)
            {
                case Sim.Terrain.Dirt: return DirtDust;
                case Sim.Terrain.Forest: return ForestFloor;
                case Sim.Terrain.Fertile: return FertileSoil;
                case Sim.Terrain.GoldVein: return VeinRock;
                default: return GrassDry;
            }
        }

        static Color Hex(int rgb)
        {
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
        }
    }

    /// <summary>One cell of the shared model texture. Models pick a swatch per part; the atlas shades each cell.</summary>
    public enum Swatch : byte
    {
        Timber, TimberDark, Weathered, Plank, Shingle, Canvas, Brass, Iron,
        Stone, Adobe, Brick, Paint, Window, Hay, Crop, Copper,
        Pine, PineLight, Juniper, Bark, Cactus, Rock, RockDark, Mesa,
        MesaLight, Tuft, Skin, Shirt, Denim, Leather, Felt, FeltBlack,
        Duster, Horse, HorseDark, HardHat, TeamRed, TeamRedDark, TeamBlue, TeamBlueDark,
        Soil, Furrow, GoldFleck, Neutral, Electric,
        SkinOrc, SkinElf, SkinGlacian, // races round; these fill the atlas's sixth row, so no cell moved
        Birch, Leaf, Snow, IceStone, IceDark, // towns of the peoples; a seventh atlas row, so again no cell moved
        Lapis, // Ancient Elves; in the same row
        Dirt, Cedar, // art direction: worn earth, and silvered roof shakes; the seventh row's last two cells
        // The target town: patched wave iron, a body colour for each kind of building, and lettered sign boards; an eighth row.
        Tin, BarnRed, Ochre, Whitewash, Sage, SignA, SignB, SignC,
        AllyGreen, AllyPlum, AllyBone, // the final battle's allied towns: after all others, so no other cell moved
        SkinHag, HagGlow, BogWater, HagShawl, // Hag Covens
        // People's clothes in the sides' colours, dusty and faded (rings and bars keep TeamRed and TeamBlue); a ninth row.
        ClothRed, ClothRedDark, ClothBlue, ClothBlueDark,
        BlackIron, PlumCanvas, RanchRed, // the build looks; the tenth row
        SignD, // more sign boards; in the same row
        OldBone, // teeth and tusks; into an eleventh row
        CoyoteCoat, BearCoat, CatCoat, GatorHide, StumpHide, HangMoss, // the wild animals' coats, each many colours (see Palette.Coat)
        HorseCoat, HorseMane, // a horse's hair: Horse and HorseDark are only their colours, on people's hats, hair and roofs too
    }

    public static class Swatches
    {
        public const int Count = (int)Swatch.HorseMane + 1;

        public static Swatch Team(int owner) { owner = Palette.Seen(owner); return owner == 1 ? Swatch.TeamBlue : owner == 0 ? Swatch.TeamRed : owner == Sim.Camps.Neutral ? Swatch.Neutral : owner == 2 ? Swatch.AllyGreen : owner == 3 ? Swatch.AllyPlum : owner == 4 ? Swatch.AllyBone : Swatch.Canvas; }

        public static Swatch TeamDark(int owner) { int look = Palette.Seen(owner); return look == 1 ? Swatch.TeamBlueDark : look == 0 ? Swatch.TeamRedDark : owner >= 2 && owner <= 4 ? Team(owner) : Swatch.Weathered; }

        /// <summary>The side's colour on a person's clothes: the faded cloth, not the ring's paint.</summary>
        public static Swatch Cloth(int owner) { int look = Palette.Seen(owner); return look == 1 ? Swatch.ClothBlue : look == 0 ? Swatch.ClothRed : Team(owner); }

        public static Swatch ClothDark(int owner) { int look = Palette.Seen(owner); return look == 1 ? Swatch.ClothBlueDark : look == 0 ? Swatch.ClothRedDark : TeamDark(owner); }

        /// <summary>Any swatch that stands for a side: the paint, its dark, and the cloth.</summary>
        public static bool Side(Swatch s)
        {
            return s == Swatch.TeamRed || s == Swatch.TeamRedDark || s == Swatch.TeamBlue || s == Swatch.TeamBlueDark || s == Swatch.Neutral
                   || (s >= Swatch.ClothRed && s <= Swatch.ClothBlueDark);
        }

        public static Color ColorOf(Swatch s)
        {
            switch (s)
            {
                case Swatch.Timber: return Palette.Timber;
                case Swatch.TimberDark: return Palette.TimberDark;
                case Swatch.Weathered: return Palette.Weathered;
                case Swatch.Plank: return Palette.Plank;
                case Swatch.Shingle: return Palette.Shingle;
                case Swatch.Canvas: return Palette.Canvas;
                case Swatch.Brass: return Palette.Brass;
                case Swatch.Iron: return Palette.Iron;
                case Swatch.Stone: return Palette.Stone;
                case Swatch.Adobe: return Palette.Adobe;
                case Swatch.Brick: return Palette.Brick;
                case Swatch.Paint: return Palette.Paint;
                case Swatch.Window: return Palette.Window;
                case Swatch.Hay: return Palette.Hay;
                case Swatch.Crop: return Palette.Crop;
                case Swatch.Copper: return Palette.Copper;
                case Swatch.Pine: return Palette.Pine;
                case Swatch.PineLight: return Palette.PineLight;
                case Swatch.Juniper: return Palette.Juniper;
                case Swatch.Bark: return Palette.Bark;
                case Swatch.Cactus: return Palette.Cactus;
                case Swatch.Rock: return Palette.Rock;
                case Swatch.RockDark: return Palette.RockDark;
                case Swatch.Mesa: return Palette.Mesa;
                case Swatch.MesaLight: return Palette.MesaLight;
                case Swatch.Tuft: return Palette.Tuft;
                case Swatch.Skin: return Palette.Skin;
                case Swatch.Shirt: return Palette.Shirt;
                case Swatch.Denim: return Palette.Denim;
                case Swatch.Leather: return Palette.Leather;
                case Swatch.Felt: return Palette.Felt;
                case Swatch.FeltBlack: return Palette.FeltBlack;
                case Swatch.Duster: return Palette.Duster;
                case Swatch.Horse: case Swatch.HorseCoat: return Palette.Horse;
                case Swatch.HorseDark: case Swatch.HorseMane: return Palette.HorseDark;
                case Swatch.HardHat: return Palette.HardHat;
                case Swatch.TeamRed: return Palette.TeamRed;
                case Swatch.TeamRedDark: return Palette.TeamRedDark;
                case Swatch.TeamBlue: return Palette.TeamBlue;
                case Swatch.TeamBlueDark: return Palette.TeamBlueDark;
                case Swatch.ClothRed: return Palette.ClothRed;
                case Swatch.ClothRedDark: return Palette.ClothRedDark;
                case Swatch.ClothBlue: return Palette.ClothBlue;
                case Swatch.ClothBlueDark: return Palette.ClothBlueDark;
                case Swatch.BlackIron: return Palette.BlackIron;
                case Swatch.PlumCanvas: return Palette.PlumCanvas;
                case Swatch.RanchRed: return Palette.RanchRed;
                case Swatch.OldBone: return Palette.OldBone;
                case Swatch.Soil: return Palette.FertileSoil;
                case Swatch.Furrow: return Palette.FertileFurrow;
                case Swatch.GoldFleck: return Palette.GoldFleck;
                case Swatch.Electric: return Palette.Electric;
                case Swatch.SkinOrc: return Palette.SkinOrc;
                case Swatch.SkinElf: return Palette.SkinElf;
                case Swatch.SkinGlacian: return Palette.SkinGlacian;
                case Swatch.Birch: return Palette.Birch;
                case Swatch.Leaf: return Palette.Leaf;
                case Swatch.Snow: return Palette.Snow;
                case Swatch.IceStone: return Palette.IceStone;
                case Swatch.IceDark: return Palette.IceDark;
                case Swatch.Lapis: return Palette.Lapis;
                case Swatch.Dirt: return Palette.WornEarth;
                case Swatch.Cedar: return Palette.Cedar;
                case Swatch.Tin: return Palette.Tin;
                case Swatch.BarnRed: return Palette.BarnRed;
                case Swatch.Ochre: return Palette.Ochre;
                case Swatch.Whitewash: return Palette.Whitewash;
                case Swatch.Sage: return Palette.Sage;
                case Swatch.SignA:
                case Swatch.SignB:
                case Swatch.SignC:
                case Swatch.SignD: return Palette.SignBoard;
                case Swatch.AllyGreen: return Palette.AllyGreen;
                case Swatch.AllyPlum: return Palette.AllyPlum;
                case Swatch.AllyBone: return Palette.AllyBone;
                case Swatch.SkinHag: return Palette.SkinHag;
                case Swatch.HagGlow: return Palette.HagGlow;
                case Swatch.BogWater: return Palette.BogWater;
                case Swatch.HagShawl: return Palette.HagShawl;
                case Swatch.Neutral: return Palette.Wild;
                default: return Palette.Coat(s)?[2] ?? Palette.Canvas;
            }
        }

        /// <summary>A coat of paint on boards, worn through to the grey wood in places.</summary>
        public static bool Painted(Swatch s) { return s >= Swatch.BarnRed && s <= Swatch.Sage; }

        /// <summary>The cell pattern: plain grain, or what <see cref="SurfacePaint"/> draws to scale (boards, roofs, masonry, plaster).</summary>
        public static SwatchPattern Pattern(Swatch s)
        {
            switch (s)
            {
                case Swatch.Timber:
                case Swatch.TimberDark:
                case Swatch.Weathered:
                case Swatch.Plank:
                case Swatch.Birch:
                case Swatch.Paint:
                case Swatch.BarnRed:
                case Swatch.RanchRed:
                case Swatch.Ochre:
                case Swatch.Whitewash:
                case Swatch.Sage:
                    return SwatchPattern.Boards;
                case Swatch.Tin:
                    return SwatchPattern.WaveIron;
                case Swatch.SignA:
                case Swatch.SignB:
                case Swatch.SignC:
                case Swatch.SignD:
                    return SwatchPattern.Sign;
                case Swatch.Cedar:
                    return SwatchPattern.RoofBoards;
                case Swatch.Shingle:
                case Swatch.TeamRedDark:
                case Swatch.TeamBlueDark:
                case Swatch.IceDark:
                case Swatch.Lapis:
                    return SwatchPattern.Shingles;
                case Swatch.Brick:
                    return SwatchPattern.Bricks;
                case Swatch.Stone:
                case Swatch.IceStone:
                    return SwatchPattern.Masonry;
                case Swatch.Adobe:
                    return SwatchPattern.Plaster;
                case Swatch.Rock:
                case Swatch.RockDark:
                case Swatch.Mesa:
                case Swatch.MesaLight:
                case Swatch.Dirt:
                    return SwatchPattern.Blotchy;
                case Swatch.Iron:
                case Swatch.BlackIron:
                    return SwatchPattern.Sheet;
                case Swatch.Canvas:
                case Swatch.TeamRed:
                case Swatch.TeamBlue:
                case Swatch.ClothRed:
                case Swatch.ClothRedDark:
                case Swatch.ClothBlue:
                case Swatch.ClothBlueDark:
                case Swatch.PlumCanvas:
                    return SwatchPattern.Cloth;
                case Swatch.Hay:
                    return SwatchPattern.Thatch;
                case Swatch.Crop:
                    return SwatchPattern.Stalks;
                default:
                    return SwatchPattern.Grain;
            }
        }
    }

    public enum SwatchPattern : byte { Grain, Boards, Shingles, Bricks, Blotchy, Stalks, RoofBoards, Masonry, Plaster, Sheet, Cloth, Thatch, WaveIron, Sign }
}
