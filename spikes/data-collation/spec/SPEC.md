# Table-driven collation engine: functional specification

Version 1, 2026-12-16. This document is the behavioural specification for a collation engine
that reproduces real collators from data tables. It is written for an implementer who has not
read, and must not read, the source code of any Java collator or of any port of one. Everything
below is stated as observable behaviour, checked by the test data that comes with this document.
Where the text and the test data disagree, the test data wins, and the text has a bug: report it.

## 0. Scope, sources and ground rules

**What the engine does.** Given a *table* (a data file in the format of section 2) and *run-time
settings* (section 7), it:

1. turns a string into a sequence of *collation elements* (sections 3 and 4);
2. compares two strings, giving less, equal or greater (section 5);
3. produces a *sort key*, a byte string whose unsigned byte-by-byte order equals the comparison
   order (section 6);
4. optionally, iterates a string's elements while reporting which code points produced each one
   (section 9).

**Conformance targets.** Tier 1 is required. Tiers 2 and 3 are optional and marked as such.

* **Tier 1: OpenJDK 21 `java.text.RuleBasedCollator`.** The engine, loaded with the supplied JDK
  tables, must give exactly the JDK's answers: every compare sign and every key byte in
  `data/corpus/jdk-oracle.txt`, and every locale answer in `data/pr268/`.
* **Tier 1: Unicode DUCET 15.1.** Loaded with `data/unicode/ducet-15.1.txt`, the engine must
  pass the UTS #10 conformance tests in `data/unicode/CollationTest_*_SHORT.txt`.
* **Tier 2: ICU4C / CLDR, glibc, Go.** The format and switches below are enough for these (they
  were checked in an earlier prototype), but their tables are not supplied and nothing here
  requires them.

**Sources you may use.** Only these, and only these:

* UTS #10, Unicode Collation Algorithm (<https://www.unicode.org/reports/tr10/>).
* UAX #15, Unicode Normalization Forms (<https://www.unicode.org/reports/tr15/>).
* The Unicode Character Database files supplied in `data/unicode/`.
* The public API documentation (Javadoc) of `java.text.Collator`, `RuleBasedCollator`,
  `CollationKey` and `CollationElementIterator`. Documentation only: it describes an interface
  and its contract. Do not open any `.java` file.
* ICU's user guide and the ICU4X and pyuca projects, for understanding UCA. Do not copy code from
  them either; the engine is to be written fresh.
* This package: this document, `examples.txt`, and the data files.

**Sources you must not use.** OpenJDK source code in any form, including excerpts in blog
posts, Stack Overflow answers or search results. Any C#, Kotlin, Scala or other port or
translation of `java.text`. Any decompiled JDK class. The Sagain-HE repository, in particular
anything under `src/Saxon/JavaText`. If a search result shows you such code, close it and note
the event in `PROVENANCE.md` (see the project instructions).

**Record what you read.** Keep a log of every external document consulted, with its URL and
date, in `PROVENANCE.md` in the implementation repository.

## 1. Terms

* **Code point:** an integer 0 to 10FFFF. Strings arrive as UTF-16; a well-formed surrogate pair
  is one code point, and an unpaired surrogate is a code point of its own value (D800 to DFFF).
  The engine never rejects or alters unpaired surrogates.
* **Collation element (CE):** a tuple of weights, one per level, plus a *variable* flag. Tables
  have 3 or 4 weighted levels, called primary (level 1), secondary (2), tertiary (3) and
  quaternary (4). Weights are unsigned integers; 0 means "ignorable at this level". A CE is
  *zero* when every weight is 0. A CE is *primary-ignorable* when its primary is 0.
* **Identical level (level 5):** not a weight; a comparison of the normalized code points, used
  only when the run-time strength asks for it.
* **Strength:** a run-time setting saying how many levels take part (section 7).
* **Expansion:** one code point mapped to more than one CE. **Contraction:** more than one code
  point mapped to one CE sequence.

## 2. Table file format

A table is a UTF-8 text file. Lines are processed in order.

* A `#` and everything after it on the line is a comment. Blank lines are ignored.
* A line starting with `@` is a **directive**: `@name` or `@name argument`.
* Any other line is a **mapping**: `lhs ; ce ce …`.

### 2.1 Mapping lines

`lhs` is one or more code points in upper-case hex separated by single spaces. With one code
point the mapping is simple; with more it is a contraction. `lhs` may also be `before | cp`: a
*prefix context*, meaning "cp, when immediately preceded by the code points `before`"
(section 4.4). A prefix context's right side is one code point.

Each CE is written `[` *flag* *w1* `.` *w2* `.` *w3* [ `.` *w4* ] `]`, with hex weights and no
spaces inside the brackets. Missing trailing weights are 0. The flag is one of:

* `.` ordinary;
* `*` variable (UTS #10's variable collation element);
* `+` ordinary, and this CE begins a new *element group* (used by glibc's position level,
  section 5.2.6). Where no `+` appears, every CE of a mapping belongs to one group.

A mapping with no CEs, written `cps ;` followed by nothing, is not used; every supplied mapping
has at least one CE. Weights may need 32 bits (ICU primaries). The same `lhs` never appears
twice in one file.

Mappings for the same code point sequence written in NFD are what the engine looks up after it
normalizes (section 3). Supplied tables already use NFD keys wherever the engine will normalize.

### 2.2 Directives

| Directive | Meaning | Default |
|---|---|---|
| `@format sagain-collation 0` | Format version. Reject other versions. | required |
| `@source text` | Free text: where the table came from. | |
| `@levels N` | Number of weighted levels, 3 or 4. | 3 |
| `@unmapped jdk` \| `uca [base]` \| `explicit` | What a code point with no mapping gets (section 4.5). `base` is hex, default FBC0. | `uca` |
| `@compare jdk` \| `levels` | Comparison method (section 5). | `levels` |
| `@key jdk S T` \| `levels` | Key layout (section 6). `S` and `T` are hex offsets for the `jdk` layout. | `levels` |
| `@mask jdk` | Strength masking and the end element (section 4.6). | off |
| `@backwards 2` | The whole secondary level is read right to left (section 5.2.3). | off |
| `@backwards-chars L set` | Per-character backward direction at level L (section 5.2.4). `set` is hex code points and ranges `A..B`, space-separated. | none |
| `@reorder-prevowels P ; F` | Pre-vowel reordering: code points in set P are moved after the next code point when that code point is in set F (section 4.1). The `; F` part is optional; without it, any next code point that is not itself in P. | off |
| `@contractions contiguous` \| `discontiguous` | Contraction matching (section 4.3). | `contiguous` |
| `@implicitweights A..B; BASE` | As in `allkeys.txt` (section 4.5). May repeat. | |
| `@han-core ranges`, `@han-other ranges` | Code point ranges that get the FB40 and FB80 implicit bases (section 4.5). | |
| `@position L` | glibc's position level at level L (section 5.2.6). | off |
| `@case-first off` \| `lower` \| `upper` | ICU case bits in the tertiary (section 5.2.5). | none |
| `@reorder-leads XX>YY …` | Primary lead-byte permutation (section 5.2.7). | none |
| `@variable-top W` | Informational: the largest variable primary. | |

An unknown directive is an error.

### 2.3 Supplied tables

* `data/tables/jdk/jdk-<name>.txt`: 31 tables, one per distinct JDK rule set. All use
  `@levels 3`, `@unmapped jdk`, `@compare jdk`, `@mask jdk`, `@key jdk S T`; `ca`, `et`, `is`,
  `lt` and `lv` add `@backwards 2`; `th` adds `@reorder-prevowels 0E40..0E44 ; 0E01..0E2E`.
  Weights are at most 16 bits for the primary and 8 for the others.
* `data/tables/jdk/jdk-locales.tsv`: `language tag <TAB> table name <TAB> default strength
  <TAB> default decomposition`, one line per JDK locale, 166 in all, `und` being the root.
* `data/tables/jdk/ref268-locales.tsv`: the same for the locale lines of the PR 268 inputs
  (section 8.3), with the inputs' own spelling of each locale.
* `data/unicode/ducet-15.1.txt`: `allkeys.txt` for UCA 15.1 with a header added. Uses
  `@levels 3`, `@unmapped uca FBC0`, `@compare levels`, `@key levels`,
  `@contractions discontiguous`, the `@implicitweights` lines of `allkeys.txt`, and `@han-core`
  / `@han-other`.

## 3. Normalization

The engine normalizes by itself, from the supplied data, so that results do not depend on the
host platform. `data/unicode/ucd-norm.txt` has one line per code point that has a non-zero
canonical combining class or a decomposition: `CP;CCC;DECOMPOSITION`, where `DECOMPOSITION` is
empty, or a space-separated list of hex code points, optionally preceded by a `<tag>` marking a
compatibility decomposition. Code points not listed have class 0 and no decomposition. The file
is Unicode 15.1; the JDK tables were made with a JDK on Unicode 15.0. No decomposition or
combining class differs between the two.

The run-time *decomposition* setting is one of `none`, `canonical` (NFD) or `full` (NFKD).

* `none`: the code points are used as they are.
* `canonical`: UAX #15 NFD. Apply canonical decompositions recursively (a decomposition's
  code points may decompose further), decompose Hangul syllables AC00 to D7A3 arithmetically
  into 2 or 3 jamo, then apply the canonical ordering algorithm: within each run of code points
  with non-zero combining class, reorder into non-decreasing class, keeping the original order of
  equal classes (a stable sort).
* `full`: the same with compatibility decompositions applied too.

Unpaired surrogates have class 0 and no decomposition; they pass through unchanged, and they
break a run of combining marks. The engine must not throw on them.

The normalized code points feed section 4, and also the identical level (sections 5 and 6).

## 4. From code points to collation elements

Input: the normalized code points `c[0..n)`. Output: a CE list. Steps 4.1 to 4.6 are applied in
this order.

### 4.1 Pre-vowel reordering (`@reorder-prevowels P ; F`)

Scan left to right. When `c[i]` is in P and `c[i+1]` exists and is in F (or, with no F, is not in
P), swap `c[i]` and `c[i+1]`, then continue from `i+2`. So in `0E40 0E40 0E01` (th table) only
the second pre-vowel is swapped: the result is `0E40 0E01 0E40`. Example E10 in `examples.txt`.

### 4.2 Lookup

At position `i`, find the longest mapping that matches: first the contractions that begin with
`c[i]` (section 4.3), longest first, then the simple mapping for `c[i]`. A prefix context
(section 4.4) is checked before either, when the table has any. If nothing matches, the code
point is *unmapped* (section 4.5). Append the mapping's CEs to the output and move past the
code points consumed.

### 4.3 Contractions

`contiguous`: a contraction `c[i] c[i+1] … c[i+k]` matches only if those code points appear
consecutively. The longest match wins. No other matching is done. (JDK and glibc tables.)

`discontiguous`: UTS #10 section 3.3.3, steps S2.1.1 to S2.1.3. After the longest contiguous
match (possibly just `c[i]`), look at the code points following it. Walk forward while the code
point has non-zero combining class. A code point is *blocked* if a skipped code point before it
had an equal or higher class. If an unblocked code point extends the current match to a longer
contraction that exists in the table, take it, mark that code point consumed, and keep walking.
Consumed code points are skipped by later lookups. Stop at the first starter (class 0). (UCA,
ICU, Go tables.)

### 4.4 Prefix contexts

A mapping `before | cp` applies when `cp` is at position `i` and the code points just before
position `i` (in the normalized, reordered sequence, ignoring consumed marks) end with `before`.
The longest matching `before` wins. A prefix-context mapping is tried before contractions and
simple mappings for `cp`. No supplied Tier 1 table has prefix contexts.

### 4.5 Unmapped code points

* `@unmapped jdk`: the CE `[7FFF.0.0]`, followed by one CE per UTF-16 code unit of the code
  point: `[unit.0.0]`. A BMP code point gives 2 CEs; a supplementary one gives 3, the units
  being its surrogate pair; an unpaired surrogate gives 2. Example E7.
* `@unmapped uca BASE`: UTS #10 section 10.1 implicit weights, two CEs:
  `[AAAA.20.2][BBBB.0.0]`, where:
  * for a code point in an `@implicitweights A..B; BASE` range: `AAAA = BASE`,
    `BBBB = (cp − origin) | 8000`, with `origin` the smallest `A` among the ranges that share
    this BASE (the Tangut Supplement range 18D00..18D8F counts from 17000);
  * otherwise `AAAA = base + (cp >> 15)` and `BBBB = (cp & 7FFF) | 8000`, where `base` is
    FB40 for a code point in `@han-core`, FB80 for one in `@han-other`, and the directive's BASE
    (FBC0) for anything else, including unassigned code points, noncharacters and surrogates.
* `@unmapped explicit`: every code point is listed; an unmapped one is an error.

### 4.6 JDK strength masking and the end element (`@mask jdk`)

With this directive, after the CE list is built and before comparison or key building:

1. Every CE is cut to the run-time strength: at primary strength its secondary and tertiary
   become 0; at secondary strength its tertiary becomes 0; at tertiary and identical strength
   nothing changes.
2. The CE `[FFFF.FF.FF]` is an *end element*. At tertiary or identical strength, the list ends
   just before the first end element: it and everything after it are dropped. At primary and
   secondary strength it is not special; after step 1 it is `[FFFF.0.0]` or `[FFFF.FF.0]` and
   stays in the list.

Zero CEs stay in the list; they matter in section 5.1. Examples E3, E11, E11b to E11d.

Background, so the behaviour makes sense: in the JDK tables `ar`, `ko`, `zh` and `zh_HK`, 10 to
15 code points that only begin contractions (such as 0653 in `ar` and 3099 in `ko`) are mapped
to the end element. So at tertiary strength, `z 0653 0359 90FD` compares equal to `z`, and its
key is the key of `z`. This is the behaviour the oracle records, and it must be reproduced.

## 5. Comparison

The table's `@compare` selects the method. Both methods first build each string's CE list
(section 4) with the run-time settings, then apply the strength.

### 5.1 Method `jdk`

Let `x` and `y` be the two CE lists after section 4.6. Let `S` be true when strength is at least
secondary, `T` true when strength is at least tertiary, and `backwards` be the run-time
backwards setting if given, else `@backwards 2`. The comparison is defined by the following
rules, applied to one *pending result* that starts as *equal*. The rules are stated so that the
test data can be checked against each; `examples.txt` gives an observed case for each.

Walk the two lists in lockstep with indexes `i` and `j`, both from 0, while both have CEs left.
Let `p = x[i]` and `q = y[j]`.

* **R1, equal CEs.** If `p` and `q` have the same three weights: advance both. In addition, when
  `backwards` is on, `p` has a non-zero primary, and `S` is currently off: set `S` back to its
  initial value and set `T` off. (Example E9, E9b.)
* **R2, different primaries.** Otherwise, if the primaries differ:
  * R2a. If `p` is a zero CE, advance `i` only. Else if `q` is a zero CE, advance `j` only.
    (Zero CEs are passed over only here, against a CE that has a primary. Example E4.)
  * R2b. Else if `p` is primary-ignorable: if `S` is on, the pending result becomes *greater* and
    `S` is set off; advance `i` only. Symmetrically, if `q` is primary-ignorable: if `S` is on,
    the pending result becomes *less* and `S` is set off; advance `j` only. (An unmatched accent
    is a secondary-class difference. Example E6.)
  * R2c. Else both primaries are non-zero and different: the result is less or greater by the
    primary, and the comparison ends. (Example E1, E19.)
* **R3, same primary, different lower weights.** Otherwise (same primary, including both 0):
  if `S` is on and the secondaries differ, the pending result becomes less or greater by the
  secondary and `S` is set off; else if `S` is on, `T` is on and the tertiaries differ, the
  pending result becomes less or greater by the tertiary and `T` is set off. Advance both.
  (A zero CE against an accent reaches this rule and counts as secondary 0: examples E20, E20b.
  Case against accent: E2, E5.)

When one list is exhausted, for each remaining CE `r` of the other list, in order: if `r` has a
non-zero primary, the result is greater (if it is in `x`) or less (if in `y`) and the comparison
ends; otherwise, if `r`'s secondary is non-zero and `S` is on, the pending result becomes greater
or less in the same way and `S` is set off. Remaining tertiary-only CEs change nothing. (E6, E18.)

Finally, if the pending result is *equal* and the strength is identical, compare the two
strings as normalized by the run-time decomposition setting (not truncated by section 4.6),
UTF-16 code unit by code unit, unsigned; a proper prefix is less. (E12, E12b.)

Consequences worth checking against the data: among positions with equal primaries, the
earliest secondary-class event (R2b or an R3 secondary difference) decides, even when an
earlier tertiary difference was seen (E5); a later primary difference overrides everything
earlier (E19); in `backwards` mode an equal base letter after a secondary-class event lets a
later secondary-class event replace it, and switches tertiary differences off (E9b).

### 5.2 Method `levels`

UTS #10 section 4. Build each string's sort key as a list of weight lists, one per level, then
compare level by level: at each level compare the weight lists lexicographically as unsigned
integers; a shorter list that is a prefix of the other is less; the first level that differs
decides. If all levels are equal and strength is identical, compare the NFD code point sequences
of the two strings as integers, a proper prefix being less.

The levels that take part are `min(strength, L)`, where `L` is `@levels`, plus one more
(the quaternary) when the *shifted* setting is on and strength is at least 4.

For each CE of the list, in order, with weights `w1..w4` (missing ones 0):

#### 5.2.1 Non-ignorable (shifted off)

Append each non-zero `wk` to level `k`'s list. Zero weights add nothing.

#### 5.2.2 Shifted (shifted on)

UTS #10 section 4.3.3, option "shifted". Keep a flag *after-variable*, initially false.

* A zero CE adds nothing and leaves the flag alone.
* A variable CE (flag `*`): its quaternary becomes its primary, and levels 1 to 3 add nothing;
  set after-variable.
* A primary-ignorable CE while after-variable is set: adds nothing at any level.
* Any other CE: clear after-variable when its primary is non-zero; its quaternary is the
  maximum weight (larger than any primary: use 2^32 − 1); levels 1 to 3 as in 5.2.1.

Quaternary weights go to level 4's list, which then takes part when strength is at least 4.

#### 5.2.3 `@backwards 2`, or the run-time backwards setting

After the lists are built, reverse level 2's list.

#### 5.2.4 `@backwards-chars L set` (glibc)

Each code point of the input (and each `+` group within a mapping) is an *element group* that
owns the weights its CEs put on level L. After the level L list is built, find each maximal run of
consecutive groups whose code point is in `set` (groups with no weight at level L still count as
members, and still bound the run), and reverse the order of the groups in the run, keeping each
group's own weights in their order. Groups outside such runs stay where they are.

#### 5.2.5 `@case-first` (ICU)

The tertiary weight's two highest bits (of 16) are case bits. With `off`, clear them before
use. With `upper`, invert them (XOR C000). With `lower`, use them as they are. A tertiary of 0
stays 0.

#### 5.2.6 `@position L` (glibc)

After level L's list is built and grouped as in 5.2.4, rebuild it as: for each element group
that has at least one weight at level L, first the number `1 + k`, where `k` is the number of
groups immediately before it with no weight at level L (counting from the previous group that
had one, or from the start), then its weights. Groups with no weight contribute nothing of their
own.

#### 5.2.7 `@reorder-leads` (ICU)

Each `XX>YY` maps primary lead byte `XX` (the top 8 bits of a 32-bit primary) to `YY`. Apply the
map to every non-zero primary, and to every quaternary that came from a variable primary,
before the weights are appended.

## 6. Sort keys

### 6.1 Layout `levels`

The key is the concatenation, level by level in order, of each level's weights as big-endian
integers of a fixed width per level, followed by a separator smaller than any weight (a zero of
that width) between levels. The identical level, when present, appends the NFD code points as
big-endian 24-bit integers after a final separator. Byte-wise unsigned comparison of two keys
must give the same order as section 5.2. (The exact width is the implementer's choice, as long
as the order is preserved and the same table always gives the same key.)

### 6.2 Layout `jdk S T`

The key is a sequence of 16-bit units, each written as two bytes, high byte first. Let the CE
list be the one after section 4.6. Three unit lists are built, *P*, *S2* and *T3*, from the CEs
in order, skipping zero CEs:

* A CE with a non-zero primary appends `primary + 1` to P; if strength is at least secondary it
  appends `secondary + 1` to S2; if strength is at least tertiary it appends `tertiary + 1` to T3.
* A primary-ignorable CE appends `secondary + S` to S2 if its secondary is non-zero and strength
  is at least secondary, and `tertiary + T` to T3 if its tertiary is non-zero and strength is at
  least tertiary. `S` and `T` are the directive's offsets.

When `backwards` is on: reverse each maximal run of consecutive units in S2 that came from
primary-ignorable CEs, then reverse S2 as a whole (example E9b).

The key is `P, 0000, S2, 0000, T3`, and, when strength is identical, `0000` followed by the
UTF-16 units of the string normalized by the run-time decomposition setting (example E12).
So the empty string's key at tertiary strength is `0000 0000`, and at identical strength
`0000 0000 0000`.

Byte-wise unsigned comparison of two such keys gives the same order as section 5.1 for the same
settings; the oracle checks the bytes themselves, since they are visible to callers through
`fn:collation-key`.

## 7. Run-time settings

| Setting | Values | Notes |
|---|---|---|
| strength | 1 primary, 2 secondary, 3 tertiary, 4 quaternary, 5 identical | The JDK's `Collator` numbers these 0, 1, 2 and 3 (identical); the oracle files use the JDK numbering. Quaternary (4) is only meaningful with `levels` and shifted. |
| decomposition | none, canonical, full | The JDK numbers these 0, 1, 2. |
| shifted | off, on | `levels` only. |
| backwards | unset, off, on | Overrides `@backwards 2` when set. |

A table plus settings must be usable from several threads at once without shared mutable
state, so that one loaded table serves a whole process.

## 8. Conformance data and checks

### 8.1 Corpus and JDK oracle

`data/corpus/corpus.txt`: 8,252 lines, one string per line, ASCII. A line is a sequence of
UTF-16 code units: a printable ASCII character other than backslash stands for itself; `\uXXXX`
(upper-case hex) is one code unit. A surrogate pair is two escapes; some lines contain lone
surrogates and some contain `\u0000`. An empty line is the empty string.

`data/corpus/jdk-oracle.txt.gz` (gzip): for each of 31 tables × 8 settings, a block of
`2 + 8252` lines:

1. `mode <tag>:<strength>:<decomposition>`: `<tag>` is a language tag whose table is given by
   `jdk-locales.tsv`; strength and decomposition are in JDK numbering (0–3 and 0–2).
2. One line of 2 × 8252 signs: for `i` in 0..8251, the sign (`<`, `=` or `>`) of
   `compare(s[i], s[(i+1) mod n])`; then a space; then for `i` in 0..8251 the sign of
   `compare(s[i], s[(i+37) mod n])`.
3. 8,252 lines: the key of `s[i]`, lower-case hex, no spaces.

Required: every sign and every key line equal. The settings tried are (strength, decomposition)
= (2,0), (0,0), (1,0), (3,0), (2,1), (3,1), (1,2), (3,2).

### 8.2 UCA conformance

`data/unicode/CollationTest_NON_IGNORABLE_SHORT.txt` and `CollationTest_SHIFTED_SHORT.txt`
(Unicode, UCA 15.1). Each non-comment line is a string as space-separated hex code points,
possibly followed by `;` and a comment. With the DUCET table, decomposition canonical,
strength 3 and shifted off for the first file, strength 4 and shifted on for the second, each
line must compare greater than or equal to the line before it; when equal, the NFD code point
sequences must be in non-decreasing order (the test's tie-break). Required: 180,158 and 196,497
ordered pairs respectively, all in order.

### 8.3 PR 268 reference answers

`data/pr268/JavaTextReference.inputs.txt` and `JavaTextReference.expected.txt` are test files
from the Sagain-HE project (test data, not source). Only the locale lines are in scope here.

Inputs: lines `s <string>` give the string list, in file order, in the escape form of 8.1 (a line
that is exactly `s ` or `s` is the empty string); there are 701. Lines `l <language> <country>`
name locales, 63 of them; `data/tables/jdk/ref268-locales.tsv` maps each, in the same spelling, to a table
name and the JDK's default strength and decomposition for it (always 2 and 0). Ignore `n`, `r`
and `u` lines.

Expected: lines `operation<TAB>result`. For each locale line `l L C` and each of the 8 settings
of 8.1, in that order, with `n = 701`:

* `key l L C 2 0 <i>` for each `i` that is a multiple of 16, only for setting (2,0): the hash of
  `key(s[i])`.
* `compare l L C <st> <dec>`: the signs as in 8.1, `i` vs `i+1 mod n`, a space, `i` vs
  `i+37 mod n`.
* `keys l L C <st> <dec>`: a running hash over all keys: start from the seed; for each `i` in
  order, fold `key(s[i])` as below.

The hash is FNV-1a, 64 bits, printed as 16 lower-case hex digits: seed
`cbf29ce484222325`; to fold one byte `b`: `h = (h XOR b) × 100000001b3` modulo 2^64. To fold a
key: fold each of its bytes, then fold the byte `ff`. The `key` line hashes the key from the
seed; the `keys` line continues from the previous string's value. (`locale` lines in the
expected file, and everything from `rules`, `uri`, `normalize`, `block` and `match` lines, are
out of scope.)

Required: all 3,780 in-scope lines equal.

### 8.4 Worked examples

`examples.txt` lists small cases with the JDK's observed elements, keys and compare results,
grouped by the rule they illustrate. Use them while implementing; the oracle is the final check.

## 9. Required interface

Language-neutral; a C binding is sketched in section 10.

* `table_load(bytes or path) → table`; `table_free`.
* `elements(table, settings, string) → CE list`, and an iterator form that also yields, for each
  CE, the index of the first UTF-16 unit of the code point sequence that produced it (its
  mapping's `lhs`, after reordering and consumption) and the index just past it. Saxon's
  substring matching (`contains`, `starts-with`, `substring-before` with a collation) needs those
  offsets. The offsets refer to the original string, not the normalized one: a code point that
  came from a decomposition maps to the unit range of the code point it came from.
* `compare(table, settings, a, b) → −1 | 0 | 1`.
* `key(table, settings, string) → bytes`.

Keys and comparisons must agree with each other and with the oracle for every table and every
setting.

## 10. Notes for the implementation (C# recommended)

The specification is language-neutral. The recommended target is C# on .NET, written for speed
with the language's low-level features rather than in C: a managed engine avoids per-call
interop with the UTF-16 strings the caller holds, native binaries per platform, and a second
toolchain, and loses little once allocation is out of the compare path. These are suggestions,
not requirements, except where marked *must*.

* **Table representation.** Parse the text form once into flat arrays: a two-level index by
  code point giving an offset and count into one `uint[]` (or a `struct` array) of CEs; a
  contraction trie keyed by first code point; a small record of the directives. A versioned
  binary form of the same content, loadable with one read and no parsing, is welcome; the text
  form stays the interchange format.
* **No allocation on the compare path.** Take `ReadOnlySpan<char>` inputs. Build CEs into a
  `stackalloc` or pooled buffer (`ArrayPool<T>`) and grow only for long strings. Stop as soon
  as rule R2c fires. Normalize lazily: a string whose code points are all below 0300 and not
  Hangul needs no decomposition, and most strings are such.
* **Keys.** Write into a caller-supplied `Span<byte>` with a "bytes needed" return; offer an
  allocating convenience overload.
* **No LINQ, no closures, no interface dispatch** in the inner loops; `struct` CEs; `ref`
  locals; `[MethodImpl(AggressiveInlining)]` where it measurably helps.
* **Thread safety (must).** A loaded table is immutable after load; all per-call state is on
  the stack or in caller-owned or pooled buffers.
* **Strings (must).** Input is a span of UTF-16 code units with a length, never terminated by
  `\u0000`, which is a legal character (examples E4, E12, E20b). Unpaired surrogates are
  ordinary.
* **Errors (must).** Malformed tables are rejected at load with a message; strings are never
  rejected.
* **Targets.** The consumer targets .NET Framework 4.6.2 and 4.8 as well as .NET 6 to 11, so
  the library should multi-target `netstandard2.0` (spans via the `System.Memory` package, or
  `#if` fallbacks) and `net6.0`+. Native AOT and ReadyToRun are the consumer's choice and need
  nothing special beyond avoiding reflection.
* **Build.** Warnings clean with nullable references on, a test runner that reads the files of
  section 8 and prints the counts in the same form as this document's conformance targets, and
  a benchmark that reports compares per second and keys per second on the corpus.
