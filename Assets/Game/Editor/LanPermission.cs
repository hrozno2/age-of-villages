using System.Diagnostics;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace AgeOfVillages.EditorTools
{
    /// <summary>
    /// A Mac asks its person before a program may reach the other machines on the network, and shows the program's own reason
    /// under the question. Unity has no setting for that text, so every Mac build gets it here, and its signature again:
    /// the signature covers the file the text stands in.
    /// </summary>
    public sealed class LanPermission : IPostprocessBuildWithReport
    {
        const string Why = "Age of Villages uses it to play with friends on the same network: to find their games and to let them find yours.";

        public int callbackOrder { get { return 100; } }

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.StandaloneOSX) return;
            string app = report.summary.outputPath;
            Run("/usr/bin/plutil", "-replace NSLocalNetworkUsageDescription -string \"" + Why + "\" \"" + app + "/Contents/Info.plist\"");
            Run("/usr/bin/codesign", "--force --sign - --preserve-metadata=entitlements,flags \"" + app + "\"");
            UnityEngine.Debug.Log("[LanPermission] " + app + " says why it uses the local network");
        }

        static void Run(string tool, string words)
        {
            using (var p = Process.Start(new ProcessStartInfo(tool, words) { UseShellExecute = false, RedirectStandardError = true }))
            {
                string error = p.StandardError.ReadToEnd();
                p.WaitForExit();
                if (p.ExitCode != 0) throw new BuildFailedException(tool + ": " + error);
            }
        }
    }
}
