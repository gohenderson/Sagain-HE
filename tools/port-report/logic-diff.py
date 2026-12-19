#!/usr/bin/env python3
"""Compares what each matched Java method and its C# port do, by lowering both to one
pseudocode (pseudocode.py) and diffing that.

    python3 tools/port-report/port-report.py --json artifacts/port-report.json
    python3 tools/port-report/logic-diff.py artifacts/port-report.json            # every file
    python3 tools/port-report/logic-diff.py artifacts/port-report.json --files 'functions/*'

It reads the member matching from the port report's JSON (`--json`), so it compares exactly the
pairs the report shows. For each pair it writes the similarity (0-100, difflib's ratio over the
pseudocode's tokens), the two pseudocodes and their diff to `artifacts/logic-diff.json`, and a
summary to `artifacts/logic-diff.md`.

Needs tree-sitter (requirements-logic.txt); the port report itself doesn't.
"""

import argparse
import collections
import difflib
import fnmatch
import hashlib
import json
import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import pseudocode as P  # noqa: E402

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))


def read(path):
    with open(os.path.join(REPO, path), encoding="utf-8-sig", errors="replace") as f:
        return f.read().replace("\r\n", "\n").replace("\r", "\n")


def bare(name):
    return name[:-2] if name.endswith("()") else name


def learned_type_renames(rows):
    """Java types the port renamed ({canon java: canon C#}), from the report's matching: a Java
    type matched to a C# type of another name (Type to SaxonType)."""
    seen = collections.defaultdict(collections.Counter)
    for row in rows:
        if not row.get("java") or not row.get("cs"):
            continue
        for j in row["jmembers"]:
            if j[0] == "T" and j[5] >= 0:
                c = row["cs"][j[5]]["members"][j[6]]
                seen[P.canon(j[1])][P.canon(c[1])] += 1
    return {jn: counts.most_common(1)[0][0] for jn, counts in seen.items()
            if counts.most_common(1)[0][0] != jn and not counts[jn]}


NAMESPACE = re.compile(r"^\s*namespace\s+([\w.]+)", re.M)
SYSTEM_NAMESPACES = ("System", "System.IO", "System.Text", "System.Collections.Generic",
                     "System.Collections", "System.Globalization", "System.Reflection",
                     "System.Diagnostics", "System.Threading", "System.Linq", "System.Xml",
                     "System.Runtime.CompilerServices", "System.Numerics", "System.Net")


def namespaces(rows):
    """The C# namespaces (and their parents): a name qualified by one is the same name."""
    found = set(SYSTEM_NAMESPACES)
    paths = {cs["path"] for row in rows for cs in row.get("cs") or []}
    for path in paths:
        for m in NAMESPACE.finditer(read(path)):
            parts = m.group(1).split(".")
            found.update(".".join(parts[:i]) for i in range(1, len(parts) + 1))
            # Sagain.Om.X is also written Om.X inside Saxon
            found.update(".".join(parts[1:i]) for i in range(2, len(parts) + 1))
    return found


def learned_renames(rows):
    """Java names the port renamed, from the report's own matching: {canon java: canon C#}.

    A Java method matched to a C# member of another name (a documented rename, such as
    `longValue` to `ToLong`) is renamed wherever it's called, when most of that name's matches
    agree."""
    seen = collections.defaultdict(collections.Counter)
    for row in rows:
        if not row.get("java") or not row.get("cs"):
            continue
        for j in row["jmembers"]:
            kind, name, p, k = j[0], bare(j[1]), j[5], j[6]
            if kind != "M" or p < 0:
                continue
            c = row["cs"][p]["members"][k]
            seen[P.canon(name)][P.canon(bare(c[1]))] += 1
    renames = {}
    for jn, counts in seen.items():
        cs, n = counts.most_common(1)[0]
        if n >= 1 and n * 2 > sum(counts.values()) and not equivalent(jn, cs, counts):
            renames[jn] = cs
    return renames


def equivalent(jn, cs, counts):
    """Whether the pseudocode already spells the Java name as the C#: the same name, or a
    getter, setter or is/has method and its property."""
    if counts[jn]:
        return True
    stripped = re.sub(r"^(get|set|is|has)", "", jn)
    return cs in (jn, stripped, "is" + stripped, "has" + stripped)


def rename(tokens, renames, params):
    """Applies the renames to names in call or member position (after "." or before "("), and
    the C#'s parameter names to the Java's (by position) anywhere but after "."."""
    out = []
    for i, t in enumerate(tokens):
        after_dot = i and tokens[i - 1] in (".", "?.")
        if t in params and not after_dot and not (i + 1 < len(tokens) and tokens[i + 1] == "("):
            t = params[t]
        elif t in renames and (after_dot or (i + 1 < len(tokens) and tokens[i + 1] == "(")):
            t = renames[t]
        out.append(t)
    return out


def delegate_methods(rows):
    """The methods of Java interfaces the port made delegates ({canon name}): eval, iterate..."""
    names = set()
    for row in rows:
        for j in row.get("jmembers") or []:
            if j[0] == "M" and j[5] >= 0 and row["cs"][j[5]]["members"][j[6]][0] == "D":
                names.add(P.canon(bare(j[1])))
    return names


def invoke_delegates(jl, cl, names):
    """Java's "f.eval(x)" where the C# has "f(x)": the Java interface is a C# delegate, so the
    call is the same. Only where the C# calls that variable directly."""
    called = {toks[i] for _, toks in cl for i in range(len(toks) - 1) if toks[i + 1] == "("}
    out = []
    for indent, toks in jl:
        t = list(toks)
        i = 0
        while i + 3 < len(t):
            if t[i + 1] == "." and t[i + 2] in names and t[i + 3] == "(" and t[i] in called \
                    and re.match(r"\w+$", t[i]):
                del t[i + 1:i + 3]
            i += 1
        out.append((indent, t))
    return out


def accessor_for(jname, cs_kind):
    if cs_kind != "P":
        return None
    if re.match(r"set[A-Z0-9]", jname):
        return "set"
    return "get"


def compare(row, sources, renames, ctx):
    """Lowers and diffs each matched member pair of a row."""
    java_path = "java/src/main/java/" + row["java"]
    out = []
    jsrc = sources.get(java_path) or sources.setdefault(
        java_path, P.Source(read(java_path), False, type_renames=ctx["types"]))
    for j in row["jmembers"]:
        kind, name, line, p, k = j[0], bare(j[1]), j[3], j[5], j[6]
        if kind not in ("M", "C") or p < 0:
            continue
        part = row["cs"][p]
        c = part["members"][k]
        if c[0] not in ("M", "C", "P"):
            continue
        cs_path = part["path"]
        csrc = sources.get(cs_path) or sources.setdefault(
            cs_path, P.Source(read(cs_path), True, namespaces=ctx["namespaces"]))
        jl = jsrc.body(line, name)
        cl = csrc.body(c[3], bare(c[1]), accessor_for(name, c[0]))
        if jl is None or cl is None:
            continue  # abstract, interface, or not found
        jp, cp = jsrc.params(line, name), csrc.params(c[3], bare(c[1]), accessor_for(name, c[0]))
        params = {a: b for a, b in zip(jp, cp) if a != b} if len(jp) == len(cp) else {}
        jl = [(i, rename(toks, renames, params)) for i, toks in jl]
        jl = invoke_delegates(jl, cl, ctx["delegates"])
        jt, ct = P.tokens(jl), P.tokens(cl)
        sm = difflib.SequenceMatcher(None, jt, ct, autojunk=False)
        score = round(100 * sm.ratio())
        jtext, ctext = P.text(jl), P.text(cl)
        diff = "\n".join(difflib.unified_diff(jtext.split("\n"), ctext.split("\n"), "java", "c#",
                                               lineterm="", n=1))
        out.append({
            "java": row["java"], "cs": cs_path, "member": (j[4] + "." if j[4] else "") + name,
            "kind": kind, "javaLine": line, "csLine": c[3], "csMember": bare(c[1]),
            "score": score, "javaTokens": len(jt), "csTokens": len(ct),
            "javaPseudo": jtext, "csPseudo": ctext, "diff": diff,
            "hash": diff_hash(jtext, ctext), "rows": aligned(jtext, ctext),
        })
    # A key for each member that tells overloads apart: "Foo.bar", then "Foo.bar#2"...
    seen = collections.Counter()
    for r in out:
        seen[r["member"]] += 1
        r["key"] = r["member"] + (f"#{seen[r['member']]}" if seen[r["member"]] > 1 else "")
    return out


def diff_hash(jtext, ctext):
    """A short hash of the difference ("" for none), which a review records: while the two
    pseudocodes stay as they were, the review holds."""
    if jtext == ctext:
        return ""
    return hashlib.sha1((jtext + "\0" + ctext).encode("utf-8")).hexdigest()[:10]


def aligned(jtext, ctext):
    """The two pseudocodes side by side: [[java line or None, C# line or None, tag]], tag "e"
    (equal), "r" (changed), "d" (Java only) or "i" (C# only)."""
    a, b = jtext.split("\n"), ctext.split("\n")
    rows = []
    for op, i1, i2, j1, j2 in difflib.SequenceMatcher(None, a, b, autojunk=False).get_opcodes():
        if op == "equal":
            rows += [[x, x, "e"] for x in a[i1:i2]]
        elif op == "delete":
            rows += [[x, None, "d"] for x in a[i1:i2]]
        elif op == "insert":
            rows += [[None, x, "i"] for x in b[j1:j2]]
        else:
            n = max(i2 - i1, j2 - j1)
            for k in range(n):
                x = a[i1 + k] if i1 + k < i2 else None
                y = b[j1 + k] if j1 + k < j2 else None
                rows.append([x, y, "r" if x is not None and y is not None else ("d" if y is None else "i")])
    return rows


REVIEWED = os.path.join(os.path.dirname(os.path.abspath(__file__)), "logic-reviewed.json")


def load_reviewed(path):
    try:
        with open(path, encoding="utf-8") as f:
            return json.load(f)
    except FileNotFoundError:
        return {}


def review_state(r, reviewed):
    """same: no difference; ok: reviewed, and unchanged since; changed: reviewed, but the
    difference isn't the one reviewed; new: never reviewed."""
    if not r["hash"]:
        return "same", None
    entry = (reviewed.get(r["java"]) or {}).get(r["key"])
    if not entry:
        return "new", None
    return ("ok" if entry.get("diff") == r["hash"] else "changed"), entry.get("why")


def file_summary(rs):
    """What the port report shows for a Java file: its score, how many members differ, and
    how many of those need a look."""
    return {
        "s": weighted(rs), "n": len(rs),
        "d": sum(1 for r in rs if r["state"] != "same"),
        "u": sum(1 for r in rs if r["state"] in ("new", "changed")),
    }


def weighted(results):
    total = sum(r["javaTokens"] + r["csTokens"] for r in results)
    return round(sum(r["score"] * (r["javaTokens"] + r["csTokens"]) for r in results) / total) if total else 100


def summary(results, files, guards):
    by_file = collections.defaultdict(list)
    for r in results:
        by_file[r["java"]].append(r)
    lines = ["# Logic diff", "",
             f"{len(results)} matched member pairs in {len(by_file)} Java files compared. "
             f"Null guards dropped from the C#: {guards}.", "",
             "Similarity is difflib's ratio over the two pseudocodes' tokens, 0-100. A file's score "
             "is its members' scores weighted by their size.", "",
             "| Similarity | Members |", "|---|---|"]
    for lo, hi in ((95, 100), (85, 94), (70, 84), (50, 69), (0, 49)):
        lines.append(f"| {lo}-{hi} | {sum(1 for r in results if lo <= r['score'] <= hi)} |")
    lines += ["", "## Files", "", "| Java file | Members compared | Score | Lowest member |", "|---|---|---|---|"]
    for f in sorted(by_file, key=lambda f: weighted(by_file[f])):
        rs = by_file[f]
        low = min(rs, key=lambda r: r["score"])
        lines.append(f"| `{f}` | {len(rs)} | {weighted(rs)} | `{low['member']}` ({low['score']}) |")
    lines += ["", "## Lowest-scoring members (at least 20 tokens)", ""]
    worst = sorted((r for r in results if r["javaTokens"] >= 20), key=lambda r: r["score"])[:40]
    for r in worst:
        lines += [f"### `{r['java']}` `{r['member']}`: {r['score']}", "",
                  f"C#: `{r['cs']}` line {r['csLine']}", "", "```diff", r["diff"][:4000], "```", ""]
    return "\n".join(lines)


def record_review(results, reviewed, args):
    """--review: writes the current hash of the named members' differences to the reviewed
    file, with --why."""
    java = next((r["java"] for r in results if fnmatch.fnmatch(r["java"], args.review[0])
                 or fnmatch.fnmatch(r["java"], "*/" + args.review[0])), None)
    if java is None:
        raise SystemExit(f"no compared member pairs in {args.review[0]}")
    wanted = set(args.review[1:])
    picked = [r for r in results if r["java"] == java and r["hash"]
              and (not wanted or r["key"] in wanted or r["member"] in wanted)]
    unknown = wanted - {r["key"] for r in picked} - {r["member"] for r in picked}
    if unknown:
        raise SystemExit(f"{java} has no differing member {', '.join(sorted(unknown))}")
    entries = reviewed.setdefault(java, {})
    for r in picked:
        entries[r["key"]] = {"diff": r["hash"], "why": args.why}
    out = {k: reviewed[k] for k in sorted(reviewed, key=lambda k: (k != "$comment", k))}
    for k in out:
        if k != "$comment":
            out[k] = dict(sorted(out[k].items()))
    with open(args.reviewed, "w", encoding="utf-8") as f:
        json.dump(out, f, indent=2, ensure_ascii=False)
        f.write("\n")
    reviewed.clear()
    reviewed.update(out)
    print(f"Recorded {len(picked)} reviewed difference(s) in {java}", file=sys.stderr)


def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    ap.add_argument("report", help="the port report's --json output")
    ap.add_argument("--files", nargs="*", help="Java paths (relative to java/src/main/java) or globs")
    ap.add_argument("--out", default=os.path.join(REPO, "artifacts", "logic-diff.json"))
    ap.add_argument("--md", default=os.path.join(REPO, "artifacts", "logic-diff.md"))
    ap.add_argument("--summary", default=os.path.join(REPO, "artifacts", "logic-summary.json"),
                    help="per-file scores and review counts, for port-report.py --logic")
    ap.add_argument("--pages", help="a folder to write logic/<java path>.json in, for the report's Logic view")
    ap.add_argument("--reviewed", default=REVIEWED, help="the reviewed differences (logic-reviewed.json)")
    ap.add_argument("--review", nargs="+", metavar=("JAVA", "MEMBER"),
                    help="record the current difference of these members of a Java file as reviewed "
                         "(every differing member of it when none are named)")
    ap.add_argument("--why", default="", help="with --review: why the difference is fine")
    ap.add_argument("--no-renames", action="store_true", help="don't apply the renames learned from the matching")
    args = ap.parse_args()
    if args.review and not args.files:
        args.files = [args.review[0]]

    with open(args.report, encoding="utf-8") as f:
        rows = json.load(f)["rows"]
    renames = {} if args.no_renames else learned_renames(rows)
    chosen = [r for r in rows if r.get("java") and r.get("cs") and r["status"] in ("ported", "partial")]
    if args.files:
        chosen = [r for r in chosen if any(fnmatch.fnmatch(r["java"], g) or fnmatch.fnmatch(r["java"], "*/" + g)
                                           for g in args.files)]
    ctx = {"types": {} if args.no_renames else learned_type_renames(rows), "namespaces": namespaces(rows),
           "delegates": delegate_methods(rows)}
    sources, results = {}, []
    for row in chosen:
        try:
            results.extend(compare(row, sources, renames, ctx))
        except Exception as e:  # keep going: a prototype should report, not stop
            print(f"warning: {row['java']}: {type(e).__name__}: {e}", file=sys.stderr)
    guards = sum(s.guards for s in sources.values())
    reviewed = load_reviewed(args.reviewed)
    if args.review:
        record_review(results, reviewed, args)
        return  # the outputs would cover this one file: run again without --review for them
    for r in results:
        r["state"], r["why"] = review_state(r, reviewed)
    by_file = collections.defaultdict(list)
    for r in results:
        by_file[r["java"]].append(r)
    os.makedirs(os.path.dirname(args.out), exist_ok=True)
    with open(args.out, "w", encoding="utf-8") as f:
        json.dump({"renames": renames, "typeRenames": ctx["types"], "results": results}, f, indent=1)
    with open(args.summary, "w", encoding="utf-8") as f:
        json.dump({"files": {j: file_summary(rs) for j, rs in by_file.items()}}, f, separators=(",", ":"))
    if args.pages:
        for j, rs in by_file.items():
            path = os.path.join(args.pages, "logic", j + ".json")
            os.makedirs(os.path.dirname(path), exist_ok=True)
            with open(path, "w", encoding="utf-8") as f:
                json.dump([{k: r[k] for k in ("key", "member", "cs", "javaLine", "csLine", "csMember",
                                               "score", "state", "why", "rows")} for r in rs],
                          f, separators=(",", ":"))
    with open(args.md, "w", encoding="utf-8") as f:
        f.write(summary(results, chosen, guards))
    states = collections.Counter(r["state"] for r in results)
    print(f"Wrote {args.out} and {args.md}: {len(results)} member pairs from {len(chosen)} files, "
          f"weighted similarity {weighted(results)}; differing: {states['new']} not reviewed, "
          f"{states['changed']} changed since reviewed, {states['ok']} reviewed", file=sys.stderr)


if __name__ == "__main__":
    main()
