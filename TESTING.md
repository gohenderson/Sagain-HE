# Testing

## In CI (every pull request)

- **Build** (`.github/workflows/build.yml`):
  - *Java reference*: checks `java/` is exactly Saxonica's zip (`tools/extract-source.sh`), and
    the zip is byte for byte the one in Saxonica's repository (`tools/verify-upstream.sh`),
    compiles Saxon-HE 13.1 with Maven, runs a smoke test (an XQuery through the Java), and
    checks the committed reference answers are still what the Java says (below).
  - *.NET build and tests*: builds every target with warnings as errors, checks code style
    (`dotnet format --verify-no-changes`), runs the xUnit tests on net6.0, net7.0, net8.0,
    net9.0, net10.0 and net11.0 (net6.0 and net7.0 as programs: BUILDING.md), with the Peppol
    validation rules fetched (below), and packs the library.
  - *.NET Framework 4.6.2+ tests*: the tests on .NET Framework 4.8, on Windows: net48; net472,
    which runs the library's net462 build; and net462, on xUnit v2's console runner (no xUnit v3
    supports 4.6.2), which runs it with 4.6.2's compatibility switches. The Peppol tests are
    left out of net462 (they need `Assert.Skip`, which v2 hasn't got).
- **QT3 conformance** and **XSLT 3.0 conformance** (`build.yml`): the W3C test suites, below;
  they report pass rates in the job summary, and fail when the failures aren't exactly the
  known ones (below, "Known failures").
- **CodeQL** (`codeql.yml`): code scanning of the workflows and the C# (not the Java original: SECURITY.md).
- **Warm caches** (`warm-caches.yml`): on main, saves the Peppol rules and the Java reference's
  Maven repository as caches pull requests restore (a pull request can't restore another pull
  request's caches), when what they hold changes and weekly.

## The tests

`tests/Saxon.Tests` (xUnit v3), by namespace. A ported part's tests check it against the
Java original: values the Java source states (for example
`SaxonVersionTests.ItMatchesTheJavaSource` reads `Version.java`), and answers from the Java
reference build for the same input.

### Reference answers from the Java

For a part that can be run on its own, a small Java program in `tools/reference/` runs Saxon's
Java classes on a list of inputs and writes what they answer, one `operation<TAB>result` line
each, to a file next to the tests. A C# test runs the same operations on the port and expects
the same lines. CI's Java job runs the program again and fails if the committed file differs,
so the expected answers are always the Java's own.

- `net.sf.saxon.str`: `tools/reference/StrReference.java`, with
  `tests/Saxon.Tests/Str/StrReference.inputs.txt` (strings of every width: empty, ASCII,
  Latin-1, BMP, outside the BMP, whitespace) and `StrReference.expected.txt` (about 30,000
  answers: every implementation of `UnicodeString` on lengths, code points, positions,
  searches, substrings, hash codes, comparisons and concatenation, plus `StringTool`,
  whitespace compression, `ZenoString`'s segments and strings past 65,536 code points).
  `StrReferenceTests` checks the port against it; `UnicodeStringTests` covers the .NET API and
  the deliberate differences (ARCHITECTURE.md).
- `net.sf.saxon.value` and `net.sf.saxon.type`: `tools/reference/ValueReference.java`, with
  `tests/Saxon.Tests/Value/ValueReference.inputs.txt` (lexical forms, chosen doubles, floats and
  decimals, and thousands of random ones from a fixed seed) and `ValueReference.expected.txt`
  (about 90,000 answers: casting strings to every ported type, number parsing and printing,
  arithmetic, rounding, comparison, hash codes, `UType` and the converter table, plus upper and
  lower case mapping of every code point). `ValueReferenceTests` checks the port against it;
  `ValueTests` covers the .NET API, and `LargeTextBufferTests` covers `LargeTextBuffer` across
  its segment boundaries.
- Dates, times, durations, QNames and NOTATIONs: `tools/reference/CalendarReference.java`, with
  `tests/Saxon.Tests/Value/CalendarReference.inputs.txt` (values of every date, time and
  duration type, with and without timezones, at leap years, month ends and the edges of each
  range, plus QName and NOTATION strings) and `CalendarReference.expected.txt` (about 14,000
  answers: components, timezone adjustment, match keys, map keys, casting to every type,
  duration arithmetic, comparing and subtracting pairs, adding durations, and parsing under
  XSD 1.0 rules). `CalendarReferenceTests` checks the port against it.
- Names, namespaces and attributes (`net.sf.saxon.om`): `tools/reference/OmReference.java`, with
  `tests/Saxon.Tests/Om/OmReference.inputs.txt` (lexical QNames, EQNames and Clark names, valid
  and not) and `OmReference.expected.txt` (about 15,000 answers: `QNameParser` under several
  settings, the name pool, every kind of `NodeName` compared with every other, the prefix pool,
  and thousands of operations on namespace maps and attribute maps). The operations are chosen
  by a small pseudo-random generator (a 64-bit linear congruential generator with a fixed seed)
  written the same way in the Java and the C#, so both make the same choices.
  `OmReferenceTests` checks the port against it; `OmTests` covers the .NET API and the
  deliberate differences.
- Sequences and iterators (`om`, `tree.iter`, the range iterators, `SequenceExtent`,
  `IntegerRange` and `ma.zeno`): `tools/reference/SequenceReference.java`, with
  `tests/Saxon.Tests/Om/SequenceReference.inputs.txt` (sequences of integers, strings, untyped
  values, booleans and doubles, from empty to seven items) and `SequenceReference.expected.txt`
  (about 9,400 answers: every kind of grounded sequence asked for its items, string value,
  effective boolean value, subsequences and concatenations; each kind of iterator stepped
  through, with its length, look-ahead, residue, focus and reverse at every step; memo and
  lazy sequences, including errors; focus tracking; integer ranges and the range iterators;
  and 600 random operations on a `ZenoChain`, with the sizes of its segments). Calls that hit
  a bug in the Java (SAXON-BUGS.md) are skipped on both sides. `SequenceReferenceTests`
  checks the port against it; `SequenceTests` covers the .NET API and the bug fixes.

- Nodes and axes (`om`, `tree.util.Navigator`, the node tests in `type.gnode` and
  `pattern`): `tools/reference/NodeReference.java`, with
  `tests/Saxon.Tests/Om/NodeReference.inputs.txt` (eight small XML documents with
  namespaces, attributes, comments, processing instructions and mixed content) and
  `NodeReference.expected.txt` (about 19,000 answers: `AxisInfo`'s tables, the QName tests
  and node tests asked for their properties and matched against names and nodes, and for
  every node of every document its names, string value, every axis, document order against
  every other node, path, number and generated key). Both sides read the documents into a
  small tree model of their own (`SimpleNode` in the Java, `TestNode` in the C#) that has
  only parents, children, attributes and namespaces, so the axes, ordering and paths come from
  the code being ported; the Java program also builds Saxon's tiny tree of each document and
  fails if it answers differently. Calls that hit a bug in the Java (SAXON-BUGS.md) are
  skipped on both sides. `NodeReferenceTests` checks the port against it, and runs the same
  document checks again on the port's own tiny tree (what the Java checks of its tiny tree);
  `NodeTests` covers the bug fixes and the .NET API.
- The tiny tree (`tree.tiny`, with `TinyBuilder` and the XmlReader loader):
  `tools/reference/TinyTreeReference.java`, with
  `tests/Saxon.Tests/Tree/TinyTreeReference.inputs.txt` (thirteen documents: whitespace text,
  textual elements, more than ten siblings for the parent pointers, CDATA, character and
  internal entities, DTD attribute defaults, `xml:id` and `xml:base`, namespace redeclarations,
  comments and processing instructions outside the document element, normalized attribute
  values) and `TinyTreeReference.expected.txt` (about 37,000 answers: the tree's arrays and
  text buffers; for every node its kind, names, class, string and typed values, base URI,
  generated ID, ID flags, namespaces, every axis through the node's own iterators with seven
  kinds of test, atomized children, document order and equality; `selectID`; copies of the
  document and of each element into new trees, as arrays; and `java.net.URI`'s resolve, which
  the port has as `JavaUri`). The Java parses with SAX and the port with `XmlReader`, so the
  documents avoid what an `XmlReader` can't report (ARCHITECTURE.md). `TinyTreeReferenceTests`
  checks the port against it; `TinyTreeTests` covers the loader's settings, security, errors,
  line numbers, the condensed builder and the builder monitor.
- The linked tree (`tree.linked`, with `LinkedTreeBuilder`): `tools/reference/LinkedTreeReference.java`,
  with `tests/Saxon.Tests/Tree/LinkedTreeReference.inputs.txt` (the tiny tree's thirteen
  documents) and `LinkedTreeReference.expected.txt` (about 36,600 answers: for every node of the
  parsed linked trees its kind, names, class, string and typed values, base URI, generated ID, ID
  flags, sibling position, root, the stepping methods (`getFirstChild`, `getNextInDocument`,
  `getSuccessorElement` and so on), namespaces, every axis through the linked tree's own
  iterators with seven kinds of test, children, document order and equality; `selectID`; copies
  of each document and each element into new linked trees, with and without a document node;
  four trees built from events with locations, with and without line numbers and a document
  node (line and column numbers, system IDs, base URIs, `xml:id` whitespace, nilled elements, an
  element at the top of an entity, the builder monitor's marks); and about 60 changes in place,
  each on a new tree, printed as the tree after with its IDs and document order: inserting
  children and siblings (merging text), from this tree and another, deleting nodes and
  attributes, replacing, renaming, adding and removing attributes and namespaces, string values,
  type annotations, and the errors for each). The changes avoid the Java bugs the port doesn't
  keep (SAXON-BUGS.md, 74 to 78). `LinkedTreeReferenceTests` checks the port against it;
  `LinkedTreeTests` covers those bugs, tree models, line numbers from the parser and XPath on a
  linked tree.
- Regular expressions (`regex`): `tools/reference/RegexReference.java`, with
  `tests/Saxon.Tests/Regex/RegexReference.inputs.txt` (about 3,000 regular expressions, each
  with flags and an input: every construct, quantifier, back-reference, flag, escape, Unicode
  category and block, case-blind matching, XPath 4.0's additions, and syntax errors; most come
  from a fixed-seed generator, the rest are chosen) and `RegexReference.expected.txt` (for each,
  what Saxon's Java engine gives for `matches`, `containsMatch`, `tokenize`, `replace` and
  `analyze-string`, or the error code and message). `RegexReferenceTests` checks the port
  against it; `IntSetTests` covers the bug fixes in the integer sets and the engine.
- Java's collator and normalizer (`Sagain.JavaText`, and the collations built on it):
  `tools/reference/JavaTextReference.java`, with
  `tests/Saxon.Tests/JavaText/JavaTextReference.inputs.txt` (about 700 strings, 63 locales, 32
  rule sets and 81 collation URIs) and `JavaTextReference.expected.txt` (what Java 21 gives:
  the four normalization forms of every code point, hashed by block, and of each string;
  comparisons and collation keys under each locale, strength, decomposition and rule set, with
  the messages of invalid rules; and comparisons, keys and substring matching through Saxon
  under each collation URI). `JavaTextReferenceTests` checks the port against it, and CI runs
  the tests once more in invariant-globalization mode, where .NET's own collation and
  normalization do nothing. It leaves out what the Java crashes or hangs on (SAXON-BUGS.md 158
  and 159), which `CollationTests` covers.
- XPath (`expr`, `expr.parser`, `sxpath`, `functions`, `ma`): `tools/reference/XPathReference.java`,
  with `tests/Saxon.Tests/Sxpath/XPathReference.inputs.txt` (about 1,900 XPath expressions:
  literals and numbers, arithmetic, comparisons of every kind, casts, ranges, `for`, `let`,
  `some`, `every` and `if`, paths, axes, filters, unions, intersections and differences over a
  small document, `instance of`, `treat as` and `castable as` with every kind of sequence
  type, function items (inline functions and closures, `f#N`, dynamic calls, partial
  application, arrows, function types) and the higher-order functions, maps (constructors,
  `map(...)` types, every `map:` function, a map called as a function), arrays (constructors,
  `array(...)` types, every ported `array:` function, an array called as a function), lookups
  (`?`), `fn:apply`, the regex functions (`matches`, `replace`, `tokenize`,
  `analyze-string`), `sort` and `array:sort` (keys, collations, NaN, values that can't be
  compared, stability, more than 32 items), collations (HTML and Unicode case-insensitive,
  alphanumeric, `collation-key`, and UCA and Saxon collation URIs with each parameter),
  `format-number` (every kind of picture and picture error, numeric types, rounding, NaN and
  infinity, and decimal format names), `format-integer` (decimal-digit pictures and grouping
  in several digit families, ordinals, words, letters, Roman numerals, other numbering
  sequences, languages and the picture errors), `format-date`, `format-time` and
  `format-dateTime` (every component and presentation, widths, names, timezones, places,
  calendars and the errors), `parse-ietf-date` (each form of date, time and timezone, 24:00, two-digit years, whitespace
  and every error), `parse-json`, `json-to-xml` and `xml-to-json` (values, nesting, duplicates,
  escapes, surrogates, the fallback function, liberal parsing, numbers, each option and the
  errors), `parse-xml` and `parse-xml-fragment` (entities, DTD attribute defaults, namespaces, text
  declarations, line endings and node identity), `resolve-uri` (RFC 2396's examples, server and registry authorities, IPv4 and IPv6
  hosts, ports, empty paths, queries and fragments, escapes, spaces, non-ASCII characters,
  `classpath:` bases and every error), `deep-equal` on atomic values, nodes (over two documents), maps, arrays
  and function items, every ported
  function with ordinary, empty, wrong and edge-case arguments, the
  optimizer's rewrites of function calls, variables of several types, and syntax, static and
  dynamic errors; a line
  `doc<TAB>xml` sets the document that is the context item, and `nodoc` takes it away; a line
  `plan<TAB>expression` gives the expression tree after type checking and optimization, as
  its `toString()` shows it, so that the optimizer's rewrites are compared too) and
  `XPathReference.expected.txt` (for each expression, what Saxon's Java XPath API gives by
  iterating and by evaluating: each item's type and value, or a node's path, or the error code
  and message). `XPathReferenceTests` checks the port against it; `DeepEqualTests` checks XPath 4.0's
  `deep-equal` options, which XPath 3.1 can't reach, against answers from the Java's
  `DeepEqual` called directly; `FormatNumberTests`, `FormatIntegerTests` and `FormatDateTests`
cover decimal formats and the formatting bug fixes; `UnparsedTextTests` reads files in
  several encodings and checks the results and errors (checked against the Java's `Query`
  on the same bytes), the Java bugs, and resolvers; `TraceAndEnvironmentTests` checks
  `fn:trace`'s lines (checked against the Java's `Query`) and the environment variable functions
  with a resolver of its own; `XPathTests` covers the
  bug fixes, the license check, warnings, error locations, the API, what isn't ported yet, and
  which classes the optimizer chooses. The program prints UTF-8 whatever the platform's
  default.

- XQuery (`query`): `tools/reference/QueryReference.java`, with
  `tests/Saxon.Tests/Query/QueryReference.inputs.txt` (about 290 queries: version
  declarations, global variables (forward references, circularity, types, external ones with
  and without defaults, `%private`), user functions (typed parameters and results, overloading
  by arity, recursion, mutual and forward references, tail calls recursing 100,000 deep
  through `if`, `switch`, `typeswitch`, `let`, `for` and `and`, on the function itself and on
  another, function references, partial
  application, `function-lookup`, reserved namespaces, annotations), namespace declarations,
  every setter in the prolog, decimal formats, options, the context item declaration,
  `import schema`, a document as context item, entity and character references, FLWOR
  expressions (`for` with positions, types and `allowing empty`, `let`, `where`, `count`,
  `order by` with directions, empty ordering and collations, `group by` with keys, types and
  collations, and sliding and tumbling windows), node constructors (direct elements with
  attributes, enclosed expressions, namespaces, entities, CDATA and boundary space, and the
  computed constructors of each kind of node, serialized with `fn:serialize`), the
  `copy-namespaces` and `construction` declarations, `try`/`catch` (name tests, nesting and
  the error variables), `typeswitch`, `switch` (NaN, the empty sequence and untyped values),
  string constructors, extension expressions (pragmas), quantified expressions with types,
  `validate`, and the errors of each) and `QueryReference.expected.txt` (what Saxon's Java XQuery API gives for
  each: each item's type and value, or a node's path, or the error code and message; `\n` in
  a query is a newline, `doc<TAB>xml` sets the context item, and the external variable `$p` is
  42). `QueryReferenceTests` checks the port against it; `XQueryTests` covers the Java bugs,
  the differences ARCHITECTURE.md lists, and runaway recursion. `ModuleImportTests` imports
  library modules from files (functions and variables, private functions, modules that import
  each other, a declared encoding and a UTF-16 byte order mark, a module URI resolver, and the
  errors for a missing, a main or a mismatched module), with answers checked against the
  Java's query API on the same files.

- XSLT patterns (`pattern`): `tools/reference/PatternReference.java`, with
  `tests/Saxon.Tests/Pattern/PatternReference.inputs.txt` (about 280 patterns over a small
  document with namespaces, attributes, comments and a processing instruction: node tests of
  every kind, names and wildcards, paths with `/` and `//`, absolute paths, unions,
  intersections and differences, predicates (positional and not, nested, several), predicate
  patterns `.[...]`, `id()`, `root()` and `doc()`, the axes allowed and not, and syntax and
  static errors) and `PatternReference.expected.txt` (for each, after compiling it as the
  Java's `Pattern.make` does and type-checking and optimizing it as the stylesheet compiler
  does: the class of the pattern, its text as rebuilt from its parts, its default priority,
  UType and item type, and every node of the document it matches; or the error code and
  message). The parts of a UType and of a node test for several kinds of node come in the
  order of a Java `HashSet`, so both sides sort them. `PatternReferenceTests` checks the port
  against it; `PatternTests` covers the .NET API.

- XSLT modes and template rules (`trans`, `trans.rules`, and the template instructions of
  `expr.instruct`): `tools/reference/ModeReference.java`, with
  `tests/Saxon.Tests/Trans/ModeReference.inputs.txt` (about 40 small tests, each a set of
  modes, template rules and named templates, built by hand as the stylesheet compiler would
  build them, since it isn't ported yet; then about 100 applications of templates to parts of a
  document: each built-in rule set (`on-no-match`) on every kind of node, atomic values, arrays
  and maps; choosing a rule by precedence, priority and declaration order; ambiguous matches
  with a warning, an error or silently; conflicting `xsl:mode` properties; rules for atomic
  values and functions; named modes and `#current`; `xsl:next-match`, `xsl:apply-imports` and
  `xsl:call-template`; parameters, required parameters and tunnel parameters, passed through
  built-in rules too; typed and untyped modes; patterns that can never match; union patterns;
  and names in namespaces) and `ModeReference.expected.txt` (what each application produces,
  or the error code and message). `ModeReferenceTests` checks the port against it;
  `ModeTests` covers the rule manager, the controller's initial mode, context item
  requirements, parameter sets and mode properties.

- The XSLT stylesheet compiler (`style`, and `XsltController`): `tools/reference/XsltReference.java`,
  with `tests/Saxon.Tests/Style/XsltReference.inputs.txt` (398 stylesheets, one a line: literal
  result elements and attribute value templates, text value templates, the core instructions
  and declarations, modes and `on-no-match`, named templates, parameters and tunnel parameters,
  functions and memo functions, tail calls (`xsl:call-template`, `xsl:apply-templates`,
  `xsl:next-match` and function calls recursing up to 100,000 deep), global and local variables and their circularities, sorting, keys, XPath 1.0
  compatibility mode, grouping, `xsl:analyze-string`, `xsl:number`, `xsl:iterate`,
  `xsl:perform-sort`, `xsl:where-populated`, `xsl:on-empty`, attribute sets, character maps,
  `copy-of()`, `snapshot()`, `xsl:fork`, `xsl:result-document` and `current-output-uri()`,
  accumulators, `xsl:merge`, `xsl:source-document`, `xsl:evaluate`, packages, unions of the attribute and child axes, whitespace stripping, `use-when`, simplified stylesheets, `xsl:output` and the
  serializer with no method, and static and dynamic errors; each run against the source
  document of the `doc` line before it, or with `xsl:initial-template` after `nodoc`; the
  packages of the `lib` lines before it, until `nolib`, are compiled first and put in the
  package library, for `xsl:use-package`) and
  `XsltReference.expected.txt` (the serialized result, or the first error's code and message).
  The base output URI is `file:///reference/out/principal.xml`, and each secondary result is
  kept in memory by a result document resolver and shown after the principal result, as
  `[uri]` on a line and then its serialization. Both sides' resource resolvers serve one input
  document, `file:///reference/in/a.xml`, from memory, for `xsl:source-document` and `doc()`.
  Both sides write to a serializer made with the controller's pipeline configuration, as the
  Java's API does, so the output knows it is XSLT (a repeated attribute replaces the first,
  rather than failing with XQDY0025).
  `XsltReferenceTests` compiles and runs each with the port and expects the same, except where
  SAXON-BUGS.md records a Java bug the port doesn't keep (79); `XsltTests` covers those
  differences and the parts added for it, `ResultDocumentTests` the result document
  resolvers and the principal output gatekeeper, and `AccumulatorTests` the accumulator
  manager (with bug 83) and `use-accumulators`.

- The API (`Sagain.Api`, the port of `s9api` and `s9api.streams`): `tools/reference/ApiReference.java`,
  with `tests/Saxon.Tests/Api/ApiReference.inputs.txt` (the document most calls work on) and
  `ApiReference.expected.txt` (one `name: result` line for each of a fixed list of calls:
  names, atomic values, documents and their nodes, the XPath compiler, executable and selector,
  serializers, maps and arrays, streams, extension functions, item types, function items,
  destinations, whitespace stripping, line numbers and collations, and the XSLT and XQuery
  compilers, executables, transformers and evaluators; a failure is the exception's class and
  message). `ApiReferenceTests` makes the same calls on the port and expects the same, except
  for the Java bugs it lists (47, 86-94) and a parser's own message; `ApiTests` covers those
  bugs by name and the .NET shapes (streams, files, `TeeDestination`, caching, base URIs,
  extension function definitions, stripping a supplied tree, a query's error list).
  `ApiReference` also checks the resource resolver of a selector, transformer and evaluator
  (asked before the configuration's, and passed on by `fn:transform`); `ResourceResolverTests`
  repeats those with the legacy `XsltTransformer` and two selectors of one expression, and
  `DocumentBuilderTests` covers `Build` from a `Uri`, `Stream`, `TextReader` and `XmlReader`,
  which SaxonCS has and the Java doesn't.
- `fn:transform`: `tools/reference/TransformReference.java`, with
  `tests/Saxon.Tests/Functions/TransformReference.inputs.txt` (one `name<tab>expression` line
  for each call: the delivery formats, secondary results, parameters, invocations, the option
  errors and requested properties) and `TransformReference.expected.txt` (what each gives,
  evaluated as XPath with a fixed stylesheet as `$ss`, a small document as the context item,
  and `file:///base/q.xpath` as the static base URI; a failure is its error code and message).
  `TransformReferenceTests` runs the same expressions on the port, except for the Java bugs it
  lists (95-97) and a parser's own message.
- `fn:path`, `stream-available`, `saxon:doc`, `saxon:map-untyped-contains`, and
  `collection()` and `uri-collection()` (the `coll.*` cases, on the directories, catalogs and
  ZIP files in `FunctionReference/coll`):
  `tools/reference/FunctionReference.java`, with
  `tests/Saxon.Tests/Functions/FunctionReference.inputs.txt` (one `name<tab>expression` line
  each) and `FunctionReference.expected.txt` (what each gives, evaluated in an XSLT stylesheet
  whose base URI is in `tests/Saxon.Tests/Functions/FunctionReference`, the folder of the
  documents the expressions read; that folder's URI is printed as `DIR/`).
  `FunctionReferenceTests` evaluates the same expressions in the port, except for the Java
  bugs it lists (98-103), a parser's own messages, and XInclude, which the port's parser
  hasn't got.
- Configuration features (`Processor.GetConfigurationProperty`, `SetConfigurationProperty`,
  and the feature names, codes and defaults): `tools/reference/FeatureReference.java`, with
  `tests/Saxon.Tests/Api/FeatureReference.inputs.txt` and `FeatureReference.expected.txt`,
  checked by `FeatureReferenceTests`, except for the Java bug it lists (104).
- `Configuration`'s own members (the factories, licensing answers, label, XML version, parse
  options, boolean properties, module URI resolver and fatal-error reporting):
  `tools/reference/ConfigurationReference.java`, which takes no inputs, with
  `tests/Saxon.Tests/ConfigurationReference.expected.txt`, checked by `ConfigurationTests`.
- The push API (`Processor.NewPush`): `tools/reference/PushReference.java`, with
  `tests/Saxon.Tests/Api/PushReference.inputs.txt` (one `name<tab>destination<tab>op...` line
  each, the operations building a document on a stack of containers) and
  `PushReference.expected.txt` (the serialized result or the node built, or the exception),
  checked by `PushReferenceTests`, except for the Java bug it lists (106).
- The sapling API (`Sagain.Sapling`): `tools/reference/SaplingReference.java`, with
  `tests/Saxon.Tests/Sapling/SaplingReference.inputs.txt` (one `name<tab>output<tab>op...` line
  each, the operations building a tree of sapling nodes, directly or with the DSL) and
  `SaplingReference.expected.txt` (the tree serialized, converted to an `XdmNode` or read
  as a source, or the exception), checked by `SaplingReferenceTests`; `SaplingTests` checks
  the rest.
- External objects (`XdmExternalObject`): `tools/reference/ExternalReference.java`, with
  `tests/Saxon.Tests/Api/ExternalReference.inputs.txt` (one `name<tab>expression` line each,
  evaluated with variables bound to external objects of classes alike in Java and C#) and
  `ExternalReference.expected.txt` (the results, then some s9api calls on external objects
  and their types; each program prints its own names for the types as the same
  placeholders), checked by `ExternalReferenceTests`, except for the differences and the Java
  bug it lists (107).
- The command line (`net.sf.saxon.Transform` and `net.sf.saxon.Query`):
  `tools/reference/CommandLineReference.java`, with
  `tests/Saxon.Tests/Cmd/CommandLineReference.inputs.txt` (one `name<tab>arguments` line each,
  `t.` for Transform and `q.` for Query) and `CommandLineReference.expected.txt` (each command's
  exit code, standard output, standard error and output file, run in
  `tests/Saxon.Tests/Cmd/CommandLineReference`, printed as `{dir}`).
  `CommandLineReferenceTests` runs the same commands in the port, which says `Sagain-HE` and
  `sagain transform` where the Java says `SaxonJ-HE` and `net.sf.saxon.Transform`,
  except for the Java bugs it lists (25, 105), error columns, and Java stack traces.
- Trace listeners (`-T`, `-Tlevel`, `-Tout`, `-TC`, and the saxon:trace mode warning): the same
  program, with `tests/Saxon.Tests/Trace/TraceReference.inputs.txt` and
  `TraceReference.expected.txt`, run in `tests/Saxon.Tests/Trace/TraceReference`.
  `TraceReferenceTests` compares them without columns or the lines of source text nodes (where
  the port's parser puts nodes), and takes the port's answer from
  `TraceReference.differences.txt` where it differs on purpose: JNodes, pull-only FLWOR, and
  the Java bugs 109 and 110. `-TP` reports timings, so the test only checks the report's start.

To add inputs or operations, change the Java program and the C# test together, then
regenerate the answers (BUILDING.md).

## Peppol and EN 16931 validation

`Peppol/PeppolValidationTests` validates e-invoices with the published business rules, which
are Schematron run as XSLT: CEN's EN 16931 UBL rules (`EN16931-UBL-validation.xslt`) and
OpenPeppol's Peppol BIS Billing 3 UBL rules (`PEPPOL-EN16931-UBL.sch`, compiled to XSLT by
SchXslt on the port as the tests start). It checks them against the VEFA unit tests published
with the rules: 1,497 invoices and credit notes, each listing the rules it must break (as an
error or a warning) or must pass. CEN's tests and examples run the EN 16931 rules alone, as
they aren't all Peppol invoices; Peppol's run both sets. The examples must break no rule.

The rules, their tests and SchXslt are other projects' files (EUPL 1.2, and MIT for SchXslt),
so they aren't committed. `tools/fetch-peppol.sh` fetches them at pinned commits (and SchXslt
1.10.1 from Google's mirror of Maven Central, or Maven Central, checked by its SHA-256) into
`.peppol/`, and the tests run when `SAGAIN_PEPPOL_DIR` names that directory; without it they
are skipped:

```sh
tools/fetch-peppol.sh
SAGAIN_PEPPOL_DIR=$PWD/.peppol dotnet test --project tests/Saxon.Tests/Saxon.Tests.csproj -f net10.0
```

CI's .NET job fetches them and runs the tests on net6.0 to net11.0 (not on .NET Framework 4.8,
whose job is on Windows). When the rules were added, every one of the 1,497 test documents gave
the same failed assertions, with the same flags, on the Java reference build as on the port,
and the EN 16931 rules gave byte-identical reports for all 29 examples. To move to newer
rules, change the commits in `tools/fetch-peppol.sh`.

## Conformance

Once XPath runs, the W3C test suites decide what "done" means:
[QT3](https://github.com/w3c/qt3tests) for XPath and XQuery, and the
[XSLT 3.0 test suite](https://github.com/w3c/xslt30-test). Saxonica's test drivers are in
`saxon-resources-13.zip` (`drivers/java`), an asset of the `saxon-he-13.1-archive` release.
They run Saxon through s9api, which was ported after the port's own drivers were written.

### QT3 (XPath 3.1 and XQuery 3.1)

`tests/Saxon.Qt3` is a console program that runs QT3's XPath 3.1 test cases through the port's
XPath API (`Sagain.Sxpath`), or with `--xquery` its XQuery 3.1 test cases through the port's
XQuery API (`Sagain.Query`), and counts, for each test set:

- *passed* and *failed*: a different error code from the one expected fails, though
  Saxonica's driver lets it pass, since the code is part of the behaviour the port keeps (a
  code in the catalogue may be an EQName; with a prefix, only its local part is compared);
- *N/A*: the test case's dependencies leave it out of Saxon-HE's XPath 3.1 (XQuery only,
  XPath 4.0, or with `--xquery`, XPath only and XQuery 4.0, schema awareness and other features HE hasn't got, XML 1.1 and the older editions of XML 1.0, and for now the
  dependencies the driver doesn't check, such as languages other than English, calendars and
  Unicode versions). Saxon-HE's other optional features are met: the namespace axis, module
  import, serialization, DTD infosets, Olson timezones and collections;
- *not run*: the driver can't set up its environment (schemas, validated sources) yet. It lists
  why, most common first. An environment's resources (for `unparsed-text()` and `json-doc()`)
  are given by an `IResourceResolver` that maps each resource's URI, relative to the
  environment's file, to its file. Without a `static-base-uri` in the environment, the static
  base URI is the file holding the query's text (the test set's, or the test's own `file`), as
  the catalogue's schema says and Saxonica's driver does. A source with a `uri` is parsed with
  that URI, relative to the environment's file, as its base URI, as Saxonica's driver does
  (`fn-transform-42` expects it as the stylesheet's static base URI). An environment's source documents go into each
  evaluation's document pool under their URIs (the `uri` attribute, or the file's), as Saxon's
  `Controller` registers a context item or parameter, so that `doc()` and `document-uri()`
  find them. An environment's collections are registered with the configuration for the test
  (`uri=""` as the default collection): their sources parsed with their URIs as base URIs,
  and their queries run, as in Saxonica's runner. Test sets are read keeping whitespace, as an expected string
  can be all whitespace. `assert-deep-eq` uses the port's
  `fn:deep-equal`. `assert-xml` serializes the result (`fn:serialize`, method xml, no XML
  declaration) and passes if the text is the expected text, or if both, without whitespace at
  their ends, parse (`fn:parse-xml-fragment`) to deep-equal fragments, which ignores namespace
  prefixes; with a `file`, the expected text is the file's, less any XML declaration, as in
  Saxonica's driver. `assert-serialization-error` passes when the query fails with an error, as `error` does.
  A source with a URI can also be read by that URI through the resource resolver (as
  `fn:transform`'s `stylesheet-location` reads it). Saxon reads XML 1.0, fifth edition, so the `xml-version` dependencies "1.0" and "1.0:5+" are
  met and "1.1" and "1.0:4-" aren't. An environment's collations are the port's; the catalogue's own
  `…/collation/caseblind` is registered as a secondary-strength collation, which ignores case.
  An environment's decimal formats are declared on the static context, as XQuery's
  `declare decimal-format` declares them: an inconsistent one is the test's error.

With `--xquery`, a test is compiled with a `StaticQueryContext` (the environment's namespaces,
static base URI and default collation) and run with a `DynamicQueryContext` (the context item).
An environment's parameters and `$` sources are declared as global variables with their
values (`DeclareGlobalVariable`), except a parameter marked `declared="true"`, which the query
declares itself as external and which is given its value as a parameter. The source documents
go into the configuration's global document pool for the length of the query, where `doc()`
finds them. A test case's library modules (its `module` elements) are given by an
`IModuleUriResolver`: for a module namespace, the listed modules whose `location` matches a
location hint, or, if none does, all those for the namespace. The configuration sets
`XQueryMultipleModuleImports` (Saxon's `Feature.XQUERY_MULTIPLE_MODULE_IMPORTS`), as XQuery 3.1
(4.12.2) asks for every module of an imported namespace, however it's reached (test case
`modules-31`). An environment's decimal formats are declared in the query's prolog (after its
version declaration, if any), as Saxonica's driver does, since a query's static context has
none of its own. When an assertion looks at the serialization (`serialization-matches`,
`assert-serialization-error`), the query is run again into a serializer with the parameters its
prolog declares (`declare option output:…`), as Saxonica's driver does; a serialization error
is the query's error, and `serialization-matches` passes when its regular expression (XPath 3.0
syntax, with the assertion's `flags`) matches somewhere in the text. The assertions are still XPath
expressions; an `assert` has the result as its context item too when it's a single item, as
test cases such as `modules-32` (`/result/impl = "hello"`) expect.
It also says how many failures come from parts the port hasn't got yet (they throw
`NotSupportedException`). CI's *QT3 conformance* job runs the whole catalogue at a fixed QT3
commit, for XPath and then for XQuery, and puts both tables in the job summary; it fails when
the failures aren't the known ones (below). To run it
yourself (BUILDING.md):

```sh
git clone --depth 1 https://github.com/w3c/qt3tests /tmp/qt3tests
dotnet run --project tests/Saxon.Qt3 -c Release -- /tmp/qt3tests fn-abs 'op-numeric-*' --failures
dotnet run --project tests/Saxon.Qt3 -c Release -- /tmp/qt3tests 'prod-*' --xquery --failures
```

Name test sets (a trailing `*` matches a prefix), or none for all of them. Still to come:
comparing the pass rate with the Java reference's on the same catalogue.

Some QT3 failures are Saxon's own: the Java reference (`net.sf.saxon.Query`, XQuery 3.1) gives
the same wrong answer, so the port keeps it.

- `fn-distinct-values-1` and `op-same-key/same-key-006` (XQuery): in XPath 3.1 mode
  `NumericValue.getXPathMatchKey` is the value itself, whose `equals` compares after type
  promotion but whose `hashCode` doesn't always agree (`xs:decimal('1.00000000000000001')`
  hashes as a fraction, `xs:double('1.0')` as the integer 1), and promotion isn't transitive
  anyway. So `distinct-values` keeps values that are `eq` to each other (both tests), and the
  Java answers `false` and 3 as the port does.
- `fn-random-number-generator-35` to `37`: Saxon 13 gives the generator XPath 4.0's record type,
  `record(number, next, permute, *)`, even under 3.1. An extensible record allows entries whose
  values aren't single items, so `next` isn't a `function() as map(xs:string, item())`; the
  Java answers `false` for `random-number-generator()?next instance of function() as
  map(xs:string, item())`, as the port does.
- `fn-distinct-values-mixed-args-012`: the Java gives both `1.2` values too.
- `app-spec-examples/fo-test-fn-contains-004` to `007`, `fo-test-fn-starts-with-004` to `007`,
  `fo-test-fn-ends-with-004` to `008`, `fo-test-fn-substring-before-004` to `006` and
  `fo-test-fn-substring-after-004` to `007` (XPath and XQuery): they expect the UCA collation's
  `alternate=blanked` to ignore hyphens and asterisks. Saxon-HE accepts and ignores `alternate`,
  so the Java answers `false`, `""`, `"abc"` and `"fghi"` exactly as the port does.
- `app-spec-examples/fo-test-fn-id-001` and `002`, `fo-test-fn-element-with-id-001` and `002`,
  and `fo-test-fn-idref-001` and `002` (XQuery): they use `validate lax`, and the catalogue
  doesn't mark them as needing schema validation; the Java fails with XQST0009 too.

### XSLT 3.0

`tests/Saxon.Xslt30` runs the [XSLT 3.0 test suite](https://github.com/w3c/xslt30-test) through
the port's stylesheet compiler (`Compilation.CompileSingletonPackage`) and `XsltController`,
with the same counts and options as the QT3 driver:

- *N/A*: the test's dependencies leave it out of Saxon-HE's XSLT 3.0, as Saxonica's own runner
  (`runner/saxon/test-saxon-ee.xsl` in the suite) decides for Saxon-EE, less what Saxon-HE
  hasn't got: schema awareness and streaming. The `XSD_1.1` feature is met either way: a test
  that needs it not satisfied runs with the configuration's XSD version set to 1.0 (for
  regular expressions, `xs:anyURI` and `type-available()`), as Saxonica's
  `Xslt30TestSuiteDriverHE` does. Also left out: XML 1.1 (System.Xml reads
  XML 1.0 only), numbering in languages other than English (Saxon-HE has only the English
  numberer), Unicode versions (Saxon 13's character classes are a later Unicode's, so the
  Unicode 6.0 tests fail on the Java too; the 1,460 Unicode 9.0 tests in `unicode-90` take
  about two and a half hours), sources read with
  XInclude (System.Xml has none, as SaxonCS's parser hasn't), test cases that read a resource
  over the network (the port reads only `file:` URIs by default: SECURITY.md), and the test
  cases Saxonica's runner leaves out. A `spec` dependency must include XSLT 3.0.
- *not run*: schemas. An environment's collections are registered
  with the configuration (`uri=""` as the default collection), their sources parsed with
  their URIs as base URIs (a source `file#id` is the element with that ID).

A test's static parameters (its own and its environment's) are set on the compiler, the others
on the controller. A principal package is compiled as the stylesheet; secondary packages go
in the configuration's package library (so `fn:transform` finds them too), and are compiled
when a package uses them. The principal source (role ".") becomes the global context item and the
initial match selection (the item its `select` chooses, if it has one); other sources with a URI are found by `doc()` through an
`IResourceResolver`. The initial template, initial mode and its `select` are used as given, with the
initial template's or mode's `param`s (tunnel or not) as its parameters.
An initial function is called with its (non-static) `param`s as arguments, in order, as s9api's
`Xslt30Transformer.CallFunction` does with a destination: it must be public, its arguments are
coerced to the parameter types, and its result is the principal result. With none of these,
templates are applied to the source, or `xsl:initial-template` is called. Messages
are dropped. The result is a document (the raw result with `tree="no"`), and is serialized
too, with the stylesheet's `xsl:output`, when the test asks for it or an assertion looks at
the serialization. `assert-xml` (with or without a file) passes when the serialized result and
the expected XML, without whitespace at their ends, parse to deep-equal fragments, or do so
once whitespace between tags is dropped from both (as Saxonica's own runner allows);
`assert-serialization` compares the text, also without whitespace at the ends and without
carriage returns (an expected file is read in the assertion's `encoding`), and
`serialization-matches` matches the serialization as written, carriage returns included. As in
Saxonica's runner, the base output URI is `principal-output.xml` in a folder for the test (or
the test's `output/@file`, relative to the test set's folder; `#absent` gives none). Secondary results
(`xsl:result-document`) are kept in memory, serialized, by a result document resolver, and
`assert-result-document` checks the one at its URI (resolved against the base output URI) as
a document parsed from that serialization (or the text, if it isn't XML); `xsl:result-document`
to the base output URI replaces the principal result. Each test runs
as described below ("Time limits"). The `dtd`, `HTML5`, `enable_assertions` (the driver then
enables `xsl:assert`), normalization-form and `iso-8859-1` dependencies are met.
`XSLT30_STACK=1` adds the stack trace to a crash's message. CI's *XSLT 3.0 conformance* job runs it all at a fixed
commit. To run it yourself:

```sh
git clone https://github.com/w3c/xslt30-test /tmp/xslt30-test
git -C /tmp/xslt30-test checkout fddf1cf920087e791f13315d68dfbe874d97dc56
dotnet run --project tests/Saxon.Xslt30 -c Release -- /tmp/xslt30-test template 'apply-*' --failures
```

Most of the XSLT 3.0 failures left are Saxon-HE's own (the Java's `net.sf.saxon.Transform`
gives the same result); all of them are in the known failures (below), with why. Among them:

- `static-032`: the Java also puts the processing instruction first in `@kinds`.
- `for-each-group-068`: the Java also gives `<one>3</one>` three times (the erratum E25
  example of grouping by a non-transitive equality).
- `number-2506`: the Java also numbers in English whatever the `lang`, as Saxon-HE has only
  the English numberer.
- `docbook-001`: DocBook's chunker needs an extension instruction Saxon-HE hasn't got, and the
  Java stops with the same `xsl:message` (XTMM9000).
- `sort-079`: the Java fails too, and in the same place, now that the port has Java's
  `RuleBasedCollator` (ARCHITECTURE.md, collations): it treats a hyphen as ignorable at primary
  strength, where the test's `alternate=non-ignorable` expects it to have a weight (Saxon-HE
  accepts and ignores `alternate`).

### Known failures

Each driver's `--expected-failures <file>` checks a run's failures against a list of the test
cases known to fail: `tests/Saxon.Qt3/expected-failures-xpath.txt` and
`expected-failures-xquery.txt`, and `tests/Saxon.Xslt30/expected-failures.txt`. A file has one
`test-set/test-case` a line, with `#` comments, and groups its test cases under why they fail:
Saxon's own answers (the Java gives the same), a different error code that the Java gives too,
port defects not fixed yet, and the few not compared with the Java yet. The exit code is 1
(and CI's job fails) when a test case fails that isn't listed (a regression, or a new known
failure to list with why), or when a listed test case in the test sets that ran doesn't fail any
more or isn't there (take it off the list in the same pull request). `--write-failures <file>`
writes every failure, with its reason, in the same form, as a start for a list.

### Time limits

Each test case runs on its own thread, with a 256 MB stack for deeply recursive stylesheets and
queries, and fails after 30 seconds (`--timeout <seconds>` changes it). The thread can't be
stopped (.NET has no `Thread.Abort`, and Saxon has no way to cancel a transformation or a query),
so the test cases run in a worker process, the same program started again: when one runs out of
time, the worker reports it and exits, and the driver starts a new worker at the next test case.
A test case that kills the worker (a stack overflow can't be caught) fails in the same way, with
the exit code, and so does one during which the worker stops answering. `--in-process` runs
everything in one process instead, for a debugger: a test case that runs out of time is then
left running in the background.
