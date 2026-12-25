using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The core game on the map: the views of its hawks, good neighbours, deep races and flags. Added to the match runner by
    /// <see cref="HouseRulesHud"/>.
    /// </summary>
    public sealed class HouseRulesView : MonoBehaviour
    {
        void Awake()
        {
            if (GetComponent<HawkView>() == null) gameObject.AddComponent<HawkView>();
            if (GetComponent<NeighbourView>() == null) gameObject.AddComponent<NeighbourView>();
            if (GetComponent<DeepRacesView>() == null) gameObject.AddComponent<DeepRacesView>(); // Glacians, Ancient Elves and Hag Covens
            if (GetComponent<SpotFlags>() == null) gameObject.AddComponent<SpotFlags>();
        }
    }
}
