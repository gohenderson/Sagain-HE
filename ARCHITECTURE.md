# Architecture

## The goal

A C# library that does what Saxon-HE 13.1 does, written the way .NET code is written, where
every line can be traced to the Java it came from. Saxonica's own .NET product (SaxonCS-HE) is
transpiled by tools that aren't published; this port is written in the open instead.

## Layout

- `java/src/main/java/net/sf/saxon/…`: the Java original (read-only; `tools/extract-source.sh`).
- `src/Saxon/…`: the port. Java packages become namespaces under `Sagain` (`net.sf.saxon.expr`
  → `Sagain.Expr`, `net.sf.saxon.s9api` → `Sagain.Api`), and folders follow the namespaces
  (under `src/Saxon`: the folders and projects keep Saxon's name). The root is `Sagain`, not
  `Saxon`, so the port's namespaces don't clash with SaxonCS's and aren't taken for
  Saxonica's ("Public API", below).
- `src/Saxon.Cmd/`: the `sagain` command line ("The command line", below).
- `tests/Saxon.Tests/…`: tests, by namespace.
- `tests/Saxon.Qt3/`, `tests/Saxon.Xslt30/`: the W3C conformance drivers (TESTING.md).

## Traceability

- Every C# file starts with `// Ported from <path of the Java file> (Saxon-HE 13.1).` (one or
  more Java files), then Saxonica's copyright and the MPL 2.0 notice the Java file carries. A
  file that has no Java original says `// New in the port: …` and why.
- The header names every Java file whose code the C# file absorbs, a nested class folded into
  an existing class included, with the nested class in brackets:
  `// Ported from …/BlockIterator.java and …/Block.java (BlockElaborator.BlockIterator) (Saxon-HE 13.1).`
- A type or member that's renamed says so in its doc comment (for example `SaxonVersion`, Java
  `Version`, renamed so it doesn't clash with `System.Version`).
- A Java member the port leaves out is named on the C# type in one form the port report reads:
  `/// Not ported: <c>exportAttributes</c>, <c>getStreamerName</c> (SEF export and streaming).`,
  `Not ported yet:` for one still to do, and `(Java override not needed: <c>name</c>, reason.)`
  for an override the base class's member makes unnecessary. A whole Java file left out goes in
  `tools/port-report/not-ported.json` with its reason and kind (Java platform code, JAXP, needs
  Saxon-PE/EE, superseded, done another way, unused). (tools/port-report/README.md, "Left out".)
- Deliberate differences from the Java are listed in this file under "Differences", with the
  reason, so a reader never has to guess whether a difference is a bug.
- Bugs found in Saxon's Java while porting are listed in [SAXON-BUGS.md](SAXON-BUGS.md): the
  Java method, what goes wrong, how it was confirmed, what the port does instead, the test
  that covers it, and whether it has been reported to Saxonica. Each is also in the "Java
  bugs not kept" list for its package below.

## Idiomatic C#

- Getters and setters become properties; `getX()` → `X`. Static constants → `const` or
  `static readonly`.
- Java `Iterator`s become `IEnumerable<T>`/`IEnumerator<T>` where the semantics allow (lazy
  evaluation is kept). Saxon's own `SequenceIterator` stays Saxon's (`ISequenceIterator`,
  `Next()` returning null at the end), because the rest of Saxon asks an iterator what else it
  can do by testing for other interfaces; `AsEnumerable()` and `Items()` turn sequences into
  `IEnumerable`s for .NET code (see "`net.sf.saxon.om`: sequences and iterators").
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
- LINQ only where the Java uses its own library (see "LINQ" below).

### LINQ

Each method is written the way the Java writes it, so that the C# reads beside the Java line by
line. LINQ is used only where the Java calls its own standard library, and nowhere else:

- Where the Java writes a loop (`for (Operand o : operands()) { if (...) return true; } return
  false;`), the C# writes the same loop, not `Any`, `All` or `FirstOrDefault`. An array the Java
  fills by index is filled by index; `System.arraycopy` is `Array.Copy`.
- Where the Java calls one of Saxon's own methods, that method is ported and called, as
  `OperandArray.every` is (`Sagain.Expr.Oper.OperandArray.Every`), and a Saxon regular expression
  stays one (`ARegularExpression`, as in `Tokenizer` and `PackageLoaderHE`).
- Where the Java calls the JDK, the C# calls .NET's counterpart, and where that is LINQ, LINQ:
  `java.util.stream` (the `streams` API, `XdmValue.select`, `AttributeMapWithIdentity`),
  `List.equals` and `Arrays.equals` (`SequenceEqual`), `Map.equals` (`Count` and `All`),
  `List.sort` and `Arrays.sort` of objects (stable: `OrderBy`), `subList` (`Skip`, `Take`),
  `Arrays.copyOf` (`Take`), `Arrays.fill` (`Enumerable.Repeat`), `Collection.toArray`
  (`ToArray`) and `Iterator.next` on an iterable (`GetEnumerator` and `MoveNext`, or
  `FirstOrDefault`). `String.matches` is `Regex.IsMatch` with `\A...\z`.
- `tree.jiter`'s `ConcatenatingIterable`, `MappingJavaIterator` and the like (not ported) adapt
  Java's `Iterator`s; their .NET counterparts are `Concat`, `Select` and `SelectMany`.
- No helper method is written to stand in for LINQ: where the port needs one (a Java `HashMap`'s
  iteration order, a conversion the Java doesn't need, code new in the port), it uses LINQ.

`Saxon.csproj` removes `System.Linq` from the implicit usings, so a file that uses LINQ says so
with `using System.Linq;` and the rest can't call it by accident. On .NET Framework,
`string.Contains(char)` and an array's `Contains` are LINQ (on .NET they are `string`'s and
`MemoryExtensions`'), so the library writes `IndexOf(c) >= 0` and `Array.IndexOf` for them.

Code outside the library (the tests and tools) may use LINQ freely. The public API is unchanged:
an `XdmValue` or `XdmStream` is an `IEnumerable`, so callers can use LINQ on it, and `XdmStream`'s
own `Where`, `Distinct`, `Skip` and the rest still hide LINQ's.

### Renames by idiom

These renames follow a rule, so the members that follow it carry no note. The port report's
matcher knows them too (`IDIOMS` and `java_keys` in `tools/port-report/members.py`): change
both together.

| Java | C# | Why |
|---|---|---|
| `getX()`, `setX(v)`, `isX()`, `hasX()` | property `X`, `IsX`, `HasX` | .NET properties |
| `toString`, `hashCode`, `equals`, `compareTo` | `ToString`, `GetHashCode`, `Equals`, `CompareTo` | `object` and `IComparable` |
| `iterator()` | `GetEnumerator()` | `IEnumerable<T>` |
| `next()` of a `java.util.Iterator` | `MoveNext()` (and `Current`) | `IEnumerator<T>`. Saxon's own `SequenceIterator.next()` stays `Next()` |
| `close()` | `Dispose()` | `IDisposable` |
| `size()` | `Count` | .NET collections |
| `iterateX()`, with no parameters | `X` (an `IEnumerable<T>`) | `iteratePrefixes()` → `Prefixes()`, `iterateDeclaredPrefixes()` → `DeclaredPrefixes` |
| `x()` in class `X` | `DoX()` | A member can't have its type's name (CS0542): `Contains.contains` → `DoContains` |

Other renames say so in the member's doc comment, in the form `(Java <c>x</c>)`, which the port
report reads. When a rename applies to every override of a member (a template method, or a
name C# reserves), the note goes once on the virtual or abstract member, and the overrides
don't repeat it:

- `UnfailingConverter.ConvertValue` (Java `convert`, which narrows the return type: see
  "`net.sf.saxon.value` and `net.sf.saxon.type`" below).
- `Expression.ComputeCardinality` and `ComputeDependencies`, which the port's subclasses
  override where Java's override `getCardinality` and `getDependencies`.
- `CalendarValue.AddCore` and `AdjustTimezoneCore` (Java `add` and `adjustTimezone`, whose
  overrides narrow the return type).
- `AbstractOutputter.DeclareNamespace` (Java `namespace`, a C# keyword).
- A member whose Java name is taken by a nested type (`AccumulatorFn.getPhase` and the enum
  `Phase` → `FunctionPhase`), or a nested type whose name is taken by a member
  (`UserFunction.Determinism` → `FunctionDeterminism`), gets a longer name.

## Targets

The library targets **.NET Framework 4.6.2 and 4.8 and .NET 6, 7, 8, 9, 10 and 11** (`net462`,
`net48`, `net6.0` … `net11.0`; `SaxonLibraryTargets` in `Directory.Build.props`), built with the
.NET 11 SDK (`global.json`). The net462 build serves .NET Framework 4.6.2 to 4.7.2; 4.8 and later
get the net48 build, so they need none of net462's extra packages.

- **One source for every target, written as if .NET Framework 4.6.2 were the only one** (it
  was 4.8 until net462 was added; the only change needed then was dropping the capacity
  argument of `new HashSet<T>(int)`, which 4.7.2 added). No
  `#if` and no per-platform implementations: where a newer API has no .NET Framework
  equivalent, the port uses the older one everywhere (for
  example `if (x is null) throw new ArgumentNullException(nameof(x))` rather than
  `ArgumentNullException.ThrowIfNull`, `Encoding.GetEncoding(28591)` rather than
  `Encoding.Latin1`, `Substring` rather than ranges). The analyzers that suggest the newer
  APIs (CA1510-CA1513, CA1845, CA1846, CA1865-CA1867, CA2249, CA2263) are off in
  `.editorconfig` for that reason.
- **Language features that need runtime support aren't used**: no default interface methods,
  no covariant return types, no `Index`/`Range` on arrays, no `DateOnly`. Features the
  compiler handles alone (nullable references, primary constructors, collection expressions,
  pattern matching) are used everywhere.
- **One package, on .NET Framework only: `System.Memory`** (Microsoft's), for `Span<T>` and
  `ReadOnlySpan<T>`, which .NET 6 and later have built in. NuGet installs it for net462 and
  net48 users; other targets get nothing extra. On net462 only, two more of Microsoft's
  packages supply what .NET Framework 4.7 and 4.7.1 added: `System.ValueTuple` (tuples, used
  across the port) and `System.Runtime.InteropServices.RuntimeInformation` (OS checks in
  `Lib.Catalog.CatalogUris` and `sagain -t`). Building net48 on Linux or macOS uses Microsoft's
  .NET Framework reference assemblies, which the SDK downloads by itself; they're build-time
  only and not shipped.
- **One analyzer at build time: `Microsoft.CodeAnalysis.PublicApiAnalyzers`** (Microsoft's),
  which checks the public API against `PublicAPI.Shipped.txt` and `PublicAPI.Unshipped.txt`
  (see "Public API"). It's `PrivateAssets="all"`, so the package doesn't depend on it.
- **Other packages only for a big job.** A well-known, maintained, widely used NuGet package
  may be added where the work is large and .NET Framework 4.8 has nothing suitable, especially
  where Saxon itself uses a library for it. Where only a few small functions are needed, the
  port writes them instead (as with `BigDecimal`, below). Each new package is named, with its
  reason, in the pull request that adds it and here. XML catalogs, for which Saxon uses the
  xmlresolver library, are written in the port too (`Lib.Catalog`, below): the library's .NET
  package (XmlResolver 6.1) brings about thirty packages with it (NLog and
  `Microsoft.Extensions.Configuration` among them), some of which don't support .NET 6 and 7
  and some of which have known vulnerabilities, for a few hundred lines of catalog lookup.
- **Packages outside the library.** The tests use xUnit and Microsoft.NET.Test.Sdk, and the
  benchmarks (`bench/`, not shipped) use BenchmarkDotNet, the standard .NET benchmarking
  library, for its warm-up, statistics and allocation counts. Two harnesses there
  (`bench/engines`, outside `Saxon.slnx`) use other XSLT engines, only to time them on the same
  workloads and check the port's output against them: SaxonCS-HE (Saxonica's own .NET Saxon) and
  OutSmart.DAXon (another C# port of Saxon), both MPL-2.0.
- **Support:** .NET 6, 7, 8 and 9 are past Microsoft's end of support (8 and 9 ended on
  10 November 2026), but are targeted on purpose; `CheckEolTargetFramework` is off so the SDK
  doesn't warn.
- **Tests** run on every target: net462, net472 and net48 (Windows, its own CI job), net6.0,
  net7.0, net8.0,
  net9.0, net10.0 and net11.0 (`SaxonTestTargets`). The latest xUnit v3, its Visual Studio
  runner and `Microsoft.NET.Test.Sdk` need .NET 8, so `Directory.Packages.props` gives net6.0
  and net7.0 the last versions that support them (xUnit v3 1.1.0, runner 3.0.2, test SDK
  17.13.0), by a condition on the target framework. No xUnit v3 supports .NET Framework 4.6.2
  (they need 4.7.2), so net462 uses xUnit v2 (2.9.3) and its console runner; v2 has the same
  attributes and asserts except `Assert.Skip`, so only the Peppol tests, which use it, are left
  out there. net472 runs the library's net462 build too, on xUnit v3. The tests' source is the
  same for all.

## Public API

The public API is `Sagain.Api` (`Sagain.Api.Push`, `Sagain.Api.Streams`), the port of the Java's
s9api in SaxonCS's shape, and five types its signatures use: `Sagain.Lib.Source` and
`StreamSource` (an input to parse or transform), `Sagain.Lib.Logger` (where `trace()` output
goes), and `Sagain.Numerics.BigDecimal` with its `RoundingMode` (an `xs:decimal` of any size).
That's 101 types and 1,873 members. The API's namespace is `Sagain.Api`, not SaxonCS's
`Saxon.Api` (and the engine's are `Sagain.*`), so that an application can reference both
libraries without `extern alias`, and so that the port isn't taken for Saxonica's product.
Everything else is the engine: in the Java it's public, as
Java has no assembly-level access, but in the port it's `internal`, so that a later version of
Saxon can be ported, whatever it does to the engine's classes, without breaking a user's build.

The engine's types hang together (a receiver has a pipeline configuration, which has a
`Configuration`, which has everything), so a single public member that gives or takes one of
them makes some 390 of them public, which is what the first version of this rule did (462
top-level types). So no public member does:

- The ways into the engine that s9api and SaxonCS have are `internal`: the `Underlying…` and
  `Implementation` properties, `XdmValue.Wrap` and `Unwrap`, `XdmItem.WrapItem`, the
  constructors that take the engine's values (`XdmNode(INodeInfo)`, `Processor(Configuration)`
  and the like), `QName`'s `StructuredQName` and `NamespaceUri` (its `Uri` is a string), and
  `XdmItem.UnicodeStringValue`.
- `IDestination` hasn't the Java's `getReceiver`: that's `IReceiverDestination`, internal, which
  every destination of the library implements, and `AbstractDestination`'s constructor is
  `private protected`. So an application can't write a destination of its own kind over the
  engine's receivers, and one that implements `IDestination` itself is refused
  (`ArgumentException`); `XmlWriterDestination` sends a result to any `XmlWriter` instead. The
  destinations themselves (`Serializer`, `XdmDestination` and so on) can still be derived from.
- Where a member has an s9api shape over `Sagain.Lib` and a SaxonCS shape over `Sagain.Api`, the
  SaxonCS one is the public one: the `ResourceResolver`, `XQueryResolver`, `CollectionFinder`,
  `ErrorReporter` and `ResultDocumentHandler` delegates, `Sagain.Api.ExtensionFunctionDefinition`
  and `IExtensionFunction`, `Sagain.Api.Feature` and `FeatureKeys`, `Error` and `Location`, and
  `Serializer`'s properties and character maps by `QName`. Their s9api twins are `internal`:
  the `ResourceResolver` (`IResourceResolver`), `UnparsedTextResolver` and `ModuleUriResolver`
  properties, `SetErrorList` and `SetWarningHandler(IErrorReporter)`,
  `RegisterExtensionFunction(Lib.ExtensionFunctionDefinition)`,
  `RegisterCollection(string, IResourceCollection)`, `Feature<T>`, `OutputProperties`,
  `Serializer.SetCharacterMap(CharacterMapIndex)`, `XsltPackage.PackageVersion` (`Version` is
  the string), and `IXmlProcessingError` and `ILocation` themselves.
- Two things have no public form at all: a trace listener (`TraceListener` on a transformer or
  query evaluator; `sagain`'s `-T` and `-TP` still trace), and a configuration feature whose
  value is an object of the engine's (or the name of a class to load that implements one of
  its interfaces).

- Saxon.Tests, the conformance drivers (Saxon.Qt3, Saxon.Xslt30) and the command line tool
  (`sagain`) see the internals (`InternalsVisibleTo`). The benchmarks use only the public API.
- The public API is checked at build time by `Microsoft.CodeAnalysis.PublicApiAnalyzers`: a
  public member added (RS0016) or removed (RS0017) fails the build until
  `src/Saxon/PublicAPI.Unshipped.txt` says so (BUILDING.md). A release moves the unshipped
  lines to `PublicAPI.Shipped.txt` (RELEASING.md). 13.1.0-alpha.1 shipped the first version of
  the rule, engine types and all, so until the next release the unshipped file is mostly
  `*REMOVED*` lines: what that alpha had and this API hasn't. The API is the same on every
  target. `PublicApiTests` checks the rule itself: every public type is in `Sagain.Api` or is one
  of the five above.
- Making a member or a type public again, when a user needs it, is an API addition: change
  `internal` to `public`, and add the lines the analyzer asks for. If its signature uses an
  engine type, give it a `Sagain.Api` shape first, or that type and all it leads to come with it.

## Strings: code points, not UTF-16

Decided in the first port PR (`net.sf.saxon.str`).

XPath counts strings in Unicode code points: `string-length("😀")` is 1, and `substring`,
`translate`, `string-to-codepoints` and the codepoint collation all work on code points. .NET's
`string`, like Java's, is UTF-16, where that character is two `char`s. So the port keeps
Saxon's `UnicodeString` (in `Sagain.Str`) and its implementations, as Saxon does on Java and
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

## Numbers: Java's decimals and doubles

Decided in the second port PR (`value` and `type`).

XPath's numbers have to come out the same as Saxon's on Java: `xs:decimal` arithmetic and
rounding, the digits of `xs:double` and `xs:float` when cast to strings, and which strings
parse to which doubles. .NET doesn't give that on every target: `System.Decimal` holds only
28-29 digits, .NET Framework's `double.Parse` isn't always correctly rounded, and .NET's
shortest round-trip formatting picks different digits from Java's in some cases. So
`Sagain.Numerics` (new in the port, with no Java original) has:

- **`BigDecimal`**: an arbitrary-precision decimal with Java's semantics (an unscaled
  `BigInteger` and a scale; `Equals` sees the scale and `CompareTo` doesn't; Java's
  `toString`, `toPlainString`, `stripTrailingZeros`, `setScale`, division with a scale and a
  `RoundingMode`; and Java's hash code). Only what Saxon uses is there.
- **`JavaNumbers`**: Java's `Double.parseDouble`/`Float.parseFloat` (correctly rounded, through
  `BigInteger`), `Double.toString`/`Float.toString` (the shortest digits that round-trip, as
  JDK 19 and later), the saturating casts from double to long and int, `Math.round`,
  `Double.compare`, `Double.hashCode` and `BigInteger.hashCode`/`longValue`/`doubleValue`,
  and `Math.ceil`/`Math.floor` (.NET Framework's `Math.Ceiling` gives positive zero where Java
  gives negative zero).

SaxonCS uses the Singulink.Numerics.BigDecimal package instead; it drops trailing zeros
(which Java's scale keeps) and on .NET Framework brings four more packages, so the port uses
none: only a few of its functions are needed (see "Targets").

`ValueReferenceTests` checks all of this against the Java on random doubles, floats and
decimal strings as well as chosen hard cases (TESTING.md).

## Deep recursion

Java turns a stack overflow into a `StackOverflowError`, which Saxon catches in places (to
raise SXLM0001, "too many nested calls") and which an application can catch anywhere. In .NET
a stack overflow ends the process, and nothing can catch it. So that no document, no
recursion in a stylesheet or query, and no stylesheet, query or expression that is itself deeply
nested can end the process of the application that runs it, the port does two things the Java
doesn't need (`Trans/StackGuard.cs`).

**It checks for stack before recursing.** Every recursion whose depth follows the input calls
`StackGuard.Check` first (`RuntimeHelpers.TryEnsureSufficientExecutionStack`), and throws
`XPathException.StackOverflow` when the stack is nearly full:

| Recursion | Where | Error |
|-----------|-------|-------|
| Template rules, and the built-in rules (`shallow-copy` and the rest) down a document | `Mode.ApplyTemplates` | SXLM0001, "Too many nested apply-templates calls" |
| `xsl:call-template` that isn't a tail call | `CallTemplate` | SXLM0001, "Too many nested template or function calls" |
| Function calls, static (`UserFunctionCall`) and dynamic (an inline function calling itself, a call from a higher-order function: `UserFunction.Call`) | both | SXLM0001, "Too many nested function calls" |
| Accumulators down a document | `AccumulatorData` | XTDE3400 |
| Copying a tree node by node (the `deep-copy` rules, and trees with no faster copy), and `deep-equal` on nodes | `Navigator.Copy`, `DeepEqual.DeepEqualNodes` | SXLM0001, "The tree of nodes is too deeply nested" |
| Atomizing nested arrays, and the adaptive serialization of nested arrays and maps | `AbstractArrayItem.Atomize`, `AdaptiveEmitter` | SXLM0001, "The arrays or maps are too deeply nested" |

| Compiling an expression: the parser (nested expressions, sequence types, XQuery's direct constructors), and each pass over the expression tree (simplifying, the static context, type-checking, optimizing, loop-lifting, static properties, hash codes, slots, the tree walks of `ExpressionTool`, export) | `XPathParser.ParseExprSingle`, `ParseUnaryExpression` and `ParseItemType`, `XQueryParser.ParseDirectElementConstructor`, `Operand.TypeCheck` and `Optimize`, `TypeChecker.StaticTypeCheck`, `Expression.SimplifyChildren`, `ComputeStaticProperties`, `GetHashCode` and others, `ExpressionTool`, `LoopLifter`, `ExpressionPresenter.StartElement` | SXLM0001 (a static error), "The expression is too deeply nested to compile" |
| Compiling a stylesheet: each pass down its tree of elements | `StyleElement.ProcessAllAttributes`, `ValidateSubtree`, `FixupReferences`, `CompileSequenceConstructor`, `MarkTailCalls` | SXLM0001 (a static error), "The stylesheet is too deeply nested to compile" |
| The base URI of a node, which asks its parent | `Navigator.GetBaseUri` | SXLM0001, "The tree of nodes is too deeply nested" |
| Preparing a compiled expression for evaluation | `Expression.MakeElaborator` | SXLM0001, "The expression is too deeply nested to evaluate" |
| Compiling a regular expression | `RECompiler.ParseExpr` | SXRE0001, "The regular expression is too deeply nested to compile" |
| Global variables that each need the next | `GlobalVariable.ActuallyEvaluate`, `LookForCycles` | SXLM0001, "Too many nested global variable evaluations" |

The messages and codes of the first four are the Java's. Where the Java has no `catch` (the
built-in rules, dynamic calls, copying, `deep-equal`, arrays, and everything the compiler
does) it ends in a bare `StackOverflowError`; the port raises SXLM0001 (SXRE0001, the Java's
code for a stack overflow in a regular expression, from the regular expression compiler). As in the Java, `xsl:try` and XQuery's `try`
don't catch `XPathException.StackOverflow`. The check is in `Mode.ApplyTemplates` and not in the
`xsl:apply-templates` instruction, where the Java's `catch` is, because the built-in rules
recurse through the mode without an instruction.

**An error doesn't use stack on its way out.** .NET doesn't unwind the stack until a `catch`
block completes, so a `catch` block that throws (the same exception again, or a new one) keeps
its own frames, and the exception machinery's, on top of the frame that threw until the new
exception is handled. Saxon's evaluators catch an error at each level to add its location and
context and throw it again, which costs nothing in Java; in .NET each such block on the stack
used about four kilobytes more, so *any* error raised a few thousand calls deep (an
`error()` call, a type error, SXLM0001 itself) overflowed the stack on its way out. So, on
every path that evaluates expressions:

- A `catch` block that only adds to the error is an exception filter that adds to it and
  declines it: `catch (XPathException e) when (StackGuard.PassOn(e.MaybeWithLocation(loc)))
  { throw; }`. The filter runs as the error passes the frame, innermost first, as the `catch`
  blocks did; nothing is caught, so no stack is used, and the error keeps its .NET stack
  trace. A `catch (Exception)` clause after it must leave `XPathException` out, since a
  declined exception is offered to the clauses that follow.
- A `catch` block that must throw a different error, or decide whether to throw, records the
  error and does so after the block (`Atomizer`, `xsl:evaluate`, `AncestorQualifiedPattern`).
  `TryCatch` finds its catch clause in the filter, so an error it doesn't catch passes, and
  evaluates the clause after the block, so an error raised by a catch clause doesn't use
  stack either.
- A `catch` block that sets a flag sets it in the filter (`MemoSequence`) or in a `finally`
  (`xsl:result-document`).

The compiler's passes follow the same rule where they catch an error at each level of an
expression: `Operand.TypeCheck` and `Optimize` (which turn an error that can't be reported
statically into an expression that fails if it's evaluated) and `Choose` (which does the same
for a branch) decide in the filter, and the parser of XQuery's direct attribute constructors,
which nest, raises its error after the block. Two places that catch any error from a nested
compilation and carry on let `XPathException.StackOverflow` pass instead, as the Java's
`catch (XPathException)` lets `StackOverflowError` pass: `XSLIf.Compile`, which would otherwise
compile the body a second time at every level of nested `xsl:if` (two to the power of the
depth compilations), and that attribute constructor parser, which would report it as XPST0003.

A `catch` block that throws is left as it is where the `try` holds nothing that can recurse:
names being parsed, resources being read, serializers and receivers. **New code that catches
`XPathException` around the evaluation or the compilation of an expression follows the same
rule, and a new recursion over an expression tree or a stylesheet tree checks the stack**;
`DeepRecursionTests` runs recursion through each kind of evaluator on a one-megabyte stack, and
`DeepNestingTests` compiles deeply nested expressions, patterns, types, instructions and
queries on one.

What that leaves:

- How deep is too deep depends on the thread's stack, as in the Java. The identity
  transformation of a document nested about 4,600 deep fits Linux's 8 MB main thread, and
  about 490 deep fits a 1 MB stack (Windows' default, and .NET's for a new thread on most
  platforms); the Java's frames are smaller, and it manages 2,000 or so with its default
  1 MB. An application that transforms deeper documents runs the transformation on a thread
  it creates with a larger stack (`new Thread(work, maxStackSize)`), as the conformance
  drivers do.
- How deeply a stylesheet or an expression can be nested depends on the stack too: at least
  300 nested parentheses or literal result elements, and 600 nested `xsl:if` instructions or
  operands of `+`, compile with a 1 MB stack, and 3,000 and 6,000 with 8 MB (a Release build;
  a Debug build manages less). Compiling some deeply nested constructs takes time that grows
  with the square or the cube of the depth, as it does in the Java.
- The checks are where the compiler recurses, not at one gate, so a recursion over an
  expression tree that has none is safe only because a heavier pass over the same tree came
  first on the same stack. `Copy` and `ToString` have no check of their own.
- Evaluating a deeply nested expression is checked when it's prepared for evaluation
  (`Expression.MakeElaborator`), not at every level as it's evaluated, and evaluating can use
  more stack for each level than preparing does. Whatever compiles on a thread also runs on
  it, or on one with as much stack. A stylesheet or query compiled on a thread with a large
  stack and run on one with a much smaller stack isn't covered: a thousand nested literal
  result elements compiled with 64 MB overflow a 256 KB stack when they're evaluated on
  .NET 11. An application that compiles what it doesn't trust should run it on a stack no
  smaller than the one it compiled it on.
- An error for a nearly full stack is raised while the runtime still has stack in reserve,
  which reporting the error needs: it isn't raised with the last byte.
- A tiny tree holds a node's depth in 16 bits, so a document nested more than 32,767 deep is
  refused when it's built (a Java bug not kept: see the tiny tree, below).

## Order of the port

Bottom-up, so each step can be tested on its own against the Java:

1. Foundations: `Version` (done), `str` (Unicode strings: done, except the consumers that need
   iterators), `value` and `type` (atomic values and the type system: strings, booleans,
   numbers, URIs, binary values, dates, times, durations, QNames, NOTATIONs and the conversions
   between them done, with the built-in list and union types), `om` (the node and sequence model: names,
   namespaces, attributes, sequences, iterators, nodes and axes done), `tree` (the tiny
   tree, built from an `XmlReader`: done; the linked tree came with XSLT, step 5.3; the
   wrappers come later).
2. XPath: `expr`, `functions`, `sxpath`, `pattern`; the XPath API in `s9api`. The core is
   done (the tokenizer, the parser for XPath 3.1, the expression tree, static checking and
   evaluation, and `sxpath`), and so are sequence types (`instance of`, `treat as`,
   `castable as`), static function calls with the `fn:`, `math:`, `saxon:` and constructor
   functions that need nothing still to come, and the optimizer's rewrites; the rest comes in
   this order, one pull request each:
   1. A driver for the W3C QT3 test suite (a first one runs the XPath 3.1 tests: TESTING.md,
      "Conformance").
   2. Higher-order functions (function items: done), maps and arrays (done).
   3. Regular expressions (`regex`, and the integer sets of `z` it uses), and
      `fn:matches`, `fn:replace`, `fn:tokenize` and `fn:analyze-string` (done). Moved
      here from step 6 because these four functions were about two fifths of the QT3 tests
      that failed.
   4. Sorting, collations, sets and patterns; `fn:deep-equal()` first (done), because it was
      the largest cause of QT3 failures and the driver's `assert-deep-eq` needs it, then
      `fn:sort` and `array:sort` (done) and collations (done). XSLT's and XQuery's sorting
      (`SortExpression`) and patterns move later, as QT3's XPath tests can't reach them.
   5. Formatting, the largest groups of QT3 failures left: `format-number` (done), then
      `format-integer` and the numberers (done), then `format-date`, `format-time` and
      `format-dateTime` (done), then JSON (`parse-json`, `json-to-xml` and `xml-to-json`: done).
   6. The `Sagain.Api` XPath API (done, with the core API in step 5.5).
3. Serialization: `serialize`, `event`. The xml and text output methods and `fn:serialize`
   (done), then JSON and adaptive (done), then HTML and XHTML (done).
4. XQuery: `query`, one pull request each:
   1. Query modules: the prolog, the query body, global variables, user functions, and a QT3
      driver mode for XQuery (done).
   2. FLWOR expressions, `order by` and its sort keys (done; XSLT's `SortExpression` comes
      with XSLT).
   3. Node constructors, direct and computed (done).
   4. `typeswitch`, `switch`, `try`/`catch`, string constructors and module imports (done).
5. XSLT: `style`, `trans`, the rest of `s9api`, one pull request each:
   1. Match patterns (`pattern`: done).
   2. Modes and template rules (`trans`, `trans.rules`, `apply-templates`, `call-template`,
      `next-match`, `apply-imports`, parameters: done).
   3. The stylesheet compiler (`style`) and a driver for the W3C XSLT 3.0 tests; first the
      linked tree (`tree.linked`) that the compiler reads stylesheets into (done), then the
      compiler with the core instructions and declarations (done).
   4. The rest of the instructions: grouping, numbering, keys, `analyze-string`, `iterate`,
      `result-document`, attribute sets, character maps, and XPath 1.0 compatibility mode
      (done); accumulators (done); `merge` (done); `source-document` and `evaluate` (done).
   5. Packages (done) and the API: first the core (`Processor`, the XDM values and types,
      `DocumentBuilder`, destinations, `Serializer`, the XPath API and streams: done), then
      the XSLT and XQuery APIs (done), `fn:transform` (done), `fn:load-xquery-module` (done), and `fn:path`, `stream-available`,
      `saxon:doc` and `saxon:map-untyped-contains` (done).
6. The rest of `ma` (JSON, XPath 4.0's records), the configuration features and the command
   line (`Transform`, `Query`: done).

## Differences

### `net.sf.saxon.Version`

- `SaxonVersion.ReleaseDate` and `MajorReleaseDate` are `DateTime`s (midnight), not
  `DateOnly`, which .NET Framework lacks.
- The port names itself Sagain-HE, not Saxonica's product: `ProductTitle` is "Sagain-HE 13.1 (a
  C# port of Saxon-HE 13.1)", where the Java's is "SaxonJ-HE 13.1 from Saxonica", and the
  new `PortName` ("Sagain-HE") takes the place of `SOFTWARE_PLATFORM` in messages. The assembly is
  `Sagain.HE.dll`, with AssemblyProduct "Sagain-HE". `xsl:product-name` ("SAXON"),
  `xsl:vendor` ("Saxonica") and `xsl:vendor-url` keep the Java's values, so stylesheets that
  test them behave as they do on Saxon-HE. The namespaces are `Sagain.*`.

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

- `ToUpper.toUpper` and `ToLower.toLower` are `ToUpper.Transform` and `ToLower.Transform`
  (a member can't have its class's name); their multi-character mappings are in a
  `Dictionary<int, string>` rather than Saxon's `IntHashMap`.
- `UnicodeWriterToWriter` writes to a `TextWriter` (Java: `java.io.Writer`).
- `LargeTextBuffer.close()`, which does nothing, isn't ported; `length()` is `Length`.
- `UnicodeString` implements `IAtomicMatchKey` (Java: `AtomicMatchKey`); its `AsAtomic()` is
  the codepoint collation key, as in the Java.

`UniStringConsumer` is the interface `IUniStringConsumer`, which `UnicodeBuilder`,
`StringValue.Builder` and the outputters' string receivers implement. .NET Framework has no
default interface methods, so its do-nothing `open` and `close` are in
`AbstractUniStringConsumer`, as in Saxonica's own C#.

Not ported: `UnicodeBuilder` as a `java.io.Writer` (.NET hasn't got one); `TwineConsumer`,
which nothing in Saxon-HE uses; and `ZenoString`'s unused private `consolidate`/`consolidate1` and its
`System.err` diagnostics.

Java bugs not kept (each has a test in `UnicodeStringTests`, and each was checked against the
Java reference build; details in [SAXON-BUGS.md](SAXON-BUGS.md)):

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

### `net.sf.saxon.value` and `net.sf.saxon.type`

Ported so far: the strings and their subtypes (`StringValue`, `AnyUriValue`), `BooleanValue`,
the numbers (`NumericValue`, `DecimalValue`, `IntegerValue`, `Int64Value`, `BigIntegerValue`,
`BigDecimalValue`, `DoubleValue`, `FloatValue`, `FloatingPointConverter`), the binary values,
the durations (`DurationValue`, `DayTimeDurationValue`, `YearMonthDurationValue`), the dates
and times (`CalendarValue`, `GDateValue`, `DateTimeValue`, `DateValue`, `TimeValue` and the
five g* types), `QualifiedNameValue`, `QNameValue`, `NotationValue`, `EmptySequence` and
`Whitespace`; the type interfaces, `UType`, `BuiltInAtomicType`,
`AnySimpleType`, `BuiltInType`, `SaxonType` (Java `Type`), the converters and
`ConversionRules`; and, partly, the contracts they need from other packages: `om`
(`IItem`, `ISequence`, `IGroundedValue`, `IAtomicSequence`, `StructuredQName`,
`NamespaceUri`, `StandardNames`, `NameChecker`), `trans` (`XPathException`, `Err`), `lib`
(`NamespaceConstant`, `ConversionRules`, `IStringCollator`), `expr.sort` (match keys,
`CodepointCollator`, `SimpleTypeComparison`), `om` (`SequenceTool.IndeterminateOrdering`), `ma.map` (`Int32MapKey`, `BigDecimalMapKey`), `functions`
(`RoundingRule`, `AccessorComponent`), `expr` (`Calculator.DecimalDivide`), `serialize.charcode`
(`XmlCharacterData`) and `z` (`IntRangeToIntMap`). Each class's doc comment lists what's
not ported yet and why.

Shape (idiomatic .NET, same behaviour):

- Interfaces take the .NET `I` prefix: `Item` → `IItem`, `AtomicType` → `IAtomicType`,
  `ConversionResult` → `IConversionResult`, `AtomicMatchKey` → `IAtomicMatchKey`,
  `XPathComparable` → `IXPathComparable`, `StringCollator` → `IStringCollator`, and so on.
- `UncheckedXPathException` isn't ported. Java wraps an `XPathException` in it to get through
  methods that can't declare checked exceptions; .NET has no checked exceptions, so the port
  throws the `XPathException` itself, and code that caught the wrapper catches that.
- Java's default interface methods are written out in each implementing class, and
  narrowed return types are explicit interface implementations (for example
  `BuiltInAtomicType.PrimitiveItemType` for `IItemType` and `IPlainType`), because .NET
  Framework has neither default interface methods nor covariant returns. For the same
  reason Java's `UnfailingConverter.convert`, which narrows the return type to `AtomicValue`,
  is `ConvertValue` here, and `Convert` calls it.
- Renames: `Type` → `SaxonType` (it would clash with `System.Type` and the `Sagain.Type`
  namespace), `AnyURIValue` → `AnyUriValue`, `PromoterToAnyURI` → `PromoterToAnyUri`,
  `StringToAnyURI` → `StringToAnyUri`, `StringToNMTOKEN` → `StringToNmtoken`,
  `Round.RoundingRule` → `Sagain.Functions.RoundingRule`, `Whitespace.TRIM` → `TrimOnly`
  (C# can't have a constant and methods both called `Trim`), `collapse`/`normalize` →
  `CollapseTokens`/`NormalizeTokens`, `Whitespace.Tokenizer` → `Tokens()` (an
  `IEnumerable<StringValue>`), and constants in PascalCase (`XS_QNAME` → `XsQName`,
  `XS_notation` → `XsNotationElement`).
- The numbers' `getDoubleValue()`, `getFloatValue()`, `getDecimalValue()`,
  `getExactDecimalValue()` and `longValue()` are the methods `ToDouble()`, `ToFloat()`,
  `ToBigDecimal()`, `ToExactBigDecimal()` and `ToLong()`: properties named `DoubleValue` and
  so on would clash with the classes of those names. `signum()` and `isWholeNumber()` are
  properties. Java's `java.math.BigDecimal` is `Sagain.Numerics.BigDecimal` ("Numbers" above).
- `BuiltInAtomicType`'s `getName()` is an explicit implementation of `ISchemaType.Name`,
  because the field `BuiltInAtomicType.Name` (xs:Name) has that name.
- `ToUpper`/`ToLower`, `FloatingPointConverter` and `Calculator` are
  static classes while only their static members are ported.
- `UType` is a class with value equality: the Java compares UTypes with `==` in a few places,
  which is identity there. `UType.Decompose()` returns a `SortedSet` (Java's `HashSet` order
  changes from run to run).
- `AtomicValue` keeps reference equality (the Java's `equals` throws). Its default
  `IsIdentical` uses `SimpleTypeComparison` as the Java does; `SimpleTypeComparison` has only
  the comparison of single atomic values (its sequence methods need `om`'s iterators).
- `Whitespace.Trim(string)` and `AnyUriValue.Decode` don't accept null (the Java returns
  null for null).
- Java's covariant overrides of `CalendarValue.add` and `adjustTimezone` (a `DateValue` plus
  a duration is a `DateValue`) are a non-virtual `Add`/`AdjustTimezone` on `CalendarValue` that
  calls a protected abstract `AddCore`/`AdjustTimezoneCore`, and `DateTimeValue`, `DateValue`
  and `TimeValue` hide `Add`/`AdjustTimezone` with `new` methods of their own return type.
- `CalendarValue.Subtract`, which in the Java takes an `XPathContext` only to read the
  implicit timezone, takes the timezone in minutes instead: `CalendarValue.MissingTimezone`
  when it isn't known (the Java's null context). `CalendarValue.NoTimezone` is Java's
  `NO_TIMEZONE`.
- The Java interop with `java.time`, `java.util.GregorianCalendar`, `XMLGregorianCalendar`,
  `TemporalAccessor` and JAXP's `QName` is dropped. In its place: `DateTimeValue.Now`,
  `FromDateTimeOffset`/`ToDateTimeOffset`, `FromSystemDateTime`/`ToSystemDateTime` and
  `FromEpochMilliseconds`/`FromEpochSeconds`; `DateValue.FromSystemDate`/`ToSystemDate`;
  `DayTimeDurationValue.FromTimeSpan`/`ToTimeSpan`.
- `DateValue.GetWeekNumber` is computed by hand (ISO 8601 weeks), because .NET Framework has
  no `ISOWeek`.
- `java.util.StringTokenizer`, used to parse durations, is the internal `JavaStringTokenizer`
  (new in the port).
- `DurationValue`'s components are properties: `Years`, `Months`, `Days`, `Hours`, `Minutes`
  and `Seconds` are the signed components, `TotalMonths` and `TotalSeconds` the Java's
  `getTotalMonths` and `getTotalSeconds`, and `Signum` its `signum()`.
- `AccessorFn.Component` is the enum `Sagain.Functions.AccessorComponent`.
- Java exceptions become their .NET counterparts: `ClassCastException` →
  `InvalidCastException`, `IllegalArgumentException` → `ArgumentException`,
  `NumberFormatException` → `FormatException`.
- The built-in list types (`BuiltInListType`: `xs:NMTOKENS`, `xs:IDREFS`, `xs:ENTITIES` and
  the type of `xsi:schemaLocation`) and union types (`LocalUnionType`, with `NumericType` for
  `xs:numeric`, and `ErrorType` for `xs:error`) are ported, with `StringToUnionConverter`.
  `UnionType` and `ListType` are `IUnionType` and `IListType`; the Java's `ChoiceType`
  super-interface isn't ported (`IUnionType.Alternatives` is there instead). As in the Java,
  `LocalUnionType` extends `ChoiceItemType`, and `ErrorType` is an `IAtomicType` and an
  `IUnionType` whose `IsAtomicType` and `IsPlainType` are false. `ErrorType.GetStringConverter`
  returns null, as the Java's does, though the interface says it doesn't.
- xs:language is checked by hand against the pattern the Java gives its regular expression
  engine, and `castableAsDecimal` likewise.
- `IntegerValue.StringToInteger` parses long strings of digits with .NET's `BigInteger.Parse`,
  which takes only ASCII digits; Java's `BigInteger(String)` would also take other Unicode
  digits, but Saxon never passes it any (its own check rejects them first).
- `QNameValue`'s hash code depends on `NamespaceUri`'s, which is the object's identity hash
  (as in the Java) and so changes from run to run. The reference checks don't compare QName
  hash codes.

Java behaviour kept, because results depend on it (`ValueReferenceTests` checks it against
the Java):

- `StringToFloat` converts a string to a double and then to a float, so a value can be
  rounded twice.
- `BigDecimalValue.ToLong()` goes by way of a double, and `BigIntegerValue.ToLong()` keeps
  the low 64 bits.
- `Int64Value.Round` takes the absolute value of `long.MinValue` as `long.MinValue`, as Java's
  `Math.abs` does.

Java bugs not kept (each has a test in `XPathTests`, and was checked against the Java
reference build; details in [SAXON-BUGS.md](SAXON-BUGS.md)):

- `Subsumption.relationshipFromArray` takes two array types whose member types are disjoint
  to be disjoint, though both hold the empty array; the port gives `Overlaps`, as
  `ArrayItemType.relationship` does.
- `NumericType.getEQName` gives `Q(http://www.w3.org/2001/XMLSchema}numeric`, with a
  parenthesis for the brace; the port gives `Q{http://www.w3.org/2001/XMLSchema}numeric`.
- `NestedIntegerValue(String)` parses the string and drops the result, so the value's
  `toString` and `compareTo` throw; the port has no such constructor, and
  `NestedIntegerValue.Parse` makes the value.
- `IntegerValue.stringToInteger` converts a string of 17 or more characters with
  `Long.parseLong` or `BigInteger`, which take non-ASCII digits and a `-` after the `+`; the
  port takes ASCII digits after one sign, as for shorter strings (126).

### `net.sf.saxon.om`: names, namespaces and attributes

Ported: `NodeName` (`INodeName`) and its implementations `FingerprintedQName`,
`NoNamespaceName` and `CodedName`; `NamePool`, `AtomicCounter` and `PrefixPool`;
`NamespaceBinding`, `NamespaceBindingSet` (`INamespaceBindingSet`), `NamespaceMap`,
`NamespaceDeltaMap` and `QNameParser`; `AttributeInfo`, `AttributeMap` (`IAttributeMap`) and
its implementations `EmptyAttributeMap`, `SingletonAttributeMap`, `SmallAttributeMap` and
`LargeAttributeMap`, with `SequenceTool.attributeMapFromList`. With them, the parts of other
packages they need: `s9api.Location` (`Sagain.Api.ILocation`), `expr.parser.Loc` and
`event.ReceiverOption`.

Shape (idiomatic .NET, same behaviour):

- Getters are properties (`getPrefix()` → `Prefix`, `getFingerprint()` → `Fingerprint`,
  `hasFingerprint()` → `HasFingerprint`, `getNamespaceBinding()` → `NamespaceBinding`), and
  `NodeName.getURI()`, a default method, is written out in each implementation as `Uri`.
- `NamespaceMap`: `size()` → `Count`, `emptyMap()` → `Empty`, `iteratePrefixes()` →
  `IEnumerable<string> Prefixes()` (as `INamespaceResolver` has it), `getPrefixArray()` and
  `getURIsAsArray()` → `ReadOnlySpan` properties `PrefixArray` and `UriArray`.
  `NamespaceDeltaMap.Put` and `Remove` hide the base class's methods to return the narrower
  type (no covariant returns on .NET Framework); the base methods already return a delta map
  for a delta map, as in the Java.
- `AttributeMap`'s default methods are in the static class `AttributeMapDefaults`, which
  implementations call for what they don't do better; a base class wouldn't do, because the
  tiny tree's element node is an attribute map too. `size()` → `Count` and `itemAt(index)` →
  the indexer (`IReadOnlyList<AttributeInfo>`), throwing `ArgumentOutOfRangeException`;
  `asList()` returns a `List<AttributeInfo>`; `apply` takes a `Func`.
- Nested classes became top-level ones: `NamePool.NamePoolLimitException` →
  `NamePoolLimitException`, `AttributeInfo.Deleted` → `DeletedAttributeInfo`.
- `QNameParser.withUnescaper` takes a `Func<string, string>` instead of an
  `XQueryParser.Unescaper`.
- `NamePool` serializes allocation with `lock` (Java `synchronized`), and maps names to
  fingerprints with a `ConcurrentDictionary`.
- `LargeAttributeMap` keeps a list and a dictionary from name to position instead of Java's
  `LinkedHashMap`, which .NET Framework hasn't got; lookups, order and replacement in place
  behave the same.
- `AtomicCounter.GetAndIncrement` returns the value before the increment, as the Java does
  (Saxonica's transpiler hint for .NET returns the value after it); `get()` is `Value`.
- `Location`'s JAXP and SAX parents (`SourceLocator`, `Locator`) don't exist on .NET, so
  `ILocation` declares their members itself; `Loc`'s constructor from a `SourceLocator`
  takes an `ILocation`.
- `ReceiverOption` is a static class of `int` constants (PascalCase), as in the Java, so the
  flags combine the same way.
- Arguments the Java requires to be non-null throw `ArgumentNullException` when null.

Java bugs not kept (each has a test in `OmTests`, and each was checked against the Java
reference build; details in [SAXON-BUGS.md](SAXON-BUGS.md)):

- `NamespaceMap(List<NamespaceBinding>)` calls `remove("xml")` to drop a binding of the
  XML namespace and then throws the result away, so the map keeps it (one too many in
  `size()`, and "xml" twice among the prefixes). The same happens to
  `NamespaceMap.fromNamespaceResolver` for any resolver that lists "xml". The port leaves
  the binding out, as the Java's documentation says.
- The same constructor keeps every binding of a prefix that is bound more than once, so the
  binary search finds any one of them; the documentation says the last one wins, and in the
  port it does.
- `SmallAttributeMap.asList()` hands out the map's own list, so changing it changes the map;
  the port returns a copy, as `AttributeMap.asList()`'s contract says.
- `FocusTrackingIterator.getSiblingPosition` fails with a `NullPointerException` when an
  earlier count went past its maximum, as a pattern such as `a[$n]` can make it; the port
  counts again (157; the tests are in `NotPortedYetMembersTests`).

Java behaviour kept, because results depend on it (`OmReferenceTests` checks it against the
Java):

- `NoNamespaceName.getFingerprint()` with no name code is `-1 & FP_MASK`, so 1048575, not -1.
- Node names compare by fingerprint when both have one, even if the fingerprints come from
  different name pools.
- `FingerprintedQName.identityHashCode()` is always 0.
- `NamespaceMap.putAll` and `applyDifferences` return a plain `NamespaceMap` even for delta
  maps; `put` of an undeclaration for a prefix a map hasn't got stores it, even in a plain
  `NamespaceMap`.
- `PrefixPool` counts a prefix it refuses (past 2,046) before refusing it.

### `net.sf.saxon.om`: sequences and iterators

Ported: `Sequence` (`ISequence`), `GroundedValue` (`IGroundedValue`), `Item` (`IItem`),
`SequenceIterator` (`ISequenceIterator`), `FocusIterator` (`IFocusIterator`),
`FocusTrackingIterator`, `AtomizedValueIterator` (`IAtomizedValueIterator`),
`IteratorWrapper`, `LazySequence`, `MemoSequence`, `ZeroOrOne`, `One`, `ZeroOrMore`,
`OneOrMore`, `AtomicArray` and the iterator parts of `SequenceTool`. With them:
`tree.iter`'s `LookaheadIterator`, `GroundedIterator`, `ReversibleIterator` and
`AtomicIterator` (as interfaces with an `I`), `EmptyIterator`, `EmptyAtomicIterator`,
`SingletonIterator`, `SingleAtomicIterator`, `ListIterator`, `ArrayIterator`,
`ConcatenatingIterator`, `PrependIterator`, `TwoItemIterator`, `LookaheadIteratorImpl`,
`ManualIterator`, `RangeIterator`, `AtomizingIterator` and `UntypedAtomizingIterator`;
`expr`'s `LastPositionFinder` (`ILastPositionFinder`), `AscendingRangeIterator`,
`DescendingRangeIterator` and `BigRangeIterator`, and `ExpressionTool`'s effective boolean
value; `value`'s `SequenceExtent` and `IntegerRange`, and the iterator parts of
`EmptySequence`, `AtomicValue` and `StringValue`; `ma.zeno`'s `ZenoChain`,
`ZenoChainIterator` and `ZenoSequence`; `str.CodepointIterator`; and `functions.Reverse`'s
`reverseIterator` with `ReverseListIterator`.

Shape (idiomatic .NET, same behaviour):

- **The iterator protocol is Saxon's.** `ISequenceIterator.Next()` returns each item, then
  null, as the Java's `next()` does, rather than .NET's `MoveNext()` and `Current`. Saxon's
  evaluator decides how to work by asking an iterator what else it is: whether it knows its
  length (`ILastPositionFinder`), can look ahead (`ILookaheadIterator`), holds its sequence in
  memory (`IGroundedIterator`) or can run backwards (`IReversibleIterator`). An
  `IEnumerator<T>` can't say any of that, so mapping to it would lose the optimizations that
  depend on it. Saxonica's .NET build keeps `next()` too.
- **.NET code reads sequences with `foreach` and LINQ** through two extension methods (new in
  the port, in `SequenceTool`): `iterator.AsEnumerable()`, lazy, once, closing the iterator
  if the loop stops early; and `groundedValue.Items()` (Java `asIterable()`), as often as
  wanted.
- **`close()` is `Dispose()`**, so `using` closes an iterator. Closing matters only when
  reading stops before the end. Classes that aren't sealed call `GC.SuppressFinalize` in
  `Dispose`, as the analyzers ask.
- **No `UncheckedXPathException`.** The Java's `next()` can't throw a checked exception, so it
  wraps `XPathException` in an unchecked one; .NET has no checked exceptions, so iterators
  throw the `XPathException` itself, with its error code, and code that unwraps it in the Java
  just lets it through.
- Java getters that only report state are properties (`SupportsGetLength`, `SupportsHasNext`,
  `HasNext`, `IsActuallyGrounded`, `Current`, `Position`); those that may read or compute a
  sequence stay methods (`GetLength()`, `GetResidue()`, `Materialize()`,
  `GetReverseIterator()`). `ManualIterator.setPosition` is the `Position` setter.
- Default interface methods (none on .NET Framework) are written out in each class:
  `Sequence.materialize()` and `makeRepeatable()`, `GroundedValue.concatenate()` (with the
  shared code in `GroundedValueDefaults`) and `GroundedIterator.materialize()` (as
  `SequenceExtent.From(this).Reduce()` where a class has nothing better).
- Covariant returns (none on .NET Framework) are `new` members plus explicit interface
  implementations, as for `IAtomicSequence`: `IAtomicIterator.Next()` returns an
  `AtomicValue`, `AtomicValue.Iterate()` a `SingleAtomicIterator`, and the range iterators'
  `Next()` an `IntegerValue`.
- Nested and generic classes: `ListIterator.Of<T>`, `ListIterator.OfAtomic`,
  `ArrayIterator.Of<T>` and `SequenceExtent.Of<T>` are `ListIterator<T>`,
  `AtomicListIterator<T>`, `ArrayIterator<T>` and `SequenceExtent<T>` (the abstract
  `ArrayIterator` and `SequenceExtent` stay, because other code tests for them; the abstract
  `ListIterator` adds nothing, so it's gone). `MemoSequence.ProgressiveIterator` and
  `ZenoSequence.ZenoSequenceIterator` are top-level `ProgressiveIterator` and
  `ZenoSequenceIterator`. Static members of generic Java classes are in non-generic static
  classes of the same name: `ZeroOrOne.Empty<T>()`, `ZeroOrMore.FromSequenceIterator<T>()`,
  `OneOrMore.MakeOneOrMore()`, and `One.OfBoolean`, `OfString`, `OfInteger` and `OfDouble`
  (Java `One.bool`, `string`, `integer` and `dbl`, which name types in C#).
- Lists are `IReadOnlyList<T>`, held without copying as in the Java. Java's `List.subList()`
  views (used for residues and subsequences without copying) are `ReadOnlyListSlice<T>`
  (internal, new in the port), since .NET has no list views.
- `ItemConsumer` and `Action` (Java functional interfaces that may throw `XPathException`)
  are `Action<IItem>` and `Action`; `ManualIterator`'s `Supplier<Integer>` is `Func<int>`;
  `IteratorWrapper` and `CodepointIterator` take .NET enumerators.
- `ZenoChain`'s `size()` and `get(n)` are `Count` and an indexer; its index errors are
  `ArgumentOutOfRangeException`. `ZenoChainIterator` is an `IEnumerator<T>` that also has the
  Java's `HasNext` and `Next()`.
- `MemoSequence` and `LazySequence` lock a private object where the Java is `synchronized`.
- Effective boolean values test `Genre.XNode` where the Java tests for a `NodeInfo` (every
  `NodeInfo` is an XNode).
- `ZenoSequenceIterator.SupportsHasNext` is true, as in the Java (Saxonica's .NET build says
  false).
- CA1716 (`Next` and `Step` are VB keywords) and CA1711 (`LookaheadIteratorImpl`'s suffix)
  are suppressed for these names, to keep the Java's.

`GroundedValue.containsNode`, like `asIterable`, is an extension method on `IGroundedValue`
(`GroundedValueDefaults.ContainsNode`). Item labels (XDM 4.0, `Item.getLabel` and `Type.unlabelItem`)
are ported as the Java has them: Saxon-HE never makes a labelled item, so every `Label` is null.
Not ported: `Item.isStreamed` (streaming
isn't in Saxon-HE), `NodeWrappingAxisIterator` (the Java XML library adapters) and
`SequenceIteratorOverJavaIterator`.

Java bugs not kept (each has a test in `SequenceTests`, and each was checked against the Java
reference build; details in [SAXON-BUGS.md](SAXON-BUGS.md)):

- `ZeroOrMore.subsequence` throws when the length goes past the end (even
  `Integer.MAX_VALUE`, for "the rest") or is negative.
- `SequenceExtent.Of.subsequence` throws for a negative length.
- `AtomicArray.subsequence` throws for a start past the end, a negative length, or a length
  that overflows when added to the start.
- `IntegerRange` with a step other than 1: the constructor doesn't move the end back to the
  last integer, its `Iterable` ignores the step (and gives nothing going down), and
  `subsequence` ignores the step.
- `AscendingRangeIterator` and `DescendingRangeIterator`: `getResidue` includes the integer
  last read, and `getLength` ignores the step. `DescendingRangeIterator.getReverseIterator`
  is empty.
- `BigRangeIterator.getResidue` calls itself until the stack overflows.
- `ArrayIterator.Of.getResidue` counts the start of a slice twice, and throws after the end.
- `ListIterator.Of.current` throws before the first item and keeps the last item after the
  end; the port gives null for both, as `FocusIterator` says.

Java behaviour kept, because results or other code may depend on it (`SequenceReferenceTests`
checks it against the Java):

- `SingletonIterator.position()` is 2 after the end, `ListIterator`'s stays at the number of
  items, and `ArrayIterator`'s is one more than that (`FocusIterator` prefers -1 but allows it).
- `ManualIterator.next()` always returns null; `hasNext()` compares the position with the
  length.
- `ZeroOrMore.toString()` of an empty sequence is ")".
- `GroundedIterator.materialize()`'s default, used by `TwoItemIterator` and
  `BigRangeIterator`, gives only the items not yet read.
- `ExpressionTool.effectiveBooleanValue` of a single item makes an external object an error,
  while that of a sequence (read from an iterator) allows a single external object.

### `net.sf.saxon.om`: nodes and axes

Ported: `GNode` (`IGNode`, the generalized node that XPath 4.0's JNodes share), `NodeInfo`
(`INodeInfo`), `TreeInfo` (`ITreeInfo`) and `GenericTreeInfo`, `AxisInfo`, `NameOfNode`,
`AbsolutePath` (with its `PathElement`), `CopyOptions` and `Durability`. With them, the parts
of other packages they need: the node tests, which Saxon 13 keeps in `type.gnode`
(`GNodeType`, `XNodeType`, `AnyGNodeType`, `AnyXNodeType`, `NodeKindType`, `NamedXNodeType`,
`DocumentNodeType`) and `pattern` (`NodePredicate`, `NodeTest`, `NamedXNodePredicate`,
`AnyGNode`, `PortableNamedXNodeType`, `UnionQNameTest`, and `pattern.qname`'s `QNameTest`,
`AnyQNameTest`, `NoQNameTest`, `LocalQNameTest`, `NamespaceQNameTest`, `SpecificQNameTest`
and `PortableQNameTest`); `tree.util.Navigator` (the axis iterators every tree model can
build from parent and children, document order, paths and simple numbering) and
`DocumentNumberAllocator`; `tree.NamespaceNode`; `tree.util.Orphan` (a parentless node, which
`deep-equal()` makes; its `MutableNodeInfo` side comes with the mutable trees); `tree.wrapper.SiblingCountingNode`;
`tree.iter.IncrementalIterator`; `type`'s `AnyType`, `Untyped` (their schema-type side, and
`ComplexType` as `IComplexType` and `OpenContentVariety`, apart from the content-model
questions that take a schema, such as `getElementParticleType`, which Saxon-HE never asks
and the port has no `Schema` type for),
`Affinity` and the schema-type part of `TypeHierarchy` (`Subsumption`); and the node cases
of `trans.Err.depict`. `Configuration` is started as a partial class with only what nodes
need (the name pool, document numbers, `isStreamedNode`). Of `ma.jnode`, only the types
`JNodeType` and `AnyJNodeType` (`jnode()`), without `getCoercionPlan`: JNodes themselves
aren't ported, but the type hierarchy needs `jnode()`, because the child axis from a
`gnode()` delivers `(element()|text()|comment()|processing-instruction()|jnode())`, which
`gnode()` subsumes, as in the Java. `AnyJNodeType` matches a node that isn't an XML node.

Shape (idiomatic .NET, same behaviour):

- Default interface methods (none on .NET Framework) are in static classes that
  implementations call: `GNodeDefaults` (`GNode`'s axes and `generateId`),
  `NodeInfoDefaults` (`NodeInfo`'s) and `ItemDefaults` (`Item`'s). A tree model calls them
  for what it doesn't do better, as the Java's tree models inherit them.
- Getters are properties (`getNodeKind()` → `NodeKind`, `getDisplayName()` → `DisplayName`,
  `getTreeInfo()` → `TreeInfo`), and `setSystemId` is `SystemId`'s setter. `AxisInfo`'s
  constants are PascalCase, and its tables are read-only lists.
- `children()`, which returns a Java `Iterable`, returns an `IEnumerable<INodeInfo>`.
- A node predicate and a name test are interfaces (`INodePredicate`, `IQNameTest`), with the
  singletons as `Instance` properties.
- Two objects for the same node are `Equals`, with a matching `GetHashCode`, as the Java's
  `equals` and `hashCode`; `isSameNodeInfo`, which just calls `equals`, isn't ported.
- `Navigator`'s filtering iterators close the iterator they filter when they're disposed
  (the Java's don't).
- `UnionQNameTest` keeps its tests in the order given as well as in a set, so its
  `ToString` and export are the same on every run (the Java's `HashSet` order depends on hash
  codes).
- `AnySimpleType.BaseType` is now `AnyType`, as in the Java (it was null until `AnyType` was
  ported).
- Axis 17, `PRECEDING_OR_ANCESTOR`, is Saxon's internal axis for patterns: as in the Java,
  it has a name but isn't in the tables of principal node kinds and isn't found by
  `GetAxisNumber`.

The Java's `NodeInfo` is also an `ActiveSource`. `INodeInfo` is public and `IActiveSource`
internal, so `deliver` and `asActiveSource` are `NodeInfoDefaults.Deliver` and
`AsActiveSource` (a `NodeSource`), which `Sender` sends. Not ported: the
schema-aware parts of `NamedXNodeType` (list types, simple content, anonymous types: Saxon-HE
has no schema processor, so only built-in types reach them).

Port bug fixed: `BuiltInAtomicType.EQName` used the static `Name` (the type xs:Name) instead
of the type's own name, so every built-in type said `Q{…XMLSchema}Name`.

Java bugs not kept (each has a test in `NodeTests`, and each was checked against the Java
reference build; details in [SAXON-BUGS.md](SAXON-BUGS.md)):

- `NamedXNodeType.explainMismatch` and `DocumentNodeType.explainMismatch` cast the item to a
  node, so explaining why a string isn't an `element(a)` throws `ClassCastException`, and a
  query that passes one stops with that instead of the error XPTY0004. The port says "The
  supplied value is an atomic value", as `element()` does.
- `Navigator.getPath` writes `namespace::*[not(local-name()]` for a default namespace node,
  missing a parenthesis; the port writes `namespace::*[not(local-name())]`.
- `PortableNamedXNodeType.getBasicAlphaCode` gives "NA" (attribute) for every node kind but
  elements; the port gives "NP" and "NN" for processing instructions and namespaces, as
  `NamedXNodeType` does.

Java behaviour kept, because results depend on it (`NodeReferenceTests` checks it against the
Java, on a simple tree model of its own that leaves every axis to the defaults, and the Java
program checks Saxon's tiny tree gives the same answers):

- `NoQNameTest` has no `toString` of its own (the Java prints an identity hash); the port's
  prints its class name, and the reference checks skip it.
- `UType.toString` lists primitive types in an order that changes from run to run in the Java
  (a `HashSet`); the reference checks sort them.

### `net.sf.saxon.expr`, `expr.parser` and `sxpath`: the core of XPath

Ported: the tokenizer (`Tokenizer`, `Token`), the XPath parser (`XPathParser`) for XPath 3.1
except the constructs listed below, the expression classes it builds (literals, variables,
the context item and root, axis steps and paths, filters, `for`, `let`, `some` and `every`,
`if`, ranges, arithmetic, `and` and `or`, value, general and node comparisons, unions,
intersections and differences, casts, `instance of`, `treat as` and `castable as` with the
sequence types they take, and the checkers and converters that type checking
adds: atomizers, cardinality, item and homogeneity checkers, untyped and atomic converters,
document sorters), `Expression`, `Operand` and the elaborators that turn a tree into
evaluators (`expr.elab`), the static and dynamic contexts (`StaticContext` as
`IStaticContext`, `RetainedStaticContext`, `XPathContextMajor` and `Minor`, `StackFrame`,
`SlotManager`), `TypeChecker`, `ExpressionVisitor`, the comparers of `expr.sort` that
comparisons, document order and sorting need (with `AtomicSortComparer`,
`DecimalSortComparer` and `DoubleSortComparer`), the coercion plans of `type.coercion`, `SequenceType`,
the closures of `value`, function items (inline functions with their closures over outer
variables, named function references `f#N`, dynamic calls, partial application with `?`,
arrows `=>`, function types `function(*)` and `function(T) as U` with their subsumption and
coercion: `UserFunction`, `UserFunctionParameter`, a minimal `Actor`, `DynamicFunctionCall`,
`PlaceHolder`, and `functions.hof`'s `FunctionLiteral`, `DynamicPartialApply`,
`CurriedFunction`, `CoercedFunction`, `UserFunctionReference`, `AtomicConstructorFunction`),
and `sxpath`'s `XPathEvaluator`, `XPathExpression`,
`IndependentContext`, `AbstractStaticContext`, `XPathVariable` and `XPathDynamicContext`.
`Configuration` gains the licensing check, the default collation and `isCompatible`;
`Controller` is started with what evaluation needs.

The optimizer: `Optimizer` (Saxon-HE's, whose index, key, switch and common-subexpression
hooks do nothing), `LoopLifter`, and the rewrites of `let` (inlining and removing variables),
`for` (`where` promotion, `for $x in E return $x`, single-item `for` to `let`), paths
(predicate promotion, sorting), unions, intersections and differences on one axis
(`CombinedNodeTest`, `SingletonIntersectExpression`), filters (subscripts with
`SubscriptExpression` and `FirstItemExpression`, early evaluation, the item type of
`[. instance of T]`, `boolean()` around a non-numeric predicate, `[last()]` as
`[empty(following-sibling::X)]` or `LastItemExpression`, `position()` filters as
`subsequence()` or `remove()`, splitting `[a and b]` when one side is positional, merging
filters in `|`, `intersect` and `except`), `X = (M to N)` (`IntegerRangeTest`), `X < Y` as
`min(X) lt max(Y)`, `position() = last()` (`IsLastExpression`), quantifiers as `exists()` or
`empty()`, effective boolean values (`BooleanFn.rewriteEffectiveBooleanValue`), negation with
`fn:not` (de Morgan), casts of `string()`, document sorting (`DocumentSorter.optimize`: a sort
made only when a condition holds, `ConditionalSorter`, and `head(A)!docOrder(B)`), and
`axis::*[local-name() = 'x']` as `axis::*:x`. `CompareToIntegerConstant` and
`CompareToStringConstant` (comparisons with a constant, which only Saxon-EE's optimizer makes
from source; Saxon-HE meets them in exported packages) are ported with their elaborators, as
are the elaborators' `EagerPushEvaluator` (an expression that can only be pushed, evaluated
eagerly) and `SharedAppendEvaluator` (a recursive function's `($a, $b)` argument appended to
one shared `ZenoSequence`).

Shape (idiomatic .NET, same behaviour):

- The parser and expressions keep the Java's method names as .NET names (`typeCheck` →
  `TypeCheck`, `getItemType()` → `ItemType`), and the tokenizer's token numbers are the
  `Token` constants. `XPathException`'s chained `with…` methods are kept as `With…`.
- XPath 4.0 needs Saxon-PE: `Configuration.CheckLicensedFeature` always throws a
  `LicenseException`, as Saxon-HE's does, so the parser's 4.0 branches aren't ported.
- `XPathEvaluator` runs the optimizer and loop lifting as the Java does, by the
  configuration's optimizer options. `Configuration.TraceOptimizerDecisions` stands in for the Java's
  `Feature.TRACE_OPTIMIZER_DECISIONS`, and the optimizer logs to `Configuration.Logger` (a `Lib.Logger`).
- The root expression's item type has no JNodes (they aren't ported), so a path from `/` with
  a node context needs no `treat as node()` check where the Java adds one.
- `BuiltInType` registers `xs:numeric`, `xs:error` and the built-in list types with the
  built-in atomic types (the Java registers `xs:numeric` when `NumericType` is first used).
  `xs:anyType` and `xs:untyped` are registered too, so `element(N, xs:untyped)` and
  `attribute(N, xs:anyType)` work as in the Java.
- Map and array item types throw `NotSupportedException` until those are ported.
- Without an error reporter yet, `AbstractStaticContext`'s warnings go to a `WarningHandler`
  delegate, which writes to `Console.Error` by default.
- `DocumentOrderIterator` sorts with `NodeRunSort` (new in the port), not `List.Sort`: the
  Java's `List.sort` merges the runs already in order in its input, which is what a path
  gives before it is sorted (one run for each context node, often overlapping), and .NET's
  introsort doesn't. `NodeRunSort` finds the runs, merges them in pairs and drops a node it
  meets twice as it goes, searching ahead when one run keeps winning. The result is the
  same: the distinct nodes in document order. (`xpath-axes`, whose sorts take about six
  million nodes, went from 2.6 to 1.7 times the Java's time: bench/results/2026-12-14-sort.md.)

- Function items: `IFunctionItem` is Java's `FunctionItem` interface; `AbstractFunction`
  implements it. XSLT's parts of user functions (components, visibility, streamability,
  `xsl:function` attributes) aren't ported
  here; memo functions come with the stylesheet compiler. `DynamicFunctionCall`'s rewrite of a call on a map or array to `map:get` or
  `array:get` comes with maps and arrays.
- `XPathEvaluator` builds the executable's run-time function library (for `function-lookup()`)
  as the Java does, without the integrated and extension function libraries, which aren't
  ported; `RetainedStaticContext.Reinstate` doesn't copy the imported schema, which isn't
  ported either.


Checked against the Java: `XPathReferenceTests` evaluates each expression of
`XPathReference.inputs.txt` (with variables and documents) and compares its result, or its
error code and message, with what Saxon's Java XPath API gives (`tools/reference/XPathReference.java`),
both by iterating and by evaluating. A `plan` line compares the optimized expression tree
(its `ToString()`) with the Java's instead, so the optimizer's rewrites are checked too.

Java behaviour kept, though it looks odd:

- `XPathParser.findOuterXPathRangeVariable` and `bindParametersInNestedFunctions` look for an
  outer variable among the variables a nested inline function already uses with
  `p < outerVariablesUsed.size() - 1`, so they never look at the last one; it is captured
  again as a new implicit parameter, which gives the same result.
- `InstanceOfExpression`'s operand role is always "inspect": the Java picks "absorb" for a
  document-node test, but the base constructor reads the role before the field is set.
- `CastableExpression` never folds a literal at compile time (`'12' castable as xs:integer`
  stays an expression), because the Java's `preEvaluate` reads a converter that is never set.

Port bug fixed: `VariableReference.RefineVariableType` passed the old constant value instead
of the new one, so `let $x := 1 return $x + 1` wasn't folded as the Java folds it.
`Atomizer` left out the Java's check that an operand which may be an array (any function
item may be) can atomize to several values, so `exists(data(abs#1))` was folded to `true`
where the Java raises FOTY0013 (`QueryReferenceTests`; QT3's `hof-906`).

Java bugs not kept (each has a test in `XPathTests`, and each was checked against the Java
reference build; details in [SAXON-BUGS.md](SAXON-BUGS.md)):

- `SubsequenceIterator.getLength` counts the positions before 1 when it's made with a minimum
  below 1 (it keeps the unclamped minimum); the port clamps it for the length too. Nothing in
  Saxon makes one: `fn:subsequence` and the positional filters clamp the minimum first, so
  their results are right either way.
- `SlashExpression.getCost` and `FilterExpression.getCost` take `Math.max` with the maximum
  cost, so every path and filter costs at least 1E9; the port takes `Math.Min`, as the other
  expressions do.
- `RangeExpression.makeConstantRange` makes a constant range too big for a `long` empty when
  it starts at 0; the port gives XPDY0130, as for the same range at run time.
- `XPathParser.makeNestedLocation` reports a syntax error in a standalone expression two
  lines early, with a column counted from 0; the port gives the line and column from 1 (the
  error reporter's message still gives the Java's column, which adds 1 to a nested one).
- `ListCastableFunction.call` takes the first item of its argument as an atomic value, so
  `$node castable as xs:NMTOKENS` fails with a `ClassCastException`; the port atomizes the
  argument, as `UnionCastableFunction` does.
- `CompareToIntegerConstant`'s elaborator compares a double or float with `Double.compare`,
  so `-0.0 eq 0` is false (its `effectiveBooleanValue` says true); the port compares as
  `DoubleValue.compareTo(long)` does, so -0.0 equals 0 (test in `OptimizationTests`).

### `net.sf.saxon.functions`: function calls and the built-in functions

Ported: the machinery of static function calls (`FunctionCall`, `StaticFunctionCall`,
`SystemFunctionCall`, `SystemFunction` and its arity and scalar bases, `FunctionLibrary` as
`IFunctionLibrary`, `FunctionLibraryList`, `BuiltInFunctionSet` and its entries, the
collating bases `CollatingFunctionFree` and `CollatingFunctionFixed`, `FoldingFunction`); the
function sets `XPath20FunctionSet`, `XPath30FunctionSet`, `XPath31FunctionSet`,
`Xslt30FunctionSet`, `MathFunctionSet`, `VendorFunctionSetHE` and `ExsltCommonFunctionSet`
(`exsl:node-set`, `exsl:object-type`); `ConstructorFunctionLibrary`
(a constructor function is a cast); and the functions themselves: booleans, sequences
(`count`, `exists`, `empty`, `reverse`, `head`, `tail`, `subsequence`, `insert-before`,
`remove`, `index-of`, `distinct-values`, the cardinality checks), aggregates (`sum`, `avg`,
`min`, `max`), numbers, strings (with regular expressions: `matches`, `replace`, `tokenize`,
`analyze-string`), URIs, dates and times and their
components, QNames, nodes (`name`, `local-name`, `root`, `lang`, `id`, `innermost`, …), the
context and static-context functions, `error`, `math:`, and the higher-order functions
(`for-each`, `filter`, `fold-left`, `fold-right`, `for-each-pair`, `function-lookup`,
`function-name`, `function-arity`, `apply`, `random-number-generator`), `sort` (`hof.Sort`, with the stable sort of
`SortBy` that `array:sort` shares; `SortBy` is XPath 4.0's `sort-by`, which Saxon-HE doesn't
register for 3.1), `format-number` (with `trans.DecimalSymbols` and `DecimalFormatManager`,
which the static context, `PackageData` and `RetainedStaticContext` carry as in the Java; an
XPath API user declares decimal formats on `IndependentContext.DecimalFormatManager`),
`format-integer` (with the numberers of `expr.number`), `format-date`, `format-time` and
`format-dateTime` (`FormatDate`), `parse-ietf-date` (`ParseIetfDate`, which tokenizes UTF-16
characters with Java's `String.trim`, `Character.isLetter` and `isDigit`), `parse-json`, `json-doc`, `json-to-xml` and `xml-to-json` (`ma.json`, below),
`unparsed-text`, `unparsed-text-lines` and `unparsed-text-available` (with the resource
resolvers, below), `parse-xml` and `parse-xml-fragment`, `resolve-uri`
(`ResolveUri`, with `JavaUri`, below), `trace` (`Trace`),
`environment-variable` and `available-environment-variables`, and
`deep-equal` (`DeepEqual20`, which calls
`DeepEqual` with the XPath 3.1 rules; `DeepEqual` also has XPath 4.0's options, and
`FunctionItem.deepEqual40` compares maps, arrays and function items). The parser binds a call through the
static context's function library (`fn:`, then `math:` and `saxon:`, then constructors), uses
`concat#2` for `||` and `reverse()` around reverse-axis steps, as the Java does.

Every built-in function of Saxon-HE's XPath 3.1, XSLT 3.0 and `saxon:` sets is ported (the
last, `fn:collection` and `fn:uri-collection`, came with collections, below).

Shape (idiomatic .NET, same behaviour):

- With `Feature.TraceExternalFunctions` (`-TJ`), `FunctionLibraryList.Bind` logs its search as
  the Java does, but each "Trying" line names the library's .NET type
  (`Sagain.Query.XQueryFunctionLibrary`) where the Java names its Java class.
- A `SystemFunction` is a function item (`AbstractFunction`), so `count#1` is the function
  itself, as in the Java. The context-dependent functions (`ContextAccessorFunction`, and
  `lang`, `id` and their kin, which implement `IContextAccessorFunction`) bind the dynamic
  context with `BindContext` when they are made into function items.
- `fn:for-each-pair` maps pairs of items held in arrays: the Java wraps each pair in an
  `ObjectValue` item for a `MappingIterator`.
- `fn:analyze-string()` builds its result with a `TinyBuilder`, giving it the events the
  Java's `ComplexContentOutputter` would pass on: the same tree. The
  regex functions (`RegexFunction` and its subclasses) are otherwise as in the Java, compiling
  the expression once when the pattern and flags are literals.
- `fn:trace` writes to `Controller.TraceFunctionDestination`, a `Lib.Logger` that starts as the
  configuration's `Logger` (a `StandardLogger` on standard error); setting it to null silences
  it, as in the Java. With a trace listener, it also tells the listener (`ITraceable`), as in
  the Java. An external object is shown with its .NET type's full name, where the Java shows
  its Java class name.
  `Logger`'s methods are `LogInfo`, `LogWarning`, `LogError` and `LogDisaster` (the Java's
  `info`, `warning`, `error`, `disaster`), and `StandardLogger` writes to a `TextWriter`.
- `environment-variable` and `available-environment-variables` ask
  `Configuration.EnvironmentVariableResolver` (by default `StandardEnvironmentVariableResolver`,
  reading `Environment.GetEnvironmentVariables`) and return nothing unless
  `Configuration.AllowExternalFunctions` is true (the default), as the Java's
  `Feature.ALLOW_EXTERNAL_FUNCTIONS` does. `available-environment-variables` is never
  evaluated at compile time, as in the Java.
- `parse-xml()` parses with `Configuration.BuildDocumentTree`, so (as for every document) its
  DTD, external DTD and external entities are read, as the Java's parser reads them, through
  the resource resolvers (only `file:` URIs by default: [SECURITY.md](SECURITY.md)); and the
  parser's error messages are .NET's. As in SaxonCS it parses with a pull
  parser (the Java's `parseXmlPull`), so every error is FODC0006. Whitespace in element-only
  content isn't stripped: the Java's `IgnorableSpaceStrippingRule` depends on a DTD's element
  declarations, which `XmlReader` doesn't report without validating.
- `parse-xml-fragment()` uses .NET's fragment parsing, as SaxonCS does: the text declaration
  is checked and taken off, and the rest is read with `ConformanceLevel.Fragment` and no DTD.
  The Java parses a skeleton document that refers to the fragment as an external entity, with
  up to three parsers in turn. XPath 4.0's options maps and binary input aren't ported for
  either function.
- `resolve-uri()` parses and resolves with `JavaUri` (a port of what Saxon uses of
  `java.net.URI`), so its results and messages are the Java's, including Java's RFC 2396
  quirks (`..` segments above the root are kept, an authority that isn't a valid server such
  as `a_b.com` has no host). A `jar:` or `file:////` base, which the Java resolves with
  `java.net.URL` and its protocol handlers, throws `NotSupportedException`.
  `ResolveUri.MakeAbsolute` with no base and a relative URI resolves it against the current
  directory, as the Java does (`tryToExpand`); `resolve-uri` itself never gets there.
- A function disabled with `Configuration.DisableFunction` isn't found by `function-lookup()`
  or `function-available()`, and a static call or named reference to it is XPST0017, as in
  the Java.
- Import from SEF files (`importAttributes`) is ported, for loading exported packages (see
  "Loading exported packages" below); streaming (`getStreamerName`) isn't. Export
  (`exportAttributes`) is, for `explain` (see "Explain").
- `math:` uses `System.Math`, which may differ from `java.lang.Math` in the last bit for some
  arguments (Java allows its own `Math` that much latitude too). `normalize-unicode()` uses
  `JavaNormalizer`, which has the JDK's Unicode data (see "`java.text`: Java's collator and
  normalizer"). `encode-for-uri()` and
  `iri-to-uri()` encode with `Encoding.UTF8`.
- `upper-case()` and `lower-case()` don't port the Java's `elaborateForString`, which uses
  Java's locale-sensitive `String.toUpperCase()`; as in Saxonica's .NET build, it goes through
  the code-point mapping the other paths use.
- `Configuration.DefaultLanguage` (for `default-language()`) is the current culture's
  two-letter language, as the Java takes the JVM's default locale. `static-base-uri()` is
  always the base URI at compile time: relocatable packages come with XSLT.
- `sort()` and `array:sort()` sort with a stable sort of the port's own (`SortBy`), as the
  Java's `List.sort` (TimSort) is stable and .NET's `List.Sort` isn't. For fewer than 32
  items it makes TimSort's comparisons in TimSort's order (the run at the start, then binary
  insertion), so values that can't be compared fail with the Java's message; longer inputs
  are merge-sorted, which gives the same order whenever the comparisons are consistent.
- `deep-equal()`: the Java's `SaxonDeepEqual` (Saxon's own flags-driven deep equality, and
  the `deepEquals` method of function items that goes with it) isn't ported: only the DOM
  wrapper uses it. Nor are XPath 4.0's JNodes. The
  `debug` option's explanations are reported as warnings to the dynamic context's error
  reporter, as in the Java.
- `format-number` ports the Java's own `adjustToDecimal` and `SubPicture`, not the
  replacements its `@CSharpReplaceBody` annotations name for Saxonica's .NET build, so doubles
  are formatted as the Java formats them. `DecimalSymbols.Property` is the top-level enum
  `DecimalProperty`, as a nested type named `Property` clashes with a keyword in other .NET
  languages. `DecimalSymbols.export` (only for packages exported as SEF files, Saxon-EE) isn't ported.
- `format-integer` tests a picture's characters with `Categories` (the Unicode categories the
  regular expressions use), where the Java asks `Character.getType`; both follow the Unicode
  database, though their versions can differ. It matches XPath 4.0's radix pictures with a
  .NET regular expression instead of Java's `String.matches`.
- `FormatDate` tests a timezone picture's digits with `Categories` (`\p{Nd}`), where the Java
  asks `Character.getType`. Java's `TimeZone.getTimeZone(place)` is
  `NamedTimeZone.GetNamedTimeZone`, falling back to UTC for a name it doesn't know, as the
  Java's does. `Configuration.DefaultCountry` is the current culture's region, or "US" for
  the invariant culture, as the JVM takes en-US when the platform names no locale.

Java behaviour kept, though it looks odd:

- `||` always makes `concat#2` calls: the Java extends an existing `concat()` only if it is
  the XPath 4.0 `Concat`, which Saxon-HE never makes.
- `XPathParser.reportMissingFunction` takes Saxon-HE's default of allowing external
  functions, so its messages suggest a similar namespace or wrong arity, as the Java's do.

Checked against the Java: the "Functions" and "Function calls in compiled expressions"
sections of `XPathReference.inputs.txt`, which call every ported function (with empty, wrong,
and edge-case arguments) and print the optimized trees of the rewrites above.

Java bugs not kept (each has a test in `XPathTests` or `DeepEqualTests`, and was checked against the Java
reference build where it can be reached; details in [SAXON-BUGS.md](SAXON-BUGS.md)):

- `Subsequence_3` casts the last position to an `int` without checking it fits, so
  `subsequence($s, 2, 2147483647)` is empty; the port stops at `int.MaxValue`.
- `SubstringBefore`'s `elaborateForString`, which XSLT and XQuery use for attribute values,
  gives the first argument when the second is empty; the port gives a zero-length string.
- `CollatingFunctionFree.call` copies one argument too many after a collation argument that
  isn't last; unreachable in Saxon-HE, where the collation is always last; the port copies
  the right number.
- `DeepEqual.deepEqual` names the first attribute twice in the reason it gives when two
  attributes' names differ; the port names both.
- `DecimalSymbols.setDualProperty` (under `net.sf.saxon.trans`) checks the language level against 4 instead of 40, so
  XQuery 3.1 and XSLT 3.0 accept XPath 4.0's `marker:rendition` values for the separators,
  percent and per-mille; the port allows them from 4.0 only.
- `DeepEqual.hash` and `nodeHashCode`, which group items for XPath 4.0's unordered
  comparisons, give different hash codes to some items that are deep-equal (under a
  collation, a normalization form or the implicit timezone), so the comparison misses them;
  the port's hash codes leave out what the options can make equal.
- `FormatInteger`'s formatters pass the numberer `num.abs().longValue()`, so an integer
  beyond a `long` is formatted from its low 64 bits; the port keeps all its digits (test in
  `FormatIntegerTests`).
- `FormatInteger.makeOptimizedFunctionCall` casts a literal language to `StringLiteral`, so
  `format-integer(12, 'w', ())` throws `ClassCastException`; the port uses the default
  language (test in `FormatIntegerTests`).
- `FormatDate.formatTimeZone` passes the picture to `getNamedTimeZone` without the width it
  reads there, so `[ZN,6]` never gives the IANA name; the port passes the width (test in
  `FormatDateTests`).
- `FormatDate.formatNumber` gives an empty string for `N`, `n` or `Nn` on a component with no
  names, such as `[DN]`, where it means to fall back to digits; the port gives the digits
  (test in `FormatDateTests`).
- `FormatDate.formatTimeZone` throws `IndexOutOfBoundsException` for `[Zt]` when the
  timezone isn't zero; the port gives the default, "00:00" (test in `FormatDateTests`).
- `ApplyFn.makeOptimizedFunctionCall` rewrites `apply($map, [...])` and `apply($array, [...])`
  as `map:get` or `array:get` on the constructor's first member however many it has, so extra
  arguments are dropped instead of raising FOAP0001; the port rewrites only a constructor of
  one member.
- `ResolveURI.resolve` escapes the spaces in the relative URI before it checks whether it's
  absolute, and returns the escaped form, so `resolve-uri('http://x/a b')` gives
  `http://x/a%20b`, where nothing is to be percent-encoded; the port returns the URI as it
  was given.
- `CopyOfFn.call` takes the context item as its input with no check, and `copy-of#0` isn't
  registered as a context item accessor, so a dynamic call of `copy-of#0` with no context item
  fails with a `NullPointerException`; the port raises XPDY0002 (132; the test is in
  `PortGapTests`).
- `StaticBaseUri.makeFunctionCall` makes an `AnyURIValue` of the static base URI with no test
  for an absent one, so with no static base URI (an s9api `XQueryCompiler` with no base URI)
  compiling `static-base-uri()` fails with a `NullPointerException`; the port gives the empty
  sequence (134; the test is in `PortGapTests`).

### `net.sf.saxon.lib` and `resource`: resources, and the unparsed-text functions

Ported: `ResourceRequest`, `AugmentedSource` with `event.FilterFactory`, `ResourceResolver` as `IResourceResolver`, `DirectResourceResolver`,
`EntityResolverWrappingResourceResolver` (as an `XmlResolver`),
`UnparsedTextURIResolver` as `IUnparsedTextUriResolver`, `StandardUnparsedTextResolver`,
`resource.ResourceLoader` (opening a URI, and readers in an encoding), `resource.EncodingDetector`;
`Configuration.ResourceResolver` and `UnparsedTextUriResolver`, and
`Controller.UnparsedTextUriResolver`; and the functions `UnparsedTextFunction`, `UnparsedText`,
`UnparsedTextLines` (with `tree.iter.TextLinesIterator` and `UnparsedTextIterator`),
`UnparsedTextAvailable`, `ma.json.JsonDoc`, and `EncodeForUri.checkPercentEncoding`.

Shape (idiomatic .NET, same behaviour):

- A resolver returns a `Lib.Source`: `StreamSource` (a `Stream` or a `TextReader`, and a
  system ID) stands for `javax.xml.transform.stream.StreamSource`. `TypedStreamSource`, which
  adds a network resource's content type, and `SAXSource` aren't ported. `AugmentedSource`
  has only its contained source and its filters (`event.FilterFactory` is a delegate), which
  `Sender` applies; its other parse options aren't ported. A fragment identifier on a
  resolved resource (`xsl:include href="m.xml#id"`) wraps it, as the Java does, in an
  `AugmentedSource` with an `IDFilter`; the ID can be an `xml:id` or declared in the DTD (see
  `tree.tiny`). For an XML resource, `DirectResourceResolver` gives a
  `StreamSource` (with no stream if the URI can't be opened), which `doc()` parses, where the
  Java gives a `SAXSource` with the configuration's parser.
- `IUnparsedTextUriResolver.Resolve` takes the absolute URI as a string (the Java's
  `java.net.URI` is `JavaUri`, which is internal).
- `Configuration.ResourceResolver` is null by default, until the command line's `-catalog`
  option sets a `CatalogResourceResolver` (below). The Java's default is a
  `CatalogResourceResolver` with no catalogs, through the org.xmlresolver library, which
  opens each resource it can and gives a `TypedStreamSource` whose content type (for a file)
  has no charset, so the port, reading the file with `DirectResourceResolver`, reads the same
  characters in the same encoding and gives the same errors, except bug 58 below.
- `EntityResolverWrappingResourceResolver` is the parser's `XmlResolver` (the Java's is a SAX
  `EntityResolver2`): it asks `Configuration.ResourceResolver` for an external DTD or entity
  (nature `ExternalEntityNature`, as in the Java), then `DirectResourceResolver`. Where both
  give nothing, the Java's SAX parser fetches the URI itself, over the network if need be; the
  port fails (SXXP0003), so an XHTML document whose DOCTYPE names the W3C's DTD needs an
  application resolver to parse. It resolves relative system identifiers as the Java does
  (`ResolveURI.makeAbsolute`), so a Java-style base such as `file:/a/b.xml` works.
- `ProtocolRestrictor` (`Feature.AllowedProtocols`, `Configuration.ProtocolRestrictor`) is
  ported as in the Java: setting the feature wraps `Configuration.ResourceResolver` in its
  `RestrictedResourceResolver`, and `DirectResourceResolver` and `StandardCollectionFinder`
  check it too. `ProtocolRestrictor.Test` takes the URI as a string (Java's `java.net.URI`).
  The default, `all`, allows every scheme, but `ResourceLoader` still reads only `file:`
  (below), so the feature only narrows what an application's resolver may read.
- `ResourceLoader` reads only `file:` URIs: a URI in another scheme fails as an unreadable
  resource does ([SECURITY.md](SECURITY.md): no network access by default). The Java reads any
  URL Java can open, following HTTP redirects, and supports the `classpath:` scheme. An
  application that wants `http:` resources supplies an `IResourceResolver`. A directory fails
  to open (Java's file URL gives its listing).
- Encodings are Java's names (`Resource.JavaCharsets`): the Unicode encodings, ISO-8859-1 and
  US-ASCII by Java's names and aliases, with `UTF-16` and `UTF-32` reading a byte order mark and
  big-endian without one as in Java, and other names looked up as .NET encodings (with the
  Windows and ISO code pages). Bytes that can't be decoded throw `DecoderFallbackException`
  (Java's `MalformedInputException`), and an unknown encoding throws
  `Resource.UnsupportedEncodingException`. Error messages name the Java exception classes, as
  Saxon's do.
- Java's `Feature.STABLE_UNPARSED_TEXT` (false by default) doesn't cache each text; it only
  chooses, as in the Java, whether `UnparsedText`'s push to an outputter (`PushableFunction`)
  reads the whole text first or passes it on a piece at a time. XPath 4.0's options maps for
  the second argument (XPath 3.1 passes a string) aren't ported.
- `TextLinesIterator` closes its reader at the end, on an error, or when it's disposed, where
  the Java registers a cleanup action with the configuration.

Checked against the Java: QT3's `fn-unparsed-text`, `fn-unparsed-text-lines`,
`fn-unparsed-text-available` and `fn-json-doc`, which the driver runs with their resources, and
`UnparsedTextTests`, whose files and expected results were checked with `net.sf.saxon.Query`.

Java bugs not kept (each has a test in `UnparsedTextTests`, and each was checked against the
Java reference build; details in [SAXON-BUGS.md](SAXON-BUGS.md)):

- `EncodingDetector.inferEncoding` tests for UTF-16's zero bytes only when fewer than four
  bytes were read, so UTF-16 without a byte order mark is read as UTF-8; the port tests them
  whenever eight bytes were read.
- `StandardUnparsedTextResolver.getReaderFromStreamSource` raises an unknown encoding with no
  error code for the default resolver's sources, so `unparsed-text('a.txt', 'nonsense')` gives
  FOUT1170; the port gives FOUT1190.
- `TextLinesIterator` (under `net.sf.saxon.tree.iter`) gives FOUT1200 for bytes that the given
  encoding can't decode, which `unparsed-text()` gives as FOUT1190; the port gives FOUT1190.
- `ProtocolRestrictor`'s rule for a `jar:<scheme>` token fails with `NullPointerException` for a
  URI with no scheme; the port refuses the URI (bug 137, test in `ConfigurationTests`).

### `net.sf.saxon.lib.ParseOptions` and `event.Sender`: parse options

Ported: `ParseOptions`, as the Java has it: an immutable map from an option to its value
(on the port's `ma.trie.ImmutableHashTrieMap`), holding only the options set, with the Java's
cache of the last ten copies made, `merge`, `applyDefaults`, `close` and `toString`. The
options are the space-stripping rule, filters, tree model, line numbering, DTD and schema
validation modes, XInclude, the error reporter, the applicable accumulators, stability,
trust, closing the source after use, entity-reference checking, attribute-default
expansion, and the validation settings Saxon-HE keeps for code that passes them on (top-level
element and type, `xsi:schemaLocation`, the error limit, going on and adding comments after
errors). `Sender.send(Source, Receiver, ParseOptions)` is ported as
`Sender.Send(Source, IReceiver, ParseOptions)`: it applies the configuration's defaults, then
the space-stripping rule's stripper, then the filters, and closes the source afterwards if
asked. `DocumentBuilder` builds and parses through the Java's `getParseOptions`, so a
configuration's `STRIP_WHITESPACE` applies to a builder whose `WhitespacePolicy` is
`Unspecified`, as in the Java.

Differences:

- Not ported: the SAX parser settings (`withParserFeature`, `withParserProperty` and their
  getters, `withXMLReader`, `withXMLReaderMaker`, `obtainXMLReader`, `withEntityResolver`,
  `withErrorHandler`): the port parses with System.Xml's `XmlReader`. And the schema
  validator's (`withSchema`, `withValidationParams`, `withValidationStatisticsRecipient`,
  `withInvalidityHandler`), whose types belong to Saxon-EE's validation.
- `withDTDValidationMode` sets only the mode, as SaxonCS's does (the Java also sets SAX's
  validation feature); `withXIncludeAware` keeps the setting, and
  `Configuration.BuildDocumentTree(Source, ParseOptions)` refuses it (SaxonCS throws at once).
- `applyDefaults` takes the DTD validation mode as `Skip`, as the port's parser can't
  validate, and leaves the tree model alone: in the Java, `getModel()` is never null, so its
  test for an unset model never succeeds. The port's configuration keeps its tree model and
  line numbering apart from its `ParseOptions` (`DefaultTreeModel`, `LineNumbering`), so
  `DocumentBuilder` sets the model from `DefaultTreeModel` where the Java's options carry it.
- The port's `AugmentedSource` carries only filters, so `Sender.Send` adds them after the
  options' own (as the Java's `merge` does) and closes the source when the given options ask,
  where the Java asks the augmented source's.
- `toString` gives the Java's key names (`LINE_NUMBERING=true `), in the trie's order.

Java bugs not kept (each has a test in `ParseOptionsTests`, and each was checked against the
Java reference build; details in [SAXON-BUGS.md](SAXON-BUGS.md)):

- `ParseOptions.withTreeModel` and `merge` write the tree model under a key nothing reads, so
  `withTreeModel` does nothing and `merge` drops the other options' tree model (121); the
  port's set the model.
- `ParseOptions.merge` sets `useXsiSchemaLocation` where it means
  `addCommentsAfterValidationErrors` (122); the port sets the latter.

### `net.sf.saxon.lib`: catalogs

Ported: `CatalogResourceResolver` (its `resolve`, the features, and SAX's
`resolveEntity(name, publicId, baseURI, systemId)` as `ResolveEntity`),
`ConfigurableResourceResolver` as `IConfigurableResourceResolver`, and the command line's
`-catalog` option (`CommandLineOptions.SetCatalogFiles`).

The Java's `CatalogResourceResolver` wraps the xmlresolver library (org.xmlresolver 6.1.0);
the port has its own catalog code instead (see "Targets"), `Lib.Catalog`, new in
the port, which reads OASIS XML Catalogs 1.1 and looks URIs and external identifiers up as
xmlresolver does: `uri` (with RDDL `nature` and `purpose`), `rewriteURI`, `uriSuffix`,
`delegateURI`, `system`, `rewriteSystem`, `systemSuffix`, `delegateSystem`, `public` (with
`prefer`), `delegatePublic`, `group`, `nextCatalog` and `xml:base`, and TR9401's `doctype` and
`entity`; `urn:publicid:` URNs, public identifier normalization, `http:` matching `https:`,
system identifiers compared case-blind on Windows and macOS, and the order catalogs are searched
in. `ResolverFeatures` has the features that change lookups (`CatalogFiles`, `PreferPublic`,
`UriForSystem`, `MergeHttps`, `FixWindowsSystemIdentifiers`), with xmlresolver's names and
defaults.

Shape (idiomatic .NET, same behaviour):

- `CatalogManager` stands for xmlresolver's `XMLResolver`, its configuration and its catalog
  manager; `CatalogResourceResolver(CatalogManager)` for the constructor that takes an
  `XMLResolver`. Problems with catalogs (a document that isn't a catalog, an entry without the
  attributes it needs) are reported with the same messages to `CatalogManager.Logger`
  (standard error, where xmlresolver writes them); `-catalog` uses the command's.
- `Configuration.ResourceResolver` stays null by default; `-catalog` sets a
  `CatalogResourceResolver` when there's none, as the Java's `getResourceResolver()` makes one.

Differences:

- A URI no catalog maps gives null, so the next resolver (`DirectResourceResolver`) reads it;
  xmlresolver opens it itself (its `ALWAYS_RESOLVE` feature, on by default). A resource a
  catalog maps to that can't be opened gives null in both. Catalogs and the resources they map
  to are read with `ResourceLoader`, so only `file:` URIs ([SECURITY.md](SECURITY.md));
  xmlresolver reads any URL, including `jar:`, `classpath:` and `data:`.
- Not ported from xmlresolver: catalogs from property files, the class path (the Java has the
  xmlresolver-data jar's catalog of W3C DTDs and schemas on its class path, so it's searched
  after the ones given) and `oasis-xml-catalog` processing instructions; catalogs in zip
  files; RDDL; access restrictions (`ACCESS_EXTERNAL_*`); `MASK_JAR_URIS`; and the logger's
  levels (warnings and errors are reported; xmlresolver's debug messages aren't).
- Not ported from `CatalogResourceResolver`: `getExternalSubset` (SAX's `EntityResolver2`;
  it throws in the Java, as a DTD request does below) and `resolveNamespace`, which nothing in
  Saxon calls. A configuration file's `catalogFile` sets a `CatalogResourceResolver`'s catalogs
  ("Configuration files" below).

Java bugs not kept (details in [SAXON-BUGS.md](SAXON-BUGS.md)):

- `CatalogResourceResolver.resolve` passes the entity name and public identifier on only for
  an external entity, so every DTD request throws a `NullPointerException` in xmlresolver; the
  port passes them for a DTD too.

Checked against the Java: `CatalogResourceResolverTests`, whose requests and expected answers
were checked with the Java's `CatalogResourceResolver` on the same catalogs and files, and
`-catalog` in `CommandLineReferenceTests` (`t.catalog*`, `q.catalog`).

### `net.sf.saxon.om` and `functions`: `doc()`, `doc-available()` and `document-uri()`

Ported: `om.DocumentKey`, `om.DocumentPool`, `Controller.DocumentPool` and `RegisterDocument`,
`Configuration.GlobalDocumentPool`, the static methods of `DocumentFn` that load a document
(`makeDoc`, `resolveURI`, `computeDocumentKey` and the fragment identifier helpers), and the
functions `Doc`, `DocAvailable` and `DocumentUri_1` (and `document-uri#0`).

Shape (idiomatic .NET, same behaviour):

- `DocumentFn` is also XSLT's `document()` function, as in the Java (see `net.sf.saxon.style`
  below), and checks that a document wasn't written by the same transformation (XTRE1500);
  type-annotation stripping, `preLoadDoc` and `sendDoc` aren't ported.
- A document is parsed as `Configuration.BuildDocumentTree` parses
  ([SECURITY.md](SECURITY.md)): the DTD, external DTD and external entities are read, as
  Saxon's Java parser reads them, through the resource resolvers. The Java strips whitespace in
  element-only content declared by a DTD (the parser reports it as ignorable whitespace), which
  `XmlReader` doesn't report without validating (as for `parse-xml()`).
- A resource resolver can return `Lib.EmptySource.Instance` for a document it won't supply, as
  in the Java: `document()` then returns an empty sequence, `doc()` fails with FODC0002,
  `doc-available()` is false, and an `xsl:include` or `xsl:import` includes an empty module.
- Only a `StreamSource` from a resource resolver is parsed; one with neither stream nor reader
  is read from its system ID with `ResourceLoader` (so only `file:` URIs), as the Java's XML
  parser opens it. The stream is always closed after parsing.
- `DocumentKey` normalizes a `file:` URI's path with Unix's rules on every platform (Java's
  `Paths.normalize()` uses the platform's), and compares case-blind on Windows, as the Java
  does.
- Not ported: XPath 4.0's options maps, `Feature.RECOGNIZE_URI_QUERY_PARAMETERS` (off by
  default), and pre-evaluating `doc()` with a literal URI at compile time
  (`Feature.PRE_EVALUATE_DOC_FUNCTION`, off by default). As in the Java, the dynamic
  context's resource resolver (a transformer's, selector's or evaluator's) is asked before the
  configuration's.
- With the Java's default resolver (a `CatalogResourceResolver`, from the org.xmlresolver
  library, which isn't the port's default), a URI that can't be resolved against the base, such as `doc(':')`,
  is FODC0005 ("Invalid URI …"); the port, with `DirectResourceResolver`, gives FODC0002,
  as the Java does with that resolver.

Checked against the Java: QT3's `fn-doc`, `fn-doc-available` and `fn-document-uri`, whose
environments' documents the driver puts in the document pool (as Saxon's `Controller` does for
a context item or parameter with a URI), the reference answers, and `DocTests`, whose files and
expected results were checked with the Java's `XPathCompiler` and `DirectResourceResolver`.

### `net.sf.saxon.serialize`, `event` and `lib`: serialization and `fn:serialize()`

Ported: `functions.Serialize`; `serialize.Emitter`, `XMLEmitter`, `TEXTEmitter`, `XMLIndenter`,
`CDATAFilter`, `UnicodeNormalizer`, `CharacterMap`, `CharacterMapIndex`,
`CharacterMapExpander`, `CharacterReferenceGenerator` and `HexCharacterReferenceGenerator`,
`SerializationProperties` and `SerializationParamsHandler`; the character sets of
`serialize.charcode` (`CharacterSet`, `CharacterSetFactory`, `UTF8CharacterSet`,
`UTF16CharacterSet`, `ASCIICharacterSet`, `ISO88591CharacterSet` and `JavaCharacterSet`, which is
`EncodingCharacterSet`); `lib.SerializerFactory`, `SaxonOutputKeys`;
`event.SequenceNormalizer` and its two subclasses, `NamespaceDifferencer`, and
`SequenceReceiver`'s `flatten` and `decompose`; and `ResultDocument`'s static
`setSerializationProperty`. Then the json and adaptive methods: `JSONEmitter`,
`JSONSerializer` and `AdaptiveEmitter`, with `event.SequenceWriter` and `Sink`,
`query.QueryResult`'s `serialize` (in part) and `serialize.jcs.NumberToJSON`. Then
the html and xhtml methods: `HTMLEmitter`, `HTML40Emitter`, `HTML50Emitter`, `XHTML1Emitter`,
`XHTML5Emitter`, `HTMLTagHashSet`, `HTMLIndenter`, `MetaTagAdjuster`, `HTMLURIEscaper`,
`XHTMLURIEscaper`, `XHTMLPrefixRemover` and `event.NamespaceReducer`.

Shape (idiomatic .NET, same behaviour):

- `java.util.Properties` is `Lib.OutputProperties` (with defaults, as `Properties` has), and
  `javax.xml.transform.OutputKeys` is `Lib.OutputKeys`, both new in the port.
- `SerializerFactory` is in `Sagain.Serialize`, with the rest of serialization (the Java's is in
  `lib`). Its destination is an `IUnicodeWriter` (the Java's `UnicodeWriterResult`); writing
  bytes in an encoding to a stream (`StreamResult`, `ExpandedStreamResult`) and the
  destinations that aren't serialized (SAX, StAX, a tree) come with the APIs that use them.
- `JavaCharacterSet` is `EncodingCharacterSet`, over a .NET `Encoding` that throws for a
  character it can't encode; its canonical name is Java's (`ISO-8859-2`, `windows-1252`,
  `Shift_JIS`). Encodings are found as `unparsed-text()` finds them (`Resource.JavaCharsets`).
  Java tells an invalid encoding name ("Invalid encoding name") from an unknown one; .NET
  doesn't, so both are SESU0007 "Unknown encoding requested".
- `Emitter`'s `Abortable` and `ReceiverWithOutputProperties` interfaces have one
  implementation each here, so they are members of `Emitter`.
- XML 1.1 isn't supported, so the configuration's XML version is always 1.0 and a `version`
  parameter left out is 1.0. `XMLEmitter.setEscapeNonAscii`, which does nothing, isn't ported.
- `jcs.NumberToJSON` writes a double as ECMAScript does. The Java finds the shortest digits
  with ports of V8's FastDtoa and Mozilla's DToA (about two thousand lines); the port finds
  them with .NET's own formatting (the fewest correctly rounded digits that read back as the
  same double). They agreed on 200,000 random doubles from the Java's `java.util.Random`
  (seed 42), and `SerializerTests` checks the hard cases.
- The json method's SERE0021 error names the item's class as the Java does
  (`class net.sf.saxon.functions.Abs`), made from the port's namespace and class name; where
  the port renamed a class, the name is the port's.
- `AdaptiveEmitter.setNormalizationForm`, which does nothing, isn't ported.
- `HTMLURIEscaper.escapeURL` takes no configuration (the Java's doesn't use it), and its
  `isUrlAttribute` is static. `HTMLEmitter.setEscapeNonAscii` and `startContentOLD`, which
  nothing calls, aren't ported. `NamespaceReducer`, which in 13.1 records no namespaces (only
  the depth of open elements), keeps what can be seen: it passes everything on, knows only
  `xml` and the null namespace, and throws on an end tag with no start tag.
- With no method, `UncommittedSerializer` (with `event.EventBuffer`, and `event.Event` as
  `ReceiverEvent`, as a class named `Event` would clash with the namespace) holds the events
  back until the first element chooses html, xhtml or xml; its destination is an
  `IUnicodeWriter`, as for the factory, and `Abortable` is its `Abort` method.
  `XML10ContentChecker` (for XML 1.1 input: the port's configuration is XML 1.0 only) and the
  validation filter of schema-aware Saxon aren't ported. `TreeReceiver` is: a json or adaptive
  destination that isn't a `SequenceReceiver` gets one, as in the Java. Saxon-PE's methods aren't in
  Saxon-HE. `saxon:next-in-chain` (XSLT) fails as it does in Saxon-HE:
  `PrepareNextStylesheet` throws the "requires Saxon-PE" `LicenseException`.
- A user-defined method, a class the Java loads by name, isn't loaded (SECURITY.md): it is
  SXCH0004 "Failed to load required class", as an unknown class is in the Java.
- `SequenceReceiver.decompose` passes over a JNode (XPath 4.0's JSON trees, not ported), where
  the Java appends its content.

Checked against the Java: QT3's `fn-serialize` (all pass), the
reference answers (fn:serialize with maps and `output:serialization-parameters` elements, its
errors, encodings, character maps, CDATA sections, indentation, the XML declaration, Saxon's
own parameters, the json and adaptive methods with each kind of item, and the html and xhtml
methods: versions, doctypes, empty and boolean elements, script and style, URI escaping, meta
tags, indentation and HTML5's prefixes), and `SerializerTests` (the character sets,
characters outside the encoding, the numbers of JSON, URI escaping and `NamespaceReducer`),
checked with the Java's `CharacterSetFactory`, `SerializerFactory`, `NumberToJSON`,
`HTMLURIEscaper` and `NamespaceReducer`.

Java bugs not kept (each has a test in `SerializerTests`, and each was checked against the
Java reference build; details in [SAXON-BUGS.md](SAXON-BUGS.md)):

- `TEXTEmitter.characters` uses `saxon:newline` as a regular expression replacement, so a
  backslash in it is dropped and `$1` throws; the port replaces each newline literally.
- `AdaptiveEmitter.indent` grows its static indentation string by 16 spaces on every call
  (its test is the wrong way round), shared by every thread; the port makes each indent
  as it's needed, with the same output.
- `HTMLEmitter.emptyTags` is one static set that `HTML50Emitter` adds HTML5's empty elements
  to, so HTML 4 writes `<wbr>` or `<wbr></wbr>` depending on whether HTML5 has been used in
  the JVM; the port keeps a set for each emitter (the fresh JVM's answer).
- `XHTMLURIEscaper.startElement` calls the html method's test for URI attributes (case-blind,
  any namespace), not its own; the port escapes only no-namespace attributes of XHTML
  elements, case-sensitively.
- `SerializerFactory.injectCharacterMapExpander` fails with a `NullPointerException` when the
  stylesheet has a character map but `use-character-maps` is empty (no expander is made); the
  port serializes without a character map (127; its test is in `PortGapTests`).

### `net.sf.saxon.expr.number` and `lib.Numberer`: numberers

Ported: `Numberer` as `Lib.INumberer`, `AbstractNumberer`, `Numberer_en` as `NumbererEn` (the
only numberer in Saxon-HE), `LocalizerFactory` (on `Configuration.LocalizerFactory`, null by
default, as in Saxon-HE), `Configuration.MakeNumberer`, `Alphanumeric` (its tables of digit
families and alphanumeric ranges, generated from the Java's), and the group formatters
`NumericGroupFormatter`, `RegularGroupFormatter` and `IrregularGroupFormatter`, and
`NamedTimeZone`. They serve `format-integer` and the date formatting now, and `xsl:number`
to come.

Shape (idiomatic .NET, same behaviour):

- `AbstractNumberer` changes case with the invariant culture, where Java's
  `String.toUpperCase()` and `toLowerCase()` use the JVM's default locale, so the result
  doesn't depend on the machine (in Saxon's English words the two agree).
- `INumberer.DefaultedLocale` is a `CultureInfo`, for Java's `Locale`.
- `NamedTimeZone` uses `TimeZoneInfo` and the platform's timezone database for Java's
  `ZoneId` and the JVM's own database, so summer time and old offsets follow the platform.
  .NET Framework knows only Windows timezone names, so there the IANA names go through
  `WindowsTimeZones`, a table of their Windows names generated from CLDR's `windowsZones`
  (new in the port); Windows keeps less history than the IANA database. A moment outside
  the years 1 to 9999 is taken as the nearest one inside them (`DateTimeOffset`'s range).
- `NumberFormatter` (`xsl:number`'s formatter) is ported with `xsl:number`; its static test for
  letters and digits is the one `format-integer` uses.

Checked against the Java: the "format-integer" section of `XPathReference.inputs.txt`
(decimal-digit pictures and grouping in several digit families, ordinals, words, letters,
Roman numerals, other numbering sequences, languages and the errors).

Java bugs not kept (each has a test in `FormatIntegerTests` or `FormatDateTests`, and each was
checked against the Java reference build; details in [SAXON-BUGS.md](SAXON-BUGS.md)):

- `NamedTimeZone.getTimeZoneNameForDate` and `getOlsonTimeZoneName` throw
  `ZoneRulesException` for a timezone name they don't know, and the table of each
  country's timezones has names that aren't timezones (such as "Pacific/Aukland"); the port
  gives the numeric timezone for an unknown name and passes over the table's bad names
  (test in `FormatDateTests`).
- `Alphanumeric.zeroDigits` has 0x107ce, 0x107d8, 0x107e2, 0x107ec and 0x107f6 for the
  mathematical digit families, which start at 0x1d7ce, so pictures in those digits aren't
  decimal-digit pictures; the port has the right code points.

### `net.sf.saxon.expr.sort` and `lib`: collations

`Configuration.GetCollation` finds collations as the Java's `getCollation` does: the code
point, HTML ASCII case-insensitive and Unicode case-insensitive collations, Saxon's
`alphaNumeric?base=` collations, then those registered with `RegisterCollation`, then the
`CollationUriResolver` (by default `StandardCollationUriResolver`, for Saxon's
`http://saxon.sf.net/collation?…` URIs and the UCA URIs
`http://www.w3.org/2013/collation/UCA?…`). `fn:collation-key` is ported with them.

Differences:

- The Java builds Saxon's and the UCA collations on `java.text.RuleBasedCollator`, which .NET
  doesn't have, and a culture's `CompareInfo` orders differently (it is ICU's ordering on .NET
  5 and later, Windows NLS on .NET Framework, and plain code points in invariant-globalization
  mode). So the port supplies Java's: `Sagain.JavaText` (see "`java.text`: Java's collator and
  normalizer" below) holds `RuleBasedCollator` with the JDK's rules for each locale, and
  `SimpleCollation`, `RuleBasedSubstringMatcher`, `UcaCollator` (for `UcaCollatorUsingJava`)
  and `CollationFactory` (for `JavaCollationFactory`) are ported over it as written. Strings
  compare, sort and match as they do in Saxon on Java 21, on every .NET target, operating
  system and globalization mode, and collation keys have Java's bytes.
- With no `lang`, the Java takes the JVM's default locale; the port takes the JDK's root
  rules, which is what a JVM in a locale with no rules of its own (en-US, say) uses.
- Saxon's collation URIs: `class` (a Java class to load) is an error. `rules` is ported.
- Rules that crash the JDK are invalid rules in the port: a rule string that ends inside a
  quotation (`StringIndexOutOfBoundsException` from `PatternEntry.Parser`), and rules where a
  character outside the BMP is followed by an odd number of characters below U+00C0 when the
  collator decomposes (`ArrayIndexOutOfBoundsException` from
  `NormalizerImpl.canonicalDecomposeWithSingleQuotation`, which steps through the rules by
  the width of the character before). Saxon doesn't catch either, so the Java fails with the raw exception; the port
  reports "Invalid collation rules". Everything else about such rules (the same stepping,
  where it doesn't crash) is kept, because it changes the order the rules give.
- `CollationElementMatcher` holds the element-by-element matching that
  `RuleBasedSubstringMatcher` and `UcaCollatorUsingJava` each have a copy of.
- `CollationMatchKey` holds a sort key's bytes rather than a `java.text.CollationKey`.
- `AlphanumericCollator` reads a run of any Unicode decimal digits as a number, as the Java's
  `BigInteger` does (the port once took ASCII digits only and failed on the others).

Checked against the Java: the "Collations" section of `XPathReference.inputs.txt`, which
calls each string function with the HTML and Unicode case-insensitive collations, the
alphanumeric collations, and UCA and Saxon collation URIs with each parameter and wrong
values; and `JavaTextReference` (below), which compares and takes keys of some 700 strings
under each locale, strength, decomposition, rule set and collation URI.

Java bugs not kept (each has a test in `CollationTests`, and each was checked against the Java
reference build; details in [SAXON-BUGS.md](SAXON-BUGS.md)):

- `HTML5CaseBlindCollator.endsWith` and `UnicodeCaseBlindCollator.endsWith` look for the
  suffix at a negative offset when it is longer than the string, which throws
  `IndexOutOfBoundsException`; the port gives false.
- `UnicodeCaseBlindCollator.substringBefore` and `substringAfter` use offsets in the
  lower-cased string as offsets in the original, which are wrong after a character whose lower
  case is longer (İ); the port maps them back to the original.
- `Configuration.getCollation` makes an alphanumeric collation over an unknown base collation
  as a collation over null, which throws `NullPointerException` when used; the port treats the
  URI as unknown (FOCH0002).
- `RuleBasedSubstringMatcher.substringBefore` and `substringAfter`, and the same two in
  `UcaCollatorUsingJava`, use offsets in a Java `String` (UTF-16) as code point offsets, so
  after a character outside the BMP they cut in the wrong place or throw
  `IndexOutOfBoundsException`; the port converts the offsets.
- `RuleBasedSubstringMatcher.collationContains` (and `UcaCollatorUsingJava`'s copy) never ends
  with a collator that decomposes, when a partial match is followed by a character with a
  decomposition: it goes back to an offset that isn't past the last one. The port goes back as
  the Java does while the offsets grow, and otherwise steps on by one element, so it always
  ends.

### `java.text`: Java's collator and normalizer

`Sagain.JavaText` (`src/Saxon/JavaText/`, all internal) is the part of Java's own library that
Saxon's answers depend on and .NET has no equal of. It is not Saxon code, so the files say
"New in the port" and name the OpenJDK 21 file each is ported from.

- **The collator.** `RuleBasedCollator` (with `Collator` and `RuleBasedCollationKey`),
  `RBCollationTables` and its builder, `MergeCollation`, `PatternEntry`, `EntryPair`,
  `CollationElementIterator`, `UCompactIntArray` and `CollatorProvider` are ported from OpenJDK
  21's `java.text`, `sun.text` and `sun.util.locale.provider`, class for class. The JDK's
  rules (the root rules and those of each locale that has some, from
  `sun.text.resources.CollationData` and its bundles) are the embedded resource
  `Data/collation-rules.txt`.
- **The normalizer.** `JavaNormalizer` is NFC, NFD, NFKC and NFKD over the Unicode data of
  Java 21's Unicode version (15.0), the embedded resource `Data/normalization.txt`. It is
  written for the port from the Unicode standard's algorithm (UAX #15), not ported from the
  JDK's ICU4J-derived code, and checked against `java.text.Normalizer` for every code point.
  `normalize-unicode()`, the serializer's `normalization-form`, the URI escaping of HTML and
  XHTML output and `JavaUri` use it instead of `string.Normalize`, whose Unicode version is the
  platform's and which doesn't normalize at all in invariant-globalization mode.
- **What the collator needs of the normalizer** is written for the port over `JavaNormalizer`
  too, not ported from the JDK (it was at first, from `NormalizerBase` and `NormalizerImpl`):
  `DecomposedText` is the text a `CollationElementIterator` reads, decomposed a piece at a
  time, with offsets counted in whole pieces as Java's are; `RuleNormalizer` decomposes the
  precomposed characters in collation rules the way Java does before it builds its tables,
  which is not quite NFD (its remarks say how), including the stepping that makes Java fail on
  some rules with characters outside the BMP.
- **The data is generated, not written.** `Data/collation-rules.txt` is read out of a JDK 21 by
  `tools/reference/JavaTextData.java`. `Data/normalization.txt` is derived from the Unicode
  Character Database 15.0.0 (`UnicodeData.txt` and `DerivedNormalizationProps.txt`) by
  `tools/unicode/normalization-data.py`: combining classes, full decompositions, primary
  composites, and the characters with no normalization boundary before them (those whose
  decomposition starts with a combining mark). It has the same records as the data first taken
  from the JDK's own tables, line for line, and `JavaTextReference` checks that Java
  normalizes every code point as it says. CI runs both generators and fails if a committed
  file differs (BUILDING.md, "Java's collation rules and the Unicode normalization data").
- **Licence.** The OpenJDK-derived files are the eight collator files named above
  (`RuleBasedCollator.cs`, `RBCollationTables.cs`, `MergeCollation.cs`, `PatternEntry.cs`,
  `EntryPair.cs`, `CollationElementIterator.cs`, `UCompactIntArray.cs`, `CollatorProvider.cs`)
  and `Data/collation-rules.txt`. They are under the GNU General Public License version 2
  with the Classpath exception, not the MPL; each source file keeps Oracle's header, and
  `src/Saxon/JavaText/LICENSE-OpenJDK.txt` is the licence. The Classpath exception lets the
  library be used from code under any licence. `Data/normalization.txt` is derived from the
  Unicode Character Database and is under the Unicode License
  (`src/Saxon/JavaText/LICENSE-Unicode.txt`). `JavaNormalizer.cs`, `DecomposedText.cs` and
  `RuleNormalizer.cs` are the port's own, under the MPL. README.md ("License") says so.
- **What isn't ported.** `CollationElementIterator.previous()` and `getMaxExpansion()`, which
  Saxon doesn't call; `Collator`'s other subclasses and its service providers; locale
  extensions. Locales are looked up as the JDK's provider does for Saxon's `new
  Locale(language, country)`: the language and country, then the language, then the root, with
  Java's old codes (`iw`, `in`, `ji`) for `he`, `id` and `yi`.
- **Java's quirks are kept**, since they decide the order: `UCompactIntArray`'s plane mask,
  the reversal of surrogate pairs in French secondary ordering, the collator made from rules
  decomposing by default where one made for a locale doesn't. The table builder's list
  of precomposed characters leaves out the ranges Java's `sun.text.ComposedCharIter` skips
  (U+30FF to U+F8FF, U+115BC to U+1D15D, U+1D1C1 to U+2F7FF), which hold one such character
  since Unicode 13, U+11938; no answer has been found to depend on it.

Checked against the Java: `JavaTextReference` (`tools/reference/JavaTextReference.java`,
`tests/Saxon.Tests/JavaText/`) has some 11,000 answers from Java 21: all four normalization
forms of every code point in planes 0 to 2 and 14 (hashed by block) and of test strings;
comparisons and collation keys of some 700 strings under 63 locales at each strength and
decomposition; 32 rule sets, with the messages of the invalid ones; 81 Saxon and UCA collation
URIs; and `contains`, `starts-with`, `ends-with`, `substring-before` and `substring-after`
under them. The .NET tests are also run in invariant-globalization mode in CI.

### `net.sf.saxon.ma.map` and `ma.trie`: maps

Ported: `MapItem` and its kinds (`EmptyMap`, `SingleEntryMap`, `AbstractFixedMap`,
`FixedMap`, `FixedMapWithStringKeys`, `ExtensibleMap`, `DeltaMap`, with `MapWithTypeCache`,
`RemovalsList` and `ReplacementsList`), the builders `GeneralMapBuilder` and
`StringMapBuilder`, `MapType` (`map(*)`, `map(K, V)`), `KeyValuePair`, and `MapFunctionSet`
(`map:merge`, `map:put`, `map:contains`, `map:get`, `map:remove`, `map:keys`, `map:size`,
`map:entry`, `map:for-each`, and `map:find`, which came with arrays); `ma.trie` (`ImmutableHashTrieMap`, `ImmutableMap` as
`IImmutableMap`, `ImmutableList`, `TrieKVP` as `TrieKvp`); and, with them, the parser's map
constructors and `map(...)` types, `OptionsParameter` (the options maps of `map:merge`), a
dynamic call on one map rewritten as `map:get` (`DynamicFunctionCall`), and map types in
`instance of`, `treat as`, function coercion and type relationships.

Then, for `fn:random-number-generator` (whose result is a record): `RecordType` (in part),
`Shape`, `ShapedMap`, `type.coercion.RecordCoercionPlan`, `functions.SimpleLazyFunction`
and `SimpleUnaryFunction`, with record types in `MapType`'s equality and relationships and in
`LookupAllExpression`. The generator's numbers are `java.util.Random`'s, through
`Numerics.JavaRandom` (new in the port: the same 48-bit generator, so a seed gives the Java's
numbers).

`MapUntypedContains` (`saxon:map-untyped-contains`) is ported with the other functions
(below, "`fn:path`, `stream-available` and Saxon's `doc` and `map-untyped-contains`").

Not ported: the rest of XPath 4.0's records (the parser's `record(...)` types, named records
such as `RecordType.SCHEMA_TYPE_RECORD`, records in `AlphaCode`), which need XPath 4.0, and
so Saxon-PE; and `SparseShapedMap`, `LookupPlan` (with `getWithPlan`, which the Java marks as
not used) and `RangeKey`, which nothing in Saxon-HE makes or calls.

Shape (idiomatic .NET, same behaviour):

- `ma.trie` is ported as the Java's hash trie. Saxonica's .NET build swaps in
  `System.Collections.Immutable`'s `ImmutableDictionary` (the `CSharpReplaceBody` hints in
  `ExtensibleMap`, `RemovalsList` and `ReplacementsList`), a NuGet package on .NET Framework
  4.8; the trie needs no
  package and keeps the Java's behaviour (it compares keys with `EqualityComparer<T>.Default`,
  which calls the keys' `Equals`, as the Java's `equals`). `IImmutableMap.TryGetValue`
  replaces a `get` that returns null.
- `MapOrArray` holds the item plumbing a map (and later an array) shares as a function item:
  the Java gets most of it from default methods on `Item` and `Function`.
- `EnumerationUnionType` is ported only as far as `map:merge`'s `duplicates` option needs (an
  item type that matches its strings, and its coercion plan); `enum(...)` types in the
  parser come with XPath 4.0.
- `MapFunctionSet.OnDuplicatesAction` is a delegate, for the Java's one-method interface.
- `RecordType` keeps its field types in a `Dictionary`; where the Java's answer depends on the
  order of its `HashMap` (the first field `explainMismatch` reports, and the result type),
  the port visits the fields in that order (`RecordType.FieldsInJavaHashOrder`). Where the
  Java's `getPrimitiveItemType` and `getAtomizedItemType` return null, the port gives the
  record type itself and `xs:anyAtomicType`, as map types do; `Type.getCommonSuperType`
  still treats any two record types as sharing a primitive type, giving `map(*)` as the Java
  does. `ShapedMap.getWithPlan` (lookup
  plans) isn't ported, as for `MapItem`. `SimpleLazyFunction` and `SimpleUnaryFunction` take
  .NET delegates for the Java's one-method interfaces.

Java behaviour kept, though it looks odd:

- `map:for-each` passes three arguments to its callback (the key, the value, and the
  entry's position, which XPath 4.0 adds), as the Java does; a two-argument callback, coerced
  to the function type, takes the first two.
- `XQDY0137`'s message for a duplicate key in a constructor of literal keys has a stray `+`
  ("Duplicate key + "a" in map constructor"), as the Java's.
- `fn:random-number-generator()?next` is not an instance of
  `function() as map(xs:string, item())`, as QT3 expects (`fn-random-number-generator-35`
  to `-37`): its declared result is an extensible record, which only overlaps that map type.
  The Java gives `false` too.
- `RecordCoercionPlan` keeps only a record's declared fields, and gives its
  `StringMapBuilder` the map's size where it takes an XPath version, as the Java does (no
  XPath 3.1 value shows either).

Checked against the Java: the "Maps" sections of `XPathReference.inputs.txt` (constructors,
types, every `map:` function with its errors and options, a map called as a function, and the
compiled form of a constructor), the reference answers of `fn:random-number-generator` (its
numbers, permutations and types), and `RecordTypeTests` (record types' display, relationships
and messages, shaped maps, and `JavaRandom`), checked with the Java's `RecordType`,
`RandomNumberGenerator` and `java.util.Random`.

Java bugs not kept (each has a test in `XPathTests`, and each was checked against the Java
reference build; details in [SAXON-BUGS.md](SAXON-BUGS.md)):

- `RemovalsList.add` counts a position that is already in the list, so removing a key twice
  from a map shrinks `map:size` twice; the port adds a position once.
- `XPathParser.parseMapConstructor` passes the number of entries where `StringMapBuilder`
  takes the spec version, so a literal map of 40 or more string keys follows XPath 4.0's key
  rules (`xs:hexBinary` and `xs:base64Binary` keys with the same bytes become one); the port
  passes both.
- `MapMerge`'s elaborator merges with XPath 4.0's key rules when called with one argument;
  the port uses the function's version, as its `call()` does.

### `net.sf.saxon.ma.arrays`, and lookups: arrays

Ported: `ArrayItem` and its kinds (`AbstractArrayItem`, `SimpleArrayItem`,
`ImmutableArrayItem`), `ArrayItemType` (`array(*)`, `array(T)`), `SquareArrayConstructor`
(`[a, b]`), `ArrayFunctionSet` (`array:append`, `filter`, `flatten`, `fold-left`,
`fold-right`, `for-each`, `for-each-pair`, `get`, `head`, `insert-before`, `join`, `put`,
`remove`, `reverse`, `size`, `subarray`, `tail`, and the internal `_to-sequence` and
`_from-sequence`, which `array { E }` calls); the lookup operator (`LookupExpression` for
`E?K` and `?K`, `LookupAllExpression` for `E?*` and `?*`, and `Configuration.MakeLookupExpression`);
`expr.elab.Pingable` as `IPingable`; `fn:apply` and `map:find`; and, with them, the parser's
array constructors, `array(...)` types and lookups, a dynamic call on one array rewritten as
`array:get`, and array types in `instance of`, `treat as`, function coercion, atomization and
type relationships.

`array:sort` (`ArraySort`) sorts the array's members directly: the Java sorts its parcels
(XPath 4.0's wrapped sequences, not ported) and unwraps them, which gives the same result.

Not yet: XPath 4.0's array functions, parcels and `for member`.

Shape (idiomatic .NET, same behaviour):

- `ArrayItem.RemoveSeveral` takes an `ISet<int>` (a `HashSet<int>` from `array:remove`) for the
  Java's `IntSet`; `z.IntHashSet` isn't needed for anything else yet.
- `SimpleArrayItem.SubArray` copies the members where the Java takes a `subList` view; the
  members are never changed, so readers can't tell.
- `StringArrayItem` isn't ported: nothing in Saxon-HE makes one.
- `ArrayItemType`'s XPath 4.0 coercion plan (`ArrayCoercionPlan`) isn't ported, nor are the
  4.0 signatures of the array functions (callbacks that take a position).
- `LookupAllExpression` returns the members of arrays and the values of maps directly; the Java
  makes an XPath 4.0 entry (a shaped map) for each and then takes its value, with the same
  result.
- Lookups on external objects (Saxon-PE) aren't ported; as in Saxonica's .NET build, the left
  operand of `?` must be maps or arrays.
- `?type(T)` parses as `?*`, as Saxon-HE's `ParserExtension.lookupStar` makes it.

Checked against the Java: the "Arrays" and "Lookups" sections of `XPathReference.inputs.txt`
(constructors, types, every `array:` function with its errors, arrays called as functions,
lookups of every kind on maps, arrays and mixed sequences, `map:find`, `fn:apply`, and the
compiled forms of constructors, lookups and the `map:get`/`array:get` rewrites).

Java bugs not kept: `ApplyFn.makeOptimizedFunctionCall` (under `net.sf.saxon.functions`) and
`Subsumption.relationshipFromArray` (under `net.sf.saxon.type`); details in
[SAXON-BUGS.md](SAXON-BUGS.md), bugs 33 and 34.

### `net.sf.saxon.ma.json`: JSON

Ported: `JsonParser` (its tokenizer, the string escapes and fallback, numbers, the options as
flags), `JsonHandler`, `JsonHandlerMap` (maps and arrays, for `parse-json`), `JsonHandlerXML`
as `JsonHandlerXml` (the XML representation, for `json-to-xml`), `ParseJsonFn` and
`JsonToXMLFn` as `JsonToXmlFn`; `JsonReceiver` and `XMLToJsonFn` as `XmlToJsonFn`
(`xml-to-json`), with `event.DocumentValidator`.

`JsonDoc` (`json-doc`) reads the text as `unparsed-text()` does (below) and parses it as
`parse-json` does.

`XMLToJsonFn` pushes its result to an outputter's string
receiver (`PushableFunction`), as in the Java.

Shape (idiomatic .NET, same behaviour):

- The parser reads an `IEnumerable<int>` of code points for the Java's `IntIterator`.
  `UncheckedXPathException`, which carries an error from the `fallback` function out of a
  lambda, isn't needed: the error passes as it is, given the code FOJS0001 if it has none, as
  `JsonParser.parse` does when it unwraps one.
- `JsonHandlerXml` gives a `TinyBuilder` the events the Java's `ComplexContentOutputter`
  would pass on to the controller's builder, holding each element back until its attributes
  are known, with the `fn:` namespace declared as the default on each element, as the
  outputter adds it.
- Saxon-HE isn't schema-aware, so `validate: true` is always FOJS0004 before a handler is
  made; `JsonHandlerXml` leaves out the Java's schema types and `setType`.
- `JsonReceiver`'s `EscapeOptions` record is a `readonly struct` (records need `init`, which .NET Framework 4.8
  lacks) taking a `Func<int, bool>`. Its unused
  private `stripLeadingZeros` isn't ported. Where the Java's `unescape` reads four hex digits
  with `Integer.parseInt`, a sign is allowed as in Java (`\u-001` is U+FFFF).
- `JsonParser.obtainShape` and its pool of map shapes (XPath 4.0's `Shape`) aren't ported:
  nothing in Saxon-HE calls them.
- `JsonToXMLFn.RESULT_TYPE` is `JsonResultType`, as `SystemFunction` already has a
  `ResultType`.
- `OptionsParameter` lists an option's permitted values, in the message for a value that isn't
  one of them, in the order the Java's `HashSet` of them iterates, so the messages are the
  Java's.

Checked against the Java: the "parse-json and json-to-xml" section of
`XPathReference.inputs.txt` (every kind of value, nesting, duplicates, escapes and surrogates
with and without `escape`, the fallback function, liberal parsing, number syntax, the `null`
and `number-parser` options, option errors, line numbers in messages, and the XML
representation's names, keys, escape markers and text), and the "xml-to-json" section
(objects, arrays, numbers, booleans, escapes, the `indent` and `escape-solidus` options,
escaped strings and keys, and each FOJS0006 and FOJS0007 error).

Java bugs not kept (checked against the Java reference build; details in
[SAXON-BUGS.md](SAXON-BUGS.md)): `XMLToJsonFn.convertToJson` takes any node, so an attribute
throws `IllegalArgumentException` and a text node gives ""; the port raises FOJS0006 (bug
55, tested by `XPathTests.XmlToJsonNeedsADocumentOrElement`).

### `net.sf.saxon.z` and `net.sf.saxon.regex`: integer sets and regular expressions

Ported: the integer sets and predicates the regex engine uses (`IntSet` and its empty,
universal, singleton, block, range, array, hash and complement sets; `IntPredicateProxy` and
its set, value, union, except and lambda predicates; the int iterators), and all of the
regex engine: `RECompiler`, `REProgram`, `REMatcher`, the `Op*` operations, `REFlags`,
character classes (`net.sf.saxon.regex.charclass`), Unicode categories, blocks and case
variants, and `ARegularExpression` with its iterators for `matches`, `replace`, `tokenize`
(both XPath 3.1's and 4.0's) and `analyze-string`. `Configuration.CompileRegularExpression`
is the way in, as in the Java. The Unicode data files (`categories.xml`, `unicodeBlocks.xml`,
`casevariants.xml`) are embedded from `java/src/main/resources` unchanged and read with
`XmlReader`.

Shape (idiomatic .NET, same behaviour):

- `IntIterator` is `IIntIterator` (`HasNext`/`Next`), kept rather than `IEnumerable<int>`:
  the engine's iterators do their work in `HasNext`, and backtracking depends on when.
  `IntSet.iterator()` is `IEnumerable<int> Members()`.
- `IntSet.equals(IntSet)` is `SetEquals`; `Equals(object)` is reference equality, as the
  sets are mutable.
- `IntHashMap` and `IntToIntHashMap` are `Dictionary<int, …>`; a missing key in the
  engine's nesting table counts as `int.MaxValue`, as `IntToIntHashMap`'s default does.
- Only `IRegularExpression`, `IRegexIterator` and `IRegexMatchHandler` are public, as the
  public API reaches them (see "Public API"); the engine and the rest are `internal`.
- An error the Java throws as `UncheckedXPathException` (wrapping an `XPathException`)
  throws the `XPathException`.
- The flags `!` and `;j`, which ask the Java for `java.util.regex`, throw
  `NotSupportedException`: Saxon's own engine is the one the port has.
- The Java catches `StackOverflowError` while matching and reports SXRE0001; .NET can't catch
  a stack overflow, so the port doesn't. The backtracking limit
  (`Configuration.RegexBacktrackingLimit`) is there as in the Java.
- `Capture` isn't used anywhere in the Java and isn't ported.

Java behaviour kept, though it looks odd (the reference answers depend on it):

- `RECompiler` checks whether an escape's predicate is an `IntValuePredicate` or an
  `IntSingletonSet` before merging it into a literal; neither is ever true for what it is
  given, so each such escape stays its own `OpCharClass`.
- `OpSequence.optimize` optimizes every operation but the last.
- `REProgram` decides what it can about the start of a match from the operation before it is
  optimized.

Checked against the Java: `RegexReferenceTests` compiles 3,001 regular expressions (every
construct, flag, escape, category and block, and every error) with the Java and the port, and
compares `matches`, `tokenize`, `replace` and `analyze-string` on an input for each
(TESTING.md).

Java bugs not kept (each has a test in `IntSetTests`, and each was checked against the Java
reference build; details in [SAXON-BUGS.md](SAXON-BUGS.md)):

- `IntArraySet.add` and `remove` copy one element too many, so they throw unless the value is
  the last; the port copies the right number.
- `IntRangeSet` miscounts its size after `addRange` puts a range before or between others,
  in its copy constructor and after `clear`; the port keeps the count.
- `IntBlockSet.size` is one short; the port counts both ends.
- `IntRangeToIntMap.clear` leaves the count, so `size` and `isEmpty` still see the old
  ranges; the port resets it (131; the test is in `PortGapTests`).
- `IntRangeToIntMap.keyIterator` reads the unused slots of its arrays as ranges 0-0, so it
  stops after the first key; the port's `Keys()` uses only the ranges in use (156; the test is
  in `NotPortedYetMembersTests`).
- `IntComplementSet.add` gives false when it adds the value and true when it doesn't, and
  `containsAll` of the universal set is true exactly when it shouldn't be; the port gives the
  right answers.
- `UnicodeBlocks` writes "Loading" and a block's name to standard error for every block; the
  port writes nothing.
- `OpCharClass.display` writes every range from the second range's points and ends with `[`;
  the port writes each range and ends with `]`.

### `net.sf.saxon.tree.tiny`: the tiny tree, and what builds it

Ported: all of `tree.tiny` (`TinyTree`, `NodeVectorTree` as `INodeVectorTree`, the node classes
`TinyNodeImpl`, `TinyParentNodeImpl`, `TinyDocumentImpl`, `TinyElementImpl`,
`TinyTextualElement`, `TinyTextImpl`, `WhitespaceTextImpl`, `TinyAttributeImpl`,
`TinyCommentImpl` and `TinyProcInstImpl`, the axis iterators, `TinyBuilder`,
`TinyBuilderCondensed`, `TinyBuilderMonitor`, `Statistics` and `TreeStatistics`). With it, just
enough of `event` to build a tree: `Receiver` (`IReceiver`, with `ReceiverDefaults`),
`SequenceReceiver`, `ProxyReceiver`, `Builder`, `BuilderMonitor`,
`CopyNamespaceSensitiveException` and part of `PipelineConfiguration`; `NodeInfo.copy` and
`Navigator.copy` (to a receiver), `Navigator.getBaseURI` and the tiny tree's shortcuts in
`Navigator` and `NameOfNode`; `NodeVectorMatchMaker` (`INodeVectorMatchMaker`, which the node
tests now implement) and `NodePredicateLambda`; `SchemaType.atomize`; `tree.linked.SystemIdMap`;
`s9api.HostLanguage`; and, in `Configuration`, the tree-building options
(`LineNumbering`, `TreeStatistics`, `MarkDefaultedAttributes`, `ExpandAttributeDefaults`),
`ConversionRules` and `BuildDocumentTree`.

New in the port:

- `Event.XmlReaderSender` reads a document from a `System.Xml.XmlReader` and sends it to a
  receiver. It does the job of Java's `Sender` and `ReceivingContentHandler` for a SAX
  parser, and sends the same events: adjacent text merged into one whole text node,
  whitespace-only text compressed (except as the only content of an element), no whitespace
  outside the document element, namespace declarations as the element's in-scope namespaces
  rather than attributes, leading whitespace taken off processing-instruction data, nothing
  from inside the DTD, attribute defaults dropped or marked as the configuration says,
  DTD-declared ID and IDREF attributes marked (or typed, with `RETAIN_DTD_ATTRIBUTE_TYPES`),
  and parse errors as SXXP0003. `XmlReaderSender.CreateReader` makes the reader every document
  is parsed with: an `XmlReader` whose `XmlResolver` is `Lib.EntityResolverWrappingResourceResolver`,
  wrapped in an `XmlValidatingReader` (obsolete, but the only reader in the base library that
  reports the type a DTD gives an attribute) that validates against the DTD and ignores what
  it finds, as a non-validating SAX parser does.
- `XmlReader` finds the encoding a document's XML declaration names with
  `Encoding.GetEncoding`, which on .NET 6 and later knows only the Unicode encodings, US-ASCII
  and ISO-8859-1. So that documents in windows-1252, ISO-8859-2, Shift_JIS, EUC-JP, KOI8-R,
  GB18030, Big5 and the other code pages parse, as they do with Java's parser,
  `XmlReaderSender` (and the catalog and package readers) first call
  `Resource.JavaCharsets.RegisterCodePages`, which registers `CodePagesEncodingProvider` with
  `Encoding.RegisterProvider` once. That registration is for the whole process, so the
  application's own `Encoding.GetEncoding` calls find the code pages too. .NET Framework has
  them already. Tested in `Api.LegacyEncodingTests`.
- `Event.DtdAttributeList` reads the `<!ATTLIST …>` declarations of the internal subset and the
  external DTD as text, for what `XmlValidatingReader` doesn't report: the type of an
  attribute whose element isn't declared (`<!ATTLIST e id ID #IMPLIED>` alone is common), and
  whether an attribute it reports as IDREF, NMTOKEN or ENTITY is IDREFS, NMTOKENS or ENTITIES.
  Declarations that use or come from parameter entities aren't seen there.
- `Configuration.BuildDocumentTree` takes an `XmlReader`, a `TextReader` or a `Stream` and a
  system ID, in place of the Java's JAXP `Source` and choice of tree model; these forms build a
  tiny tree unless given a model. The `TextReader` and `Stream` forms read the DTD, the external DTD and external
  entities, as the Java's parser does, through the resource resolvers
  ([SECURITY.md](SECURITY.md)). `BuildDocumentTree(Source, ParseOptions)` is the Java's: the
  options' defaults come from the configuration, the tree is of the options' model, and the
  events go through `Sender.Send` with the options' stripper and filters. As in the Java, a
  `NodeSource` is copied into a new tree; a node of another configuration goes through a
  `NamePoolConverter`, since each configuration has its own name pool. A `StreamSource`'s stream and reader are always
  closed afterwards: the Java's XML parser closes what it reads, and an `XmlReader` doesn't.
- A controller builds its trees (source documents it parses, the receiving source tree of
  `XQueryEvaluator` and `Xslt30Transformer` as destinations, temporary documents,
  `xsl:message`, `analyze-string`, `parse-xml-fragment` and `json-to-xml`) with
  `Controller.MakeBuilder`, of its `Model`, which starts as the configuration's default tree
  model, as in the Java. `SequenceWriter` builds of its own `TreeModel` if set, else the
  controller's, else the configuration's, and a linked tree when a mutable tree is asked for and
  that model isn't mutable. `parse-xml` builds a tiny tree, as the Java does.
- `Functions.JavaUri` parses and resolves URIs as `java.net.URI` does (server-based and
  registry-based authorities, IPv4 and IPv6 hosts, ports, escapes, `resolve`, `normalize`,
  `toASCIIString`, the constructor from components, and the same error messages), so that
  `Navigator.GetBaseUri` resolves `xml:base`, and `resolve-uri` resolves, exactly as Saxon on
  Java does (.NET's `Uri` normalizes differently). `URISyntaxException` is `FormatException`,
  with the same message.

Shape (idiomatic .NET, same behaviour):

- The arrays the Java's getters hand out are read-only spans (`NodeKindArray`, `AlphaArray` and
  so on); `IntHashSet` and `IntHashMap` are `HashSet<int>` and `Dictionary`. The Java's
  package-private fields are internal fields with the Java names (CA1708 is suppressed for the
  two classes where one differs from a property only by case).
- The `*Impl` class names are kept so the port traces to the Java (CA1711 suppressed).
- `Builder`'s tree-model constants have a `Model` suffix (`TinyTreeModel`), so they don't hide
  the `TinyTree` class in builders.
- `TinyTree.GetUnparsedEntity` gives "" for a missing public identifier, as `ITreeInfo` says.
- `TinyTree.DiagnosticDump` writes to a `TextWriter`.

What an `XmlReader` can't tell, and so a tree built from one doesn't have (the Java gets these
from SAX): unparsed entities; the attribute types declared through parameter entities for an
undeclared element (above); and entity boundaries, unless the reader reports entity references
(an `XmlTextReader` with `EntityHandling.ExpandCharEntities` does; the `XmlValidatingReader`
`CreateReader` makes doesn't, as with that setting it hangs on any entity reference). Nodes
from an external entity still get the entity's URI as their system ID, from the reader's
`BaseURI`, as with SAX; the boundaries only matter for the base URI of an element at the top
of an entity that has a relative `xml:base`. Line and column numbers are where the reader puts
a node: for an element its name, rather than the end of its start tag as with SAX.

Not ported yet: `TinyBuilderCondensed`'s table of text values (the Java code that used it is
commented out); schema-typed trees beyond what `TinyTree` does with built-in types (Saxon-HE
has no schema processor); `TinyElementImpl`'s
`hasUniformNamespaces` (always false) and unused `isSkipValidator`.

Checked against the Java: `TinyTreeReferenceTests` builds the trees of
`TinyTreeReference.inputs.txt` and compares their arrays, every node's answers (names, values,
typed values, base URIs, IDs, namespaces, all axes through the tiny tree's own iterators,
document order) and copies into new trees with what Saxon's Java tiny tree says, as well as
`JavaUri` with `java.net.URI`. `NodeReferenceTests` also runs the node-model checks on the
port's tiny tree. The W3C tests that use a DTD's IDs, external DTDs and external entities
(`id-*`, `include-0101`, `include-0102`, `copy-1201`, `resolve-uri-021`, `parse-xml-010`) pass,
as with the Java.

Java bugs not kept (each has a test in `TinyTreeTests`, and was checked against the Java
reference build; details in [SAXON-BUGS.md](SAXON-BUGS.md)):

- `event/ReceivingContentHandler.makeAttributeMap` throws `IllegalStateException` for a
  NOTATION attribute when `RETAIN_DTD_ATTRIBUTE_TYPES` is on; the port gives it no type
  (untyped atomic), as for CDATA. (SAXON-BUGS.md 116)
- `tree/tiny/TinyTree.addNode` holds a node's depth in a `short` and lets it wrap round, so a
  document nested more than 32,767 deep builds into a tree that is silently wrong (`count(//*)`
  stops at 32,767, and copying the document writes start tags with no end tags); the port
  refuses the document with an error. The test is `DeepRecursionTests`'. (SAXON-BUGS.md 156)

### `net.sf.saxon.query`, and global variables and user functions: XQuery's front end

Ported: the query API (`StaticQueryContext`, `DynamicQueryContext` and `XQueryExpression`,
the parts that compile a query and iterate over its result), `QueryModule` (the static
context of a main module), `XQueryParser` for the prolog (version and encoding, every setter,
namespace and default namespace declarations, decimal formats, options, `declare variable`,
`declare context item`, `declare function` with annotations, and `import schema`, which gives
XQST0009 in Saxon-HE as in the Java) and the query body, with the string literals, entity and
character references XQuery has; `XQueryFunction`, `XQueryFunctionLibrary`,
`ImportedFunctionLibrary`, `UndeclaredVariable`, `Annotation` and `AnnotationList`; and,
outside `query`, what they need: `UserFunctionCall`, `GlobalVariable`, `GlobalParam` and
`GlobalVariableReference`, `Bindery`, `GlobalParameterSet`, `GlobalContextRequirement`, the
late binding of function calls (`DraftFunctionCall` and `DraftFunctionReference`), the
function annotation handlers of `lib`, and `Executable`'s and `Controller`'s parts for queries.

As in Saxon 13, a function call in a query is bound late: the parser makes a draft call,
which is bound when it is simplified, so a function can be called before it is declared, and
functions can call each other. Global variables can also be referred to before they are
declared, and circular references are found as the Java finds them (XPST0008, XQDY0054).

Shape (idiomatic .NET, same behaviour):

- `StaticQueryContext.WarningHandler` is the `Sxpath.WarningHandler` delegate (stderr by
  default), as for XPath. Without an error reporter, a static error is thrown with its own
  message: the Java reports some (a duplicate namespace prefix, say) to the error reporter
  and throws "One or more static errors were reported during query analysis" with the first
  one's code. The codes are the same. With an error reporter (`StaticQueryContext.ErrorReporter`,
  which `XQueryCompiler` sets), the error that ends compilation is reported to it once. As in the
  Java, after an error that has been reported in the prolog (a duplicate namespace prefix, or a
  module that can't be imported), the parser skips to the next `;` and goes on, so the errors in
  later declarations are reported too; the first error is then thrown. A library module with
  errors throws its first one.
- `Annotation.GetHashCode` uses the name only (parameters are compared by `Equals`), so that
  annotations with equal parameters hash alike.
- The context value is a single item, as in XQuery 3.1; XQuery 4.0's sequences as the context
  value (the Java's `Parcel`) aren't ported.
- `UserFunctionCall` checks the stack before each call (`StackGuard.Check`: see "Deep recursion")
  and raises `XPathException.StackOverflow` (SXLM0001), because .NET can't catch a stack
  overflow the way the Java catches `StackOverflowError`. `UserFunction.Call` checks too, for
  the calls that don't come through `UserFunctionCall` (an inline function that calls itself,
  a call from a higher-order function), which the Java leaves to end in a
  `StackOverflowError`. Calls in a tail position don't use
  the stack (`TailCallLoop`, below), so a tail-recursive function can recurse as deep as it
  likes; other calls recurse as deep as the thread's stack allows: thousands of calls with a
  1 MB stack, about ten thousand with Linux's 8 MB.
- Tail calls are ported as in the Java (optimizer option `t`, on by default): when a function
  is compiled, `Expression.MarkTailFunctionCalls` marks the user function calls in a tail
  position of its body (through `if`/`switch`/`typeswitch` branches, `let`, and a `for` over
  at most one item), and a body with any is wrapped in a `TailCallLoop`. A marked call doesn't
  call: it puts its arguments in the stack frame and asks the loop
  (`XPathContextMajor.RequestTailCall`) to evaluate the body again, or the other function's
  body. A tail call on another function still uses some stack, as in the Java, so mutual
  recursion is limited by the stack. `A and f(...)`, with `f` a user function returning a
  boolean, is rewritten as `if (A) then f(...) else false()` so that the call is a tail call.
- Error messages that name a module with no system id say "null", as the Java prints it.

FLWOR expressions are in `net.sf.saxon.expr.flwor`, below.

Node constructors are in `net.sf.saxon.expr.instruct`, below.

Not ported: memo functions (the parser ignores `saxon:memo-function` with Saxon-HE's warning),
XQuery Update (which Saxon-HE hasn't got either), and annotation assertions in function types
(`%a function(...)` is parsed and the annotations are dropped, as Saxon-HE's only annotation
handler accepts every assertion).

Checked against the Java: `QueryReferenceTests` compiles and runs each query of
`QueryReference.inputs.txt` and compares its result, or its error code and message, with what
Saxon's Java XQuery API gives (`tools/reference/QueryReference.java`). QT3's XQuery tests run
with `--xquery` (TESTING.md).

Java bugs not kept (each has a test in `XQueryTests` or `XsltTests`, and each was checked against
the Java reference build; details in [SAXON-BUGS.md](SAXON-BUGS.md)):

- `StaticQueryContext.declareGlobalVariable` makes a literal with no retained static context,
  so any query compiled with a variable whose value is a node throws `NullPointerException`;
  the port gives the value the module's static context.
- `XQueryParser.processPreamble` throws `NullPointerException` for a relative default
  collation when there's no static base URI; the port leaves it unresolved, which gives XQST0038.
- `XQueryParser.readCollationName` throws `NullPointerException` for a relative collation in
  `order by` when there's no static base URI; the port leaves it unresolved, which gives XQST0076.
- `XQueryParser.parseOptionDeclaration` warns that `declare option saxon:memo-function "true"`
  is ignored under Saxon-HE, then makes the next function a memo function anyway; the port
  ignores it, as the warning says.

### `net.sf.saxon.expr.flwor` and XQuery's `order by`: FLWOR expressions

Ported: `FLWORExpression` (`FlworExpression`) and its clauses: `for` (with `at`, `as` and
`allowing empty`), `let`, `where`, `count`, `order by`, `group by`, and sliding and tumbling
windows (`ForClause`, `LetClause`, `WhereClause`, `CountClause`, `OrderByClause`,
`GroupByClause`, `WindowClause`), each with its tuple stream (`TuplePull` and the
`…ClausePull` classes) in pull mode and its push stream (`TuplePush`, `ReturnClausePush` and the
`…ClausePush` classes) in push mode, `TupleExpression`, `Tuple` (`FlworTuple`), `LocalVariableBinding`,
`OuterForExpression`, and the optimizer's rewrites (inlining `let`, moving `where` conditions
into `for` clauses as predicates, and turning a FLWOR of plain `for` and `let` clauses into
nested `for` and `let` expressions). From `expr.sort`: `SortKeyDefinition`,
`SortKeyDefinitionList`, `ObjectToBeSorted`, `ItemToBeSorted` and `EmptyGreatestComparer`;
from `expr`: `ItemTypeCheckingFunction`. `XQueryParser` parses every XQuery 3.1 clause, with
the Java's checks and messages (XQST0089, XQST0094, XQST0103, XQST0076, SXWN9039).

Shape (idiomatic .NET, same behaviour):

- Both evaluation modes are ported: a FLWOR expression is pulled where its items are wanted
  one at a time and pushed where its result goes to an outputter (an element's content, a
  query's result), as in the Java. `FLWORExpression.returnPushEvaluator` (kept for Saxon-EE's
  bytecode) isn't: the push elaborator holds the return clause's evaluator.
- `GroupByClausePush` gives its groups in the same order as `GroupByClausePull` (below).
- `TupleExpression.evaluateItem` is `EvaluateTuple`, as a tuple isn't an item here
  (`FlworTuple<T>` holds the values); `EvaluateItem` throws `NotSupportedException`.
- `OrderByClausePull` sorts with the stable sort `fn:sort-by` uses (`SortBy.StableSort`),
  which makes the same comparisons as Java's `List.sort`, so values that can't be compared give
  the same XPTY0004 message.
- `ItemTypeCheckingFunction` is a class with `MapItem`, not an `ItemMappingFunction`, and the
  window clause runs it over a window's items directly.
- `WindowClause.copy` shares the original's variables, as the Java does.

Differences:

- The order of the groups of `group by` is implementation-dependent. The Java's comes from a
  `HashMap`; the port's groups come in the order of their first tuples. Queries that need an
  order say `order by` after `group by` (as QT3's tests do).
- A sort key with a `data-type` (XSLT's `xsl:sort`) uses `TextComparer` or `NumericComparer`
  (`NumericComparer11` for XSD 1.1), ported with XSLT.

Saxon's `trace` clause (`for $x in 1 to 3 trace $x return $x`) is ported as
`DiagnosticClause`, `DiagnosticClausePull` and `DiagnosticClausePush`: it writes each tuple's
items to the trace function's destination, labelled `FLWOR<-` when pulled and `FLWOR->` when
pushed (the `Query` command's top-level expression, for one), as in the Java.

Not ported yet: XQuery 4.0's clauses (`for member`, `for key`/`value`, `while`, and
destructuring `let`), which throw `NotSupportedException`; and `FLWORExpression`'s streaming. The tracing code injector is ported (`TraceClause`,
`TraceClausePull`, `TraceClausePush` and `ClauseInfo`; see `trace`).

Checked against the Java: the FLWOR, `order by`, `group by` and window sections of
`QueryReference.inputs.txt`; QT3's `prod-ForClause`, `prod-LetClause`, `prod-WhereClause`,
`prod-CountClause`, `prod-OrderByClause`, `prod-GroupByClause` and `prod-WindowClause` tests.

Java bugs not kept (each has a test in `XQueryTests`, and each was checked against the Java
reference build; details in [SAXON-BUGS.md](SAXON-BUGS.md)):

- `WindowClausePull.nextTuple` reads a base iterator it never made when the clauses before give
  no tuples, and throws `NullPointerException`; the port gives no tuples.
- `WindowClausePull.nextTuple` checks a window against the window variable's type only when it
  passes the window to `despatch`, so a window that ends in the same step as an earlier one is
  given out unchecked; the port checks every window before giving it out.
- `DiagnosticClausePull.nextTuple` (and `DiagnosticClausePush.processTuple`) writes to the trace
  function's destination without testing for null, so a `trace` clause fails with
  `NullPointerException` when the destination is set to null; the port writes nothing, as
  `fn:trace` does (the test is in `PortGapTests`).

### `net.sf.saxon.expr.instruct` and `event`: node constructors and push evaluation

Ported: the instructions that make nodes, `ParentNodeConstructor`, `ElementCreator`,
`FixedElement`, `ComputedElement`, `DocumentInstr`, `SimpleNodeConstructor`, `AttributeCreator`,
`FixedAttribute`, `ComputedAttribute`, `ValueOf` (text nodes), `Comment`,
`ProcessingInstruction` and `NamespaceConstructor`, with `CopyOf` (for `declare copy-namespaces
no-preserve`) and `Block.mergeAdjacentTextInstructions`; from `event`, the `Outputter`
(`IOutputter` and `AbstractOutputter`), `ComplexContentOutputter`, `SequenceCollector` and
`NoOpenStartTagException`; from `expr.elab`, `PushEvaluator`, `PushElaborator`,
`ComplexNodePushElaborator` and `SimpleNodePushElaborator`; from `lib`, `StandardURIChecker`
(`StandardUriChecker`). `XQueryParser` parses every XQuery 3.1 node constructor: direct
elements (attributes with enclosed expressions, namespace declarations, entity and character
references, CDATA sections, boundary space, nested elements), direct comments and processing
instructions, and the computed `document`, `element`, `attribute`, `text`, `comment`,
`processing-instruction` and `namespace` constructors, with the prolog's construction mode,
`copy-namespaces` and boundary-space settings. `XPathParser` gets the Java's `scanOnly` mode
(`ScanOnly`), which reads an attribute's enclosed expressions before the namespaces of the same
start tag are known.

Shape (idiomatic .NET, same behaviour):

- The Java's `Outputter` is the interface `IOutputter` (over `IReceiver`) with the base class
  `AbstractOutputter`; its `namespace` method is `DeclareNamespace` (CA1716).
- `ParentNodeConstructor` keeps the validation mode and type rather than a `ParseOptions`,
  as Saxon-HE has no schemas.
- `StandardUriChecker` caches up to 50 valid URIs per thread in a set it clears when full,
  where the Java keeps the 50 most used: only valid values are cached, so the answers are the same.
- `ComputedElement` has the name computation of the Java's push elaborator only; the Java's
  copy in `getElementName` is for streaming.

Differences:

- Push evaluation is ported where nodes are made, for `for` and FLWOR expressions
  (`ForExpression`, `OuterForExpression`, `FLWORExpression`), user function calls
  (`UserFunctionCall`, which runs the body in push mode through `UserFunction.Process`), type
  checks (`ItemChecker` and `CardinalityChecker`, which check the items as they are written,
  through `TypeCheckingFilter`), paths (`SlashExpression`), variable references and literals.
  In the Java every elaborator can push; here `Elaborator.ElaborateForPush` defaults to reading
  the pull function and appending each item, which is what the Java's own push evaluators do
  for the rest (a `SystemFunctionCall` pushes for real only for a `PushableFunction`:
  `concat`, `string-join`, `unparsed-text` and `xml-to-json` write their string to the
  outputter's string receiver, and `xsl:value-of` streams such a string into its text node,
  as in the Java). The constructors, `Block`, `CopyOf` and those expressions push for real. A constructed child is
  therefore sometimes built as a tree of its own and then copied into its parent, where the
  Java writes it to the parent's tree directly; the result is the same, as the copy inherits
  the parent's namespaces as the Java's tree does. As in the Java, a push function returns
  null or a tail call (`ITailCall`, the Java's `TailCall`): a template call in a tail position
  that the caller must make (`Expression.DispatchTailCall`) or return to its own caller.
  `Block` returns its last child's, `Choose`, `LetExpression` and `SourceDocument` their
  action's, and `ForEach` its action's when the instruction was marked as containing a tail
  call (a `select` of at most one item); the other instructions make it themselves.
- `CopyOf` pulls its copies by pushing them into a sequence, as the Java does when it
  validates: the Java's virtual copies (`VirtualCopy`) aren't ported.

Not ported: validation (strict, lax and by type, and the schema parts of `FixedElement`,
`CopyOf` and `AttributeCreator`, which throw `NotSupportedException`; Saxon-HE has no schemas),
`cdata` on `ValueOf` (XSLT), copying line numbers, streaming, and
XQuery 4.0's deep update (`update map`, `update array`).

With XSLT: a temporary tree that holds only text (`<xsl:variable name="v">text</xsl:variable>`)
is a `TextFragmentValue`, a lighter document node holding one text node, as in the Java (so
`generate-id` gives the Java's `tt`-numbered identifiers for it). `ElementCreator`'s check that
an element needn't be validated lets strip and preserve through, as Saxon-HE's schema
(`MinimalSchema.getElementValidator`) does nothing for them. `ValueOf` takes a null select,
which `xsl:value-of` with content sets later, as the Java does.

Checked against the Java: the node constructor sections of `QueryReference.inputs.txt`, and
QT3's XQuery tests, which now check `assert-xml` (the driver serializes the result and compares
it with `fn:deep-equal` when the text differs): the constructor tests (`prod-DirElemConstructor`,
`prod-CompElemConstructor` and the rest) all pass.

Java bugs not kept (each has a test in `XQueryTests`, and each was checked against the Java
reference build; details in [SAXON-BUGS.md](SAXON-BUGS.md)):

- `ProcessingInstruction`'s XQuery push elaborator drops the data `checkContentXQuery` returns,
  so a processing instruction made inside an element keeps the leading whitespace the
  specification removes; the port uses the checked data.
- `NamespaceConstructor`'s elaborators drop the prefix `checkPrefix` returns, so a computed
  prefix keeps its surrounding whitespace (`namespace {" p "} {...}` makes the prefix " p ");
  the port uses the checked prefix.
- `ForEach.typeCheck` replaces the instruction by an empty sequence when its select's item type
  is `ErrorType`, which is the type of an expression that always fails as well as of an empty
  one, so `xsl:for-each select="error(...)"` outputs nothing instead of failing (80); the port
  drops only an empty select.
- `ItemChecker`'s and `CardinalityChecker`'s push elaborators look through each other (an item
  check of a cardinality check, or the other way round) to check both in one
  `TypeCheckingFilter`, but when the expression inside can't be pushed they pull it without
  the check they looked through, so a function declared `as element()` whose body is a path
  that gives two elements returns both when its result is pushed (136); the port pulls the
  whole checked expression.

### `net.sf.saxon.query` and `expr`: try/catch, typeswitch, switch, string constructors and module imports

Ported: from `expr`, `TryCatch`, `SwitchCaseComparison` and `SwitchCaseComparer`; from
`functions.registry`, `saxon:dynamic-error-info` (`VendorFunctionSetHE.DynamicErrorInfoFn`),
which the error variables (`$err:code` and the rest, with `$err:stack-trace` and `$err:map` from
the stack-trace diagnostics below) compile to, with the current exception
of `XPathContextMajor` (`CurrentException`); from `query`, `QueryReader` and the rest of
`XQueryParser` and `QueryModule` for library modules (`parseLibraryModule`,
`applyModuleImport`, `makeQueryModule`); from `lib`, `ModuleURIResolver`
(`IModuleUriResolver`) and `StandardModuleURIResolver`. `XQueryParser` parses `typeswitch`
(to a `let` and a chain of `instance of` tests, as the Java does), `switch` (to a `let` and a
`Choose` of `SwitchCaseComparison`s, which the optimizer can make a switch), `try`/`catch`,
string constructors (to `concat()` of the parts and `string-join()` of each enclosed
expression), extension expressions (Saxon-HE recognizes no pragma, so the expression is its
fallback; a Saxon pragma gets the Java's warning), `validate` (XQST0009, as Saxon-HE has no
schemas), and the `as` type of a quantified expression's variables. `StaticQueryContext` gets
`ModuleUriResolver`, and `Configuration` gets `StandardModuleUriResolver` and
`XQueryMultipleModuleImports` (Feature.XQUERY_MULTIPLE_MODULE_IMPORTS).

Shape (idiomatic .NET, same behaviour):

- `QueryReader` reads a module's whole stream into memory to look at its first 100 bytes,
  where the Java marks and resets the stream; the encoding is then read with the port's Java
  character sets (`JavaCharsets`), replacing bytes it can't decode as Java's
  `InputStreamReader` does.
- `TryCatch.CatchClause` is a class rather than a record, for .NET Framework 4.8.
- `GenericAtomicComparer.ProvideContext` and `ComparesEqual` are virtual, for
  `SwitchCaseComparer`.

Differences:

- `TryCatch`'s push evaluator is the Java's only for XSLT's `xsl:try` (`IsXsltTry`, new in the
  port): with `rollback-output="yes"` the `try` expression writes to an `OutputterEventBuffer`
  (with `OutputterEvent`, whose `AttributeEvent` and `NamespaceEvent` are the Java's `Attribute`
  and `Namespace`, renamed for .NET's naming rules), replayed when no error comes, so events
  keep their properties such as disabled output escaping; with `rollback-output="no"` it
  writes through an `EventMonitor`, and an error after some output is XTDE3530. XQuery's `try`
  pushes through the pull evaluator, which evaluates the `try` expression eagerly; see bug 71
  below for the one case where that changes the result.
- An error in an imported module is thrown at once. The Java reports it to the module's error
  reporter and goes on, and fails at the end with "Static errors were reported", whose code is
  the first error's.
- Found while porting this, not a bug in the Java: `BuiltInAtomicType.HasSubType` was missing
  the Java's case for `xs:error` (a subtype of every atomic type), so atomizing an expression
  whose static type is the empty sequence, such as a global variable bound to `()`, failed with
  FOTY0012. And the fix for bug 64 gave a declared node value the main module's shared
  retained static context, made before the prolog's namespaces were declared, so a query with
  such a variable couldn't call a function by a prefix the prolog declared; it now gets a
  context of its own.

Not ported: separately compiled query libraries (`QueryLibrary`), the validating
pragma `saxon:validate-type` and the `validate` expression (Saxon-EE), `xsl:break` inside
`xsl:try`, the error reporter that filters out caught errors, and the
`finally` clause's XQuery 4.0 checks beyond the Java's (Saxon-HE has no XQuery 4.0).

Checked against the Java: the try/catch, typeswitch, switch, string constructor, pragma,
quantified expression and validate sections of `QueryReference.inputs.txt`;
`ModuleImportTests`, whose answers were checked against the Java's query API on the same
module files; and QT3's XQuery tests, which now run the test cases with library modules: the
sets for these expressions (`prod-TryCatchExpr`, `prod-TypeswitchExpr`, `prod-SwitchExpr`,
`prod-StringConstructor`, `prod-ExtensionExpr`, `prod-ModuleImport`, `prod-QuantifiedExpr`)
all pass.

Java bugs not kept (each has a test, and each was checked against the Java reference build;
details in [SAXON-BUGS.md](SAXON-BUGS.md)):

- `TryCatch`'s push elaborator writes the `try` expression's result straight to the output,
  and in XQuery an error after some of it fails with XSLT's XTDE3530 instead of being caught
  (`<a>{try { (1, error()) } catch * { 2 }}</a>`); the port catches it.
- `TryCatch`'s pull elaborator evaluates the `try` expression "eagerly" but doesn't
  materialize the result, so when the optimizer has lifted part of it out of a loop into a
  variable that must be evaluated lazily, the error comes after the `try` and isn't caught
  (`count(try { for $x in 1 to 3 return 1 div 0 } catch * { 'c' })` fails with FOAR0001); the
  port materializes it inside the `try` and gives 1.
- `XPathParser.resolveVariableReference` takes any variable whose local name is `code`,
  `value` and so on for the error variable in a `catch` clause, in any namespace, so a global
  `$code` can't be read there and an undeclared `$code` isn't an error; the port matches the
  whole name.
- `StandardModuleURIResolver.resolveModuleURI` returns a module source it couldn't open, so a
  module that can't be found fails with an I/O error that has no error code instead of
  XQST0059; the port gives XQST0059.

### `net.sf.saxon.pattern`: XSLT match patterns

Ported: `Pattern` (as `MatchPattern`), `PatternParser`, `PatternMaker`, `NodeTestPattern`,
`AnchorPattern`, `UniversalPattern`, `ItemTypePattern`, `PatternWithPredicate`
(`IPatternWithPredicate`), `BasePatternWithPredicate`, `BooleanExpressionPattern`,
`VennPattern`, `UnionPattern`, `IntersectPattern`, `ExceptPattern`,
`AncestorQualifiedPattern`, `GeneralNodePattern`, `GeneralPositionalPattern`,
`SimplePositionalPattern`, `NodeSetPattern` and `PatternThatSetsCurrent`; with them
`Expression.toPattern` and its overrides, `expr.AttributeGetter` and the rest of
`Atomizer.optimize`'s rewrites (which make `data(@a)` an `AttributeGetter`), `functions.Current`
(only its name and the error for a call that wasn't bound), and `ExpressionTool`'s
`getAxisNavigation` and `callsFunction`.

Shape (idiomatic .NET, same behaviour):

- The Java's `Pattern` is `MatchPattern`, as a C# type can't share the name of its namespace
  `Sagain.Pattern`.
- `simplify`, `typeCheck`, `optimize` and `copy` return a `Pattern` in the Java (covariant
  overrides of `Expression`'s); .NET Framework 4.8 has no covariant returns, so a pattern has
  `SimplifyPattern`, `TypeCheckPattern`, `OptimizePattern` and `CopyPattern`, and `Expression`'s
  methods, sealed in `MatchPattern`, call them. `Expression.Dependencies` is virtual, as a
  pattern's are its own (`Pattern.getDependencies`).
- A recoverable dynamic error in a pattern is written as a warning to the configuration's
  logger, where the Java's `handleDynamicError` sends it to the error reporter.
- `AttributeGetter` reads the attribute with `INodeInfo.GetAttributeValue`, with the same
  result as the Java's attribute map lookup.

Not ported: streaming (`StreamingFunctionArgumentPattern`, the
streamability checks), `JNodePattern`, `SelectorTest` and `RawSelectorNodeTest` (XSD
identity constraints, Saxon-EE), the optimizer's indexing of `NodeSetPattern` (Saxon-EE), and,
until the parts of XSLT they need are ported, patterns using `key()` (`KeyFn`) and the checks
on `current-group()` and `current-grouping-key()`. Schema-typed patterns (`element(*, T)` for a
user-defined type) need schemas, which Saxon-HE doesn't have.

Checked against the Java: `PatternReference.inputs.txt`, about 280 patterns (paths, axes,
predicates, positional patterns, unions, intersections and exceptions, type patterns, `id()`,
`element-with-id()`, `doc()` and `root()` patterns, `.[…]` predicate patterns and the static
errors), each parsed, type-checked and optimized by `tools/reference/PatternReference.java`,
which prints the pattern's class, its reconstructed text, its default priority, its `UType`
and item type, and which nodes of a document it matches; and `PatternTests`. QT3's XPath and
XQuery results are unchanged.

Java bugs not kept: none found so far.

### `net.sf.saxon.trans`, `trans.rules` and `expr.instruct`: modes and template rules

Ported: from `trans`, `Mode`, `SimpleMode`, `RecoveryPolicy`, `Visibility`,
`VisibilityProvenance` and, in part, `XsltController`; from `trans.rules`, `Rule`, `RuleChain`,
`RuleSearchState`, `RuleTarget` (`IRuleTarget`), `RuleManager`, `BuiltInRuleSet`
(`IBuiltInRuleSet`), `BuiltInRules`, and the built-in rule sets `TextOnlyCopyRuleSet`,
`ShallowCopyRuleSet`, `DeepCopyRuleSet`, `ShallowSkipRuleSet`, `DeepSkipRuleSet`, `FailRuleSet`
and `RuleSetWithWarnings`; from `expr`, `Component`, `ComponentBinding` and
`ComponentInvocation` (`IComponentInvocation`); from `expr.instruct`, `TemplateRule`,
`NamedTemplate`, `ParameterSet`, `WithParam`, `LocalParam`, `ITemplateCall`,
`ApplyTemplates`, `CallTemplate`, `ApplyNextMatchingTemplate`, `NextMatch` and `ApplyImports`;
from `expr.parser`, `Optionality`. The dynamic context gets what XSLT keeps in it: the
parameters and tunnel parameters of the current template, the current mode, template rule and
component, `useLocalParameter` and `getTargetComponent`. `Actor` gets its declaring component,
declared visibility and push evaluator; `Instruction` gets `assembleParams` and
`assembleTunnelParams`; `PipelineConfiguration` gets its dynamic context; `Configuration` gets
`makeMode` and `makeTemplateRule`; and `Controller` gets `getRuleManager`.

Shape (idiomatic .NET, same behaviour):

- A `RuleManager` can be made from a configuration alone (for tests, such as `ModeReference`),
  as well as for a `StylesheetPackage` as in the Java, when it adds each mode's component to
  the package. `SimpleMode.AddRule` and `RuleManager.RegisterRule` take the import
  precedences where the Java takes the `StylesheetModule` they come from.
- Tail calls are ported as in the Java: `xsl:apply-templates`, `xsl:call-template` and
  `xsl:next-match` in a tail position of a template (marked by `StyleElement.MarkTailCalls`
  through `xsl:choose`, `xsl:if` and an `xsl:for-each` over at most one item) return an
  `ApplyTemplatesPackage`, `CallTemplatePackage` or `NextMatchPackage` instead of calling;
  `TemplateRule.ApplyLeavingTail`, `NamedTemplate.Expand` and `Mode.ApplyTemplates` pass it
  back, and the caller makes it from lower down the stack, so tail recursion through templates
  runs in a fixed amount of stack. `Mode.ApplyTemplates` makes each item's tail call before
  moving to the next item, and returns the last item's (it looks ahead to see which is last).
  While a trace listener is on, `Mode.ApplyTemplates` makes the tail calls at once, as in the
  Java. Recursion that isn't in a tail position uses the .NET stack, and .NET can't catch a
  stack overflow, so `Mode.ApplyTemplates` and `CallTemplate` check the stack before going
  deeper and raise the Java's SXLM0001 ("Deep recursion", above). The check in
  `Mode.ApplyTemplates` also covers the built-in rules, so the identity transformation
  (`on-no-match="shallow-copy"`) of a document too deep for the stack fails with SXLM0001
  where the Java ends in a `StackOverflowError`.
- Warnings (an ambiguous rule match, XTDE0540, and `warning-on-no-match`, XTDE0555) go to the
  configuration's logger, where the Java sends them to the controller's error reporter.
- `Mode.RuleAction` is an `Action<Rule>`, and a rule filter a `Func<Rule, bool>`. The built-in
  rule sets share a helper that applies templates to a node's children or attributes, which
  the Java repeats in each, and `xsl:next-match` and `xsl:apply-imports` share one that applies
  the chosen rule.
- `WithParam`'s helpers take and return lists where the Java's take arrays.
- A `LocalParam` used in an indexed filter is evaluated eagerly, as Saxon-EE's
  `IndexedVariableEvaluator` isn't ported. As in the Java, `xsl:param` and `xsl:with-param`
  are evaluated in temporary output state, so `xsl:result-document` reached from them is
  XTDE1480 (see the stylesheet compiler).
- `SimpleMode.GetRule` matches each rule with the major context of the context it's given,
  where the Java casts the context to a major context (the same object when, as always,
  it's given one).

Not ported: streaming, the XSLT 4.0 `on-no-match=
"shallow-copy-all"` and `xsl:mode/@as` (`ShallowCopyAllRuleSet`, `RuleSetWithTypeCheck`: both
throw `NotSupportedException`), the rule optimizer hooks (which do nothing in Saxon-HE), and the
rest of `XsltController` (result documents, attribute sets, the principal output gatekeeper),
which comes with the instructions that use it.

Checked against the Java: `ModeReference.inputs.txt`, about 40 small tests that build modes,
template rules and named templates with `tools/reference/ModeReference.java` as the stylesheet
compiler would, and about 100 applications of templates (TESTING.md lists what they cover),
every one answering as the Java does; and `ModeTests`.

Java bugs not kept: none found so far.

### `net.sf.saxon.tree.linked`: the linked tree

Ported: all of `tree.linked` (`NodeImpl`, `ParentNodeImpl`, `DocumentImpl`, `ElementImpl`,
`AttributeImpl`, `TextImpl`, `CommentImpl`, `ProcInstImpl`, `AttributeMapWithIdentity`,
`LineNumberMap`, `SystemIdMap`, `NodeFactory` as `INodeFactory`, `LinkedTreeBuilder`,
`LinkedBuilderMonitor`, `TreeEnumeration` and the axis enumerations, `AttributeAxisIterator`).
With it: `tree.util.SteppingNode` (`ISteppingNode`) and `SteppingNavigator`, which walk the
descendant axis; `om.MutableNodeInfo` (`IMutableNodeInfo`, now implemented by `Orphan` too) and
`MutableDocumentInfo` (`IMutableDocumentInfo`), the update operations XQuery Update needs; and
`om.TreeModel`, the choice of tree to build, with `Configuration.BuildDocumentTree` taking one.
The stylesheet compiler builds stylesheets as linked trees, with its own node factory.

Shape (idiomatic .NET, same behaviour):

- Getters and setters are properties where they're plain (`Parent`, `FirstChild`,
  `NextSibling`, `SiblingPosition`, `PhysicalRoot`, `IsImaginary`, `NodeFactory`,
  `AllocateSequenceNumbers`, `CurrentParentNode`); those that do more stay methods
  (`DocumentImpl.SetConfiguration` also allocates the document number; `SetBaseUri`, because
  `BaseUri` is the node's computed base URI). `ElementImpl.initialise` is `Initialize`.
- The Java's package-private and protected members that other classes of the package use are
  `protected internal` (`RawParent`, `SetSiblingPosition`, `GetNthChild`, `AddChild`,
  `RawSequenceNumber`, `SequenceNumber`) or `internal` (the document's location and ID tables).
- The child axis of a parent node is an override of `IterateChildAxis`, where the Java's
  `NodeImpl` tests for a `ParentNodeImpl` and calls its `iterateChildren`.
- The Java synchronizes `ParentNodeImpl.addChild` and `compact`, which only a builder calls
  while it builds the tree; they aren't locked here. The update methods
  (`InsertChildrenAt`, `ReplaceChildrenAt`) lock the tree (one lock for the whole document,
  where the Java locks each parent node).
- `Builder.CurrentRoot` and `Builder.Durability` are virtual, for `LinkedTreeBuilder`'s
  overrides (the root of a tree built without a document node is its element; a mutable tree
  stays mutable).
- Java exceptions map as elsewhere: `IllegalArgumentException` is `ArgumentException`,
  `IllegalStateException` is `InvalidOperationException`, `UnsupportedOperationException` is
  `NotSupportedException`.
- A missing public identifier of an unparsed entity is kept as "", as for the tiny tree.
- `NodeImpl.generateId` for a node with no sequence number ends with the node's hash code,
  which in .NET is `RuntimeHelpers.GetHashCode` (another number than Java's
  `identityHashCode`, unique in the same way).

Kept as the Java has it: `LineNumberMap.getColumnNumber` searches the whole array, not just the
entries made, so until the tree is finished (when the array is trimmed) it can miss an entry;
nothing asks for a column number while the tree is being built. `ElementImpl` answers
`getDeclaredNamespaces` with all its in-scope namespaces. `NodeImpl.getSchemaType` is
`xs:untyped` for text, comments and processing instructions too.

Not ported: the space-stripping rule on `DocumentImpl` (it comes with whitespace stripping in
the push pipeline); the `LocationCopier` step in `LinkedTreeBuilder.open` (as in `TinyBuilder`);
and `SteppingNavigator`'s `FollowingElementStepper`, which nothing uses.

Checked against the Java: `LinkedTreeReferenceTests` parses the documents of
`LinkedTreeReference.inputs.txt` (the tiny tree's) into linked trees and compares every node's
answers (names, values, typed values, base URIs, generated IDs, sibling positions, the stepping
methods, namespaces, all axes through the linked tree's own iterators, document order, IDs),
copies into new linked trees with and without a document node, trees built from events with
locations (line numbers, system IDs, `xml:id`, nilled elements, elements at the top of an
entity, the builder monitor), and about 60 changes in place with what Saxon's Java linked tree
says: 36,603 answers. Comments and processing instructions are left out of the location checks
of parsed documents, as an `XmlReader` puts them elsewhere than SAX (see the tiny tree). And
`LinkedTreeTests`.

Java bugs not kept:

- `ElementImpl.delete` leaves the deleted element's descendants' IDs in the ID index
  (SAXON-BUGS.md, 74).
- `ParentNodeImpl.replaceChildrenAt` leaves an only child replaced by one node with that node's
  old sibling position (75).
- `ParentNodeImpl.convertForeignNode` numbers an element copied in from another tree model as a
  tree of its own, giving it another element's generated ID and the wrong document order (76).
- `DocumentImpl.registerID`, called before the ID index is built, makes an index with only the
  new ID (77).
- `LinkedTreeBuilder.getCurrentLeafNode` is null while the tree is built, so
  `LinkedBuilderMonitor` marks no text, comment or processing instruction (78).

### `net.sf.saxon.style`, `trans` and `expr.instruct`: the stylesheet compiler

Ported: the compiler's frame, `Compilation`, `CompilerInfo`, `StylesheetModule`,
`PrincipalStylesheetModule`, `StylesheetPackage`, `ComponentDeclaration`, `StyleNodeFactory`,
`StyleElement`, `UseWhenFilter` and `UseWhenStaticContext`, `ExpressionContext`,
`AttributeValueTemplate`, `TextValueTemplateNode`, `SourceBinding`, `DataElement`,
`AbsentExtensionElement` (with XSLT 4.0's extension instruction that has a named template's
name and calls it, its attributes giving the parameters), `LiteralResultElement` (with
simplified stylesheets) and `StylesheetFunctionLibrary`; the declarations `xsl:stylesheet`/`xsl:transform` (`XSLStylesheet`,
`XSLModuleRoot`), `xsl:include`, `xsl:import`, `xsl:template`, `xsl:function`, `xsl:variable`,
`xsl:param`, `xsl:mode`, `xsl:output`, `xsl:strip-space` and `xsl:preserve-space`,
`xsl:namespace-alias`, `xsl:decimal-format`, `xsl:global-context-item`; the instructions
`xsl:apply-templates`, `xsl:call-template`, `xsl:next-match`, `xsl:apply-imports`,
`xsl:with-param`, `xsl:for-each`, `xsl:sort`, `xsl:if`, `xsl:choose`, `xsl:sequence`,
`xsl:value-of`, `xsl:text`, `xsl:element`, `xsl:attribute`, `xsl:comment`,
`xsl:processing-instruction`, `xsl:namespace`, `xsl:document`, `xsl:copy`, `xsl:copy-of`,
`xsl:message`, `xsl:assert`, `xsl:try`/`xsl:catch`, `xsl:map`, `xsl:map-entry`,
`xsl:context-item` and `xsl:fallback`; keys (`xsl:key`, with `KeyDefinition`,
`KeyDefinitionSet`, `KeyIndex`, `KeyManager`, and the functions `key()` and `idref()`); XPath 1.0
compatibility mode (`TypeChecker10`, `GeneralComparison10`, `ArithmeticExpression10`), used by
a stylesheet or an instruction with `version="1.0"`; grouping (`xsl:for-each-group`, with the
group iterators of `expr.sort` and the functions `current-group()` and
`current-grouping-key()`); `xsl:analyze-string` with `xsl:matching-substring` and
`xsl:non-matching-substring`, and `regex-group()`; `xsl:number` (`NumberInstruction`,
`NumberSequenceFormatter`, `NumberFormatter`, and the `Navigator.getNumber...` methods);
`xsl:iterate` with `xsl:param`, `xsl:break`, `xsl:next-iteration` and `xsl:on-completion`
(`IterateInstr`, `LocalParamBlock`, `BreakInstr`, `NextIteration`); `xsl:perform-sort`;
`xsl:where-populated` (`WherePopulated`, `WherePopulatedOutputter`); `xsl:on-empty` and
`xsl:on-non-empty` (`ConditionalBlock`, `OnEmptyExpr`, `OnNonEmptyExpr`,
`SignificantItemDetector`); attribute sets (`xsl:attribute-set`, `AttributeSet`,
`UseAttributeSet`, and `use-attribute-sets` on literal result elements, `xsl:element` and
`xsl:copy`); character maps (`xsl:character-map`, `xsl:output-character`, and
`use-character-maps` on `xsl:output`); `xsl:fork` (`Fork`); `xsl:result-document`
(`ResultDocument`, `XSLResultDocument`, with `lib`'s `ResultDocumentResolver` and
`StandardResultDocumentResolver`, `serialize.PrincipalOutputGatekeeper`, the temporary output
state and current output URI of the dynamic context, and the function `current-output-uri()`);
accumulators (`xsl:accumulator`, `xsl:accumulator-rule`, `use-accumulators` on `xsl:mode`,
`copy-accumulators` on `xsl:copy-of`, the functions `accumulator-before()` and
`accumulator-after()`, and `expr.accum`: `Accumulator`, `AccumulatorRule`, `AccumulatorData`,
`AccumulatorManager`, `AccumulatorRegistry`, `IAccumulatorData`, `FailedAccumulatorData`,
`VirtualAccumulatorData` and `PathMappedAccumulatorData`); the functions `copy-of()`,
`snapshot()` (with `tree.wrapper`'s `VirtualCopy`, `SnapshotNode` and `VirtualTreeInfo`) and
`document()`; `PreparedStylesheet`; and the instructions they compile
to that weren't ported yet (`Copy`, `MessageInstr`, `SequenceInstr`, `SortExpression`, the
XSLT functions `current()`, `system-property()`, `element-available()` and the rest). The
`XsltController` gets the initial template and its parameters, `applyTemplates` to a sequence
and `callTemplate`, and messages (`StandardMessageHandler`); the `Controller` gets source
documents with the stylesheet's whitespace stripping (`makeSourceTree`, `Stripper`,
`SelectedElementsSpaceStrippingRule`, `StylesheetSpaceStrippingRule`), which `doc()` uses too.

Shape (idiomatic .NET, same behaviour):

- `expr.instruct.Copy` is `CopyInstr`, as `Copy` is a method of every expression.
- `XsltController.MessageHandler` is an `Action<Api.Message>` (the Java's
  `Consumer<Message>`).
- `Compilation`'s record classes are a small class and a value tuple (records need
  `IsExternalInit`, which .NET Framework 4.8 lacks).
- `StyleElement.ObjectName` and `ProcessStandardAttributes` are virtual, for the overrides of
  `xsl:mode` and literal result elements, where the Java's subclasses shadow them.
- A `RuleManager` made for a package adds each mode's component to it, as the Java does, so a
  stylesheet's modes are found through the package's component index.
- A function call (`UserFunctionCall`) is a component invocation, as in the Java: in a
  stylesheet it is bound through a binding slot, and the called function becomes the current
  component, so that a `xsl:call-template` in a function body finds its template. A function's
  new context starts with its own component current (`UserFunction.makeNewContext`). References
  to global variables and functions (`GlobalVariableReference`, `UserFunctionReference`) are
  component invocations too, so a package that uses another can override what they refer to.
- Memo functions (`expr.instruct.MemoFunction`): an `xsl:function` with `cache="yes"` or
  `new-each-time="no"` is made by `Configuration.NewUserFunction` as a `MemoFunction`, which
  keeps the results of calls for the transformation (as the controller's user data, as in the
  Java), holding temporary nodes among the arguments as surrogates. Two differences: a cache
  entry is built before it goes into its bucket, where the Java adds each argument as it goes,
  so an argument it can't cache (a streamed or mutable node, which Saxon-HE's stylesheets
  don't seem to pass) leaves part of an entry behind. As in the Java, a memo function called
  where its result is pushed (`<xsl:sequence select="f:m(1)"/>` in a sequence constructor)
  doesn't use the cache: `UserFunction.Process` runs the body again (seen in its
  `xsl:message` output; the result written is the same). `saxon:memo-function` is ignored, as in Saxon-HE, and so is the
  `saxon:memo-function` annotation the Java adds to the function (function annotations of
  `xsl:function` aren't ported).
- A key's index that can be shared between transformations is held against its document in a
  `ConditionalWeakTable`, which keeps it while the document lives; the Java uses a weak hash
  map and keeps the index alive with the document's (or the document pool's) user data.
  `saxon:range-key` is a static error, as in SaxonCS.
- The key behind `idref()` selects nodes with the predicate `saxon:is-idref()`, which the Java
  calls as an integrated extension function; extension functions aren't ported, so it is a
  plain expression (`Functions.IsIdRef`). `idref()` finds attributes that the parser marks
  as IDREF or IDREFS from the DTD (see `tree.tiny`).
- `KeyFn.getOrigin` turns XPDY0002 into XTDE1270 when the third argument "is a
  `RootExpression`": the argument is a value, never an expression, so the branch never runs and
  isn't ported. `KeyFn.search` makes and drops a filtered sequence for a single sought value
  when the origin isn't the document node, then finds the same nodes by the general route,
  which the port does directly.
- `Block.staticTypeCheck` in compatibility mode takes the first item of a sequence where one
  item is wanted; the earlier port of `Block` had left that branch out.
- `SortedIterator` exposes what `SortedGroupIterator` needs (its base iterator, context,
  comparers and sort-key evaluator, and building its array) as protected members, where the
  Java uses package-private fields.
- `LetExpression` gets a push elaborator, as in the Java, so that an instruction after a local
  variable writes to the output with its options, such as disabled output escaping (the earlier
  port pulled the action, which lost them).
- `ParentNodeConstructor.Operands()` returns the content, as the Java's does; the earlier port
  had it only in some subclasses, so a local variable used inside `xsl:copy` got no slot.
- `AnalyzeString.precomputeRegex` puts the regex compiler's exception in the message with
  Java's `toString()`, its class name and message; the port's class name is
  `Sagain.Trans.XPathException`.
- `xsl:iterate` runs as a loop with the Java's tail-call protocol (`XPathContextMajor`'s
  `requestTailCall`, with the marker interface `ITailCallInfo` from `TailCallLoop`), so
  `xsl:next-iteration` and `xsl:break` don't grow the stack. As
  in the Java, a `xsl:break` inside `xsl:try` is passed on, not caught.
- `Controller`'s user data (`getUserData`/`setUserData`) and remembered number (the last node
  numbered by `xsl:number level="any"`, compared by identity) come with `xsl:number`.
- `ExpressionTool.allocateSlots` hands a pattern to the pattern's own `allocateSlots`, as the
  Java does; the earlier port walked its operands, so the variable that `current()` in a
  pattern outside a template rule's match (a `count`, `from` or `group-starting-with`) is bound
  to got no slot. `LoopLifter` doesn't lift out of a pattern (`PseudoExpression`), and a
  reference to a parameter of `xsl:iterate` is scoped to the `xsl:iterate`, as in the Java;
  the earlier port had neither.
- The dynamic context's temporary output state and current output URI, which the earlier port
  left out, are set where the Java sets them (variables, parameters, functions, keys, sort keys
  and patterns), so `xsl:result-document` fails with XTDE1480 where the Java's does.
  `DynamicFunctionCall` before XSLT 4.0 also clears the current regex iterator, as the Java
  does; the earlier port didn't.
- The principal destination that `xsl:result-document` with the base output URI writes to is
  `XsltController.PrincipalDestination`, a function that makes a receiver from a pipeline
  configuration and serialization parameters; the Java's is an s9api `Destination`, which comes
  with the XSLT API. Without one, the result goes to the result document resolver, as in the
  Java. The Java's `OutputURIResolver` (superseded in Saxon by `ResultDocumentResolver`) isn't
  ported.
- `StandardResultDocumentResolver` writes only `file:` URIs (SECURITY.md); the Java also opens
  a connection for other schemes. It creates the file's folder, and writes the file with a
  .NET `StreamWriter` in the serialization's encoding, so a character the encoding can't
  represent isn't written as a character reference (the byte-level encoders of `serialize`
  aren't ported).
- `ResultDocument` adds no validation filter: Saxon-HE's schema (`MinimalSchema`) passes events
  straight through. `saxon:asynchronous` is ignored with a warning, as in Saxon-HE.
- `PipelineConfiguration.Abort` is static, as it uses nothing of the pipeline; `IAbortable` is
  the Java's `Abortable`, implemented by `Emitter` and `UncommittedSerializer`.
- `Controller` gets an `ErrorReporter` (from `Configuration.MakeErrorReporter`), for the
  warnings of `xsl:result-document`'s serialization parameters.
- Like-named attribute sets are combined into one component after fixup
  (`PrincipalStylesheetModule.combineAttributeSets`), as in the Java. The stack that catches an
  attribute set invoking itself (XTDE0640) is kept per thread by the `XsltController`, keyed by
  the managed thread ID.
- `copy-of()` with a literal call compiles to `CopyOf`, as in the Java, which copies
  accumulator values. `SnapshotFn`'s helpers that build a
  snapshot as a real tree (`openAncestors`, `closeAncestors`) are for streaming and aren't
  ported. `xsl:fork` runs its prongs in turn, as Saxon-HE does.
- An element not ported yet is an `AbsentExtensionElement` that reports SXNP0001 ("not
  supported yet by Sagain-HE", `StyleNodeFactory.NotPortedErrorCode`) when compiled; at the top
  level it isn't also reported as misplaced (XTSE0010).

Not ported yet, each failing with SXNP0001 when a stylesheet uses it:
`xsl:import-schema`, the
`separator` of `xsl:for-each` and `cdata` of `xsl:value-of` (XSLT 4.0), and optional function
parameters. Also not ported:
streaming (`streamable="yes"` is checked as a value and ignored), schema-aware processing,
and exporting a compiled stylesheet (SEF files, Saxon-EE); loading one is ported (see "Loading
exported packages" below). `saxon:explain="yes"` on
`xsl:template` and `xsl:function` logs the optimized body, as in the Java. Function and template calls in a tail
position are tail calls, as in the Java (`TailCallLoop` and `ITailCall`, above), so tail
recursion doesn't use the .NET stack; other deep recursion does.

Checked against the Java: `XsltReferenceTests` compiles and runs the 398 stylesheets of
`XsltReference.inputs.txt` (literal result elements, most of the instructions and declarations above,
modes, parameters and tunnel parameters, functions and memo functions, variables, sorting, keys, XPath 1.0
compatibility mode, grouping, `xsl:analyze-string`, `xsl:number`, `xsl:iterate`,
`xsl:perform-sort`, `xsl:where-populated`, `xsl:on-empty`, attribute sets, character maps,
`copy-of()`, `snapshot()`, `xsl:fork`, `xsl:result-document` and `current-output-uri()`, accumulators, `xsl:merge`,
`xsl:source-document`, `xsl:evaluate`, packages, whitespace stripping, serialization, and static and dynamic errors) and compares the
serialized result (with any secondary results after it) or the first error with what `tools/reference/XsltReference.java` gets from Saxon's Java, every one the same
except for bugs 79, 82, 84 and 85; `XsltTests`, `ResultDocumentTests` and `AccumulatorTests`; and the W3C XSLT 3.0 test
suite (TESTING.md), which the `Saxon.Xslt30` driver runs.

Java bugs not kept:

- `XSLTemplate.prepareAttributes` reports an invalid `priority` as "Invalid numeric value for
  priority (0.0)", from the field not yet set, rather than the value given (SAXON-BUGS.md, 79).
- `ForEach.typeCheck` drops a for-each whose select always fails (80; see `expr.instruct`
  above).
- `XSLPerformSort.validate` casts a whitespace text child (kept by `xml:space="preserve"`) to
  `StyleElement` when there is a `select` attribute, and fails with a `ClassCastException`; the
  port skips it (SAXON-BUGS.md, 81).
- `XSLCharacterMap.assemble` casts every child to `XSLOutputCharacter` while preprocessing, so a
  character map with any other child fails with a `ClassCastException` before validation
  reports XTSE0010; the port assembles only the `xsl:output-character` children
  (SAXON-BUGS.md, 82).
- `XSLMerge.validate` reports text in `xsl:merge` with the placeholder code XXXX; the port
  reports XTSE0010 (SAXON-BUGS.md, 84).
- `XSLAccept.validate` and `XSLExpose.validate`, after reporting `component="*"` with a name
  that isn't a wildcard (XTSE3032, XTSE3022), go on to check the name, and fail with an
  `ArrayIndexOutOfBoundsException` making a message for a component of kind -1; the port skips
  the name (SAXON-BUGS.md, 85).
- `MemoFunction.MemoFunctionCache.sameValue` returns the answer for the first node in an
  argument that isn't the same object as the cached one, so the rest of a sequence of nodes
  isn't compared and a call can get the result cached for other arguments with the same hash
  code; the port compares every item (SAXON-BUGS.md, 111).
- `StyleElement.getDefaultCollationName` falls back to the configuration's default collation,
  so a collation declared with `XsltCompiler.declareDefaultCollation` is never used; the port
  falls back to the compiler's, then the configuration's (SAXON-BUGS.md, 118).
- `StyleElement.getSchemaType`, for a type under a schema role with no schema, reports XTSE4045
  and then fails with a `NullPointerException`; the port reports XTSE4045 alone
  (SAXON-BUGS.md, 125).
- `UseWhenFilter.processStaticVariable` fails with a `NullPointerException` for a static
  `xsl:variable` or `xsl:param` with no `name`; the port reports it as an invalid variable name
  (SAXON-BUGS.md, 128).
- `MessageInstr.copy` leaves out `isAssert`, and every template rule's body is copied, so an
  `xsl:assert` in a template rule acts as an `xsl:message`, even with assertions off at run
  time; the port copies it (SAXON-BUGS.md, 129).

### `net.sf.saxon.expr.accum`: accumulators

Ported as above, with `style/XSLAccumulator`, `XSLAccumulatorRule` and
`functions/AccumulatorFn`. An accumulator's values for a document are worked out by walking
the whole tree the first time they are asked for (`AccumulatorData.buildIndex`), and kept by
the transformation's `AccumulatorManager`.

Differences:

- The manager's indexes of trees are `ConditionalWeakTable`s, for the Java's `WeakHashMap`s,
  so a tree's data goes with the tree.
- A walk too deep for the .NET stack throws XTDE3400 from `StackGuard.Check` ("Deep
  recursion"), where the Java catches `StackOverflowError`.
- `saxon:trace` on `xsl:accumulator` logs each change through the configuration's `Logger`.
- `AccumulatorFn.bindContext` keeps the context item, not a `ManualIterator` (an iterator is
  disposable in .NET); the function makes the iterator when called.
- `XSLAccumulator`'s symbolic name has the accumulator's name, where the Java's has none
  (`SymbolicName` needs a name; the Java's is never read, as `xsl:original` can't name an
  accumulator).
- `CopyOf` pushes its copies (see `expr.instruct` above), but with `copy-accumulators="yes"`
  it makes virtual copies, as the Java does, so the copies take the original's values.
  Trees are untyped in Saxon-HE, so `validation="strip"` makes the same virtual copy.
- Streaming accumulators aren't ported: `AccumulatorRegistry.GetStreamingAccumulatorValue`
  returns null, as Saxon-HE's does.
- The port's `Expression.GetSlotsUsed` was missing the Java's case for
  `SuppliedParameterReference` (the `$value` of an accumulator rule), so a closure that used
  `$value` didn't save it; it now has it.

Java bugs not kept:

- `AccumulatorManager.getAccumulatorData` leaves its "being computed" marker in its index for a
  tiny tree copied with its accumulator values, so asking for the values again fails with
  XTDE3400; the port keeps the values (SAXON-BUGS.md, 83).

### `net.sf.saxon.expr.sort`: `xsl:merge`

Ported: `MergeInstr` (with its `MergeSource`s and elaborator), `MergeIterator`,
`MergeGroupingIterator`, `ItemWithMergeKeys`, `current-merge-group()` and
`current-merge-key()`, and `style/XSLMerge`, `XSLMergeSource`, `XSLMergeKey` and
`XSLMergeAction`. The dynamic context keeps the current merge group iterator, which a call of a
template (`xsl:apply-templates`, `xsl:call-template`, `xsl:next-match`) clears, as in the Java.

Differences:

- The Java passes each item with its merge keys through the iterators wrapped in an
  `ObjectValue`; the port has a typed iterator instead, `IMergeInputIterator`, whose `Next()`
  returns an `ItemWithMergeKeys`.
- `ItemWithMergeKeys` keeps its key values as a list of grounded values.
- A `ClassCastException` from comparing keys of different types is an `InvalidCastException`,
  reported as XTTE2230.
- `for-each-source` reads each document with `DocumentFn.makeDoc`, applying the merge
  source's accumulators. Streaming (`streamable="yes"`) and the Java's streamed fallback,
  and validation of the inputs aren't ported.
- `current-merge-key-array()` (XSLT 4.0) isn't ported.

Java bugs not kept:

- `XSLMerge.validate` reports non-whitespace text in `xsl:merge` with the code XXXX; the port
  reports XTSE0010 (SAXON-BUGS.md, 84).

### `xsl:source-document`

Ported: `expr/instruct/SourceDocument` and `style/XSLSourceDocument`, without streaming:
`streamable="yes"` reads the whole document first, as Saxon-HE does. The document is read with
`DocumentFn.makeDoc`, so it shares the transformation's document pool with `doc()`.

Differences:

- The Java keeps the instruction's `ParseOptions`; the port has no `ParseOptions` yet, and
  keeps the two it can apply: the space stripping rule and the accumulators. So
  `DocumentFn.MakeDoc` has an overload with a space stripping rule (null for the
  stylesheet's), for the Java's overload with parse options.
- `saxon:strip-space` takes `#all`, `#none`, `#ignorable` and `#default`. `#ignorable`
  strips whitespace in elements whose type has element-only content
  (`IgnorableWhitespaceStripper`), which only schema validation gives, so in Saxon-HE it strips
  nothing, as in the Java. Reported with SXNP0001:
  `saxon:dtd-validation="yes"`, `saxon:xinclude="yes"` and
  `saxon:expand-attribute-defaults="no"`. `saxon:line-numbering` is accepted, since the port's
  trees keep the parser's line numbers anyway.
- The Java's document key adds `?StripAll` or `?StripNone` to the URI for every request whose
  options set a rule, `doc()` too. The port adds it only when `saxon:strip-space` asks for
  different stripping from the stylesheet's, so `doc()` keys stay the bare URI (see `DocumentFn`
  above). Either way, a document stripped differently is a different tree, and one stripped
  the same way is shared.

### `xsl:evaluate`

Ported: `expr/instruct/EvaluateInstr`, `style/XSLEvaluate`, and with them
`style/PublicStylesheetFunctionLibrary` (the expression can call only the stylesheet's public
and final functions) and `expr/sort/LFUCache` (the cache of compiled expressions).

Differences:

- The cache key is a value tuple of the expression's text, base URI, schema awareness and
  namespace context node, for the Java's record with an `Optional` node.
- `schema-aware="yes"` compiles the expression as any other, as Saxon-HE has no imported
  schema to give it.
- As in Saxon-HE, `saxon:options` is ignored with a warning (SXWN9021), since it needs Saxon-PE.

### Packages

Ported: `xsl:package` with `xsl:use-package`, `xsl:accept`, `xsl:expose`, `xsl:override` and
`xsl:original` (`style/XSLUsePackage`, `XSLAcceptExpose`, `XSLAccept`, `XSLExpose`,
`XSLOverride`, `XSLOriginalLibrary`, `PackageVersion`, `PackageVersionRanges`), the package
library (`trans/packages`: `PackageLibrary`, `PackageDetails`, `PackageInspector`,
`VersionedPackageName`, `UsePack`), `trans/ComponentTest`, `trans/CompoundMode` and
`expr/instruct/OriginalFunction`; with them, the components of a used package are copied into
the using package with new bindings (`StylesheetPackage.addComponentsFromUsedPackage`), so
that a reference in a used package finds an overriding component through its binding slot.
Inline functions are private components of their package, as in the Java, and an inline
function that uses an XSLT local variable declared outside it gets its value as an implicit
argument (`ParserExtension.TemporaryXSLTVariableBinding`). `doc()`, `document()` and
`function-lookup()` work in the package they are called from: its whitespace stripping, and
its functions. A transformation's initial mode is the top-level package's default mode.

Differences:

- `PackageInspector` reads a package's name and version with an `XmlReader`, where the Java
  sends the file through a SAX parser into a receiver that stops at the first element.
- A package library entry for an exported package (a SEF file, `ExportLocation`) is loaded
  with the package loader (see "Loading exported packages" below).
- `PackageVersionRanges` matches its ranges with .NET regular expressions.
- An `XsltController` with a rule manager but no compiled stylesheet (in the port's tests)
  sets its initial mode from the rule manager, as before packages.

Java bugs not kept:

- `XSLAccept.validate` and `XSLExpose.validate` fail with an `ArrayIndexOutOfBoundsException`
  after reporting `component="*"` with a name that isn't a wildcard (SAXON-BUGS.md, 85; see
  `net.sf.saxon.style` above).

### `net.sf.saxon.trans.PackageLoaderHE`: loading exported packages (SEF files)

Ported: `trans/PackageLoaderHE` (with `trans/packages/IPackageLoader`), `event/Valve`,
`event/CheckSumFilter` and `lib/DigestMaker`, `expr/ConsumingOperand` (the `consume` element,
which takes the value on the stack frame's dynamic stack if there is one), and the pieces they
need: `importAttributes` on
the system functions that export attributes, `ElementCreator.setInheritanceFlags`,
`TypeChecker.makePromotingConverter`, `UntypedSequenceConverter.makeUntypedSequenceRejector`,
`XPathParser.parseItemType`, `Mode.getBuiltInRuleSetForCode`, the checksum option of
`ExpressionPresenter.init`, and `AlphaCode` read back as types. A SEF file is loaded where the
Java loads one: `XsltCompiler.compile` (through a `Valve` in `StylesheetModule.loadStylesheet`
that sends a document whose root is in the export namespace to the loader, after checking its
`Σ`/`Σ2` checksum), `loadLibraryPackage`, `loadExecutablePackage`, a package library's
`exportLocation`, and the command line's `-xsl:`.

Checked against the Java: `SefReferenceTests` loads the 15 SEF files of
`tests/Saxon.Tests/Trans/SefReference`, which `tools/reference/SefReference.java` makes with
Saxon-HE's own export code (`SefReference.inputs.txt`), runs each as the Java's
`SefReference` does, and compares with `SefReference.expected.txt`, every one the same except
for bugs 147, 148 and 150 (`SefReference.differences.txt`), where the port's result is the
result of the stylesheet compiled from source. `SefLoadingTests` (checksums, rejected files,
library packages, the curried function) and `SefSupportTests` (the pieces above) cover the rest,
and `CommandLineReference` runs a SEF file and a changed one.

Differences:

- What Saxon-HE can't run is refused as the Java refuses it: a construct that needs Saxon-PE or
  Saxon-EE asks for its license (`CheckLicensedFeature`, which fails in Saxon-HE), a Saxon
  extension function reference is `NotSupportedException` (as `bindSaxonExtensionFunction`
  does in Saxon-HE), and the rule sets `CA` and `+C` (Saxon-EE's) are `NotSupportedException`.
- XSLT 4.0 and XPath 4.0 constructs (`xsl:record` duplicates, `filterAM`, the `separator` of
  `xsl:for-each`, `cdata` of `xsl:value-of`, function parameter defaults), streaming and
  schema validation fail with SXNP0001, as they do when compiled from source. The `threads`
  attribute of `xsl:for-each` and the streamability flags of functions, modes and templates are
  ignored, as Saxon-HE ignores them (`prepareForStreaming` does nothing in Saxon-HE). The type
  alphacodes for Saxon-EE's record and union types aren't read.
- `xsl:source-document` with `validation` or a `type` asks for a Saxon-EE license; otherwise it
  keeps only the space stripping, as in the Java.
- A `DocumentInstr` (a temporary tree) is run with validation `skip` or `strip`; only other
  validation throws, as it needs schemas.
- `analyzeString` gives the instruction the retained static context the loader is about to
  set before precomputing its regular expression, where the Java precomputes it before the
  loader sets one; the result is the same.

Java bugs not kept (details in [SAXON-BUGS.md](SAXON-BUGS.md); each has a test in
`SefReferenceTests` or `SefLoadingTests`, checked against the Java reference build):

- `PackageLoaderHE`'s `ifCall` asks for a Saxon-PE license for every `saxon:` function but
  `saxon:apply`, so a package using Saxon-HE's own vendor functions can't be loaded (147).
- `fnRef` asks for a Saxon-PE license for every function reference (148).
- `ufCall` ignores the `tailCall` attribute, so deep tail recursion overflows (149).
- `curriedFunc` makes the curried function with no map of its placeholders, so using it fails
  with a `NullPointerException` (150).

### `net.sf.saxon.dom` and `tree.wrapper.AbstractNodeWrapper`: DOM and LINQ to XML wrappers

SaxonCS's `DocumentBuilder.Wrap(XmlDocument)` and `Wrap(XDocument)` give an XDM view of a
System.Xml DOM or LINQ to XML document without copying it; `Wrap(XdmNode, XmlNode)` and
`Wrap(XdmNode, XNode)` wrap a node of a document wrapped already, and `XdmNode`'s
`GetUnderlyingXmlNode` (and the obsolete `getUnderlyingXmlNode`) and `GetUnderlyingXNode` give
the wrapped nodes back.

- `Sagain.Dom.DocumentWrapper` and `DomNodeWrapper` are the Java's `DocumentWrapper` and
  `DOMNodeWrapper` over `XmlNode` instead of `org.w3c.dom.Node`, on a port of
  `AbstractNodeWrapper`. The rest of `net.sf.saxon.dom` (the DOM over Saxon's trees, the DOM
  sender and the object model) isn't ported.
- .NET's DOM has node kinds the W3C DOM hasn't. An `XmlDeclaration` is passed over, as a
  document type is; `XmlWhitespace` and `XmlSignificantWhitespace` are text; and whitespace
  outside the document element (kept with `PreserveWhitespace`) is passed over, as a parser
  doesn't report it.
- .NET's DOM gives an empty namespace URI where the W3C DOM gives null, so a declaration is
  looked for whenever it's empty, which the Java does for a null one.
- Nodes are equal if they wrap the same DOM node, and their order comes from their positions
  among their siblings: the Java's DOM level 2 order, as .NET's DOM has no
  `compareDocumentPosition`. There is no `setDOMLevel`, and no check that the configuration
  knows the DOM's object model.
- An attribute is an ID if the document's `GetElementById` finds its element by it (Java
  `Attr.isId()`). A missing public ID of an unparsed entity is empty, as the tiny tree gives it.
- The child iterator's `HasNext` looks ahead past the nodes passed over; the Java answers from
  the position alone, which is wrong when only a document type, or .NET's whitespace after the
  document element, is left.
- `Sagain.Linq.XDocumentWrapper` and `XObjectWrapper`, new in the port, do the same over LINQ to
  XML, built as the DOM wrapper is. Adjacent `XText` and `XCData` nodes are one text node. LINQ
  to XML keeps namespaces, not prefixes, so an element's prefix is the one its namespace is
  declared with in scope (none where it is the default namespace or isn't declared), an
  attribute in an undeclared namespace has the prefix `ns0`, and the in-scope namespaces
  include the names' own, as the DOM wrapper's do. There is no DTD: only `xml:id` attributes
  are IDs, and there are no unparsed entities.
- Neither applies the builder's whitespace stripping, tree model or validation, as the Java's
  `DocumentBuilder.wrap` doesn't.

Java bugs not kept (details in [SAXON-BUGS.md](SAXON-BUGS.md)):

- `DocumentWrapper.getUnparsedEntityNames` gives a null name for every unparsed entity, as it
  asks for the entity's DOM local name; the port gives its name (bug 119).

### `net.sf.saxon.s9api` and `s9api.streams`: the API (`Sagain.Api`)

Ported: `Processor`, `DocumentBuilder`, `QName`, the XDM values (`XdmValue`, `XdmItem`,
`XdmNode`, `XdmAtomicValue`, `XdmFunctionItem`, `XdmMap`, `XdmArray`, `XdmEmptySequence`,
`XdmSequenceIterator`), their types (`ItemType`, `SequenceType`, `ItemTypeFactory`,
`ConstructedItemType`, `OccurrenceIndicator`), `XdmNodeKind`, `Axis`,
`WhitespaceStrippingPolicy`, the destinations (`Destination`, `AbstractDestination`,
`DestinationHelper`, `XdmDestination`, `RawDestination`, `NullDestination`,
`TeeDestination`, `Serializer`), `ExtensionFunction`, the XPath API (`XPathCompiler`,
`XPathExecutable`, `XPathSelector`), `SaxonApiException` and `SaxonApiUncheckedException`,
`streams` (`Step`, `Steps`, `Predicates`, `XdmStream`, `XdmCollectors`), the XSLT API
(`XsltCompiler`, `XsltExecutable`, `XsltPackage`, `AbstractXsltTransformer`,
`Xslt30Transformer`, `XsltTransformer`) and the XQuery API (`XQueryCompiler`,
`XQueryExecutable`, `XQueryEvaluator`). With them:
`lib.ExtensionFunctionDefinition` and `ExtensionFunctionCall`,
`functions.IntegratedFunctionLibrary` and `IntegratedFunctionCall` (extension functions are
bound in XPath, XQuery and XSLT, after the constructor functions, as in the Java),
`expr.sort.SimpleCollation`, `event.SequenceCopier`, `CloseNotifier` and `TeeOutputter`,
`om.IgnorableSpaceStrippingRule`, `sxpath.XPathEvaluator.createPattern`, and, in
`Configuration`, the processor it belongs to, the default serialization properties,
`registerExtensionFunction` and `getSystemFunction`. `xsl:message` now gives its message
handler an `XdmNode` and a `QName`, as the Java does. For the XSLT and XQuery APIs:
`tree.wrapper` (`VirtualNode`, `WrappingFunction`, `WrappingIterator`, `AbstractVirtualNode`,
`SpaceStrippedDocument`, `SpaceStrippedNode`), so a tree supplied to a stylesheet that strips
whitespace is stripped as the Java does it, through a wrapper (`TreeInfo` has its
`SpaceStrippingRule`, and the controller's `prepareInputTree` and the input preprocessor of
`applyTemplates` are ported); `om.NodeSource` and `XdmNode.asSource`, which `Sender` and
`Controller.makeSourceTree` take; `event.LocationCopier`; `XQueryExpression.run` (to a
receiver); compiling a query from a `TextReader` or a `Stream`; and the static context's
error reporter for queries. `XsltCompiler.getAssociatedStylesheet` (and the command line's
`-a`) is ported with `style.StylesheetModule.getAssociatedStylesheet`, `event.PIGrabber`,
`tree.util.ProcInstParser` and `Configuration.mediaQueryEvaluator` (an `IComparer<string>`);
`ProcInstParser` reads the pseudo-attributes with an `XmlTextReader` that isn't
namespace-aware, as the Java's SAX parser isn't.

Differences:

- `Sagain.Api` takes the names and shapes of SaxonCS's published API (Saxonica's API reference
  for SaxonCS 13: names and signatures only, not its text or its source), so that code written
  for SaxonCS's `Saxon.Api` compiles against the port once it imports `Sagain.Api` in its place,
  apart from Saxon-EE and Saxon-PE features
  and members that expose Saxonica's internal types. Where s9api and SaxonCS differ, SaxonCS's
  name or shape is used; where s9api has something SaxonCS hasn't (`XdmStream`, the push API,
  `ItemTypeFactory`, the XPath 4.0 axes), it stays. Otherwise names follow .NET: Java getters
  are properties (`getNodeKind()` is `NodeKind`, `size()` is `Count`), and interfaces take an
  `I` (`IDestination`, `IExtensionFunction`). In particular:
  - s9api's `ItemType`, `SequenceType` and `Axis` are `XdmItemType`, `XdmSequenceType` and
    `XdmAxis`. `ItemType`'s constants are instances of its subclasses, as in SaxonCS:
    `XdmAtomicType` (the built-in atomic types; `XdmAtomicType.Instance` is
    `xs:anyAtomicType`), `XdmNodeKind` (the node kinds: a class, not the Java's enum, so a node
    kind is also an item type, compared with `==`), and `XdmAnyItemType`, `XdmAnyNodeType`,
    `XdmAnyFunctionType`, `XdmAnyMapType` and `XdmAnyArrayType` (each an `Instance`).
    `ERROR` and `NUMERIC` stay on `XdmItemType`.
  - A sequence type's occurrence indicator is a `char` (`XdmSequenceType.ONE` is a space,
    `ZERO` is `'0'`, and the others are `?`, `*` and `+`), as in SaxonCS; the Java's
    `OccurrenceIndicator` enum is `XdmSequenceType.Occurrence`, and `MakeSequenceType` and
    `XdmItemType.With` still take it.
  - `XdmItem.IsNode()` and `IsAtomic()` are methods; `XdmValue` has `Empty`, an indexer,
    `GetList`, `GetRange`, `Atomize`, `Simplify`, `AllMatch`, `AnyMatch` and LINQ-style
    `Select` and `Where`; `XdmNode.AxisIterator` is `EnumerateAxis` (and `EnumerableOverAxis`),
    `attribute(name)` is `GetAttributeValue(string)`, and a node has `NodeType` (System.Xml's
    `XmlNodeType`) and `OuterXml`; `XdmAtomicValue`'s `getBooleanValue()` and the like are
    `AsBoolean()`, `AsLong()`, `AsDouble()`, `AsQName()` and `AsBigDecimal()`, with
    `AsDecimal()` giving a .NET `decimal`; `XdmMap.mapSize()` is `Size`, and `keySet()`,
    `values()` and `entrySet()` are `KeySet()`, `Values()` and `EntrySet()`;
    `XdmArray.arrayLength()` is `ArrayLength()` and `addMember` is `AppendMember`;
    `XdmFunctionItem.getName()` is `FunctionName`. A `QName` converts to and from System.Xml's
    `XmlQualifiedName` and LINQ to XML's `XName` (neither has a prefix).
  - SaxonCS's steps are in `Sagain.Api` (`Step<TInput, TResult>`, `Steps`, `Predicates`), over
    `IEnumerable` and `Predicate<T>`; s9api's own (`Step<T>`, `XdmStream`) stay in
    `Sagain.Api.Streams`, and code that imports both namespaces names one of them in full.
  - SaxonCS's `Implementation` and `Unwrap()` give the port's own engine objects (`INodeInfo`,
    `IGroundedValue`), as the `Underlying...` properties do. They're `internal`, with every
    other member below that gives or takes an engine type ("Public API", above): the library's
    own code, its tests and `sagain` use them.
- Java types become .NET ones: `java.time` values are `DateTimeOffset` and `DateTime`,
  `java.net.URI` is `System.Uri`, `File` is `FileInfo`, `Writer` and `OutputStream` are
  `TextWriter` and `Stream`, `Properties` are `OutputProperties`, `Comparator<String>` is
  `IComparer<string>`, `Predicate` is `Func<T, bool>`, `Action` is `System.Action`, an
  `Optional` is a nullable result, and `NoSuchElementException` is
  `InvalidOperationException`. `.NET Framework` has no default interface methods, so
  `IExtensionFunction.ResultType` is implemented by each class.
- `streams` uses `IEnumerable` and LINQ in place of `java.util.stream`: a `Step<T>` gives an
  `IEnumerable<T>` from an item, `XdmStream<T>` is an `IEnumerable<T>` with the Java's extra
  operations, and the collectors are methods of `XdmStream`. The Java's operations that give
  an `XdmStream` are kept so that the stream's own methods can follow them: `filter` (as
  `Where`), `distinct`, `sorted`, `peek`, `limit` and `skip` (`Distinct`, `Sorted`, `Peek`,
  `Limit` and `Skip`, which hide LINQ's for an `XdmStream`); the rest of `java.util.stream`
  is LINQ's, and the primitive and parallel streams aren't ported.
- A covariant `getUnderlyingValue()` is a property that hides the base class's
  (`public new MapItem UnderlyingValue`).
- Saxon-HE has no schema, so there is no `SchemaManager`, `SchemaValidator`, `XsdCompiler` or
  `useSchema`; `ItemTypeFactory`'s schema methods throw, and asking an `XPathCompiler` to be
  schema-aware throws `NotSupportedException`. The port's parser reads XML 1.0 only and
  can't validate against a DTD: setting `Processor.XmlVersion` to 1.1 or
  `DocumentBuilder.DtdValidation` to true throws `NotSupportedException`. A configuration file
  is read by `Processor(Stream)` ("Configuration files" below). Configuration features are in "Configuration
  features" below.
- There are no SAX or StAX bridges (`BuildingContentHandler`, `BuildingStreamWriter`,
  `SAXDestination`). `DocumentBuilder` reads a `StreamSource`, and `DocumentBuilder.Wrap` takes
  an `INodeInfo`, or (as in SaxonCS) an `XmlDocument` or `XDocument`, below. In their place are SaxonCS's System.Xml bridges, new in the port:
  - `XmlWriterDestination` writes the result to an `XmlWriter` as events (an internal
    `XmlWriterReceiver`; a namespace is written as an `xmlns` attribute where it differs from
    the parent's), flushing the writer at the end, or closing it if `CloseAfterUse` is set. An
    error from the writer is `SXCH0003`, as the Java's `ContentHandlerProxy` reports an error
    from a SAX handler. `DomDestination` (for the Java's `DOMDestination`) writes to a new
    `XmlDocument`, or appends to an `XmlDocument`, `XmlDocumentFragment` or `XmlElement`;
    `LinqDestination` writes to an `XDocument`. Both use the same receiver.
  - `DocumentBuilder.Build` takes an `XmlNode` or an `XContainer`, read through an
    `XmlNodeReader` or `CreateReader()`. The tree is a copy; an element becomes the only child
    of a new document.
  - `XdmNode.WriteTo(XmlWriter)` copies the node, with its namespaces in scope, to a writer.
- New in the port, as SaxonCS has them: `DocumentBuilder.Build` also takes a `Uri`, a
  `Stream`, a `TextReader` or an `XmlReader`. A `Uri` must be absolute and is the document's
  base URI, its fragment ignored, and it's read as a `FileInfo` is (only `file:` URIs,
  SECURITY.md). A `Stream` or `TextReader` document's base URI is `BaseUri`, or none, as the
  Java's `build(new StreamSource(stream))` gives; SaxonCS's documentation says it takes the
  current directory. An `XmlReader` parses with its own settings (its DTD processing and
  `XmlResolver` included: SECURITY.md's defaults are for the builder's own parser), the base
  URI is the reader's `BaseURI` or else `BaseUri`, and the builder's whitespace stripping,
  line numbering and tree model apply. The caller closes a stream or reader it supplies.
- `XPathSelector`, `XsltTransformer` and `Xslt30Transformer` (through
  `AbstractXsltTransformer`) and `XQueryEvaluator` each have a `ResourceResolver`, asked
  before the configuration's for `doc()`, `document()` and their relatives, as in the Java:
  the selector's is set on its dynamic context (`XPathContextMajor.SetResourceResolver`), the
  others' on the controller, and `IXPathContext.ResourceResolver` gives the context's, else the
  controller's. A function item called later carries the caller's, and `fn:transform` gives
  the caller's to the stylesheet's compiler and to the transformation. JAXP's `URIResolver`
  (`setURIResolver`, deprecated in the Java) isn't ported.
- Errors, messages, resolvers and resources take SaxonCS's shapes, which are delegates and
  classes where the Java has interfaces. These are new in the port, and each wraps the engine's
  own:
  - An `ErrorReporter` is a delegate given an `Error`, which wraps an `IXmlProcessingError`. The
    compilers', transformers', selector's and evaluator's `ErrorReporter` properties take one.
    `XPathCompiler.WarningHandler` sets `SetWarningHandler`.
  - A `Location` wraps an `ILocation`. A `Message` has one, and `IsTerminate` is `Terminate`.
    The transformers' `MessageHandler` is `MessageListener`.
  - A `ResourceResolver` is a delegate from a `ResourceRequest` (which wraps
    `Lib.ResourceRequest`, with `Uri`s) to an `IResource`: a `NodeResource`, `TextResource`,
    `BinaryResource` or `XmlReaderResource`, or null to go on to the next resolver. It is
    `XmlDocumentResolver` on the selector, evaluator and transformers (setting their
    `ResourceResolver`), `TextResolver` for `unparsed-text()` (asked before their
    `IUnparsedTextUriResolver`), `XsltCompiler.StylesheetModuleResolver`, and
    `Processor.SetResourceResolver`, which can put one before the configuration's.
  - A `CollectionFinder` is a delegate from a URI to `IResource`s (`Processor.CollectionFinder`
    and `RegisterCollection(Uri, ...)`). An `XQueryResolver` gives `TextResource`s for a module
    import (`XQueryCompiler.XQueryResolver`). A `ResultDocumentHandler` is given the `href` and
    the base output URI (`ResultDocumentHandler` on the transformers).
  - `SaxonApiException` has SaxonCS's `ColumnNumber`, `ModuleUri`, `InnerMessage`,
    `IsTypeError`, `IsWarning` and `UnderlyingException`.
  - Engine code that imports both `Sagain.Api` and `Sagain.Lib` names the engine's
    `ResourceRequest` or `IResource` with an alias.
- Constants and enums take SaxonCS's names too, new in the port:
  - `Sagain.Api.Feature` is a class (not generic) whose fields have the Java's names
    (`Feature.LINE_NUMBERING`), and `Sagain.Api.FeatureKeys` and `Sagain.Api.NamespaceConstant`
    give the Java's string constants with their Java names (`NamespaceConstant` has SaxonCS's
    selection, `FN`, `MAP` and so on). The engine's own, with .NET names, stay in `Sagain.Lib`
    (`Lib.Feature<T>`, `Lib.FeatureKeys`, `Lib.NamespaceConstant`), and engine code that
    imports both namespaces names them with an alias. `Processor.SetProperty` and
    `GetProperty` take a `Feature` or its name; s9api's `SetConfigurationProperty` stays.
  - `HostLanguage`'s members have the Java's names (`XSLT`, `XQUERY`, `XML_SCHEMA`, `XPATH`,
    `XSLT_PATTERN`, `UNKNOWN`).
  - `TreeModel` is an enum (`TinyTree`, `TinyTreeCondensed`, `LinkedTree`, `Unspecified`) on
    `DocumentBuilder` and `XdmDestination`; the engine's tree models stay `Om.TreeModel`.
    `Unspecified` means the configuration's default tree model for a `DocumentBuilder`, and
    the tiny tree for an `XdmDestination`.
  - `WhitespaceStrippingPolicy` is `WhitespacePolicy`, with `PreserveAll`, `StripAll`,
    `StripIgnorable` and `Unspecified`, a public constructor from an `XsltPackage`, and
    `Implementation`; `DocumentBuilder.WhitespaceStrippingPolicy` is `WhitespacePolicy`.
  - `SchemaValidationMode` is an enum; `Strict` and `Lax` throw `NotSupportedException`
    where they are set, as Saxon-HE can't validate. `DocumentBuilder.TopLevelElementName` is
    kept and not checked, as in Saxon-HE's Java, where only validation uses it.
  - `XsltExecutable.ParameterDetails` is the top-level `ParameterDetails`, with SaxonCS's
    `DeclaredType`, `Required` and `Location` (s9api's `DeclaredItemType`,
    `DeclaredCardinality` and `UnderlyingDeclaredType` stay).
  - `Sagain.Api.CommandExitException` has SaxonCS's `getCode()`; the engine's
    `Sagain.CommandExitException`, which the commands throw, derives from it. Its `Code` has a
    protected setter, so each of the engine's constructors sets the code, as the Java's do.
    `IProcessorInitializer` is there for code that implements it; the command line's `-init`
    still isn't available.
- `Processor` has SaxonCS's members: `UnderlyingConfiguration` is `Implementation`,
  `SaxonEdition` and `SaxonProductVersion` are `Edition` and `ProductVersion`, `ProductTitle`
  is the `-t` banner, and `XmlVersion` is a `decimal`. `ErrorWriter` sets the configuration's
  `Logger` to a `StandardLogger` on the writer. `DeclareCollation` also takes a `Uri`, a
  `CompareInfo` and `CompareOptions`; `GetSystemFunction`, `ParseItemType` (giving the shared
  instance for a built-in type) and `ParseSequenceType`; `RegisterExtensionFunction` also
  takes a name, a function type and a `Func<XdmValue[], XdmValue>`; `RegisterFileExtension`,
  `GetMediaTypeForFileExtension` and `SetCatalogFiles` do what the command line's options do.
  `Processor(Stream)` and `Processor(Stream, Uri)` read a configuration file, as in SaxonCS
  (the Java's `Processor(Source)`), and throw `SaxonApiException` for an invalid one.
- `DocumentBuilder` has SaxonCS's `ErrorReporter` (given a parse error before `Build` throws,
  as the Java's parse options' error reporter is), `XmlDocumentResolver` and `XmlResolver`
  (asked in turn for the document `Build(Uri)` reads, before it's fetched as usual),
  `SchemaValidationMode` and `TopLevelElementName`. Document projection is Saxon-EE's, so there
  is no `DocumentProjectionQuery`.
- The XSLT classes have SaxonCS's members:
  - `XsltCompiler` compiles from a `Stream`, `TextReader`, `Uri` or `XmlReader` (the stylesheet's
    base URI is `BaseUri` when the input has none), compiles associated stylesheets and packages
    from streams, has a settable `DefaultCollationName`, and `GetUnderlyingCompilerInfo()`.
  - `XsltExecutable.GlobalParameters` and `WhitespaceStrippingPolicy` are SaxonCS's methods
    `GetGlobalParameters()` and `getWhitespaceStrippingPolicy()`.
  - `XsltPackage.Name` is `PackageName`, with `getUnderlyingPreparedPackage()`; `Save` needs
    Saxon-EE's export, so it throws `NotSupportedException`, as `-export` does.
  - The transformers' base output URI is `Xslt30Transformer.BaseOutputURI` (a string) and
    `XsltTransformer.BaseOutputUri` (a `Uri`), as in SaxonCS. `TraceFunctionDestination` is a
    `TextWriter`; the engine's `Logger` is `TraceFunctionLogger`. Both transformers have a
    `SchemaValidationMode`, which can't be strict or lax.
  - `Xslt30Transformer` applies templates to, and transforms, documents from a `Stream`,
    `TextReader` or `XmlReader` (an internal `XmlReaderSource` parses with the reader's own
    settings), its `GlobalContextItem` is settable, and `GetUnderlyingController` is a property,
    as in SaxonCS. `XsltTransformer` has `Run`, `SetInputStream`, `SetInputTextReader`,
    `Implementation` and `UnderlyingDestination` (the transformer itself, as a destination).
- The XPath and XQuery classes have SaxonCS's members:
  - `XPathCompiler.LanguageVersion` and `RequiredContextItemType` are `XPathLanguageVersion`
    and `ContextItemType`; `AddXsltFunctionLibrary` (the Java's `addXsltFunctionLibrary`, with
    `StylesheetPackage.PublicFunctions` for `getPublicFunctions`) and `GetNamespaceURI` are
    added. `XPathExecutable.GetRequiredCardinalityForVariable` gives a `char`, and
    `EnumerateExternalVariables` is added; `XPathSelector` has `Implementation`.
  - `XQueryCompiler.LanguageVersion`, `RequiredContextItemType` and `Streaming` are
    `XQueryLanguageVersion`, `ContextItemType` and `StreamingEnabled`, and
    `DefaultCollationName` is settable. `XQueryExecutable.GetExternalVariables()` gives each
    external variable's `ParameterDetails`; it reads the main module's variables, as the
    executable registers only the required ones.
  - `XQueryEvaluator.ContextItem` is settable, and it has `Processor`, a
    `SchemaValidationMode` and a `TextWriter` `TraceFunctionDestination` (the engine's `Logger`
    is `TraceFunctionLogger`). `RunUpdate` and `RunStreamed` need Saxon-EE, so they throw
    `NotSupportedException`.
- `Serializer` has SaxonCS's `QName` constants for the serialization parameters (`METHOD`,
  `INDENT`, `SAXON_INDENT_SPACES` and the rest), the write-only `OutputFile`, `OutputStream`
  and `OutputWriter`, `BaseUri`, `UnderlyingDestination`, `SerializeXdmNode`, and character
  maps as `IDictionary<int, string>` (`GetCharacterMap`, `SetCharacterMap`). `RawDestination`
  and `NullDestination` have `BaseUri`, `XdmDestination` has `getDestinationBaseURI` and
  `setDestinationBaseURI`, and `JsonBuilder` keeps SaxonCS's obsolete `parseJson`.
- `Sagain.Api.ExtensionFunctionDefinition`, `ExtensionFunctionCall`, `DynamicContext` and
  `StaticContext` are SaxonCS's extension functions over XDM values, new in the port. A
  definition is registered as an engine `Lib.ExtensionFunctionDefinition` that converts the
  types and values; `Processor.RegisterExtensionFunction` takes either kind.
  `CopyLocalData` is never called, as in the Java, where it is deprecated.
- `doc()` and `document()` read a tree that a resource resolver gives as a `NodeSource`. This
  is the Java's `sourceIsTree` branch of `DocumentFn.makeDoc`, through
  `Controller.PrepareInputTree`. An `IResource` that is a node arrives as one.
- `JsonBuilder` (`Processor.NewJsonBuilder`) is ported; `XdmJNode` comes with the rest of
  `ma`. External objects (`XdmExternalObject`) are in "External objects" below.
- The push API (`s9api.push`, `Processor.NewPush`, with `event.PushToReceiver` and
  `event.RegularSequenceChecker`) is in `Sagain.Api.Push`, as interfaces `IPush`, `IContainer`,
  `IDocument` and `IElement`. A `CharSequence` is a `string`, and `setDefaultNamespace` is a
  method `SetDefaultNamespace`, as the Java has no getter. The Java's covariant overrides
  (`Element.text` returning an `Element`) are `new` members of `IDocument` and `IElement`.
  `RegularSequenceChecker` throws `InvalidOperationException` where the Java throws
  `IllegalStateException`.
- The XSLT API has no `export` or `save` (Saxon-EE). `LoadLibraryPackage` and
  `LoadExecutablePackage` load exported (SEF) packages, as do `Compile` and the command line's
  `-xsl:` given a SEF file (see "Loading exported packages" below). No
  streaming, just-in-time compilation
  or schemas, no `MessageListener2`, and no JAXP `URIResolver` (the resource resolver is
  above). A source is a `StreamSource` or
  a `NodeSource` (`XdmNode.AsSource()`); `Compile` and `CompilePackage` also take an
  `XdmNode`. A transformer used as a destination (`AsDocumentDestination`, `XsltTransformer`)
  builds the document with a receiver that runs the transformation when it is closed, in
  place of the Java's `TreeReceiver`.
- The XQuery API has no schemas, streaming, XQuery Update or separately compiled libraries
  (those settings throw `NotSupportedException` when turned on, and `CompileLibrary` fails as
  in the Java's Saxon-HE), and
  its context value is a single item (XQuery 4.0's context sequences need the Java's
  `Parcel`). A query compiler's warnings go to its error reporter through the static
  context's warning handler; a `StaticQueryContext` made directly has no error reporter
  (static errors are thrown), where the Java's reports them to the standard error stream too.
- A collation declared with `DeclareCollation` is a `SimpleCollation` over an
  `IComparer<string>`; a comparer can't give collation keys, so grouping or
  `distinct-values` with one is an error (see the bugs below).

Checked against the Java: `ApiReferenceTests` makes the same calls as
`tools/reference/ApiReference.java` does on the Java s9api, and expects the same answers
(`ApiReference.expected.txt`), apart from the bugs below; `PushReferenceTests` does the same
for the push API (`tools/reference/PushReference.java`, `PushReference.expected.txt`);
`ApiTests` checks the rest.

Java bugs not kept (each has a test in `ApiTests`, `ApiReferenceTests` or `PushReferenceTests`, and each was
checked against the Java reference build; details in [SAXON-BUGS.md](SAXON-BUGS.md)):

- `QName.fromClarkName` and `fromEQName` never find a missing local part (86); the port
  reports it.
- `QName.fromEQName` reads the first two characters before it tests the length, so `Q` and
  the empty string fail with `StringIndexOutOfBoundsException` (133); the port makes `Q` a
  name in no namespace and reports the empty string's missing local part (the test is in
  `PortGapTests`).
- `XdmAtomicValue.getLongValue`, `getDoubleValue` and `getDecimalValue` give 0 for true and 1
  for false (87); the port gives 1 for true.
- `XdmStream.untilFirstInclusive` and `untilFirstExclusive` don't stop at the first match
  (88); the port's do.
- `ItemTypeFactory.getItemType` rejects every processing-instruction name in no namespace,
  and accepts names in one (89); the port does the opposite.
- `SimpleCollation.getCollationKey` casts any comparator to `java.text.Collator`, so a
  collation declared with a plain `Comparator` fails with a `ClassCastException` when it needs
  keys (90); the port reports an `XPathException`.
- `Processor.declareCollation` names the HTML5 case-blind collation when refusing to
  redeclare the Unicode case-blind one (91).
- `XQueryEvaluator`, used as a destination, closes and notifies its own destination twice, so
  that destination's close listeners run twice (92); the port does it once.
- `XQueryCompiler.compile(File)` leaves the file's URI as the compiler's base URI when the
  query has errors (93); the port restores it.
- `Controller.initializeController` reports a parameter error without marking it reported, so
  `XsltTransformer.transform` reports it to the error reporter a second time (124); the port
  reports it once.
- `RegularSequenceChecker` fails with a `NullPointerException` on any event after `close`
  (its `FINAL` state has no edges), so the push API's second document does (106); the port
  throws the checker's own "Event OPEN is not permitted in state FINAL".
- `event.PIGrabber` (for `XsltCompiler.getAssociatedStylesheet` and `-a`) accepts the
  misspelt types `applicaton/xsl` and `application/xml+xslt` in an `xml-stylesheet` processing
  instruction, so `application/xslt+xml`, the registered type, isn't recognized (112); the
  port accepts `application/xsl` and `application/xslt+xml` in their place.

### `net.sf.saxon.sapling` and `sapling.dsl`: building trees (`Sagain.Sapling`)

Ported: all of it. `SaplingNode` and its document, element, text, comment and
processing-instruction nodes, `Saplings` (the factory methods), and the DSL
(`CommonBuilder`, `DocumentBuilder`, `ElementBuilder`, `DocumentDsl`, `ElementDsl`), in
`Sagain.Sapling` and `Sagain.Sapling.Dsl`. With them, `lib.ActiveSource` as `Lib.IActiveSource`,
which `Sender` and `Controller.makeSourceTree` deliver.

Differences:

- Names follow .NET: `doc`, `elem` and `pi` are `Doc`, `Elem` and `Pi`, `getNodeKind()` is
  `NodeKind`, `getStringValue()` is `StringValue`, `getResult()` is `Result`, and a builder's
  `getDefaultNs()` is `DefaultNamespace` (its setter stays the fluent `DefaultNs`). The DSL's
  functional interfaces `DocumentDsl` and `ElementDsl` are delegates. `CommonBuilder` is an
  interface with default methods in the Java, which .NET Framework 4.8 hasn't got, so it is an
  abstract class. The DSL's `DocumentBuilder` keeps its name, as `Sagain.Api.DocumentBuilder`
  does; code that uses both namespaces names one with an alias.
- `SaplingDocument` implements `javax.xml.transform.Source` in the Java. The port's `Source`
  is a class, so a document implements `IActiveSource`, and `SaplingDocument.AsSource()` gives
  it as a `Source` (for `DocumentBuilder.Build`, a stylesheet, a transformation or a query).
  The Java's `setSystemId`, which always throws, isn't ported.
- The Java keeps an element's attributes in an `ImmutableHashTrieMap`, so the order it
  delivers them in follows their names' hash codes, which include the identity hash code of
  the `NamespaceUri` object: the order changes from one program to another, even for
  attributes in no namespace (checked against the Java reference build: three runs of the same
  element with unrelated objects made first gave three orders). The port delivers them in the
  order they were added, an attribute added again moving to the end with its new value, so
  `SaplingReference.inputs.txt` gives no element more than one attribute.
- The trees built are of the configuration's default tree model, as in the Java.
- A null child is refused with `ArgumentNullException`, where the Java fails with a
  `NullPointerException`.

Checked against the Java: `SaplingReferenceTests` builds the same trees as
`tools/reference/SaplingReference.java` does with the Java, and expects the same answers
(`SaplingReference.expected.txt`); `SaplingTests` checks the rest. No Java bugs found.

### External objects (`value.ObjectValue`, `type.JavaExternalObjectType`, `s9api.XdmExternalObject`)

Ported: `value.AnyExternalObject` (`IAnyExternalObject`) and `ObjectValue`,
`type.AnyExternalObjectType`, `ExternalObjectType` and `JavaExternalObjectType`
(`DotNetExternalObjectType`), `s9api.XdmExternalObject`, and `ItemTypeFactory`'s
`getExternalObjectType` and `getExternalObject`. An application wraps any .NET object as an
item (`new XdmExternalObject(obj)`) and passes it to a stylesheet, query or XPath expression,
for extension functions. With them: external objects' types (`Type.getItemType`), their
relationships (`Subsumption`) and common supertypes, their names in messages
(`Type.displayTypeName`), their atomized type, `deep-equal`, `fn:trace`, the query result
wrapper (`result:external-object`), `XdmValue.wrap`, `type-available`, and type names in
the `clitype` namespace in sequence types.

Differences:

- External objects wrap .NET objects. A .NET type's external object type is named in the
  `clitype` namespace, as in Saxonica's .NET product: `Q{http://saxon.sf.net/clitype}` and the
  type's full name, with a nested type's `+` written as `-` (the Java names a Java class in
  the `java-type` namespace, with `$` written as `-`). `DotNetExternalObjectType.FindType`
  finds the named type (`Type.GetType`, then each loaded assembly) where the Java's
  `Configuration.getClass` loads a class. A name in the `java-type` namespace is always an
  unknown class (XPST0051 "Unknown Java class"), and `type-available` is false for it. Messages
  show an object's type as `clitype:` and its full name (the Java: `java-type:` and the class
  name); `fn:trace` and the query result wrapper show the full name.
- The Java's generic `ObjectValue<T>` is a non-generic `ObjectValue`, which has all of its
  behaviour, and `ObjectValue<T>`, which adds the typed `Value` (the Java's `getObject`):
  .NET generic classes with different type arguments are different classes, and the Java
  compares any two. `getInterface` is the `Interface` property, a `System.Type`.
- `AnyExternalObjectType.ToString()` gives the name of the type of all .NET objects; the Java
  has no `toString` for it, and shows its object identity.
- Lookups (`?`) on external objects need Saxon-PE. As in Saxonica's .NET product, the left
  operand of `?` must be maps or arrays, so an external object there is a type error
  (XPTY0004). The Java's Saxon-HE lets it through and then fails in
  `Configuration.externalObjectAsMap` with an `UnsupportedOperationException` (no message).
- Saxon's own uses of `ObjectValue` inside the engine (merge inputs, FLWOR tuples,
  `for-each-pair`, `Bindery.FailureValue`, `MemoFunction.NodeSurrogate`, `collection()`'s
  resources and `parse-xml`'s errors) keep the typed classes the port already has.
- `FunctionCall.adjustRequiredType` and `TypeChecker`'s case for a required Java type that
  is a `Sequence` serve reflexive extension functions (Saxon-PE), and aren't ported.

Checked against the Java: `ExternalReferenceTests` evaluates the expressions of
`tools/reference/ExternalReference.java` on external objects of classes alike in both
languages, and makes the same s9api calls, and expects the same answers
(`ExternalReference.expected.txt`), with each program's names for the types printed as the
same placeholders, apart from the differences above and the bug below. `ExternalObjectTests`
checks the names of .NET types, `type-available`, the wrapper and `fn:trace`.

Java bugs not kept (details in [SAXON-BUGS.md](SAXON-BUGS.md)):

- `Subsumption.relationship` casts the first type to `ExternalObjectType`, so when it is the
  type of all external objects (`AnyExternalObjectType`, which `ItemTypeFactory.getItemType`
  gives for an external object) it fails with a `ClassCastException` (107); the port answers
  (that type subsumes every external object type).

### `fn:transform` (`functions.TransformFn`)

Ported: `TransformFn` (every option, the three delivery formats, `post-process`, secondary
results by their absolute URIs, the stylesheet cache), with `trans.StylesheetCache` (the
controller's `getStylesheetCache`), `tree.wrapper.RebasedDocument` and `RebasedNode` (for
`stylesheet-base-uri` with a stylesheet node), and `XPathException.fromXmlProcessingError`.
`fn:transform` is available in XPath, XQuery and XSLT, as in Saxon-HE.

Differences:

- The transformation runs in the caller's configuration. As in the Java, the caller's resource
  resolver fetches the stylesheet and the documents the transformation reads. With the vendor
  option `saxon:configuration`, it runs in a configuration read from that file, sharing the
  caller's name pool, as in the Java. `saxon:schema-validation` with "strict" or "lax" fails (Saxon-HE has no schemas). There is no
  timing output.
- A requested property `supports-dynamic-evaluation` = false disables `xsl:evaluate` in the
  stylesheet `fn:transform` compiles (through `CompilerInfo.IsXslEvaluateDisabled`, new in the
  port), not in the caller's configuration; `element-available` and `system-property` in that
  stylesheet still answer for the configuration (see bug 96).

Checked against the Java: `TransformReferenceTests` runs the expressions in
`TransformReference.inputs.txt` and expects what `tools/reference/TransformReference.java`
gets from the Java (`TransformReference.expected.txt`), apart from the bugs below.

Java bugs not kept (each has a test in `TransformReferenceTests` or `ApiReferenceTests`, and
each was checked against the Java reference build; details in [SAXON-BUGS.md](SAXON-BUGS.md)):

- `value.SequenceType.SINGLE_MAP` has no item type when `MapType` is initialized before
  `SequenceType`, so any map-valued option of `fn:transform` fails with a
  `NullPointerException` (94); the port's types have no initialization cycle.
- Refusing a requested `product-name`, `fn:transform` names the property `vendor-url` (95).
- A requested `supports-dynamic-evaluation` = false disables `xsl:evaluate` in the caller's
  configuration, for every later compilation (96); the port disables it for the one stylesheet.
- With none of the stylesheet options, the error has no code (97); the port's is FOXT0002.
- With no base output URI and no static base URI, a `post-process` function makes the
  transform fail with a `NullPointerException` (130); the port passes it the empty string.

### `fn:path`, `stream-available` and Saxon's `doc` and `map-untyped-contains`

Ported: `functions.PathFn` (`fn:path#1`; `fn:path#0` is a `ContextItemAccessorFunction`, as
in the Java), `functions.StreamAvailable`, with `DocumentFn.sendDoc` (as `SendDoc`),
`event.IDFilter` and `trans.QuitParsingException`, `functions.SaxonDoc` (`saxon:doc#2`), and
`ma.map.MapUntypedContains`.

Differences:

- `PathFn`'s XPath 4.0 options (`getOptionDetails`, which needs `LocalUnionType`) and paths
  to JNodes (`makeJPath`) aren't ported: Saxon-HE has no XPath 4.0. `MakePath` takes the
  options' values, as the Java's does.
- `saxon:doc` parses with the port's parser, which can't validate against a DTD:
  `dtd-validation` = true fails with SXXP0003. As in Saxon-HE, `validation` and `type` make no
  difference (there is no schema), nor do `base-uri`, `stable` and
  `use-xsi-schema-location`, which the Java accepts but doesn't read. Like the Java's, the
  function reads the document afresh each time and doesn't put it in the document pool.

Checked against the Java: `FunctionReferenceTests` evaluates the expressions in
`FunctionReference.inputs.txt` in a stylesheet, reading the documents in
`tests/Saxon.Tests/Functions/FunctionReference`, and expects what
`tools/reference/FunctionReference.java` gets from the Java (`FunctionReference.expected.txt`),
apart from the bugs below.

Java bugs not kept (each has a test in `FunctionReferenceTests`, and each was checked against
the Java reference build; details in [SAXON-BUGS.md](SAXON-BUGS.md)):

- `stream-available(())` fails with a `NullPointerException` (98); the port returns false.
- `saxon:map-untyped-contains` with an empty sequence of maps fails with a
  `NullPointerException` (99); the port returns false.
- `saxon:map-untyped-contains` keeps the key types of the first map it is given and uses them
  for every later map (100); the port finds each map's key types.

### `fn:load-xquery-module` (`functions.hof.LoadXqueryModule`)

Ported as Saxon-HE has it: the function, its options and its result type are registered, and
every call fails with FOQM0006, because it needs the Saxon-EE feature `ENTERPRISE_XQUERY`. The
rest of the Java method, which finds, compiles and links the library module, can't run in
Saxon-HE (it also needs `StaticQueryContext.compileLibrary` and `QueryLibrary`, which are
Saxon-EE only), so it isn't ported. The Java's static `RESULT_TYPE` is `ResultRecordType`,
because `SystemFunction.ResultType` is taken. Checked against the Java in
`QueryReferenceTests`. QT3's `fn-load-xquery-module` tests need the feature of that name,
which Saxon-HE doesn't claim, so the driver skips them, as Saxon's own driver does.

### Collections (`functions.CollectionFn`, `functions.UriCollection` and `resource`)

Ported: `fn:collection` (`CollectionFn`) and `fn:uri-collection` (`UriCollection`);
`lib.ResourceCollection`, `Resource`, `ResourceFactory` and `CollectionFinder` (as
`IResourceCollection`, `IResource` and the delegates `ResourceFactory` and `CollectionFinder`);
`lib.ParseOptions` (the settings collections use); `functions.URIQueryParameters`; and in
`resource`, `StandardCollectionFinder`, `AbstractResourceCollection`, `DirectoryCollection`,
`CatalogCollection`, `JarCollection`, `ExplicitCollection`, `DataURIScheme` and the resources
`XmlResource`, `UnparsedTextResource`, `JSONResource`, `BinaryResource`, `UnknownResource`,
`MetadataResource`, `FailedResource` and `SuppliedItemResource`. The configuration has the
Java's registries of collections (`RegisterCollection`, also on `Processor`), of media types
by file extension, and of resource factories by media type, with the Java's defaults, and a
default collection (`DefaultCollection`, also on the controller) and collection finder
(`CollectionFinder`, a `StandardCollectionFinder`'s by default).

So `collection()` reads a directory (`?select=`, `match=`, `recurse=`, `metadata=`,
`content-type=`, `on-error=`, `strip-space=`, `stable=`), a catalog file, or a ZIP or JAR file
(by the Java's pattern `^jar:|\.jar$|\.zip$|\.docx$|\.xlsx$`), and makes each resource an XML
document, a string, a map or array from JSON, or `xs:base64Binary`, by its media type.
Documents are stripped by the stylesheet's `xsl:strip-space` as the Java does, and a stable
collection is kept for the transformation and its documents put in the document pool.

New in the port, for what the Java gets from the JDK:

- `JavaContentTypes`: `URLConnection.guessContentTypeFromName` (the JDK 21
  `content-types.properties` table) and `guessContentTypeFromStream` (its magic numbers), which
  decide each resource's media type.
- `JavaFile`: `new File(URI)` (with its checks) and `File.toURI()`.
- `JavaZipInputStream`: `java.util.zip.ZipInputStream`, reading a ZIP file's entries in file
  order from their local headers, with the names, sizes, CRC, method, extra field and times
  `ZipEntry` gives (DOS times in the local time zone, extended and NTFS timestamps when
  present), and the same CRC and size checks. `System.IO.Compression.ZipArchive` reads the
  central directory instead, and doesn't give the extra field, method or CRC on .NET Framework.

Differences:

- Only `file:` resources are read from a directory or catalog: the Java opens any URL (and
  asks an HTTP server for the media type). A `jar:` collection URI is read by the port's ZIP
  reader, as `java.net.JarURLConnection` would (one with no entry name fails as in the Java).
- `select=` globs become .NET regular expressions, as the Java makes `java.util.regex` ones; a
  `{` that doesn't start a repetition is an error, as in Java.
- `xinclude=yes` fails: the port's parser (System.Xml) has no XInclude, as SaxonCS's hasn't.
- With `metadata=yes`, a file's `canonical-path` is its full path (symbolic links aren't
  resolved), and `can-execute` is true on Windows and before .NET 7 (where the execute bits
  can't be read).
- `Feature.AllowedProtocols` is checked as in the Java ("URI scheme 'http' has been disallowed").
- Resources are made as they are read: the Java makes the first when `collection()` is called
  (`MappingJavaIterator` looks one ahead), so an error in it comes a step later in the port.

Checked against the Java: the `coll.*` cases of `FunctionReferenceTests` (directories,
catalogs, ZIP files with stored and deflated entries and data descriptors, metadata, query
parameters, media types and errors, on the files in
`tests/Saxon.Tests/Functions/FunctionReference/coll`), and `CollectionTests` (registered
collections, a collection finder, the default collection, XPath, and `xsl:strip-space`).

Java bugs not kept (each has a test in `FunctionReferenceTests`, and each was checked against
the Java reference build; details in [SAXON-BUGS.md](SAXON-BUGS.md)):

- `UnknownResource` fails with a `NullPointerException` for content of a media type with no
  resource factory, such as PNG (101); the port reads it as binary.
- `uri-collection()` on a ZIP or JAR file skips every other entry (102); the port names them
  all.
- A `file:` collection URI with an authority, a fragment or no hierarchical path fails with a
  Java `IllegalArgumentException` (103); the port raises FODC0002.

### Configuration

`Configuration` (in `Configuration.cs` and `ConfigurationFeatures.cs`) has what Saxon-HE on .NET
needs: the edition's factories `NewConfiguration` and `NewLicensedConfiguration` (both give a
Saxon-HE configuration), `Processor`, `Label`, `ProductTitle`, the licensing answers
(`IsLicensedFeature` is always false, `RequireProfessionalLicense` and `CheckLicensedFeature`
always throw), `ErrorReporterFactory` and `ReportFatalError`, `XmlVersion` and
`MapSpecVersion`, the parse options' accessors (`SchemaValidationMode`, `IsValidation`,
`IsXIncludeAware`, `IsStripsAllWhiteSpace`), `ModuleUriResolver`, `SetModuleUriResolver` and
`MakeResourceResolver` (by .NET class name), `SetBooleanProperty`, the obsolete
`SetParameterizedUriResolver`, `VendorFunctionSet` and `MakeBuiltInExtensionLibraryList`,
`PermittedOptimizerOptions` (which the optimizer options and `OPTIMIZATION_LEVEL` are cut to, as
in the Java), and the Saxon-HE answers `IsStreamabilityEnabled` and
`IsExtensionElementAvailable` (false).

What isn't ported is listed on the type, as `Not ported:` and `Not ported yet:` notes. In short:

- `MakePackageLoader` gives Saxon-HE's `PackageLoaderHE`, as in the Java.
- Saxon-PE and Saxon-EE: license files, schemas and validation, XQuery Update, streaming,
  multithreading, bytecode, SEF export, Saxon-PE's extension functions, and XPath 4.0's record
  and union types.
- The Java platform: class loading (`getClass`, `setDynamicLoader`, `makeParser`, `makeEmitter`),
  `isAssertionsEnabled`, cleaners, `close`, SAX parser pools and `SourceResolver`, external
  object models, and the static `getConfiguration`, a helper for Saxonica's transpiler.
- Factory hooks that Saxon-PE and Saxon-EE override, or that serve the debugger
  (`makeSlotManager`, `makeStyleNodeFactory`, `makeStylesheetPackage`, `newExpressionParser`,
  `makeStreamInstruction`, `getFocusTrackerFactory`, `makeSequenceExtent`,
  `makeStaticQueryContext`, `makeTypeAliasManager`, `setDebugger`). The port's callers make
  the Saxon-HE object themselves. A hook would have nothing to override it in an HE port.

Differences:

- `XmlVersion` is always `Xml10`: setting `Xml11` (or `XML_VERSION` to "1.1") throws
  `NotSupportedException`, as the port reads and writes XML 1.0 only. In the same way,
  `IsValidation` (DTD validation) and `IsXIncludeAware` can only be set false.
- `ProductTitle` is "Sagain-HE 13.1 (a C# port of Saxon-HE 13.1)", where the Java's is
  "SaxonJ-HE 13.1 from Saxonica" (`net.sf.saxon.Version`, above).
- `SetModuleUriResolver(string)` and `MakeResourceResolver` take an assembly-qualified .NET
  class name, and throw `ArgumentException` where the Java throws `XPathException`.
  `MakeResourceResolver` doesn't accept a JAXP `URIResolver`.
- `DefaultTreeModel` (the Java's `getTreeModel` and `setTreeModel`) is kept in `ParseOptions`, as
  the Java keeps it in `defaultParseOptions`.
- `NamePool` and `DocumentNumberAllocator` can be set (the Java's `setNamePool` and
  `setDocumentNumberAllocator`), as `Feature.NamePool` can, so that a configuration read from a
  file can share them with another.

Checked against the Java: `ConfigurationTests` asks the port what
`tools/reference/ConfigurationReference.java` asks the Java (`ConfigurationReference.expected.txt`).

### Configuration files (`trans.ConfigurationReader`)

Ported: `ConfigurationReader`, and `Configuration.readConfiguration` (both forms),
`readConfigurationFile` and `makeConfigurationReader`. A configuration file is read by
`Configuration.ReadConfiguration`, `Processor(Stream)`, the command line's `-config` and
`fn:transform`'s vendor option `saxon:configuration`. The reader is a receiver: each attribute of
`global`, `xquery`, `xslt` and `xsd` sets the feature of that name; `serialization` sets the
default serialization parameters (which XQuery's and XSLT's defaults start from); `resources`
registers extension functions (by .NET class name), file extensions and catalog files;
`collations`, `localizations` and `xsltPackages` do what their names say. Every error is reported
as a warning (to the configuration's logger), and the first that isn't a warning is thrown.

Differences:

- A feature the port doesn't have (it throws `NotSupportedException` when set: the JAXP and
  parser class features, `versionOfXml="1.1"`, `xInclude="true"`) is reported as "Configuration
  property global/@x: Property x is not available in the port". The Java's `checkPlatform`,
  which turns away the Java-only properties in SaxonCS, accepts them all, as the Java does.
- `edition="PE"` or `"EE"` is an error ("Configuration edition PE is not available in
  Saxon-HE"); Saxon-HE's Java fails to load the licensed configuration's class
  (`RuntimeException`). `licenseFileLocation`, read only for those editions, isn't ported.
- `externalObjectModel` is an error: the port has no external object models.
- `catalogFile`: the port's default resource resolver is null, where the Java's is a
  `CatalogResourceResolver`, so the reader makes one for the files.
- `ConfigurationReader.Logger` is new: the command line sets it so the file's warnings go to its
  error output.
- `extensionElement`'s error names the port, "Sagain-HE" (the Java: "SaxonJ-HE").
- Unrecognized attributes are reported in name order; the Java's order is a hash set's.

Checked against the Java: `ConfigurationReaderReferenceTests` reads the 55 files of
`ConfigurationReaderReference.inputs.txt` as `tools/reference/ConfigurationReaderReference.java`
does with the Java, and compares the error or what the configuration holds;
`CommandLineReferenceTests` runs `-config` for both commands, and `TransformReferenceTests`
`saxon:configuration`. `ConfigurationReaderTests` covers `Processor(Stream)` and bug 141.

Java bugs not kept (details in [SAXON-BUGS.md](SAXON-BUGS.md)):

- An unknown element, or an invalid package version, fails with `NullPointerException` in
  `error` (138); the port reports "Invalid configuration element ..." or the property.
- `withParam`'s `select` is evaluated without type-checking it, so `1 + 2` fails with
  `NullPointerException` (139); the port compiles it as an XPath expression.
- `withParam` with no `name` or `select` goes on and fails with `NullPointerException` (140);
  the port reports the missing attribute.
- Catalog files are dropped when `allowedProtocols` has wrapped the resource resolver (141);
  the port gives them to the catalog resolver inside.
- `Configuration.getConfigurationProperty` of `XSLT_INITIAL_TEMPLATE` or `XSLT_INITIAL_MODE`
  fails with `NullPointerException` when it isn't set (142); the port gives null.

### Configuration features (`lib.Feature`, `lib.FeatureKeys`, `lib.FeatureIndex`)

Ported: `Feature` (as `Feature<T>`, with a static class `Feature` holding the 127 features as
`Feature.PascalName`), `FeatureCode`, `FeatureKeys` (the names as string constants),
`FeatureData`, `FeatureIndex` and `FeatureConfig`, generated from the Java's tables, and
`Configuration.setConfigurationProperty` and `getConfigurationProperty` (by name or by
`Feature<T>`, also on `Processor`), with `requireBoolean`, `requireInteger` and
`requireString`. A feature's value type is the Java's where the port has it, and `object` where
the Java's type isn't ported (an `OutputURIResolver`, a parser).

Differences:

- Features that need what the port hasn't got throw `NotSupportedException`: the SAX parser's
  features and properties (`parserFeature?` and `parserProperty?` names), DTD validation and
  XInclude set to true, XML 1.1, JDOM, schema-aware XQuery, XQuery Update, and replacing the
  `NamePool`. Asking for `Feature.CONFIGURATION` throws `ArgumentException` (the port doesn't
  hand out the configuration as a feature value).
- Schema validation modes are kept and change nothing (Saxon-HE has no schemas);
  `XSLT_SCHEMA_AWARE` sets `CompilerInfo.IsSchemaAware`, as in the Java.
- `OUTPUT_URI_RESOLVER` reads as null (the port has `IResultDocumentResolver` instead).
- A class named by a `..._CLASS` feature is loaded with `Type.GetType` (an assembly-qualified
  .NET name) and `Activator`, not the Java's class loader.

Checked against the Java: `FeatureReferenceTests` sets and reads each feature of
`FeatureReference.inputs.txt` and expects what `tools/reference/FeatureReference.java` gets
from the Java (`FeatureReference.expected.txt`), apart from the differences above.

Java bugs not kept (details in [SAXON-BUGS.md](SAXON-BUGS.md)):

- Reading `EXPAND_ATTRIBUTE_DEFAULTS` always gives false, whatever it is set to (104); the port
  gives the setting, true by default.

### The command line (`Transform`, `Query`, `trans.CommandLineOptions`)

Ported: `Transform` and `Query` (in `Saxon.Cmd`, as the namespace `Sagain.Query` takes the
name), `CommandExitException`, `trans.CommandLineOptions` (internal, as in SaxonCS),
`trans.Timer`, and for `-wrap`, `query.SequenceWrapper` and `QueryResult.wrap`. The program
`src/Saxon.Cmd` (`sagain`) runs them: `sagain transform -s:source -xsl:stylesheet` and
`sagain query -q:query`, with Saxon's options, parameters (`name=value`, `+name=file`,
`?name=expr`), serialization parameters (`!name=value`) and configuration features
(`--name:value`). Fixed on the way, as the commands showed them: a query's dynamic error is
reported to the error reporter (`Controller.reportFatalError`, from `XQueryExpression.run`); a
query's `trace()` destination is the configuration's logger unless set, and null sends it
nowhere, as in the Java; an error code outside the `err` namespace is shown by its lexical name,
not its EQName; and a stylesheet's text nodes have locations, so `xsl:message terminate="yes"`
names its line.

Differences:

- The commands are `sagain transform` and `sagain query` (the Java's are classes, and
  SaxonCS's `saxoncs transform`), and the usage message names them so. The port calls itself
  "Sagain-HE 13.1 (a C# port of Saxon-HE 13.1)", where the Java says "SaxonJ-HE 13.1 from
  Saxonica", and `-t` shows the .NET version.
- New in the port: `Transform.Output`, `Query.Output` (where the result goes without `-o`) and
  `ErrorOutput` (where messages go), so a program can run a command in its own process, as the
  tests do. A usage message and a static error in a query end the command by throwing
  `CommandExitException` where the Java calls `System.exit`; `Execute` (and `sagain`) turn
  it into the exit code. With `-quit:off`, they throw `InvalidOperationException` (the Java's
  `RuntimeException`).
- Options for what the port hasn't got end the command with exit code 2 and a message:
  `-export`, `-init` (no
  `Initializer`), `-or` (no `OutputURIResolver`) and `-stublib`; and as in the Java's
  Saxon-HE, `-scmin`, `-xsd`, `-stream:on` and `-update:on`. `-x`, `-y`, `-dtd:on` and
  `-xmlversion:1.1` fail as the features they set do. A `-mr` or `-r` class is a .NET class
  name.
- Parameters and features are applied in the order given; the Java keeps them in
  `Properties`, so in hash order (it only shows when two of them fail).
- A directory given to `-s` is read in name order; the Java's `File.list()` order is the file
  system's.
- Sources are read as streams: the Java makes a SAX source when `-x` names a parser.
- An unexpected .NET exception is reported with its .NET type name and stack trace.

Checked against the Java: `CommandLineReferenceTests` runs the 87 commands of
`CommandLineReference.inputs.txt` (options, parameters, serialization, errors, usage messages,
JSON input, `-wrap`, directories, `-a`) in the directory `CommandLineReference`, and expects the exit
code, output, messages and output file that `tools/reference/CommandLineReference.java` got by
running each in a JVM of its own (`CommandLineReference.expected.txt`), apart from the product
and command names, the bugs below, and columns: the port's parser puts an element at its name
(see `tree.tiny`), and the stack traces after dynamic errors where the port evaluates a user
function's body in a closure and the Java pushes it (see "Stack-trace diagnostics" below).

Java bugs not kept (details in [SAXON-BUGS.md](SAXON-BUGS.md)):

- `Transform` catches its own exit (`CommandExitException`) as an unexpected exception, so the
  message comes again, with a stack trace, as a fatal error (105); the port rethrows it, as
  `Query` does.

### Gizmo (`Gizmo`, `gizmo.Talker`, `gizmo.DefaultTalker`, `gizmo.JLine2Talker`)

Ported: Gizmo, Saxon's interactive tool for looking at and editing a document with XPath, as
`Sagain.Cmd.Gizmo` (internal, beside `Transform` and `Query`), with every command (`call`,
`copy`, `delete`, `follow`, `help`, `list`, `load`, `namespace`, `paths`, `precede`, `prefix`,
`quit`, `rename`, `replace`, `save`, `schema`, `set`, `show`, `strip`, `suffix`, `transform`,
`undo`, `update`, `validate`), `executeTestCommand`, and the talkers in `Sagain.Gizmo`: `ITalker`,
`DefaultTalker` and `ConsoleTalker`. `sagain gizmo [-s:source] [-q:script]` runs it.

Differences:

- `ConsoleTalker` takes the place of `JLine2Talker`: JLine is a Java terminal library, and .NET's
  `Console` does what Gizmo uses it for. It has the same `/>` prompt, history (up and down
  arrows), and tab completion with the same `XPathCompleter` (XPath's keywords and axes, then the
  loaded document's element and attribute names, and file names after `load`, `save`, `transform` and `schema`, as
  JLine's `FileNameCompleter` gives them). When input is redirected it reads plain lines.
  `initTalker` uses it where the Java uses `JLine2Talker`, and the Java's fallback to
  `DefaultTalker` when JLine can't be loaded isn't needed.
- `schema` and `validate` end with "Schema processing is not supported in this Saxon
  configuration", as the Java's do in Saxon-HE, where loading a schema needs Saxon-EE.
- `transform` compiles the stylesheet with the port's compiler, as `Transform` does.
- Where the Java calls `System.exit` (end of input, `quit`, and an error in a script) the port
  throws `CommandExitException`, which `sagain` turns into the exit code, as for `Transform` and
  `Query`. New in the port: `Gizmo(string[], TextWriter)`, so a test can read the output.
- A file name starting `~` starts in the user's home directory, which goes in as it is: the
  Java's `replaceFirst("^~", home)` reads a backslash or `$` in the home directory as an escape,
  so a Windows path such as `C:\Users\me` would lose its backslashes.
- A `-q` script is read whole before it runs; the Java reads it through a stream it never
  closes, which on Windows would keep the file from being deleted or changed.
- `QueryResult.Serialize(INodeInfo)`, which Gizmo uses for `show`, is ported with it.

Checked against the Java: `GizmoTests.AScriptGivesWhatTheJavaGives` runs the script in
`tests/Saxon.Tests/Cmd/GizmoReference` and expects what the Java's Gizmo printed for it.

Java bugs not kept (details in [SAXON-BUGS.md](SAXON-BUGS.md)):

- `DefaultTalker()` makes a talker on the console and drops it, so the first exchange fails
  with a `NullPointerException` (152).
- An unknown command in a script is reported as `"Unknown command " + cmd + "`, the code's
  text, not the command's name (153).
- Replacing an attribute asks for its parent after removing it, so it fails with a
  `NullPointerException` (154).
- The no-argument constructor asks for XPath 4.0 without a licence check, so it always fails in
  Saxon-HE (155).

### Stack-trace diagnostics (`lib.StandardDiagnostics`, `value.LazyString`, `trace.ContextStack*`)

Ported: `StandardDiagnostics` (location text, instruction names, the stack trace, word-wrapping
and the expansion of special characters), which `StandardErrorReporter` now extends as in the
Java, writing the stack trace after a dynamic error (`StackTraceDetail`, `OutputStackTrace`);
`LazyString`, which `$err:stack-trace` and the `stack-trace` entry of `$err:map` return;
`ContextStackFrame` and `ContextStackIterator`, with `XPathContext.iterateStackFrames`
(`IXPathContext.IterateStackFrames`). `Expression.warning` and `MessageInstr`'s termination
message use `getLocationMessageText` and `getInstructionNameDefault`, as in the Java.

Shape (idiomatic .NET, same behaviour):

- `ContextStackIterator` is an `IEnumerator<ContextStackFrame>` and `IterateStackFrames` an
  `IEnumerable`; `ContextStackFrame`'s `getContainer` is `Component`.
- `abbreviateLocationURIDefault` is `AbbreviateLocationUriDefault`, as a static method can't
  share the instance method's name; the word-wrapping limits are properties.
- `StandardErrorReporter.ConstructFirstLine` and `FormatExtraContext` stay static.

Differences:

- The values of local variables in a stack trace (level 2) come from
  `SlotManager.showStackFrame`, which does nothing in Saxon-HE, so it isn't ported or called.
- The traces follow the port's evaluation: a user function called inside XQuery's `try`, which
  the port pushes through its pull evaluator (bug 71), runs its body in a closure, so the trace
  has a "During lazy evaluation of ..." line the Java's doesn't.

Not ported: `formatListOfOffendingNodes` (schema assertions, Saxon-EE), locations that are a
DOM node (`DOMLocator`) or a `ValidationException` (not a location in the port),
`StandardErrorListener` (the JAXP `ErrorListener`), and the stack traces written for internal
errors in `VariableReference` and `SuppliedParameterReference`.

Checked against the Java: `QueryReference` (`$err:stack-trace` and `$err:map` in queries, the
traces matching the Java's exactly) and `CommandLineReference` (uncaught errors in templates,
functions, global variables and built-in template rules, and `$err:stack-trace` in `xsl:catch`
and XQuery `catch`, with the differences above and columns).

### Trace listeners (`trace`, `lib.TraceListener`, `-T`, `-TC`, `-TP`)

Ported: `lib.TraceListener` (`Lib.ITraceListener`), `Traceable`, `TraceableComponent`,
`TraceLevel`, `TraceEventMulticaster`, the code injectors (`expr.parser.CodeInjector`,
`TraceCodeInjector`, `XSLTTraceCodeInjector`, `XQueryTraceCodeInjector`, `TimingCodeInjector`,
`XQueryCoverageCodeInjector`), the listeners (`AbstractTraceListener`, `XSLTTraceListener`,
`XQueryTraceListener`, `TemplateRuleTraceListener` for `xsl:mode/@saxon:trace`,
`TimingTraceListener` with its `profile.xsl`, `CoverageTraceListener` and `CoverageRecord`),
`TraceExpression`, `ComponentTracer`, `EagerLetExpression`, `flwor.TraceClause`,
`TraceClausePull` and `ClauseInfo`; the hooks in the compilers (`CompileWithTracing` on
`XsltCompiler`, `XQueryCompiler`, `StaticQueryContext`, `CompilerInfo` and the configuration),
in `Controller` (`TraceListener`, `AddTraceListener`, trace episodes, globals evaluated first),
in modes, `xsl:for-each-group`, `xsl:iterate`, `xsl:try`, accumulators and `fn:trace`; the API's
`TraceListener` on transformers, `XQueryEvaluator` and `DynamicQueryContext`; the features
`TRACE_LISTENER`, `TRACE_LISTENER_CLASS`, `TRACE_LISTENER_OUTPUT_FILE` and
`COMPILE_WITH_TRACING`; and the command line's `-T`, `-Tlevel`, `-Tout`, `-TC`, `-TP` and
`-TPxsl`.

Differences:

- `AbstractTraceListener.enter` writes an instruction's properties in the order of a Java
  `HashMap` (`JavaHashMapOrder`, which follows `String.hashCode` and the table's growth), so the
  attributes come out as the Java's do.
- A listener class (`-T:class`, `TRACE_LISTENER_CLASS`) is a .NET class name, loaded with
  `Type.GetType` and `Activator`; a class that isn't there is "Failed to load required class",
  as the Java's `DynamicLoader` says.
- The listeners don't extend `StandardDiagnostics`; their locations use its
  `AbbreviateLocationUriDefault`, the one part they need.
- `xsl:try` tells the listener of a checkpoint and recovery in pull mode too (the Java does it
  only in push mode), so a caught error is traced however the instruction is evaluated.
- The commands close the files they open for listeners (`-Tout`, `-TC`, `-TP`) when the run
  ends; the Java leaves them to the end of the process, but the port's commands can run in a
  process that goes on, as the tests do (Windows won't let the next command reuse the file).
- A listener given no destination writes to a `StandardLogger` on the process's standard error,
  as the Java's writes to `System.err`, not to a command's `ErrorOutput`.

Fixed on the way: `DocumentBuilder` numbers lines when the configuration asks for it, as the
Java's `Configuration.buildDocumentTree` does, so a source node's line is known to the
listener; `TraceExpression` evaluates itself in pull mode and as an item (`iterate` and
`evaluateItem`, which the Java overrides); `XQueryFunction` keeps the traced body; and
`CurrentGroupCall`, `CurrentGroupingKeyCall`, `IsIdRef` and `CopyInstr` take their expression
names from the Java (the class name, or `xsl:copy`), as the trace shows them.

Checked against the Java: `TraceReferenceTests` runs the 13 trace commands of
`TraceReference.inputs.txt` (`-T` at each level, with a named template, `-TC`, the
`saxon:trace` mode warning, a missing listener class, and the query's `-T`, `-Tout` and `-TC`)
in the directory `TraceReference`, against the answers `tools/reference/CommandLineReference.java`
got (`TraceReference.expected.txt`), without columns or the lines of source text nodes (see
`tree.tiny`), and with the port's own answers, each with its reason, in
`TraceReference.differences.txt`: JNodes aren't ported, so `/` in a global variable needs no
`treatAs`; FLWOR in push mode, above; and bugs 109 and 110. `-TP` reports timings, so only the
start of its report is checked. `TraceTests` covers the API's listeners and the bugs.

Java bugs not kept (details in [SAXON-BUGS.md](SAXON-BUGS.md)):

- `TraceEventMulticaster.endRuleSearch` takes a `SimpleMode`, not a `Mode`, so it overloads the
  listener's method instead of overriding it, and with two listeners the end of a rule search
  reaches neither (108); the port forwards it.
- `TraceCodeInjector.injectClause` injects code into every operand of a FLWOR clause, so the
  coverage injector (`-TC` on a query) wraps the tuple expression of `order by` or `group by`
  and fails with an `AssertionError` (109); the port leaves operands of a constrained class
  alone, as `ExpressionTool.injectCode` does.
- `XQueryCoverageCodeInjector` wraps the step of a `SimpleStepExpression`, so `-TC` on any query
  with a path such as `//item` fails with a `ClassCastException` (110); the port leaves that
  step alone.

### Explain (`trace.ExpressionPresenter`, `type.AlphaCode`, the `export` methods)

Ported: `trace/ExpressionPresenter` (with `ExportOptions` and `jsEscape`/`jsUnescape`),
`expr/ExportAgent` (`IExportAgent`), the output half of `type/AlphaCode` (`fromItemType`,
`fromSequenceType`, `makeTree` and the writer; the parser comes with loading SEF files), and the
`export` and `explain` methods of the expressions, instructions, FLWOR clauses, patterns, node
tests, comparers (`save`), sort keys, function items, maps and arrays, modes and rules
(`SimpleMode.processRules` with its group actions, `CompoundMode`, `RuleManager`), keys,
accumulators, components, user functions, global variables and the executables
(`PreparedStylesheet.explain`, `XQueryExpression.explain`). With them come
`XsltExecutable.Explain` and `XQueryExecutable.Explain` in the API, `-explain` (to a file, or
to standard error) on the command line, and `saxon:explain="yes"` on `xsl:template` and
`xsl:function`, which logs the optimized body through the configuration's logger.

Saxon-HE writes the same tree to a SEF file only through Saxon-EE's export, so the parts that
serve only that aren't ported: `StylesheetPackage.export`, `CharacterMap.export`,
`DecimalSymbols.export`, the space-stripping rules' `export`, the export agents of
`function-lookup` and bound user functions, `ApplyFn`'s extra attributes, and the `schemaRole`
attribute (schemas need Saxon-EE).

Differences:

- Where the Java's order comes from an `IntHashMap` (a window clause's variables, which decides
  their slots, and a mode's rule chains for named elements and attributes), the port replays
  the Java's table (`Z.IntHashMapOrder`) so the order is the same. The stylesheet's functions,
  named templates and accumulators, and a query's functions, come from `HashMap`s whose keys'
  hash codes take in a `NamespaceUri`'s identity hash code, so their order in the Java can
  change from one JVM to another; the port gives them in declaration order.
- A user function's streamability is always `U` (unclassified), as Saxon-HE has no streaming.
- `-explain` on a query never sets `saxon:indent-spaces`, as in the Java, whose test for it
  can't be true (146, kept: Saxon-HE wouldn't set it anyway).

Checked against the Java: `ExplainReferenceTests` explains the 30 queries and stylesheets of
`ExplainReference.inputs.txt` and expects what `tools/reference/ExplainReference.java` gets
from Saxon-HE (`ExplainReference.expected.txt`); both sides sort the functions, templates and
accumulators above, sort the members of a choice made from a `UType` (the Java's
`UType.decompose` is a `HashSet` of enum constants), and number anonymous functions `f_#` (the
Java names them by identity hash code). `CommandLineReferenceTests` runs `-explain` for a
stylesheet and a query, to standard error and to a file.

Java bugs not kept (details in [SAXON-BUGS.md](SAXON-BUGS.md)):

- `ExpressionPresenter.jsUnescape` parses `\u` escapes from the `u` as a decimal number, so every
  one fails with `NumberFormatException` (143); the port reads the four hexadecimal digits.
- `ErrorExpression.export` writes `isTypeErr="1"` for an error that isn't a type error and `"0"`
  for one that is, the reverse of what `PackageLoaderHE` reads (144); the port writes `"1"` for a
  type error.
- `EvaluateInstr.copy` drops the default XPath namespace, so `dxns` never appears in the
  explain output of `xsl:evaluate` (145); the port copies it.
