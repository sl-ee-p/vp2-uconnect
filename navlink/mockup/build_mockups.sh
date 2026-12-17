#!/bin/sh
# Regenerate icons and mock-up screens. Needs build.sh output, python3, node,
# playwright-core (NODE_PATH, default /tmp/pw/node_modules) and Chromium (CHROME_PATH).
set -e
cd "$(dirname "$0")/.."
: "${NODE_PATH:=/tmp/pw/node_modules}"
: "${CHROME_PATH:=$HOME/.cache/ms-playwright/chromium-1255/chrome-linux64/chrome}"
export NODE_PATH CHROME_PATH
rm -rf out/icons_svg out/draw mockup/out
python3 mockup/icons.py out/icons_svg
mono out/NavLink.Harness.exe mockup out/draw
node mockup/render.js out/icons_svg out/draw mockup/out
