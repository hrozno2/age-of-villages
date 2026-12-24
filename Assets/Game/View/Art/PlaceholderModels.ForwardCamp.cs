using UnityEngine;

namespace AgeOfVillages.View
{
    // The forward camp on a won tower's spot and the people on the road to it (see ForwardCampView): tents in the people's
    // own cloth, the fire with crates and a hitching rail, a handcart; a recruit with a bedroll and no gun, a hauler with a
    // sack and a shovel, and the same hand walking home with nothing. The figures are jointed like every soldier.
    public static partial class PlaceholderModels
    {
        public const string CampRecruit = "camprecruit", CampHauler = "camphauler", CampHand = "camphand";
        /// <summary>Half a camp tent's width, and how high it stands: a figure in its middle is out of sight.</summary>
        public const float CampTentHalf = 0.85f, CampTentHigh = 1.5f;

        static bool CampPerson(string id, Swatch team)
        {
            if (id != CampRecruit && id != CampHauler && id != CampHand) return false;
            bool recruit = id == CampRecruit;
            Legs(0.07f, 0.28f, 0.08f, trousersNow, bootsNow);
            Trunk(0.27f, new Vector2(0.135f, 0.1f), new Vector2(0.16f, 0.105f), 0.28f, recruit ? team : shirtNow, 7);
            var vest = new Cloth { At = new Vector3(0f, 0.22f, 0f), Hem = new Vector2(0.165f, 0.13f), Top = new Vector2(0.16f, 0.115f), Height = 0.32f, Sides = 6, From = 34f, To = 326f };
            Stripe(vest, 0f, 1f, recruit ? vestNow : team, 0.008f);
            Belt(0.272f, 0.155f, 0.115f, 0.04f, Swatch.Leather);
            Kerchief(0.585f, 0.08f, 0.12f, 0.125f, 0.15f, scarfNow);
            var sleeve = recruit ? team : shirtNow;
            SoldierArm(-1, new Vector3(-0.17f, 0.51f, 0f), new Vector3(-0.215f, 0.39f, 0.01f), new Vector3(-0.19f, 0.28f, 0.08f), 0.07f, sleeve, skinNow);
            SoldierArm(1, new Vector3(0.17f, 0.51f, 0f), new Vector3(0.215f, 0.39f, 0.01f), new Vector3(0.19f, 0.28f, 0.08f), 0.07f, sleeve, skinNow);
            f.To(Limb.Upper);
            if (recruit)
            {
                // A blanket roll across the back, its strap over the chest.
                Rod(new Vector3(-0.2f, 0.4f, -0.17f), new Vector3(0.2f, 0.5f, -0.17f), 0.12f, 0.12f, Swatch.Canvas);
                Rod(new Vector3(-0.12f, 0.54f, 0.08f), new Vector3(0.12f, 0.31f, 0.12f), 0.035f, 0.035f, Swatch.Leather);
            }
            else if (id == CampHauler)
            {
                f.Blob(new Vector3(0f, 0.44f, -0.2f), new Vector3(0.15f, 0.18f, 0.12f), 7, 4, Swatch.Canvas);
                Rod(new Vector3(0.13f, 0.3f, 0.1f), new Vector3(0.17f, 0.82f, -0.2f), 0.03f, 0.03f, Swatch.Timber);
                f.Block(new Vector3(0.175f, 0.8f, -0.22f), new Vector3(0.12f, 0.15f, 0.03f), Swatch.Iron);
            }
            SoldierHead(0.59f, 0.665f, 0.083f);
            if (people.Head != Headgear.Felt) RaceHat(0.72f, 0.95f, team);
            else SoldierHat(0.72f, 0.19f, 0.19f, 0.02f, -0.02f, new Vector2(0.088f, 0.094f), new Vector2(0.066f, 0.076f), 0.09f, 0.01f, recruit ? hatNow : Swatch.Hay, team, 0.034f);
            f.To(Limb.Upper);
            return true;
        }

        /// <summary>One tent of the side's people, its door towards +z.</summary>
        public static Mesh CampTent(int owner)
        {
            const float r = CampTentHalf, high = CampTentHigh;
            string race = RaceOf(owner);
            var team = Swatches.Team(owner);
            body.Clear();
            switch (race)
            {
                case "orc": HideTent(Vector3.zero, r, r, high, 8); break;
                case "elf": Tent(Vector3.zero, r, r, high, 1.35f, 10, i => i % 5 == 0 ? Swatch.Birch : i % 2 == 0 ? Swatch.Leaf : Swatch.PineLight); break;
                case "glacian": Tent(Vector3.zero, r, r, high * 0.92f, 0.8f, 8, i => i % 2 == 0 ? Swatch.Snow : Swatch.IceStone); break;
                case LatticeRace: Tent(Vector3.zero, r, r, high, 1.2f, 8, i => i % 4 == 0 ? Swatch.Lapis : Swatch.Snow); break;
                case "hag": Tent(Vector3.zero, r, r, high * 1.1f, 1.5f, 9, i => i % 3 == 0 ? Swatch.Bark : Swatch.HagShawl); break;
                default: Tent(Vector3.zero, r, r, high, 1.15f, 8, i => i % 4 == 0 ? Swatch.Duster : Swatch.Canvas); break;
            }
            // The door: a dark opening with its flap folded back, and the side's colour in a band over it.
            float power = race == "glacian" ? 0.8f : 1.2f;
            Vector3 On(float x, float v) { return new Vector3(x, high * Mathf.Pow(1f - v, power), r * v + 0.05f); }
            body.Quad(On(0.27f, 1f), On(0.1f, 0.42f), On(-0.1f, 0.42f), On(-0.27f, 1f), Swatch.Window, 0f, 1f, true);
            body.Quad(On(0.27f, 1f) + Vector3.forward * 0.02f, On(0.1f, 0.42f) + Vector3.forward * 0.02f, On(0.28f, 0.6f) + Vector3.forward * 0.12f, On(0.5f, 1f) + Vector3.forward * 0.12f, team, 0f, 1f, true);
            body.Beam(new Vector3(0f, high * 0.9f, 0f), new Vector3(0f, high + 0.5f, 0f), 0.04f, Swatch.TimberDark);
            body.Tri(new Vector3(0f, high + 0.5f, 0f), new Vector3(0f, high + 0.2f, 0f), new Vector3(0.42f, high + 0.35f, 0.05f), team);
            body.Tri(new Vector3(0f, high + 0.2f, 0f), new Vector3(0f, high + 0.5f, 0f), new Vector3(0.42f, high + 0.35f, 0.05f), team);
            var mesh = body.ToMesh("Camp tent " + owner);
            body.Clear();
            return mesh;
        }

        /// <summary>What stands about the camp: 0 the fire with a bedroll and a crate, 1 crates and barrels, 2 a horse at the rail.</summary>
        public static Mesh CampGoods(int owner, int kind)
        {
            var k = new MeshKit { Remap = RaceRemap(BuildingRace(owner)) };
            if (kind == 0) Campfire(k, Vector3.zero, 0f, 11);
            else
            {
                void Put(Clutter c, float x, float z, float yaw) { k.Push(new Vector3(x, 0f, z), yaw, 1.15f); k.Add(ClutterLibrary.Get(c, 3, MapLook.Default, FigureStyle.Level)); k.Pop(); }
                if (kind == 1) { Put(Clutter.Crates, -0.3f, 0f, 20f); Put(Clutter.Barrels, 0.5f, 0.1f, 0f); Put(Clutter.Sacks, 0.1f, 0.6f, 60f); }
                else Put(Clutter.TiedHorse, 0f, 0f, 0f);
            }
            return k.ToMesh("Camp goods " + kind);
        }

        /// <summary>A two-wheeled handcart with crates, without its wheels; whoever pulls it walks at +z between the shafts.</summary>
        public static Mesh HandCart()
        {
            var k = new MeshKit();
            k.Block(new Vector3(0f, 0.32f, -0.75f), new Vector3(0.52f, 0.07f, 0.8f), Swatch.TimberDark, Swatch.Plank);
            for (int s = -1; s <= 1; s += 2)
            {
                k.Block(new Vector3(s * 0.25f, 0.39f, -0.75f), new Vector3(0.04f, 0.14f, 0.8f), Swatch.Timber);
                k.Beam(new Vector3(s * 0.22f, 0.36f, -0.4f), new Vector3(s * 0.2f, 0.33f, 0.12f), 0.04f, Swatch.Timber);
            }
            k.Beam(new Vector3(-0.34f, 0.3f, -0.8f), new Vector3(0.34f, 0.3f, -0.8f), 0.05f, Swatch.Iron);
            k.Push(new Vector3(-0.08f, 0.39f, -0.95f), 8f); k.Block(Vector3.zero, new Vector3(0.3f, 0.26f, 0.28f), Swatch.Plank, Swatch.Weathered); k.Pop();
            k.Push(new Vector3(0.06f, 0.39f, -0.6f), -14f); k.Block(Vector3.zero, new Vector3(0.28f, 0.22f, 0.26f), Swatch.Weathered, Swatch.Plank); k.Pop();
            return k.ToMesh("Handcart");
        }
    }
}
