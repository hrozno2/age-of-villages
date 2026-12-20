using UnityEngine;

namespace AgeOfVillages.View
{
    public static partial class PlaceholderModels
    {
        /// <summary>The def id of the first hero, whose model is <see cref="Marshal"/>.</summary>
        public const string MarshalId = "marshal";
        public const string PreacherId = "preacher", TinkererId = "tinkerer", ProspectorId = "prospector", OutlawId = "outlaw";
        public const string WranglerId = "wrangler", SapperId = "sapper", SawbonesId = "sawbones";

        /// <summary>Whether the id is one of the eight heroes' (drawn at hero scale).</summary>
        public static bool IsHeroId(string id)
        {
            return id == MarshalId || id == PreacherId || id == TinkererId || id == ProspectorId || id == OutlawId
                || id == WranglerId || id == SapperId || id == SawbonesId;
        }

        /// <summary>Heroes are drawn half again as big as the soldiers they fight beside.</summary>
        const float HeroScale = 1.5f;

        static Mesh barBack, barFill;
        static readonly System.Collections.Generic.Dictionary<int, Mesh> teamBarFills = new System.Collections.Generic.Dictionary<int, Mesh>();

        /// <summary>The fill of a hero's health bar in its owner's team colour (see <see cref="HeroBarMesh"/>).</summary>
        public static Mesh HeroBarFill(int owner)
        {
            if (teamBarFills.TryGetValue(owner, out var cached) && cached != null) return cached;
            var k = new MeshKit();
            const float h = 0.11f;
            k.Quad(new Vector3(0, 0, -0.002f), new Vector3(0, h, -0.002f), new Vector3(1, h, -0.002f), new Vector3(1, 0, -0.002f), Swatches.Team(owner), 0.2f, 1f, true);
            // A lighter top edge, so the bar reads as a raised strip.
            k.Quad(new Vector3(0, h * 0.62f, -0.003f), new Vector3(0, h, -0.003f), new Vector3(1, h, -0.003f), new Vector3(1, h * 0.62f, -0.003f), Swatch.Canvas, 0.85f, 1f, true);
            var mesh = k.ToMesh("Hero bar fill " + owner);
            teamBarFills[owner] = mesh;
            return mesh;
        }

        // ---------------------------------------------------------------- heroes (figure space, scaled by HeroScale)
        //
        // Heroes round: every hero reads by its outline first. One signature shape each, which no other figure has:
        //   Marshal     the tallest crowned hat, a caped duster with split tails, a long rifle held low across the body
        //   Preacher    the widest flat hat, a bell-shaped frock coat, a lantern staff taller than he is
        //   Tinkerer    short and round under a bowler, a coil mast on the back crowned with a crackling ball
        //   Prospector  the broadest, a bedroll across the pack, a gold pan worn as a shield, a pickaxe raised
        //   Outlaw      a triangular serape over crossed gunbelts, a low flat hat, a pistol hanging at each hip
        //   Wrangler    woolly chaps flared at the boot, the widest curled brim, a lariat loop swung overhead
        //   Sapper      stocky, a powder keg carried on one shoulder, a lit stick held out in the other hand
        //   Sawbones    a stovepipe hat, a white apron to the shins, a big doctor's bag
        // The second level (seen zoomed in) is buckles, holsters, spurs, hat bands in the team colour, scarves and the
        // parts of each weapon. Hero limbs use leaner joints than the soldiers' (see HeroArm), which pays for that
        // detail: no hero has more vertices than the heaviest had before this round.

        /// <summary>The most vertices a hero's whole figure (body and glow) may have; HeroLookTest holds every hero to it.</summary>
        public const int HeroVertexBudget = 1350;

        /// <summary>A hero's arm: the soldiers' <see cref="Arm"/> with leaner joints. ArmL or ArmR stays selected for what it holds.</summary>
        static void HeroArm(int side, Vector3 shoulder, Vector3 hand, float thick, Swatch sleeve, Swatch glove = Swatch.Skin)
        {
            if (glove == Swatch.Skin) glove = skinNow;
            f.To(side < 0 ? Limb.ArmL : Limb.ArmR, shoulder);
            f.Blob(shoulder, Vector3.one * thick * 0.78f, 5, 3, sleeve);
            f.Beam(shoulder, hand, thick, sleeve);
            f.Blob(hand, Vector3.one * thick * 0.72f, 4, 3, glove);
        }

        /// <summary>A hero's hat: brim, crown and a band, with the brim curled up at the sides when upturn is above 0.</summary>
        static void HeroHat(float y, float brim, float crown, float crownR, Swatch s, Swatch band, bool dent = true, float upturn = 0f)
        {
            f.Cylinder(new Vector3(0, y, 0), brim, brim * 0.96f, 0.024f, 10, s, s);
            if (upturn > 0f)
            {
                f.Beam(new Vector3(-brim * 0.92f, y + 0.02f, -brim * 0.4f), new Vector3(-brim * 0.98f, y + 0.02f + upturn, brim * 0.4f), 0.03f, s);
                f.Beam(new Vector3(brim * 0.92f, y + 0.02f, -brim * 0.4f), new Vector3(brim * 0.98f, y + 0.02f + upturn, brim * 0.4f), 0.03f, s);
            }
            f.Cylinder(new Vector3(0, y + 0.024f, 0), crownR, crownR * (dent ? 0.8f : 0.95f), crown, 8, s, s);
            f.Cylinder(new Vector3(0, y + 0.024f, 0), crownR * 1.05f, crownR * 1.04f, Mathf.Min(crown * 0.3f, 0.05f), 8, band, band, false);
        }

        /// <summary>A neckerchief with its knot hanging in front.</summary>
        static void Scarf(float y, float r, Swatch s)
        {
            f.Cylinder(new Vector3(0, y, 0), r, r * 0.95f, 0.05f, 7, s, s);
            f.Taper(new Vector3(0, y - 0.08f, r * 0.78f), new Vector2(0.012f, 0.02f), new Vector2(0.11f, 0.03f), 0.09f, s, s);
        }

        /// <summary>A brass spur behind each boot heel (call after <see cref="Legs"/>).</summary>
        static void Spurs(float spread, float thick)
        {
            f.To(Limb.LegL);
            f.Block(new Vector3(-spread, 0.03f, -thick * 1.25f), new Vector3(0.022f, 0.022f, 0.075f), Swatch.Brass);
            f.To(Limb.LegR);
            f.Block(new Vector3(spread, 0.03f, -thick * 1.25f), new Vector3(0.022f, 0.022f, 0.075f), Swatch.Brass);
            f.To(Limb.Upper);
        }

        static void Marshal(Swatch team, Swatch dark)
        {
            // The Marshal: the tallest hat on the field, a caped duster to the ankles with its tails kicked out behind,
            // a team sash and a brass star, and a long rifle held low across the body (it comes up level to fire).
            Legs(0.062f, 0.3f, 0.078f, Swatch.FeltBlack, Swatch.Leather);
            Spurs(0.062f, 0.078f);
            f.Taper(new Vector3(0, 0.29f, 0), new Vector2(0.27f, 0.17f), new Vector2(0.33f, 0.19f), 0.28f, Swatch.Shirt, Swatch.Shirt);
            f.Taper(new Vector3(0, 0.05f, -0.04f), new Vector2(0.46f, 0.14f), new Vector2(0.33f, 0.14f), 0.55f, Swatch.Duster, Swatch.Duster);
            f.Taper(new Vector3(-0.15f, 0.07f, 0.035f), new Vector2(0.14f, 0.12f), new Vector2(0.09f, 0.13f), 0.52f, Swatch.Duster, Swatch.Duster);
            f.Taper(new Vector3(0.15f, 0.07f, 0.035f), new Vector2(0.14f, 0.12f), new Vector2(0.09f, 0.13f), 0.52f, Swatch.Duster, Swatch.Duster);
            // The split tails, swept back from the knees.
            f.Taper(new Vector3(-0.115f, 0.03f, -0.21f), new Vector2(0.18f, 0.05f), new Vector2(0.16f, 0.06f), 0.27f, Swatch.Duster, Swatch.Duster, new Vector2(0f, 0.09f));
            f.Taper(new Vector3(0.115f, 0.03f, -0.21f), new Vector2(0.18f, 0.05f), new Vector2(0.16f, 0.06f), 0.27f, Swatch.Duster, Swatch.Duster, new Vector2(0f, 0.09f));
            // The shoulder cape, the sash, the belt and buckle, a holstered revolver on the left hip.
            f.Taper(new Vector3(0, 0.5f, -0.01f), new Vector2(0.48f, 0.27f), new Vector2(0.36f, 0.2f), 0.085f, Swatch.Leather, Swatch.Leather);
            Sash(0.31f, 0.56f, 0.13f, 0.1f, team);
            f.Block(new Vector3(0, 0.31f, 0f), new Vector3(0.3f, 0.045f, 0.2f), Swatch.TimberDark);
            f.Block(new Vector3(0, 0.315f, 0.1f), new Vector3(0.055f, 0.045f, 0.02f), Swatch.Brass);
            f.Block(new Vector3(-0.24f, 0.17f, 0.03f), new Vector3(0.045f, 0.14f, 0.07f), Swatch.Leather);
            f.Block(new Vector3(-0.24f, 0.31f, 0.04f), new Vector3(0.032f, 0.055f, 0.04f), Swatch.Timber);
            f.Push(Matrix4x4.TRS(new Vector3(-0.09f, 0.48f, 0.106f), Quaternion.Euler(0, 180, 0), Vector3.one));
            f.Star(Vector3.zero, 0.05f, 0.012f, Swatch.Brass);
            f.Pop();
            Scarf(0.62f, 0.088f, team);
            HeroArm(-1, new Vector3(-0.2f, 0.57f, 0), new Vector3(0.02f, 0.385f, 0.26f), 0.072f, Swatch.Duster);
            HeroArm(1, new Vector3(0.2f, 0.57f, 0), new Vector3(0.13f, 0.43f, 0.1f), 0.072f, Swatch.Duster);
            // The rifle, on the right arm: butt by the shoulder, the barrel down and across past the left hand.
            f.Beam(new Vector3(0.2f, 0.5f, -0.06f), new Vector3(0.12f, 0.44f, 0.1f), 0.06f, Swatch.Timber);
            f.Beam(new Vector3(0.12f, 0.44f, 0.1f), new Vector3(-0.1f, 0.26f, 0.58f), 0.032f, Swatch.Iron);
            f.Beam(new Vector3(0.105f, 0.428f, 0.13f), new Vector3(0.02f, 0.36f, 0.33f), 0.046f, Swatch.Timber);
            f.Block(new Vector3(0.125f, 0.39f, 0.09f), new Vector3(0.02f, 0.04f, 0.06f), Swatch.Brass);
            Head(0.64f, 0.72f, 0.086f);
            HeroHat(0.785f, 0.22f, 0.2f, 0.09f, Swatch.FeltBlack, team, true, 0.03f);
            f.To(Limb.Upper);
        }

        static void Preacher(Swatch team, Swatch dark)
        {
            // The Preacher: the widest, flattest hat, a black frock coat belled out to the shins under a short mantle,
            // a white collar and a team stole, a staff taller than he is with a lantern hung from its crook, and a
            // short pistol hanging in the other hand.
            Legs(0.056f, 0.3f, 0.07f, Swatch.FeltBlack, Swatch.FeltBlack);
            f.Taper(new Vector3(0, 0.29f, 0), new Vector2(0.25f, 0.16f), new Vector2(0.29f, 0.18f), 0.28f, Swatch.FeltBlack, Swatch.FeltBlack);
            f.Taper(new Vector3(0, 0.08f, -0.01f), new Vector2(0.42f, 0.28f), new Vector2(0.29f, 0.19f), 0.5f, Swatch.FeltBlack, Swatch.FeltBlack);
            f.Taper(new Vector3(0, 0.5f, 0f), new Vector2(0.4f, 0.25f), new Vector2(0.3f, 0.19f), 0.07f, Swatch.Iron, Swatch.Iron);
            f.Block(new Vector3(0, 0.565f, 0.075f), new Vector3(0.11f, 0.045f, 0.04f), Swatch.Paint);
            // The stole: two team strips down the front of the coat, each ending in brass.
            f.Beam(new Vector3(-0.055f, 0.57f, 0.1f), new Vector3(-0.06f, 0.17f, 0.145f), 0.045f, team);
            f.Beam(new Vector3(0.055f, 0.57f, 0.1f), new Vector3(0.06f, 0.17f, 0.145f), 0.045f, team);
            f.Block(new Vector3(-0.06f, 0.13f, 0.15f), new Vector3(0.055f, 0.04f, 0.035f), Swatch.Brass);
            f.Block(new Vector3(0.06f, 0.13f, 0.15f), new Vector3(0.055f, 0.04f, 0.035f), Swatch.Brass);
            // The good book on a strap at the right hip, a brass clasp on it.
            f.Block(new Vector3(0.215f, 0.2f, -0.04f), new Vector3(0.045f, 0.13f, 0.1f), Swatch.Leather);
            f.Block(new Vector3(0.24f, 0.25f, -0.04f), new Vector3(0.012f, 0.03f, 0.03f), Swatch.Brass);
            Scarf(0.6f, 0.078f, Swatch.Paint);
            HeroArm(-1, new Vector3(-0.17f, 0.55f, 0), new Vector3(-0.25f, 0.44f, 0.14f), 0.066f, Swatch.FeltBlack);
            // The staff, planted by the left foot, and the lantern on its crook.
            f.Beam(new Vector3(-0.26f, 0f, 0.17f), new Vector3(-0.245f, 1.0f, 0.12f), 0.03f, Swatch.Timber);
            f.Beam(new Vector3(-0.245f, 0.985f, 0.12f), new Vector3(-0.245f, 1.02f, 0.26f), 0.026f, Swatch.Timber);
            f.Block(new Vector3(-0.245f, 0.95f, 0.25f), new Vector3(0.075f, 0.02f, 0.075f), Swatch.Iron);
            f.Block(new Vector3(-0.245f, 0.87f, 0.25f), new Vector3(0.058f, 0.08f, 0.058f), Swatch.Hay);
            f.Block(new Vector3(-0.245f, 0.855f, 0.25f), new Vector3(0.07f, 0.016f, 0.07f), Swatch.Iron);
            HeroArm(1, new Vector3(0.17f, 0.55f, 0), new Vector3(0.2f, 0.33f, 0.08f), 0.066f, Swatch.FeltBlack);
            // The pistol hangs along the arm, so raising the arm levels it.
            f.Beam(new Vector3(0.2f, 0.33f, 0.08f), new Vector3(0.215f, 0.21f, 0.125f), 0.032f, Swatch.Iron);
            f.Block(new Vector3(0.205f, 0.265f, 0.1f), new Vector3(0.045f, 0.05f, 0.05f), Swatch.Iron);
            Head(0.62f, 0.7f, 0.08f);
            HeroHat(0.765f, 0.31f, 0.07f, 0.085f, Swatch.FeltBlack, team, false);
            f.To(Limb.Upper);
        }

        static void Tinkerer(Swatch team, Swatch dark)
        {
            // The Tinkerer: short and round in a leather apron over a team shirt, a bowler and brass goggles over the
            // eyes, a tall coil on the back crowned with a crackling ball, and a two-pronged spark fork in hand.
            Legs(0.062f, 0.21f, 0.072f, Swatch.Denim, Swatch.Leather);
            f.Taper(new Vector3(0, 0.2f, 0), new Vector2(0.29f, 0.2f), new Vector2(0.3f, 0.2f), 0.26f, team, team);
            f.Block(new Vector3(0, 0.09f, 0.095f), new Vector3(0.25f, 0.34f, 0.03f), Swatch.Leather);
            f.Block(new Vector3(0, 0.25f, 0.112f), new Vector3(0.12f, 0.07f, 0.02f), Swatch.Leather);
            f.Block(new Vector3(0.03f, 0.27f, 0.125f), new Vector3(0.03f, 0.02f, 0.012f), Swatch.Brass);
            // A wrench through the belt at the left hip.
            f.Beam(new Vector3(-0.17f, 0.11f, 0.02f), new Vector3(-0.17f, 0.24f, 0.04f), 0.025f, Swatch.Iron);
            f.Block(new Vector3(-0.17f, 0.235f, 0.04f), new Vector3(0.03f, 0.04f, 0.06f), Swatch.Iron);
            // The coil: a brass drum with a dial, rings up a copper mast, the ball at the top, a cable over the shoulder.
            f.Cylinder(new Vector3(0, 0.2f, -0.18f), 0.1f, 0.1f, 0.24f, 8, Swatch.Brass, Swatch.Copper);
            f.Block(new Vector3(0f, 0.29f, -0.285f), new Vector3(0.07f, 0.07f, 0.02f), Swatch.Paint);
            f.Beam(new Vector3(0, 0.44f, -0.18f), new Vector3(0, 0.92f, -0.18f), 0.028f, Swatch.Copper);
            f.Cylinder(new Vector3(0, 0.54f, -0.18f), 0.078f, 0.078f, 0.022f, 6, Swatch.Brass, Swatch.Brass);
            f.Cylinder(new Vector3(0, 0.71f, -0.18f), 0.056f, 0.056f, 0.022f, 6, Swatch.Brass, Swatch.Brass);
            f.GlowBlob(new Vector3(0, 0.96f, -0.18f), Vector3.one * 0.07f, Swatch.Electric);
            f.Beam(new Vector3(0.08f, 0.4f, -0.14f), new Vector3(0.15f, 0.47f, 0f), 0.02f, Swatch.FeltBlack);
            Scarf(0.47f, 0.08f, dark);
            HeroArm(-1, new Vector3(-0.18f, 0.43f, 0), new Vector3(-0.21f, 0.25f, 0.08f), 0.068f, team, Swatch.Leather);
            HeroArm(1, new Vector3(0.18f, 0.43f, 0), new Vector3(0.2f, 0.34f, 0.2f), 0.068f, team, Swatch.Leather);
            // The spark fork: a copper handle, two brass prongs, the spark between them.
            f.Beam(new Vector3(0.2f, 0.3f, 0.16f), new Vector3(0.21f, 0.4f, 0.36f), 0.03f, Swatch.Copper);
            f.Beam(new Vector3(0.185f, 0.4f, 0.36f), new Vector3(0.175f, 0.47f, 0.5f), 0.018f, Swatch.Brass);
            f.Beam(new Vector3(0.235f, 0.4f, 0.36f), new Vector3(0.245f, 0.47f, 0.5f), 0.018f, Swatch.Brass);
            f.GlowBlock(new Vector3(0.21f, 0.43f, 0.45f), new Vector3(0.034f, 0.034f, 0.034f), Swatch.Electric);
            Head(0.49f, 0.57f, 0.09f);
            // The bowler, and the goggles down over the eyes.
            f.Cylinder(new Vector3(0, 0.63f, 0), 0.15f, 0.145f, 0.02f, 10, Swatch.Felt, Swatch.Felt);
            f.Blob(new Vector3(0, 0.65f, 0), new Vector3(0.095f, 0.1f, 0.095f), 7, 3, Swatch.Felt);
            f.Block(new Vector3(-0.042f, 0.555f, 0.085f), new Vector3(0.07f, 0.05f, 0.04f), Swatch.Brass);
            f.Block(new Vector3(0.042f, 0.555f, 0.085f), new Vector3(0.07f, 0.05f, 0.04f), Swatch.Brass);
            f.GlowBlock(new Vector3(-0.042f, 0.563f, 0.105f), new Vector3(0.045f, 0.034f, 0.008f), Swatch.Electric);
            f.GlowBlock(new Vector3(0.042f, 0.563f, 0.105f), new Vector3(0.045f, 0.034f, 0.008f), Swatch.Electric);
            f.To(Limb.Upper);
        }

        static void Prospector(Swatch team, Swatch dark)
        {
            // The Prospector: the broadest of them, bearded under a miner's cap with a lit lamp, a team shirt and
            // braces, a pack with a bedroll across the top, a gold pan worn on the left arm as a shield, a pickaxe up.
            Legs(0.082f, 0.27f, 0.09f, Swatch.Denim, Swatch.Leather);
            f.To(Limb.LegL);
            f.Block(new Vector3(-0.082f, 0.12f, 0.045f), new Vector3(0.075f, 0.06f, 0.025f), Swatch.Leather);
            f.To(Limb.LegR);
            f.Block(new Vector3(0.082f, 0.12f, 0.045f), new Vector3(0.075f, 0.06f, 0.025f), Swatch.Leather);
            f.To(Limb.Upper);
            f.Taper(new Vector3(0, 0.26f, 0), new Vector2(0.38f, 0.25f), new Vector2(0.44f, 0.27f), 0.29f, team, team);
            f.Beam(new Vector3(-0.1f, 0.28f, 0.13f), new Vector3(-0.11f, 0.54f, 0.115f), 0.03f, Swatch.Leather);
            f.Beam(new Vector3(0.1f, 0.28f, 0.13f), new Vector3(0.11f, 0.54f, 0.115f), 0.03f, Swatch.Leather);
            f.Block(new Vector3(0, 0.27f, 0f), new Vector3(0.4f, 0.045f, 0.27f), Swatch.Leather);
            f.Block(new Vector3(0, 0.265f, 0.135f), new Vector3(0.07f, 0.055f, 0.02f), Swatch.Brass);
            // A poke of dust on the belt, a nugget showing.
            f.Block(new Vector3(0.16f, 0.19f, 0.1f), new Vector3(0.07f, 0.08f, 0.06f), Swatch.Canvas, Swatch.GoldFleck);
            // The pack, and the bedroll strapped across it, wider than the shoulders.
            f.Block(new Vector3(0, 0.3f, -0.19f), new Vector3(0.3f, 0.25f, 0.13f), Swatch.Canvas, Swatch.Leather);
            f.Beam(new Vector3(-0.27f, 0.61f, -0.19f), new Vector3(0.27f, 0.61f, -0.19f), 0.12f, dark);
            f.Block(new Vector3(-0.13f, 0.545f, -0.19f), new Vector3(0.03f, 0.13f, 0.135f), Swatch.Leather);
            f.Block(new Vector3(0.13f, 0.545f, -0.19f), new Vector3(0.03f, 0.13f, 0.135f), Swatch.Leather);
            Scarf(0.57f, 0.1f, dark);
            HeroArm(-1, new Vector3(-0.25f, 0.51f, 0), new Vector3(-0.27f, 0.38f, 0.2f), 0.085f, team);
            // The gold pan, its bottom to the enemy.
            f.Push(Matrix4x4.TRS(new Vector3(-0.27f, 0.38f, 0.235f), Quaternion.Euler(90, 0, 0), Vector3.one));
            f.Cylinder(Vector3.zero, 0.17f, 0.11f, 0.05f, 10, Swatch.Copper, Swatch.Brass);
            f.Pop();
            HeroArm(1, new Vector3(0.25f, 0.51f, 0), new Vector3(0.23f, 0.4f, 0.15f), 0.085f, team);
            // The pickaxe: haft up from the fist, the head across the top.
            f.Beam(new Vector3(0.23f, 0.3f, 0.15f), new Vector3(0.21f, 0.84f, 0.08f), 0.036f, Swatch.Timber);
            f.Beam(new Vector3(0.21f, 0.8f, -0.14f), new Vector3(0.21f, 0.86f, 0.3f), 0.04f, Swatch.Iron);
            f.Block(new Vector3(0.21f, 0.795f, 0.08f), new Vector3(0.06f, 0.06f, 0.06f), Swatch.Iron);
            Head(0.59f, 0.67f, 0.096f);
            f.Blob(new Vector3(0, 0.6f, 0.075f), new Vector3(0.11f, 0.1f, 0.06f), 6, 3, Swatch.Weathered);
            // The miner's cap and its lamp.
            f.Cylinder(new Vector3(0, 0.735f, 0.02f), 0.15f, 0.145f, 0.02f, 10, Swatch.Leather, Swatch.Leather);
            f.Blob(new Vector3(0, 0.745f, 0), new Vector3(0.11f, 0.09f, 0.115f), 7, 3, Swatch.Leather);
            f.Block(new Vector3(0, 0.765f, 0.105f), new Vector3(0.05f, 0.045f, 0.03f), Swatch.Brass);
            f.GlowBlob(new Vector3(0, 0.79f, 0.135f), Vector3.one * 0.028f, Swatch.Hay);
            f.To(Limb.Upper);
        }

        static void Outlaw(Swatch team, Swatch dark)
        {
            // The Outlaw: lean under a low flat hat, a short striped serape hanging to a point front and back, crossed
            // gunbelts below it, the team bandana pulled up over the face, and a pistol hanging at each hip.
            Legs(0.05f, 0.34f, 0.062f, Swatch.Leather, Swatch.FeltBlack);
            Spurs(0.05f, 0.062f);
            f.Taper(new Vector3(0, 0.33f, 0), new Vector2(0.2f, 0.14f), new Vector2(0.22f, 0.15f), 0.25f, Swatch.Shirt, Swatch.Shirt);
            // Two gunbelts crossed over the hips, a brass buckle where they meet, a holster on each thigh.
            f.Beam(new Vector3(-0.125f, 0.36f, 0.072f), new Vector3(0.125f, 0.3f, 0.072f), 0.04f, Swatch.TimberDark);
            f.Beam(new Vector3(0.125f, 0.36f, 0.076f), new Vector3(-0.125f, 0.3f, 0.076f), 0.04f, Swatch.TimberDark);
            f.Block(new Vector3(0, 0.31f, 0.09f), new Vector3(0.05f, 0.045f, 0.02f), Swatch.Brass);
            f.Block(new Vector3(-0.13f, 0.19f, 0.02f), new Vector3(0.045f, 0.13f, 0.07f), Swatch.TimberDark);
            f.Block(new Vector3(0.13f, 0.19f, 0.02f), new Vector3(0.045f, 0.13f, 0.07f), Swatch.TimberDark);
            // The serape, its team stripe and dark stripe, and the points.
            f.Taper(new Vector3(0, 0.36f, 0), new Vector2(0.48f, 0.34f), new Vector2(0.17f, 0.15f), 0.26f, Swatch.Canvas, Swatch.Canvas);
            f.Taper(new Vector3(0, 0.4f, 0), new Vector2(0.445f, 0.325f), new Vector2(0.395f, 0.295f), 0.045f, team, team);
            f.Taper(new Vector3(0, 0.49f, 0), new Vector2(0.335f, 0.26f), new Vector2(0.295f, 0.235f), 0.035f, dark, dark);
            f.Taper(new Vector3(0, 0.23f, 0.155f), new Vector2(0.03f, 0.02f), new Vector2(0.34f, 0.03f), 0.14f, Swatch.Canvas, Swatch.Canvas);
            f.Taper(new Vector3(0, 0.23f, -0.155f), new Vector2(0.03f, 0.02f), new Vector2(0.34f, 0.03f), 0.14f, Swatch.Canvas, Swatch.Canvas);
            // Each pistol hangs along its arm, so raising the arm levels it.
            HeroArm(-1, new Vector3(-0.14f, 0.52f, 0), new Vector3(-0.24f, 0.3f, 0.06f), 0.056f, Swatch.Shirt, Swatch.FeltBlack);
            f.Beam(new Vector3(-0.24f, 0.3f, 0.06f), new Vector3(-0.24f, 0.165f, 0.097f), 0.032f, Swatch.Iron);
            f.Block(new Vector3(-0.24f, 0.225f, 0.08f), new Vector3(0.045f, 0.05f, 0.05f), Swatch.Iron);
            HeroArm(1, new Vector3(0.14f, 0.52f, 0), new Vector3(0.24f, 0.3f, 0.06f), 0.056f, Swatch.Shirt, Swatch.FeltBlack);
            f.Beam(new Vector3(0.24f, 0.3f, 0.06f), new Vector3(0.24f, 0.165f, 0.097f), 0.032f, Swatch.Iron);
            f.Block(new Vector3(0.24f, 0.225f, 0.08f), new Vector3(0.045f, 0.05f, 0.05f), Swatch.Iron);
            Head(0.62f, 0.71f, 0.076f);
            // The mask, and its tails behind.
            f.Cylinder(new Vector3(0, 0.63f, 0), 0.083f, 0.081f, 0.085f, 7, team, team);
            f.Taper(new Vector3(0, 0.6f, 0.06f), new Vector2(0.1f, 0.03f), new Vector2(0.15f, 0.04f), 0.08f, team, team);
            f.Beam(new Vector3(0, 0.68f, -0.075f), new Vector3(0.06f, 0.59f, -0.17f), 0.03f, team);
            HeroHat(0.765f, 0.27f, 0.055f, 0.078f, Swatch.Leather, Swatch.FeltBlack, true, 0.035f);
            f.Block(new Vector3(0, 0.79f, 0.07f), new Vector3(0.03f, 0.025f, 0.02f), Swatch.Brass);
            f.To(Limb.Upper);
        }

        static void Wrangler(Swatch team, Swatch dark)
        {
            // The Wrangler: broad in a hide vest over a team shirt, woolly chaps flared wide at the boot, the widest
            // curled brim, a rope coiled at the hip and a lariat loop swung up overhead.
            Legs(0.076f, 0.3f, 0.084f, Swatch.Leather, Swatch.Leather);
            f.To(Limb.LegL);
            f.Taper(new Vector3(-0.108f, 0.05f, 0f), new Vector2(0.17f, 0.17f), new Vector2(0.12f, 0.125f), 0.22f, Swatch.Canvas, Swatch.Canvas);
            f.To(Limb.LegR);
            f.Taper(new Vector3(0.108f, 0.05f, 0f), new Vector2(0.17f, 0.17f), new Vector2(0.12f, 0.125f), 0.22f, Swatch.Canvas, Swatch.Canvas);
            Spurs(0.076f, 0.084f);
            f.Taper(new Vector3(0, 0.29f, 0), new Vector2(0.33f, 0.21f), new Vector2(0.37f, 0.22f), 0.29f, team, team);
            f.Block(new Vector3(0, 0.42f, 0.0f), new Vector3(0.38f, 0.16f, 0.235f), Swatch.Horse);
            f.Block(new Vector3(0, 0.3f, 0f), new Vector3(0.36f, 0.05f, 0.23f), Swatch.TimberDark);
            f.Block(new Vector3(0, 0.295f, 0.115f), new Vector3(0.09f, 0.065f, 0.02f), Swatch.Brass);
            // The spare rope, coiled flat against the left hip.
            f.Push(Matrix4x4.TRS(new Vector3(-0.19f, 0.25f, 0.03f), Quaternion.Euler(0, 0, 90), Vector3.one));
            f.Cylinder(Vector3.zero, 0.09f, 0.09f, 0.055f, 8, Swatch.Hay, Swatch.Hay);
            f.Pop();
            Scarf(0.6f, 0.09f, dark);
            HeroArm(-1, new Vector3(-0.21f, 0.56f, 0), new Vector3(-0.24f, 0.36f, 0.08f), 0.078f, team, Swatch.Leather);
            HeroArm(1, new Vector3(0.21f, 0.56f, 0), new Vector3(0.25f, 0.9f, 0.04f), 0.078f, team, Swatch.Leather);
            // The lariat: a loop overhead, the rope from the fist to its rim, the slack trailing down behind.
            f.Cylinder(new Vector3(0.25f, 0.955f, 0.02f), 0.185f, 0.185f, 0.028f, 12, Swatch.Hay, Swatch.Hay, false);
            f.Ring(new Vector3(0.25f, 0.983f, 0.02f), 0.15f, 0.185f, 12, Swatch.Hay);
            f.Beam(new Vector3(0.25f, 0.9f, 0.04f), new Vector3(0.09f, 0.965f, 0.06f), 0.02f, Swatch.Hay);
            f.Beam(new Vector3(0.25f, 0.88f, 0.03f), new Vector3(0.3f, 0.6f, -0.04f), 0.018f, Swatch.Hay);
            Head(0.62f, 0.71f, 0.09f);
            f.Block(new Vector3(0, 0.672f, 0.078f), new Vector3(0.11f, 0.025f, 0.03f), Swatch.Bark);
            HeroHat(0.775f, 0.26f, 0.1f, 0.092f, Swatch.Felt, team, true, 0.07f);
            f.To(Limb.Upper);
        }

        static void Sapper(Swatch team, Swatch dark)
        {
            // The Sapper: stocky in a canvas jacket and a team cap with goggles pushed up, a bandolier of red sticks, a
            // powder keg with a team band carried on the left shoulder, a plunger box on the back, a lit stick in hand.
            Legs(0.072f, 0.24f, 0.078f, Swatch.Denim, Swatch.Leather);
            f.To(Limb.LegL);
            f.Block(new Vector3(-0.072f, 0.1f, 0.04f), new Vector3(0.075f, 0.055f, 0.025f), Swatch.Leather);
            f.To(Limb.LegR);
            f.Block(new Vector3(0.072f, 0.1f, 0.04f), new Vector3(0.075f, 0.055f, 0.025f), Swatch.Leather);
            f.To(Limb.Upper);
            f.Taper(new Vector3(0, 0.23f, 0), new Vector2(0.31f, 0.21f), new Vector2(0.33f, 0.22f), 0.27f, Swatch.Canvas, Swatch.Canvas);
            f.Taper(new Vector3(0, 0.18f, 0), new Vector2(0.35f, 0.24f), new Vector2(0.32f, 0.215f), 0.08f, Swatch.Canvas, Swatch.Canvas);
            f.Block(new Vector3(0, 0.26f, 0f), new Vector3(0.335f, 0.04f, 0.225f), Swatch.Leather);
            f.Beam(new Vector3(-0.15f, 0.47f, 0.11f), new Vector3(0.15f, 0.25f, 0.11f), 0.04f, Swatch.Leather);
            f.Block(new Vector3(-0.075f, 0.375f, 0.125f), new Vector3(0.03f, 0.075f, 0.03f), Swatch.Brick);
            f.Block(new Vector3(0f, 0.32f, 0.125f), new Vector3(0.03f, 0.075f, 0.03f), Swatch.Brick);
            f.Block(new Vector3(0.075f, 0.265f, 0.125f), new Vector3(0.03f, 0.075f, 0.03f), Swatch.Brick);
            // The plunger box strapped on the back, its T handle up behind the right shoulder.
            f.Block(new Vector3(0.03f, 0.27f, -0.18f), new Vector3(0.2f, 0.16f, 0.11f), Swatch.Timber, Swatch.TimberDark);
            f.Beam(new Vector3(0.06f, 0.43f, -0.18f), new Vector3(0.06f, 0.57f, -0.18f), 0.02f, Swatch.Iron);
            f.Beam(new Vector3(-0.005f, 0.57f, -0.18f), new Vector3(0.125f, 0.57f, -0.18f), 0.024f, Swatch.Iron);
            // The keg, carried on the left shoulder: two bulged halves with iron heads, a team band round the middle,
            // the fuse cord out of the front.
            f.Push(Matrix4x4.TRS(new Vector3(-0.215f, 0.64f, -0.03f), Quaternion.Euler(90, 0, 0), Vector3.one));
            f.Cylinder(Vector3.zero, 0.13f, 0.11f, 0.19f, 8, Swatch.Timber, Swatch.Iron);
            f.Cylinder(new Vector3(0, -0.03f, 0), 0.137f, 0.137f, 0.06f, 8, team, team, false);
            f.Pop();
            f.Push(Matrix4x4.TRS(new Vector3(-0.215f, 0.64f, -0.03f), Quaternion.Euler(-90, 0, 0), Vector3.one));
            f.Cylinder(Vector3.zero, 0.13f, 0.11f, 0.19f, 8, Swatch.Timber, Swatch.Iron);
            f.Pop();
            f.Beam(new Vector3(-0.215f, 0.64f, 0.16f), new Vector3(-0.17f, 0.7f, 0.24f), 0.014f, Swatch.Hay);
            Scarf(0.52f, 0.088f, team);
            // The left arm up, steadying the keg.
            HeroArm(-1, new Vector3(-0.19f, 0.47f, 0), new Vector3(-0.335f, 0.62f, 0.1f), 0.074f, Swatch.Canvas, Swatch.Leather);
            HeroArm(1, new Vector3(0.19f, 0.47f, 0), new Vector3(0.19f, 0.42f, 0.24f), 0.074f, Swatch.Canvas, Swatch.Leather);
            f.Beam(new Vector3(0.19f, 0.39f, 0.25f), new Vector3(0.2f, 0.5f, 0.29f), 0.04f, Swatch.Brick);
            f.Beam(new Vector3(0.2f, 0.5f, 0.29f), new Vector3(0.21f, 0.55f, 0.31f), 0.012f, Swatch.Hay);
            f.GlowBlob(new Vector3(0.21f, 0.56f, 0.315f), Vector3.one * 0.035f, Swatch.Hay);
            Head(0.54f, 0.61f, 0.09f);
            // A soft cap with a short peak, and the goggles pushed up on it.
            f.Blob(new Vector3(0, 0.685f, -0.005f), new Vector3(0.1f, 0.07f, 0.105f), 7, 3, team);
            f.Block(new Vector3(0, 0.672f, 0.07f), new Vector3(0.13f, 0.015f, 0.08f), Swatch.Leather);
            f.Block(new Vector3(-0.045f, 0.695f, 0.078f), new Vector3(0.07f, 0.05f, 0.035f), Swatch.Brass);
            f.Block(new Vector3(0.045f, 0.695f, 0.078f), new Vector3(0.07f, 0.05f, 0.035f), Swatch.Brass);
            f.Block(new Vector3(-0.045f, 0.703f, 0.097f), new Vector3(0.045f, 0.034f, 0.008f), Swatch.Window);
            f.Block(new Vector3(0.045f, 0.703f, 0.097f), new Vector3(0.045f, 0.034f, 0.008f), Swatch.Window);
            f.To(Limb.Upper);
        }

        static void Sawbones(Swatch team, Swatch dark)
        {
            // The Sawbones: thin and tall under a stovepipe hat with a head mirror, a team waistcoat and shirt sleeves, a
            // white apron to the shins over black coat tails, a bone saw across the back, a big doctor's bag in one
            // hand and a green tonic in the other.
            Legs(0.05f, 0.33f, 0.062f, Swatch.FeltBlack, Swatch.FeltBlack);
            f.Taper(new Vector3(0, 0.32f, 0), new Vector2(0.22f, 0.15f), new Vector2(0.26f, 0.16f), 0.26f, Swatch.Shirt, Swatch.Shirt);
            f.Block(new Vector3(0, 0.33f, 0.005f), new Vector3(0.245f, 0.21f, 0.17f), team);
            f.Taper(new Vector3(0, 0.1f, 0.05f), new Vector2(0.28f, 0.09f), new Vector2(0.23f, 0.09f), 0.27f, Swatch.Paint, Swatch.Paint);
            f.Block(new Vector3(0, 0.37f, 0.088f), new Vector3(0.16f, 0.15f, 0.02f), Swatch.Paint);
            f.Taper(new Vector3(0, 0.1f, -0.05f), new Vector2(0.28f, 0.1f), new Vector2(0.25f, 0.12f), 0.26f, Swatch.FeltBlack, Swatch.FeltBlack);
            f.Block(new Vector3(0, 0.575f, 0.07f), new Vector3(0.1f, 0.035f, 0.03f), Swatch.FeltBlack);
            // The bone saw slung across the back: a timber frame and the blade under it.
            f.Beam(new Vector3(-0.14f, 0.3f, -0.1f), new Vector3(0.14f, 0.58f, -0.1f), 0.032f, Swatch.Timber);
            f.Beam(new Vector3(-0.11f, 0.25f, -0.105f), new Vector3(0.17f, 0.53f, -0.105f), 0.014f, Swatch.Stone);
            Scarf(0.6f, 0.07f, Swatch.Paint);
            HeroArm(-1, new Vector3(-0.16f, 0.56f, 0), new Vector3(-0.2f, 0.32f, 0.05f), 0.058f, Swatch.Shirt);
            f.Cylinder(new Vector3(-0.172f, 0.47f, 0.018f), 0.04f, 0.04f, 0.04f, 6, team, team, false);
            // The bag: black leather, a brass handle, a white panel with a green cross.
            f.Block(new Vector3(-0.21f, 0.15f, 0.06f), new Vector3(0.2f, 0.14f, 0.1f), Swatch.FeltBlack);
            f.Block(new Vector3(-0.21f, 0.29f, 0.06f), new Vector3(0.07f, 0.025f, 0.025f), Swatch.Brass);
            f.Block(new Vector3(-0.21f, 0.175f, 0.112f), new Vector3(0.09f, 0.09f, 0.008f), Swatch.Paint);
            f.Block(new Vector3(-0.21f, 0.187f, 0.121f), new Vector3(0.02f, 0.066f, 0.006f), Swatch.Crop);
            f.Block(new Vector3(-0.21f, 0.21f, 0.121f), new Vector3(0.066f, 0.02f, 0.006f), Swatch.Crop);
            HeroArm(1, new Vector3(0.16f, 0.56f, 0), new Vector3(0.18f, 0.45f, 0.24f), 0.058f, Swatch.Shirt);
            f.Cylinder(new Vector3(0.18f, 0.46f, 0.27f), 0.03f, 0.02f, 0.08f, 6, Swatch.Crop, Swatch.Crop);
            f.Block(new Vector3(0.18f, 0.54f, 0.27f), new Vector3(0.022f, 0.022f, 0.022f), Swatch.Timber);
            Head(0.62f, 0.69f, 0.078f);
            f.Block(new Vector3(-0.035f, 0.71f, 0.076f), new Vector3(0.05f, 0.03f, 0.012f), Swatch.Brass);
            f.Block(new Vector3(0.035f, 0.71f, 0.076f), new Vector3(0.05f, 0.03f, 0.012f), Swatch.Brass);
            f.Blob(new Vector3(0, 0.645f, 0.06f), new Vector3(0.05f, 0.025f, 0.03f), 5, 2, Swatch.Weathered);
            // The stovepipe: a narrow brim, a tall straight crown, a team band, the mirror on its front.
            f.Cylinder(new Vector3(0, 0.75f, 0), 0.135f, 0.13f, 0.022f, 10, Swatch.FeltBlack, Swatch.FeltBlack);
            f.Cylinder(new Vector3(0, 0.772f, 0), 0.076f, 0.082f, 0.25f, 8, Swatch.FeltBlack, Swatch.FeltBlack);
            f.Cylinder(new Vector3(0, 0.772f, 0), 0.081f, 0.083f, 0.045f, 8, team, team, false);
            f.Block(new Vector3(0, 0.785f, 0.085f), new Vector3(0.05f, 0.05f, 0.012f), Swatch.Stone);
            f.To(Limb.Upper);
        }

        static Mesh barChip;
        static readonly System.Collections.Generic.Dictionary<int, Mesh> barTicks = new System.Collections.Generic.Dictionary<int, Mesh>();

        /// <summary>The pale strip behind a hero's fill that shows health just lost, then shrinks after it.</summary>
        public static Mesh HeroBarChip()
        {
            if (barChip != null) return barChip;
            var k = new MeshKit();
            const float h = 0.11f;
            k.Quad(new Vector3(0, 0, -0.001f), new Vector3(0, h, -0.001f), new Vector3(1, h, -0.001f), new Vector3(1, 0, -0.001f), Swatch.Paint, 0.6f, 1f, true);
            barChip = k.ToMesh("Hero bar chip");
            return barChip;
        }

        /// <summary>Dark tick marks splitting a hero's bar into count equal parts (count - 1 ticks), so health reads as blocks.</summary>
        public static Mesh HeroBarTicks(int count)
        {
            count = Mathf.Clamp(count, 1, 16);
            if (barTicks.TryGetValue(count, out var cached) && cached != null) return cached;
            var k = new MeshKit();
            const float h = 0.11f, w = 0.012f;
            for (int i = 1; i < count; i++)
            {
                float x = i / (float)count;
                k.Quad(new Vector3(x - w, 0, -0.004f), new Vector3(x - w, h, -0.004f), new Vector3(x + w, h, -0.004f), new Vector3(x + w, 0, -0.004f), Swatch.FeltBlack, 0.2f, 0.4f, true);
            }
            if (count == 1) k.Quad(Vector3.zero, Vector3.zero, Vector3.zero, Vector3.zero, Swatch.FeltBlack);
            var mesh = k.ToMesh("Hero bar ticks " + count);
            barTicks[count] = mesh;
            return mesh;
        }

        /// <summary>
        /// The back (0) and fill (1) meshes of a hero's health bar, a flat bar one unit wide whose fill starts at x = 0
        /// and grows to x = 1, so scaling the fill's x scale shows the health left.
        /// </summary>
        public static Mesh HeroBarMesh(int part)
        {
            var cached = part == 0 ? barBack : barFill;
            if (cached != null) return cached;
            var k = new MeshKit();
            const float h = 0.11f;
            if (part == 0) k.Quad(new Vector3(-0.03f, -0.03f, 0), new Vector3(-0.03f, h + 0.03f, 0), new Vector3(1.03f, h + 0.03f, 0), new Vector3(1.03f, -0.03f, 0), Swatch.FeltBlack, 0.2f, 1f, true);
            else k.Quad(new Vector3(0, 0, -0.002f), new Vector3(0, h, -0.002f), new Vector3(1, h, -0.002f), new Vector3(1, 0, -0.002f), Swatch.Crop, 0.2f, 1f, true);
            var mesh = k.ToMesh(part == 0 ? "Hero bar back" : "Hero bar fill");
            if (part == 0) barBack = mesh; else barFill = mesh;
            return mesh;
        }
    }
}
