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
- `java.util` collections become `System.Collections.Generic`; `StringBuilder`, `Span<char>`
  and `ReadOnlyMemory<char>` replace Saxon's `UnicodeString` internals where that's faithful
  (XPath strings are sequences of Unicode code points, not UTF-16 units, so the port keeps a
  code-point view where Saxon does).
- Parsing uses `System.Xml.XmlReader`; Java's SAX/StAX/DOM adapters (`net.sf.saxon.dom`,
  `option.axiom`, `option.jdom2`, `option.xom`, `option.dom4j`) are left out or replaced by
  `System.Xml.Linq`/`XmlDocument` wrappers.
- `net.sf.saxon.transpile` (Saxonica's annotations for their own transpiler) is read as a hint
  (`@CSharpReplaceBody` shows what Saxonica does on .NET) and not ported.

## Order of the port

Bottom-up, so each step can be tested on its own against the Java:

1. Foundations: `Version` (done), `str` (Unicode strings), `value` and `type` (atomic values and
   the type system), `om` (the node and sequence model), `tree` (the tiny tree).
2. XPath: `expr`, `functions`, `sxpath`, `pattern`; the XPath API in `s9api`.
3. Serialization: `serialize`, `event`.
4. XQuery: `query`.
5. XSLT: `style`, `trans`, the rest of `s9api`.
6. Regular expressions (`regex`), `ma` (maps and arrays), the command line (`Transform`, `Query`).

## Differences

None yet.
