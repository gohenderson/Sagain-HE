# Builds the shared test corpus: the reference strings of PR 268, the strings of the review's
# collation probes, and random strings biased to the characters the exported tables map,
# each followed by a near variant so neighbouring pairs differ by little.
import random, re, sys, glob, os
random.seed(20261216)
ref, probes, tabledir, out = sys.argv[1:5]
def unesc(s): return re.sub(r'\\u([0-9A-Fa-f]{4})', lambda m: chr(int(m.group(1),16)), s)
def fix(s):  # join UTF-16 surrogate pairs written as two escapes
    return s.encode('utf-16','surrogatepass').decode('utf-16','surrogatepass')
corpus=[]
for line in open(ref, encoding='utf-8'):
    if line.startswith('s ') or line.startswith('n '): corpus.append(fix(unesc(line[2:].rstrip('\n'))))
for line in open(probes, encoding='utf-8'):
    for m in re.finditer(r"'((?:[^']|'')*)'", line):
        s=m.group(1).replace("''","'")
        if not s.startswith('http'): corpus.append(s)
singles=set(); contr=set()
for f in glob.glob(os.path.join(tabledir,'*.txt')):
    for line in open(f, encoding='utf-8'):
        if line[0] in '#@': continue
        k=line.split(';')[0].split()
        s=''.join(chr(int(x,16)) for x in k)
        (singles if len(k)==1 else contr).add(s)
singles=sorted(singles); contr=sorted(contr)
marks=[chr(c) for c in range(0x300,0x370)]+['่','้','ั','็','ְ','ً','゙','゚']
thai=[chr(c) for c in range(0xe01,0xe2f)]+[chr(c) for c in range(0xe40,0xe45)]+[chr(c) for c in range(0xe30,0xe3b)]
ascii_=[chr(c) for c in range(0x20,0x7f)]
odd=['\ud800','\udc00','\U0001D11E','\U00020000','\U0001F600','͸','￿','￾','一','㐀','가','가','ß','İ','ı','Å','Å','ẞ','Ǆ','ǅ','ﬁ','½','①','Ａ','\u0000','\t',' ','​']
def pick():
    r=random.random()
    if r<.35: return random.choice(singles)
    if r<.50: return random.choice(contr) if contr else 'a'
    if r<.62: return random.choice(marks)
    if r<.70: return random.choice(thai)
    if r<.90: return random.choice(ascii_)
    if r<.95: return random.choice(odd)
    return chr(random.randrange(0x80,0x10ffff)) if random.random()<.5 else chr(random.randrange(0x80,0x3000))
def mutate(s):
    cs=list(s)
    if not cs: return random.choice(['a','-',' ','́'])
    i=random.randrange(len(cs)); op=random.randrange(6)
    if op==0: cs[i]=cs[i].swapcase()
    elif op==1: cs.insert(i+1,random.choice(marks))
    elif op==2: cs.insert(i,random.choice(['-',' ','\'','.','_','­']))
    elif op==3: del cs[i]
    elif op==4 and len(cs)>1: j=random.randrange(len(cs)); cs[i],cs[j]=cs[j],cs[i]
    else: cs[i]=pick()
    return ''.join(cs)
for _ in range(1800):
    s=''.join(pick() for _ in range(random.randint(1,7)))
    corpus.append(s); corpus.append(mutate(s))
def esc(s):
    b=s.encode('utf-16-be','surrogatepass'); units=[int.from_bytes(b[i:i+2],'big') for i in range(0,len(b),2)]
    return ''.join(chr(u) if 0x20<u<0x7f and u!=0x5c else '\\u%04X'%u for u in units)
with open(out,'w',encoding='ascii') as f:
    for s in corpus: f.write(esc(s)+'\n')
print(len(corpus),'strings')
