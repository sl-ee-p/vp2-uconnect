#!/usr/bin/env python3
"""Test tracks for the R1b media probe (docs/57): quiet sine-tone MP3s with ID3v2.3 tags and a small embedded cover.

  make_test_music.py OUT_DIR [--seconds S]

Writes OUT_DIR/01_*.mp3 .. 04_*.mp3 (ffmpeg). The tags are chosen so the reads can be matched to the factory Media
screen: distinct titles (one with an accented letter), one artist, one album, track numbers. Each cover is a 300x300
JPEG of a different colour, about 10-30 KB, far below the 1 MB buffer Svc.exe hands to GetAlbumArtData.
"""
import argparse
import subprocess
import tempfile
from pathlib import Path

TRACKS = [  # (file stem, title, tone Hz, cover colour)
    ("01_Uno", "Prova Uno", 330, "red"),
    ("02_Due", "Prova Due è", 440, "green"),
    ("03_Tre", "Prova Tre", 550, "blue"),
    ("04_Quattro", "Prova Quattro", 660, "orange"),
]
ARTIST = "VP2 Probe"
ALBUM = "R1b Test"


def make(out, seconds=120):
    out = Path(out)
    out.mkdir(parents=True, exist_ok=True)
    made = []
    with tempfile.TemporaryDirectory() as tmp:
        for n, (stem, title, hz, colour) in enumerate(TRACKS, 1):
            cover = Path(tmp) / f"{stem}.jpg"
            subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "lavfi", "-i", f"testsrc2=s=300x300:d=1,hue=s=0",
                            "-f", "lavfi", "-i", f"color=c={colour}:s=300x300:d=1",
                            "-filter_complex", "[0][1]blend=all_mode=multiply", "-frames:v", "1", "-q:v", "5",
                            str(cover)], check=True)
            mp3 = out / f"{stem}.mp3"
            subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "lavfi", "-i", f"sine=f={hz}:d={seconds}",
                            "-i", str(cover), "-map", "0:a", "-map", "1:v", "-filter:a", "volume=-30dB",
                            "-c:a", "libmp3lame", "-b:a", "128k", "-ac", "2", "-ar", "44100", "-c:v", "copy",
                            "-id3v2_version", "3", "-metadata", f"title={title}", "-metadata", f"artist={ARTIST}",
                            "-metadata", f"album={ALBUM}", "-metadata", f"track={n}/{len(TRACKS)}",
                            "-metadata:s:v", "title=Album cover", "-metadata:s:v", "comment=Cover (front)",
                            str(mp3)], check=True)
            made.append(mp3)
    return made


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("out")
    ap.add_argument("--seconds", type=int, default=120)
    a = ap.parse_args()
    for f in make(a.out, a.seconds):
        print(f, f.stat().st_size)
