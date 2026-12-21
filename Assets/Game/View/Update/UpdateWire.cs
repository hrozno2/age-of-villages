using System;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace AgeOfVillages.View.Updates
{
    /// <summary>
    /// Reads over HTTPS for the updater. Redirects are followed by hand so every address is checked against the allowed
    /// hosts; no cookies, no account, a fixed User-Agent; nothing larger than asked for is ever kept.
    /// </summary>
    public sealed class UpdateWire : IDisposable
    {
        const int MaxRedirects = 5;
        readonly HttpClient http;
        readonly int patienceMs;

        public UpdateWire(int patienceMs = 30000)
        {
            this.patienceMs = patienceMs;
            http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }) { Timeout = Timeout.InfiniteTimeSpan };
        }

        public void Dispose() { http.Dispose(); }

        // A connection that goes quiet is given up; cancelling does not wait for the socket to notice.
        async Task<T> Patient<T>(Task<T> work, CancellationToken stop)
        {
            using (var ours = CancellationTokenSource.CreateLinkedTokenSource(stop))
            {
                var first = await Task.WhenAny(work, Task.Delay(patienceMs, ours.Token)).ConfigureAwait(false);
                if (first == work) { ours.Cancel(); return await work.ConfigureAwait(false); }
                _ = work.ContinueWith(t => { _ = t.Exception; if (t.Status == TaskStatus.RanToCompletion) (t.Result as IDisposable)?.Dispose(); }, TaskScheduler.Default);
                stop.ThrowIfCancellationRequested();
                throw new IOException("the connection went quiet");
            }
        }

        async Task<HttpResponseMessage> Open(Uri url, Func<Uri, bool> allowed, CancellationToken stop)
        {
            for (int hop = 0; hop <= MaxRedirects; hop++)
            {
                if (!allowed(url)) throw new IOException("not an allowed address: " + url.Scheme + "://" + url.Host);
                var ask = new HttpRequestMessage(HttpMethod.Get, url);
                ask.Headers.TryAddWithoutValidation("User-Agent", "AgeOfVillages-Updater");
                ask.Headers.TryAddWithoutValidation("Accept", url.Host == "api.github.com" ? "application/vnd.github+json" : "*/*");
                var answer = await Patient(http.SendAsync(ask, HttpCompletionOption.ResponseHeadersRead, stop), stop).ConfigureAwait(false);
                int code = (int)answer.StatusCode;
                if (code == 200) return answer;
                var next = answer.Headers.Location;
                answer.Dispose();
                if (code < 301 || code > 308 || next == null) throw new IOException("the server answered " + code);
                url = next.IsAbsoluteUri ? next : new Uri(url, next);
            }
            throw new IOException("too many redirects");
        }

        async Task Pump(HttpResponseMessage answer, long limit, Func<byte[], int, Task> take, CancellationToken stop)
        {
            if (answer.Content.Headers.ContentLength > limit) throw new IOException("larger than expected");
            using (var body = await Patient(answer.Content.ReadAsStreamAsync(), stop).ConfigureAwait(false))
            {
                var buffer = new byte[81920];
                long got = 0;
                while (true)
                {
                    stop.ThrowIfCancellationRequested();
                    int n = await Patient(body.ReadAsync(buffer, 0, buffer.Length, stop), stop).ConfigureAwait(false);
                    if (n <= 0) return;
                    got += n;
                    if (got > limit) throw new IOException("larger than expected");
                    await take(buffer, n).ConfigureAwait(false);
                }
            }
        }

        public async Task<string> ReadText(Uri url, Func<Uri, bool> allowed, long limit, CancellationToken stop)
        {
            using (var answer = await Open(url, allowed, stop).ConfigureAwait(false))
            using (var all = new MemoryStream())
            {
                await Pump(answer, limit, (b, n) => { all.Write(b, 0, n); return Task.CompletedTask; }, stop).ConfigureAwait(false);
                return Encoding.UTF8.GetString(all.ToArray());
            }
        }

        /// <summary>
        /// Downloads to <paramref name="path"/>. The file appears there only when both its size and its sha256 are the
        /// expected ones; until then (and on any failure) there is at most a ".part" file, which is deleted.
        /// </summary>
        public async Task Fetch(Uri url, Func<Uri, bool> allowed, string path, long size, string sha256, Action<long> progress, CancellationToken stop)
        {
            string part = path + "." + Guid.NewGuid().ToString("N") + ".part";
            try
            {
                using (var answer = await Open(url, allowed, stop).ConfigureAwait(false))
                using (var hash = SHA256.Create())
                {
                    long got = 0;
                    using (var file = new FileStream(part, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                        await Pump(answer, size, async (b, n) =>
                        {
                            hash.TransformBlock(b, 0, n, null, 0);
                            await file.WriteAsync(b, 0, n, stop).ConfigureAwait(false);
                            got += n;
                            progress?.Invoke(got);
                        }, stop).ConfigureAwait(false);
                    hash.TransformFinalBlock(new byte[0], 0, 0);
                    if (got != size) throw new IOException("the download is " + got + " bytes, not " + size);
                    if (Hex(hash.Hash) != sha256) throw new IOException("the download's sha256 is not the release's");
                }
                if (File.Exists(path)) File.Delete(path);
                File.Move(part, path);
            }
            finally { try { if (File.Exists(part)) File.Delete(part); } catch (Exception) { } }
        }

        /// <summary>Whether the file there is exactly the one expected (an earlier run's finished download).</summary>
        public static bool Matches(string path, long size, string sha256)
        {
            if (!File.Exists(path) || new FileInfo(path).Length != size) return false;
            using (var file = File.OpenRead(path))
            using (var hash = SHA256.Create()) return Hex(hash.ComputeHash(file)) == sha256;
        }

        static string Hex(byte[] b)
        {
            var s = new StringBuilder(b.Length * 2);
            foreach (byte x in b) s.Append(x.ToString("x2"));
            return s.ToString();
        }
    }
}
