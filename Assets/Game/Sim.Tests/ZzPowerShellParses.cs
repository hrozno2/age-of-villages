using System.Diagnostics;
using System.IO;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // For one run on GitHub's Linux machine only (it has PowerShell, this Mac has none); not to be merged.
    public class ZzPowerShellParses
    {
        [Test]
        public void TheWindowsScriptIsPowerShell()
        {
            string script = Path.GetFullPath("Tools/other-machines/windows.ps1");
            Assert.IsTrue(File.Exists(script), script);
            var how = new ProcessStartInfo("pwsh") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
            foreach (var a in new[] { "-NoProfile", "-NonInteractive", "-Command",
                "$e = $null; $t = $null; $a = [System.Management.Automation.Language.Parser]::ParseFile('" + script + "', [ref]$t, [ref]$e); 'tokens ' + $t.Count + ', errors ' + $e.Count; $e | ForEach-Object { 'line ' + $_.Extent.StartLineNumber + ': ' + $_.Message }; "
                + "'functions: ' + (($a.FindAll({ $args[0] -is [System.Management.Automation.Language.FunctionDefinitionAst] }, $true) | ForEach-Object { $_.Name }) -join ' ')" }) how.ArgumentList.Add(a);
            using (var p = Process.Start(how))
            {
                string said = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
                p.WaitForExit();
                TestContext.Progress.WriteLine(said);
                StringAssert.Contains("errors 0", said);
            }
        }
    }
}
