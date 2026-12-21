#!/bin/bash
# Phase F: off-device compile of HelloApp.cs with Mono's mcs (NOT the Microsoft csc; see docs/12 §8).
# Usage: build_hello_mcs.sh REFS_DIR OUT_DIR
#   REFS_DIR: private folder holding the 8 reference assemblies extracted from the 12.00.24.01 package (proprietary; keep outside the project)
#   OUT_DIR : output folder (HelloApp.dll is written there; do not put it in the project)
# Builds only; installs nothing and touches no device.
set -euo pipefail
refs=$1; out=$2; src="$(dirname "$0")/../src/HelloApp/HelloApp.cs"
mkdir -p "$out"; args=()
for f in GAC_MSCORLIB_V3_5_0_0_CNEUTRAL_1.DLL GAC_SYSTEM_V3_5_0_0_CNEUTRAL_1.DLL GAC_SYSTEM.DRAWING_V3_5_0_0_CNEUTRAL_1.DLL \
         GAC_SYSTEM.WINDOWS.FORMS_V3_5_0_0_CNEUTRAL_1.DLL GAC_MICROSOFT.WINDOWSCE.FORMS_V3_5_0_0_CNEUTRAL_1.DLL \
         GAC_CONTINENTAL.CONFIGURATIONLIBRARY_V1_0_0_0_CNEUTRAL_1.DLL GAC_CONTINENTAL.GUI_V1_0_0_0_CNEUTRAL_1.DLL UConnect.Utility.dll; do
  args+=("-reference:$refs/$f")
done
# The assembly name is taken from the output file name, so the output must be called HelloApp.dll.
mcs -noconfig -nostdlib+ -target:library -optimize+ -out:"$out/${OUTNAME:-HelloApp.dll}" "${args[@]}" "$src"
sha256sum "$out/${OUTNAME:-HelloApp.dll}"
