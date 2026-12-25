#!/bin/sh
# Regenerate the Media screen design images (design.py) and mock-up screens (docs/59) with navlink/mockup/render.js.
# Needs build.sh output, python3, node, playwright-core (NODE_PATH, default /tmp/pw/node_modules) and Chromium (CHROME_PATH).
set -e
cd "$(dirname "$0")"
: "${NODE_PATH:=/tmp/pw/node_modules}"
: "${CHROME_PATH:=$HOME/.cache/ms-playwright/chromium-1255/chrome-linux64/chrome}"
export NODE_PATH CHROME_PATH
./build.sh out
rm -rf out/icons_svg out/draw mockup/out
python3 mockup/design.py out/icons_svg
mono out/Media.Harness.exe out/draw
SHEET_SCALE=1 node ../navlink/mockup/render.js out/icons_svg out/draw mockup/out "VP2Media mock-ups"
cp out/icons_svg/design_manifest.json mockup/out/design_manifest.json
