#!/bin/sh
# The pop-ups (docs/70).
#   build.sh             films as the player shows them, at real speed: docs/assets/dna-{dynamic,natural,weather}.gif and ev-{warm,turbo}.gif, and a sheet of all DNA pictures; the player's table
#   build.sh --finish    first makes the pictures (images/, shipped with the app) from the rendered light in out/light
#   build.sh --render    first renders that light too: about an hour on four cores. One film only: build.sh --render dynamic
# Needs mono, ffmpeg, node and Chromium as ../build_mockups.sh. For --render and --finish: BLENDER, the folder of Blender 4.5 LTS (blender.org), and DNA_FONTS, a folder with
# these cuts of Exo 2 (SIL Open Font License, github.com/google/fonts, ofl/exo2), overlaps removed, as exo2_Exo2-NAME.ttf: Italic-ExtraBold, Italic-SemiBold, Medium, Bold.
set -e
cd "$(dirname "$0")"
mkdir -p out images
: "${NODE_PATH:=/tmp/pw/node_modules}"
: "${CHROME_PATH:=$HOME/.cache/ms-playwright/chromium-1255/chrome-linux64/chrome}"
: "${BLENDER:=$HOME/dev/blender}"
export NODE_PATH CHROME_PATH DNA_FONTS
MODES="dynamic natural weather"          # the DNA switch
EVENTS="warm turbo"                      # the engine
if [ "$1" = "--render" ]; then
  [ -d "$DNA_FONTS" ] || { echo "DNA_FONTS: folder with Exo 2"; exit 2; }
  for m in ${2:-$MODES $EVENTS}; do "$BLENDER/blender" -b --factory-startup -P studio/$m.py -- out/light; done
fi
if [ "$1" = "--render" ] || [ "$1" = "--finish" ]; then
  PYTHON=$(ls "$BLENDER"/4.*/python/bin/python3* | head -1)
  "$PYTHON" studio/finish.py out/light out/finished $MODES $EVENTS
  rm -f images/*.png
  for f in out/finished/*.png; do ffmpeg -loglevel error -y -i "$f" -pix_fmt rgb24 -pred mixed -compression_level 9 "images/$(basename "$f")"; done
fi
python3 films.py
../drive/build.sh > out/build.log || { tail out/build.log; exit 1; }
rm -rf out/draw out/svg out/icons out/screens; mkdir -p out/svg out/icons
mono ../drive/out/Drive.Harness.exe --dna out/draw
cp images/*.png ../drive/images/*.png out/icons/
node ../../navlink/mockup/render.js out/svg out/draw out "DNA"
for m in $MODES $EVENTS; do
  { cat out/draw/$m.film; tail -3 out/draw/$m.film | head -1; } > out/$m.txt       # ffmpeg wants the last picture once more
  ffmpeg -loglevel error -y -f concat -safe 0 -i out/$m.txt -fps_mode vfr -enc_time_base 1/100 \
    -vf "scale=400:240:flags=area,split[a][b];[a]palettegen=max_colors=$([ $m = turbo ] && echo 128 || echo 200):stats_mode=single[p];[b][p]paletteuse=new=1:dither=none" "../../docs/assets/$(case $m in warm|turbo) echo ev;; *) echo dna;; esac)-$m.gif"
  ffmpeg -loglevel error -y -f concat -safe 0 -i out/$m.txt -vf "fps=50,scale=800:480:flags=neighbor,format=yuv420p" -crf 14 out/$m.mp4
done
# the sheet: every picture as it stands on the screen, patches on theirs
for m in $MODES; do
  ffmpeg -loglevel error -y -f concat -safe 0 -i out/$m.txt -fps_mode passthrough -vf "select='between(n,1,14)',scale=300:180,tile=7x2:padding=4" -frames:v 1 out/row_$m.png
done
ffmpeg -loglevel error -y -i out/row_dynamic.png -i out/row_natural.png -i out/row_weather.png -filter_complex vstack=3 ../../docs/assets/dna-pictures.png
ls -la ../../docs/assets/dna-* ../../docs/assets/ev-*
