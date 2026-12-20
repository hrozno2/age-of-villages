using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    public static partial class PlaceholderModels
    {
        static readonly Mesh[] wagonMesh = new Mesh[Sim.Sides.MaxSeats];

        /// <summary>
        /// Loop-shop round: the supply wagon, about two tiles long, facing +z: a plank bed on four spoked wheels under a
        /// hooped canvas cover, crates at the tail, a brass lantern and a team pennant on the seat, a mule in front.
        /// </summary>
        public static Mesh SupplyWagonMesh(int owner)
        {
            int k = owner > 0 && owner < Sim.Sides.MaxSeats ? owner : 0;
            if (wagonMesh[k] != null) return wagonMesh[k];
            var kit = new MeshKit();
            var team = Swatches.Team(k);
            // Bed and sides.
            kit.Block(new Vector3(0f, 0.38f, -0.1f), new Vector3(0.78f, 0.12f, 1.3f), Swatch.TimberDark, Swatch.Plank);
            kit.Block(new Vector3(-0.37f, 0.5f, -0.1f), new Vector3(0.05f, 0.2f, 1.3f), Swatch.Timber);
            kit.Block(new Vector3(0.37f, 0.5f, -0.1f), new Vector3(0.05f, 0.2f, 1.3f), Swatch.Timber);
            // Hooped canvas cover: three hoops' worth of tapered blocks.
            kit.Taper(new Vector3(0f, 0.68f, -0.2f), new Vector2(0.8f, 1.0f), new Vector2(0.5f, 0.9f), 0.32f, Swatch.Canvas, Swatch.Canvas);
            kit.Blob(new Vector3(0f, 1.0f, -0.2f), new Vector3(0.26f, 0.1f, 0.46f), 8, 3, Swatch.Canvas);
            // Crates at the tail.
            kit.Block(new Vector3(-0.15f, 0.5f, -0.62f), new Vector3(0.26f, 0.22f, 0.22f), Swatch.Weathered, Swatch.Plank);
            kit.Block(new Vector3(0.16f, 0.5f, -0.6f), new Vector3(0.22f, 0.18f, 0.2f), Swatch.Plank, Swatch.Weathered);
            // Seat, lantern and pennant.
            kit.Block(new Vector3(0f, 0.5f, 0.48f), new Vector3(0.6f, 0.14f, 0.18f), Swatch.Leather);
            kit.Cylinder(new Vector3(0.3f, 0.64f, 0.52f), 0.05f, 0.05f, 0.1f, 6, Swatch.Brass, Swatch.Brass);
            kit.Beam(new Vector3(-0.32f, 0.5f, 0.55f), new Vector3(-0.32f, 1.25f, 0.55f), 0.03f, Swatch.Iron);
            kit.Tri(new Vector3(-0.32f, 1.25f, 0.55f), new Vector3(-0.32f, 1.05f, 0.55f), new Vector3(-0.32f, 1.15f, 0.85f), team);
            kit.Tri(new Vector3(-0.32f, 1.05f, 0.55f), new Vector3(-0.32f, 1.25f, 0.55f), new Vector3(-0.32f, 1.15f, 0.85f), team);
            // Wheels: rims on their sides with a hub, front pair smaller.
            Wheel(kit, new Vector3(-0.44f, 0.3f, 0.35f), 0.24f);
            Wheel(kit, new Vector3(0.44f, 0.3f, 0.35f), 0.24f);
            Wheel(kit, new Vector3(-0.44f, 0.34f, -0.55f), 0.3f);
            Wheel(kit, new Vector3(0.44f, 0.34f, -0.55f), 0.3f);
            // Tongue and the mule.
            kit.Beam(new Vector3(0f, 0.36f, 0.55f), new Vector3(0f, 0.4f, 1.0f), 0.04f, Swatch.Timber);
            kit.Block(new Vector3(0f, 0.36f, 1.2f), new Vector3(0.24f, 0.26f, 0.5f), Swatch.Horse);
            kit.Block(new Vector3(-0.08f, 0f, 1.02f), new Vector3(0.05f, 0.36f, 0.05f), Swatch.HorseDark);
            kit.Block(new Vector3(0.08f, 0f, 1.02f), new Vector3(0.05f, 0.36f, 0.05f), Swatch.HorseDark);
            kit.Block(new Vector3(-0.08f, 0f, 1.38f), new Vector3(0.05f, 0.36f, 0.05f), Swatch.HorseDark);
            kit.Block(new Vector3(0.08f, 0f, 1.38f), new Vector3(0.05f, 0.36f, 0.05f), Swatch.HorseDark);
            kit.Blob(new Vector3(0f, 0.72f, 1.5f), new Vector3(0.09f, 0.11f, 0.15f), 6, 3, Swatch.Horse);
            kit.Block(new Vector3(-0.05f, 0.8f, 1.46f), new Vector3(0.03f, 0.14f, 0.03f), Swatch.HorseDark);
            kit.Block(new Vector3(0.05f, 0.8f, 1.46f), new Vector3(0.03f, 0.14f, 0.03f), Swatch.HorseDark);
            wagonMesh[k] = kit.ToMesh("Supply wagon " + k);
            return wagonMesh[k];
        }

        static readonly Mesh[] wagonBed = new Mesh[Sim.Sides.MaxSeats];
        static Mesh wagonWheelBig, wagonWheelSmall, wagonCrate, wagonCover, wagonMuleLeg;

        /// <summary>
        /// Buildings lane: the supply wagon in parts for <see cref="WagonView"/>: the bed, seat, mule body and team
        /// pennant without wheels, legs, cover or cargo (facing +z), so the wheels can roll, the mule can walk and the
        /// load can show.
        /// </summary>
        public static Mesh SupplyWagonBed(int owner)
        {
            int k = owner > 0 && owner < Sim.Sides.MaxSeats ? owner : 0;
            if (wagonBed[k] != null) return wagonBed[k];
            var kit = new MeshKit();
            var team = Swatches.Team(k);
            kit.Block(new Vector3(0f, 0.38f, -0.1f), new Vector3(0.78f, 0.12f, 1.3f), Swatch.TimberDark, Swatch.Plank);
            kit.Block(new Vector3(-0.37f, 0.5f, -0.1f), new Vector3(0.05f, 0.2f, 1.3f), Swatch.Timber);
            kit.Block(new Vector3(0.37f, 0.5f, -0.1f), new Vector3(0.05f, 0.2f, 1.3f), Swatch.Timber);
            kit.Block(new Vector3(0f, 0.5f, -0.74f), new Vector3(0.78f, 0.2f, 0.05f), Swatch.Timber);
            // Axles under the bed, a brake lever, a water barrel lashed to the side.
            kit.Beam(new Vector3(-0.44f, 0.3f, 0.35f), new Vector3(0.44f, 0.3f, 0.35f), 0.05f, Swatch.Iron);
            kit.Beam(new Vector3(-0.44f, 0.34f, -0.55f), new Vector3(0.44f, 0.34f, -0.55f), 0.05f, Swatch.Iron);
            kit.Beam(new Vector3(0.4f, 0.4f, 0.2f), new Vector3(0.43f, 0.75f, 0.32f), 0.03f, Swatch.TimberDark);
            kit.Cylinder(new Vector3(-0.46f, 0.44f, -0.1f), 0.08f, 0.08f, 0.2f, 7, Swatch.Timber, Swatch.Plank);
            kit.Block(new Vector3(0f, 0.5f, 0.48f), new Vector3(0.6f, 0.14f, 0.18f), Swatch.Leather);
            kit.Cylinder(new Vector3(0.3f, 0.64f, 0.52f), 0.05f, 0.05f, 0.1f, 6, Swatch.Brass, Swatch.Brass);
            kit.Beam(new Vector3(-0.32f, 0.5f, 0.55f), new Vector3(-0.32f, 1.25f, 0.55f), 0.03f, Swatch.Iron);
            kit.Tri(new Vector3(-0.32f, 1.25f, 0.55f), new Vector3(-0.32f, 1.05f, 0.55f), new Vector3(-0.32f, 1.15f, 0.85f), team);
            kit.Tri(new Vector3(-0.32f, 1.05f, 0.55f), new Vector3(-0.32f, 1.25f, 0.55f), new Vector3(-0.32f, 1.15f, 0.85f), team);
            // The driver in the team's shirt.
            kit.Block(new Vector3(0.05f, 0.57f, 0.47f), new Vector3(0.2f, 0.26f, 0.14f), team);
            kit.Blob(new Vector3(0.05f, 0.92f, 0.47f), new Vector3(0.08f, 0.08f, 0.08f), 6, 3, Swatch.Skin);
            kit.Cylinder(new Vector3(0.05f, 0.97f, 0.47f), 0.14f, 0.13f, 0.03f, 8, Swatch.Felt, Swatch.Felt);
            kit.Cylinder(new Vector3(0.05f, 0.99f, 0.47f), 0.07f, 0.06f, 0.08f, 6, Swatch.Felt, Swatch.Felt);
            kit.Beam(new Vector3(0.05f, 0.72f, 0.55f), new Vector3(0f, 0.6f, 1.25f), 0.012f, Swatch.Leather);
            // Tongue and the mule's body (its legs walk on their own).
            kit.Beam(new Vector3(0f, 0.36f, 0.55f), new Vector3(0f, 0.4f, 1.0f), 0.04f, Swatch.Timber);
            kit.Block(new Vector3(0f, 0.36f, 1.2f), new Vector3(0.24f, 0.26f, 0.5f), Swatch.Horse);
            kit.Block(new Vector3(0f, 0.6f, 1.2f), new Vector3(0.26f, 0.05f, 0.3f), team);
            kit.Blob(new Vector3(0f, 0.72f, 1.5f), new Vector3(0.09f, 0.11f, 0.15f), 6, 3, Swatch.Horse);
            kit.Block(new Vector3(-0.05f, 0.8f, 1.46f), new Vector3(0.03f, 0.14f, 0.03f), Swatch.HorseDark);
            kit.Block(new Vector3(0.05f, 0.8f, 1.46f), new Vector3(0.03f, 0.14f, 0.03f), Swatch.HorseDark);
            wagonBed[k] = kit.ToMesh("Supply wagon bed " + k);
            return wagonBed[k];
        }

        /// <summary>A spoked wagon wheel standing in the yz plane around its hub (it rolls about x).</summary>
        public static Mesh WagonWheel(bool big)
        {
            if (big && wagonWheelBig != null) return wagonWheelBig;
            if (!big && wagonWheelSmall != null) return wagonWheelSmall;
            float r = big ? 0.3f : 0.24f;
            var kit = new MeshKit();
            kit.Push(Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0f, 0f, 90f), Vector3.one));
            kit.Ring(new Vector3(0, 0.035f, 0), r - 0.05f, r, 12, Swatch.TimberDark);
            kit.Ring(new Vector3(0, -0.035f, 0), r, r - 0.05f, 12, Swatch.TimberDark);
            kit.Cylinder(new Vector3(0f, -0.035f, 0f), r, r, 0.07f, 12, Swatch.Iron, Swatch.Iron, false);
            kit.Cylinder(new Vector3(0f, -0.06f, 0f), 0.06f, 0.06f, 0.12f, 6, Swatch.Iron, Swatch.Brass);
            kit.Pop();
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 6f;
                var d = new Vector3(0f, Mathf.Cos(a), Mathf.Sin(a)) * (r - 0.03f);
                kit.Beam(-d, d, 0.025f, Swatch.Weathered);
            }
            var mesh = kit.ToMesh(big ? "Wagon wheel" : "Wagon front wheel");
            if (big) wagonWheelBig = mesh; else wagonWheelSmall = mesh;
            return mesh;
        }

        /// <summary>One crate of cargo (an item on its way to a hero), standing on its base.</summary>
        public static Mesh WagonCrate()
        {
            if (wagonCrate != null) return wagonCrate;
            var kit = new MeshKit();
            kit.Block(Vector3.zero, new Vector3(0.26f, 0.22f, 0.24f), Swatch.Plank, Swatch.Weathered);
            kit.Beam(new Vector3(-0.13f, 0.02f, -0.125f), new Vector3(0.13f, 0.2f, -0.125f), 0.025f, Swatch.Timber);
            kit.Block(new Vector3(0f, 0.22f, 0f), new Vector3(0.1f, 0.02f, 0.1f), Swatch.Brass);
            wagonCrate = kit.ToMesh("Wagon crate");
            return wagonCrate;
        }

        /// <summary>The hooped canvas cover, raised over a load.</summary>
        public static Mesh WagonCover()
        {
            if (wagonCover != null) return wagonCover;
            var kit = new MeshKit();
            kit.Taper(new Vector3(0f, 0.68f, -0.2f), new Vector2(0.8f, 1.0f), new Vector2(0.5f, 0.9f), 0.32f, Swatch.Canvas, Swatch.Canvas);
            kit.Blob(new Vector3(0f, 1.0f, -0.2f), new Vector3(0.26f, 0.1f, 0.46f), 8, 3, Swatch.Canvas);
            for (int i = 0; i < 3; i++)
                kit.Taper(new Vector3(0f, 0.68f, -0.6f + i * 0.4f), new Vector2(0.83f, 0.05f), new Vector2(0.53f, 0.05f), 0.33f, Swatch.TimberDark, Swatch.TimberDark);
            wagonCover = kit.ToMesh("Wagon cover");
            return wagonCover;
        }

        /// <summary>A mule's leg hanging from its hip (it swings about x).</summary>
        public static Mesh MuleLeg()
        {
            if (wagonMuleLeg != null) return wagonMuleLeg;
            var kit = new MeshKit();
            kit.Block(new Vector3(0f, -0.36f, 0f), new Vector3(0.05f, 0.36f, 0.05f), Swatch.HorseDark);
            wagonMuleLeg = kit.ToMesh("Mule leg");
            return wagonMuleLeg;
        }

        static void Wheel(MeshKit kit, Vector3 hub, float r)
        {
            kit.Push(Matrix4x4.TRS(hub, Quaternion.Euler(0f, 0f, 90f), Vector3.one));
            kit.Cylinder(new Vector3(0f, -0.04f, 0f), r, r, 0.08f, 10, Swatch.TimberDark, Swatch.Weathered);
            kit.Cylinder(new Vector3(0f, -0.06f, 0f), 0.06f, 0.06f, 0.12f, 6, Swatch.Iron, Swatch.Iron);
            kit.Pop();
        }
    }
}
