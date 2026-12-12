using System.IO;
using UnityEngine;

namespace AgeOfVillages.Sim.Tests
{
    public static class TestWorld
    {
        const string DefsPath = "Assets/Game/Data/Resources/defs.json";

        /// <summary>Reads the shipped defs.json. Returns a fresh copy each call, so tests may mutate it.</summary>
        public static GameDefs LoadDefs()
        {
            return JsonUtility.FromJson<GameDefs>(File.ReadAllText(DefsPath));
        }
    }
}
