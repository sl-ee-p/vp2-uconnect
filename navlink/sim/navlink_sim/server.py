"""Real-time HTTP NavLink phone simulator (stands in for the phone endpoint off-device).

    python3 -m navlink_sim.server --port 8765 [--speedup 5] [--fault kind:start_ms:end_ms[:k=v,...]] ...

Binds to 127.0.0.1 only. Times in --fault are ms after server start. Kinds as in
faults.py; "drop"/"restart" close the connection without a response.
"""
import argparse
import http.server
import socketserver
import sys
import threading
import time

from . import faults, route
from .phone import Phone


def parse_fault(s):
    parts = s.split(":")
    params = {}
    if len(parts) > 3:
        for kv in parts[3].split(","):
            k, v = kv.split("=")
            params[k] = int(v)
    return faults.Fault(parts[0], int(parts[1]), int(parts[2]), params)


class Sim:
    def __init__(self, plan, speedup=1.0, seed=1):
        self.t0 = time.monotonic()
        self.route = route.demo_route()
        self.speedup = speedup
        self.plan = plan
        self.phone = Phone(lambda t: self.route.sample(t * self.speedup), seed=seed)
        self.lock = threading.Lock()

    def now(self):
        return int((time.monotonic() - self.t0) * 1000)


def make_handler(sim):
    class H(http.server.BaseHTTPRequestHandler):
        protocol_version = "HTTP/1.1"

        def log_message(self, fmt, *a):
            if sim.verbose:
                sys.stderr.write("[sim %6d] %s\n" % (sim.now(), fmt % a))

        def do_GET(self):
            with sim.lock:
                t = sim.now()
                oc = sim.plan.exchange(sim.phone, self.path, t)
            if oc.kind == "transport_error":
                self.close_connection = True
                self.connection.close()
                return
            if oc.kind == "none":
                time.sleep(10)
                self.close_connection = True
                return
            wait = (oc.due_ms - t - sim.plan.latency_ms) / 1000.0
            if wait > 0:
                time.sleep(wait)
            self.send_response(oc.status)
            self.send_header("Content-Type", "application/json; charset=utf-8")
            self.send_header("Content-Length", str(len(oc.body)))
            self.send_header("Cache-Control", "no-store")
            self.send_header("Connection", "close")
            self.end_headers()
            self.wfile.write(oc.body)
            self.close_connection = True

    return H


class Server(socketserver.ThreadingMixIn, http.server.HTTPServer):
    daemon_threads = True
    allow_reuse_address = True


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--port", type=int, default=8765)
    ap.add_argument("--speedup", type=float, default=1.0, help="route time multiplier (protocol timing stays real)")
    ap.add_argument("--fault", action="append", default=[])
    ap.add_argument("--seconds", type=float, default=0, help="stop after N seconds (0 = run until killed)")
    ap.add_argument("--verbose", action="store_true")
    a = ap.parse_args(argv)
    sim = Sim(faults.FaultPlan([parse_fault(f) for f in a.fault], latency_ms=0), a.speedup)
    sim.verbose = a.verbose
    srv = Server(("127.0.0.1", a.port), make_handler(sim))
    print("NavLink simulator on http://127.0.0.1:%d (sid %s)" % (a.port, sim.phone.sid), flush=True)
    if a.seconds:
        threading.Timer(a.seconds, srv.shutdown).start()
    try:
        srv.serve_forever(poll_interval=0.1)
    except KeyboardInterrupt:
        pass
    srv.server_close()


if __name__ == "__main__":
    main()
