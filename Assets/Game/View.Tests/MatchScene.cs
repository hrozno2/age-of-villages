using System.Collections;
using AgeOfVillages.Sim;
using UnityEngine.SceneManagement;

namespace AgeOfVillages.View.Tests
{
    /// <summary>Loads the Match scene on a chosen map. The scene plays Badlands by default; most tests were written for one lane.</summary>
    internal static class MatchScene
    {
        public static IEnumerator Load(MapLayout layout = MapLayout.OneLane)
        {
            MatchRunner.StartLayout = layout;
            yield return SceneManager.LoadSceneAsync("Match");
            MatchRunner.StartLayout = null;
        }
    }
}
