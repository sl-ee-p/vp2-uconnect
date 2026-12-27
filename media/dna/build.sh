#!/bin/sh
# The DNA pop-ups (docs/70).
#   build.sh            films as the player shows them, at real speed: docs/assets/dna-{dynamic,natural,weather}.gif, and a sheet of all pictures
#   build.sh --frames   first makes the pictures again (images/, shipped with the apps) from scenes.js and frames.json; about a minute
# Needs mono, ffmpeg, node and Chromium as ../build_mockups.sh. For --frames also DNA_FONTS, a folder with Exo 2 (SIL Open Font License, github.com/google/fonts,
# ofl/exo2) as exo2_Exo2[wght].ttf and exo2_Exo2-Italic[wght].ttf: only pictures of the letters are in the repo.
set -e
cd "$(dirname "$0")"
mkdir -p out
: "${NODE_PATH:=/tmp/pw/node_modules}"
: "${CHROME_PATH:=$HOME/.cache/ms-playwright/chromium-1255/chrome-linux64/chrome}"
export NODE_PATH CHROME_PATH
MODES="dynamic natural weather"
if [ "$1" = "--frames" ]; then
  [ -d "$DNA_FONTS" ] || { echo "DNA_FONTS: folder with Exo 2"; exit 2; }
  rm -rf out/frames
  for m in $MODES; do node render.js out/frames --only=$m; done
  rm -rf images; mkdir -p images
  for f in out/frames/*.png; do ffmpeg -loglevel error -y -i "$f" -pix_fmt rgb24 -pred mixed -compression_level 9 "images/dna_$(basename "$f")"; done
fi
../drive/build.sh > out/build.log || { tail out/build.log; exit 1; }
rm -rf out/draw out/svg out/icons out/screens; mkdir -p out/svg out/icons
mono ../drive/out/Drive.Harness.exe --dna out/draw
cp images/*.png ../drive/images/*.png out/icons/
node ../../navlink/mockup/render.js out/svg out/draw out "DNA"
for m in $MODES; do
  { cat out/draw/$m.film; tail -3 out/draw/$m.film | head -1; } > out/$m.txt       # ffmpeg wants the last picture once more
  ffmpeg -loglevel error -y -f concat -safe 0 -i out/$m.txt -fps_mode vfr -enc_time_base 1/100 \
    -vf "scale=800:480:flags=neighbor,split[a][b];[a]palettegen=stats_mode=single[p];[b][p]paletteuse=new=1:dither=none" "../../docs/assets/dna-$m.gif"
done
for m in $MODES; do ffmpeg -loglevel error -y -framerate 1 -i "images/dna_${m}_%02d.png" -vf "scale=300:180,tile=11x1:padding=4" -frames:v 1 out/row_$m.png; done
ffmpeg -loglevel error -y -i out/row_dynamic.png -i out/row_natural.png -i out/row_weather.png -filter_complex vstack=3 ../../docs/assets/dna-pictures.png
ls -la ../../docs/assets/dna-*
