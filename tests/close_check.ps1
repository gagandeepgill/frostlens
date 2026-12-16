# Starts the built FrostLens.exe and checks that it closes cleanly:
#   1. a normal close (taskkill without /F) ends it, and its press log ends with the exit line;
#   2. "FrostLens.exe --exit" ends a running copy (exit code 0) and its log ends with the exit line;
#   3. "FrostLens.exe --exit" with none running exits 2 and starts nothing.
# Run on the Windows CI runner (fresh profile, no private data). On the owner's PC only with
# the game and the installed FrostLens closed: it refuses to run beside either. The only
# process it ever force-stops is a copy it started itself, after a check already failed.
param([string]$Exe = 'bin\FrostLens.exe', [int]$StartMs = 6000, [int]$CloseMs = 8000)
$ErrorActionPreference = 'Stop'
$exePath = (Resolve-Path $Exe).Path
if (Get-Process -Name 'PathOfExile*' -ErrorAction SilentlyContinue) { Write-Host 'close_check: Path of Exile 2 is open. Close it first.'; exit 3 }
if (Get-Process -Name 'FrostLens' -ErrorAction SilentlyContinue) { Write-Host 'close_check: a FrostLens is already running. Exit it from the tray first.'; exit 3 }
$log = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'FrostLens\log\presses.log'
$failed = 0

function Last-Line {
    if (-not (Test-Path $log)) { return '' }
    $lines = @(Get-Content $log -Encoding UTF8 | Where-Object { $_.Trim() -ne '' })
    if ($lines.Count -eq 0) { return '' }
    return $lines[-1]
}
function Start-Lens {
    $p = Start-Process -FilePath $exePath -PassThru
    $deadline = (Get-Date).AddMilliseconds($StartMs)
    while ((Get-Date) -lt $deadline -and -not $p.HasExited) {
        if ((Last-Line) -match ' start build ') { break }
        Start-Sleep -Milliseconds 200
    }
    Start-Sleep -Milliseconds 1000  # let the message loop and the tray settle
    if ($p.HasExited) { throw "FrostLens exited on its own (code $($p.ExitCode)) before the check" }
    if ((Last-Line) -notmatch ' start build ') { Write-Host "  note: no start line yet; last log line: $(Last-Line)" }
    return $p
}
# An --exit run must end by itself within 15 s. An exe that doesn't know --exit starts a full
# copy instead, which is stopped here and counted as a failure.
function Run-Exit {
    $q = Start-Process -FilePath $exePath -ArgumentList '--exit' -PassThru
    if ($q.WaitForExit(15000)) { return $q.ExitCode }
    Write-Host "  --exit did not return within 15 s (pid $($q.Id)); stopping it"
    Stop-Process -Id $q.Id -Force; $q.WaitForExit(5000) | Out-Null
    return 'hung'
}
function Wait-Gone($p) {
    return $p.WaitForExit($CloseMs)
}
function Report($name, $ok, $detail) {
    $word = if ($ok) { 'pass ' } else { 'FAIL ' }
    Write-Host "$word $name  ($detail)"
    if (-not $ok) { $script:failed++ }
}
function Cleanup($p) {
    if (-not $p.HasExited) { Write-Host "  cleanup: force-stopping the copy this check started (pid $($p.Id))"; Stop-Process -Id $p.Id -Force; $p.WaitForExit(5000) | Out-Null }
}

# 1. Normal close
$p = Start-Lens
$out = & taskkill.exe /PID $p.Id 2>&1 | Out-String
$gone = Wait-Gone $p
$last = Last-Line
Report 'taskkill without /F ends FrostLens' ($gone -and $last -match ' exit(, \d+ presses, \d+ read, \d+ missed)?$') ("taskkill said: $($out.Trim()); gone=$gone; last log line: $last")
Cleanup $p

# 2. --exit on a running copy
$p = Start-Lens
$code = Run-Exit
$gone = Wait-Gone $p
$last = Last-Line
Report 'FrostLens.exe --exit ends the running copy' ("$code" -eq '0' -and $gone -and $last -match ' exit(, \d+ presses, \d+ read, \d+ missed)?$') ("--exit code $code; gone=$gone; last log line: $last")
Cleanup $p

# 3. --exit with none running
$code = Run-Exit
$others = @(Get-Process -Name 'FrostLens' -ErrorAction SilentlyContinue)
Report 'FrostLens.exe --exit with none running' ("$code" -eq '2' -and $others.Count -eq 0) ("--exit code $code; FrostLens processes after: $($others.Count)")
foreach ($o in $others) { Write-Host "  cleanup: force-stopping pid $($o.Id)"; Stop-Process -Id $o.Id -Force }

Write-Host "close checks: $failed failed"
if ($failed) { exit 1 }
