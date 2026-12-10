// New in the port: a driver for the W3C XSLT 3.0 test suite (https://github.com/w3c/xslt30-test),
// through the port's stylesheet compiler (Saxon.Style.Compilation) and XsltController. Saxonica
// runs the suite through s9api (and the suite's own runner, runner/run-tests.xsl, through
// fn:transform), neither of which is ported yet, so this is written for the port; it follows
// the runner's rules for which tests apply (runner/saxon/test-saxon-ee.xsl, adjusted for
// Saxon-HE) and how results are checked (runner/assert.xsl).
//
// A first slice: stylesheets and packages, source documents, stylesheet and static parameters,
// initial templates, modes and functions, results as a document, a raw sequence or serialized, and the
// assertions that don't need streaming or schemas. Tests the driver can't set up yet are
// counted as "not run", with the reason.

using System.Xml.Linq;
using Saxon.Api;
using Saxon.Event;
using Saxon.Expr;
using Saxon.Expr.Instruct;
using Saxon.Expr.Parser;
using Saxon.Lib;
using Saxon.Om;
using Saxon.Serialize;
using Saxon.Str;
using Saxon.Style;
using Saxon.Sxpath;
using Saxon.Trans;
using Saxon.Tree.Tiny;
using Saxon.Type.Coercion;
using Saxon.Value;
using ResourceRequest = Saxon.Lib.ResourceRequest;

namespace Saxon.Xslt30;

/// <summary>What a test case gave.</summary>
internal enum Outcome
{
    Pass,
    Fail,

    /// <summary>The test case is for another XSLT version or an optional feature Saxon-HE lacks.</summary>
    NotApplicable,

    /// <summary>The driver can't set up the test case or check its result yet.</summary>
    NotRun,
}

/// <summary>One test case's outcome, with why when it didn't pass.</summary>
internal sealed record TestResult(string Name, Outcome Outcome, string Reason);

/// <summary>A test set's outcomes.</summary>
internal sealed record TestSetResult(string Name, IReadOnlyList<TestResult> Results)
{
    public int Count(Outcome outcome) => Results.Count(r => r.Outcome == outcome);
}

/// <summary>A test case the driver can't run yet.</summary>
internal sealed class DriverException(string message) : Exception(message);

/// <summary>Runs XSLT 3.0 test sets through the port's stylesheet compiler.</summary>
internal sealed class XsltDriver
{
    private static readonly XNamespace Cat = "http://www.w3.org/2012/10/xslt-test-catalog";

    // The dependencies Saxon-HE satisfies, as runner/saxon/test-saxon-ee.xsl lists Saxon-EE's,
    // without schema awareness and streaming (XSD_1.1 is handled in NotApplicable); the first
    // match wins, and a dependency that isn't listed isn't satisfied (so its tests aren't run,
    // as in Saxonica's runner).
    private static readonly (string Type, string Value, bool Satisfied)[] SatisfiedDependencies =
    [
        ("year_component_values", "support negative year", true),
        ("year_component_values", "support year above 9999", true),
        ("default_language_for_numbering", "en", true),
        ("default_output_encoding", "UTF-8", true),
        ("combinations_for_numbering", "COPTIC EPACT DIGIT ONE", false),
        ("combinations_for_numbering", "SINHALA ARCHAIC DIGIT ONE", false),
        ("combinations_for_numbering", "MENDE KIKAKUI DIGIT ONE", false),
        ("combinations_for_numbering", "*", true),
        ("feature", "backwards_compatibility", true),
        ("feature", "built_in_derived_types", true),
        // An XmlReader doesn't report the attribute types a DTD declares, or unparsed entities
        // (ARCHITECTURE.md, the tiny tree), so ID attributes declared in a DTD aren't IDs.
        ("feature", "dtd", false),
        ("feature", "disabling_output_escaping", true),
        ("feature", "dynamic_evaluation", true),
        ("feature", "higher_order_functions", true),
        ("feature", "namespace_axis", true),
        ("feature", "schema_aware", false),
        ("feature", "serialization", true),
        ("feature", "streaming", false),
        // System.Xml reads XML 1.0 only.
        ("feature", "XML_1.1", false),
        ("feature", "XPath_3.1", true),
    ];

    // Test cases Saxonica's runner leaves out (runner/saxon/test-saxon-ee.xsl, "exceptions").
    private static readonly HashSet<string> Exceptions = new(StringComparer.Ordinal)
    {
        "copy-3802", "document-1101", "error-0045a", "error-0045b", "error-0045ba", "initial-mode-002",
        "mode-1702a", "mode-1705a", "result-document-0204", "result-document-0303", "result-document-0304",
        "result-document-1401", "result-document-1402", "result-document-1404", "result-document-1405",
        "result-document-1406", "result-document-1407", "streamable-052", "streamable-088", "streamable-089",
        "streamable-090", "streamable-105", "si-fork-815", "si-group-051", "sf-sum-044", "sf-sum-045",
        "sx-arithmetic-001", "sx-arithmetic-002", "use-package-291", "use-package-292", "use-package-293",
        "use-package-294",
    };

    // Test cases that read a resource over the network: the port reads only file: URIs unless an
    // application supplies a resolver (SECURITY.md, ARCHITECTURE.md), so they don't apply.
    private static readonly HashSet<string> NeedNetwork = new(StringComparer.Ordinal)
    {
        "unparsed-text-2003",
    };

    private readonly string _suite;
    private readonly XElement _catalog;

    /// <summary>A driver for the suite in the folder.</summary>
    public XsltDriver(string suite)
    {
        _suite = Path.GetFullPath(suite);
        _catalog = XDocument.Load(Path.Combine(_suite, "catalog.xml"), LoadOptions.SetBaseUri).Root!;
    }

    /// <summary>Runs the named test sets (a trailing * matches a prefix), or all with none named.</summary>
    public IReadOnlyList<TestSetResult> Run(IReadOnlyCollection<string> names)
    {
        var results = new List<TestSetResult>();
        foreach (var setRef in _catalog.Elements(Cat + "test-set"))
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

    private static TestSetResult RunTestSet(string name, string file)
    {
        var set = XDocument.Load(file, LoadOptions.PreserveWhitespace | LoadOptions.SetBaseUri).Root!;
        var dir = Path.GetDirectoryName(file)!;
        var environments = set.Elements(Cat + "environment")
            .Where(e => e.Attribute("name") is not null)
            .ToDictionary(e => (string)e.Attribute("name")!);
        var setDependencies = set.Elements(Cat + "dependencies").Elements().ToList();
        var results = new List<TestResult>();
        foreach (var tc in set.Elements(Cat + "test-case"))
        {
            var tcName = (string)tc.Attribute("name")!;
            var why = NotApplicable(tcName, setDependencies.Concat(tc.Elements(Cat + "dependencies").Elements()))
                ?? NeedsXInclude(tc, environments);
            if (why is not null)
            {
                results.Add(new TestResult(tcName, Outcome.NotApplicable, why));
                continue;
            }
            results.Add(RunWithTimeout(tc, tcName, dir, environments));
        }
        Console.Error.WriteLine($"{name}: {results.Count(r => r.Outcome == Outcome.Pass)} of {results.Count} passed");
        return new TestSetResult(name, results);
    }

    // Whether the test case is left out for Saxon-HE's XSLT 3.0, and why.
    private static string? NotApplicable(string name, IEnumerable<XElement> dependencies)
    {
        if (Exceptions.Contains(name))
        {
            return "left out by Saxonica's runner";
        }
        if (NeedNetwork.Contains(name))
        {
            return "network access";
        }
        foreach (var d in dependencies)
        {
            var type = d.Name.LocalName;
            var value = ((string?)d.Attribute("value") ?? "").Trim();
            var wanted = (string?)d.Attribute("satisfied") != "false";
            if (type == "spec")
            {
                if (!SpecIncludesXslt30(value))
                {
                    return "spec " + value;
                }
                continue;
            }
            if (type == "feature" && value == "XSD_1.1")
            {
                // Satisfied either way: the test runs with the configuration's XSD version set
                // to match, as Saxonica's Xslt30TestSuiteDriverHE does (XsdVersionFor).
                continue;
            }
            var match = SatisfiedDependencies.FirstOrDefault(s => s.Type == type && (s.Value == value || s.Value == "*"));
            if (match.Type is null || match.Satisfied != wanted)
            {
                return type + " " + value + (wanted ? "" : " (not satisfied)");
            }
        }
        return null;
    }

    // A source read with XInclude: the port's parser (System.Xml) has none, as SaxonCS's hasn't
    // (ARCHITECTURE.md), so the test doesn't apply (base-uri-052).
    private static string? NeedsXInclude(XElement tc, Dictionary<string, XElement> environments)
    {
        foreach (var env in tc.Elements(Cat + "environment"))
        {
            var e = env.Attribute("ref") is { } r ? environments.GetValueOrDefault((string)r) : env;
            if (e?.Elements(Cat + "source").Any(src => (string?)src.Attribute("xinclude") == "true") == true)
            {
                return "XInclude";
            }
        }
        return null;
    }

    // Whether a spec dependency such as "XSLT20+" or "XSLT10 XSLT20" includes XSLT 3.0.
    private static bool SpecIncludesXslt30(string value) =>
        value.Split(' ', StringSplitOptions.RemoveEmptyEntries).Any(token => token switch
        {
            "XSLT30" or "XSLT10+" or "XSLT20+" or "XSLT30+" => true,
            _ => false,
        });

    // The XSD version a test asks for with an XSD_1.1 dependency (its own or its test set's):
    // 1.0 when it must not be satisfied, otherwise Saxon's default, 1.1.
    private static int XsdVersionFor(XElement test)
    {
        var testCase = test.Parent!;
        var xsd11 = testCase.Elements(Cat + "dependencies").Concat(testCase.Parent!.Elements(Cat + "dependencies"))
            .Elements(Cat + "feature")
            .FirstOrDefault(f => ((string?)f.Attribute("value") ?? "").Trim() == "XSD_1.1");
        return xsd11 is not null && (string?)xsd11.Attribute("satisfied") == "false" ? Configuration.Xsd10 : Configuration.Xsd11;
    }

    // How long a test may run before it counts as failed (a loop that doesn't end).
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(30);

    // Runs a test on its own thread, with a big stack for deeply recursive stylesheets, and
    // gives up on it (leaving the thread to finish in the background) after the timeout.
    private static TestResult RunWithTimeout(XElement tc, string name, string dir, Dictionary<string, XElement> environments)
    {
        TestResult? result = null;
        var thread = new Thread(() =>
        {
            try
            {
                result = RunTestCase(tc, name, dir, environments);
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                result = new TestResult(name, Outcome.Fail, "driver: " + e.GetType().Name + ": " + e.Message);
            }
        }, 256 * 1024 * 1024)
        {
            IsBackground = true,
        };
        thread.Start();
        return thread.Join(TestTimeout) && result is not null
            ? result
            : new TestResult(name, Outcome.Fail, "timed out after " + TestTimeout.TotalSeconds + "s");
    }

    private static TestResult RunTestCase(XElement tc, string name, string dir, Dictionary<string, XElement> environments)
    {
        try
        {
            var env = GetEnvironment(tc, environments);
            var test = tc.Element(Cat + "test") ?? throw new DriverException("test case with no test element");
            var result = tc.Element(Cat + "result") ?? throw new DriverException("test case with no result element");
            var actual = Execute(test, result, env, dir);
            var assertion = result.Elements().FirstOrDefault() ?? throw new DriverException("result with no assertion");
            var (ok, why) = Check(assertion, actual);
            return new TestResult(name, ok ? Outcome.Pass : Outcome.Fail, why);
        }
        catch (DriverException e)
        {
            return new TestResult(name, Outcome.NotRun, e.Message);
        }
    }

    private static XElement? GetEnvironment(XElement tc, Dictionary<string, XElement> environments)
    {
        var envRef = tc.Element(Cat + "environment");
        if (envRef is null)
        {
            return null;
        }
        var refName = (string?)envRef.Attribute("ref");
        if (refName is null)
        {
            return envRef;
        }
        return environments.TryGetValue(refName, out var env)
            ? env
            : throw new DriverException("environment defined in the catalog");
    }

    // What a transformation gave: a result (a document node, a raw sequence or a serialization),
    // or an error.
    private sealed record Actual(IList<IItem> Result, string? ErrorCode, string? Message, Configuration Config)
    {
        /// <summary>Whether the transformation failed with something other than an XPathException.</summary>
        public bool Crashed { get; init; }

        /// <summary>The result serialized, when the test serializes it or an assertion needs it.</summary>
        public string? Serialized { get; init; }

        /// <summary>The serialization as written, carriage returns included (Serialized drops them).</summary>
        public string? RawSerialized { get; init; }

        /// <summary>The serialized secondary results (xsl:result-document), by absolute URI.</summary>
        public IReadOnlyDictionary<string, StringWriter>? Secondary { get; init; }

        /// <summary>The base output URI, which the URIs of secondary results are relative to.</summary>
        public string? BaseOutputUri { get; init; }

        /// <summary>The folder for the test's results.</summary>
        public string? OutputDirectory { get; init; }

        /// <summary>The serialized result, or else the result's string values.</summary>
        public string SerializedText => Serialized ?? string.Join("", Result.Select(i => i.StringValue));

        public string Describe() => ErrorCode is not null
            ? "error " + ErrorCode + (Message is null ? "" : " (" + Message + ")")
            : Crashed
                ? Message!
                : "result " + Shorten(string.Join(" ", Result.Select(i => i.StringValue)));

        private static string Shorten(string s) => s.Length > 200 ? s[..200] + "..." : s;
    }

    private sealed class CollectingErrorReporter : IErrorReporter
    {
        public string? FirstErrorCode { get; private set; }

        public string? FirstMessage { get; private set; }

        public void Report(IXmlProcessingError processingError)
        {
            if (!processingError.IsWarning && FirstErrorCode is null)
            {
                FirstErrorCode = processingError.ErrorCode?.LocalPart ?? "(no code)";
                FirstMessage = processingError.Message;
            }
        }
    }

    private static Actual Execute(XElement test, XElement resultElement, XElement? env, string dir)
    {
        var config = new Configuration { Logger = new SilentLogger(), XsdVersion = XsdVersionFor(test) };
        var resources = new SuiteResources();
        config.ResourceResolver = resources;
        var scopes = new[] { test, env }.Where(e => e is not null).Select(e => e!).ToList();
        if (scopes.Any(s => s.Element(Cat + "schema") is not null))
        {
            throw new DriverException("schemas");
        }
        foreach (var collection in scopes.SelectMany(s => s.Elements(Cat + "collection")))
        {
            RegisterCollection(config, collection, dir);
        }
        // A principal package is compiled as the stylesheet; secondary packages go in the
        // package library, compiled when a package uses them.
        var stylesheet = scopes.SelectMany(s => s.Elements(Cat + "stylesheet").Concat(s.Elements(Cat + "package")))
            .LastOrDefault(s => (string?)s.Attribute("role") != "secondary");
        var secondaryPackages = scopes.SelectMany(s => s.Elements(Cat + "package"))
            .Where(s => (string?)s.Attribute("role") == "secondary")
            .Select(s => Path.Combine(dir, (string)s.Attribute("file")!))
            .ToList();
        XElement? principalSource = null;
        foreach (var source in env?.Elements(Cat + "source") ?? [])
        {
            if ((string?)source.Attribute("validation") is "strict" or "lax")
            {
                throw new DriverException("validated source");
            }
            if ((string?)source.Attribute("role") == ".")
            {
                principalSource = source;
            }
            if (source.Attribute("uri") is { } uri && source.Attribute("file") is { } file)
            {
                resources.Files[ResolveUri(source, (string)uri, dir)] = Path.Combine(dir, (string)file);
            }
        }
        if (stylesheet is null)
        {
            if (principalSource is not null && (string?)principalSource.Attribute("defines-stylesheet") == "true")
            {
                throw new DriverException("xml-stylesheet processing instruction");
            }
            throw new DriverException("no stylesheet");
        }

        var errors = new CollectingErrorReporter();
        try
        {
            // Secondary packages go in the configuration's package library, so that a
            // stylesheet compiled by fn:transform can use them too.
            foreach (var file in secondaryPackages)
            {
                config.DefaultXsltCompilerInfo.PackageLibrary.AddPackage(new FileInfo(file));
            }
            var info = new CompilerInfo(config.DefaultXsltCompilerInfo) { ErrorReporter = errors };
            foreach (var p in (env?.Elements(Cat + "param") ?? []).Concat(test.Elements(Cat + "param")).Where(IsStatic))
            {
                info.SetParameter(ParamName(p), Evaluate(config, p, (string)p.Attribute("select")!, null));
            }
            var stylesheetFile = Path.Combine(dir, (string)stylesheet.Attribute("file")!);
            PreparedStylesheet pss;
            using (var stream = File.OpenRead(stylesheetFile))
            {
                pss = Compilation.CompileSingletonPackage(config, info,
                    new StreamSource(stream, new Uri(stylesheetFile).AbsoluteUri));
            }

            var output = test.Element(Cat + "output");
            var serialize = (string?)output?.Attribute("serialize") == "yes";
            var raw = !serialize && (string?)output?.Attribute("tree") == "no";
            // As in Saxonica's runner, the result is serialized too when an assertion looks at
            // the serialization.
            var serializationAsserted = resultElement.Descendants().Any(e => e.Name.LocalName is
                "assert-serialization" or "serialization-matches" or "assert-serialization-error");

            // As in Saxonica's runner, the base output URI is principal-output.xml in a folder
            // for the test; secondary results are kept in memory, serialized.
            var outputDirectory = "file:/xslt30-output/" + (string?)test.Parent?.Attribute("name") + "/";
            // An output file in the catalog sets the base output URI, relative to the test set's
            // folder (current-output-uri-014 expects it there). "#absent" asks for no base output URI.
            var outputFile = (string?)output?.Attribute("file");
            var baseOutputUri = outputFile switch
            {
                null => outputDirectory + "principal-output.xml",
                "#absent" => null,
                _ => new Uri(new Uri(Path.Combine(dir, "x")), outputFile).AbsoluteUri,
            };
            var secondary = new Dictionary<string, StringWriter>(StringComparer.Ordinal);

            // Runs the transformation on a new controller, delivering the result to a receiver.
            // The receiver is made again, with the parameters of xsl:result-document, if that
            // writes the principal result.
            void Transform(Func<XsltController, SerializationProperties?, IReceiver> makeReceiver)
            {
                var controller = pss.NewController();
                controller.MessageHandler = _ => { };
                controller.BaseOutputUri = baseOutputUri;
                secondary.Clear();
                controller.ResultDocumentResolver = new InMemoryResultDocumentResolver(secondary);
                controller.PrincipalDestination = (_, props) => makeReceiver(controller, props);
                var parameters = new GlobalParameterSet();
                foreach (var p in test.Elements(Cat + "param").Where(p => !IsStatic(p) && (string?)p.Attribute("tunnel") != "yes"))
                {
                    parameters.Put(ParamName(p), Evaluate(config, p, (string)p.Attribute("select")!, null));
                }
                foreach (var p in (env?.Elements(Cat + "param") ?? []).Where(p => !IsStatic(p)))
                {
                    parameters.Put(ParamName(p), Evaluate(config, p, (string)p.Attribute("select")!, null));
                }

                IItem? sourceDoc = null;
                if (principalSource is not null)
                {
                    sourceDoc = BuildSource(controller, principalSource, dir);
                    // A select attribute picks the context item within the document (mode-1105);
                    // it may choose nothing, such as a stripped text node (strip-space-023).
                    if (principalSource.Attribute("select") is { } sourceSelect)
                    {
                        sourceDoc = Evaluate(config, principalSource, (string)sourceSelect, sourceDoc).Head();
                    }
                    if (sourceDoc is not null)
                    {
                        controller.SetGlobalContextItem(sourceDoc);
                    }
                }
                controller.InitializeController(parameters);

                var initialMode = test.Element(Cat + "initial-mode");
                if (initialMode?.Attribute("name") is { } modeName)
                {
                    controller.SetInitialMode(ResolveModeName((string)modeName, initialMode));
                }

                var initialTemplate = test.Element(Cat + "initial-template");
                // Parameters of the initial template or mode, tunnel or not (initial-template-002).
                var initialParams = (initialTemplate ?? initialMode)?.Elements(Cat + "param").ToList() ?? [];
                foreach (var tunnel in new[] { false, true })
                {
                    var ps = initialParams.Where(p => ((string?)p.Attribute("tunnel") == "yes") == tunnel)
                        .ToDictionary(ParamName, p => (ISequence)Evaluate(config, p, (string)p.Attribute("select")!, null));
                    if (ps.Count > 0)
                    {
                        controller.SetInitialTemplateParameters(ps, tunnel);
                    }
                }

                var receiver = makeReceiver(controller, null);
                var initialFunction = test.Element(Cat + "initial-function");
                if (initialFunction is not null)
                {
                    var arguments = initialFunction.Elements(Cat + "param").Where(p => !IsStatic(p))
                        .Select(p => Evaluate(config, p, (string)p.Attribute("select")!, null)).ToArray();
                    CallFunction(controller, pss, ResolveQNameNoDefault((string)initialFunction.Attribute("name")!, initialFunction),
                        arguments, receiver);
                }
                else if (initialTemplate is not null)
                {
                    controller.CallTemplate(ResolveQNameNoDefault((string)initialTemplate.Attribute("name")!, initialTemplate), receiver);
                }
                else if (initialMode?.Attribute("select") is { } select)
                {
                    controller.ApplyTemplates(Evaluate(config, initialMode, (string)select, sourceDoc), receiver);
                }
                else if (sourceDoc is not null)
                {
                    controller.ApplyTemplates(sourceDoc, receiver);
                }
                else
                {
                    controller.CallTemplate(new StructuredQName("xsl", NamespaceUri.Xslt, "initial-template"), receiver);
                }
            }

            string? serialized = null;
            string? rawSerialized = null;
            if (serialize || serializationAsserted)
            {
                var sw = new StringWriter();
                Transform((c, props) =>
                {
                    sw = new StringWriter();
                    return config.SerializerFactory.GetReceiver(new UnicodeWriterToWriter(sw),
                        props ?? pss.DeclaredSerializationProperties, c.MakePipelineConfiguration());
                });
                rawSerialized = sw.ToString();
                serialized = rawSerialized.Replace("\r", "", StringComparison.Ordinal);
            }

            IList<IItem> result;
            if (serialize)
            {
                result = [new StringValue(serialized!)];
            }
            else if (raw)
            {
                SequenceCollector? collector = null;
                Transform((c, _) => collector = c.AllocateSequenceOutputter());
                result = collector!.List.ToList();
            }
            else
            {
                TinyBuilder? builder = null;
                Transform((c, _) =>
                {
                    builder = new TinyBuilder(c.MakePipelineConfiguration());
                    return new SequenceNormalizerWithSpaceSeparator(builder);
                });
                result = [builder!.CurrentRoot!];
            }
            return new Actual(result, null, null, config)
            {
                Serialized = serialized,
                RawSerialized = rawSerialized,
                Secondary = secondary,
                BaseOutputUri = baseOutputUri,
                OutputDirectory = outputDirectory,
            };
        }
        catch (XPathException e)
        {
            var code = errors.FirstErrorCode ?? e.ErrorCodeQName?.LocalPart ?? "(no code)";
            // XSLT30_STACK=1 also shows where an error was raised.
            var detail = Environment.GetEnvironmentVariable("XSLT30_STACK") == "1" ? "\n" + e.StackTrace : "";
            return new Actual([], code, (errors.FirstMessage ?? e.Message) + detail, config);
        }
        catch (DriverException)
        {
            throw;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            // XSLT30_STACK=1 shows where a crash happened.
            var detail = Environment.GetEnvironmentVariable("XSLT30_STACK") == "1" ? "\n" + e.StackTrace : "";
            return new Actual([], null, e.GetType().Name + ": " + e.Message + detail, config) { Crashed = true };
        }
    }

    // Calls a public stylesheet function, sending its result to the receiver, as s9api's
    // Xslt30Transformer.CallFunction does with a destination (Saxonica's runner calls that).
    private static void CallFunction(XsltController controller, PreparedStylesheet pss, StructuredQName name,
        IGroundedValue[] arguments, IReceiver receiver)
    {
        var fName = new SymbolicName.F(name, arguments.Length);
        var f = pss.GetComponent(fName) ?? throw new XPathException("No public function with name " + name.EQName +
            " and arity " + arguments.Length + " has been declared in the stylesheet", "XTDE0041");
        if (f.Visibility is not (Visibility.Final or Visibility.Public))
        {
            throw new XPathException("Cannot invoke " + fName + " externally, because it is not public", "XTDE0041");
        }
        var uf = (UserFunction)f.Actor;
        var config = controller.Configuration;
        var coercionRules = CoercionRules.ForVersion(config, pss.TopLevelPackage!.HostLanguageVersion);
        var parameters = uf.ParameterDefinitions;
        var values = new ISequence[parameters.Length];
        for (var i = 0; i < parameters.Length; i++)
        {
            var type = parameters[i].RequiredType;
            var v = arguments[i];
            if (!type.Matches(v))
            {
                var pos = i;
                RoleDiagnostic Role() => new(RoleDiagnostic.Function, uf.FunctionName!.DisplayName, pos);
                v = coercionRules.Coerce(v, type, SequenceType.AnySequence, config, Role, Loc.None).Materialize();
            }
            values[i] = v;
        }
        var context = controller.NewXPathContext();
        context.SetCurrentComponent(f);
        context.TemporaryOutputState = StandardNames.XslFunction;
        context.CurrentOutputUri = null;
        var output = new ComplexContentOutputter(receiver);
        output.Open();
        using (var iter = uf.Call(context, values).Iterate())
        {
            for (var item = iter.Next(); item is not null; item = iter.Next())
            {
                output.Append(item, Loc.None, ReceiverOption.AllNamespaces);
            }
        }
        output.Close();
    }

    private static bool IsStatic(XElement p) => (string?)p.Attribute("static") is "yes" or "true" or "1";

    private static StructuredQName ParamName(XElement p) =>
        ResolveQNameNoDefault((string?)p.Attribute("name") ?? throw new DriverException("unnamed param"), p);

    // A lexical QName resolved against an element's namespaces, with no prefix meaning no namespace.
    private static StructuredQName ResolveQNameNoDefault(string lexical, XElement element)
    {
        lexical = lexical.Trim();
        if (lexical.StartsWith("Q{", StringComparison.Ordinal))
        {
            return StructuredQName.FromEQName(lexical);
        }
        var colon = lexical.IndexOf(':', StringComparison.Ordinal);
        if (colon < 0)
        {
            return new StructuredQName("", NamespaceUri.Null, lexical);
        }
        var prefix = lexical[..colon];
        var ns = element.GetNamespaceOfPrefix(prefix) ?? throw new DriverException("undeclared prefix " + prefix);
        return new StructuredQName(prefix, NamespaceUri.Of(ns.NamespaceName), lexical[(colon + 1)..]);
    }

    private static StructuredQName? ResolveModeName(string name, XElement element) => name.Trim() switch
    {
        "#unnamed" => Mode.UnnamedModeName,
        "#default" => Mode.DefaultModeName,
        var n => ResolveQNameNoDefault(n, element),
    };

    private static string ResolveUri(XElement source, string uri, string dir) =>
        new Uri(new Uri(Path.Combine(dir, "x")), uri).AbsoluteUri;

    // Registers a collection of the environment with the configuration: its sources parsed,
    // with their URIs as base URIs, as in Saxonica's runner. uri="" is the default collection.
    // Saxon writes file:/x where System.Uri writes file:///x, so it's registered under both.
    private static void RegisterCollection(Configuration config, XElement collection, string dir)
    {
        var items = new List<IItem>();
        foreach (var source in collection.Elements(Cat + "source"))
        {
            var file = (string?)source.Attribute("file") ?? throw new DriverException("collection with a source that isn't a file");
            // A file with a fragment is the element of that ID in the file.
            var hash = file.IndexOf('#');
            var fragment = hash < 0 ? null : file[(hash + 1)..];
            var path = Path.Combine(dir, hash < 0 ? file : file[..hash]);
            var docUri = source.Attribute("uri") is { } u ? ResolveUri(source, (string)u, dir) : new Uri(path).AbsoluteUri;
            using var stream = File.OpenRead(path);
            var tree = config.BuildDocumentTree(stream, docUri.Split('#')[0]);
            items.Add(fragment is null ? tree.RootNode
                : tree.SelectId(fragment, false) ?? throw new DriverException("collection with a missing fragment"));
        }
        if (collection.Elements().Any(e => e.Name.LocalName is not ("source" or "description" or "created" or "modified")))
        {
            throw new DriverException("collection with something other than sources");
        }
        var uriAttr = (string?)collection.Attribute("uri") ?? "";
        var uris = new List<string>();
        if (uriAttr.Length == 0)
        {
            const string defaultUri = "http://www.w3.org/xslts/default-collection";
            uris.Add(defaultUri);
            config.DefaultCollection = defaultUri;
        }
        else
        {
            var absolute = ResolveUri(collection, uriAttr, dir);
            uris.Add(absolute);
            if (absolute.StartsWith("file:///", StringComparison.Ordinal))
            {
                uris.Add("file:/" + absolute["file:///".Length..]);
            }
        }
        foreach (var uri in uris)
        {
            var resources = items.Select(item => (Saxon.Lib.IResource)new Saxon.Resource.SuppliedItemResource(
                () => item, ((INodeInfo)item).SystemId)).ToList();
            config.RegisterCollection(uri, new Saxon.Resource.ExplicitCollection(config, uri, resources));
        }
    }

    private static INodeInfo BuildSource(Controller controller, XElement source, string dir)
    {
        if (source.Element(Cat + "content") is { } content)
        {
            var baseUri = source.Attribute("file") is { } f
                ? new Uri(Path.Combine(dir, (string)f)).AbsoluteUri
                : source.BaseUri is { Length: > 0 } setUri ? setUri : new Uri(Path.Combine(dir, "content.xml")).AbsoluteUri;
            return controller.MakeSourceTree(new StreamSource(new StringReader(content.Value), baseUri));
        }
        var file = (string?)source.Attribute("file") ?? throw new DriverException("source with no file or content");
        var path = Path.Combine(dir, file);
        return controller.MakeSourceTree(new StreamSource(File.OpenRead(path), new Uri(path).AbsoluteUri));
    }

    // Evaluates an XPath expression from the catalog, with the namespaces in scope on its element.
    private static SequenceExtent<IItem> Evaluate(Configuration config, XElement element, string xpath, IItem? contextItem)
    {
        try
        {
            var evaluator = MakeEvaluator(config, element);
            var expression = evaluator.CreateExpression(xpath);
            var context = expression.CreateDynamicContext(contextItem);
            return new SequenceExtent<IItem>(expression.Evaluate(context).ToList());
        }
        catch (XPathException e)
        {
            throw new DriverException("can't evaluate " + xpath + ": " + e.Message);
        }
    }

    private static XPathEvaluator MakeEvaluator(Configuration config, XElement element)
    {
        var evaluator = new XPathEvaluator(config);
        var ic = evaluator.StaticContext;
        ic.WarningHandler = (message, code, location) => { };
        ic.DeclareNamespace("fn", NamespaceUri.Fn);
        ic.DeclareNamespace("math", NamespaceUri.Math);
        ic.DeclareNamespace("map", NamespaceUri.Of("http://www.w3.org/2005/xpath-functions/map"));
        ic.DeclareNamespace("array", NamespaceUri.Of("http://www.w3.org/2005/xpath-functions/array"));
        ic.DeclareNamespace("err", NamespaceUri.Err);
        ic.DeclareNamespace("xs", NamespaceUri.Schema);
        for (var e = element; e is not null; e = e.Parent)
        {
            foreach (var a in e.Attributes().Where(a => a.IsNamespaceDeclaration && a.Name.Namespace == XNamespace.Xmlns))
            {
                ic.DeclareNamespace(a.Name.LocalName, NamespaceUri.Of(a.Value));
            }
        }
        if (element.BaseUri is { Length: > 0 } baseUri)
        {
            ic.BaseUri = baseUri;
        }
        return evaluator;
    }

    private static (bool Ok, string Why) Check(XElement assertion, Actual actual)
    {
        var kind = assertion.Name.LocalName;
        if (actual.ErrorCode is not null || actual.Crashed)
        {
            return ExpectsError(assertion, actual);
        }
        switch (kind)
        {
            case "error":
            case "assert-serialization-error":
                return (false, "expected error " + (string?)assertion.Attribute("code") + ", got " + actual.Describe());
            case "all-of":
                foreach (var a in assertion.Elements())
                {
                    var (ok, why) = Check(a, actual);
                    if (!ok)
                    {
                        return (false, why);
                    }
                }
                return (true, "");
            case "any-of":
                var reasons = new List<string>();
                foreach (var a in assertion.Elements())
                {
                    var (ok, why) = Check(a, actual);
                    if (ok)
                    {
                        return (true, "");
                    }
                    reasons.Add(why);
                }
                return (false, string.Join("; or ", reasons));
            case "not":
                {
                    var (ok, _) = Check(assertion.Elements().First(), actual);
                    return (!ok, ok ? "expected the assertion to fail" : "");
                }
            case "assert-message":
            case "assert-warning":
                // As Saxonica's runner: these can't be tested without vendor extensions.
                return (true, "");
            case "assert-result-document":
                {
                    var uri = StandardResultDocumentResolver.ResolveUri((string)assertion.Attribute("uri")!, actual.BaseOutputUri ?? actual.OutputDirectory);
                    if (actual.Secondary is null || !actual.Secondary.TryGetValue(uri, out var written))
                    {
                        return (false, "no result document for " + uri + " (written: " +
                                       string.Join(", ", actual.Secondary?.Keys ?? []) + ")");
                    }
                    var doc = SecondaryResult(actual.Config, uri, written.ToString().Replace("\r", "", StringComparison.Ordinal));
                    foreach (var a in assertion.Elements())
                    {
                        var (ok, why) = Check(a, doc);
                        if (!ok)
                        {
                            return (false, uri + ": " + why);
                        }
                    }
                    return (true, "");
                }
            case "assert-posture-and-sweep":
                throw new DriverException("streamability analysis");
            case "assert":
                return Expect(Holds(actual, assertion, assertion.Value), "assert " + assertion.Value.Trim(), actual);
            case "assert-true":
                return Expect(Holds(actual, assertion, "$result instance of xs:boolean and $result"), "true", actual);
            case "assert-false":
                return Expect(Holds(actual, assertion, "$result instance of xs:boolean and not($result)"), "false", actual);
            case "assert-empty":
                return Expect(actual.Result.Count == 0, "empty", actual);
            case "assert-count":
                return Expect(Holds(actual, assertion, "count($result) = " + assertion.Value.Trim()), "count " + assertion.Value.Trim(), actual);
            case "assert-type":
                return Expect(Holds(actual, assertion, "$result instance of " + assertion.Value), "type " + assertion.Value.Trim(), actual);
            case "assert-eq":
                return Expect(Holds(actual, assertion, "$result = (" + assertion.Value + ")"), "eq " + assertion.Value.Trim(), actual);
            case "assert-deep-eq":
                return Expect(Holds(actual, assertion, "deep-equal($result, (" + assertion.Value + "))"), "deep-eq " + assertion.Value.Trim(), actual);
            case "assert-permutation":
                return Expect(Holds(actual, assertion,
                    "let $e := (" + assertion.Value + ") return count($e) = count($result) and " +
                    "(every $x in $e satisfies some $r in $result satisfies deep-equal($x, $r)) and " +
                    "(every $r in $result satisfies some $x in $e satisfies deep-equal($x, $r))"), "permutation " + assertion.Value.Trim(), actual);
            case "assert-string-value":
                {
                    var expected = NormalizeSpace(assertion.Value);
                    var got = NormalizeSpace(string.Join(" ", actual.Result.Select(i => i.StringValue)));
                    return Expect(got == expected, "string value \"" + expected + "\"", actual);
                }
            case "serialization-matches":
                {
                    var flags = (string?)assertion.Attribute("flags") ?? "";
                    return Expect(HoldsWith(actual, assertion, "matches($serialized, $pattern, $flags)",
                            // A pattern can look for a carriage return (output-0723).
                            ("serialized", new StringValue(actual.RawSerialized ?? actual.SerializedText)),
                            ("pattern", new StringValue(assertion.Value)), ("flags", new StringValue(flags))),
                        "serialization matching " + assertion.Value.Trim(), actual);
                }
            case "assert-serialization":
                {
                    var wanted = ExpectedText(assertion).Replace("\r", "", StringComparison.Ordinal);
                    var got = actual.SerializedText;
                    // Whitespace at the start and end isn't compared: files often end with a newline.
                    return Expect(got == wanted || got.Trim() == wanted.Trim(), "serialization " + wanted, actual);
                }
            case "assert-xml":
                {
                    var wanted = ExpectedText(assertion);
                    // As in Saxonica's runner, a result that differs only in whitespace text
                    // nodes passes ("OK after ignoring whitespace text").
                    return Expect(SameXml(actual, assertion, wanted, false) || SameXml(actual, assertion, wanted, true),
                                  "XML " + wanted.Trim(), actual);
                }
            default:
                throw new DriverException("assertion " + kind);
        }
    }

    // A secondary result: its serialization, and the document it parses to (or the text, if
    // it isn't XML).
    private static Actual SecondaryResult(Configuration config, string uri, string text)
    {
        IItem item;
        try
        {
            item = config.BuildDocumentTree(new StringReader(text), uri).RootNode;
        }
        catch (Exception e) when (e is XPathException or System.Xml.XmlException)
        {
            item = new StringValue(text);
        }
        return new Actual([item], null, null, config) { Serialized = text };
    }

    // Keeps each secondary result in memory, serialized.
    private sealed class InMemoryResultDocumentResolver(Dictionary<string, StringWriter> results) : IResultDocumentResolver
    {
        public IReceiver Resolve(Saxon.Expr.IXPathContext context, string href, string? baseUri, SerializationProperties properties)
        {
            var uri = StandardResultDocumentResolver.ResolveUri(href, baseUri);
            var sw = new StringWriter();
            lock (results)
            {
                results[uri] = sw;
            }
            var receiver = context.Configuration.SerializerFactory.GetReceiver(new UnicodeWriterToWriter(sw), properties,
                context.Controller!.MakePipelineConfiguration());
            receiver.SystemId = uri;
            return receiver;
        }
    }

    // An error (or a crash) was the outcome: an error assertion passes (as with Saxonica's
    // runner, a different code is reported but still passes), anything else fails.
    private static (bool Ok, string Why) ExpectsError(XElement assertion, Actual actual)
    {
        switch (assertion.Name.LocalName)
        {
            case "error":
            case "assert-serialization-error":
                if (actual.ErrorCode is null)
                {
                    return (false, "expected error " + (string?)assertion.Attribute("code") + ", got " + actual.Describe());
                }
                var code = (string?)assertion.Attribute("code");
                return (true, code == actual.ErrorCode || code == "*" ? "" : "error " + actual.ErrorCode + ", expected " + code);
            case "any-of":
                foreach (var a in assertion.Elements())
                {
                    var (ok, _) = ExpectsError(a, actual);
                    if (ok)
                    {
                        return (true, "");
                    }
                }
                return (false, "got " + actual.Describe());
            case "all-of":
                foreach (var a in assertion.Elements())
                {
                    var (ok, why) = ExpectsError(a, actual);
                    if (!ok)
                    {
                        return (false, why);
                    }
                }
                return (true, "");
            case "assert-message":
            case "assert-warning":
                return (true, "");
            default:
                return (false, "got " + actual.Describe());
        }
    }

    private static (bool, string) Expect(bool ok, string what, Actual actual) =>
        (ok, ok ? "" : "expected " + what + ", got " + actual.Describe());

    private static string NormalizeSpace(string s) =>
        string.Join(" ", s.Split([' ', '\t', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries));

    // Whether an XPath expression with $result bound to the result is true; an error is false.
    // A result of one item is the context item; an empty result gives an empty document.
    private static bool Holds(Actual actual, XElement assertion, string xpath) => HoldsWith(actual, assertion, xpath);

    private static bool HoldsWith(Actual actual, XElement assertion, string xpath, params (string Name, IItem Value)[] extra)
    {
        try
        {
            var evaluator = MakeEvaluator(actual.Config, assertion);
            var result = evaluator.StaticContext.DeclareVariable(NamespaceUri.Null, "result");
            var others = extra.Select(e => (Var: evaluator.StaticContext.DeclareVariable(NamespaceUri.Null, e.Name), e.Value)).ToList();
            var expression = evaluator.CreateExpression(xpath);
            IItem? contextItem = actual.Result.Count == 1 ? actual.Result[0] : null;
            var context = expression.CreateDynamicContext(contextItem);
            context.SetVariable(result, new SequenceExtent<IItem>(actual.Result.ToList()));
            foreach (var (v, value) in others)
            {
                context.SetVariable(v, value);
            }
            return expression.EffectiveBooleanValue(context);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            return false;
        }
    }

    // The expected text of an assertion: its content, or the file it names.
    private static string ExpectedText(XElement assertion)
    {
        if (assertion.Attribute("file") is { } file)
        {
            var dir = Path.GetDirectoryName(new Uri(assertion.BaseUri).LocalPath)!;
            // The file is in the encoding the assertion names, UTF-8 by default (select-6101).
            var encoding = assertion.Attribute("encoding") is { } enc
                ? System.Text.Encoding.GetEncoding((string)enc)
                : System.Text.Encoding.UTF8;
            var text = File.ReadAllText(Path.Combine(dir, (string)file), encoding);
            // A file holding a document may start with an XML declaration, which
            // parse-xml-fragment takes only without a standalone declaration.
            return text.StartsWith("<?xml ", StringComparison.Ordinal) && assertion.Name.LocalName == "assert-xml"
                ? text.Substring(text.IndexOf("?>", StringComparison.Ordinal) + 2)
                : text;
        }
        return assertion.Value;
    }

    // Whether the result, serialized, is the same XML as expected once both are parsed, by
    // fn:deep-equal (which ignores prefixes, comments and processing instructions: a little
    // more lenient than the runner's comparison). Whitespace before and after the fragments is ignored, as in the QT3 driver: the catalog's
    // expected results are often laid out with it.
    private static bool SameXml(Actual actual, XElement assertion, string wanted, bool ignoreWhitespaceText)
    {
        try
        {
            var evaluator = MakeEvaluator(actual.Config, assertion);
            var result = evaluator.StaticContext.DeclareVariable(NamespaceUri.Null, "result");
            var expected = evaluator.StaticContext.DeclareVariable(NamespaceUri.Null, "expected");
            // Whitespace text nodes are dropped, when asked, by removing whitespace between tags.
            var strip = ignoreWhitespaceText ? "replace(replace(X, '>\\s+<', '><'), '^\\s+|\\s+$', '')" : "replace(X, '^\\s+|\\s+$', '')";
            var expression = evaluator.CreateExpression(
                "deep-equal(parse-xml-fragment(" +
                strip.Replace("X", "serialize($result, map{'method':'xml','omit-xml-declaration':true()})", StringComparison.Ordinal) + "), " +
                "parse-xml-fragment(" + strip.Replace("X", "$expected", StringComparison.Ordinal) + "))");
            var context = expression.CreateDynamicContext(null);
            context.SetVariable(result, new SequenceExtent<IItem>(actual.Result.ToList()));
            context.SetVariable(expected, new StringValue(wanted));
            return expression.EffectiveBooleanValue(context);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            return false;
        }
    }
}

/// <summary>
/// The documents a test's environment names by URI, which are read (by <c>doc()</c> and
/// <c>unparsed-text()</c>) from the suite's files.
/// </summary>
internal sealed class SuiteResources : IResourceResolver
{
    /// <summary>The current environment's resources: each URI's file.</summary>
    public Dictionary<string, string> Files { get; } = [];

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
