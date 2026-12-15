#!/usr/bin/env bash
# FrostLens deploy gate: run on the owner's PC in Git Bash, with Path of Exile 2 closed.
#
#   bash tools/deploy_check.sh check <commit>    every check before a swap, one table, swaps nothing
#   bash tools/deploy_check.sh verify <commit>   after the swap and a fresh start of FrostLens
#
# Options: --installed DIR, --replay DIR, --work DIR. Details: tools/deploy_check.py and
# docs/testing/2026-12-15-deploy-gate.md. It never starts, stops or swaps FrostLens.
set -u
here=$(cd "$(dirname "$0")" && pwd)
if command -v py >/dev/null 2>&1; then
  exec py -3 -I -B "$here/deploy_check.py" "$@"
elif command -v python3 >/dev/null 2>&1; then
  exec python3 -I -B "$here/deploy_check.py" "$@"
elif command -v python >/dev/null 2>&1; then
  exec python -I -B "$here/deploy_check.py" "$@"
fi
echo 'deploy_check: no Python found (install 64-bit Python 3).' >&2
exit 2
