using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The core game's flags: one beside each tower a trail's soldiers start from
    /// (<see cref="Stream.StartTower"/>), with the side's colour and the logo it chose (<see cref="PlaceholderModels.SpotFlag"/>).
    /// In the final battle his allies' towers have none. One mesh for all, one material and picture a side, one draw a flag; the wind is the shader's work. Added by
    /// <see cref="HouseRulesView"/>.
    /// </summary>
    public sealed class SpotFlags : MonoBehaviour
    {
        MatchRunner runner;
        Mesh mesh;
        readonly List<GameObject> flags = new List<GameObject>(); // by side * trails + trail
        readonly Material[] cloth = new Material[2];
        readonly string[] logos = new string[2];

        void Awake() { runner = GetComponent<MatchRunner>(); }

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
                var aside = Vector3.Cross(Vector3.up, WorldSpace.TileCenter(m.State.Map.TownHalls[side]) - at).normalized; // off the trail
                flags[i].transform.localPosition = WorldGround.On(at + aside * 2.4f);
            }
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
