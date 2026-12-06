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
| 10 | `om/ZeroOrMore.subsequence` | Throws when the length goes past the end or is negative | [#9] | No |
| 11 | `value/SequenceExtent.Of.subsequence` | Throws for a negative length | [#9] | No |
| 12 | `om/AtomicArray.subsequence` | Throws for a start past the end, a negative length, or "the rest" | [#9] | No |
| 13 | `value/IntegerRange` | Gets steps other than 1 wrong in three places | [#9] | No |
| 14 | `expr/AscendingRangeIterator.getResidue` (and `Descending…`) | Includes the integer last read | [#9] | No |
| 15 | `expr/AscendingRangeIterator.getLength` (and `Descending…`) | Ignores the step | [#9] | No |
| 16 | `expr/DescendingRangeIterator.getReverseIterator` | Is empty | [#9] | No |
| 17 | `expr/BigRangeIterator.getResidue` | Calls itself until the stack overflows | [#9] | No |
| 18 | `tree/iter/ArrayIterator.Of.getResidue` | Counts the start of a slice twice; throws after the end | [#9] | No |
| 19 | `tree/iter/ListIterator.Of.current` | Throws before the first item; keeps the last after the end | [#9] | No |
| 20 | `type/gnode/NamedXNodeType.explainMismatch` (and `DocumentNodeType`) | Throws `ClassCastException` for an item that isn't a node | [#10] | No |
| 21 | `tree/util/Navigator.getPath` | The path of a default namespace node misses a `)` | [#10] | No |
| 22 | `pattern/PortableNamedXNodeType.getBasicAlphaCode` | Gives "NA" (attribute) for processing-instruction and namespace tests | [#10] | No |
| 23 | `expr/SlashExpression.getCost` (and `FilterExpression`) | Every path and filter costs at least the maximum | [#12] | No |
| 24 | `expr/RangeExpression.makeConstantRange` | A big constant range that starts at 0 is empty | [#12] | No |
| 25 | `expr/parser/XPathParser.makeNestedLocation` | A standalone expression's syntax errors are two lines and one column early | [#12] | No |

Bugs 10 to 19, found while porting sequences and iterators ([#9]), are all in Java methods
that Saxon's own XPath, XQuery and XSLT don't reach with the input that shows them: Saxon
only makes ranges with a step of 1 or -1, and asks for residues and subsequences in ways that
avoid them (queries such as `reverse(reverse(1 to 5))` and `subsequence(reverse(1 to 5), 2)`
give the right answers on the Java). They matter to code that uses these classes directly,
and to later parts of the port that may.

Bug 20, found while porting nodes and axes ([#10]), does reach users: an XQuery that passes
a string where a named element is required, such as
`declare function local:f($x as element(a)) {$x}; local:f("s")`, stops with a Java
`ClassCastException` instead of the type error XPTY0004 (with `element()` it gives XPTY0004).
Bugs 21 and 22 give wrong text rather than wrong results: `Navigator.getPath` is used in
messages and traces, and the alpha code is Saxon's short written code for a type.

Bugs 23 to 25, found while porting the core of XPath ([#12]), reach users of the Java's XPath
API. Bug 23 gives every path and filter the maximum cost, so the optimizer can't tell cheap
predicates from dear ones when it orders them. Bug 24 gives a wrong answer:
`(0 to 100000000000000000000)[3]` is `()` on the Java, which should stop with XPDY0130 as it
does when the range is only known at run time. Bug 25 sends a reader to the wrong line: the
syntax error in `1 +` is reported on line -1.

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

### 10. `ZeroOrMore.subsequence` throws for lengths past the end

- **Java:** `om/ZeroOrMore.java`, `subsequence(int, int)`, lines 188-196.
- **What goes wrong:** calls `value.subList(start, start + length)` without limiting the end to
  the list's size, so any length that goes past the end throws: `(1, 2, 3, 4, 5)` with
  `subsequence(1, 10)` throws `IndexOutOfBoundsException`, and `subsequence(1,
  Integer.MAX_VALUE)` (the usual way to ask for "the rest") overflows and throws
  `IllegalArgumentException`. A negative length throws too. `GroundedValue.subsequence`'s
  contract is the items up to the end, and the empty sequence for a negative length.
- **Confirmed:** on the Java reference build, while porting sequences and iterators.
- **Port:** follows the contract, as `SequenceExtent.Of.subsequence` does.
- **Test:** `SequenceTests.ZeroOrMoreSubsequenceFollowsTheContract`.
- **Reported to Saxonica:** no.

### 12. `AtomicArray.subsequence` throws outside the array

- **Java:** `om/AtomicArray.java`, `subsequence(int, int)`, lines 113-121.
- **What goes wrong:** `start + length` is computed in `int`, so `Integer.MAX_VALUE` ("the
  rest") overflows and `subList` throws `IllegalArgumentException`; a start past the end makes
  the length negative and throws; so does a negative length.
- **Confirmed:** on the Java reference build, while porting sequences and iterators.
- **Port:** follows `GroundedValue.subsequence`'s contract (an empty array for nothing).
- **Test:** `SequenceTests.AtomicArraySubsequenceFollowsTheContract`.
- **Reported to Saxonica:** no.

## `net.sf.saxon.value`

### 11. `SequenceExtent.Of.subsequence` throws for a negative length

- **Java:** `value/SequenceExtent.java`, `SequenceExtent.Of.subsequence(int, int)`, lines
  278-288.
- **What goes wrong:** for a negative length, `limit` is `start + length`, below `start`, and
  `items.subList(start, limit)` throws `IllegalArgumentException`. The contract is the empty
  sequence.
- **Confirmed:** on the Java reference build, while porting sequences and iterators.
- **Port:** the empty sequence.
- **Test:** `SequenceTests.SequenceExtentSubsequenceOfANegativeLengthIsEmpty`.
- **Reported to Saxonica:** no.

### 13. `IntegerRange` gets steps other than 1 wrong

- **Java:** `value/IntegerRange.java`: the constructor, line 55; `subsequence(int, int)`, lines
  142-156; `iterator()` and `IntegerRangeIterator`, lines 234-290.
- **What goes wrong:** three things, each fine for a step of 1:
  - the constructor means to move the end back to the last integer of the range (its field's
    comment says so), but `start + step * (end - start)/step` is `start + (step * (end -
    start))/step`, which is just `end`: `new IntegerRange(1, 2, 10)` keeps 10 as its end and
    shows as `(1 by 2 to 10)`;
  - the Java `Iterable` (`iterator()`) counts up by 1 whatever the step, so `(1 by 2 to 10)`
    gives 1 to 10, and a descending range gives nothing;
  - `subsequence` adds the start position and the length to the first integer without the
    step: `(1 by 2 to 9)` with `subsequence(1, 2)` is `2 4` instead of `3 5`, and for a
    descending range it's always empty.
- **Confirmed:** on the Java reference build, while porting sequences and iterators.
- **Port:** moves the end back, enumerates by the step, and takes subsequences by the step.
- **Tests:** `SequenceTests.IntegerRangeWithAStepOtherThanOneWorks` and
  `ADescendingIntegerRangeEnumeratesAndSubsequences`.
- **Reported to Saxonica:** no.

## `net.sf.saxon.expr`

### 14. The range iterators' residue includes the integer last read

- **Java:** `expr/AscendingRangeIterator.java`, `getResidue()`, lines 162-164;
  `expr/DescendingRangeIterator.java`, `getResidue()`, lines 82-84.
- **What goes wrong:** `new IntegerRange(currentValue, step, limit)`, where `currentValue` is
  the integer `next()` last returned (or, before the first, one step before the start). A
  residue is the items not yet read (`FocusTrackingIterator.getLength()` adds its length to the
  position): over `1 to 5` after reading two items it's `2 3 4 5`, not `3 4 5`, and before
  reading it's `0 1 2 3 4 5`.
- **Confirmed:** on the Java reference build, while porting sequences and iterators.
- **Port:** starts the residue one step on (and gives the empty sequence at the end).
- **Test:** `SequenceTests.RangeIteratorResiduesAreTheIntegersNotYetRead`.
- **Reported to Saxonica:** no.

### 15. The range iterators' length ignores the step

- **Java:** `expr/AscendingRangeIterator.java`, `getLength()`, lines 140-142;
  `expr/DescendingRangeIterator.java`, `getLength()`, lines 142-144.
- **What goes wrong:** `(limit - start) + 1`, without dividing by the step: `1 to 10 by 2`
  (1, 3, 5, 7, 9) has length 9.
- **Confirmed:** on the Java reference build, while porting sequences and iterators.
- **Port:** `(limit - start) / step + 1`.
- **Test:** `SequenceTests.RangeIteratorResiduesAreTheIntegersNotYetRead`.
- **Reported to Saxonica:** no.

### 16. `DescendingRangeIterator.getReverseIterator` is empty

- **Java:** `expr/DescendingRangeIterator.java`, `getReverseIterator()`, lines 147-149.
- **What goes wrong:** `new AscendingRangeIterator(start, step, limit)` starts at the largest
  integer and counts up to the smallest, so it gives nothing: reversing `5, 4, 3, 2, 1` gives an
  empty sequence. (`AscendingRangeIterator.getReverseIterator` swaps the ends, as this should.)
- **Confirmed:** on the Java reference build, by the reference answers.
- **Port:** `new AscendingRangeIterator(limit, step, start)`.
- **Test:** `SequenceTests.ADescendingRangeReversesToAnAscendingOne`.
- **Reported to Saxonica:** no.

### 17. `BigRangeIterator.getResidue` overflows the stack

- **Java:** `expr/BigRangeIterator.java`, `getResidue()`, lines 65-67.
- **What goes wrong:** returns `SequenceExtent.makeResidue(this)`, and `makeResidue` asks a
  grounded iterator (this one says it is) for its `getResidue()`, which calls `makeResidue`
  again, until `StackOverflowError`.
- **Confirmed:** on the Java reference build, while porting sequences and iterators.
- **Port:** reads the rest from a copy of the iterator, so this one doesn't move.
- **Test:** `SequenceTests.BigRangeIteratorResidueIsTheIntegersNotYetRead`.
- **Reported to Saxonica:** no.

### 23. `SlashExpression.getCost` and `FilterExpression.getCost` cost at least the maximum

- **Java:** `expr/SlashExpression.java`, `getCost()`, lines 545-551;
  `expr/FilterExpression.java`, `getCost()`, line 537.
- **What goes wrong:** both end with `Math.max(cost, MAX_COST)`, so a path or filter costs at
  least `MAX_COST` (1E9) however cheap its parts. The documentation describes a cost estimate
  for ordering predicates and the other expressions cap their cost with `Math.min`. On the
  Java `a` costs 1.0E9 and `a/b` 1.000000026E9, so predicates that contain paths all look
  equally dear.
- **Confirmed:** on the Java reference build, by printing the costs of parsed expressions.
- **Port:** `Math.Min`, as the other expressions.
- **Test:** `XPathTests.APathOrFilterCostsLessThanTheMaximum`.
- **Reported to Saxonica:** no.

### 24. `RangeExpression.makeConstantRange` makes a big range that starts at 0 empty

- **Java:** `expr/RangeExpression.java`, `makeConstantRange()`, line 148.
- **What goes wrong:** for bounds too big for a `long`, the test for an empty range is
  `i0.equals(BigInteger.ZERO) || i0.compareTo(i2) > 0`. The first half, probably left over from
  an older step variable, makes any such range from 0 empty: `(0 to 100000000000000000000)[3]`
  gives `()`. The same range built at run time (`(0 to $big)[3]`) stops with XPDY0130, as it
  should, since it is too long for Saxon.
- **Confirmed:** on the Java reference build, through the XPath API.
- **Port:** drops the test for zero, so the range goes on to the XPDY0130 check.
- **Test:** `XPathTests.AConstantRangeFromZeroIsAsLongAsItSays`.
- **Reported to Saxonica:** no.

## `net.sf.saxon.expr.parser`

### 25. `XPathParser.makeNestedLocation` reports a standalone expression's syntax errors two lines early

- **Java:** `expr/parser/XPathParser.java`, `makeNestedLocation()`, lines 5947-5956.
- **What goes wrong:** an expression with no container (the XPath API's default containing
  location is `Loc.NONE`, line -1) gets a plain `Loc` with lines and columns counted from 1,
  unless there's nearby text. A syntax error always has nearby text, so its location is a
  `NestedLocation` in `Loc.NONE`, whose line is -1 plus the 0-based line and whose column is
  0-based. `1 +` is reported at line -1, and `1 +\n  (2, 3` at line 0, column 8,
  instead of line 1, column 4 and line 2, column 9.
- **Confirmed:** on the Java reference build, through the XPath API.
- **Port:** nests the location in line 1 of the expression and counts columns from 1, so
  syntax errors and other errors give the same line and column.
- **Test:** `XPathTests.ASyntaxErrorSaysWhere`.
- **Reported to Saxonica:** no.

## `net.sf.saxon.tree.iter`

### 18. `ArrayIterator.Of.getResidue` counts the start of a slice twice

- **Java:** `tree/iter/ArrayIterator.java`, `ArrayIterator.Of.getResidue()`, lines 243-252.
- **What goes wrong:** takes `subList(start + index, end)`, but `index` already counts from the
  start of the array, not of the slice: for the slice from 2 to 5 of six items, the residue
  before reading is the sixth item only instead of the third, fourth and fifth. After the end,
  `index` is `end + 1` and `subList` throws.
- **Confirmed:** on the Java reference build, while porting sequences and iterators.
- **Port:** `subList(index, end)`, and the empty sequence after the end.
- **Test:** `SequenceTests.ArrayIteratorResidueOfASliceIsTheItemsNotYetRead`.
- **Reported to Saxonica:** no.

### 19. `ListIterator.Of.current` throws before the first item

- **Java:** `tree/iter/ListIterator.java`, `ListIterator.Of.current()`, lines 82-84.
- **What goes wrong:** returns `list.get(index - 1)`, which throws
  `IndexOutOfBoundsException` before the first call of `next()`, and keeps returning the last
  item after `next()` has returned null. `FocusIterator.current()` says null in both cases
  (and `ArrayIterator.Of.current()` does that).
- **Confirmed:** on the Java reference build, while porting sequences and iterators.
- **Port:** null before the first item and after the end.
- **Test:** `SequenceTests.ListIteratorCurrentIsNullBeforeTheFirstItemAndAfterTheEnd`.
- **Reported to Saxonica:** no.

## `net.sf.saxon.type`

### 20. `NamedXNodeType.explainMismatch` throws for an item that isn't a node

- **Java:** `type/gnode/NamedXNodeType.java`, `explainMismatch(Item, TypeHierarchy)`, line 522;
  the same in `type/gnode/DocumentNodeType.java`, `explainMismatch(Item, TypeHierarchy)`,
  line 186.
- **What goes wrong:** after asking the superclass, which only checks the node kind of a node,
  each casts the item to `NodeInfo` without checking it is one, so an atomic value, map,
  array or function throws `ClassCastException`. `explainMismatch` is called to write the
  message of a type error, so the error itself is lost:
  `declare function local:f($x as element(a)) {$x}; local:f("s")` (and the same with
  `document-node(element(a))`) crashes Saxon's `Query` with a stack trace at
  `NamedXNodeType.java:522` (or `DocumentNodeType.java:186`), while `element()` gives
  "XPTY0004 … The supplied value is an atomic value".
- **Confirmed:** by running those queries with `net.sf.saxon.Query` on the Java reference build,
  and by calling the methods on a string value.
- **Port:** gives "The supplied value is …" with the item's genre, as `element()` does.
- **Test:** `NodeTests.ANamedNodeTestExplainsWhyAStringDoesNotMatch` and
  `NodeTests.ADocumentNodeTestExplainsWhyAStringDoesNotMatch`.
- **Reported to Saxonica:** no.

## `net.sf.saxon.tree.util`

### 21. `Navigator.getPath` writes a broken path for a default namespace node

- **Java:** `tree/util/Navigator.java`, `getPath(NodeInfo, XPathContext)`, line 295.
- **What goes wrong:** the test for the namespace node with no prefix is written
  `"*[not(local-name()]"`, missing the closing parenthesis of `not(`, so the path of
  `<a xmlns="urn:d"/>`'s default namespace node is `/a/namespace::*[not(local-name()]`, which
  isn't XPath.
- **Confirmed:** by the reference program (`NodeReference.java`) on the Java reference build.
- **Port:** `/a/namespace::*[not(local-name())]`.
- **Test:** `NodeTests.ThePathOfADefaultNamespaceNodeIsAValidXPath`.
- **Reported to Saxonica:** no.

## `net.sf.saxon.pattern`

### 22. `PortableNamedXNodeType.getBasicAlphaCode` calls every non-element test an attribute test

- **Java:** `pattern/PortableNamedXNodeType.java`, `getBasicAlphaCode()`, lines 132-134.
- **What goes wrong:** returns `nodeKind == Type.ELEMENT ? "NE" : "NA"`, so a test for
  processing instructions or namespace nodes by name gets the attribute code "NA".
  `NamedXNodeType`, which it stands for, gives "NP" and "NN".
- **Confirmed:** by calling the method on the Java reference build.
- **Port:** "NE", "NA", "NP" and "NN" by node kind, as `NamedXNodeType`.
- **Test:** `NodeTests.APortableNodeTestHasTheAlphaCodeOfItsNodeKind`.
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
[#9]: https://github.com/gohenderson/Saxon-HE.NET/pull/9
[#10]: https://github.com/gohenderson/Saxon-HE.NET/pull/10
[#12]: https://github.com/gohenderson/Saxon-HE.NET/pull/12
