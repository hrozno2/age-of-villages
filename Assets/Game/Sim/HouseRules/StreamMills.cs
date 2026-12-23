namespace AgeOfVillages.Sim
{
    /// <summary>
    /// The core game's Farm and Windmill (the owner brought them back): a Farm stands on any ground of the town, as the
    /// camps took the fertile patches; a Windmill goes on the edge of a Homestead or a Farm (see <see cref="Mills"/>)
    /// and a Farm beside one makes more (its windmill modifier).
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
