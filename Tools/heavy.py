#!/usr/bin/env python3
"""Runs one heavy command at a time on this Mac, whatever folder or agent asks for it.

    Tools/heavy.py sim   <command...>    rules tests and compiles: two threads, on the efficiency cores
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
    return subprocess.run(["pgrep", "-f", r"/Age of Villages\.app/Contents/MacOS/"], stdout=subprocess.DEVNULL).returncode == 0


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
    command = ["taskpolicy", "-b"] + command
else:  # never taskpolicy for Unity: it starves and hangs
    command = ["nice", "-n", "10"] + command
sys.exit(subprocess.call(command, env=env))
