# Spike: one data-driven collation engine for several real collators

**Question.** Can one generic, table-driven comparer, written from UTS #10 rather than translated
from OpenJDK, reproduce real collators exactly from data alone? If so, what table format and what
engine switches does it take?

**Answer.** Yes, for every system tried, with a small, enumerable set of switches. Each system's
own table builder was run offline and its compiled result saved as data. The one engine then
matched each system on the test corpus, apart from a few explained edge cases:

| System | Tables | What was checked | Match |
|---|---|---|---|
| OpenJDK 21 `java.text.RuleBasedCollator` | 31 rule sets (all 166 JDK locales) | 8,252-string corpus × 8 strength/decomposition modes, compare and `CollationKey` bytes | **4,092,992 / 4,092,992 compares, 2,046,496 / 2,046,496 keys** |
| | | PR 268's `JavaTextReference` locale answers (60 locales × 8 modes) | **3,780 / 3,780** |
| | | The port's own test suite with the engine plugged in (`SAGAIN_DATA_COLLATION`) | **1,312 tests pass** |
| | | The review's 121 collation probes, through Saxon, against Saxon on Java | **121 / 121** |
| Unicode DUCET 15.1 (`allkeys.txt`) | 1 | UTS #10 `CollationTest_NON_IGNORABLE_SHORT` / `_SHIFTED_SHORT` | **180,158 / 180,158 and 196,497 / 196,497** |
| CLDR 44 via ICU4C 74 | root + 16 tailorings | corpus × 6 modes (strengths 1–3, identical, shifted 3 and 4) against `ucol_strcoll` | **1,683,407 / 1,683,408** |
| glibc 2.39 | 17 locales | corpus against `strcoll`, and against `strcmp` of `strxfrm` | **277,304 / 277,304 vs strxfrm**; 276,883 vs strcoll |
| Go `golang.org/x/text/collate` v0.45.0 | 16 locales | corpus against `CompareString` | 260,953 / 260,992 |

The rest of each row is explained under "Mismatches". In short: the one ICU miss is a quaternary
bit that ICU's public iterator doesn't show. The glibc strcoll misses are pairs where glibc's own
`strcoll` and `strxfrm` disagree, and the engine follows `strxfrm`. The Go misses come from Go's
contraction matching next to combining marks, which this spike didn't finish modelling.

Windows NLS isn't covered: it can't be run on Linux. MySQL wasn't tried.

## How it works

```
real collator ──(exporter, run offline)──▶ table file ──▶ generic engine ◀── run-time settings
```

* **Exporters** (`exporters/`) ask each system, through its own public API wherever there is one,
  for the collation elements of every code point and every contraction:
  * **JDK**: `CollationElementIterator`. Reflection is used only to list the contraction
    strings and to read four numbers (French flag, Thai flag, two key offsets).
  * **ICU**: `ucol_next`, with the 32-bit halves put back together, `ucol_getContractionsAndExpansions`,
    sort keys for the script-reordering map, and `ucol_getVariableTop`.
  * **glibc**: `strxfrm` per character, plus the collating elements listed in the locale sources.
  * **Go**: the collator's own `Weighter`, reached by reflection. Contractions were found by asking
    it which pairs and triples it matches in one go.
  * **DUCET**: `allkeys.txt` as it is, with a header.

  No exporter copies any code. They run each system and write down what it answers.
* **The engine** (`engine/Engine.cs`, `Table.cs`, `Normalizer.cs`, about 1,100 lines) was written
  from UTS #10 and UAX #15, and from what each system was seen to do on test data. Nothing in it
  is translated from OpenJDK, ICU or glibc.
  * It normalizes with data from `tables/unicode/ucd-norm.txt` (UnicodeData decompositions and
    combining classes), so results don't depend on the host's ICU or NLS.
  * It builds collation elements: longest match, optionally discontiguous, with prefix contexts
    and implicit weights.
  * It compares by one of two methods, UTS #10 levels or the JDK's single pass, and builds either
    kind of key.
* **Oracles** (`exporters/*/Oracle*`, `oracle_*`) run the real collator on the same corpus. The
  engine's `Program.cs` compares the two.

## The table format

A table is a text file, close to `allkeys.txt`: a DUCET file loads almost unchanged. Directives
come first, then one mapping per line.

```
@format sagain-collation 0
@source OpenJDK 21.0.13 java.text.RuleBasedCollator th
@levels 3
@unmapped jdk                  # jdk | uca [base] | explicit
@compare jdk                   # jdk | levels
@mask jdk
@key jdk 7D 7                  # jdk <secondary offset> <tertiary offset> | levels
@reorder-prevowels 0E40..0E44 ; 0E01..0E2E
0E01 ; [.006E.00.00]
0E40 ; [.00A8.00.00]
00E1 ; [.0052.00.00][.0000.13.00]   # an expansion
0063 0068 ; [.005C.00.00]           # a contraction (cs "ch")
30FC|30AB ; [...]                   # a prefix context (X|Y: Y after X), supported, not needed so far
0653 ; [.FFFF.FF.FF]                # JDK: a contraction starter with no mapping of its own
```

* **Mapping line:** `cps ; ce ce …`. A collation element is `[` + flag + weights + `]`. The flag
  is `.` for normal, `*` for variable and `+` for "starts another element" (glibc). Weights are
  hex, as many levels as the table has. Primaries can be up to 32 bits (ICU), and glibc's are
  decoded byte strings.
* **Keys are in NFD** whenever the engine will normalize. One Go mismatch class went away once
  the exporter wrote NFD keys.
* **Format choice:** compact text, not JSON, because about 99% of lines are `cps ; ce`. JSON would
  roughly triple the size and add nothing. For shipping, the same content would go in a binary
  form: code point → offset into a CE array, plus a contraction trie. The text form is for
  review and diffs.

### Sizes

| Tables | Text | gzip -9 | Note |
|---|---|---|---|
| JDK, 31 rule sets | 9.1 MB | 1.6 MB | Every table is complete: JDK tailorings renumber all orders, so they can't be stored as a difference from root. `ja`, `zh` and `zh_HK` are 1.4–1.8 MB each (Han lists); root is 132 KB. The port's `collation-rules.txt` is 250 KB, because rules compile at run time. |
| DUCET 15.1 | 2.0 MB | 325 KB | Implicit weights by formula |
| ICU root, as exported | 34 MB | 5.7 MB | Every code point written out |
| ICU root, explicit part only | 2.1 MB | 273 KB | The other 1.06M lines are single implicit elements; an ICU implicit-weight switch would drop them |
| ICU tailorings as differences from root | 0.2 KB (de, ru, fr-CA) to 700 KB (zh) | 0.2 KB to 128 KB | ICU root weights don't move under tailoring, so differences are small |
| glibc, per locale | 56 MB | 3.2 MB | glibc has no implicit weights; needs run-length ranges |

## The switches

Each switch below was needed by at least one real collator. A check of a system failed without it.

1. **Comparison method** (`@compare`)
   * `levels`: UTS #10 sort keys, level by level. Used by DUCET, ICU, glibc and Go.
   * `jdk`: java.text's single interleaved pass.
     * Primaries decide at once.
     * The first secondary difference among elements with equal primaries wins over any tertiary
       difference, and the first tertiary difference is kept if there is none.
     * An extra primary-ignorable element counts as a secondary difference.
     * A completely ignorable element is skipped only when the other side's element has a
       primary. Against a primary-ignorable element it counts as secondary 0. This rule alone
       cost 8 mismatches before it was found.
     * Leftover elements: any primary decides; otherwise a secondary counts; tertiaries are
       ignored.
2. **Key layout** (`@key`)
   * `levels`: one weight list per level.
   * `jdk`: UTF-16 units, big-endian.
     * Primaries + 1, then 0000, then secondaries, 0000, tertiaries.
     * Primary-ignorable elements add their secondary and tertiary plus per-table offsets
       (`maxSecOrder+1`, `maxTerOrder+1`), and only when non-zero.
     * At identical strength: 0000 and the normalized string.
     * The exact bytes matter, because `fn:collation-key` exposes them.
3. **Strength masking** (`@mask jdk`). java.text cuts each element to the strength's levels.
   It also maps 10–15 characters per table in `ar`, `ko`, `zh` and `zh_HK` to −1, its own end marker.
   These characters, such as U+0653 and U+3099, only begin contractions.
   * At tertiary strength and above, the string ends there, so `zٓ…` compares equal to `z`.
   * At primary or secondary strength, −1 is masked into an element `[FFFF.FF]` and the string
     goes on.

   This is a real JDK bug, and the port reproduces it.
4. **Backward secondaries**
   * UCA/ICU `@backwards 2` reverses the whole level (fr-CA in ICU).
   * The JDK's French mode is different in both compare and key:
     * In compare, each equal non-ignorable element re-arms the secondary check and turns the
       tertiary check off.
     * In the key, each run of accent secondaries is reversed, then the whole list is reversed.
       So accents keep their order but move ahead of their base.
   * glibc has **per-character direction** (`@backwards-chars 2 <set>`). Each script section
     has its own direction, so a run of backward characters is reversed one character at a time,
     and the rest stay forward. Characters with no level-2 weight in a backward section
     (punctuation in `<SPECIAL>`) keep a run going.
5. **Thai and Lao pre-vowels** (`@reorder-prevowels P ; F`). The JDK's `th` swaps a pre-vowel only
   when a Thai consonant (0E01..0E2E) follows it, not before any character. CLDR, ICU, glibc and Go
   don't reorder, because UCA dropped logical-order exceptions in 6.2. No JDK locale maps Lao.
6. **Unmapped characters** (`@unmapped`)
   * JDK: `[7FFF.0.0]`, then one primary per UTF-16 unit (a supplementary character gives 3
     elements).
   * UCA: implicit weights. The Han core ranges and the `@implicitweights` ranges are listed in
     the header. Tangut Supplement counts from U+17000, the first range with the same base, not
     from its own start; that cost the only DUCET failure.
   * ICU, glibc and Go were exported explicitly.
7. **Contraction matching** (`@contractions`)
   * Contiguous longest match: JDK and glibc.
   * UTS #10 discontiguous matching over unblocked non-starters: DUCET, ICU and Go.
   * Go's own rule near combining marks is a third variant, not finished (see "Mismatches").
8. **Prefix contexts** (`X|Y`). Supported. ICU's and Go's prefixes worked exported as
   contractions on this corpus, once the keys were in NFD.
9. **Variable weighting.** A `*` flag in the data, with non-ignorable or shifted chosen at run
   time.
   * Non-variable quaternary weights must sit above any 32-bit primary.
   * ICU's variable range starts above the merge separator U+FFFE.
10. **Case bits** (`@case-first off|lower|upper`). ICU keeps case in the tertiary's top two bits;
    `da` is upper-first.
11. **Script reordering** (`@reorder-leads 61>27 …`). ICU applies reorder codes (`ru`, `ja`, `zh`,
    `ko`, `th`, `ar`) after its iterator, so the table carries a primary lead-byte permutation,
    read from sort keys.
12. **Position level** (`@position 4`, glibc). Before each element's level-4 weights comes
    1 + the number of elements just before it with no weight at that level. A character can be
    several elements: a Hangul syllable is 3 (`+` flag).
13. **Normalization** (run time: none, NFD or NFKD).
    * The identical level compares the NFD code points in UCA and ICU.
    * In the JDK it compares the string normalized per the decomposition mode, by UTF-16 unit.

## Mismatches

* **ICU, 1 of 1,683,408** (`ja`, shifted, quaternary): ICU distinguishes hiragana from katakana with
  quaternary bits in the tertiary's low byte, and `ucol_next`'s 32-bit form drops them. A fix:
  export those bits from quaternary sort keys of single characters.
* **glibc, 421 pairs against strcoll** (23–29 per locale, none in `ja_JP` or `ko_KR`): glibc's own
  `strcoll` and `strcmp(strxfrm)` disagree on exactly these pairs. Example: `้͚` and
  `͚_้` after a Han and an unassigned character. The disagreement is in the position
  level, where strxfrm and strcoll count positions differently. The engine follows strxfrm on all
  277,304 pairs. Following strcoll would need a model of strcoll's position counting. That isn't
  done here, and it may be a glibc bug.
* **Go, 39 of 260,992:**
  * 15 are one pattern, `й` against `йͅ`: after NFD the contraction й is
    contiguous but a non-starter follows it.
  * Others are Hungarian `dz` + caron, Danish `AA` + diaeresis, and 2 `zh` cases.
  * Go doesn't take a contraction that a combining mark follows, yet it does take a discontiguous
    one (`ї̩`). A simple "next must be a starter" switch made things worse. The real
    rule is in x/text's `colltab` (BSD-licensed); reading it would settle it.

## Speed, against the current port (same strings, same process)

The `bench/` project measures the engine against the port's JavaText collator (8,252 strings,
.NET 10, Release, best of 5):

| Time, engine ÷ port | compare | key | sort 8,252 strings |
|---|---|---|---|
| root, de, sv, ja, th × (tertiary, no decomposition), (tertiary, canonical), (identical, canonical) | 0.76–2.06× (most 1.8–2.0×) | 0.74–1.51× (most 0.8–0.95×: the engine is faster) | 1.19–1.59× |

The port does about 1.4–3.7 M compares/s on this corpus and the engine 1.1–1.9 M/s.

The engine is unoptimized. It builds the whole element list of both strings before comparing,
allocates per call, and normalizes every string, even ASCII ones. The usual fixes would close the
gap, and they don't change the design:
* produce elements lazily and stop at the first primary difference;
* add an ASCII/Latin-1 fast path;
* keep the tables in a flat array or trie.

## What still needs a rule parser

* Saxon's `rules=` parameter (`http://saxon.sf.net/collation?rules=…`) builds a
  `java.text.RuleBasedCollator` from rule text at run time, so no table can be prepared for it.
  PR 268's 17 rule sets (`r` lines) and their answers are the test cases.
* The data route covers all `lang=` collations. `rules=` still needs either:
  * (a) the ported OpenJDK builder, kept for that one parameter; or
  * (b) a new builder that turns JDK rule syntax into this table format.
* For (b), the rule syntax is documented in the `RuleBasedCollator` Javadoc.
  * Matching `compare` needs only relative order.
  * Matching `fn:collation-key` bytes needs the JDK's numbering of orders (how increments,
    expansions, `@` and `!` are assigned).
  * That numbering would have to be pinned down by testing against the JDK, as the switches above
    were.
* Two more pieces sit outside the engine:
  * Saxon's substring matching (`contains` and friends with a collation) walks
    `CollationElementIterator` with offsets. The engine would need an element iterator that
    reports source offsets. That is easy, because it already knows them. Not done here: in the
    port test run, compare and keys came from the engine, while substring matching still used
    the port's iterator.
  * Saxon's UCA parameters (`alternate`, `caseFirst` and so on) stay Saxon's own code on top of
    the JDK collator, so they don't touch the engine.

## Things to weigh

* **Licensing.**
  * Neither the engine nor the exporters copy any OpenJDK, ICU or glibc code.
  * The exported **tables** are the output of running those systems on their own locale data,
    under their own licences: OpenJDK GPLv2 + Classpath exception, glibc LGPL (with the ISO 14651
    table), Unicode and CLDR under the Unicode licence, Go BSD.
  * Whether machine-generated weight tables are covered by the source's licence is a question for
    someone qualified. This spike doesn't answer it.
* **Clean room.** The JDK compare, key and mask behaviour was written from tests and
  observation. The model that wrote it has seen OpenJDK's source before, though, so this is not
  a certified clean-room implementation. If that matters, a second person or session should
  re-implement from the spec in this README and the test data alone.
* **Port rules.** CLAUDE.md asks for a port of Saxon-HE "and no reworked algorithms". Swapping
  the JDK's code for a data engine is a rework of the Java library Saxon relies on, not of
  Saxon itself. It would need a line in ARCHITECTURE.md's "Differences".

## Reproducing

* `run.sh <work dir> <unicode dir>` rebuilds every table and runs every check. See its header
  for the tools it needs.
* To run the port's tests with the engine plugged in:

  ```
  SAGAIN_DATA_COLLATION=$PWD/spikes/data-collation/tables/jdk \
    dotnet test --project tests/Saxon.Tests/Saxon.Tests.csproj -f net10.0
  ```

  The hook in `src/Saxon/JavaText` only does anything when that variable is set, and only on
  .NET (not .NET Framework). With the variable unset, the port behaves as before.
* **Committed:** the JDK tables, DUCET, the Unicode normalization data, the corpus, and all
  exporters, oracles and the engine.
* **Not committed:** the ICU, glibc and Go tables (34–56 MB each). `run.sh` regenerates them.
