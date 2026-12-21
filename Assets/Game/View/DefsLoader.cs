using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>Reads the game's defs from Resources/defs.json.</summary>
    public static class DefsLoader
    {
        public const string ResourceName = "defs";

        public static GameDefs Load()
        {
            var asset = Resources.Load<TextAsset>(ResourceName);
            if (asset == null) throw new System.InvalidOperationException("Resources/" + ResourceName + ".json is missing.");
            var defs = JsonUtility.FromJson<GameDefs>(asset.text);
            var errors = DefIndex.Validate(defs);
            if (errors.Count > 0) throw new System.InvalidOperationException("defs.json is inconsistent: " + string.Join("; ", errors));
            defs.factions = FactionsLoader.Load(defs); // factions round: its own file
            defs.training = TrainingLoader.Load(defs); // tutorial missions: their own file
            return defs;
        }
    }
}
