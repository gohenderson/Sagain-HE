# Bugs found in Saxon-HE 13.1's Java

Porting Saxon line by line means reading every line, and now and then a line doesn't do what
its documentation, its callers or the rest of Saxon expect. This file lists each such bug in
Saxonica's Java (`java/`), what the port does instead, and whether it has been reported to
Saxonica.

It's only for bugs in the Java. Deliberate differences that aren't bug fixes (renames, .NET
shapes, Java oddities kept because Saxon's results depend on them) are in ARCHITECTURE.md under
"Differences". Every bug here is also listed there, in the "Java bugs not kept" list for its
package, so a reader of either file finds it.

**Every porting pull request that finds a new bug adds it here**, in the same pull request, with
a test (CLAUDE.md).

## Summary

| # | Java | What goes wrong | Found in | Reported |
|---|------|-----------------|----------|----------|
| 1 | `str/StringView.concat` | Corrupts the view it's called on | [#2] | No |
| 2 | `str/IndentWhitespace.codePointAt` | Gives a space for -1 and for the position past the end | [#2] | No |
| 3 | `str/SegmentedString.length` | Throws for an empty string | [#2] | No |
| 4 | `str/UnicodeBuilder.expandBytesToChars` | Bytes 128-255 become U+FF80-U+FFFF | [#2] | No |
| 5 | `str/UnicodeBuilder.expand` | Copies the wrong range when not widening | [#2] | No |
| 6 | `str/Twine8(char[], int, int)` | Loses characters when `start` is above 0 | [#2] | No |
| 7 | `om/NamespaceMap(List)` | Keeps the `xml` binding it means to drop | [#7] | No |
| 8 | `om/NamespaceMap(List)` | Keeps every binding of a prefix bound twice | [#7] | No |
| 9 | `om/SmallAttributeMap.asList` | Hands out the map's own mutable list | [#7] | No |

The `value` and `type` ports ([#5], [#6]) found no bugs: their differences from the Java are all
deliberate (ARCHITECTURE.md). Comments in the Java that name a Saxon bug number (for example
"Saxon bug 6866" in `NamespaceMap`) are bugs Saxonica has already fixed, and aren't listed.

Paths are under `java/src/main/java/net/sf/saxon/`; line numbers are in Saxon-HE 13.1.

## `net.sf.saxon.str`

### 1. `StringView.concat` corrupts the original view

- **Java:** `str/StringView.java`, `concat(UnicodeString)`, lines 140-153.
- **What goes wrong:** when both views have been converted to code points (`tidy()`), the joined
  code points are stored in `this.baseUnicodeString` instead of in the new view `sv`. The
  original view then keeps its old string but has the joined code points: `"ab".concat("cd")`
  leaves `"ab"` with length 4 and `codePointAt(3) == 'd'`. The new view is right only because it
  converts itself again.
- **Confirmed:** on the Java reference build, while porting `str`.
- **Port:** stores the joined code points in the new view; the original is unchanged.
- **Test:** `UnicodeStringTests.ConcatenatingStringViewsLeavesThemUnchanged`.
- **Reported to Saxonica:** no.

### 2. `IndentWhitespace.codePointAt` answers outside the string

- **Java:** `str/IndentWhitespace.java`, `codePointAt(long)`, lines 100-108.
- **What goes wrong:** the second test is `index <= newlines + spaces`, with no lower bound and
  `<=` where `<` is meant, so -1 and the position just past the end give a space (U+0020)
  instead of throwing `IndexOutOfBoundsException` as every other `UnicodeString` does.
- **Confirmed:** on the Java reference build, while porting `str`.
- **Port:** throws `ArgumentOutOfRangeException` for both.
- **Test:** `UnicodeStringTests.IndentWhitespaceHasNoCodePointPastItsEnds`.
- **Reported to Saxonica:** no.

### 3. An empty `SegmentedString`'s `length()` throws

- **Java:** `str/SegmentedString.java`, `length()`, lines 122-124.
- **What goes wrong:** reads `segments[segments.length - 1]`, which is
  `ArrayIndexOutOfBoundsException` when there are no segments, as for an empty string.
- **Confirmed:** on the Java reference build, while porting `str`.
- **Port:** gives 0.
- **Test:** `UnicodeStringTests.AnEmptySegmentedStringHasLengthZero`.
- **Reported to Saxonica:** no.

### 4. `UnicodeBuilder.expandBytesToChars` sign-extends bytes

- **Java:** `str/UnicodeBuilder.java`, `expandBytesToChars(byte[], int, int)`, lines 246-252.
- **What goes wrong:** `(char) in[i]` casts a signed `byte`, so Latin-1 bytes 128-255 become
  U+FF80-U+FFFF (é, 0xE9, becomes U+FFE9) instead of U+0080-U+00FF. Nothing in Saxon calls it.
- **Confirmed:** on the Java reference build, while porting `str`.
- **Port:** keeps them Latin-1 (.NET bytes are unsigned).
- **Test:** `UnicodeStringTests.ExpandingBytesToCharsKeepsLatin1`.
- **Reported to Saxonica:** no.

### 5. `UnicodeBuilder.expand` copies the wrong range when not widening

- **Java:** `str/UnicodeBuilder.java`, `expand(byte[], int, int, int, int, int)`, lines 308-328.
- **What goes wrong:** when `newWidth <= oldWidth` it copies `end * oldWidth` bytes from
  `start`, rather than the bytes from `start` to `end`. Unless `start` is 0 and `oldWidth` is 1,
  that reads past the input (or the output): `expand({0x41, 0x42, 0x43}, 1, 3, 1, 1, 0)` throws
  `ArrayIndexOutOfBoundsException: arraycopy: last source index 4 out of bounds for byte[3]`.
  Nothing in Saxon calls it this way.
- **Confirmed:** while porting `str`, and again for this file by running the Java method on that
  input.
- **Port:** copies the bytes from `start` to `end`.
- **Test:** `UnicodeStringTests.ExpandWithoutWideningCopiesFromStartToEnd`.
- **Reported to Saxonica:** no.

### 6. `Twine8(char[], int start, int len)` loses characters

- **Java:** `str/Twine8.java`, constructor `Twine8(char[], int, int)`, lines 61-70.
- **What goes wrong:** allocates `len` bytes but loops `i` from `start` to `len`, writing
  `chars[i]` to `bytes[i]`. With `start` above 0 the first `start` bytes stay zero and the last
  `start` characters are lost (and `len` is treated as an end, not a length).
- **Confirmed:** on the Java reference build, while porting `str`.
- **Port:** the constructor takes a `ReadOnlySpan<char>`, so the caller picks the characters.
- **Test:** `UnicodeStringTests.Twine8FromCharsChecksAndCopiesFromTheStart`.
- **Reported to Saxonica:** no.

## `net.sf.saxon.om`

### 7. `NamespaceMap` keeps the `xml` binding it means to drop

- **Java:** `om/NamespaceMap.java`, constructor `NamespaceMap(List<NamespaceBinding>)`,
  lines 110-131; also reached by `fromNamespaceResolver`, lines 146-158.
- **What goes wrong:** a `NamespaceMap` is immutable, so `remove("xml")` returns a new map, and
  the constructor throws it away. The map keeps the binding of the XML namespace that the
  documentation says is left out: `size()` is one too many, and `iteratePrefixes()` gives "xml"
  twice (the stored one and the implicit one). `fromNamespaceResolver` does the same for any
  resolver that lists "xml".
- **Confirmed:** on the Java reference build, while porting `om`.
- **Port:** leaves the binding out.
- **Tests:** `OmTests.ANamespaceMapFromBindingsLeavesOutTheXmlNamespace` and
  `OmTests.ANamespaceMapFromAResolverThatListsXmlLeavesItOut`.
- **Reported to Saxonica:** no.

### 8. `NamespaceMap` keeps duplicate bindings of a prefix

- **Java:** `om/NamespaceMap.java`, constructor `NamespaceMap(List<NamespaceBinding>)`,
  lines 110-131.
- **What goes wrong:** the bindings are sorted by prefix and all kept, so a prefix bound twice
  appears twice. Lookups use a binary search, which finds either one, and `size()` counts both.
  The documentation says the last binding of a prefix wins.
- **Confirmed:** on the Java reference build, while porting `om`.
- **Port:** keeps only the last binding of each prefix.
- **Test:** `OmTests.ANamespaceMapFromBindingsKeepsTheLastBindingOfAPrefix`.
- **Reported to Saxonica:** no.

### 9. `SmallAttributeMap.asList` exposes its own list

- **Java:** `om/SmallAttributeMap.java`, `asList()`, lines 83-85.
- **What goes wrong:** returns the map's own `ArrayList`, so a caller that changes the list
  changes the "immutable" attribute map. `AttributeMap.asList()`'s contract is a list the caller
  owns (the other implementations return a copy).
- **Confirmed:** on the Java reference build, while porting `om`.
- **Port:** returns a copy.
- **Test:** `OmTests.ChangingASmallMapsListDoesntChangeTheMap`.
- **Reported to Saxonica:** no.

## Adding a bug

Add a row to the summary and a section under the bug's package, numbered on from the last one:

```markdown
### N. <Java class.method> <what goes wrong, in a few words>

- **Java:** `<path under net/sf/saxon>`, `<method or constructor>`, lines <from-to>.
- **What goes wrong:** <what the code does, why, and a small example of the wrong answer>.
- **Confirmed:** <how: on the Java reference build, by a reference answer, by running the method>.
- **Port:** <what the port does instead>.
- **Test:** `<TestClass.TestMethod>`.
- **Reported to Saxonica:** no. (When it is: the issue's link and its state.)
```

Then add it to the "Java bugs not kept" list for its package in ARCHITECTURE.md. Saxonica's
issue tracker is <https://saxonica.plan.io/projects/saxon/issues>; reporting is up to the
owner of this repository.

[#2]: https://github.com/gohenderson/Saxon-HE.NET/pull/2
[#5]: https://github.com/gohenderson/Saxon-HE.NET/pull/5
[#6]: https://github.com/gohenderson/Saxon-HE.NET/pull/6
[#7]: https://github.com/gohenderson/Saxon-HE.NET/pull/7
