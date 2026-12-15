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
| 26 | `functions/Subsequence_3.subSequence` | A length that ends past `Integer.MAX_VALUE` gives an empty sequence | [#19] | No |
| 27 | `functions/SubstringBefore.SubstringBeforeFnElaborator.elaborateForString` | `substring-before($s, '')` gives `$s` in XSLT and XQuery string contexts | [#19] | No |
| 28 | `functions/CollatingFunctionFree.call` | Copies one argument too many after a collation that isn't last (unreachable) | [#19] | No |
| 29 | `expr/SubsequenceIterator.getLength` | Counts the positions before 1 when the minimum is below 1 | [#19] | No |
| 30 | `ma/map/RemovalsList.add` | Counts a position again, so removing a key twice shrinks a map twice | [#22] | No |
| 31 | `expr/parser/XPathParser.parseMapConstructor` | A literal map of 40 or more string keys gets XPath 4.0's key rules | [#22] | No |
| 32 | `ma/map/MapFunctionSet.MapMerge.MapMergeElaborator` | `map:merge#1` gives the merged map XPath 4.0's key rules | [#22] | No |
| 33 | `functions/ApplyFn.makeOptimizedFunctionCall` | `apply($map, [$k, ...])` drops all but the first argument | [#23] | No |
| 34 | `type/Subsumption.relationshipFromArray` | Takes two array types to be disjoint, though both hold the empty array | [#23] | No |
| 35 | `z/IntArraySet.add`, `remove` | Copy the wrong number of elements, so adding or removing anything but the last value throws | [#24] | No |
| 36 | `z/IntRangeSet.addRange`, constructor, `clear` | Miscount the set's size | [#24] | No |
| 37 | `z/IntBlockSet.size` | One short: a block of one value is empty | [#24] | No |
| 38 | `z/IntComplementSet.add` | Says it added nothing when it did, and the reverse | [#24] | No |
| 39 | `z/IntComplementSet.containsAll` | Has the universal set the wrong way round | [#24] | No |
| 40 | `regex/UnicodeBlocks.readBlocks` | Writes "Loading" and a block's name to standard error for each block | [#24] | No |
| 41 | `regex/OpCharClass.display` | Writes every range from the second range's points, and closes with `[` | [#24] | No |
| 42 | `functions/DeepEqual.deepEqual(NodeInfo, …)` | Names the first attribute twice when two attributes' names differ | [#26] | No |
| 43 | `functions/DeepEqual.hash`, `nodeHashCode` | Unordered comparisons miss items that are deep-equal under a collation, normalization or timezone | [#26] | No |
| 44 | `expr/sort/HTML5CaseBlindCollator.endsWith`, `UnicodeCaseBlindCollator.endsWith` | Throw `IndexOutOfBoundsException` when the suffix is longer than the string | [#28] | No |
| 45 | `expr/sort/UnicodeCaseBlindCollator.substringBefore`, `substringAfter` | Cut the string in the wrong place after a character whose lower case is longer | [#28] | No |
| 46 | `Configuration.getCollation` | An alphanumeric collation over an unknown collation throws `NullPointerException` when used | [#28] | No |
| 47 | `trans/DecimalSymbols.setDualProperty` | Allows XPath 4.0's `marker:rendition` values in XQuery 3.1 and XSLT 3.0 | [#30] | No |
| 48 | `expr/number/Alphanumeric.zeroDigits` | Has the wrong zero digits for the five mathematical digit families | [#31] | No |
| 49 | `functions/FormatInteger.makeFormatter` | Formats only the low 64 bits of an integer beyond a `long` | [#31] | No |
| 50 | `functions/FormatInteger.makeOptimizedFunctionCall` | Throws `ClassCastException` when the language is a literal empty sequence | [#31] | No |
| 51 | `functions/FormatDate.formatTimeZone` | Drops the width before `getNamedTimeZone` reads it, so `[ZN,6]` never gives the IANA name | [#32] | No |
| 52 | `expr/number/NamedTimeZone` | Throws for a timezone name it doesn't know, and its table has names that aren't timezones | [#32] | No |
| 53 | `functions/FormatDate.formatNumber` | Gives an empty string for a name presentation of a component that has no names, such as `[DN]` | [#32] | No |
| 54 | `functions/FormatDate.formatTimeZone` | Throws `IndexOutOfBoundsException` for `[Zt]` when the timezone isn't zero | [#32] | No |
| 55 | `ma/json/XMLToJsonFn.convertToJson` | Accepts any node: an attribute throws `IllegalArgumentException`, a text node gives "" | [#36] | No |
| 56 | `functions/ResolveURI.resolve` | Returns an absolute relative URI with its spaces escaped as `%20` | [#40] | No |
| 57 | `resource/EncodingDetector.inferEncoding` | Tests for UTF-16's zero bytes only in files under four bytes, so UTF-16 without a byte order mark is read as UTF-8 | [#41] | No |
| 58 | `lib/StandardUnparsedTextResolver.getReaderFromStreamSource` | An unknown encoding gives FOUT1170, not FOUT1190, with the default resolver | [#41] | No |
| 59 | `tree/iter/TextLinesIterator.next` | `unparsed-text-lines` gives FOUT1200, not FOUT1190, for bytes the given encoding can't decode | [#41] | No |
| 60 | `serialize/TEXTEmitter.characters` | `saxon:newline` is a regular expression replacement: a backslash is dropped and `$1` throws | [#45] | No |
| 61 | `serialize/AdaptiveEmitter.indent` | Grows a static string by 16 spaces on every call, without end | [#46] | No |
| 62 | `serialize/HTMLEmitter.emptyTags` | HTML 4 writes HTML5's empty elements as empty tags once HTML5 has been used in the JVM | [#47] | No |
| 63 | `serialize/XHTMLURIEscaper.startElement` | The xhtml method chooses URI attributes with the html method's case-blind, namespace-blind test | [#47] | No |
| 64 | `query/StaticQueryContext.declareGlobalVariable` | A value that isn't atomic or empty makes every query compiled with the context throw `NullPointerException` | [#49] | No |
| 65 | `query/XQueryParser.processPreamble` | A relative default collation with no static base URI throws `NullPointerException` | [#49] | No |
| 66 | `query/XQueryParser.readCollationName` | A relative collation in `order by` with no static base URI throws `NullPointerException` | [#50] | No |
| 67 | `expr/flwor/WindowClausePull.nextTuple` | A window clause after clauses that give no tuples throws `NullPointerException` | [#50] | No |
| 68 | `expr/flwor/WindowClausePull.nextTuple` | A window that ends in the same step as an earlier one isn't checked against the window variable's type | [#50] | No |
| 69 | `expr/instruct/ProcessingInstruction` (XQuery push elaborator) | A processing instruction made inside an element keeps the leading whitespace of its content | [#51] | No |
| 70 | `expr/instruct/NamespaceConstructor` (elaborators) | A computed namespace prefix keeps its surrounding whitespace | [#51] | No |
| 71 | `expr/TryCatch` (push elaborator) | In XQuery, an error after some output inside an element constructor fails with XTDE3530 instead of being caught | [#52] | No |
| 72 | `expr/parser/XPathParser.resolveVariableReference` | In a catch clause, any variable whose local name is `code`, `value` and so on means the error variable | [#52] | No |
| 73 | `lib/StandardModuleURIResolver.resolveModuleURI` | A module that can't be found fails with an I/O error that has no error code, not XQST0059 | [#52] | No |
| 74 | `tree/linked/ElementImpl.delete` | Deleting an element leaves its descendants' IDs in the ID index, so `id()` still finds deleted nodes | [#55] | No |
| 75 | `tree/linked/ParentNodeImpl.replaceChildrenAt` | An only child replaced by one node from another tree keeps that node's old sibling position, so it can be its own sibling | [#55] | No |
| 76 | `tree/linked/ParentNodeImpl.convertForeignNode` | An element inserted from another tree model has sequence numbers from 1: the same `generate-id()` as another element, and the wrong document order | [#55] | No |
| 77 | `tree/linked/DocumentImpl.registerID` | Adding an ID attribute before the ID index is built makes an index with only that ID | [#55] | No |
| 78 | `tree/linked/LinkedTreeBuilder.getCurrentLeafNode` | Is null while the tree is being built, so `LinkedBuilderMonitor` marks no text, comment or processing instruction | [#55] | No |
| 79 | `style/XSLTemplate.prepareAttributes` | The XTSE0530 message for an invalid `priority` shows 0.0, not the value given | [#56] | No |
| 80 | `expr/instruct/ForEach.typeCheck` | A `select` that always fails (`error()`, or one the optimizer finds will fail) is dropped, so the error is lost and nothing is output | [#56] | No |
| 81 | `style/XSLPerformSort.validate` | A whitespace text child kept by `xml:space="preserve"` beside a `select` attribute fails with a `ClassCastException` | [#59] | No |
| 82 | `style/XSLCharacterMap.assemble` | A child other than `xsl:output-character` fails with a `ClassCastException` before validation reports XTSE0010 | [#60] | No |
| 83 | `expr/accum/AccumulatorManager.getAccumulatorData` | For a tree copied with its accumulator values (a tiny tree that records where it was copied from), the second request for an accumulator's values fails with XTDE3400 | [#63] | No |
| 84 | `style/XSLMerge.validate` | Text in `xsl:merge` (kept by `xml:space="preserve"`) is reported with the placeholder error code XXXX, not XTSE0010 | [#64] | No |
| 85 | `style/XSLAccept.validate`, `style/XSLExpose.validate` | After reporting `component="*"` with a name that isn't a wildcard, the check of the name fails with an `ArrayIndexOutOfBoundsException` | [#67] | No |
| 86 | `s9api/QName.fromClarkName`, `fromEQName` | The test for a missing local part can never succeed, so `{u}` and `Q{u}` make a name with an empty local part | [#68] | No |
| 87 | `s9api/XdmAtomicValue.getLongValue`, `getDoubleValue`, `getDecimalValue` | A boolean gives 0 for true and 1 for false | [#68] | No |
| 88 | `s9api/streams/XdmStream.untilFirstInclusive`, `untilFirstExclusive` | Don't stop at the first item that matches: closing the stream doesn't end it | [#68] | No |
| 89 | `s9api/ItemTypeFactory.getItemType` | Rejects every processing-instruction name in no namespace, and accepts names in one | [#68] | No |
| 90 | `java/JavaPlatform.getCollationKey` (for `SimpleCollation`) | A collation declared with a plain `Comparator` fails with a `ClassCastException` when it needs keys (`distinct-values`, grouping) | [#68] | No |
| 91 | `s9api/Processor.declareCollation` | Refusing to redeclare the Unicode case-blind collation, the message names the HTML5 case-blind one | [#68] | No |
| 92 | `s9api/XQueryEvaluator.getReceiver` | Used as a destination, the evaluator closes and notifies its own destination twice, so that destination's close listeners run twice | [#69] | No |
| 93 | `s9api/XQueryCompiler.compile(File)`, `compileLibrary(File)` | When the query fails to compile, the file's URI stays as the compiler's base URI for every later query | [#69] | No |
| 94 | `value/SequenceType.SINGLE_MAP` | When `MapType` is initialized before `SequenceType`, `SINGLE_MAP` has no item type, and `fn:transform` with a map-valued option fails with a `NullPointerException` | [#71] | No |
| 95 | `functions/TransformFn.setRequestedProperties` | Refusing a requested `product-name`, the error names the property `vendor-url` | [#71] | No |
| 96 | `functions/TransformFn.setRequestedProperties` | `supports-dynamic-evaluation` = false disables `xsl:evaluate` in the caller's whole configuration, for every later compilation | [#71] | No |
| 97 | `functions/TransformFn.exactlyOneOf` | With none of the stylesheet options, the error has no error code (the specification's is FOXT0002) | [#71] | No |
| 98 | `functions/StreamAvailable.call` | With an empty sequence, which its signature allows, `stream-available` fails with a `NullPointerException` | [#73] | No |
| 99 | `ma/map/MapUntypedContains.call` | With an empty sequence of maps, which its signature allows, `saxon:map-untyped-contains` fails with a `NullPointerException` | [#73] | No |
| 100 | `ma/map/MapUntypedContains.call` | Remembers the key types of the first map it is given, and uses them for every later map, so an untyped key can be missed | [#73] | No |
| 101 | `resource/UnknownResource.getItem` | A collection resource whose content shows a media type with no resource factory (such as a PNG image) fails with a `NullPointerException` | [#75] | No |
| 102 | `resource/JarCollection.getResourceURIs` | `uri-collection()` on a ZIP or JAR file skips every other entry | [#75] | No |
| 103 | `resource/StandardCollectionFinder.findCollection` | A `file:` collection URI with an authority, a fragment or no hierarchical path fails with a Java `IllegalArgumentException`, not an XPath error | [#75] | No |
| 104 | `Configuration.getFeature` | Reading `Feature.EXPAND_ATTRIBUTE_DEFAULTS` always gives false, though attribute defaults are expanded unless it is set false | [#76] | No |
| 105 | `Transform.doTransform` | When the command ends itself with an exit code (a missing file, a bad serialization parameter, ...), the message is printed again with a stack trace, as a fatal error | [#76] | No |
| 106 | `RegularSequenceChecker.transition` | An event after `close` (a second `Push.document` once the first is closed) fails with a `NullPointerException`, not the checker's "Event OPEN is not permitted in state FINAL" | [#77] | No |
| 107 | `Subsumption.relationship` | When the first type is the type of all external objects (`AnyExternalObjectType`), it is cast to `ExternalObjectType` and fails with a `ClassCastException` | [#78] | No |
| 108 | `trace/TraceEventMulticaster.endRuleSearch` | Takes a `SimpleMode`, so it overloads the listener's method instead of overriding it: with two trace listeners, the end of a rule search reaches neither | [#79] | No |
| 109 | `trace/TraceCodeInjector.injectClause` | Wraps every operand of a FLWOR clause, so `-TC` on a query with `order by` or `group by` fails with an `AssertionError` | [#79] | No |
| 110 | `trace/XQueryCoverageCodeInjector.isApplicable` | Wraps the step of a `SimpleStepExpression`, so `-TC` on any query with a path such as `//item` fails with a `ClassCastException` | [#79] | No |
| 111 | `expr/instruct/MemoFunction.MemoFunctionCache.sameValue` | Compares a sequence of nodes with a cached argument only up to the first node that isn't the same object, so a memo function can return the result cached for other nodes | [#86] | No |
| 112 | `event/PIGrabber.processingInstruction` | Accepts the misspelt types `applicaton/xsl` and `application/xml+xslt`, so an `xml-stylesheet` instruction of type `application/xslt+xml` isn't found | [#87] | No |
| 113 | `expr/ListCastableFunction.call` | `castable as` a list type, such as `xs:NMTOKENS`, fails with a `ClassCastException` when the operand is a node | [#89] | No |
| 114 | `type/NumericType.getEQName` | Gives `Q(http://www.w3.org/2001/XMLSchema}numeric`, with a parenthesis for the opening brace | [#89] | No |
| 115 | `expr/TryCatch` (pull elaborator) | Returns a lazily evaluated variable lifted out of a loop from the `try` unevaluated, so its error isn't caught | [#94] | No |
| 116 | `event/ReceivingContentHandler.makeAttributeMap` | With `RETAIN_DTD_ATTRIBUTE_TYPES` on, throws `IllegalStateException` for any document with a NOTATION attribute | [#95] | No |
| 117 | `lib/CatalogResourceResolver.resolve` | A request for a DTD throws a `NullPointerException`: the name and public identifier aren't passed on | [#97] | No |
| 118 | `style/StyleElement.getDefaultCollationName` | Ignores the default collation declared on the `XsltCompiler` | [#103] | No |
| 119 | `dom/DocumentWrapper.getUnparsedEntityNames` | Gives a null name for every unparsed entity of a wrapped DOM | [#106] | No |
| 120 | `query/XQueryParser.parseOptionDeclaration` | `declare option saxon:memo-function "true"` warns that it is ignored under Saxon-HE, then makes the next function a memo function anyway | [#116] | No |
| 121 | `lib/ParseOptions.withTreeModel` and `merge` | Write the tree model under a key nothing reads, so `withTreeModel` does nothing and `merge` drops the other options' tree model | [#124] | No |
| 122 | `lib/ParseOptions.merge` | Sets `useXsiSchemaLocation` where it means `addCommentsAfterValidationErrors`, so the other options' request for comments is lost | [#124] | No |
| 123 | `value/NestedIntegerValue(String)` | Parses the string and drops the result, so the value's `toString` and `compareTo` throw `NullPointerException` | [#145] | No |
| 124 | `Controller.initializeController` | Reports a parameter error to the error reporter without marking it reported, so `XsltTransformer.transform` reports it a second time | [#167] | No |
| 125 | `style/StyleElement.getSchemaType` | For a `type` attribute under a schema role with no schema, reports XTSE4045 and then fails with `NullPointerException` | [#184] | No |
| 126 | `value/IntegerValue.stringToInteger` | For a string of 17 or more characters, takes non-ASCII digits (such as Arabic-Indic ones) and a `-` after a `+`, which the short path and the XSD rules reject | [#192] | No |
| 127 | `lib/SerializerFactory.injectCharacterMapExpander` | When the stylesheet has a character map but `use-character-maps` is empty, fails with `NullPointerException` | [#200] | No |
| 128 | `style/UseWhenFilter.processStaticVariable` | A static `xsl:variable` or `xsl:param` with no `name` attribute fails with `NullPointerException` instead of a static error | [#201] | No |
| 129 | `expr/instruct/MessageInstr.copy` | Leaves out `isAssert`, so an `xsl:assert` in a template rule (whose body is always copied) acts as an `xsl:message`: it fails with assertions turned off at run time, and the error names `xsl:message` | [#203] | No |
| 130 | `functions/TransformFn.Deliverer.postProcess` | With no base output URI and no static base URI, a `post-process` function makes `fn:transform` fail with `NullPointerException` | [#203] | No |
| 131 | `z/IntRangeToIntMap.clear` | Leaves the count as it was, so after a `clear` `size()` reports the old ranges and `isEmpty()` is false | [#204] | No |
| 132 | `functions/CopyOfFn.call` | `copy-of#0` called with no context item fails with `NullPointerException` instead of XPDY0002 | [#207] | No |
| 133 | `s9api/QName.fromEQName` | Reads the first two characters before it tests the length, so `fromEQName("Q")` and `fromEQName("")` fail with `StringIndexOutOfBoundsException` | [#208] | No |
| 134 | `functions/StaticBaseUri.makeFunctionCall` | `static-base-uri()` with no static base URI fails to compile with `NullPointerException` instead of giving the empty sequence | [#218] | No |
| 135 | `expr/flwor/DiagnosticClausePull.nextTuple` | Saxon's FLWOR `trace` clause fails with `NullPointerException` when the trace function's destination is set to null, where `fn:trace` writes nothing | [#221] | No |
| 136 | `expr/ItemChecker` and `expr/CardinalityChecker`, `elaborateForPush` | A pushed type check whose expression can't be pushed skips the check nested inside it, so a function `as element()` can return two elements | [#235] | No |
| 137 | `lib/ProtocolRestrictor(String)` | A `jar:<scheme>` rule fails with `NullPointerException` for a URI with no scheme instead of refusing it | [#238] | No |
| 138 | `trans/ConfigurationReader.error` | A configuration file with an unknown element, or a package with an invalid version, fails with `NullPointerException` instead of the error meant for it | [#239] | No |
| 139 | `trans/ConfigurationReader.readWithParam` | A static parameter's `select` is evaluated without type-checking it, so `select="1 + 2"` fails with `NullPointerException` | [#239] | No |
| 140 | `trans/ConfigurationReader.readWithParam` | A `withParam` with no `name` or `select` goes on after the error and fails with `NullPointerException` | [#239] | No |
| 141 | `trans/ConfigurationReader.endElement` | Catalog files are dropped when `allowedProtocols` came first in the file | [#239] | No |
| 142 | `Configuration.getConfigurationProperty` | `XSLT_INITIAL_TEMPLATE` and `XSLT_INITIAL_MODE` fail with `NullPointerException` when they aren't set | [#239] | No |
| 143 | `trace/ExpressionPresenter.jsUnescape` | Every `\u` escape fails with `NumberFormatException`: it parses the `u` and three digits as a decimal number | [#240] | No |
| 144 | `expr/ErrorExpression.export` | Writes `isTypeErr` the wrong way round, so a loaded package turns type errors into other errors and the reverse | [#240] | No |
| 145 | `expr/instruct/EvaluateInstr.copy` | Drops the default XPath namespace, so `dxns` never appears in the explain or export of `xsl:evaluate` | [#240] | No |
| 146 | `Query.doQuery` | `-explain` tests `processor.equals(processor.getSaxonEdition())`, a processor against a string, so it never sets `saxon:indent-spaces` | [#240] | No |
| 147 | `trans/PackageLoaderHE` (`ifCall`) | Asks for a Saxon-PE license for every `saxon:` function but `saxon:apply`, so a package using Saxon-HE's own vendor functions (such as `$err:description` in `xsl:catch`) can't be loaded | [#242] | No |
| 148 | `trans/PackageLoaderHE` (`fnRef`) | Asks for a Saxon-PE license ("higher order functions") for every function reference, which Saxon-HE supports, so a package using `name#1` or a partial application can't be loaded | [#242] | No |
| 149 | `trans/PackageLoaderHE` (`ufCall`) | Ignores the `tailCall` attribute, so a loaded function's tail calls aren't tail calls and deep tail recursion fails with SXLM0001 | [#242] | No |
| 150 | `trans/PackageLoaderHE` (`curriedFunc`) | Makes the curried function with no map of its placeholders (`null`, marked "TODO: FIXME"), so using it fails with a `NullPointerException` | [#242] | No |
| 151 | `expr/CompareToIntegerConstant` (elaborator) | Compares a double or float with `Double.compare`, so `-0.0 eq 0` is false (`effectiveBooleanValue` says true) | [#253] | No |
| 152 | `gizmo/DefaultTalker()` | Makes a talker on the console and drops it, so its own fields stay null and the first `exchange` fails with a `NullPointerException` | [#255] | No |
| 153 | `Gizmo.executeCommands`, `executeTestCommand` | The message for an unknown command is the literal text `"Unknown command " + cmd + "`, quotes and all, in place of the command's name | [#255] | No |
| 154 | `Gizmo.replace` | Replacing an attribute removes it and then asks for its parent, which it no longer has, so it fails with a `NullPointerException`; a missing `break` would then fall into "Cannot replace a namespace node" | [#255] | No |
| 155 | `Gizmo()` | Asks for XPath 4.0 syntax without the licence check the main constructor makes, so in Saxon-HE it always fails with a `LicenseException` | [#255] | No |
| 156 | `tree/tiny/TinyTree.addNode` | Holds a node's depth in a `short` without a check, so a document nested more than 32,767 deep builds into a tree that is silently wrong (elements missing from `//*`, an empty string value, a copy with no end tags) | [#266] | No |
| 156 | `z/IntRangeToIntMap.keyIterator` | Makes an `IntRangeSet` from the whole of its arrays, unused slots and all, so the spare slots read as ranges 0-0 and the iterator stops after the first key | [#261] | No |
| 157 | `om/FocusTrackingIterator.getSiblingPosition` | Compares with the remembered node test, which is still null when the first count went past `max`, so a pattern such as `a[$n]` fails with a `NullPointerException` | [#261] | No |
| 158 | `expr/sort/RuleBasedSubstringMatcher.substringBefore`, `substringAfter`; the same in `UcaCollatorUsingJava` | Use offsets in a Java `String` (UTF-16) as code point offsets, so after a character outside the BMP they cut in the wrong place or throw `IndexOutOfBoundsException` | [#268] | No |
| 159 | `expr/sort/RuleBasedSubstringMatcher.collationContains`; the same in `UcaCollatorUsingJava` | With a collator that decomposes, `contains`, `ends-with`, `substring-before` and `substring-after` can loop for ever | [#268] | No |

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

Bugs 30 to 32, found while porting maps ([#22]), give wrong answers in XPath 3.1. Bug 30
makes `map:size` wrong once a key is removed from a map it was already removed from, as when
a query removes a list of keys that may hold one twice. Bugs 31 and 32 matter only for maps whose keys include both
`xs:hexBinary` and `xs:base64Binary` values with the same bytes: XPath 3.1 keeps them apart
and XPath 4.0 makes them one key.

Bugs 33 and 34, found while porting arrays ([#23]), give wrong answers too. Bug 33 makes
`fn:apply` on a map or an array succeed when it is given too many arguments, as long as the
array of arguments is built at run time: `for $i in (1, 3) return apply(map { 1 : 2 }, [$i, 3])`
gives 2 instead of FOAP0001. Bug 34 makes Saxon decide at compile time that a value of type
`array(xs:string)` can never be an `array(xs:integer)`, which is wrong for the empty array.

Bugs 35 to 41, found while porting regular expressions ([#24]), don't reach Saxon's results.
Bugs 35 to 39 are in the integer sets of `net.sf.saxon.z`, in methods the regex engine and the
rest of Saxon happen not to call with the input that shows them (it builds its sets once and
asks only whether they hold a value); they matter to code that uses these classes directly.
Bug 40 is a debugging line left in: the first regular expression that names a Unicode block,
such as `\p{IsBasicLatin}`, makes the Java write 331 lines to standard error. Bug 41 is in a
method that writes an operation for tracing, and is reached only by an operation the compiler
doesn't make.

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

### 157. `FocusTrackingIterator.getSiblingPosition` fails after a count past the maximum

- **Java:** `om/FocusTrackingIterator.java`, `getSiblingPosition()`, lines 256-284.
- **What goes wrong:** the first call makes the memory of the last answer with a null node
  test, and fills it in only when the count ends below `max`. If the first count goes past
  `max` it returns early, and the next call does `siblingMemory.mostRecentNodeTest.equals(...)`
  on the null and fails with a `NullPointerException`. `GeneralPositionalPattern` passes the
  required position as `max` when the predicate doesn't use `position()`, so with
  `<xsl:param name="n" select="1"/>`, `match="a[$n]"` and
  `<xsl:apply-templates select="a[position() ge 2]"/>` over four `a` children, the
  transformation fails at the second `a`.
- **Confirmed:** on the Java reference build, by a throwaway program that called the method
  twice, and by running that stylesheet with `net.sf.saxon.Transform`.
- **Port:** asks `nodeTest.Equals(remembered test)`, which is false for null, so the second
  call counts; the stylesheet gives `otherotherother`.
- **Test:** `NotPortedYetMembersTests.ASiblingPositionPastTheMaximumIsNotRemembered` and
  `NotPortedYetMembersTests.APositionalPatternWithAVariablePositionMatchesLaterSiblings`.
- **Reported to Saxonica:** no.

## `net.sf.saxon.value`

### 123. `NestedIntegerValue(String)` drops what it parses

- **Java:** `value/NestedIntegerValue.java`, the constructor `NestedIntegerValue(String)`,
  lines 30-32.
- **What goes wrong:** the constructor calls the static `parse(v)`, which returns a new value,
  and throws the result away, so the object's `value` array stays null. Its `toString`,
  `compareTo` and `equals` then throw `NullPointerException`. Nothing in Saxon calls this
  constructor (it uses `parse`), so only a user of the class meets it.
- **Confirmed:** on the Java reference build: `NestedIntegerValue.parse("1.2")` gives `1.2`,
  while `new NestedIntegerValue("1.2").toString()` throws `NullPointerException: Cannot load
  from int array because "this.value" is null`, and so does `compareTo`.
- **Port:** has no constructor from a string; `NestedIntegerValue.Parse` makes the value.
- **Test:** `XPathTests.ANestedIntegerValueMadeFromAStringHasItsParts`.
- **Reported to Saxonica:** no.

### 124. `Controller.initializeController` leaves a reported error unmarked

- **Java:** `Controller.java`, `initializeController`, lines 1153-1160, and
  `s9api/XsltTransformer.java`, `transform`, lines 369-373.
- **What goes wrong:** when `checkSuppliedParameters` fails (for example XTDE0050, a required
  parameter with no value), `initializeController` reports the error to the controller's error
  reporter and rethrows it, but doesn't call `setHasBeenReported(true)`. `XsltTransformer.transform`
  then sees an unreported error and reports it again, so an error reporter gets the same error
  twice. (`Xslt30Transformer` doesn't report it again, so it gets it once.)
- **Confirmed:** on the Java reference build: with a stylesheet whose parameter is required
  and not supplied, the error reporter set on an `XsltTransformer` receives XTDE0050 twice, and
  the one on an `Xslt30Transformer` receives it once.
- **Port:** `Controller.InitializeController` marks the error reported, so both report it once.
- **Test:** `PortGapTests.AnXsltTransformerReportsAMissingRequiredParameterOnce` (and
  `PortGapTests.AMissingRequiredParameterGoesToTheErrorReporter` for the single report).
- **Reported to Saxonica:** no.

### 125. `StyleElement.getSchemaType` fails after reporting a missing schema role

- **Java:** `style/StyleElement.java`, `getSchemaType`, line 1614, and `getImportedSchema`,
  lines 1498-1504.
- **What goes wrong:** for a type name that isn't built in, `getSchemaType` calls
  `getImportedSchema().getSchemaType(...)`. When the element's schema role (XSLT 4.0's
  `schema-role` attribute) has no imported schema, `getImportedSchema` reports XTSE4045 and
  returns null, and `getSchemaType` then fails with a `NullPointerException`, so the compilation
  ends with a Java stack trace instead of its errors. (The default role always has a schema:
  Saxon-HE's empty one, so a name there is XTSE1520.)
- **Confirmed:** on the Java reference build: `Transform` with a version 4.0 stylesheet holding
  `<xsl:element name="a" type="f:t" schema-role="x"/>` reports XTSE1660 and XTSE4045, then
  prints the `NullPointerException` from `StyleElement.getSchemaType`.
- **Port:** `StyleElement.GetSchemaType` reports XTSE4045 and returns null, so the compilation
  fails with its reported errors.
- **Test:** `PortGapTests.ATypeAttributeNamingAnUnknownTypeIsReported`.
- **Reported to Saxonica:** no.

### 126. `IntegerValue.stringToInteger` takes non-ASCII digits and "+-" in long strings

- **Java:** `value/IntegerValue.java`, `stringToInteger`, lines 300-315.
- **What goes wrong:** a string of up to 16 characters (after trimming) is converted digit by
  digit, taking only ASCII digits after one optional sign. A longer one is passed to
  `Long.parseLong` or `new BigInteger(String)` after a leading `+` is dropped. Those take any
  Unicode decimal digits (`Character.digit`) and a leading `-`, so a long string of Arabic-Indic
  digits is an integer, and so is `+-12345678901234567`. The XSD lexical form of `xs:integer` is
  ASCII digits after one optional sign, and shorter strings like these are rejected.
- **Confirmed:** on the Java reference build: `Query` with
  `let $s := codepoints-to-string((1633 to 1641, 1632, 1633 to 1641)) return ($s castable as xs:integer, xs:integer($s) + 1, xs:integer("+-12345678901234567"))`
  gives `true 1234567890123456790 -12345678901234567`.
- **Port:** `IntegerValue.StringToInteger` takes only ASCII digits after one sign on both paths,
  so both strings fail with FORG0001.
- **Test:** `XPathTests.ALongIntegerStringTakesOnlyAsciiDigitsAfterOneSign`.
- **Reported to Saxonica:** no.

### 127. `SerializerFactory.injectCharacterMapExpander` fails for an empty `use-character-maps`

- **Java:** `lib/SerializerFactory.java`, `injectCharacterMapExpander`, lines 791-792.
- **What goes wrong:** when the serialization parameters have a character map index (the
  stylesheet declares an `xsl:character-map`) and `use-character-maps` is set but names no map
  (`use-character-maps=""`), `CharacterMapIndex.makeCharacterMapExpander` returns null, and
  `injectCharacterMapExpander` calls `setUseNullMarkers` on it, so serialization fails with a
  `NullPointerException`.
- **Confirmed:** on the Java reference build: `Transform -it` with a stylesheet holding
  `<xsl:character-map name="m">`, `<xsl:output use-character-maps=""/>` and a template that
  writes `<out>abc</out>` fails with "Cannot invoke ... setUseNullMarkers(boolean) because
  expander is null" at `SerializerFactory.java:792`.
- **Port:** `SerializerFactory.InjectCharacterMapExpander` returns the receiver unchanged when
  there's no expander, so the output is written without a character map (`<out>abc</out>`).
- **Test:** `PortGapTests.AnEmptyUseCharacterMapsIsNoCharacterMap`.
- **Reported to Saxonica:** no.

### 128. `UseWhenFilter.processStaticVariable` fails on a static variable with no name

- **Java:** `style/UseWhenFilter.java`, `processStaticVariable`, line 526.
- **What goes wrong:** static variables and parameters are handled while the stylesheet is
  read, before the elements are validated. The `name` attribute's value is passed to
  `StructuredQName.fromLexicalQName` without a null check, so a static `xsl:variable` or
  `xsl:param` with no `name` fails with a `NullPointerException`, which the `catch` for
  `XPathException` around it doesn't catch, and the compilation ends with a Java stack trace.
- **Confirmed:** on the Java reference build: `Transform -it` with a stylesheet holding
  `<xsl:variable static="yes" select="1"/>` fails with "Cannot invoke String.length() because
  lexicalName is null" at `StructuredQName.fromLexicalQName`, called from
  `UseWhenFilter.java:526`.
- **Port:** `UseWhenFilter.ProcessStaticVariable` treats a missing name as an empty one, so the
  compilation fails with the static error "Invalid variable name:. Invalid QName {}" (FOCA0002),
  as for any other invalid name.
- **Test:** `PortGapTests.AStaticVariableWithNoNameIsAStaticError`.
- **Reported to Saxonica:** no.

### 129. `MessageInstr.copy` turns an `xsl:assert` into an `xsl:message`

- **Java:** `expr/instruct/MessageInstr.java`, `copy`, lines 124-128.
- **What goes wrong:** the copy is made with the constructor, which doesn't take `isAssert`, and
  `copy` doesn't set it. `XSLTemplate.compileTemplateRule` always copies a template rule's
  body, so an `xsl:assert` in any template rule becomes an `xsl:message`: it fails even when
  the transformer's assertions are turned off (`setAssertionsEnabled(false)`), and the error
  says "Processing terminated by xsl:message".
- **Confirmed:** on the Java reference build: a stylesheet compiled with assertions enabled,
  whose template rule for `.` holds `<xsl:assert test=". gt 5">too small</xsl:assert>`, run
  with `Xslt30Transformer.setAssertionsEnabled(false)` on `apply-templates select="1"`, fails
  with "XTMM9001 Processing terminated by xsl:message", as it does with assertions on.
- **Port:** `MessageInstr.Copy` copies `isAssert`, so with assertions off the template rule
  writes `<a/>`, and with them on the error says "Processing terminated by xsl:assert".
- **Test:** `PortGapTests.AnAssertInATemplateRuleKeepsBeingAnAssert`.
- **Reported to Saxonica:** no.

### 130. `TransformFn.Deliverer.postProcess` fails with no base output URI

- **Java:** `functions/TransformFn.java`, `Deliverer.postProcess`, line 1187.
- **What goes wrong:** the base output URI is passed to the `post-process` function as
  `new StringValue(uri)`. With no `base-output-uri` option, `fn:transform` falls back to the
  static base URI, which can be absent (an s9api `XQueryCompiler` with no base URI), and the
  `StringValue` of null fails with a `NullPointerException`.
- **Confirmed:** on the Java reference build: a query compiled by an `XQueryCompiler` with no
  base URI, calling `transform` with `stylesheet-text`, `initial-template` and
  `'post-process': function($u, $r) {$u}`, fails with "Cannot invoke CharSequence.length()
  because chars is null" from `TransformFn.java:1187`.
- **Port:** `Deliverer.PostProcess` passes the empty string for an absent URI.
- **Test:** `PortGapTests.TransformPostProcessGetsAnEmptyUriWithNoBaseOutputUri`.
- **Reported to Saxonica:** no.

### 131. `IntRangeToIntMap.clear` leaves the count

- **Java:** `z/IntRangeToIntMap.java`, `clear`, lines 97-102.
- **What goes wrong:** `clear` makes new arrays and sets `used` to 0 but leaves `count`, the
  number of ints in all the ranges, as it was. After a `clear`, `size()` still reports the old
  ranges and `isEmpty()` is false, although `get` finds nothing.
- **Confirmed:** on the Java reference build: `new IntRangeToIntMap(4)`, `addEntry(1, 5, 7)`,
  `clear()` gives `size()` 5, `isEmpty()` false and `get(3)` `Integer.MIN_VALUE`. (Saxon's own
  callers, the case-mapping tables of `ToLower` and `ToUpper`, never clear one.)
- **Port:** `IntRangeToIntMap.Clear` sets `Count` to 0.
- **Test:** `PortGapTests.ClearingAnIntRangeToIntMapEmptiesIt`.
- **Reported to Saxonica:** no.

### 132. `CopyOfFn.call` fails with no context item

- **Java:** `functions/CopyOfFn.java`, `call`, lines 38-39; `functions/registry/
  XPath31FunctionSet.java`, lines 72-75.
- **What goes wrong:** `copy-of` with no arguments is registered without the `CITEM` property
  (`snapshot#0` is a `ContextItemAccessorFunction`), so a dynamic call of `copy-of#0` reaches
  `CopyOfFn.call`, which takes the context item as its input and calls `iterate()` on it. With
  no context item that's null, and the call fails with a `NullPointerException` where XPDY0002
  is due.
- **Confirmed:** on the Java reference build: `let $f := copy-of#0 return count($f())` in an
  `xsl:initial-template` fails with "Cannot invoke Sequence.iterate() because in is null" from
  `CopyOfFn.java:39`; the same with `snapshot#0` or `name#0` gives XPDY0002 "Context item for
  fn:snapshot is absent".
- **Port:** `CopyOfFn.Call` raises XPDY0002 "Context item for fn:copy-of is absent".
- **Test:** `PortGapTests.ADynamicCallOfCopyOfWithNoContextItemIsXpdy0002`.
- **Reported to Saxonica:** no.

### 133. `QName.fromEQName` fails for a name shorter than two characters

- **Java:** `s9api/QName.java`, `fromEQName`, line 209.
- **What goes wrong:** the test for the `Q{` prefix reads `charAt(0)` and `charAt(1)` without
  testing the length, so `Q`, a valid name in no namespace, and the empty string fail with
  `StringIndexOutOfBoundsException` where `Qa` gives a name in no namespace.
- **Confirmed:** on the Java reference build: `fromEQName("Q")` throws "Index 1 out of bounds
  for length 1", `fromEQName("")` "Index 0 out of bounds for length 0", and `fromEQName("Qa")`
  gives the local name `Qa`.
- **Port:** tests the length first, so `Q` is a name in no namespace; the empty string fails
  with `ArgumentException` "Missing local part in EQName", as `Q{u}` does (bug 86).
- **Test:** `PortGapTests.AnEQNameOfOneOrNoCharactersIsReadSafely`.
- **Reported to Saxonica:** no.

### 134. `StaticBaseUri.makeFunctionCall` fails with no static base URI

- **Java:** `functions/StaticBaseUri.java`, `makeFunctionCall`, line 31 (and `call`, line 22,
  for a relocatable package).
- **What goes wrong:** the call is made into the literal `new AnyURIValue(...)` of the static
  base URI with no test for an absent one, and `AnyURIValue` rejects null, so when there's no
  static base URI (an s9api `XQueryCompiler` with no base URI) compiling `static-base-uri()`
  fails with a `NullPointerException`. The function's result for an absent static base URI is
  the empty sequence.
- **Confirmed:** on the Java reference build: `new Processor(false).newXQueryCompiler().
  compile("count(static-base-uri())")` throws `NullPointerException` from
  `StringView.<init>`, through `AnyURIValue.<init>` and `StaticBaseUri.makeFunctionCall`
  (`StaticBaseUri.java:31`).
- **Port:** the empty sequence, so the query gives 0.
- **Test:** `PortGapTests.StaticBaseUriWithNoStaticBaseUriIsEmpty`.
- **Reported to Saxonica:** no.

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

### 29. `SubsequenceIterator.getLength` counts positions before the first item

- **Java:** `expr/SubsequenceIterator.java`, the constructor (line 41) and `getLength()`,
  lines 150-154.
- **What goes wrong:** the constructor keeps the minimum as given in `this.min` and clamps only
  its local copy to 1 for skipping, so `getLength()` computes `min(lastBase, max) - min + 1`
  with the unclamped minimum: `SubsequenceIterator.make((1 to 10).iterate(), -3, 6)` delivers
  six items but says its length is 10. No caller in Saxon passes a minimum below 1
  (`fn:subsequence` clamps it, and the positional filters start at 1 or at a subscript), so
  XPath results aren't affected; a caller using `last()` over such an iterator would be.
- **Confirmed:** on the Java reference build, by running `SubsequenceIterator.make` on
  `IntegerRange(1, 1, 10)` with -3 and 6 (`getLength` 10, six items) and on a three-item
  `ListIterator` (`getLength` 7, three items).
- **Port:** clamps the stored minimum too, so the length is the number of items.
- **Test:** `XPathTests.ASubsequenceFromBeforeTheStartCountsOnlyItsItems`.
- **Reported to Saxonica:** no.

### 136. `ItemChecker` and `CardinalityChecker` push without the check they look through

- **Java:** `expr/ItemChecker.java`, `ItemCheckerElaborator.elaborateForPush()`, lines 434-465,
  and `expr/CardinalityChecker.java`, `CardinalityCheckerElaborator.elaborateForPush()`, lines
  490-527.
- **What goes wrong:** each push elaborator looks through the other checker inside it (an item
  type check of a cardinality check, or the other way round) so that one `TypeCheckingFilter`
  checks both. That's right when the expression inside can be pushed. When it can't (a path,
  for example, has only `ITERATE_METHOD`), the "force pull-mode evaluation" branch pulls that
  inner expression, not the checker it looked through, so that check is lost. A function
  declared `as element()` whose body is `$d/node()` gets `ItemChecker(CardinalityChecker(path))`;
  called where its result is pushed, it returns every node the path gives.
- **Confirmed:** on the Java reference build: `declare function local:f($d) as element()
  { $d/node() }; <r>{local:f(<a><b/><c/></a>)}</r>` writes `<r><b/><c/></r>`, but
  `count(local:f(<a><b/><c/></a>))` fails with XPTY0004 ("A sequence of more than one item is
  not allowed as the result of a call to local:f"). The `-explain` output shows the `treat`
  (item check) around the `check card="1"`.
- **Port:** the pull branch pulls the checker's whole base expression, inner check included, so
  the pushed query fails with XPTY0004 as the pulled one does.
- **Test:** `PushEvaluationTests.APushedResultIsCheckedWhenItsExpressionCantBePushed`.
- **Reported to Saxonica:** no.

### 151. `CompareToIntegerConstant`'s elaborator puts -0.0 below 0

- **Java:** `expr/CompareToIntegerConstant.java`, `CompareToIntegerConstantElaborator.elaborateForBoolean()`,
  lines 255-266.
- **What goes wrong:** for a double or float operand the elaborator compares with
  `Double.compare(val, constant)`, which orders -0.0 below 0.0. So `-0.0 eq 0` is false and
  `-0.0 lt 0` true, where XPath (and the class's own `effectiveBooleanValue`, which uses
  `DoubleValue.compareTo(long)`) says -0.0 equals 0. Only an exported package makes this
  expression in Saxon-HE (`compareToInt`); Saxon-EE's optimizer makes it from `$x eq 0`.
- **Confirmed:** on the Java reference build, by a throwaway program that made
  `new CompareToIntegerConstant(Literal.makeLiteral(new DoubleValue(-0.0)), OperatorSymbol.FEQ, 0)`
  and evaluated it both ways: `effectiveBooleanValue` gives true, the elaborator false (for 0.0
  both give true).
- **Port:** the elaborator compares as `DoubleValue.compareTo(long)` does (`==`, then `<`), so
  -0.0 equals 0 both ways.
- **Test:** `OptimizationTests.NegativeZeroEqualsAnIntegerConstantZero`.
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
  syntax errors and other errors give the same line and column. Such a location says so
  (`NestedLocation.CountsColumnsFromOne`), so that `StandardErrorReporter`, which adds 1 to a
  nested location's column as the Java's does, gives the Java's message (`1 +` "at char 4").
- **Test:** `XPathTests.ASyntaxErrorSaysWhere`.
- **Reported to Saxonica:** no.

### 31. `XPathParser.parseMapConstructor` gives a big literal map XPath 4.0's key rules

- **Java:** `expr/parser/XPathParser.java`, `parseMapConstructor()`, line 4406.
- **What goes wrong:** a map constructor whose keys and values are all literal strings and
  constants is built at compile time with `new StringMapBuilder(operands.size())`. That
  constructor's one argument is the spec version, not the size (the two-argument one takes
  both), so a map of 40 or more entries is made as an XPath 4.0 map, whatever the language
  version. Keys put in it later follow 4.0's rules: with 40 string keys, adding
  `xs:hexBinary('0A')` and `xs:base64Binary('Cg==')` gives 41 entries, not 42 (with 39 keys
  it gives 41, rightly).
- **Confirmed:** on the Java reference build, with `net.sf.saxon.Query`, for 39, 40 and 100
  keys.
- **Port:** passes the number of entries and the language version.
- **Test:** `XPathTests.AMapLiteralKeepsXPath31KeyRulesWhateverItsSize`.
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

### 59. `TextLinesIterator.next` gives FOUT1200 when an encoding was given

- **Java:** `tree/iter/TextLinesIterator.java`, `next()` and `handleIOError()`; and
  `functions/UnparsedTextLines.java`, `call()`.
- **What goes wrong:** when the bytes can't be decoded, `unparsed-text()` with an encoding
  argument raises FOUT1190 (F&O 3.1, 14.6.1, and its `call` replaces FOUT1200 with it), and
  `unparsed-text-lines()` is to raise the same errors. But `unparsed-text-lines` reads its lines
  after `call` has returned, so the replacement in `call` never sees them, and
  `unparsed-text-lines('bad.txt', 'utf-8')` on a file that isn't UTF-8 gives FOUT1200.
  `UnparsedTextIterator` keeps the encoding, and nothing reads it.
- **Confirmed:** on the Java reference build, with `net.sf.saxon.Query`.
- **Port:** `UnparsedTextIterator` replaces FOUT1200 with FOUT1190 when an encoding was given.
- **Test:** `UnparsedTextTests.LinesThatCantBeDecodedInTheGivenEncodingAreFout1190`.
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

### 34. `Subsumption.relationshipFromArray` takes two array types to be disjoint

- **Java:** `type/Subsumption.java`, `relationshipFromArray()`, line 164.
- **What goes wrong:** for two array types it returns the relationship of their member
  types as it is, so `array(xs:string)` and `array(xs:integer)` are `DISJOINT`. Every array
  type holds the empty array, so two array types always overlap, as
  `ArrayItemType.relationship` says (citing Saxon bug 3720). `instance of` and `treat as`
  trust the disjointness at compile time:
  `let $f := function() as array(xs:string) { [] } return $f() instance of array(xs:integer)`
  gives false, and the same with `treat as` fails with XPDY0050.
- **Confirmed:** on the Java reference build, with `net.sf.saxon.Query`.
- **Port:** gives `Overlaps` where the member types are disjoint, as `ArrayItemType.Relationship`
  does. A literal array whose members don't match (`[1, 2] treat as array(xs:string)`) still
  fails with XPDY0050, at run time instead of at compile time, so the message differs.
- **Test:** `XPathTests.AnEmptyArrayIsAnInstanceOfEveryArrayType`.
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

## `net.sf.saxon.functions`

### 26. `Subsequence_3.subSequence` makes a length past `Integer.MAX_VALUE` empty

- **Java:** `functions/Subsequence_3.java`, `subSequence()`, lines 86-91 (integer arguments)
  and 131-137 (other numbers).
- **What goes wrong:** the last position, `start + length - 1`, is a `long` (or is
  `Integer.MAX_VALUE` for a huge double), and is cast to `int` without checking it fits. For
  integers, `subsequence(1 to $i, 2, 2147483647)` has a last position of 2147483648, which the
  cast makes negative, so the result is empty instead of `2 to 7`; with 2147483646 it's right.
  For other numbers, `subsequence(1 to $i, 2.0, 3e9)` is empty too: 3000000001 is below
  `Long.MAX_VALUE`, so it's cast as well. `fn:subsequence` documents a length beyond the end
  as reaching the end.
- **Confirmed:** on the Java reference build, through the XPath API (`$i` = 7).
- **Port:** takes the last position as at most `int.MaxValue`, so these give `2 to 7`.
- **Test:** `XPathTests.ASubsequenceLongerThanAnIntGoesToTheEnd`.
- **Reported to Saxonica:** no.

### 27. `SubstringBefore`'s `elaborateForString` gives the first argument for an empty second

- **Java:** `functions/SubstringBefore.java`, `SubstringBeforeFnElaborator.elaborateForString()`,
  lines 114-116.
- **What goes wrong:** when the second argument is empty it returns the first (`return s0;`),
  where `substring-before()` gives a zero-length string; the lines look copied from
  `SubstringAfter`, where returning the first argument is right. The other evaluation paths
  (`elaborateForUnicodeString`, `call`) are correct, and XPath on its own never asks for this
  one, but XQuery and XSLT do for attribute values: in XQuery, `declare variable $s external
  := "abc"; <e a="{substring-before($s, "")}"/>` gives `a="abc"` instead of `a=""`.
- **Confirmed:** on the Java reference build, with `net.sf.saxon.Query` (the expression
  above, and the same with a computed attribute, `attribute b {substring-before($s, "")}`).
- **Port:** returns a zero-length string.
- **Test:** `XPathTests.SubstringBeforeAnEmptyStringIsEmptyWhenWantedAsAString` (it asks the
  elaborator directly, since the port's XPath doesn't reach it either).
- **Reported to Saxonica:** no.

### 28. `CollatingFunctionFree.call` copies one argument too many

- **Java:** `functions/CollatingFunctionFree.java`, `call()`, lines 155-159.
- **What goes wrong:** when the call is made with the collation named at run time, the
  arguments after the collation argument `c` are copied with
  `System.arraycopy(args, c+1, retainedArgs, c, getArity() - c)`, which is one more than there
  are (`getArity() - c - 1`), so it would throw `ArrayIndexOutOfBoundsException`. The copy is
  made only if the collation isn't the last argument; `getCollationArgument()` is always
  `getArity() - 1` in Saxon-HE, and no function overrides it, so the line is never reached.
- **Confirmed:** by reading: every function made with `CollatingFunctionFree::new` (`compare`,
  `contains`, `distinct-values`, `ends-with`, `index-of`, `max`, `min`, `starts-with`,
  `substring-after`, `substring-before`) has its collation last. On the reference build,
  `contains#3` called through a variable, which takes this path, works.
- **Port:** copies `Arity - c - 1` arguments.
- **Test:** none: nothing in Saxon-HE can reach it.
- **Reported to Saxonica:** no.

### 33. `ApplyFn.makeOptimizedFunctionCall` drops all but the first argument for a map or an array

- **Java:** `functions/ApplyFn.java`, `makeOptimizedFunctionCall()` and `makeGetCall()`,
  lines 75 and 91.
- **What goes wrong:** when the first argument is known to be a map or an array and the
  second is a square array constructor, the call is rewritten as `map:get` or `array:get` on
  the constructor's first member, whatever the number of members. A map or an array takes one
  argument, so with two or more members the call should fail with FOAP0001 (and with none it
  would fail in the optimizer). A constructor of literals is folded to a value first, so only
  a constructor computed at run time shows it:
  `for $i in (1, 3) return apply(map { 1 : 2 }, [$i, 3])` gives 2, and
  `for $i in (1, 3) return apply([7, 8, 9], [$i, 3])` gives 7 9.
- **Confirmed:** on the Java reference build, with `net.sf.saxon.Query`; with literal members
  (`apply(map { 1 : 2 }, [1, 2])`) it gives FOAP0001.
- **Port:** rewrites only a constructor with one member.
- **Test:** `XPathTests.ApplyWithTooManyArgumentsFailsWhenTheArrayIsBuiltAtRunTime`.
- **Reported to Saxonica:** no.

### 42. `DeepEqual.deepEqual` names the first attribute twice

- **Java:** `functions/DeepEqual.java`, `deepEqual(NodeInfo, NodeInfo, XPathContext, DeepEqualOptions)`, lines 778-780.
- **What goes wrong:** when two attribute nodes have different names, the reason it gives (and
  reports with the `debug` option) is built from `n1`'s name on both sides: comparing `@x`
  with `@y` gives "attribute names differ: Q{}x != Q{}x". Only the explanation is wrong; the
  answer (not deep-equal) is right.
- **Confirmed:** on the Java reference build, by calling the method on two attributes.
- **Port:** names `n2`'s attribute second: "attribute names differ: Q{}x != Q{}y".
- **Test:** `DeepEqualTests.TwoAttributesWithDifferentNamesAreNamedInTheReason`.
- **Reported to Saxonica:** no.

### 43. `DeepEqual`'s unordered comparisons miss items that are deep-equal

- **Java:** `functions/DeepEqual.java`, `hash`, line 329, and `nodeHashCode`, line 952.
- **What goes wrong:** with XPath 4.0's `ordered: false()` option (and for the children of
  `unordered-elements`), items are grouped in buckets by a hash code and compared only within
  a bucket, so items that are deep-equal must hash the same. They don't always: an atomic
  value hashes by its map key, which ignores the collation, `normalization-form`,
  `whitespace: normalize` and the implicit timezone that the comparison uses; a node hashes
  its string value too. So `('a', 'b')` and `('B', 'A')` aren't deep-equal under the HTML
  case-blind collation unordered, though `('a', 'b')` and `('A', 'B')` are ordered; and under
  NFC, `(e + U+0301, 'x')` and `('x', é)`, or two elements whose children are deep-equal in
  another order, aren't deep-equal unordered. Saxon-HE's XPath 3.1 can't set these options.
- **Confirmed:** on the Java reference build, by calling `DeepEqualOptions` and `deepEqual`
  with these options.
- **Port:** an atomic value hashes by its map key only when the map key agrees with the
  comparison (the codepoint collation and no normalization, and not a date or time); the rest
  share a bucket. A node's hash leaves out its string value.
- **Test:** `DeepEqualTests.AnUnorderedComparisonFindsItemsThatAreDeepEqual`.
- **Reported to Saxonica:** no.

### 49. `FormatInteger.makeFormatter` formats only the low 64 bits of a big integer

- **Java:** `functions/FormatInteger.java`, the formatters made by `makeFormatter()`, lines 204
  and 216.
- **What goes wrong:** both formatters pass `num.abs().longValue()` to the numberer, and
  `longValue()` keeps only the low 64 bits of an integer that doesn't fit in a `long`. So
  `format-integer(99999999999999999999, '1')` gives "7766279631452241919", and an integer whose
  low 64 bits have the top bit set comes out negative.
- **Confirmed:** on the Java reference build, by the reference answers for
  `format-integer(99999999999999999999, '1')` and `'#,##0'`.
- **Port:** formats such an integer's digits from its `BigInteger`, in the picture's digit
  family and grouping, with the ordinal suffix taken from its last two digits; a picture that
  isn't digits gives the integer in ASCII digits, as the numberer does for numbers out of its
  range.
- **Test:** `FormatIntegerTests.IntegersBeyondALongKeepTheirDigits`.
- **Reported to Saxonica:** no.

### 50. `FormatInteger.makeOptimizedFunctionCall` throws for a literal empty language

- **Java:** `functions/FormatInteger.java`, `makeOptimizedFunctionCall()`, line 69.
- **What goes wrong:** when the picture and the language are literals, the method casts the
  language to `StringLiteral`. The language is `xs:string?`, so it can be the empty sequence,
  which is a plain `Literal`: `format-integer(12, 'w', ())` fails while compiling with
  `ClassCastException` instead of using the default language and giving "twelve". So does an
  argument that the optimizer folds to `()`.
- **Confirmed:** on the Java reference build, with `net.sf.saxon.Query`.
- **Port:** uses the default language when the literal isn't a string.
- **Test:** `FormatIntegerTests.AnEmptyLanguageLiteralMeansTheDefaultLanguage`.
- **Reported to Saxonica:** no.

### 51. `FormatDate.formatTimeZone` drops the width that `getNamedTimeZone` reads

- **Java:** `functions/FormatDate.java`, `formatTimeZone()`, line 773, and
  `getNamedTimeZone()`, line 783.
- **What goes wrong:** `formatTimeZone` takes the width modifier off the picture, then passes
  the picture without it to `getNamedTimeZone`, which looks in it for the width: a minimum
  width over 5 is meant to give the IANA name (`NamedTimeZone.getOlsonTimeZoneName`). The
  comma is never there, so `[ZN,6]` gives the short name as `[ZN]` does:
  `format-dateTime(xs:dateTime('2024-07-05T14:05:09-04:00'), '[ZN,6]', 'en', (), 'us')` gives
  "EDT" instead of "America/New_York*".
- **Confirmed:** on the Java reference build, with `net.sf.saxon.Query`.
- **Port:** passes the picture with its width modifier.
- **Test:** `FormatDateTests.AWideTimezoneNameIsTheIanaName`.
- **Reported to Saxonica:** no.

### 53. `FormatDate.formatNumber` gives an empty name for a component with no names

- **Java:** `functions/FormatDate.java`, `formatNumber()`, lines 584 and 591.
- **What goes wrong:** for the presentation `N`, `n` or `Nn` of a component other than the
  month, the day of the week and the half-day, the method sets the picture to `1`, meaning
  to fall back to digits (as the specification asks when there are no names), but then
  returns the name, which is still empty. So
  `format-date(xs:date('2024-03-05'), '[DN] [Yn]')` gives " " instead of "5 2024".
- **Confirmed:** on the Java reference build, with `net.sf.saxon.Query`.
- **Port:** formats the number with the picture `1`.
- **Test:** `FormatDateTests.AComponentWithNoNamesIsANumber`.
- **Reported to Saxonica:** no.

### 54. `FormatDate.formatTimeZone` throws for `[Zt]`

- **Java:** `functions/FormatDate.java`, `formatTimeZone()`, lines 709 and 772.
- **What goes wrong:** the picture `t` (Z for a zero timezone, otherwise the default) is
  empty once the `t` is taken off, and the default ("00:00") was given only to a picture
  that was empty to start with. A picture with no digits and other than `Z` then reaches
  `format.codePointAt(0)`, which throws: `format-time(xs:time('14:05:09-05:00'), '[Zt]')`
  fails with `IndexOutOfBoundsException` instead of giving "-05:00".
- **Confirmed:** on the Java reference build, with `net.sf.saxon.Query`.
- **Port:** uses "00:00" when the picture is empty without its `t`.
- **Test:** `FormatDateTests.ZForZeroWithNoPictureIsTheDefault`.
- **Reported to Saxonica:** no.

### 56. `ResolveURI.resolve` returns an absolute relative URI with its spaces escaped

- **Java:** `functions/ResolveURI.java`, `resolve()`, lines 77-97.
- **What goes wrong:** `java.net.URI` rejects spaces, so `resolve` replaces each space in
  both URIs with `%20` before parsing them, and puts the spaces back in the result at the
  end. But when the relative URI is absolute, it's returned straight away in its escaped form,
  so `resolve-uri('http://x/a b')` and `resolve-uri('http://x/a b', 'http://h/')` give
  `http://x/a%20b`. The function is to do no percent-encoding, and returns an absolute
  `$relative` as it is (F&O 3.1, 7.1).
- **Confirmed:** on the Java reference build, with the reference program
  (`XPathReference.java`) on those two calls.
- **Port:** returns the relative URI as it was given.
- **Test:** `XPathTests.AnAbsoluteUriWithSpacesIsReturnedAsItIs`.
- **Reported to Saxonica:** no.

## `net.sf.saxon.ma.map`

### 30. `RemovalsList.add` counts a position that is already removed

- **Java:** `ma/map/RemovalsList.java`, `add()`, lines 35-37; called from
  `ExtensibleMap.remove()` (line 247) and `DeltaMap.remove()` (line 150).
- **What goes wrong:** `add` puts the position in its trie and adds 1 to its count whether or
  not the position is already there. Neither caller checks: the removed key's position is
  still in the map's index (or the fixed map underneath), so removing the same key again adds
  it again, and `size()` (the number of entries less the count) drops by one more each time.
  `map:size(map:remove(map:remove(map { 'a' : 1, 'b' : 2, 'c' : 3 }, 'a'), 'a'))` gives 1, not
  2; the same after a `map:put` (a `DeltaMap`) gives 2 for 3, and on a map from `map:merge`
  (an `ExtensibleMap`) of ten entries 8 for 9. The count is also what decides when
  `ExtensibleMap` rebuilds itself.
- **Confirmed:** on the Java reference build, with `net.sf.saxon.Query` (the three maps above).
- **Port:** `Add` gives the same list back for a position already in it.
- **Test:** `XPathTests.RemovingAKeyTwiceRemovesItOnce`.
- **Reported to Saxonica:** no.

### 32. `MapFunctionSet.MapMerge`'s elaborator merges with XPath 4.0's key rules

- **Java:** `ma/map/MapFunctionSet.java`, `MapMerge.MapMergeElaborator.elaborateForItem()`,
  line 890.
- **What goes wrong:** for `map:merge` with one argument, the elaborated code calls
  `mergeMaps(maps, cxt, action, 40)`, so the merged map compares keys by XPath 4.0's rules
  even in XPath 3.1, where the function's own `call()` passes the function set's version
  (31). In 4.0, `xs:hexBinary('0A')` and `xs:base64Binary('Cg==')` are the same key; in 3.1
  they are two. `map:size(map:put(map:put(map:merge((map { 'a' : 1 }, map { 'b' : 2 })),
  xs:hexBinary('0A'), 1), xs:base64Binary('Cg=='), 2))` gives 3, not 4.
- **Confirmed:** on the Java reference build, with `net.sf.saxon.Query`; the same `map:put`s
  on a map from a map constructor give 2 different keys.
- **Port:** passes the function's version, as `call()` does.
- **Test:** `XPathTests.AMergedMapKeepsXPath31KeyRules`.
- **Reported to Saxonica:** no.

## `net.sf.saxon.z`

### 35. `IntArraySet.add` and `remove` copy the wrong number of elements

- **Java:** `z/IntArraySet.java`, `remove()`, line 133, and `add()`, line 166.
- **What goes wrong:** `remove` copies `contents.length - pos` elements after the removed one
  into an array one shorter, one too many; `add` copies `newArray.length - pos` elements from
  the old array, which is one shorter, again one too many. Both throw
  `ArrayIndexOutOfBoundsException` unless the value is the last: adding 2 to {1, 3}, or removing
  2 from {1, 2, 3}.
- **Confirmed:** on the Java reference build, by calling the methods.
- **Port:** copies `contents.Length - pos - 1` and `contents.Length - pos` elements.
- **Test:** `IntSetTests.IntArraySetAddsAndRemovesInTheMiddle`.
- **Reported to Saxonica:** no.

### 36. `IntRangeSet` miscounts its size

- **Java:** `z/IntRangeSet.java`, `addRange()`, lines 334-376; the copy constructor, lines
  54-61; `clear()`, lines 87-92.
- **What goes wrong:** `addRange` adds to `count` when the range goes after the last one, but
  not when it goes before the first or between two; the copy constructor doesn't copy `count`;
  and `clear` doesn't reset it. `size()` and `isEmpty()` read `count`: adding 10-20 then 1-5
  gives size 11, not 16; adding 1-5, 30-40 and 10-20 gives 16, not 27; a copy of that has size
  0, so it says it's empty.
- **Confirmed:** on the Java reference build, by calling the methods.
- **Port:** counts the range in each case, copies the count, and resets it.
- **Test:** `IntSetTests.IntRangeSetCountsWhatItHolds`.
- **Reported to Saxonica:** no.

### 37. `IntBlockSet.size` is one short

- **Java:** `z/IntBlockSet.java`, `size()`, lines 53-55.
- **What goes wrong:** the block holds `startPoint` to `endPoint`, both included, but `size()`
  is `endPoint - startPoint`, so a block of one value (5 to 5) has size 0 and `isEmpty()` says
  true, though `contains(5)` is true.
- **Confirmed:** on the Java reference build, by calling the methods.
- **Port:** `Size` is `EndPoint - StartPoint + 1`.
- **Test:** `IntSetTests.IntBlockSetSizeCountsBothEnds`.
- **Reported to Saxonica:** no.

### 38. `IntComplementSet.add` gives the wrong answer

- **Java:** `z/IntComplementSet.java`, `add()`, lines 65-71.
- **What goes wrong:** `add` should give true if the value wasn't there and now is. It gives
  `contains(value)` from before the change: false when it adds the value, true when the value
  was already there. Adding 3 to the complement of {3} gives false, and the set then holds 3.
- **Confirmed:** on the Java reference build, by calling the method.
- **Port:** gives true when it adds the value.
- **Test:** `IntSetTests.IntComplementSetAddSaysWhetherItAdded`.
- **Reported to Saxonica:** no.

### 39. `IntComplementSet.containsAll` has the universal set the wrong way round

- **Java:** `z/IntComplementSet.java`, `containsAll()`, line 106.
- **What goes wrong:** the complement of a set holds every integer only if the set is empty,
  but the Java gives `!exclusions.isEmpty()`: the complement of nothing doesn't contain the
  universal set, and the complement of {1} does.
- **Confirmed:** on the Java reference build, by calling the method.
- **Port:** gives `Exclusions.IsEmpty`.
- **Test:** `IntSetTests.IntComplementSetOfNothingContainsEverything`.
- **Reported to Saxonica:** no.

### 156. `IntRangeToIntMap.keyIterator` reads the unused slots as ranges

- **Java:** `z/IntRangeToIntMap.java`, `keyIterator()`, lines 290-293.
- **What goes wrong:** it makes `new IntRangeSet(startPoints, endPoints)` from the whole arrays,
  whose length is the capacity, not the number of ranges in use. `IntRangeSet` takes every slot
  as a range, so each unused one is a range 0-0 after the real ones, and its iterator, which
  runs up to the last range's end (0), stops after the first key. A map of capacity 4 holding
  5-7 and 10-11 gives only 5.
- **Confirmed:** on the Java reference build, by a throwaway program that called `keyIterator()`
  on that map.
- **Port:** `Keys()` makes the set from the ranges in use, so it gives 5, 6, 7, 10 and 11.
- **Test:** `NotPortedYetMembersTests.TheKeysOfAnIntRangeToIntMapAreTheIntsInItsRanges`.
- **Reported to Saxonica:** no.

## `net.sf.saxon.regex`

### 40. `UnicodeBlocks.readBlocks` writes to standard error

- **Java:** `regex/UnicodeBlocks.java`, `readBlocks()`, line 109.
- **What goes wrong:** `System.err.println("Loading " + blockName)` for each block, the first
  time any regular expression names a block (`\p{IsGreek}`): 331 lines on the standard error of
  whatever program uses Saxon. It looks like a debugging line left in.
- **Confirmed:** on the Java reference build: `RegexReference` writes the 331 lines.
- **Port:** writes nothing.
- **Test:** `StandardErrorTests.UnicodeBlocksWritesNothingToStandardError` (in `IntSetTests.cs`).
- **Reported to Saxonica:** no.

### 41. `OpCharClass.display` writes the wrong ranges

- **Java:** `regex/OpCharClass.java`, `display()`, lines 84-89.
- **What goes wrong:** for a set of ranges it writes `getStartPoints()[1]` and
  `getEndPoints()[1]` for every range instead of range `i`,
  and ends with `[` instead of `]`: the ranges a-c and m-p give `[m-pm-p[`. `display` is used
  for traces of a compiled expression; the compiler builds character classes, not the
  `IntSetPredicate` this branch needs, so Saxon itself doesn't reach it.
- **Confirmed:** on the Java reference build, by calling the method through reflection.
- **Port:** writes each range's own points and ends with `]`: `[a-cm-p]`.
- **Test:** `IntSetTests.OpCharClassDisplaysEachRange`.
- **Reported to Saxonica:** no.

## `net.sf.saxon.expr.sort`

### 44. The case-blind collations' `endsWith` throws when the suffix is longer

- **Java:** `expr/sort/HTML5CaseBlindCollator.java`, `endsWith`, line 138, and
  `expr/sort/UnicodeCaseBlindCollator.java`, `endsWith`, line 107.
- **What goes wrong:** both call `normalize(s1).hasSubstring(normalize(s2), s1.length() -
  s2.length())`, and `hasSubstring` throws when the offset is negative. So
  `ends-with('a', 'abc', $collation)` with either collation fails with
  `IndexOutOfBoundsException` instead of giving false. (The Unicode one also uses the original
  lengths as offsets into the lower-cased strings, which can differ: see 45.)
- **Confirmed:** on the Java reference build, by the reference tool (both throw).
- **Port:** false when the suffix is longer; the Unicode collation compares the lower-cased
  strings' own lengths.
- **Test:** `CollationTests.EndsWithALongerStringIsFalse`.
- **Reported to Saxonica:** no.

### 45. `UnicodeCaseBlindCollator`'s substrings are cut in the wrong place

- **Java:** `expr/sort/UnicodeCaseBlindCollator.java`, `substringAfter`, lines 134-140, and
  `substringBefore`, lines 152-158.
- **What goes wrong:** they find the match in the lower-cased strings and cut the original
  string at that offset (and, for `substringAfter`, the original second string's length on
  from it). A character whose lower case is longer, such as İ (U+0130, which lower-cases to
  i and U+0307), shifts the offsets: `substring-after('İxyz', 'x', $unicode)` gives "z" and
  `substring-before('İxyz', 'y', $unicode)` gives "İxy", where they should give "yz" and "İx".
- **Confirmed:** on the Java reference build, by the reference tool.
- **Port:** maps the match's start and end in the lower-cased string back to positions in the
  original.
- **Test:** `CollationTests.SubstringsAreTakenFromTheRightPlaceWhenLowerCaseIsLonger`.
- **Reported to Saxonica:** no.

### 158. `RuleBasedSubstringMatcher.substringBefore` and `substringAfter` cut at UTF-16 offsets

- **Java:** `expr/sort/RuleBasedSubstringMatcher.java`, `substringAfter()` and
  `substringBefore()`, lines 100-140; `expr/sort/UcaCollatorUsingJava.java`, the same two
  methods, lines 375-412.
- **What goes wrong:** `collationContains` reports where the match is with
  `CollationElementIterator.getOffset()`, an offset in the Java `String`, counted in UTF-16
  code units. The callers pass it to `UnicodeString.substring`, which counts code points. After
  a character outside the BMP the two differ by one for each such character, so the cut is too
  far along, or past the end. With the UCA collation, `substring-after('𝄞abc', 'a')` is `c`
  (it should be `bc`), `substring-before('𝄞𝄞abcd', 'c')` is the whole string (it should be
  `𝄞𝄞ab`), and `substring-after('𝄞𝄞abcd', 'd')` throws `IndexOutOfBoundsException`.
- **Confirmed:** on the Java reference build, by evaluating those three calls with
  `http://www.w3.org/2013/collation/UCA?lang=en` and with
  `http://saxon.sf.net/collation?lang=en`.
- **Port:** `RuleBasedSubstringMatcher` and `UcaCollator` convert the offsets to code point
  offsets before cutting.
- **Test:** `CollationTests.SubstringsAreCutAtCodePointsAfterCharactersOutsideTheBmp`.
- **Reported to Saxonica:** no.

### 159. `RuleBasedSubstringMatcher.collationContains` can loop for ever with a collator that decomposes

- **Java:** `expr/sort/RuleBasedSubstringMatcher.java`, `collationContains()`, lines 183-241;
  `expr/sort/UcaCollatorUsingJava.java`, `collationContains()`, from line 481 (a copy).
- **What goes wrong:** after a first element matches and the rest doesn't, the method goes
  back with `s0.setOffset(start)`, where `start` is `s0.getOffset()` after the matching
  element, and searches on from there. That only makes progress if the offset moves forward
  with each element. When the collator decomposes (`normalization=yes` on a UCA URI;
  `decomposition=standard` or `full`, or `rules=`, on a Saxon URI, since a collator made from
  rules decomposes unless told not to), the JDK's iterator reads through a normalizer, whose
  offset is where the current run of decomposed text starts, so going back to it reads the
  same element again and the loop never ends. `ends-with('Résumé', 'e',
  'http://www.w3.org/2013/collation/UCA?lang=en;strength=identical;normalization=yes')` never
  returns, at 100% CPU; nor does `contains` with a Saxon collation made from `rules`.
- **Confirmed:** on the Java reference build, by evaluating that call and
  `ends-with('Résumé', 'e', 'http://saxon.sf.net/collation?rules=…')`, and stopping each after
  ten minutes; `JavaTextReference.java` leaves substring matching with these collations out for
  that reason.
- **Port:** `CollationElementMatcher.Contains` goes back as the Java does while each offset is
  past the last one, which is every case where the Java ends, and gives the Java's answers
  there. Where the offset wouldn't move forward it counts elements from the last offset to
  step on by one, so it always ends.
- **Test:** `CollationTests.SubstringMatchingAlwaysEndsWithACollationThatDecomposes`.
- **Reported to Saxonica:** no.

## `net.sf.saxon`

### 46. An alphanumeric collation over an unknown collation fails with NullPointerException

- **Java:** `Configuration.java`, `getCollation(String)`, lines 1681-1683.
- **What goes wrong:** for `http://saxon.sf.net/collation/alphaNumeric?base=<uri>` it returns
  `new AlphanumericCollator(getCollation(<uri>))` without checking the base collation was
  found, so an unknown base gives a collation over null, and
  `compare('a', 'b', 'http://saxon.sf.net/collation/alphaNumeric?base=http://example.com/none')`
  fails with `NullPointerException` instead of FOCH0002.
- **Confirmed:** on the Java reference build, by the reference tool.
- **Port:** the URI is unknown (null), so the caller reports FOCH0002.
- **Test:** `CollationTests.AnAlphanumericCollationOverAnUnknownCollationIsUnknown`.
- **Reported to Saxonica:** no.

## `net.sf.saxon.expr.number`

### 48. `Alphanumeric.zeroDigits` has the wrong zero digits for the mathematical digits

- **Java:** `expr/number/Alphanumeric.java`, `zeroDigits`, line 25, used by `getDigitValue()`
  (line 268) and `getDigitFamily()` (line 289).
- **What goes wrong:** the table of the zero digits of the decimal digit families ends with
  0x107ce, 0x107d8, 0x107e2, 0x107ec and 0x107f6, which aren't digits (they're unassigned or
  Linear A). The five mathematical digit families (bold, double-struck, sans-serif, sans-serif
  bold and monospace) start at 0x1d7ce, 0x1d7d8, 0x1d7e2, 0x1d7ec and 0x1d7f6. So those digits
  aren't seen as decimal digits: `format-integer(25, '𝟎')` gives "25" and
  `format-integer(25, '𝟎𝟎𝟎')` gives "025", where they should be "𝟐𝟓" and "𝟎𝟐𝟓".
- **Confirmed:** on the Java reference build, with `net.sf.saxon.Query` and a UTF-8 query file.
- **Port:** has 0x1d7ce, 0x1d7d8, 0x1d7e2, 0x1d7ec and 0x1d7f6.
- **Test:** `FormatIntegerTests.MathematicalDigitsAreADigitFamily`.
- **Reported to Saxonica:** no.

### 52. `NamedTimeZone` throws for timezone names it doesn't know

- **Java:** `expr/number/NamedTimeZone.java`, `getTimeZoneNameForDate()` (line 326) and
  `getOlsonTimeZoneName()` (lines 425 and 429), and the table of each country's timezones
  (lines 129, 140 and 232).
- **What goes wrong:** the methods call `ZoneId.of`, which throws for a name it doesn't know,
  where the rest of the class (`olsonZoneOrUtc`, `getNamedTimeZone`) checks first. So
  `format-dateTime(xs:dateTime('2024-01-15T10:00:00-05:00'), '[ZN]', 'en', (), 'Europe/Foo')`
  fails with `ZoneRulesException` instead of giving a numeric timezone. And eleven of the
  table's names aren't known to the JVM's timezone database: some are misspelt or aren't IANA
  names ("Gaborone", "America/Cuba", "Pacific/Aukland", "Asia/Abu_Dhabi", "Asia/Hanoi",
  "America/Stanley", "America/Quito", "Europe/Liechtenstein", "Africa/Rabat"), and some
  ("Europe/Tirana", "Africa/Lilongwe") depend on the database's version. The IANA name for
  those countries would throw too (it can't be reached in the Java: bug 51).
- **Confirmed:** on the Java reference build, with `net.sf.saxon.Query` for the first; the
  table's names by calling `ZoneId.of` on each.
- **Port:** gives the numeric timezone for an unknown name, and passes over the table's names
  that aren't timezones (the table is kept as it is).
- **Test:** `FormatDateTests.UnknownTimezoneNamesGiveTheOffset`.
- **Reported to Saxonica:** no.

## `net.sf.saxon.trans`

### 47. `DecimalSymbols.setDualProperty` allows 4.0's marker and rendition in 3.1

- **Java:** `trans/DecimalSymbols.java`, `setDualProperty`, line 294.
- **What goes wrong:** XPath 4.0 lets the decimal separator, grouping separator, exponent
  separator, percent and per-mille be given as `marker:rendition` (the character in the
  picture, then the string in the result). The method means to allow that only from 4.0, but
  it tests `languageLevel < 4`, and the level is the version times ten (30, 31, 40), so the
  test is never true. So XQuery 3.1's `declare decimal-format local:f decimal-separator="_:x"`
  is accepted, and `format-number(1.5, '0_0', 'local:f')` gives "1x5", where 3.1 requires
  XQST0097 (or XTSE0020 in XSLT 3.0) because the value isn't a single character.
- **Confirmed:** on the Java reference build, by running that query with `xquery version "3.1"`.
- **Port:** tests `languageLevel < 40`, so 3.1 gives the error and 4.0 accepts the value.
- **Test:** `FormatNumberTests.AMarkerAndRenditionNeedXPath40`.
- **Reported to Saxonica:** no.

### 138. `ConfigurationReader.error` fails when no requirement is given

- **Java:** `trans/ConfigurationReader.java`, `error(String, String, String, String)`, lines
  796-824, called with `required` null from `startElement` (an unknown section, an unknown child
  of `xslt` or `package`), `endElement` (an unknown child of `resources`) and `readXsltPackage`
  (an invalid `version`).
- **What goes wrong:** `error` calls `required.equals("#obsolete")` (or `"#unrecognized"`)
  before it looks at anything else, so with `required` null it throws `NullPointerException`
  and the file's error ("Invalid configuration element widgets") is never reported:
  `<configuration><widgets/></configuration>` fails with `NullPointerException`.
- **Confirmed:** on the Java reference build, by `tools/reference/ConfigurationReaderReference.java`
  (`unknownSection`, `resourcesUnknown`, `xsltUnknownChild`, `packageUnknownChild`,
  `packageBadVersion`).
- **Port:** compares with `==`, so the message is made: "Invalid configuration element
  widgets", or for the version "... Supplied value: 'x.y'; required: 'null'".
- **Test:** `ConfigurationReaderReferenceTests.ItReadsConfigurationFilesAsTheJavaDoes`.
- **Reported to Saxonica:** no.

### 139. `ConfigurationReader.readWithParam` evaluates a static parameter unchecked

- **Java:** `trans/ConfigurationReader.java`, `readWithParam`, lines 685-689.
- **What goes wrong:** the `select` expression is parsed with `XPathParser.parse` and evaluated
  straight away, without `typeCheck`. Expressions that are only finished by type-checking fail:
  an arithmetic expression has no calculator until then, so `<withParam name="a" select="1 +
  2"/>` fails with `NullPointerException`.
- **Confirmed:** on the Java reference build, by `ConfigurationReaderReference.java` (`packages`;
  `packagesLiteral` with `select="3"` reads).
- **Port:** compiles the expression as an XPath expression is compiled (`XPathEvaluator`), so the
  parameter is 3.
- **Test:** `ConfigurationReaderReferenceTests.ItReadsConfigurationFilesAsTheJavaDoes`.
- **Reported to Saxonica:** no.

### 140. `ConfigurationReader.readWithParam` goes on without `select`

- **Java:** `trans/ConfigurationReader.java`, `readWithParam`, lines 668-689.
- **What goes wrong:** a missing `name` or `select` is recorded as an error, and then the method
  goes on to parse the missing value, which fails with `NullPointerException`, so the
  "Missing configuration property withParam/@select" error is never reported.
- **Confirmed:** on the Java reference build, by `ConfigurationReaderReference.java`
  (`packageParamNoSelect`).
- **Port:** stops after recording the error.
- **Test:** `ConfigurationReaderReferenceTests.ItReadsConfigurationFilesAsTheJavaDoes`.
- **Reported to Saxonica:** no.

### 141. `ConfigurationReader.endElement` drops catalog files after `allowedProtocols`

- **Java:** `trans/ConfigurationReader.java`, `endElement`, lines 875-880.
- **What goes wrong:** the catalog files are given to the configuration's resource resolver only
  if it is a `CatalogResourceResolver`. `global/@allowedProtocols` replaces the resolver with a
  `RestrictedResourceResolver` around it, so when `global` comes before `resources` (the order
  of the configuration schema) the catalog files are silently ignored.
- **Confirmed:** on the Java reference build, by `ConfigurationReaderReference.java`
  (`catalogAfterProtocols`: no catalog files; `catalogFile`: they're there).
- **Port:** gives them to the catalog resolver inside the restricted one (making one if need be).
- **Test:** `ConfigurationReaderTests.CatalogFilesSurviveAllowedProtocols`.
- **Reported to Saxonica:** no.

## `net.sf.saxon.ma.json`

### 55. `XMLToJsonFn.convertToJson` accepts nodes other than documents and elements

- **Java:** `ma/json/XMLToJsonFn.java`, `convertToJson()`, lines 98-114.
- **What goes wrong:** `xml-to-json` takes `node()?`, and FOJS0006 is the error for an input
  that is not a document or element node. The Java copies whatever node it is given to its
  `JsonReceiver`: an attribute's `copy()` throws `IllegalArgumentException` ("copy() applied
  to attribute node"), so `xml-to-json(json-to-xml('{"k": 1}')//@key)` fails with an
  internal error, and a text node, comment or processing instruction gives "" (a text node's
  characters are collected and never written).
- **Confirmed:** on the Java reference build, with the reference program
  (`XPathReference.java`) on those two calls.
- **Port:** raises FOJS0006 for any node that isn't a document or element.
- **Test:** `XPathTests.XmlToJsonNeedsADocumentOrElement`.
- **Reported to Saxonica:** no.

## `net.sf.saxon.resource`

### 57. `EncodingDetector.inferEncoding` doesn't recognize UTF-16 without a byte order mark

- **Java:** `resource/EncodingDetector.java`, `inferEncoding()`, lines 73-113.
- **What goes wrong:** the tests for zero bytes in even or odd places (UTF-16 without a byte
  order mark) are `else if` branches of `if (read >= 4)`, so they run only when fewer than four
  bytes were read, and then look at bytes 4 to 7 of the buffer, which weren't read and are
  zero. A UTF-16LE file of "hi there" with no byte order mark is read as UTF-8, and
  `unparsed-text()` fails with FOUT1190 on its zero bytes; a file of one zero byte is taken
  for UTF-16.
- **Confirmed:** on the Java reference build, with `net.sf.saxon.Query`.
- **Port:** tests the zero bytes whenever at least eight bytes were read.
- **Test:** `UnparsedTextTests.Utf16WithoutAByteOrderMarkIsRecognized`.
- **Reported to Saxonica:** no.

## `net.sf.saxon.lib`

### 58. `StandardUnparsedTextResolver.getReaderFromStreamSource` raises an unknown encoding as FOUT1170

- **Java:** `lib/StandardUnparsedTextResolver.java`, `getReaderFromStreamSource()`, lines
  185-207.
- **What goes wrong:** for a `TypedStreamSource`, which the default resource resolver (a
  `CatalogResourceResolver`) gives for every resource it can open, an unknown encoding is
  thrown as `new XPathException(e)` with no error code, so it becomes FOUT1170:
  `unparsed-text('a.txt', 'nonsense')` gives FOUT1170 where F&O 3.1 (14.6.1) asks for
  FOUT1190. For a plain `StreamSource`, `detectEncoding` gives FOUT1200, which the function
  makes FOUT1190.
- **Confirmed:** on the Java reference build, with `net.sf.saxon.Query`.
- **Port:** gives FOUT1200 as `detectEncoding` does, so the functions give FOUT1190.
- **Test:** `UnparsedTextTests.AnUnknownEncodingIsFout1190`.
- **Reported to Saxonica:** no.

### 73. `StandardModuleURIResolver.resolveModuleURI` gives a module source with nothing to read

- **Java:** `lib/StandardModuleURIResolver.java`, `resolveModuleURI()`, lines 133-152, with
  `resolve()` from line 98.
- **What goes wrong:** when no location hint gives a module, the resolver reads the module
  namespace as a URI of last resort. The `DirectResourceResolver` gives a source whether or not
  it could open the resource, and `resolveModuleURI` returns it without checking (for a location
  hint, `resolve` does check that there's a stream). `QueryReader` then tries to read it and
  fails with "I/O Error reading input stream from urn:m", an error with no error code, where
  the specification wants XQST0059 for a module that can't be found, and the resolver's own
  XQST0059 ("Cannot locate module for namespace") is never reached.
- **Confirmed:** on the Java reference build: `import module namespace m = "urn:m"; 1`, and the
  same with `at` a file that doesn't exist, fail with that I/O error and no error code.
- **Port:** returns null for a source with no stream or reader, as for a location hint, so the
  resolver fails with XQST0059.
- **Test:** `ModuleImportTests.AModuleThatCantBeFoundIsXQST0059`.
- **Reported to Saxonica:** no.

### 117. `CatalogResourceResolver.resolve` throws for every DTD request

- **Java:** `lib/CatalogResourceResolver.java`, `resolve()`, lines 100-124.
- **What goes wrong:** the method copies the request's entity name and public identifier into
  the xmlresolver request only when the nature is `EXTERNAL_ENTITY_NATURE`. For
  `DTD_NATURE`, xmlresolver looks the document type up by its name, which is then always null,
  and throws `NullPointerException: Name must not be null for DTD lookup`, so no catalog can
  supply a DTD through `resolve()`, even by its system identifier or public identifier.
- **Confirmed:** on the Java reference build: a `CatalogResourceResolver` with a catalog that
  has a `doctype` entry for `mydoc` and a `public` entry for `-//Example//DTD Doc//EN`, asked
  to resolve a `ResourceRequest` with `nature = DTD_NATURE` and `entityName = "mydoc"`, or
  with `publicId = "-//Example//DTD Doc//EN"`, throws the `NullPointerException` both times.
- **Port:** passes the name and public identifier on for a DTD too, and a DTD request with no
  name is looked up by its system and public identifiers.
- **Test:** `CatalogResourceResolverTests.ResolvesAsTheJavaDoes` (`dtdDoctype`, `dtdPublic`).
- **Reported to Saxonica:** no.

### 121. `ParseOptions.withTreeModel` and `merge` write a tree model nothing reads

- **Java:** `lib/ParseOptions.java`, `withTreeModel()`, lines 408-410, and `merge()`, line 260.
- **What goes wrong:** both store the tree model under `Key.TREE_MODEL`, but `getModel()` and
  `getTreeModel()` read `Key.MODEL`, and nothing reads `TREE_MODEL`. So
  `withTreeModel(Builder.LINKED_TREE)` leaves the model the tiny tree, though its
  documentation says it sets the tree model, and `merge` never takes the other options' tree
  model (it writes the other's `getTreeModel()`, which is never null, under the unread key). An
  `AugmentedSource` asking for a linked tree, merged into a document builder's options, builds
  a tiny tree.
- **Confirmed:** on the Java reference build:
  `new ParseOptions().withTreeModel(Builder.LINKED_TREE)` gives `getTreeModel()` 1
  (`Builder.TINY_TREE`) and `getModel()` `TinyTree`, and
  `new ParseOptions().merge(new ParseOptions().withModel(TreeModel.LINKED_TREE))` gives
  `getModel()` `TinyTree`.
- **Port:** `WithTreeModel` sets the model (`WithModel(TreeModel.GetTreeModel(model))`), and
  `Merge` takes the other options' model when it has one set.
- **Test:** `ParseOptionsTests.WithTreeModelSetsTheModel`, `ParseOptionsTests.MergeTakesTheOtherOptionsTreeModel`.
- **Reported to Saxonica:** no.

### 122. `ParseOptions.merge` sets `useXsiSchemaLocation` for `addCommentsAfterValidationErrors`

- **Java:** `lib/ParseOptions.java`, `merge()`, lines 293-296.
- **What goes wrong:** the comment says "add comments if either set of options requests it",
  but the code calls `withUseXsiSchemaLocation(true)`. So merging in options that ask for
  comments after validation errors loses that request, and also turns `xsi:schemaLocation`
  back on where the other options had just turned it off.
- **Confirmed:** on the Java reference build: merging
  `withAddCommentsAfterValidationErrors(true).withUseXsiSchemaLocation(false)` into new options
  gives `isAddCommentsAfterValidationErrors()` false and `isUseXsiSchemaLocation()` true.
- **Port:** sets `WithAddCommentsAfterValidationErrors(true)`.
- **Test:** `ParseOptionsTests.MergeAddsCommentsAfterValidationErrorsIfEitherAsks`.
- **Reported to Saxonica:** no.

### 137. `ProtocolRestrictor` fails for a URI with no scheme under a `jar:` rule

- **Java:** `lib/ProtocolRestrictor.java`, the constructor, lines 52-55.
- **What goes wrong:** the predicate made for a token such as `jar:file` calls
  `scheme(uri).equals("jar")`, and `scheme` is null for a relative URI, so
  `new ProtocolRestrictor("jar:file").test(URI.create("a.xml"))` throws
  `NullPointerException` where it should give false (the predicate for a plain token is
  written `token.equals(scheme(uri))`, which gives false).
- **Confirmed:** on the Java reference build, by `tools/reference/ConfigurationReference.java`
  (`protocolRestrictor[jar:file].test(rel/b.xml)`).
- **Port:** gives false: the URI is refused.
- **Test:** `ConfigurationTests.ItAnswersAsTheJavaDoes`.
- **Reported to Saxonica:** no.

## `net.sf.saxon.serialize`

### 60. `TEXTEmitter.characters` treats `saxon:newline` as a regular expression replacement

- **Java:** `serialize/TEXTEmitter.java`, `characters()`, lines 100-102.
- **What goes wrong:** each newline is replaced with
  `newlineMatcher.matcher(chars).replaceAll(newlineRepresentation)`, so the parameter's value
  is read as a `java.util.regex` replacement string, where `\` and `$` are special. With the
  text method, `saxon:newline` set to `\r` (backslash, r) writes `r`, not `\r`, and `$1`
  throws `IndexOutOfBoundsException: No group 1`, which escapes as an internal error rather
  than an XPath error.
- **Confirmed:** on the Java reference build, with s9api's `XPathCompiler`:
  `serialize('a' || codepoints-to-string(10) || 'b', map{'method': 'text',
  QName('http://saxon.sf.net/', 'newline'): '\r'})` gives `arb`, and with `'$1'` it throws.
- **Port:** replaces each newline with the parameter's value, literally.
- **Test:** `SerializerTests.TheNewlineParameterIsTakenLiterally`.
- **Reported to Saxonica:** no.

### 61. `AdaptiveEmitter.indent` grows a static string on every call

- **Java:** `serialize/AdaptiveEmitter.java`, `indent()`, lines 312-319.
- **What goes wrong:** the indentation is cut from a static string, which is meant to grow when
  it is too short for the level (`if (level*2 >= indentString.length())`), but the test is
  `level*2 < indentString.length()`, so it grows by 16 spaces on every call that doesn't need
  it. With `indent=yes`, every array, map and member written by the adaptive method makes the
  string longer, for as long as the JVM runs, and every thread changes the same field without
  synchronization. The output is right, because the string is always long enough.
- **Confirmed:** by reading the code; the reference answers show the output (40 levels deep)
  is the same in the port.
- **Port:** makes each indent (a newline and 2×level−1 spaces) when it's needed.
- **Test:** `SerializerTests.AdaptiveIndentationIsTheSameEveryTime`.
- **Reported to Saxonica:** no.

### 62. `HTMLEmitter.emptyTags` is shared by the HTML 4 and HTML5 emitters

- **Java:** `serialize/HTMLEmitter.java`, the static `emptyTags`, filled by the static
  initializers of `HTML40Emitter.java` and `HTML50Emitter.java`.
- **What goes wrong:** both subclasses add their empty elements to the one static set, and
  HTML5's adds `keygen`, `source`, `track` and `wbr`. Until `HTML50Emitter` is loaded, the html
  method with version 4.01 writes `<wbr></wbr>`; after any HTML5 serialization in the same JVM
  it writes `<wbr>`. The output of HTML 4 depends on what else the JVM has done.
- **Confirmed:** on the Java reference build, with s9api's `XPathCompiler`:
  `serialize(parse-xml('<p><wbr/><source/><track/><keygen/></p>'), map{'method': 'html',
  'version': '4.01', 'indent': false()})` gives `<p><wbr></wbr><source></source><track></track><keygen></keygen></p>`
  in a fresh JVM, and `<p><wbr><source><track><keygen></p>` after
  `serialize(parse-xml('<p><wbr/></p>'), map{'method': 'html'})`.
- **Port:** each emitter has its own set, giving the fresh JVM's answer every time.
- **Test:** `SerializerTests.Html4EmptyElementsDontDependOnHtml5HavingBeenUsed` (not in the
  reference answers, which all run in one JVM).
- **Reported to Saxonica:** no.

### 63. `XHTMLURIEscaper.startElement` uses the html method's test for URI attributes

- **Java:** `serialize/XHTMLURIEscaper.java`, `startElement()`, line 124.
- **What goes wrong:** the class says it differs from `HTMLURIEscaper` in how it identifies
  URI attributes, "because XHTML is case-sensitive", and has a private `isURLAttribute` that
  takes only no-namespace attributes of XHTML-namespace elements, in lower case. But
  `startElement` calls the inherited `isUrlAttribute`, which compares the names as written,
  case-blind, in any namespace, so `isURLAttribute` is never used. With the xhtml method,
  `<a href>` and `<A HREF>` in no namespace, and `HREF` on an XHTML `a`, are %-escaped, and
  `<h:a href>` in the XHTML namespace with a prefix isn't.
- **Confirmed:** on the Java reference build, with s9api's `XPathCompiler`:
  `serialize(parse-xml('<a href="x&#xE9;"/>'), map{'method': 'xhtml'})` gives
  `<a href="x%C3%A9"></a>`, and with `<h:a xmlns:h="http://www.w3.org/1999/xhtml"
  href="x&#xE9;"/>` the `é` is left as it is.
- **Port:** uses the namespace-aware, case-sensitive test (`XhtmlUriEscaper.IsXhtmlUrlAttribute`).
- **Test:** `SerializerTests.XhtmlUriAttributesAreThoseOfXhtmlElements`, with the Java's
  answers in comments (and out of the reference answers).
- **Reported to Saxonica:** no.

## `net.sf.saxon.expr.flwor`

### 67. `WindowClausePull.nextTuple` reads a base iterator it never made

- **Java:** `expr/flwor/WindowClausePull.java`, `nextTuple()`, lines 64-86.
- **What goes wrong:** on the first call, `baseIterator` is null and `finished` false. When the
  clauses before the window clause give no tuples, `source.nextTuple` is false, so no iterator
  is made, and the loop `while (!finished)` calls `baseIterator.next()` on null.
- **Confirmed:** on the Java reference build: `for $x in (1 to 3)[. > 5] for tumbling window
  $w in 1 to 3 start when true() return count($w)` throws `NullPointerException`.
- **Port:** gives no tuples when there is no base iterator, so the query gives `()`.
- **Test:** `XQueryTests.AWindowClauseAfterClausesWithNoTuplesGivesNone`.
- **Reported to Saxonica:** no.

### 68. `WindowClausePull.nextTuple` gives out some windows unchecked

- **Java:** `expr/flwor/WindowClausePull.java`, `nextTuple()`, lines 98-146 and 155-161.
- **What goes wrong:** a window's items are checked against the window variable's type
  (`WindowClause.checkWindowContents`) only when the window is passed to `despatch`, which
  happens when it ends and no other window is waiting to be given out in that step. A window
  that ends in the same step as an earlier one, or that the loop at the end gives out, isn't
  checked. `for tumbling window $w as xs:integer in (1, 'a') start when true() return $w`
  closes the window `(1)` and the window `('a')` in the same step, and gives `1, "a"`
  instead of XPTY0004.
- **Confirmed:** on the Java reference build: that query gives `1 a`; with `('a', 1)` it
  gives XPTY0004 for the first window, as it should.
- **Port:** checks any window that hasn't been checked before giving it out
  (`WindowClausePull.ProcessWindow`), so the query gives XPTY0004.
- **Test:** `XQueryTests.EveryWindowIsCheckedAgainstTheWindowVariablesType`.
- **Reported to Saxonica:** no.

### 135. `DiagnosticClausePull.nextTuple` fails with no trace destination

- **Java:** `expr/flwor/DiagnosticClausePull.java`, `nextTuple`, lines 46-53 (and
  `DiagnosticClausePush.java`, `processTuple`, lines 38-45).
- **What goes wrong:** Saxon's `trace` clause passes `Controller.getTraceFunctionDestination()`
  to `Trace.traceItem` without testing it for null. Setting that destination to null is the way
  to turn tracing output off (`XQueryEvaluator.setTraceFunctionDestination(null)`), and
  `fn:trace` then writes nothing, but a `trace` clause whose expression gives any item fails
  with `NullPointerException`.
- **Confirmed:** on the Java reference build: with the destination set to null,
  `count(for $x in 1 to 3 trace $x return $x)` throws "Cannot invoke
  "net.sf.saxon.lib.Logger.info(String)" because "out" is null" from `Trace.traceItem`, through
  `DiagnosticClausePull.nextTuple`; `trace ()` gives 3.
- **Port:** `DiagnosticClausePull.NextTuple` writes nothing (and doesn't evaluate the expression)
  when there's no destination, so the query gives 3.
- **Test:** `PortGapTests.AFlworTraceClauseWithNoTraceDestinationWritesNothing`.
- **Reported to Saxonica:** no.

## `net.sf.saxon.expr` and `net.sf.saxon.expr.parser`: try/catch

### 71. `TryCatch`'s push elaborator can't catch an error after some output, in XQuery

- **Java:** `expr/TryCatch.java`, `TryCatchElaborator.elaborateForPush()`, lines 337-429.
- **What goes wrong:** the push evaluator writes the `try` expression's result straight to the
  output, through an `EventMonitor` unless XSLT's `rollback-output` is set (XQuery never sets
  it). When the error comes after some of the result has been written, it doesn't catch it but
  raises XSLT's `XTDE3530` ("The error could not be caught, because rollback-output=no was
  specified"). In XQuery there is no such option, and the specification says the `catch`
  clause's value is the result: a `try` inside an element constructor (which pushes its
  content) can fail where the same `try` on its own succeeds.
- **Confirmed:** on the Java reference build: `try { (1, error()) } catch * { 2 }` gives 2, but
  `serialize(<a>{try { (1, error()) } catch * { 2 }}</a>)` fails with XTDE3530.
- **Port:** XQuery's `try` (unlike XSLT's `xsl:try`, which keeps the Java's push evaluator)
  pushes through its pull evaluator, which evaluates the `try` expression eagerly and catches
  the error: `<a>2</a>`.
- **Test:** `XQueryTests.ATryCatchInsideAnElementConstructorCatchesAnErrorAfterSomeOutput`.
- **Reported to Saxonica:** no.

### 72. `XPathParser.resolveVariableReference` takes any variable called `code` for `$err:code` in a catch clause

- **Java:** `expr/parser/XPathParser.java`, `resolveVariableReference()`, lines 3533-3561.
- **What goes wrong:** inside a `catch` clause, a variable reference that isn't a range
  variable is compared with the error variables (`err:code`, `err:description`, `err:value`
  and the rest) by local name only. A reference to `$code`, `$value` or `$my:description`, in
  any namespace or none, is taken as the error variable, even when a global variable of that
  name is declared, and an undeclared `$code` isn't an error.
- **Confirmed:** on the Java reference build: `declare variable $code := 5; try { error() }
  catch * { $code }` gives `err:FOER0000` (not 5), and `try { error() } catch * { $code }`
  gives `err:FOER0000` (not XPST0008).
- **Port:** compares the whole name, so only the `err:` variables are error variables: 5, and
  XPST0008.
- **Test:** `XQueryTests.OnlyTheErrNamespaceVariablesAreErrorVariablesInACatchClause`.
- **Reported to Saxonica:** no.

### 115. `TryCatch`'s pull elaborator lets an error in a lazily evaluated variable escape the `try`

- **Java:** `expr/TryCatch.java`, `TryCatchElaborator.elaborateForPull()`, lines 433-494.
- **What goes wrong:** the `try` expression is evaluated with its `eagerly()` evaluator, "to
  flush any errors out", and the result is iterated after the `try`. But when the optimizer
  has lifted a constant out of a loop inside the `try` (`for $x in 1 to 3 return 1 div 0`
  becomes `let $v := 1 div 0 return for $x in 1 to 3 return $v`), the `let` must be evaluated
  lazily, and `LetExprElaborator.eagerly()` gives a lazy closure. The error is then raised
  when the result is read, outside the `try`, and isn't caught.
- **Confirmed:** on the Java reference build:
  `count(try { for $x in 1 to 3 return 1 div 0 } catch * { 'c' })` fails with FOAR0001
  ("During lazy evaluation of 1 div 0"), and gives 1 with loop lifting off (`-opt:-l`); the
  same for `string-join(try { for $x in 1 to 3 return string(1 div 0) } catch * { 'c' })`.
  XSLT is affected less, since `xsl:try` is usually pushed.
- **Port:** materializes the result inside the `try`, so the error is caught: 1 and `c`.
- **Test:** `XQueryTests.ATryCatchCatchesAnErrorInAVariableLiftedOutOfALoop`.
- **Reported to Saxonica:** no.

## `net.sf.saxon.expr.instruct`

### 69. `ProcessingInstruction`'s XQuery push elaborator drops the checked content

- **Java:** `expr/instruct/ProcessingInstruction.java`, `ProcessingInstructionElaborator.elaborateForPush()`,
  lines 297-322.
- **What goes wrong:** for XQuery, the elaborator calls `checkContentXQuery(content)`, which
  checks the content for `?>` and returns it without its leading whitespace, as the
  specification requires, but ignores the result and writes the unchecked content. A
  processing instruction made on its own (`processValue`, or the item elaborator) loses the
  whitespace; one pushed into an element keeps it.
- **Confirmed:** on the Java reference build:
  `string-length(processing-instruction pi {<x>  abc</x>/string()})` gives 3, but
  `string-length(<a>{processing-instruction pi {<x>  abc</x>/string()}}</a>/processing-instruction())`
  gives 5 and serializes as `<a><?pi   abc?></a>`. (A literal content is checked when the
  query is compiled, so it doesn't show the bug.)
- **Port:** writes the checked content, so both give 3.
- **Test:** `XQueryTests.AConstructedProcessingInstructionLosesItsLeadingWhitespaceInsideAnElement`.
- **Reported to Saxonica:** no.

### 70. `NamespaceConstructor`'s elaborators drop the checked prefix

- **Java:** `expr/instruct/NamespaceConstructor.java`, `NamespaceConstructorElaborator.elaborateForPush()`
  and `elaborateForItem()`, lines 245-325.
- **What goes wrong:** `checkPrefix` trims the prefix (the result of the name expression is
  cast to `xs:NCName`, which removes surrounding whitespace) and returns it, but the elaborators
  ignore the result and make the namespace node with the untrimmed prefix. `namespace {" p "}
  {"urn:p"}` makes a namespace node whose name is " p ", and an element with it serializes as
  `<a xmlns: p ="urn:p"/>`, which isn't well-formed.
- **Confirmed:** on the Java reference build: `serialize(<a>{namespace {<x> p </x>/string()}
  {"urn:p"}}</a>)` gives `<a xmlns: p ="urn:p"/>`, and `string-length(name(namespace {<x> p
  </x>/string()} {"urn:p"}))` gives 3.
- **Port:** makes the node with the checked prefix: `<a xmlns:p="urn:p"/>`, and a name of
  length 1.
- **Test:** `XQueryTests.AComputedNamespacePrefixHasItsWhitespaceRemoved`.
- **Reported to Saxonica:** no.

### 80. `ForEach.typeCheck` drops a `select` that always fails

- **Java:** `expr/instruct/ForEach.java`, `typeCheck()`, lines 313-316.
- **What goes wrong:** when the `select` expression's static item type is `ErrorType`, the
  instruction is replaced by an empty sequence. That is the type of an empty sequence, which is
  what the check is for, but also of an expression that can only raise an error: a call of
  `fn:error`, or the `ErrorExpression` the optimizer puts in place of one it has found will
  always fail (an `xsl:sort` with `data-type="date"`, say). The error is lost and the
  instruction quietly outputs nothing.
- **Confirmed:** on the Java reference build: `<xsl:for-each select="error(xs:QName('xs:E1'))">`
  gives an empty result and no error; so does a for-each with `<xsl:sort data-type="date"/>`
  (after warning SXWN9027 "Evaluation will always throw a dynamic error"), while the same sort
  with `data-type="{$d}"`, `$d` being "date", fails with XTDE0030.
- **Port:** drops the instruction only when the `select` is empty (its cardinality is empty
  too); otherwise the error is raised when it runs.
- **Test:** `XsltTests.AForEachWhoseSelectAlwaysFailsRaisesTheError` (and
  `XsltTests.AForEachOverNothingGivesNothing`).
- **Reported to Saxonica:** no.

## `net.sf.saxon.query`

### 64. `StaticQueryContext.declareGlobalVariable` gives a node value no static context

- **Java:** `query/StaticQueryContext.java`, `declareGlobalVariable()`, lines 889-909, and
  `query/QueryModule.java`, the main module's constructor, lines 123-127.
- **What goes wrong:** the variable's value becomes a `Literal` that has no retained static
  context and no parent. `GlobalVariable.compile` asks the literal for its item type, which
  for a value that isn't atomic or empty needs the configuration, from the retained static
  context, so compiling any query with that static context throws `NullPointerException`
  ("Internal error: expression document-node() has no retained static context"). Declaring a
  document as a variable, which is what the method is for, doesn't work.
- **Confirmed:** on the Java reference build: `declareGlobalVariable` of `$w` with a document
  node, then `compileQuery("$w/w/e/h + 1")`, throws from `QueryModule.fixupGlobalVariables`.
- **Port:** the main module gives each declared variable's value its retained static context
  (`QueryModule`'s constructor), and the query runs.
- **Test:** `XQueryTests.AGlobalVariableDeclaredWithANodeValueCanBeUsed`.
- **Reported to Saxonica:** no.

### 65. `XQueryParser.processPreamble` resolves a relative collation against a missing base URI

- **Java:** `query/XQueryParser.java`, `processPreamble()`, lines 878-897.
- **What goes wrong:** `declare default collation "foo"` resolves the relative name with
  `new URI(env.getStaticBaseURI())`, which throws `NullPointerException` when the query has no
  static base URI (the `URISyntaxException` it catches isn't thrown).
- **Confirmed:** on the Java reference build, with a `StaticQueryContext` that has no base URI:
  `declare default collation "foo"; 1` throws `NullPointerException`; with an absolute unknown
  name it gives XQST0038.
- **Port:** leaves the name unresolved when there's no base URI, so it isn't a recognized
  collation: XQST0038.
- **Test:** `XQueryTests.ARelativeDefaultCollationWithNoBaseUriIsNotRecognized`.
- **Reported to Saxonica:** no.

### 66. `XQueryParser.readCollationName` resolves a relative collation against a missing base URI

- **Java:** `query/XQueryParser.java`, `readCollationName()`, lines 2958-2975.
- **What goes wrong:** as in bug 65, `order by $x collation "foo"` resolves the relative name
  with `new URI(env.getStaticBaseURI())`, which throws `NullPointerException` when the query
  has no static base URI.
- **Confirmed:** on the Java reference build, with a `StaticQueryContext` that has no base URI:
  `for $x in (3, 1, 2) order by $x collation "foo" return $x` throws `NullPointerException`;
  with an absolute unknown name it gives XQST0076.
- **Port:** leaves the name unresolved when there's no base URI, so it is an unknown
  collation: XQST0076.
- **Test:** `XQueryTests.ARelativeOrderByCollationWithNoBaseUriIsUnknown`.
- **Reported to Saxonica:** no.

### 120. `XQueryParser.parseOptionDeclaration` makes a memo function it says it ignores

- **Java:** `query/XQueryParser.java`, `parseOptionDeclaration()`, lines 1973-1990, with
  `parseFunctionDeclaration()`, lines 1776-1784 and 1925, and `Configuration.newUserFunction`.
- **What goes wrong:** for `declare option saxon:memo-function "true"` the parser warns
  "saxon:memo-function option is ignored under Saxon-HE" (SXJX0001), but it sets
  `memoFunction = true` before checking the edition, so the next function declared is compiled
  as a `MemoFunction` (Saxon-HE's `Configuration.newUserFunction` makes one when asked). The
  `%saxon:memo-function` annotation, by contrast, checks the edition first and really is
  ignored. A memo function gives the same node back for the same arguments, so with
  `declare function local:f($x) { <a/> }`, `local:f(1) is local:f(1)` is true after the
  option and false after the annotation.
- **Confirmed:** on the Java reference build, by `net.sf.saxon.Query` on that query: the
  warning, then `true` (and `false` for a second function declared after the first, and for
  the annotation).
- **Port:** ignores the option, as its warning says (the result is `false`), and keeps the
  warning.
- **Test:** `XQueryTests.TheMemoFunctionOptionIsIgnoredAsItsWarningSays`.
- **Reported to Saxonica:** no.

## `net.sf.saxon.tree.linked`

The first four are in the methods that change a linked tree in place (`MutableNodeInfo`), which
Saxon-HE's own XPath, XQuery and XSLT don't call (XQuery Update is in Saxon-EE); the fifth is in
a class Saxon-HE doesn't use (`snapshot()` uses the tiny tree's monitor). They matter to code that
changes linked trees through the API.

### 74. `ElementImpl.delete` leaves the descendants' IDs in the ID index

- **Java:** `tree/linked/ElementImpl.java`, `delete()`, lines 426-444.
- **What goes wrong:** the loop over the deleted element and its descendants takes the
  attributes of `this` (the deleted element) out of the ID index once for each element in the
  subtree (and once more after the last), and never those of the descendants. After deleting
  `a` from `<r><a><b xml:id='x'/></a></r>`, `selectID("x")` still gives the deleted `b`.
- **Confirmed:** on the Java reference build: with the ID index built, deleting `a` leaves
  `selectID("x", false)` returning `b`, whose `isDeleted()` is true.
- **Port:** takes each element's own ID attributes out of the index: `selectID("x")` is null.
- **Test:** `LinkedTreeTests.ADeletedElementsDescendantIdsAreNoLongerFound`.
- **Reported to Saxonica:** no.

### 75. `ParentNodeImpl.replaceChildrenAt` keeps a replacement's old sibling position

- **Java:** `tree/linked/ParentNodeImpl.java`, `replaceChildrenAt()`, lines 522-545.
- **What goes wrong:** when the only child is replaced by a single node, the node becomes the
  child but its sibling position isn't set (every other path sets it, through
  `cleanUpChildren` or `setSiblingPosition(0)`). A linked-tree node from another tree keeps the
  position it had there, and navigation by position goes wrong: a node that was second among
  its siblings is its own previous sibling.
- **Confirmed:** on the Java reference build: replacing `a` in `<r><a/></r>` by `q` from
  `<s><p/><q/></s>` gives a child with sibling position 1 whose `getPreviousSibling()` is
  itself.
- **Port:** sets the position to 0: no siblings.
- **Test:** `LinkedTreeTests.AnOnlyChildReplacedByOneNodeGivesThatNodePositionZero`.
- **Reported to Saxonica:** no.

### 76. `ParentNodeImpl.convertForeignNode` numbers an inserted element as a tree of its own

- **Java:** `tree/linked/ParentNodeImpl.java`, `convertForeignNode()`, lines 478-507.
- **What goes wrong:** an element of another tree model (a tiny tree, say) inserted into a
  linked tree is copied with a new `LinkedTreeBuilder` that allocates sequence numbers, from 1,
  as for a tree of its own. In the linked tree those numbers belong to other elements: the
  copy's `generate-id()` is the same as the document element's (`d1e1`), and it compares as
  equal to that element and before its own preceding siblings. `DocumentImpl.newBuilder`, which
  makes the nodes XQuery Update inserts, turns sequence numbers off for this reason.
- **Confirmed:** on the Java reference build: inserting the tiny tree's `<g h='i'>j</g>` into
  `c` of a linked tree, the copy of `g` has the generated ID of the document element `r`, and
  `compareOrder` puts it equal to `r` and before `a`.
- **Port:** copies with sequence numbers off, like `newBuilder`: the copy's IDs are made from
  its position (`d1e4f0`), and document order comes from the tree's structure.
- **Test:** `LinkedTreeTests.AnElementCopiedInFromAnotherTreeModelHasItsOwnIdAndPlace`.
- **Reported to Saxonica:** no.

### 77. `DocumentImpl.registerID` starts an empty ID index

- **Java:** `tree/linked/DocumentImpl.java`, `registerID()`, lines 616-623.
- **What goes wrong:** the ID index is built when `selectID` is first called. `addAttribute`
  with the `IS_ID` property registers the new ID; if the index hasn't been built yet,
  `registerID` makes an empty one for it, and `selectID` then finds an index and never builds
  the real one: every ID already in the document is lost.
- **Confirmed:** on the Java reference build: adding an ID attribute `in` to `d` in a tree whose
  `a` has `xml:id="ia"`, before any `selectID`, then `selectID("ia")` is null (it gives `a`
  when the index was built first).
- **Port:** builds the whole index first when there is none.
- **Test:** `LinkedTreeTests.AddingAnIdBeforeTheIndexIsBuiltKeepsTheIdsAlreadyThere`.
- **Reported to Saxonica:** no.

### 78. `LinkedTreeBuilder.getCurrentLeafNode` is null while the tree is built

- **Java:** `tree/linked/LinkedTreeBuilder.java`, `getCurrentLeafNode()`, lines 345-347, and its
  callers in `tree/linked/LinkedBuilderMonitor.java`, lines 58-87.
- **What goes wrong:** it returns the open node's `getLastChild()`, but while a node is being
  built its children are in an array of 20 (or more) that is trimmed only when the node ends,
  and `getLastChild()` reads the array's last slot, which is empty. So `LinkedBuilderMonitor`,
  asked to mark the next text node, comment or processing instruction, marks null.
- **Confirmed:** on the Java reference build: `markNextNode(Type.TEXT)` then `characters("x")`
  through the monitor of a `LinkedTreeBuilder`, and `getMarkedNode()` is null (the same for a
  comment and a processing instruction; documents and elements are marked).
- **Port:** returns the child just added (the open node's child at its current count less one).
- **Test:** `LinkedTreeTests.TheBuilderMonitorMarksTextCommentsAndProcessingInstructions`.
- **Reported to Saxonica:** no.

## `net.sf.saxon.expr.accum`

### 83. `AccumulatorManager.getAccumulatorData` leaves its marker for a copied tiny tree

- **Java:** `expr/accum/AccumulatorManager.java`, `getAccumulatorData()`, lines 119-121.
- **What goes wrong:** before working out an accumulator's values for a tree, the method puts a
  marker in its index, so that an accumulator that needs its own value is caught (XTDE3400).
  Every branch replaces the marker with the values, except the one for a tiny tree that was
  copied with its accumulator values (`TinyTree.getCopiedFrom()` set): it returns a
  `PathMappedAccumulatorData` and leaves the marker. So the next request for that accumulator
  on that tree, from the next `accumulator-before()` call say, fails with "Accumulator n
  requires access to its own value". Saxon makes such a tree in `CopyOf` for
  `copy-accumulators="yes"` with validation (test case accumulators-070), which needs
  Saxon-EE; in Saxon-HE the branch is reached through the API.
- **Confirmed:** on the Java reference build: with an accumulator compiled from a stylesheet, a
  tiny tree copied from a source document with `setCopiedFrom(original)`, and two calls of
  `controller.getAccumulatorManager().getAccumulatorData(copy, acc, context)`, the first
  returns a `PathMappedAccumulatorData` and the second throws XTDE3400.
- **Port:** keeps the path-mapped data in the index, as the other branches do, and returns it
  again.
- **Test:** `AccumulatorTests.TheDataOfACopiedTreeIsKeptForTheNextCall`.
- **Reported to Saxonica:** no.

## `net.sf.saxon.style`

### 79. `XSLTemplate.prepareAttributes` shows 0.0 for an invalid priority

- **Java:** `style/XSLTemplate.java`, `prepareAttributes()`, lines 342-351.
- **What goes wrong:** when the `priority` attribute isn't a valid decimal, the XTSE0530 message
  is built from the `priority` field, which hasn't been set yet (it is parsed from the
  attribute on the next line), so it always says "Invalid numeric value for priority (0.0)"
  rather than showing the value that is wrong.
- **Confirmed:** on the Java reference build: `<xsl:template match="a" priority="x"/>` fails with
  "Invalid numeric value for priority (0.0)" (`XsltReference.expected.txt`).
- **Port:** shows the attribute's value: "Invalid numeric value for priority (x)".
- **Test:** `XsltTests.AnInvalidPriorityIsShownInTheError`, and `XsltReferenceTests`, which
  expects the attribute's value on that line.
- **Reported to Saxonica:** no.

### 81. `XSLPerformSort.validate` casts a whitespace text node to `StyleElement`

- **Java:** `style/XSLPerformSort.java`, `validate()`, lines 79-93.
- **What goes wrong:** when `xsl:perform-sort` has a `select` attribute, each child that isn't
  `xsl:sort`, `xsl:fallback` or significant text is cast to `StyleElement` to report XTSE1040.
  A whitespace-only text node, which `xml:space="preserve"` keeps (the comment above the test
  says so), falls through to that cast, so compiling the stylesheet fails with a
  `ClassCastException` instead of succeeding.
- **Confirmed:** on the Java reference build: `<xsl:perform-sort select="3,1,2"
  xml:space="preserve"> <xsl:sort select="."/> </xsl:perform-sort>` fails with
  "class net.sf.saxon.tree.linked.TextImpl cannot be cast to class net.sf.saxon.style.StyleElement"
  at `XSLPerformSort.java:92`.
- **Port:** skips whitespace text, as the comment intends, and sorts the sequence.
- **Test:** `XsltTests.PerformSortWithSelectAllowsPreservedWhitespace`.
- **Reported to Saxonica:** no.

### 82. `XSLCharacterMap.assemble` casts every child to `XSLOutputCharacter`

- **Java:** `style/XSLCharacterMap.java`, `assemble()`, lines 222-226.
- **What goes wrong:** the character maps are assembled while the stylesheet is preprocessed,
  before `validate()` checks that `xsl:output-character` is the only child. `assemble()`
  casts every child to `XSLOutputCharacter`, so any other child (an `xsl:sequence`, say) makes
  compiling fail with a `ClassCastException` instead of the static error XTSE0010.
- **Confirmed:** on the Java reference build: `<xsl:character-map name="c"><xsl:sequence
  select="1"/></xsl:character-map>` fails with "class net.sf.saxon.style.XSLSequence cannot be
  cast to class net.sf.saxon.style.XSLOutputCharacter" at `XSLCharacterMap.java:225`.
- **Port:** assembles only the `xsl:output-character` children, so validation reports XTSE0010
  ("Only xsl:output-character is allowed within xsl:character-map").
- **Test:** `XsltTests.ACharacterMapWithAnotherChildIsAStaticError`, and `XsltReferenceTests`,
  which expects XTSE0010 on that line.
- **Reported to Saxonica:** no.

### 84. `XSLMerge.validate` reports text in `xsl:merge` with the code XXXX

- **Java:** `style/XSLMerge.java`, `validate()`.
- **What goes wrong:** a text child of `xsl:merge` that isn't whitespace (kept, say, by
  `xml:space="preserve"`) is reported with `compileError("No character data is allowed within
  xsl:merge", "XXXX")`, a placeholder left in for the error code. The specification makes
  it XTSE0010, the code every other element's content check uses.
- **Confirmed:** on the Java reference build: `<xsl:merge xml:space="preserve">text<xsl:merge-source
  ...` fails with "XXXX No character data is allowed within xsl:merge"
  (`XsltReference.expected.txt`).
- **Port:** reports XTSE0010 with the same message.
- **Test:** `XsltTests.TextInAMergeIsXTSE0010`, and `XsltReferenceTests`, which expects
  XTSE0010 on that line.
- **Reported to Saxonica:** no.

### 85. `XSLAccept.validate` and `XSLExpose.validate` fail on `component="*"` with a name

- **Java:** `style/XSLAccept.java` and `style/XSLExpose.java`, `validate()`; the tests come from
  `style/XSLAcceptExpose.java`, `prepareAttributes()`.
- **What goes wrong:** `prepareAttributes` reports `component="*"` with a name that isn't a
  wildcard (XTSE3032 on `xsl:accept`, XTSE3022 on `xsl:expose`), and then keeps the name as a
  component test of kind -1. `validate` goes on to look the name up, finds no component of kind
  -1, and makes the message "No ... exists" from a `SymbolicName` of kind -1, whose `toString`
  calls `StandardNames.getLocalName(-1)`: an `ArrayIndexOutOfBoundsException`.
- **Confirmed:** on the Java reference build: `<xsl:accept component="*" names="l:v"
  visibility="private"/>` and `<xsl:expose component="*" names="l:v" visibility="private"/>`
  report the error and then fail with "Index -1 out of bounds for length 1023"
  (`XsltReference.expected.txt` has "!other" for both); so does W3C test `expose-914`.
- **Port:** skips a component test of kind -1 in `validate`, as its error is already reported.
- **Test:** `XsltTests.ComponentStarWithANameIsReportedWithoutFailing`,
  `XsltTests.AComponentStarAcceptWithANameIsReportedWithoutFailing`, and `XsltReferenceTests`,
  which expects XTSE3032 and XTSE3022 on those lines.
- **Reported to Saxonica:** no.

### 118. `StyleElement.getDefaultCollationName` ignores the compiler's default collation

- **Java:** `style/StyleElement.java`, `getDefaultCollationName()`, lines 1266-1279.
- **What goes wrong:** with no `default-collation` on the element or its ancestors, it returns
  the configuration's default collation. `XsltCompiler.declareDefaultCollation` stores its
  collation in the `CompilerInfo`, which nothing in the compiler reads (only
  `XsltCompiler.getDefaultCollation` gives it back), so a stylesheet compiled after
  `declareDefaultCollation(".../html-ascii-case-insensitive")` still compares `'A' = 'a'` as
  false, and `default-collation()` is the codepoint collation.
- **Confirmed:** on the Java reference build, by a program that declares the HTML ASCII
  case-insensitive collation on an `XsltCompiler` and runs `'A' = 'a', default-collation()`:
  `false http://www.w3.org/2005/xpath-functions/collation/codepoint`, while
  `getDefaultCollation()` gives the declared collation.
- **Port:** `StyleElement.DefaultCollationName` falls back to the compiler's default collation,
  then the configuration's; a `default-collation` attribute still wins.
- **Test:** `SaxonCsXsltTests.TheDefaultCollationCanBeNamed`.
- **Reported to Saxonica:** no.

## `net.sf.saxon.s9api`

### 86. `QName.fromClarkName` and `fromEQName` never find a missing local part

- **Java:** `s9api/QName.java`, `fromClarkName` and `fromEQName`, lines 182 and 215.
- **What goes wrong:** both test `closeBrace == expandedName.length()` to report a name with
  nothing after the `}`, but the brace is at most at `length() - 1`, so the test never
  succeeds: `fromClarkName("{u}")` and `fromEQName("Q{u}")` make a name whose local part is
  the empty string, which isn't a valid name.
- **Confirmed:** on the Java reference build: both give a name whose local part has length 0
  (`ApiReference.expected.txt`, `qname.clarkMissing` and `qname.eqMissing`).
- **Port:** tests for the brace at the last position, so both throw `ArgumentException`
  ("Missing local part in Clark name", "Missing local part in EQName").
- **Test:** `ApiTests.AClarkNameWithNoLocalPartIsAnError`, `ApiTests.AnEQNameWithNoLocalPartIsAnError`,
  and `ApiReferenceTests`.
- **Reported to Saxonica:** no.

### 87. `XdmAtomicValue.getLongValue`, `getDoubleValue` and `getDecimalValue` turn true into 0

- **Java:** `s9api/XdmAtomicValue.java`, lines 446, 473 and 498.
- **What goes wrong:** a boolean is converted with `getBooleanValue() ? 0L : 1L` (and `0.0 :
  1.0`, `ZERO : ONE`), the wrong way round: true gives 0 and false gives 1, where XPath's
  `number(true())` is 1 and the methods' documentation says the value is converted.
- **Confirmed:** on the Java reference build: `new XdmAtomicValue(true).getLongValue()` is 0,
  `getDoubleValue()` 0.0 and `getDecimalValue()` 0 (`ApiReference.expected.txt`).
- **Port:** gives 1 for true and 0 for false.
- **Test:** `ApiTests.TrueAsANumberIsOne`, and `ApiReferenceTests`.
- **Reported to Saxonica:** no.

### 88. `XdmStream.untilFirstInclusive` and `untilFirstExclusive` don't stop

- **Java:** `s9api/streams/XdmStream.java`, `untilFirstInclusive` and `untilFirstExclusive`,
  lines 928 and 946.
- **What goes wrong:** both `peek` at each item and call `base.close()` when the predicate
  matches, meaning the stream to end there; but closing a `java.util.stream.Stream` only runs
  its close handlers, and the pipeline goes on. So the "inclusive" stream gives every item, and
  the "exclusive" one every item that doesn't match, rather than the items up to the first
  match.
- **Confirmed:** on the Java reference build: over the descendants of
  `<a><b>t</b> <b y='2'>u</b><!--c--></a>`, stopping at the first `b`, the inclusive stream
  gives all seven nodes and the exclusive one five (`ApiReference.expected.txt`).
- **Port:** stops at the first match: the inclusive stream gives `a` and the first `b`, the
  exclusive one `a`.
- **Test:** `ApiTests.UntilFirstStopsAtTheFirstMatch`, and `ApiReferenceTests`.
- **Reported to Saxonica:** no.

### 89. `ItemTypeFactory.getItemType` tests a processing-instruction name the wrong way round

- **Java:** `s9api/ItemTypeFactory.java`, `getItemType(XdmNodeKind, QName)`, line 341.
- **What goes wrong:** it throws "The name of a processing instruction must not be in a
  namespace" when `name.getNamespaceUri().isEmpty()`, that is when the name is in no
  namespace; so every valid name is refused, and a name in a namespace is accepted.
- **Confirmed:** on the Java reference build: `getItemType(PROCESSING_INSTRUCTION, new
  QName("pi"))` throws, and `new QName("urn:x", "pi")` gives
  `processing-instruction(Q{urn:x}pi)` (`ApiReference.expected.txt`).
- **Port:** refuses a name in a namespace, and accepts one in no namespace.
- **Test:** `ApiTests.AProcessingInstructionNameMustBeInNoNamespace`, and `ApiReferenceTests`.
- **Reported to Saxonica:** no.

### 90. A collation declared with a plain `Comparator` fails when it needs keys

- **Java:** `java/JavaPlatform.java`, `getCollationKey(SimpleCollation, String)`, line 393,
  called by `expr/sort/SimpleCollation.getCollationKey`.
- **What goes wrong:** `Processor.declareCollation` accepts any `Comparator<? super String>`
  and wraps it in a `SimpleCollation`; when a key is needed (`distinct-values`, grouping,
  `collation-key`), the platform casts the comparator to `java.text.Collator`, so any other
  comparator fails with a `ClassCastException`.
- **Confirmed:** on the Java reference build: after `declareCollation("urn:ci",
  String.CASE_INSENSITIVE_ORDER)`, `count(distinct-values(('a', 'A'), 'urn:ci'))` fails with
  "class java.lang.String$CaseInsensitiveComparator cannot be cast to class java.text.Collator"
  (`ApiReference.expected.txt`).
- **Port:** a comparer can't give keys, so `SimpleCollation.GetCollationKey` throws an
  `XPathException` saying so (unless the comparer is itself a collation).
- **Test:** `ApiTests.AComparerCollationThatNeedsKeysIsReported`, and `ApiReferenceTests`.
- **Reported to Saxonica:** no.

### 91. `Processor.declareCollation` names the wrong collation

- **Java:** `s9api/Processor.java`, `declareCollation`, line 516.
- **What goes wrong:** refusing to redeclare the Unicode case-blind collation URI, the message
  says "Cannot redeclare the HTML5 case-blind collation URI", copied from the test before it.
- **Confirmed:** on the Java reference build (`ApiReference.expected.txt`, `coll.redeclare`).
- **Port:** says "Cannot redeclare the Unicode case-blind collation URI".
- **Test:** `ApiTests.RedeclaringTheUnicodeCaseBlindCollationNamesIt`, and `ApiReferenceTests`.
- **Reported to Saxonica:** no.

### 92. `XQueryEvaluator`, as a destination, notifies its destination twice

- **Java:** `s9api/XQueryEvaluator.java`, `getReceiver`, lines 715-725.
- **What goes wrong:** when the document sent to the evaluator is complete, the close action
  calls `run(destination)`, which already ends with `destination.closeAndNotify()`, and then
  calls `destination.closeAndNotify()` again; so the destination is closed twice and every
  listener registered with its `onClose` runs twice.
- **Confirmed:** on the Java reference build: a `RawDestination` with one `onClose` listener,
  set as the evaluator's destination, with a document parsed into the evaluator, has its
  listener run once more than the port's (`ApiReference.expected.txt`, `xq.asDest`).
- **Port:** closes and notifies the destination once, in `Run`.
- **Test:** `ApiReferenceTests`.
- **Reported to Saxonica:** no.

### 93. `XQueryCompiler.compile(File)` keeps the file's base URI after an error

- **Java:** `s9api/XQueryCompiler.java`, `compile(File)`, lines 689-701, and
  `compileLibrary(File)`, lines 597-606.
- **What goes wrong:** the method sets the static context's base URI to the file's URI,
  compiles, and puts the old base URI back only if compiling succeeds; when the query has a
  static error, the file's URI stays, and every later query compiled with the same compiler
  has it as its static base URI.
- **Confirmed:** on the Java reference build: after `compile(f)` of a file holding `1 +` fails,
  `getBaseURI()` gives the file's URI where it was null before (`ApiReference.expected.txt`,
  `xq.fileBase`).
- **Port:** restores the base URI whether or not the query compiles. (`compileLibrary` with a
  file isn't ported: separate compilation of libraries needs Saxon-EE.)
- **Test:** `ApiReferenceTests`.
- **Reported to Saxonica:** no.

## `fn:transform` (`net.sf.saxon.functions.TransformFn`)

### 94. `SequenceType.SINGLE_MAP` can have no item type

- **Java:** `value/SequenceType.java`, the field `SINGLE_MAP`, line 416, with
  `ma/map/MapType.java`, the field `ANY_MAP_TYPE`, line 32.
- **What goes wrong:** the two classes' static fields refer to each other. If `MapType` is
  initialized first, its `ANY_MAP_TYPE` initializer reads `SequenceType.ANY_SEQUENCE`, which
  initializes `SequenceType`, whose `SINGLE_MAP = one(MapType.ANY_MAP_TYPE)` then reads
  `ANY_MAP_TYPE` while it is still null. `SINGLE_MAP` is left with no item type, so checking a
  value against it (as `fn:transform` does for `stylesheet-params`, `serialization-params`,
  `requested-properties` and its other map-valued options) throws a `NullPointerException`.
  Which class is initialized first depends on what the program did before.
- **Confirmed:** on the Java reference build: after the s9api calls that make maps,
  `transform(map{'stylesheet-text': ..., 'stylesheet-params': map{}})` fails with "Cannot
  invoke ItemType.matches(Item) because this.primaryType is null" (`ApiReference.expected.txt`,
  `tr.mapOption`). `TransformReference.java` initializes `SequenceType` first to avoid it.
- **Port:** the port's sequence types are properties made when read, so there is no
  initialization cycle; the options are checked as the Java means to.
- **Test:** `ApiReferenceTests` (`tr.mapOption`).
- **Reported to Saxonica:** no.

### 95. `fn:transform` names the wrong property when refusing a product name

- **Java:** `functions/TransformFn.java`, `setRequestedProperties`, lines 249-253.
- **What goes wrong:** when the requested `xsl:product-name` isn't "SAXON", the error is
  raised with `unsuitable("vendor-url", val)`, copied from the case before, so the message says
  "No XSLT processor is available with xsl:vendor-url = OTHER".
- **Confirmed:** on the Java reference build (`TransformReference.expected.txt`,
  `tr.productName`).
- **Port:** names `xsl:product-name`.
- **Test:** `TransformReferenceTests`.
- **Reported to Saxonica:** no.

### 96. `supports-dynamic-evaluation` = false disables `xsl:evaluate` for the caller

- **Java:** `functions/TransformFn.java`, `setRequestedProperties`, lines 308-314.
- **What goes wrong:** the property is applied with
  `processor.setConfigurationProperty(Feature.DISABLE_XSL_EVALUATE, true)`, but the processor
  `fn:transform` makes is over the caller's own configuration. So `xsl:evaluate` stays disabled
  in that configuration: every stylesheet compiled after it, by later `fn:transform` calls or by
  the application, finds `xsl:evaluate` unavailable (XTDE3175).
- **Confirmed:** on the Java reference build: after one `fn:transform` call with the property,
  a second call, without it, whose stylesheet uses `xsl:evaluate`, fails with XTDE3175
  (`TransformReference.expected.txt`, `tr.evalOff` then `tr.evalAfter`).
- **Port:** disables `xsl:evaluate` only in the stylesheet that call compiles
  (`CompilerInfo.IsXslEvaluateDisabled`, new in the port).
- **Test:** `TransformReferenceTests`.
- **Reported to Saxonica:** no.

### 97. `fn:transform` with no stylesheet option gives an error with no code

- **Java:** `functions/TransformFn.java`, `exactlyOneOf`, lines 189-195.
- **What goes wrong:** when none of `stylesheet-location`, `stylesheet-node`,
  `stylesheet-text`, `package-name`, `package-node` or `package-location` is given, the
  `XPathException` is made without an error code; the specification's code for invalid options
  is FOXT0002, which the method's other error (two of them given) has.
- **Confirmed:** on the Java reference build (`TransformReference.expected.txt`,
  `tr.noStylesheet`).
- **Port:** raises FOXT0002.
- **Test:** `TransformReferenceTests`.
- **Reported to Saxonica:** no.

## Functions (`net.sf.saxon.functions.StreamAvailable`, `net.sf.saxon.ma.map.MapUntypedContains`)

### 98. `stream-available(())` fails with a `NullPointerException`

- **Java:** `functions/StreamAvailable.java`, `call`, line 58.
- **What goes wrong:** the function's signature (`XSLT30FunctionSet`) declares its argument
  `xs:string?`, but `call` reads it with `arguments[0].head().getStringValue()`, so an empty
  sequence throws a `NullPointerException` rather than giving an answer.
- **Confirmed:** on the Java reference build (`FunctionReference.expected.txt`, `sa.empty`).
- **Port:** returns false: there is no document to read.
- **Test:** `FunctionReferenceTests`.
- **Reported to Saxonica:** no.

### 99. `saxon:map-untyped-contains((), $key)` fails with a `NullPointerException`

- **Java:** `ma/map/MapUntypedContains.java`, `call`, lines 38 and 69.
- **What goes wrong:** the function's signature (`VendorFunctionSetHE`) allows any number of
  maps as the first argument, but `call` takes `arguments[0].head()` as the map and calls
  `map.get` on it, so an empty sequence throws a `NullPointerException`.
- **Confirmed:** on the Java reference build (`FunctionReference.expected.txt`, `muc.noMaps`).
- **Port:** returns false. With more than one map, it uses the first, as the Java does.
- **Test:** `FunctionReferenceTests`.
- **Reported to Saxonica:** no.

### 100. `saxon:map-untyped-contains` keeps the key types of the first map

- **Java:** `ma/map/MapUntypedContains.java`, the field `typesPresent` (line 34) and `call`,
  lines 41-46.
- **What goes wrong:** to match an untyped key, the function casts it to each type of key in
  the map. It finds those types once, the first time it is called with an untyped key, and
  keeps them in a field of the function, which the same call site uses for every later map.
  So in `for $m in (map{'a':1}, map{1:2}) return saxon:map-untyped-contains($m,
  xs:untypedAtomic('1'))`, the second map's integer key 1 is never tried, and the answer is
  false, false rather than false, true.
- **Confirmed:** on the Java reference build (`FunctionReference.expected.txt`, `muc.loop`).
- **Port:** finds the key types of each map it is given.
- **Test:** `FunctionReferenceTests`.
- **Reported to Saxonica:** no.

## Collections (`net.sf.saxon.resource`)

### 101. `UnknownResource.getItem` fails for a media type with no factory

- **Java:** `resource/UnknownResource.java`, `getItem`, lines 90-91.
- **What goes wrong:** a resource whose type the collection can't tell from its name is an
  `UnknownResource`, which guesses the media type from the first bytes
  (`URLConnection.guessContentTypeFromStream`) and asks the configuration for that type's
  factory. For a type with none, such as image/png, the factory is null and `delegee.makeResource`
  throws a `NullPointerException`, so `collection()` on a directory holding a PNG file named
  `x.foo` fails.
- **Confirmed:** on the Java reference build (`FunctionReference.expected.txt`,
  `coll.unknownType`).
- **Port:** reads the resource as binary (`xs:base64Binary`), as
  `AbstractResourceCollection.makeResource` does for a type with no factory.
- **Test:** `FunctionReferenceTests`.
- **Reported to Saxonica:** no.

### 102. `JarCollection.getResourceURIs` skips every other entry

- **Java:** `resource/JarCollection.java`, `getResourceURIs`, lines 125 and 147.
- **What goes wrong:** the loop reads the next entry in its condition
  (`while ((entry = zipInputStream.getNextEntry()) != null)`) and again at the end of its
  body, so the entry read at the end is never looked at. `uri-collection()` on a ZIP file of
  `a.xml`, `b.xml`, `t.txt`, `j.json`, `sub/`, `sub/s.xml` and `big.xml` gives `a.xml`,
  `t.txt` and `big.xml`, while `collection()` (which uses `JarIterator`) gives all six files.
- **Confirmed:** on the Java reference build (`FunctionReference.expected.txt`,
  `coll.zipUris`, `coll.zipUrisSelect` and `coll.zipDescriptorUris`).
- **Port:** reads every entry, so `uri-collection()` names the same resources as
  `collection()` reads.
- **Test:** `FunctionReferenceTests`.
- **Reported to Saxonica:** no.

### 103. `StandardCollectionFinder` lets an `IllegalArgumentException` escape

- **Java:** `resource/StandardCollectionFinder.java`, `findCollection`, line 93.
- **What goes wrong:** for a `file:` URI, the finder calls `new File(resolvedURI)`, which
  throws an `IllegalArgumentException` for a URI with an authority (`file://host/x`), a
  fragment, or no hierarchical path (`file:x`). Nothing catches it, so `collection()` fails
  with a Java exception rather than an XPath error that `try`/`catch` could handle.
- **Confirmed:** on the Java reference build (`FunctionReference.expected.txt`,
  `coll.fileAuthority`, `coll.fileOpaque` and `coll.fileFragment`).
- **Port:** raises FODC0002 (the resource can't be retrieved), with the same message.
- **Test:** `FunctionReferenceTests`.
- **Reported to Saxonica:** no.

## The configuration and the command line (`net.sf.saxon`)

### 104. `Configuration.getFeature` says attribute defaults aren't expanded

- **Java:** `Configuration.java`, `getFeature`, lines 4918-4920 (and `booleanFeatures`, line
  4844).
- **What goes wrong:** `EXPAND_ATTRIBUTE_DEFAULTS` is in `booleanFeatures`, so `getFeature`
  answers it from `enabledProperties`, which only holds the boolean features without a setter
  of their own. Setting it goes to `setExpandAttributeDefaults` (the default parse options), so
  it is never in `enabledProperties`, and `getConfigurationProperty(Feature.EXPAND_ATTRIBUTE_DEFAULTS)`
  is false whatever its value, while a document's attribute defaults are expanded (the default).
  The `case FeatureCode.EXPAND_ATTRIBUTE_DEFAULTS` later in `getFeature`, which would give
  `isExpandAttributeDefaults()`, is never reached.
- **Confirmed:** on the Java reference build: after `new Processor(false)`, the property is
  false and a DTD's default attribute is still added (`FeatureReference.expected.txt`,
  `expand.get`).
- **Port:** gives `ExpandAttributeDefaults`: true unless set false.
- **Test:** `FeatureReferenceTests` (`expand.get`).
- **Reported to Saxonica:** no.

### 105. `Transform` reports its own exit as a fatal error

- **Java:** `Transform.java`, `doTransform`, lines 976-980.
- **What goes wrong:** `quit` ends the command by throwing `CommandExitException`, a
  `RuntimeException`. Inside `doTransform`'s main `try`, the last handler, `catch (Exception
  err2)`, catches it as an unexpected error: it prints the stack trace and calls `quit` again
  with "Fatal error during transformation: net.sf.saxon.CommandExitException: ...". So
  `-s:dir` without `-o`, a missing stylesheet file or a bad `!indent=perhaps` prints its
  message, a Java stack trace, and the message again. (The exit code is still 2.)
  `Query.doQuery` rethrows `CommandExitException` before its `catch (Exception)`.
- **Confirmed:** on the Java reference build, by the command-line reference tool
  (`CommandLineReference.expected.txt`: `t.saxonSer`, `t.badSer`, `t.missingStylesheet`,
  `t.dir`, `t.dirToFile`).
- **Port:** rethrows `CommandExitException`, as `Query` does, so the message is printed once.
- **Test:** `CommandLineReferenceTests`.
- **Reported to Saxonica:** no.

### 142. `Configuration.getConfigurationProperty` fails for an initial template or mode that isn't set

- **Java:** `Configuration.java`, `getConfigurationProperty`, lines 5153-5157.
- **What goes wrong:** `XSLT_INITIAL_MODE` and `XSLT_INITIAL_TEMPLATE` give
  `getDefaultInitialMode().getClarkName()` and `getDefaultInitialTemplate().getClarkName()`,
  which are null until set, so asking a new configuration for either fails with
  `NullPointerException`.
- **Confirmed:** on the Java reference build, by `ConfigurationReaderReference.java` (every
  configuration that doesn't set them).
- **Port:** gives null (it already did; this records it).
- **Test:** `ConfigurationReaderReferenceTests.ItReadsConfigurationFilesAsTheJavaDoes`.
- **Reported to Saxonica:** no.

## Explain (`net.sf.saxon.trace.ExpressionPresenter` and the `export` methods)

### 143. `ExpressionPresenter.jsUnescape` can't read a `\u` escape

- **Java:** `trace/ExpressionPresenter.java`, `jsUnescape`, lines 684-688.
- **What goes wrong:** at `case 'u'` the index is on the `u`, so `in.substring(i, i + 4)` is
  `u` and three hexadecimal digits, which `Integer.parseInt` rejects with
  `NumberFormatException`; had it parsed, `sb.append(int)` would have appended the number's
  decimal digits rather than the character. `jsEscape` writes `\u` for control characters and
  everything from U+D800 up, so any such character in a string that a SEF file stores escaped
  (`PackageLoaderHE` reads serialization parameters this way) can't be read back.
- **Confirmed:** on the Java reference build: `jsUnescape(jsEscape("A\u0001B"))` fails with
  `NumberFormatException: For input string: "u000"`.
- **Port:** reads the four hexadecimal digits after the `u` as a UTF-16 code unit.
- **Test:** `ExpressionPresenterTests.JsUnescapeReadsWhatJsEscapeWrites`.
- **Reported to Saxonica:** no.

### 144. `ErrorExpression.export` writes `isTypeErr` the wrong way round

- **Java:** `expr/ErrorExpression.java`, `export`, line 258; read by
  `trans/PackageLoaderHE.java`, line 2464.
- **What goes wrong:** `export` writes `isTypeErr="0"` when the error is a type error and `"1"`
  when it isn't, while `PackageLoaderHE` takes `"1"` to mean a type error. A deferred error in an
  exported package therefore comes back as a type error when it wasn't one (and the reverse),
  which changes how `try`/`catch` and error reporting treat it.
- **Confirmed:** on the Java reference build, by `ExplainReference.java`: the explain of
  `xs:integer("x")` in a branch that isn't taken shows `code="FORG0001" isTypeErr="1"`.
- **Port:** writes `"1"` for a type error, as the loader reads it.
- **Test:** `ExplainReferenceTests.ExplainMatchesTheJava` (which puts the Java's value back
  before comparing) and `ExpressionPresenterTests.AnErrorExpressionSaysWhetherItIsATypeError`.
- **Reported to Saxonica:** no.

### 145. `EvaluateInstr.copy` drops the default XPath namespace

- **Java:** `expr/instruct/EvaluateInstr.java`, `copy`, lines 218-234.
- **What goes wrong:** the copy is given everything but `defaultXPathNamespace`, which
  `XSLEvaluate.compile` sets. The compiler copies the instruction on the way, so `export` never
  has one to write, and the `dxns` attribute never appears in the explain or the export of
  `xsl:evaluate`. (Evaluation doesn't use the field: the namespace context gives the default.)
- **Confirmed:** on the Java reference build, by `ExplainReference.java`: the `xsl:evaluate`
  in `attribute-sets.xsl` explains as `<evaluate>`.
- **Port:** copies it, so the explain shows `dxns=""`.
- **Test:** `ExplainReferenceTests.ExplainMatchesTheJava` (which takes `dxns` out before
  comparing).
- **Reported to Saxonica:** no.

### 146. `Query`'s `-explain` compares a processor with a string

- **Java:** `Query.java`, `doQuery`, line 429.
- **What goes wrong:** `processor.equals(processor.getSaxonEdition())` compares the `Processor`
  with the string `"HE"`, `"PE"` or `"EE"`, so it is never true, and `-explain` on a query never
  sets `saxon:indent-spaces` to 2. `Transform` asks whether the configuration is licensed for
  Saxon-PE, which is what this presumably meant.
- **Confirmed:** by reading: `Processor` doesn't override `equals`.
- **Port:** never sets it either; in Saxon-HE the intended test would be false too, so the
  output is the same.
- **Test:** `CommandLineReferenceTests.CommandsDoAsTheJavaDoes` (`q.explain`).
- **Reported to Saxonica:** no.

## Loading exported packages (`net.sf.saxon.trans.PackageLoaderHE`)

### 147. The loader asks for a Saxon-PE license for Saxon-HE's own vendor functions

- **Java:** `trans/PackageLoaderHE.java`, the `ifCall` loader, lines 2817-2823.
- **What goes wrong:** a call on a function in the `saxon:` namespace is loaded as
  `saxon:apply` or else fails with `needsPELicense("Saxon extension functions")`. Saxon-HE has
  vendor functions of its own (`VendorFunctionSetHE`), and its compiler makes calls on them: the
  variables of `xsl:catch` (`$err:description`, `$err:value` and the rest) become calls on
  `saxon:dynamic-error-info`. A package that Saxon-HE compiled and exported itself can't be loaded
  by Saxon-HE.
- **Confirmed:** on the Java reference build, by `SefReference.java`: `instructions.sef`, which
  has an `xsl:catch` using `$err:description`, fails to load with "LicenseException Requested
  feature (Saxon extension functions) requires Saxon-PE" (`SefReference.expected.txt`).
- **Port:** a function that `VendorFunctionSetHE` has is made from it; any other `saxon:`
  function still needs Saxon-PE.
- **Test:** `SefReferenceTests.LoadsAndRunsSefFilesAsTheJavaDoes` (`instructions`, whose answer
  is in `SefReference.differences.txt`).
- **Reported to Saxonica:** no.

### 148. The loader asks for a Saxon-PE license for function references

- **Java:** `trans/PackageLoaderHE.java`, the `fnRef` loader, line 2609.
- **What goes wrong:** every function reference (a named function reference such as `count#1`,
  or the function of a partial application) begins with `needsPELicense("higher order
  functions")`. Higher-order functions have been in Saxon-HE since 10, and its compiler exports
  them, so a package that uses one can't be loaded.
- **Confirmed:** on the Java reference build, by `SefReference.java`: `maps-arrays.sef` fails to
  load with "LicenseException Requested feature (higher order functions) requires Saxon-PE"
  (`SefReference.expected.txt`).
- **Port:** doesn't ask.
- **Test:** `SefReferenceTests.LoadsAndRunsSefFilesAsTheJavaDoes` (`maps-arrays`).
- **Reported to Saxonica:** no.

### 149. The loader ignores a function call's `tailCall` attribute

- **Java:** `trans/PackageLoaderHE.java`, the `ufCall` loader, lines 3600-3619.
- **What goes wrong:** `UserFunctionCall.export` writes `tailCall="self"` or `"foreign"` for a
  call in a tail position, which the optimizer found; the loader doesn't read it, so every loaded
  call is an ordinary one and the function's tail recursion uses the stack. A function that
  recurses deeply in a tail call, which runs from the source stylesheet, fails when loaded.
- **Confirmed:** on the Java reference build, by `SefReference.java`: `functions-keys.sef`, where
  `f:tail(100000, 0)` recurses 100,000 times in a tail call, fails with SXLM0001 "Too many
  nested function calls", and its source stylesheet gives the sum (`SefReference.expected.txt`).
- **Port:** reads the attribute (`UserFunctionCall.TailCallKind`), so the call is a tail call
  again.
- **Test:** `SefReferenceTests.LoadsAndRunsSefFilesAsTheJavaDoes` (`functions-keys`).
- **Reported to Saxonica:** no.

### 150. A loaded curried function has no map of its placeholders

- **Java:** `trans/PackageLoaderHE.java`, the `curriedFunc` loader, line 2288.
- **What goes wrong:** the function value of a partial application (`CurriedFunction`, exported
  as `curriedFunc`) is made with `new CurriedFunction(targetFn, argValues, null)`, marked
  "TODO: FIXME". Its `unboundArgumentMap` is null, so asking for its arity or type, or calling
  it, throws a `NullPointerException`.
- **Confirmed:** on the Java reference build, by a throwaway program that loaded
  `<curriedFunc><map><str val='k'/><str val='v'/></map><args><x/></args></curriedFunc>` with
  `PackageLoaderHE.loadExpression` and asked for its arity: "Cannot read the array length because
  \"this.unboundArgumentMap\" is null" in `CurriedFunction.getArity`.
- **Port:** maps the placeholders (the arguments exported as `x`), in order.
- **Test:** `SefLoadingTests.ACurriedFunctionValueLoadsAndCanBeCalled`.
- **Reported to Saxonica:** no.

## The push API (`net.sf.saxon.event.RegularSequenceChecker`)

### 106. `RegularSequenceChecker` fails with a NullPointerException after `close`

- **Java:** `event/RegularSequenceChecker.java`, `transition`, lines 122-130.
- **What goes wrong:** the state machine has no edges out of `FINAL` (line 119 removed the
  last one), so `machine.get(state)` is null there; `transition` only asserts it isn't, then
  calls `map.containsKey`. With assertions off, as they normally are, any event after `close`
  throws a `NullPointerException` ("Cannot invoke \"java.util.Map.containsKey(Object)\" because
  \"map\" is null") in place of the checker's own `IllegalStateException`. The push API meets it
  when a second document is started after the first is closed: `PushToReceiver.document` opens
  the pipeline again.
- **Confirmed:** on the Java reference build, by the push reference tool
  (`PushReference.expected.txt`: `twoDocs`).
- **Port:** a state with no edges is treated as having none for that event, so it throws
  `InvalidOperationException` "Event OPEN is not permitted in state FINAL".
- **Test:** `PushReferenceTests.PushBuildsWhatTheJavaBuilds`.
## External objects (`net.sf.saxon.type.Subsumption`)

### 107. `Subsumption.relationship` fails on the type of all external objects

- **Java:** `type/Subsumption.java`, `relationship`, line 110, and `relationshipFromExternal`,
  lines 394-413.
- **What goes wrong:** the switch on the first type's genre casts any `EXTERNAL` type to
  `ExternalObjectType`. The type of all external objects, `AnyExternalObjectType.THE_INSTANCE`,
  has that genre but is only an `AnyExternalObjectType` (`ExternalObjectType` is its
  subclass), so the cast throws a `ClassCastException`. `ItemTypeFactory.getItemType` gives
  that type for an external object, so for example
  `itf.getExternalObjectType(Thing.class).subsumes(itf.getItemType(new XdmExternalObject(x)))`
  fails. (`relationshipFromExternal`'s last case, for an `ExternalObjectType` that isn't a
  `JavaExternalObjectType`, gives the right answer for it.)
- **Confirmed:** on the Java reference build, by the external objects reference tool
  (`ExternalReference.expected.txt`: `api.thingSubsumesAny`).
- **Port:** `RelationshipFromExternal` takes any `AnyExternalObjectType`, so the answer is
  "subsumes" (the type of all external objects subsumes each .NET type's), and `Subsumes` above
  is false.
- **Test:** `ExternalReferenceTests.ExternalObjectsBehaveAsInTheJava`.
- **Reported to Saxonica:** no.

## Trace listeners (`net.sf.saxon.trace`)

### 108. `TraceEventMulticaster.endRuleSearch` doesn't override the listener's method

- **Java:** `trace/TraceEventMulticaster.java`, `endRuleSearch`, lines 140-143.
- **What goes wrong:** `TraceListener.endRuleSearch(Object, Mode, Item)` is a default method
  that does nothing; the multicaster declares `endRuleSearch(Object, SimpleMode, Item)`, which
  overloads it rather than overriding it. `Mode.applyTemplates` calls the listener through
  `TraceListener`, so when there are two listeners (the multicaster), the default runs and
  neither listener hears the end of the rule search, though both heard its start.
- **Confirmed:** on the Java reference build, by a program that adds two listeners counting
  `endRuleSearch` with `TraceEventMulticaster.add` and calls `endRuleSearch` on the result
  with a `SimpleMode`: both counts stay 0.
- **Port:** `TraceEventMulticaster.EndRuleSearch` implements the listener's method, so it
  forwards the event to both.
- **Test:** `TraceTests.AMulticasterForwardsTheEndOfARuleSearch`.
- **Reported to Saxonica:** no.

### 109. `TraceCodeInjector.injectClause` wraps a clause's tuple expression

- **Java:** `trace/TraceCodeInjector.java`, `injectClause`, lines 87-95.
- **What goes wrong:** it injects code into every operand of a FLWOR clause, where
  `ExpressionTool.injectCode` skips operands whose role constrains their class. The tuple
  expression of `order by` and `group by` must stay a `TupleExpression`
  (`OperandRole.FLWOR_TUPLE_CONSTRAINED`), so an injector that wraps every expression, as
  `XQueryCoverageCodeInjector` (`-TC`) does, makes `Operand.setChildExpression` throw an
  `AssertionError`, and the query isn't run.
- **Confirmed:** on the Java reference build, by the trace reference answers
  (`TraceReference.expected.txt`: `q.cover`, a query with `order by` run with `-TC`).
- **Port:** operands of a constrained class are left alone, as `ExpressionTool.InjectCode`
  leaves them.
- **Test:** `TraceTests.CoverageOfAQueryWithOrderByOrGroupBy`, and `q.cover` in
  `TraceReferenceTests.TraceListenersDoAsTheJavaDoes`.
- **Reported to Saxonica:** no.

### 110. `XQueryCoverageCodeInjector` wraps the step of a simple step

- **Java:** `trace/XQueryCoverageCodeInjector.java`, `isApplicable`, lines 24-30.
- **What goes wrong:** a query's code is injected after it is optimized
  (`Configuration.makeXQueryExpression`), and the coverage injector wraps every expression,
  including the step of a `SimpleStepExpression`, which its elaborator casts to
  `AxisExpression`. So `-TC` on any query with a path such as `count(//item)` fails with a
  `ClassCastException` when the query runs, and the coverage report counts nothing.
- **Confirmed:** on the Java reference build, by running `net.sf.saxon.Query -TC` on
  `count(//item)` and on a FLWOR expression over `//item`: both fail with
  "class net.sf.saxon.expr.instruct.TraceExpression cannot be cast to class
  net.sf.saxon.expr.AxisExpression".
- **Port:** the coverage injector doesn't wrap the step of a `SimpleStepExpression` (it still
  records its trace points).
- **Test:** `TraceTests.CoverageOfAQueryWithOrderByOrGroupBy` (its `for` runs through a simple
  step), and `q.cover` in `TraceReferenceTests.TraceListenersDoAsTheJavaDoes`.
- **Reported to Saxonica:** no.

## Memo functions (`net.sf.saxon.expr.instruct.MemoFunction`)

### 111. `MemoFunctionCache.sameValue` stops at the first node of an argument

- **Java:** `expr/instruct/MemoFunction.java`, `MemoFunctionCache.sameValue`, lines 205-249.
- **What goes wrong:** the loop over the items of an argument returns the answer for the first
  node that isn't the very same Java object as the cached item (`return
  surrogate.getObject().apply(n0)`, `return n0.isSameNodeInfo(n1)`), where it should go on to
  the next item when the nodes match. A path makes new node objects each time, so for
  `f:names(($d/a, $d/b, $d/c))` and then `f:names(($d/a, $d/c, $d/b))` (the same hash code,
  as the hash is an exclusive or of the items') the second call finds the first's entry,
  matches on `a` and returns "a,b,c" rather than "a,c,b".
- **Confirmed:** on the Java reference build, with an `xsl:function cache="yes"` that joins
  the names of its argument nodes: both calls give "a,b,c", for a source document's nodes
  (kept as nodes in the cache) and for a temporary tree's (kept as surrogates).
- **Port:** compares every item of the argument, and returns false only when one differs.
- **Test:** `XsltTests.AMemoFunctionComparesEveryNodeOfAnArgument`.
- **Reported to Saxonica:** no.

## `net.sf.saxon.event`

### 112. `PIGrabber` accepts misspelt stylesheet types

- **Java:** `event/PIGrabber.java`, `processingInstruction`, lines 137-138.
- **What goes wrong:** an `xml-stylesheet` processing instruction is taken as naming a
  stylesheet when its `type` is `text/xml`, `application/xml`, `text/xsl`, `applicaton/xsl` or
  `application/xml+xslt`. The last two are misspellings of `application/xsl` and of
  `application/xslt+xml` (the media type XSLT registers), so
  `<?xml-stylesheet type="application/xslt+xml" href="s.xsl"?>` isn't found
  ("No matching <?xml-stylesheet?> processing instruction found"), while
  `type="applicaton/xsl"` is.
- **Confirmed:** on the Java reference build, by `XsltCompiler.getAssociatedStylesheet` on a
  document with each type, and by `net.sf.saxon.Transform -a` on a document whose instruction
  has type `application/xslt+xml`.
- **Port:** accepts `text/xml`, `application/xml`, `text/xsl`, `application/xsl` and
  `application/xslt+xml`.
- **Test:** `AssociatedStylesheetTests.TheRegisteredXsltTypeIsAccepted` and
  `AssociatedStylesheetTests.TheMisspeltTypesAreNot`.
- **Reported to Saxonica:** no.

### 116. `ReceivingContentHandler` fails on NOTATION attributes when keeping DTD types

- **Java:** `event/ReceivingContentHandler.java`, `makeAttributeMap`, lines 489-500.
- **What goes wrong:** with `Feature.RETAIN_DTD_ATTRIBUTE_TYPES` on, the type the SAX parser
  reports for each attribute is mapped to a schema type by a `switch` over CDATA, ID, IDREF,
  IDREFS, NMTOKEN, NMTOKENS, ENTITY and ENTITIES, whose `default` throws. SAX also reports
  `NOTATION` (for `<!ATTLIST r f NOTATION (gif) #IMPLIED>`), so a valid document with a
  NOTATION attribute can't be parsed at all: `IllegalStateException: Unexpected value:
  NOTATION`.
- **Confirmed:** on the Java reference build, by a `Processor` with the feature on building
  such a document (the same document without the attribute builds, with its ID and IDREFS
  types).
- **Port:** gives a NOTATION attribute no type (untyped atomic), as for CDATA.
- **Test:** `TinyTreeTests.DtdAttributeTypesCanBeKept`.
- **Reported to Saxonica:** no.

## List and union types (`net.sf.saxon.expr`, `net.sf.saxon.type`)

### 113. `ListCastableFunction.call` takes a node for an atomic value

- **Java:** `expr/ListCastableFunction.java`, `call`, lines 71-90.
- **What goes wrong:** the function's argument type is `item()*`, so its argument isn't
  atomized, but `call` casts the first item to `AtomicValue`. So a node operand, as in
  `<a> x y</a> castable as xs:NMTOKENS`, fails with a `ClassCastException` (the query isn't
  run) where the answer is true. `UnionCastableFunction`, the same function for union types,
  atomizes the argument itself.
- **Confirmed:** on the Java reference build, by running `net.sf.saxon.Query` on
  `<a> x y</a> castable as xs:NMTOKENS`: "class net.sf.saxon.tree.tiny.TinyElementImpl cannot
  be cast to class net.sf.saxon.value.AtomicValue".
- **Port:** `ListCastableFunction.Call` atomizes its argument as `UnionCastableFunction` does:
  more than one value gives false, and an item that can't be atomized raises XPTY0004.
- **Test:** `XPathTests.CastableToAListTypeAtomizesNodes`.
- **Reported to Saxonica:** no.

### 114. `NumericType.getEQName` writes a parenthesis for a brace

- **Java:** `type/NumericType.java`, `getEQName`, line 445.
- **What goes wrong:** it returns `"Q(" + NamespaceConstant.SCHEMA + "}numeric"`, so the
  EQName of `xs:numeric` is `Q(http://www.w3.org/2001/XMLSchema}numeric`, which isn't an
  EQName.
- **Confirmed:** on the Java reference build, by a program that prints
  `NumericType.getInstance().getEQName()`.
- **Port:** `NumericType.EQName` is `Q{http://www.w3.org/2001/XMLSchema}numeric`.
- **Test:** `XPathTests.TheEQNameOfXsNumericHasABrace`.
- **Reported to Saxonica:** no.

## `net.sf.saxon.dom`

### 119. `DocumentWrapper.getUnparsedEntityNames` gives null names

- **Java:** `dom/DocumentWrapper.java`, `getUnparsedEntityNames`, lines 156-190.
- **What goes wrong:** each unparsed entity's name is taken from `Entity.getLocalName()`, but
  the DOM gives a local name only to elements and attributes made with DOM level 2 methods; for
  an entity it is null. So a wrapped DOM whose DTD declares
  `<!ENTITY pic SYSTEM 'pic.gif' NDATA gif>` lists one unparsed entity, named null, instead of
  `pic`. (`getUnparsedEntity("pic")` finds it, by `getNamedItem`.)
- **Confirmed:** on the Java reference build, by wrapping such a document, parsed by the JDK's
  namespace-aware `DocumentBuilder`, in a `DocumentWrapper`: `getUnparsedEntityNames()` gives
  `null`, and `getUnparsedEntity("pic")` gives `http://example.com/pic.gif`.
- **Port:** gives the entity's name (`XmlEntity.Name`).
- **Test:** `SaxonCsWrapTests.UnparsedEntitiesOfDomsAreNamed`.
- **Reported to Saxonica:** no.

## Gizmo (`net.sf.saxon.Gizmo`, `net.sf.saxon.gizmo`)

### 152. `DefaultTalker()` drops the talker it makes

- **Java:** `gizmo/DefaultTalker.java`, `DefaultTalker()`, lines 20-22.
- **What goes wrong:** the no-argument constructor says `new DefaultTalker(System.in, System.out);`
  where it means `this(System.in, System.out);`, so the new object is thrown away and this one's
  `in` and `output` stay null. The first `exchange` fails with a `NullPointerException` ("Cannot
  invoke \"java.io.PrintStream.println(String)\" because \"this.output\" is null"). Gizmo
  falls back to this talker when JLine can't be loaded, so Gizmo can't be used at all then.
- **Confirmed:** on the Java reference build, by a throwaway program that called
  `new DefaultTalker().exchange("Question?")`.
- **Port:** the constructor chains to `DefaultTalker(Console.In, Console.Out)`.
- **Test:** `GizmoTests.TheDefaultTalkerTalksOnTheConsole`.
- **Reported to Saxonica:** no.

### 153. Gizmo names an unknown command `" + cmd + "`

- **Java:** `Gizmo.java`, `executeCommands()` line 378 and `executeTestCommand()` line 305.
- **What goes wrong:** the message is written as one string literal,
  `"\"Unknown command \" + cmd + \""`, so a script with an unknown command `frob` reports
  `no_error_code: "Unknown command " + cmd + "` and never says which command it was. (The
  interactive message, line 375, is right.)
- **Confirmed:** on the Java reference build, by running `Gizmo -q:script` with a script whose
  second line is `frob`.
- **Port:** the message is `Unknown command frob`.
- **Test:** `GizmoTests.AnUnknownCommandInAScriptIsNamedAndEndsGizmo`.
- **Reported to Saxonica:** no.

### 154. `Gizmo.replace` can't replace an attribute

- **Java:** `Gizmo.java`, `replace()`, lines 687-698.
- **What goes wrong:** for an attribute it calls `target.getParent()` after
  `removeAttribute(target)`, when the attribute no longer has a parent, so `replace //@a with
  attribute{'b'}{1}` fails with a `NullPointerException` at line 693. Without that, the case has
  no `break`, so it would go on to the namespace case and fail with "Cannot replace a namespace
  node".
- **Confirmed:** on the Java reference build, by running `Gizmo -q:script` on a document with an
  attribute and a script that replaces it.
- **Port:** takes the parent before removing the attribute, adds the new one to it, and breaks.
- **Test:** `GizmoTests.AnAttributeCanBeReplaced`.
- **Reported to Saxonica:** no.

### 155. The no-argument `Gizmo()` always fails in Saxon-HE

- **Java:** `Gizmo.java`, `Gizmo()`, lines 245-251.
- **What goes wrong:** it sets `ALLOW_SYNTAX_EXTENSIONS` (XPath 4.0) unconditionally, which a
  Saxon-HE configuration refuses with `LicenseException` "Requested feature (XQuery 4.0) requires
  Saxon-PE". The main constructor, `Gizmo(String[])`, first checks
  `isLicensedFeature(ENTERPRISE_XQUERY)`; this one, meant for tests, doesn't, so it can't be used
  in Saxon-HE.
- **Confirmed:** on the Java reference build, by a throwaway program that called `new Gizmo()`.
- **Port:** makes the same check as the main constructor, so Saxon-HE gets XPath 3.1.
- **Test:** `GizmoTests.ACalledScriptRunsItsCommands` (and the other tests that start from a
  document).
- **Reported to Saxonica:** no.

## The tiny tree (`net.sf.saxon.tree.tiny.TinyTree`)

### 156. `TinyTree.addNode` lets the depth of a node wrap round at 32,767

- **Java:** `tree/tiny/TinyTree.java`, `addNode()`, line 367 (`depth` is a `short[]`, line 81).
- **What goes wrong:** `this.depth[numberOfNodes] = (short) depth;` narrows the depth without
  a check, so a node more than 32,767 levels down gets a negative depth, and everything that
  navigates by depth is wrong from there on, with no error. For `<a>` nested 50,000 deep
  around the text `x` (350 KB), `count(//*)` is 32767, `string(/)` is empty, and
  `<xsl:copy-of select="."/>` writes 32,766 start tags and no end tags, with exit code 0.
- **Confirmed:** on the Java reference build, by running `net.sf.saxon.Transform` on that
  document with stylesheets that count the elements and copy the document; the port gave the
  same wrong answers, byte for byte, before the fix.
- **Port:** `TinyTree.AddNode` throws an `XPathException`, "The document is nested more than
  32,767 levels deep, which is more than a tiny tree can hold", so building the document fails.
- **Test:** `DeepRecursionTests.ADocumentNestedDeeperThanATinyTreeHoldsIsAnError`.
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

[#2]: https://github.com/gohenderson/Sagain-HE/pull/2
[#5]: https://github.com/gohenderson/Sagain-HE/pull/5
[#6]: https://github.com/gohenderson/Sagain-HE/pull/6
[#7]: https://github.com/gohenderson/Sagain-HE/pull/7
[#9]: https://github.com/gohenderson/Sagain-HE/pull/9
[#10]: https://github.com/gohenderson/Sagain-HE/pull/10
[#12]: https://github.com/gohenderson/Sagain-HE/pull/12
[#19]: https://github.com/gohenderson/Sagain-HE/pull/19
[#22]: https://github.com/gohenderson/Sagain-HE/pull/22
[#23]: https://github.com/gohenderson/Sagain-HE/pull/23
[#24]: https://github.com/gohenderson/Sagain-HE/pull/24
[#26]: https://github.com/gohenderson/Sagain-HE/pull/26
[#28]: https://github.com/gohenderson/Sagain-HE/pull/28
[#30]: https://github.com/gohenderson/Sagain-HE/pull/30
[#31]: https://github.com/gohenderson/Sagain-HE/pull/31
[#32]: https://github.com/gohenderson/Sagain-HE/pull/32
[#36]: https://github.com/gohenderson/Sagain-HE/pull/36
[#40]: https://github.com/gohenderson/Sagain-HE/pull/40
[#41]: https://github.com/gohenderson/Sagain-HE/pull/41
[#45]: https://github.com/gohenderson/Sagain-HE/pull/45
[#46]: https://github.com/gohenderson/Sagain-HE/pull/46
[#47]: https://github.com/gohenderson/Sagain-HE/pull/47
[#49]: https://github.com/gohenderson/Sagain-HE/pull/49
[#50]: https://github.com/gohenderson/Sagain-HE/pull/50
[#51]: https://github.com/gohenderson/Sagain-HE/pull/51
[#52]: https://github.com/gohenderson/Sagain-HE/pull/52
[#55]: https://github.com/gohenderson/Sagain-HE/pull/55
[#56]: https://github.com/gohenderson/Sagain-HE/pull/56
[#59]: https://github.com/gohenderson/Sagain-HE/pull/59
[#60]: https://github.com/gohenderson/Sagain-HE/pull/60
[#63]: https://github.com/gohenderson/Sagain-HE/pull/63
[#64]: https://github.com/gohenderson/Sagain-HE/pull/64
[#67]: https://github.com/gohenderson/Sagain-HE/pull/67
[#68]: https://github.com/gohenderson/Sagain-HE/pull/68
[#69]: https://github.com/gohenderson/Sagain-HE/pull/69
[#71]: https://github.com/gohenderson/Sagain-HE/pull/71
[#73]: https://github.com/gohenderson/Sagain-HE/pull/73
[#75]: https://github.com/gohenderson/Sagain-HE/pull/75
[#76]: https://github.com/gohenderson/Sagain-HE/pull/76
[#77]: https://github.com/gohenderson/Sagain-HE/pull/77
[#78]: https://github.com/gohenderson/Sagain-HE/pull/78
[#79]: https://github.com/gohenderson/Sagain-HE/pull/79
[#86]: https://github.com/gohenderson/Sagain-HE/pull/86
[#87]: https://github.com/gohenderson/Sagain-HE/pull/87
[#89]: https://github.com/gohenderson/Sagain-HE/pull/89
[#94]: https://github.com/gohenderson/Sagain-HE/pull/94
[#95]: https://github.com/gohenderson/Sagain-HE/pull/95
[#97]: https://github.com/gohenderson/Sagain-HE/pull/97
[#103]: https://github.com/gohenderson/Sagain-HE/pull/103
[#106]: https://github.com/gohenderson/Sagain-HE/pull/106
[#116]: https://github.com/gohenderson/Sagain-HE/pull/116
[#124]: https://github.com/gohenderson/Sagain-HE/pull/124
[#145]: https://github.com/gohenderson/Sagain-HE/pull/145
[#167]: https://github.com/gohenderson/Sagain-HE/pull/167
[#184]: https://github.com/gohenderson/Sagain-HE/pull/184
[#192]: https://github.com/gohenderson/Sagain-HE/pull/192
[#200]: https://github.com/gohenderson/Sagain-HE/pull/200
[#201]: https://github.com/gohenderson/Sagain-HE/pull/201
[#203]: https://github.com/gohenderson/Sagain-HE/pull/203
[#204]: https://github.com/gohenderson/Sagain-HE/pull/204
[#207]: https://github.com/gohenderson/Sagain-HE/pull/207
[#208]: https://github.com/gohenderson/Sagain-HE/pull/208
[#218]: https://github.com/gohenderson/Sagain-HE/pull/218
[#221]: https://github.com/gohenderson/Sagain-HE/pull/221
[#235]: https://github.com/gohenderson/Sagain-HE/pull/235
[#238]: https://github.com/gohenderson/Sagain-HE/pull/238
[#239]: https://github.com/gohenderson/Sagain-HE/pull/239
[#240]: https://github.com/gohenderson/Sagain-HE/pull/240
[#242]: https://github.com/gohenderson/Sagain-HE/pull/242
[#253]: https://github.com/gohenderson/Sagain-HE/pull/253
[#255]: https://github.com/gohenderson/Sagain-HE/pull/255
[#261]: https://github.com/gohenderson/Sagain-HE/pull/261
[#266]: https://github.com/gohenderson/Sagain-HE/pull/266
[#268]: https://github.com/gohenderson/Sagain-HE/pull/268
