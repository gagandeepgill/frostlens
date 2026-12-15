#!/usr/bin/env bash
set -eu
cd "$(dirname "$0")"
fx='/c/Windows/Microsoft.NET/Framework64/v4.0.30319'
sdk=$(ls -d '/c/Program Files (x86)/Windows Kits/10/UnionMetadata/'10.*/Windows.winmd | sort -V | tail -1)
mkdir -p bin
cp pob_swap.py pob_range.lua Path-of-Upgrading-LICENSE.txt bin/
opt=(); extra=()
if [[ "${1:-}" == test ]]; then extra=(Check.cs CheckFixtures.cs CompareChecks.cs VerdictChecks.cs TrackingChecks.cs HoldChecks.cs OverlayChecks.cs GuideChecks.cs GreatbowChecks.cs PartialGearChecks.cs SplitRollChecks.cs WornRetryChecks.cs CenteredSlotChecks.cs AltSlotChecks.cs GearStoreChecks.cs ReaderSpeedChecks.cs GearLabChecks.cs Preview.cs InventoryChecks.cs LossChecks.cs IdentityChecks.cs RequirementChecks.cs); opt=(-debug:pdbonly -define:TEST -t:exe -out:bin/Check.exe -main:Check); else opt=(-t:winexe -out:bin/FrostLens.exe -main:Lens); fi
"$fx/csc.exe" -nologo -resource:rolls.tsv,rolls -resource:Exile-UI-LICENSE.txt,license -optimize+ -unsafe -platform:x64 -codepage:65001 -r:"$(cygpath -w "$sdk")" -r:System.Runtime.dll -r:System.Runtime.InteropServices.WindowsRuntime.dll -r:System.Runtime.WindowsRuntime.dll -r:System.Windows.Forms.dll -r:System.Drawing.dll -r:System.Security.dll -r:System.Runtime.Serialization.dll "${opt[@]}" GearScore.cs GearLab.cs GearStore.cs Build.cs Requirements.cs Inventory.cs WornBounds.cs GearPick.cs Compare.cs Equipment.cs Reference.cs Guide.cs Targets.cs Market.cs Corners.cs Legend.cs StatGuide.cs Marks.cs Examples.cs Detect.cs Lens.cs LensTray.cs WornReader.cs Model.cs Panel.cs Picker.cs Reader.cs "${extra[@]}"
