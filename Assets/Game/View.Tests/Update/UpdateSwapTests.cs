using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AgeOfVillages.View.Updates;
using NUnit.Framework;
using UnityEngine;

namespace AgeOfVillages.View.Tests
{
    /// <summary>
    /// The real helper script on make-believe games in a temporary folder whose name has spaces, quotes, dollars and
    /// other alphabets. The Mac script and the Linux one (the same text, told "linux") run here on a Mac; the
    /// PowerShell one is only checked as text (<see cref="UpdateLogicTests"/>).
    /// </summary>
    public class UpdateSwapTests
    {
        string dir, root, work;
        Process game;

        [SetUp]
        public void Make()
        {
            if (Path.DirectorySeparatorChar == '\\') Assert.Ignore("needs /bin/sh");
            dir = UpdateTestKit.NewFolder();
            root = Path.Combine(dir, "Chris's \"Games\" $(touch x) `y` 遊戲 é");
            work = Path.Combine(root, "up dates", "it's");
            Directory.CreateDirectory(work);
        }

        [TearDown]
        public void Clear()
        {
            if (game != null) { try { if (!game.HasExited) game.Kill(); } catch (Exception) { } game.Dispose(); game = null; }
            if (dir == null) return;
            UpdateTestKit.Run("/bin/chmod", "-R u+w .", dir);
            UpdateTestKit.Delete(dir);
        }

        // A process standing in for the running game.
        int Playing(string seconds = "0.6") { game = Process.Start(new ProcessStartInfo("/bin/sleep", seconds) { UseShellExecute = false }); return game.Id; }

        const string Stays = "#!/bin/sh\necho started >> ran.txt\nsleep 6\n", Dies = "#!/bin/sh\nexit 3\n";

        UpdateHelper Helper(GameSystem system, string newProgram, bool restart, string oldProgram = Stays)
        {
            string old = UpdateTestKit.FakeGame(Path.Combine(root, "place"), system, "0.3.0", oldProgram);
            string fresh = UpdateTestKit.FakeGame(Path.Combine(work, "fresh-1"), system, "0.3.1", newProgram);
            GameVersion.TryParse("0.3.1", out var v);
            return new UpdateHelper { Version = v, System = system, Game = old, Fresh = fresh, Work = work, Pid = Playing(), Restart = restart, WaitSeconds = 20 };
        }

        int Run(UpdateHelper h)
        {
            using (var p = h.Launch())
            {
                Assert.IsTrue(p.WaitForExit(60000), "the helper ends");
                Console.WriteLine(Log());
                return p.ExitCode;
            }
        }

        string Log() { string l = Path.Combine(work, "helper.log"); return File.Exists(l) ? File.ReadAllText(l) : ""; }
        string Result() { string l = Path.Combine(work, "result.txt"); return File.Exists(l) ? File.ReadAllText(l).Trim() : null; }

        void NothingLeftOver(UpdateHelper h)
        {
            CollectionAssert.AreEqual(new[] { Path.GetFileName(h.Game) }, Array.ConvertAll(Directory.GetFileSystemEntries(Path.GetDirectoryName(h.Game)), Path.GetFileName), "only the game is in its place");
            Assert.IsFalse(Directory.Exists(Path.Combine(work, "helper.lock")));
            Assert.IsFalse(h.Waiting);
        }

        [TestCase(GameSystem.Mac), TestCase(GameSystem.Linux)]
        public void OnQuitTheNewCopyIsPutInPlaceAndOneOldCopyKept(GameSystem system)
        {
            Directory.CreateDirectory(Path.Combine(work, "previous", "game", "older"));
            var h = Helper(system, Stays, false);
            Assert.AreEqual(0, Run(h));
            Assert.IsTrue(game.HasExited, "it waited for the game to close");
            Assert.AreEqual("0.3.1", UpdateTestKit.Version(h.Game, system));
            Assert.AreEqual("0.3.0", UpdateTestKit.Version(Path.Combine(work, "previous", "game"), system), "the copy before is kept");
            Assert.IsFalse(Directory.Exists(Path.Combine(work, "previous", "game", "older")), "and only that one");
            Assert.IsNull(Result());
            Assert.IsFalse(File.Exists(Path.Combine(h.Game, "ran.txt")), "not started after a quit");
            NothingLeftOver(h);
        }

        [Test]
        public void RestartStartsTheNewCopyLinuxScript()
        {
            var h = Helper(GameSystem.Linux, Stays, true);
            Assert.AreEqual(0, Run(h));
            Assert.AreEqual("0.3.1", UpdateTestKit.Version(h.Game, h.System));
            Assert.IsTrue(File.Exists(Path.Combine(h.Game, "ran.txt")), "the new copy runs, in its own folder, though the zip lost its executable bit");
            NothingLeftOver(h);
        }

        [Test]
        public void RestartOpensTheNewAppMac()
        {
            if (!RuntimeInformation.IsOSPlatform(OSPlatform.OSX)) Assert.Ignore("needs a Mac");
            string told = Path.Combine(dir, "opened.txt");
            var h = Helper(GameSystem.Mac, "#!/bin/sh\necho \"$0\" > '" + told + "'\n", true);
            Assert.AreEqual(0, Run(h));
            Assert.AreEqual("0.3.1", UpdateTestKit.Version(h.Game, h.System));
            for (int i = 0; i < 100 && !File.Exists(told); i++) Thread.Sleep(100);
            Assert.IsTrue(File.Exists(told), "macOS opened the new app");
            NothingLeftOver(h);
        }

        [Test]
        public void ANewCopyThatDoesNotStartIsTakenBack()
        {
            var h = Helper(GameSystem.Linux, Dies, true);
            UpdateTestKit.Run("/bin/chmod", "u+x AgeOfVillages.x86_64", h.Game);
            Assert.AreEqual(1, Run(h));
            Assert.AreEqual("0.3.0", UpdateTestKit.Version(h.Game, h.System), "the old copy is back");
            Assert.IsTrue(File.Exists(Path.Combine(h.Game, "ran.txt")), "and running");
            StringAssert.StartsWith("failed 0.3.1 the new copy did not start", Result());
            NothingLeftOver(h);
        }

        [Test]
        public void ARenameThatFailsHalfwayIsTakenBack()
        {
            foreach (var system in new[] { GameSystem.Mac, GameSystem.Linux })
            {
                var h = Helper(system, Stays, false);
                // The same script with a mv that fails the first time something is to go to the game's place.
                string at = Path.Combine(work, "broken.sh"), line = "# One helper at a time.";
                string text = h.Script();
                StringAssert.Contains(line, text);
                File.WriteAllText(at, text.Replace(line, "mv() { if [ \"$2\" = \"$game\" ] && [ ! -e broke ]; then : >broke; return 1; fi; /bin/mv \"$@\"; }\n" + line));
                Assert.AreEqual(1, UpdateTestKit.Run("/bin/sh", "./broken.sh", work));
                Assert.IsTrue(File.Exists(Path.Combine(work, "broke")), "the step did fail");
                Assert.AreEqual("0.3.0", UpdateTestKit.Version(h.Game, system), "the old copy is back");
                StringAssert.Contains("could not be moved in", Result());
                NothingLeftOver(h);
                Directory.Delete(Path.Combine(root, "place"), true);
                File.Delete(Path.Combine(work, "broke"));
            }
        }

        [Test]
        public void ABrokenNewCopyNeverTouchesTheOld()
        {
            var h = Helper(GameSystem.Linux, Stays, false);
            File.Delete(Path.Combine(h.Fresh, "AgeOfVillages.x86_64"));
            Assert.AreEqual(1, Run(h));
            Assert.AreEqual("0.3.0", UpdateTestKit.Version(h.Game, h.System));
            StringAssert.Contains("not whole", Result());
            NothingLeftOver(h);
        }

        [Test]
        public void APlaceThatCannotBeWrittenIsLeftAlone()
        {
            var h = Helper(GameSystem.Mac, Stays, false);
            UpdateTestKit.Run("/bin/chmod", "555 place", root);
            GameVersion.TryParse("0.3.0", out var v);
            Assert.AreEqual(GameFolder.Problem.ReadOnly, GameFolder.Check(h.Game, h.System, v, out _), "and is seen beforehand");
            Assert.AreEqual(1, Run(h));
            Assert.AreEqual("0.3.0", UpdateTestKit.Version(h.Game, h.System));
            Assert.IsNotNull(Result());
            NothingLeftOver(h);
        }

        [Test]
        public void AGameThatDoesNotCloseIsNotReplaced()
        {
            var h = Helper(GameSystem.Mac, Stays, true);
            game.WaitForExit();
            h.Pid = Playing("30");
            h.WaitSeconds = 1;
            Assert.AreEqual(1, Run(h));
            Assert.AreEqual("0.3.0", UpdateTestKit.Version(h.Game, h.System));
            StringAssert.Contains("did not close", Result());
            NothingLeftOver(h);
        }

        [Test]
        public void AnotherOpenCopyPutsTheSwapOff()
        {
            if (!RuntimeInformation.IsOSPlatform(OSPlatform.OSX)) Assert.Ignore("looks with the Mac's ps");
            var h = Helper(GameSystem.Mac, Stays, false);
            string second = Path.Combine(h.Game, "Contents", "MacOS", "second");
            // A small program of its own: macOS does not run a copy of a system one.
            string source = Path.Combine(dir, "second.c");
            File.WriteAllText(source, "#include <unistd.h>\nint main(void) { sleep(20); return 0; }\n");
            if (!File.Exists("/usr/bin/cc") || UpdateTestKit.Run("/usr/bin/cc", "second.c -o second", dir) != 0) Assert.Ignore("no C compiler here");
            File.Move(Path.Combine(dir, "second"), second);
            using (var other = Process.Start(new ProcessStartInfo(second, "20") { UseShellExecute = false }))
            {
                try
                {
                    Thread.Sleep(300);
                    Assert.IsFalse(other.HasExited);
                    Assert.AreEqual(0, Run(h));
                    Assert.AreEqual("0.3.0", UpdateTestKit.Version(h.Game, h.System), "not under a running copy");
                    Assert.IsNull(Result(), "which is no failure");
                    StringAssert.Contains("another copy", Log());
                }
                finally { try { other.Kill(); } catch (Exception) { } }
            }
        }

        // The copy between two disks can take a minute, in which the player may open the game again.
        [TestCase(GameSystem.Mac), TestCase(GameSystem.Windows)]
        public void AnOpenCopyIsLookedForAgainRightBeforeTheSwap(GameSystem system)
        {
            string script = Helper(system, Stays, false).Script();
            int copied = script.IndexOf("# 1: the new copy"), swap = script.IndexOf("# 2 and 3:"), look = script.LastIndexOf("another copy of the game is open");
            Assert.IsTrue(copied < look && look < swap, copied + " " + look + " " + swap);
        }

        /// <summary>Everything but GitHub itself: a release on a local server is found, downloaded, checked, unpacked by ditto and swapped in.
        /// The new app has another name, as after 0.4.0: it takes the old one's place, under the old one's name.</summary>
        [Test]
        public void FromAReleaseToTheNewAppInPlace()
        {
            if (!RuntimeInformation.IsOSPlatform(OSPlatform.OSX)) Assert.Ignore("needs ditto");
            string old = UpdateTestKit.FakeGame(Path.Combine(root, "place"), GameSystem.Mac, "0.3.0");
            string made = Path.Combine(dir, "made");
            Directory.Move(UpdateTestKit.FakeGame(made, GameSystem.Mac, "0.3.1"), Path.Combine(made, "Age of Villages.app"));
            Assert.AreEqual(0, UpdateTestKit.Run("/usr/bin/ditto", "-c -k --keepParent \"Age of Villages.app\" new.zip", made), "packed as Tools/build-release.sh does");
            var zip = File.ReadAllBytes(Path.Combine(made, "new.zip"));
            string sha;
            using (var hash = SHA256.Create()) sha = BitConverter.ToString(hash.ComputeHash(zip)).Replace("-", "").ToLowerInvariant();
            using (var server = new UpdateTestServer())
            {
                server.Files["/zip"] = zip;
                server.Files["/latest"] = Encoding.UTF8.GetBytes("{\"tag_name\":\"v0.3.1\",\"draft\":false,\"prerelease\":false,\"assets\":[{\"name\":\"AgeOfVillages-0.3.1-mac.zip\",\"state\":\"uploaded\",\"size\":"
                    + zip.Length + ",\"digest\":\"sha256:" + sha + "\",\"browser_download_url\":\"https://github.com/hrozno2/age-of-villages/releases/download/v0.3.1/AgeOfVillages-0.3.1-mac.zip\"}]}");
                GameVersion.TryParse("0.3.0", out var now);
                var flow = new UpdateFlow(now, GameSystem.Mac, old, work)
                {
                    Read = JsonUtility.FromJson<ReleaseInfo>, Feed = new Uri(server.Url + "latest"), FeedAllowed = u => u.IsLoopback, DownloadAllowed = u => u.IsLoopback,
                    AddressOf = o => new Uri(server.Url + "zip"), Log = t => Console.WriteLine(t),
                };
                Task.Run(() => flow.Run(true, CancellationToken.None)).GetAwaiter().GetResult();
                Assert.AreEqual(UpdateStep.Ready, flow.Status.Step);
                // The flow's helper waits for this very process; the same helper, waiting for a stand-in instead.
                var h = new UpdateHelper { Version = Ver("0.3.1"), System = GameSystem.Mac, Game = old, Work = work, Pid = Playing(), WaitSeconds = 20,
                    Fresh = Path.Combine(work, "fresh-" + Process.GetCurrentProcess().Id, "Age of Villages.app") };
                Assert.AreEqual(0, Run(h));
                Assert.AreEqual("0.3.1", UpdateTestKit.Version(old, GameSystem.Mac));
                Assert.AreEqual(0, UpdateTestKit.Run("/bin/test", "-x \"Contents/MacOS/age of villages\"", old), "still a program");
                Assert.AreEqual(0, UpdateTestKit.Run("/bin/test", "-L Contents/Frameworks/Current", old), "still a link");
                NothingLeftOver(h);
            }
        }

        static GameVersion Ver(string s) { GameVersion.TryParse(s, out var v); return v; }
    }

    /// <summary>The PowerShell helper on a real Windows (.github/workflows/other-machines.yml runs it there).</summary>
    public class UpdateSwapWindowsTests
    {
        string dir;

        [SetUp]
        public void Make()
        {
            if (Path.DirectorySeparatorChar != '\\') Assert.Ignore("needs Windows");
            dir = Path.Combine(UpdateTestKit.NewFolder(), "Chris's $(Games) `y` é 遊戲");
            Directory.CreateDirectory(dir);
        }

        [TearDown]
        public void Clear() { if (dir != null) UpdateTestKit.Delete(Path.GetDirectoryName(dir)); }

        internal static string Rights(string of)
        {
            var info = new ProcessStartInfo("icacls.exe", "\"" + of + "\"") { UseShellExecute = false, RedirectStandardOutput = true };
            using (var p = Process.Start(info)) { string s = p.StandardOutput.ReadToEnd(); p.WaitForExit(); return s; }
        }

        [Test]
        public void TheNewCopyIsPutInPlaceWithTheRightsOfItsPlace()
        {
            string work = Path.Combine(dir, "updates");
            Directory.CreateDirectory(work);
            // Unity's data folder is in AppData\LocalLow, where everything made is marked as little trusted. A program so
            // marked runs with hardly any rights: it could not keep its settings, nor update itself again.
            Assert.AreEqual(0, UpdateTestKit.Run("icacls.exe", "updates /setintegritylevel (OI)(CI)L", dir));
            string old = UpdateTestKit.FakeGame(Path.Combine(dir, "place"), GameSystem.Windows, "0.3.0");
            string fresh = UpdateTestKit.FakeGame(Path.Combine(work, "fresh-1"), GameSystem.Windows, "0.3.1");
            string exe = Path.Combine(old, "AgeOfVillages.exe");
            StringAssert.Contains("Low Mandatory", Rights(Path.Combine(fresh, "AgeOfVillages.exe")), "as in LocalLow");
            GameVersion.TryParse("0.3.1", out var v);
            using (var game = Process.Start(new ProcessStartInfo("ping.exe", "-n 2 127.0.0.1") { UseShellExecute = false, CreateNoWindow = true }))
            {
                var h = new UpdateHelper { Version = v, System = GameSystem.Windows, Game = old, Fresh = fresh, Work = work, Pid = game.Id, WaitSeconds = 20 };
                using (var p = h.Launch())
                {
                    Assert.IsTrue(p.WaitForExit(60000), "the helper ends");
                    string log = Path.Combine(work, "helper.log");
                    if (File.Exists(log)) Console.WriteLine(File.ReadAllText(log));
                    Assert.AreEqual(0, p.ExitCode);
                }
                Assert.IsTrue(game.HasExited, "it waited for the game to close");
                Assert.IsFalse(h.Waiting);
            }
            Assert.AreEqual("0.3.1", UpdateTestKit.Version(old, GameSystem.Windows));
            Assert.AreEqual("0.3.0", UpdateTestKit.Version(Path.Combine(work, "previous", "game"), GameSystem.Windows), "the copy before is kept");
            CollectionAssert.AreEqual(new[] { Path.GetFileName(old) }, Array.ConvertAll(Directory.GetFileSystemEntries(Path.GetDirectoryName(old)), Path.GetFileName), "only the game is in its place");
            StringAssert.DoesNotContain("Low Mandatory", Rights(exe));
            Assert.IsFalse(File.Exists(Path.Combine(work, "result.txt")));
        }
    }

    /// <summary>
    /// The helper as it is now on two real releases: AOV_REAL_OLD is a folder with an unpacked one, AOV_REAL_NEW the zip
    /// of the next. The new one is started, so only for a throw-away machine (.github/workflows/other-machines.yml).
    /// </summary>
    public class UpdateRealGameTests
    {
        [Test]
        public void ARealReleaseIsSwappedAndStarts()
        {
            string folder = Environment.GetEnvironmentVariable("AOV_REAL_OLD"), zip = Environment.GetEnvironmentVariable("AOV_REAL_NEW");
            if (string.IsNullOrEmpty(folder) || string.IsNullOrEmpty(zip)) Assert.Ignore("needs two real releases");
            var system = RuntimeInformation.IsOSPlatform(OSPlatform.OSX) ? GameSystem.Mac : RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? GameSystem.Windows : GameSystem.Linux;
            string name = Path.GetFileName(zip), old = system == GameSystem.Mac ? Directory.GetDirectories(folder, "*.app")[0] : folder;
            Assert.IsTrue(GameVersion.TryParse(name.Split('-')[1], out var version), name);
            Assert.AreNotEqual(version.ToString(), UpdateTestKit.Version(old, system));
            // Beside Unity's own data folder: on Windows that is LocalLow, with its marks.
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string work = Path.Combine(home, system == GameSystem.Windows ? "AppData\\LocalLow\\aov-real-test" : ".aov-real-test");
            Directory.CreateDirectory(work);
            string packed = Path.Combine(work, name), fresh = Path.Combine(work, "fresh-1");
            File.Copy(zip, packed, true);
            if (Directory.Exists(fresh)) Directory.Delete(fresh, true);
            UpdateUnpack.Unpack(packed, fresh, system);
            var one = new ProcessStartInfo(system == GameSystem.Windows ? "ping.exe" : "/bin/sleep", system == GameSystem.Windows ? "-n 2 127.0.0.1" : "1") { UseShellExecute = false };
            using (var game = Process.Start(one))
            {
                var h = new UpdateHelper { Version = version, System = system, Game = old, Fresh = GameFolder.Unpacked(fresh, system, version), Work = work, Pid = game.Id, WaitSeconds = 20, Restart = true };
                using (var p = h.Launch())
                {
                    Assert.IsTrue(p.WaitForExit(90000), "the helper ends");
                    Console.WriteLine(File.ReadAllText(Path.Combine(work, "helper.log")));
                    Assert.AreEqual(0, p.ExitCode);
                }
            }
            Assert.AreEqual(version.ToString(), UpdateTestKit.Version(old, system));
            Assert.IsNull(GameFolder.NotTheGame(old, system, version, out _), "it can be updated again");
            Process running = null;
            for (int i = 0; i < 50 && running == null; i++)
            {
                Thread.Sleep(200);
                foreach (var p in Process.GetProcesses())
                    try { if (p.MainModule.FileName.StartsWith(old + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) && !p.MainModule.FileName.Contains("CrashHandler")) running = p; } catch (Exception) { }
            }
            Assert.IsNotNull(running, "the new copy runs");
            Thread.Sleep(5000);
            Assert.IsFalse(running.HasExited, "and goes on running");
            running.Kill();
            if (system == GameSystem.Windows) StringAssert.DoesNotContain("Low Mandatory", UpdateSwapWindowsTests.Rights(Path.Combine(old, "AgeOfVillages.exe")));
        }
    }
}
