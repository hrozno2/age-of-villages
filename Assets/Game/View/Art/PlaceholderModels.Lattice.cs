using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The Ancient Elves' look. Their town on top of the shared shapes: white stone walls, deep blue roofs and fronts
    /// (where a roof is not the side's colour), gold for every beam and trim; the walls draw in a little as they rise; on
    /// the roof a slim white needle with a gold collar holds a blue crystal, and gold wires run from it down to the
    /// roof's corners. Their figures: pale, long-eared, white hair to the back, a gold circlet with a blue stone. Also
    /// the Spire, and the echo of a recalled tower: the same tower in pale ice blue, as if cut from light.
    /// </summary>
    public static partial class PlaceholderModels
    {
        const string LatticeRace = "ancient_elf";

        static Swatch[] latticeRemap, echoRemap;
        static bool echoNow;

        static Swatch[] LatticeRemap()
        {
            return latticeRemap ?? (latticeRemap = MakeRemap(
                Swatch.Timber, Swatch.Birch, Swatch.Weathered, Swatch.Snow, Swatch.Adobe, Swatch.Snow, Swatch.Plank, Swatch.Birch,
                Swatch.Brick, Swatch.IceStone, Swatch.Stone, Swatch.Snow, Swatch.TimberDark, Swatch.Brass,
                Swatch.Paint, Swatch.Lapis, Swatch.Shingle, Swatch.Lapis, Swatch.Cedar, Swatch.Lapis, Swatch.Canvas, Swatch.Snow, Swatch.Copper, Swatch.Brass));
        }

        static Swatch[] EchoRemap()
        {
            if (echoRemap != null) return echoRemap;
            echoRemap = new Swatch[Swatches.Count];
            for (int i = 0; i < echoRemap.Length; i++)
            {
                var s = (Swatch)i;
                bool side = s == Swatch.TeamRed || s == Swatch.TeamRedDark || s == Swatch.TeamBlue || s == Swatch.TeamBlueDark || s == Swatch.Neutral;
                echoRemap[i] = side ? s : Swatches.ColorOf(s).grayscale > 0.5f ? Swatch.SkinGlacian : Swatch.Electric;
            }
            return echoRemap;
        }

        // The tower an echo copies, built as ever with every material but the side's colour gone pale.
        static Spec EchoBuilding(string id, int owner, string skin)
        {
            echoNow = true;
            try { return BuildBuilding(id.Substring(Sim.Lattice.EchoPrefix.Length), owner, skin); }
            finally { echoNow = false; }
        }

        static Vector3 LatticeWarp(Vector3 p, float t)
        {
            float k = 1.01f - 0.08f * t;
            return new Vector3(p.x * k, p.y * 1.05f, p.z * k);
        }

        /// <summary>Dresses the building in body (already in their proportions) as one of theirs; returns the height of its tip.</summary>
        static float LatticeTown(Vector2 fp, float k, bool roofed, RoofBox r, float h)
        {
            float tall = Mathf.Max(0.4f * h, 0.74f * k);
            if (!roofed)
            {
                var corner = BackCorner(fp, fp.x * 0.36f);
                body.Cylinder(corner, 0.17f * k, 0.15f * k, 0.12f * k, 8, Swatch.IceStone, Swatch.Snow);
                return Needle(corner + Vector3.up * (0.1f * k), Mathf.Max(tall, 1.15f * k), k);
            }
            // On the roof itself: a flagpole or a cone's point is narrower than the needle's foot.
            float seat = 0f;
            for (int c = 0; c < 4; c++) seat = Mathf.Max(seat, body.HeightAt(r.P.x + (c < 2 ? 0.1f : -0.1f) * k, r.P.z + (c % 2 == 0 ? 0.1f : -0.1f) * k));
            var at = new Vector3(r.P.x, Mathf.Min(r.P.y, Mathf.Max(seat, r.P.y * 0.6f)) - 0.05f, r.P.z);
            float tip = Needle(at, tall, k);
            // The gold wires: from under the crystal to each corner of the roof, a small white post where each is made fast.
            var top = at + Vector3.up * (tall * 0.62f);
            for (int c = 0; c < 4; c++)
            {
                float sx = c == 0 || c == 3 ? -1f : 1f, sz = c < 2 ? -1f : 1f;
                float x = (sx < 0f ? r.X0 : r.X1) - sx * 0.08f, z = (sz < 0f ? r.Z0 : r.Z1) - sz * 0.08f;
                float y = body.HeightAt(x, z);
                if (y < 0.5f || y > r.P.y + 0.05f) continue;
                var foot = new Vector3(x, y - 0.02f, z);
                body.Block(foot, new Vector3(0.08f, 0.18f, 0.08f) * k, Swatch.Snow, Swatch.Brass);
                body.Beam(foot + Vector3.up * (0.16f * k), top, 0.026f, Swatch.GoldFleck);
            }
            return tip;
        }

        // A slim white needle, a gold collar two thirds of the way up and a blue crystal standing clear of its point.
        static float Needle(Vector3 at, float tall, float k)
        {
            float w = 0.11f * k;
            body.Cylinder(at, w, w * 0.3f, tall * 0.62f, 4, Swatch.Snow, Swatch.Snow, true, 45f);
            body.Cylinder(at + Vector3.up * (tall * 0.36f), w * 0.95f, w * 0.95f, 0.05f * k, 6, Swatch.Brass, Swatch.Brass);
            return Gem(at + Vector3.up * (tall * 0.64f), tall * 0.4f, Swatch.Electric);
        }

        // A crystal: two four-sided points, the upper one the longer. Returns the height of its tip.
        static float Gem(Vector3 at, float tall, Swatch s)
        {
            float r = tall * 0.24f;
            body.Cylinder(at, 0f, r, tall * 0.36f, 4, s, s, false, 45f);
            body.Cylinder(at + Vector3.up * (tall * 0.36f), r, 0f, tall * 0.64f, 4, s, s, false, 45f);
            return at.y + tall;
        }

        /// <summary>The Spire, one tile: a stepped white foot in the side's colour, a tall four-sided needle wound with gold,
        /// three gold arms, and a blue crystal held between their tips.</summary>
        static void LatticeSpire(Swatch team)
        {
            body.Cylinder(Vector3.zero, 0.44f, 0.4f, 0.12f, 8, Swatch.Lapis, Swatch.Snow);
            body.Cylinder(new Vector3(0, 0.12f, 0), 0.33f, 0.31f, 0.1f, 8, team, team);
            body.Cylinder(new Vector3(0, 0.22f, 0), 0.22f, 0.08f, 1.35f, 4, Swatch.Snow, Swatch.Snow, true, 45f);
            for (int i = 0; i < 3; i++)
            {
                float y = 0.42f + i * 0.36f, w = Mathf.Lerp(0.22f, 0.08f, (y - 0.22f) / 1.35f) + 0.025f;
                body.Cylinder(new Vector3(0, y, 0), w, w, 0.05f, 4, i == 1 ? Swatch.Lapis : Swatch.Brass, Swatch.Brass, true, 45f);
            }
            for (int i = 0; i < 3; i++)
            {
                float a = (90f + i * 120f) * Mathf.Deg2Rad;
                var o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var knee = new Vector3(0, 1.62f, 0) + o * 0.24f;
                body.Beam(new Vector3(0, 1.4f, 0), knee, 0.045f, Swatch.Brass);
                body.Beam(knee, new Vector3(0, 2.12f, 0) + o * 0.13f, 0.035f, Swatch.GoldFleck);
            }
            Gem(new Vector3(0, 1.62f, 0), 0.72f, Swatch.Electric);
        }

        // Long swept ears, white hair to the middle of the back, a gold circlet with a blue stone at the brow.
        static void LatticeHead(float y, float r)
        {
            Rod(new Vector3(-r * 0.8f, y - r * 0.1f, 0f), new Vector3(-r * 2.4f, y + r * 0.25f, -r * 0.8f), r * 0.4f, r * 0.04f, skinNow);
            Rod(new Vector3(r * 0.8f, y - r * 0.1f, 0f), new Vector3(r * 2.4f, y + r * 0.25f, -r * 0.8f), r * 0.4f, r * 0.04f, skinNow);
            f.Taper(new Vector3(0, y - r * 3.2f, -r * 0.85f), new Vector2(r * 0.8f, r * 0.3f), new Vector2(r * 1.9f, r * 0.75f), r * 3.6f, Swatch.Snow, Swatch.Snow);
            f.Cylinder(new Vector3(0, y + r * 0.28f, 0), r * 1.14f, r * 1.14f, r * 0.2f, 6, Swatch.GoldFleck, Swatch.GoldFleck, false);
            f.Quad(new Vector3(r * 0.22f, y + r * 0.36f, r * 1.16f), new Vector3(0f, y + r * 0.7f, r * 1.16f), new Vector3(-r * 0.22f, y + r * 0.36f, r * 1.16f), new Vector3(0f, y + r * 0.05f, r * 1.16f), Swatch.Electric);
        }
    }
}
