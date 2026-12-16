#!/usr/bin/env python3
"""Tally a FrostLens press log (presses.log, written on the owner's PC).

Usage: python -I -B tools/press_report.py presses.1.log presses.log [--since 2026-12-15]

Groups presses by build stamp, then by key and slot, counts reads, saves and
the reasons a press was not read, sums the exit lines (presses, reads, misses
per run), and lists the saved crop folders of the presses that went wrong. A
missed read's folder is kept in reads\\misses\\<folder>, others in reads\\<folder>. Line format: docs/testing/2026-12-15-press-log.md.
Logs stay on the PC or in private project files, never in the repo.
"""
import re
import sys
from collections import Counter, OrderedDict

LINE = re.compile(r"^(\d{4}-\d{2}-\d{2}) (\d{2}:\d{2}:\d{2}\.\d{3}) (.*)$")
KEYS = ("Shift+Alt", "Shift", "Alt", "I", "Blocked")
FIELDS = ("slot", "item", "outcome", "detail", "verdict", "worn", "cards", "click", "character", "status", "pending")
SPLIT = re.compile(r", (?=(?:%s) )" % "|".join(FIELDS))
CROP = re.compile(r" crop (\d{8}-\d{6}-\d{3}-(?:i|alt|shift|detail)(?:-\d+)?)$")


def reason(text):
    """A no-read or dropped reason without its numbers, so presses group."""
    if text.startswith("released after"):
        return "released before the delay"
    if text.startswith("pointer moved"):
        return "pointer moved"
    if text.startswith("key changed to"):
        return "key changed"
    if text.startswith("blocked chord"):
        return "blocked chord"
    if text.startswith("check failed"):
        return "check failed"
    return re.sub(r"\s*\d+\s*(ms|px)\b", "", text).strip(" ,")


def fields(text):
    out = OrderedDict()
    for part in SPLIT.split(text):
        name, _, value = part.partition(" ")
        if name in FIELDS:
            out[name] = value
    return out


def parse(line):
    m = LINE.match(line.rstrip("\r\n"))
    if not m:
        return None
    day, clock, rest = m.groups()
    p = {"day": day, "time": clock, "text": rest}
    if rest.startswith("start build "):
        p["kind"] = "start"
        p["build"] = rest[len("start build "):].split(",")[0].strip()
        return p
    # The character's answer to a plain Shift comes on its own line, after the
    # read: an outcome, not a press.
    m = re.match(r"exit, (\d+) presses, (\d+) read, (\d+) missed$", rest)
    if m:
        p["kind"] = "exit"
        p["presses"], p["read"], p["missed"] = (int(g) for g in m.groups())
        return p
    if rest.startswith("Shift character "):
        p["kind"] = "character"
        p["outcome"] = re.sub(r",? after \d+ ms$", "", rest[len("Shift character "):]).strip()
        return p
    key = next((k for k in KEYS if rest.startswith(k + " ")), None)
    if key is None:
        p["kind"] = "info"
        return p
    p["key"] = key
    body = rest[len(key) + 1:]
    crop = CROP.search(body)
    p["crop"] = crop.group(1) if crop else None
    if crop:
        body = body[:crop.start()]
    m = re.match(r"read (\d+) ms ?(.*)$", body)
    if m:
        p["kind"] = "read"
        p["ms"] = int(m.group(1))
        p["fields"] = fields(m.group(2))
        return p
    m = re.match(r"read dropped, (.*), after (\d+) ms$", body)
    if m:
        p["kind"] = "dropped"
        p["reason"] = reason(m.group(1))
        p["ms"] = int(m.group(2))
        return p
    m = re.match(r"check failed (\S+) after (\d+) ms$", body)
    if m:
        p["kind"] = "failed"
        p["reason"] = "check failed " + m.group(1)
        return p
    if body.startswith("no read "):
        p["kind"] = "noread"
        p["reason"] = reason(body[len("no read "):])
        return p
    p["kind"] = "info"
    return p


def slot_of(p):
    f = p.get("fields", {})
    for name in ("slot", "item"):
        if f.get(name) and f[name] != "none":
            return f[name]
    return "other"


def went_wrong(p):
    """A press whose answer was not a clean result."""
    if p["kind"] in ("dropped", "failed"):
        return True
    if p["kind"] != "read":
        return False
    f = p["fields"]
    if p["key"] == "Alt" and "outcome" in f:
        return f["outcome"] != "Saved"
    if p["key"] in ("Shift", "Shift+Alt"):
        return "verdict" not in f
    if p["key"] == "Alt":
        return f.get("status") == "No readable gear"
    return False


def report(lines, since=None):
    builds = OrderedDict()
    build = "unknown"
    for line in lines:
        p = parse(line)
        if p is None or (since and p["day"] < since):
            continue
        if p["kind"] == "start":
            build = p["build"]
        if p["kind"] == "exit":
            b = builds.setdefault(build, {"presses": [], "days": set()})
            e = b.setdefault("exits", [0, 0, 0, 0])
            e[0] += 1
            e[1] += p["presses"]
            e[2] += p["read"]
            e[3] += p["missed"]
            continue
        if p["kind"] == "character":
            b = builds.setdefault(build, {"presses": [], "days": set()})
            b.setdefault("character", Counter())[p["outcome"]] += 1
            continue
        if "key" not in p:
            continue
        b = builds.setdefault(build, {"presses": [], "days": set()})
        b["presses"].append(p)
        b["days"].add(p["day"])
    out = []
    for name, b in builds.items():
        presses = b["presses"]
        days = ", ".join(sorted(b["days"]))
        out.append("Build %s, %s, %d presses" % (name, days, len(presses)))
        if b.get("exits"):
            runs, n, read, missed = b["exits"]
            out.append("  Runs that exited: %d, %d presses, %d read, %d missed" % (runs, n, read, missed))
        groups = OrderedDict()
        for p in presses:
            label = p["key"]
            if p["key"] == "Alt" and p["kind"] == "read":
                label = "Alt " + slot_of(p)
            groups.setdefault(label, []).append(p)
        for label in sorted(groups):
            ps = groups[label]
            reads = [p for p in ps if p["kind"] == "read"]
            saved = sum(1 for p in reads if p["fields"].get("outcome") == "Saved")
            why = Counter()
            for p in ps:
                if p["kind"] == "read":
                    f = p["fields"]
                    if went_wrong(p):
                        note = f.get("detail") or ("cards " + f["cards"] if f.get("cards") else f.get("status"))
                        why[f.get("outcome", "no answer") + (": " + note if note else "")] += 1
                else:
                    why[("dropped, " if p["kind"] == "dropped" else "") + p["reason"]] += 1
            head = "  %-14s %d presses, %d read" % (label, len(ps), len(reads))
            if label.startswith("Alt ") and label != "Alt other":
                head += ", %d saved" % saved
            if why:
                head += ": " + ", ".join("%d %s" % (n, w) for w, n in why.most_common())
            out.append(head)
        asked = Counter(p["fields"]["character"] for p in presses
                        if p["kind"] == "read" and p["fields"].get("character"))
        if asked or b.get("character"):
            out.append("  Shift character: " + ", ".join(
                "%d %s" % (n, w) for w, n in (asked + b.get("character", Counter())).most_common()))
        crops = [p for p in presses if went_wrong(p) and p.get("crop")]
        if crops:
            out.append("  Crops of presses that went wrong:")
            for p in crops:
                out.append("    %s %s %s" % (p["time"], p["key"], p["crop"]))
    return "\n".join(out)


def main(argv):
    since = None
    files = []
    i = 0
    while i < len(argv):
        if argv[i] == "--since" and i + 1 < len(argv):
            since = argv[i + 1]
            i += 2
            continue
        files.append(argv[i])
        i += 1
    if not files:
        print(__doc__.strip(), file=sys.stderr)
        return 2
    lines = []
    for name in files:
        with open(name, encoding="utf-8", errors="replace") as f:
            lines.extend(f.readlines())
    print(report(lines, since) or "No presses logged.")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
