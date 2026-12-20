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
    /// Badlands and the two old maps use <see cref="Default"/>, which is exactly the look they had.
    /// </summary>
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

        static Color Hex(int rgb) { return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f); }

        /// <summary>Badlands, One Lane and Three Lanes: the look as it always was.</summary>
        public static readonly MapLook Default = new MapLook();

        // River country: greener scrub by the water.
        static readonly MapLook Splitwater = new MapLook
        {
            Grass = Hex(0xA09E5C), GrassDark = Hex(0x74793F),
            ZoneScale = new Vector4(0.7f, 0.6f, 0.8f, 1.2f), ZoneAdd = new Vector4(0f, 0f, 0f, 0.1f),
        };

        // Red canyon: rock everywhere, little scrub.
        static readonly MapLook Gorge = new MapLook
        {
            Grass = Hex(0xAB9460), GrassDark = Hex(0x86693F),
            ZoneScale = new Vector4(1f, 0.5f, 1.3f, 0.7f), ZoneAdd = new Vector4(0f, 0f, 0.2f, 0f),
        };

        // The salt pan: the salt is painted into the ground (no white sheet of squares), golden dunes on it, a dry rim.
        static readonly MapLook Flats = new MapLook
        {
            Grass = Hex(0xB1A26A), GrassDark = Hex(0x8C7F4E),
            DriftInGround = true, Drift = Hex(0xCDA662), DriftDark = Hex(0xB48C4E),
            ZoneScale = new Vector4(0.6f, 1.2f, 0.7f, 0.6f), ZoneAdd = new Vector4(0f, 0.15f, 0f, 0f),
            PropDensity = 0.8f,
        };

        // Mesa country: as Badlands but redder.
        static readonly MapLook Crown = new MapLook
        {
            ZoneScale = new Vector4(0.8f, 0.6f, 1.2f, 1f), ZoneAdd = new Vector4(0f, 0f, 0.12f, 0f),
        };

        // Snow: white ground with blue-shadowed drifts, grey rock capped white, ice on the tarn, slush on the roads.
        static readonly MapLook Hoarfrost = new MapLook
        {
            Grass = Hex(0xECEFF3), GrassDark = Hex(0xD3DAE2), GrassFleck = Hex(0xF8FAFC), GrassPatch = Hex(0xD9DEE4),
            DriftInGround = true, Drift = Hex(0xBFD0E2), DriftDark = Hex(0xA9BDD3),
            Wash = Hex(0xDDE2E8), WashDirt = 0.32f, WashForest = 0.4f, WashBorder = 0.85f,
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
            Grass = Hex(0x6C6761), GrassDark = Hex(0x57524E), GrassFleck = Hex(0x8B867F), GrassPatch = Hex(0x7A746C),
            DriftInGround = true, Drift = Hex(0x9D988F), DriftDark = Hex(0x89847C),
            Wash = Hex(0x5F5A55), WashDirt = 0.42f, WashForest = 0.5f, WashBorder = 0.8f,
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

        public static MapLook For(MapLayout layout)
        {
            switch (layout)
            {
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
