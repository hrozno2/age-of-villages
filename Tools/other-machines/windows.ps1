# Runs a public release on a Windows machine without a graphics card (Direct3D's software device, WARP), then lets an
# older one update itself. Usage: windows.ps1 <version> <older version> <out folder>   See docs/OTHER-MACHINES.md.
# For throw-away machines only: it writes into the game's own save folder.
param([string]$Version, [string]$Older, [string]$Out)
$ErrorActionPreference = 'Continue'
if ($env:GITHUB_ACTIONS -ne 'true') { Write-Host 'only on a throw-away machine'; exit 2 }
New-Item -ItemType Directory -Force $Out | Out-Null
$Out = (Resolve-Path $Out).Path
$work = Join-Path $env:RUNNER_TEMP 'aov'; New-Item -ItemType Directory -Force $work | Out-Null
$own = Join-Path $env:USERPROFILE 'AppData\LocalLow\DefaultCompany\age of villages'
$script:bad = 0
Add-Type -AssemblyName System.Drawing, System.Windows.Forms
Add-Type @'
using System; using System.Diagnostics; using System.Runtime.InteropServices;
public static class Win {
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr w);
  [DllImport("user32.dll")] public static extern void mouse_event(uint f, uint x, uint y, uint d, UIntPtr e);
  [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr w, ref Point p);
  [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr w, out Rect r);
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  public struct Point { public int X, Y; } public struct Rect { public int L, T, R, B; }
  [DllImport("advapi32.dll", SetLastError = true)] static extern bool OpenProcessToken(IntPtr p, uint a, out IntPtr t);
  [DllImport("advapi32.dll", SetLastError = true)] static extern bool GetTokenInformation(IntPtr t, int c, IntPtr i, int n, out int got);
  // The process's integrity: 4096 low, 8192 medium, 12288 high.
  public static int Integrity(Process p) {
    IntPtr t; if (!OpenProcessToken(p.Handle, 8, out t)) return -1;
    int n; GetTokenInformation(t, 25, IntPtr.Zero, 0, out n); IntPtr b = Marshal.AllocHGlobal(n);
    if (!GetTokenInformation(t, 25, b, n, out n)) return -2;
    IntPtr sid = Marshal.ReadIntPtr(b); int count = Marshal.ReadByte(sid, 1); return Marshal.ReadInt32(sid, 8 + 4 * (count - 1));
  }
}
'@
[void][Win]::SetProcessDPIAware()
function Note($t) { $l = (Get-Date -Format HH:mm:ss) + " $t"; Write-Host $l; [IO.File]::AppendAllText("$Out\summary.txt", "$l`r`n") }
function Fail($t) { Note "FAILED: $t"; $script:bad = 1 }
function Finish {
  Get-ChildItem $Out -Recurse -Filter *.txt | Where-Object Name -notin 'summary.txt', 'folders.txt', 'problems.txt' | Select-String 'Exception|Crash|shader.*(not supported|error|missing)|Failed|ERROR' |
    ForEach-Object { "$($_.Path.Substring($Out.Length)):$($_.LineNumber): $($_.Line)" } | Select-Object -First 200 | Out-File -Encoding utf8 "$Out\problems.txt"
  Note "done, bad=$script:bad"
  exit $script:bad
}
function Shot($name) {
  try {
    $s = [Windows.Forms.Screen]::PrimaryScreen.Bounds; $b = New-Object Drawing.Bitmap $s.Width, $s.Height
    $g = [Drawing.Graphics]::FromImage($b); $g.CopyFromScreen(0, 0, 0, 0, $b.Size); $b.Save("$Out\$name.png"); $g.Dispose(); $b.Dispose()
  } catch { Note "no picture ${name}: $_" }
}
$cpu = Get-CimInstance Win32_Processor | Select-Object -First 1
Note "$((Get-CimInstance Win32_OperatingSystem).Caption), $env:NUMBER_OF_PROCESSORS threads, $($cpu.Name), screen $([Windows.Forms.Screen]::PrimaryScreen.Bounds), graphics: $((Get-CimInstance Win32_VideoController).Name -join ', ')"

function Shared($name) { & 'C:\Program Files\Git\bin\bash.exe' "$($PSScriptRoot -replace '\\','/')/$name" @args | Select-Object -Last 1 } # what linux.sh and mac.sh call too
function Fetch($v) { $z = Shared 'fetch.sh' $v windows ($work -replace '\\', '/'); if ($LASTEXITCODE) { Fail "no $v"; exit 1 }; "$z" }
function Put($zip, $to) { if (Test-Path -LiteralPath $to) { Remove-Item -LiteralPath $to -Recurse -Force }; Expand-Archive -LiteralPath $zip -DestinationPath $to }
function Stamp($at) { try { [IO.File]::ReadAllText("$at\AgeOfVillages_Data\StreamingAssets\release.txt").Trim() } catch { 'none' } }
function Size($w, $h) { @('-screen-fullscreen', '0', '-screen-width', "$w", '-screen-height', "$h") }
function Measure-Game($name, $most, $size, $more, $late = 6) {
  New-Item -ItemType Directory -Force "$Out\$name" | Out-Null
  $a = $size + @('-perfLog', "`"$Out\$name\perf.txt`"", '-perfPhases', 'title,early,late,load', '-perfSeconds', '10', '-perfLateMinute', "$late", '-perfGraphics', 'Low', '-logFile', "`"$Out\$name\player.txt`"") + $more
  $p = Start-Process "$work\new\AgeOfVillages.exe" -ArgumentList $a -WorkingDirectory "$work\new" -PassThru; $null = $p.Handle
  if (-not $p.WaitForExit($most * 1000)) { Shot "$name-stuck"; $p.Kill(); $p.WaitForExit(); $code = 'stopped' } else { $code = $p.ExitCode }
  $said = Shared 'played.sh' ("$Out\$name\perf.txt" -replace '\\', '/')
  if ($LASTEXITCODE -eq 0 -and $code -eq 0) { Note "${name}: $said"; return $true }
  Note "${name}: exit $code, $said"; return $false
}

$new = Fetch $Version; Put $new "$work\new"
if (-not (Measure-Game 'plain' 300 (Size 1024 700) @())) { Fail "$Version did not play the core game" }
# Unity itself keeps processors with four threads or fewer on Direct3D 11; this one asks for 12.
[void](Measure-Game 'd3d12' 300 (Size 1024 700) @('-force-d3d12'))
# Next to nothing to draw, so that the software graphics leave the processor to the game: these are the numbers to read.
[void](Measure-Game 'processor' 300 (Size 320 180) @('-perfRender', 'scale=0.25,shadowRes=256') 14)
New-Item -ItemType Directory -Force "$Out\batch" | Out-Null
$p = Start-Process "$work\new\AgeOfVillages.exe" -ArgumentList '-batchmode', '-nographics', '-logFile', "`"$Out\batch\player.txt`"" -PassThru; $null = $p.Handle
if ($p.WaitForExit(20000)) { Note "batch: ended with $($p.ExitCode)" } else { Note 'batch: still running after 20 s, as it should'; $p.Kill() }

# ---------------- The older one updates itself ----------------
$newest = Shared 'fetch.sh' newest
if ($LASTEXITCODE) { Fail 'GitHub does not say which version is the newest, so no copy can update itself now: start this job again'; Finish }
if ($newest -ne $Version) { $Older = $newest } # a pre-release: the copy that everybody has must leave it alone
$old = Fetch $Older
# Where most players would have it: their own folder, on the disk the updater works on.
$game = "$env:USERPROFILE\Games\Age of Villages"
New-Item -ItemType Directory -Force "$own\saves" | Out-Null
$save = "$own\saves\quicksave.sav"
$found = Get-ChildItem $Out -Recurse -Filter *.sav | Select-Object -First 1
if ($found) { Copy-Item -LiteralPath $found.FullName $save } else { Set-Content -LiteralPath $save 'not a real save' }
$before = (Get-FileHash -LiteralPath $save).Hash
function Begin-Game($name) {
  # Started directly, not through the shell, which may stop to ask (see the double click below).
  $info = New-Object Diagnostics.ProcessStartInfo "$game\AgeOfVillages.exe", (((Size 960 600) -join ' ') + " -logFile `"$Out\$name.txt`"")
  $info.UseShellExecute = $false; $info.WorkingDirectory = $game
  $p = [Diagnostics.Process]::Start($info)
  $null = $p.Handle
  for ($i = 0; $i -lt 120 -and -not $p.HasExited; $i++) { if ((Test-Path "$Out\$name.txt") -and (Select-String -LiteralPath "$Out\$name.txt" -SimpleMatch 'Updater:' -Quiet)) { break }; Start-Sleep 1 }
  Start-Sleep 4; Shot $name
  Note "${name}: integrity $([Win]::Integrity($p))"
  Select-String -LiteralPath "$Out\$name.txt" -SimpleMatch 'Updater:' | ForEach-Object { Note $_.Line }
  $p.Refresh()
  $p
}
function Installed($name) {
  for ($i = 0; $i -lt 60; $i++) { if ((Test-Path "$own\updates\helper.log") -and (Select-String -LiteralPath "$own\updates\helper.log" 'installed|failed' -Quiet)) { break }; Start-Sleep 1 }
  Start-Sleep 1
  if (Test-Path "$own\updates\helper.log") { Copy-Item "$own\updates\helper.log" "$Out\$name-helper.txt"; Get-Content "$own\updates\helper.log" | ForEach-Object { Note $_ } } else { Note 'no helper log' }
}

if ($newest -ne $Version) {
  Note "--- $Version is a pre-release: $Older, which everybody has, must leave it alone"
  Put $old $game; $p = Begin-Game 'prerelease'; [void]$p.CloseMainWindow(); if (-not $p.WaitForExit(30000)) { $p.Kill(); $p.WaitForExit() }; Installed 'prerelease'
  if (-not (Select-String -LiteralPath "$Out\prerelease.txt" -SimpleMatch 'no update: ' -Quiet)) { Fail "$Older did not say that there is no update for it (after a 403: start this job again)" }
  Note "stays: $(Stamp $game)"; if ((Stamp $game) -ne "Age of Villages $Older") { Fail "$Older took the pre-release" }
  Finish
}
Note "--- $Older, closed by its window"
Put $old $game; $p = Begin-Game 'update-close'
if (-not (Select-String -LiteralPath "$Out\update-close.txt" -SimpleMatch 'is ready' -Quiet)) { Fail "$Older found no update" }
[void]$p.CloseMainWindow()
if (-not $p.WaitForExit(30000)) { Fail 'the window did not close'; $p.Kill() }
Installed 'update-close'
Note "after closing: $(Stamp $game)"
if ((Stamp $game) -ne "Age of Villages $Version") { Fail 'not updated when closed' }
foreach ($one in $game, "$game\AgeOfVillages.exe", $own) { & icacls $one 2>&1 | Out-File -Append -Encoding utf8 "$Out\rights-after-update.txt" }
# As a player would: a double click. Windows asks first when it trusts the file little.
& explorer.exe "$game\AgeOfVillages.exe"; Start-Sleep 12; Shot 'update-double-click'
$p = Get-Process AgeOfVillages -ErrorAction SilentlyContinue | Select-Object -First 1
if ($p) { Note "double click: runs, integrity $([Win]::Integrity($p))"; $p.Kill(); $p.WaitForExit() } else { Note 'double click: it does not run (see the picture)' }
$p = Begin-Game 'update-second-start'   # what the updated copy says, and with which rights it runs
if ([Win]::Integrity($p) -lt 8192) {
  # The updater in 0.3.0 and 0.3.1 did this (UpdateHelper, step 1); no later one may.
  if ([version]$Older -le [version]'0.3.1') { Note 'the updated copy runs with hardly any rights: known of updates made by 0.3.0 and 0.3.1' } else { Fail 'the updated copy runs with hardly any rights' }
}
$p.Kill(); $p.WaitForExit()

Note "--- $Older, 'Restart to update', from another disk and a folder with other letters"
$game = "$work\Hry a jin$([char]0xE9)\Age of Villages"
Remove-Item "$own\updates\helper.log" -ErrorAction SilentlyContinue
Put $old $game; $p = Begin-Game 'update-press'
$c = New-Object Win+Point; [void][Win]::ClientToScreen($p.MainWindowHandle, [ref]$c)
$r = New-Object Win+Rect; [void][Win]::GetClientRect($p.MainWindowHandle, [ref]$r)
$x = 147; $y = 573
Note "window at $($c.X),$($c.Y) size $($r.R)x$($r.B)"
[void][Win]::SetForegroundWindow($p.MainWindowHandle); Start-Sleep 1
[void][Win]::SetCursorPos($c.X + $x, $c.Y + $y); Start-Sleep 1
[Win]::mouse_event(2, 0, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 150; [Win]::mouse_event(4, 0, 0, 0, [UIntPtr]::Zero)
Start-Sleep 2; Shot 'update-pressed'
if ($p.WaitForExit(30000)) {
  Installed 'update-press'; Start-Sleep 15; Shot 'update-restarted'
  Note "after the button: $(Stamp $game)"
  if ((Stamp $game) -ne "Age of Villages $Version") { Fail 'not updated by the button' }
  $again = Get-Process AgeOfVillages -ErrorAction SilentlyContinue | Select-Object -First 1
  if ($again) { Note "running again: $($again.Path), integrity $([Win]::Integrity($again))"; $again.Kill(); $again.WaitForExit() } else { Fail 'it did not start again' }
  Copy-Item "$own\Player.log" "$Out\update-restarted.txt" -ErrorAction SilentlyContinue
} else { Fail 'the button did not close the game'; $p.Kill(); $p.WaitForExit() }
Get-ChildItem -Recurse -Depth 2 -LiteralPath $own, $game | ForEach-Object { "$($_.FullName) $($_.Length)" } | Out-File -Encoding utf8 "$Out\folders.txt"
if ((Get-FileHash -LiteralPath $save).Hash -eq $before) { Note 'the save is as it was' } else { Fail 'the save changed' }
# Windows ignores capitals, so "Age of Villages" after 0.4.0 must be the same folder and the same settings as "age of villages".
$places = @(Get-ChildItem (Split-Path $own)) + @(Get-ChildItem HKCU:\Software\DefaultCompany)
if ($places.Count -eq 2) { Note 'one folder and one place for the settings' } else { Fail "the player's things are in more than one place: $($places.PSChildName -join ', ')" }
$about = (Get-Item "$work\new\AgeOfVillages.exe").VersionInfo
Note "details of the program: $($about.FileDescription), $($about.CompanyName), $($about.ProductVersion)"

Note "--- $Older, among other files"
Put $old $game; Set-Content -LiteralPath "$game\letter.txt" 'mine'
$p = Begin-Game 'update-mixed'; $p.Kill(); $p.WaitForExit()
Note "stays: $(Stamp $game), letter: $(Get-Content -LiteralPath "$game\letter.txt")"
if ((Stamp $game) -ne "Age of Villages $Older" -or (Get-Content -LiteralPath "$game\letter.txt") -ne 'mine') { Fail 'changed among other files' }

Finish
