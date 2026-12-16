"""tools/miss_sweep.py against stand-ins: a made-up press log, made-up saved reads (a few bytes of
"frame"), and two folders whose bin/Check.exe is a shell script that answers `replay` from a table.
No real log, read or build is used; nothing is captured or started.
Runs in the cloud and in Git Bash on Windows: python -I -B tests/test_miss_sweep.py"""
from pathlib import Path
import json
import os
import subprocess
import sys
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[1]
SCRIPT = ROOT / 'tools' / 'miss_sweep.py'

# Answers `Check.exe replay <folder>` like the runner: one line per case, then the totals. A case
# with no expect line is unlabelled; otherwise the result is looked up by its read folder's name in
# $FAKE_DIR/<checkout name>.tsv (default pass).
CHECK = r'''#!/usr/bin/env bash
[[ ${1:-} == replay ]] || { echo "${1:-all} checks passed"; exit 0; }
here=$(basename "$(cd "$(dirname "$0")/.." && pwd)")
table="$FAKE_DIR/$here.tsv"
root=$(cd "$2" && pwd)
n=0; p=0; r=0; w=0; u=0
echo "Replay cases from $root"
while IFS= read -r f; do
  rel=${f#$root/}
  folder=$(basename "$(dirname "$f")")
  n=$((n+1))
  if ! grep -q '^expect ' "$f"; then echo "unlabelled $rel"; u=$((u+1)); continue; fi
  res=pass
  [[ -f $table ]] && res=$(awk -v k="$folder" '$1==k{print $2}' "$table")
  [[ -n $res ]] || res=pass
  printf '%-11s%s\n' "$res" "$rel"
  case $res in pass) p=$((p+1));; retry) r=$((r+1));; WRONG) w=$((w+1));; esac
done < <(find "$root" -name '*.case' | sort)
echo "cases $n  pass $p  retry $r  WRONG $w  broken 0  unlabelled $u  retry rate $r/$((p+r+w))"
[[ $w == 0 ]]
'''

LOG = '''2026-12-16 10:00:00.000 start build f9fc721, I on, Alt on, Shift on, tracking on, reads kept
2026-12-16 10:00:05.000 I read 200 ms status 10/10 slots checked, pending none crop 20261216-100005-000-i
2026-12-16 10:00:10.000 Alt read 190 ms slot amulet, item amulet, outcome Not saved, detail Slot unclear. Reopen with I, retry Alt., status x, pending none crop 20261216-100010-000-alt
2026-12-16 10:00:14.000 Alt read 180 ms slot amulet, item amulet, outcome Saved, status x, pending none crop 20261216-100014-000-alt
2026-12-16 10:01:00.000 Alt read 190 ms slot boots, item boots, outcome Not saved, detail Slot unclear. Reopen with I, retry Alt., status x, pending none crop 20261216-100100-000-alt
2026-12-16 10:01:04.000 Alt read 180 ms slot boots, item boots, outcome Saved, status x, pending none crop 20261216-100104-000-alt
2026-12-16 10:02:00.000 Shift read 240 ms cards 2, types bow quiver, different item types, status x, pending none crop 20261216-100200-000-shift
2026-12-16 10:02:03.000 Shift read 230 ms item bow, verdict keep, worn left, status x, pending none crop 20261216-100203-000-shift
2026-12-16 10:03:00.000 Alt read 190 ms slot belt, item belt, outcome Not saved, detail Rolls unclear. Check the worn item., status x, pending none crop 20261216-100300-000-alt
2026-12-16 10:05:00.000 Alt read 190 ms slot belt, item belt, outcome Saved, status x, pending none crop 20261216-100500-000-alt
2026-12-16 10:06:00.000 Shift read 250 ms item helmet, verdict check, worn left, character asked, status x, pending none crop 20261216-100600-000-shift
2026-12-16 10:06:00.000 Shift character not shown, the comparison closed first, answer after 6210 ms
2026-12-16 10:07:00.000 Alt read dropped, key released, after 140 ms crop 20261216-100700-000-alt
2026-12-16 10:08:00.000 Alt read 190 ms slot gloves, item gloves, outcome Not saved, detail Slot unclear. Reopen with I, retry Alt., status x, pending none crop 20261216-100800-000-alt
2026-12-16 10:08:05.000 Alt read 180 ms slot gloves, item gloves, outcome Saved, status x, pending none crop 20261216-100805-000-alt
2026-12-16 10:09:00.000 character helper ready after 2840 ms
2026-12-16 10:10:00.000 exit
'''
# Saved reads present: amulet pair (miss + twin), boots pair, bow pair, belt miss (retry too late),
# the helmet character miss, the dropped Alt, and the gloves miss whose retry read rolled away.
READS = ['20261216-100010-000-alt', '20261216-100014-000-alt', '20261216-100100-000-alt',
         '20261216-100104-000-alt', '20261216-100200-000-shift', '20261216-100203-000-shift',
         '20261216-100300-000-alt', '20261216-100600-000-shift', '20261216-100700-000-alt',
         '20261216-100800-000-alt']
# Pinned by step 1, its log line rolled away.
PINNED = '20261214-090000-000-alt'


def case(folder):
    gesture = {'alt': 'Alt', 'shift': 'Shift', 'i': 'I', 'detail': 'Detail'}[folder.split('-')[3]]
    return (f'# Saved by the "Keep my last 200 reads for testing" tick. Add expect lines to label it.\n'
            f'source saved read 2026-12-16 10:00:00.000\nstamp f9fc721\nbuild 1\n'
            f'step {gesture} frame.png 100 100 game 2560 1369 at 1560 0\nobserved slot amulet\n')


class MissSweep(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        top = Path(self.tmp.name)
        self.home, self.local, self.fake = top / 'home', top / 'local', top / 'fake'
        self.fake.mkdir()
        app = self.local / 'FrostLens'
        (app / 'log').mkdir(parents=True)
        (app / 'log' / 'presses.log').write_text(LOG, encoding='utf-8')
        for name in READS:
            self.read(app / 'reads' / name)
        pinned = app / 'reads' / 'misses' / PINNED
        self.read(pinned)
        (pinned / 'read.case').write_text(case(PINNED) + 'observed outcome Not saved\nobserved miss alt-not-saved Slot unclear. Reopen with I, retry Alt.\n',
                                          encoding='utf-8')
        self.app = app
        (top / 'machine.json').write_text(json.dumps({'processes': []}), encoding='utf-8')
        self.machine = top / 'machine.json'
        self.checkouts = {}
        for name in ('installed', 'main'):
            (top / name / 'bin').mkdir(parents=True)
            (top / name / 'bin' / 'Check.exe').write_text(CHECK, encoding='utf-8', newline='\n')
            self.checkouts[name] = top / name
        self.env = dict(os.environ, FROSTLENS_DEPLOY_FAKE=str(self.machine), FROSTLENS_DEPLOY_HOME=str(self.home),
                        FROSTLENS_DEPLOY_LOCAL=str(self.local), FAKE_DIR=str(self.fake))

    def tearDown(self):
        self.tmp.cleanup()

    def read(self, folder):
        folder.mkdir(parents=True)
        (folder / 'frame.png').write_bytes(b'png ' + folder.name.encode())
        (folder / 'read.case').write_text(case(folder.name), encoding='utf-8')

    def results(self, name, rows):
        (self.fake / f'{name}.tsv').write_text(''.join(f'{k} {v}\n' for k, v in rows.items()), encoding='utf-8')

    def sweep(self, *extra, checkouts=True):
        args = [sys.executable, '-I', '-B', str(SCRIPT), *extra]
        if checkouts:
            args += ['--installed-checkout', str(self.checkouts['installed']), '--main-checkout', str(self.checkouts['main'])]
        r = subprocess.run(args, capture_output=True, text=True, encoding='utf-8', env=self.env)
        return r.returncode, r.stdout + r.stderr

    def line(self, out, folder):
        return next((l for l in out.splitlines() if l.rstrip().endswith(folder)), '')

    def test_sorts_and_labels_from_the_retry(self):
        # Amulet: installed retries, main passes -> fixed. Boots: both retry -> still missing.
        # Bow Shift: passes on both -> not reproduced.
        self.results('installed', {'20261216-100010-000-alt': 'retry', '20261216-100100-000-alt': 'retry'})
        self.results('main', {'20261216-100100-000-alt': 'retry'})
        code, out = self.sweep()
        self.assertEqual(code, 0, out)
        self.assertIn('fixed on main  [installed retry, main pass]', self.line(out, '20261216-100010-000-alt'))
        self.assertIn('still missing  [installed retry, main retry]', self.line(out, '20261216-100100-000-alt'))
        self.assertIn('not reproduced', self.line(out, '20261216-100200-000-shift'))
        # Belt: the only Saved retry came after the window, so nobody labelled it.
        self.assertIn('needs a label', self.line(out, '20261216-100300-000-alt'))
        # Gloves: the retry's saved read rolled away, so the label is not trusted.
        gloves = out.splitlines().index(self.line(out, '20261216-100800-000-alt'))
        self.assertIn("label unconfirmed (the retry's saved read is gone)", out.splitlines()[gloves])
        self.assertIn('suggested: expect saved gloves', out.splitlines()[gloves + 1])
        self.assertIn('character answer missing (not replayed)', self.line(out, '20261216-100600-000-shift'))
        self.assertIn('needs a label', self.line(out, '20261216-100700-000-alt'))
        self.assertIn('needs a label', self.line(out, PINNED))
        # The pinned read whose log line rolled away joins its kind through its "observed miss" line.
        amulet = out[out.index('  alt-amulet-not-saved-slot-unclear'):]
        self.assertIn(': 2 (builds f9fc721)', amulet.splitlines()[0])
        self.assertIn('Build f9fc721: 13 presses, 7 missed', out)

        cases = self.home / 'Documents' / 'FrostLensReplay' / 'misses'
        amulet = cases / 'alt-amulet-not-saved-slot-unclear' / '20261216-100010-000-alt'
        text = (amulet / 'read.case').read_text(encoding='utf-8')
        self.assertTrue(text.startswith('# Miss sweep'), text)
        self.assertIn('Status: fixed on main', text)
        self.assertTrue(text.rstrip().endswith('expect saved amulet'), text)
        self.assertEqual((amulet / 'frame.png').read_bytes(), b'png 20261216-100010-000-alt')
        bow = (cases / 'shift-bow-quiver-cards-different-item-types' / '20261216-100200-000-shift' / 'read.case').read_text()
        self.assertIn('expect panel shown\nexpect worn left\nexpect verdict keep', bow)
        written = sorted(p.parent.name for p in cases.rglob('read.case'))
        self.assertEqual(written, ['20261216-100010-000-alt', '20261216-100100-000-alt', '20261216-100200-000-shift'])
        # The saved reads themselves are never changed.
        self.assertNotIn('\nexpect', (self.app / 'reads' / '20261216-100010-000-alt' / 'read.case').read_text())

    def test_twin_failing_on_main_is_not_trusted(self):
        self.results('main', {'20261216-100014-000-alt': 'retry'})
        code, out = self.sweep()
        self.assertEqual(code, 0, out)
        self.assertIn("label unconfirmed (the retry's own frame fails it on main too)", self.line(out, '20261216-100010-000-alt'))
        self.assertFalse((self.home / 'Documents' / 'FrostLensReplay' / 'misses' / 'alt-amulet-not-saved-slot-unclear').exists())

    def test_existing_case_is_never_overwritten_and_kinds_are_remembered(self):
        code, out = self.sweep()
        self.assertIn('(7 new)', out)
        self.assertIn('NEW', out)
        target = self.home / 'Documents' / 'FrostLensReplay' / 'misses' / 'alt-amulet-not-saved-slot-unclear' / '20261216-100010-000-alt' / 'read.case'
        target.write_text('edited by a thread\n', encoding='utf-8')
        code, out = self.sweep()
        self.assertEqual(code, 0, out)
        self.assertIn('(0 new)', out)
        self.assertNotIn('New miss cases', out)
        self.assertEqual(target.read_text(encoding='utf-8'), 'edited by a thread\n')

    def test_owed_checks_seeded_and_ticked(self):
        code, out = self.sweep('--no-replay', checkouts=False)
        self.assertEqual(code, 0, out)
        self.assertIn('[x] I once, then Alt saves the new boots', out)
        self.assertIn('[x] character helper ready, and how long it took  (2026-12-16 10:09:00.000: character helper ready after 2840 ms)', out)
        self.assertIn('[ ] Shift + Alt on a spare bow gives an answer', out)
        owed = (self.home / 'Documents' / 'FrostLensOwedChecks.txt').read_text(encoding='utf-8')
        self.assertIn('[x] 2026-12-16 | I once, then Alt saves the new boots |', owed)
        self.assertIn('[ ] 2026-12-16 | Shift + Alt on a spare bow', owed)
        self.assertIn('not replayed', self.line(out, '20261216-100010-000-alt'))
        self.assertFalse((self.home / 'Documents' / 'FrostLensReplay').exists())

    def test_owed_check_ignores_lines_before_it_was_added(self):
        owed = self.home / 'Documents' / 'FrostLensOwedChecks.txt'
        owed.parent.mkdir(parents=True)
        owed.write_text('[ ] 2026-12-17 | helper ready | ^character helper ready\n', encoding='utf-8')
        code, out = self.sweep('--no-replay', checkouts=False)
        self.assertIn('[ ] helper ready', out)

    def test_game_open_refuses(self):
        self.machine.write_text(json.dumps({'processes': [['PathOfExile_x64.exe', '']]}), encoding='utf-8')
        code, out = self.sweep()
        self.assertEqual(code, 3, out)
        self.assertIn('Path of Exile 2 is open', out)
        self.assertFalse((self.local / 'FrostLens' / 'deploy').exists())

    def test_nothing_to_read(self):
        empty = Path(self.tmp.name) / 'empty'
        empty.mkdir()
        code, out = self.sweep('--log', str(empty), '--reads', str(empty))
        self.assertEqual(code, 2, out)

    def test_report_stays_private(self):
        code, out = self.sweep()
        reports = list((self.local / 'FrostLens' / 'deploy').glob('sweep-*-report.txt'))
        self.assertEqual(len(reports), 1)
        self.assertEqual(reports[0].read_text(encoding='utf-8').strip(), out.strip())


if __name__ == '__main__':
    unittest.main()
