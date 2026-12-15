#!/usr/bin/env bash
# Test screen recording for FrostLens: the one capture a Claude session may start beside Path of
# Exile 2, and only after the owner asked for it in the thread (AGENTS.md hard rule).
#
#   bash tools/record.sh start [minutes]   record the screen, 1 to 30 minutes (default 10)
#   bash tools/record.sh stop              end the recording this script started
#   bash tools/record.sh status            say whether one is running and where it goes
#
# Fixed settings: the whole desktop at 10 fps, video only, H.264 in MKV (playable even when stopped
# hard), into %USERPROFILE%\Videos\FrostLensCaptures, never inside a git checkout. ffmpeg runs in
# the background at below-normal priority with no input: it reads no keys and sends none, and
# nothing here touches the game window or its process. One recording at a time. The clip stays on
# the PC: never commit it or copy it into project files.
#
# The PC guard (tools/pc_guard.py) lets exactly this script through while the game runs, with the
# arguments above and no NAME=value settings in front. The FROSTLENS_RECORD_* settings below exist
# for tests/test_record.py only.
set -u

FPS=10
DEFAULT_MINUTES=10
MAX_MINUTES=30

windows=false
[[ ${OS:-} == Windows_NT ]] && windows=true

if $windows; then
  home=$(cygpath -u "${USERPROFILE:-$HOME}" 2>/dev/null || echo "$HOME")
  local_data=$(cygpath -u "${LOCALAPPDATA:-$HOME/AppData/Local}" 2>/dev/null || echo "$HOME/AppData/Local")
else
  home=$HOME
  local_data=${XDG_STATE_HOME:-$HOME/.local/state}
fi
out_dir=${FROSTLENS_RECORD_OUT:-$home/Videos/FrostLensCaptures}
state_dir=${FROSTLENS_RECORD_STATE:-$local_data/FrostLens/record}
ffmpeg=${FROSTLENS_FFMPEG:-ffmpeg}
state=$state_dir/record.state   # line 1: pid, line 2: program name, line 3: clip path, line 4: end time
log=$state_dir/record.log

say() { printf '%s\n' "$*"; }
fail() { printf 'record.sh: %s\n' "$*" >&2; exit 1; }

usage() {
  fail "usage: bash tools/record.sh start [minutes 1-$MAX_MINUTES] | stop | status"
}

# The Windows program name behind a pid, or nothing when no such program runs.
image_of() {
  if $windows; then
    tasklist //FI "PID eq $1" //FO CSV //NH 2>/dev/null | tr -d '\r' | awk -F'","' 'NF > 1 { sub(/^"/, "", $1); print tolower($1); exit }'
  else
    [[ -r /proc/$1/comm ]] && tr '[:upper:]' '[:lower:]' < "/proc/$1/comm"
  fi
}

# Prints the saved pid, program and clip when the recording they name still runs; otherwise
# removes a stale state file and prints nothing.
running() {
  [[ -f $state ]] || return 1
  local pid image clip until
  { read -r pid; read -r image; read -r clip; read -r until; } < "$state"
  if [[ $pid =~ ^[0-9]+$ && -n $image && $(image_of "$pid") == "$image" ]]; then
    printf '%s\n%s\n%s\n%s\n' "$pid" "$image" "$clip" "$until"
    return 0
  fi
  rm -f "$state"
  return 1
}

inside_checkout() {
  git -C "$1" rev-parse --is-inside-work-tree >/dev/null 2>&1
}

start() {
  local minutes=${1:-$DEFAULT_MINUTES}
  [[ $minutes =~ ^[0-9]+$ ]] && (( 10#$minutes >= 1 && 10#$minutes <= MAX_MINUTES )) ||
    fail "minutes must be a whole number from 1 to $MAX_MINUTES (got '$minutes')"
  minutes=$((10#$minutes))
  if info=$(running); then
    fail "a recording is already running: $(sed -n 3p <<<"$info"). Stop it first."
  fi
  command -v "$ffmpeg" >/dev/null 2>&1 || fail "ffmpeg not found. Install it with the game closed (winget install Gyan.FFmpeg)."
  mkdir -p "$out_dir" "$state_dir" || fail "can't create $out_dir"
  inside_checkout "$out_dir" && fail "$out_dir is inside a git checkout; recordings stay out of every repo"

  local grab
  if "$ffmpeg" -hide_banner -filters 2>/dev/null | grep -q ' ddagrab '; then
    # Desktop Duplication: the cheap Windows 10+ grabber, main monitor.
    grab=(-f lavfi -i "ddagrab=output_idx=0:framerate=$FPS,hwdownload,format=bgra")
  else
    grab=(-f gdigrab -framerate "$FPS" -draw_mouse 1 -i desktop)
  fi
  local clip
  clip=$out_dir/$(date +%Y-%m-%d_%H%M%S).mkv
  nohup "$ffmpeg" -hide_banner -nostdin -loglevel error "${grab[@]}" -t $((minutes * 60)) -an \
    -c:v libx264 -preset ultrafast -crf 30 -pix_fmt yuv420p "$clip" > "$log" 2>&1 < /dev/null &
  local pid=$!
  disown 2>/dev/null || true
  sleep 1
  if $windows; then
    # Git Bash numbers its own processes; Windows tools need the Windows pid, read once the
    # program has started.
    pid=$(cat "/proc/$pid/winpid" 2>/dev/null) || fail "ffmpeg stopped at once: $(tail -n 3 "$log" 2>/dev/null | tr '\n' ' ')"
  fi
  local image
  image=$(image_of "$pid")
  [[ -n $image ]] || fail "ffmpeg (pid $pid) is not running: $(tail -n 3 "$log" 2>/dev/null | tr '\n' ' ')"
  if $windows; then
    powershell -NoProfile -Command "(Get-Process -Id $pid).PriorityClass = 'BelowNormal'" >/dev/null 2>&1 || true
  fi
  local until
  until=$(date -d "+$minutes minutes" +%H:%M 2>/dev/null || echo "in $minutes min")
  printf '%s\n%s\n%s\n%s\n' "$pid" "$image" "$clip" "$until" > "$state"
  say "Recording the screen at $FPS fps for up to $minutes min (until $until): $clip"
}

stop() {
  local info
  if ! info=$(running); then
    say "No recording is running."
    return 0
  fi
  local pid clip
  pid=$(sed -n 1p <<<"$info")
  clip=$(sed -n 3p <<<"$info")
  if $windows; then
    taskkill //PID "$pid" //F >/dev/null 2>&1
  else
    kill "$pid" 2>/dev/null
  fi
  for _ in 1 2 3 4 5 6 7 8 9 10; do
    [[ -n $(image_of "$pid") ]] || break
    sleep 0.5
  done
  [[ -z $(image_of "$pid") ]] || fail "recording $pid did not stop"
  rm -f "$state"
  say "Stopped. Clip: $clip"
}

status() {
  local info
  if info=$(running); then
    say "Recording until $(sed -n 4p <<<"$info"): $(sed -n 3p <<<"$info")"
  else
    say "No recording is running. Clips go to $out_dir"
  fi
}

case "${1:-}" in
  start) (( $# <= 2 )) || usage; start "${2:-}" ;;
  stop) (( $# == 1 )) || usage; stop ;;
  status) (( $# == 1 )) || usage; status ;;
  *) usage ;;
esac
