#!/usr/bin/env python3
"""Builds the port report: one HTML page that lists every Java file of Saxon-HE beside the C#
file (or files) ported from it, with line counts, the difference between them, how many types
each declares, a link that compares the two, and notes.

Usage: python3 tools/port-report/port-report.py [--out FILE] [--json FILE] [--ref BRANCH]

Members (types, constructors, methods, properties, fields) are listed by members.py and matched
Java to C# by the port's naming rules, for the Members column and the aligned compare.

The page is written to artifacts/port-report.html (git-ignored) unless --out says otherwise.
Only the Python standard library is needed. See tools/port-report/README.md.

How files are matched: every C# file under src/ starts with
`// Ported from <java path> (Saxon-HE 13.1).` (one or more Java files, ARCHITECTURE.md
"Traceability"), or `// New in the port: ...`. That header is the mapping; nothing is guessed
from names. A Java file no header names is "Java only", and a C# file that's new in the port is
"C# only"; both still get a row.

Notes come from tools/port-report/notes.json, keyed by the Java path relative to
java/src/main/java (net/sf/saxon/Foo.java), or by the C# path (src/Saxon/Api/Feature.cs) for a
row that has no Java file. The script only reads that file, so regenerating never loses a note.
"""

import argparse
import datetime
import html
import json
import os
import re
import subprocess
import sys
from collections import defaultdict

sys.dont_write_bytecode = True  # no __pycache__ in tools/
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import members as member_scan  # noqa: E402  (tools/port-report/members.py)

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", ".."))
JAVA_ROOT = "java/src/main/java/"

# Packages ARCHITECTURE.md says the port leaves out or replaces with .NET's own ("Idiomatic
# C#"). Their Java files are still listed, as "Java only", with this reason beside them.
NOT_PORTED_PACKAGES = {
    "net/sf/saxon/transpile/": "Saxonica's transpiler annotations: read as hints, not ported",
    "net/sf/saxon/option/axiom/": "Java XML library adapter: left out",
    "net/sf/saxon/option/jdom2/": "Java XML library adapter: left out",
    "net/sf/saxon/option/xom/": "Java XML library adapter: left out",
    "net/sf/saxon/option/dom4j/": "Java XML library adapter: left out",
    "net/sf/saxon/dom/": "Java DOM adapter: replaced by the LINQ to XML wrappers",
}


def git(*args):
    return subprocess.check_output(["git", "-C", REPO, *args], text=True)


def tracked(pattern):
    return sorted(p for p in git("ls-files", "-z", "--", pattern).split("\0") if p)


def read(path):
    with open(os.path.join(REPO, path), encoding="utf-8-sig", errors="replace") as f:
        return f.read().replace("\r\n", "\n").replace("\r", "\n")


# ---------------------------------------------------------------------------------------------
# Source scanning: strip comments and string literals, keeping newlines, so that line and type
# counts don't see code in comments or "class" in a string.


def strip_code(text, csharp):
    out = []
    i, n = 0, len(text)
    while i < n:
        c = text[i]
        nxt = text[i + 1] if i + 1 < n else ""
        if c == "/" and nxt == "/":
            j = text.find("\n", i)
            i = n if j < 0 else j
            continue
        if c == "/" and nxt == "*":
            j = text.find("*/", i + 2)
            j = n if j < 0 else j + 2
            out.append("\n" * text.count("\n", i, j))
            i = j
            continue
        if c == '"' and text.startswith('"""', i):
            # Java text block, or C# raw string literal (three or more quotes).
            q = 3
            while i + q < n and text[i + q] == '"':
                q += 1
            j = text.find('"' * q, i + q)
            j = n if j < 0 else j + q
            out.append(" " + "\n" * text.count("\n", i, j))
            i = j
            continue
        if c == '"' or c == "'":
            verbatim = csharp and c == '"' and "@" in "".join(out[-2:])
            j = i + 1
            while j < n:
                if verbatim:
                    if text[j] == '"':
                        if j + 1 < n and text[j + 1] == '"':
                            j += 2
                            continue
                        break
                elif text[j] == "\\":
                    j += 2
                    continue
                elif text[j] == c or text[j] == "\n":
                    break
                j += 1
            j = min(j + 1, n)
            out.append(" " + "\n" * text.count("\n", i, j))
            i = j
            continue
        out.append(c)
        i += 1
    return "".join(out)


JAVA_TYPES = re.compile(
    r"(?<![\w.$])(?:(?:class|interface|enum)\s+[A-Za-z_$][\w$]*|record\s+[A-Za-z_$][\w$]*\s*[<(])"
)
CS_TYPES = re.compile(
    r"(?<![\w.])(?:record\s+(?:class|struct)\s+\w+"
    r"|record\s+\w+\s*[<({;:]"
    r"|(?:class|interface|enum|struct)\s+[A-Za-z_]\w*"
    r"|delegate\s+[\w<>\[\],.?\s]+?\s+\w+\s*[<(])"
)


def count_types(code, csharp):
    pattern = CS_TYPES if csharp else JAVA_TYPES
    count = 0
    for m in pattern.finditer(code):
        # "where T : class" and "where T : struct, IFoo" are constraints, not declarations.
        before = code[: m.start()].rstrip()
        if csharp and before.endswith((":", ",")):
            continue
        count += 1
    return count


def measure(path):
    text = read(path)
    csharp = path.endswith(".cs")
    code = strip_code(text, csharp)
    lines = text.split("\n")
    if lines and lines[-1] == "":
        lines.pop()
    return {
        "lines": len(lines),
        "code": sum(1 for line in code.split("\n") if line.strip()),
        "types": count_types(code, csharp),
        "members": member_scan.scan(code, text, csharp),
    }


KIND_CODE = {"delegate": "D", "type": "T", "ctor": "C", "method": "M", "property": "P", "field": "F", "init": "I"}


def outline(members):
    """Members as compact lists for the page: [kind, name, first line, declaration line,
    enclosing type]."""
    return [[KIND_CODE[m.kind], m.name + ("()" if m.params is not None else ""), m.start, m.line,
             ".".join(m.scope)] for m in members]


# ---------------------------------------------------------------------------------------------
# The mapping, from the C# headers.

PORTED = re.compile(r"Ported from (.*?)\(Saxon-HE")
JAVA_PATH = re.compile(r"[\w/$.-]+\.java(?:\s*\(([^)]*)\))?")


def header(path):
    lines = []
    for line in read(path).split("\n"):
        if not line.startswith("//"):
            break
        lines.append(line[2:].strip())
    return " ".join(lines)


def parse_header(text):
    """Returns ([(java path, qualifier or None)], new-in-port description or None)."""
    m = PORTED.search(text)
    if not m:
        new = re.search(r"New in the port:\s*(.*)", text)
        return [], (new.group(1).strip() if new else None)
    claims, folder = [], ""
    for jm in JAVA_PATH.finditer(m.group(1)):
        path = jm.group(0).split("(")[0].strip()
        if "/" not in path:  # "Saplings.java and package-info.java": same folder
            path = folder + path
        folder = path.rsplit("/", 1)[0] + "/"
        claims.append((path, jm.group(1)))
    return claims, None


def build(args):
    java_files = [p[len(JAVA_ROOT):] for p in tracked(JAVA_ROOT + "*.java")]
    cs_files = tracked("src/*.cs")
    java_set = set(java_files)

    ported_from = defaultdict(list)  # java path -> [(cs path, qualifier)]
    cs_only = {}  # cs path -> description
    unknown = []  # (cs path, java path) where the header names a file java/ doesn't have
    modelled = defaultdict(list)  # java path -> [cs path] for "Modelled on X.java"
    for cs in cs_files:
        text = header(cs)
        claims, new = parse_header(text)
        if not claims:
            cs_only[cs] = new or "No \"Ported from\" or \"New in the port\" header"
            for jm in re.finditer(r"[\w/$.-]+/[\w$.-]+\.java", text):
                if jm.group(0) in java_set:
                    modelled[jm.group(0)].append(cs)
            continue
        for java, qualifier in claims:
            if java in java_set:
                ported_from[java].append((cs, qualifier))
            else:
                unknown.append((cs, java))
                cs_only.setdefault(cs, f"Header names {java}, which java/ doesn't have")

    claims_per_cs = defaultdict(int)
    for parts in ported_from.values():
        for cs, _ in parts:
            claims_per_cs[cs] += 1

    metrics = {}
    for p in java_files:
        metrics["J:" + p] = measure(JAVA_ROOT + p)
    for p in cs_files:
        metrics["C:" + p] = measure(p)

    notes = load_notes(args.notes)
    rows, used_notes = [], set()

    def note_for(key):
        if key in notes:
            used_notes.add(key)
            return notes[key]
        return ""

    def total(keys, field):
        return sum(metrics[k][field] for k in keys)

    inherited = member_scan.inherited_renames(
        [(read(cs), metrics["C:" + cs]["members"]) for cs in cs_files])

    for java in java_files:
        parts = ported_from.get(java, [])
        cs_keys = ["C:" + cs for cs, _ in parts]
        jm = metrics["J:" + java]["members"]
        matches = member_scan.match(jm, [(cs, metrics["C:" + cs]["members"]) for cs, _ in parts],
                                    inherited)
        counted = [i for i, m in enumerate(jm) if m.kind in member_scan.COUNTED]
        matched = sum(1 for i in counted if matches[i] is not None)
        java_outline = outline(jm)
        for entry, ref in zip(java_outline, matches):
            entry.extend(ref if ref else [-1, -1])
        if parts:
            partial = any(q for _, q in parts) and not any(q is None for _, q in parts)
            status = "partial" if partial else "ported"
            reason = "; ".join(f"{cs.rsplit('/', 1)[1]}: {q}" for cs, q in parts if q)
        else:
            status, reason = "java-only", ""
            if java.endswith("package-info.java"):
                reason = "Package documentation, no code"
            for prefix, why in NOT_PORTED_PACKAGES.items():
                if java.startswith(prefix):
                    status, reason = "not-ported", why
            if java in modelled:
                reason = (reason + "; " if reason else "") + "Modelled on by " + ", ".join(
                    cs.rsplit("/", 1)[1] for cs in modelled[java])
        rows.append({
            "key": java,
            "java": java,
            "cs": [{"path": cs, "part": q, "shared": claims_per_cs[cs],
                    "members": outline(metrics["C:" + cs]["members"])} for cs, q in parts],
            "jmembers": java_outline,
            "mt": len(counted),
            "mm": matched if parts else 0,
            "jl": metrics["J:" + java]["lines"],
            "jc": metrics["J:" + java]["code"],
            "jt": metrics["J:" + java]["types"],
            "cl": total(cs_keys, "lines") if parts else None,
            "cc": total(cs_keys, "code") if parts else None,
            "ct": total(cs_keys, "types") if parts else None,
            "status": status,
            "reason": reason,
            "note": note_for(java),
        })
    for cs, why in sorted(cs_only.items()):
        m = metrics["C:" + cs]
        rows.append({
            "key": cs,
            "java": None,
            "cs": [{"path": cs, "part": None, "shared": 0, "members": outline(m["members"])}],
            "jmembers": [], "mt": None, "mm": None,
            "jl": None, "jc": None, "jt": None,
            "cl": m["lines"], "cc": m["code"], "ct": m["types"],
            "status": "cs-only",
            "reason": why,
            "note": note_for(cs),
        })

    orphans = sorted(set(notes) - used_notes)
    for cs, java in unknown:
        print(f"warning: {cs} says it's ported from {java}, which isn't in java/", file=sys.stderr)
    for key in orphans:
        print(f"warning: notes.json has a note for {key}, which no row has (kept)", file=sys.stderr)

    remote = args.repo or github_repo()
    return {
        "rows": rows,
        "repo": remote,
        "ref": args.ref,
        "javaRoot": JAVA_ROOT,
        "commit": git("rev-parse", "HEAD").strip(),
        "generated": datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%d %H:%M UTC"),
        "orphanNotes": orphans,
    }


def load_notes(path):
    if not os.path.exists(path):
        return {}
    with open(path, encoding="utf-8") as f:
        data = json.load(f)
    notes = {}
    for key, value in data.items():
        if key.startswith("$"):  # "$comment" and the like
            continue
        notes[key] = value.get("note", "") if isinstance(value, dict) else str(value)
    return {k: v for k, v in notes.items() if v}


def github_repo():
    try:
        url = git("remote", "get-url", "origin").strip()
    except subprocess.CalledProcessError:
        return "gohenderson/Sagain-HE"
    m = re.search(r"github\.com[:/](.+?/.+?)(?:\.git)?/?$", url)
    return m.group(1) if m else "gohenderson/Sagain-HE"


def main():
    parser = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    parser.add_argument("--out", default=os.path.join(REPO, "artifacts", "port-report.html"),
                        help="the HTML page to write (default: artifacts/port-report.html)")
    parser.add_argument("--json", help="also write the rows as JSON here (for the notes pass)")
    parser.add_argument("--notes", default=os.path.join(HERE, "notes.json"),
                        help="the notes file (default: tools/port-report/notes.json)")
    parser.add_argument("--ref", default="main",
                        help="branch, tag or commit the compare and GitHub links read (default: main)")
    parser.add_argument("--repo", help="GitHub owner/name (default: from the origin remote)")
    args = parser.parse_args()

    data = build(args)
    with open(os.path.join(HERE, "template.html"), encoding="utf-8") as f:
        template = f.read()
    payload = json.dumps(data, separators=(",", ":")).replace("</", "<\\/")
    page = template.replace("/*__DATA__*/null", payload).replace(
        "__TITLE__", html.escape(f"Port report: {data['repo']}"))
    os.makedirs(os.path.dirname(os.path.abspath(args.out)), exist_ok=True)
    with open(args.out, "w", encoding="utf-8") as f:
        f.write(page)
    if args.json:
        with open(args.json, "w", encoding="utf-8") as f:
            json.dump(data, f, indent=1)

    counts = defaultdict(int)
    for row in data["rows"]:
        counts[row["status"]] += 1
    summary = ", ".join(f"{v} {k}" for k, v in sorted(counts.items()))
    print(f"Wrote {args.out}: {len(data['rows'])} rows ({summary})")


if __name__ == "__main__":
    main()
