#!/bin/sh
# The driving data screen off-car (docs/65): its tests, and with --mockups its background images (images/, shipped with the app) and all
# screens (out/screens, sheets in out/). Needs mono; for --mockups also the tools named in ../build_mockups.sh.
set -e
cd "$(dirname "$0")"
R=../..
mkdir -p out
SHARED="$R/navlink/core/*.cs $R/media/core/*.cs core/*.cs $R/src/Common/SimulatedCar.cs $R/src/DriveApp/CarWorker.cs $R/src/DriveApp/TripFiles.cs $R/media/harness/DrawJson.cs harness/*.cs"
mcs -nologo -langversion:ISO-2 -warn:4 -warnaserror -out:out/Drive.Harness.exe $SHARED
mcs -nologo -main:NavLink.Tests.Runner -out:out/Drive.Tests.exe $SHARED tests/*.cs $R/navlink/tests/TestFramework.cs
mono out/Drive.Tests.exe .
[ "$1" = "--mockups" ] || exit 0
: "${NODE_PATH:=/tmp/pw/node_modules}"
: "${CHROME_PATH:=$HOME/.cache/ms-playwright/chromium-1255/chrome-linux64/chrome}"
export NODE_PATH CHROME_PATH
rm -rf out/svg out/draw out/icons out/screens; mkdir -p out/svg
bg() { # theme, ground top, ground bottom, crease, bonnet top, bonnet bottom, glow, circle's ground and rings (DriveLayout.Ground, CircleX, CircleY, CircleR)
  cat > "out/svg/dr_background_$1.svg" <<S
<svg xmlns='http://www.w3.org/2000/svg' width='400' height='240'><defs>
<linearGradient id='a' x2='0' y2='1'><stop stop-color='$2'/><stop offset='1' stop-color='$3'/></linearGradient>
<linearGradient id='b' x2='0' y2='1'><stop stop-color='$5'/><stop offset='1' stop-color='$6'/></linearGradient>
<filter id='g' x='-20%' y='-20%' width='140%' height='140%'><feGaussianBlur stdDeviation='7'/></filter></defs>
<rect width='400' height='240' fill='url(#a)'/>
<path d='M64 -4L138 135H262L336 -4' fill='none' stroke='$4' stroke-width='9' opacity='$7' filter='url(#g)'/>
<path d='M64 0H336L262 135H138Z' fill='url(#b)'/>
<path d='M64 0L138 135H262L336 0' fill='none' stroke='$4' stroke-width='1.5'/>
<circle cx='200' cy='188' r='34' fill='$8' stroke='$9' stroke-width='1.5'/>
<g fill='none' stroke='${10}'><circle cx='200' cy='188' r='15'/><path d='M200.5 154V222M166 188.5H234'/></g></svg>
S
  # the same without the circle (trip, 0-100), and with nothing but the ground and a line under the title (last trips)
  grep -v "cx='200'" "out/svg/dr_background_$1.svg" > "out/svg/dr_plain_$1.svg"; echo '</svg>' >> "out/svg/dr_plain_$1.svg"
  { grep -v "cx='200'\|M64" "out/svg/dr_background_$1.svg"; echo "<path d='M16 38.5H384' stroke='$4' opacity='0.8'/></svg>"; } > "out/svg/dr_list_$1.svg"
}
bg n '#1c0408' '#3a0610' '#c22a3a' '#2a050b' '#5c0c1a' 0.55 '#16060a' '#8a3a45' '#43202a'
bg d '#dfe0e5' '#cfd0d7' '#ffffff' '#fdfdfe' '#eeeef2' 0.9 '#f4f4f7' '#8d8e98' '#d0d1d8'
mono out/Drive.Harness.exe out/draw
mkdir -p out/icons; cp images/dr_health*.png ../parking/images/pk_*.png out/icons/      # from health/make.js and ../parking/make.js
node $R/navlink/mockup/render.js out/svg out/draw out "VP2Drive"
python3 ../mockup/review.py out out/draw
for i in background plain list; do for t in n d; do ffmpeg -loglevel error -y -i "out/icons/dr_${i}_$t.png" -pix_fmt rgb24 "images/dr_${i}_$t.png"; done; done
