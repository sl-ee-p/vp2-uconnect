#!/bin/sh
# Regenerate the Radio screen's design images (design.py; the Media screen's are the owner's, media/cofano) and mock-up screens (docs/59) with navlink/mockup/render.js.
#   ./build_mockups.sh               the normal look; also run by run_tests.sh --mockups and checked by mockup/review.py
#   ./build_mockups.sh flat|plain    MediaLayout.Flat / Ambient off, into out/review_flat, out/review_plain (not committed)
# Needs build.sh output, python3, node, playwright-core (NODE_PATH, default /tmp/pw/node_modules) and Chromium (CHROME_PATH).
set -e
cd "$(dirname "$0")"
: "${NODE_PATH:=/tmp/pw/node_modules}"
: "${CHROME_PATH:=$HOME/.cache/ms-playwright/chromium-1255/chrome-linux64/chrome}"
export NODE_PATH CHROME_PATH
./build.sh out
MODE="$1"
DRAW="out/draw$MODE" SCREENS=mockup/out
[ -z "$MODE" ] || SCREENS="out/review_$MODE"
rm -rf out/icons_svg "$DRAW" "$SCREENS"
mkdir -p "$SCREENS/icons"
for t in night day; do for f in cofano/$t/*.png; do cp "$f" "$SCREENS/icons/cf_$(basename "$f" .png)_$(echo $t | cut -c1).png"; done; done
python3 -c 'import sys; sys.path.insert(0, "../tools"); import build_media_app; build_media_app.ring_files(sys.argv[1])' "$SCREENS/icons"
case "$MODE" in flat) python3 mockup/design.py out/icons_svg flat ;; plain) python3 mockup/design.py out/icons_svg normal ;; *) python3 mockup/design.py out/icons_svg ;; esac
mono out/Media.Harness.exe "$DRAW" $MODE
SHEET_SCALE=1 node ../navlink/mockup/render.js out/icons_svg "$DRAW" "$SCREENS" "VP2Media mock-ups${MODE:+ ($MODE)}"
cp out/icons_svg/design_manifest.json "$SCREENS/design_manifest.json"
python3 mockup/review.py "$SCREENS" "$DRAW"
