using UnityEngine;

namespace AgeOfVillages.View
{
    // The core game's build board (owner, 24 Dec): a town's build shows on its buildings. Like a people's look it is
    // baked into the one body mesh while the shape is built, cached per (kind, owner, skin, race, look): the roofs are
    // repainted (MeshKit.Remap, after the people's own repaint) and one small prop stands on every building of two tiles
    // or more. No objects, materials or draw calls are added; a town without a build takes none of these steps.
    //   ironroofs      dark iron roofs, and a smoking iron stack at a back corner
    //   redbarns       red barn roofs, a white rail fence at the front with a banner on a pole
    //   stripedcanvas  canvas roofs, and a lantern on a post under a striped awning at a front corner
    public static partial class PlaceholderModels
    {
        public const string IronRoofs = "ironroofs", RedBarns = "redbarns", StripedCanvas = "stripedcanvas";

        static readonly string[] boardLooks = new string[8];

        /// <summary>The build board's look for this owner's buildings (null for none). Models made from now on wear it;
        /// the views ask for new ones (BuildingViews).</summary>
        public static void SetBoardLook(int owner, string look)
        {
            if (owner < 0 || owner >= boardLooks.Length) return;
            boardLooks[owner] = KnownLook(look) ? look : null;
        }

        public static string BoardLookOf(int owner) { return owner >= 0 && owner < boardLooks.Length ? boardLooks[owner] : null; }

        static bool KnownLook(string look) { return look == IronRoofs || look == RedBarns || look == StripedCanvas; }

        // Walls and gates meet their neighbours edge to edge, and keep the town's plain look.
        static bool BoardLooks(string id) { return id != "wall" && id != "gate" && id != "latticespire"; }

        // The cache key's look part: empty without a build, so those keys (and meshes) are the ones from before.
        static string BoardLookKey(int owner, string id)
        {
            var look = BoardLooks(id) ? BoardLookOf(owner) : null;
            return look == null ? "" : ":" + look;
        }

        static Swatch[] ironRemap, barnRemap, canvasRemap;

        static Swatch[] LookRemap(string look)
        {
            switch (look)
            {
                case IronRoofs: return ironRemap ?? (ironRemap = RoofRemap(Swatch.Iron));
                case RedBarns: return barnRemap ?? (barnRemap = RoofRemap(Swatch.BarnRed));
                case StripedCanvas: return canvasRemap ?? (canvasRemap = RoofRemap(Swatch.Canvas));
                default: return null;
            }
        }

        // The roofing swatches (tin, shingle, silvered shakes) all painted one colour; every other swatch stays itself.
        static Swatch[] RoofRemap(Swatch roof)
        {
            var map = new Swatch[Swatches.Count];
            for (int i = 0; i < map.Length; i++) map[i] = (Swatch)i;
            map[(int)Swatch.Tin] = map[(int)Swatch.Shingle] = map[(int)Swatch.Cedar] = roof;
            return map;
        }

        /// <summary>The people's repaint with the build's roofs over it (either may be null).</summary>
        static Swatch[] WithBoardLook(Swatch[] race, string id, int owner)
        {
            var look = BoardLooks(id) ? LookRemap(BoardLookOf(owner)) : null;
            if (look == null) return race;
            if (race == null) return look;
            var map = new Swatch[race.Length];
            for (int i = 0; i < map.Length; i++) map[i] = look[(int)race[i]];
            return map;
        }

        /// <summary>The build's prop on a building of two tiles or more; returns the height of its top.</summary>
        static float BoardProp(Spec s, string id, int owner, Vector2 fp, float h)
        {
            var look = BoardLooks(id) ? BoardLookOf(owner) : null;
            if (look == null || fp.x < 2f || fp.y < 2f || id.EndsWith("tower", System.StringComparison.Ordinal)) return 0f; // not on a tower, whose gun turns
            float hx = fp.x * 0.5f, hz = fp.y * 0.5f;
            switch (look)
            {
                case IronRoofs:
                {
                    // A riveted iron stack at the back corner, standing well over the roof, smoking.
                    var at = new Vector3(hx - 0.16f, 0f, hz - 0.16f);
                    float tall = Mathf.Max(1.6f, h + 0.45f);
                    Chimney(s, at, 0.17f, tall, Swatch.Iron, Swatch.FeltBlack);
                    body.Block(at + Vector3.up * (tall * 0.7f), new Vector3(0.2f, 0.04f, 0.2f), Swatch.FeltBlack);
                    return tall;
                }
                case RedBarns:
                {
                    // A white rail fence along the front's left half, and a banner on a pole at its end.
                    float z = -hz + 0.06f, x0 = -hx + 0.05f, x1 = -0.2f;
                    int posts = 4;
                    for (int i = 0; i < posts; i++)
                    {
                        float x = Mathf.Lerp(x0, x1, i / (posts - 1f));
                        body.Block(new Vector3(x, 0f, z), new Vector3(0.05f, 0.34f, 0.05f), Swatch.Whitewash);
                    }
                    body.Beam(new Vector3(x0, 0.27f, z), new Vector3(x1, 0.27f, z), 0.035f, Swatch.Whitewash);
                    body.Beam(new Vector3(x0, 0.15f, z), new Vector3(x1, 0.15f, z), 0.035f, Swatch.Whitewash);
                    FlagPole(s, new Vector3(x0, 0f, z), 1.25f);
                    return 1.25f;
                }
                case StripedCanvas:
                {
                    // A lantern on a post at the front right corner, under a little awning of red and canvas stripes.
                    var at = new Vector3(hx - 0.08f, 0f, -hz + 0.08f);
                    body.Beam(at, at + Vector3.up * 1.15f, 0.06f, Swatch.TimberDark);
                    body.Beam(at + Vector3.up * 1.05f, at + new Vector3(-0.2f, 1.05f, 0f), 0.04f, Swatch.TimberDark);
                    LampBox(at + new Vector3(-0.2f, 0.84f, 0f));
                    for (int i = 0; i < 4; i++)
                        body.Block(at + new Vector3(-0.3f + i * 0.085f, 1.15f, 0f), new Vector3(0.085f, 0.035f, 0.34f), i % 2 == 0 ? Swatch.BarnRed : Swatch.Canvas);
                    return 1.2f;
                }
                default:
                    return 0f;
            }
        }
    }
}
