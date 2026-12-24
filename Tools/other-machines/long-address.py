#!/usr/bin/env python3
"""How long an address may be before the system or its browser cuts it: opens longer and longer ones, as the game does,
at a small server on this machine and says which arrive whole. For BugReport.MostAddress; nothing leaves the machine."""
import http.server, os, subprocess, sys, threading, time

got = set()
class Page(http.server.BaseHTTPRequestHandler):
    def do_GET(self):
        got.add(len(self.path))
        self.send_response(200); self.end_headers(); self.wfile.write(b"ok")
    def log_message(self, *a): pass

server = http.server.ThreadingHTTPServer(("127.0.0.1", 8765), Page)
threading.Thread(target=server.serve_forever, daemon=True).start()
base = "http://127.0.0.1:8765"
for size in (500, 2000, 2050, 2100, 2500, 3000, 3500, 4000, 4500, 5000, 6000, 8000, 16000):
    room = size - len(base) - len("/?body=")
    path = "/?body=" + "5%3A00%20You%0A" * (room // 15) + "x" * (room % 15) # never cut inside a %3A
    try:
        if sys.platform == "win32": os.startfile(base + path) # ShellExecute, as Application.OpenURL
        else: subprocess.Popen(["open" if sys.platform == "darwin" else "xdg-open", base + path])
    except OSError as e: print(size, "refused:", e, flush=True); continue
    end = time.time() + (60 if size == 500 else 15)
    while len(path) not in got and time.time() < end: time.sleep(0.2)
    print(size, "whole" if len(path) in got else "NOT whole", flush=True)
