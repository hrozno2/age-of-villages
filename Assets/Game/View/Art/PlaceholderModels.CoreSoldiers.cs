using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The core game's soldiers besides the old four: the helpers and the machines, each known from far above by one big
    /// thing: the healers' board, a bird with its wings out, a striped sunshade, a lantern staff, a rack of shells, a
    /// turret, a gunner behind his barrels, two tall wheels, a balloon. One model of each for every race, drawn in the
    /// race's materials (Geared), with one of its people aboard.
    /// </summary>
    public static partial class PlaceholderModels
    {
        /// <summary>The soldier that preaches; the hero of that name has a figure of its own.</summary>
        public const string ParsonId = "parson";

        /// <summary>The figure a soldier of this def id is drawn as.</summary>
        public static string SoldierFigure(string id) { return id == PreacherId ? ParsonId : id; }

        // ---------------------------------------------------------------- pieces

        // A big round body, with sides enough for its size.
        static void Bulk(Vector3 c, Vector3 r, Swatch s)
        {
            float was = detail;
            detail *= 1.7f;
            f.Blob(c, r, 9, 5, s);
            detail = was;
        }

        // A hoop standing across the way the figure faces: a balloon's band.
        static void Band(float y, float z, float radius, float thick, Swatch s)
        {
            float was = detail;
            detail *= 1.5f;
            Hoop(Matrix4x4.TRS(new Vector3(0f, y, z), Quaternion.Euler(90f, 0f, 0f), Vector3.one), radius, thick, 10, s);
            detail = was;
        }

        // A spoked wheel standing on the ground, x from the middle: a piece of its own, which turns about its axle.
        static void FigWheel(Limb wheel, float x, float z, float r)
        {
            var c = new Vector3(x, r, z);
            f.To(wheel, c);
            f.Push(Matrix4x4.TRS(c, Quaternion.identity, new Vector3(1f, 1f, f.Scale.y / f.Scale.z))); // round, however broad its people are drawn
            float was = detail;
            detail *= 1.5f;
            Hoop(Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, 90f)), r - 0.026f, 0.03f, 12, Swatch.TimberDark);
            detail = was;
            for (int i = 0; i < 3; i++)
            {
                float a = i * Mathf.PI / 3f + 0.4f;
                var d = new Vector3(0f, Mathf.Cos(a), Mathf.Sin(a)) * (r - 0.03f);
                f.Beam(-d, d, 0.032f, Swatch.Timber);
            }
            f.Pop();
            f.To(Limb.Base);
        }

        static void FourWheels(float x, float z, float r)
        {
            FigWheel(Limb.LegFL, -x, z, r); FigWheel(Limb.LegFR, x, z, r);
            FigWheel(Limb.LegBL, -x, -z, r); FigWheel(Limb.LegBR, x, -z, r);
        }

        // Somebody riding a machine: a piece of its own, for a wreck has nobody aboard.
        static void Aboard(Vector3 waist, Swatch team)
        {
            f.To(Limb.Upper, waist);
            Crew(waist, 0.95f, team);
            f.To(Limb.Base);
        }

        // One of the people aboard, from the waist up.
        static void Crew(Vector3 waist, float k, Swatch team)
        {
            Plain();
            f.Push(waist, 0f, k);
            Trunk(0f, new Vector2(0.14f, 0.1f), new Vector2(0.17f, 0.1f), 0.27f, team, 7);
            for (int side = -1; side <= 1; side += 2) Rod(new Vector3(side * 0.16f, 0.22f, 0f), new Vector3(side * 0.09f, 0.1f, 0.24f), 0.08f, 0.06f, team);
            f.Blob(new Vector3(0f, 0.38f, 0.01f), new Vector3(0.088f, 0.1f, 0.09f), 7, 4, skinNow);
            Headdress(0.43f, 1.15f, team);
            f.Pop();
            Geared();
        }

        // A felt hat on a human, the race's own on the others.
        static void Headdress(float y, float k, Swatch team)
        {
            if (people.Head != Headgear.Felt) { RaceHat(y, k, team); return; }
            SoldierHat(y, 0.2f * k, 0.19f * k, 0.05f, -0.03f, new Vector2(0.085f, 0.095f) * k, new Vector2(0.06f, 0.08f) * k, 0.1f * k, 0.03f, hatNow, team, 0.036f);
        }

        // ---------------------------------------------------------------- the helpers

        static void Medic(Swatch team)
        {
            // A pale apron over the side's colour, and over the pack a green cross on a white board (a red one is the Red Cross's own); a bag in the hand.
            Legs(0.065f, 0.28f, 0.078f, trousersNow, bootsNow);
            Trunk(0.27f, new Vector2(0.14f, 0.1f), new Vector2(0.165f, 0.105f), 0.29f, team, 7);
            Hang(new Cloth { At = new Vector3(0f, 0.12f, 0f), Hem = new Vector2(0.19f, 0.15f), Top = new Vector2(0.158f, 0.118f), Height = 0.3f, Sides = 8, From = -75f, To = 75f }, Swatch.Paint);
            Kerchief(0.59f, 0.08f, 0.12f, 0.12f, 0.14f, scarfNow);
            Geared();
            f.Block(new Vector3(0f, 0.3f, -0.18f), new Vector3(0.28f, 0.24f, 0.13f), Swatch.Leather);
            Rod(new Vector3(0f, 0.4f, -0.2f), new Vector3(0f, 0.86f, -0.22f), 0.03f, 0.028f, Swatch.TimberDark);
            Plain();
            f.Block(new Vector3(0f, 0.82f, -0.22f), new Vector3(0.27f, 0.27f, 0.024f), Swatch.Paint);
            f.Block(new Vector3(0f, 0.85f, -0.22f), new Vector3(0.065f, 0.21f, 0.05f), Swatch.Leaf);
            f.Block(new Vector3(0f, 0.92f, -0.22f), new Vector3(0.21f, 0.065f, 0.05f), Swatch.Leaf);
            SoldierArm(-1, new Vector3(-0.17f, 0.51f, 0f), new Vector3(-0.235f, 0.39f, 0.02f), new Vector3(-0.235f, 0.27f, 0.09f), 0.07f, team, Swatch.Paint);
            f.Block(new Vector3(-0.235f, 0.13f, 0.1f), new Vector3(0.09f, 0.13f, 0.19f), bootsNow);
            SoldierArm(1, new Vector3(0.17f, 0.51f, 0f), new Vector3(0.235f, 0.4f, 0.03f), new Vector3(0.16f, 0.42f, 0.18f), 0.07f, team, Swatch.Paint);
            SoldierHead(0.6f, 0.675f, 0.084f);
            Headdress(0.73f, 0.92f, team);
            f.To(Limb.Upper);
        }

        static void Hawker(Swatch team)
        {
            // A long plain coat over the side's waistcoat, a great bird on the fist held high, its wings out.
            Legs(0.055f, 0.31f, 0.068f, trousersNow, bootsNow);
            Trunk(0.29f, new Vector2(0.115f, 0.085f), new Vector2(0.14f, 0.09f), 0.28f, team, 7);
            Hang(new Cloth { At = new Vector3(0f, 0.18f, 0f), Hem = new Vector2(0.19f, 0.15f), Top = new Vector2(0.145f, 0.1f), Height = 0.4f, Sides = 8, From = 62f, To = 298f, Sweep = 0.05f }, vestNow);
            Kerchief(0.6f, 0.076f, 0.12f, 0.12f, 0.15f, team);
            SoldierArm(-1, new Vector3(-0.15f, 0.53f, 0f), new Vector3(-0.21f, 0.41f, 0.02f), new Vector3(-0.17f, 0.31f, 0.09f), 0.064f, team, team);
            SoldierArm(1, new Vector3(0.15f, 0.53f, 0f), new Vector3(0.26f, 0.5f, 0.06f), new Vector3(0.3f, 0.7f, 0.13f), 0.064f, team, bootsNow);
            Geared();
            var at = new Vector3(0.3f, 0.86f, 0.13f);
            f.Blob(at, new Vector3(0.07f, 0.08f, 0.14f), 7, 4, Swatch.TimberDark);
            f.Blob(at + new Vector3(0f, 0.09f, 0.12f), new Vector3(0.05f, 0.05f, 0.06f), 6, 4, Swatch.Canvas);
            Rod(at + new Vector3(0f, 0.09f, 0.17f), at + new Vector3(0f, 0.06f, 0.24f), 0.034f, 0.005f, Swatch.HardHat);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 W(float x, float y, float z) { return at + new Vector3(side * x, y, z); }
                Fin(W(0.04f, 0.03f, 0.09f), W(0.28f, 0.17f, 0.12f), W(0.28f, 0.13f, -0.14f), W(0.04f, 0.02f, -0.09f), 0.02f, Swatch.TimberDark);
                Fin(W(0.28f, 0.17f, 0.12f), W(0.53f, 0.12f, 0f), W(0.46f, 0.08f, -0.18f), W(0.28f, 0.13f, -0.14f), 0.016f, Swatch.Canvas);
            }
            Fin(at + new Vector3(-0.04f, 0f, -0.1f), at + new Vector3(0.04f, 0f, -0.1f), at + new Vector3(0.09f, -0.03f, -0.3f), at + new Vector3(-0.09f, -0.03f, -0.3f), 0.016f, Swatch.Canvas);
            Plain();
            SoldierHead(0.61f, 0.685f, 0.08f);
            Headdress(0.735f, 0.88f, team);
            f.To(Limb.Upper);
        }

        static void TonicSeller(Swatch team)
        {
            // A walking shop: a cabinet of bottles on the back under a wide sunshade striped in the side's colour.
            Legs(0.055f, 0.3f, 0.068f, trousersNow, bootsNow);
            Trunk(0.28f, new Vector2(0.125f, 0.1f), new Vector2(0.145f, 0.095f), 0.29f, team, 7);
            Kerchief(0.6f, 0.074f, 0.1f, 0.115f, 0.12f, scarfNow);
            Geared();
            f.Block(new Vector3(0f, 0.27f, -0.2f), new Vector3(0.32f, 0.36f, 0.14f), Swatch.Timber);
            for (int i = 0; i < 6; i++)
                f.Block(new Vector3(-0.1f + i % 3 * 0.1f, 0.3f + i / 3 * 0.16f, -0.275f), new Vector3(0.055f, 0.11f, 0.04f), i % 3 == 0 ? Swatch.Leaf : i % 3 == 1 ? Swatch.Electric : Swatch.BarnRed);
            Rod(new Vector3(0f, 0.55f, -0.18f), new Vector3(0f, 1.12f, -0.1f), 0.034f, 0.028f, Swatch.TimberDark);
            var top = new Vector3(0f, 1.15f, -0.09f);
            for (int i = 0; i < 8; i++)
            {
                Vector3 Rim(float turn, float r, float y) { return top + new Vector3(Mathf.Cos(turn * Mathf.PI / 4f) * r, y, Mathf.Sin(turn * Mathf.PI / 4f) * r); }
                var s = i % 2 == 0 ? team : Swatch.Canvas;
                f.Quad(Rim(i, 0.36f, -0.14f), top, top, Rim(i + 1, 0.36f, -0.14f), s, true);
                f.Quad(Rim(i, 0.36f, -0.14f), Rim(i + 1, 0.36f, -0.14f), Rim(i + 0.7f, 0.36f, -0.2f), Rim(i + 0.3f, 0.36f, -0.2f), s, true);
            }
            Plain();
            Tip(top + Vector3.down * 0.03f, Vector3.up, 0.2f);
            SoldierArm(-1, new Vector3(-0.155f, 0.53f, 0f), new Vector3(-0.22f, 0.41f, 0f), new Vector3(-0.17f, 0.31f, 0.08f), 0.064f, shirtNow, shirtNow);
            SoldierArm(1, new Vector3(0.155f, 0.53f, 0f), new Vector3(0.22f, 0.43f, 0.07f), new Vector3(0.17f, 0.5f, 0.22f), 0.064f, shirtNow, shirtNow);
            f.Cylinder(new Vector3(0.17f, 0.5f, 0.23f), 0.038f, 0.034f, 0.09f, 6, Swatch.Leaf, Swatch.Canvas);
            SoldierHead(0.61f, 0.685f, 0.078f);
            Headdress(0.735f, 0.85f, team);
            f.To(Limb.Upper);
        }

        static void Parson(Swatch team)
        {
            // A dark robe to the ground, a stole in the side's colour before and behind, an open book, a lantern on a tall staff.
            var robe = people.Head == Headgear.Felt ? Swatch.FeltBlack : coatNow;
            Legs(0.05f, 0.3f, 0.066f, robe, bootsNow);
            Trunk(0.28f, new Vector2(0.13f, 0.1f), new Vector2(0.145f, 0.095f), 0.3f, robe, 7);
            Hang(new Cloth { At = new Vector3(0f, -0.1f, 0f), Hem = new Vector2(0.24f, 0.21f), Top = new Vector2(0.14f, 0.11f), Height = 0.44f, Sides = 9 }, robe);
            for (int way = -1; way <= 1; way += 2)
                f.Quad(new Vector3(-0.08f, 0.54f, 0.13f * way), new Vector3(-0.1f, -0.02f, 0.235f * way), new Vector3(0.1f, -0.02f, 0.235f * way), new Vector3(0.08f, 0.54f, 0.13f * way), team, true);
            Hang(new Cloth { At = new Vector3(0f, 0.44f, 0f), Hem = new Vector2(0.225f, 0.17f), Top = new Vector2(0.085f, 0.075f), Height = 0.17f, Sides = 8 }, team);
            SoldierArm(1, new Vector3(0.155f, 0.53f, 0f), new Vector3(0.22f, 0.41f, 0.05f), new Vector3(0.12f, 0.42f, 0.2f), 0.066f, robe, robe);
            for (int side = -1; side <= 1; side += 2)
                f.Quad(new Vector3(0.1f, 0.44f, 0.17f), new Vector3(0.1f, 0.5f, 0.31f), new Vector3(0.1f + side * 0.11f, 0.53f, 0.31f), new Vector3(0.1f + side * 0.11f, 0.47f, 0.17f), Swatch.Paint, true);
            SoldierArm(-1, new Vector3(-0.155f, 0.53f, 0f), new Vector3(-0.23f, 0.42f, 0.05f), new Vector3(-0.24f, 0.45f, 0.19f), 0.066f, robe, robe);
            Geared();
            var top = new Vector3(-0.24f, 1.02f, 0.2f);
            Rod(new Vector3(-0.24f, -0.12f, 0.2f), top, 0.036f, 0.034f, Swatch.Timber);
            f.Cylinder(top, 0.06f, 0.06f, 0.11f, 7, Swatch.Hay, Swatch.Hay);
            f.Cylinder(top + Vector3.up * 0.11f, 0.08f, 0.015f, 0.07f, 7, Swatch.Brass, Swatch.Brass);
            Plain();
            Tip(top + Vector3.up * 0.15f, Vector3.up, 0.26f);
            SoldierHead(0.62f, 0.695f, 0.078f);
            if (people.Head == Headgear.Felt) SoldierHat(0.745f, 0.215f, 0.215f, 0f, 0f, new Vector2(0.085f, 0.088f), new Vector2(0.08f, 0.082f), 0.06f, 0f, Swatch.FeltBlack, Swatch.Canvas, 0.022f);
            else RaceHat(0.745f, 0.88f, team);
            f.To(Limb.Upper);
        }

        static void AmmoMule(Swatch team, Swatch dark)
        {
            // Led, not ridden: a chest on each flank and a rack of great brass shells on the back.
            Mount(team, dark, false);
            if (people == human && !fine) // long ears make the horse a mule (see HorseHead for the smooth one)
            {
                f.To(Limb.Neck);
                for (int side = -1; side <= 1; side += 2) Rod(new Vector3(side * 0.03f, 0.88f, 0.41f), new Vector3(side * 0.08f, 1.1f, 0.38f), 0.056f, 0.014f, Swatch.Horse);
                f.To(Limb.Base);
            }
            Geared();
            for (int side = -1; side <= 1; side += 2)
            {
                f.Block(new Vector3(side * 0.235f, 0.38f, -0.03f), new Vector3(0.16f, 0.26f, 0.36f), Swatch.Plank);
                f.Block(new Vector3(side * 0.235f, 0.49f, -0.03f), new Vector3(0.18f, 0.04f, 0.38f), Swatch.TimberDark);
            }
            Plain();
            f.Block(new Vector3(0f, 0.66f, -0.03f), new Vector3(0.32f, 0.09f, 0.34f), team);
            for (int i = 0; i < 6; i++)
            {
                var at = new Vector3(-0.1f + i % 3 * 0.1f, 0.73f, i < 3 ? -0.12f : 0.06f);
                f.Cylinder(at, 0.04f, 0.04f, 0.13f, 6, Swatch.Brass, Swatch.Brass, false);
                f.Cylinder(at + Vector3.up * 0.13f, 0.04f, 0.004f, 0.09f, 6, Swatch.Copper, Swatch.Copper, false);
            }
        }

        // ---------------------------------------------------------------- the races' own fighters

        static void Brawler(Swatch team)
        {
            // Half as broad again as a deputy, bare to the waist but for a sash and a belt in the side's colour, both great
            // fists up, bound in iron.
            Legs(0.1f, 0.27f, 0.105f, trousersNow, bootsNow);
            Trunk(0.26f, new Vector2(0.17f, 0.125f), new Vector2(0.26f, 0.15f), 0.34f, skinNow, 7);
            Trunk(0.24f, new Vector2(0.195f, 0.15f), new Vector2(0.2f, 0.15f), 0.1f, team, 7, false);
            for (int way = -1; way <= 1; way += 2) f.Beam(new Vector3(-0.19f, 0.6f, 0.1f * way), new Vector3(0.15f, 0.31f, 0.145f * way), 0.075f, team);
            for (int side = -1; side <= 1; side += 2)
            {
                var fist = new Vector3(side * 0.2f, 0.55f, 0.27f);
                SoldierArm(side, new Vector3(side * 0.27f, 0.56f, 0f), new Vector3(side * 0.37f, 0.4f, 0.08f), fist, 0.12f, skinNow, skinNow);
                f.Blob(fist, new Vector3(0.095f, 0.09f, 0.1f), 7, 4, bootsNow);
                f.Block(fist + new Vector3(0f, -0.03f, 0.075f), new Vector3(0.15f, 0.07f, 0.05f), Swatch.Stone);
            }
            SoldierHead(0.63f, 0.7f, 0.088f);
            Headdress(0.755f, 1.05f, team);
            Mantle(0.58f, 0.24f);
        }

        static void LongRifle(Swatch team)
        {
            // Lean, in a coat of the side's colour, with a rifle longer than its owner is tall and a glass on it.
            Legs(0.05f, 0.33f, 0.064f, trousersNow, bootsNow);
            Trunk(0.31f, new Vector2(0.115f, 0.085f), new Vector2(0.135f, 0.085f), 0.28f, team, 7);
            Hang(new Cloth { At = new Vector3(0f, 0.18f, 0f), Hem = new Vector2(0.18f, 0.145f), Top = new Vector2(0.14f, 0.098f), Height = 0.4f, Sides = 8, From = 30f, To = 330f }, team);
            Belt(0.32f, 0.145f, 0.11f, 0.04f, bootsNow);
            Kerchief(0.62f, 0.074f, 0.11f, 0.115f, 0.14f, scarfNow);
            SoldierArm(-1, new Vector3(-0.15f, 0.55f, 0f), new Vector3(-0.2f, 0.43f, 0.08f), new Vector3(-0.05f, 0.46f, 0.3f), 0.064f, team, team);
            SoldierArm(1, new Vector3(0.15f, 0.55f, 0f), new Vector3(0.23f, 0.42f, 0f), new Vector3(0.13f, 0.42f, 0.09f), 0.064f, team, team);
            Geared();
            var butt = new Vector3(0.2f, 0.4f, -0.1f); var mouth = new Vector3(-0.13f, 0.52f, 0.85f);
            Rod(butt, Vector3.Lerp(butt, mouth, 0.24f), 0.085f, 0.05f, Swatch.Timber);
            Rod(Vector3.Lerp(butt, mouth, 0.22f), mouth, 0.046f, 0.036f, Swatch.Iron);
            Rod(Vector3.Lerp(butt, mouth, 0.3f) + Vector3.up * 0.05f, Vector3.Lerp(butt, mouth, 0.55f) + Vector3.up * 0.05f, 0.04f, 0.05f, Swatch.Brass);
            Plain();
            Tip(mouth + Vector3.down * 0.02f, mouth - butt, 0.2f);
            SoldierHead(0.635f, 0.71f, 0.077f);
            Headdress(0.76f, 0.9f, team);
            Mantle(0.58f, 0.145f);
        }

        // ---------------------------------------------------------------- the machines

        static void IronWagon(Swatch team)
        {
            // Sloped plate on four wheels, a turret in the side's colour with its captain looking out of it, a stack.
            Geared();
            FourWheels(0.36f, 0.34f, 0.21f);
            f.Taper(new Vector3(0f, 0.22f, 0f), new Vector2(0.62f, 1.08f), new Vector2(0.48f, 0.8f), 0.4f, Swatch.Iron, Swatch.Iron);
            f.Block(new Vector3(0f, 0.25f, 0f), new Vector3(0.65f, 0.05f, 1.1f), Swatch.Copper);
            for (int side = -1; side <= 1; side += 2) f.Block(new Vector3(side * 0.285f, 0.34f, 0f), new Vector3(0.06f, 0.2f, 0.5f), team);
            f.Cylinder(new Vector3(0f, 0.61f, 0.02f), 0.23f, 0.19f, 0.18f, 10, team, Swatch.TimberDark);
            Rod(new Vector3(0f, 0.7f, 0.14f), new Vector3(0f, 0.7f, 0.74f), 0.11f, 0.09f, Swatch.TimberDark);
            f.Cylinder(new Vector3(0.14f, 0.58f, -0.32f), 0.055f, 0.05f, 0.34f, 7, Swatch.TimberDark, Swatch.TimberDark);
            f.Cylinder(new Vector3(0.14f, 0.9f, -0.32f), 0.055f, 0.085f, 0.06f, 7, Swatch.Copper, Swatch.TimberDark);
            Horns(new Vector3(0f, -0.45f, 0.1f)); // over the prow
            Aboard(new Vector3(0f, 0.72f, 0f), team);
            Plain();
            for (int i = -1; i <= 1; i += 2) Tip(new Vector3(i * 0.16f, 0.34f, 0.46f), new Vector3(i * 0.3f, 0.1f, 1f), 0.34f);
        }

        static void GatlingWagon(Swatch team)
        {
            // An open bed, the gunner sitting behind six barrels, two shields in the side's colour before him.
            Geared();
            FourWheels(0.33f, 0.3f, 0.19f);
            f.Block(new Vector3(0f, 0.28f, -0.02f), new Vector3(0.54f, 0.08f, 0.96f), Swatch.Plank);
            for (int side = -1; side <= 1; side += 2)
            {
                f.Block(new Vector3(side * 0.26f, 0.36f, -0.12f), new Vector3(0.035f, 0.11f, 0.74f), team);
                Fin(new Vector3(side * 0.06f, 0.38f, 0.26f), new Vector3(side * 0.06f, 0.78f, 0.2f), new Vector3(side * 0.3f, 0.72f, 0.12f), new Vector3(side * 0.32f, 0.38f, 0.16f), 0.025f, team);
                f.Cylinder(new Vector3(side * 0.13f, 0.36f, -0.43f), 0.075f, 0.075f, 0.15f, 7, Swatch.Brass, Swatch.Copper);
            }
            Rod(new Vector3(0f, 0.35f, 0.2f), new Vector3(0f, 0.58f, 0.2f), 0.08f, 0.07f, Swatch.TimberDark);
            f.Block(new Vector3(0f, 0.51f, 0.02f), new Vector3(0.18f, 0.18f, 0.18f), Swatch.Brass);
            f.To(Limb.Neck, new Vector3(0f, 0.6f, 0.12f)); // the barrels and their plate turn together
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                var o = new Vector3(Mathf.Cos(a) * 0.055f, 0.6f + Mathf.Sin(a) * 0.055f, 0f);
                Rod(o + Vector3.forward * 0.12f, o + Vector3.forward * 0.74f, 0.034f, 0.034f, Swatch.Iron);
            }
            f.Block(new Vector3(0f, 0.52f, 0.62f), new Vector3(0.155f, 0.155f, 0.035f), Swatch.Brass);
            f.To(Limb.Base);
            Horns(new Vector3(0f, -0.58f, 0.08f));
            Aboard(new Vector3(0f, 0.38f, -0.24f), team);
            Plain();
            Tip(new Vector3(0f, 0.6f, 0.68f), Vector3.forward, 0.26f);
        }

        static void FieldCannon(Swatch team)
        {
            // Two tall wheels, a long barrel between them and a trail on the ground, a shield in the side's colour; the
            // gunner stands at the breech.
            Geared();
            for (int side = -1; side <= 1; side += 2)
            {
                FigWheel(side < 0 ? Limb.LegFL : Limb.LegFR, side * 0.3f, 0.1f, 0.29f);
                f.Beam(new Vector3(side * 0.05f, 0.3f, 0.1f), new Vector3(side * 0.09f, 0.05f, -0.6f), 0.08f, Swatch.Plank);
                Fin(new Vector3(side * 0.08f, 0.28f, 0.28f), new Vector3(side * 0.08f, 0.7f, 0.2f), new Vector3(side * 0.25f, 0.64f, 0.17f), new Vector3(side * 0.25f, 0.28f, 0.24f), 0.025f, team);
            }
            Rod(new Vector3(-0.3f, 0.29f, 0.1f), new Vector3(0.3f, 0.29f, 0.1f), 0.06f, 0.06f, Swatch.TimberDark);
            var breech = new Vector3(0f, 0.4f, -0.17f); var mouth = new Vector3(0f, 0.52f, 0.86f);
            Rod(breech, mouth, 0.18f, 0.12f, Swatch.Iron);
            Rod(Vector3.Lerp(breech, mouth, 0.3f), Vector3.Lerp(breech, mouth, 0.37f), 0.185f, 0.185f, Swatch.Brass);
            f.Push(Matrix4x4.TRS(Vector3.Lerp(breech, mouth, 0.92f), Quaternion.FromToRotation(Vector3.up, mouth - breech), Vector3.one));
            f.Cylinder(Vector3.zero, 0.07f, 0.088f, 0.1f, 10, Swatch.Brass, Swatch.FeltBlack); // its mouth, open
            f.Pop();
            var gunner = new Vector3(0f, 0.26f, -0.44f);
            f.To(Limb.Upper, gunner);
            f.Block(new Vector3(-0.02f, 0.03f, -0.44f), new Vector3(0.18f, 0.24f, 0.14f), trousersNow);
            Aboard(gunner, team);
            Plain();
            Tip(Vector3.Lerp(breech, mouth, 0.55f) + Vector3.up * 0.04f, Vector3.up, 0.24f);
        }

        static void Airship(Swatch team, Swatch dark)
        {
            // A netted balloon with a band and fins in the side's colour, a boat under it and its pilot at the bow.
            const float y = 2.65f;
            Geared();
            Bulk(new Vector3(0f, y, 0f), new Vector3(0.34f, 0.33f, 0.88f), Swatch.Canvas);
            Band(y, 0f, 0.325f, 0.06f, team);
            for (int i = -1; i <= 1; i += 2) Band(y, i * 0.42f, 0.29f, 0.02f, Swatch.TimberDark);
            Fin(new Vector3(0f, y, -0.6f), new Vector3(0f, y + 0.42f, -0.86f), new Vector3(0f, y + 0.36f, -1.08f), new Vector3(0f, y, -0.92f), 0.03f, dark);
            Fin(new Vector3(-0.42f, y, -1.02f), new Vector3(-0.1f, y, -0.6f), new Vector3(0.1f, y, -0.6f), new Vector3(0.42f, y, -1.02f), 0.03f, dark);
            f.Taper(new Vector3(0f, 2.0f, 0.06f), new Vector2(0.18f, 0.56f), new Vector2(0.28f, 0.76f), 0.18f, Swatch.Plank, Swatch.TimberDark);
            for (int i = 0; i < 4; i++)
                f.Beam(new Vector3(i % 2 == 0 ? 0.12f : -0.12f, 2.16f, i < 2 ? 0.36f : -0.24f), new Vector3(i % 2 == 0 ? 0.2f : -0.2f, y - 0.14f, i < 2 ? 0.38f : -0.28f), 0.018f, Swatch.TimberDark);
            Horns(new Vector3(0f, y - 0.88f, 0.42f)); // out of the balloon's nose
            Crew(new Vector3(0f, 2.1f, 0.3f), 0.62f, team);
            Plain();
            Tip(new Vector3(0f, y, 0.8f), Vector3.forward, 0.42f);
        }
    }
}
