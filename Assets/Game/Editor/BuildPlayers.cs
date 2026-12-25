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
    /// AOV_VERSION=X.Y.Z makes a numbered release: the game carries that version and a stamp (StreamingAssets/release.txt)
    /// without which it never updates itself (GameFolder.cs). The project's own version is put back afterwards.
    /// </summary>
    public static class BuildPlayers
    {
        const string Product = "AgeOfVillages", Stamps = "Assets/StreamingAssets", Stamp = Stamps + "/" + View.Updates.GameFolder.StampName;

        public static void All()
        {
            NoDiagnostics.Off(); // the built game must not report to Unity
            string only = Environment.GetEnvironmentVariable("AOV_BUILD_ONLY") ?? "";
            // Measuring (Tools/perf-run.sh): AOV_FRAME_TIMING=1 turns on frame timing stats (CPU and GPU frame times)
            // for this build only; AOV_DEV_BUILD=1 makes a development build.
            bool timing = Environment.GetEnvironmentVariable("AOV_FRAME_TIMING") == "1";
            bool hadTiming = PlayerSettings.enableFrameTimingStats;
            if (timing) PlayerSettings.enableFrameTimingStats = true;
            string release = Environment.GetEnvironmentVariable("AOV_VERSION") ?? "", hadVersion = PlayerSettings.bundleVersion;
            if (release.Length > 0 && !View.Updates.GameVersion.TryParse(release, out _)) throw new ArgumentException("AOV_VERSION is not X.Y.Z: " + release);
            // The players' saves lie under this name; a test run that was cut off can leave its own in ProjectSettings (TestSettings).
            if (PlayerSettings.companyName != "DefaultCompany") throw new InvalidOperationException("Release build stopped, the maker's name is not the game's: git checkout -- ProjectSettings");
            bool madeFolder = !Directory.Exists(Stamps);
            var failed = new List<string>();
            try
            {
                // A stamp left by a build that was cut off must not get into an ordinary one.
                AssetDatabase.DeleteAsset(Stamp);
                if (release.Length > 0)
                {
                    PlayerSettings.bundleVersion = release;
                    Directory.CreateDirectory(Stamps);
                    File.WriteAllText(Stamp, View.Updates.GameFolder.StampHead + release + "\n");
                    AssetDatabase.Refresh();
                }
                // The processors are said here, because every folder's Library remembers its own answer, and many say ARM for
                // Windows, which no ordinary PC can start. The Mac gets one app for Apple's processors and for Intel's.
                EditorUserBuildSettings.SetPlatformSettings("OSXUniversal", "Architecture", "x64ARM64");
                EditorUserBuildSettings.SetPlatformSettings("Win64", "Architecture", "x64");
                // The Mac app has the name people read in Finder and in the Dock. Program and folder keep theirs on Windows and
                // Linux: the updater in every copy out there asks for them.
                if (Wanted(only, "mac") && !Build(BuildTarget.StandaloneOSX, "mac/" + PlayerSettings.productName + ".app")) failed.Add("mac");
                if (Wanted(only, "windows") && !Build(BuildTarget.StandaloneWindows64, "windows/" + Product + ".exe")) failed.Add("windows");
                if (Wanted(only, "linux") && !Build(BuildTarget.StandaloneLinux64, "linux/" + Product + ".x86_64")) failed.Add("linux");
            }
            finally
            {
                PlayerSettings.enableFrameTimingStats = hadTiming;
                PlayerSettings.bundleVersion = hadVersion;
                AssetDatabase.DeleteAsset(Stamp);
                if (madeFolder) AssetDatabase.DeleteAsset(Stamps);
                AssetDatabase.SaveAssets();
            }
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
                options = Environment.GetEnvironmentVariable("AOV_DEV_BUILD") == "1" ? BuildOptions.Development : BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(options);
            var sum = report.summary;
            Debug.Log("Release build " + target + ": " + sum.result + ", " + (sum.totalSize / (1024 * 1024)) + " MB, "
                + sum.totalErrors + " errors, at " + path);
            return sum.result == BuildResult.Succeeded;
        }
    }
}
