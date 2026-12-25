using System; using System.Diagnostics; using System.IO; using System.Linq; using NUnit.Framework;
public class CheckTickCost
{
    static string Run(string file, string args) { var i = new ProcessStartInfo(file, args) { RedirectStandardOutput = true, RedirectStandardError = true }; using var p = Process.Start(i); var e = p.StandardError.ReadToEndAsync(); string o = p.StandardOutput.ReadToEnd(); p.WaitForExit(); return (o + e.Result).Trim(); }
    [Test] public void Play()
    {
        string root = AppContext.BaseDirectory; while (!Directory.Exists(root + "/Tools/check")) root = Path.GetDirectoryName(root);
        int part = int.Parse(Environment.GetEnvironmentVariable("PART") ?? "0"), parts = int.Parse(Environment.GetEnvironmentVariable("PARTS") ?? "20"); bool bad = false;
        foreach (var n in new[] { "old", "new" }) { string o = Run("dotnet", "build -c Release -v q --nologo \"" + root + "/Tools/check/p-" + n + "\" -o /tmp/check-" + n); if (!File.Exists("/tmp/check-" + n + "/" + n + ".dll")) Assert.Fail(o); }
        try { Console.WriteLine("CPU " + File.ReadAllLines("/proc/cpuinfo").First(l => l.StartsWith("model name"))); } catch (Exception) { }
        for (int g = part; g < 20; g += parts)
        {
            foreach (var n in new[] { "old", "new" }) Console.WriteLine("RESULT " + n + " " + Run("dotnet", "/tmp/check-" + n + "/" + n + ".dll \"" + root + "\" " + g + " 1 /tmp/sum-" + n + "-" + g));
            string[] a = File.ReadAllLines("/tmp/sum-old-" + g), b = File.ReadAllLines("/tmp/sum-new-" + g);
            int at = Enumerable.Range(0, Math.Max(a.Length, b.Length)).FirstOrDefault(i => i >= a.Length || i >= b.Length || a[i] != b[i], -1);
            Console.WriteLine("RESULT game " + g + " " + (at < 0 ? "IDENTICAL " + a.Length + " sums" : "DIFFERENT at " + (at < a.Length ? a[at] : "end") + " / " + (at < b.Length ? b[at] : "end")));
            foreach (var (n, l) in new[] { ("old", a), ("new", b) }) { var plain = l.Where(x => x.StartsWith("P ")).Select(x => string.Join(" ", x.Split(' ').Skip(1).Take(x.StartsWith("P end") ? 3 : 2))).ToHashSet(); var loaded = l.Where(x => x.StartsWith("L ")).Select(x => x.Substring(2)).ToArray(); var off = loaded.FirstOrDefault(x => !plain.Contains(x)); Console.WriteLine("RESULT game " + g + " " + n + " loaded against never saved: " + loaded.Length + " sums, first other: " + (off ?? "none")); }
            bad |= at >= 0;
        }
        Assert.IsFalse(bad);
    }
}
