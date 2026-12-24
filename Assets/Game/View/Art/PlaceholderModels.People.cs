using System.Collections.Generic;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The people of each race: one row of a table (build, skin, clothes, what their gear is made of, headgear, mount),
    /// put on the same soldier models. A race that is not in the table is drawn as a human.
    /// The side's colour stays on the body, the hat's band, the blankets and the wagons' panels.
    /// </summary>
    public static partial class PlaceholderModels
    {
        enum Headgear { Felt, Horned, Hood, Fur, Crest, Crooked }

        sealed class People
        {
            public float Scale = 1f, Wide = 1f, Legs = 1.65f;
            public Swatch Skin = Swatch.Skin, Hair = Swatch.HorseDark;
            public Swatch Coat = Swatch.Iron, Vest = Swatch.TimberDark, Shirt = Swatch.Shirt, Trousers = Swatch.Iron, Hat = Swatch.Canvas, Boots = Swatch.TimberDark, Scarf = Swatch.Leather;
            public Headgear Head = Headgear.Felt;
            /// <summary>A point of ice, bone or crystal on guns and roofs; none for a human.</summary>
            public Swatch? Point;
            /// <summary>What the human gear is made of here (pairs: from, to).</summary>
            public Swatch[] Gear = { };
            /// <summary>The beast they ride: hide, mane, shaggy shoulders if any, and one horn's three points (mirrored).</summary>
            public Swatch Hide = Swatch.Horse, Mane = Swatch.HorseDark;
            public Swatch? Shag;
            public Vector3[] Horn;
        }

        static readonly People human = new People();

        static readonly Dictionary<string, People> peoples = new Dictionary<string, People>
        {
            { "orc", new People {
                Scale = 1.08f, Wide = 1.2f, Legs = 1.5f, Skin = Swatch.SkinOrc, Hair = Swatch.FeltBlack,
                Coat = Swatch.HorseDark, Vest = Swatch.Horse, Shirt = Swatch.Duster, Trousers = Swatch.TimberDark, Hat = Swatch.Horse, Boots = Swatch.FeltBlack, Scarf = Swatch.HorseDark,
                Head = Headgear.Horned, Point = Swatch.Canvas,
                Gear = new[] { Swatch.Plank, Swatch.Horse, Swatch.Canvas, Swatch.Leather, Swatch.Iron, Swatch.Copper, Swatch.Brass, Swatch.Iron, Swatch.Timber, Swatch.TimberDark },
                Hide = Swatch.HorseDark, Mane = Swatch.FeltBlack, Shag = Swatch.FeltBlack, // a bison
                Horn = new[] { new Vector3(0.05f, 0.87f, 0.42f), new Vector3(0.17f, 0.88f, 0.43f), new Vector3(0.18f, 1.01f, 0.47f) } } },
            { "elf", new People {
                Scale = 1.03f, Wide = 0.93f, Legs = 1.7f, Skin = Swatch.SkinElf, Hair = Swatch.Canvas,
                Coat = Swatch.Pine, Vest = Swatch.Juniper, Shirt = Swatch.Birch, Trousers = Swatch.Bark, Hat = Swatch.Leaf, Boots = Swatch.Leather, Scarf = Swatch.Pine,
                Head = Headgear.Hood, Point = Swatch.Stone,
                Gear = new[] { Swatch.Plank, Swatch.Birch, Swatch.Canvas, Swatch.PineLight, Swatch.Iron, Swatch.Pine, Swatch.Timber, Swatch.Birch, Swatch.TimberDark, Swatch.Bark, Swatch.FeltBlack, Swatch.Pine, Swatch.Leather, Swatch.Juniper },
                Hide = Swatch.Duster, Mane = Swatch.Bark, // an elk
                Horn = new[] { new Vector3(0.03f, 0.9f, 0.4f), new Vector3(0.2f, 1.06f, 0.3f), new Vector3(0.24f, 1.32f, 0.42f) } } },
            { "glacian", new People {
                Scale = 0.93f, Wide = 1.22f, Legs = 1.3f, Skin = Swatch.SkinGlacian, Hair = Swatch.Paint,
                Coat = Swatch.IceDark, Vest = Swatch.IceStone, Shirt = Swatch.Snow, Trousers = Swatch.IceDark, Hat = Swatch.SkinGlacian, Boots = Swatch.Weathered, Scarf = Swatch.IceStone,
                Head = Headgear.Fur, Point = Swatch.SkinGlacian,
                Gear = new[] { Swatch.Plank, Swatch.IceStone, Swatch.Canvas, Swatch.Snow, Swatch.Iron, Swatch.IceDark, Swatch.Timber, Swatch.IceStone, Swatch.TimberDark, Swatch.IceDark, Swatch.Leather, Swatch.IceStone, Swatch.FeltBlack, Swatch.IceDark },
                Hide = Swatch.Weathered, Mane = Swatch.Snow, Shag = Swatch.Snow, // a bighorn ram
                Horn = new[] { new Vector3(0.05f, 0.92f, 0.38f), new Vector3(0.2f, 0.88f, 0.27f), new Vector3(0.19f, 0.74f, 0.45f) } } },
            { LatticeRace, new People {
                Scale = 1.03f, Wide = 0.93f, Legs = 1.7f, Skin = Swatch.SkinElf, Hair = Swatch.Snow,
                Coat = Swatch.Snow, Vest = Swatch.Duster, Shirt = Swatch.Snow, Trousers = Swatch.IceDark, Hat = Swatch.Snow, Boots = Swatch.Leather, Scarf = Swatch.Brass,
                Head = Headgear.Crest, Point = Swatch.Electric,
                Gear = new[] { Swatch.Plank, Swatch.Snow, Swatch.Canvas, Swatch.Snow, Swatch.Iron, Swatch.Snow, Swatch.Brass, Swatch.GoldFleck, Swatch.Copper, Swatch.GoldFleck, Swatch.Timber, Swatch.GoldFleck, Swatch.TimberDark, Swatch.Brass, Swatch.Leather, Swatch.Snow, Swatch.FeltBlack, Swatch.Lapis },
                Hide = Swatch.Snow, Mane = Swatch.GoldFleck } }, // a white horse, its mane in gold
            { "hag", new People {
                Scale = 0.97f, Legs = 1.7f, Skin = Swatch.SkinHag,
                Coat = Swatch.HagShawl, Vest = Swatch.Bark, Shirt = Swatch.Weathered, Trousers = Swatch.TimberDark, Hat = Swatch.HagShawl, Boots = Swatch.FeltBlack, Scarf = Swatch.BogWater,
                Head = Headgear.Crooked, Point = Swatch.HagGlow,
                Gear = new[] { Swatch.Plank, Swatch.Bark, Swatch.Canvas, Swatch.HagShawl, Swatch.Iron, Swatch.FeltBlack, Swatch.Timber, Swatch.Bark, Swatch.Leather, Swatch.HagShawl, Swatch.Hay, Swatch.HagGlow, Swatch.Brass, Swatch.Juniper },
                Hide = Swatch.Bark, Mane = Swatch.FeltBlack, // a gaunt longhorn
                Horn = new[] { new Vector3(0.03f, 0.89f, 0.42f), new Vector3(0.25f, 0.88f, 0.42f), new Vector3(0.4f, 1.05f, 0.47f) } } },
        };

        // Who is being drawn, and what they wear.
        static People people = human;
        static Swatch skinNow = Swatch.Skin;
        static Swatch vestNow, shirtNow, trousersNow, hatNow, bootsNow, scarfNow, coatNow;

        static void Clothe(string race)
        {
            raceNow = race;
            if (!peoples.TryGetValue(race, out people)) people = human;
            skinNow = people.Skin;
            coatNow = people.Coat; vestNow = people.Vest; shirtNow = people.Shirt; trousersNow = people.Trousers; hatNow = people.Hat; bootsNow = people.Boots; scarfNow = people.Scarf;
        }

        // Pairs of (from, to); every other swatch stays itself.
        static Swatch[] Repaint(params Swatch[] pairs)
        {
            var map = new Swatch[Swatches.Count];
            for (int i = 0; i < map.Length; i++) map[i] = (Swatch)i;
            for (int i = 0; i + 1 < pairs.Length; i += 2) map[(int)pairs[i]] = pairs[i + 1];
            return map;
        }

        // From here until Plain() the human gear is drawn in this people's materials.
        static void Geared() { f.Remap(Repaint(people.Gear)); }
        static void Plain() { f.Remap(null); }

        // ---------------------------------------------------------------- pieces

        /// <summary>A round rod bent through three points: a horn, a crook.</summary>
        static void Curl(Vector3 a, Vector3 b, Vector3 c, float r0, float r1, Swatch s)
        {
            float mid = Mathf.Lerp(r0, r1, 0.4f);
            if (fine) { Tube(new[] { a, b, c }, new[] { r0, mid, r1 }, 6, One(s), 2); return; }
            Rod(a, b, r0 * 1.8f, mid * 1.8f, s);
            Rod(b, c, mid * 1.8f, r1 * 1.8f, s);
        }

        /// <summary>A four-sided spike pointed at both ends.</summary>
        static void Spike(Vector3 at, Vector3 way, float tall, float r, Swatch s)
        {
            f.Push(Matrix4x4.TRS(at, Quaternion.FromToRotation(Vector3.up, way.normalized), Vector3.one));
            for (int i = 0; i < 4; i++)
            {
                float a0 = i * Mathf.PI * 0.5f, a1 = a0 + Mathf.PI * 0.5f;
                var p0 = new Vector3(Mathf.Cos(a0) * r, tall * 0.3f, Mathf.Sin(a0) * r); var p1 = new Vector3(Mathf.Cos(a1) * r, tall * 0.3f, Mathf.Sin(a1) * r);
                f.Tri(p0, new Vector3(0f, tall, 0f), p1, s);
                f.Tri(p1, Vector3.zero, p0, s);
            }
            f.Pop();
        }

        // The people's point on a muzzle or a roof; a human has none.
        static void Tip(Vector3 at, Vector3 way, float tall)
        {
            if (people.Point.HasValue) Spike(at, way, tall, tall * 0.17f, people.Point.Value);
        }

        // Both horns of their beast, on its own head or as a wagon's figurehead (moved by off).
        static void Horns(Vector3 off)
        {
            var h = people.Horn;
            if (h == null) return;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 M(Vector3 p) { return new Vector3(p.x * side, p.y, p.z) + off; }
                Curl(M(h[0]), M(h[1]), M(h[2]), 0.034f, 0.007f, Swatch.Canvas);
                if (raceNow == "elf") Rod(M(h[1]), M(h[1] + new Vector3(0.1f, 0.1f, 0.14f)), 0.034f, 0.008f, Swatch.Canvas); // an elk's tine
            }
        }

        /// <summary>The people's headgear in place of a felt hat, y the height of a hat's brim, k its size.</summary>
        static void RaceHat(float y, float k, Swatch team)
        {
            Vector3 P(float x, float up, float z) { return new Vector3(x * k, y + up * k, z * k); }
            switch (people.Head)
            {
                case Headgear.Horned: // a hide cap with a bull's horns
                    f.Blob(P(0f, 0.005f, -0.005f), new Vector3(0.108f, 0.08f, 0.112f) * k, 7, 4, hatNow);
                    f.Cylinder(P(0f, -0.03f, -0.003f), 0.116f * k, 0.114f * k, 0.042f * k, 8, team, team, false);
                    for (int side = -1; side <= 1; side += 2) Curl(P(side * 0.085f, 0.02f, 0f), P(side * 0.23f, 0.035f, 0.01f), P(side * 0.28f, 0.2f, 0.04f), 0.04f * k, 0.007f * k, Swatch.Canvas);
                    break;
                case Headgear.Hood: // its long point swept back
                    f.Blob(P(0f, 0f, -0.02f), new Vector3(0.112f, 0.105f, 0.115f) * k, 7, 4, hatNow);
                    Curl(P(0f, 0.04f, -0.05f), P(0f, 0.05f, -0.16f), P(0f, -0.04f, -0.3f), 0.09f * k, 0.007f * k, hatNow);
                    Hoop(Matrix4x4.TRS(P(0f, -0.005f, 0.008f), Quaternion.Euler(14f, 0f, 0f), Vector3.one), 0.108f * k, 0.018f * k, 8, team);
                    break;
                case Headgear.Fur: // a thick roll of fur round a slate cap, the side's band over it
                    f.Blob(P(0f, 0.075f, 0f), new Vector3(0.098f, 0.09f, 0.098f) * k, 7, 4, Swatch.IceDark);
                    Hoop(Matrix4x4.Translate(P(0f, 0.075f, 0f)), 0.09f * k, 0.02f * k, 8, team);
                    Hoop(Matrix4x4.TRS(P(0f, 0.005f, 0f), Quaternion.identity, new Vector3(1f, 1.1f, 1f)), 0.108f * k, 0.055f * k, 8, hatNow);
                    break;
                case Headgear.Crest: // a white helm, a gold wing swept back over each ear
                    f.Blob(P(0f, 0f, -0.008f), new Vector3(0.1f, 0.088f, 0.106f) * k, 7, 4, hatNow);
                    f.Cylinder(P(0f, -0.028f, 0f), 0.11f * k, 0.108f * k, 0.036f * k, 8, team, team, false);
                    for (int side = -1; side <= 1; side += 2)
                        Fin(P(side * 0.1f, -0.02f, 0.08f), P(side * 0.22f, 0.24f, -0.16f), P(side * 0.16f, 0.07f, -0.2f), P(side * 0.11f, -0.02f, -0.06f), 0.03f * k, Swatch.GoldFleck);
                    break;
                case Headgear.Crooked: // a wide brim, a crown bent over to one side
                    Brim(y, 0.225f * k, 0.225f * k, 9, hatNow, -0.05f * k, -0.03f * k, 0.02f * k);
                    Curl(P(0f, 0f, 0f), P(0f, 0.19f, -0.03f), P(0.17f, 0.23f, -0.1f), 0.095f * k, 0.007f * k, hatNow);
                    Hoop(Matrix4x4.Translate(P(0f, 0.026f, 0f)), 0.09f * k, 0.018f * k, 8, team);
                    break;
            }
        }

        // A thin plate through four points, t thick.
        static void Fin(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t, Swatch s)
        {
            var o = Vector3.Cross(b - a, c - a).normalized * (t * 0.5f);
            f.Quad(a + o, b + o, c + o, d + o, s);
            f.Quad(d - o, c - o, b - o, a - o, s);
            f.Quad(a - o, b - o, b + o, a + o, s, true);
            f.Quad(b - o, c - o, c + o, b + o, s, true);
        }

        /// <summary>One thing over the shoulders (at y, wide apart), small enough to leave the side's colour showing.</summary>
        static void Mantle(float y, float wide)
        {
            f.To(Limb.Upper);
            switch (people.Head)
            {
                case Headgear.Horned: // an iron pauldron with bone spikes
                    f.Blob(new Vector3(-wide * 1.08f, y, 0f), new Vector3(0.09f, 0.062f, 0.095f), 7, 4, Swatch.Iron);
                    for (int i = -1; i <= 1; i += 2) Rod(new Vector3(-wide * 1.1f, y + 0.04f, i * 0.04f), new Vector3(-wide * 1.45f, y + 0.16f, i * 0.06f), 0.045f, 0.006f, Swatch.Canvas);
                    break;
                case Headgear.Hood: // a leaf cape
                case Headgear.Crest: // a white one
                    Hang(new Cloth { At = new Vector3(0f, y - 0.36f, 0f), Hem = new Vector2(wide * 1.15f, 0.19f), Top = new Vector2(wide * 0.75f, 0.1f), Height = 0.4f, Sides = 9, From = 135f, To = 225f, Sweep = 0.06f }, hatNow);
                    break;
                case Headgear.Fur: // fur at the collar and the hem
                    Hoop(Matrix4x4.Translate(new Vector3(0f, y + 0.03f, 0f)), 0.12f, 0.05f, 8, hatNow);
                    Hoop(Matrix4x4.Translate(new Vector3(0f, y - 0.35f, 0f)), wide * 0.95f, 0.04f, 8, hatNow);
                    break;
                case Headgear.Crooked: // ragged skirts
                    Hang(new Cloth { At = new Vector3(0f, y - 0.46f, 0f), Hem = new Vector2(wide * 1.12f, 0.2f), Top = new Vector2(wide * 0.92f, 0.13f), Height = 0.22f, Sides = 8, From = 40f, To = 320f, Ragged = 0.07f }, hatNow);
                    break;
            }
        }

        /// <summary>The people's beast, in the horse's joints.</summary>
        static void Mount(Swatch team, Swatch dark, bool saddled)
        {
            f.Remap(Repaint(Swatch.Horse, people.Hide, Swatch.HorseDark, people.Mane));
            RiggedHorse(team, dark, saddled);
            Plain();
            if (people.Shag.HasValue) f.Blob(new Vector3(0f, 0.58f, 0.25f), new Vector3(0.155f, 0.19f, 0.15f), 8, 5, people.Shag.Value);
            f.To(Limb.Neck);
            Horns(Vector3.zero);
            f.To(Limb.Base);
        }
    }
}
