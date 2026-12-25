using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace AgeOfVillages.EditorTools
{
    /// <summary>
    /// A test run has settings and a save folder of its own, one of each per project folder. Unity finds both by the maker's
    /// name, which is changed here before anything reads a setting: a run that is killed, or two at once, cannot reach the
    /// player's. Only for -runTests, as a build must keep the real name. TemporarySaveFolder stops any run without this.
    /// </summary>
    [InitializeOnLoad]
    static class TestSettings
    {
        static TestSettings()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-runTests") < 0) return;
            PlayerSettings.companyName = "Tests in " + Path.GetFileName(Path.GetDirectoryName(Application.dataPath));
        }
    }
}
