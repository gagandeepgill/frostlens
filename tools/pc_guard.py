"""Claude Code PreToolUse hook: on a Windows PC, refuse shell commands that would run beside the
live game or change the running FrostLens.

.claude/settings.json runs this (through pc_guard.sh) before every Bash or PowerShell command. It
reads the hook's JSON on stdin. Exit 0 lets the command run; exit 2 refuses it, and the one line
on stderr tells the session why. Off Windows (cloud sessions) it exits 0 before doing anything.

Whether Path of Exile 2 is open comes from Windows' list of running programs, by name only: any
program whose name starts with PathOfExile, the test Reader.cs uses. No process is opened, so
nothing here can read game memory. When the list can't be read, the answer is yes.

Refused whether or not the game runs:
- build.sh or csc.exe in a checkout whose bin/FrostLens.exe is in use. build.sh copies the PoB
  helpers into bin/ before it compiles, which would change the running app. Build in a clean
  checkout.

Refused while the game runs:
- starting any FrostLens.exe (a second copy or a test build);
- stopping FrostLens (taskkill, Stop-Process, kill, FrostLens.exe --exit);
- Check.exe in any mode but gear-store, background, gear-lab and replay (saved frames, mocked
  keys and screen): the others open windows or are not known to be offline;
- the game's name on a line with a process tool (Get-Process, tasklist, wmic and the like);
- a screen capture, input or memory call (CopyFromScreen, SendInput, ReadProcessMemory...);
- tools/record.sh, the one capture allowed beside the game, unless it is this checkout's own copy
  run as `start [1-30]`, `stop` or `status` with nothing in the command that sets NAME=value in front
  of it or names its test settings (FROSTLENS_RECORD_*, FROSTLENS_FFMPEG). A session runs it
  only after the owner asked for a recording in the thread (AGENTS.md).
Reading files, git and gh stay allowed, and so do clean-checkout builds and the offline checks.

It reads the command's text, so it stops slips, not a script that hides what it starts. Codex
sessions do not run Claude hooks: AGENTS.md's hard rule is what covers them.
"""
import sys

if sys.platform != 'win32' and __name__ == '__main__':
    sys.exit(0)

import json  # noqa: E402
import os  # noqa: E402
import re  # noqa: E402
from pathlib import Path, PureWindowsPath  # noqa: E402

SHELLS = {'Bash', 'PowerShell'}
GAME_PREFIX = 'pathofexile'
APP = ('frostlens.exe', 'frostlens')
CHECK = ('check.exe', 'check')
OFFLINE_CHECKS = ('gear-store', 'background', 'gear-lab', 'replay')
# Commands that only read, copy or report: a name in them is not a start.
READERS = {'git', 'gh', 'cat', 'type', 'get-content', 'gc', 'head', 'tail', 'less', 'more', 'grep', 'rg',
           'findstr', 'select-string', 'sls', 'ls', 'dir', 'get-childitem', 'gci', 'echo', 'write-output',
           'write-host', 'printf', 'test-path', 'wc', 'sed', 'awk', 'jq', 'code', 'notepad', 'sha256sum',
           'get-filehash', 'certutil', 'stat', 'file', 'find', 'du', 'get-item', 'diff', 'sort', 'uniq'}
# Words in front of the program a segment really runs.
LEADERS = {'&', '.', 'call', 'start', 'start-process', 'saps', 'cmd', 'cmd.exe', '/c', '/k', 'powershell',
           'powershell.exe', 'pwsh', 'pwsh.exe', '-command', '-c', '-file', '-filepath', '-noprofile',
           '-executionpolicy', 'bypass', '-wait', '-nonewwindow', '-passthru', 'invoke-item', 'ii',
           'explorer', 'explorer.exe', 'exec', 'nohup', 'time', 'env', 'winpty', 'do', 'then', 'else',
           'if', 'while', '!', 'invoke-expression', 'iex', 'bash', 'bash.exe', 'sh', 'sh.exe', 'timeout'}
# Leaders whose next word can be a whole command in one quoted string.
NESTS = {'-command', '-c', '/c', '/k', 'invoke-expression', 'iex'}
# Leaders that start whatever program is named after them, wherever it sits among their options.
STARTERS = {'&', 'start', 'start-process', 'saps', 'cmd', 'cmd.exe', 'powershell', 'powershell.exe', 'pwsh',
            'pwsh.exe', 'invoke-item', 'ii', 'explorer', 'explorer.exe', 'exec', 'nohup', 'winpty', 'bash', 'bash.exe', 'sh', 'sh.exe',
            'timeout'}
KILLERS = re.compile(r'^(?:taskkill|stop-process|spps|kill|pkill|pskill)(?:\.exe)?\b', re.I)
LOOKUP = re.compile(r'^(?:get-process|gps|ps|get-ciminstance|gcim|get-wmiobject|gwmi|wmic|tasklist|taskkill|'
                    r'stop-process|spps|pslist|pskill|handle(?:64)?|wait-process|debug-process)(?:\.exe)?\b', re.I)
GAME = re.compile(r'path[\s_-]*of[\s_-]*exile', re.I)
FORBIDDEN = re.compile(r'CopyFromScreen|BitBlt|PrintWindow|gdigrab|ddagrab|ImageGrab|pyautogui|pynput|dxcam|'
                       r'\bmss\b|SendInput|SendKeys|keybd_event|mouse_event|SetCursorPos|ReadProcessMemory|'
                       r'WriteProcessMemory|OpenProcess|VirtualAllocEx|CreateRemoteThread|SnippingTool', re.I)
BUILDERS = re.compile(r'^(?:csc)(?:\.exe)?$', re.I)
MOVES = {'cd', 'chdir', 'pushd', 'set-location', 'sl', 'popd'}
SEGMENT = re.compile(r'\|\||&&|[|;&\n]')
TOKEN = re.compile(r'"([^"]*)"|\'([^\']*)\'|(\S+)')
RECORDER = Path(__file__).resolve().parent / 'record.sh'
RECORD_SETTINGS = re.compile(r'FROSTLENS_(?:RECORD_\w*|FFMPEG)')
RECORD_ARGS = re.compile(r'^(?:start(?: (?:[1-9]|[12]\d|30))?|stop|status)$')
RULE = 'While Path of Exile 2 runs, only the one installed FrostLens runs beside it (AGENTS.md hard rule).'


def running_names():
    """Lower-case names of every running program (Windows' process snapshot: names only), or
    None when the snapshot fails."""
    import ctypes
    from ctypes import wintypes

    class Entry(ctypes.Structure):
        _fields_ = [('dwSize', wintypes.DWORD), ('cntUsage', wintypes.DWORD),
                    ('th32ProcessID', wintypes.DWORD), ('th32DefaultHeapID', ctypes.c_size_t),
                    ('th32ModuleID', wintypes.DWORD), ('cntThreads', wintypes.DWORD),
                    ('th32ParentProcessID', wintypes.DWORD), ('pcPriClassBase', ctypes.c_long),
                    ('dwFlags', wintypes.DWORD), ('szExeFile', wintypes.WCHAR * 260)]
    kernel = ctypes.WinDLL('kernel32', use_last_error=True)
    kernel.CreateToolhelp32Snapshot.restype = wintypes.HANDLE
    kernel.CreateToolhelp32Snapshot.argtypes = [wintypes.DWORD, wintypes.DWORD]
    kernel.Process32FirstW.argtypes = kernel.Process32NextW.argtypes = [wintypes.HANDLE, ctypes.POINTER(Entry)]
    kernel.CloseHandle.argtypes = [wintypes.HANDLE]
    snapshot = kernel.CreateToolhelp32Snapshot(0x2, 0)  # TH32CS_SNAPPROCESS
    if not snapshot or snapshot == wintypes.HANDLE(-1).value:
        return None
    try:
        entry = Entry()
        entry.dwSize = ctypes.sizeof(Entry)
        names = set()
        more = kernel.Process32FirstW(snapshot, ctypes.byref(entry))
        while more:
            names.add(entry.szExeFile.lower())
            more = kernel.Process32NextW(snapshot, ctypes.byref(entry))
        return names or None
    finally:
        kernel.CloseHandle(snapshot)


def game_open(names=None):
    """True while any PathOfExile* program runs, or when that can't be told."""
    if names is None:
        try:
            names = running_names()
        except Exception:
            names = None
        if names is None:
            return True
    return any(str(name).lower().startswith(GAME_PREFIX) for name in names)


def in_use(path):
    """True when `path` is a running program's file (Windows won't open it for writing), or when
    that can't be told. A missing file is not in use. Nothing is written."""
    try:
        if not Path(path).is_file():
            return False
        os.close(os.open(str(path), os.O_RDWR))
        return False
    except OSError:
        return True


def tokens(segment):
    words = [next(g for g in m.groups() if g is not None) for m in TOKEN.finditer(segment)]
    return [w for w in (word.lstrip('({').rstrip(')};').strip('"\'') for word in words) if w]


def base(word):
    return PureWindowsPath(word.replace('/', '\\')).name.lower()


def program(words):
    """(words, position, name) of the program a segment runs: the first word that is not a
    launcher, a launcher's option or a NAME=value setting, without its path, lower case. A whole command quoted after
    -Command or /c is opened up, and its words are the ones returned."""
    nested = False
    for at, word in enumerate(words):
        if word.lower() in LEADERS or re.match(r'^(?:\w+=|-\w|\d+$)', word):
            nested = word.lower() in NESTS  # a launcher, its option, a number or NAME=value
            continue
        if nested and re.search(r'\s', word):
            return program(tokens(word))
        return words, at, base(word)
    return words, len(words), ''


def move(words, at, name, where):
    """The folder a cd, pushd or Set-Location segment leaves the command in, or None."""
    targets = [w for w in words[at + 1:] if not w.startswith('-') and w.lower() != '/d']
    if name == 'popd' or not targets:
        return None
    return place(targets[0], where)


def place(word, where):
    """`word` as a full path from the folder `where`, or None when it can't be placed."""
    if re.search(r'[$%`*?]', word) or word == '-':
        return None
    drive = re.match(r'^/([A-Za-z])(/.*|$)', word) if sys.platform == 'win32' else None
    if drive:  # Git Bash spelling of C:\...
        word = f'{drive[1]}:{drive[2] or "/"}'
    path = Path(os.path.expanduser(word))
    if not path.is_absolute():
        if where is None:
            return None
        path = Path(where) / path
    return path


def build_reason(words, name, where, used):
    """Why this segment's build is refused, or None. `where` is the folder it runs in."""
    script = next((w for w in words if base(w) == 'build.sh'), None)
    if script and name == 'build.sh':
        path = place(script, where)
        if path is None:
            return f"it can't tell which checkout {script} builds; give build.sh by its full path"
        targets = [path.parent / 'bin' / 'FrostLens.exe']
    elif BUILDERS.match(name):
        outs = [w.split(':', 1)[1] for w in words if re.match(r'^[-/]out:', w, re.I)]
        placed = [place(o, where) for o in outs] + [place('bin/FrostLens.exe', where)]
        if any(p is None for p in placed):
            return "it can't tell which checkout csc builds in; run it from a folder given by its full path"
        targets = placed
    else:
        return None
    for target in targets:
        if used(target):
            return (f'it builds in the checkout whose {target.name} is running ({target}); '
                    'build in a clean checkout away from the running executable')
    return None


def record_reason(first, words, at, where):
    """Why this run of record.sh is refused beside the game, or None."""
    if any(re.match(r'^\w+=', w) for w in first + words[:at]):
        return 'it sets NAME=value in front of tools/record.sh; run the script with its own settings'
    path = place(words[at], where)
    try:
        same = path is not None and os.path.normcase(str(path.resolve())) == os.path.normcase(str(RECORDER))
    except OSError:
        same = False
    if not same:
        return f"it runs a record.sh that is not this checkout's tools/record.sh ({words[at]})"
    if not RECORD_ARGS.match(' '.join(words[at + 1:])):
        return 'it runs tools/record.sh with arguments other than start [1-30], stop or status'
    return None


def why_refused(command, cwd, open_now, used=in_use):
    """(reason, beside_game): why `command` is refused, or None to let it run, and whether the
    reason is the game being open."""
    where = place(cwd, None) if cwd else None
    found = []
    for line in command.splitlines():
        names_game = bool(GAME.search(line))
        for segment in SEGMENT.split(line):
            first = tokens(segment)
            words, at, name = program(first)
            if not name:
                continue
            if name in MOVES:
                where = move(words, at, name, where)
                continue
            reason = build_reason(words, name, where, used)
            if reason:
                return reason, False
            if not open_now:
                continue
            if names_game and LOOKUP.match(name):
                found.append('it looks up Path of Exile with a process tool')
            if name in READERS:
                continue
            if name == 'record.sh':
                reason = record_reason(first, words, at, where)
                if not reason and RECORD_SETTINGS.search(command):
                    reason = ("it changes tools/record.sh's settings (FROSTLENS_RECORD_*, FROSTLENS_FFMPEG), "
                              'which are for tests with the game closed')
                if reason:
                    found.append(reason + ' (a recording beside the game)')
                continue
            if (KILLERS.match(name) and re.search(r'frostlens', segment, re.I) or
                    re.search(r'frostlens(?:\.exe)?["\']?\s.*--exit\b', segment, re.I)):
                found.append('it stops FrostLens; never restart the running app while the owner plays')
            elif name in APP or (first[0].lower() in STARTERS and any(base(w) == APP[0] for w in words)):
                found.append('it starts FrostLens.exe, a second copy beside the installed one')
            elif name in CHECK:
                mode = words[at + 1] if len(words) > at + 1 else ''
                if mode not in OFFLINE_CHECKS:
                    found.append(f'it runs Check.exe {mode or "with no mode"}, which is not one of the offline '
                                 f'checks ({", ".join(OFFLINE_CHECKS)})')
            m = FORBIDDEN.search(segment)
            if m:
                found.append(f'it holds {m[0]}, a screen capture, input or memory call')
    return (found[0], True) if found else (None, False)


def main(stdin_text, open_check=game_open, used=in_use):
    try:
        event = json.loads(stdin_text or '{}')
    except ValueError:
        return 0, ''
    if not isinstance(event, dict) or event.get('tool_name') not in SHELLS:
        return 0, ''
    command = str((event.get('tool_input') or {}).get('command') or '')
    if not command.strip():
        return 0, ''
    open_now = bool(open_check())
    reason, beside_game = why_refused(command, event.get('cwd'), open_now, used)
    if not reason:
        return 0, ''
    if not beside_game:
        return 2, f'PC guard refused this command: {reason}.'
    return 2, (f'PC guard refused this command: {reason}. {RULE} Test offline from saved frames and '
               'generated checks, or wait until the game is closed.')


if __name__ == '__main__':
    code, message = main(sys.stdin.buffer.read().decode('utf-8', 'replace'))
    if message:
        print(message, file=sys.stderr)
    sys.exit(code)
