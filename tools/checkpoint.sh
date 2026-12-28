#!/bin/bash
# checkpoint.sh MESSAGE_FILE: every suite green and the leak scan clean, only then commit and push to main (about 2 min).
# Off-car only: runs no command that reaches the unit.
set -e -o pipefail
cd "$(dirname "$0")/.."
[ -s "$1" ] || { echo "usage: checkpoint.sh MESSAGE_FILE"; exit 2; }
L=$(mktemp -d)
trap 'rm -rf "$L"' EXIT
./media/run_tests.sh --mockups > "$L/media" 2>&1 || { tail -30 "$L/media"; exit 1; }
grep -E "passed|overflows" "$L/media"
python3 -m unittest discover -s tools/tests > "$L/tools" 2>&1 || { grep -E "^(FAIL|ERROR|Ran|[A-Za-z]*Error)" "$L/tools"; exit 1; }
grep -E "^(Ran|OK)" "$L/tools"
tools/leakscan.sh
git add -A README.md LICENSE HANDOFF.md docs media navlink src tools
git commit -qF "$1"
git push -q origin main
git status -sb | head -5
git log -1 --format='%h %s'
