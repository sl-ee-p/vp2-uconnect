#!/bin/bash
# Public repo: look for VINs and Bluetooth MACs in everything that would be pushed (changed, new and committed files and
# commit messages since origin/main). Prints "clean" and exits 0, or the hits and 1.
cd "$(dirname "$0")/.." || exit 2
files=$( (git diff --name-only origin/main; git ls-files -o --exclude-standard) | sort -u)
echo "scanning $(echo "$files" | grep -c .) files"
bad=0
while IFS= read -r f; do
  [ -f "$f" ] || continue
  if [ "${f##*.}" = png ]; then src=$(strings -n 12 "$f" | grep -aE '^(tEXt|iTXt|eXIf)'); else src=$(tr -d '\0' < "$f"); fi
  m=$(echo "$src" | grep -aoE '\b([0-9A-Fa-f]{2}[:-]){5}[0-9A-Fa-f]{2}\b|\b[A-HJ-NPR-Z0-9]{17}\b|\b0x[0-9A-Fa-f]{12}\b|ZAR[A-Z0-9]{8,}' | grep -E '[0-9]')
  [ -n "$m" ] && { echo "HIT $f: $m"; bad=1; }
done <<< "$files"
git log origin/main..HEAD --format=%B | grep -aE '([0-9A-Fa-f]{2}:){5}|ZAR[A-Z0-9]{8,}' && bad=1
[ $bad = 0 ] && echo clean
exit $bad
