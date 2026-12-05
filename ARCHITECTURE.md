# Architecture

## The goal

A C# library that does what Saxon-HE 13.1 does, written the way .NET code is written, where
every line can be traced to the Java it came from. Saxonica's own .NET product (SaxonCS-HE) is
transpiled by tools that aren't published; this port is written in the open instead.

## Layout

- `java/src/main/java/net/sf/saxon/…`: the Java original (read-only; `tools/extract-source.sh`).
- `src/Saxon/…`: the port. Java packages become namespaces under `Saxon` (`net.sf.saxon.expr`
  → `Saxon.Expr`, `net.sf.saxon.s9api` → `Saxon.Api`), and folders follow the namespaces.
- `tests/Saxon.Tests/…`: tests, by namespace.

## Traceability

- Every C# file starts with `// Ported from <path of the Java file> (Saxon-HE 13.1).` (one or
  more Java files), then Saxonica's copyright and the MPL 2.0 notice the Java file carries. A
  file that has no Java original says `// New in the port: …` and why.
- A type or member that's renamed says so in its doc comment (for example `SaxonVersion`, Java
  `Version`, renamed so it doesn't clash with `System.Version`).
- Deliberate differences from the Java are listed in this file under "Differences", with the
  reason, so a reader never has to guess whether a difference is a bug.

## Idiomatic C#

- Getters and setters become properties; `getX()` → `X`. Static constants → `const` or
  `static readonly`.
- Java `Iterator`/`SequenceIterator` patterns become `IEnumerable<T>`/`IEnumerator<T>` where
  the semantics allow (lazy evaluation is kept).
- Checked exceptions become .NET exceptions; `XPathException` and friends keep their error
  codes (`err:XPTY0004`) as properties.
- Nullable reference types are on: `null` is used only where the Java allows it, and says so.
- `java.util` collections become `System.Collections.Generic`. Arrays a Java getter hands out
  (`getByteArray()`) become `ReadOnlySpan<T>` properties, so callers can't change them.
- Saxon's own strings stay Saxon's (see "Strings" below), not .NET `string`.
- Parsing uses `System.Xml.XmlReader`; Java's SAX/StAX/DOM adapters (`net.sf.saxon.dom`,
  `option.axiom`, `option.jdom2`, `option.xom`, `option.dom4j`) are left out or replaced by
  `System.Xml.Linq`/`XmlDocument` wrappers.
- `net.sf.saxon.transpile` (Saxonica's annotations for their own transpiler) is read as a hint
  (`@CSharpReplaceBody` shows what Saxonica does on .NET) and not ported.

## Targets

The library targets **.NET Framework 4.8 and .NET 6, 7, 8, 9, 10 and 11** (`net48`,
`net6.0` … `net11.0`; `SaxonLibraryTargets` in `Directory.Build.props`), built with the .NET 11
SDK (`global.json`).

- **One source for every target, written as if .NET Framework 4.8 were the only one.** No
  `#if` and no per-platform implementations: where a newer API has no .NET Framework
  equivalent, the port uses the older one everywhere (for
  example `if (x is null) throw new ArgumentNullException(nameof(x))` rather than
  `ArgumentNullException.ThrowIfNull`, `Encoding.GetEncoding(28591)` rather than
  `Encoding.Latin1`, `Substring` rather than ranges). The analyzers that suggest the newer
  APIs (CA1510-CA1513, CA1845, CA1846, CA1865-CA1867) are off in `.editorconfig` for that
  reason.
- **Language features that need runtime support aren't used**: no default interface methods,
  no covariant return types, no `Index`/`Range` on arrays, no `DateOnly`. Features the
  compiler handles alone (nullable references, primary constructors, collection expressions,
  pattern matching) are used everywhere.
- **One package, on .NET Framework only: `System.Memory`** (Microsoft's), for `Span<T>` and
  `ReadOnlySpan<T>`, which .NET 6 and later have built in. NuGet installs it for net48 users;
  other targets get nothing extra. Building net48 on Linux or macOS uses Microsoft's
  .NET Framework reference assemblies, which the SDK downloads by itself; they're build-time
  only and not shipped.
- **Support:** .NET 6, 7, 8 and 9 are past Microsoft's end of support (8 and 9 ended on
  10 November 2026), but are targeted on purpose; `CheckEolTargetFramework` is off so the SDK
  doesn't warn.
- **Tests** run on net48 (Windows, its own CI job), net8.0, net9.0, net10.0 and net11.0
  (`SaxonTestTargets`). xUnit v3 needs .NET 8 or .NET Framework 4.7.2 and later, so the net6.0
  and net7.0 builds are compiled but not tested; their source is the same as the others'.

## Strings: code points, not UTF-16

Decided in the first port PR (`net.sf.saxon.str`).

XPath counts strings in Unicode code points: `string-length("😀")` is 1, and `substring`,
`translate`, `string-to-codepoints` and the codepoint collation all work on code points. .NET's
`string`, like Java's, is UTF-16, where that character is two `char`s. So the port keeps
Saxon's `UnicodeString` (in `Saxon.Str`) and its implementations, as Saxon does on Java and
SaxonCS does on .NET, instead of using `string` with surrogate-aware helpers:

- **Positions and lengths count code points**, as `long` (implementations hold up to
  2^31 - 1). `CodePointAt`, `Substring(start, end)` (an end position, as in Java, not a
  length), `IndexOf` and `CodePoints()` are all by code point.
- **Storage is as narrow as the content**: `Twine8` (one byte per code point, Latin-1),
  `Twine16` (one `char`, BMP only, no surrogates), `Twine24` (three bytes, any code point),
  slices that share them, `ZenoString` and `SegmentedString` for long or built-up strings, and
  `StringView`/`BmpString` over a .NET `string`. Code that needs a .NET `string` calls
  `ToString()`; `StringView.Of`/`StringTool.FromCharSequence` go the other way.
- **Equality, hash codes and ordering are by code point and agree across implementations**:
  a `Twine8` equals a `StringView` of the same text, with the same hash code. The hash code is
  Java's `String.hashCode()` of the UTF-16 form, as in SaxonJ, so it's the same on every run
  (unlike .NET's `string.GetHashCode()`).
- `UnicodeString` is .NET-shaped: properties (`Length`, `Width`, `IsEmpty`),
  `IEnumerable<int> CodePoints()`, `IEquatable`/`IComparable` with `==`, `<` and friends,
  `ArgumentOutOfRangeException` for bad positions.

## Order of the port

Bottom-up, so each step can be tested on its own against the Java:

1. Foundations: `Version` (done), `str` (Unicode strings: the strings themselves are done; case
   mapping, writers and `LargeTextBuffer` to come), `value` and `type` (atomic values and the type system), `om` (the node and sequence model), `tree` (the tiny tree).
2. XPath: `expr`, `functions`, `sxpath`, `pattern`; the XPath API in `s9api`.
3. Serialization: `serialize`, `event`.
4. XQuery: `query`.
5. XSLT: `style`, `trans`, the rest of `s9api`.
6. Regular expressions (`regex`), `ma` (maps and arrays), the command line (`Transform`, `Query`).

## Differences

### `net.sf.saxon.Version`

- `SaxonVersion.ReleaseDate` and `MajorReleaseDate` are `DateTime`s (midnight), not
  `DateOnly`, which .NET Framework lacks.

### `net.sf.saxon.str`

Shape (idiomatic .NET, same behaviour):

- `IntIterator codePoints()` is `IEnumerable<int> CodePoints()` (lazy). `iterate()` and
  `PositiveIntIterator` aren't ported: `CodePoints()` does their job.
- Exceptions: `IndexOutOfBoundsException` → `ArgumentOutOfRangeException`,
  `UnsupportedOperationException` → `NotSupportedException`, `IllegalStateException` →
  `InvalidOperationException`, `IllegalArgumentException` → `ArgumentException`.
- `equals`/`compareTo` are `IEquatable<UnicodeString>`/`IComparable<UnicodeString>`, with
  `==`, `!=`, `<`, `<=`, `>`, `>=`; a null compares first (the Java throws). Subclasses override
  `EqualsCore`/`CompareToCore`.
- Renames: `BMPString` → `BmpString`, `UTF16CharacterSet` → `Utf16CharacterSet`,
  `UnicodeWriter` → `IUnicodeWriter`, `getWidth()` → `Width`, `getInstance()` → `Instance`,
  `EMPTY` → `Empty`, `SINGLE_SPACE` → `SingleSpace` and so on.
- Arrays: `getByteArray()`/`getCharArray()` are `ReadOnlySpan` properties (`Bytes`, `Chars`,
  `UnderlyingBytes`), and `StringConstants`' `byte[]` fields are `ReadOnlySpan<byte>`
  properties, so callers can't change them.
- `UnicodeString.fromLong` uses .NET's invariant formatting instead of Java's digit tables:
  same output.
- `StringView.Tidy()` caches with `Interlocked` instead of `synchronized` (two threads may both
  convert; one equal result is kept).
- `StringTool` gains helpers (`AppendCodePoint`, `JavaHashCode`, `Latin1`) for Java library
  calls .NET hasn't got (or .NET Framework hasn't).
- `IUnicodeWriter` has no default methods (.NET Framework can't run them): implementations
  write `WriteRepeatedAscii`, `Close` and `Flush` themselves.
- `ZenoString.Concat` returns `UnicodeString` (always a `ZenoString`), because .NET Framework
  can't override with a narrower return type; `ConcatZeno` is the typed version (the Java's
  `concat`).

Not yet ported (they need packages that come later):

- `AtomicMatchKey` and `asAtomic()` (`value`); `UnicodeBuilder` as a `java.io.Writer` and
  `UniStringConsumer`, and its `toStringItem` (`value`, `trans`); `CodepointIterator`,
  `UniStringConsumer`, `AbstractUniStringConsumer`, `TwineConsumer`, `LargeTextBuffer`,
  `UnicodeWriterToWriter`, `ToUpper`, `ToLower`.
- Only `UTF16CharacterSet`'s static helpers; the `CharacterSet` part comes with `serialize`.
  `StringTool` has its own copy of `Whitespace.isWhite` until `value` is ported.
- `ZenoString`'s unused private `consolidate`/`consolidate1` and its `System.err` diagnostics.

Java bugs not kept (each has a test in `UnicodeStringTests`, and each was checked against the
Java reference build):

- `StringView.concat` of two converted views stores the joined code points in the *original*
  view, so it then has the wrong length and code points. The port stores them in the new view.
- `IndentWhitespace.codePointAt` gives a space for -1 and for the position just past the end;
  the port throws, as every other string does.
- An empty `SegmentedString`'s `length()` throws; the port gives 0.
- `UnicodeBuilder.expandBytesToChars` turns bytes 128-255 into U+FF80-U+FFFF (a signed byte
  cast to `char`); the port keeps them Latin-1. `UnicodeBuilder.expand`, when not widening,
  copies `end * oldWidth` bytes from `start`; the port copies `start` to `end`. (Neither is
  used inside Saxon.)
- `Twine8(char[] chars, int start, int len)` copies `chars[start..len)` to the same positions,
  so a `start` above 0 loses characters; the port's constructor takes a span.

Java oddities kept, because Saxon's behaviour depends on them (and `StrReferenceTests` checks
them against the Java): two `StringView`s that have both been converted, two `BmpString`s, or two
`Latin1`s compare by UTF-16 code unit (so U+FFFF sorts after U+10000 between two converted
`StringView`s), each implementation's own handling of a negative or too-large `from`, and
`BmpString.IndexOf(-1)` finding U+FFFF.
