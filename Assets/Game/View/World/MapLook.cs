using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Weather maps round: how one map layout's ground is coloured and dressed (view only, plain data). The ground
    /// texture reads the grass, salt and drift colours and the washes; the desert ground shader gets the zone colours;
    /// the zone mix is scaled and shifted so a layout leans to its own ground (salt and rock on a snow map, scrub on a
    /// prairie); props are thinned or kept; the terrain blocks take their swatches. Nothing here adds a mesh, a
    /// material or per-frame work: the same few merged meshes are built once per map with other numbers.
    /// Badlands uses <see cref="Default"/>. Map looks round: every layout, the two old maps included, has its own
    /// record, with its biome (flora, props, landmarks), far-scenery rock and ground detail.
    /// </summary>
    /// <summary>Map looks round: the country a map lies in.</summary>
    public enum MapBiome : byte { Badlands, Trail, Mission, River, Canyon, Salt, Mesa, Snow, Shore, Prairie, Ash, Bog }

    public sealed class MapLook
    {
        // ---- The baked ground texture ----
        /// <summary>Open ground ("grass" tiles): its light and dark tone and the bright fleck.</summary>
        public Color Grass = Palette.GrassDry, GrassDark = Palette.GrassDark, GrassFleck = Palette.Tuft;
        /// <summary>The bare patches that show through the open ground here and there.</summary>
        public Color GrassPatch = Palette.DirtDust;
        /// <summary>Salt tiles' tone and their cracks.</summary>
        public Color Salt = Hex(0xE4DDCD), SaltCrack = Hex(0xBDB29C);
        /// <summary>Dune tiles (sand, snowdrift, ash drift) painted into the ground with soft edges, instead of the flat
        /// tint squares; false keeps the squares (the first family maps' look).</summary>
        public bool DriftInGround;
        public Color Drift = Hex(0xD8B77C), DriftDark = Hex(0xC29F66);
        /// <summary>A colour the lanes' dirt, the town ground, the forest floor and the land beyond the map's edge are
        /// pulled toward, each by its own share (0 leaves it alone).</summary>
        public Color Wash = Color.white;
        public float WashDirt, WashForest, WashBorder;

        // ---- The desert ground shader's zone colours (Recolour false keeps the shader's own) ----
        public bool Recolour;
        public Color Sand, Dune, SaltFlat, Rock, Scrub, ScrubDark, Wet;

        // ---- Zones and props ----
        /// <summary>The wild ground's zone mix (dune, salt, red rock, scrub) is scaled, then shifted, by these.</summary>
        public Vector4 ZoneScale = Vector4.one, ZoneAdd = Vector4.zero;
        /// <summary>Scales the prop scatter's rolls on top of the graphics level's density.</summary>
        public float PropDensity = 1f;

        // ---- Terrain blocks and tints ----
        public Swatch MesaSide = Swatch.Mesa, MesaTop = Swatch.MesaLight, DuneTint = Swatch.Hay, RuinsTint = Swatch.Adobe;
        public Color Water = Palette.Water;

        // ---- Hazards round ----
        /// <summary>A night map: the sky, light and fog are for the atmosphere to darken (nothing reads it in the ground).</summary>
        public bool Night;
        /// <summary>The blocking tiles are jungle thicket: <see cref="HazardTerrainView"/> crowns them with leaves.</summary>
        public bool Thicket;
        // ---- Map looks round (appended): each map's own flora, far scenery and ground detail ----
        /// <summary>Which country this is: picks the tree species, the wild props, the set pieces and the landmarks.</summary>
        public MapBiome Biome = MapBiome.Badlands;
        /// <summary>Dry open country: the only place for tumbleweeds, lizards and dust devils.</summary>
        public bool Desert { get { return Biome is MapBiome.Badlands or MapBiome.Trail or MapBiome.Mission or MapBiome.Canyon or MapBiome.Salt or MapBiome.Mesa; } }
        /// <summary>The rock of the far scenery (edge buttes, the mesa ring, the mountains): a swatch remap, null for the
        /// desert's own red rock. See <see cref="Remap"/>.</summary>
        public Swatch[] Scenery;
        /// <summary>The hills beyond the map on the plain lit ground (no desert shader): a flat colour, or clear to keep
        /// the desert tile.</summary>
        public Color HillColor = Color.clear;
        /// <summary>A lane trail's packed surface, its wagon ruts and the hoof-worn middle.</summary>
        public Color Trail = Palette.Trail, TrailRut = Palette.TrailRut, TrailHoof = Palette.TrailHoof;
        /// <summary>Ground and light round: the growth, mud or ploughed snow down both sides of a road (clear: the ground
        /// there, darkened) and the stones thrown out of it.</summary>
        public Color Verge = Color.clear, VergeStone = Hex(0xA89A88);
        /// <summary>Bare earth: lane shoulders, yards and the land beyond the map's edge, light and dark.</summary>
        public Color Earth = Hex(0xB49C7C), EarthDark = Hex(0x8F785C);
        /// <summary>The packed earth of a town (clear: the common caliche mixed with the map's earth), and how much of the
        /// yards still grows grass (it stands in patches; feet and wheels keep the rest bare).</summary>
        public Color Town = Color.clear;
        public float TownGrass = 0.62f;
        /// <summary>The forest floor, its litter and its fleck.</summary>
        public Color ForestFloor = Palette.ForestFloor, ForestLitter = Palette.Bark, ForestFleck = Palette.Pine;
        /// <summary>A second tone streaked or flecked into the open ground (wind-combed grass, blown snow, cinders), and
        /// how strongly.</summary>
        public Color Detail = Palette.Tuft;
        public float DetailShare;

        /// <summary>A swatch remap from pairs (from, to, from, to...): every other swatch stays itself.</summary>
        public static Swatch[] Remap(params Swatch[] pairs)
        {
            var map = new Swatch[Swatches.Count];
            for (int i = 0; i < map.Length; i++) map[i] = (Swatch)i;
            for (int i = 0; i + 1 < pairs.Length; i += 2) map[(int)pairs[i]] = pairs[i + 1];
            return map;
        }

        static Color Hex(int rgb) { return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f); }

        /// <summary>Badlands: the look as it always was.</summary>
        public static readonly MapLook Default = new MapLook
        {
            Recolour = true,
            Grass = Hex(0xA09C7E),
            GrassDark = Hex(0x74765A),
            GrassFleck = Hex(0xC2B584),
            GrassPatch = Hex(0xBC8C66),
            Earth = Hex(0xB9896C),
            VergeStone = Hex(0xC4B8A8),
            Town = Hex(0xBC866A), TownGrass = 0.88f,
            EarthDark = Hex(0x96674B),
            Trail = Hex(0xE0B790),
            TrailRut = Hex(0x78503A),
            TrailHoof = Hex(0xC69A72),
            Sand = Hex(0xBF9570),
            Dune = Hex(0xCFAE88),
            SaltFlat = Hex(0xD2C8B8),
            Rock = Hex(0xA26449),
            Scrub = Hex(0xA29C80),
            ScrubDark = Hex(0x666A50),
            Wet = Hex(0x664634),
            ForestFloor = Hex(0x6A6645),
        };

        // The one road: pale, dusty sage country with dead trees along it.
        static readonly MapLook OldRoad = new MapLook
        {
            Biome = MapBiome.Trail,
            Grass = Hex(0xA9A686), GrassDark = Hex(0x84876A), GrassPatch = Hex(0xB8A88A),
            ZoneScale = new Vector4(1.2f, 0.9f, 0.5f, 1f),
            ForestFloor = Hex(0x6C6C50), Detail = Hex(0xC6BFA0), DetailShare = 0.25f,
            Recolour = true,
            GrassFleck = Hex(0xC4C0A2),
            Earth = Hex(0xB5A68C),
            EarthDark = Hex(0x8F826B),
            Trail = Hex(0xE0D3B8),
            TrailRut = Hex(0x6E604E),
            TrailHoof = Hex(0xC4B596),
            Sand = Hex(0xB9AA8E),
            Dune = Hex(0xCCBFA4),
            SaltFlat = Hex(0xD6D0C2),
            Rock = Hex(0x97806C),
            Scrub = Hex(0xA5A283),
            ScrubDark = Hex(0x69705A),
            Wet = Hex(0x645745),
        };

        // The mission valley: greener, oak and cypress, old adobe.
        static readonly MapLook Mission = new MapLook
        {
            Biome = MapBiome.Mission,
            Grass = Hex(0x98996A), GrassDark = Hex(0x6C7549), GrassFleck = Hex(0xBAB67C),
            ZoneScale = new Vector4(0.6f, 0.4f, 0.8f, 1.2f), ZoneAdd = new Vector4(0f, 0f, 0f, 0.08f),
            ForestFloor = Hex(0x515D3C), ForestFleck = Hex(0x2E6B45), Detail = Hex(0x7F8C46), DetailShare = 0.3f,
            Recolour = true,
            GrassPatch = Hex(0xB08F6C),
            Earth = Hex(0xB18E6C),
            EarthDark = Hex(0x8A6B50),
            Trail = Hex(0xDCBB94),
            TrailRut = Hex(0x74503C),
            TrailHoof = Hex(0xC09B76),
            Sand = Hex(0xB0987A),
            Dune = Hex(0xC4B08E),
            SaltFlat = Hex(0xD0C6B0),
            Rock = Hex(0x9C6A50),
            Scrub = Hex(0x97996A),
            ScrubDark = Hex(0x566440),
            Wet = Hex(0x584835),
        };

        // River country: greener scrub by the water.
        static readonly MapLook Splitwater = new MapLook
        {
            Biome = MapBiome.River,
            ForestFloor = Hex(0x546340), ForestFleck = Hex(0x8F9C42), Detail = Hex(0x7E8B45), DetailShare = 0.3f,
            Grass = Hex(0x8B9868), GrassDark = Hex(0x60744E),
            ZoneScale = new Vector4(0.7f, 0.6f, 0.8f, 1.2f), ZoneAdd = new Vector4(0f, 0f, 0f, 0.1f),
            Recolour = true,
            GrassFleck = Hex(0xB0B77E),
            GrassPatch = Hex(0xA49272),
            Earth = Hex(0xA69374),
            EarthDark = Hex(0x7E6E56),
            Trail = Hex(0xD8C6A2),
            TrailRut = Hex(0x66543F),
            TrailHoof = Hex(0xB8A480),
            Sand = Hex(0xA99B7A),
            Dune = Hex(0xBDB08E),
            SaltFlat = Hex(0xCBC6B4),
            Rock = Hex(0x887A69),
            Scrub = Hex(0x8A9669),
            ScrubDark = Hex(0x4C6142),
            Wet = Hex(0x4E4A38),
            Water = Hex(0x4D8089),
        };

        // Red canyon: rock everywhere, little scrub.
        static readonly MapLook Gorge = new MapLook
        {
            Biome = MapBiome.Canyon,
            ForestFloor = Hex(0x7A6048), ForestLitter = Hex(0x6B4630), ForestFleck = Hex(0x8B8A52),
            Trail = Hex(0xE4C6A8), TrailRut = Hex(0x74493A), TrailHoof = Hex(0xC69D80),
            Detail = Hex(0xB47A5E), DetailShare = 0.22f,
            Grass = Hex(0xAC8E70), GrassDark = Hex(0x866A50),
            ZoneScale = new Vector4(1f, 0.5f, 1.3f, 0.7f), ZoneAdd = new Vector4(0f, 0f, 0.2f, 0f),
            Recolour = true,
            GrassFleck = Hex(0xC4A988),
            GrassPatch = Hex(0xB88468),
            Earth = Hex(0xBA886C),
            EarthDark = Hex(0x8F604A),
            Sand = Hex(0xB98F74),
            Dune = Hex(0xCDA68A),
            SaltFlat = Hex(0xD2BEAC),
            Rock = Hex(0x935A46),
            Scrub = Hex(0xA58D6E),
            ScrubDark = Hex(0x6C654C),
            Wet = Hex(0x5E4234),
        };

        // The salt pan: the salt is painted into the ground (no white sheet of squares), golden dunes on it, a dry rim.
        static readonly MapLook Flats = new MapLook
        {
            Biome = MapBiome.Salt,
            Scenery = Remap(Swatch.Mesa, Swatch.Rock, Swatch.MesaLight, Swatch.Canvas, Swatch.Brick, Swatch.Stone),
            ForestFloor = Hex(0x8B8462), ForestLitter = Hex(0xA8987F), ForestFleck = Hex(0xD9D2C0),
            Trail = Hex(0xA88A68), TrailRut = Hex(0x5C4836), TrailHoof = Hex(0x8F7456),
            Detail = Hex(0xE4DDCD), DetailShare = 0.25f,
            Grass = Hex(0xB2A888), GrassDark = Hex(0x8E8568),
            DriftInGround = true, Drift = Hex(0xCDB084), DriftDark = Hex(0xB4966A),
            ZoneScale = new Vector4(0.6f, 1.2f, 0.7f, 0.6f), ZoneAdd = new Vector4(0f, 0.15f, 0f, 0f),
            PropDensity = 0.8f,
            Recolour = true,
            GrassFleck = Hex(0xCCC4A8),
            GrassPatch = Hex(0xBFB298),
            Salt = Hex(0xCDCAC2),
            SaltCrack = Hex(0x98938A),
            Earth = Hex(0xB2A48A),
            EarthDark = Hex(0x8E7F68),
            Verge = Hex(0x7A6850),
            Sand = Hex(0xBCB096),
            Dune = Hex(0xCDB084),
            SaltFlat = Hex(0xCFCCC4),
            Rock = Hex(0x988A78),
            Scrub = Hex(0xAAA282),
            ScrubDark = Hex(0x74735A),
            Wet = Hex(0x80786A),
        };

        // Mesa country: as Badlands but redder.
        static readonly MapLook Crown = new MapLook
        {
            Biome = MapBiome.Mesa,
            Grass = Hex(0xB39B6E), GrassDark = Hex(0x8A744F), GrassPatch = Hex(0xBE9270),
            ForestFloor = Hex(0x6E5F42), Detail = Hex(0xA97C62), DetailShare = 0.2f,
            ZoneScale = new Vector4(0.8f, 0.6f, 1.2f, 1f), ZoneAdd = new Vector4(0f, 0f, 0.12f, 0f),
            Recolour = true,
            GrassFleck = Hex(0xCBB688),
            Earth = Hex(0xBD9670),
            EarthDark = Hex(0x936F52),
            Trail = Hex(0xE5CDA4),
            TrailRut = Hex(0x6E4E42),
            TrailHoof = Hex(0xC9A980),
            Sand = Hex(0xBE9C78),
            Dune = Hex(0xD0B28C),
            SaltFlat = Hex(0xD6C8B2),
            Rock = Hex(0x8C5F54),
            Scrub = Hex(0xAA966A),
            ScrubDark = Hex(0x706444),
            Wet = Hex(0x604638),
        };

        // Snow: white ground with blue-shadowed drifts, grey rock capped white, ice on the tarn, slush on the roads.
        static readonly MapLook Hoarfrost = new MapLook
        {
            Biome = MapBiome.Snow,
            Scenery = Remap(Swatch.Mesa, Swatch.IceStone, Swatch.MesaLight, Swatch.Snow, Swatch.Brick, Swatch.IceDark, Swatch.Stone, Swatch.Snow,
                Swatch.Rock, Swatch.Snow, Swatch.RockDark, Swatch.IceStone),
            HillColor = Hex(0xE4E9EF),
            Trail = Hex(0xA08E7A), TrailRut = Hex(0x574A40), TrailHoof = Hex(0x82725F),
            ForestFloor = Hex(0xC9D2DC), ForestLitter = Hex(0x6D6A5E), ForestFleck = Hex(0xF3F6FA),
            Detail = Hex(0xC4D3E4), DetailShare = 0.45f,
            Grass = Hex(0xDDE3EA), GrassDark = Hex(0xBFCAD6), GrassFleck = Hex(0xF8FAFC), GrassPatch = Hex(0xC6CDD6),
            DriftInGround = true, Drift = Hex(0xBFD0E2), DriftDark = Hex(0xA9BDD3),
            Wash = Hex(0xDDE2E8), WashDirt = 0.6f, WashForest = 0.4f, WashBorder = 0.85f,
            Recolour = true,
            Sand = Hex(0xD6DDE5), Dune = Hex(0xE8EDF3), SaltFlat = Hex(0xD6E2EC), Rock = Hex(0x8C8D93),
            Scrub = Hex(0xCFD6DD), ScrubDark = Hex(0x87928C), Wet = Hex(0x8FA3B5),
            ZoneScale = new Vector4(1f, 1f, 0.8f, 0.25f), ZoneAdd = new Vector4(0.1f, 0.2f, 0f, 0f),
            PropDensity = 0.6f,
            MesaSide = Swatch.Stone, MesaTop = Swatch.Canvas, DuneTint = Swatch.Canvas, RuinsTint = Swatch.Stone,
            Water = Hex(0xBAD6E4),
            Verge = Hex(0xFAFCFF),
            VergeStone = Hex(0x7E8086),
            Earth = Hex(0xC9CED4),
            EarthDark = Hex(0xA9AFB6),
        };

        // Storm shore: dull sea-grass, wet dark sand, pale beach dunes, a darker sea.
        static readonly MapLook Strand = new MapLook
        {
            Biome = MapBiome.Shore,
            Scenery = Remap(Swatch.Mesa, Swatch.RockDark, Swatch.MesaLight, Swatch.Rock, Swatch.Brick, Swatch.RockDark, Swatch.Stone, Swatch.Rock),
            HillColor = Hex(0x8C8C74),
            Trail = Hex(0xCBBB98), TrailRut = Hex(0x55493B), TrailHoof = Hex(0xA99877),
            ForestFloor = Hex(0x59634C), Detail = Hex(0xC8BC94), DetailShare = 0.3f,
            Grass = Hex(0x87927A), GrassDark = Hex(0x637262), GrassFleck = Hex(0xA5AD8C), GrassPatch = Hex(0x9A8F78),
            DriftInGround = true, Drift = Hex(0xD9C08E), DriftDark = Hex(0xC2A877),
            Wash = Hex(0x8C8474), WashDirt = 0.22f, WashForest = 0f, WashBorder = 0.45f,
            Recolour = true,
            Sand = Hex(0xA5967C), Dune = Hex(0xC3B391), SaltFlat = Hex(0xC9C5B8), Rock = Hex(0x7B7468),
            Scrub = Hex(0x86907A), ScrubDark = Hex(0x53634C), Wet = Hex(0x5A5142),
            ZoneScale = new Vector4(1f, 0.6f, 0.5f, 1.1f), ZoneAdd = new Vector4(0.08f, 0f, 0f, 0f),
            PropDensity = 0.7f,
            MesaSide = Swatch.RockDark, MesaTop = Swatch.Rock,
            Water = Hex(0x44707E),
            Earth = Hex(0xA69679),
            EarthDark = Hex(0x7C6F5A),
        };

        // Prairie: golden grass end to end, grass-topped bluffs, hardly a bare patch.
        static readonly MapLook Prairie = new MapLook
        {
            Biome = MapBiome.Prairie,
            Scenery = Remap(Swatch.Mesa, Swatch.Tuft, Swatch.MesaLight, Swatch.Hay, Swatch.Brick, Swatch.Rock, Swatch.Stone, Swatch.Hay,
                Swatch.Rock, Swatch.Tuft, Swatch.RockDark, Swatch.Juniper),
            HillColor = Hex(0xB0A372),
            ForestFloor = Hex(0x7E7A4C), ForestLitter = Hex(0x6E5A34), ForestFleck = Hex(0xD7B45E),
            Detail = Hex(0xCFC088), DetailShare = 0.55f,
            Grass = Hex(0xB5A877), GrassDark = Hex(0x8E8A5C), GrassFleck = Hex(0xD4C896), GrassPatch = Hex(0xA8926C),
            Wash = Hex(0xB9A36A), WashDirt = 0.15f, WashForest = 0f, WashBorder = 0.6f,
            Recolour = true,
            Sand = Hex(0xB6A47C), Dune = Hex(0xC6B689), SaltFlat = Hex(0xCBC09E), Rock = Hex(0x927A60),
            Scrub = Hex(0xAEA26F), ScrubDark = Hex(0x7A7B4F), Wet = Hex(0x6B5A3C),
            ZoneScale = new Vector4(0.3f, 0.2f, 0.5f, 1f), ZoneAdd = new Vector4(0f, 0f, 0f, 0.35f),
            MesaSide = Swatch.Rock, MesaTop = Swatch.Tuft,
            Earth = Hex(0xA28662),
            EarthDark = Hex(0x7C6448),
            Trail = Hex(0xA07E59),
            TrailRut = Hex(0x553F2E),
            TrailHoof = Hex(0x876848),
            Verge = Hex(0x6C683F),
            VergeStone = Hex(0xB8AC92),
        };

        // Ash: grey ground, paler ash drifts, black rock, dark roads.
        static readonly MapLook Caldera = new MapLook
        {
            Biome = MapBiome.Ash,
            Scenery = Remap(Swatch.Mesa, Swatch.Iron, Swatch.MesaLight, Swatch.RockDark, Swatch.Brick, Swatch.FeltBlack, Swatch.Stone, Swatch.RockDark,
                Swatch.Rock, Swatch.Iron, Swatch.RockDark, Swatch.FeltBlack),
            HillColor = Hex(0x4C494E),
            Trail = Hex(0xB9AFA3), TrailRut = Hex(0x403A37), TrailHoof = Hex(0x988E84),
            ForestFloor = Hex(0x45413D), ForestLitter = Hex(0x2D2824), ForestFleck = Hex(0x8B867F),
            Detail = Hex(0x3F3A37), DetailShare = 0.4f,
            Grass = Hex(0x67646A), GrassDark = Hex(0x504D53), GrassFleck = Hex(0x8A868A), GrassPatch = Hex(0x77716E),
            DriftInGround = true, Drift = Hex(0x87827B), DriftDark = Hex(0x76716B),
            Wash = Hex(0x66615F), WashDirt = 0.4f, WashForest = 0.5f, WashBorder = 0.8f,
            Recolour = true,
            Sand = Hex(0x69656A), Dune = Hex(0x8A868A), SaltFlat = Hex(0xA09B9A), Rock = Hex(0x484349),
            Scrub = Hex(0x605D62), ScrubDark = Hex(0x3B383C), Wet = Hex(0x363236),
            ZoneScale = new Vector4(1f, 0.5f, 1f, 0.3f), ZoneAdd = new Vector4(0f, 0f, 0.25f, 0f),
            PropDensity = 0.7f,
            MesaSide = Swatch.Iron, MesaTop = Swatch.RockDark, DuneTint = Swatch.Weathered, RuinsTint = Swatch.RockDark,
            Verge = Hex(0x2C2827),
            VergeStone = Hex(0x5A5450),
            Earth = Hex(0x746D69),
            EarthDark = Hex(0x57514E),
        };

        // Hazards round. Snowed in: the deep drifts (most of the map) are the bright white; the ploughed and trampled
        // ground of the yards is packed grey, so the fast ground reads against the slow; a frozen creek.
        static readonly MapLook Longwinter = new MapLook
        {
            Biome = MapBiome.Snow,
            Scenery = Remap(Swatch.Mesa, Swatch.IceStone, Swatch.MesaLight, Swatch.Snow, Swatch.Brick, Swatch.IceDark, Swatch.Stone, Swatch.Snow,
                Swatch.Rock, Swatch.Snow, Swatch.RockDark, Swatch.IceStone),
            HillColor = Hex(0xE4E9EF),
            Trail = Hex(0x94826E), TrailRut = Hex(0x52473E), TrailHoof = Hex(0x776858),
            ForestFloor = Hex(0xC9D2DC), ForestLitter = Hex(0x6D6A5E), ForestFleck = Hex(0xF3F6FA),
            Detail = Hex(0xC4D3E4), DetailShare = 0.45f,
            Grass = Hex(0xB4BEC9), GrassDark = Hex(0x97A4B2), GrassFleck = Hex(0xD2DAE2), GrassPatch = Hex(0xA29F98),
            DriftInGround = true, Drift = Hex(0xE9EFF6), DriftDark = Hex(0xC7D5E5),
            Wash = Hex(0xC8D2DE), WashDirt = 0.3f, WashForest = 0.45f, WashBorder = 0.9f,
            Recolour = true,
            Sand = Hex(0xD0D9E4), Dune = Hex(0xE6ECF4), SaltFlat = Hex(0xD3DFEA), Rock = Hex(0x85878E),
            Scrub = Hex(0xC8D0DA), ScrubDark = Hex(0x8E988F), Wet = Hex(0x8A9EB1),
            ZoneScale = new Vector4(1f, 1f, 0.6f, 0.15f), ZoneAdd = new Vector4(0.15f, 0.2f, 0f, 0f),
            PropDensity = 0.45f,
            MesaSide = Swatch.Stone, MesaTop = Swatch.Snow, DuneTint = Swatch.Snow, RuinsTint = Swatch.Weathered,
            Water = Hex(0xBAD6E4),
            Verge = Hex(0xFFFFFF),
            VergeStone = Hex(0x74767E),
            Earth = Hex(0xBAC2CC),
            EarthDark = Hex(0x98A2AE),
        };

        // Hazards round. The bayou at night: black-green ground, mud roads, black water, thicket walls.
        static readonly MapLook Bayou = new MapLook
        {
            Biome = MapBiome.River,
            HillColor = Hex(0x4A5541),
            Trail = Hex(0xB5A37E), TrailRut = Hex(0x352D22), TrailHoof = Hex(0x917F5E),
            ForestFloor = Hex(0x4C543C), ForestLitter = Hex(0x262C1E), ForestFleck = Hex(0x47562F),
            Grass = Hex(0x717A58), GrassDark = Hex(0x525E44), GrassFleck = Hex(0x929A68), GrassPatch = Hex(0x6F6650),
            Wash = Hex(0x5C5644), WashDirt = 0.35f, WashForest = 0.55f, WashBorder = 0.85f,
            Recolour = true,
            Sand = Hex(0x716C53), Dune = Hex(0x7E7758), SaltFlat = Hex(0x71745C), Rock = Hex(0x5C584D),
            Scrub = Hex(0x6C7854), ScrubDark = Hex(0x3F4C35), Wet = Hex(0x2E312A),
            ZoneScale = new Vector4(0.3f, 0.2f, 0.4f, 1.2f), ZoneAdd = new Vector4(0f, 0f, 0f, 0.35f),
            PropDensity = 0.6f,
            MesaSide = Swatch.RockDark, MesaTop = Swatch.Juniper, DuneTint = Swatch.Juniper, RuinsTint = Swatch.TimberDark,
            Water = Hex(0x2F4644),
            Night = true, Thicket = true,
            Verge = Hex(0x343B29),
            VergeStone = Hex(0x6C6C58),
            Earth = Hex(0x6A6249),
            EarthDark = Hex(0x484433),
        };

        // Content wave. The railway cut: rust-red iron ground, blue-grey slate walls, cinders along the beds, sage
        // gone silver; sand only in the wash.
        static readonly MapLook Ironhorse = new MapLook
        {
            Biome = MapBiome.Trail,
            Scenery = Remap(Swatch.Mesa, Swatch.IceDark, Swatch.MesaLight, Swatch.RockDark, Swatch.Brick, Swatch.Iron, Swatch.Stone, Swatch.IceStone,
                Swatch.Rock, Swatch.IceDark, Swatch.RockDark, Swatch.Iron),
            HillColor = Hex(0x5E5A60),
            Trail = Hex(0xA39488), TrailRut = Hex(0x453C39), TrailHoof = Hex(0x85766B),
            ForestFloor = Hex(0x6E5A45), ForestLitter = Hex(0x4A3A30), ForestFleck = Hex(0x9AA083),
            Detail = Hex(0x87573F), DetailShare = 0.42f,
            Grass = Hex(0xA07C62), GrassDark = Hex(0x7B5B48), GrassFleck = Hex(0xAAA890), GrassPatch = Hex(0x74645C),
            DriftInGround = true, Drift = Hex(0xDDBB85), DriftDark = Hex(0xC69D66),
            Wash = Hex(0x6A5F5C), WashDirt = 0.5f, WashForest = 0f, WashBorder = 0.5f,
            Recolour = true,
            Sand = Hex(0x9A7660), Dune = Hex(0xBD9C7A), SaltFlat = Hex(0x9A8C84), Rock = Hex(0x5E5C64),
            Scrub = Hex(0x8C7E66), ScrubDark = Hex(0x66675A), Wet = Hex(0x4A3B34),
            ZoneScale = new Vector4(1f, 0.4f, 1.2f, 0.6f), ZoneAdd = new Vector4(0f, 0f, 0.15f, 0f),
            PropDensity = 0.85f,
            MesaSide = Swatch.IceDark, MesaTop = Swatch.RockDark, RuinsTint = Swatch.TimberDark,
            Verge = Hex(0x3E3735),
            VergeStone = Hex(0x7C7A80),
            Earth = Hex(0x9A7A66),
            EarthDark = Hex(0x735848),
        };

        // Content wave. The mill bottoms: deep clover green, plum-dark roads, teal water, a floor of pale boards.
        static readonly MapLook Wheelhouse = new MapLook
        {
            Biome = MapBiome.River,
            Scenery = Remap(Swatch.Mesa, Swatch.Juniper, Swatch.MesaLight, Swatch.Pine, Swatch.Brick, Swatch.RockDark, Swatch.Stone, Swatch.Tuft,
                Swatch.Rock, Swatch.Juniper, Swatch.RockDark, Swatch.Pine),
            HillColor = Hex(0x5D7A4C),
            Trail = Hex(0xC6AC94), TrailRut = Hex(0x553F3B), TrailHoof = Hex(0xA18574),
            ForestFloor = Hex(0x3F5A34), ForestLitter = Hex(0x4A3B2A), ForestFleck = Hex(0xB65A4A),
            Detail = Hex(0x8AA461), DetailShare = 0.5f,
            Grass = Hex(0x6F8C56), GrassDark = Hex(0x507046), GrassFleck = Hex(0xD9C36A), GrassPatch = Hex(0x857E58),
            Salt = Hex(0xB98F62), SaltCrack = Hex(0x8E6A45),
            Wash = Hex(0x7C6A62), WashDirt = 0.3f, WashForest = 0f, WashBorder = 0.55f,
            Recolour = true,
            Sand = Hex(0x86865F), Dune = Hex(0x98A06C), SaltFlat = Hex(0xB6B088), Rock = Hex(0x6F7560),
            Scrub = Hex(0x65834F), ScrubDark = Hex(0x41603A), Wet = Hex(0x3C4A38),
            ZoneScale = new Vector4(0.3f, 0.2f, 0.4f, 1.1f), ZoneAdd = new Vector4(0f, 0f, 0f, 0.3f),
            PropDensity = 0.9f,
            MesaSide = Swatch.RockDark, MesaTop = Swatch.Juniper, RuinsTint = Swatch.Weathered,
            Water = Hex(0x2F7A80),
            Verge = Hex(0x34492C),
            VergeStone = Hex(0x9C9484),
            Earth = Hex(0x93816C),
            EarthDark = Hex(0x6E5E50),
        };

        // The final battle. The hags' bog: peat and dead moss under a green-black sky, black water, grey roads.
        static readonly MapLook Spire = new MapLook
        {
            Biome = MapBiome.Bog,
            Scenery = Remap(Swatch.Mesa, Swatch.Iron, Swatch.MesaLight, Swatch.RockDark, Swatch.Brick, Swatch.FeltBlack, Swatch.Adobe, Swatch.RockDark),
            HillColor = Hex(0x2C3226),
            Trail = Hex(0x7A715E), TrailRut = Hex(0x453E33), TrailHoof = Hex(0x665D4D),
            ForestFloor = Hex(0x363A28), ForestLitter = Hex(0x27261C), ForestFleck = Hex(0x5D6B3A),
            Detail = Hex(0x2F3A2A), DetailShare = 0.35f,
            Grass = Hex(0x566042), GrassDark = Hex(0x3D4732), GrassFleck = Hex(0x7A8A4E), GrassPatch = Hex(0x4A4233),
            Wash = Hex(0x4A4437), WashDirt = 0.5f, WashForest = 0.5f, WashBorder = 0.8f,
            Recolour = true,
            Sand = Hex(0x4E4B39), Dune = Hex(0x565440), SaltFlat = Hex(0x5A6149), Rock = Hex(0x35342F),
            Scrub = Hex(0x4C5A39), ScrubDark = Hex(0x2E3826), Wet = Hex(0x23271F),
            ZoneScale = new Vector4(0.3f, 0.2f, 0.4f, 1.2f), ZoneAdd = new Vector4(0f, 0f, 0f, 0.3f),
            PropDensity = 0.55f,
            MesaSide = Swatch.Iron, MesaTop = Swatch.RockDark, DuneTint = Swatch.Juniper, RuinsTint = Swatch.RockDark,
            Water = Hex(0x10181A),
        };

        public static MapLook For(MapLayout layout)
        {
            switch (layout)
            {
                case MapLayout.OneLane: return OldRoad;
                case MapLayout.ThreeLanes: return Mission;
                case MapLayout.Splitwater: return Splitwater;
                case MapLayout.SawtoothGorge: return Gorge;
                case MapLayout.BitterFlats: return Flats;
                case MapLayout.CrownMesa: return Crown;
                case MapLayout.HoarfrostPass: return Hoarfrost;
                case MapLayout.ThunderheadStrand: return Strand;
                case MapLayout.WindscourPrairie: return Prairie;
                case MapLayout.AshfallCaldera: return Caldera;
                case MapLayout.LongwinterHollow: return Longwinter;
                case MapLayout.HangmossBayou: return Bayou;
                case MapLayout.IronhorseCut: return Ironhorse;
                case MapLayout.Wheelhouse: return Wheelhouse;
                case MapLayout.BlackSpire: return Spire;
                default: return Default;
            }
        }

        /// <summary>The look of the layout this map was made as (a family map reads Badlands in MapDef.Layout).</summary>
        public static MapLook Of(MapDef map) { return map == null ? Default : For(MapTerrainView.LayoutOf(map)); }

        /// <summary>Puts the zone colours on a desert ground material (the ground's or the hills').</summary>
        public void Apply(Material ground)
        {
            if (!Recolour || ground == null) return;
            ground.SetColor("_SandColor", Sand);
            ground.SetColor("_DuneColor", Dune);
            ground.SetColor("_SaltColor", SaltFlat);
            ground.SetColor("_RockColor", Rock);
            ground.SetColor("_ScrubColor", Scrub);
            ground.SetColor("_ScrubDark", ScrubDark);
            ground.SetColor("_WetColor", Wet);
        }

        /// <summary>The zone mix after this layout's lean, each share kept in 0..1.</summary>
        public Vector4 Lean(Vector4 mix)
        {
            return new Vector4(
                Mathf.Clamp01(mix.x * ZoneScale.x + ZoneAdd.x), Mathf.Clamp01(mix.y * ZoneScale.y + ZoneAdd.y),
                Mathf.Clamp01(mix.z * ZoneScale.z + ZoneAdd.z), Mathf.Clamp01(mix.w * ZoneScale.w + ZoneAdd.w));
        }
    }
}
