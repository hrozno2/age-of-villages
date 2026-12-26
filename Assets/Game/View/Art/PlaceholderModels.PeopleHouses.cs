using UnityEngine;

namespace AgeOfVillages.View
{
    // The special buildings the factions open, as each people builds them (owner, 26 Dec: a hag coven with a church makes no
    // sense). A human town has its own eight models (BuildHouses.cs). Every other people has one house of its own shape:
    //   orc a hide lodge between tusks, elf a hollow tree, glacian an ice dome, ancient elf a round marble hall, hag a crooked
    //   hut on stilts under a witch's hat
    // and before or on it stands, big, what the building is for: a bottle, a bird, a wheel, a gun, rounds, a flame, an airship.
    public static partial class PlaceholderModels
    {
        static bool domed; // the ice dome is its own roof: the glacian crown of bars would stand across it (RaceLook)

        static bool PeopleHouse(Spec s, string id, string race, Swatch team, ref float h)
        {
            if (race.Length == 0 || id == "brawlpit" || id == "riflelodge" || id == "railstation" || !buildHouses.ContainsKey(id)) return false;
            Vector3 top; // where a piece can stand on the house
            switch (race)
            {
                case "orc": top = HideLodge(team); break;
                case "elf": top = HollowTree(team); break;
                case "glacian": top = IceDome(team); break;
                case "hag": top = StiltHut(s, team); break;
                default: top = MarbleRound(team); break;
            }
            var front = new Vector3(0.56f, 0f, -0.6f); // the free front corner; the door is left of it
            h = Mathf.Max(top.y + 0.3f, PeoplePiece(id, race, front, top));
            doorX = -0.3f;
            domed = race == "glacian";
            return true;
        }

        // ---------------------------------------------------------------- the five houses

        static Vector3 HideLodge(Swatch team)
        {
            Foundation(1.8f, 1.7f, 0.08f);
            const float x = -0.12f, z = 0.24f;
            body.Cylinder(new Vector3(x, 0.06f, z), 0.72f, 0.62f, 0.62f, 9, Swatch.TimberDark, Swatch.TimberDark);
            for (int i = 0; i < 9; i++) // the poles that hold the hides, crossed over the top
            {
                float a = i * Mathf.PI * 2f / 9f;
                var foot = new Vector3(x + Mathf.Cos(a) * 0.84f, 0.5f, z + Mathf.Sin(a) * 0.76f);
                body.Beam(foot, new Vector3(x - Mathf.Cos(a) * 0.1f, 1.72f, z - Mathf.Sin(a) * 0.1f), 0.045f, Swatch.Timber);
            }
            body.Cylinder(new Vector3(x, 0.6f, z), 0.86f, 0.3f, 0.62f, 9, Swatch.Leather, Swatch.Leather, false);
            body.Cylinder(new Vector3(x, 1.2f, z), 0.32f, 0.08f, 0.32f, 9, Swatch.HorseDark, Swatch.HorseDark);
            Opening(-0.3f, 0.08f, -0.44f, 0.36f, 0.56f, team, Swatch.TimberDark);
            for (int e = -1; e <= 1; e += 2) Tusk(new Vector3(-0.3f + e * 0.42f, 0f, -0.62f), -e, 1.0f);
            body.Block(new Vector3(-0.3f, 0.72f, -0.6f), new Vector3(0.62f, 0.16f, 0.05f), team);
            return new Vector3(x, 1.5f, z);
        }

        static Vector3 HollowTree(Swatch team)
        {
            const float x = -0.14f, z = 0.2f;
            body.Cylinder(new Vector3(x, 0f, z), 0.7f, 0.44f, 0.5f, 10, Swatch.Bark, Swatch.Bark);
            body.Cylinder(new Vector3(x, 0.48f, z), 0.45f, 0.36f, 1.0f, 10, Swatch.Bark, Swatch.Bark);
            for (int i = 0; i < 5; i++) // roots
            {
                float a = i * Mathf.PI * 2f / 5f + 0.4f;
                body.Beam(new Vector3(x + Mathf.Cos(a) * 0.5f, 0.24f, z + Mathf.Sin(a) * 0.5f), new Vector3(x + Mathf.Cos(a) * 0.92f, 0.02f, z + Mathf.Sin(a) * 0.86f), 0.16f, Swatch.Bark);
            }
            Opening(x, 0.04f, -0.46f, 0.36f, 0.6f, team, Swatch.Leaf);
            Opening(x + 0.12f, 0.92f, -0.22f, 0.2f, 0.24f, Swatch.Window, Swatch.Leaf);
            // A round landing half way up, and the crown in three heaps of leaves.
            body.Cylinder(new Vector3(x, 0.78f, z), 0.66f, 0.66f, 0.05f, 12, Swatch.Birch, Swatch.Birch);
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                body.Blob(new Vector3(x + Mathf.Cos(a) * 0.48f, 1.62f + 0.08f * (i % 2), z + Mathf.Sin(a) * 0.44f), new Vector3(0.42f, 0.3f, 0.4f), 8, 5, i % 2 == 0 ? Swatch.Leaf : Swatch.PineLight, 0.05f, i);
            }
            body.Blob(new Vector3(x, 1.86f, z), new Vector3(0.5f, 0.34f, 0.48f), 9, 5, Swatch.Leaf, 0.05f, 9);
            Banner(new Vector3(x + 0.42f, 1.3f, -0.2f), 0.2f, 0.4f, team);
            return new Vector3(x, 2.12f, z);
        }

        static Vector3 IceDome(Swatch team)
        {
            Foundation(1.8f, 1.7f, 0.08f);
            const float x = -0.12f, z = 0.26f;
            // Courses of ice blocks closing to a dome.
            float r0 = 0.8f, y = 0.06f;
            for (int i = 0; i < 6; i++)
            {
                float r1 = 0.8f * Mathf.Cos((i + 1) / 6.6f * Mathf.PI * 0.5f);
                body.Cylinder(new Vector3(x, y, z), r0, Mathf.Lerp(r0, r1, 0.8f), 0.2f, 12, i % 2 == 0 ? Swatch.IceStone : Swatch.SkinGlacian, Swatch.Snow);
                r0 = r1; y += 0.2f;
            }
            // The porch: a low tunnel.
            body.Cylinder(new Vector3(-0.3f, 0.06f, -0.44f), 0.34f, 0.3f, 0.66f, 10, Swatch.IceStone, Swatch.Snow);
            Opening(-0.3f, 0.08f, -0.78f, 0.32f, 0.5f, team, Swatch.IceDark);
            Shards(new Vector3(-0.8f, 0f, 0.2f), 0.9f, Vector3.right, Vector3.forward);
            Shards(new Vector3(0.68f, 0f, 0.66f), 1.1f, Vector3.right, Vector3.forward);
            Banner(new Vector3(-0.3f, 1.08f, -0.5f), 0.24f, 0.32f, team);
            return new Vector3(x, y, z);
        }

        static Vector3 MarbleRound(Swatch team)
        {
            const float x = -0.06f, z = 0.22f;
            for (int i = 0; i < 3; i++) body.Cylinder(new Vector3(x, i * 0.07f, z), 0.92f - i * 0.08f, 0.92f - i * 0.08f, 0.07f, 16, Swatch.IceStone, Swatch.Snow);
            body.Cylinder(new Vector3(x, 0.2f, z), 0.46f, 0.46f, 0.86f, 14, Swatch.Snow, Swatch.Snow);
            for (int i = 0; i < 8; i++)
            {
                float a = (i + 0.5f) * Mathf.PI / 4f;
                var foot = new Vector3(x + Mathf.Cos(a) * 0.66f, 0.2f, z + Mathf.Sin(a) * 0.66f);
                body.Cylinder(foot, 0.065f, 0.052f, 0.86f, 8, Swatch.Snow, Swatch.Snow);
                body.Block(foot + Vector3.up * 0.84f, new Vector3(0.15f, 0.05f, 0.15f), Swatch.GoldFleck);
            }
            body.Cylinder(new Vector3(x, 1.08f, z), 0.78f, 0.78f, 0.12f, 16, Swatch.IceStone, Swatch.IceStone);
            body.Cylinder(new Vector3(x, 1.12f, z), 0.785f, 0.785f, 0.04f, 16, Swatch.GoldFleck, Swatch.GoldFleck);
            body.Blob(new Vector3(x, 1.18f, z), new Vector3(0.6f, 0.42f, 0.6f), 14, 7, Swatch.Lapis);
            Opening(x, 0.2f, -0.25f, 0.34f, 0.62f, team, Swatch.GoldFleck);
            for (int e = -1; e <= 1; e += 2) Banner(new Vector3(x + e * 0.3f, 1.04f, -0.52f), 0.16f, 0.4f, team);
            return new Vector3(x, 1.58f, z);
        }

        static Vector3 StiltHut(Spec s, Swatch team)
        {
            const float x = -0.14f, z = 0.24f, floor = 0.42f;
            for (int i = 0; i < 4; i++) // bent stilts
            {
                float sx = i % 2 == 0 ? -1f : 1f, sz = i < 2 ? -1f : 1f;
                var knee = new Vector3(x + sx * 0.72f, 0.22f, z + sz * 0.54f);
                body.Beam(new Vector3(x + sx * 0.6f, 0f, z + sz * 0.62f), knee, 0.09f, Swatch.Bark);
                body.Beam(knee, new Vector3(x + sx * 0.46f, floor + 0.04f, z + sz * 0.42f), 0.1f, Swatch.Bark);
            }
            body.Push(Matrix4x4.TRS(new Vector3(x, floor, z), Quaternion.Euler(0f, 0f, 4f), Vector3.one));
            body.Taper(Vector3.zero, new Vector2(1.02f, 0.96f), new Vector2(1.24f, 1.16f), 0.74f, Swatch.TimberDark, Swatch.TimberDark);
            Opening(-0.16f, 0.04f, -0.55f, 0.34f, 0.56f, team, Swatch.Bark);
            Opening(0.32f, 0.26f, -0.56f, 0.22f, 0.24f, Swatch.HagGlow, Swatch.Bark);
            body.Pop();
            // The hat: a wide brim, a cone that leans, its tip bent over.
            var brim = new Vector3(x - 0.05f, floor + 0.72f, z);
            body.Cylinder(brim, 0.98f, 0.8f, 0.1f, 11, Swatch.FeltBlack, Swatch.FeltBlack);
            Tube(t => brim + new Vector3(0.34f * t * t, 0.04f + 1.2f * t - 0.18f * t * t * t, 0f), 0.68f, 0.05f, Swatch.HagShawl);
            body.Cylinder(brim + Vector3.up * 0.08f, 0.69f, 0.62f, 0.12f, 11, team, team, false);
            for (int i = 0; i < 3; i++) body.Block(new Vector3(-0.3f, 0.02f + i * 0.13f, -0.86f + i * 0.14f), new Vector3(0.42f, 0.06f, 0.16f), Swatch.Bark); // the steps
            HagLantern(new Vector3(0.44f, floor + 0.76f, -0.5f), new Vector3(0.24f, 0.02f, 0f), 0.9f);
            return brim + new Vector3(0.3f, 1.1f, 0f);
        }

        // ---------------------------------------------------------------- what it is for

        // Returns how high the piece reaches.
        static float PeoplePiece(string id, string race, Vector3 at, Vector3 top)
        {
            switch (id)
            {
                case "church": // healing: the coven's cauldron, else a flame in a bowl on a pillar
                    if (race == "hag") { Cauldron(at, 0.32f); return 0.8f; }
                    body.Cylinder(at, 0.2f, 0.13f, 0.62f, 8, Swatch.IceStone, Swatch.IceStone);
                    body.Cylinder(at + Vector3.up * 0.6f, 0.14f, 0.3f, 0.16f, 10, Swatch.GoldFleck, Swatch.GoldFleck);
                    for (int i = 0; i < 3; i++) body.Cylinder(at + new Vector3((i - 1) * 0.09f, 0.74f, 0f), 0.11f, 0f, 0.34f + 0.16f * (i % 2), 7, i == 1 ? Swatch.Electric : Swatch.Hay, Swatch.Hay, false);
                    return 1.25f;
                case "tonicshop": // a bottle as tall as a man, small ones beside it
                    BigBottle(at, race == "orc" ? Swatch.Copper : race == "elf" ? Swatch.GoldFleck : race == "hag" ? Swatch.HagGlow : Swatch.Electric);
                    for (int i = 0; i < 3; i++) SmallBottle(at + new Vector3(-0.12f + i * 0.13f, 0f, -0.3f), i);
                    return 1.1f;
                case "hawkhouse": // birds: one on the roof, two on posts
                    Perch(top + Vector3.down * 0.16f, top + Vector3.up * 0.3f, 1f);
                    Perch(at, at + Vector3.up * 0.95f, -1f);
                    Perch(at + new Vector3(0.24f, 0f, 0.5f), at + new Vector3(0.24f, 0.7f, 0.5f), 1f);
                    return top.y + 0.65f;
                case "wagonworks": // a wagon on its wheels and one great wheel leaning on the house
                    body.Block(at + new Vector3(0f, 0.26f, 0f), new Vector3(0.44f, 0.26f, 0.62f), Swatch.Iron, Swatch.TimberDark);
                    for (int i = 0; i < 4; i++) CartWheel(at + new Vector3(i % 2 == 0 ? -0.26f : 0.26f, 0.18f, i < 2 ? -0.2f : 0.2f), 0.18f, Quaternion.Euler(0f, 90f, 0f));
                    CartWheel(new Vector3(0.62f, 0.5f, 0.3f), 0.5f, Quaternion.Euler(-14f, 40f, 0f));
                    return 1.05f;
                case "gunworks": // six barrels on a carriage
                    body.Push(Matrix4x4.TRS(at + new Vector3(0f, 0.42f, 0.3f), Quaternion.Euler(-82f, 0f, 0f), Vector3.one));
                    for (int i = 0; i < 6; i++) { float a = i * Mathf.PI / 3f; body.Cylinder(new Vector3(Mathf.Cos(a) * 0.09f, 0f, Mathf.Sin(a) * 0.09f), 0.042f, 0.042f, 0.8f, 6, Swatch.Iron, Swatch.FeltBlack); }
                    body.Cylinder(new Vector3(0f, 0.04f, 0f), 0.17f, 0.17f, 0.12f, 10, Swatch.Brass, Swatch.Brass);
                    body.Cylinder(new Vector3(0f, 0.6f, 0f), 0.15f, 0.15f, 0.05f, 10, Swatch.Brass, Swatch.Brass);
                    body.Pop();
                    for (int e = -1; e <= 1; e += 2) CartWheel(at + new Vector3(e * 0.24f, 0.28f, 0f), 0.28f, Quaternion.Euler(0f, 90f, 0f));
                    return 0.9f;
                case "foundry": // a cannon with its balls
                    body.Push(Matrix4x4.TRS(at + new Vector3(0f, 0.4f, 0.4f), Quaternion.Euler(-70f, 0f, 0f), Vector3.one));
                    body.Cylinder(Vector3.zero, 0.2f, 0.14f, 0.95f, 12, Swatch.BlackIron, Swatch.FeltBlack);
                    body.Cylinder(new Vector3(0f, 0.88f, 0f), 0.17f, 0.17f, 0.07f, 12, Swatch.Iron, Swatch.FeltBlack);
                    body.Pop();
                    for (int e = -1; e <= 1; e += 2) CartWheel(at + new Vector3(e * 0.25f, 0.3f, 0.12f), 0.3f, Quaternion.Euler(0f, 90f, 0f));
                    for (int i = 0; i < 4; i++) body.Blob(new Vector3(0.1f + 0.13f * (i % 3) + (i == 3 ? 0.13f : 0f), i == 3 ? 0.18f : 0.07f, -0.84f), Vector3.one * 0.07f, 8, 5, Swatch.BlackIron);
                    return 1.0f;
                case "cartridgeworks": // three great rounds
                    for (int i = 0; i < 3; i++)
                    {
                        var c = at + new Vector3((i - 1) * 0.27f, 0f, i == 1 ? 0.12f : 0f);
                        float tall = i == 1 ? 0.62f : 0.46f;
                        var tip = race == "elf" ? Swatch.Leaf : race == "hag" ? Swatch.HagGlow : Swatch.Electric;
                        body.Cylinder(c, 0.13f, 0.13f, 0.05f, 10, Swatch.Brass, Swatch.Brass);
                        body.Cylinder(c + Vector3.up * 0.05f, 0.11f, 0.11f, tall, 10, Swatch.Brass, Swatch.Brass);
                        body.Cylinder(c + Vector3.up * (0.05f + tall), 0.1f, 0.03f, 0.24f, 10, tip, tip);
                    }
                    return 1.0f;
                default: // the airship at its mast
                    body.Beam(top + Vector3.down * 0.2f, top + Vector3.up * 0.34f, 0.06f, Swatch.Timber);
                    var bag = top + new Vector3(0.12f, 0.72f, 0f);
                    var cloth = race == "elf" ? Swatch.Leaf : Swatch.Lapis;
                    body.Drape((u, v) =>
                    {
                        float a = u * Mathf.PI * 2f, r = 0.36f * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Lerp(0.02f, 0.98f, v)), 0.62f);
                        return bag + new Vector3(Mathf.Lerp(-0.76f, 0.76f, v), Mathf.Sin(a) * r, Mathf.Cos(a) * r);
                    }, 14, 9, g => g % 2 == 0 ? Swatch.Snow : cloth, Vector3.back);
                    body.Block(bag + new Vector3(0f, -0.6f, 0f), new Vector3(0.46f, 0.15f, 0.22f), Swatch.Birch, Swatch.TimberDark);
                    for (int i = 0; i < 4; i++) body.Beam(bag + new Vector3(i % 2 == 0 ? -0.2f : 0.2f, -0.46f, i < 2 ? -0.09f : 0.09f), bag + new Vector3(i % 2 == 0 ? -0.32f : 0.32f, -0.26f, i < 2 ? -0.14f : 0.14f), 0.016f, Swatch.Iron);
                    return bag.y + 0.4f;
            }
        }

        static void BigBottle(Vector3 at, Swatch glass)
        {
            body.Cylinder(at, 0.23f, 0.23f, 0.52f, 12, glass, glass);
            body.Cylinder(at + Vector3.up * 0.14f, 0.236f, 0.236f, 0.24f, 12, Swatch.Canvas, Swatch.Canvas, false);
            body.Cylinder(at + Vector3.up * 0.52f, 0.23f, 0.09f, 0.18f, 12, glass, glass);
            body.Cylinder(at + Vector3.up * 0.7f, 0.08f, 0.08f, 0.2f, 10, glass, glass);
            body.Cylinder(at + Vector3.up * 0.88f, 0.1f, 0.1f, 0.16f, 8, Swatch.Plank, Swatch.Plank);
        }
    }
}
