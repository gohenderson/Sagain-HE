#!/usr/bin/env python3
"""Builds the port report: one HTML page that lists every Java file of Saxon-HE beside the C#
file (or files) ported from it, with line counts, the difference between them, how many types
each declares, a link that compares the two, and notes.

Usage: python3 tools/port-report/port-report.py [--out FILE] [--json FILE] [--ref BRANCH]
       python3 tools/port-report/port-report.py --check origin/main   (the pull-request check)

Members (types, constructors, methods, properties, fields) are listed by members.py and matched
Java to C# by the port's naming rules, for the Members column and the aligned compare.

The page is written to artifacts/port-report.html (git-ignored) unless --out says otherwise.
Only the Python standard library is needed. See tools/port-report/README.md.

How files are matched: every C# file under src/ starts with
`// Ported from <java path> (Saxon-HE 13.1).` (one or more Java files, ARCHITECTURE.md
"Traceability"), or `// New in the port: ...`. That header is the mapping; nothing is guessed
from names. A Java file no header names is "Java only", and a C# file that's new in the port is
"C# only"; both still get a row.

Notes come from tools/port-report/notes.json, keyed by the Java path relative to
java/src/main/java (net/sf/saxon/Foo.java), or by the C# path (src/Saxon/Api/Feature.cs) for a
row that has no Java file. The script only reads that file, so regenerating never loses a note.
"""

import argparse
import contextlib
import datetime
import html
import json
import os
import re
import subprocess
import sys
import tempfile
from collections import defaultdict

sys.dont_write_bytecode = True  # no __pycache__ in tools/
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import members as member_scan  # noqa: E402  (tools/port-report/members.py)
import not_ported  # noqa: E402  (tools/port-report/not_ported.py)

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", ".."))
JAVA_ROOT = "java/src/main/java/"

# Packages ARCHITECTURE.md says the port leaves out or replaces with .NET's own ("Idiomatic
# C#"). Their Java files are still listed, with this reason beside them, set aside by status.
NOT_PORTED_PACKAGES = {
    "net/sf/saxon/transpile/": "Saxonica's transpiler annotations: read as hints, not ported",
    "net/sf/saxon/option/axiom/": "Java XML library adapter: left out",
    "net/sf/saxon/option/jdom2/": "Java XML library adapter: left out",
    "net/sf/saxon/option/xom/": "Java XML library adapter: left out",
    "net/sf/saxon/option/dom4j/": "Java XML library adapter: left out",
    "net/sf/saxon/dom/": "Java DOM adapter: replaced by the LINQ to XML wrappers",
}

# Java files for Java's own platform APIs (JAXP, SAX, StAX, java.util, java.util.regex), which
# .NET has its own of; ARCHITECTURE.md ("Idiomatic C#", "Serialization", "s9api") says what the
# port uses instead. A key ending "/" is a package. They are set aside as "Java platform code" (or "JAXP"), with this reason.
JAVA_PLATFORM = {
    "net/sf/saxon/jaxp/": "JAXP (Java's XML API): .NET has its own",
    "net/sf/saxon/xpath/": "JAXP XPath API: .NET has its own",
    "net/sf/saxon/stax/": "StAX (Java's streaming XML API): .NET has XmlReader and XmlWriter",
    "net/sf/saxon/java/": "Java platform classes: the port is the .NET platform",
    "net/sf/saxon/tree/jiter/": "Java Iterable helpers: .NET uses IEnumerable",
    "net/sf/saxon/serialize/jcs/": "Java double formatting: .NET's round-trip formatting does it",
    "net/sf/saxon/Platform.java": "Java platform classes: the port is the .NET platform",
    "net/sf/saxon/BasicTransformerFactory.java": "JAXP (Java's XML API): .NET has its own",
    "net/sf/saxon/TransformerFactoryImpl.java": "JAXP (Java's XML API): .NET has its own",
    "net/sf/saxon/event/ContentHandlerProxy.java": "SAX (Java's XML API): .NET has XmlReader",
    "net/sf/saxon/event/ContentHandlerProxyLocator.java": "SAX (Java's XML API): .NET has XmlReader",
    "net/sf/saxon/event/ReceivingContentHandler.java": "SAX (Java's XML API): .NET has XmlReader",
    "net/sf/saxon/event/StreamWriterToReceiver.java": "StAX (Java's streaming XML API): .NET has XmlReader and XmlWriter",
    "net/sf/saxon/event/EventSource.java": "JAXP (Java's XML API): .NET has its own",
    "net/sf/saxon/lib/StandardErrorHandler.java": "SAX (Java's XML API): .NET has XmlReader",
    "net/sf/saxon/lib/StAXResultHandler.java": "StAX (Java's streaming XML API): .NET has XmlReader and XmlWriter",
    "net/sf/saxon/lib/DigestMaker.java": "Java cryptography wrapper: .NET has System.Security.Cryptography",
    "net/sf/saxon/resource/ActiveSAXSource.java": "SAX (Java's XML API): .NET has XmlReader",
    "net/sf/saxon/pull/ActiveStAXSource.java": "StAX (Java's streaming XML API): .NET has XmlReader and XmlWriter",
    "net/sf/saxon/pull/StaxBridge.java": "StAX (Java's streaming XML API): .NET has XmlReader and XmlWriter",
    "net/sf/saxon/pull/NamespaceContextImpl.java": "JAXP (Java's XML API): .NET has its own",
    "net/sf/saxon/s9api/BuildingContentHandler.java": "SAX (Java's XML API): .NET has XmlReader",
    "net/sf/saxon/s9api/BuildingStreamWriter.java": "StAX (Java's streaming XML API): .NET has XmlReader and XmlWriter",
    "net/sf/saxon/s9api/BuildingStreamWriterImpl.java": "StAX (Java's streaming XML API): .NET has XmlReader and XmlWriter",
    "net/sf/saxon/s9api/SAXDestination.java": "SAX (Java's XML API): .NET has XmlReader",
    "net/sf/saxon/s9api/DOMDestination.java": "Java DOM adapter: replaced by the LINQ to XML wrappers",
    "net/sf/saxon/expr/JPConverter.java": "Java extension-function values: .NET has no Java objects",
    "net/sf/saxon/expr/PJConverter.java": "Java extension-function values: .NET has no Java objects",
    "net/sf/saxon/regex/JavaRegularExpression.java": "java.util.regex engine: Saxon's own engine is ported",
    "net/sf/saxon/regex/JRegexIterator.java": "java.util.regex engine: Saxon's own engine is ported",
    "net/sf/saxon/regex/JTokenIterator.java": "java.util.regex engine: Saxon's own engine is ported",
    "net/sf/saxon/lib/StandardErrorListener.java": "JAXP (Java's XML API): .NET has its own",
    "net/sf/saxon/trans/NonDelegatingURIResolver.java": "JAXP (Java's XML API): .NET has its own",
    "net/sf/saxon/tree/util/AttributeCollectionImpl.java": "SAX (Java's XML API): .NET has XmlReader",
    "net/sf/saxon/pull/PullConsumer.java": "StAX (Java's streaming XML API): Saxon's pull API serves only the StAX bridge",
    "net/sf/saxon/pull/PullEvent.java": "StAX (Java's streaming XML API): Saxon's pull API serves only the StAX bridge",
    "net/sf/saxon/pull/PullFilter.java": "StAX (Java's streaming XML API): Saxon's pull API serves only the StAX bridge",
    "net/sf/saxon/pull/PullProvider.java": "StAX (Java's streaming XML API): Saxon's pull API serves only the StAX bridge",
    "net/sf/saxon/pull/PullPushCopier.java": "StAX (Java's streaming XML API): Saxon's pull API serves only the StAX bridge",
    "net/sf/saxon/pull/PullPushTee.java": "StAX (Java's streaming XML API): Saxon's pull API serves only the StAX bridge",
    "net/sf/saxon/pull/PullSource.java": "StAX (Java's streaming XML API): Saxon's pull API serves only the StAX bridge",
    "net/sf/saxon/resource/ActiveStreamSource.java": "Java platform classes: the port is the .NET platform",
    "net/sf/saxon/trans/DynamicLoader.java": "Java class loading: the port is the .NET platform",
    "net/sf/saxon/tree/iter/NodeWrappingAxisIterator.java": "Java XML library adapter support: the adapters are left out",
    "net/sf/saxon/tree/iter/NodeWrappingFunction.java": "Java XML library adapter support: the adapters are left out",
    "net/sf/saxon/value/SaxonDuration.java": "JAXP datatype classes: dropped with the java.time interop",
    "net/sf/saxon/value/SaxonXMLGregorianCalendar.java": "JAXP datatype classes: dropped with the java.time interop",
}

# Java files that only Saxon-PE or Saxon-EE use: XPath, XSLT and XQuery 4.0 (which need PE, as
# ARCHITECTURE.md reads Saxon-HE 13.1), XQuery Update, streaming, schema validation and the
# EE optimizer. An HE port can't have them, so they get their own status, which the page
# hides at first. A key ending "/" is a package.
_V4 = "XPath, XSLT and XQuery 4.0: Saxon-PE"
_UPDATE = "XQuery Update: Saxon-EE"
_STREAM = "Streaming: Saxon-EE"
_SCHEMA = "Schema validation: Saxon-EE"
_PE = "Saxon-PE extension"
NEEDS_PE_EE = {
    "net/sf/saxon/ma/jnode/": _V4,
    "net/sf/saxon/expr/AxisGetExpression.java": _V4,
    "net/sf/saxon/expr/ContextValueSetter.java": _V4,
    "net/sf/saxon/expr/FilterExpressionAM.java": _V4,
    "net/sf/saxon/expr/flwor/WhileClause.java": _V4,
    "net/sf/saxon/expr/flwor/WhileClausePull.java": _V4,
    "net/sf/saxon/expr/flwor/WhileClausePush.java": _V4,
    "net/sf/saxon/functions/ApplyTemplatesFn.java": _V4,
    "net/sf/saxon/functions/AtomicEqual.java": _V4,
    "net/sf/saxon/functions/CurrentMergeKeyArray.java": _V4,
    "net/sf/saxon/functions/Siblings_1.java": _V4,
    "net/sf/saxon/functions/hof/FunctionAnnotations.java": _V4,
    "net/sf/saxon/functions/hof/FunctionIdentity.java": _V4,
    "net/sf/saxon/ma/arrays/ArraySortBy.java": _V4,
    "net/sf/saxon/s9api/XdmJNode.java": _V4,
    "net/sf/saxon/pattern/JNodePattern.java": _V4,
    "net/sf/saxon/pattern/SelectorTest.java": _V4,
    "net/sf/saxon/pattern/RawSelectorNodeTest.java": _V4,
    "net/sf/saxon/style/XSLSelect.java": _V4,
    "net/sf/saxon/style/XSLSwitch.java": _V4,
    "net/sf/saxon/style/XSLItemType.java": _V4,
    "net/sf/saxon/style/AutoDocumentInhibitor.java": _V4,
    "net/sf/saxon/trans/TypeAliasManager.java": _V4,
    "net/sf/saxon/trans/rules/ShallowCopyAllRuleSet.java": _V4,
    "net/sf/saxon/trans/rules/RuleSetWithTypeCheck.java": _V4,
    "net/sf/saxon/type/SingletonEnumType.java": _V4,
    "net/sf/saxon/type/coercion/SingletonEnumerationCoercionPlan.java": _V4,
    "net/sf/saxon/type/coercion/JNodeCoercionPlan.java": _V4,
    "net/sf/saxon/type/coercion/GNodeCoercionPlan.java": _V4,
    "net/sf/saxon/type/coercion/GNodeSequenceConverter.java": _V4,
    "net/sf/saxon/functions/Concat.java": _V4,
    "net/sf/saxon/ma/Parcel.java": _V4,
    "net/sf/saxon/type/coercion/ArrayCoercionPlan.java": _V4,
    "net/sf/saxon/type/coercion/MapCoercionPlan.java": _V4,
    "net/sf/saxon/expr/StaticContextOverlay.java": _V4,
    "net/sf/saxon/functions/ContextDependentUserFunction.java": _V4,
    "net/sf/saxon/type/AnyFunctionTypeWithAssertions.java": "Function annotation assertions: Saxon-EE",
    "net/sf/saxon/expr/PendingUpdateList.java": _UPDATE,
    "net/sf/saxon/expr/elab/UpdateElaborator.java": _UPDATE,
    "net/sf/saxon/expr/elab/UpdateEvaluator.java": _UPDATE,
    "net/sf/saxon/functions/Put.java": _UPDATE,
    "net/sf/saxon/query/UpdateAgent.java": _UPDATE,
    "net/sf/saxon/expr/elab/StreamingArgumentEvaluator.java": _STREAM,
    "net/sf/saxon/pattern/StreamingFunctionArgumentPattern.java": _STREAM,
    "net/sf/saxon/trans/FunctionStreamability.java": _STREAM,
    "net/sf/saxon/trans/FunctionStreamabilityHelper.java": _STREAM,
    "net/sf/saxon/jaxp/StreamingFilterImpl.java": _STREAM,
    "net/sf/saxon/jaxp/StreamingTransformerImpl.java": _STREAM,
    "net/sf/saxon/expr/MultiSubscriptExpression.java": "EE optimizer",
    "net/sf/saxon/expr/elab/IndexedVariableEvaluator.java": "EE optimizer",
    "net/sf/saxon/expr/ExportAgent.java": "SEF export: Saxon-EE",
    "net/sf/saxon/s9api/SchemaManager.java": _SCHEMA,
    "net/sf/saxon/s9api/SchemaValidator.java": _SCHEMA,
    "net/sf/saxon/s9api/XsdCompiler.java": _SCHEMA,
    "net/sf/saxon/s9api/XsdSchema.java": _SCHEMA,
    "net/sf/saxon/style/XSLImportSchema.java": _SCHEMA,
    "net/sf/saxon/lib/Invalidity.java": _SCHEMA,
    "net/sf/saxon/lib/InvalidityHandler.java": _SCHEMA,
    "net/sf/saxon/lib/InvalidityHandlerWrappingErrorListener.java": _SCHEMA,
    "net/sf/saxon/lib/InvalidityHandlerWrappingErrorReporter.java": _SCHEMA,
    "net/sf/saxon/lib/InvalidityReportGenerator.java": _SCHEMA,
    "net/sf/saxon/lib/StandardInvalidityHandler.java": _SCHEMA,
    "net/sf/saxon/lib/SchemaURIResolver.java": _SCHEMA,
    "net/sf/saxon/lib/ValidationStatisticsRecipient.java": _SCHEMA,
    "net/sf/saxon/tree/wrapper/TypeStrippedDocument.java": _SCHEMA,
    "net/sf/saxon/tree/wrapper/TypeStrippedNode.java": _SCHEMA,
    "net/sf/saxon/type/ValidationParams.java": _SCHEMA,
    "net/sf/saxon/type/PrecompiledSchemaSource.java": _SCHEMA,
    "net/sf/saxon/option/exslt/": _PE,
    "net/sf/saxon/expr/instruct/Doctype.java": _PE + " (saxon:doctype)",
    "net/sf/saxon/query/QueryLibrary.java": "Separately compiled query libraries: Saxon-EE",
}


# Left-out files for JAXP, the Java API for XML Processing: its transformer and XPath APIs, SAX,
# StAX, DOM and datatypes. Saxon implements them so Java code written against the standard API
# can use it; .NET has no such API to implement, so they get their own status, which the page
# hides at first. Matched on the reasons above.
JAXP_REASONS = ("JAXP", "SAX", "StAX", "Java DOM")


# Java files no C# file names that are features the port doesn't have yet (ARCHITECTURE.md says
# so for each, under "Not ported"), and optimizations it leaves out: both still to port, and
# shown. Any other file that ported code refers to has had its job done another way: Java idioms
# (functional interfaces, int collections, writers) that .NET has its own of, or interfaces
# folded into the classes that use them. A key ending "/" is a package.
_SEF = "Loading compiled (SEF) packages"
_EXPLAIN = "explain (the expression tree as XML)"
MISSING = {
    "net/sf/saxon/trans/PackageLoaderHE.java": _SEF,
    "net/sf/saxon/trans/packages/IPackageLoader.java": _SEF,
    "net/sf/saxon/expr/ConsumingOperand.java": _SEF,
    "net/sf/saxon/event/CheckSumFilter.java": _SEF + " and their checksums",
    "net/sf/saxon/trace/ExpressionPresenter.java": _EXPLAIN,
    "net/sf/saxon/type/AlphaCode.java": _EXPLAIN + " and SEF type codes",
    "net/sf/saxon/type/gnode/SchemaNodeTest.java": _EXPLAIN + " and SEF type codes",
    "net/sf/saxon/expr/flwor/DiagnosticClause.java": "Saxon's trace clause in FLWOR (XQuery)",
    "net/sf/saxon/expr/flwor/DiagnosticClausePull.java": "Saxon's trace clause in FLWOR (XQuery)",
    "net/sf/saxon/expr/flwor/DiagnosticClausePush.java": "Saxon's trace clause in FLWOR (XQuery)",
    "net/sf/saxon/event/IgnorableWhitespaceStripper.java": "saxon:strip-space=\"#ignorable\" (reported with SXNP0001)",
    "net/sf/saxon/lib/ProtocolRestrictor.java": "The allowedProtocols feature (throws NotSupportedException)",
    "net/sf/saxon/trans/ConfigurationReader.java": "Configuration files",
    "net/sf/saxon/Gizmo.java": "Gizmo, Saxon's interactive command-line tool",
    "net/sf/saxon/gizmo/": "Gizmo, Saxon's interactive command-line tool",
}
_PUSH = "Push-mode evaluation (only pull is ported)"
OPTIMIZATIONS = {
    "net/sf/saxon/expr/CompareToIntegerConstant.java": "Optimizer rewrite of a comparison with an integer",
    "net/sf/saxon/expr/CompareToStringConstant.java": "Optimizer rewrite of a comparison with a string",
    "net/sf/saxon/expr/sort/ConditionalSorter.java": "Optimizer: sorting into document order only when needed",
    "net/sf/saxon/expr/elab/SharedAppendEvaluator.java": "Evaluating sequences into a shared buffer",
    "net/sf/saxon/expr/elab/EagerPushEvaluator.java": _PUSH,
    "net/sf/saxon/functions/PushableFunction.java": _PUSH,
    "net/sf/saxon/event/TypeCheckingFilter.java": _PUSH + ": type checks on the push pipeline",
    "net/sf/saxon/expr/flwor/TuplePush.java": _PUSH,
    "net/sf/saxon/expr/flwor/CountClausePush.java": _PUSH,
    "net/sf/saxon/expr/flwor/ForClausePush.java": _PUSH,
    "net/sf/saxon/expr/flwor/ForClauseOuterPush.java": _PUSH,
    "net/sf/saxon/expr/flwor/GroupByClausePush.java": _PUSH,
    "net/sf/saxon/expr/flwor/LetClausePush.java": _PUSH,
    "net/sf/saxon/expr/flwor/OrderByClausePush.java": _PUSH,
    "net/sf/saxon/expr/flwor/ReturnClausePush.java": _PUSH,
    "net/sf/saxon/expr/flwor/TraceClausePush.java": _PUSH,
    "net/sf/saxon/expr/flwor/WhereClausePush.java": _PUSH,
    "net/sf/saxon/expr/flwor/WindowClausePush.java": _PUSH,
}


# ---------------------------------------------------------------------------------------------
# Java bugs, from SAXON-BUGS.md's summary table: | # | `pkg/Class.member` | what goes wrong | ...


BUG_TYPES = os.path.join(HERE, "bug-types.json")


def bug_types():
    """bug-types.json: ({type key: label}, {bug number: type key})."""
    with open(BUG_TYPES, encoding="utf-8") as f:
        data = json.load(f)
    return data["types"], {int(n): t for n, t in data["bugs"].items()}


def java_bugs(java_files, metrics):
    """{java path: [[number, line, where, what, type], ...]} for each bug in SAXON-BUGS.md's
    summary, its type from bug-types.json ("untyped" if it has none).
    The line is the named member's declaration (its first, for an overload), or the type's, so the
    page can mark the bug at its height in the file."""
    path = os.path.join(REPO, "SAXON-BUGS.md")
    if not os.path.exists(path):
        return {}
    types, kinds = bug_types()
    java_set = set(java_files)
    by_name = defaultdict(list)
    for j in java_files:
        by_name[j.rsplit("/", 1)[1][:-len(".java")]].append(j)
    bugs = defaultdict(list)
    summary = read("SAXON-BUGS.md").split("\n## ", 2)[1]
    for row in re.finditer(r"^\| *(\d+) *\| *`([^`]+)`([^|]*)\| *([^|]*?) *\|", summary, re.M):
        number, ref, what = int(row.group(1)), row.group(2), row.group(4)
        where = ref + row.group(3).rstrip()
        ref = re.sub(r"\(.*", "", ref)  # parameter lists, as in NamespaceMap(List)
        package, _, dotted = ref.rpartition("/")
        parts = dotted.split(".")  # Class, any nested classes, then the member
        java = f"net/sf/saxon/{package + '/' if package else ''}{parts[0]}.java"
        if java not in java_set:  # a few name the class without its package
            found = by_name.get(parts[0], [])
            java = found[0] if len(found) == 1 else None
        if java is None:
            print(f"warning: SAXON-BUGS.md #{number} names {ref}, which java/ doesn't have",
                  file=sys.stderr)
            continue
        members = metrics["J:" + java]["members"]
        name = parts[-1] if len(parts) > 1 else parts[0]
        nested = parts[1:-1]
        found = [m for m in members if m.name == name and (not nested or m.scope[-1:] == nested[-1:])]
        line = min((m.line for m in found), default=None)
        if line is None:
            line = min((m.line for m in members if m.name == parts[0]), default=1)
        kind = kinds.get(number)
        if kind not in types:
            print(f"warning: SAXON-BUGS.md #{number} has no type in bug-types.json", file=sys.stderr)
            kind = "untyped"
        bugs[java].append([number, line, where, what, kind])
    return bugs


def java_only_status(java, java_words, ported_from):
    """The status and reason of a Java file no C# file names, by which Java files refer to it
    (by its simple name, in their code). A file that ported code refers to is a gap the port
    filled another way or hasn't filled; one only unported code refers to goes with that code;
    one nothing refers to is unused in Saxon-HE."""
    if java.endswith("package-info.java"):
        return "java-doc", "Package documentation, no code"
    why = classify(java, MISSING)
    if why:
        return "java-missing", why
    why = classify(java, OPTIMIZATIONS)
    if why:
        return "java-optim", why
    name = java.rsplit("/", 1)[1][:-len(".java")]
    users = sorted(j for j, words in java_words.items() if j != java and name in words)
    short = lambda files: ", ".join(j.rsplit("/", 1)[1] for j in files[:3]) + (
        f" and {len(files) - 3} more" if len(files) > 3 else "")
    ported = [j for j in users if j in ported_from]
    if ported:
        return "java-replaced", "Done another way in the port; used by ported " + short(ported)
    if users:
        return "java-unused", "Used only by unported " + short(users)
    return "java-unused", "Nothing in Saxon-HE refers to it"


def cs_only_status(description):
    """The status of a C# file with no Java original, by what its header says it is."""
    if description.startswith("SaxonCS's") or "published API" in description:
        return "cs-api"
    if re.search(r"System\.Xml|XmlReader|XmlWriter|LINQ|of a DTD", description):
        return "cs-dotnet"
    if re.search(r"Java's|\bjava\.[a-z]|javax\.|xmlresolver", description):
        return "cs-java"
    if ".NET" in description:
        return "cs-dotnet"
    return "cs-other"


def classify(java, table):
    """The reason a table gives for a Java file, by its own path or its package's."""
    if java in table:
        return table[java]
    return next((why for key, why in table.items()
                 if key.endswith("/") and java.startswith(key)), None)


def git(*args):
    return subprocess.check_output(["git", "-C", REPO, *args], text=True)


def tracked(pattern):
    return sorted(p for p in git("ls-files", "-z", "--", pattern).split("\0") if p)


def read(path):
    with open(os.path.join(REPO, path), encoding="utf-8-sig", errors="replace") as f:
        return f.read().replace("\r\n", "\n").replace("\r", "\n")


# ---------------------------------------------------------------------------------------------
# Source scanning: strip comments and string literals, keeping newlines, so that line and type
# counts don't see code in comments or "class" in a string.


def strip_code(text, csharp):
    out = []
    i, n = 0, len(text)
    while i < n:
        c = text[i]
        nxt = text[i + 1] if i + 1 < n else ""
        if c == "/" and nxt == "/":
            j = text.find("\n", i)
            i = n if j < 0 else j
            continue
        if c == "/" and nxt == "*":
            j = text.find("*/", i + 2)
            j = n if j < 0 else j + 2
            out.append("\n" * text.count("\n", i, j))
            i = j
            continue
        if c == '"' and text.startswith('"""', i):
            # Java text block, or C# raw string literal (three or more quotes).
            q = 3
            while i + q < n and text[i + q] == '"':
                q += 1
            j = text.find('"' * q, i + q)
            j = n if j < 0 else j + q
            out.append(" " + "\n" * text.count("\n", i, j))
            i = j
            continue
        if c == '"' or c == "'":
            verbatim = csharp and c == '"' and "@" in "".join(out[-2:])
            j = i + 1
            while j < n:
                if verbatim:
                    if text[j] == '"':
                        if j + 1 < n and text[j + 1] == '"':
                            j += 2
                            continue
                        break
                elif text[j] == "\\":
                    j += 2
                    continue
                elif text[j] == c or text[j] == "\n":
                    break
                j += 1
            j = min(j + 1, n)
            out.append(" " + "\n" * text.count("\n", i, j))
            i = j
            continue
        out.append(c)
        i += 1
    return "".join(out)


JAVA_TYPES = re.compile(
    r"(?<![\w.$])(?:(?:class|interface|enum)\s+[A-Za-z_$][\w$]*|record\s+[A-Za-z_$][\w$]*\s*[<(])"
)
CS_TYPES = re.compile(
    r"(?<![\w.])(?:record\s+(?:class|struct)\s+\w+"
    r"|record\s+\w+\s*[<({;:]"
    r"|(?:class|interface|enum|struct)\s+[A-Za-z_]\w*"
    r"|delegate\s+[\w<>\[\],.?\s]+?\s+\w+\s*[<(])"
)


def count_types(code, csharp):
    pattern = CS_TYPES if csharp else JAVA_TYPES
    count = 0
    for m in pattern.finditer(code):
        # "where T : class" and "where T : struct, IFoo" are constraints, not declarations.
        before = code[: m.start()].rstrip()
        if csharp and before.endswith((":", ",")):
            continue
        count += 1
    return count


def measure(path):
    text = read(path)
    csharp = path.endswith(".cs")
    code = strip_code(text, csharp)
    lines = text.split("\n")
    if lines and lines[-1] == "":
        lines.pop()
    return {
        "lines": len(lines),
        "code": sum(1 for line in code.split("\n") if line.strip()),
        "types": count_types(code, csharp),
        "members": member_scan.scan(code, text, csharp),
    }


KIND_CODE = {"delegate": "D", "type": "T", "ctor": "C", "method": "M", "property": "P", "field": "F", "init": "I"}


def outline(members):
    """Members as compact lists for the page: [kind, name, first line, declaration line,
    enclosing type]."""
    return [[KIND_CODE[m.kind], m.name + ("()" if m.params is not None else ""), m.start, m.line,
             ".".join(m.scope)] for m in members]


# ---------------------------------------------------------------------------------------------
# The mapping, from the C# headers.

PORTED = re.compile(r"Ported from (.*?)\(Saxon-HE")
JAVA_PATH = re.compile(r"[\w/$.-]+\.java(?:\s*\(([^)]*)\))?")


def header(path):
    lines = []
    for line in read(path).split("\n"):
        if not line.startswith("//"):
            break
        lines.append(line[2:].strip())
    return " ".join(lines)


def parse_header(text):
    """Returns ([(java path, qualifier or None)], new-in-port description or None)."""
    m = PORTED.search(text)
    if not m:
        new = re.search(r"New in the port:\s*(.*)", text)
        return [], (new.group(1).strip() if new else None)
    claims, folder = [], ""
    for jm in JAVA_PATH.finditer(m.group(1)):
        path = jm.group(0).split("(")[0].strip()
        if "/" not in path:  # "Saplings.java and package-info.java": same folder
            path = folder + path
        folder = path.rsplit("/", 1)[0] + "/"
        claims.append((path, jm.group(1)))
    return claims, None


def build(args):
    java_files = [p[len(JAVA_ROOT):] for p in tracked(JAVA_ROOT + "*.java")]
    cs_files = tracked("src/*.cs")
    java_set = set(java_files)

    ported_from = defaultdict(list)  # java path -> [(cs path, qualifier)]
    cs_only = {}  # cs path -> description
    unknown = []  # (cs path, java path) where the header names a file java/ doesn't have
    modelled = defaultdict(list)  # java path -> [cs path] for "Modelled on X.java"
    for cs in cs_files:
        text = header(cs)
        claims, new = parse_header(text)
        if not claims:
            cs_only[cs] = new or "No \"Ported from\" or \"New in the port\" header"
            for jm in re.finditer(r"[\w/$.-]+/[\w$.-]+\.java", text):
                if jm.group(0) in java_set:
                    modelled[jm.group(0)].append(cs)
            continue
        for java, qualifier in claims:
            if java in java_set:
                ported_from[java].append((cs, qualifier))
            else:
                unknown.append((cs, java))
                cs_only.setdefault(cs, f"Header names {java}, which java/ doesn't have")

    claims_per_cs = defaultdict(int)
    for parts in ported_from.values():
        for cs, _ in parts:
            claims_per_cs[cs] += 1

    metrics = {}
    for p in java_files:
        metrics["J:" + p] = measure(JAVA_ROOT + p)
    for p in cs_files:
        metrics["C:" + p] = measure(p)

    # The identifiers in each Java file's code (comments and strings taken out), to find which
    # files refer to a file nobody ported.
    java_words = {j: set(re.findall(r"[A-Za-z_$][\w$]*", strip_code(read(JAVA_ROOT + j), False)))
                  for j in java_files}

    bugs = java_bugs(java_files, metrics)

    notes = load_notes(args.notes)
    rows, used_notes = [], set()

    def note_for(key):
        if key in notes:
            used_notes.add(key)
            return notes[key]
        return ""

    def total(keys, field):
        return sum(metrics[k][field] for k in keys)

    inherited = member_scan.inherited_renames(
        [(read(cs), metrics["C:" + cs]["members"]) for cs in cs_files])
    cs_notes = {cs: not_ported.file_notes(metrics["C:" + cs]["members"]) for cs in cs_files}
    registry = not_ported.load_registry(args.registry)
    for key in registry:
        if key.endswith("/"):
            if not any(j.startswith(key) for j in java_files):
                print(f"warning: not-ported.json names {key}, which java/ doesn't have", file=sys.stderr)
        elif key not in java_set:
            print(f"warning: not-ported.json names {key}, which java/ doesn't have", file=sys.stderr)
        elif key in ported_from:
            print(f"warning: not-ported.json names {key}, which a C# header says is ported",
                  file=sys.stderr)

    for java in java_files:
        parts = ported_from.get(java, [])
        cs_keys = ["C:" + cs for cs, _ in parts]
        jm = metrics["J:" + java]["members"]
        matches = member_scan.match(jm, [(cs, metrics["C:" + cs]["members"]) for cs, _ in parts],
                                    inherited)
        counted = [i for i, m in enumerate(jm) if m.kind in member_scan.COUNTED]
        matched = sum(1 for i in counted if matches[i] is not None)
        java_outline = outline(jm)
        notes = {}
        for cs, _ in parts:
            for name, found in cs_notes[cs].items():
                notes.setdefault(name, []).extend(found)
        left = pending = 0
        for i, (entry, ref) in enumerate(zip(java_outline, matches)):
            entry.extend(ref if ref else [-1, -1])
            state = None if ref else not_ported.member_state(jm[i], notes)
            if state:
                # "L" left out, "Y" not ported yet (not_ported.py), and the note's text.
                entry.extend(state)
                if jm[i].kind in member_scan.COUNTED:
                    left += state[0] == not_ported.LEFT
                    pending += state[0] == not_ported.PENDING
        if parts:
            partial = any(q for _, q in parts) and not any(q is None for _, q in parts)
            status = "partial" if partial else "ported"
            reason = "; ".join(f"{cs.rsplit('/', 1)[1]}: {q}" for cs, q in parts if q)
        else:
            status, reason = java_only_status(java, java_words, ported_from)
            for prefix, why in NOT_PORTED_PACKAGES.items():
                if java.startswith(prefix):
                    status = "left-transpile" if "transpile/" in prefix else "left-adapter"
                    reason = why
            why = classify(java, JAVA_PLATFORM)
            if why:
                status, reason = "left-platform", why
            if status.startswith("left-") and reason.startswith(JAXP_REASONS):
                status = "jaxp"
            why = classify(java, NEEDS_PE_EE)
            if why:
                status, reason = "beyond-he", why
            entry = not_ported.registered(java, registry)
            if entry:
                status = "left-out" if entry[0] == not_ported.LEFT else "java-missing"
                reason = entry[1]
            if java in modelled:
                reason = (reason + "; " if reason else "") + "Modelled on by " + ", ".join(
                    cs.rsplit("/", 1)[1] for cs in modelled[java])
        rows.append({
            "key": java,
            "java": java,
            "cs": [{"path": cs, "part": q, "shared": claims_per_cs[cs],
                    "members": outline(metrics["C:" + cs]["members"])} for cs, q in parts],
            "jmembers": java_outline,
            "mt": len(counted),
            "mm": matched if parts else 0,
            "ml": left if parts else 0,
            "my": pending if parts else 0,
            "jl": metrics["J:" + java]["lines"],
            "jc": metrics["J:" + java]["code"],
            "jt": metrics["J:" + java]["types"],
            "cl": total(cs_keys, "lines") if parts else None,
            "cc": total(cs_keys, "code") if parts else None,
            "ct": total(cs_keys, "types") if parts else None,
            "status": status,
            "reason": reason,
            "note": note_for(java),
            "bugs": sorted(bugs.get(java, [])),
        })
    for cs, why in sorted(cs_only.items()):
        m = metrics["C:" + cs]
        rows.append({
            "key": cs,
            "java": None,
            "cs": [{"path": cs, "part": None, "shared": 0, "members": outline(m["members"])}],
            "jmembers": [], "mt": None, "mm": None, "ml": None, "my": None,
            "jl": None, "jc": None, "jt": None,
            "cl": m["lines"], "cc": m["code"], "ct": m["types"],
            "status": cs_only_status(why),
            "reason": re.split(r"\s+(?:C# port copyright|Copyright \(c\))", why)[0],
            "note": note_for(cs),
        })

    orphans = sorted(set(notes) - used_notes)
    for cs, java in unknown:
        print(f"warning: {cs} says it's ported from {java}, which isn't in java/", file=sys.stderr)
    for key in orphans:
        print(f"warning: notes.json has a note for {key}, which no row has (kept)", file=sys.stderr)

    remote = args.repo or github_repo()
    return {
        "rows": rows,
        "repo": remote,
        "ref": args.ref,
        "javaRoot": JAVA_ROOT,
        "commit": git("rev-parse", "HEAD").strip(),
        "generated": datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%d %H:%M UTC"),
        "orphanNotes": orphans,
        "bugTypes": {**bug_types()[0], "untyped": "Untyped"},
    }


# ---------------------------------------------------------------------------------------------
# --check: the ratchet a pull request must pass (README, "The check on pull requests").


def member_keys(row, states):
    """The keys of a row's counted Java members whose state is in states: "matched", "left"
    ("Not ported:"), "noted" ("Not ported yet:") or "gap" (unmatched, with no note). A key is
    (kind, enclosing types, name) and its occurrence, so overloads stay apart."""
    seen, keys = defaultdict(int), {}
    for i, m in enumerate(row["jmembers"]):
        if m[0] not in ("T", "C", "M"):
            continue
        key = (m[0], m[4], m[1])
        seen[key] += 1
        state = "matched" if m[5] >= 0 else {"L": "left", "Y": "noted"}.get(
            m[7] if len(m) > 7 else None, "gap")
        if state in states:
            keys[key + (seen[key],)] = i
    return keys


def build_at(args, commit):
    """build(args) for another commit, in a temporary git worktree, with that commit's
    not-ported.json and without its warnings."""
    global REPO
    tmp = tempfile.mkdtemp(prefix="port-report-base-")
    git("worktree", "add", "--quiet", "--detach", tmp, commit)
    here, REPO = REPO, tmp
    try:
        base_args = argparse.Namespace(**vars(args))
        base_args.registry = os.path.join(tmp, "tools", "port-report", "not-ported.json")
        with contextlib.redirect_stderr(open(os.devnull, "w")):
            return build(base_args)
    finally:
        REPO = here
        git("worktree", "remove", "--force", tmp)


def check(args):
    """Compares the report at HEAD with the report at its merge base with args.check. Each Java
    file the pull request touches (the file itself, or a C# file ported from it) fails if its
    matched-member count goes down, or if it gains an unmatched member without a "Not ported"
    note; a newly unmatched Java @Override is a warning. Returns the exit status."""
    base = git("merge-base", args.check, "HEAD").strip()
    changed = [p for p in git("diff", "--name-only", base, "HEAD").split("\n") if p]
    head_data = build(args)
    base_data = build_at(args, base)
    head_rows = {r["java"]: r for r in head_data["rows"] if r["java"]}
    base_rows = {r["java"]: r for r in base_data["rows"] if r["java"]}

    touched = set()
    for path in changed:
        if path.startswith(JAVA_ROOT) and path.endswith(".java"):
            touched.add(path[len(JAVA_ROOT):])
        elif path.startswith("src/") and path.endswith(".cs"):
            for rows in (head_rows, base_rows):
                touched.update(j for j, r in rows.items() if any(c["path"] == path for c in r["cs"]))

    errors, warnings, table = [], [], []

    def where(java, row, index):
        if row is None or index is None:
            return f"file={JAVA_ROOT}{java}"
        return f"file={JAVA_ROOT}{java},line={row['jmembers'][index][3]}"

    for java in sorted(touched):
        new, old = head_rows.get(java), base_rows.get(java)
        if new is None:  # the Java file itself is gone
            continue
        old_mm = old["mm"] if old else 0
        counted = lambda r: (r["mt"] or 0) - (r["ml"] or 0) if r else 0
        table.append((java, f"{old_mm}/{counted(old)}" if old else "new",
                      f"{new['mm']}/{counted(new)}"))
        if new["mm"] < old_mm:
            errors.append((where(java, new, None),
                           f"{java}: matched members went down from {old_mm} to {new['mm']}"))
        gaps = member_keys(new, ("gap",))
        before = member_keys(old, ("gap",)) if old else {}
        for key, i in gaps.items():
            if key not in before:
                m = new["jmembers"][i]
                errors.append((where(java, new, i),
                               f"{java}: {m[1]} ({m[4]}) has no C# match and no \"Not ported\" note"))
        jm = measure(JAVA_ROOT + java)["members"]
        lines = read(JAVA_ROOT + java).split("\n")

        def overrides(m):
            """Whether a Java method is declared @Override (among its annotations, which come
            before its name)."""
            for text in lines[m.start - 1:m.line + 5]:
                if "@Override" in text:
                    return True
                if re.search(r"\b" + re.escape(m.name) + r"\s*\(", text):
                    return False
            return False

        missing_now = member_keys(new, ("gap", "left", "noted"))
        missing_before = member_keys(old, ("gap", "left", "noted")) if old else {}
        for key, i in missing_now.items():
            if key not in missing_before and jm[i].kind == "method" and overrides(jm[i]):
                m = new["jmembers"][i]
                warnings.append((where(java, new, i),
                                 f"{java}: the C# no longer overrides {m[1]} ({m[4]}), so it gets "
                                 "the base class's behaviour"))

    for loc, message in errors:
        print(f"::error {loc}::{message}")
    for loc, message in warnings:
        print(f"::warning {loc}::{message}")
    lines = [f"## Port report check against {base[:10]}", ""]
    if table:
        lines += ["| Java file | Matched before | Matched now |", "|---|---|---|"]
        lines += [f"| `{j}` | {a} | {b} |" for j, a, b in table]
    else:
        lines.append("No ported Java file is touched.")
    lines += [""] + [f"- **Error:** {m}" for _, m in errors] + [f"- Warning: {m}" for _, m in warnings]
    summary = "\n".join(lines) + "\n"
    if os.environ.get("GITHUB_STEP_SUMMARY"):
        with open(os.environ["GITHUB_STEP_SUMMARY"], "a", encoding="utf-8") as f:
            f.write(summary)
    else:
        print(summary)
    print(f"{len(touched)} Java files touched, {len(errors)} errors, {len(warnings)} warnings")
    return 1 if errors else 0


def load_notes(path):
    if not os.path.exists(path):
        return {}
    with open(path, encoding="utf-8") as f:
        data = json.load(f)
    notes = {}
    for key, value in data.items():
        if key.startswith("$"):  # "$comment" and the like
            continue
        notes[key] = value.get("note", "") if isinstance(value, dict) else str(value)
    return {k: v for k, v in notes.items() if v}


def github_repo():
    try:
        url = git("remote", "get-url", "origin").strip()
    except subprocess.CalledProcessError:
        return "gohenderson/Sagain-HE"
    m = re.search(r"github\.com[:/](.+?/.+?)(?:\.git)?/?$", url)
    return m.group(1) if m else "gohenderson/Sagain-HE"


def main():
    parser = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    parser.add_argument("--out", default=os.path.join(REPO, "artifacts", "port-report.html"),
                        help="the HTML page to write (default: artifacts/port-report.html)")
    parser.add_argument("--json", help="also write the rows as JSON here (for the notes pass)")
    parser.add_argument("--notes", default=os.path.join(HERE, "notes.json"),
                        help="the notes file (default: tools/port-report/notes.json)")
    parser.add_argument("--registry", default=not_ported.REGISTRY,
                        help="whole Java files left out (default: tools/port-report/not-ported.json)")
    parser.add_argument("--ref", default="main",
                        help="branch, tag or commit the compare and GitHub links read (default: main)")
    parser.add_argument("--repo", help="GitHub owner/name (default: from the origin remote)")
    parser.add_argument("--logic", help="logic-diff.py's --summary, for the Logic column and the "
                                        "Compare view's Logic mode (README, \"Logic diff\")")
    parser.add_argument("--check", metavar="BASE",
                        help="check a pull request against BASE (a branch or commit) instead of "
                             "writing the page: fails if a touched Java file loses matched members "
                             "or gains an unmatched member without a note (README)")
    args = parser.parse_args()

    if args.check:
        sys.exit(check(args))
    data = build(args)
    if args.logic:
        with open(args.logic, encoding="utf-8") as f:
            files = json.load(f)["files"]
        for row in data["rows"]:
            if row["java"] in files:
                row["lg"] = files[row["java"]]
        data["logic"] = True
    with open(os.path.join(HERE, "template.html"), encoding="utf-8") as f:
        template = f.read()
    payload = json.dumps(data, separators=(",", ":")).replace("</", "<\\/")
    page = template.replace("/*__DATA__*/null", payload).replace(
        "__TITLE__", html.escape(f"Port report: {data['repo']}"))
    os.makedirs(os.path.dirname(os.path.abspath(args.out)), exist_ok=True)
    with open(args.out, "w", encoding="utf-8") as f:
        f.write(page)
    if args.json:
        with open(args.json, "w", encoding="utf-8") as f:
            json.dump(data, f, indent=1)

    counts = defaultdict(int)
    for row in data["rows"]:
        counts[row["status"]] += 1
    summary = ", ".join(f"{v} {k}" for k, v in sorted(counts.items()))
    print(f"Wrote {args.out}: {len(data['rows'])} rows ({summary})")


if __name__ == "__main__":
    main()
