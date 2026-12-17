#!/bin/sh
# Build and run every NavLink off-device test. Exit status is non-zero on any failure.
#   ./run_tests.sh            C# unit tests + Python simulator/co-simulation/live HTTP tests
#   ./run_tests.sh --mockups  also regenerate icons and mock-up screens (needs node + Chromium)
set -e
cd "$(dirname "$0")"
./build.sh out
echo "== C# core tests (Mono) =="
rc=0; mono out/NavLink.Tests.exe spec > out/csharp-tests.log || rc=$?
grep -v '^PASS ' out/csharp-tests.log
[ "$rc" -eq 0 ] || exit "$rc"
echo "== Python simulator, co-simulation and live HTTP tests =="
python3 -W error::ResourceWarning -m unittest discover -s sim/tests -v 2> out/python-tests.log || { tail -40 out/python-tests.log; exit 1; }
tail -3 out/python-tests.log
if [ "$1" = "--mockups" ]; then
  echo "== Mock-ups =="
  mockup/build_mockups.sh
fi
