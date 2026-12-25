using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The core game on the map: a flag beside each tower soldiers start from, and a flag on the enemy Town Hall your soldiers have reached, the views of its hawks, good neighbours and
    /// deep races beside it. Added to the match runner by <see cref="HouseRulesHud"/>.
    /// </summary>
    public sealed class HouseRulesView : MonoBehaviour
    {
        MatchRunner runner;
        BuildingViews buildings;
        Transform hallFlag; // over the enemy Town Hall your soldiers have come to
        int hallOwner;
        readonly List<Transform> flags = new List<Transform>(); // a flag beside each tower soldiers start from, by seat * trails + trail

        void Awake()
        {
            runner = GetComponent<MatchRunner>();
            buildings = GetComponent<BuildingViews>();
            if (GetComponent<HawkView>() == null) gameObject.AddComponent<HawkView>();
            if (GetComponent<NeighbourView>() == null) gameObject.AddComponent<NeighbourView>();
            if (GetComponent<DeepRacesView>() == null) gameObject.AddComponent<DeepRacesView>(); // Glacians, Ancient Elves and Hag Covens
        }

        void OnDestroy()
        {
            foreach (var f in flags) if (f != null) Drop(f);
            if (hallFlag != null) Drop(hallFlag);
        }

        static void Drop(Transform flag)
        {
            Destroy(flag.GetComponent<MeshFilter>().sharedMesh);
            Destroy(flag.gameObject);
        }

        void LateUpdate()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || !Stream.On(m.State)) return;
            DrawFlags(m.State, m.Defs);
            DrawHallFlag();
        }

        void DrawHallFlag()
        {
            BuildingView hall = null;
            bool on = HouseRulesHud.MarkedHall != 0 && buildings.TryGetSeen(HouseRulesHud.MarkedHall, out hall);
            if (on && (hallFlag == null || hallOwner != hall.Owner))
            {
                hallOwner = hall.Owner;
                if (hallFlag != null) Drop(hallFlag);
                hallFlag = Flag(hallOwner);
            }
            if (hallFlag == null) return;
            if (hallFlag.gameObject.activeSelf != on) hallFlag.gameObject.SetActive(on);
            if (on) hallFlag.position = hall.transform.position + Vector3.up * (hall.Parts.Height - 0.6f);
        }

        // The side's flag beside the tower a trail's soldiers start from, on the side towards its town.
        void DrawFlags(MatchState s, GameDefs d)
        {
            int lanes = Lanes.Count(s.Map);
            for (int i = 0; i < s.Players.Length * lanes; i++)
            {
                if (flags.Count <= i) flags.Add(Flag(i / lanes));
                var tower = Stream.StartTower(s, d, i / lanes, i % lanes);
                if (flags[i].gameObject.activeSelf != (tower != null)) flags[i].gameObject.SetActive(tower != null);
                if (tower == null) continue;
                var at = WorldSpace.FootprintCenter(tower.Origin, 2, 2);
                at += (WorldSpace.TileCenter(s.Map.TownHalls[tower.Owner]) - at).normalized * 2.2f;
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
            var go = new GameObject("Start flag");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = k.ToMesh("Start flag");
            go.AddComponent<MeshRenderer>().sharedMaterial = ViewArt.Require().TravelMaterial;
            go.SetActive(false);
            return go.transform;
        }
    }
}
