using AgeOfVillages.Sim;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // Presses a button and finds a building, for the tests of the selected building's card.
    static class InfoCardControlsTest
    {
        internal static void Submit(Button b)
        {
            using (var submit = NavigationSubmitEvent.GetPooled())
            {
                submit.target = b;
                b.SendEvent(submit);
            }
        }

        internal static Building BuildingAt(Match m, TilePos origin)
        {
            foreach (var b in m.State.Buildings)
                if (b.Origin.X == origin.X && b.Origin.Y == origin.Y) return b;
            return null;
        }
    }
}
