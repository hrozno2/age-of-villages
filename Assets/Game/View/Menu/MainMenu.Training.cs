using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    // The title's Tutorial.
    public sealed partial class MainMenu
    {
        /// <summary>The title's Tutorial: one ordinary core-game match on Badlands against the easiest town, with the deputy's tips.</summary>
        public void StartGuided()
        {
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            const int seed = 1;
            var info = LoadingScreen.ForMatch(this, MapLayout.Badlands, seed, "", "", "Against an easy town.  Saddling the posse...");
            info.Heading = "Tutorial";
            info.Objective = "Win a real match. The deputy explains one thing at a time, when it comes up; skip the tips whenever you like.";
            Leave(() => MatchLaunch.StartGuided(seed), info);
        }
    }
}
