#!/usr/bin/env python3
"""Limits the heavy commands on this Mac, whatever folder or agent asks for them.

    Tools/heavy.py sim   <command...>    rules tests and compiles: two at a time, two threads each, lowered priority;
                                         up to four while nobody plays and the Mac has processors to spare
                                         a compile (dotnet build, view-compile.sh) takes seconds, so compiles have a
                                         lane of their own, one at a time, and never wait for a long test
    Tools/heavy.py unity <command...>    Unity runs: two at a time, lowered priority, only while nobody plays the game;
                                         two rules runs may go on beside it

While ~/.cache/age-of-villages/go-easy exists (the owner uses the Mac), one job of any kind runs at a time.

First come, first served within each kind; folders named in ~/.cache/age-of-villages/first-in-queue go ahead, and a job
started with AOV_LAST=1 lets every other one of its kind go first (work that is nice to have).

On 20 December 2026 five agents' tests ran at once (31 busy threads on 10 cores) while the owner played; the screen
froze for 40 s and the Mac had to be forced off. Two rules runs are four threads at most. The locks are the kernel's, so they free themselves if their holder dies.
"""
import fcntl, glob, os, re, subprocess, sys, time

kind, command = sys.argv[1], sys.argv[2:]
if os.environ.get("AOV_HEAVY") == "1":  # already inside the slot
    sys.exit(subprocess.call(command))
if kind == "sim" and (" ".join(command).startswith("dotnet build ") or any(p.endswith("view-compile.sh") for p in command)):
    kind = "build"
folder = os.path.expanduser("~/.cache/age-of-villages")
os.makedirs(folder, exist_ok=True)
locks = [open(os.path.join(folder, name), "a") for name in ("heavy.lock", "heavy2.lock", "heavy3.lock", "heavy4.lock", "unity2.lock", "build.lock", "easy.lock")]


def take(which):
    try:
        fcntl.flock(which, fcntl.LOCK_EX | fcntl.LOCK_NB)
        return True
    except BlockingIOError:
        return False


def release():
    for one in locks:
        fcntl.flock(one, fcntl.LOCK_UN)


# A ticket is a file its owner keeps locked while it waits: a file nobody locks belongs to a job that is gone.
CORES = os.cpu_count() or 8
tickets = os.path.join(folder, "queue-" + kind)
os.makedirs(tickets, exist_ok=True)
try:
    with open(os.path.join(folder, "first-in-queue")) as names:
        ahead = any(name.strip() and "/" + name.strip() + "/" in os.getcwd() + "/ " + " ".join(sys.argv) + "/" for name in names)
except FileNotFoundError:
    ahead = False
ticket_path = os.path.join(tickets, ("!!" if os.environ.get("AOV_FIRST") else "!" if ahead else "~" if os.environ.get("AOV_LAST") else "") + "%020d-%d" % (time.time_ns(), os.getpid()))
ticket = open(ticket_path, "a")
fcntl.flock(ticket, fcntl.LOCK_EX)


def unity_waits():
    return bool(os.listdir(os.path.join(folder, "queue-unity"))) if os.path.isdir(os.path.join(folder, "queue-unity")) else False


def my_turn():
    for path in sorted(glob.glob(os.path.join(glob.escape(tickets), "*"))):
        if path >= ticket_path:
            return True
        try:
            with open(path) as older:
                fcntl.flock(older, fcntl.LOCK_EX | fcntl.LOCK_NB)
                os.unlink(path)
        except BlockingIOError:
            return False
        except FileNotFoundError:
            pass
    return True


def nobody_there():
    """Nobody plays behind a locked screen, or without a mouse or key for three minutes, whatever is still open."""
    def ask(*what):
        return subprocess.run(["ioreg", *what], capture_output=True, text=True, errors="replace").stdout
    if '"CGSSessionScreenIsLocked"=Yes' in ask("-n", "Root", "-d1", "-r", "-w0"):
        return True
    idle = re.search(r'"HIDIdleTime" = (\d+)', ask("-c", "IOHIDSystem"))
    return bool(idle) and int(idle.group(1)) >= 180e9


def playing():
    """The installed game runs, or somebody has the Unity editor open (a test run is always -batchmode)."""
    if nobody_there():
        return False
    def ps(column):
        return subprocess.run(["ps", "-axo", column + "="], capture_output=True, text=True, errors="replace").stdout.splitlines()
    # By program path, not command line: a script that merely mentions the app must not count as the game.
    if any(p.startswith("/Applications/Age of Villages.app/") for p in ps("comm")):
        return True
    return any(c.startswith("/Applications/Unity/Hub/Editor/") and "/Unity.app/Contents/MacOS/Unity " in c + " "
               and "-batchmode" not in c.lower() for c in ps("command"))


def unity_runs():
    """A Unity run is going: it leaves room for one rules run beside it."""
    out = subprocess.run(["ps", "-axo", "command="], capture_output=True, text=True, errors="replace").stdout
    return any("/Unity.app/Contents/MacOS/Unity -" in c and "-batchmode" in c and "heavy.py" not in c and "timeout " not in c for c in out.splitlines())


def heavy_jobs():
    """Work that holds a slot now, also from older copies of this script that do not know go-easy."""
    for one in locks[:6]:
        if not take(one):
            return True
        fcntl.flock(one, fcntl.LOCK_UN)
    return False


def go_easy():
    return os.path.exists(os.path.join(folder, "go-easy"))


def processors_used():
    """Processors at work over one second. Not the load average: Unity's sleeping threads drove that to 75 on 20 December
    2026 while six of the ten processors had nothing to do, and every test waited for nothing."""
    try:
        last = subprocess.run(["iostat", "-c", "2", "-w", "1", "-n", "0"], capture_output=True, text=True, timeout=10).stdout.split("\n")[-2].split()
        return (100 - float(last[2])) / 100 * CORES
    except Exception:
        return min(os.getloadavg()[0], CORES)


said = ""
while True:
    reason = ""
    used = processors_used() if said != "the game is being played" else 0
    if used >= 0.93 * CORES and kind != "build" and not (kind == "unity" and os.environ.get("AOV_FIRST")):
        reason = "the Mac is busy"
    elif kind == "unity" and playing():
        reason = "the game is being played"
    elif not my_turn():
        reason = "other tests are running"
    elif go_easy() and (heavy_jobs() or not take(locks[6])):
        reason = "the owner is using the Mac"
    elif kind == "build":
        if take(locks[5]):
            break
        reason = "other tests are running"
    elif kind == "unity":
        # The first lane and a second of its own are Unity's; rules runs borrow it only while no Unity run waits.
        if take(locks[0]) or ((os.environ.get("AOV_FIRST") or used < 0.6 * CORES) and take(locks[4])):
            if not playing():
                break
            release()
        reason = "other tests are running"
    elif take(locks[1]) or (not unity_waits() and take(locks[0])):
        break
    elif used < 0.75 * CORES and not playing() and take(locks[2]):
        break  # one Unity run (4 workers) and two rules runs (2 threads each) leave this Mac two processors
    elif used < 0.5 * CORES and not playing() and not unity_runs() and not unity_waits() and (take(locks[2]) or take(locks[3])):
        break
    else:
        reason = "other tests are running"
    if reason != said:
        print("waiting: " + reason, file=sys.stderr, flush=True)
        said = reason
    release()
    time.sleep(3 if reason == "other tests are running" else 20)

os.unlink(ticket_path)
ticket.close()
env = dict(os.environ, AOV_HEAVY="1")
if kind in ("sim", "build"):
    env.update(DOTNET_PROCESSOR_COUNT="2", MSBUILDDISABLENODEREUSE="1")
# One picture run took 8 of 10 cores (20 December 2026): four worker threads each, so two fit side by side.
for i, part in enumerate(command):
    if part.endswith("/Unity.app/Contents/MacOS/Unity") and "-job-worker-count" not in command:
        command = command[:i + 1] + ["-job-worker-count", "4"] + command[i + 1:]
        break
# Never taskpolicy -b: on a busy Mac it got 4 minutes of processor time in 37 and blocked the whole queue.
command = ["nice", "-n", "10"] + command
sys.exit(subprocess.call(command, env=env))
