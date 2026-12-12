using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>A row of worker pips, filled for each person working: "●●○". Used on the info card and over buildings.</summary>
    public static class WorkerPips
    {
        /// <summary>Makes the pips in row match: total pips, the first filled of them filled.</summary>
        public static void Show(VisualElement row, int filled, int total)
        {
            while (row.childCount < total)
            {
                var pip = new VisualElement { pickingMode = PickingMode.Ignore };
                pip.AddToClassList("pip");
                row.Add(pip);
            }
            while (row.childCount > total) row.RemoveAt(row.childCount - 1);
            for (int i = 0; i < total; i++) row[i].EnableInClassList("pip--filled", i < filled);
        }
    }
}
