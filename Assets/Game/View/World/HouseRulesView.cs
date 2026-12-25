using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The core game on the map: a flag on each won spot, and the views of its hawks, good neighbours and
    /// deep races beside it. Added to the match runner by <see cref="HouseRulesHud"/>.
    /// </summary>
    public sealed class HouseRulesView : MonoBehaviour
    {
        MatchRunner runner;
        readonly List<Transform> flags = new List<Transform>(); // a flag on each won spot, by seat * trails + trail

        void Awake()
        {
            runner = GetComponent<MatchRunner>();
            if (GetComponent<HawkView>() == null) gameObject.AddComponent<HawkView>();
            if (GetComponent<NeighbourView>() == null) gameObject.AddComponent<NeighbourView>();
            if (GetComponent<DeepRacesView>() == null) gameObject.AddComponent<DeepRacesView>(); // Glacians, Ancient Elves and Hag Covens
        }

        void OnDestroy()
        {
            foreach (var f in flags) if (f != null) Destroy(f.GetComponent<MeshFilter>().sharedMesh);
        }

        void LateUpdate()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || !Stream.On(m.State)) return;
            DrawFlags(m.State, m.Defs);
        }

        // The side's flag where the last enemy tower of a trail fell, while the spot is its own.
        void DrawFlags(MatchState s, GameDefs d)
        {
            int lanes = Lanes.Count(s.Map);
            for (int i = 0; i < s.Players.Length * lanes; i++)
            {
                if (flags.Count <= i) flags.Add(Flag(i / lanes));
                bool won = Stream.WonSpot(s, d, i / lanes, i % lanes, out var tile);
                if (flags[i].gameObject.activeSelf != won) flags[i].gameObject.SetActive(won);
                if (!won) continue;
                var at = WorldSpace.FromMilli(Geo.TileCenter(tile));
                at.y = WorldGround.Height(at.x, at.z);
                flags[i].localPosition = at;
            }
        }

        // A tall pole in a heap of stones, a wide flag on it.
        Transform Flag(int owner)
        {
            var k = new MeshKit();
            k.Cylinder(Vector3.zero, 0.7f, 0.35f, 0.4f, 7, Swatch.Stone, Swatch.Stone);
            k.Beam(new Vector3(0f, 0.3f, 0f), new Vector3(0f, 5f, 0f), 0.14f, Swatch.TimberDark);
            k.Panel(new Vector3(1.05f, 3.5f, 0f), 2f, 1.4f, Swatches.Team(owner));
            var go = new GameObject("Spot flag");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = k.ToMesh("Spot flag");
            go.AddComponent<MeshRenderer>().sharedMaterial = ViewArt.Require().TravelMaterial;
            go.SetActive(false);
            return go.transform;
        }
    }
}
