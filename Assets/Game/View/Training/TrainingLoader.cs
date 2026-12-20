using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>Reads the tutorial missions from Resources/training.json, checked against the defs.</summary>
    public static class TrainingLoader
    {
        public const string ResourceName = "training";

        public static TrainingRules Load(GameDefs defs)
        {
            var asset = Resources.Load<TextAsset>(ResourceName);
            if (asset == null) throw new System.InvalidOperationException("Resources/" + ResourceName + ".json is missing.");
            var rules = JsonUtility.FromJson<TrainingRules>(asset.text);
            var errors = TrainingDefs.Validate(rules, defs);
            if (errors.Count > 0) throw new System.InvalidOperationException("training.json is inconsistent: " + string.Join("; ", errors));
            return rules;
        }
    }
}
