using UnityEngine;

namespace AgeOfVillages.View
{
    public static partial class PlaceholderModels
    {
        static readonly Mesh[] wagonMesh = new Mesh[2];

        /// <summary>
        /// Loop-shop round: the supply wagon, about two tiles long, facing +z: a plank bed on four spoked wheels under a
        /// hooped canvas cover, crates at the tail, a brass lantern and a team pennant on the seat, a mule in front.
        /// </summary>
        public static Mesh SupplyWagonMesh(int owner)
        {
            int k = owner == 1 ? 1 : 0;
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

        static void Wheel(MeshKit kit, Vector3 hub, float r)
        {
            kit.Push(Matrix4x4.TRS(hub, Quaternion.Euler(0f, 0f, 90f), Vector3.one));
            kit.Cylinder(new Vector3(0f, -0.04f, 0f), r, r, 0.08f, 10, Swatch.TimberDark, Swatch.Weathered);
            kit.Cylinder(new Vector3(0f, -0.06f, 0f), 0.06f, 0.06f, 0.12f, 6, Swatch.Iron, Swatch.Iron);
            kit.Pop();
        }
    }
}
