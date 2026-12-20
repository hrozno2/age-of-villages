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
        /// <summary>The rock of the far scenery (edge buttes, the mesa ring, the mountains): a swatch remap, null for the
        /// desert's own red rock. See <see cref="Remap"/>.</summary>
        public Swatch[] Scenery;
        /// <summary>The hills beyond the map on the plain lit ground (no desert shader): a flat colour, or clear to keep
        /// the desert tile.</summary>
        public Color HillColor = Color.clear;
        /// <summary>A lane trail's packed surface, its wagon ruts and the hoof-worn middle.</summary>
        public Color Trail = Palette.Trail, TrailRut = Palette.TrailRut, TrailHoof = Palette.TrailHoof;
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
        public static readonly MapLook Default = new MapLook();

        // The one road: pale, dusty sage country with dead trees along it.
        static readonly MapLook OldRoad = new MapLook
        {
            Biome = MapBiome.Trail,
            Grass = Hex(0xB0A674), GrassDark = Hex(0x8B875A), GrassPatch = Hex(0xC2AA80),
            ZoneScale = new Vector4(1.2f, 0.9f, 0.5f, 1f),
            ForestFloor = Hex(0x6A6642), Detail = Hex(0xC9BE8C), DetailShare = 0.25f,
        };

        // The mission valley: greener, oak and cypress, old adobe.
        static readonly MapLook Mission = new MapLook
        {
            Biome = MapBiome.Mission,
            Grass = Hex(0xA1A258), GrassDark = Hex(0x717C3F), GrassFleck = Hex(0xBDB868),
            ZoneScale = new Vector4(0.6f, 0.4f, 0.8f, 1.2f), ZoneAdd = new Vector4(0f, 0f, 0f, 0.08f),
            ForestFloor = Hex(0x4C5A34), ForestFleck = Hex(0x2E6B45), Detail = Hex(0x7F8C46), DetailShare = 0.3f,
        };

        // River country: greener scrub by the water.
        static readonly MapLook Splitwater = new MapLook
        {
            Biome = MapBiome.River,
            ForestFloor = Hex(0x5B6638), ForestFleck = Hex(0x8F9C42), Detail = Hex(0x7E8B45), DetailShare = 0.3f,
            Grass = Hex(0xA09E5C), GrassDark = Hex(0x74793F),
            ZoneScale = new Vector4(0.7f, 0.6f, 0.8f, 1.2f), ZoneAdd = new Vector4(0f, 0f, 0f, 0.1f),
        };

        // Red canyon: rock everywhere, little scrub.
        static readonly MapLook Gorge = new MapLook
        {
            Biome = MapBiome.Canyon,
            ForestFloor = Hex(0x7A5B3C), ForestLitter = Hex(0x6B4630), ForestFleck = Hex(0x8B8A52),
            Trail = Hex(0xD3A983), TrailRut = Hex(0x7C4F38), TrailHoof = Hex(0xB98866),
            Detail = Hex(0xB8734E), DetailShare = 0.22f,
            Grass = Hex(0xAB9460), GrassDark = Hex(0x86693F),
            ZoneScale = new Vector4(1f, 0.5f, 1.3f, 0.7f), ZoneAdd = new Vector4(0f, 0f, 0.2f, 0f),
        };

        // The salt pan: the salt is painted into the ground (no white sheet of squares), golden dunes on it, a dry rim.
        static readonly MapLook Flats = new MapLook
        {
            Biome = MapBiome.Salt,
            Scenery = Remap(Swatch.Mesa, Swatch.Rock, Swatch.MesaLight, Swatch.Canvas, Swatch.Brick, Swatch.Stone),
            ForestFloor = Hex(0x8B8462), ForestLitter = Hex(0xA8987F), ForestFleck = Hex(0xD9D2C0),
            Trail = Hex(0xE2D6BC), TrailRut = Hex(0x9A8A72), TrailHoof = Hex(0xCDBFA2),
            Detail = Hex(0xE4DDCD), DetailShare = 0.25f,
            Grass = Hex(0xB1A26A), GrassDark = Hex(0x8C7F4E),
            DriftInGround = true, Drift = Hex(0xCDA662), DriftDark = Hex(0xB48C4E),
            ZoneScale = new Vector4(0.6f, 1.2f, 0.7f, 0.6f), ZoneAdd = new Vector4(0f, 0.15f, 0f, 0f),
            PropDensity = 0.8f,
        };

        // Mesa country: as Badlands but redder.
        static readonly MapLook Crown = new MapLook
        {
            Biome = MapBiome.Mesa,
            Grass = Hex(0xB39A60), GrassDark = Hex(0x8C6F45), GrassPatch = Hex(0xBC8A62),
            ForestFloor = Hex(0x6B5A38), Detail = Hex(0xB07A55), DetailShare = 0.2f,
            ZoneScale = new Vector4(0.8f, 0.6f, 1.2f, 1f), ZoneAdd = new Vector4(0f, 0f, 0.12f, 0f),
        };

        // Snow: white ground with blue-shadowed drifts, grey rock capped white, ice on the tarn, slush on the roads.
        static readonly MapLook Hoarfrost = new MapLook
        {
            Biome = MapBiome.Snow,
            Scenery = Remap(Swatch.Mesa, Swatch.IceStone, Swatch.MesaLight, Swatch.Snow, Swatch.Brick, Swatch.IceDark, Swatch.Stone, Swatch.Snow,
                Swatch.Rock, Swatch.Snow, Swatch.RockDark, Swatch.IceStone),
            HillColor = Hex(0xE4E9EF),
            Trail = Hex(0xC6C7C4), TrailRut = Hex(0x857F78), TrailHoof = Hex(0xAEACA6),
            ForestFloor = Hex(0xC9D2DC), ForestLitter = Hex(0x6D6A5E), ForestFleck = Hex(0xF3F6FA),
            Detail = Hex(0xC4D3E4), DetailShare = 0.45f,
            Grass = Hex(0xECEFF3), GrassDark = Hex(0xD3DAE2), GrassFleck = Hex(0xF8FAFC), GrassPatch = Hex(0xD9DEE4),
            DriftInGround = true, Drift = Hex(0xBFD0E2), DriftDark = Hex(0xA9BDD3),
            Wash = Hex(0xDDE2E8), WashDirt = 0.6f, WashForest = 0.4f, WashBorder = 0.85f,
            Recolour = true,
            Sand = Hex(0xE6EAEF), Dune = Hex(0xF4F6F9), SaltFlat = Hex(0xD6E2EC), Rock = Hex(0x8C8D93),
            Scrub = Hex(0xE0E4E8), ScrubDark = Hex(0x97A096), Wet = Hex(0x8FA3B5),
            ZoneScale = new Vector4(1f, 1f, 0.8f, 0.25f), ZoneAdd = new Vector4(0.1f, 0.2f, 0f, 0f),
            PropDensity = 0.6f,
            MesaSide = Swatch.Stone, MesaTop = Swatch.Canvas, DuneTint = Swatch.Canvas, RuinsTint = Swatch.Stone,
            Water = Hex(0xBAD6E4),
        };

        // Storm shore: dull sea-grass, wet dark sand, pale beach dunes, a darker sea.
        static readonly MapLook Strand = new MapLook
        {
            Biome = MapBiome.Shore,
            Scenery = Remap(Swatch.Mesa, Swatch.RockDark, Swatch.MesaLight, Swatch.Rock, Swatch.Brick, Swatch.IceDark, Swatch.Stone, Swatch.IceStone),
            HillColor = Hex(0x8C8C74),
            Trail = Hex(0xC7B58F), TrailRut = Hex(0x6E624E), TrailHoof = Hex(0xA99A7A),
            ForestFloor = Hex(0x5E6644), Detail = Hex(0xC8BC94), DetailShare = 0.3f,
            Grass = Hex(0x8F9868), GrassDark = Hex(0x6E7955), GrassFleck = Hex(0xA9AE78), GrassPatch = Hex(0xA89878),
            DriftInGround = true, Drift = Hex(0xD9C08E), DriftDark = Hex(0xC2A877),
            Wash = Hex(0x8C8474), WashDirt = 0.22f, WashForest = 0f, WashBorder = 0.45f,
            Recolour = true,
            Sand = Hex(0xB39D7A), Dune = Hex(0xD0BA8C), SaltFlat = Hex(0xC9C5B8), Rock = Hex(0x7B7468),
            Scrub = Hex(0x92996B), ScrubDark = Hex(0x5C6B45), Wet = Hex(0x5A5142),
            ZoneScale = new Vector4(1f, 0.6f, 0.5f, 1.1f), ZoneAdd = new Vector4(0.08f, 0f, 0f, 0f),
            PropDensity = 0.7f,
            MesaSide = Swatch.RockDark, MesaTop = Swatch.Rock,
            Water = Hex(0x4C7684),
        };

        // Prairie: golden grass end to end, grass-topped bluffs, hardly a bare patch.
        static readonly MapLook Prairie = new MapLook
        {
            Biome = MapBiome.Prairie,
            Scenery = Remap(Swatch.Mesa, Swatch.Tuft, Swatch.MesaLight, Swatch.Hay, Swatch.Brick, Swatch.Rock, Swatch.Stone, Swatch.Hay,
                Swatch.Rock, Swatch.Tuft, Swatch.RockDark, Swatch.Juniper),
            HillColor = Hex(0xBBA658),
            ForestFloor = Hex(0x857F3E), ForestLitter = Hex(0x6E5A34), ForestFleck = Hex(0xD7B45E),
            Detail = Hex(0xDCC66A), DetailShare = 0.55f,
            Grass = Hex(0xB9A650), GrassDark = Hex(0x9A9046), GrassFleck = Hex(0xD3BF63), GrassPatch = Hex(0xC8AB6E),
            Wash = Hex(0xB9A36A), WashDirt = 0.15f, WashForest = 0f, WashBorder = 0.6f,
            Recolour = true,
            Sand = Hex(0xC2A86A), Dune = Hex(0xCDB472), SaltFlat = Hex(0xCDBE8E), Rock = Hex(0x9A7A58),
            Scrub = Hex(0xB4A455), ScrubDark = Hex(0x7C7A3A), Wet = Hex(0x6B5A3C),
            ZoneScale = new Vector4(0.3f, 0.2f, 0.5f, 1f), ZoneAdd = new Vector4(0f, 0f, 0f, 0.35f),
            MesaSide = Swatch.Rock, MesaTop = Swatch.Tuft,
        };

        // Ash: grey ground, paler ash drifts, black rock, dark roads.
        static readonly MapLook Caldera = new MapLook
        {
            Biome = MapBiome.Ash,
            Scenery = Remap(Swatch.Mesa, Swatch.Iron, Swatch.MesaLight, Swatch.RockDark, Swatch.Brick, Swatch.FeltBlack, Swatch.Stone, Swatch.RockDark,
                Swatch.Rock, Swatch.Iron, Swatch.RockDark, Swatch.FeltBlack),
            HillColor = Hex(0x4E4945),
            Trail = Hex(0x8C857B), TrailRut = Hex(0x3B3632), TrailHoof = Hex(0x756F67),
            ForestFloor = Hex(0x45413D), ForestLitter = Hex(0x2D2824), ForestFleck = Hex(0x8B867F),
            Detail = Hex(0x3F3A37), DetailShare = 0.4f,
            Grass = Hex(0x6C6761), GrassDark = Hex(0x57524E), GrassFleck = Hex(0x8B867F), GrassPatch = Hex(0x7A746C),
            DriftInGround = true, Drift = Hex(0x87827B), DriftDark = Hex(0x76716B),
            Wash = Hex(0x5F5A55), WashDirt = 0.72f, WashForest = 0.5f, WashBorder = 0.8f,
            Recolour = true,
            Sand = Hex(0x6E6862), Dune = Hex(0x8D8780), SaltFlat = Hex(0xA39D95), Rock = Hex(0x4B4440),
            Scrub = Hex(0x645F58), ScrubDark = Hex(0x3E3A36), Wet = Hex(0x3A3431),
            ZoneScale = new Vector4(1f, 0.5f, 1f, 0.3f), ZoneAdd = new Vector4(0f, 0f, 0.25f, 0f),
            PropDensity = 0.7f,
            MesaSide = Swatch.Iron, MesaTop = Swatch.RockDark, DuneTint = Swatch.Weathered, RuinsTint = Swatch.RockDark,
        };

        // Hazards round. Snowed in: the deep drifts (most of the map) are the bright white; the ploughed and trampled
        // ground of the yards is packed grey, so the fast ground reads against the slow; a frozen creek.
        static readonly MapLook Longwinter = new MapLook
        {
            Biome = MapBiome.Snow,
            Scenery = Remap(Swatch.Mesa, Swatch.IceStone, Swatch.MesaLight, Swatch.Snow, Swatch.Brick, Swatch.IceDark, Swatch.Stone, Swatch.Snow,
                Swatch.Rock, Swatch.Snow, Swatch.RockDark, Swatch.IceStone),
            HillColor = Hex(0xE4E9EF),
            Trail = Hex(0xC6C7C4), TrailRut = Hex(0x857F78), TrailHoof = Hex(0xAEACA6),
            ForestFloor = Hex(0xC9D2DC), ForestLitter = Hex(0x6D6A5E), ForestFleck = Hex(0xF3F6FA),
            Detail = Hex(0xC4D3E4), DetailShare = 0.45f,
            Grass = Hex(0xC6C9C8), GrassDark = Hex(0xAEB3B5), GrassFleck = Hex(0xDDE1E3), GrassPatch = Hex(0xA9A59C),
            DriftInGround = true, Drift = Hex(0xF4F7FA), DriftDark = Hex(0xDCE6F0),
            Wash = Hex(0xD6DCE3), WashDirt = 0.3f, WashForest = 0.45f, WashBorder = 0.9f,
            Recolour = true,
            Sand = Hex(0xE2E7ED), Dune = Hex(0xF4F6F9), SaltFlat = Hex(0xD3DFEA), Rock = Hex(0x85878E),
            Scrub = Hex(0xDDE2E7), ScrubDark = Hex(0x8E988F), Wet = Hex(0x8A9EB1),
            ZoneScale = new Vector4(1f, 1f, 0.6f, 0.15f), ZoneAdd = new Vector4(0.15f, 0.2f, 0f, 0f),
            PropDensity = 0.45f,
            MesaSide = Swatch.Stone, MesaTop = Swatch.Snow, DuneTint = Swatch.Snow, RuinsTint = Swatch.Weathered,
            Water = Hex(0xBAD6E4),
        };

        // Hazards round. The bayou at night: black-green ground, mud roads, black water, thicket walls.
        static readonly MapLook Bayou = new MapLook
        {
            Biome = MapBiome.River,
            HillColor = Hex(0x232A20),
            Trail = Hex(0x4A4234), TrailRut = Hex(0x2A251D), TrailHoof = Hex(0x3D372B),
            ForestFloor = Hex(0x27301F), ForestLitter = Hex(0x1E2218), ForestFleck = Hex(0x47562F),
            Grass = Hex(0x3F4A33), GrassDark = Hex(0x2C3626), GrassFleck = Hex(0x596B3E), GrassPatch = Hex(0x3B352A),
            Wash = Hex(0x2E2A22), WashDirt = 0.5f, WashForest = 0.55f, WashBorder = 0.85f,
            Recolour = true,
            Sand = Hex(0x3D3A2C), Dune = Hex(0x4A4633), SaltFlat = Hex(0x4D5140), Rock = Hex(0x2F2D29),
            Scrub = Hex(0x3E4D31), ScrubDark = Hex(0x222B1E), Wet = Hex(0x1C1F1B),
            ZoneScale = new Vector4(0.3f, 0.2f, 0.4f, 1.2f), ZoneAdd = new Vector4(0f, 0f, 0f, 0.35f),
            PropDensity = 0.6f,
            MesaSide = Swatch.Pine, MesaTop = Swatch.Juniper, DuneTint = Swatch.Juniper, RuinsTint = Swatch.TimberDark,
            Water = Hex(0x141C1E),
            Night = true, Thicket = true,
        };

        // Content wave. The railway cut: rust-red iron ground, blue-grey slate walls, cinders along the beds, sage
        // gone silver; sand only in the wash.
        static readonly MapLook Ironhorse = new MapLook
        {
            Biome = MapBiome.Trail,
            Scenery = Remap(Swatch.Mesa, Swatch.IceDark, Swatch.MesaLight, Swatch.RockDark, Swatch.Brick, Swatch.Iron, Swatch.Stone, Swatch.IceStone,
                Swatch.Rock, Swatch.IceDark, Swatch.RockDark, Swatch.Iron),
            HillColor = Hex(0x5E5A60),
            Trail = Hex(0x7D6F66), TrailRut = Hex(0x453C38), TrailHoof = Hex(0x675B53),
            ForestFloor = Hex(0x6E5A45), ForestLitter = Hex(0x4A3A30), ForestFleck = Hex(0x9AA083),
            Detail = Hex(0x8E5136), DetailShare = 0.42f,
            Grass = Hex(0xA9714C), GrassDark = Hex(0x865036), GrassFleck = Hex(0xA8A98A), GrassPatch = Hex(0x6F5A52),
            DriftInGround = true, Drift = Hex(0xDDBB85), DriftDark = Hex(0xC69D66),
            Wash = Hex(0x6A5F5C), WashDirt = 0.5f, WashForest = 0f, WashBorder = 0.5f,
            Recolour = true,
            Sand = Hex(0xA87350), Dune = Hex(0xC79A6C), SaltFlat = Hex(0x9A8C84), Rock = Hex(0x5C5A63),
            Scrub = Hex(0x95805F), ScrubDark = Hex(0x6B6B55), Wet = Hex(0x4A3B34),
            ZoneScale = new Vector4(1f, 0.4f, 1.2f, 0.6f), ZoneAdd = new Vector4(0f, 0f, 0.15f, 0f),
            PropDensity = 0.85f,
            MesaSide = Swatch.IceDark, MesaTop = Swatch.RockDark, RuinsTint = Swatch.TimberDark,
        };

        // Content wave. The mill bottoms: deep clover green, plum-dark roads, teal water, a floor of pale boards.
        static readonly MapLook Wheelhouse = new MapLook
        {
            Biome = MapBiome.River,
            Scenery = Remap(Swatch.Mesa, Swatch.Juniper, Swatch.MesaLight, Swatch.Pine, Swatch.Brick, Swatch.RockDark, Swatch.Stone, Swatch.Tuft,
                Swatch.Rock, Swatch.Juniper, Swatch.RockDark, Swatch.Pine),
            HillColor = Hex(0x5D7A4C),
            Trail = Hex(0xA88C78), TrailRut = Hex(0x5C4540), TrailHoof = Hex(0x8C7265),
            ForestFloor = Hex(0x3F5A34), ForestLitter = Hex(0x4A3B2A), ForestFleck = Hex(0xB65A4A),
            Detail = Hex(0x8FAE5A), DetailShare = 0.5f,
            Grass = Hex(0x6F9150), GrassDark = Hex(0x4F7340), GrassFleck = Hex(0xD9C36A), GrassPatch = Hex(0x8A8252),
            Salt = Hex(0xB98F62), SaltCrack = Hex(0x8E6A45),
            Wash = Hex(0x7C6A62), WashDirt = 0.3f, WashForest = 0f, WashBorder = 0.55f,
            Recolour = true,
            Sand = Hex(0x8C8A5C), Dune = Hex(0x9FA566), SaltFlat = Hex(0xB6B088), Rock = Hex(0x6F7560),
            Scrub = Hex(0x64864A), ScrubDark = Hex(0x3F5F36), Wet = Hex(0x3C4A38),
            ZoneScale = new Vector4(0.3f, 0.2f, 0.4f, 1.1f), ZoneAdd = new Vector4(0f, 0f, 0f, 0.3f),
            PropDensity = 0.9f,
            MesaSide = Swatch.RockDark, MesaTop = Swatch.Juniper, RuinsTint = Swatch.Weathered,
            Water = Hex(0x2F7A80),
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
