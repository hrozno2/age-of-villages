using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace AgeOfVillages.EditorTools
{
    /// <summary>
    /// Player builds for a release, from the command line (see Tools/build-release.sh):
    /// Unity -batchmode -quit -projectPath . -executeMethod AgeOfVillages.EditorTools.BuildPlayers.All
    /// Output goes to Builds/&lt;platform&gt;/ (ignored by git). AOV_BUILD_ONLY=mac|windows|linux builds one.
    /// </summary>
    public static class BuildPlayers
    {
        const string Product = "AgeOfVillages";

        public static void All()
        {
            string only = Environment.GetEnvironmentVariable("AOV_BUILD_ONLY") ?? "";
            var failed = new List<string>();
            if (Wanted(only, "mac") && !Build(BuildTarget.StandaloneOSX, "mac/" + Product + ".app")) failed.Add("mac");
            if (Wanted(only, "windows") && !Build(BuildTarget.StandaloneWindows64, "windows/" + Product + ".exe")) failed.Add("windows");
            if (Wanted(only, "linux") && !Build(BuildTarget.StandaloneLinux64, "linux/" + Product + ".x86_64")) failed.Add("linux");
            if (failed.Count > 0)
            {
                Debug.LogError("Release build failed for: " + string.Join(", ", failed));
                EditorApplication.Exit(1);
            }
        }

        static bool Wanted(string only, string name) => only.Length == 0 || only == name;

        static bool Build(BuildTarget target, string relative)
        {
            var scenes = new List<string>();
            foreach (var s in EditorBuildSettings.scenes)
                if (s.enabled && !s.path.EndsWith("SampleScene.unity")) scenes.Add(s.path);
            string path = Path.Combine("Builds", relative);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var options = new BuildPlayerOptions
            {
                scenes = scenes.ToArray(),
                locationPathName = path,
                target = target,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(options);
            var sum = report.summary;
            Debug.Log("Release build " + target + ": " + sum.result + ", " + (sum.totalSize / (1024 * 1024)) + " MB, "
                + sum.totalErrors + " errors, at " + path);
            return sum.result == BuildResult.Succeeded;
        }
    }
}
