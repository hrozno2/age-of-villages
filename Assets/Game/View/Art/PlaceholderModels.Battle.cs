using UnityEngine;

namespace AgeOfVillages.View
{
    // What stands on a campaign battle's ground beside the towns: the camp of the third army, and the ruins of the last battle.
    public static partial class PlaceholderModels
    {
        /// <summary>The outlaws' camp: a fire, a broken-down wagon, hay and jars round it.</summary>
        public static GameObject OutlawCamp(Transform parent, int seed)
        {
            var k = new MeshKit();
            Campfire(k, Vector3.zero, seed * 40f, seed);
            BrokenWagon(k, new Vector3(1.5f, 0f, 0.5f), 70f + seed * 25f, seed);
            HayBale(k, new Vector3(-1.1f, 0f, 0.7f), 20f, 1f, seed);
            HayBale(k, new Vector3(-0.9f, 0f, -0.9f), 100f, 1f, seed + 1);
            ClayPot(k, new Vector3(0.6f, 0f, -0.9f), 0f, 1f, seed);
            return NewMeshObject("Outlaw camp", parent, k.ToMesh("Outlaw camp"), ViewArt.Require().ModelMaterial, true);
        }

        /// <summary>What is left of a house that burned: stubs of its walls, a wagon, a grave.</summary>
        public static GameObject BattleRuin(Transform parent, int seed)
        {
            var k = new MeshKit();
            AdobeChunk(k, new Vector3(-0.7f, 0f, 0.6f), 0f, 1.5f, seed);
            AdobeChunk(k, new Vector3(0.7f, 0f, 0.5f), 85f, 1.7f, seed + 1);
            AdobeChunk(k, new Vector3(-0.6f, 0f, -0.7f), 175f, 1.3f, seed + 2);
            GraveCross(k, new Vector3(1.3f, 0f, -0.8f), 15f, 1f, seed);
            Bones(k, new Vector3(0.2f, 0f, -0.2f), 40f, 1f, seed);
            if (seed % 2 == 0) BrokenWagon(k, new Vector3(-1.7f, 0f, -0.2f), 120f, seed);
            return NewMeshObject("Ruin", parent, k.ToMesh("Ruin"), ViewArt.Require().ModelMaterial, true);
        }
    }
}
