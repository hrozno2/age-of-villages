using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using AgeOfVillages.View.Updates;

namespace AgeOfVillages.View.Tests
{
    /// <summary>Disposable folders and make-believe games for the updater's tests; everything is under the temporary folder.</summary>
    public static class UpdateTestKit
    {
        const string Mark = "aov-update-test-";

        public static string NewFolder()
        {
            string d = Path.Combine(Path.GetFullPath(Path.GetTempPath()), Mark + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(d);
            return d;
        }

        public static void Delete(string dir)
        {
            if (string.IsNullOrEmpty(dir) || !Path.GetFileName(dir).StartsWith(Mark, StringComparison.Ordinal)) return;
            for (int i = 0; i < 20; i++)
            {
                try { if (Directory.Exists(dir)) Directory.Delete(dir, true); return; }
                catch (IOException) { Thread.Sleep(100); }
            }
        }

        /// <summary>A folder that looks like a built release. Its program is a shell script: <paramref name="program"/>.</summary>
        public static string FakeGame(string parent, GameSystem system, string version, string program = "#!/bin/sh\nexit 0\n")
        {
            string root = Path.Combine(parent, system == GameSystem.Mac ? "AgeOfVillages.app" : "Age of Villages");
            string data = system == GameSystem.Mac ? Path.Combine(root, "Contents", "Resources", "Data") : Path.Combine(root, "AgeOfVillages_Data");
            Directory.CreateDirectory(Path.Combine(data, "StreamingAssets"));
            File.WriteAllText(Path.Combine(data, "globalgamemanagers"), version);
            File.WriteAllText(Path.Combine(data, "StreamingAssets", "release.txt"), "Age of Villages " + version + "\n");
            if (system == GameSystem.Mac)
            {
                string at = Path.Combine(root, "Contents", "MacOS");
                Directory.CreateDirectory(at);
                File.WriteAllText(Path.Combine(at, "age of villages"), program);
                bool unix = Path.DirectorySeparatorChar == '/';
                if (unix) Run("/bin/chmod", "755 \"age of villages\"", at);
                Directory.CreateDirectory(Path.Combine(root, "Contents", "Frameworks", "A"));
                File.WriteAllText(Path.Combine(root, "Contents", "Frameworks", "A", "lib"), "lib");
                if (unix) Run("/bin/ln", "-s A Current", Path.Combine(root, "Contents", "Frameworks"));
                File.WriteAllText(Path.Combine(root, "Contents", "Info.plist"),
                    "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<plist version=\"1.0\"><dict><key>CFBundleExecutable</key><string>age of villages</string>"
                    + "<key>CFBundleIdentifier</key><string>test.age-of-villages.updater</string><key>CFBundlePackageType</key><string>APPL</string>"
                    + "<key>LSBackgroundOnly</key><true/></dict></plist>\n");
            }
            else File.WriteAllText(Path.Combine(root, GameFolder.Program(system)), program);
            return root;
        }

        public static string Version(string game, GameSystem system) { return File.ReadAllText(Path.Combine(GameFolder.Streaming(game, system), "release.txt")).Trim().Replace("Age of Villages ", ""); }

        public static int Run(string program, string arguments, string at)
        {
            using (var p = Process.Start(new ProcessStartInfo(program, arguments) { WorkingDirectory = at, UseShellExecute = false })) { p.WaitForExit(); return p.ExitCode; }
        }
    }

    /// <summary>A few files over plain HTTP on this machine only.</summary>
    public sealed class UpdateTestServer : IDisposable
    {
        public readonly FileTable Files = new FileTable();
        public readonly Dictionary<string, string> Moves = new Dictionary<string, string>();
        public readonly HashSet<string> Stalls = new HashSet<string>();
        /// <summary>When not 0, every answer is this refusal (403 or 429: GitHub's limit on questions).</summary>
        public volatile int Refuse;
        public readonly string Url;
        readonly HttpListener listener = new HttpListener();
        readonly List<HttpListenerContext> held = new List<HttpListenerContext>();

        /// <summary>Files by path, shared with the server's thread.</summary>
        public sealed class FileTable
        {
            readonly ConcurrentDictionary<string, byte[]> map = new ConcurrentDictionary<string, byte[]>();
            public byte[] this[string path] { get { return map.TryGetValue(path, out var b) ? b : null; } set { map[path] = value; } }
            public void Remove(string path) { map.TryRemove(path, out _); }
        }

        public UpdateTestServer()
        {
            var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            int port = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();
            Url = "http://127.0.0.1:" + port + "/";
            listener.Prefixes.Add(Url);
            listener.Start();
            new Thread(Serve) { IsBackground = true }.Start();
        }

        void Serve()
        {
            try
            {
                while (true)
                {
                    var c = listener.GetContext();
                    string path = c.Request.Url.AbsolutePath;
                    if (Refuse != 0) { c.Response.StatusCode = Refuse; c.Response.Close(); continue; }
                    if (Stalls.Contains(path)) { held.Add(c); continue; }
                    if (Moves.TryGetValue(path, out string to)) { c.Response.StatusCode = 302; c.Response.Headers["Location"] = to; c.Response.Close(); continue; }
                    var b = Files[path];
                    if (b == null) { c.Response.StatusCode = 404; c.Response.Close(); continue; }
                    try { c.Response.ContentLength64 = b.Length; c.Response.OutputStream.Write(b, 0, b.Length); c.Response.Close(); } catch (Exception) { } // the reader hung up
                }
            }
            catch (Exception) { } // closed
        }

        public void Dispose() { try { listener.Abort(); } catch (Exception) { } }
    }
}
