using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AgeOfVillages.View.Updates;
using NUnit.Framework;
using UnityEngine;

namespace AgeOfVillages.View.Tests
{
    /// <summary>The updater's decisions and checks, without a network beyond this machine (no Unity calls but the JSON reader).</summary>
    public class UpdateLogicTests
    {
        static GameVersion V(string s) { Assert.IsTrue(GameVersion.TryParse(s, out var v), s); return v; }

        string dir;

        [SetUp] public void Make() { dir = UpdateTestKit.NewFolder(); }
        [TearDown] public void Clear() { UpdateTestKit.Delete(dir); }

        // ---------------- Versions ----------------

        [Test]
        public void VersionsCompareByNumber()
        {
            Assert.Greater(V("0.10.0").CompareTo(V("0.9.9")), 0);
            Assert.Greater(V("1.0.0").CompareTo(V("0.99.99")), 0);
            Assert.Less(V("0.3.0").CompareTo(V("0.3.1")), 0);
            Assert.AreEqual(0, V("0.3.0").CompareTo(V("0.3.0")));
        }

        [TestCase("dev"), TestCase("0.3"), TestCase("0.3.0.1"), TestCase("0.3.0-rc1"), TestCase("v0.3.0"), TestCase(" 0.3.0"), TestCase("0.-3.0"), TestCase("0..0"), TestCase(""), TestCase(null), TestCase("0.3.9999999"), TestCase("0.3.٣")]
        public void OnlyPlainNumbersAreVersions(string text) { Assert.IsFalse(GameVersion.TryParse(text, out _)); }

        // ---------------- Choosing ----------------

        const string Sha = "3a5a9adb5e72a06455d4334b9fa3c681bc2e30c66a2082e0b2e40249312d7f6b";

        static string Json(string tag = "v0.3.1", string extra = "", string file = "AgeOfVillages-0.3.1-mac.zip", string digest = "\"sha256:" + Sha + "\"", string size = "1234",
            string url = "https://github.com/hrozno2/age-of-villages/releases/download/v0.3.1/AgeOfVillages-0.3.1-mac.zip", string state = "uploaded")
        {
            return "{\"url\":\"x\",\"tag_name\":\"" + tag + "\",\"author\":{\"login\":\"a\",\"id\":1}," + extra + "\"draft\":" + (extra.Contains("DRAFT") ? "true" : "false") + ",\"prerelease\":" + (extra.Contains("PRE") ? "true" : "false")
                + ",\"assets\":[{\"name\":\"AgeOfVillages-0.3.1-linux.zip\",\"state\":\"uploaded\",\"size\":5,\"digest\":null,\"browser_download_url\":\"https://github.com/x\"},"
                + "{\"name\":\"" + file + "\",\"label\":\"\",\"uploader\":{\"login\":\"a\"},\"state\":\"" + state + "\",\"size\":" + size + ",\"digest\":" + digest + ",\"browser_download_url\":\"" + url + "\"}]}";
        }

        static UpdateOffer Choose(string json, out GameVersion? newer, string current = "0.3.0", GameSystem system = GameSystem.Mac)
        {
            var offer = ReleaseFeed.Choose(JsonUtility.FromJson<ReleaseInfo>(json), V(current), system, out newer, out string why);
            Assert.AreEqual(offer == null, why != null, "a refusal says why");
            return offer;
        }

        [Test]
        public void ANewerReleaseIsOfferedWithItsSizeAndDigest()
        {
            var o = Choose(Json(), out var newer);
            Assert.AreEqual("0.3.1", o.Version.ToString());
            Assert.AreEqual("0.3.1", newer.Value.ToString());
            Assert.AreEqual(1234, o.Size);
            Assert.AreEqual(Sha, o.Sha256);
            Assert.AreEqual("AgeOfVillages-0.3.1-mac.zip", o.FileName);
        }

        [Test]
        public void TheSameOrAnOlderReleaseADraftAndAPreReleaseAreNot()
        {
            Assert.IsNull(Choose(Json(), out var newer, "0.3.1")); Assert.IsNull(newer);
            Assert.IsNull(Choose(Json(), out newer, "0.10.0")); Assert.IsNull(newer, "never a downgrade");
            Assert.IsNull(Choose(Json(extra: "\"n\":\"DRAFT\","), out newer)); Assert.IsNull(newer);
            Assert.IsNull(Choose(Json(extra: "\"n\":\"PRE\","), out newer)); Assert.IsNull(newer);
            Assert.IsNull(Choose(Json(tag: "nightly"), out newer)); Assert.IsNull(newer);
            Assert.IsNull(Choose("{\"message\":\"API rate limit exceeded\"}", out newer)); Assert.IsNull(newer);
        }

        [Test]
        public void AFileThatCannotBeCheckedIsRefusedButTheVersionIsKnown()
        {
            var bad = new[]
            {
                Json(digest: "null"), Json(digest: "\"\""), Json(digest: "\"md5:" + Sha + "\""), Json(digest: "\"sha256:" + Sha.Substring(1) + "\""), Json(digest: "\"sha256:" + Sha.Replace('a', 'g') + "\""),
                Json(size: "0"), Json(size: "-4"), Json(size: "99999999999"), Json(state: "new"), Json(file: "AgeOfVillages-0.3.0-mac.zip"),
                Json(url: "http://github.com/hrozno2/age-of-villages/releases/download/v0.3.1/AgeOfVillages-0.3.1-mac.zip"),
                Json(url: "https://github.com/someone/age-of-villages/releases/download/v0.3.1/AgeOfVillages-0.3.1-mac.zip"),
                Json(url: "https://github.com/hrozno2/age-of-villages-playtest/releases/download/v0.3.1/AgeOfVillages-0.3.1-mac.zip"),
                Json(url: "https://github.com.evil.example/hrozno2/age-of-villages/releases/download/v0.3.1/AgeOfVillages-0.3.1-mac.zip"),
            };
            foreach (var json in bad) { Assert.IsNull(Choose(json, out var newer), json); Assert.AreEqual("0.3.1", newer.Value.ToString()); }
            Assert.IsNull(Choose(Json(), out _, system: GameSystem.Windows), "no file for Windows");
            Assert.IsNull(Choose(Json(), out _, system: GameSystem.Linux), "the Linux file has no digest");
        }

        [TestCase("https://github.com/a", true), TestCase("https://objects.githubusercontent.com/a", true), TestCase("https://release-assets.githubusercontent.com/a?b=c", true)]
        [TestCase("http://github.com/a", false), TestCase("https://raw.githubusercontent.com/a", false), TestCase("https://github.com:8443/a", false), TestCase("https://user@github.com/a", false)]
        [TestCase("https://github.com@evil.example/a", false), TestCase("https://api.github.com/a", false), TestCase("https://evil-github.com/a", false), TestCase("file:///etc/passwd", false)]
        public void OnlyGitHubsDownloadHostsAreAllowed(string url, bool ok) { Assert.AreEqual(ok, ReleaseFeed.DownloadHost(new Uri(url))); }

        // ---------------- The wire, against a server on this machine ----------------

        static bool Here(Uri u) { return u.Host == "127.0.0.1"; }

        static void Run(Func<Task> work) { Task.Run(work).GetAwaiter().GetResult(); }

        static string Hash(byte[] b) { using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(b)).Replace("-", "").ToLowerInvariant(); }

        [Test]
        public void ADownloadIsKeptOnlyWithTheRightSizeAndDigest()
        {
            var data = new byte[300000];
            new System.Random(4).NextBytes(data);
            using (var server = new UpdateTestServer())
            using (var wire = new UpdateWire())
            {
                server.Files["/a"] = data;
                server.Moves["/moved"] = server.Url + "a";
                server.Moves["/away"] = "https://example.com/a";
                server.Moves["/round"] = server.Url + "round";
                string to = Path.Combine(dir, "a.zip");
                long last = 0;
                Run(() => wire.Fetch(new Uri(server.Url + "moved"), Here, to, data.Length, Hash(data), n => last = n, CancellationToken.None));
                Assert.AreEqual(data.Length, last);
                CollectionAssert.AreEqual(data, File.ReadAllBytes(to));
                Assert.IsTrue(UpdateWire.Matches(to, data.Length, Hash(data)));
                Assert.IsFalse(UpdateWire.Matches(to, data.Length, Hash(new byte[1])));
                File.Delete(to);

                void Refused(string path, long size, string sha, string words)
                {
                    var e = Assert.Throws<IOException>(() => Run(() => wire.Fetch(new Uri(server.Url + path), Here, to, size, sha, null, CancellationToken.None)));
                    StringAssert.Contains(words, e.Message);
                    Assert.AreEqual(0, Directory.GetFiles(dir).Length, "nothing is left behind");
                }
                Refused("a", data.Length, Hash(new byte[1]), "sha256");
                Refused("a", data.Length - 1, Hash(data), "larger");
                Refused("a", data.Length + 1, Hash(data), "not " + (data.Length + 1));
                Refused("away", data.Length, Hash(data), "not an allowed address");
                Refused("round", data.Length, Hash(data), "too many redirects");
                Refused("none", data.Length, Hash(data), "404");
            }
        }

        [Test]
        public void ACancelledDownloadStopsAndLeavesNothing()
        {
            using (var server = new UpdateTestServer())
            using (var wire = new UpdateWire(400))
            {
                server.Stalls.Add("/slow");
                var stop = new CancellationTokenSource();
                stop.CancelAfter(100);
                Assert.Catch<OperationCanceledException>(() => Run(() => wire.Fetch(new Uri(server.Url + "slow"), Here, Path.Combine(dir, "s"), 10, "", null, stop.Token)));
                Assert.Throws<IOException>(() => Run(() => wire.Fetch(new Uri(server.Url + "slow"), Here, Path.Combine(dir, "s"), 10, "", null, CancellationToken.None)), "a quiet connection is given up");
                Assert.AreEqual(0, Directory.GetFiles(dir).Length);
            }
        }

        // ---------------- Unpacking ----------------

        string Zip(params (string name, string text, int mode)[] entries)
        {
            string at = Path.Combine(dir, Guid.NewGuid().ToString("N") + ".zip");
            using (var z = ZipFile.Open(at, ZipArchiveMode.Create))
                foreach (var (name, text, mode) in entries)
                {
                    var e = z.CreateEntry(name);
                    if (mode != 0) e.ExternalAttributes = mode << 16;
                    if (text != null) using (var w = new StreamWriter(e.Open(), new UTF8Encoding(false))) w.Write(text);
                }
            return at;
        }

        const int Link = 0xA1ED, Plain = 0x81A4;

        [Test]
        public void AnOrdinaryArchiveUnpacks()
        {
            string zip = Zip(("AgeOfVillages.exe", "p", Plain), ("AgeOfVillages_Data/", null, 0), ("AgeOfVillages_Data/Mañana/deep.txt", "hello", 0));
            string to = Path.Combine(dir, "fresh-1");
            UpdateUnpack.Unpack(zip, to, GameSystem.Windows);
            Assert.AreEqual("hello", File.ReadAllText(Path.Combine(to, "AgeOfVillages_Data", "Mañana", "deep.txt")));
            Assert.Throws<IOException>(() => UpdateUnpack.Unpack(zip, to, GameSystem.Windows), "only into a new folder");
        }

        [TestCase("../evil"), TestCase("a/../../evil"), TestCase("/etc/evil"), TestCase("C:/evil"), TestCase("C:evil"), TestCase("..\\evil"), TestCase("a\\b"), TestCase("a//b"), TestCase("./a"), TestCase("a/."), TestCase("a/.. /b"), TestCase("a./b"), TestCase("a/NUL.txt"), TestCase("com1"), TestCase("a:stream"), TestCase("a\nb")]
        public void APathOutOfTheFolderRefusesTheWholeArchive(string name)
        {
            Assert.IsNotNull(UpdateUnpack.BadName(name));
            string zip = Zip(("fine.txt", "x", 0), (name, "x", 0)), to = Path.Combine(dir, "fresh-1");
            foreach (GameSystem s in Enum.GetValues(typeof(GameSystem)))
            {
                Assert.Throws<IOException>(() => UpdateUnpack.Unpack(zip, to, s));
                Assert.IsFalse(Directory.Exists(to), "nothing is written before everything is checked");
            }
        }

        [TestCase("A.app/F/Current", "A", true), TestCase("A.app/F/x", "Current/Resources", true), TestCase("A.app/F/x", "../MacOS/y", true)]
        [TestCase("A.app/F/x", "../../..", false), TestCase("x", "..", false), TestCase("x", "/etc", false), TestCase("A.app/x", "c/../../..", false), TestCase("A.app/F/x", "c/..", false), TestCase("x", "", false)]
        public void LinksMayOnlyLeadInside(string at, string to, bool ok)
        {
            Assert.AreEqual(ok, UpdateUnpack.LinkStaysInside(at, to));
            string zip = Zip((at, to, Link));
            using (var z = ZipFile.OpenRead(zip))
                if (ok) CollectionAssert.AreEquivalent(new[] { at }, UpdateUnpack.Check(z, GameSystem.Mac)); else Assert.Throws<IOException>(() => UpdateUnpack.Check(z, GameSystem.Mac));
            using (var z = ZipFile.OpenRead(zip)) Assert.Throws<IOException>(() => UpdateUnpack.Check(z, GameSystem.Linux), "no links at all outside a Mac app");
        }

        [Test]
        public void NothingIsWrittenThroughALinkOrTwice()
        {
            foreach (var zip in new[] { Zip(("a", "b", Link), ("a/c", "x", 0)), Zip(("a", "x", 0), ("a/c", "x", 0)), Zip(("a", "x", 0), ("A", "x", 0)), Zip(("pipe", "x", 0x11ED)) })
                using (var z = ZipFile.OpenRead(zip)) Assert.Throws<IOException>(() => UpdateUnpack.Check(z, GameSystem.Mac));
        }

        // ---------------- The game's folder ----------------

        [TestCase(GameSystem.Mac), TestCase(GameSystem.Windows), TestCase(GameSystem.Linux)]
        public void OnlyAWholeReleaseInAFolderOfItsOwnIsSwapped(GameSystem system)
        {
            string game = UpdateTestKit.FakeGame(Path.Combine(dir, "O'Brien's 遊戲"), system, "0.3.0");
            Assert.AreEqual(GameFolder.Problem.None, GameFolder.Check(game, system, V("0.3.0"), out string why), why);
            Assert.AreEqual(GameFolder.Problem.NotARelease, GameFolder.Check(game, system, V("0.3.1"), out _), "another version's stamp");
            string other = Path.Combine(game, "holiday photos");
            Directory.CreateDirectory(other);
            Assert.AreEqual(GameFolder.Problem.Mixed, GameFolder.Check(game, system, V("0.3.0"), out _), "somebody's own files are in there");
            Directory.Delete(other);
            string stamp = Path.Combine(GameFolder.Streaming(game, system), GameFolder.StampName);
            File.Delete(stamp);
            Assert.AreEqual(GameFolder.Problem.NotARelease, GameFolder.Check(game, system, V("0.3.0"), out _), "not from the release script");
            Assert.AreEqual(GameFolder.Problem.NotARelease, GameFolder.Check(dir, system, V("0.3.0"), out _));
        }

        [Test]
        public void AFileTheBuildListsIsTheGames()
        {
            string game = UpdateTestKit.FakeGame(dir, GameSystem.Windows, "0.3.0");
            File.WriteAllText(Path.Combine(game, "new-library.dll"), "");
            Assert.AreEqual(GameFolder.Problem.Mixed, GameFolder.Check(game, GameSystem.Windows, V("0.3.0"), out _));
            File.WriteAllText(Path.Combine(GameFolder.Streaming(game, GameSystem.Windows), GameFolder.FilesName), "new-library.dll\n");
            Assert.AreEqual(GameFolder.Problem.None, GameFolder.Check(game, GameSystem.Windows, V("0.3.0"), out _));
        }

        [Test]
        public void ATranslocatedAppIsToldToMove()
        {
            Assert.AreEqual(GameFolder.Problem.Moved, GameFolder.Check("/private/var/folders/x/AppTranslocation/1/d/AgeOfVillages.app", GameSystem.Mac, V("0.3.0"), out _));
            var s = new UpdateStatus { Step = UpdateStep.Blocked, Version = "0.3.0", Newer = "0.3.1", Problem = GameFolder.Problem.Moved, System = GameSystem.Mac };
            StringAssert.Contains("Move the game to Applications to get updates", s.Line);
            Assert.AreEqual("Open the download page", s.Action);
        }

        // ---------------- The helper's text ----------------

        static UpdateHelper Helper(GameSystem system, string root)
        {
            return new UpdateHelper { Version = V("0.3.1"), System = system, Game = Path.Combine(root, "game"), Work = Path.Combine(root, "up"), Fresh = Path.Combine(root, "up", "fresh-7"), Pid = 7, Restart = true };
        }

        [Test]
        public void PathsAreQuotedForBothShells()
        {
            Assert.AreEqual("'/a b/O'\\''Brien $x `y`'", UpdateHelper.ForShell("/a b/O'Brien $x `y`"));
            Assert.AreEqual("'C:\\a b\\O''Brien $x 遊戲'", UpdateHelper.ForPowerShell("C:\\a b\\O'Brien $x 遊戲"));
            Assert.AreEqual("'\u2019\u2019\u2018\u2018'", UpdateHelper.ForPowerShell("\u2019\u2018"), "PowerShell takes curly quotes for quotes");
            Assert.Throws<ArgumentException>(() => UpdateHelper.ForShell("a\nb"));
            Assert.Throws<ArgumentException>(() => UpdateHelper.ForPowerShell(""));
        }

        [TestCase(GameSystem.Mac), TestCase(GameSystem.Windows), TestCase(GameSystem.Linux)]
        public void TheScriptHoldsThePathsOnceAndNoMarks(GameSystem system)
        {
            string root = Path.Combine(dir, "it's @PATH_WORK@ here");
            string s = Helper(system, root).Script();
            StringAssert.Contains("game = ".Replace(" = ", system == GameSystem.Windows ? " = " : "="), s);
            StringAssert.Contains(system == GameSystem.Windows ? "it''s @PATH_WORK@ here" : "it'\\''s @PATH_WORK@ here", s);
            foreach (var mark in new[] { "@PID@", "@WAIT@", "@RESTART@", "@SYSTEM@", "@VERSION@", "@PROGRAM@", "@PATH_GAME@", "@PATH_FRESH@", "@PATH_PARENT@" }) StringAssert.DoesNotContain(mark, s);
            Assert.AreEqual(system == GameSystem.Windows, s.Contains("\r\n"));
            Assert.IsFalse(s.Contains("\"\""), "no doubled quotes left from the source");
        }

        [Test]
        public void TheScriptRefusesFoldersThatWouldSwallowEachOther()
        {
            var h = Helper(GameSystem.Linux, dir);
            h.Fresh = Path.Combine(dir, "elsewhere");
            Assert.Throws<ArgumentException>(() => h.Script());
            h = Helper(GameSystem.Linux, dir);
            h.Game = dir;
            Assert.Throws<ArgumentException>(() => h.Script(), "the update folder is inside the game");
            h = Helper(GameSystem.Linux, dir);
            h.Game = "/";
            Assert.Throws<ArgumentException>(() => h.Script());
        }

        // ---------------- The line ----------------

        [Test]
        public void TheMenuLineSaysWhatHappens()
        {
            UpdateStatus S(UpdateStep step) { return new UpdateStatus { Step = step, Version = "0.3.0", Newer = "0.3.1", Percent = 40 }; }
            Assert.AreEqual("Version 0.3.0", S(UpdateStep.Quiet).Line);
            Assert.IsNull(S(UpdateStep.Quiet).Action);
            Assert.AreEqual("Downloading 0.3.1… 40%", S(UpdateStep.Downloading).Line);
            Assert.AreEqual("0.3.1 is ready: Restart to update", S(UpdateStep.Ready).Line + " " + S(UpdateStep.Ready).Action);
            Assert.AreEqual("Could not update", S(UpdateStep.Failed).Line);
            StringAssert.Contains("0.3.1 is out", S(UpdateStep.Offered).Line);
        }

        // ---------------- A whole round ----------------

        UpdateFlow Flow(UpdateTestServer server, string game, GameSystem system, string current = "0.3.0")
        {
            return new UpdateFlow(V(current), system, game, Path.Combine(dir, "updates"))
            {
                Read = JsonUtility.FromJson<ReleaseInfo>, Feed = new Uri(server.Url + "latest"), FeedAllowed = Here, DownloadAllowed = Here, AddressOf = o => new Uri(server.Url + "zip"),
                Log = t => Console.WriteLine(t),
            };
        }

        static string Feed(byte[] zip, string system, string sha = null)
        {
            string name = "AgeOfVillages-0.3.1-" + system + ".zip";
            return Json(file: name, size: zip.Length.ToString(), digest: "\"sha256:" + (sha ?? Hash(zip)) + "\"", url: "https://github.com/hrozno2/age-of-villages/releases/download/v0.3.1/" + name)
                .Replace("AgeOfVillages-0.3.1-linux.zip\",\"state\":\"uploaded\",\"size\":5", "other\",\"state\":\"uploaded\",\"size\":5");
        }

        [Test]
        public void ARoundEndsReadyOfferedBlockedFailedOrQuiet()
        {
            string game = UpdateTestKit.FakeGame(dir, GameSystem.Windows, "0.3.0");
            string made = UpdateTestKit.FakeGame(Path.Combine(dir, "made"), GameSystem.Windows, "0.3.1");
            string zipAt = Path.Combine(dir, "new.zip");
            ZipFile.CreateFromDirectory(made, zipAt);
            var zip = File.ReadAllBytes(zipAt);
            using (var server = new UpdateTestServer())
            {
                var flow = Flow(server, game, GameSystem.Windows);
                Run(() => flow.Run(true, CancellationToken.None));
                Assert.AreEqual(UpdateStep.Quiet, flow.Status.Step, "no answer: nothing is said");
                server.Files["/latest"] = Encoding.UTF8.GetBytes("<html>not json");
                Run(() => flow.Run(true, CancellationToken.None));
                Assert.AreEqual(UpdateStep.Quiet, flow.Status.Step);

                foreach (int code in new[] { 403, 429, 500 })
                {
                    server.Refuse = code;
                    Run(() => flow.Run(true, CancellationToken.None));
                    Assert.AreEqual(UpdateStep.Quiet, flow.Status.Step, "turned away: nothing is said");
                }
                server.Refuse = 0;

                server.Files["/latest"] = Encoding.UTF8.GetBytes(Feed(zip, "windows"));
                Run(() => flow.Run(false, CancellationToken.None));
                Assert.AreEqual(UpdateStep.Offered, flow.Status.Step, "switched off: only told");
                Assert.AreEqual(0, Directory.GetFileSystemEntries(flow.Work).Length, "and nothing is downloaded");

                server.Files["/zip"] = Encoding.UTF8.GetBytes(new string('x', zip.Length));
                Run(() => flow.Run(true, CancellationToken.None));
                Assert.AreEqual(UpdateStep.Failed, flow.Status.Step, "the file is not the one the release describes");
                Assert.AreEqual(0, Directory.GetFileSystemEntries(flow.Work).Length);
                Assert.IsNull(flow.Install(false, out _), "nothing to install");

                server.Files["/zip"] = zip;
                Run(() => flow.Run(true, CancellationToken.None));
                Assert.AreEqual(UpdateStep.Ready, flow.Status.Step);
                server.Files.Remove("/zip");
                Run(() => flow.Run(true, CancellationToken.None));
                Assert.AreEqual(UpdateStep.Ready, flow.Status.Step, "the finished download is used again");

                File.WriteAllText(Path.Combine(flow.Work, UpdateHelper.ResultName), "failed 0.3.1 could not move it");
                Run(() => flow.Run(true, CancellationToken.None));
                Assert.AreEqual(UpdateStep.Failed, flow.Status.Step, "a failed swap is told once");
                Run(() => flow.Run(true, CancellationToken.None));
                Assert.AreEqual(UpdateStep.Ready, flow.Status.Step, "and tried again the next time");

                File.WriteAllText(Path.Combine(game, "my notes.txt"), "");
                Run(() => flow.Run(true, CancellationToken.None));
                Assert.AreEqual(UpdateStep.Blocked, flow.Status.Step);
                StringAssert.Contains("folder of its own", flow.Status.Line);
                Assert.IsNull(flow.Install(false, out _));
            }
        }

        /// <summary>The game's page moved after 0.3.1: copies up to then ask the old page, later ones the new. The same release is on both.</summary>
        [Test]
        public void ACopyFromBeforeTheMoveAndOneFromAfterItBothFindTheNextRelease()
        {
            Assert.AreEqual("https://api.github.com/repos/hrozno2/age-of-villages/releases/latest", ReleaseFeed.Latest);
            Assert.AreEqual("https://github.com/hrozno2/age-of-villages/releases/latest", ReleaseFeed.Page);
            string made = UpdateTestKit.FakeGame(Path.Combine(dir, "made"), GameSystem.Linux, "0.3.2"), zipAt = Path.Combine(dir, "new.zip");
            ZipFile.CreateFromDirectory(made, zipAt);
            var zip = File.ReadAllBytes(zipAt);
            const string name = "AgeOfVillages-0.3.2-linux.zip";
            foreach (var (page, other) in new[] { (ReleaseFeed.OldRepository, ReleaseFeed.Repository), (ReleaseFeed.Repository, ReleaseFeed.OldRepository) })
                using (var server = new UpdateTestServer())
                {
                    string at = Path.Combine(dir, page.Replace('/', '-'));
                    var flow = Flow(server, UpdateTestKit.FakeGame(at, GameSystem.Linux, "0.3.1"), GameSystem.Linux, "0.3.1");
                    flow.Repository = page;
                    server.Files["/zip"] = zip;
                    string Release(string repository) { return "{\"tag_name\":\"v0.3.2\",\"assets\":[{\"name\":\"" + name + "\",\"state\":\"uploaded\",\"size\":" + zip.Length + ",\"digest\":\"sha256:" + Hash(zip)
                        + "\",\"browser_download_url\":\"https://github.com/" + repository + "/releases/download/v0.3.2/" + name + "\"}]}"; }
                    server.Files["/latest"] = Encoding.UTF8.GetBytes(Release(other));
                    Run(() => flow.Run(true, CancellationToken.None));
                    Assert.AreEqual(UpdateStep.Failed, flow.Status.Step, page + ": only its own files");
                    server.Files["/latest"] = Encoding.UTF8.GetBytes(Release(page));
                    Run(() => flow.Run(true, CancellationToken.None));
                    Assert.AreEqual(UpdateStep.Ready, flow.Status.Step, page);
                    Assert.AreEqual("0.3.2", flow.Status.Newer);
                }
        }

        [Test]
        public void AReleaseBuiltWithTheWrongVersionIsNotTaken()
        {
            string game = UpdateTestKit.FakeGame(dir, GameSystem.Windows, "0.3.0");
            string zipAt = Path.Combine(dir, "new.zip");
            ZipFile.CreateFromDirectory(UpdateTestKit.FakeGame(Path.Combine(dir, "made"), GameSystem.Windows, "0.3.0"), zipAt);
            using (var server = new UpdateTestServer())
            {
                server.Files["/zip"] = File.ReadAllBytes(zipAt);
                server.Files["/latest"] = Encoding.UTF8.GetBytes(Feed(server.Files["/zip"], "windows"));
                var flow = Flow(server, game, GameSystem.Windows);
                Run(() => flow.Run(true, CancellationToken.None));
                Assert.AreEqual(UpdateStep.Failed, flow.Status.Step, "it would be offered again for ever");
            }
        }

        /// <summary>Against the real GitHub, run by hand: the answer is read, and a download is followed through its redirect and
        /// refused at the first bytes because it is made to expect one byte. Keeps no file.</summary>
        [Test, Explicit("asks github.com")]
        public void TheRealReleasePageAnswers()
        {
            using (var wire = new UpdateWire())
            {
                string json = null;
                Run(async () => json = await wire.ReadText(new Uri(ReleaseFeed.Latest), ReleaseFeed.FeedHost, 1 << 20, CancellationToken.None));
                foreach (GameSystem s in Enum.GetValues(typeof(GameSystem)))
                {
                    var o = ReleaseFeed.Choose(JsonUtility.FromJson<ReleaseInfo>(json), V("0.0.1"), s, out _, out string why);
                    Assert.IsNotNull(o, why);
                    Console.WriteLine(o.FileName + " " + o.Size + " " + o.Sha256);
                    var e = Assert.Throws<IOException>(() => Run(() => wire.Fetch(o.Url, ReleaseFeed.DownloadHost, Path.Combine(dir, "x"), 1, o.Sha256, null, CancellationToken.None)));
                    StringAssert.Contains("larger", e.Message);
                }
                Assert.AreEqual(0, Directory.GetFiles(dir).Length);
            }
        }
    }
}
