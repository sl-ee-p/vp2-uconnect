"""navlink_probe against the reference Python phone simulator (no device involved)."""
import contextlib
import io
import json
import os
import socket
import subprocess
import sys
import time
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tools"))
import navlink_probe  # noqa: E402


def free_port():
    with socket.socket() as s:
        s.bind(("127.0.0.1", 0))
        return s.getsockname()[1]


class ProbeAgainstSimulator(unittest.TestCase):
    def test_probe_accepts_simulator_session(self):
        port = free_port()
        server = subprocess.Popen(
            [sys.executable, "-m", "navlink_sim.server", "--port", str(port), "--speedup", "20", "--seconds", "8"],
            cwd=os.path.join(ROOT, "navlink", "sim"), stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        try:
            for _ in range(50):
                with contextlib.suppress(OSError), socket.create_connection(("127.0.0.1", port), timeout=0.2):
                    break
                time.sleep(0.1)
            out = io.StringIO()
            with contextlib.redirect_stdout(out):
                rc = navlink_probe.main(["--url", f"http://127.0.0.1:{port}", "--seconds", "3", "--period", "0.5"])
            summary = json.loads(out.getvalue())
            self.assertEqual(rc, 0)
            self.assertEqual(len(summary["sessions"]), 1)
            self.assertNotIn("invalid", summary["counts"])
            self.assertGreaterEqual(summary["counts"].get("state_200", 0), 4)
        finally:
            server.terminate()
            server.wait(5)


if __name__ == "__main__":
    unittest.main()
