using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The core game on the map: its relics, and the views of its hawks, won spots, good neighbours and
    /// deep races beside it. Added to the match runner by <see cref="HouseRulesHud"/>.
    /// </summary>
    public sealed class HouseRulesView : MonoBehaviour
    {
        MatchRunner runner;
        UnitViews units;
        readonly List<Transform> relics = new List<Transform>();
        Mesh relicMesh;

        void Awake()
        {
            runner = GetComponent<MatchRunner>(); units = GetComponent<UnitViews>();
            if (GetComponent<HawkView>() == null) gameObject.AddComponent<HawkView>();
            if (GetComponent<NeighbourView>() == null) gameObject.AddComponent<NeighbourView>();
            if (GetComponent<DeepRacesView>() == null) gameObject.AddComponent<DeepRacesView>(); // Glacians, Ancient Elves and Hag Covens
            if (GetComponent<SpotFlags>() == null) gameObject.AddComponent<SpotFlags>(); // the flags on won spots
        }

        void OnDestroy()
        {
            if (relicMesh != null) Destroy(relicMesh);
            for (int i = 0; i < relics.Count; i++) if (relics[i] != null) Destroy(relics[i].gameObject);
        }

        void LateUpdate()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || !Stream.On(m.State)) return;
            DrawRelics(m.State);
        }

        // The relics: a brass reliquary on a stone, seen through the fog; carried, it floats over its hero's
        // head; at home in a Monastery it is not drawn.
        void DrawRelics(MatchState s)
        {
            var list = s.HouseRules.Relics;
            for (int i = 0; i < list.Count; i++)
            {
                while (relics.Count <= i)
                {
                    var go = new GameObject("Relic");
                    go.transform.SetParent(transform, false);
                    go.AddComponent<MeshFilter>().sharedMesh = RelicMesh();
                    go.AddComponent<MeshRenderer>().sharedMaterial = ViewArt.Require().TravelMaterial;
                    relics.Add(go.transform);
                }
                var t = relics[i];
                bool show = list[i].Home == 0;
                if (t.gameObject.activeSelf != show) t.gameObject.SetActive(show);
                if (!show) continue;
                // Carried, it goes with the drawn figure, which glides between the rules' ten steps a second.
                var at = list[i].Carrier >= 0 && units.TryGet(s.Heroes[list[i].Carrier].UnitId, out var carrier) ? carrier.transform.position : WorldSpace.FromMilli(list[i].Pos);
                at.y = WorldGround.Height(at.x, at.z) + (list[i].Carrier >= 0 ? 2.4f + 0.12f * Mathf.Sin(ViewClock.Time * 4f) : 0f);
                t.localPosition = at;
                t.localRotation = Quaternion.Euler(0f, ViewClock.Time * 40f + i * 72f, 0f);
                t.localScale = Vector3.one * (list[i].Carrier >= 0 ? 0.8f : 1.3f);
            }
            for (int i = list.Count; i < relics.Count; i++) if (relics[i].gameObject.activeSelf) relics[i].gameObject.SetActive(false);
        }

        // A small gilded casket with a cross-shaped lid knob, on a round stone.
        Mesh RelicMesh()
        {
            if (relicMesh != null) return relicMesh;
            var k = new MeshKit();
            k.Cylinder(Vector3.zero, 0.42f, 0.36f, 0.14f, 10, Swatch.Stone, Swatch.Stone);
            k.Cylinder(new Vector3(0, 0.14f, 0), 0.24f, 0.24f, 0.3f, 4, Swatch.Brass, Swatch.Brass);
            k.Cylinder(new Vector3(0, 0.44f, 0), 0.27f, 0.1f, 0.12f, 4, Swatch.Brass, Swatch.Brass);
            k.Cylinder(new Vector3(0, 0.56f, 0), 0.04f, 0.04f, 0.22f, 6, Swatch.Brass, Swatch.Brass);
            relicMesh = k.ToMesh("Relic");
            return relicMesh;
        }
    }
}
