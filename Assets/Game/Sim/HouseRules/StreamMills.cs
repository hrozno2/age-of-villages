namespace AgeOfVillages.Sim
{
    /// <summary>
    /// The core game's Farm and Windmill. The Farm is cut (owner, 25 Dec): nobody can build one, but one standing in an
    /// older save goes on working, on any ground of the town. A Windmill goes on the edge of a Homestead or a Farm (see <see cref="Mills"/>)
    /// and grinds for that one field.
    /// </summary>
    public static class StreamMills
    {
        public const string FarmId = "farm";

        /// <summary>Only for a match that plays the core game: these defs are its own copy.</summary>
        internal static void Extend(GameDefs d)
        {
            int farm = DefIndex.Building(d, FarmId);
            if (farm < 0) return;
            d.buildings[farm].requiresTerrain = "";
            if (d.gather != null && d.gather.replaces != null) d.gather.replaces.Remove(FarmId);
            if (d.mills != null && d.mills.fieldIds != null && !d.mills.fieldIds.Contains(FarmId)) d.mills.fieldIds.Add(FarmId);
        }
    }
}
