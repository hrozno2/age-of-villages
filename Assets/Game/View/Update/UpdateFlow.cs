using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace AgeOfVillages.View.Updates
{
    public enum UpdateStep { Quiet, Offered, Blocked, Downloading, Unpacking, Ready, Restarting, Failed }

    /// <summary>What the menu shows: one line, and the one thing the player can press (or none).</summary>
    public sealed class UpdateStatus
    {
        public UpdateStep Step;
        public string Version = "", Newer = "";
        public int Percent;
        public GameFolder.Problem Problem;
        public GameSystem System;

        public string Line
        {
            get
            {
                switch (Step)
                {
                    case UpdateStep.Offered: return Newer + " is out (you have " + Version + ")";
                    case UpdateStep.Blocked:
                        string now = Newer + " is out. ";
                        if (Problem == GameFolder.Problem.Mixed && System != GameSystem.Mac) return now + "Put the game in a folder of its own to get updates";
                        if (System == GameSystem.Mac) return now + "Move the game to Applications to get updates";
                        return now + "Download it into a folder of your own"; // moving would not help a Windows copy updated by 0.3.0 or 0.3.1 (UpdateHelper, step 1)
                    case UpdateStep.Downloading: return "Downloading " + Newer + "… " + Percent.ToString(CultureInfo.InvariantCulture) + "%";
                    case UpdateStep.Unpacking: return "Unpacking " + Newer + "…";
                    case UpdateStep.Ready: return Newer + " is ready:";
                    case UpdateStep.Restarting: return "Restarting into " + Newer + "…";
                    case UpdateStep.Failed: return "Could not update";
                    default: return "Version " + Version;
                }
            }
        }

        /// <summary>The button's words, or null for no button.</summary>
        public string Action
        {
            get
            {
                if (Step == UpdateStep.Ready) return "Restart to update";
                return Step == UpdateStep.Offered || Step == UpdateStep.Blocked || Step == UpdateStep.Failed ? "Open the download page" : null;
            }
        }
    }

    /// <summary>
    /// One round of looking for an update, off the main thread and without a Unity call: ask, download, check, unpack,
    /// and stand ready. Nothing of the installed game changes here; that is <see cref="UpdateHelper"/>'s, after the game
    /// has closed. Being offline, or turned away by GitHub, is not an error: the line just shows the version.
    /// </summary>
    public sealed class UpdateFlow
    {
        public readonly GameVersion Current;
        public readonly GameSystem System;
        /// <summary>The running copy's folder, and the updater's own.</summary>
        public readonly string Game, Work;
        readonly int pid = Process.GetCurrentProcess().Id;

        /// <summary>The release as GitHub describes it (Unity's JSON reader in the game).</summary>
        public Func<string, ReleaseInfo> Read;
        public Action<string> Log = _ => { };
        // Where to ask, replaced in tests by a server on this machine.
        public Uri Feed = new Uri(ReleaseFeed.Latest);
        public Func<Uri, bool> FeedAllowed = ReleaseFeed.FeedHost, DownloadAllowed = ReleaseFeed.DownloadHost;
        public Func<UpdateOffer, Uri> AddressOf = o => o.Url;
        public string Repository = ReleaseFeed.Repository;

        volatile UpdateStatus status;
        UpdateOffer ready;
        string fresh;

        public UpdateFlow(GameVersion current, GameSystem system, string game, string work)
        {
            Current = current; System = system; Game = game; Work = work;
            status = new UpdateStatus { Version = current.ToString(), System = system };
        }

        public UpdateStatus Status { get { return status; } }

        void Show(UpdateStep step, string newer, int percent = 0, GameFolder.Problem problem = GameFolder.Problem.None)
        {
            status = new UpdateStatus { Step = step, Version = Current.ToString(), Newer = newer ?? "", Percent = percent, Problem = problem, System = System };
        }

        /// <summary>Looks for a newer release; with <paramref name="take"/> also downloads and unpacks it.</summary>
        public async Task Run(bool take, CancellationToken stop)
        {
            string newer = null;
            try
            {
                ready = null;
                Show(UpdateStep.Quiet, null);
                string failedLast = null;
                if (take) { Directory.CreateDirectory(Work); Tidy(); failedLast = TakeFailure(); }
                using (var wire = new UpdateWire())
                {
                    var release = Read(await wire.ReadText(Feed, FeedAllowed, 1 << 20, stop).ConfigureAwait(false));
                    var offer = ReleaseFeed.Choose(release, Current, System, out var found, out string why, Repository);
                    if (found == null) { Log("no update: " + why); return; }
                    newer = found.Value.ToString();
                    if (!take) { Show(UpdateStep.Offered, newer); return; }
                    if (offer == null) { Log("update " + newer + " cannot be used: " + why); Show(UpdateStep.Failed, newer); return; }
                    // Told once, and tried again the next time the game starts.
                    if (failedLast == newer) { Show(UpdateStep.Failed, newer); return; }
                    var problem = GameFolder.Check(Game, System, Current, out why);
                    if (problem != GameFolder.Problem.None) { Log("this copy cannot update itself: " + why); Show(UpdateStep.Blocked, newer, 0, problem); return; }

                    string zip = Path.Combine(Work, offer.FileName);
                    Show(UpdateStep.Downloading, newer);
                    if (!UpdateWire.Matches(zip, offer.Size, offer.Sha256))
                        await wire.Fetch(AddressOf(offer), DownloadAllowed, zip, offer.Size, offer.Sha256, got =>
                        {
                            int percent = (int)(got * 100 / offer.Size);
                            if (percent != status.Percent) Show(UpdateStep.Downloading, newer, percent);
                        }, stop).ConfigureAwait(false);
                    stop.ThrowIfCancellationRequested();
                    Show(UpdateStep.Unpacking, newer);
                    string folder = Path.Combine(Work, "fresh-" + pid.ToString(CultureInfo.InvariantCulture));
                    if (Directory.Exists(folder)) Directory.Delete(folder, true);
                    UpdateUnpack.Unpack(zip, folder, System);
                    fresh = GameFolder.Unpacked(folder, System, offer.Version);
                    stop.ThrowIfCancellationRequested();
                    ready = offer;
                    Show(UpdateStep.Ready, newer);
                    Log("update " + newer + " is ready");
                }
            }
            catch (OperationCanceledException) { Show(UpdateStep.Quiet, null); }
            catch (Exception e)
            {
                if (stop.IsCancellationRequested) { Show(UpdateStep.Quiet, null); return; }
                // Before anything newer was found this is only being offline (or rate limited): say nothing.
                Log((newer == null ? "could not look for updates: " : "could not update to " + newer + ": ") + e.Message);
                Show(newer == null ? UpdateStep.Quiet : UpdateStep.Failed, newer);
            }
        }

        // Clears what earlier runs left: their unpacked copies, scripts and half downloads, and downloads of versions no longer newer.
        void Tidy()
        {
            foreach (var one in Directory.GetFileSystemEntries(Work))
            {
                try
                {
                    string name = Path.GetFileName(one);
                    bool folder = name.StartsWith("fresh-", StringComparison.Ordinal), script = name.StartsWith("helper-", StringComparison.Ordinal) || name.StartsWith("started-", StringComparison.Ordinal);
                    if (folder || script)
                    {
                        string number = Path.GetFileNameWithoutExtension(name.Substring(name.IndexOf('-') + 1));
                        if (int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out int owner) && owner != pid && Alive(owner)) continue;
                        if (folder) Directory.Delete(one, true); else File.Delete(one);
                    }
                    else if (name.EndsWith(".part", StringComparison.Ordinal)) { if (DateTime.UtcNow - File.GetLastWriteTimeUtc(one) > TimeSpan.FromHours(1)) File.Delete(one); }
                    else if (name.StartsWith("AgeOfVillages-", StringComparison.Ordinal) && name.EndsWith(".zip", StringComparison.Ordinal))
                    {
                        if (!GameVersion.TryParse(name.Split('-')[1], out var v) || v.CompareTo(Current) <= 0) File.Delete(one);
                    }
                    else if (name == UpdateHelper.LogName && new FileInfo(one).Length > 200000) File.Delete(one);
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Log("could not tidy the update folder: " + e.Message); }
            }
        }

        static bool Alive(int id)
        {
            try { using (var p = Process.GetProcessById(id)) return !p.HasExited; }
            catch (Exception) { return false; }
        }

        // The version the last swap failed on, read once.
        string TakeFailure()
        {
            string path = Path.Combine(Work, UpdateHelper.ResultName);
            if (!File.Exists(path)) return null;
            string text = File.ReadAllText(path).Trim();
            File.Delete(path);
            Log("the last update: " + text);
            var words = text.Split(new[] { ' ' }, 3);
            return words.Length > 1 && words[0] == "failed" ? words[1] : null;
        }

        /// <summary>Starts the helper that swaps the copies once this process has ended; null when nothing is ready.</summary>
        public UpdateHelper Install(bool restart, out Process process)
        {
            process = null;
            var offer = ready;
            if (offer == null || status.Step != UpdateStep.Ready) return null;
            var helper = new UpdateHelper { Version = offer.Version, System = System, Game = Game, Fresh = fresh, Work = Work, Pid = pid, Restart = restart };
            process = helper.Launch();
            ready = null;
            return helper;
        }

        /// <summary>"Restart to update": true once the helper waits for the game to close. False changes nothing.</summary>
        public async Task<bool> PrepareRestart()
        {
            var offer = ready;
            if (offer == null) return false;
            string newer = offer.Version.ToString();
            try
            {
                var helper = Install(true, out var process);
                if (helper == null) return false;
                Show(UpdateStep.Restarting, newer);
                for (int i = 0; i < 100; i++)
                {
                    if (helper.Waiting) return true;
                    if (process.HasExited) break;
                    await Task.Delay(100).ConfigureAwait(false);
                }
                try { if (!process.HasExited) process.Kill(); } catch (Exception) { }
                Log("the update helper did not start");
            }
            catch (Exception e) { Log("the update helper did not start: " + e.Message); }
            Show(UpdateStep.Failed, newer);
            return false;
        }
    }
}
