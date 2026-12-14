#!/usr/bin/env bash
set -eu
cd "$(dirname "$0")"
mkdir -p ../bin
compiler='/c/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe'
args=(-nologo -optimize+ -platform:x64 -codepage:65001 -r:System.Windows.Forms.dll -r:System.Drawing.dll Compare.cs PreviewCanvas.cs Program.cs)
"$compiler" -t:exe -out:../bin/CheckConcepts.exe "${args[@]}"
../bin/CheckConcepts.exe previews
"$compiler" -t:winexe -out:../bin/FrostLens-Preview.exe "${args[@]}"
