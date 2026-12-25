#!/bin/sh
# Build and run the Media screen core tests (Mono). Exit status is non-zero on any failure.
#   ./run_tests.sh            C# core tests
#   ./run_tests.sh --mockups  also regenerate icons, mock-up screens and the demo page (needs node + Chromium)
set -e
cd "$(dirname "$0")"
./build.sh out
echo "== Media.Core tests (Mono) =="
rc=0; mono out/Media.Tests.exe ../navlink/spec > out/csharp-tests.log || rc=$?
grep -v '^PASS ' out/csharp-tests.log
[ "$rc" -eq 0 ] || exit "$rc"
if [ "$1" = "--mockups" ]; then
  echo "== Mock-ups =="
  ./build_mockups.sh
  python3 ../tools/make_demo.py
fi
