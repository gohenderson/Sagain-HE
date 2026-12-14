#!/usr/bin/env python3
"""Writes the weekly security report (Markdown) to stdout, or nothing when all is clear.

Reads vulnerable.txt and outdated.txt (dotnet list package), asks GitHub for open code scanning
alerts, and compares java/SOURCE.txt with the newest source zip in Saxonica/Saxon-HE.
"""
import json
import os
import re
import subprocess
import sys


def gh(path):
    try:
        out = subprocess.run(["gh", "api", path, "--paginate"], capture_output=True, text=True, check=True).stdout
        return json.loads(out) if out.strip() else []
    except (subprocess.CalledProcessError, json.JSONDecodeError) as e:
        print(f"couldn't read {path}: {e}", file=sys.stderr)
        return None


# Target frameworks whose test packages are held back on purpose (Directory.Packages.props):
# xUnit v3 2.0, its Visual Studio runner 3.1 and Microsoft.NET.Test.Sdk 17.14 need .NET 8, so
# the tests on .NET 6 and 7 stay on the last versions that support them. Newer versions there
# aren't something to act on, so the report leaves them out.
PINNED_FRAMEWORKS = {"net6.0", "net7.0"}


def packages(path, marker, skip_frameworks=frozenset()):
    """Lines of `dotnet list package` output that name a package (">" rows), each with its
    target framework, leaving out the frameworks in skip_frameworks."""
    try:
        text = open(path).read()
    except OSError:
        return []
    if marker and marker not in text:
        return []
    rows = []
    framework = None
    for line in text.splitlines():
        line = line.strip()
        header = re.match(r"\[([^\]]+)\]:", line)
        if header:
            framework = header.group(1)
        elif line.startswith(">") and framework not in skip_frameworks:
            rows.append(f"{line} [{framework}]" if framework else line)
    return list(dict.fromkeys(rows))


sections = []

vulnerable = packages("vulnerable.txt", "has the following vulnerable packages")
if vulnerable:
    sections.append("## Vulnerable NuGet packages\n\n" + "\n".join(f"- `{v}`" for v in vulnerable))

outdated = packages("outdated.txt", "has the following updates", PINNED_FRAMEWORKS)
if outdated:
    sections.append("## Newer NuGet packages\n\nDependabot should offer these; merge its pull requests.\n\n"
                    + "\n".join(f"- `{o}`" for o in outdated))

repo = os.environ["REPO"]
alerts = gh(f"repos/{repo}/code-scanning/alerts?state=open&per_page=100")
if alerts:
    lines = [f"- [{a['rule'].get('security_severity_level') or a['rule'].get('severity')}] {a['rule']['description']} "
             f"({a['tool']['name']}): {a['html_url']}" for a in alerts]
    sections.append("## Open code scanning alerts\n\n" + "\n".join(lines))

# Saxonica's newest Saxon-HE source zip for the major version java/ came from.
source = open("java/SOURCE.txt").read()
m = re.search(r"Saxon-HE (\d+)\.(\d+)", source)
if m:
    major, minor = int(m.group(1)), int(m.group(2))
    files = gh(f"repos/Saxonica/Saxon-HE/contents/{major}/source") or []
    minors = [int(x.group(1)) for f in files if (x := re.fullmatch(rf"saxon{major}-(\d+)source\.zip", f.get("name", "")))]
    if minors and max(minors) > minor:
        sections.append(f"## Newer Saxon-HE source\n\nSaxonica has published Saxon-HE {major}.{max(minors)}; java/ is {major}.{minor}. "
                        "Publish its zips as a saxon-he release (BUILDING.md), run `tools/extract-source.sh` for the new version, and port the differences.")

if sections:
    print("This week's security report found something to look at.\n\n" + "\n\n".join(sections))
