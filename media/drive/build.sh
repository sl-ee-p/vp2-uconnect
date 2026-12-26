#!/bin/sh
# Drafts of the driving data screen (docs/65 D5) into out/. Needs ../build.sh output and the tools named in ../build_mockups.sh.
set -e
cd "$(dirname "$0")"
: "${NODE_PATH:=/tmp/pw/node_modules}"
: "${CHROME_PATH:=$HOME/.cache/ms-playwright/chromium-1255/chrome-linux64/chrome}"
export NODE_PATH CHROME_PATH
rm -rf out; mkdir -p out/svg
bg() { # name, top, bottom, crease colour, bonnet top, bonnet bottom ("" = no bonnet)
  { echo "<svg xmlns='http://www.w3.org/2000/svg' width='400' height='240'><defs><linearGradient id='a' x2='0' y2='1'><stop stop-color='$2'/><stop offset='1' stop-color='$3'/></linearGradient>"
    echo "<linearGradient id='b' x2='0' y2='1'><stop stop-color='$5'/><stop offset='1' stop-color='$6'/></linearGradient></defs><rect width='400' height='240' fill='url(#a)'/>"
    [ -z "$5" ] || echo "<path d='M64 0H336L262 166H138Z' fill='url(#b)'/><path d='M64 0L138 166H262L336 0' fill='none' stroke='$4' stroke-width='1.5'/>"
    echo "</svg>"; } > "out/svg/$1.svg"
}
bg bonnet_n '#1c0408' '#3a0610' '#c22a3a' '#2a050b' '#5c0c1a'
bg bonnet_d '#dfe0e5' '#cfd0d7' '#ffffff' '#fdfdfe' '#eeeef2'
bg plain_n '#1c0408' '#3a0610' '' '' ''
bg plain_d '#fafafb' '#e2e3e8' '' '' ''
mcs -nologo -r:../out/NavLink.Core.dll -r:../out/Media.Core.dll -out:../out/Sketch.exe Sketch.cs
mono ../out/Sketch.exe out/draw
node ../../navlink/mockup/render.js out/svg out/draw out "Guida: bozze, valori inventati"
python3 ../mockup/review.py out out/draw
