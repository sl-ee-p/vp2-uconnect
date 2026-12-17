"""Simulator unit tests and C#-client co-simulation scenarios (NavLink v1).

Run from navlink/: python3 -m unittest discover -s sim/tests -v
The co-simulation tests need the harness built by build.sh (out/NavLink.Harness.exe).
"""
import json
import os
import socket
import subprocess
import sys
import time
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
SIM = os.path.dirname(HERE)
ROOT = os.path.dirname(SIM)
sys.path.insert(0, SIM)

from navlink_sim import cosim, faults, route, validate  # noqa: E402
from navlink_sim.faults import Fault, FaultPlan  # noqa: E402
from navlink_sim.phone import Phone  # noqa: E402

SPEC = os.path.join(ROOT, "spec")
HARNESS = os.path.join(ROOT, "out", "NavLink.Harness.exe")


def lines(path):
    with open(path, encoding="utf-8") as f:
        return [l for l in f.read().splitlines() if l.strip() and not l.startswith("#")]


def snaps_by_sid(tr):
    out = {}
    for s in tr.snaps:
        if s["seq"]:
            out.setdefault(s["ssid"], []).append(s["seq"])
    return out


class ValidatorParity(unittest.TestCase):
    def test_valid_corpus(self):
        d = os.path.join(SPEC, "examples", "valid")
        for n in sorted(os.listdir(d)):
            with self.subTest(n):
                with open(os.path.join(d, n), "rb") as f:
                    validate.parse(f.read())

    def test_invalid_corpus_codes(self):
        d = os.path.join(SPEC, "examples", "invalid")
        for line in lines(os.path.join(d, "expected.tsv")):
            name, code = line.strip().split("\t")
            with self.subTest(name):
                with self.assertRaises(validate.Invalid) as cm:
                    with open(os.path.join(d, name), "rb") as f:
                        validate.parse(f.read())
                self.assertEqual(code, cm.exception.code)

    def test_maneuver_table_well_formed(self):
        ids, icons = set(), set()
        for line in lines(os.path.join(SPEC, "maneuvers.tsv")):
            i, name, icon, desc = line.split("\t")
            self.assertNotIn(int(i), ids)
            self.assertNotIn(icon, icons)
            self.assertTrue(0 <= int(i) <= 255)
            ids.add(int(i))
            icons.add(icon)
        self.assertIn(0, ids)


class RouteModel(unittest.TestCase):
    def test_route_progression(self):
        r = route.demo_route()
        prev = None
        mans = []
        for t in range(0, int(r.duration_ms) + 5000, 500):
            s = r.sample(t)
            if s["st"] == 1:
                if not mans or mans[-1] != s["man"]:
                    mans.append(s["man"])
                if prev and prev["man"] == s["man"] and prev["road"] == s["road"]:
                    self.assertLessEqual(s["dist"], prev["dist"])
                if prev:
                    self.assertLessEqual(s["rd"], prev["rd"])
                    self.assertLessEqual(s["rt"], prev["rt"])
                self.assertLessEqual(s["dist"], s["rd"] + 1)
                prev = s
        self.assertEqual([7, 32, 3, 16, 12, 4, 19], mans)
        end = r.sample(r.duration_ms + 1)
        self.assertEqual(3, end["st"])
        self.assertEqual(0, end["rd"])

    def test_eta_stable_at_constant_speed(self):
        r = route.demo_route()
        etas = {r.sample(t)["eta"] for t in range(0, 60000, 1000)}
        self.assertLessEqual(len(etas), 2)   # rounding to the minute only


class PhoneEndpoint(unittest.TestCase):
    def setUp(self):
        self.r = route.demo_route()
        self.p = Phone(self.r.sample, seed=7)

    def test_hello_negotiation(self):
        st, b = self.p.handle("/navlink/hello?min=1&max=1", 0)
        self.assertEqual(200, st)
        m = validate.parse(b)
        self.assertEqual((1, self.p.sid), (m["v"], m["sid"]))
        st, b = self.p.handle("/navlink/hello?min=1&max=3", 0)
        self.assertEqual(1, json.loads(b)["v"], "highest common version")
        st, b = self.p.handle("/navlink/hello?min=2&max=3", 0)
        self.assertEqual(426, st)
        self.assertEqual({"code": "VERSION", "min": 1, "max": 1}, {k: json.loads(b)[k] for k in ("code", "min", "max")})

    def test_errors(self):
        self.assertEqual(410, self.p.handle("/navlink/state?v=1&sid=00000000", 0)[0])
        self.assertEqual(404, self.p.handle("/other", 0)[0])
        self.assertEqual(400, self.p.handle("/navlink/hello?min=x", 0)[0])
        self.assertEqual(426, self.p.handle("/navlink/state?v=2&sid=" + self.p.sid, 0)[0])

    def test_seq_per_sample_and_age(self):
        q = "/navlink/state?v=1&sid=" + self.p.sid
        a = json.loads(self.p.handle(q, 0)[1])
        b = json.loads(self.p.handle(q, 400)[1])
        self.assertEqual(a["seq"], b["seq"], "same sample, same seq")
        self.assertEqual(400, b["age"])
        c = json.loads(self.p.handle(q, 1000)[1])
        self.assertEqual(a["seq"] + 1, c["seq"])
        self.assertEqual(0, c["age"])

    def test_freeze_ages_data(self):
        q = "/navlink/state?v=1&sid=" + self.p.sid
        self.p.handle(q, 0)
        self.p.frozen = True
        m = json.loads(self.p.handle(q, 7000)[1])
        self.assertEqual(1, m["seq"])
        self.assertEqual(7000, m["age"])

    def test_restart_changes_sid(self):
        old = self.p.sid
        self.p.restart(5000)
        self.assertNotEqual(old, self.p.sid)
        self.assertEqual(410, self.p.handle("/navlink/state?v=1&sid=" + old, 5000)[0])

    def test_message_sizes(self):
        q = "/navlink/state?v=1&sid=" + self.p.sid
        sizes = [len(self.p.handle(q, t)[1]) for t in range(0, int(self.r.duration_ms), 5000)]
        self.assertLess(max(sizes), 300)
        self.__class__.sizes = (min(sizes), max(sizes))


@unittest.skipUnless(os.path.exists(HARNESS), "build.sh not run")
class CoSimulation(unittest.TestCase):
    """The real C# client against the simulated phone with injected faults."""

    def run_sim(self, fault_list, duration, **kw):
        return cosim.run(route.demo_route().sample, FaultPlan(fault_list), duration, harness_exe=HARNESS, **kw)

    def assert_monotonic(self, tr):
        for sid, seqs in snaps_by_sid(tr).items():
            self.assertEqual(seqs, sorted(seqs), "seq never goes backwards within session " + str(sid))

    def test_full_route_clean(self):
        tr = self.run_sim([], 600000, step_ms=100)
        self.assert_monotonic(tr)
        mans = []
        for s in tr.snaps:
            if s["screen"] == "Guidance" and (not mans or mans[-1] != s["man"]):
                mans.append(s["man"])
        self.assertEqual([7, 32, 3, 16, 12, 4, 19], mans, "every manoeuvre shown in order")
        self.assertEqual("Arrived", tr.snaps[-1]["screen"])
        last = tr.snaps[-1]["c"]
        self.assertEqual(0, last["inv"] + last["terr"] + last["tmo"] + last["ooo"])
        for s in tr.snaps[20:]:
            self.assertEqual("Fresh", s["fresh"], "never stale on a clean link (t=%d)" % s["now"])
            self.assertLessEqual(s["age"], 2200)
        for _, status, body in tr.deliveries:
            validate.parse(body)

    def test_disconnection_and_resume(self):
        tr = self.run_sim([Fault("drop", 10000, 25000)], 40000)
        self.assertEqual("Guidance", tr.at(9900)["screen"])
        self.assertTrue(tr.at(14000)["dim"], "dimmed shortly after loss")
        self.assertEqual("Lost", tr.at(16000)["link"])
        self.assertEqual("Disconnected", tr.at(22000)["screen"])
        rec = next(s for s in tr.snaps if s["now"] >= 25000 and s["screen"] == "Guidance" and not s["dim"])
        self.assertLessEqual(rec["now"] - 25000, 3200, "back within one backoff step (cap 3 s)")
        self.assertEqual(1, tr.snaps[-1]["c"]["sess"], "same session resumed")
        self.assert_monotonic(tr)

    def test_blackhole_timeouts(self):
        tr = self.run_sim([Fault("blackhole", 5000, 15000)], 25000)
        self.assertGreater(tr.snaps[-1]["c"]["tmo"], 0)
        self.assertEqual("Lost", tr.at(14000)["link"])
        self.assertEqual("Connected", tr.snaps[-1]["link"])

    def test_delayed_messages(self):
        tr = self.run_sim([Fault("delay", 5000, 12000, {"ms": 1500})], 20000)
        ages = [s["age"] for s in tr.window(6000, 12000) if s["age"] >= 0]
        self.assertGreaterEqual(max(ages), 1500, "age bound includes the delay")
        self.assertEqual("Guidance", tr.at(11000)["screen"])
        tr2 = self.run_sim([Fault("delay", 5000, 12000, {"ms": 4000})], 20000)
        self.assertGreater(tr2.snaps[-1]["c"]["late"], 0, "replies after the timeout are ignored")
        self.assertGreater(tr2.snaps[-1]["c"]["tmo"], 0)
        self.assertEqual("Fresh", tr2.snaps[-1]["fresh"])

    def test_duplicates(self):
        tr = self.run_sim([Fault("duplicate", 5000, 15000)], 20000)
        c = tr.snaps[-1]["c"]
        self.assertGreater(c["dup"], 3)
        self.assertEqual(0, c["inv"])
        self.assert_monotonic(tr)
        self.assertEqual("Aging", tr.at(9000)["fresh"], "a replayed old sample is recognised as ageing")
        self.assertNotEqual("Fresh", tr.at(14900)["fresh"])
        self.assertEqual("Fresh", tr.snaps[-1]["fresh"], "fresh again after the fault")

    def test_out_of_order(self):
        tr = self.run_sim([Fault("reorder", 5000, 9000, {"back": 3})], 15000)
        self.assertGreater(tr.snaps[-1]["c"]["ooo"], 0)
        self.assert_monotonic(tr)
        self.assertEqual("Guidance", tr.snaps[-1]["screen"])

    def test_stale_navigation_data(self):
        tr = self.run_sim([Fault("freeze", 5000, 25000)], 32000)
        self.assertEqual("Connected", tr.at(20000)["link"], "link stays up")
        self.assertEqual("Aging", tr.at(9500)["fresh"])
        self.assertTrue(tr.at(9500)["dim"])
        self.assertEqual("DataStale", tr.at(20000)["screen"])
        self.assertEqual("Guidance", tr.snaps[-1]["screen"])
        self.assertEqual("Fresh", tr.snaps[-1]["fresh"])

    def test_phone_restart_new_session(self):
        tr = self.run_sim([Fault("restart", 10000, 14000)], 25000)
        sids = [s["sid"] for s in tr.snaps if s["sid"]]
        self.assertEqual(2, len(set(sids)), "two sessions")
        c = tr.snaps[-1]["c"]
        self.assertGreaterEqual(c["serr"], 1, "old sid rejected with SESSION")
        self.assertEqual(2, c["sess"])
        self.assertEqual("Guidance", tr.snaps[-1]["screen"])
        self.assertLess(tr.snaps[-1]["seq"], 20, "new session restarted its sequence")
        self.assert_monotonic(tr)

    def test_version_mismatch(self):
        tr = self.run_sim([Fault("version", 0, 20000, {"vmin": 2, "vmax": 3})], 45000, step_ms=100)
        self.assertEqual("Incompatible", tr.at(10000)["screen"])
        self.assertEqual(1, tr.at(10000)["c"]["req"], "no hammering while incompatible")
        self.assertEqual("Guidance", tr.snaps[-1]["screen"], "connects after the 30 s retry once compatible")

    def test_malformed_forces_rehello(self):
        tr = self.run_sim([Fault("malformed", 5000, 9000)], 15000)
        c = tr.snaps[-1]["c"]
        self.assertGreaterEqual(c["inv"], 3)
        self.assertGreaterEqual(c["sess"], 2, "re-handshake after 3 invalid replies")
        self.assertEqual("Guidance", tr.snaps[-1]["screen"])

    def test_busy_and_notfound(self):
        tr = self.run_sim([Fault("busy", 5000, 9000, {"retry": 1500})], 12000)
        self.assertEqual("Connected", tr.at(8900)["link"])
        tr = self.run_sim([Fault("notfound", 0, 60000)], 5000)
        self.assertEqual("NoService", tr.snaps[-1]["screen"])

    def test_recalculating_and_night(self):
        r = route.demo_route()
        r.status_windows = [(5000, 9000, 2)]
        tr = cosim.run(r.sample, FaultPlan([]), 12000, harness_exe=HARNESS)
        self.assertEqual("Recalculating", tr.at(8000)["screen"])
        self.assertEqual("Guidance", tr.snaps[-1]["screen"])


def free_port():
    s = socket.socket()
    s.bind(("127.0.0.1", 0))
    p = s.getsockname()[1]
    s.close()
    return p


@unittest.skipUnless(os.path.exists(HARNESS), "build.sh not run")
class LiveHttp(unittest.TestCase):
    """Real sockets: Python HTTP simulator + C# client (HttpWebRequest), real time, ~12 s."""

    def test_live_restart_and_drop(self):
        port = free_port()
        srv = subprocess.Popen([sys.executable, "-m", "navlink_sim.server", "--port", str(port), "--seconds", "16",
                                "--fault", "drop:4000:6500", "--fault", "restart:8000:9000"],
                               cwd=SIM, stdout=subprocess.PIPE, text=True)
        try:
            self.assertIn("NavLink simulator", srv.stdout.readline())
            out = subprocess.run(["mono", HARNESS, "live", "http://127.0.0.1:%d" % port, "13"],
                                 capture_output=True, text=True, timeout=60).stdout
        finally:
            srv.wait(timeout=30)
            srv.stdout.close()
        snaps = [json.loads(l[5:]) for l in out.splitlines() if l.startswith("SNAP ")]
        self.assertGreater(len(snaps), 30)
        screens = [s["screen"] for s in snaps]
        self.assertIn("Guidance", screens)
        self.assertTrue(any(s["dim"] for s in snaps if 5000 <= s["now"] <= 7500), "drop noticed")
        last = snaps[-1]
        self.assertEqual("Guidance", last["screen"])
        self.assertEqual("Connected", last["link"])
        self.assertGreaterEqual(last["c"]["sess"], 2, "new session after restart")
        self.assertGreaterEqual(last["c"]["terr"], 1)
        self.__class__.summary = last


if __name__ == "__main__":
    unittest.main()
