#!/usr/bin/env python3
"""Limits the heavy commands on this Mac, whatever folder or agent asks for them.

    Tools/heavy.py sim   <command...>    rules tests and compiles: two at a time, two threads each, lowered priority;
                                         a third while nobody plays and the Mac has processors to spare
    Tools/heavy.py unity <command...>    Unity runs: alone, lowered priority, and only while nobody plays the game

On 20 December 2026 five agents' tests ran at once (31 busy threads on 10 cores) while the owner played; the screen
froze for 40 s and the Mac had to be forced off. Two rules runs are four threads at most. The locks are the kernel's, so they free themselves if their holder dies.
"""
import fcntl, os, subprocess, sys, time

kind, command = sys.argv[1], sys.argv[2:]
if os.environ.get("AOV_HEAVY") == "1":  # already inside the slot
    sys.exit(subprocess.call(command))
folder = os.path.expanduser("~/.cache/age-of-villages")
os.makedirs(folder, exist_ok=True)
locks = [open(os.path.join(folder, name), "a") for name in ("heavy.lock", "heavy2.lock", "heavy3.lock")]


def take(which):
    try:
        fcntl.flock(which, fcntl.LOCK_EX | fcntl.LOCK_NB)
        return True
    except BlockingIOError:
        return False


def release():
    for one in locks:
        fcntl.flock(one, fcntl.LOCK_UN)


def playing():
    """The installed game runs, or somebody has the Unity editor open (a test run is always -batchmode)."""
    def ps(column):
        return subprocess.run(["ps", "-axo", column + "="], capture_output=True, text=True, errors="replace").stdout.splitlines()
    # By program path, not command line: a script that merely mentions the app must not count as the game.
    if any(p.startswith("/Applications/Age of Villages.app/") for p in ps("comm")):
        return True
    return any(c.startswith("/Applications/Unity/Hub/Editor/") and "/Unity.app/Contents/MacOS/Unity " in c + " "
               and "-batchmode" not in c.lower() for c in ps("command"))


def unity_runs():
    """A Unity run is going (an older copy of this script does not hold the third lane for it)."""
    out = subprocess.run(["ps", "-axo", "command="], capture_output=True, text=True, errors="replace").stdout
    return any("/Unity.app/Contents/MacOS/Unity -batchmode" in c and "heavy.py" not in c and "timeout " not in c for c in out.splitlines())


said = ""
while True:
    reason = ""
    if os.getloadavg()[0] >= 3 * (os.cpu_count() or 8):
        reason = "the Mac is busy"
    elif kind == "unity" and playing():
        reason = "the game is being played"
    elif kind == "unity":
        # Unity takes every lane: it holds the first while the others empty, so a stream of small jobs cannot starve it.
        if take(locks[0]):
            fcntl.flock(locks[1], fcntl.LOCK_EX)
            fcntl.flock(locks[2], fcntl.LOCK_EX)
            if not playing():
                break
            release()
        reason = "other tests are running"
    elif take(locks[0]) or take(locks[1]):
        break
    elif os.getloadavg()[0] < 0.7 * (os.cpu_count() or 8) and not playing() and not unity_runs() and take(locks[2]):
        break
    else:
        reason = "other tests are running"
    if reason != said:
        print("waiting: " + reason, file=sys.stderr, flush=True)
        said = reason
    time.sleep(3 if reason == "other tests are running" else 20)

env = dict(os.environ, AOV_HEAVY="1")
if kind == "sim":
    env.update(DOTNET_PROCESSOR_COUNT="2", MSBUILDDISABLENODEREUSE="1")
# Never taskpolicy -b: on a busy Mac it got 4 minutes of processor time in 37 and blocked the whole queue.
command = ["nice", "-n", "10"] + command
sys.exit(subprocess.call(command, env=env))
