# Running a release on other machines

`.github/workflows/other-machines.yml` (Actions > Other machines > Run workflow) takes two published versions. On fresh
GitHub machines with Windows, Linux and macOS it

1. downloads the newer one, checks its size and sha256, and plays it: title, minute 2 and minute 6 of a bot match on Low,
   then saves that match, plays on for a minute and loads it. It fails when that was not the core game (0.4.0 and older
   still played the old one here) or when the loaded match is not the saved one (`played.sh`);
2. plays it once more with next to nothing to draw, to minute 14 (`processor`; Windows and Linux only);
3. starts the older one, lets it find the newer one, and installs it both ways: by closing the window and by
   "Restart to update"; then looks at the version, the save, a setting made in the older one, and copies that must not
   be touched (a read-only place, a folder with other files);
4. runs the updater's own tests there, with the helper script of the checked-out code on the two real releases;
5. runs the tests of the LAN wire over real sockets, and plays the pinned matches: a LAN match sends orders only, so a Mac
   and a Windows PC must calculate the same.

`bash Tools/lan-trial.sh <built game> <new folder>` plays a LAN match between three copies of the game on one machine (Mac or
Linux). Two real computers, and the questions their systems ask about the network, still need two people.

Each machine leaves an artifact with `summary.txt` (read this first), pictures, the game's logs, `perf.txt` and
`problems.txt`. The scripts are in `Tools/other-machines`; they write into the game's save folder, so they refuse to run
anywhere but on GitHub's machines.

## Trying a version before everybody gets it

1. `Tools/build-release.sh 0.5.0`, then `Tools/publish-playtest.sh 0.5.0 --pre --yes`: a pre-release, on both pages.
2. Run the workflow with version 0.5.0. It sees that this is not the newest release, so instead of the update it checks
   that the copy everybody has leaves the pre-release alone. The swap itself is still tried, by the updater's own tests.
3. All three `summary.txt` end with `done, bad=0`: `Tools/publish-playtest.sh 0.5.0 --newest --yes` gives the same files to
   everybody. Something is wrong: fix it and take the next number; nobody got this one.

Why no installed copy takes a pre-release: every version with an updater (0.3.0 and later) asks only GitHub's
`releases/latest`, which leaves pre-releases out, and refuses one if it were named there (`ReleaseFeed.cs`: `release.prerelease`).

## What it shows, and what not

- **Graphics:** the Windows and Linux machines have no graphics card. Windows draws with Microsoft's WARP, Linux with
  Mesa's llvmpipe. Pictures and shaders can be judged; frame rate cannot. Drivers by NVIDIA, AMD and Intel are never touched.
- **Direct3D 12:** Unity keeps processors with four threads or fewer on Direct3D 11, so `d3d12` asks for 12 by hand.
- **Vulkan on Linux:** Unity refuses a software Vulkan device ("Vulkan detection: 0") and takes OpenGL. Untested.
- **Processor:** `cpuMain` is only fair in the `processor` run; in the others the drawing takes all four threads.
  Machines differ from run to run: `summary.txt` names the processor.
- **Sound:** these machines have none.
- **"Could not look for updates: 403":** GitHub answers 60 questions an hour for one address, and the machines share
  theirs. The scripts wait up to five minutes for an answer first (`fetch.sh newest`); after that, start the job again.
- **macOS translocation** (an app opened straight from a download runs from a random read-only place) did not happen here,
  although the app was marked as downloaded. Only the unit test covers it.

## Found with it

- **Windows, 0.3.0 and 0.3.1:** the updater moved the new copy out of `AppData\LocalLow`, and Windows' "low integrity" mark
  went with it. SmartScreen then stops the updated game at a double click, and once started it has too few rights to keep
  settings or update again. Only copies on the same disk as the user's profile. Fixed in the updater, but **the updater
  that installs a version is the old one**: people on Windows with 0.3.0 or 0.3.1 should download the next version by hand.
