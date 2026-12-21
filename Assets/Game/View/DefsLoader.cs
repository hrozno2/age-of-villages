using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>Reads the game's defs from Resources/defs.json.</summary>
    public static class DefsLoader
    {
        public const string ResourceName = "defs";

        /// <summary>Tests only: changes the defs as they are read, before they are checked (PaceViewTest turns pace on,
        /// which this build ships off). Null in the game.</summary>
        public static System.Action<GameDefs> TestTweak;

        public static GameDefs Load()
        {
            var asset = Resources.Load<TextAsset>(ResourceName);
            if (asset == null) throw new System.InvalidOperationException("Resources/" + ResourceName + ".json is missing.");
            var defs = JsonUtility.FromJson<GameDefs>(asset.text);
            TestTweak?.Invoke(defs);
            var errors = DefIndex.Validate(defs);
            if (errors.Count > 0) throw new System.InvalidOperationException("defs.json is inconsistent: " + string.Join("; ", errors));
            defs.factions = FactionsLoader.Load(defs); // factions round: its own file
            defs.training = TrainingLoader.Load(defs); // tutorial missions: their own file
            return defs;
        }
    }
}
