// Ported from net/sf/saxon/Query.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Expr.Instruct;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Value;
using Feature = Sagain.Lib.Feature;
using NamespaceConstant = Sagain.Lib.NamespaceConstant;
using ResourceRequest = Sagain.Lib.ResourceRequest;

namespace Sagain.Cmd;

/// <summary>
/// The XQuery command line: <c>sagain query -q:query.xq -s:source -o:output</c> and the other
/// options of Saxon's <c>net.sf.saxon.Query</c>.
/// </summary>
/// <remarks>
/// <para>Options that need what the port hasn't got fail with a message: <c>-explain</c>, <c>-init</c>, <c>-scmin</c>; and as in Saxon-HE, schemas, streaming
/// and XQuery Update.</para>
/// <para>New in the port: <see cref="Output"/> and <see cref="ErrorOutput"/>, as for
/// <see cref="Transform"/>; and every exit (a usage message and a static error included) throws
/// <see cref="CommandExitException"/>, where the Java sometimes calls <c>System.exit</c>.</para>
/// </remarks>
internal class Query
{
    private Processor? _processor;
    private Logger? _traceDestination;
    private bool _closeTraceDestination;

    // The files the command opened for its trace listeners (-Tout, -TC, -TP). New in the port:
    // the Java leaves them to be closed when the process ends, but the port's commands can run
    // in a process that goes on (as the tests do), so they are closed when the run ends.
    private readonly List<Logger> _listenerLoggers = [];
    private Source? _resolvedSource;
    private bool _allowExit = true;

    /// <summary>The configuration.</summary>
    protected Configuration? Config { get; set; }

    /// <summary>Whether to show timings (<c>-t</c>).</summary>
    protected bool ShowTime { get; set; }

    /// <summary>How many times to run the query (<c>-repeat</c>).</summary>
    protected int Repeat { get; set; } = 1;

    /// <summary>The source document (<c>-s</c>).</summary>
    protected string? SourceXmlFileName { get; set; }

    /// <summary>The JSON source (<c>-json</c>).</summary>
    protected string? SourceJsonFileName { get; set; }

    /// <summary>The query file (<c>-q</c>), or the query in braces (<c>-qs</c>).</summary>
    protected string? QueryFileName { get; set; }

    /// <summary>Whether file names are URIs (<c>-u</c>).</summary>
    protected bool UseUrls { get; set; }

    /// <summary>The output file (<c>-o</c>).</summary>
    protected string? OutputFileName { get; set; }

    /// <summary>The class name of the module URI resolver (<c>-mr</c>).</summary>
    protected string? ModuleUriResolverClass { get; set; }

    /// <summary>Whether to explain the compiled query (<c>-explain</c>).</summary>
    protected bool Explaining { get; set; }

    /// <summary>Whether to wrap the result sequence in elements (<c>-wrap</c>).</summary>
    protected bool Wrap { get; set; }

    /// <summary>Whether to stream the source (<c>-stream</c>).</summary>
    protected bool Streaming { get; set; }

    /// <summary>Whether the query may be updating (<c>-update</c>).</summary>
    protected bool Updating { get; set; }

    /// <summary>Whether to write updated documents back (<c>-update:on</c>).</summary>
    protected bool Writeback { get; set; }

    /// <summary>Whether to back up documents before writing them back (<c>-backup</c>).</summary>
    protected bool Backup { get; set; } = true;

    /// <summary>The file for <c>-explain</c>'s output.</summary>
    protected string? ExplainOutputFileName { get; set; }

    /// <summary>The XQuery version: "3.1" unless <c>-qversion:4.0</c>.</summary>
    protected string LanguageVersion { get; set; } = "3.1";

    /// <summary>The default namespace for element names (<c>-ns</c>).</summary>
    protected string? NsOption { get; set; }

    /// <summary>Where the result goes when there is no <c>-o</c> option: standard output unless
    /// set. New in the port.</summary>
    public Stream Output { get; set; } = Console.OpenStandardOutput();

    /// <summary>Where messages go: standard error unless set. New in the port.</summary>
    public TextWriter ErrorOutput { get; set; } = Console.Error;

    /// <summary>The configuration.</summary>
    protected Configuration Configuration => Config ?? throw new InvalidOperationException("No configuration yet");

    /// <summary>Runs the command line and exits the process with its exit code.</summary>
    /// <param name="args">The command line's arguments.</param>
    public static void Main(string[] args) => new Query().Execute(args);

    /// <summary>Runs the command line, exiting the process with an exit code if it fails.</summary>
    /// <param name="args">The command line's arguments.</param>
    public void Execute(string[] args)
    {
        try
        {
            DoQuery(args);
        }
        catch (CommandExitException e)
        {
            Environment.Exit(e.Code);
        }
    }

    /// <summary>Sets the options the command recognizes.</summary>
    /// <param name="options">The options.</param>
    internal virtual void SetPermittedOptions(CommandLineOptions options)
    {
        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }
        options.AddRecognizedOption("backup", CommandLineOptions.TypeBoolean,
                                    "Save updated documents before overwriting");
        options.AddRecognizedOption("catalog", CommandLineOptions.TypeFilename | CommandLineOptions.ValueRequired,
                                    "Use specified catalog file to resolve URIs");
        options.AddRecognizedOption("config", CommandLineOptions.TypeFilename | CommandLineOptions.ValueRequired,
                                    "Use specified configuration file");
        options.AddRecognizedOption("dtd", CommandLineOptions.TypeEnumeration,
                                    "Validate using DTD");
        options.SetPermittedValues("dtd", ["on", "off", "recover"], "on");
        options.AddRecognizedOption("expand", CommandLineOptions.TypeBoolean,
                                    "Expand attribute defaults from DTD or Schema");
        options.AddRecognizedOption("explain", CommandLineOptions.TypeFilename,
                                    "Display compiled expression tree and optimization decisions");
        options.AddRecognizedOption("ext", CommandLineOptions.TypeBoolean,
                                    "Allow calls to Java extension functions and xsl:result-document");
        options.AddRecognizedOption("init", CommandLineOptions.TypeClassname,
                                    "User-supplied code to initialize the Saxon configuration");
        options.AddRecognizedOption("json", CommandLineOptions.TypeFilename | CommandLineOptions.ValueRequired,
                                    "Source file for primary JSON input");
        options.AddRecognizedOption("l", CommandLineOptions.TypeBoolean,
                                    "Maintain line numbers for source documents");
        options.AddRecognizedOption("mr", CommandLineOptions.TypeClassname | CommandLineOptions.ValueRequired,
                                    "Use named ModuleURIResolver class");
        options.AddRecognizedOption("ns", CommandLineOptions.TypeString | CommandLineOptions.ValueRequired,
                                    "Default namespace for element names (URI, or ##any, or ##html5)");
        options.AddRecognizedOption("now", CommandLineOptions.TypeDateTime | CommandLineOptions.ValueRequired,
                                    "Run with specified current date/time");
        options.AddRecognizedOption("o", CommandLineOptions.TypeFilename | CommandLineOptions.ValueRequired,
                                    "Use specified file for primary output");
        options.AddRecognizedOption("opt", CommandLineOptions.TypeString | CommandLineOptions.ValueRequired,
                                    "Enable/disable optimization options [-]cfgklmnsvwx");
        options.AddRecognizedOption("outval", CommandLineOptions.TypeEnumeration | CommandLineOptions.ValueRequired,
                                    "Action when validation of output file fails");
        options.SetPermittedValues("outval", ["recover", "fatal"], null);
        options.AddRecognizedOption("p", CommandLineOptions.TypeBoolean,
                                    "Recognize query parameters in URI passed to doc()");
        options.AddRecognizedOption("q", CommandLineOptions.TypeFilename | CommandLineOptions.ValueRequired,
                                    "Query filename");
        options.AddRecognizedOption("qs", CommandLineOptions.TypeString | CommandLineOptions.ValueRequired,
                                    "Query string (usually in quotes)");
        options.AddRecognizedOption("quit", CommandLineOptions.TypeBoolean | CommandLineOptions.ValueRequired,
                                    "Quit JVM if query fails");
        options.AddRecognizedOption("qversion", CommandLineOptions.TypeString | CommandLineOptions.ValueRequired,
                                    "XQuery language version: 3.1 or 4.0. Default is 3.1");
        options.SetPermittedValues("qversion", ["3.1", "4.0"], "3.1");
        options.AddRecognizedOption("r", CommandLineOptions.TypeClassname | CommandLineOptions.ValueRequired,
                                    "Use named URIResolver class");
        options.AddRecognizedOption("repeat", CommandLineOptions.TypeInteger | CommandLineOptions.ValueRequired,
                                    "Run N times for performance measurement");
        options.AddRecognizedOption("s", CommandLineOptions.TypeFilename | CommandLineOptions.ValueRequired,
                                    "Source file for primary XML input");
        options.AddRecognizedOption("sa", CommandLineOptions.TypeBoolean,
                                    "Run in schema-aware mode");
        options.AddRecognizedOption("scmin", CommandLineOptions.TypeFilename,
                                    "Pre-load schema in SCM format");
        options.AddRecognizedOption("stream", CommandLineOptions.TypeBoolean,
                                    "Execute in streamed mode");
        options.AddRecognizedOption("strip", CommandLineOptions.TypeEnumeration | CommandLineOptions.ValueRequired,
                                    "Handling of whitespace text nodes in source documents");
        options.SetPermittedValues("strip", ["none", "all", "ignorable"], null);
        options.AddRecognizedOption("t", CommandLineOptions.TypeBoolean,
                                    "Display version and timing information");
        options.AddRecognizedOption("T", CommandLineOptions.TypeClassname,
                                    "Use named TraceListener class, or standard TraceListener");
        options.AddRecognizedOption("TC", CommandLineOptions.TypeFilename | CommandLineOptions.ValueRequired,
                "Write coverage data to specified output file");
        options.AddRecognizedOption("TJ", CommandLineOptions.TypeBoolean,
                                    "Debug binding and execution of extension functions");
        options.SetPermittedValues("TJ", ["on", "off"], "on");
        options.AddRecognizedOption("Tlevel", CommandLineOptions.TypeString,
                                    "Level of detail for trace listener output");
        options.SetPermittedValues("Tlevel", ["none", "low", "normal", "high"], "normal");
        options.AddRecognizedOption("Tout", CommandLineOptions.TypeFilename,
                                    "File for trace listener output");
        options.AddRecognizedOption("TP", CommandLineOptions.TypeFilename,
                                    "Use profiling trace listener, with specified output file");
        options.AddRecognizedOption("TPxsl", CommandLineOptions.TypeFilename | CommandLineOptions.ValueRequired,
                                    "Stylesheet for formatting -TP output");
        options.AddRecognizedOption("traceout", CommandLineOptions.TypeFilename | CommandLineOptions.ValueRequired,
                                    "File for output of trace() messages");
        options.AddRecognizedOption("tree", CommandLineOptions.TypeEnumeration | CommandLineOptions.ValueRequired,
                                    "Use specified tree model for source documents");
        options.SetPermittedValues("tree", ["linked", "tiny", "tinyc"], null);
        options.AddRecognizedOption("u", CommandLineOptions.TypeBoolean,
                                    "Interpret filename arguments as URIs");
        options.SetPermittedValues("u", ["on", "off"], "on");
        options.AddRecognizedOption("update", CommandLineOptions.TypeEnumeration | CommandLineOptions.ValueRequired,
                                    "Enable or disable XQuery updates, or enable the syntax but discard the updates");
        options.SetPermittedValues("update", ["on", "off", "discard"], null);
        options.AddRecognizedOption("val", CommandLineOptions.TypeEnumeration,
                                    "Apply validation to source documents");
        options.SetPermittedValues("val", ["strict", "lax"], "strict");
        options.AddRecognizedOption("wrap", CommandLineOptions.TypeBoolean,
                                    "Wrap result sequence in XML elements");
        options.AddRecognizedOption("x", CommandLineOptions.TypeClassname | CommandLineOptions.ValueRequired,
                                    "Use named XMLReader class for parsing source documents");
        options.AddRecognizedOption("xi", CommandLineOptions.TypeBoolean,
                                    "Expand XInclude directives in source documents");
        options.AddRecognizedOption("xmlversion", CommandLineOptions.TypeEnumeration | CommandLineOptions.ValueRequired,
                                    "Indicate whether XML 1.1 is supported");
        options.SetPermittedValues("xmlversion", ["1.0", "1.1"], null);
        options.AddRecognizedOption("xsd", CommandLineOptions.TypeFilenameList | CommandLineOptions.ValueRequired,
                                    "List of schema documents to be preloaded");
        options.AddRecognizedOption("xsdversion", CommandLineOptions.TypeEnumeration | CommandLineOptions.ValueRequired,
                                    "Indicate whether XSD 1.1 is supported");
        options.SetPermittedValues("xsdversion", ["1.0", "1.1"], null);
        options.AddRecognizedOption("xsiloc", CommandLineOptions.TypeBoolean,
                                    "Load schemas named in xsi:schemaLocation (default on)");
        options.AddRecognizedOption("?", CommandLineOptions.ValueProhibited,
                                    "Display command line help text");
    }

    /// <summary>Runs the command line.</summary>
    /// <param name="args">The command line's arguments.</param>
    /// <exception cref="CommandExitException">The command ended with an exit code (when
    /// <c>-quit:off</c> isn't given).</exception>
    public void DoQuery(string[] args)
    {
        if (args is null)
        {
            throw new ArgumentNullException(nameof(args));
        }
        var options = new CommandLineOptions { ErrorOutput = ErrorOutput };
        SetPermittedOptions(options);
        try
        {
            options.SetActualOptions(args);
        }
        catch (XPathException err)
        {
            Quit(err.Message, 2);
        }

        Configuration? config = null;
        var configFile = options.GetOptionValue("config");
        if (configFile is not null)
        {
            try
            {
                config = new Trans.ConfigurationReader { Logger = new StandardLogger(ErrorOutput) }
                    .MakeConfiguration(new StreamSource { SystemId = Resource.JavaFile.ToUri(configFile) });
                config.Logger = new StandardLogger(ErrorOutput);
                InitializeConfiguration(config);
            }
            catch (XPathException e)
            {
                Quit(e.Message, 2);
            }
        }
        // Java: schema-aware if the configuration file's edition is EE; the port's is always HE.
        var schemaAware = config is null && options.TestIfSchemaAware();
        if (config is null)
        {
            config = new Configuration { Logger = new StandardLogger(ErrorOutput) };
            InitializeConfiguration(config);
        }
        Config = config;
        _traceDestination = new StandardLogger(ErrorOutput);
        var processor = _processor = new Processor(config);
        config.Processor = processor;

        try
        {
            ParseOptions(options);
            var compiler = processor.NewXQueryCompiler();
            compiler.SchemaAware = schemaAware;
            compiler.XQueryLanguageVersion = LanguageVersion;
            if (Updating)
            {
                compiler.UpdatingEnabled = true;
            }
            if (ModuleUriResolverClass is not null)
            {
                object? mr = null;
                try
                {
                    var type = System.Type.GetType(ModuleUriResolverClass, throwOnError: true)!;
                    mr = Activator.CreateInstance(type);
                }
                catch (Exception e) when (e is TypeLoadException or FileNotFoundException or MissingMethodException
                                              or System.Reflection.TargetInvocationException or MemberAccessException)
                {
                    throw new XPathException("Failed to load " + ModuleUriResolverClass + ": " + e.Message, e);
                }
                if (mr is not IModuleUriResolver resolver)
                {
                    BadUsage(ModuleUriResolverClass + " is not a ModuleURIResolver");
                    return;
                }
                compiler.ModuleUriResolver = resolver;
            }
            if (schemaAware)
            {
                Quit("Schema-aware query requires Saxon Enterprise Edition", 2);
            }
            if (NsOption is not null)
            {
                if (NsOption == "##any")
                {
                    compiler.UnprefixedElementMatchingPolicy = UnprefixedElementMatchingPolicy.AnyNamespace;
                }
                else if (NsOption == "##html5")
                {
                    compiler.DeclareNamespace("", NamespaceConstant.Xhtml);
                    compiler.UnprefixedElementMatchingPolicy = UnprefixedElementMatchingPolicy.DefaultNamespaceOrNone;
                }
                else
                {
                    compiler.DeclareNamespace("", NsOption);
                }
            }
            if (Explaining)
            {
                config.SetConfigurationProperty(Feature.TraceOptimizerDecisions, true);
            }
            compiler.StreamingEnabled = Streaming;

            Source? sourceInput = null;
            if (SourceXmlFileName is not null)
            {
                sourceInput = ProcessSourceFile(SourceXmlFileName, UseUrls);
                if (UseUrls || CommandLineOptions.IsImplicitUri(SourceXmlFileName))
                {
                    _resolvedSource = sourceInput;
                }
            }

            if (Repeat > 1 && ShowTime)
            {
                for (var c = 0; c < 20; c++)
                {
                    CompileQuery(compiler, QueryFileName!, UseUrls);
                }
            }

            var startTime = Trans.Timer.NanoTime();
            if (ShowTime)
            {
                config.Logger.LogInfo("Analyzing query from " + QueryFileName);
            }

            XQueryExecutable exp;
            try
            {
                exp = CompileQuery(compiler, QueryFileName!, UseUrls);
                if (ShowTime)
                {
                    var endTime = Trans.Timer.NanoTime();
                    config.Logger.LogInfo("Analysis time: " + Numerics.JavaNumbers.DoubleToString((endTime - startTime) / 1e6) + " milliseconds");
                    startTime = endTime;
                }
            }
            catch (SaxonApiException e) when (e.InnerException is XPathException err)
            {
                var line = -1;
                string? module = null;
                if (err.Location is not null)
                {
                    line = err.Location.LineNumber;
                    module = err.Location.SystemId;
                }
                if (err.HasBeenReported)
                {
                    Quit("Static error(s) in query", 2);
                }
                else if (line == -1)
                {
                    config.Logger.LogError("Static error in query: " + err.Message);
                }
                else
                {
                    config.Logger.LogError("Static error at line " + line + " of " + module + ':');
                    config.Logger.LogError(err.Message);
                }
                // The Java calls System.exit(2) here
                if (_allowExit)
                {
                    throw new CommandExitException(2, err.Message);
                }
                throw new InvalidOperationException(err.Message);
            }

            if (Explaining)
            {
                Explain(exp);
            }

            var evaluator = exp.Load();
            evaluator.TraceFunctionLogger = _traceDestination;
            var now = options.GetOptionValue("now");
            if (now is not null)
            {
                var dt = DateTimeValue.MakeDateTimeValue(StringView.Tidy(now), config.ConversionRules);
                if (dt is DateTimeValue dtv)
                {
                    evaluator.UnderlyingQueryContext.SetCurrentDateTime(dtv);
                }
                else
                {
                    config.Logger.LogWarning("Invalid dateTime: " + now + " (ignored)");
                }
            }

            ProcessSource(sourceInput, exp, evaluator);

            if (SourceJsonFileName is not null)
            {
                try
                {
                    using var jsonReader = new StreamReader(SourceJsonFileName, System.Text.Encoding.UTF8);
                    var jsonTree = processor.NewJsonBuilder().ParseJson(jsonReader);
                    if (!jsonTree.Empty)
                    {
                        evaluator.SetContextItem(jsonTree.ItemAt(0));
                    }
                }
                catch (IOException e)
                {
                    throw new SaxonApiException("Cannot read JSON input: " + e.Message);
                }
            }

            options.SetParams(processor, evaluator.SetExternalVariable);

            startTime = Trans.Timer.NanoTime();
            long totalTime = 0;
            int r;
            for (r = 0; r < Repeat; r++)
            {
                // repeat is for internal testing/timing
                try
                {
                    Serializer serializer;
                    if (OutputFileName is not null)
                    {
                        if (Directory.Exists(OutputFileName))
                        {
                            Quit("Output is a directory", 2);
                        }
                        serializer = processor.NewSerializer(new FileInfo(OutputFileName));
                    }
                    else
                    {
                        serializer = processor.NewSerializer(Output);
                    }
                    try
                    {
                        options.SetSerializationProperties(serializer);
                    }
                    catch (ArgumentException e)
                    {
                        Quit(e.Message, 2);
                    }
                    if (Updating && exp.IsUpdateQuery)
                    {
                        // Saxon-HE has no XQuery Update (UpdatingEnabled fails above)
                        throw new NotSupportedException("XQuery Update is not supported");
                    }
                    RunQuery(exp, evaluator, sourceInput, serializer);
                }
                catch (SaxonApiException err) when (err.InnerException is XPathException { HasBeenReported: true } xe)
                {
                    var category = xe.IsTypeError ? "type" : "dynamic";
                    Quit("Query failed with " + category + " error: " + xe.Message, 2);
                }
                var endTime = Trans.Timer.NanoTime();
                if (r >= 3)
                {
                    totalTime += endTime - startTime;
                }
                if (ShowTime)
                {
                    if (Repeat < 100)
                    {
                        config.Logger.LogInfo("Execution time: " + Trans.Timer.ShowExecutionTimeNano(endTime - startTime));
                        config.Logger.LogInfo(Trans.Timer.ShowMemoryUsed());
                    }
                    else if (totalTime > 1000000000000L)
                    {
                        break;
                    }
                }
                startTime = endTime;
            }
            if (Repeat > 3)
            {
                config.Logger.LogInfo("Average execution time: " + Trans.Timer.ShowExecutionTimeNano(totalTime / (r - 3)));
            }
        }
        catch (CommandExitException)
        {
            throw;
        }
        catch (TerminationException err)
        {
            Quit(err.Message, 1);
        }
        catch (Exception err) when (err is XPathException or LicenseException or SaxonApiException)
        {
            Quit("Query processing failed: " + err.Message, 2);
        }
        catch (Exception err2)
        {
            ErrorOutput.WriteLine(err2);
            Quit("Fatal error during query: " + err2.GetType().FullName + ": " + err2.Message, 2);
        }
        finally
        {
            CommandLineOptions.CloseResolvedSource(_resolvedSource);
            _resolvedSource = null;
        }
    }

    /// <summary>Runs the command line (the command name is ignored).</summary>
    /// <param name="args">The command line's arguments.</param>
    /// <param name="command">The command's name.</param>
    public void DoQuery(string[] args, string command) => DoQuery(args);

    /// <summary>Changes the configuration before it is used; does nothing unless overridden.</summary>
    /// <param name="config">The configuration.</param>
    protected virtual void InitializeConfiguration(Configuration config)
    {
    }

    internal void ParseOptions(CommandLineOptions options)
    {
        var config = Configuration;
        options.ApplyToConfiguration(_processor!);
        _allowExit = options.GetOptionValue("quit") != "off";
        Backup = options.GetOptionValue("backup") == "on";
        ExplainOutputFileName = CommandLineOptions.CoerceImplicitOutputUri(options.GetOptionValue("explain"));
        Explaining = ExplainOutputFileName is not null;
        ModuleUriResolverClass = options.GetOptionValue("mr");
        OutputFileName = CommandLineOptions.CoerceImplicitOutputUri(options.GetOptionValue("o"));
        Streaming = options.GetOptionValue("stream") == "on";
        NsOption = options.GetOptionValue("ns");
        var value = options.GetOptionValue("p");
        if (value == "on")
        {
            config.SetConfigurationProperty(Feature.RecognizeUriQueryParameters, true);
            UseUrls = true;
        }
        value = options.GetOptionValue("q");
        if (value is not null)
        {
            QueryFileName = value;
        }
        value = options.GetOptionValue("qs");
        if (value is not null)
        {
            QueryFileName = "{" + value + "}";
        }
        var qv = options.GetOptionValue("qversion");
        if (qv is null && config.GetBooleanProperty(Feature.AllowSyntaxExtensions))
        {
            LanguageVersion = "4.0";
        }
        else if (qv is not null && qv != "3.1" && qv != "4.0")
        {
            config.Logger.LogWarning("-qversion ignored: 3.1 is assumed");
        }
        else if (qv == "4.0")
        {
            LanguageVersion = "4.0";
        }
        value = options.GetOptionValue("repeat");
        if (value is not null)
        {
            if (int.TryParse(value, System.Globalization.NumberStyles.AllowLeadingSign,
                             System.Globalization.CultureInfo.InvariantCulture, out var r))
            {
                Repeat = r;
            }
            else
            {
                BadUsage("Bad number after -repeat");
            }
        }
        SourceXmlFileName = options.GetOptionValue("s");
        SourceJsonFileName = options.GetOptionValue("json");
        value = options.GetOptionValue("t");
        if (value == "on")
        {
            config.Logger.LogInfo(SaxonVersion.ProductTitle);
            config.Logger.LogInfo(Transform.PlatformVersion);
            config.IsTiming = true;
            ShowTime = true;
        }
        value = options.GetOptionValue("traceout");
        if (value is not null)
        {
            switch (value)
            {
                case "#err":
                    break;
                case "#out":
                    _traceDestination = new StandardLogger(new StreamWriter(Output));
                    break;
                case "#null":
                    _traceDestination = null;
                    break;
                default:
                    try
                    {
                        _traceDestination = StandardLogger.MakeLogger(value);
                        _closeTraceDestination = true;
                    }
                    catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                    {
                        BadUsage("Trace output file " + value + " cannot be created");
                    }
                    break;
            }
        }
        value = options.GetOptionValue("T");
        if (value is not null)
        {
            if (value.Length == 0)
            {
                MakeXQueryTraceListener(options, config);
            }
            else
            {
                config.TraceListenerClass = value;
            }
            config.LineNumbering = true;
        }
        value = options.GetOptionValue("TC");
        if (value is not null)
        {
            var injector = new XQueryCoverageCodeInjector();
            var listener = new CoverageTraceListener(injector.Histograms);
            _processor!.SetConfigurationProperty(Feature.TraceListener, listener);
            _processor!.SetConfigurationProperty(Feature.LineNumbering, true);
            config.LineNumbering = true;
            config.DefaultStaticQueryContext.CodeInjector = injector;
            if (value.Length != 0)
            {
                try
                {
                    listener.SetOutputDestination(OpenListenerLogger(value));
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    throw new SaxonApiException(e.Message, e);
                }
            }
        }
        value = options.GetOptionValue("Tout");
        if (value is not null)
        {
            config.TraceListenerOutputFile = value;
            if (options.GetOptionValue("T") is null)
            {
                MakeXQueryTraceListener(options, config);
            }
        }
        value = options.GetOptionValue("TP");
        if (value is not null)
        {
            var traceListener = new TimingTraceListener();
            config.TraceListener = traceListener;
            config.LineNumbering = true;
            config.DefaultStaticQueryContext.CodeInjector = new TimingCodeInjector();
            if (value.Length != 0)
            {
                try
                {
                    traceListener.SetOutputDestination(OpenListenerLogger(value));
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    BadUsage("Trace output file " + value + " cannot be created");
                }
            }
            var formatter = options.GetOptionValue("TPxsl");
            if (formatter is not null)
            {
                if (UseUrls)
                {
                    if (Uri.TryCreate(formatter, UriKind.Absolute, out var url))
                    {
                        traceListener.SetStylesheet(url);
                    }
                    else
                    {
                        ErrorOutput.WriteLine("Invalid URL " + formatter + " - ignored");
                    }
                }
                else
                {
                    traceListener.SetStylesheet(new Uri(Path.GetFullPath(formatter)));
                }
            }
        }
        value = options.GetOptionValue("u");
        if (value is not null)
        {
            UseUrls = value == "on";
        }
        value = options.GetOptionValue("update");
        if (value is not null)
        {
            if (value != "off")
            {
                Updating = true;
            }
            Writeback = value != "discard";
        }
        Wrap = options.GetOptionValue("wrap") == "on";
        value = options.GetOptionValue("x");
        if (value is not null)
        {
            config.SetConfigurationProperty(Feature.SourceParserClass, value);
        }
        value = options.GetOptionValue("?");
        if (value is not null)
        {
            BadUsage("");
        }
        if (options.GetOptionValue("xsiloc") is not null && options.GetOptionValue("val") is null)
        {
            config.Logger.LogWarning("-xsiloc is ignored when -val is absent");
        }
        if (SourceXmlFileName is not null && SourceJsonFileName is not null)
        {
            BadUsage("Cannot supply both -s and -json");
        }
        ApplyLocalOptions(options, config);

        var positional = options.PositionalOptions;
        var currentPositionalOption = 0;
        if (QueryFileName is null)
        {
            if (positional.Count == currentPositionalOption)
            {
                BadUsage("No query file name");
            }
            QueryFileName = positional[currentPositionalOption++];
        }
        if (currentPositionalOption < positional.Count)
        {
            BadUsage("Unrecognized option: " + positional[currentPositionalOption]);
        }
        if (options.GetOptionValue("scmin") is not null)
        {
            // The Java throws UnsupportedOperationException here too
            throw new NotSupportedException();
        }
        if (options.GetOptionValue("xsd") is not null)
        {
            // CommandLineOptions.loadAdditionalSchemas: Saxon-HE isn't schema-aware
            throw new SaxonApiException("The -xsd option requires a Saxon-EE license");
        }
    }

    /// <summary>Applies options a subclass recognizes; does nothing unless overridden.</summary>
    /// <param name="options">The options.</param>
    /// <param name="config">The configuration.</param>
    private void MakeXQueryTraceListener(CommandLineOptions options, Configuration config)
    {
        var listener = new XQueryTraceListener();
        var value = options.GetOptionValue("Tout");
        if (value is not null)
        {
            try
            {
                listener.SetOutputDestination(OpenListenerLogger(value));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                BadUsage("Cannot write to " + value);
            }
        }
        value = options.GetOptionValue("Tlevel");
        if (value is not null)
        {
            switch (value)
            {
                case "none":
                    listener.SetLevelOfDetail(0);
                    break;
                case "low":
                    listener.SetLevelOfDetail(1);
                    break;
                case "normal":
                    listener.SetLevelOfDetail(2);
                    break;
                case "high":
                    listener.SetLevelOfDetail(3);
                    break;
            }
        }
        config.TraceListener = listener;
    }

    internal virtual void ApplyLocalOptions(CommandLineOptions options, Configuration config)
    {
    }

    /// <summary>The source for the <c>-s</c> option: a URI, "-" for standard input, or a file.</summary>
    /// <param name="sourceFileName">The option's value.</param>
    /// <param name="useUrls">Whether it is a URI.</param>
    /// <exception cref="XPathException">The URI can't be resolved.</exception>
    protected virtual Source ProcessSourceFile(string sourceFileName, bool useUrls)
    {
        if (sourceFileName is null)
        {
            throw new ArgumentNullException(nameof(sourceFileName));
        }
        var config = Configuration;
        if (useUrls || CommandLineOptions.IsImplicitUri(sourceFileName))
        {
            var cwd = CommandLineOptions.CurrentWorkingDirectoryUri;
            var request = new ResourceRequest
            {
                RelativeUri = sourceFileName,
                BaseUri = cwd,
                Uri = Functions.JavaUri.Create(cwd).Resolve(sourceFileName).ToString(),
                Nature = ResourceRequest.XmlNature,
                Purpose = ResourceRequest.AnyPurpose,
            };
            return request.Resolve(config.ResourceResolver, new DirectResourceResolver(config))!;
        }
        if (sourceFileName == "-")
        {
            return new StreamSource(Console.OpenStandardInput(), CommandLineOptions.CurrentWorkingDirectoryUri);
        }
        if (!File.Exists(sourceFileName))
        {
            Quit("Source file " + sourceFileName + " does not exist", 2);
        }
        return new StreamSource { SystemId = Resource.JavaFile.ToUri(sourceFileName) };
    }

    /// <summary>Compiles the query: from standard input ("-"), a string in braces (<c>-qs</c>), a
    /// URI (through the module URI resolver), or a file.</summary>
    /// <param name="compiler">The compiler.</param>
    /// <param name="queryFileName">The query's file name, URI, "-", or text in braces.</param>
    /// <param name="useUrls">Whether the name is a URI.</param>
    internal virtual XQueryExecutable CompileQuery(XQueryCompiler compiler, string queryFileName, bool useUrls)
    {
        var config = Configuration;
        if (queryFileName == "-")
        {
            compiler.UnderlyingStaticContext.BaseUri = CommandLineOptions.CurrentWorkingDirectoryUri;
            return compiler.Compile(Console.In);
        }
        if (queryFileName.StartsWith("{", StringComparison.Ordinal) && queryFileName.EndsWith("}", StringComparison.Ordinal))
        {
            var q = queryFileName.Substring(1, queryFileName.Length - 2);
            compiler.UnderlyingStaticContext.BaseUri = CommandLineOptions.CurrentWorkingDirectoryUri;
            return compiler.Compile(q);
        }
        if (useUrls || CommandLineOptions.IsImplicitUri(queryFileName))
        {
            var resolver = compiler.ModuleUriResolver;
            var isStandardResolver = false;
            if (resolver is null)
            {
                resolver = config.StandardModuleUriResolver;
                isStandardResolver = true;
            }
            while (true)
            {
                string[] locations = [queryFileName];
                StreamSource[]? sources;
                try
                {
                    sources = resolver.Resolve(null, null, locations);
                }
                catch (XPathException e)
                {
                    throw new SaxonApiException(e);
                }
                catch (Exception)
                {
                    throw new SaxonApiException(new XPathException("Exception in ModuleURIResolver: ", "XQST0059"));
                }
                if (sources is null)
                {
                    if (isStandardResolver)
                    {
                        Quit("System problem: standard ModuleURIResolver returned null", 4);
                    }
                    resolver = config.StandardModuleUriResolver;
                    isStandardResolver = true;
                }
                else
                {
                    if (sources.Length != 1)
                    {
                        Quit("Module URI Resolver must return a single StreamSource", 2);
                    }
                    try
                    {
                        var queryText = Sagain.Query.QueryReader.ReadSourceQuery(config, sources[0], config.ValidCharacterChecker);
                        compiler.UnderlyingStaticContext.BaseUri = sources[0].SystemId;
                        return compiler.Compile(queryText);
                    }
                    catch (XPathException e)
                    {
                        throw new SaxonApiException(e);
                    }
                }
            }
        }
        using var queryStream = new FileStream(queryFileName, FileMode.Open, FileAccess.Read);
        compiler.UnderlyingStaticContext.BaseUri = Resource.JavaFile.ToUri(queryFileName);
        return compiler.Compile(queryStream);
    }

    /// <summary>Parses the source document and makes it the context item (unless the query
    /// doesn't use it).</summary>
    /// <param name="sourceInput">The source, or null.</param>
    /// <param name="exp">The compiled query.</param>
    /// <param name="evaluator">The evaluator.</param>
    internal virtual void ProcessSource(Source? sourceInput, XQueryExecutable exp, XQueryEvaluator evaluator)
    {
        if (sourceInput is not null && !Streaming)
        {
            var config = Configuration;
            var builder = _processor!.NewDocumentBuilder();
            builder.UnderlyingTreeModel = exp.IsUpdateQuery ? Om.TreeModel.LinkedTree : config.DefaultTreeModel;
            if (ShowTime)
            {
                config.Logger.LogInfo("Processing " + sourceInput.SystemId);
            }
            if (!exp.UnderlyingCompiledQuery.UsesContextItem)
            {
                config.Logger.LogWarning("Source document ignored - query can be evaluated without reference to the context item");
                return;
            }
            builder.DtdValidation = config.GetBooleanProperty(Feature.DtdValidation);
            var doc = builder.Build(sourceInput);
            evaluator.SetContextItem(doc);
        }
    }

    /// <summary>Runs the query, wrapping the result if <c>-wrap</c> was given.</summary>
    /// <param name="exp">The compiled query.</param>
    /// <param name="evaluator">The evaluator.</param>
    /// <param name="input">The source (for streaming), or null.</param>
    /// <param name="destination">Where the result goes.</param>
    internal virtual void RunQuery(XQueryExecutable exp, XQueryEvaluator evaluator, Source? input, IDestination destination)
    {
        try
        {
            if (Wrap)
            {
                try
                {
                    var e = exp.UnderlyingCompiledQuery;
                    var results = e.Iterator(evaluator.UnderlyingQueryContext);
                    var resultDoc = Sagain.Query.QueryResult.Wrap(results, Configuration);
                    _processor!.WriteXdmValue(XdmValue.Wrap(resultDoc), destination);
                    destination.CloseAndNotify();
                }
                catch (XPathException e1)
                {
                    throw new SaxonApiException(e1);
                }
            }
            else if (Streaming)
            {
                // Saxon-HE doesn't stream (Streaming fails above)
                throw new NotSupportedException("Streaming is not supported");
            }
            else
            {
                evaluator.Run(destination);
            }
        }
        finally
        {
            if (_closeTraceDestination)
            {
                _traceDestination?.Close();
            }
            foreach (var logger in _listenerLoggers)
            {
                logger.Close();
            }
            _listenerLoggers.Clear();
        }
    }

    /// <summary>Ends the command: reports the message and throws <see cref="CommandExitException"/>
    /// with the exit code (or, with <c>-quit:off</c>, an <see cref="InvalidOperationException"/>).</summary>
    /// <param name="message">The message.</param>
    /// <param name="code">The exit code.</param>
    protected void Quit(string message, int code)
    {
        if (Config is not null)
        {
            Config.Logger.LogWarning(message);
        }
        else
        {
            ErrorOutput.WriteLine(message);
        }
        if (_allowExit)
        {
            throw new CommandExitException(code, message);
        }
        throw new InvalidOperationException(message);
    }

    /// <summary>Reports a usage error and the options the command recognizes, and ends the
    /// command: with exit code 0 if the message is empty (<c>-?</c>), otherwise 2.</summary>
    /// <param name="message">The error, or "" to show only the usage.</param>
    protected void BadUsage(string message)
    {
        var logger = Configuration.Logger;
        if (!string.IsNullOrEmpty(message))
        {
            logger.LogError(message);
        }
        if (!ShowTime)
        {
            logger.LogInfo(SaxonVersion.ProductTitle);
        }
        logger.LogInfo("Usage: see https://www.saxonica.com/documentation/index.html#!using-xquery/commandline");
        logger.LogInfo("Format: " + CommandLineOptions.GetCommandName(this) + " options params");
        var options = new CommandLineOptions();
        SetPermittedOptions(options);
        logger.LogInfo("Options available:" + options.DisplayPermittedOptions());
        logger.LogInfo("Use -XYZ:? for details of option XYZ or --? to list configuration features");
        logger.LogInfo("Params: ");
        logger.LogInfo("  param=value           Set query string parameter");
        logger.LogInfo("  +param=filename       Set query document parameter");
        logger.LogInfo("  ?param=expression     Set query parameter using XPath");
        logger.LogInfo("  !param=value          Set serialization parameter");
        if (_allowExit)
        {
            throw new CommandExitException(string.IsNullOrEmpty(message) ? 0 : 2, message);
        }
        throw new InvalidOperationException(message);
    }

    /// <summary>Writes the compiled query's expression tree for <c>-explain</c>, to the named
    /// file or else to the error output.</summary>
    private void Explain(XQueryExecutable exp)
    {
        var output = string.IsNullOrEmpty(ExplainOutputFileName)
            ? _processor!.NewSerializer(ErrorOutput)
            : _processor!.NewSerializer(new FileInfo(ExplainOutputFileName));
        output.SetOutputProperty(Serializer.Property.Method, "xml");
        output.SetOutputProperty(Serializer.Property.Indent, "yes");
        output.SetOutputProperty(Serializer.Property.OmitXmlDeclaration, "yes");
        // The Java also sets saxon:indent-spaces to 2 when processor.equals(getSaxonEdition()),
        // which compares a Processor with a string and is never true.
        exp.Explain(output);
        ErrorOutput.Flush();
    }

    /// <summary>Creates a file, and its directory, if they don't exist.</summary>
    /// <param name="file">The file.</param>
    public static void CreateFileIfNecessary(FileInfo file)
    {
        if (file is null)
        {
            throw new ArgumentNullException(nameof(file));
        }
        if (!file.Exists)
        {
            file.Directory?.Create();
            using (file.Create())
            {
            }
        }
    }

    // Opens a file for a trace listener, to be closed when the run ends.
    private Logger OpenListenerLogger(string fileName)
    {
        var logger = StandardLogger.MakeLogger(fileName);
        _listenerLoggers.Add(logger);
        return logger;
    }
}
