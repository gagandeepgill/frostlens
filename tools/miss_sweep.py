"""FrostLens miss sweep (miss-loop plan, step 2). Run on the owner's PC with Path of Exile 2 closed,
at every install and when the owner says "check the log". It reports; it never starts, stops or
restarts FrostLens and never captures anything.

  python -I -B tools/miss_sweep.py [--installed-checkout DIR] [--main-checkout DIR] [--no-replay]

1. Reads only %LOCALAPPDATA%\\FrostLens\\log (presses.1.log, presses.log) and \\reads (the rolling saved
   reads and the pinned misses in reads\\misses), never the parent folder, so the saved gear stays unread.
2. Finds every miss: an Alt read that did not save, a Shift read with no comparison, a read dropped
   or failed, and a plain Shift whose character answer was not shown or fell back to the priorities.
   Groups them by kind (key, slot or item type, reason) and build stamp.
3. Labels a miss from the owner's own retry: the next press of the same key on the same slot or item
   type within --window seconds that gave a clean answer. A label counts only when the retry's own
   saved read passes with it on main (its "twin"); otherwise the miss is listed for a thread to label
   from the picture. The owner never labels.
4. Replays every miss that has a saved read with Check.exe replay on the installed build's checkout
   and on main, and sorts it: fixed on main, still missing, not reproduced, or needs a label. A kind
   no earlier sweep saw is marked new.
5. Writes each confirmed label as a case to Documents\\FrostLensReplay\\misses\\<kind>\\<read>\\ (never
   over an existing one), ticks the owed checks in Documents\\FrostLensOwedChecks.txt from the log,
   and writes the report under %LOCALAPPDATA%\\FrostLens\\deploy. Nothing goes to the repo or to
   project files.

Checkouts: by default the installed build's commit (its Product version) and origin/main are cloned
and built (build.sh test only) as Projects\\frostlens-deploy-<short>, the same clean clones the deploy
gate uses. Exit 0 report written, 2 nothing to read, 3 the game is open. Doc:
docs/testing/2026-12-16-miss-sweep.md. Tests: tests/test_miss_sweep.py (FROSTLENS_DEPLOY_* stand-ins).
"""
import argparse
import datetime
import re
import shutil
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import deploy_check as gate  # noqa: E402
import press_report as presses  # noqa: E402

READS = gate.APP_DATA / 'reads'
LOG = gate.APP_DATA / 'log'
PINNED = 'misses'  # reads\misses\<read folder>: kept outside the rolling 200 (step 1)
READ_FOLDER = re.compile(r'^(\d{4})(\d{2})(\d{2})-(\d{2})(\d{2})(\d{2})-\d{3}-(i|alt|shift|detail)(?:-\d+)?$')
GESTURE = {'I': 'I', 'Alt': 'Alt', 'Shift': 'Shift', 'Shift+Alt': 'Detail'}
KEY_OF = {'i': 'I', 'alt': 'Alt', 'shift': 'Shift', 'detail': 'Shift+Alt'}
SLOTS = ('quiver', 'helmet', 'body', 'gloves', 'boots', 'belt', 'amulet', 'ring1', 'ring2', 'bow')
OWED_SEED = '''# FrostLens owed checks: things a fix said "see this in the log" for. One per line:
#   [ ] <date added> | <what> | <pattern>
# The pattern is a Python regular expression over a press-log line after its time. The miss sweep
# ticks a line ([x]) with the first matching line logged on or after the date added. Private: stays
# on this PC.
[ ] 2026-12-16 | I once, then Alt saves the new boots | ^Alt read \\d+ ms slot boots, .*outcome Saved
[ ] 2026-12-16 | character helper ready, and how long it took | ^character helper ready after \\d+ ms
[ ] 2026-12-16 | first Shift judged by the character, and how fast | ^Shift character (swap|keep)\\b.* after \\d+ ms
[ ] 2026-12-16 | Shift + Alt on a spare bow gives an answer | ^Shift\\+Alt read \\d+ ms item bow, verdict (replace|keep|check)
'''
SHOW = 8  # misses listed per kind; the rest are counted
OWED_LINE = re.compile(r'^\[( |x)\] (\d{4}-\d{2}-\d{2}) \| (.+?) \| (.+?)(?: \| seen (.+))?$')


def when(p):
    return datetime.datetime.strptime(f'{p["day"]} {p["time"]}', '%Y-%m-%d %H:%M:%S.%f')


# --- the log -----------------------------------------------------------------------------------

def read_log(folder):
    """Press-log lines, oldest first, from presses.1.log then presses.log."""
    lines = []
    for name in ('presses.1.log', 'presses.log'):
        path = Path(folder) / name
        if path.is_file():
            lines += path.read_text(encoding='utf-8', errors='replace').splitlines()
    return lines


def parse_log(lines):
    """(presses, all parsed lines). Each press gets 'build', and a plain Shift that asked the
    character gets the answer line that followed it as 'answer'."""
    out, parsed = [], []
    build = 'unknown'
    asked = None
    for line in lines:
        p = presses.parse(line)
        if p is None:
            continue
        parsed.append(p)
        if p['kind'] == 'start':
            build = p['build']
            asked = None
            continue
        if p['kind'] == 'character':
            if asked is not None and 'answer' not in asked:
                asked['answer'] = p['outcome']
            continue
        if 'key' not in p:
            continue
        p['build'] = build
        out.append(p)
        if p['kind'] == 'read' and p['key'] == 'Shift' and p['fields'].get('character') == 'asked':
            asked = p
    return out, parsed


def character_miss(p):
    """Why the character did not judge a plain Shift, or None."""
    f = p.get('fields', {})
    said = p.get('answer') or ''
    if said.startswith('not shown'):
        return 'character not shown'
    if said.startswith('priorities'):
        return 'character ' + presses.reason(said)
    if (f.get('character') or '').startswith('priorities'):
        return 'character ' + presses.reason(f['character'])
    return None


def wrong(p):
    """press_report's went_wrong, with step 1's exceptions: a click during an Alt read, an Alt away from
    the inventory (no outcome) and a Shift with no card in view are not misses."""
    if not presses.went_wrong(p):
        return False
    if p['kind'] != 'read':
        return True
    f = p['fields']
    if p['key'] == 'Alt':
        return 'outcome' in f and not (f.get('detail') or '').startswith('Clicked')
    return bool(f.get('cards')) and not f['cards'].startswith('0')


def missed(p):
    return wrong(p) or character_miss(p) is not None


def target(fields):
    """The worn slot or item type a press was about, or None. A Shift that built no comparison
    names the cards' types instead ("bow/quiver", or "bow" when both are bows)."""
    for name in ('slot', 'item'):
        value = fields.get(name)
        if value and value != 'none':
            return value
    return '/'.join(dict.fromkeys(card_types(fields))) or None


def card_types(fields):
    m = re.search(r'\btypes ([^,]+)', fields.get('cards') or '')
    return m.group(1).split() if m else []


def why(p):
    if p['kind'] in ('dropped', 'failed'):
        return ('dropped, ' if p['kind'] == 'dropped' else '') + p['reason']
    f = p['fields']
    if not wrong(p):
        return character_miss(p)
    if f.get('detail'):
        return f.get('outcome', 'not saved') + ', ' + f['detail'].split('.')[0]
    if f.get('cards'):
        return 'cards ' + f['cards'].split(',')[-1].strip()
    return f.get('outcome') or f.get('status') or 'no answer'


def kind_of(key, what, reason):
    words = f'{key} {what or "other"} {reason}'.lower().replace('+', ' ')
    return re.sub(r'[^a-z0-9]+', '-', words).strip('-')[:64]


# --- saved reads -------------------------------------------------------------------------------

def read_case(folder):
    """{'stamp', 'gesture', 'observed': {field: value}, 'text'} of a saved read, or None."""
    case = Path(folder) / 'read.case'
    if not case.is_file() or not (Path(folder) / 'frame.png').is_file():
        return None
    text = case.read_text(encoding='utf-8', errors='replace')
    info = {'text': text, 'observed': {}, 'stamp': None, 'gesture': None, 'miss': None}
    for line in text.splitlines():
        f = line.split(None, 2)
        if not f:
            continue
        if f[0] == 'stamp' and len(f) > 1:
            info['stamp'] = f[1]
        elif f[0] == 'step' and len(f) > 1:
            info['gesture'] = f[1]
        elif f[0] == 'observed' and len(f) > 1:
            if f[1] == 'miss' and info['miss'] is None:
                info['miss'] = f[2] if len(f) > 2 else ''
            info['observed'][f[1]] = f[2] if len(f) > 2 else ''
        elif f[0] == 'expect':
            return None  # a saved read never holds expect lines; something else wrote this
    return info


def saved_reads(root):
    """{read folder name: path}: the rolling reads and the pinned misses (pinned wins)."""
    found = {}
    root = Path(root)
    for base in (root, root / PINNED):
        if base.is_dir():
            for d in base.iterdir():
                if d.is_dir() and READ_FOLDER.match(d.name):
                    found[d.name] = d
    return found


# --- labels from the owner's retry -------------------------------------------------------------

def same_target(miss, retry):
    a, b = target(miss.get('fields', {})), target(retry['fields'])
    if not a or not b:
        return False
    if '/' in a:  # cards of two types: the retry read one of them
        return b in a.split('/')
    ring = {'ring', 'ring1', 'ring2'}
    return a == b or (a in ring and b in ring and 'ring' in (a, b))


def find_retry(all_presses, i, window):
    miss = all_presses[i]
    start = when(miss)
    for q in all_presses[i + 1:]:
        if (when(q) - start).total_seconds() > window:
            return None
        if q['key'] != miss['key'] or q['kind'] != 'read' or missed(q):
            continue
        if same_target(miss, q):
            return q
    return None


def label(miss, retry):
    """Expect lines the miss's frame should give, from the retry's answer; [] when it can't say."""
    if character_miss(miss) and not wrong(miss):
        return []  # the replay has no character; the gate's character row covers it
    f = retry['fields']
    if miss['key'] == 'Alt':
        slot = f.get('slot') if f.get('slot') in SLOTS else f.get('item') if f.get('item') in SLOTS else None
        return [f'expect saved {slot}'] if slot and f.get('outcome') == 'Saved' else []
    if miss['key'] in ('Shift', 'Shift+Alt') and f.get('verdict') in ('replace', 'keep', 'check'):
        lines = ['expect panel shown']
        if f.get('worn') in ('left', 'right'):
            lines.append(f'expect worn {f["worn"]}')
        lines.append(f'expect verdict {f["verdict"]}')
        return lines
    return []


# --- owed checks -------------------------------------------------------------------------------

def tick_owed(path, parsed):
    """Ticks owed checks from the log. Returns [(done, what, seen or '')]; seeds a missing file."""
    path = Path(path)
    if not path.is_file():
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(OWED_SEED, encoding='utf-8')
    lines = path.read_text(encoding='utf-8').splitlines()
    items, changed = [], False
    for n, line in enumerate(lines):
        m = OWED_LINE.match(line.strip())
        if not m:
            continue
        done, added, what, pattern, seen = m.groups()
        if done == ' ':
            try:
                rx = re.compile(pattern)
            except re.error:
                items.append((False, what, 'pattern unreadable'))
                continue
            hit = next((p for p in parsed if p['day'] >= added and rx.search(p['text'])), None)
            if hit:
                said = re.sub(r' crop \S+$', '', hit['text'])
                seen = f'{hit["day"]} {hit["time"]}: {said[:120]}'
                lines[n] = f'[x] {added} | {what} | {pattern} | seen {seen}'
                done, changed = 'x', True
        items.append((done == 'x', what, seen or ''))
    if changed:
        path.write_text('\n'.join(lines) + '\n', encoding='utf-8')
    return items


# --- the sweep ---------------------------------------------------------------------------------

class Miss:
    def __init__(self, key, what, reason, build, at, folder=None, press=None):
        self.key, self.what, self.reason, self.build, self.at = key, what, reason, build, at
        self.kind = kind_of(key, what, reason)
        self.folder, self.press = folder, press
        self.labels, self.retry, self.twin = [], None, None
        self.status = None
        # A plain Shift that showed its comparison but not the character's answer: the replay has
        # no character, so there is nothing to replay (the gate's character row covers it).
        self.character_only = bool(press) and not wrong(press) and character_miss(press) is not None


def collect(all_presses, reads, window):
    misses, seen = [], set()
    for i, p in enumerate(all_presses):
        if not missed(p):
            continue
        folder = reads.get(p.get('crop') or '')
        m = Miss(p['key'], target(p.get('fields', {})), why(p), p['build'], f'{p["day"]} {p["time"]}', folder, p)
        retry = find_retry(all_presses, i, window)
        if retry and folder:
            m.labels = label(p, retry)
            if m.labels:
                m.retry = retry
                m.twin = reads.get(retry.get('crop') or '')
        misses.append(m)
        if folder:
            seen.add(folder.name)
    # Pinned misses whose log line has rolled away: kind from the read's own observed lines.
    for name, folder in sorted(reads.items()):
        if folder.parent.name != PINNED or name in seen:
            continue
        info = read_case(folder)
        if info is None:
            continue
        o = info['observed']
        y, mo, d, h, mi, sec, gesture = READ_FOLDER.match(name).groups()
        key = KEY_OF[gesture]
        said = info['miss']
        if said:  # step 1: "observed miss <kind>[ <detail>]", same reasons as the log's
            kind, _, detail = said.partition(' ')
            first = detail.split('.')[0]
            reason = {'alt-not-saved': 'Not saved, ' + first, 'alt-partial': 'Partial, ' + first,
                      'shift-no-compare': 'cards ' + detail.split(',')[-1].strip(),
                      'shift-character': 'character ' + presses.reason(detail.split(',')[0] if
                                                                       detail.startswith('not shown') else detail),
                      'read-dropped': 'dropped, ' + presses.reason(detail),
                      'check-failed': 'check failed ' + detail}.get(kind, kind)
        elif o.get('detail'):
            reason = o.get('outcome', 'not saved') + ', ' + o['detail'].split('.')[0]
        elif o.get('cards'):
            reason = 'cards ' + o['cards'].split(',')[-1].strip()
        elif (o.get('character') or '').startswith('priorities'):
            reason = 'character ' + presses.reason(o['character'])
        else:
            reason = o.get('outcome') or 'no answer'
        at = f'{y}-{mo}-{d} {h}:{mi}:{sec}'
        misses.append(Miss(key, target(o), reason, info['stamp'] or 'unknown', at, folder))
    return misses


def stage(misses, cases):
    """Copies each miss with a saved read (and each labelled miss's twin) into `cases`. Returns
    {case name: miss} for the misses and {case name: miss} for the twins."""
    if cases.exists():
        shutil.rmtree(cases)
    by_case, twins = {}, {}
    for m in misses:
        if not m.folder or m.character_only:
            continue
        info = read_case(m.folder)
        if info is None:
            continue
        name = f'{m.kind}/{m.folder.name}/read.case'
        write_case(cases / m.kind / m.folder.name, m.folder, info['text'], m.labels)
        by_case[name] = m
        if m.labels and m.twin and read_case(m.twin):
            write_case(cases / '_twins' / m.kind / m.twin.name, m.twin, read_case(m.twin)['text'], m.labels)
            twins[f'_twins/{m.kind}/{m.twin.name}/read.case'] = m
    return by_case, twins


def write_case(target_dir, source, text, labels, note=None):
    target_dir.mkdir(parents=True, exist_ok=True)
    shutil.copy2(Path(source) / 'frame.png', target_dir / 'frame.png')
    lines = text.rstrip('\n').splitlines()
    if note:
        lines.insert(0, note)
    (target_dir / 'read.case').write_text('\n'.join(lines + labels) + '\n', encoding='utf-8')


def replay_results(checkout, cases, log):
    if checkout is None:
        return None
    results, totals, _, out = gate.replay(Path(checkout), cases, log)
    if totals is None:
        return None
    return {k.replace('\\', '/'): v for k, v in results.items()}


def sort(misses, by_case, twins, installed, main):
    twin_ok = {m: main.get(name) == 'pass' for name, m in twins.items()} if main else {}
    for name, m in by_case.items():
        on_main = main.get(name) if main else None
        on_installed = installed.get(name) if installed else None
        m.case = name
        m.on = (on_installed, on_main)
        if main is None and installed is None:
            m.status = 'not replayed'
        elif not m.labels:
            m.status = 'needs a label'
        elif m.twin is None or main is None or m not in twin_ok:
            m.status = 'label unconfirmed (the retry\'s saved read is gone)' if m.twin is None else 'label unconfirmed'
        elif not twin_ok[m]:
            m.status = 'label unconfirmed (the retry\'s own frame fails it on main too)'
        elif on_main == 'pass':
            m.status = 'fixed on main' if on_installed not in (None, 'pass') else 'not reproduced'
        else:
            m.status = 'still missing'
    for m in misses:
        if m.status is None:
            m.status = ('character answer missing (not replayed)' if m.character_only else
                        'no saved read' if not m.folder else 'saved read unreadable')


def keep(misses, replay_dir, stamp):
    """Writes confirmed labels as cases under replay_dir\\misses\\<kind>\\. Returns the new paths."""
    written = []
    for m in misses:
        if m.status not in ('fixed on main', 'still missing', 'not reproduced'):
            continue
        target_dir = Path(replay_dir) / 'misses' / m.kind / m.folder.name
        if target_dir.exists():
            continue
        note = (f'# Miss sweep {stamp}: labelled from the owner\'s retry at {m.retry["time"]} '
                f'(saved read {m.twin.name}, which passes with these lines on main). Status: {m.status}.')
        write_case(target_dir, m.folder, read_case(m.folder)['text'], m.labels, note)
        written.append(target_dir)
    return written


def known_kinds(path, misses, today):
    """Marks new kinds and records them in the private kinds file. Returns the set of new kinds."""
    known = {}
    if path.is_file():
        for line in path.read_text(encoding='utf-8').splitlines():
            parts = line.split('\t')
            if len(parts) >= 2:
                known[parts[0]] = parts[1]
    new = {m.kind for m in misses if m.kind not in known}
    for kind in sorted(new):
        known[kind] = today
    if new:
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(''.join(f'{k}\t{v}\n' for k, v in sorted(known.items())), encoding='utf-8')
    return new


def checkouts(args, report):
    """(installed checkout or None, main checkout or None, notes)."""
    installed, main, notes = args.installed_checkout, args.main_checkout, []
    if args.no_replay:
        return None, None, ['replay skipped (--no-replay)']
    work = Path(args.work) if args.work else gate.HOME / 'Projects'
    if installed is None:
        folder, how = gate.installed_folder(args.installed)
        label = gate.product_version(folder / 'FrostLens.exe') if folder else None
        m = gate.STAMP.match(label or '')
        if not m:
            notes.append(f'installed build not replayed: {how if not folder else "no version stamp"}')
        else:
            installed = make(work, m.group(1), 'installed', report, notes)
    if main is None:
        code, out = gate.run(['git', 'ls-remote', gate.REPO, 'refs/heads/main'], timeout=120)
        sha = out.split()[0] if code == 0 and out.strip() else None
        if not sha:
            notes.append('main not replayed: git ls-remote failed: ' + gate.last_line(out))
        else:
            main = make(work, sha, 'main', report, notes)
    return installed, main, notes


def make(work, sha, name, report, notes):
    checkout, problem = gate.clone(work, sha)
    if problem:
        notes.append(f'{name} not replayed: {problem}')
        return None
    _, full = gate.run(['git', '-C', checkout, 'rev-parse', 'HEAD'])
    if not gate.build(report, checkout, full.strip(), name, test_only=True):
        notes.append(f'{name} not replayed: build.sh test failed')
        return None
    return checkout


def sweep(args):
    if gate.game_open():
        print('miss_sweep: Path of Exile 2 is open (or that cannot be told). Close the game first: only '
              'the one installed FrostLens runs beside it (AGENTS.md hard rule).')
        return 3
    log_dir = Path(args.log) if args.log else LOG
    reads_dir = Path(args.reads) if args.reads else READS
    lines = read_log(log_dir)
    reads = saved_reads(reads_dir)
    if not lines and not reads:
        print(f'miss_sweep: no press log in {log_dir} and no saved reads in {reads_dir}')
        return 2
    now = datetime.datetime.now()
    stamp = f'{now:%Y-%m-%d %H:%M}'
    all_presses, parsed = parse_log(lines)
    misses = collect(all_presses, reads, args.window)

    report = gate.Report(f'FrostLens miss sweep ({stamp})')
    installed, main, notes = (None, None, ['no misses to replay']) if not any(m.folder for m in misses) \
        else checkouts(args, report)
    work = gate.DEPLOY_DATA / f'sweep-{now:%Y%m%d-%H%M%S}'
    # One staging folder, replaced by each sweep: copies of crops must not pile up run after run.
    cases = gate.DEPLOY_DATA / 'sweep-cases'
    by_case, twins = stage(misses, cases)
    old = new = None
    if by_case:
        work.mkdir(parents=True, exist_ok=True)
        old = replay_results(installed, cases, work / 'replay-installed.txt')
        new = replay_results(main, cases, work / 'replay-main.txt')
        if installed and old is None:
            notes.append('installed build has no replay mode; not compared')
    sort(misses, by_case, twins, old, new)
    replay_dir = Path(args.replay) if args.replay else gate.HOME / 'Documents' / 'FrostLensReplay'
    written = keep(misses, replay_dir, stamp) if new is not None else []
    fresh = known_kinds(gate.DEPLOY_DATA / 'miss-kinds.tsv', misses, now.strftime('%Y-%m-%d'))
    owed = tick_owed(Path(args.owed) if args.owed else gate.HOME / 'Documents' / 'FrostLensOwedChecks.txt', parsed)

    text = render(report, all_presses, misses, fresh, written, owed, notes)
    print(text)
    gate.DEPLOY_DATA.mkdir(parents=True, exist_ok=True)
    (gate.DEPLOY_DATA / f'sweep-{now:%Y%m%d-%H%M%S}-report.txt').write_text(text, encoding='utf-8')
    return 0


def render(report, all_presses, misses, fresh, written, owed, notes):
    out = [report.title, '']
    builds = {}
    for p in all_presses:
        b = builds.setdefault(p['build'], [0, 0])
        b[0] += 1
        b[1] += missed(p)
    for b, (n, k) in builds.items():
        out.append(f'Build {b}: {n} presses, {k} missed')
    if not builds:
        out.append('No presses in the log.')
    if report.rows:
        out += ['', 'Builds for the replay:'] + ['  ' + r for r in report.text().splitlines()[2:-2]]
    for n in notes:
        out.append('Note: ' + n)
    order = ('still missing', 'fixed on main', 'not reproduced', 'needs a label', 'label unconfirmed',
             'character answer missing', 'not replayed', 'no saved read', 'saved read unreadable')
    groups = {}
    for m in misses:
        groups.setdefault(m.kind, []).append(m)
    out += ['', f'Misses: {len(misses)} in {len(groups)} kinds ({len(fresh)} new)']
    for kind in sorted(groups, key=lambda k: (min(next(i for i, o in enumerate(order) if m.status.startswith(o))
                                                    for m in groups[k]), k)):
        ms = groups[kind]
        stamps = ', '.join(sorted({m.build for m in ms}))
        out.append(f'  {kind}{"  NEW" if kind in fresh else ""}: {len(ms)} (builds {stamps})')
        shown = sorted(ms, key=lambda m: next(i for i, o in enumerate(order) if m.status.startswith(o)))
        for m in shown[:SHOW]:
            replay = ''
            if getattr(m, 'on', None) and any(m.on):
                replay = f'  [installed {m.on[0] or "-"}, main {m.on[1] or "-"}]'
            where = m.folder.name if m.folder else 'no saved read'
            out.append(f'    {m.at}  {m.status}{replay}  {where}')
            if m.status.startswith('needs a label') or m.status.startswith('label unconfirmed'):
                if m.labels:
                    out.append('      suggested: ' + '; '.join(m.labels))
        if len(ms) > SHOW:
            out.append(f'    and {len(ms) - SHOW} more')
    if written:
        out += ['', f'New miss cases ({len(written)}):'] + [f'  {w}' for w in written]
    out += ['', 'Owed checks:']
    out += [f'  [{"x" if d else " "}] {w}' + (f'  ({s})' if s else '') for d, w, s in owed] or ['  none']
    still = sum(m.status == 'still missing' for m in misses)
    fixed = sum(m.status == 'fixed on main' for m in misses)
    owing = sum(not d for d, _, _ in owed)
    # Last line: the deploy gate's "miss sweep" row shows it.
    out += ['', f'Summary: {len(misses)} misses in {len(groups)} kinds ({len(fresh)} new), {still} still missing, '
                f'{fixed} fixed on main, {len(written)} new cases, {owing} owed checks open']
    return '\n'.join(out)


def main(argv=None):
    parser = argparse.ArgumentParser(prog='miss_sweep', description=__doc__.split('\n\n')[0])
    parser.add_argument('--installed', help='folder of the installed FrostLens.exe (default: as the deploy gate)')
    parser.add_argument('--installed-checkout', help='built checkout of the installed commit')
    parser.add_argument('--main-checkout', help='built checkout of main (or the build about to be installed)')
    parser.add_argument('--work', help='where clean clones go (default Projects under the user folder)')
    parser.add_argument('--replay', help='replay folder (default Documents\\FrostLensReplay)')
    parser.add_argument('--owed', help='owed checks file (default Documents\\FrostLensOwedChecks.txt)')
    parser.add_argument('--log', help=argparse.SUPPRESS)
    parser.add_argument('--reads', help=argparse.SUPPRESS)
    parser.add_argument('--window', type=float, default=90, help='seconds to look for the retry (default 90)')
    parser.add_argument('--no-replay', action='store_true', help='tally and tick only, no builds or replay')
    return sweep(parser.parse_args(argv))


if __name__ == '__main__':
    sys.exit(main())
