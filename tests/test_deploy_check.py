"""tools/deploy_check.py against stand-ins: a local git repo whose build.sh writes fake exes, a folder
standing in for the GitHub API and a JSON process list. Nothing is built, captured or started.
Runs in the cloud and in Git Bash on Windows: python -I -B tests/test_deploy_check.py"""
from pathlib import Path
import json
import os
import shutil
import subprocess
import sys
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[1]
SCRIPT = ROOT / 'tools' / 'deploy_check.py'
OWNER_REPO = 'gagandeepgill/frostlens'
BUILD = '''#!/usr/bin/env bash
set -eu
mkdir -p bin
sha=$(git rev-parse --short=7 HEAD)
if [[ ${1:-} == test ]]; then cp check.sh bin/Check.exe; exit 0; fi
echo "Build $sha (15 Dec 2026)"
for f in FrostLens.exe pob_swap.py pob_range.lua Path-of-Upgrading-LICENSE.txt; do echo "$f $sha" > "bin/$f"; done
if [[ -n ${FAKE_POB_SWAP:-} ]]; then cp "$FAKE_POB_SWAP" bin/pob_swap.py; fi
echo "$sha (15 Dec 2026)" > bin/FrostLens.exe.version
'''
CHECK = '''#!/usr/bin/env bash
sha=$(git rev-parse --short=7 HEAD)
if [[ ${1:-} == replay ]]; then
  f="$FAKE_DIR/replay-$sha.txt"
  if [[ $(basename "$2") == reads ]]; then
    f="$FAKE_DIR/reads-$sha.txt"
    [[ -f "$FAKE_DIR/reads-again" && -f "$FAKE_DIR/reads-$sha-again.txt" ]] && f="$FAKE_DIR/reads-$sha-again.txt"
    [[ -f $f && -f "$FAKE_DIR/reads-$sha-again.txt" ]] && touch "$FAKE_DIR/reads-again"
  fi
  [[ -f $f ]] || { echo "Unknown Check.exe mode \\"replay\\""; exit 2; }
  cat "$f"
  grep -Eq 'WRONG [1-9]|broken [1-9]' "$f" && exit 1
  exit 0
fi
if [[ ${1:-} == gear-load ]]; then
  f="$FAKE_DIR/gearload-$sha.txt"
  [[ -f $f ]] || { echo "Unknown Check.exe mode \\"gear-load\\""; exit 2; }
  [[ -n ${FAKE_GEARLOAD_TOUCH:-} ]] && echo x >> "$2"
  cat "$f"
  grep -q '^saved gear unreadable' "$f" && exit 1
  exit 0
fi
echo "${1:-all} checks passed"
exit "${FAKE_CHECK_CODE:-0}"
'''
GEAR = '''preset Ice Shot · Early: 10 stored, 1 pending, 0 partial
preset Ice Shot · Midgame: 7 stored, 0 pending, 1 partial
preset Ice Shot · Hybrid: 0 stored, 0 pending, 0 partial
preset Ice Shot · Critical: 0 stored, 0 pending, 0 partial
saved gear readable: 4 presets, 17 stored
'''
REPLAY_GOOD = '''Replay 3 cases from x
pass       alt-amulet.case   (clip1 0:10)
retry      shift-pair.case
pass       i-recheck.case
cases 3  pass 2  retry 1  WRONG 0  broken 0  unlabelled 0  retry rate 1/3
'''


def git(*args, cwd):
    return subprocess.run(['git', *args], cwd=cwd, check=True, capture_output=True, text=True).stdout.strip()


class DeployCheckTest(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        top = self.top = Path(folder.name)
        repo = self.repo = top / 'origin'
        repo.mkdir()
        git('init', '-q', '-b', 'main', cwd=repo)
        git('config', 'user.email', 't@example.com', cwd=repo)
        git('config', 'user.name', 't', cwd=repo)
        git('config', 'core.autocrlf', 'false', cwd=repo)
        (repo / 'build.sh').write_text(BUILD, newline='\n')
        (repo / 'check.sh').write_text(CHECK, newline='\n')
        (repo / '.gitignore').write_text('bin/\n')
        (repo / '.gitattributes').write_text('* text eol=lf\n')  # bash scripts survive a Windows clone
        git('add', '.', cwd=repo)
        git('commit', '-q', '-m', 'old', cwd=repo)
        self.old = git('rev-parse', 'HEAD', cwd=repo)
        (repo / 'a.txt').write_text('new\n')
        git('add', '.', cwd=repo)
        git('commit', '-q', '-m', 'new', cwd=repo)
        self.new = git('rev-parse', 'HEAD', cwd=repo)

        self.installed = top / 'installed'
        self.installed.mkdir()
        for f in ('FrostLens.exe', 'pob_swap.py', 'pob_range.lua', 'Path-of-Upgrading-LICENSE.txt'):
            (self.installed / f).write_text(f'{f} {self.old[:7]}\n')
        (self.installed / 'FrostLens.exe.version').write_text(f'{self.old[:7]} (14 Dec 2026)\n')
        self.home = top / 'home'
        self.local = top / 'local'
        (self.local / 'FrostLens').mkdir(parents=True)
        (self.local / 'FrostLens' / 'profiles.gear').write_bytes(b'\x01secret gear')
        self.replay = top / 'replay'
        self.replay.mkdir()
        self.fake_dir = top / 'fake'
        self.fake_dir.mkdir()
        self.write_replay(self.new, REPLAY_GOOD)
        self.write_replay(self.old, REPLAY_GOOD)
        self.write_gear(self.new, GEAR)
        self.write_gear(self.old, GEAR)
        self.set_processes([['FrostLens.exe', str(self.installed / 'FrostLens.exe')]])
        self.api = top / 'api'
        self.set_ci(self.new, ocr='failure', log='2026-12-15T15:42:43.1Z Failed: advanced ranged percent recovery for belt\n')
        self.env = dict(os.environ, FROSTLENS_DEPLOY_REPO=str(repo), FROSTLENS_DEPLOY_API=str(self.api),
                        FROSTLENS_DEPLOY_FAKE=str(top / 'machine.json'), FROSTLENS_DEPLOY_HOME=str(self.home),
                        FROSTLENS_DEPLOY_LOCAL=str(self.local), FAKE_DIR=str(self.fake_dir))
        self.env.pop('FAKE_CHECK_CODE', None)
        self.env.pop('FAKE_GEARLOAD_TOUCH', None)

    def write_replay(self, sha, text):
        (self.fake_dir / f'replay-{sha[:7]}.txt').write_text(text, newline='\n')

    def write_gear(self, sha, text):
        (self.fake_dir / f'gearload-{sha[:7]}.txt').write_text(text, encoding='utf-8', newline='\n')

    def set_processes(self, processes):
        (self.top / 'machine.json').write_text(json.dumps({'processes': processes}))

    def set_ci(self, sha, build='success', pob='skipped', ocr='success', log=''):
        runs = [{'id': 3, 'name': 'Build and stable checks', 'status': 'completed', 'conclusion': build},
                {'id': 4, 'name': 'Pinned PoB engine test', 'status': 'completed', 'conclusion': pob},
                {'id': 5, 'name': 'OCR and timing checks (known runner differences)', 'status': 'completed',
                 'conclusion': ocr},
                {'id': 6, 'name': 'Docs check', 'status': 'completed', 'conclusion': 'success'}]
        if ocr is None:
            runs = [r for r in runs if r['id'] != 5]
        for r in runs:
            r['app'] = {'slug': 'github-actions'}
        runs_file = self.api / 'repos' / OWNER_REPO / 'commits' / sha / 'check-runs'
        runs_file.parent.mkdir(parents=True, exist_ok=True)
        runs_file.write_text(json.dumps({'check_runs': runs}))
        log_file = self.api / 'repos' / OWNER_REPO / 'actions' / 'jobs' / '5' / 'logs'
        log_file.parent.mkdir(parents=True, exist_ok=True)
        log_file.write_text(log)

    def deploy(self, *args):
        done = subprocess.run([sys.executable, '-I', '-B', str(SCRIPT), *args, '--replay', str(self.replay),
                               '--work', str(self.top / 'work')], capture_output=True, text=True, env=self.env,
                              timeout=300)
        return done.returncode, done.stdout + done.stderr

    def row(self, text, name):
        line = next((x for x in text.splitlines() if x.startswith(name + ' ')), None)
        self.assertIsNotNone(line, f'no row {name!r} in\n{text}')
        return line

    def swap(self):
        clone = self.top / 'work' / f'frostlens-deploy-{self.new[:7]}' / 'bin'
        for f in ('FrostLens.exe', 'pob_swap.py', 'pob_range.lua', 'Path-of-Upgrading-LICENSE.txt'):
            (self.installed / f).rename(self.installed / f'{f}.{self.old[:7]}-backup')
            shutil.copy2(clone / f, self.installed / f)
        shutil.copy2(clone / 'FrostLens.exe.version', self.installed / 'FrostLens.exe.version')

    def test_check_then_verify(self):
        code, text = self.deploy('check', self.new[:7])
        self.assertEqual(code, 0, text)
        self.assertIn('RESULT: pass', text)
        self.assertIn('3 cases, 2 pass, 1 retry, 0 WRONG, 0 broken', self.row(text, 'replay'))
        self.assertIn('pass', self.row(text, 'vs installed'))
        self.assertIn('only the known runner case', self.row(text, 'CI OCR job'))
        self.assertIn(f'rename {self.installed / "FrostLens.exe"}', text)
        self.assertIn('Early 10, Midgame 7 (1 partial), Hybrid 0, Critical 0', self.row(text, 'saved gear readable'))
        self.assertIn(f'same counts as {self.old[:7]}', self.row(text, 'saved gear vs installed'))
        backups = list((self.home / 'Documents' / 'FrostLensBackups').glob('*/profiles.gear'))
        self.assertEqual(len(backups), 1)
        self.assertEqual(backups[0].read_bytes(), b'\x01secret gear')
        self.swap()
        code, text = self.deploy('verify', self.new[:7])
        self.assertEqual(code, 0, text)
        self.assertIn('unchanged since the backup', self.row(text, 'save profiles.gear'))

    def test_second_check_reuses_clean_clones(self):
        for _ in range(2):
            code, text = self.deploy('check', self.new[:7])
            self.assertEqual(code, 0, text)
        self.assertEqual(len(list((self.home / 'Documents' / 'FrostLensBackups').iterdir())), 2, 'a backup was overwritten')

    def test_regression_against_installed_fails(self):
        self.write_replay(self.old, REPLAY_GOOD.replace('retry      shift-pair.case', 'pass       shift-pair.case'))
        self.write_replay(self.new, REPLAY_GOOD.replace('pass       i-recheck.case', 'retry      i-recheck.case'))
        code, text = self.deploy('check', self.new[:7])
        self.assertEqual(code, 1, text)
        self.assertIn('i-recheck.case pass->retry', self.row(text, 'vs installed'))
        self.assertIn('shift-pair.case pass->retry', self.row(text, 'vs installed'))
        self.assertFalse((self.local / 'FrostLens' / 'deploy' / f'{self.new[:7]}.json').exists())

    def test_wrong_case_fails(self):
        self.write_replay(self.new, REPLAY_GOOD.replace('retry      shift-pair', 'WRONG      shift-pair')
                          .replace('retry 1  WRONG 0', 'retry 0  WRONG 1'))
        code, text = self.deploy('check', self.new[:7])
        self.assertEqual(code, 1, text)
        self.assertIn('FAIL', self.row(text, 'replay'))

    def test_installed_without_replay_is_not_compared(self):
        (self.fake_dir / f'replay-{self.old[:7]}.txt').unlink()
        code, text = self.deploy('check', self.new[:7])
        self.assertEqual(code, 0, text)
        self.assertIn('has no replay mode', self.row(text, 'vs installed'))

    def test_installed_without_gear_load_is_info(self):
        (self.fake_dir / f'gearload-{self.old[:7]}.txt').unlink()
        code, text = self.deploy('check', self.new[:7])
        self.assertEqual(code, 0, text)
        self.assertIn('pass', self.row(text, 'saved gear readable'))
        self.assertIn('has no gear-load mode', self.row(text, 'saved gear vs installed'))

    def test_new_build_cannot_read_save_fails(self):
        self.write_gear(self.new, 'saved gear unreadable: InvalidDataException\n')
        code, text = self.deploy('check', self.new[:7])
        self.assertEqual(code, 1, text)
        self.assertIn('cannot read the saved gear', self.row(text, 'saved gear readable'))
        self.assertFalse((self.local / 'FrostLens' / 'deploy' / f'{self.new[:7]}.json').exists())

    def test_different_counts_fail(self):
        self.write_gear(self.new, GEAR.replace('Midgame: 7 stored', 'Midgame: 0 stored'))
        code, text = self.deploy('check', self.new[:7])
        self.assertEqual(code, 1, text)
        self.assertIn('Ice Shot · Midgame (7, 0, 1)->(0, 0, 1)', self.row(text, 'saved gear vs installed'))

    def test_gear_load_must_not_change_the_copy(self):
        self.env['FAKE_GEARLOAD_TOUCH'] = '1'
        code, text = self.deploy('check', self.new[:7])
        self.assertEqual(code, 1, text)
        self.assertIn('changed the backup copy', self.row(text, 'saved gear copy'))
        self.assertEqual((self.local / 'FrostLens' / 'profiles.gear').read_bytes(), b'\x01secret gear')

    def test_no_saved_gear_is_info(self):
        (self.local / 'FrostLens' / 'profiles.gear').unlink()
        code, text = self.deploy('check', self.new[:7])
        self.assertEqual(code, 0, text)
        self.assertIn('no profiles.gear', self.row(text, 'saved gear readable'))

    def test_game_open_stops_before_anything(self):
        self.set_processes([['PathOfExileSteam.exe', ''], ['FrostLens.exe', str(self.installed / 'FrostLens.exe')]])
        code, text = self.deploy('check', self.new[:7])
        self.assertEqual(code, 3, text)
        self.assertFalse((self.top / 'work').exists())

    def test_build_job_runs_ocr_checks(self):
        self.set_ci(self.new, ocr=None)
        code, text = self.deploy('check', self.new[:7])
        self.assertEqual(code, 0, text)
        self.assertIn('since PR 99 the build job runs', self.row(text, 'CI OCR job'))

    def test_new_ocr_failure_fails(self):
        self.set_ci(self.new, ocr='failure', log='x Failed: belt\nx Failed: inventory OCR started\n')
        code, text = self.deploy('check', self.new[:7])
        self.assertEqual(code, 1, text)
        self.assertIn('new failure', self.row(text, 'CI OCR job'))
        self.assertIn('not run', self.row(text, 'clean build'))

    def test_build_job_cancelled_fails(self):
        self.set_ci(self.new, build='cancelled')
        code, text = self.deploy('check', self.new[:7])
        self.assertEqual(code, 1, text)
        self.assertIn('re-run', self.row(text, 'CI build job'))

    def test_pc_check_failure_fails(self):
        self.env['FAKE_CHECK_CODE'] = '1'
        code, text = self.deploy('check', self.new[:7])
        self.assertEqual(code, 1, text)
        self.assertIn('FAIL', self.row(text, 'PC gear-store'))

    def test_commit_not_on_main_fails(self):
        git('checkout', '-q', '-b', 'side', cwd=self.repo)
        (self.repo / 'b.txt').write_text('side\n')
        git('add', '.', cwd=self.repo)
        git('commit', '-q', '-m', 'side', cwd=self.repo)
        side = git('rev-parse', 'HEAD', cwd=self.repo)
        git('checkout', '-q', 'main', cwd=self.repo)
        self.set_ci(side)
        code, text = self.deploy('check', side[:7])
        self.assertEqual(code, 1, text)
        self.assertIn('not on main', self.row(text, 'commit'))

    def test_dirty_clone_folder_is_refused(self):
        dirty = self.top / 'work' / f'frostlens-deploy-{self.new[:7]}'
        dirty.mkdir(parents=True)
        (dirty / 'stray.txt').write_text('x')
        code, text = self.deploy('check', self.new[:7])
        self.assertEqual(code, 1, text)
        self.assertIn('not a clean checkout', self.row(text, 'clean clone'))
        self.assertTrue((dirty / 'stray.txt').exists())

    def test_verify_before_swap_fails(self):
        code, text = self.deploy('check', self.new[:7])
        self.assertEqual(code, 0, text)
        code, text = self.deploy('verify', self.new[:7])
        self.assertEqual(code, 1, text)
        self.assertIn('FAIL', self.row(text, 'stamp'))
        self.assertIn('FAIL', self.row(text, 'roll-back copy'))

    def test_verify_sees_changed_save_and_second_copy(self):
        code, text = self.deploy('check', self.new[:7])
        self.assertEqual(code, 0, text)
        self.swap()
        (self.local / 'FrostLens' / 'profiles.gear').write_bytes(b'changed')
        self.set_processes([['FrostLens.exe', str(self.installed / 'FrostLens.exe')],
                            ['FrostLens.exe', str(self.top / 'other' / 'FrostLens.exe')]])
        code, text = self.deploy('verify', self.new[:7])
        self.assertEqual(code, 1, text)
        self.assertIn('changed since the backup', self.row(text, 'save profiles.gear'))
        self.assertIn('2 FrostLens running', self.row(text, 'running'))

    def test_verify_without_check_fails(self):
        code, text = self.deploy('verify', self.new[:7])
        self.assertEqual(code, 1, text)
        self.assertIn('run check first', self.row(text, 'check passed'))

    def test_pc_guard_lets_the_gate_run(self):
        sys.path.insert(0, str(ROOT / 'tools'))
        import pc_guard
        for open_now in (False, True):
            self.assertEqual(pc_guard.why_refused('bash tools/deploy_check.sh check 1234567', str(ROOT), open_now,
                                                  used=lambda p: False), (None, False))


    # --- miss-loop rows (tools/miss_sweep.py, miss cases, real reads, character, link, owed) ----------

    def test_miss_case_worse_than_installed_fails(self):
        line = 'retry      misses/alt-amulet/20261216-100010-000-alt/read.case   (saved read)\n'
        self.write_replay(self.new, REPLAY_GOOD.replace('cases 3', line + 'cases 4'))
        self.write_replay(self.old, REPLAY_GOOD.replace('cases 3', line.replace('retry ', 'pass  ') + 'cases 4'))
        code, text = self.deploy('check', self.new[:7])
        self.assertEqual(code, 1, text)
        self.assertIn('FAIL', self.row(text, 'miss cases'))
        self.assertIn('worse than', self.row(text, 'miss cases'))

    def test_open_miss_is_listed_not_failed(self):
        line = 'retry      misses\\alt-boots\\20261216-100100-000-alt\\read.case\n'
        fixed = 'pass       misses\\alt-amulet\\20261216-100010-000-alt\\read.case\n'
        self.write_replay(self.new, REPLAY_GOOD.replace('cases 3', line + fixed + 'cases 5'))
        self.write_replay(self.old, REPLAY_GOOD.replace('cases 3', line + fixed.replace('pass  ', 'retry ') + 'cases 5'))
        code, text = self.deploy('check', self.new[:7])
        self.assertEqual(code, 0, text)
        row = self.row(text, 'miss cases')
        self.assertIn('pass', row)
        self.assertIn('2 cases: 1 pass (1 fixed since', row)
        self.assertIn('1 open (missing on both)', row)

    def test_sweep_runs_before_the_replay(self):
        log = self.local / 'FrostLens' / 'log'
        log.mkdir(parents=True)
        (log / 'presses.log').write_text('2026-12-16 10:00:00.000 start build abcdef1, I on\n'
                                         '2026-12-16 10:00:05.000 Alt read 180 ms slot boots, item boots, outcome Saved, '
                                         'status x, pending none\n', encoding='utf-8')
        code, text = self.deploy('check', self.new[:7])
        self.assertEqual(code, 0, text)
        self.assertIn('0 misses in 0 kinds (0 new)', self.row(text, 'miss sweep'))
        self.assertIn('owed checks open', self.row(text, 'miss sweep'))
        self.assertLess(text.index('miss sweep '), text.index('replay '))
        self.assertTrue((self.home / 'Documents' / 'FrostLensOwedChecks.txt').is_file())

    def test_real_reads_info_until_proven_then_judged(self):
        folder = self.local / 'FrostLens' / 'reads' / '20261216-100010-000-alt'
        folder.mkdir(parents=True)
        (folder / 'read.case').write_text('step Alt frame.png 1 1\n')
        read = ('Replay 1 cases from x\nunlabelled 20261216-100010-000-alt/read.case   (saved read)\n'
                '           line 4 Alt at 1,1: checked 10, saved {}, pending none, read yes   / Saved\n'
                'cases 1  pass 0  retry 0  WRONG 0  broken 0  unlabelled 1  retry rate 0/0\n')
        for sha in (self.new, self.old):
            (self.fake_dir / f'reads-{sha[:7]}.txt').write_text(read.format('amulet'), newline='\n')
        (self.fake_dir / f'reads-{self.new[:7]}-again.txt').write_text(read.format('amulet'), newline='\n')
        code, text = self.deploy('check', self.new[:7])
        self.assertEqual(code, 0, text)
        row = self.row(text, 'real reads')
        self.assertIn('info', row)
        self.assertIn('first run: replayed twice, stable fields checked saved read', row)
        (self.fake_dir / 'reads-again').unlink(missing_ok=True)
        (self.fake_dir / f'reads-{self.new[:7]}-again.txt').unlink()
        (self.fake_dir / f'reads-{self.new[:7]}.txt').write_text(read.format('none'), newline='\n')
        code, text = self.deploy('check', self.new[:7])
        self.assertEqual(code, 1, text)
        self.assertIn('20261216-100010-000-alt saved amulet->none', self.row(text, 'real reads'))

    def test_character_rows(self):
        code, text = self.deploy('check', self.new[:7])
        self.assertIn('no preset has a PoB link', self.row(text, 'character ready'))
        app = self.local / 'FrostLens'
        (app / 'profiles.tsv').write_text('Ice Shot · Early\n', encoding='utf-8')
        (app / 'profiles.pob-link.tsv').write_text(f'Ice Shot · Early\t{self.top / "gone.xml"}\n', encoding='utf-8')
        code, text = self.deploy('check', self.new[:7])
        self.assertEqual(code, 1, text)
        self.assertIn('linked file missing (gone.xml)', self.row(text, 'character ready'))
        (app / 'profiles.tsv').write_text('Ice Shot · Midgame\n', encoding='utf-8')
        code, text = self.deploy('check', self.new[:7])
        self.assertIn('the active preset (Ice Shot · Midgame) has no PoB link', self.row(text, 'character ready'))

    def test_character_ready_times_the_helper(self):
        stub = self.top / 'stub_swap.py'
        stub.write_text(
            'from pathlib import Path\n'
            'EXILE = Path("ExileLens-pinned")\nPOB = Path("PathOfBuilding-PoE2-0.26.0")\n'
            'class _E:\n    def __enter__(self): return self\n    def __exit__(self, *a): return False\n'
            'def create_engine(): return _E()\n'
            'class Session:\n    def __init__(self, e): pass\n'
            '    def check(self, request, revision):\n'
            '        return "ready" if request.endswith(".xml\\n") and len(revision) == 44 else "bad"\n')
        self.env['FAKE_POB_SWAP'] = str(stub)
        xml = self.top / 'LabelDE.xml'
        xml.write_text('<PathOfBuilding2/>')
        app = self.local / 'FrostLens'
        (app / 'profiles.pob-link.tsv').write_text(f'Ice Shot · Early\t{xml}\n', encoding='utf-8')
        code, text = self.deploy('check', self.new[:7])
        self.assertIn('engine missing: ExileLens-pinned', self.row(text, 'character ready'))
        (self.installed / 'ExileLens-pinned' / 'src').mkdir(parents=True)
        (self.installed / 'PathOfBuilding-PoE2-0.26.0').mkdir()
        code, text = self.deploy('check', self.new[:7])
        row = self.row(text, 'character ready')
        self.assertRegex(row, r'pass +Ice Shot · Early \(LabelDE.xml\): ready, engine \d+ ms, character \d+ ms')

    def test_link_kept_and_owed_checks_in_verify(self):
        app = self.local / 'FrostLens'
        (app / 'profiles.tsv').write_text('Ice Shot · Early\n', encoding='utf-8')
        (app / 'profiles.pob-link.tsv').write_text('Ice Shot · Midgame\tC:\\b.xml\n', encoding='utf-8')
        owed = self.home / 'Documents' / 'FrostLensOwedChecks.txt'
        owed.parent.mkdir(parents=True)
        owed.write_text('[ ] 2026-12-16 | helper ready | ^character helper ready\n'
                        '[ ] 2026-12-16 | spare bow | ^Shift\\+Alt read\n', encoding='utf-8')
        (app / 'log').mkdir()
        (app / 'log' / 'presses.log').write_text('2026-12-16 10:09:00.000 character helper ready after 2840 ms\n')
        code, text = self.deploy('check', self.new[:7])
        self.assertEqual(code, 0, text)
        self.assertTrue(list((self.home / 'Documents' / 'FrostLensBackups').glob('*/profiles.pob-link.tsv')))
        self.swap()
        code, text = self.deploy('verify', self.new[:7])
        self.assertEqual(code, 0, text)
        self.assertIn('profiles.tsv, profiles.pob-link.tsv unchanged', self.row(text, 'link kept'))
        self.assertIn('1 of 2 seen in the log; next play, please: spare bow', self.row(text, 'owed checks'))
        (app / 'profiles.pob-link.tsv').unlink()
        code, text = self.deploy('verify', self.new[:7])
        self.assertEqual(code, 1, text)
        self.assertIn('profiles.pob-link.tsv missing since the backup', self.row(text, 'link kept'))


if __name__ == '__main__':
    unittest.main(verbosity=2)
