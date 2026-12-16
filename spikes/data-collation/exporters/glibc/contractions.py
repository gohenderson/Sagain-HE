# Spike: the multi-character collating elements a glibc locale defines, from its source and
# every file it copies (/usr/share/i18n/locales), one UTF-8 string per line.
import re, sys, os
D='/usr/share/i18n/locales'
seen=set(); out=set()
def sym(s):
    return re.sub(r'<U([0-9A-Fa-f]{4,6})>', lambda m: chr(int(m.group(1),16)), s)
def walk(name):
    if name in seen or not os.path.exists(os.path.join(D,name)): return
    seen.add(name)
    for line in open(os.path.join(D,name), encoding='utf-8', errors='replace'):
        m=re.match(r'\s*collating-element\s+\S+\s+from\s+"([^"]*)"', line)
        if m:
            s=sym(m.group(1))
            if len(s)>1 and '<' not in s: out.add(s)
        m=re.match(r'\s*copy\s+"([^"]+)"', line)
        if m: walk(m.group(1))
walk(sys.argv[1])
for s in sorted(out): print(s)
