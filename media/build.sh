#!/bin/sh
# Build the Media screen core (docs/59), its tests and the mock-up harness with Mono mcs. Output in $1 (default ./out).
# The core is C# ISO-2 with warnings as errors (it also runs on the unit's .NET CF 3.5) and builds on NavLink.Core
# (DrawOp, Theme, Lang, ApproxMeasurer, Layout.Fit/Wrap).
set -e
cd "$(dirname "$0")"
OUT="${1:-out}"
mkdir -p "$OUT"
mcs -langversion:ISO-2 -target:library -warn:4 -warnaserror -nologo -out:"$OUT/NavLink.Core.dll" ../navlink/core/*.cs
mcs -langversion:ISO-2 -target:library -warn:4 -warnaserror -nologo -r:"$OUT/NavLink.Core.dll" -out:"$OUT/Media.Core.dll" core/*.cs
mcs -target:exe -nologo -r:"$OUT/NavLink.Core.dll" -r:"$OUT/Media.Core.dll" -out:"$OUT/Media.Tests.exe" \
    ../navlink/tests/TestFramework.cs tests/*.cs
mcs -target:exe -nologo -r:"$OUT/NavLink.Core.dll" -r:"$OUT/Media.Core.dll" -out:"$OUT/Media.Harness.exe" \
    harness/*.cs tests/MediaTests.cs tests/RadioTests.cs tests/MotionTests.cs tests/BudgetTests.cs tests/PaintTests.cs tests/DirtyTests.cs tests/LastSongTests.cs ../navlink/tests/TestFramework.cs -main:Media.Harness.Mockups
echo "built: $OUT/Media.Core.dll Media.Tests.exe Media.Harness.exe"
