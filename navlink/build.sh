#!/bin/sh
# Build the NavLink portable core, tests and off-device harness with Mono mcs.
# Output goes to $1 (default: ./out). The core is compiled as C# ISO-2 with warnings as errors.
set -e
cd "$(dirname "$0")"
OUT="${1:-out}"
mkdir -p "$OUT"
mcs -langversion:ISO-2 -target:library -warn:4 -warnaserror -nologo -out:"$OUT/NavLink.Core.dll" core/*.cs
mcs -target:exe -nologo -r:"$OUT/NavLink.Core.dll" -out:"$OUT/NavLink.Tests.exe" tests/*.cs
mcs -target:exe -nologo -r:"$OUT/NavLink.Core.dll" -r:System.dll -out:"$OUT/NavLink.Harness.exe" harness/*.cs
echo "built: $OUT/NavLink.Core.dll NavLink.Tests.exe NavLink.Harness.exe"
