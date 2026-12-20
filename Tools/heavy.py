#!/usr/bin/env python3
"""Runs one heavy command at a time on this Mac, whatever folder or agent asks for it.

    Tools/heavy.py sim   <command...>    rules tests and compiles: two threads, lowered priority
    Tools/heavy.py unity <command...>    Unity runs: lowered priority, and only while nobody plays the game

On 20 December 2026 five agents' tests ran at once (31 busy threads on 10 cores) while the owner played; the screen
froze for 40 s and the Mac had to be forced off. The lock is the kernel's, so it frees itself if its holder dies.
"""
import fcntl, os, subprocess, sys, time

kind, command = sys.argv[1], sys.argv[2:]
if os.environ.get("AOV_HEAVY") == "1":  # already inside the slot
    sys.exit(subprocess.call(command))
folder = os.path.expanduser("~/.cache/age-of-villages")
os.makedirs(folder, exist_ok=True)
lock = open(os.path.join(folder, "heavy.lock"), "a")


def playing():
    """The installed game runs, or somebody has the Unity editor open (a test run is always -batchmode)."""
    def ps(column):
        return subprocess.run(["ps", "-axo", column + "="], capture_output=True, text=True, errors="replace").stdout.splitlines()
    # By program path, not command line: a script that merely mentions the app must not count as the game.
    if any(p.startswith("/Applications/Age of Villages.app/") for p in ps("comm")):
        return True
    return any(c.startswith("/Applications/Unity/Hub/Editor/") and "/Unity.app/Contents/MacOS/Unity " in c + " "
               and "-batchmode" not in c.lower() for c in ps("command"))


while True:
    fcntl.flock(lock, fcntl.LOCK_EX)
    calm = os.getloadavg()[0] < 3 * (os.cpu_count() or 8)
    if calm and not (kind == "unity" and playing()):
        break
    fcntl.flock(lock, fcntl.LOCK_UN)
    print("waiting: " + ("the game is being played" if calm else "the Mac is busy"), file=sys.stderr, flush=True)
    time.sleep(20)

env = dict(os.environ, AOV_HEAVY="1")
if kind == "sim":
    env.update(DOTNET_PROCESSOR_COUNT="2", MSBUILDDISABLENODEREUSE="1")
# Never taskpolicy -b: on a busy Mac it got 4 minutes of processor time in 37 and blocked the whole queue.
command = ["nice", "-n", "10"] + command
sys.exit(subprocess.call(command, env=env))
