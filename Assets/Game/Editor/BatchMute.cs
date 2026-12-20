using UnityEditor;
using UnityEngine;

namespace AgeOfVillages.EditorTools
{
    /// <summary>Unity started by a script (tests, builds, captures) makes no sound: people may be near this Mac. The clips are still made and measured.</summary>
    [InitializeOnLoad]
    static class BatchMute
    {
        static BatchMute() { if (Application.isBatchMode) EditorUtility.audioMasterMute = true; }
    }
}
