"""Offline PCF link simulator (tools/pcf_sim.py): framing, IP/TCP, HTTP routing, timeouts, faults, recovery."""
import os
import sys
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.abspath(os.path.join(HERE, "..")))
import pcf_sim as P  # noqa: E402

NAV = "http://%s/navlink/" % P.PHONE_IP


class Slip(unittest.TestCase):
    def test_roundtrip_with_escapes(self):
        pkt = bytes([0, P.SLIP_END, 1, P.SLIP_ESC, 2, P.SLIP_ESC, P.SLIP_ESC_END])
        enc = P.slip_encode(pkt)
        self.assertEqual(enc[0], P.SLIP_END)
        self.assertEqual(enc[-1], P.SLIP_END)
        self.assertNotIn(P.SLIP_END, enc[1:-1])
        self.assertEqual(P.SlipDecoder().feed(enc), [pkt])

    def test_split_across_chunks_and_empty_frames(self):
        d = P.SlipDecoder()
        enc = P.slip_encode(b"abc") + bytes([P.SLIP_END, P.SLIP_END]) + P.slip_encode(b"de")
        frames = []
        for i in range(len(enc)):
            frames += d.feed(enc[i:i + 1])
        self.assertEqual(frames, [b"abc", b"de"])

    def test_bad_escape_drops_only_that_frame(self):
        d = P.SlipDecoder()
        bad = bytes([P.SLIP_END, 0x41, P.SLIP_ESC, 0x42, 0x43, P.SLIP_END])
        self.assertEqual(d.feed(bad + P.slip_encode(b"ok")), [b"ok"])
        self.assertEqual(d.dropped, 1)

    def test_oversized_frame_dropped(self):
        d = P.SlipDecoder(max_len=10)
        self.assertEqual(d.feed(P.slip_encode(b"x" * 11) + P.slip_encode(b"y")), [b"y"])
        self.assertEqual(d.dropped, 1)

    def test_preamble_before_first_end_is_kept_apart(self):
        d = P.SlipDecoder()
        self.assertEqual(d.feed(b"CLIENT" + P.slip_encode(b"p")), [b"p"])
        self.assertEqual(bytes(d.preamble), b"CLIENT")


class IpTcp(unittest.TestCase):
    def test_checksums_verified(self):
        pkt = P.build_tcp(P.UNIT_IP, P.PHONE_IP, 50000, 80, 1, 0, P.SYN, mss=536)
        s = P.parse_ipv4_tcp(pkt)
        self.assertEqual((s.src, s.dst, s.dport, s.mss, s.flags), (P.UNIT_IP, P.PHONE_IP, 80, 536, P.SYN))
        bad = bytearray(pkt); bad[-1] ^= 1
        with self.assertRaises(ValueError):
            P.parse_ipv4_tcp(bytes(bad))
        bad = bytearray(pkt); bad[8] ^= 1          # TTL change breaks the IPv4 header checksum
        with self.assertRaises(ValueError):
            P.parse_ipv4_tcp(bytes(bad))

    def test_rejects_non_tcp_and_truncated(self):
        pkt = bytearray(P.build_tcp(P.UNIT_IP, P.PHONE_IP, 1, 80, 1, 0, P.SYN))
        for mutate in (lambda b: b[:15], lambda b: bytes([0x60]) + b[1:]):
            with self.assertRaises(ValueError):
                P.parse_ipv4_tcp(bytes(mutate(bytes(pkt))))


class Link(unittest.TestCase):
    def sim(self, **kw):
        s = P.Sim(**kw)
        self.assertTrue(s.connect_rfcomm())
        return s

    def test_dcc_exchange_then_navlink_session(self):
        s = self.sim()
        self.assertEqual(s.phone.dcc_seen, 1)
        r = P.navlink_session(s, seconds=8)
        self.assertEqual((r["hello"], r["invalid"], r["errors"]), (1, 0, 0))
        self.assertGreaterEqual(r["state_ok"], 6)
        self.assertEqual(len(r["sessions"]), 1)

    def test_without_dcc_on_either_side(self):
        s = self.sim(send_dcc=False, answer_dcc=False)
        self.assertEqual(P.navlink_session(s, seconds=3)["errors"], 0)
        self.assertEqual(s.phone.dcc_seen, 0)

    def test_unit_dcc_without_phone_answer_fails_link(self):
        s = P.Sim(answer_dcc=False)
        self.assertFalse(s.connect_rfcomm())
        self.assertEqual(s.unit.link_state, "DCC_FAILED")

    def test_requests_arrive_in_proxy_form(self):
        s = self.sim()
        ex = s.fetch(NAV + "hello?min=1&max=1")
        self.assertEqual(ex.status, 200)
        method, target, _ = s.phone.log[-1]
        self.assertEqual(method, "GET")
        self.assertTrue(target.startswith("http://192.168.1.1/navlink/hello"))

    def test_app_properties_parsed_like_the_host(self):
        s = self.sim()
        ex = s.fetch("http://%s/app/properties?network_type=&user_name=&environment=PROD" % P.PHONE_IP)
        self.assertEqual(ex.status, 200)
        props = P.parse_properties_xml(ex.body)
        self.assertEqual(set(props), {"network_type", "user_name", "environment"})
        gps = P.parse_properties_xml(s.fetch("http://%s/app/properties?gps=1" % P.PHONE_IP).body)
        self.assertEqual(gps, {"gps": "NO_GPS"})

    def test_https_becomes_http_with_x_pcf_ssl_and_upstream_is_refused(self):
        s = self.sim()
        ex = s.fetch("https://example.invalid/x")
        self.assertEqual(ex.status, 502)
        self.assertNotIn("x-pcf-code", ex.headers)      # S0.3: no invented PCF code (doc 54 §4)
        _, target, ssl = s.phone.log[-1]
        self.assertTrue(target.startswith("http://example.invalid/"))
        self.assertEqual(ssl, "true")

    def test_malformed_http_gets_400_and_link_survives(self):
        s = self.sim()
        conn = s.unit.stack.open(P.PHONE_IP, 80)
        conn.send(b"NONSENSE\r\n\r\n")
        s.run_until(lambda: b"\r\n\r\n" in conn.rx, limit_ms=5000)
        self.assertTrue(bytes(conn.rx).startswith(b"HTTP/1.1 400"))
        self.assertEqual(s.fetch(NAV + "hello?min=1&max=1").status, 200)

    def test_garbage_and_wrong_destination_are_counted_not_fatal(self):
        s = self.sim()
        s.up.write(P.slip_encode(b"\x45garbage"))
        s.up.write(P.slip_encode(P.build_tcp(P.UNIT_IP, "192.168.1.9", 5, 80, 1, 0, P.SYN)))
        s.run_until(lambda: False, limit_ms=200)
        self.assertEqual(s.phone.stack.stats["bad_packets"], 1)
        self.assertEqual(s.phone.stack.stats["wrong_dst"], 1)
        self.assertEqual(s.fetch(NAV + "hello?min=1&max=1").status, 200)

    def test_closed_port_is_reset(self):
        s = self.sim()
        conn = s.unit.stack.open(P.PHONE_IP, 5900)
        s.run_until(lambda: conn.state == P.TcpConn.CLOSED, limit_ms=3000)
        self.assertEqual(conn.error, "reset")

    def test_loss_recovered_by_retransmission(self):
        s = self.sim()
        s.up.drop_every = 3
        s.down.drop_every = 4
        r = P.navlink_session(s, seconds=20)
        self.assertEqual(r["invalid"], 0)
        self.assertGreater(r["state_ok"], 5)
        retx = sum(c.retransmissions for st in (s.unit.stack, s.phone.stack) for c in st.conns.values())
        self.assertTrue(retx > 0 or r["errors"] > 0)

    def test_corruption_dropped_by_checksums_then_recovered(self):
        s = self.sim()
        s.down.corrupt_every = 5
        r = P.navlink_session(s, seconds=15)
        self.assertEqual(r["invalid"], 0)
        self.assertGreater(s.unit.stack.stats["bad_packets"], 0)
        self.assertGreater(r["state_ok"], 5)

    def test_silent_phone_times_out_at_request_timeout(self):
        s = self.sim()
        s.phone.silent = True
        t0 = s.now
        ex = s.fetch(NAV + "hello?min=1&max=1", limit_ms=30000)
        self.assertEqual(ex.error, "timeout")
        self.assertAlmostEqual(s.now - t0, s.unit.request_timeout_ms, delta=50)

    def test_dead_link_gives_tcp_timeout_or_request_timeout(self):
        s = self.sim()
        s.up.up = False                              # RFCOMM silently gone (no disconnect event)
        ex = s.fetch(NAV + "hello?min=1&max=1", limit_ms=70000)
        self.assertIn(ex.error, ("timeout", "tcp timeout"))

    def test_rfcomm_cut_then_redial_keeps_navlink_session(self):
        s = self.sim()
        first = P.navlink_session(s, seconds=3)
        s.cut_rfcomm()
        self.assertEqual(s.fetch(NAV + "hello?min=1&max=1").error, "link down")
        self.assertTrue(s.connect_rfcomm())
        self.assertEqual(s.phone.dcc_seen, 2)
        sid = first["sessions"][0]
        ex = s.fetch(NAV + "state?v=1&sid=" + sid)
        self.assertEqual(ex.status, 200)          # phone app kept running: same NavLink session

    def test_phone_restart_forces_rehello(self):
        s = self.sim()
        sid = P.navlink_session(s, seconds=2)["sessions"][0]
        s.navphone.restart(s.now)
        ex = s.fetch(NAV + "state?v=1&sid=" + sid)
        self.assertEqual(ex.status, 410)
        r = P.navlink_session(s, seconds=3)
        self.assertEqual(r["hello"], 1)
        self.assertNotEqual(r["sessions"][0], sid)

    def test_demo_main_exit_code(self):
        import contextlib
        import io
        with contextlib.redirect_stdout(io.StringIO()):
            self.assertEqual(P.main(["--seconds", "3"]), 0)


class SocketModes(unittest.TestCase):
    """S0.3: the simulator's two sides over a real 127.0.0.1 socket (the same modes cross-check the Kotlin code)."""

    def test_connect_against_serve(self):
        import contextlib
        import io
        import subprocess
        srv = subprocess.Popen([sys.executable, "-I", os.path.join(HERE, "..", "pcf_sim.py"), "--serve", "0", "--seconds", "20"],
                               stdout=subprocess.PIPE, text=True)
        try:
            port = int(srv.stdout.readline().split()[1])
            buf = io.StringIO()
            with contextlib.redirect_stdout(buf):
                rc = P.connect_mode("127.0.0.1:%d" % port, 4)
            self.assertEqual(rc, 0, buf.getvalue())
            self.assertIn('"navlink_valid": true', buf.getvalue())
        finally:
            srv.terminate()
            srv.wait(10)
            srv.stdout.close()

    def test_slip_vectors_round_trip(self):
        import contextlib
        import io
        buf = io.StringIO()
        with contextlib.redirect_stdout(buf):
            P.slip_vectors(50, 3)
        lines = buf.getvalue().splitlines()
        self.assertEqual(len(lines), 50)
        for ln in lines:
            raw, enc = (bytes.fromhex(x) for x in ln.split("\t"))
            got = P.SlipDecoder().feed(enc)
            self.assertEqual(got, [raw] if raw else [])


if __name__ == "__main__":
    unittest.main()


class SdpParseTest(unittest.TestCase):
    """S0.4: channel lookup from `sdptool browse` output as captured from the test phone (trimmed)."""
    BROWSE = ("Browsing 02:00:00:00:00:01 ...\nService Name: Handsfree Gateway\nService RecHandle: 0x10003\n"
              "  \"RFCOMM\" (0x0003)\n    Channel: 3\n\nService Name: VP2 Companion PCF\nService RecHandle: 0x1000a\n"
              "Service Class ID List:\n  UUID 128: 2aa1b750-4346-420e-80cf-8f38ce1ad163\nProtocol Descriptor List:\n"
              "  \"L2CAP\" (0x0100)\n  \"RFCOMM\" (0x0003)\n    Channel: 8\n")

    def test_finds_the_pcf_record_channel(self):
        self.assertEqual(P.parse_sdp_channel(self.BROWSE), 8)

    def test_missing_record_raises(self):
        with self.assertRaises(OSError):
            P.parse_sdp_channel(self.BROWSE, "6F1C0B2E-5A57-4C1B-9E0B-5032AF0D7A01")


def _timeline(seconds, rtt=35, poll_ms=1000, results=None, rtts=None, skip=()):
    """Synthetic navlink_session() output: hello then states, one cycle = poll_ms + rtt (the real loop's timing).
    results[i] overrides poll i's result; rtts[i] its round trip; polls in [skip] never happen (a stalled unit)."""
    polls, t, i = [], 0, 0
    while t < seconds * 1000:
        r = rtts.get(i, rtt) if rtts else rtt
        if i not in skip:
            polls.append((t, t + r, (results or {}).get(i, "hello" if i == 0 else "state")))
        t += r + poll_ms - 10
        i += 1
    out = {"polls": polls, "poll_ms": poll_ms, "start_ms": 0, "end_ms": t,
           "invalid": sum(p[2] == "invalid" for p in polls), "errors": sum(p[2] == "error" for p in polls)}
    return out


class JudgeSessionTest(unittest.TestCase):
    """S0.4.1 (docs/59): the session verdict comes from measured timing, not from `state_ok >= seconds - 3`."""

    def test_old_rule_failed_clean_long_runs_new_rule_passes(self):
        for secs in (150, 600):
            out = _timeline(secs, rtt=35)
            states = sum(p[2] == "state" for p in out["polls"])
            self.assertLess(states, secs - 3, "the old rule would have failed this clean run")
            ok, d = P.judge_session(out)
            self.assertTrue(ok, d)

    def test_short_runs(self):
        for secs in (1, 2, 3, 5):
            ok, d = P.judge_session(_timeline(secs))
            self.assertTrue(ok, (secs, d))

    def test_normal_and_elevated_latency(self):
        for rtt in (20, 35, 120, 400, 900):
            ok, d = P.judge_session(_timeline(120, rtt=rtt))
            self.assertTrue(ok, (rtt, d))
            self.assertEqual(d["cycle_ms"], 1000 + rtt)

    def test_delayed_responses_fail(self):
        ok, d = P.judge_session(_timeline(60, rtt=1800))
        self.assertFalse(ok)
        self.assertIn("delayed responses", d["reason"])

    def test_a_few_slow_responses_within_p95_pass(self):
        ok, d = P.judge_session(_timeline(120, rtts={10: 1200, 50: 1300}))
        self.assertTrue(ok, d)

    def test_one_missing_update_fails_as_a_stall(self):
        ok, d = P.judge_session(_timeline(150, skip={70}))
        self.assertFalse(ok)
        self.assertIn("stall", d["reason"])

    def test_stalled_session_fails(self):
        ok, d = P.judge_session(_timeline(150, skip=set(range(40, 60))))
        self.assertFalse(ok)
        self.assertIn("stall", d["reason"])
        self.assertIn("stale", d["reason"])

    def test_one_very_slow_answer_makes_the_data_stale(self):
        # Under p95 alone it would pass, but 2.6 s + the next cycle leaves the unit without fresh data for > 3 s.
        ok, d = P.judge_session(_timeline(120, rtts={60: 2600}))
        self.assertFalse(ok)
        self.assertIn("stale", d["reason"])

    def test_stall_at_the_end_fails(self):
        # The unit stops polling 10 s before the end: caught by the gap to end_ms, not hidden by the count slack.
        out = _timeline(60)
        out["polls"] = [p for p in out["polls"] if p[0] < 50_000]
        ok, d = P.judge_session(out)
        self.assertFalse(ok)
        self.assertIn("stall", d["reason"])

    def test_invalid_and_errors_fail(self):
        for res in ("invalid", "error"):
            ok, d = P.judge_session(_timeline(30, results={12: res}))
            self.assertFalse(ok, res)

    def test_no_answer_at_all_fails(self):
        ok, d = P.judge_session(_timeline(10, results={i: "error" for i in range(20)}))
        self.assertFalse(ok)

    def test_simulated_link_with_elevated_latency_passes_end_to_end(self):
        # Real navlink_session on the offline simulator, 250 ms each way: cycle ≈ 1.5 s, judged on what it measured.
        s = P.Sim(latency_ms=250)
        self.assertTrue(s.connect_rfcomm())
        out = P.navlink_session(s, seconds=30)
        ok, d = P.judge_session(out)
        self.assertTrue(ok, d)
        self.assertGreater(d["rtt_median_ms"], 400)
