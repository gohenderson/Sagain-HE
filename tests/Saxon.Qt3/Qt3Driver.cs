// New in the port: a driver for the W3C QT3 test suite (https://github.com/w3c/qt3tests), for
// XPath 3.1 through the port's XPath API (Saxon.Sxpath), or XQuery 3.1 through its query API
// (Saxon.Query). Saxonica's own drivers
// (saxon-resources-13.zip, drivers/java) run Saxon's s9api, which isn't ported yet, so this is
// written for the port rather than ported; it follows the catalogue's rules
// (catalog-schema.html) for what applies to Saxon-HE and how results are checked.
//
// A first slice: it loads the catalogue, sets up environments with source documents, namespaces
// and parameters, and checks the assertions that don't need schemas. Tests whose environment it
// can't set up yet are counted as "not run", with the reason.

using System.Globalization;
using System.Xml.Linq;
using Saxon.Api;
using Saxon.Expr.Sort;
using Saxon.Lib;
using Saxon.Om;
using Saxon.Query;
using Saxon.Str;
using Saxon.Sxpath;
using Saxon.Trans;
using Saxon.Value;
using ResourceRequest = Saxon.Lib.ResourceRequest;
using IResource = Saxon.Lib.IResource;

namespace Saxon.Qt3;

/// <summary>What a test case gave.</summary>
internal enum Outcome
{
    Pass,
    Fail,

    /// <summary>The test case is for another language, version or optional feature.</summary>
    NotApplicable,

    /// <summary>The driver can't set up the test case's environment or check its result yet.</summary>
    NotRun,
}

/// <summary>One test case's outcome, with why when it didn't pass.</summary>
internal sealed record TestResult(string Name, Outcome Outcome, string Reason);

/// <summary>A test set's outcomes.</summary>
internal sealed record TestSetResult(string Name, IReadOnlyList<TestResult> Results)
{
    public int Count(Outcome outcome) => Results.Count(r => r.Outcome == outcome);
}

/// <summary>Runs QT3 test sets through the port's XPath or XQuery API.</summary>
internal sealed class Qt3Driver
{
    private static readonly XNamespace Fots = "http://www.w3.org/2010/09/qt-fots-catalog";

    // Optional features Saxon-HE doesn't have (catalog-schema.html, "feature").
    private static readonly HashSet<string> UnsupportedFeatures = new(StringComparer.Ordinal)
    {
        "schemaImport", "schemaValidation", "schemaAware", "staticTyping", "typedData",
        "xpath-1.0-compatibility", "namespace-axis",
        "fn-load-xquery-module", "infoset-dtd", "advanced-uca-fallback", "non_empty_sequence_collection",
        "non_unicode_codepoint_collation", "remote_http", "olson-timezone", "fn-format-integer-CLDR",
        "simple-uca-fallback", "moduleImport", "serialization", "collection-stability",
        "directory-as-collection-uri",
    };

    private readonly string _suite;
    private readonly bool _xquery;
    private readonly XElement _catalog;
    private readonly Dictionary<string, XElement> _globalEnvironments = [];
    // The environment variables QT3's environment-variable tests expect, as other drivers set
    // them; and fn:trace's output goes nowhere, so it doesn't fill the report. XQuery 3.1
    // (4.12.2) wants every module with an imported namespace to be loaded, however it's reached
    // (test case modules-31), which in Saxon needs Feature.XQUERY_MULTIPLE_MODULE_IMPORTS.
    private readonly Configuration _config = new()
    {
        EnvironmentVariableResolver = new FixedEnvironmentVariables(),
        Logger = new SilentLogger(),
        ResourceResolver = new SuiteResources(),
        XQueryMultipleModuleImports = true,
    };

    /// <summary>A driver for the suite in the folder, running its XQuery tests or its XPath ones.</summary>
    public Qt3Driver(string suite, bool xquery)
    {
        _suite = Path.GetFullPath(suite);
        _xquery = xquery;
        _catalog = XDocument.Load(Path.Combine(_suite, "catalog.xml"), LoadOptions.SetBaseUri).Root!;
        foreach (var env in _catalog.Elements(Fots + "environment"))
        {
            _globalEnvironments[(string)env.Attribute("name")!] = env;
        }
    }

    /// <summary>Runs the named test sets (a trailing * matches a prefix), or all with none named.</summary>
    public IReadOnlyList<TestSetResult> Run(IReadOnlyCollection<string> names)
    {
        var results = new List<TestSetResult>();
        foreach (var setRef in _catalog.Elements(Fots + "test-set"))
        {
            var name = (string)setRef.Attribute("name")!;
            if (names.Count == 0 || names.Any(n => Matches(n, name)))
            {
                results.Add(RunTestSet(name, Path.Combine(_suite, (string)setRef.Attribute("file")!)));
            }
        }
        return results;
    }

    private static bool Matches(string pattern, string name) =>
        pattern.EndsWith('*') ? name.StartsWith(pattern[..^1], StringComparison.Ordinal) : pattern == name;

    private TestSetResult RunTestSet(string name, string file)
    {
        // An expected string may be whitespace; an assertion's file is relative to the set's.
        var set = XDocument.Load(file, LoadOptions.PreserveWhitespace | LoadOptions.SetBaseUri).Root!;
        var dir = Path.GetDirectoryName(file)!;
        var localEnvironments = set.Elements(Fots + "environment")
            .Where(e => e.Attribute("name") is not null)
            .ToDictionary(e => (string)e.Attribute("name")!, e => (Env: e, Dir: dir));
        var setDependencies = set.Elements(Fots + "dependency").ToList();
        var results = new List<TestResult>();
        foreach (var tc in set.Elements(Fots + "test-case"))
        {
            var tcName = (string)tc.Attribute("name")!;
            var why = NotApplicable(setDependencies.Concat(tc.Elements(Fots + "dependency")), _xquery);
            if (why is not null)
            {
                results.Add(new TestResult(tcName, Outcome.NotApplicable, why));
                continue;
            }
            results.Add(RunTestCase(tc, tcName, file, localEnvironments));
        }
        return new TestSetResult(name, results);
    }

    // Whether the dependencies leave the test case out of Saxon-HE's XPath 3.1 (or XQuery 3.1), and why.
    private static string? NotApplicable(IEnumerable<XElement> dependencies, bool xquery)
    {
        foreach (var d in dependencies)
        {
            var type = (string)d.Attribute("type")!;
            var value = ((string?)d.Attribute("value") ?? "").Trim();
            var satisfied = (string?)d.Attribute("satisfied") != "false";
            switch (type)
            {
                case "spec":
                    if (!value.Split(' ', StringSplitOptions.RemoveEmptyEntries).Any(xquery ? IsXQuery31 : IsXPath31))
                    {
                        return "spec " + value;
                    }
                    break;
                case "feature":
                    if (UnsupportedFeatures.Contains(value) == satisfied)
                    {
                        return (satisfied ? "feature " : "without feature ") + value;
                    }
                    break;
                case "xml-version":
                    // Saxon reads XML 1.0, fifth edition ("1.0:5+"); not 1.1, nor the older
                    // editions' name rules ("1.0:4-").
                    if (value.Split(' ', StringSplitOptions.RemoveEmptyEntries).Any(v => v is "1.0" or "1.0:5+") != satisfied)
                    {
                        return "xml-version " + value;
                    }
                    break;
                case "xsd-version":
                    // Saxon's default is XSD 1.1.
                    if (value.Contains("1.1", StringComparison.Ordinal) != satisfied)
                    {
                        return "xsd-version " + value;
                    }
                    break;
                default:
                    // Languages, calendars, Unicode versions and the like: not checked yet.
                    return type + " " + value;
            }
        }
        return null;
    }

    // XP31, XP31+, XP30+, XP20+ and XP10+ take in XPath 3.1; XP30 and XP40+ don't.
    private static bool IsXPath31(string spec) => spec switch
    {
        "XP31" or "XP31+" or "XP30+" or "XP20+" or "XP10+" => true,
        _ => false,
    };

    // XQ31, XQ31+, XQ30+ and XQ10+ take in XQuery 3.1; XQ30 and XQ40+ don't.
    private static bool IsXQuery31(string spec) => spec switch
    {
        "XQ31" or "XQ31+" or "XQ30+" or "XQ10+" => true,
        _ => false,
    };

    private TestResult RunTestCase(XElement tc, string name, string setFile,
        Dictionary<string, (XElement Env, string Dir)> localEnvironments)
    {
        var dir = Path.GetDirectoryName(setFile)!;
        var test = tc.Element(Fots + "test")!;
        var testFile = (string?)test.Attribute("file");
        // Without a static-base-uri in the environment, the static base URI is the file holding
        // the query's text (the catalogue's schema): the test set's, or the test's own file, as
        // in Saxonica's runner.
        var queryFile = testFile is null ? setFile : Path.Combine(dir, testFile);
        var xpath = testFile is null ? test.Value : File.ReadAllText(Path.Combine(dir, testFile));
        var modules = tc.Elements(Fots + "module")
            .Select(m => ((string)m.Attribute("uri")!, (string?)m.Attribute("location"), Path.Combine(dir, (string)m.Attribute("file")!)))
            .ToList();
        var result = tc.Element(Fots + "result")!.Elements().First();

        (XElement Env, string Dir) env;
        var envElement = tc.Element(Fots + "environment");
        var envRef = (string?)envElement?.Attribute("ref");
        if (envElement is not null && envRef is null)
        {
            env = (envElement, dir);
        }
        else if (envRef is not null && localEnvironments.TryGetValue(envRef, out var local))
        {
            env = local;
        }
        else if (envRef is not null && _globalEnvironments.TryGetValue(envRef, out var global))
        {
            env = (global, _suite);
        }
        else if (envRef is null)
        {
            env = (new XElement(Fots + "environment"), dir);
        }
        else
        {
            return new TestResult(name, Outcome.NotRun, "unknown environment " + envRef);
        }

        TestEnvironment environment;
        try
        {
            environment = TestEnvironment.Make(_config, env.Env, env.Dir, queryFile);
        }
        catch (DriverException e)
        {
            return new TestResult(name, Outcome.NotRun, e.Message);
        }

        try
        {
            environment.RegisterCollections();
            var actual = _xquery
                ? EvaluateQuery(environment, xpath, modules, NeedsSerialization(result))
                : Evaluate(environment, xpath);
            var (ok, why) = Check(result, actual, environment);
            return new TestResult(name, ok ? Outcome.Pass : Outcome.Fail, why);
        }
        catch (DriverException e)
        {
            return new TestResult(name, Outcome.NotRun, e.Message);
        }
        catch (XPathException e)
        {
            // Checking the result failed, as asking for the string value of a function does.
            return new TestResult(name, Outcome.Fail, "checking the result: " + e.Message);
        }
        finally
        {
            environment.UnregisterCollections();
        }
    }

    // Compiles and runs the test, giving its items or the error code (or the exception, when
    // the port fails with something that isn't an XPath error).
    private static Actual Evaluate(TestEnvironment env, string xpath)
    {
        try
        {
            var evaluator = env.MakeEvaluator();
            var expression = evaluator.CreateExpression(xpath);
            var context = expression.CreateDynamicContext(env.ContextItem);
            env.BindVariables(context);
            env.RegisterDocuments(context);
            return new Actual(expression.Evaluate(context), null, null);
        }
        catch (XPathException e)
        {
            return new Actual([], e.ErrorCodeQName?.LocalPart ?? "(no code)", e.Message);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            return new Actual([], null, e.GetType().Name + ": " + e.Message);
        }
    }

    // Whether an assertion looks at the query's serialized result.
    private static bool NeedsSerialization(XElement assertion) =>
        assertion.DescendantsAndSelf().Any(a => a.Name.LocalName is "serialization-matches" or "assert-serialization-error");

    // Compiles and runs the test as a query, giving its items or the error code; and, when
    // serialized is set, the result serialized with the query's own serialization parameters.
    private Actual EvaluateQuery(TestEnvironment env, string query, List<(string Uri, string? Location, string File)> modules,
        bool serialized)
    {
        try
        {
            var sqc = env.MakeQueryContext();
            if (modules.Count > 0)
            {
                sqc.ModuleUriResolver = new TestModuleResolver(modules);
            }
            var expression = sqc.CompileQuery(env.WithDecimalFormats(query));
            var dqc = new DynamicQueryContext(_config);
            if (env.ContextItem is not null)
            {
                dqc.SetContextItem(env.ContextItem);
            }
            env.SetParameters(dqc);
            env.RegisterGlobalDocuments();
            try
            {
                var items = new List<IItem>();
                var iterator = expression.Iterator(dqc);
                for (var item = iterator.Next(); item is not null; item = iterator.Next())
                {
                    items.Add(item);
                }
                return new Actual(items, null, null) { Serialization = serialized ? Serialize(expression, dqc) : null };
            }
            finally
            {
                env.UnregisterGlobalDocuments();
            }
        }
        catch (XPathException e)
        {
            return new Actual([], e.ErrorCodeQName?.LocalPart ?? "(no code)", e.Message);
        }
        catch (SaxonApiException e)
        {
            // The serializer's errors (an unknown encoding or normalization form).
            return new Actual([], e.ErrorCode?.LocalName ?? "(no code)", e.Message);
        }
        catch (DriverException)
        {
            throw;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            return new Actual([], null, e.GetType().Name + ": " + e.Message);
        }
    }

    // Runs the query again, serialized as its prolog's output declarations say, as Saxonica's
    // driver does for the serialization assertions (a serialization error is the query's error).
    private string Serialize(XQueryExpression expression, DynamicQueryContext dqc)
    {
        var exec = expression.Executable;
        var pipe = _config.MakePipelineConfiguration();
        pipe.SetHostLanguage(HostLanguage.XQuery, exec.TopLevelPackage!.HostLanguageVersion);
        using var writer = new StringWriter(CultureInfo.InvariantCulture);
        var serializer = new Processor(_config).NewSerializer(writer);
        serializer.SetOutputProperty(Serializer.Property.SaxonSpecVersion, "3.1");
        expression.Run(dqc, serializer.GetReceiver(pipe, exec.PrimarySerializationProperties));
        return writer.ToString();
    }

    private static (bool Ok, string Why) Check(XElement assertion, Actual actual, TestEnvironment env)
    {
        var kind = assertion.Name.LocalName;
        if (kind == "error")
        {
            var code = (string)assertion.Attribute("code")!;
            if (actual.ErrorCode is null)
            {
                return (false, "expected error " + code + ", got " + actual.Describe());
            }
            // As Saxonica's driver, a different error code still passes.
            return (true, actual.ErrorCode == code || code == "*" ? "" : "error " + actual.ErrorCode + ", expected " + code);
        }
        switch (kind)
        {
            case "all-of":
                foreach (var a in assertion.Elements())
                {
                    var (ok, why) = Check(a, actual, env);
                    if (!ok)
                    {
                        return (false, why);
                    }
                }
                return (true, "");
            case "any-of":
                {
                    var reasons = new List<string>();
                    foreach (var a in assertion.Elements())
                    {
                        var (ok, why) = Check(a, actual, env);
                        if (ok)
                        {
                            return (true, "");
                        }
                        reasons.Add(why);
                    }
                    return (false, string.Join("; ", reasons));
                }
            case "not":
                {
                    var (ok, _) = Check(assertion.Elements().First(), actual, env);
                    return (!ok, ok ? "the negated assertion held" : "");
                }
            default:
                break;
        }
        if (kind == "assert-serialization-error" && actual.ErrorCode is not null)
        {
            // The query failed before serializing (as with a bad serialization option): like
            // an expected error, a different code still passes.
            var code = (string)assertion.Attribute("code")!;
            return (true, actual.ErrorCode == code ? "" : "error " + actual.ErrorCode + ", expected " + code);
        }
        if (actual.Message is not null)
        {
            return (false, "expected " + kind + ", got " + actual.Describe());
        }
        var items = actual.Items;
        var text = assertion.Value;
        switch (kind)
        {
            case "assert-empty":
                return Expect(items.Count == 0, kind, actual);
            case "assert-true":
            case "assert-false":
                return Expect(items.Count == 1 && items[0] is BooleanValue b && b.BoolValue == (kind == "assert-true"),
                    kind, actual);
            case "assert-count":
                return Expect(items.Count == int.Parse(text.Trim(), CultureInfo.InvariantCulture), kind + " " + text, actual);
            case "assert-string-value":
                {
                    var got = string.Join(" ", items.Select(i => i.StringValue));
                    var expected = text;
                    if ((string?)assertion.Attribute("normalize-space") is "true" or "1")
                    {
                        got = NormalizeSpace(got);
                        expected = NormalizeSpace(expected);
                    }
                    return Expect(got == expected, "assert-string-value \"" + text + "\"", actual);
                }
            case "assert-type":
                return Expect(Holds(env, "$result instance of " + text, items), "assert-type " + text, actual);
            case "assert":
                return Expect(Holds(env, text, items), "assert " + text, actual);
            case "assert-eq":
                return Expect(items.Count == 1 && Holds(env,
                    "let $e := (" + text + ") return ($result eq $e or ($result ne $result and $e ne $e))", items),
                    "assert-eq " + text, actual);
            case "assert-deep-eq":
            case "assert-permutation":
                {
                    var expected = Evaluate(env, text);
                    if (expected.Message is not null)
                    {
                        throw new DriverException(kind + " whose expected value fails: " + expected.Message);
                    }
                    return Expect(kind == "assert-deep-eq"
                            ? DeepEqual(env, items, expected.Items)
                            : SamePermutation(env, items, expected.Items),
                        kind + " " + text, actual);
                }
            case "assert-xml":
                {
                    var expected = text;
                    if ((string?)assertion.Attribute("file") is { } file)
                    {
                        // As Saxonica's driver: the file's text, without an XML declaration.
                        expected = File.ReadAllText(new Uri(new Uri(assertion.BaseUri), file).LocalPath).Replace("\r\n", "\n", StringComparison.Ordinal);
                        if (expected.StartsWith("<?xml", StringComparison.Ordinal))
                        {
                            expected = expected[(expected.IndexOf("?>", StringComparison.Ordinal) + 2)..];
                        }
                        expected = expected.Trim();
                    }
                    var got = SerializeXml(env, items);
                    return Expect(got is not null && (got == expected || SameXml(env, got, expected)), "assert-xml " + expected, actual);
                }
            case "serialization-matches":
                {
                    // As Saxonica's driver: the regex (XPath 3.0 syntax, with the assertion's
                    // flags) matches somewhere in the result serialized as the query says.
                    if (actual.Serialization is null)
                    {
                        throw new DriverException("serialization-matches without a serialized result");
                    }
                    var regex = env.Configuration.CompileRegularExpression(StringView.Of(text).Tidy(),
                        (string?)assertion.Attribute("flags") ?? "", "XP30", null);
                    return Expect(regex.ContainsMatch(StringView.Of(actual.Serialization).Tidy()),
                        "serialization-matches " + text, actual with { Items = [new StringValue(actual.Serialization)] });
                }
            case "assert-serialization-error":
                // Serialized without an error.
                return (false, "expected serialization error " + (string)assertion.Attribute("code")! + ", got " + actual.Describe());
            default:
                throw new DriverException("assertion " + kind);
        }
    }

    // The items serialized as XML without a declaration, as assert-xml compares them; null if
    // they can't be serialized.
    private static string? SerializeXml(TestEnvironment env, IList<IItem> items)
    {
        try
        {
            var evaluator = env.MakeEvaluator();
            var v = evaluator.StaticContext.DeclareVariable(NamespaceUri.Null, "result");
            var expression = evaluator.CreateExpression("serialize($result, map{'method':'xml','omit-xml-declaration':true()})");
            var context = expression.CreateDynamicContext(null);
            env.BindVariables(context);
            context.SetVariable(v, new SequenceExtent<IItem>(items.ToList()));
            var result = expression.Evaluate(context);
            return result.Count == 1 ? result[0].StringValue : null;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            return null;
        }
    }

    // Whether two serialized XML fragments are the same once parsed, by fn:deep-equal. Like
    // Saxonica's driver, this ignores namespace prefixes (deep-equal compares expanded names).
    // Whitespace before and after the fragments is ignored: the catalog's expected results are
    // often laid out with it.
    private static bool SameXml(TestEnvironment env, string got, string expected) =>
        HoldsFor(env, "deep-equal(parse-xml-fragment($a), parse-xml-fragment($b))",
            ("a", [new StringValue(got.Trim())]), ("b", [new StringValue(expected.Trim())]));

    private static (bool, string) Expect(bool ok, string what, Actual actual) =>
        (ok, ok ? "" : "expected " + what + ", got " + actual.Describe());

    private static string NormalizeSpace(string s) =>
        string.Join(" ", s.Split([' ', '\t', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries));

    // Whether an XPath expression with $result bound to the items is true; an error is false.
    // A result of one item is also the context item, as assertions such as modules-32's
    // "/result/impl = 'hello'" expect.
    private static bool Holds(TestEnvironment env, string xpath, IList<IItem> items) =>
        HoldsFor(env, xpath, items.Count == 1 ? items[0] : null, ("result", items));

    private static bool HoldsFor(TestEnvironment env, string xpath, params (string Name, IList<IItem> Value)[] variables) =>
        HoldsFor(env, xpath, null, variables);

    private static bool HoldsFor(TestEnvironment env, string xpath, IItem? contextItem, params (string Name, IList<IItem> Value)[] variables)
    {
        try
        {
            var evaluator = env.MakeEvaluator();
            var declared = variables.Select(v => (Var: evaluator.StaticContext.DeclareVariable(NamespaceUri.Null, v.Name), v.Value)).ToList();
            var expression = evaluator.CreateExpression(xpath);
            var context = expression.CreateDynamicContext(contextItem);
            env.BindVariables(context);
            foreach (var (v, value) in declared)
            {
                context.SetVariable(v, new SequenceExtent<IItem>(value.ToList()));
            }
            return expression.EffectiveBooleanValue(context);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            return false;
        }
    }

    // Two atomic items are the same if eq says so, or both are NaN (QT3's deep-equal of atomics).
    private static bool SameAtomic(TestEnvironment env, IItem a, IItem b) =>
        a is AtomicValue && b is AtomicValue &&
        HoldsFor(env, "$a eq $b or ($a ne $a and $b ne $b)", ("a", [a]), ("b", [b]));

    // Two sequences are the same if fn:deep-equal says so.
    private static bool DeepEqual(TestEnvironment env, IList<IItem> actual, IList<IItem> expected) =>
        HoldsFor(env, "deep-equal($a, $b)", ("a", actual), ("b", expected));

    private static bool SamePermutation(TestEnvironment env, IList<IItem> actual, IList<IItem> expected)
    {
        if (actual.Any(i => i is not AtomicValue) || expected.Any(i => i is not AtomicValue))
        {
            throw new DriverException("assert-permutation on non-atomic items");
        }
        if (actual.Count != expected.Count)
        {
            return false;
        }
        var left = expected.ToList();
        foreach (var item in actual)
        {
            var i = left.FindIndex(e => SameAtomic(env, item, e));
            if (i < 0)
            {
                return false;
            }
            left.RemoveAt(i);
        }
        return true;
    }

    private sealed record Actual(IList<IItem> Items, string? ErrorCode, string? Message)
    {
        /// <summary>The query's result serialized with its own parameters, when an assertion needs it.</summary>
        public string? Serialization { get; init; }

        public string Describe()
        {
            if (ErrorCode is not null)
            {
                return "error " + ErrorCode + " (" + Message + ")";
            }
            if (Message is not null)
            {
                return Message;
            }
            var shown = string.Join(", ", Items.Take(5).Select(i => i is AtomicValue a
                ? a.StringValue + " as " + a.ItemType
                : i is IFunctionItem f ? f.Description : i.GetType().Name + " " + i.StringValue));
            return "(" + shown + (Items.Count > 5 ? ", …" : "") + ")";
        }
    }
}

/// <summary>The driver can't run a test case yet; the message says what it lacks.</summary>
internal sealed class DriverException(string message) : Exception(message);

/// <summary>A test case's environment: context item, namespaces, variables and base URI.</summary>
internal sealed class TestEnvironment
{
    private static readonly NamespaceUri Map = NamespaceUri.Of("http://www.w3.org/2005/xpath-functions/map");
    private static readonly NamespaceUri Array = NamespaceUri.Of("http://www.w3.org/2005/xpath-functions/array");

    private readonly Configuration _config;
    private readonly List<(string Prefix, NamespaceUri Uri)> _namespaces = [];
    // Declared: whether the query declares the variable itself (an XQuery test's declared="true").
    private readonly List<(string Name, IList<IItem> Value, bool Declared)> _variables = [];
    private readonly List<(XPathVariable Var, IList<IItem> Value)> _bound = [];
    private string _baseUri = "";
    private string? _defaultCollation;
    private readonly Dictionary<string, string> _resources = [];
    private readonly List<(ITreeInfo Doc, string Uri)> _documents = [];
    private readonly List<XElement> _decimalFormats = [];
    private readonly List<(XElement Collection, string Dir)> _collections = [];
    private readonly List<string> _registeredCollections = [];

    private TestEnvironment(Configuration config) => _config = config;

    public IItem? ContextItem { get; private set; }

    /// <summary>Sets up an environment element, whose files are relative to dir.</summary>
    public static TestEnvironment Make(Configuration config, XElement env, string dir, string testFile)
    {
        var e = new TestEnvironment(config) { _baseUri = new Uri(testFile).AbsoluteUri };
        foreach (var child in env.Elements())
        {
            switch (child.Name.LocalName)
            {
                case "description":
                case "created":
                case "modified":
                    break;
                case "namespace":
                    e._namespaces.Add(((string)child.Attribute("prefix")!, NamespaceUri.Of((string)child.Attribute("uri")!)));
                    break;
                case "static-base-uri":
                    var uri = (string?)child.Attribute("uri");
                    if (uri is null or "#UNDEFINED")
                    {
                        throw new DriverException("environment with an undefined static base URI");
                    }
                    e._baseUri = uri;
                    break;
                case "source":
                    e.AddSource(child, dir);
                    break;
                case "param":
                    e.AddParam(child);
                    break;
                case "collation":
                    e.AddCollation(child);
                    break;
                case "decimal-format":
                    e._decimalFormats.Add(child);
                    break;
                case "collection":
                    e._collections.Add((child, dir));
                    break;
                case "resource":
                    // A resource read by its URI (unparsed-text and its relatives): the file it is
                    // A relative URI is relative to the environment's file.
                    var resourceUri = new Uri(new Uri(Path.Combine(dir, "x")), (string)child.Attribute("uri")!).AbsoluteUri;
                    e._resources[resourceUri] = Path.Combine(dir, (string)child.Attribute("file")!);
                    break;
                default:
                    throw new DriverException("environment with " + child.Name.LocalName);
            }
        }
        return e;
    }

    private void AddSource(XElement source, string dir)
    {
        if ((string?)source.Attribute("validation") is "strict" or "lax")
        {
            throw new DriverException("environment with a validated source");
        }
        var role = (string?)source.Attribute("role");
        var file = (string?)source.Attribute("file");
        if (file is null)
        {
            throw new DriverException("environment with a source that isn't a file");
        }
        var path = Path.Combine(dir, file);
        // A source with a URI is read with that URI, relative to the environment's file, as its
        // base URI, as in Saxonica's runner.
        var baseUri = source.Attribute("uri") is { } u
            ? new Uri(new Uri(Path.Combine(dir, "x")), (string)u).AbsoluteUri
            : new Uri(path).AbsoluteUri;
        IItem doc;
        try
        {
            using var stream = File.OpenRead(path);
            doc = _config.BuildDocumentTree(stream, baseUri).RootNode;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            throw new DriverException("environment whose source the tree builder can't read (" + ex.GetType().Name + ")");
        }
        // As Saxon's Controller does for the context item and global parameters, the document
        // goes into the document pool, under its URI, so that doc() and document-uri() find it.
        _documents.Add((((INodeInfo)doc).TreeInfo, (string?)source.Attribute("uri") ?? new Uri(path).AbsoluteUri));
        // A source with a URI can also be read through the resource resolver by that URI (as
        // fn:transform's stylesheet-location reads it), as in Saxonica's runner.
        if (source.Attribute("uri") is { } sourceUri)
        {
            _resources[new Uri(new Uri(Path.Combine(dir, "x")), (string)sourceUri).AbsoluteUri] = path;
        }
        if (role == ".")
        {
            ContextItem = doc;
        }
        else if (role is not null && role.StartsWith('$'))
        {
            _variables.Add((role[1..], [doc], false));
        }
        else if (role is not null)
        {
            throw new DriverException("environment with a source of role " + role);
        }
    }

    // The catalogue's own case-blind collation, which the tests use with ASCII letters.
    private const string CaseBlind = "http://www.w3.org/2010/09/qt-fots-catalog/collation/caseblind";

    private void AddCollation(XElement collation)
    {
        var uri = (string)collation.Attribute("uri")!;
        if (uri == CaseBlind)
        {
            _config.RegisterCollation(uri, new CompareInfoCollator(
                uri, CultureInfo.InvariantCulture.CompareInfo, CollationStrength.Secondary));
        }
        if (_config.GetCollation(uri) is null)
        {
            throw new DriverException("environment with an unknown collation");
        }
        if ((string?)collation.Attribute("default") == "true")
        {
            _defaultCollation = uri;
        }
    }

    private void AddParam(XElement param)
    {
        var name = (string)param.Attribute("name")!;
        var select = (string?)param.Attribute("select");
        if (name.Contains(':', StringComparison.Ordinal) || select is null)
        {
            throw new DriverException("environment with a param the driver can't set");
        }
        try
        {
            var evaluator = MakeEvaluator();
            var expression = evaluator.CreateExpression(select);
            var context = expression.CreateDynamicContext(null);
            BindVariables(context);
            _variables.Add((name, expression.Evaluate(context), (string?)param.Attribute("declared") == "true"));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            throw new DriverException("environment whose param fails (" + ex.GetType().Name + ")");
        }
    }

    /// <summary>Puts the environment's documents in the evaluation's document pool.</summary>
    public void RegisterDocuments(XPathDynamicContext context)
    {
        var pool = context.XPathContextObject.Controller!.DocumentPool;
        foreach (var (doc, uri) in _documents)
        {
            var key = new DocumentKey(uri);
            if (pool.Find(key) is null)
            {
                pool.Add(doc, key);
            }
        }
    }

    /// <summary>An evaluator with this environment's namespaces, base URI and variables declared.</summary>
    public XPathEvaluator MakeEvaluator()
    {
        ((SuiteResources)_config.ResourceResolver!).Files = _resources;
        var evaluator = new XPathEvaluator(_config);
        var ic = evaluator.StaticContext;
        ic.WarningHandler = (message, code, location) => { };
        ic.DeclareNamespace("fn", NamespaceUri.Fn);
        ic.DeclareNamespace("math", NamespaceUri.Math);
        ic.DeclareNamespace("map", Map);
        ic.DeclareNamespace("array", Array);
        ic.DeclareNamespace("err", NamespaceUri.Err);
        ic.DeclareNamespace("xsi", NamespaceUri.SchemaInstance);
        foreach (var (prefix, uri) in _namespaces)
        {
            ic.DeclareNamespace(prefix, uri);
        }
        ic.BaseUri = _baseUri;
        if (_defaultCollation is not null)
        {
            ic.DefaultCollationName = _defaultCollation;
        }
        if (_decimalFormats.Count > 0)
        {
            // As XQuery's "declare decimal-format": an error in the declarations is the test's result.
            var dfm = new DecimalFormatManager(HostLanguage.XPath, 31);
            foreach (var df in _decimalFormats)
            {
                var name = (string?)df.Attribute("name");
                var symbols = name is null
                    ? dfm.DefaultDecimalFormat
                    : dfm.ObtainNamedDecimalFormat(DecimalFormatName(df, name));
                foreach (var attribute in df.Attributes())
                {
                    if (attribute.Name.LocalName != "name" && attribute.Name.Namespace == XNamespace.None)
                    {
                        symbols.SetProperty(attribute.Name.LocalName, StringView.Of(attribute.Value), 0);
                    }
                }
            }
            dfm.CheckConsistency();
            ic.DecimalFormatManager = dfm;
        }
        _bound.Clear();
        foreach (var (name, value, _) in _variables)
        {
            _bound.Add((ic.DeclareVariable(NamespaceUri.Null, name), value));
        }
        return evaluator;
    }

    /// <summary>
    /// A static context for a query, with this environment's namespaces, base URI and collation,
    /// and its variables that the query doesn't declare itself declared with their values.
    /// </summary>
    public StaticQueryContext MakeQueryContext()
    {
        ((SuiteResources)_config.ResourceResolver!).Files = _resources;
        var sqc = new StaticQueryContext(_config)
        {
            BaseUri = _baseUri,
            WarningHandler = (message, code, location) => { },
        };
        foreach (var (prefix, uri) in _namespaces)
        {
            sqc.DeclareNamespace(prefix, uri);
        }
        if (_defaultCollation is not null)
        {
            sqc.DeclareDefaultCollation(_defaultCollation);
        }
        foreach (var (name, value, declared) in _variables)
        {
            if (!declared)
            {
                sqc.DeclareGlobalVariable(new StructuredQName("", NamespaceUri.Null, name), SequenceType.AnySequence,
                    new SequenceExtent<IItem>(value.ToList()), false);
            }
        }
        return sqc;
    }

    /// <summary>The configuration the environment is set up in.</summary>
    public Configuration Configuration => _config;

    /// <summary>
    /// The query with the environment's decimal formats declared in its prolog, as Saxonica's
    /// driver does (a static context for queries has no decimal formats of its own): after a
    /// version declaration, if it has one. An inconsistent declaration is the test's error.
    /// </summary>
    public string WithDecimalFormats(string query)
    {
        if (_decimalFormats.Count == 0)
        {
            return query;
        }
        var declarations = new System.Text.StringBuilder();
        foreach (var df in _decimalFormats)
        {
            var name = (string?)df.Attribute("name");
            declarations.Append(name is null ? "declare default decimal-format" : "declare decimal-format " + DecimalFormatName(df, name).EQName);
            foreach (var attribute in df.Attributes())
            {
                if (attribute.Name.LocalName != "name" && attribute.Name.Namespace == XNamespace.None)
                {
                    declarations.Append(' ').Append(attribute.Name.LocalName).Append("=\"")
                        .Append(attribute.Value.Replace("&", "&amp;", StringComparison.Ordinal).Replace("\"", "&quot;", StringComparison.Ordinal))
                        .Append('"');
                }
            }
            declarations.Append(";\n");
        }
        var version = VersionDeclaration.Match(query);
        return version.Success
            ? query[..version.Length] + "\n" + declarations + query[version.Length..]
            : declarations + query;
    }

    // A version declaration at the start of a query, after any whitespace and comments.
    private static readonly System.Text.RegularExpressions.Regex VersionDeclaration =
        new(@"\A(?:\s|\(:[\s\S]*?:\))*xquery\s+(?:version|encoding)\b[^;]*;", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    /// <summary>Gives the external variables a query declares itself their values.</summary>
    public void SetParameters(DynamicQueryContext dqc)
    {
        foreach (var (name, value, declared) in _variables)
        {
            if (declared)
            {
                dqc.SetParameter(new StructuredQName("", NamespaceUri.Null, name), new SequenceExtent<IItem>(value.ToList()));
            }
        }
    }

    /// <summary>
    /// Puts the environment's documents in the configuration's global document pool, where
    /// doc() finds them, for one query; <see cref="UnregisterGlobalDocuments"/> takes them out.
    /// </summary>
    public void RegisterGlobalDocuments()
    {
        foreach (var (doc, uri) in _documents)
        {
            if (_config.GlobalDocumentPool.Find(uri) is null)
            {
                _config.GlobalDocumentPool.Add(doc, uri);
            }
        }
    }

    // The URI the driver gives an environment's default collection (uri="").
    private const string DefaultCollectionUri = "http://www.w3.org/2010/09/qt-fots-catalog/default-collection";

    /// <summary>
    /// Registers the environment's collections with the configuration, for one test;
    /// <see cref="UnregisterCollections"/> takes them out. A collection's sources are parsed,
    /// with their URIs as base URIs, and its queries run, as Saxonica's runner does.
    /// </summary>
    public void RegisterCollections()
    {
        foreach (var (collection, dir) in _collections)
        {
            var uriAttr = (string?)collection.Attribute("uri") ?? "";
            var items = new List<IItem>();
            foreach (var child in collection.Elements())
            {
                switch (child.Name.LocalName)
                {
                    case "source":
                        var file = (string?)child.Attribute("file") ?? throw new DriverException("collection with a source that isn't a file");
                        if (file.Contains('#'))
                        {
                            throw new DriverException("collection with a source that is a fragment");
                        }
                        var path = Path.Combine(dir, file);
                        var docUri = child.Attribute("uri") is { } u
                            ? new Uri(new Uri(Path.Combine(dir, "x")), (string)u).AbsoluteUri
                            : new Uri(path).AbsoluteUri;
                        using (var stream = File.OpenRead(path))
                        {
                            var doc = _config.BuildDocumentTree(stream, docUri).RootNode;
                            items.Add(doc);
                            if ((string?)child.Attribute("role") == ".")
                            {
                                ContextItem = doc;
                            }
                        }
                        break;
                    case "query":
                        ((SuiteResources)_config.ResourceResolver!).Files = _resources;
                        var sqc = new StaticQueryContext(_config) { BaseUri = new Uri(Path.Combine(dir, "x")).AbsoluteUri };
                        var iterator = sqc.CompileQuery(child.Value).Iterator(new DynamicQueryContext(_config));
                        for (var item = iterator.Next(); item is not null; item = iterator.Next())
                        {
                            items.Add(item);
                        }
                        break;
                    case "description":
                    case "created":
                    case "modified":
                        break;
                    default:
                        throw new DriverException("collection with " + child.Name.LocalName);
                }
            }
            // Saxon writes file:/x where System.Uri writes file:///x, so a file collection is
            // registered under both.
            var uris = new List<string>();
            if (uriAttr.Length == 0)
            {
                uris.Add(DefaultCollectionUri);
                _config.DefaultCollection = DefaultCollectionUri;
            }
            else
            {
                var absolute = new Uri(new Uri(Path.Combine(dir, "x")), uriAttr).AbsoluteUri;
                uris.Add(absolute);
                if (absolute.StartsWith("file:///", StringComparison.Ordinal))
                {
                    uris.Add("file:/" + absolute["file:///".Length..]);
                }
            }
            foreach (var uri in uris)
            {
                var resources = items.Select((item, i) => (IResource)new Saxon.Resource.SuppliedItemResource(
                    () => item, item is INodeInfo node ? node.SystemId : uri + "#" + i)).ToList();
                _config.RegisterCollection(uri, new Saxon.Resource.ExplicitCollection(_config, uri, resources));
                _registeredCollections.Add(uri);
            }
        }
    }

    /// <summary>Takes the environment's collections out of the configuration.</summary>
    public void UnregisterCollections()
    {
        foreach (var uri in _registeredCollections)
        {
            _config.RegisterCollection(uri, null);
        }
        _registeredCollections.Clear();
        _config.DefaultCollection = null;
    }

    /// <summary>Takes the environment's documents out of the global document pool.</summary>
    public void UnregisterGlobalDocuments()
    {
        foreach (var (doc, _) in _documents)
        {
            _config.GlobalDocumentPool.Discard(doc);
        }
    }

    // A decimal format's name, whose prefix is declared on the catalogue's element.
    private static StructuredQName DecimalFormatName(XElement df, string name)
    {
        var colon = name.IndexOf(':', StringComparison.Ordinal);
        if (colon < 0)
        {
            return new StructuredQName("", NamespaceUri.Null, name);
        }
        var prefix = name[..colon];
        var uri = df.GetNamespaceOfPrefix(prefix) ?? throw new DriverException("decimal format with an undeclared prefix");
        return new StructuredQName(prefix, NamespaceUri.Of(uri.NamespaceName), name[(colon + 1)..]);
    }

    /// <summary>Gives the variables declared by the last <see cref="MakeEvaluator"/> their values.</summary>
    public void BindVariables(XPathDynamicContext context)
    {
        foreach (var (v, value) in _bound)
        {
            context.SetVariable(v, new SequenceExtent<IItem>(value.ToList()));
        }
    }
}

/// <summary>The environment variables QT3's tests ask for: QTTEST, QTTEST2 and QTTESTEMPTY.</summary>
internal sealed class FixedEnvironmentVariables : IEnvironmentVariableResolver
{
    private static readonly Dictionary<string, string> Variables = new()
    {
        ["QTTEST"] = "42",
        ["QTTEST2"] = "other",
        ["QTTESTEMPTY"] = "",
    };

    public ISet<string> GetAvailableEnvironmentVariables() => new HashSet<string>(Variables.Keys);

    public string? GetEnvironmentVariable(string name) => Variables.TryGetValue(name, out var v) ? v : null;
}

/// <summary>
/// The resources of the current test's environment, which are read by URI (as
/// <c>unparsed-text()</c> does) from the suite's files.
/// </summary>
internal sealed class SuiteResources : IResourceResolver
{
    /// <summary>The current environment's resources: each URI's file.</summary>
    public IReadOnlyDictionary<string, string> Files { get; set; } = new Dictionary<string, string>();

    public Source? Resolve(ResourceRequest request)
    {
        // Saxon writes file:/a/b where System.Uri writes file:///a/b.
        var key = request.Uri;
        if (key is not null && key.StartsWith("file:/", StringComparison.Ordinal) && !key.StartsWith("file://", StringComparison.Ordinal))
        {
            key = "file://" + key.Substring(5);
        }
        if (key is null || !Files.TryGetValue(key, out var file))
        {
            return null;
        }
        return new StreamSource(File.OpenRead(file), request.Uri);
    }
}

/// <summary>A logger that drops every message.</summary>
internal sealed class SilentLogger : Logger
{
    public override void Println(string message, int severity)
    {
    }
}

// Gives the library modules a test case lists for a module namespace: those whose location
// matches a location hint, if any do, or else all of them; null, for the standard resolver,
// when it lists none.
internal sealed class TestModuleResolver(List<(string Uri, string? Location, string File)> modules) : IModuleUriResolver
{
    public StreamSource[]? Resolve(string? moduleUri, string? baseUri, string[] locations)
    {
        var candidates = modules.Where(m => m.Uri == moduleUri).ToList();
        var located = candidates
            .Where(m => m.Location is not null && locations.Any(h => h == m.Location || h.EndsWith("/" + m.Location, StringComparison.Ordinal)))
            .ToList();
        if (located.Count > 0)
        {
            candidates = located;
        }
        var sources = candidates
            .Select(m => new StreamSource(File.OpenRead(m.File), new Uri(Path.GetFullPath(m.File)).AbsoluteUri))
            .ToArray();
        return sources.Length == 0 ? null : sources;
    }
}
