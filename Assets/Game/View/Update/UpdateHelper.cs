using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;

namespace AgeOfVillages.View.Updates
{
    /// <summary>
    /// The little script that swaps the game's folder after the game has closed: a program cannot replace itself while it
    /// runs. It waits for the game, puts the new copy beside the old one, renames the old aside and the new into place,
    /// starts the game again if asked, and renames everything back if a step fails. The old copy then moves to the update
    /// folder as the one previous copy. Paths are written into the script as quoted text, never put on a command line.
    /// </summary>
    public sealed class UpdateHelper
    {
        public const string ResultName = "result.txt", LogName = "helper.log", PreviousName = "previous";

        public GameVersion Version;
        public GameSystem System;
        /// <summary>The running game's folder or app; the unpacked new one; the updater's own folder. All absolute.</summary>
        public string Game, Fresh, Work;
        public int Pid;
        public bool Restart;
        public int WaitSeconds = 120;

        public string ScriptName { get { return "helper-" + Pid.ToString(CultureInfo.InvariantCulture) + (System == GameSystem.Windows ? ".ps1" : ".sh"); } }
        public string StartedName { get { return "started-" + Pid.ToString(CultureInfo.InvariantCulture); } }

        // ---------------- Quoting ----------------

        /// <summary>Text as one word for sh: nothing inside single quotes is special but the quote itself.</summary>
        public static string ForShell(string s) { Plain(s); return "'" + s.Replace("'", "'\\''") + "'"; }

        /// <summary>Text as a PowerShell literal. PowerShell also takes the curly quotes for single quotes; doubling keeps each one.</summary>
        public static string ForPowerShell(string s)
        {
            Plain(s);
            var b = new StringBuilder("'");
            foreach (char c in s)
            {
                b.Append(c);
                if (c == '\'' || c == '\u2018' || c == '\u2019' || c == '\u201A' || c == '\u201B') b.Append(c);
            }
            return b.Append('\'').ToString();
        }

        static void Plain(string s)
        {
            if (string.IsNullOrEmpty(s)) throw new ArgumentException("an empty path");
            foreach (char c in s) if (c < ' ' || c == 127) throw new ArgumentException("a path with a control character");
        }

        static string Full(string path)
        {
            string p = Path.IsPathRooted(path ?? "") ? Path.GetFullPath(path).TrimEnd('/', '\\') : "";
            if (p.Length < 2 || Path.GetDirectoryName(p) == null) throw new ArgumentException("not a usable folder: " + path);
            return p;
        }

        // ---------------- The scripts ----------------

        public string Script()
        {
            string game = Full(Game), fresh = Full(Fresh), work = Full(Work);
            if (!fresh.StartsWith(work + Path.DirectorySeparatorChar, StringComparison.Ordinal)) throw new ArgumentException("the new copy is not in the update folder");
            if ((work + Path.DirectorySeparatorChar).StartsWith(game + Path.DirectorySeparatorChar, StringComparison.Ordinal)) throw new ArgumentException("the update folder is inside the game");
            bool windows = System == GameSystem.Windows;
            Func<string, string> q = windows ? (Func<string, string>)ForPowerShell : ForShell;
            string text = (windows ? PowerShell : Shell)
                .Replace("@PID@", Pid.ToString(CultureInfo.InvariantCulture))
                .Replace("@WAIT@", WaitSeconds.ToString(CultureInfo.InvariantCulture))
                .Replace("@RESTART@", Restart ? "1" : "0")
                .Replace("@SYSTEM@", System == GameSystem.Mac ? "mac" : "linux")
                .Replace("@VERSION@", Version.ToString())
                .Replace("@PROGRAM@", GameFolder.Program(System));
            // The paths last and in one pass, so that nothing inside a path is taken for a mark.
            var b = new StringBuilder();
            for (int at = 0; ;)
            {
                int i = text.IndexOf("@PATH_", at, StringComparison.Ordinal);
                if (i < 0) { b.Append(text, at, text.Length - at); break; }
                int end = text.IndexOf('@', i + 1);
                string which = text.Substring(i + 6, end - i - 6);
                b.Append(text, at, i - at).Append(q(which == "GAME" ? game : which == "FRESH" ? fresh : which == "WORK" ? work : Path.GetDirectoryName(game)));
                at = end + 1;
            }
            return b.ToString().Replace("\r\n", "\n").Replace("\n", windows ? "\r\n" : "\n");
        }

        const string Shell = @"#!/bin/sh
# Age of Villages: puts a downloaded update in place once the game has closed.
trap '' HUP
game=@PATH_GAME@
fresh=@PATH_FRESH@
work=@PATH_WORK@
beside=@PATH_PARENT@
version='@VERSION@'
system='@SYSTEM@'
program='@PROGRAM@'
pid=@PID@
restart=@RESTART@
wait=@WAIT@
next=""$beside/.AgeOfVillages-update-new""
last=""$beside/.AgeOfVillages-update-old""

cd ""$work"" || exit 1
exec >>helper.log 2>&1 </dev/null

say() { echo ""$(date '+%Y-%m-%d %H:%M:%S') $version: $*""; }
there() { [ -e ""$1"" ] || [ -L ""$1"" ]; }
# A rename into an existing folder would put it inside; only ever move to a free name.
to() { if there ""$2""; then say ""in the way: $2""; return 1; fi; mv ""$1"" ""$2""; }
start() {
  if [ ""$system"" = mac ]; then /usr/bin/open ""$game""; return; fi
  ( cd ""$game"" && exec ""./$program"" >/dev/null 2>&1 ) &
  child=$!
  sleep 3
  kill -0 ""$child"" 2>/dev/null && return 0
  wait ""$child""
}
failed() { say ""failed: $1""; echo ""failed $version $1"" >result.txt; }
again() { if [ ""$restart"" = 1 ]; then start || say 'the old copy did not start'; fi; }
running() {
  if [ ""$system"" = mac ]; then
    LC_ALL=en_US.UTF-8 /bin/ps -axww -o comm= | grep -F -- ""$game/Contents/MacOS/"" >/dev/null; return
  fi
  for p in /proc/[0-9]*/exe; do
    [ ""$(readlink ""$p"" 2>/dev/null)"" = ""$game/$program"" ] && return 0
  done
  return 1
}

# One helper at a time.
if ! mkdir helper.lock 2>/dev/null; then
  other=$(cat helper.lock/pid 2>/dev/null)
  if [ -n ""$other"" ] && kill -0 ""$other"" 2>/dev/null; then say 'another update is under way'; exit 0; fi
fi
echo $$ >helper.lock/pid
trap 'rm -rf ""$work/helper.lock"" ""$work/started-$pid""' EXIT
: >""started-$pid""

i=0
while kill -0 ""$pid"" 2>/dev/null; do
  i=$((i + 1))
  if [ ""$i"" -gt $((wait * 5)) ]; then failed 'the game did not close'; exit 1; fi
  sleep 0.2
done
if running; then say 'another copy of the game is open: left for next time'; exit 0; fi

if [ ! -d ""$game"" ] || [ -L ""$game"" ]; then failed 'the game is no longer where it was'; exit 1; fi
if [ ! -d ""$fresh"" ] || [ -L ""$fresh"" ]; then failed 'the new copy is gone'; again; exit 1; fi
rm -rf ""$next"" ""$last""

# 1: the new copy beside the old (this may copy between disks; the old one is untouched).
if ! to ""$fresh"" ""$next""; then rm -rf ""$next""; failed 'the new copy could not be put beside the game'; again; exit 1; fi
if [ ""$system"" = mac ]; then
  [ -f ""$next/Contents/Info.plist"" ]; whole=$?
else
  chmod u+x ""$next/$program"" && [ -x ""$next/$program"" ]; whole=$?
fi
if [ ""$whole"" != 0 ]; then rm -rf ""$next""; failed 'the new copy is not whole'; again; exit 1; fi

# The copy can take a while: the game may have been started again meanwhile.
if running; then to ""$next"" ""$fresh"" || rm -rf ""$next""; say 'another copy of the game is open: left for next time'; exit 0; fi

# 2 and 3: two renames in one folder.
if ! to ""$game"" ""$last""; then rm -rf ""$next""; failed 'the old copy could not be moved aside'; again; exit 1; fi
if ! to ""$next"" ""$game""; then
  if to ""$last"" ""$game""; then failed 'the new copy could not be moved in'; else failed ""the old copy is at $last""; exit 1; fi
  rm -rf ""$next""; again; exit 1
fi

if [ ""$restart"" = 1 ] && ! start; then
  if to ""$game"" ""$next"" && to ""$last"" ""$game""; then rm -rf ""$next""; failed 'the new copy did not start'; again
  else failed ""the new copy did not start; the old copy is at $last""; fi
  exit 1
fi

rm -rf previous result.txt
if mkdir previous && mv ""$last"" previous/game; then :; else rm -rf previous; say ""the previous copy stays at $last""; fi
say 'installed'
exit 0
";

        const string PowerShell = @"# Age of Villages: puts a downloaded update in place once the game has closed.
$ErrorActionPreference = 'Stop'
$game = @PATH_GAME@
$fresh = @PATH_FRESH@
$work = @PATH_WORK@
$beside = @PATH_PARENT@
$version = '@VERSION@'
$program = '@PROGRAM@'
$gamePid = @PID@
$restart = @RESTART@
$wait = @WAIT@
$next = [IO.Path]::Combine($beside, '.AgeOfVillages-update-new')
$last = [IO.Path]::Combine($beside, '.AgeOfVillages-update-old')
$exe = [IO.Path]::Combine($game, $program)
$started = [IO.Path]::Combine($work, ""started-$gamePid"")
$result = [IO.Path]::Combine($work, 'result.txt')
$utf8 = New-Object Text.UTF8Encoding($false)

function Say($text) {
  try { [IO.File]::AppendAllText([IO.Path]::Combine($work, 'helper.log'), (Get-Date -Format 'yyyy-MM-dd HH:mm:ss') + "" ${version}: $text`r`n"", $utf8) } catch { }
}
function Failed($why) { Say ""failed: $why""; try { [IO.File]::WriteAllText($result, ""failed $version $why"", $utf8) } catch { } }
function Gone($path) { if ([IO.Directory]::Exists($path)) { Remove-Item -LiteralPath $path -Recurse -Force } }
# A rename; a virus scanner or the closing game may hold a file for a moment, so it is tried for ten seconds.
function Rename-To($from, $to) {
  for ($i = 1; ; $i++) {
    try { [IO.Directory]::Move($from, $to); return } catch { if ($i -ge 20) { throw }; Start-Sleep -Milliseconds 500 }
  }
}
function Open-Copy {
  foreach ($p in [Diagnostics.Process]::GetProcessesByName([IO.Path]::GetFileNameWithoutExtension($program))) {
    try { if ($p.MainModule.FileName -eq $exe) { return $true } } catch { }
  }
  return $false
}
function Start-Game {
  $info = New-Object Diagnostics.ProcessStartInfo
  $info.FileName = $exe
  $info.WorkingDirectory = $game
  $info.UseShellExecute = $true
  $p = [Diagnostics.Process]::Start($info)
  if ($p -and $p.WaitForExit(3000) -and $p.ExitCode -ne 0) { throw ""the game ended at once ($($p.ExitCode))"" }
}
function Again { if ($restart -eq 1) { try { Start-Game } catch { Say ""the old copy did not start: $_"" } } }

$one = New-Object Threading.Mutex($false, 'AgeOfVillagesUpdate')
$mine = $false
try { $mine = $one.WaitOne(0) } catch [Threading.AbandonedMutexException] { $mine = $true }
if (-not $mine) { Say 'another update is under way'; exit 0 }
try {
  [IO.File]::WriteAllText($started, '')
  $running = $null
  try { $running = [Diagnostics.Process]::GetProcessById($gamePid) } catch { }
  if ($running -and -not $running.WaitForExit($wait * 1000)) { Failed 'the game did not close'; exit 1 }
  if (Open-Copy) { Say 'another copy of the game is open: left for next time'; exit 0 }

  if (-not [IO.Directory]::Exists($game)) { Failed 'the game is no longer where it was'; exit 1 }
  if (-not [IO.Directory]::Exists($fresh)) { Failed 'the new copy is gone'; Again; exit 1 }

  # 1: the new copy beside the old, which is untouched. Copied, never moved: the update folder is in AppData\LocalLow,
  # whose files Windows trusts little, and moved files would keep that mark. A program with it runs with hardly any
  # rights: it cannot keep its settings or update itself again. Copies take the rights of the folder they come into.
  try {
    Gone $next
    Gone $last
    Copy-Item -LiteralPath $fresh -Destination $next -Recurse -Force
    if (-not [IO.File]::Exists([IO.Path]::Combine($next, $program))) { throw 'the new copy is not whole' }
  } catch {
    Failed ""the new copy could not be put beside the game: $_""
    try { Gone $next } catch { }
    Again; exit 1
  }

  # The copy can take a while: the game may have been started again meanwhile.
  if (Open-Copy) { Gone $next; Say 'another copy of the game is open: left for next time'; exit 0 }

  # 2 and 3: two renames in one folder.
  try { Rename-To $game $last } catch {
    Failed ""the old copy could not be moved aside: $_""
    try { Gone $next } catch { }
    Again; exit 1
  }
  try {
    Rename-To $next $game
    if ($restart -eq 1) { Start-Game }
  } catch {
    $why = ""$_""
    try {
      if ([IO.Directory]::Exists($game)) { Rename-To $game $next }
      Rename-To $last $game
      Failed ""the new copy did not work: $why""
      try { Gone $next } catch { }
      Again
    } catch { Failed ""the new copy did not work: $why; the old copy is at $last"" }
    exit 1
  }

  try {
    if ([IO.File]::Exists($result)) { [IO.File]::Delete($result) }
    try { Gone $fresh } catch { }
    $previous = [IO.Path]::Combine($work, 'previous')
    Gone $previous
    [void][IO.Directory]::CreateDirectory($previous)
    $keep = [IO.Path]::Combine($previous, 'game')
    if ([IO.Path]::GetPathRoot($last) -eq [IO.Path]::GetPathRoot($keep)) { Rename-To $last $keep }
    else { Copy-Item -LiteralPath $last -Destination $keep -Recurse -Force; Gone $last }
  } catch { Say ""the previous copy stays at ${last}: $_"" }
  Say 'installed'
} catch { Failed ""$_""; exit 1 }
finally {
  try { [IO.File]::Delete($started) } catch { }
  $one.ReleaseMutex()
}
";

        // ---------------- Starting it ----------------

        /// <summary>Writes the script into the update folder and starts it, apart from the game. It does nothing until the game has closed.</summary>
        public Process Launch()
        {
            string work = Full(Work), script = Path.Combine(work, ScriptName);
            // PowerShell 5 reads a file without the mark as the old Windows code page.
            File.WriteAllText(script, Script(), new UTF8Encoding(System == GameSystem.Windows));
            string started = Path.Combine(work, StartedName);
            if (File.Exists(started)) File.Delete(started);
            var info = System == GameSystem.Windows
                ? new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe"),
                    "-NoProfile -NonInteractive -ExecutionPolicy Bypass -File .\\" + ScriptName)
                : new ProcessStartInfo("/bin/sh", "./" + ScriptName);
            info.WorkingDirectory = work;
            info.UseShellExecute = false;
            info.CreateNoWindow = true;
            return Process.Start(info);
        }

        /// <summary>Whether the script is up and waiting (it may be barred from running: then nothing has changed).</summary>
        public bool Waiting { get { return File.Exists(Path.Combine(Work, StartedName)); } }
    }
}
