using UnityEngine;

namespace AgeOfVillages.View
{
    public static partial class PlaceholderModels
    {
        // Figures are about a tile tall: exaggerated heads and hats so each type reads from the RTS camera.
        const float FigureScale = 1.25f;

        static Spec BuildUnit(string id, int owner)
        {
            body.Clear();
            glow.Clear();
            var s = new Spec();
            var team = Swatches.Team(owner);
            float ring = 0.27f;
            bool hero = IsHeroId(id);
            body.Push(Vector3.zero, 0f, hero ? FigureScale * HeroScale : FigureScale);
            switch (id)
            {
                case "deputy": Deputy(team); break;
                case "gunslinger": Gunslinger(team); break;
                case "rider": Rider(team); ring = 0.36f; break;
                case "sparker": Sparker(team); break;
                case MarshalId: Marshal(team); ring = 0.42f; break;
                case PreacherId: Preacher(team); ring = 0.42f; break;
                case TinkererId: Tinkerer(team); ring = 0.42f; break;
                case ProspectorId: Prospector(team); ring = 0.42f; break;
                case OutlawId: Outlaw(team); ring = 0.42f; break;
                case WranglerId: Wrangler(team); ring = 0.42f; break;
                case SapperId: Sapper(team); ring = 0.42f; break;
                case SawbonesId: Sawbones(team); ring = 0.42f; break;
                case BuilderId: Builder(team); break;
                case "coyote": Coyote(); ring = 0.3f; break;
                case "grizzly": Grizzly(); ring = 0.45f; break;
                case "thunderbird": Thunderbird(s); ring = 0.9f; break;
                default: Deputy(team); break;
            }
            // Neutral monsters wear an amber ring instead of a team colour.
            if (owner == Sim.Camps.Neutral) team = Swatch.Neutral;
            body.Pop();
            // A team ring at the feet: who is who reads at a glance even in a melee.
            body.Ring(new Vector3(0, 0.02f, 0), ring - 0.06f, ring, 14, team);
            float height = hero ? 0.95f * FigureScale * HeroScale : (id == "rider" ? 1.1f : 0.85f) * FigureScale;
            if (id == "coyote") height = 0.5f * FigureScale;
            else if (id == "grizzly") height = 0.75f * FigureScale;
            else if (id == "thunderbird") height = 1.9f * FigureScale;
            return Finish(s, id, Vector2.one, height, false);
        }

        // ---------------------------------------------------------------- figure pieces (facing +z)

        static void Legs(float spread, float length, float thick, Swatch trousers, Swatch boots)
        {
            for (int i = -1; i <= 1; i += 2)
            {
                float x = i * spread;
                body.Taper(new Vector3(x, 0, 0.01f), new Vector2(thick * 1.1f, thick * 1.5f), new Vector2(thick * 1.05f, thick * 1.2f), length * 0.3f, boots, boots, new Vector2(0, -0.005f));
                body.Taper(new Vector3(x, length * 0.3f, 0), new Vector2(thick, thick), new Vector2(thick * 1.15f, thick * 1.1f), length * 0.7f, trousers, trousers);
            }
        }

        static void Torso(float y, float height, Vector2 bottom, Vector2 top, Swatch s)
        {
            body.Taper(new Vector3(0, y, 0), bottom, top, height, s, s);
        }

        static void Arm(Vector3 shoulder, Vector3 hand, float thick, Swatch sleeve)
        {
            body.Beam(shoulder, hand, thick, sleeve);
            body.Blob(hand, Vector3.one * thick * 0.7f, 5, 3, Swatch.Skin);
        }

        static void Head(float y, float r)
        {
            body.Blob(new Vector3(0, y, 0), new Vector3(r, r * 1.08f, r), 7, 4, Swatch.Skin);
            body.Blob(new Vector3(0, y - r * 0.15f, r * 0.85f), new Vector3(r * 0.2f, r * 0.2f, r * 0.2f), 4, 2, Swatch.Skin);
        }

        static void Hat(float y, float brim, float crown, float crownR, Swatch s, bool dent = true)
        {
            body.Cylinder(new Vector3(0, y, 0), brim, brim * 0.96f, 0.022f, 10, s, s);
            body.Cylinder(new Vector3(0, y + 0.022f, 0), crownR, crownR * (dent ? 0.82f : 0.95f), crown, 8, s, s);
            body.Cylinder(new Vector3(0, y + 0.022f, 0), crownR * 1.03f, crownR * 1.02f, crown * 0.22f, 8, Swatch.Leather, Swatch.Leather, false);
        }

        static void Bandana(float y, float r, Swatch team)
        {
            body.Cylinder(new Vector3(0, y, 0), r, r * 0.95f, 0.045f, 8, team, team);
            body.Taper(new Vector3(0, y - 0.07f, r * 0.75f), new Vector2(0.01f, 0.02f), new Vector2(0.1f, 0.03f), 0.08f, team, team);
        }

        // ---------------------------------------------------------------- units

        static void Deputy(Swatch team)
        {
            // Stocky lawman: broad vest, wide brim, a brass star and a shotgun across the chest.
            Legs(0.07f, 0.28f, 0.085f, Swatch.Denim, Swatch.Leather);
            Torso(0.28f, 0.28f, new Vector2(0.3f, 0.2f), new Vector2(0.36f, 0.22f), Swatch.Shirt);
            body.Taper(new Vector3(0, 0.29f, -0.005f), new Vector2(0.32f, 0.21f), new Vector2(0.37f, 0.215f), 0.24f, Swatch.Leather, Swatch.Leather);
            body.Block(new Vector3(0, 0.29f, 0.0f), new Vector3(0.33f, 0.04f, 0.22f), Swatch.TimberDark);
            body.Push(Matrix4x4.TRS(new Vector3(0.08f, 0.47f, 0.112f), Quaternion.Euler(0, 180, 0), Vector3.one));
            Star(body, Vector3.zero, 0.05f, 0.012f, Swatch.Brass);
            body.Pop();
            Arm(new Vector3(-0.2f, 0.53f, 0), new Vector3(-0.1f, 0.38f, 0.16f), 0.075f, Swatch.Shirt);
            Arm(new Vector3(0.2f, 0.53f, 0), new Vector3(0.12f, 0.42f, 0.17f), 0.075f, Swatch.Shirt);
            body.Beam(new Vector3(-0.2f, 0.3f, 0.17f), new Vector3(0.24f, 0.56f, 0.19f), 0.035f, Swatch.Iron);
            body.Beam(new Vector3(-0.24f, 0.28f, 0.17f), new Vector3(-0.12f, 0.35f, 0.17f), 0.055f, Swatch.Timber);
            Bandana(0.56f, 0.085f, team);
            Head(0.66f, 0.085f);
            Hat(0.72f, 0.19f, 0.09f, 0.085f, Swatch.Felt);
        }

        static void Gunslinger(Swatch team)
        {
            // Slim and tall in a long duster and a flat black hat, pistol out.
            Legs(0.05f, 0.33f, 0.065f, Swatch.FeltBlack, Swatch.Leather);
            Torso(0.33f, 0.26f, new Vector2(0.2f, 0.14f), new Vector2(0.25f, 0.15f), Swatch.Shirt);
            body.Taper(new Vector3(0, 0.1f, -0.01f), new Vector2(0.32f, 0.22f), new Vector2(0.26f, 0.165f), 0.48f, Swatch.Duster, Swatch.Duster);
            body.Block(new Vector3(0, 0.585f, -0.01f), new Vector3(0.28f, 0.03f, 0.17f), Swatch.Duster);
            Arm(new Vector3(-0.15f, 0.56f, 0), new Vector3(-0.17f, 0.36f, 0.02f), 0.06f, Swatch.Duster);
            Arm(new Vector3(0.15f, 0.56f, 0), new Vector3(0.17f, 0.5f, 0.28f), 0.06f, Swatch.Duster);
            body.Block(new Vector3(0.17f, 0.5f, 0.33f), new Vector3(0.03f, 0.05f, 0.11f), Swatch.Iron);
            body.Block(new Vector3(0.13f, 0.3f, 0.06f), new Vector3(0.05f, 0.1f, 0.05f), Swatch.Leather);
            Bandana(0.6f, 0.07f, team);
            Head(0.69f, 0.075f);
            Hat(0.745f, 0.16f, 0.07f, 0.075f, Swatch.FeltBlack, false);
        }

        static void Rider(Swatch team)
        {
            HorseShape(body, team, true);
            // The rider: legs astride, a short jacket, the team bandana over the horse's shoulders.
            const float seat = 0.6f;
            body.Beam(new Vector3(-0.15f, seat, 0.02f), new Vector3(-0.17f, seat - 0.25f, 0.08f), 0.07f, Swatch.Denim);
            body.Beam(new Vector3(0.15f, seat, 0.02f), new Vector3(0.17f, seat - 0.25f, 0.08f), 0.07f, Swatch.Denim);
            Torso(seat, 0.24f, new Vector2(0.24f, 0.16f), new Vector2(0.28f, 0.17f), Swatch.Leather);
            Arm(new Vector3(-0.16f, seat + 0.21f, 0), new Vector3(-0.08f, seat + 0.08f, 0.2f), 0.06f, Swatch.Leather);
            Arm(new Vector3(0.16f, seat + 0.21f, 0), new Vector3(0.24f, seat + 0.35f, 0.12f), 0.06f, Swatch.Leather);
            body.Beam(new Vector3(0.24f, seat + 0.35f, 0.12f), new Vector3(0.26f, seat + 0.3f, 0.36f), 0.03f, Swatch.Iron);
            Bandana(seat + 0.255f, 0.07f, team);
            Head(seat + 0.34f, 0.075f);
            Hat(seat + 0.395f, 0.17f, 0.08f, 0.078f, Swatch.Felt);
        }

        /// <summary>A horse facing +z with its back at about 0.55: legs, barrel body, neck, head, mane and tail.</summary>
        static void HorseShape(MeshKit k, Swatch blanket, bool saddled)
        {
            const float back = 0.55f;
            float[] lx = { -0.08f, 0.08f };
            float[] lz = { -0.24f, 0.22f };
            foreach (var z in lz)
                foreach (var x in lx)
                {
                    k.Beam(new Vector3(x, 0.05f, z), new Vector3(x * 1.1f, back - 0.12f, z * 0.92f), 0.06f, Swatch.Horse);
                    k.Block(new Vector3(x, 0, z), new Vector3(0.07f, 0.06f, 0.08f), Swatch.HorseDark);
                }
            k.Taper(new Vector3(0, back - 0.22f, 0), new Vector2(0.22f, 0.66f), new Vector2(0.2f, 0.6f), 0.22f, Swatch.Horse, Swatch.Horse);
            k.Beam(new Vector3(0, back - 0.05f, 0.25f), new Vector3(0, back + 0.22f, 0.42f), 0.13f, Swatch.Horse);
            k.Beam(new Vector3(0, back + 0.14f, 0.33f), new Vector3(0, back + 0.27f, 0.45f), 0.03f, Swatch.HorseDark);
            k.Push(Matrix4x4.TRS(new Vector3(0, back + 0.22f, 0.44f), Quaternion.Euler(55, 0, 0), Vector3.one));
            k.Taper(Vector3.zero, new Vector2(0.11f, 0.12f), new Vector2(0.08f, 0.08f), 0.24f, Swatch.Horse, Swatch.HorseDark);
            k.Pop();
            k.Block(new Vector3(-0.04f, back + 0.25f, 0.42f), new Vector3(0.025f, 0.07f, 0.03f), Swatch.HorseDark);
            k.Block(new Vector3(0.04f, back + 0.25f, 0.42f), new Vector3(0.025f, 0.07f, 0.03f), Swatch.HorseDark);
            k.Beam(new Vector3(0, back - 0.05f, -0.31f), new Vector3(0, back - 0.33f, -0.4f), 0.06f, Swatch.HorseDark);
            // Team blanket over the back, with a saddle when ridden.
            k.Block(new Vector3(0, back - 0.06f, -0.02f), new Vector3(0.25f, 0.075f, 0.3f), blanket);
            if (saddled) k.Block(new Vector3(0, back, 0.0f), new Vector3(0.16f, 0.05f, 0.2f), Swatch.Leather);
        }

        static void Sparker(Swatch team)
        {
            // A tinkerer in a leather coat and goggles, a brass coil backpack humming electric blue, a spark rod out.
            Legs(0.06f, 0.29f, 0.07f, Swatch.Denim, Swatch.Leather);
            Torso(0.29f, 0.27f, new Vector2(0.24f, 0.16f), new Vector2(0.28f, 0.17f), Swatch.Leather);
            body.Taper(new Vector3(0, 0.17f, 0), new Vector2(0.28f, 0.2f), new Vector2(0.25f, 0.17f), 0.17f, Swatch.Leather, Swatch.Leather);
            body.Block(new Vector3(0, 0.3f, -0.17f), new Vector3(0.24f, 0.3f, 0.14f), Swatch.Brass, Swatch.Iron);
            body.Cylinder(new Vector3(0, 0.6f, -0.17f), 0.05f, 0.04f, 0.2f, 7, Swatch.Copper, Swatch.Brass);
            for (float y = 0.64f; y < 0.78f; y += 0.05f)
                body.Cylinder(new Vector3(0, y, -0.17f), 0.065f, 0.065f, 0.015f, 7, Swatch.Brass, Swatch.Brass);
            glow.Blob(new Vector3(0, 0.84f, -0.17f), Vector3.one * 0.06f, 7, 4, Swatch.Electric);
            glow.Block(new Vector3(-0.07f, 0.4f, -0.245f), new Vector3(0.04f, 0.1f, 0.01f), Swatch.Electric);
            glow.Block(new Vector3(0.07f, 0.4f, -0.245f), new Vector3(0.04f, 0.1f, 0.01f), Swatch.Electric);
            Arm(new Vector3(-0.17f, 0.53f, 0), new Vector3(-0.15f, 0.36f, 0.06f), 0.065f, Swatch.Leather);
            Arm(new Vector3(0.17f, 0.53f, 0), new Vector3(0.18f, 0.48f, 0.25f), 0.065f, Swatch.Leather);
            body.Beam(new Vector3(0.18f, 0.44f, 0.22f), new Vector3(0.2f, 0.62f, 0.42f), 0.03f, Swatch.Copper);
            glow.Blob(new Vector3(0.2f, 0.63f, 0.43f), Vector3.one * 0.035f, 5, 3, Swatch.Electric);
            Bandana(0.57f, 0.075f, team);
            Head(0.66f, 0.08f);
            body.Block(new Vector3(0, 0.67f, 0.06f), new Vector3(0.15f, 0.04f, 0.05f), Swatch.Brass);
            Hat(0.72f, 0.15f, 0.07f, 0.08f, Swatch.Leather, false);
        }

        // ---------------------------------------------------------------- neutral monsters

        static void Coyote()
        {
            // A lean dog of the badlands: four thin legs, a long body, a pointed snout and ears, a bushy tail.
            foreach (var z in new[] { -0.14f, 0.14f })
                foreach (var x in new[] { -0.05f, 0.05f })
                    body.Beam(new Vector3(x, 0f, z), new Vector3(x, 0.2f, z), 0.035f, Swatch.RockDark);
            body.Blob(new Vector3(0, 0.25f, 0), new Vector3(0.08f, 0.08f, 0.2f), 7, 4, Swatch.Mesa);
            body.Blob(new Vector3(0, 0.33f, 0.21f), new Vector3(0.06f, 0.06f, 0.07f), 6, 3, Swatch.MesaLight);
            body.Taper(new Vector3(0, 0.3f, 0.26f), new Vector2(0.05f, 0.05f), new Vector2(0.02f, 0.02f), 0.06f, Swatch.MesaLight, Swatch.RockDark);
            body.Block(new Vector3(-0.03f, 0.37f, 0.2f), new Vector3(0.02f, 0.05f, 0.02f), Swatch.RockDark);
            body.Block(new Vector3(0.03f, 0.37f, 0.2f), new Vector3(0.02f, 0.05f, 0.02f), Swatch.RockDark);
            body.Beam(new Vector3(0, 0.26f, -0.18f), new Vector3(0, 0.16f, -0.34f), 0.045f, Swatch.Mesa);
        }

        static void Grizzly()
        {
            // A heavy bear on all fours: a humped back, a broad head, thick legs.
            foreach (var z in new[] { -0.17f, 0.17f })
                foreach (var x in new[] { -0.1f, 0.1f })
                    body.Beam(new Vector3(x, 0f, z), new Vector3(x, 0.22f, z), 0.09f, Swatch.HorseDark);
            body.Blob(new Vector3(0, 0.33f, 0), new Vector3(0.18f, 0.17f, 0.3f), 8, 4, Swatch.Bark);
            body.Blob(new Vector3(0, 0.45f, 0.06f), new Vector3(0.14f, 0.09f, 0.14f), 7, 3, Swatch.Bark);
            body.Blob(new Vector3(0, 0.4f, 0.3f), new Vector3(0.1f, 0.09f, 0.1f), 7, 3, Swatch.Bark);
            body.Block(new Vector3(0, 0.36f, 0.38f), new Vector3(0.07f, 0.05f, 0.06f), Swatch.HorseDark);
            body.Blob(new Vector3(-0.06f, 0.49f, 0.28f), Vector3.one * 0.03f, 4, 2, Swatch.HorseDark);
            body.Blob(new Vector3(0.06f, 0.49f, 0.28f), Vector3.one * 0.03f, 4, 2, Swatch.HorseDark);
        }

        static void Thunderbird(Spec s)
        {
            // The boss: a great dark bird standing tall, crested and hook-beaked, wings spread wide with lightning
            // along their edges. The wings are their own parts, so they can beat.
            const float k = 1.8f;
            body.Push(Vector3.zero, 0f, k);
            body.Beam(new Vector3(-0.07f, 0f, 0f), new Vector3(-0.06f, 0.3f, 0f), 0.04f, Swatch.Brass);
            body.Beam(new Vector3(0.07f, 0f, 0f), new Vector3(0.06f, 0.3f, 0f), 0.04f, Swatch.Brass);
            body.Blob(new Vector3(0, 0.5f, 0), new Vector3(0.18f, 0.24f, 0.16f), 8, 4, Swatch.FeltBlack);
            body.Blob(new Vector3(0, 0.56f, 0.08f), new Vector3(0.12f, 0.14f, 0.1f), 7, 3, Swatch.Canvas);
            body.Blob(new Vector3(0, 0.82f, 0.04f), new Vector3(0.1f, 0.1f, 0.1f), 7, 3, Swatch.FeltBlack);
            body.Taper(new Vector3(0, 0.8f, 0.12f), new Vector2(0.05f, 0.05f), new Vector2(0.01f, 0.01f), 0.1f, Swatch.Brass, Swatch.Brass);
            // A crest of three swept-back plumes and a fanned tail.
            for (int i = -1; i <= 1; i++)
                body.Beam(new Vector3(i * 0.03f, 0.88f, 0.02f), new Vector3(i * 0.08f, 1.02f, -0.14f), 0.025f, Swatch.Brass);
            for (int i = -2; i <= 2; i++)
                body.Tri(new Vector3(0, 0.32f, -0.12f), new Vector3(i * 0.09f - 0.04f, 0.18f, -0.42f), new Vector3(i * 0.09f + 0.04f, 0.18f, -0.42f), Swatch.Felt);
            body.Block(new Vector3(0, 0.3f, -0.12f), new Vector3(0.16f, 0.06f, 0.18f), Swatch.FeltBlack);
            glow.Blob(new Vector3(-0.04f, 0.85f, 0.1f), Vector3.one * 0.02f, 4, 2, Swatch.Electric);
            glow.Blob(new Vector3(0.04f, 0.85f, 0.1f), Vector3.one * 0.02f, 4, 2, Swatch.Electric);
            body.Pop();
            float scale = FigureScale * k;
            for (int side = -1; side <= 1; side += 2)
            {
                // Each wing is built about its shoulder, so the flap turns it from there.
                part.Clear();
                var wingGlow = new MeshKit();
                part.Push(Vector3.zero, 0f, scale);
                wingGlow.Push(Vector3.zero, 0f, scale);
                var tip = new Vector3(side * 0.75f, 0.3f, -0.05f);
                var low = new Vector3(side * 0.5f, -0.28f, -0.05f);
                var mid = new Vector3(side * 0.95f, -0.02f, -0.1f);
                part.Tri(Vector3.zero, tip, low, Swatch.Felt);
                part.Tri(Vector3.zero, low, tip, Swatch.Felt);
                part.Tri(tip, mid, low, Swatch.FeltBlack);
                part.Tri(tip, low, mid, Swatch.FeltBlack);
                wingGlow.Beam(tip, mid, 0.025f, Swatch.Electric);
                wingGlow.Beam(mid, low, 0.025f, Swatch.Electric);
                part.Pop();
                wingGlow.Pop();
                s.Flaps.Add(new FlapPart
                {
                    Mesh = part.ToMesh("Thunderbird wing"), Glow = wingGlow.ToMesh("Thunderbird wing glow"),
                    Pivot = new Vector3(side * 0.12f, 0.66f, 0f) * scale, Side = side,
                });
            }
        }

        static void Builder(Swatch team)
        {
            // The master builder: hard hat, denim overalls, tool belt and a hammer.
            Legs(0.065f, 0.28f, 0.08f, Swatch.Denim, Swatch.Leather);
            Torso(0.28f, 0.27f, new Vector2(0.27f, 0.18f), new Vector2(0.31f, 0.19f), Swatch.Shirt);
            body.Taper(new Vector3(0, 0.27f, 0.005f), new Vector2(0.28f, 0.19f), new Vector2(0.24f, 0.19f), 0.2f, Swatch.Denim, Swatch.Denim);
            body.Beam(new Vector3(-0.08f, 0.45f, 0.09f), new Vector3(-0.1f, 0.55f, 0.06f), 0.03f, Swatch.Denim);
            body.Beam(new Vector3(0.08f, 0.45f, 0.09f), new Vector3(0.1f, 0.55f, 0.06f), 0.03f, Swatch.Denim);
            body.Block(new Vector3(0, 0.29f, 0), new Vector3(0.3f, 0.05f, 0.21f), Swatch.Leather);
            body.Block(new Vector3(-0.14f, 0.22f, 0.06f), new Vector3(0.06f, 0.08f, 0.07f), Swatch.Leather);
            Arm(new Vector3(-0.18f, 0.52f, 0), new Vector3(-0.17f, 0.35f, 0.08f), 0.07f, Swatch.Shirt);
            Arm(new Vector3(0.18f, 0.52f, 0), new Vector3(0.22f, 0.55f, 0.18f), 0.07f, Swatch.Shirt);
            body.Beam(new Vector3(0.22f, 0.5f, 0.18f), new Vector3(0.22f, 0.76f, 0.2f), 0.03f, Swatch.Timber);
            body.Block(new Vector3(0.22f, 0.74f, 0.2f), new Vector3(0.05f, 0.06f, 0.14f), Swatch.Iron);
            // A plank over the shoulder.
            body.Beam(new Vector3(-0.12f, 0.5f, -0.25f), new Vector3(-0.12f, 0.62f, 0.22f), 0.045f, Swatch.Plank);
            Bandana(0.56f, 0.08f, team);
            Head(0.65f, 0.082f);
            body.Blob(new Vector3(0, 0.71f, 0), new Vector3(0.1f, 0.08f, 0.11f), 8, 2, Swatch.HardHat);
            body.Cylinder(new Vector3(0, 0.7f, 0.01f), 0.13f, 0.125f, 0.02f, 10, Swatch.HardHat, Swatch.HardHat);
        }
    }
}
