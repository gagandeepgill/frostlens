"""Every Markdown doc stays under 15 KB, and every relative link in it resolves, #anchors to a heading included.
Run `python3 tools/check_docs.py`: it prints one line per problem and exits 1 if there are any."""
import re
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
LIMIT = 15 * 1024
LINK = re.compile(r'(?<!!)\[[^\]]*\]\(([^)\s]+)\)|!\[[^\]]*\]\(([^)\s]+)\)')
FENCE = re.compile(r'^\s*(```|~~~)')
_anchors = {}  # path -> the heading anchors in it, read once per run


def docs():
    listed = subprocess.run(['git', '-C', str(ROOT), 'ls-files', '-z', '--cached', '--others', '--exclude-standard', '*.md'],
                            capture_output=True, text=True, check=True).stdout.split('\0')
    return sorted({ROOT / name for name in listed if name and (ROOT / name).is_file()})


def slug(heading):
    """GitHub's anchor for a heading: lower case, punctuation dropped, spaces to hyphens."""
    text = re.sub(r'\[([^\]]*)\]\([^)]*\)', r'\1', heading.strip())
    text = re.sub(r'[`*_]|<[^>]+>', '', text.lower())
    return re.sub(r'[^\w\- ]', '', text).replace(' ', '-')


def anchors(path):
    if path not in _anchors:
        seen, found, fenced = {}, set(), False
        for line in path.read_text(encoding='utf-8').splitlines():
            if FENCE.match(line):
                fenced = not fenced
            elif not fenced and (m := re.match(r'^ {0,3}#{1,6} (.+?)(?: #+)?\s*$', line)):
                base = slug(m.group(1))
                n = seen.get(base, 0)
                seen[base] = n + 1
                found.add(base if n == 0 else f'{base}-{n}')
        _anchors[path] = found
    return _anchors[path]


def links(path):
    fenced = False
    for number, line in enumerate(path.read_text(encoding='utf-8').splitlines(), 1):
        if FENCE.match(line):
            fenced = not fenced
            continue
        if fenced:
            continue
        line = re.sub(r'`[^`]*`', '', line)
        for m in LINK.finditer(line):
            yield number, m.group(1) or m.group(2)


def problems():
    for path in docs():
        name = path.relative_to(ROOT).as_posix()
        size = len(path.read_bytes().replace(b'\r\n', b'\n'))  # a Windows checkout adds CR: count as committed
        if size > LIMIT:
            yield f'{name}: {size:,} bytes, over the 15 KB limit. Start a new note rather than grow it.'
        for number, url in links(path):
            if re.match(r'^[a-z][a-z0-9+.-]*:', url, re.I):
                continue
            target, _, anchor = url.partition('#')
            file = (path.parent / target).resolve() if target else path
            if target and not file.exists():
                yield f'{name}:{number}: {url} does not exist.'
            elif anchor and file.suffix == '.md' and anchor.lower() not in anchors(file):
                yield f'{name}:{number}: {url} names no heading in {file.relative_to(ROOT).as_posix()}.'


def main():
    found = list(problems())
    for line in found:
        print(line)
    print(f'{len(docs())} docs checked, {len(found)} problem(s).')
    return 1 if found else 0


if __name__ == '__main__':
    sys.exit(main())
