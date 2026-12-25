using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The core game's flags: one beside each tower a trail's soldiers start from
    /// (<see cref="Stream.StartTower"/>), on the side towards its town, with the side's colour and the logo it chose (<see cref="PlaceholderModels.SpotFlag"/>).
    /// One more flies over the enemy Town Hall while the player's soldiers are in that town. In the final battle the player's allies share his towers, and his flag alone flies there. One mesh for all, one material and picture a side, one draw a flag; the wind is the shader's work. Added by
    /// <see cref="HouseRulesView"/>.
    /// </summary>
    public sealed class SpotFlags : MonoBehaviour
    {
        MatchRunner runner;
        Mesh mesh;
        readonly List<GameObject> flags = new List<GameObject>(); // by side * trails + trail
        readonly Material[] cloth = new Material[2];
        readonly string[] logos = new string[2];
        BuildingViews buildings;
        GameObject hallFlag; // over the enemy Town Hall your soldiers have come to

        void Awake() { runner = GetComponent<MatchRunner>(); buildings = GetComponent<BuildingViews>(); }

        void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
            foreach (var m in cloth) if (m != null) { Destroy(m.GetTexture("_LeafMap")); Destroy(m); }
        }

        void LateUpdate()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || !Stream.On(m.State)) return;
            int trails = Lanes.Count(m.State.Map);
            for (int i = 0; i < 2 * trails; i++)
            {
                int side = i / trails;
                if (cloth[side] == null || logos[side] != Banners.LogoOf(side)) Paint(side);
                if (flags.Count <= i) flags.Add(Flag(side));
                var tower = Stream.StartTower(m.State, m.Defs, side, i % trails);
                if (flags[i].activeSelf != (tower != null)) flags[i].SetActive(tower != null);
                if (tower == null) continue;
                var at = WorldSpace.FootprintCenter(tower.Origin, 2, 2);
                flags[i].transform.localPosition = WorldGround.On(at + (WorldSpace.TileCenter(m.State.Map.TownHalls[tower.Owner]) - at).normalized * 2.2f);
            }
            BuildingView hall = null;
            bool marked = HouseRulesHud.MarkedHall != 0 && buildings.TryGetSeen(HouseRulesHud.MarkedHall, out hall);
            if (hallFlag == null) hallFlag = Flag(1 - HudArt.Team(runner.HumanPlayer));
            if (hallFlag.activeSelf != marked) hallFlag.SetActive(marked);
            if (marked) hallFlag.transform.position = hall.transform.position + Vector3.up * (hall.Parts.Height - 0.6f);
        }

        // At the start of a match, and again should the side's logo change.
        void Paint(int side)
        {
            if (mesh == null)
            {
                var k = new MeshKit { Fine = PlaceholderModels.DrawsCloseUp };
                PlaceholderModels.SpotFlag(k);
                mesh = k.ToMesh("Spot flag");
            }
            if (cloth[side] == null)
            {
                cloth[side] = new Material(Flora.For(mesh, ViewArt.Require().TravelMaterial)) { name = "Spot flag (runtime)" };
                cloth[side].SetVector("_Wind", new Vector4(0f, 1f, 0.3f, -1.5f)); // to and fro, its ripples running out to the fly
            }
            else Destroy(cloth[side].GetTexture("_LeafMap"));
            logos[side] = Banners.LogoOf(side);
            var picture = new Texture2D(PlaceholderModels.FlagPictureW, PlaceholderModels.FlagPictureH, TextureFormat.RGBA32, true)
            {
                name = "Spot flag " + logos[side], wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4,
            };
            picture.SetPixels32(PlaceholderModels.FlagPicture(side, logos[side]));
            picture.Apply(true, true);
            cloth[side].SetTexture("_LeafMap", picture);
        }

        GameObject Flag(int side)
        {
            var go = new GameObject("Spot flag");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = cloth[side];
            go.SetActive(false);
            return go;
        }
    }
}
