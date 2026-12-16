"""FrostLens deploy gate (reliability plan, part C). Run through tools/deploy_check.sh on the owner's
PC with Path of Exile 2 closed. It reports; it never swaps, stops or starts FrostLens.

  check <commit>    CI for the commit, a clean clone and build with a matching stamp, the PC
                    checks, the replay with zero WRONG and no case worse than the installed build,
                    a backup of the saved gear, and the new build reading that backup copy with the
                    same counts as the installed build (Check.exe gear-load, read-only). One table;
                    exit 0 only when every row passes.
  verify <commit>   after the owner swapped the four files and started FrostLens again: the running
                    exe is the installed one, stamped with <commit>, identical to the build, the
                    roll-back copy is there and the saved gear is unchanged since the backup.

Options: --installed DIR (folder of the installed FrostLens.exe; default: the running FrostLens's
folder, else the folder the last check used), --replay DIR (default Documents\\FrostLensReplay),
--work DIR (where the clean clones go; default Projects under the user folder).

The report, replay output and state stay on the PC under %LOCALAPPDATA%\\FrostLens\\deploy. The
FROSTLENS_DEPLOY_* settings exist for tests/test_deploy_check.py only. Doc:
docs/testing/2026-12-15-deploy-gate.md.
"""
import argparse
import datetime
import hashlib
import json
import os
import re
import shutil
import subprocess
import sys
import urllib.request
from pathlib import Path

OWNER_REPO = 'gagandeepgill/frostlens'
REPO = os.environ.get('FROSTLENS_DEPLOY_REPO', f'https://github.com/{OWNER_REPO}.git')
API = os.environ.get('FROSTLENS_DEPLOY_API', 'https://api.github.com')
FAKE = os.environ.get('FROSTLENS_DEPLOY_FAKE')  # tests: JSON file with the process list
WINDOWS = sys.platform == 'win32' and not FAKE
SWAP_FILES = ('FrostLens.exe', 'pob_swap.py', 'pob_range.lua', 'Path-of-Upgrading-LICENSE.txt')
SAVES = ('profiles.gear', 'profiles.tsv')
BUILD_JOB = 'Build and stable checks'
POB_JOB = 'Pinned PoB engine test'
OCR_JOB = 'OCR and timing checks'
# Commits before PR 99 ran a separate OCR job that failed this case on the hosted runner only.
# From PR 99 the build job runs the OCR checks and no case is excused.
KNOWN_RUNNER_FAILS = {'Failed: advanced ranged percent recovery for belt'}
PC_CHECKS = (('gear-store', ['gear-store']), ('Check.exe', []), ('background', ['background']),
             ('gear-lab', ['gear-lab']))
RANK = {'pass': 0, 'retry': 1, 'WRONG': 2, 'broken': 2}
CASE_LINE = re.compile(r'^(pass|retry|WRONG|broken|unlabelled|skipped) +(.+?)(?: {3}\(.*\))?$')
PRESET = re.compile(r'^preset (.+): (\d+) stored, (\d+) pending, (\d+) partial$')
TOTALS = re.compile(r'^cases (\d+)\s+pass (\d+)\s+retry (\d+)\s+WRONG (\d+)\s+broken (\d+)')
STAMP = re.compile(r'^([0-9a-f]{7}) \(')
TOOLS = Path(__file__).resolve().parent


def folder(env, default):
    value = os.environ.get(env)
    return Path(value) if value else default


def windows_folder(name, fallback):
    value = os.environ.get(name)
    if value and not WINDOWS and re.match(r'^[A-Za-z]:\\', value):
        return fallback
    return Path(value) if value else fallback


HOME = folder('FROSTLENS_DEPLOY_HOME', windows_folder('USERPROFILE', Path.home()))
LOCAL = folder('FROSTLENS_DEPLOY_LOCAL', windows_folder('LOCALAPPDATA', HOME / 'AppData' / 'Local'))
APP_DATA = LOCAL / 'FrostLens'
DEPLOY_DATA = APP_DATA / 'deploy'


class Report:
    def __init__(self, title):
        self.title = title
        self.rows = []

    def add(self, name, ok, detail):
        """ok: True (pass), False (FAIL) or 'info'. Returns False only for a FAIL."""
        self.rows.append((name, 'pass' if ok is True else 'FAIL' if ok is False else ok, detail))
        return ok is not False

    def skip(self, *names):
        for name in names:
            self.rows.append((name, 'not run', 'an earlier row failed'))

    @property
    def passed(self):
        return all(r[1] in ('pass', 'ready', 'info') for r in self.rows)

    def text(self):
        width = max(len(r[0]) for r in self.rows)
        lines = [self.title, '']
        lines += [f'{n.ljust(width)}  {s.ljust(7)}  {d}' for n, s, d in self.rows]
        lines += ['', 'RESULT: ' + ('pass' if self.passed else 'FAIL')]
        return '\n'.join(lines)


def run(args, cwd=None, timeout=1800):
    if FAKE and args and Path(str(args[0])).name.lower() == 'check.exe':
        args = [bash()] + list(args)  # the test's Check.exe is a shell script
    try:
        done = subprocess.run([str(a) for a in args], cwd=cwd, capture_output=True, timeout=timeout,
                              encoding='utf-8', errors='replace')
        return done.returncode, (done.stdout or '') + (done.stderr or '')
    except (OSError, subprocess.TimeoutExpired) as e:
        return -1, f'{type(e).__name__}: {e}'


def bash():
    return shutil.which('bash') or 'bash'


def last_line(text):
    lines = [x.strip() for x in text.strip().splitlines() if x.strip()]
    return lines[-1][:120] if lines else '(no output)'


def sha256(path):
    h = hashlib.sha256()
    with open(path, 'rb') as f:
        for block in iter(lambda: f.read(1 << 20), b''):
            h.update(block)
    return h.hexdigest()


# --- the machine: processes and exe versions (stand-ins in tests) --------------------------------

def fake():
    return json.loads(Path(FAKE).read_text(encoding='utf-8'))


def processes():
    """[(lower-case name, path or '')] of running programs FrostLens cares about."""
    if not WINDOWS:
        return [(n.lower(), p) for n, p in fake().get('processes', [])]
    code, out = run(['powershell', '-NoProfile', '-Command',
                     "Get-Process -Name FrostLens -ErrorAction SilentlyContinue | ForEach-Object { $_.Path }"],
                    timeout=60)
    return [('frostlens.exe', line.strip()) for line in out.splitlines() if line.strip()] if code == 0 else []


def game_open():
    if not WINDOWS:
        return any(n.startswith('pathofexile') for n, _ in processes())
    sys.path.insert(0, str(TOOLS))
    import pc_guard  # the guard's own test: names only, unknown counts as open
    return pc_guard.game_open()


def product_version(exe):
    exe = Path(exe)
    if not exe.is_file():
        return None
    if not WINDOWS:
        side = exe.with_name(exe.name + '.version')
        return side.read_text(encoding='utf-8').strip() if side.is_file() else ''
    literal = str(exe).replace("'", "''")
    code, out = run(['powershell', '-NoProfile', '-Command',
                     f"(Get-Item -LiteralPath '{literal}').VersionInfo.ProductVersion"], timeout=60)
    return out.strip() if code == 0 else ''


def same_path(a, b):
    return os.path.normcase(os.path.normpath(str(a))) == os.path.normcase(os.path.normpath(str(b)))


# --- GitHub ------------------------------------------------------------------------------------

def api(path, raw=False):
    if not re.match(r'^https?://', API):
        file = Path(API) / path.split('?')[0]
        text = file.read_text(encoding='utf-8')
        return text if raw else json.loads(text)
    gh = shutil.which('gh')
    if gh:
        code, out = run([gh, 'api', path], timeout=120)
        if code == 0:
            return out if raw else json.loads(out)
    request = urllib.request.Request(f'{API}/{path}', headers={'Accept': 'application/vnd.github+json',
                                                               'User-Agent': 'frostlens-deploy-check'})
    with urllib.request.urlopen(request, timeout=60) as response:
        text = response.read().decode('utf-8', 'replace')
    return text if raw else json.loads(text)


def ci_rows(report, sha):
    try:
        runs = api(f'repos/{OWNER_REPO}/commits/{sha}/check-runs?per_page=100')['check_runs']
    except Exception as e:  # noqa: BLE001
        report.add('CI', False, f'could not read check runs for {sha[:7]}: {e}')
        return False
    runs = [r for r in runs if (r.get('app') or {}).get('slug') == 'github-actions']

    def find(prefix):
        found = [r for r in runs if r.get('name', '').startswith(prefix)]
        return max(found, key=lambda r: r.get('id', 0)) if found else None

    ok = True
    build = find(BUILD_JOB)
    if not build:
        ok &= report.add('CI build job', False, f'no "{BUILD_JOB}" run for {sha[:7]} (a docs-only commit runs none); '
                         'run the Windows checks workflow on main by hand, or deploy the commit that ran it')
    else:
        good = build.get('conclusion') == 'success'
        ok &= report.add('CI build job', good, f'{BUILD_JOB}: {build.get("conclusion") or build.get("status")}'
                         + ('' if good else '; re-run the workflow for this commit'))
    pob = find(POB_JOB)
    if pob:
        good = pob.get('conclusion') in ('success', 'skipped')
        ok &= report.add('CI PoB job', good, f'{POB_JOB}: {pob.get("conclusion") or pob.get("status")}')
    ocr = find(OCR_JOB)
    if not ocr:
        report.add('CI OCR job', 'info', 'no separate OCR job: since PR 99 the build job runs gear-store, Check.exe and background')
    elif ocr.get('conclusion') == 'success':
        report.add('CI OCR job', True, 'success')
    elif ocr.get('conclusion') != 'failure':
        ok &= report.add('CI OCR job', False, f'{ocr.get("conclusion") or ocr.get("status")}; wait for it or re-run')
    else:
        try:
            log = api(f'repos/{OWNER_REPO}/actions/jobs/{ocr["id"]}/logs', raw=True)
            fails = {re.sub(r'^\S+Z ', '', x).strip() for x in log.splitlines() if 'Failed:' in x}
            fails = {f[f.index('Failed:'):] for f in fails}
            unknown = sorted(fails - KNOWN_RUNNER_FAILS)
            if unknown:
                ok &= report.add('CI OCR job', False, 'new failure: ' + '; '.join(unknown)[:160])
            elif fails:
                report.add('CI OCR job', True, 'only the known runner case failed: ' + '; '.join(sorted(fails)))
            else:
                ok &= report.add('CI OCR job', False, 'failed without a "Failed:" line; read the job log')
        except Exception:  # noqa: BLE001
            report.add('CI OCR job', 'info', 'failed, log unreadable here; the PC OCR rows below judge')
    return ok


# --- clean clone and build ---------------------------------------------------------------------

def clone(work, sha):
    """A clean checkout of `sha` at work/frostlens-deploy-<short>, made or reused. (path, problem)."""
    target = work / f'frostlens-deploy-{sha[:7]}'
    if target.exists():
        code, head = run(['git', '-C', target, 'rev-parse', 'HEAD'])
        _, dirty = run(['git', '-C', target, 'status', '--porcelain', '--untracked-files=normal'])
        if code != 0 or not head.strip().startswith(sha) or dirty.strip():
            return target, f'{target} exists but is not a clean checkout of {sha[:7]}; move it away or pass --work'
        return target, None
    work.mkdir(parents=True, exist_ok=True)
    code, out = run(['git', 'clone', '--quiet', REPO, target], timeout=600)
    if code != 0:
        return target, 'git clone failed: ' + last_line(out)
    code, out = run(['git', '-C', target, '-c', 'advice.detachedHead=false', 'checkout', '--quiet', sha])
    return target, None if code == 0 else 'checkout failed: ' + last_line(out)


def build(report, checkout, sha, name, test_only=False):
    """Builds in `checkout`; returns the stamp label or None."""
    label = None
    if not test_only:
        code, out = run([bash(), 'build.sh'], cwd=checkout, timeout=900)
        m = re.search(r'^Build (.+)$', out, re.M)
        label = m.group(1).strip() if m else ''
        good = code == 0 and label.startswith(sha[:7] + ' (') and 'local changes' not in label and 'built' not in label
        if not report.add(f'{name} build', good, f'stamp "{label}"' if code == 0 else 'build.sh failed: ' + last_line(out)):
            return None
        version = product_version(checkout / 'bin' / 'FrostLens.exe')
        if not report.add(f'{name} stamp', version == label, f'Product version "{version}"'):
            return None
    code, out = run([bash(), 'build.sh', 'test'], cwd=checkout, timeout=900)
    if not report.add(f'{name} test build', code == 0, 'Check.exe built' if code == 0 else last_line(out)):
        return None
    return label or 'test'


def replay(checkout, cases, log):
    """(cases {name: result}, totals tuple or None, exit code, output)."""
    code, out = run([checkout / 'bin' / 'Check.exe', 'replay', cases], cwd=checkout, timeout=3600)
    log.write_text(out, encoding='utf-8')
    results = {}
    totals = None
    for line in out.splitlines():
        m = CASE_LINE.match(line)
        if m:
            results[m.group(2)] = m.group(1)
        t = TOTALS.match(line.strip())
        if t:
            totals = tuple(int(x) for x in t.groups())
    return results, totals, code, out


# --- modes -------------------------------------------------------------------------------------

def installed_folder(given):
    if given:
        return Path(given), 'given'
    running = [p for n, p in processes() if n == 'frostlens.exe' and p]
    if len(running) == 1:
        return Path(running[0]).parent, 'running FrostLens'
    remembered = DEPLOY_DATA / 'installed.txt'
    if remembered.is_file():
        return Path(remembered.read_text(encoding='utf-8').strip()), 'last check'
    return None, 'FrostLens is not running and no earlier check named its folder; pass --installed'


def resolve(sha_arg):
    if not re.match(r'^[0-9a-fA-F]{7,40}$', sha_arg):
        raise SystemExit(f'deploy_check: "{sha_arg}" is not a commit id')
    return sha_arg.lower()


def check(args):
    report = Report(f'FrostLens deploy check for {args.commit} ({datetime.datetime.now():%Y-%m-%d %H:%M})')
    if game_open():
        print('deploy_check: Path of Exile 2 is open (or that cannot be told). Close the game first: '
              'only the one installed FrostLens runs beside it (AGENTS.md hard rule).')
        return 3
    report.add('game closed', True, 'no PathOfExile* program running')
    work = Path(args.work) if args.work else HOME / 'Projects'
    DEPLOY_DATA.mkdir(parents=True, exist_ok=True)
    later = ['CI', 'clean build', 'PC checks', 'replay', 'installed build', 'save backup']

    old_checkout = None
    installed, how = installed_folder(args.installed)
    if not report.add('installed', installed is not None and (installed / 'FrostLens.exe').is_file(),
                      f'{installed} ({how})' if installed else how):
        report.skip(*later)
        return finish(report, None)
    old_exe = installed / 'FrostLens.exe'
    old_label = product_version(old_exe) or ''
    m = STAMP.match(old_label)
    old_sha = m.group(1) if m else None
    report.add('installed stamp', 'info', f'"{old_label or "none (before version stamps)"}"')

    checkout, problem = clone(work, args.commit)
    if problem:
        report.add('clean clone', False, problem)
        report.skip(*later)
        return finish(report, None)
    _, full = run(['git', '-C', checkout, 'rev-parse', 'HEAD'])
    sha = full.strip()
    run(['git', '-C', checkout, 'fetch', '--quiet', 'origin', 'main'], timeout=300)
    on_main, _ = run(['git', '-C', checkout, 'merge-base', '--is-ancestor', sha, 'FETCH_HEAD'])
    if not report.add('commit', on_main == 0, f'{sha[:7]} ' + ('on main' if on_main == 0 else
                      'is not on main; deploy merged commits only')):
        report.skip(*later)
        return finish(report, None)
    if any(same_path(p, checkout) for p in [installed, *installed.parents]):
        report.add('clean clone', False, 'the installed folder is inside the build folder')
        return finish(report, None)
    report.add('clean clone', True, str(checkout))

    if not ci_rows(report, sha):
        report.skip('clean build', 'PC checks', 'replay', 'save backup')
        return finish(report, None)

    label = build(report, checkout, sha, 'new')
    if not label:
        report.skip('PC checks', 'replay', 'save backup')
        return finish(report, None)

    checks_ok = True
    for name, extra in PC_CHECKS:
        code, out = run([checkout / 'bin' / 'Check.exe', *extra], cwd=checkout, timeout=1800)
        (DEPLOY_DATA / f'{sha[:7]}-{name}.txt').write_text(out, encoding='utf-8')
        checks_ok &= report.add(f'PC {name}', code == 0, last_line(out))

    cases = Path(args.replay) if args.replay else HOME / 'Documents' / 'FrostLensReplay'
    new_results = None
    if not cases.is_dir():
        report.add('replay', False, f'no replay folder at {cases}')
    else:
        new_results, totals, code, out = replay(checkout, cases, DEPLOY_DATA / f'{sha[:7]}-replay.txt')
        if totals is None:
            report.add('replay', False, 'no totals line (does this build have Check.exe replay?): ' + last_line(out))
            new_results = None
        else:
            n, p, r, w, b = totals
            report.add('replay', code == 0 and w == 0 and b == 0,
                       f'{n} cases, {p} pass, {r} retry, {w} WRONG, {b} broken (exit {code})')

    if new_results is not None:
        if old_sha is None:
            report.add('vs installed', 'info', 'installed build has no stamp; nothing to compare')
        elif old_sha == sha[:7]:
            report.add('vs installed', 'info', 'installed build is this commit')
        else:
            old_checkout, problem = clone(work, resolve_full(checkout, old_sha))
            if problem:
                old_checkout = None
                report.add('vs installed', False, problem)
            elif not build(report, old_checkout, old_sha, 'installed', test_only=True):
                old_checkout = None
            else:
                old_results, old_totals, _, _ = replay(old_checkout, cases, DEPLOY_DATA / f'{sha[:7]}-replay-{old_sha}.txt')
                if old_totals is None:
                    report.add('vs installed', 'info', f'{old_sha} has no replay mode; nothing to compare')
                else:
                    worse = sorted(c for c, res in new_results.items()
                                   if res in RANK and old_results.get(c) in RANK and RANK[res] > RANK[old_results[c]])
                    report.add('vs installed', not worse, f'no case worse than {old_sha}' if not worse else
                               f'worse than {old_sha}: ' + ', '.join(f'{c} {old_results[c]}->{new_results[c]}' for c in worse))

    state = backup(report, sha)
    if state is not None:
        gear_rows(report, state, checkout, old_checkout, old_sha, sha)
        state.update(commit=sha, label=label, installed=str(installed), old_label=old_label,
                     old_sha=old_sha, old_exe_sha256=sha256(old_exe), checkout=str(checkout),
                     new_files={f: sha256(checkout / 'bin' / f) for f in SWAP_FILES
                                if (checkout / 'bin' / f).is_file()})
        missing = [f for f in SWAP_FILES if f not in state['new_files']]
        report.add('swap files', not missing, 'missing in build: ' + ', '.join(missing) if missing else
                   ', '.join(SWAP_FILES))
    if report.passed and state is not None:
        state['passed'] = True
        (DEPLOY_DATA / f'{sha[:7]}.json').write_text(json.dumps(state, indent=1), encoding='utf-8')
        (DEPLOY_DATA / 'installed.txt').write_text(str(installed), encoding='utf-8')
    return finish(report, swap_steps(installed, checkout, old_sha or 'old', sha) if report.passed else None,
                  sha)


def gear_load(checkout, copy):
    """({preset: (stored, pending, partial)} or None, exit code, output) from Check.exe gear-load."""
    code, out = run([checkout / 'bin' / 'Check.exe', 'gear-load', copy], cwd=checkout, timeout=300)
    counts = {}
    for line in out.splitlines():
        m = PRESET.match(line.strip())
        if m:
            counts[m.group(1)] = tuple(int(x) for x in m.groups()[1:])
    return (counts if code == 0 and counts else None), code, out


def counts_text(counts):
    return ', '.join(f'{name.split(" · ")[-1]} {c[0]}' + (f' ({c[2]} partial)' if c[2] else '') for name, c in counts.items())


def gear_rows(report, state, checkout, old_checkout, old_sha, sha):
    """The new build must read the real save, from the backup copy, read-only, with the installed build's
    counts. A rename or reorder of a preset that the reader can't follow fails here, before the swap."""
    if 'profiles.gear' not in state['saves']:
        report.add('saved gear readable', 'info', 'no profiles.gear to read')
        return
    copy = Path(state['backup']) / 'profiles.gear'
    digest = state['saves']['profiles.gear']['sha256']
    new, code, out = gear_load(checkout, copy)
    if not report.add('saved gear readable', new is not None,
                      counts_text(new) if new is not None else 'the new build cannot read the saved gear: ' + last_line(out)):
        new = None
    if old_sha == sha[:7]:
        report.add('saved gear vs installed', 'info', 'installed build is this commit')
    elif old_checkout is None:
        report.add('saved gear vs installed', 'info', 'installed build not built here; nothing to compare')
    elif new is not None:
        old, code, out = gear_load(old_checkout, copy)
        if old is None:
            report.add('saved gear vs installed', 'info', f'{old_sha} has no gear-load mode; nothing to compare'
                       if code == 2 or 'Unknown Check.exe mode' in out else
                       f'{old_sha} could not read it either: ' + last_line(out))
        else:
            differ = sorted(n for n in set(new) | set(old) if new.get(n) != old.get(n))
            report.add('saved gear vs installed', not differ, f'same counts as {old_sha}' if not differ else
                       'differs from ' + old_sha + ': ' + '; '.join(f'{n} {old.get(n)}->{new.get(n)}' for n in differ))
    if sha256(copy) != digest:
        report.add('saved gear copy', False, f'gear-load changed the backup copy {copy}; the original save was not touched')


def resolve_full(checkout, short):
    code, out = run(['git', '-C', checkout, 'rev-parse', '--verify', '--quiet', short + '^{commit}'])
    return out.strip() if code == 0 else short


def backup(report, sha):
    """Copies the saves to Documents\\FrostLensBackups\\<date>-<short>, checks each copy by hash."""
    found = [APP_DATA / n for n in SAVES if (APP_DATA / n).is_file()]
    if not found:
        report.add('save backup', 'info', f'no saved gear in {APP_DATA}')
        return {'saves': {}, 'backup': None}
    stem = HOME / 'Documents' / 'FrostLensBackups' / f'{datetime.datetime.now():%Y-%m-%d-%H%M%S}-{sha[:7]}'
    target, n = stem, 1
    while target.exists():  # never write into an earlier backup
        n += 1
        target = stem.with_name(f'{stem.name}-{n}')
    target.mkdir(parents=True)
    saves = {}
    lines = []
    for path in found:
        digest = sha256(path)
        copy = target / path.name
        shutil.copy2(path, copy)
        if sha256(copy) != digest:
            report.add('save backup', False, f'copy of {path.name} does not match; nothing else to do until it does')
            return None
        saves[path.name] = {'sha256': digest, 'size': path.stat().st_size}
        lines.append(f'{digest}  {path.name}')
    (target / 'SHA256SUMS').write_text('\n'.join(lines) + '\n', encoding='utf-8')
    report.add('save backup', True, ', '.join(f'{n} {s["size"]} B' for n, s in saves.items()) + f' -> {target}')
    return {'saves': saves, 'backup': str(target)}


def swap_steps(installed, checkout, old, sha):
    lines = ['', 'Swap (by hand, game closed). First close FrostLens: '
             f'"{installed / "FrostLens.exe"}" --exit  (0 closed; 3 = too old for --exit, use the tray Exit).',
             'Nothing is deleted:']
    for f in SWAP_FILES:
        lines.append(f'  rename {installed / f}  ->  {f}.{old}-backup')
    for f in SWAP_FILES:
        lines.append(f'  copy   {checkout / "bin" / f}  ->  {installed}')
    lines += ['If a *-backup name is already taken, stop and ask: never overwrite a backup.',
              f'Then start FrostLens through Explorer: explorer.exe "{installed / "FrostLens.exe"}", and run:',
              f'  bash tools/deploy_check.sh verify {sha[:7]}',
              f'Roll back: FrostLens.exe --exit, rename each new file to <name>.{sha[:7]}-bad, then each *.{old}-backup '
              'back to its name.']
    return '\n'.join(lines)


def finish(report, extra, sha=None):
    text = report.text() + ('\n' + extra if extra else '')
    print(text)
    if sha:
        DEPLOY_DATA.mkdir(parents=True, exist_ok=True)
        (DEPLOY_DATA / f'{sha[:7]}-{report.title.split()[2]}-report.txt').write_text(text, encoding='utf-8')
    return 0 if report.passed else 1


def verify(args):
    report = Report(f'FrostLens deploy verify for {args.commit} ({datetime.datetime.now():%Y-%m-%d %H:%M})')
    file = DEPLOY_DATA / f'{args.commit[:7]}.json'
    state = json.loads(file.read_text(encoding='utf-8')) if file.is_file() else None
    if state and not state.get('commit', '').startswith(args.commit):
        state = None
    if not report.add('check passed', bool(state and state.get('passed')),
                      str(file) if state else f'no passed check for {args.commit}; run check first'):
        return finish(report, None)
    sha = state['commit']
    installed = Path(args.installed or state['installed'])
    exe = installed / 'FrostLens.exe'
    running = [p for n, p in processes() if n == 'frostlens.exe']
    report.add('running', len(running) == 1 and same_path(running[0], exe),
               f'{running[0]}' if len(running) == 1 else f'{len(running)} FrostLens running; start exactly one')
    version = product_version(exe)
    report.add('stamp', version == state['label'], f'Product version "{version}", expected "{state["label"]}"')
    for f, digest in state['new_files'].items():
        now = sha256(installed / f) if (installed / f).is_file() else 'missing'
        report.add(f'file {f}', now == digest, 'same as the checked build' if now == digest else
                   f'differs from {state["checkout"]}\\bin\\{f}')
    old = state.get('old_sha') or 'old'
    back = installed / f'FrostLens.exe.{old}-backup'
    good = back.is_file() and sha256(back) == state['old_exe_sha256']
    report.add('roll-back copy', good, str(back) if good else f'{back} missing or not the old exe')
    for name, saved in state['saves'].items():
        path = APP_DATA / name
        now = sha256(path) if path.is_file() else 'missing'
        report.add(f'save {name}', now == saved['sha256'],
                   'unchanged since the backup' if now == saved['sha256'] else
                   f'changed since the backup ({now[:12]}); backup in {state["backup"]}. Expected only if you '
                   'pressed Alt or imported since')
    return finish(report, None, sha)


def main(argv=None):
    parser = argparse.ArgumentParser(prog='deploy_check', description=__doc__.split('\n\n')[0])
    parser.add_argument('mode', choices=('check', 'verify'))
    parser.add_argument('commit')
    parser.add_argument('--installed')
    parser.add_argument('--replay')
    parser.add_argument('--work')
    args = parser.parse_args(argv)
    args.commit = resolve(args.commit)
    return check(args) if args.mode == 'check' else verify(args)


if __name__ == '__main__':
    sys.exit(main())
