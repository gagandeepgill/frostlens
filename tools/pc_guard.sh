#!/usr/bin/env bash
# Claude Code PreToolUse hook for shell commands: on Windows, runs pc_guard.py and passes its
# answer on (exit 2 refuses the command). Off Windows it does nothing, so cloud sessions start no
# Python per command. When the guard can't run (no Python, or it crashed) the command is refused:
# it can't tell whether Path of Exile 2 is open.
[[ ${OS:-} == Windows_NT ]] || exit 0
root=${CLAUDE_PROJECT_DIR:-$(cd "$(dirname "$0")/.." && pwd)}
guard=$root/tools/pc_guard.py
if command -v py >/dev/null 2>&1; then
  run=(py -3 -I -B "$guard")
elif command -v python >/dev/null 2>&1; then
  run=(python -I -B "$guard")
else
  echo 'PC guard refused this command: no Python found to run tools/pc_guard.py (install 64-bit Python 3).' >&2
  exit 2
fi
"${run[@]}"
code=$?
if [[ $code == 0 || $code == 2 ]]; then
  exit "$code"
fi
echo "PC guard refused this command: tools/pc_guard.py failed (exit $code), so it can't tell whether Path of Exile 2 is open." >&2
exit 2
