using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The soldiers and workers. Each is known by its outline from the match camera: the deputy broad with a shotgun
    /// across the body, the gunslinger a narrow flared coat with a pistol held out, the sparker a humming tank and mast on
    /// the back, the rider on a horse, the builder in a straw hat with planks on the back. Cloth is plain and worn, in the
    /// colours of each people; the side's colour is the neckerchief, the hat band and one more band of cloth.
    /// No figure is over 450 triangles, so every piece here is cut to its cheapest shape.
    /// </summary>
    public static partial class PlaceholderModels
    {
        // What the people being drawn wear: set by Clothe for each figure.
        static Swatch coatNow = Swatch.Iron, vestNow = Swatch.TimberDark, shirtNow = Swatch.Shirt, trousersNow = Swatch.Denim, hatNow = Swatch.Canvas, bootsNow = Swatch.TimberDark, scarfNow = Swatch.Leather;

        /// <summary>What is not in the side's colour. A figure is found from far above by three clear steps: a light hat, a body in
        /// the side's colour, dark legs. The people shows in the hat, the scarf, capes and gloves: frontier browns, elf greens and birch, orc hides, glacian furs, the Ancient Elves' white and sand.</summary>
        static void Clothe(string race)
        {
            coatNow = Swatch.Iron; vestNow = Swatch.TimberDark; shirtNow = Swatch.Shirt; trousersNow = Swatch.Iron; hatNow = Swatch.Canvas; bootsNow = Swatch.TimberDark; scarfNow = Swatch.Leather;
            if (race == "elf") { coatNow = Swatch.Pine; vestNow = Swatch.Juniper; shirtNow = Swatch.Birch; trousersNow = Swatch.Bark; hatNow = Swatch.Birch; bootsNow = Swatch.Leather; scarfNow = Swatch.Pine; }
            if (race == "orc") { coatNow = Swatch.HorseDark; vestNow = Swatch.Horse; shirtNow = Swatch.Duster; trousersNow = Swatch.TimberDark; hatNow = Swatch.Duster; bootsNow = Swatch.FeltBlack; scarfNow = Swatch.HorseDark; }
            if (race == "glacian") { coatNow = Swatch.IceDark; vestNow = Swatch.IceStone; shirtNow = Swatch.Snow; trousersNow = Swatch.IceDark; hatNow = Swatch.Snow; bootsNow = Swatch.Weathered; scarfNow = Swatch.IceStone; }
            if (race == "hag") { coatNow = Swatch.HagShawl; vestNow = Swatch.Bark; shirtNow = Swatch.Weathered; trousersNow = Swatch.TimberDark; hatNow = Swatch.HagShawl; bootsNow = Swatch.FeltBlack; scarfNow = Swatch.BogWater; }
            if (race == LatticeRace) { coatNow = Swatch.Snow; vestNow = Swatch.Duster; shirtNow = Swatch.Snow; trousersNow = Swatch.IceDark; hatNow = Swatch.Snow; bootsNow = Swatch.Leather; scarfNow = Swatch.Brass; }
        }

        // ---------------------------------------------------------------- pieces

        /// <summary>A four-sided rod from a to b, t0 thick at a and t1 at b; open at a, where something always covers it.</summary>
        static void Rod(Vector3 a, Vector3 b, float t0, float t1, Swatch s)
        {
            if (fine) { FineRod(a, b, t0, t1, s); return; }
            var axis = b - a;
            float len = axis.magnitude;
            f.Push(Matrix4x4.TRS(a, Quaternion.FromToRotation(Vector3.up, axis / len), Vector3.one));
            f.Taper(Vector3.zero, new Vector2(t0, t0), new Vector2(t1, t1), len, s, s);
            f.Pop();
        }

        /// <summary>
        /// A body drawn through rings along a path in the figure's middle plane: each ring stands square to the path, r.x to
        /// either side and r.y across. Closed at both ends when capped. swatches has one entry per length between rings.
        /// </summary>
        static void Loft(Vector3[] at, Vector2[] r, int sides, Swatch[] swatches, bool caps = true, float turn = 0f)
        {
            if (fine) { FineLoft(at, r, sides, swatches, caps); return; }
            int last = at.Length - 1;
            for (int k = 0; k < last; k++)
                for (int i = 0; i < sides; i++)
                {
                    float low = Mathf.Sin(turn + (i + 0.5f) * Mathf.PI * 2f / sides) * 0.35f + 0.45f;
                    f.QuadV(LoftPoint(at, r, k, i, sides, turn), LoftPoint(at, r, k, i + 1, sides, turn), LoftPoint(at, r, k + 1, i + 1, sides, turn), LoftPoint(at, r, k + 1, i, sides, turn), swatches[k], low, low + 0.15f);
                }
            if (!caps) return;
            for (int i = 1; i < sides - 1; i++)
            {
                f.Tri(LoftPoint(at, r, 0, 0, sides, turn), LoftPoint(at, r, 0, i + 1, sides, turn), LoftPoint(at, r, 0, i, sides, turn), swatches[0]);
                f.Tri(LoftPoint(at, r, last, 0, sides, turn), LoftPoint(at, r, last, i, sides, turn), LoftPoint(at, r, last, i + 1, sides, turn), swatches[last - 1]);
            }
        }

        static Vector3 LoftPoint(Vector3[] at, Vector2[] r, int k, int i, int sides, float turn)
        {
            var along = at[k < at.Length - 1 ? k + 1 : k] - at[k > 0 ? k - 1 : k];
            var across = new Vector3(0f, along.z, -along.y).normalized;
            float a = turn + i * Mathf.PI * 2f / sides;
            return at[k] + new Vector3(Mathf.Cos(a) * r[k].x, 0f, 0f) + across * (Mathf.Sin(a) * r[k].y);
        }

        /// <summary>A soldier's head: the neck is its pivot; a nose, eyes as two dark marks, and what the people add.</summary>
        static void SoldierHead(float neck, float y, float r, int rings = 4)
        {
            f.To(Limb.Head, new Vector3(0f, neck, 0f));
            if (fine) { FineHead(neck, y, r); RaceHead(y, r); return; }
            f.Blob(new Vector3(0, y, 0), new Vector3(r, r * 1.1f, r), 6, rings, skinNow);
            f.Tri(new Vector3(-r * 0.2f, y - r * 0.3f, r * 0.86f), new Vector3(0f, y + r * 0.15f, r * 0.95f), new Vector3(0f, y - r * 0.22f, r * 1.26f), skinNow);
            f.Tri(new Vector3(0f, y - r * 0.22f, r * 1.26f), new Vector3(0f, y + r * 0.15f, r * 0.95f), new Vector3(r * 0.2f, y - r * 0.3f, r * 0.86f), skinNow);
            for (int side = -1; side <= 1; side += 2)
            {
                var e = new Vector3(side * r * 0.4f, y + r * 0.02f, r * 0.96f);
                f.Quad(e + new Vector3(r * 0.13f, 0f, 0f), e + new Vector3(r * 0.13f, r * 0.24f, -r * 0.05f), e + new Vector3(-r * 0.13f, r * 0.24f, -r * 0.05f), e + new Vector3(-r * 0.13f, 0f, 0f), Swatch.FeltBlack);
            }
            RaceHead(y, r);
        }

        /// <summary>A felt hat: a brim of one thickness curled at the sides and dipped in front, a pinched crown with its band.</summary>
        static void SoldierHat(float y, float rx, float rz, float curl, float dip, Vector2 crown, Vector2 top, float h, float dent, Swatch s, Swatch band, float bandHeight)
        {
            if (fine) { FineBrim(y, rx, rz, s, curl, dip, dip * 0.4f, 0f, s); FineCrown(y, crown, top, h, dent, s, band, bandHeight, 0f); return; }
            const int n = 8;
            for (int i = 0; i < n; i++)
            {
                var o0 = BrimEdge(y, rx, rz, i, n, curl, dip, dip * 0.4f); var o1 = BrimEdge(y, rx, rz, i + 1, n, curl, dip, dip * 0.4f);
                var i0 = BrimEdge(y, 0.06f, 0.06f, i, n, 0f, 0f, 0f); var i1 = BrimEdge(y, 0.06f, 0.06f, i + 1, n, 0f, 0f, 0f);
                f.QuadV(i1, i0, o0, o1, s, 0.75f, 0.95f);
                f.QuadV(i0, i1, o1, o0, s, 0f, 0.2f);
            }
            Crown(y, crown, top, h, dent, s, band, bandHeight, 7);
        }

        /// <summary>The neckerchief in the side's colour: a thick roll round the neck and a corner hanging in front and behind.</summary>
        static void Kerchief(float y, float r, float drop, float front, float back, Swatch s)
        {
            if (fine) { FineKerchief(y, r, drop, front, back, s); return; }
            f.Cylinder(new Vector3(0, y - 0.045f, 0), r * 1.45f, r, 0.075f, 6, s, s, false);
            f.Tri(new Vector3(r * 1.25f, y - 0.03f, front * 0.8f), new Vector3(-r * 1.25f, y - 0.03f, front * 0.8f), new Vector3(0f, y - drop, front), s);
            f.Tri(new Vector3(-r * 1.55f, y - 0.02f, -back * 0.92f), new Vector3(r * 1.55f, y - 0.02f, -back * 0.92f), new Vector3(0f, y - drop * 1.3f, -back), s);
        }

        /// <summary>A bent arm: sleeve to the elbow and on to a fist. The arm stays selected for what it holds.</summary>
        static void SoldierArm(int side, Vector3 shoulder, Vector3 elbow, Vector3 hand, float thick, Swatch sleeve, Swatch fore)
        {
            f.To(side < 0 ? Limb.ArmL : Limb.ArmR, shoulder);
            if (fine) { FineArm(shoulder, elbow, hand, thick, sleeve, fore, skinNow); return; }
            Rod(shoulder + (shoulder - elbow).normalized * thick * 0.35f, elbow, thick * 1.25f, thick * 0.95f, sleeve);
            Rod(elbow, hand, thick * 0.95f, thick * 0.8f, fore);
            f.Blob(hand, Vector3.one * thick * 0.62f, 4, 2, skinNow);
        }

        /// <summary>A six-pointed tin star: two triangles, facing the front.</summary>
        static void Badge(Vector3 c, float r, Swatch s)
        {
            float w = r * 0.87f, h = r * 0.5f;
            f.Tri(c + new Vector3(w, -h, 0f), c + new Vector3(0f, r, 0f), c + new Vector3(-w, -h, 0f), s);
            f.Tri(c + new Vector3(-w, h, 0.002f), c + new Vector3(0f, -r, 0.002f), c + new Vector3(w, h, 0.002f), s);
        }

        // ---------------------------------------------------------------- the soldiers

        static void Deputy(Swatch team, Swatch dark)
        {
            // A broad lawman: an open jacket in the side's colour with a tin star, a cartridge belt over the shoulder, a wide hat
            // pinched at the crown, and a short double-barrelled shotgun held across the body.
            Legs(0.08f, 0.28f, 0.088f, trousersNow, bootsNow);
            Trunk(0.27f, new Vector2(0.15f, 0.105f), new Vector2(0.185f, 0.115f), 0.29f, shirtNow, 7);
            var vest = new Cloth { At = new Vector3(0f, 0.2f, 0f), Hem = new Vector2(0.19f, 0.145f), Top = new Vector2(0.18f, 0.12f), Height = 0.355f, Sides = 6, From = 34f, To = 326f };
            Stripe(vest, 0f, 1f, team, 0.008f);
            Belt(0.272f, 0.16f, 0.118f, 0.045f, bootsNow);
            Rod(new Vector3(-0.13f, 0.55f, 0.1f), new Vector3(0.13f, 0.3f, 0.13f), 0.045f, 0.045f, Swatch.Brass);
            Badge(new Vector3(0.1f, 0.47f, 0.148f), 0.045f, Swatch.GoldFleck);
            Kerchief(0.59f, 0.085f, 0.14f, 0.14f, 0.185f, scarfNow);
            var sl = new Vector3(-0.19f, 0.51f, 0f); var el = new Vector3(-0.245f, 0.38f, 0.06f);
            // Rounded, the jacket becomes a vest over shirt sleeves: one garment carries the side's colour.
            var sleeve = fine ? shirtNow : team;
            if (fine) HipHolster(0.155f, 0.27f, 0.02f);
            SoldierArm(-1, sl, el, new Vector3(-0.06f, 0.385f, 0.24f), 0.078f, sleeve, sleeve);
            var sr = new Vector3(0.19f, 0.51f, 0f); var er = new Vector3(0.255f, 0.375f, -0.02f);
            SoldierArm(1, sr, er, new Vector3(0.14f, 0.36f, 0.1f), 0.078f, sleeve, sleeve);
            Rod(new Vector3(0.12f, 0.365f, 0.11f), new Vector3(-0.14f, 0.425f, 0.43f), 0.05f, 0.046f, Swatch.Iron);
            Rod(new Vector3(0.12f, 0.37f, 0.12f), new Vector3(0.235f, 0.33f, -0.06f), 0.05f, 0.08f, Swatch.Timber);
            SoldierHead(0.6f, 0.675f, 0.086f);
            SoldierHat(0.73f, 0.22f, 0.2f, 0.06f, -0.035f, new Vector2(0.088f, 0.1f), new Vector2(0.06f, 0.085f), 0.115f, 0.035f, hatNow, team, 0.04f);
            f.To(Limb.Upper);
        }

        static void Gunslinger(Swatch team, Swatch dark)
        {
            // Narrow and tall: a long coat in the side's colour, a dark cape over the shoulders, flared at the knee and split behind, a pale waistcoat, a flat low hat, a sash
            // with its end hanging, and a long pistol held out in front; the other hand holds the coat back.
            Legs(0.05f, 0.33f, 0.064f, Swatch.FeltBlack, bootsNow);
            Trunk(0.3f, new Vector2(0.1f, 0.075f), new Vector2(0.125f, 0.08f), 0.28f, shirtNow, 6);
            var coat = new Cloth { At = new Vector3(0f, 0.1f, 0f), Hem = new Vector2(0.215f, 0.16f), Top = new Vector2(0.135f, 0.092f), Height = 0.49f, Sides = 8, From = 38f, To = 322f, Sweep = 0.1f };
            // Rounded, the long coat is of plain cloth and the cape over it, wider, is the side's.
            var cloth = fine ? vestNow : team;
            Hang(coat, cloth);
            var collar = new Cloth { At = new Vector3(0f, 0.55f, 0f), Hem = new Vector2(0.185f, 0.125f), Top = new Vector2(0.09f, 0.08f), Height = 0.075f, Sides = 7 };
            if (fine)
            {
                collar = new Cloth { At = new Vector3(0f, 0.43f, 0f), Hem = new Vector2(0.235f, 0.175f), Top = new Vector2(0.085f, 0.075f), Height = 0.195f, Sides = 7 };
                Hang(collar, team);
                HipHolster(0.115f, 0.34f, 0.02f);
            }
            else Stripe(collar, 0f, 1f, coatNow, 0f);
            Trunk(0.32f, new Vector2(0.12f, 0.095f), new Vector2(0.12f, 0.095f), 0.05f, team, 6, false);
            f.Quad(new Vector3(-0.03f, 0.33f, 0.1f), new Vector3(-0.09f, 0.33f, 0.1f), new Vector3(-0.11f, 0.17f, 0.125f), new Vector3(-0.06f, 0.15f, 0.125f), team, true);
            if (!fine) Kerchief(0.615f, 0.068f, 0.11f, 0.115f, 0.16f, shirtNow);
            else FineHoop(Matrix4x4.Translate(new Vector3(0f, 0.615f, 0f)), 0.072f, 0.026f, 8, scarfNow);
            SoldierArm(-1, new Vector3(-0.14f, 0.555f, 0f), new Vector3(-0.235f, 0.44f, -0.03f), new Vector3(-0.17f, 0.32f, 0.06f), 0.06f, cloth, cloth);
            SoldierArm(1, new Vector3(0.14f, 0.555f, 0f), new Vector3(0.2f, 0.44f, 0.06f), new Vector3(0.15f, 0.49f, 0.25f), 0.06f, cloth, cloth);
            Rod(new Vector3(0.15f, 0.515f, 0.23f), new Vector3(0.15f, 0.535f, 0.45f), 0.042f, 0.028f, Swatch.Stone);
            SoldierHead(0.63f, 0.705f, 0.076f);
            SoldierHat(0.755f, 0.185f, 0.185f, 0f, -0.012f, new Vector2(0.08f, 0.085f), new Vector2(0.077f, 0.08f), 0.07f, 0f, HatOr(Swatch.FeltBlack), team, 0.032f);
            f.To(Limb.Upper);
        }

        // Black for the human figures, the people's own hat colour for the others.
        static Swatch HatOr(Swatch human) { return raceNow == "" ? human : hatNow; }

        static void Rider(Swatch team, Swatch dark)
        {
            // A light horseman: short jacket, hat down, a curved saber up at the shoulder, reins in the other hand.
            RiggedHorse(team, dark);
            Astride(0.07f, trousersNow, bootsNow);
            const float y = HorseSeat;
            f.To(Limb.Upper, new Vector3(0f, y, 0f));
            Trunk(y - 0.02f, new Vector2(0.12f, 0.085f), new Vector2(0.145f, 0.09f), 0.265f, team, 6);
            if (fine)
            {
                Belt(y - 0.005f, 0.13f, 0.095f, 0.04f, Swatch.Leather);
                // A leather waistcoat, open over the shirt.
                Hang(new Cloth { At = new Vector3(0f, y + 0.02f, 0f), Hem = new Vector2(0.142f, 0.1f), Top = new Vector2(0.14f, 0.092f), Height = 0.22f, Sides = 6, From = 42f, To = 318f }, vestNow);
            }
            Kerchief(y + 0.275f, 0.072f, 0.13f, 0.115f, 0.15f, scarfNow);
            f.To(Limb.ArmL, new Vector3(-0.15f, y + 0.21f, 0f));
            if (fine) FineArm(new Vector3(-0.15f, y + 0.21f, 0f), new Vector3(-0.2f, y + 0.09f, 0.04f), new Vector3(-0.05f, y + 0.08f, 0.2f), 0.062f, team, team, skinNow);
            else Rod(new Vector3(-0.15f, y + 0.22f, 0f), new Vector3(-0.05f, y + 0.08f, 0.2f), 0.075f, 0.055f, team);
            SoldierArm(1, new Vector3(0.15f, y + 0.21f, 0f), new Vector3(0.24f, y + 0.1f, 0.02f), new Vector3(0.25f, y + 0.2f, 0.15f), 0.062f, team, team);
            Rod(new Vector3(0.25f, y + 0.17f, 0.14f), new Vector3(0.27f, y + 0.44f, 0.2f), 0.034f, 0.03f, Swatch.Stone);
            f.Tri(new Vector3(0.27f, y + 0.43f, 0.22f), new Vector3(0.275f, y + 0.62f, 0.1f), new Vector3(0.27f, y + 0.43f, 0.18f), Swatch.Stone);
            f.Tri(new Vector3(0.27f, y + 0.43f, 0.18f), new Vector3(0.275f, y + 0.62f, 0.1f), new Vector3(0.27f, y + 0.43f, 0.22f), Swatch.Stone);
            SoldierHead(y + 0.28f, y + 0.355f, 0.078f, 3);
            SoldierHat(y + 0.405f, 0.17f, 0.19f, 0.075f, -0.03f, new Vector2(0.082f, 0.095f), new Vector2(0.055f, 0.075f), 0.1f, 0.03f, hatNow, team, 0.036f);
            f.To(Limb.Upper);
        }

        static void Sparker(Swatch team, Swatch dark)
        {
            // A spark-thrower: a quilted smock to the knee, long leather gloves, a skullcap and brass goggles, a brass tank on the back with a coil
            // mast over the head, and a long forked copper rod held in both hands with the spark at its end.
            Legs(0.062f, 0.27f, 0.074f, trousersNow, bootsNow);
            var smock = new Cloth { At = new Vector3(0f, 0.14f, 0f), Hem = new Vector2(0.18f, 0.145f), Top = new Vector2(0.15f, 0.1f), Height = 0.42f, Sides = 7 };
            Stripe(smock, 0f, 1f, team, 0f);
            Trunk(0.29f, new Vector2(0.172f, 0.135f), new Vector2(0.168f, 0.13f), 0.05f, vestNow, 7, false);
            // The tank, its mast with two rings, the spark over it.
            f.Cylinder(new Vector3(0, 0.27f, -0.19f), 0.1f, 0.085f, 0.28f, 7, Swatch.Brass, Swatch.Copper);
            Rod(new Vector3(0, 0.54f, -0.19f), new Vector3(0, 0.86f, -0.2f), 0.045f, 0.03f, Swatch.Copper);
            f.Cylinder(new Vector3(0, 0.64f, -0.19f), 0.07f, 0.07f, 0.028f, 6, Swatch.Brass, Swatch.Brass);
            f.Cylinder(new Vector3(0, 0.76f, -0.195f), 0.092f, 0.092f, 0.028f, 6, Swatch.Brass, Swatch.Brass);
            f.GlowGem(new Vector3(0, 0.9f, -0.2f), 0.07f, Swatch.Electric);
            Kerchief(0.595f, 0.075f, 0.11f, 0.12f, 0.1f, scarfNow);
            SoldierArm(-1, new Vector3(-0.155f, 0.515f, 0f), new Vector3(-0.22f, 0.39f, 0.05f), new Vector3(-0.02f, 0.4f, 0.22f), 0.068f, team, vestNow);
            SoldierArm(1, new Vector3(0.155f, 0.515f, 0f), new Vector3(0.23f, 0.38f, 0f), new Vector3(0.14f, 0.34f, 0.1f), 0.068f, team, vestNow);
            Rod(new Vector3(0.2f, 0.315f, 0.02f), new Vector3(-0.1f, 0.47f, 0.42f), 0.03f, 0.036f, Swatch.Copper);
            f.Beam(new Vector3(-0.15f, 0.46f, 0.385f), new Vector3(-0.05f, 0.48f, 0.455f), 0.026f, Swatch.Brass);
            f.GlowGem(new Vector3(-0.125f, 0.49f, 0.46f), 0.05f, Swatch.Electric);
            SoldierHead(0.59f, 0.665f, 0.082f);
            f.Block(new Vector3(0, 0.665f, 0.045f), new Vector3(0.165f, 0.05f, 0.07f), Swatch.Brass);
            f.Quad(new Vector3(0.07f, 0.673f, 0.082f), new Vector3(0.07f, 0.707f, 0.082f), new Vector3(-0.07f, 0.707f, 0.082f), new Vector3(-0.07f, 0.673f, 0.082f), Swatch.Window);
            // A quilted cap with the side's band round it.
            f.Cylinder(new Vector3(0, 0.705f, -0.005f), 0.094f, 0.088f, 0.034f, 7, team, team, false);
            f.Cylinder(new Vector3(0, 0.735f, -0.005f), 0.092f, 0.045f, 0.055f, 7, hatNow, hatNow);
            f.To(Limb.Upper);
        }

        static void Builder(Swatch team, Swatch dark)
        {
            // The master builder: a broad straw hat, overalls over a rolled-up shirt, a tool belt, two planks and a saw
            // strapped across the back, a long-hafted hammer in the hand.
            Legs(0.07f, 0.28f, 0.084f, trousersNow, bootsNow);
            Trunk(0.27f, new Vector2(0.14f, 0.1f), new Vector2(0.165f, 0.105f), 0.28f, team, 7);
            var bib = new Cloth { At = new Vector3(0f, 0.25f, 0f), Hem = new Vector2(0.15f, 0.112f), Top = new Vector2(0.155f, 0.112f), Height = 0.2f, Sides = 7 };
            Stripe(bib, 0f, 1f, trousersNow, 0f);
            Rod(new Vector3(-0.075f, 0.44f, 0.11f), new Vector3(-0.1f, 0.565f, 0.05f), 0.034f, 0.034f, trousersNow);
            Rod(new Vector3(0.075f, 0.44f, 0.11f), new Vector3(0.1f, 0.565f, 0.05f), 0.034f, 0.034f, trousersNow);
            Belt(0.27f, 0.165f, 0.125f, 0.05f, Swatch.Leather);
            f.Block(new Vector3(-0.15f, 0.19f, 0.06f), new Vector3(0.07f, 0.1f, 0.08f), Swatch.Leather);
            f.Beam(new Vector3(-0.27f, 0.32f, -0.15f), new Vector3(0.22f, 0.6f, -0.15f), 0.06f, Swatch.Plank);
            f.Beam(new Vector3(-0.23f, 0.25f, -0.15f), new Vector3(0.27f, 0.53f, -0.155f), 0.055f, Swatch.Timber);
            Kerchief(0.585f, 0.08f, 0.12f, 0.125f, 0.19f, scarfNow);
            var sl = new Vector3(-0.175f, 0.51f, 0f); var el = new Vector3(-0.235f, 0.39f, 0.02f);
            SoldierArm(-1, sl, el, new Vector3(-0.19f, 0.3f, 0.12f), 0.072f, team, skinNow);
            SoldierArm(1, new Vector3(0.175f, 0.51f, 0f), new Vector3(0.24f, 0.39f, 0.01f), new Vector3(0.21f, 0.38f, 0.16f), 0.072f, team, skinNow);
            Rod(new Vector3(0.21f, 0.29f, 0.15f), new Vector3(0.225f, 0.64f, 0.2f), 0.034f, 0.03f, Swatch.Timber);
            f.Block(new Vector3(0.225f, 0.61f, 0.2f), new Vector3(0.07f, 0.075f, 0.17f), Swatch.Iron);
            SoldierHead(0.585f, 0.66f, 0.083f);
            SoldierHat(0.715f, 0.205f, 0.215f, 0f, -0.04f, new Vector2(0.094f, 0.098f), new Vector2(0.07f, 0.075f), 0.085f, 0f, Swatch.Hay, team, 0.034f);
            f.To(Limb.Upper);
        }

        /// <summary>
        /// A hauler of a town, as one mesh (they are drawn by the dozen): a bent figure in a shirt of the side's colour with a strap over
        /// the shoulder, a light cap and a kerchief. Facing +z.
        /// </summary>
        public static Mesh HaulerMesh(int owner)
        {
            lite = false;
            SetFine(false);
            raceNow = RaceOf(owner);
            f.Begin(0.88f, LegStretch(raceNow), 0.85f);
            skinNow = SkinOf(raceNow);
            Clothe(raceNow);
            HaulerFigure(Swatches.Cloth(owner));
            return f.Whole.ToMesh("Hauler " + owner);
        }

        static readonly Mesh[] fallenHats = new Mesh[Sim.Sides.MaxSeats];

        /// <summary>The hat somebody of this side leaves behind: its people's felt and the side's band, the brim at the origin.</summary>
        public static Mesh FallenHat(int owner)
        {
            int k = Mathf.Clamp(owner, 0, fallenHats.Length - 1);
            if (fallenHats[k] != null) return fallenHats[k];
            lite = false;
            SetFine(false);
            raceNow = RaceOf(k);
            f.Begin(1f);
            Clothe(raceNow);
            SoldierHat(0f, 0.2f, 0.19f, 0.05f, -0.03f, new Vector2(0.085f, 0.095f), new Vector2(0.06f, 0.08f), 0.11f, 0.03f, hatNow, Swatches.Cloth(k), 0.04f);
            return fallenHats[k] = f.Whole.ToMesh("Fallen hat " + k);
        }

        static void HaulerFigure(Swatch team)
        {
            Legs(0.055f, 0.23f, 0.07f, trousersNow, bootsNow);
            Trunk(0.22f, new Vector2(0.115f, 0.085f), new Vector2(0.13f, 0.085f), 0.22f, team, 6);
            Rod(new Vector3(-0.1f, 0.44f, 0.07f), new Vector3(0.1f, 0.24f, 0.1f), 0.035f, 0.035f, Swatch.Leather);
            Kerchief(0.465f, 0.065f, 0.1f, 0.1f, 0.11f, scarfNow);
            Rod(new Vector3(-0.135f, 0.42f, 0f), new Vector3(-0.1f, 0.28f, 0.12f), 0.065f, 0.05f, team);
            Rod(new Vector3(0.135f, 0.42f, 0f), new Vector3(0.1f, 0.28f, 0.12f), 0.065f, 0.05f, team);
            f.To(Limb.Head, new Vector3(0f, 0.465f, 0f));
            f.Blob(new Vector3(0, 0.525f, 0.01f), new Vector3(0.07f, 0.075f, 0.07f), 6, 3, skinNow);
            f.Cylinder(new Vector3(0, 0.555f, 0.005f), 0.082f, 0.07f, 0.045f, 7, hatNow, hatNow);
            f.Quad(new Vector3(0.07f, 0.56f, 0.06f), new Vector3(-0.07f, 0.56f, 0.06f), new Vector3(-0.045f, 0.55f, 0.14f), new Vector3(0.045f, 0.55f, 0.14f), hatNow, true);
        }
    }
}
