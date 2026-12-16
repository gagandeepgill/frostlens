#!/usr/bin/env bash
# Cloud (Linux + mono) run of Check.exe replay with OCR stubbed. Checks only the
# fields that need no text recognition (checked, pending); see
# docs/testing/2026-12-15-clip-replay.md. Needs: apt-get install mono-devel xvfb.
# Usage: bash tools/replay_cloud.sh <folder with .case files>
#        bash tools/replay_cloud.sh --cards <empty folder>   (draw the 1920x1080 cards first)
set -eu
here="$(cd "$(dirname "$0")/.." && pwd)"
[[ $# -eq 1 || ( $# -eq 2 && $1 == --cards ) ]] || { echo "usage: bash tools/replay_cloud.sh [--cards] <folder>" >&2; exit 2; }
out="${TMPDIR:-/tmp}/frostlens-replay-cloud"; mkdir -p "$out"
# Game (key and pointer mock) is the first part of Reader.cs; the OCR half needs WinRT.
end=$(grep -n '^class Fragment' "$here/Reader.cs" | cut -d: -f1)
head -n $((end-1)) "$here/Reader.cs" | grep -v -e '^using Windows\.' -e 'WindowsRuntime' > "$out/Game.cs"
cd "$here"
files=(GearScore.cs GearLab.cs GearStore.cs Build.cs Requirements.cs Inventory.cs InventoryHover.cs WornBounds.cs GearPick.cs
    Compare.cs Equipment.cs Reference.cs Guide.cs Targets.cs Market.cs Corners.cs Legend.cs StatGuide.cs Marks.cs Examples.cs
    Detect.cs Lens.cs LensTray.cs SavedReads.cs PressLog.cs WornReader.cs Model.cs Panel.cs Picker.cs Trace.cs PobLink.cs Health.cs ReplayChecks.cs AltSlotChecks.cs ShiftFrameChecks.cs ReplayCards.cs)
mcs -nologo -unsafe -define:TEST -codepage:utf8 -resource:rolls.tsv,rolls -resource:Exile-UI-LICENSE.txt,license \
    -r:System.Windows.Forms.dll -r:System.Drawing.dll -r:System.Security.dll -r:System.Runtime.Serialization.dll \
    -nowarn:0169,0414,0649 -main:CloudReplay -out:"$out/replay.exe" "${files[@]}" "$out/Game.cs" tools/replay_cloud/stub.cs
if [[ -n "${DISPLAY:-}" ]] || ! command -v xvfb-run >/dev/null; then exec mono "$out/replay.exe" "$@"; fi
exec xvfb-run -a mono "$out/replay.exe" "$@"
