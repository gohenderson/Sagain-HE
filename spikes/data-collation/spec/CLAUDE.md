# Instructions for this repository: a clean-room collation engine

This repository implements the engine specified in `spec/SPEC.md`, in C#, from that
specification and the data in `spec/data/` alone. The point of the exercise is that nothing here
is derived from Java source code, so these rules are the ones that matter most:

## Sources

- Read `spec/SPEC.md`, `spec/examples.txt` and the files it names. Read UTS #10 and UAX #15 from
  unicode.org. You may read the public Javadoc of `java.text.Collator`, `RuleBasedCollator`,
  `CollationKey` and `CollationElementIterator`, and ICU's user guide, as documentation.
- Do not read, fetch, search for, quote or ask about the source code of OpenJDK's `java.text`,
  of ICU, of glibc's locale code, or of any port, translation or decompilation of them. That
  includes code shown in search results, blog posts, answers on forums, and AI-generated
  summaries of such code. If one appears in front of you, close it, do not use it, and write
  the event down in `PROVENANCE.md`.
- Do not add the Sagain-HE repository to this session, and do not read anything under its
  `src/Saxon/JavaText`.
- Write the engine from the specification. Where the specification is unclear, decide from the
  test data, and record the decision and the data that settled it in `DECISIONS.md`. Do not fill
  gaps by looking at how some other implementation did it.
- Every external document you consult goes into `PROVENANCE.md` with its URL and the date.

## Engineering

- C#, multi-targeting `netstandard2.0` and `net6.0` or later, with nullable references on and
  warnings as errors; no dependencies beyond the base library and `System.Memory` for the
  `netstandard2.0` build. One library, one test runner, one table converter, one benchmark.
- Spans in, spans out; nothing allocates on the compare path for ordinary strings; no LINQ or
  closures in the inner loops. Strings are UTF-16 code units with a length, never terminated by
  `\u0000`. Tables are immutable after load.
- The conformance targets in `spec/SPEC.md` section 8 are the definition of done: the JDK oracle
  (all signs and all key bytes), the PR 268 answers (all 3,780), and the two UCA conformance
  files. The test runner prints the same counts as the specification quotes. Do not mark the
  work done while any count is short.
- A reviewer who has not read this repository will compare the finished code against OpenJDK's
  for structure, names and comments. Write it in your own shape: name things after the
  specification's terms, not after any API you may know.
- Commit messages: a short summary line in sentence case, then a body explaining why.
