# Spike: the DUCET (allkeys.txt) as an engine table: allkeys.txt's own lines, after a header
# that names the switches UTS #10 implies and the Han ranges for implicit weights.
import sys, re
allkeys, proplist, out = sys.argv[1:4]
han=[]
for line in open(proplist, encoding='utf-8'):
    m=re.match(r'([0-9A-F]+)(?:\.\.([0-9A-F]+))?\s*;\s*Unified_Ideograph', line)
    if m: a=int(m.group(1),16); b=int(m.group(2) or m.group(1),16); han.append((a,b))
core=[]; other=[]
for a,b in han:
    in_core = (0x4E00<=a<=0x9FFF) or (0xF900<=a<=0xFAFF)
    (core if in_core else other).append((a,b))
fmt=lambda rs: ' '.join('%04X..%04X'%(a,b) if a!=b else '%04X'%a for a,b in rs)
with open(out,'w',encoding='utf-8') as f:
    f.write('@format sagain-collation 0\n@source Unicode DUCET allkeys.txt 15.1.0\n@levels 3\n@unmapped uca FBC0\n@compare levels\n@key levels\n@contractions discontiguous\n')
    f.write('@han-core '+fmt(core)+'\n@han-other '+fmt(other)+'\n')
    for line in open(allkeys, encoding='utf-8'):
        if line.startswith('@version'): continue
        f.write(line)
