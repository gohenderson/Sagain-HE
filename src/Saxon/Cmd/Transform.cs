// Ported from net/sf/saxon/Transform.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Trans.Packages;
using Sagain.Value;
using Feature = Sagain.Lib.Feature;
using NamespaceConstant = Sagain.Lib.NamespaceConstant;
using ResourceRequest = Sagain.Lib.ResourceRequest;

namespace Sagain.Cmd;

/// <summary>
/// The XSLT command line: <c>sagain transform -s:source -xsl:stylesheet -o:output</c> and the
/// other options of Saxon's <c>net.sf.saxon.Transform</c>.
/// </summary>
/// <remarks>
/// <para>Options that need what the port hasn't got fail with a message: <c>-a</c> (the stylesheet named by <c>&lt;?xml-stylesheet?&gt;</c>),
/// <c>-explain</c>, <c>-export</c>, trace listeners (<c>-T</c>, <c>-TC</c>, <c>-TP</c>),
/// <c>-init</c>, <c>-or</c>, <c>-scmin</c> and <c>-stublib</c>; and as in Saxon-HE, schemas.</para>
/// <para>New in the port: <see cref="Output"/> and <see cref="ErrorOutput"/>, where the primary
/// result and the messages go (standard output and standard error unless set), so a program can
/// run the command without a process of its own; and a usage message ends the command by
/// throwing <see cref="CommandExitException"/>, where the Java calls <c>System.exit</c>.</para>
/// </remarks>
internal class Transform
{
    private Processor? _processor;
    private XsltCompiler? _compiler;
    private Logger? _traceDestination;
    private bool _closeTraceDestination;

    // The files the command opened for its trace listeners (-Tout, -TC, -TP). New in the port:
    // the Java leaves them to be closed when the process ends, but the port's commands can run
    // in a process that goes on (as the tests do), so they are closed when the run ends.
    private readonly List<Logger> _listenerLoggers = [];
    private readonly List<Source> _resolvedSources = [];

    /// <summary>Whether file names are URIs (<c>-u</c>).</summary>
    protected bool UseUrls { get; set; }

    /// <summary>Whether to show timings (<c>-t</c>).</summary>
    protected bool ShowTime { get; set; }

    /// <summary>How many times to run the transformation (<c>-repeat</c>).</summary>
    protected int Repeat { get; set; } = 1;

    /// <summary>The class name of the source parser (<c>-x</c>).</summary>
    protected string? SourceParserName { get; set; }

    /// <summary>Whether the transformation is schema-aware.</summary>
    protected bool SchemaAware { get; set; }

    /// <summary>Whether a failure ends the command with an exit code (unless <c>-quit:off</c>).</summary>
    protected bool AllowExit { get; set; } = true;

    /// <summary>Whether to run the transformation (unless <c>-nogo</c>).</summary>
    protected bool Run { get; set; } = true;

    /// <summary>Where the primary result goes when there is no <c>-o</c> option: standard output
    /// unless set. New in the port.</summary>
    public Stream Output { get; set; } = Console.OpenStandardOutput();

    /// <summary>Where messages go: standard error unless set. New in the port.</summary>
    public TextWriter ErrorOutput { get; set; } = Console.Error;

    /// <summary>Runs the command line and exits the process with its exit code.</summary>
    /// <param name="args">The command line's arguments.</param>
    public static void Main(string[] args) => new Transform().Execute(args);

    /// <summary>Runs the command line, exiting the process with an exit code if it fails.</summary>
    /// <param name="args">The command line's arguments.</param>
    public void Execute(string[] args)
    {
        try
        {
            DoTransform(args);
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
        options.AddRecognizedOption("a", CommandLineOptions.TypeBoolean,
                                    "Use <?xml-stylesheet?> processing instruction to identify stylesheet");
        options.AddRecognizedOption("catalog", CommandLineOptions.TypeFilename | CommandLineOptions.ValueRequired,
                                    "Use specified catalog file to resolve URIs");
        options.AddRecognizedOption("config", CommandLineOptions.TypeFilename | CommandLineOptions.ValueRequired,
                                    "Use specified configuration file");
        options.AddRecognizedOption("dtd", CommandLineOptions.TypeEnumeration,
                                    "Validate using DTD");
        options.SetPermittedValues("dtd", ["on", "off", "recover"], "on");
        options.AddRecognizedOption("ea", CommandLineOptions.TypeBoolean,
                                    "Enable assertions");
        options.AddRecognizedOption("expand", CommandLineOptions.TypeBoolean,
                                    "Expand attribute defaults from DTD or Schema");
        options.AddRecognizedOption("explain", CommandLineOptions.TypeFilename,
                                    "Display compiled expression tree and optimization decisions in human-readable form");
        options.AddRecognizedOption("export", CommandLineOptions.TypeFilename | CommandLineOptions.ValueRequired,
                                    "Export compiled stylesheet to specified SEF file");
        options.AddRecognizedOption("ext", CommandLineOptions.TypeBoolean,
                                    "Allow calls to Java extension functions and xsl:result-document");
        options.AddRecognizedOption("im", CommandLineOptions.TypeQName | CommandLineOptions.ValueRequired,
                                    "Name of initial mode");
        options.AddRecognizedOption("init", CommandLineOptions.TypeClassname,
                                    "User-supplied code to initialize the Saxon Configuration");
        options.AddRecognizedOption("it", CommandLineOptions.TypeQName,
                                    "Name of initial template");
        options.AddRecognizedOption("jit", CommandLineOptions.TypeBoolean,
                                    "Enable just-in-time compilation");
        options.AddRecognizedOption("json", CommandLineOptions.TypeFilename | CommandLineOptions.ValueRequired,
                                    "Source JSON file for primary input");
        options.AddRecognizedOption("l", CommandLineOptions.TypeBoolean,
                                    "Maintain line numbers for source documents");
        options.AddRecognizedOption("lib", CommandLineOptions.TypeFilenameList | CommandLineOptions.ValueRequired,
                                    "List of file names of library packages used by the stylesheet");
        options.AddRecognizedOption("license", CommandLineOptions.TypeBoolean,
                                    "Check for local license file");
        options.AddRecognizedOption("nogo", CommandLineOptions.TypeBoolean,
                                    "Compile only, no evaluation");
        options.AddRecognizedOption("now", CommandLineOptions.TypeDateTime | CommandLineOptions.ValueRequired,
                                    "Run with specified current date/time");
        options.AddRecognizedOption("ns", CommandLineOptions.TypeString | CommandLineOptions.ValueRequired,
                                    "Default namespace for element names (URI, or ##any, or ##html5)");
        options.AddRecognizedOption("o", CommandLineOptions.TypeFilename | CommandLineOptions.ValueRequired,
                                    "Use specified file for primary output");
        options.AddRecognizedOption("opt", CommandLineOptions.TypeString | CommandLineOptions.ValueRequired,
                                    "Enable/disable optimization options [-]cfgjklmnrsvwx");
        options.AddRecognizedOption("or", CommandLineOptions.TypeClassname | CommandLineOptions.ValueRequired,
                                    "Use named OutputURIResolver class");
        options.AddRecognizedOption("outval", CommandLineOptions.TypeEnumeration | CommandLineOptions.ValueRequired,
                                    "Action when validation of output file fails");
        options.SetPermittedValues("outval", ["recover", "fatal"], null);
        options.AddRecognizedOption("p", CommandLineOptions.TypeBoolean,
                                    "Recognize query parameters in URI passed to doc()");
        options.AddRecognizedOption("quit", CommandLineOptions.TypeBoolean | CommandLineOptions.ValueRequired,
                                    "Quit JVM if transformation fails");
        options.AddRecognizedOption("r", CommandLineOptions.TypeClassname | CommandLineOptions.ValueRequired,
                                    "Use named URIResolver class");
        options.AddRecognizedOption("relocate", CommandLineOptions.TypeBoolean,
                                    "Produce relocatable packages");
        options.AddRecognizedOption("repeat", CommandLineOptions.TypeInteger | CommandLineOptions.ValueRequired,
                                    "Run N times for performance measurement");
        options.AddRecognizedOption("s", CommandLineOptions.TypeFilename | CommandLineOptions.ValueRequired,
                                    "Source XML file for primary input");
        options.AddRecognizedOption("sa", CommandLineOptions.TypeBoolean,
                                    "Run in schema-aware mode");
        options.AddRecognizedOption("scmin", CommandLineOptions.TypeFilename | CommandLineOptions.ValueRequired,
                                    "Pre-load schema in SCM format");
        options.AddRecognizedOption("strip", CommandLineOptions.TypeEnumeration | CommandLineOptions.ValueRequired,
                                    "Handling of whitespace text nodes in source documents");
        options.SetPermittedValues("strip", ["none", "all", "ignorable"], null);
        options.AddRecognizedOption("stublib", CommandLineOptions.TypeFilename | CommandLineOptions.ValueRequired,
                                    "JSON file holding function signatures, for SaxonJS");
        options.AddRecognizedOption("t", CommandLineOptions.TypeBoolean,
                                    "Display version and timing information, and names of output files");
        options.AddRecognizedOption("target", CommandLineOptions.TypeEnumeration | CommandLineOptions.ValueRequired,
                                    "Target Saxon edition for execution via -export");
        options.SetPermittedValues("target", ["EE", "PE", "HE", "JS", "JS2", "JS3"], null);
        options.AddRecognizedOption("T", CommandLineOptions.TypeClassname,
                                    "Use named TraceListener class, or standard TraceListener");
        options.AddRecognizedOption("TJ", CommandLineOptions.TypeBoolean,
                                    "Debug binding and execution of extension functions");
        options.SetPermittedValues("TJ", ["on", "off"], "on");
        options.AddRecognizedOption("Tlevel", CommandLineOptions.TypeString,
                                    "Level of detail for trace listener output");
        options.SetPermittedValues("Tlevel", ["none", "low", "normal", "high"], "normal");
        options.AddRecognizedOption("Tout", CommandLineOptions.TypeFilename | CommandLineOptions.ValueRequired,
                                    "File for trace listener output");
        options.AddRecognizedOption("TC", CommandLineOptions.TypeFilename | CommandLineOptions.ValueRequired,
                                    "Write coverage data to specified output file");
        options.AddRecognizedOption("TP", CommandLineOptions.TypeFilename | CommandLineOptions.ValueRequired,
                                    "Use profiling trace listener, with specified output file");
        options.AddRecognizedOption("TPxsl", CommandLineOptions.TypeFilename | CommandLineOptions.ValueRequired,
                                    "Stylesheet for formatting -TP output");
        options.AddRecognizedOption("threads", CommandLineOptions.TypeInteger | CommandLineOptions.ValueRequired,
                                    "Run stylesheet on directory of files divided in N threads");
        options.AddRecognizedOption("tree", CommandLineOptions.TypeEnumeration | CommandLineOptions.ValueRequired,
                                    "Use specified tree model for source documents");
        options.SetPermittedValues("tree", ["linked", "tiny", "tinyc"], null);
        options.AddRecognizedOption("traceout", CommandLineOptions.TypeFilename | CommandLineOptions.ValueRequired,
                                    "File for output of trace() and -T output");
        options.AddRecognizedOption("u", CommandLineOptions.TypeBoolean,
                                    "Interpret filename arguments as URIs");
        options.SetPermittedValues("u", ["on", "off"], "on");
        options.AddRecognizedOption("val", CommandLineOptions.TypeEnumeration,
                                    "Apply validation to source documents");
        options.SetPermittedValues("val", ["strict", "lax"], "strict");
        options.AddRecognizedOption("versionmsg", CommandLineOptions.TypeBoolean,
                                    "No longer used");
        options.AddRecognizedOption("warnings", CommandLineOptions.TypeEnumeration | CommandLineOptions.ValueRequired,
                                    "No longer used");
        options.SetPermittedValues("warnings", ["silent", "recover", "fatal"], null);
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
        options.AddRecognizedOption("xsl", CommandLineOptions.TypeFilename | CommandLineOptions.ValueRequired,
                                    "Main stylesheet file");
        options.AddRecognizedOption("xsltversion", CommandLineOptions.TypeEnumeration | CommandLineOptions.ValueRequired,
                                    "XSLT version: '3.0' or '4.0'");
        options.SetPermittedValues("xsltversion", ["3.0", "4.0"], null);
        options.AddRecognizedOption("y", CommandLineOptions.TypeClassname | CommandLineOptions.ValueRequired,
                                    "Use named XMLReader class for parsing stylesheet and schema documents");
        options.AddRecognizedOption("?", CommandLineOptions.ValueProhibited,
                                    "Display command line help text");
    }

    /// <summary>Runs the command line.</summary>
    /// <param name="args">The command line's arguments.</param>
    /// <exception cref="CommandExitException">The command ended with an exit code (when
    /// <c>-quit:off</c> isn't given).</exception>
    public void DoTransform(string[] args)
    {
        if (args is null)
        {
            throw new ArgumentNullException(nameof(args));
        }
        string? sourceXmlFileName = null;
        string? sourceJsonFileName = null;
        string? styleFileName = null;
        FileInfo? outputFile = null;
        string? outputFileName = null;
        var useAssociatedStylesheet = false;
        var wholeDirectory = false;
        var explain = false;
        string? explainOutputFileName = null;
        var export = false;
        string? exportOutputFileName = null;
        string? additionalSchemas = null;
        var threadCount = 0;
        var jit = true;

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

        SchemaAware = false;
        Processor? processor = null;
        var configFileName = options.GetOptionValue("config");
        if (configFileName is not null)
        {
            if (!File.Exists(configFileName))
            {
                Quit("Configuration file " + configFileName + " does not exist", 2);
            }
            try
            {
                var fileConfig = new Trans.ConfigurationReader { Logger = new StandardLogger(ErrorOutput) }
                    .MakeConfiguration(new StreamSource { SystemId = Resource.JavaFile.ToUri(configFileName) });
                fileConfig.Logger = new StandardLogger(ErrorOutput);
                InitializeConfiguration(fileConfig);
                processor = new Processor(fileConfig);
                // Java: schema-aware if the file's edition is EE; the port's is always HE.
            }
            catch (XPathException e)
            {
                Quit(e.Message, 2);
            }
        }
        if (processor is null)
        {
            SchemaAware = options.TestIfSchemaAware();
            processor = new Processor(true);
            var newConfig = processor.Implementation;
            newConfig.Logger = new StandardLogger(ErrorOutput);
            InitializeConfiguration(newConfig);
            _processor = processor;
            try
            {
                SetFactoryConfiguration(SchemaAware, null);
                newConfig.DefaultXsltCompilerInfo.IsSchemaAware = SchemaAware;
            }
            catch (Exception err) when (err is not CommandExitException)
            {
                ErrorOutput.WriteLine(err);
                Quit(err.Message, 2);
            }
        }
        _processor = processor!;
        var config = _processor.Implementation;
        _traceDestination = new StandardLogger(ErrorOutput);

        try
        {
            options.ApplyToConfiguration(_processor);
            var compiler = _compiler = _processor.NewXsltCompiler();
            AllowExit = options.GetOptionValue("quit") != "off";
            useAssociatedStylesheet = options.GetOptionValue("a") == "on";

            var value = options.GetOptionValue("explain");
            if (value is not null)
            {
                explain = true;
                _processor.SetConfigurationProperty(Feature.TraceOptimizerDecisions, true);
                jit = false;
                compiler.JustInTimeCompilation = jit;
                if (value.Length > 0)
                {
                    explainOutputFileName = CommandLineOptions.CoerceImplicitOutputUri(value);
                }
            }
            value = options.GetOptionValue("export");
            if (value is not null)
            {
                export = true;
                jit = false;
                compiler.JustInTimeCompilation = jit;
                compiler.CompileForExport = true;
                if (value.Length > 0)
                {
                    exportOutputFileName = CommandLineOptions.CoerceImplicitOutputUri(value);
                }
            }
            value = options.GetOptionValue("target");
            if (value is not null)
            {
                compiler.TargetEdition = value;
            }
            value = options.GetOptionValue("relocate");
            if (value is not null && value != "off")
            {
                compiler.Relocatable = true;
            }
            value = options.GetOptionValue("jit");
            if (value is not null)
            {
                if (value == "on" && exportOutputFileName is null && Run)
                {
                    if (export)
                    {
                        jit = false;
                        config.Logger.LogWarning("Warning: -jit:on is ignored when -export:on is set");
                    }
                    else
                    {
                        jit = true;
                    }
                }
                else if (value == "off")
                {
                    jit = false;
                }
                compiler.JustInTimeCompilation = jit;
            }
            value = options.GetOptionValue("lib");
            if (value is not null)
            {
                var packs = new HashSet<string>();
                foreach (var n in value.Split([Path.PathSeparator], StringSplitOptions.RemoveEmptyEntries))
                {
                    packs.Add(n);
                }
                PackageLibrary? lib = null;
                try
                {
                    var files = new List<FileInfo>(packs.Count);
                    foreach (var p in packs)
                    {
                        files.Add(new FileInfo(p));
                    }
                    lib = new PackageLibrary(compiler.UnderlyingCompilerInfo, files);
                }
                catch (XPathException e)
                {
                    Quit(e.Message, 2);
                }
                compiler.UnderlyingCompilerInfo.PackageLibrary = lib!;
            }
            value = options.GetOptionValue("ns");
            if (value is not null)
            {
                if (value == "##any")
                {
                    compiler.UnprefixedElementMatchingPolicy = UnprefixedElementMatchingPolicy.AnyNamespace;
                }
                else if (value == "##html5")
                {
                    compiler.DefaultElementNamespace = NamespaceConstant.Xhtml;
                    compiler.UnprefixedElementMatchingPolicy = UnprefixedElementMatchingPolicy.DefaultNamespaceOrNone;
                }
                else
                {
                    compiler.DefaultElementNamespace = value;
                }
            }
            value = options.GetOptionValue("o");
            if (value is not null)
            {
                outputFileName = CommandLineOptions.CoerceImplicitOutputUri(value);
            }
            value = options.GetOptionValue("nogo");
            if (value is not null)
            {
                if (jit)
                {
                    config.Logger.LogWarning("Warning: -jit:on is ignored when -nogo is set");
                }
                Run = false;
                compiler.JustInTimeCompilation = false;
            }
            value = options.GetOptionValue("p");
            if (value == "on")
            {
                config.SetConfigurationProperty(Feature.RecognizeUriQueryParameters, true);
                UseUrls = true;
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
            value = options.GetOptionValue("s");
            if (value is not null)
            {
                sourceXmlFileName = value;
            }
            value = options.GetOptionValue("json");
            if (value is not null)
            {
                sourceJsonFileName = value;
            }
            value = options.GetOptionValue("threads");
            if (value is not null)
            {
                threadCount = int.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
            }
            value = options.GetOptionValue("t");
            if (value is not null)
            {
                config.Logger.LogInfo(SaxonVersion.ProductTitle);
                config.Logger.LogInfo(PlatformVersion);
                _processor.SetConfigurationProperty(Feature.Timing, true);
                ShowTime = true;
            }
            ITraceListener? traceListener = null;
            value = options.GetOptionValue("T");
            if (value is not null)
            {
                var traceOut = options.GetOptionValue("Tout");
                if (traceOut is not null)
                {
                    config.TraceListenerOutputFile = traceOut;
                }
                if (value.Length == 0)
                {
                    traceListener = new XsltTraceListener();
                    if (traceOut is not null)
                    {
                        try
                        {
                            traceListener.SetOutputDestination(OpenListenerLogger(traceOut));
                        }
                        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                        {
                            throw new XPathException(e.Message, e);
                        }
                    }
                }
                else
                {
                    traceListener = config.MakeTraceListener(value);
                }
                _processor.SetConfigurationProperty(Feature.TraceListener, traceListener);
                _processor.SetConfigurationProperty(Feature.LineNumbering, true);

                value = options.GetOptionValue("Tlevel");
                if (value is not null && traceListener is AbstractTraceListener atl)
                {
                    var level = TraceLevel.None;
                    try
                    {
                        level = TraceCodeInjector.LevelValue(value);
                    }
                    catch (ArgumentException)
                    {
                        Quit("Invalid trace level " + value, 2);
                    }
                    var info = compiler.UnderlyingCompilerInfo;
                    var injector = (TraceCodeInjector)info.CodeInjector!;
                    if (config.DefaultXsltCompilerInfo.CodeInjector is XsltTraceCodeInjector globalXsltInjector)
                    {
                        // This is to handle the case where the configuration-level options are picked up
                        // in a call of fn:transform - see bug #6498
                        globalXsltInjector.SetTraceLevel(level);
                    }
                    atl.SetLevelOfDetail(level);
                    injector.SetTraceLevel(level);
                }
            }

            value = options.GetOptionValue("TC");
            if (value is not null)
            {
                traceListener = new CoverageTraceListener();
                _processor.SetConfigurationProperty(Feature.TraceListener, traceListener);
                _processor.SetConfigurationProperty(Feature.LineNumbering, true);
                compiler.JustInTimeCompilation = false;
                compiler.UnderlyingCompilerInfo.CodeInjector = new XsltTraceCodeInjector();
                if (value.Length != 0)
                {
                    traceListener.SetOutputDestination(OpenListenerLogger(value));
                }
            }

            value = options.GetOptionValue("TP");
            if (value is not null)
            {
                var timing = new TimingTraceListener();
                traceListener = timing;
                _processor.SetConfigurationProperty(Feature.TraceListener, traceListener);
                _processor.SetConfigurationProperty(Feature.LineNumbering, true);
                compiler.UnderlyingCompilerInfo.CodeInjector = new TimingCodeInjector();
                if (value.Length != 0)
                {
                    traceListener.SetOutputDestination(OpenListenerLogger(value));
                }
                var formatter = options.GetOptionValue("TPxsl");
                if (formatter is not null)
                {
                    if (UseUrls)
                    {
                        if (Uri.TryCreate(formatter, UriKind.Absolute, out var url))
                        {
                            timing.SetStylesheet(url);
                        }
                        else
                        {
                            ErrorOutput.WriteLine("Invalid URL " + formatter + " - ignored");
                        }
                    }
                    else
                    {
                        timing.SetStylesheet(new Uri(Path.GetFullPath(formatter)));
                    }
                }
            }
            value = options.GetOptionValue("traceout");
            if (value is null)
            {
                _traceDestination ??= config.Logger;
            }
            else
            {
                switch (value)
                {
                    case "#err":
                        _traceDestination = new StandardLogger(ErrorOutput);
                        break;
                    case "#out":
                        _traceDestination = new StandardLogger(new StreamWriter(Output));
                        break;
                    case "#null":
                        _traceDestination = null;
                        break;
                    default:
                        _traceDestination = StandardLogger.MakeLogger(value);
                        _closeTraceDestination = true;
                        break;
                }
            }
            value = options.GetOptionValue("u");
            if (value is not null)
            {
                UseUrls = value == "on";
            }
            value = options.GetOptionValue("x");
            if (value is not null)
            {
                SourceParserName = value;
                _processor.SetConfigurationProperty(Feature.SourceParserClass, SourceParserName);
            }
            value = options.GetOptionValue("xsd");
            if (value is not null)
            {
                additionalSchemas = value;
            }
            value = options.GetOptionValue("xsdversion");
            if (value is not null)
            {
                _processor.SetConfigurationProperty(Feature.XsdVersion, value);
            }
            value = options.GetOptionValue("xsl");
            if (value is not null)
            {
                styleFileName = value;
            }
            value = options.GetOptionValue("xsltversion");
            if (value is not null)
            {
                compiler.XsltLanguageVersion = value;
            }
            value = options.GetOptionValue("y");
            if (value is not null)
            {
                _processor.SetConfigurationProperty(Feature.StyleParserClass, value);
            }
            value = options.GetOptionValue("?");
            if (value is not null)
            {
                BadUsage("");
            }
            // (Saxon-HE: no license to check)

            ApplyLocalOptions(options, config);

            if (sourceXmlFileName is not null && sourceJsonFileName is not null)
            {
                BadUsage("-s and -json options cannot be used together");
            }
            if (options.GetOptionValue("it") is not null && useAssociatedStylesheet)
            {
                BadUsage("-it and -a options cannot be used together");
            }
            if (sourceJsonFileName is not null && useAssociatedStylesheet)
            {
                BadUsage("-json and -a options cannot be used together");
            }
            if (options.GetOptionValue("xsiloc") is not null && options.GetOptionValue("val") is null)
            {
                config.Logger.LogWarning("-xsiloc is ignored when -val is absent");
            }

            var positional = options.PositionalOptions;
            var currentPositionalOption = 0;
            if (Run && options.GetOptionValue("it") is null && sourceXmlFileName is null && sourceJsonFileName is null)
            {
                if (positional.Count == currentPositionalOption)
                {
                    BadUsage("No source file name");
                }
                sourceXmlFileName = positional[currentPositionalOption++];
            }
            if (!useAssociatedStylesheet && styleFileName is null)
            {
                if (positional.Count <= currentPositionalOption)
                {
                    BadUsage("No stylesheet file name");
                }
                styleFileName = positional[currentPositionalOption++];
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
            if (options.GetOptionValue("stublib") is not null)
            {
                Quit("Stub function libraries (-stublib) are not available in this port", 2);
            }
            if (additionalSchemas is not null)
            {
                // CommandLineOptions.loadAdditionalSchemas: Saxon-HE isn't schema-aware
                throw new SaxonApiException("The -xsd option requires a Saxon-EE license");
            }
            options.ApplyStaticParams(compiler);

            var sources = new List<Source>();
            if (sourceXmlFileName is not null)
            {
                wholeDirectory = CommandLineOptions.LoadDocuments(sourceXmlFileName, UseUrls, _processor, false, sources);
                if (UseUrls || CommandLineOptions.IsImplicitUri(sourceXmlFileName))
                {
                    _resolvedSources.AddRange(sources);
                }
                sources = Preprocess(sources);
                if (wholeDirectory)
                {
                    if (outputFileName is null)
                    {
                        Quit("To process a directory, -o must be specified", 2);
                    }
                    else if (outputFileName == sourceXmlFileName)
                    {
                        Quit("Output directory must be different from input", 2);
                    }
                    else
                    {
                        outputFile = new FileInfo(outputFileName);
                        if (!Directory.Exists(outputFileName))
                        {
                            Quit("Input is a directory, but output is not", 2);
                        }
                    }
                }
            }
            if (outputFileName is not null && !wholeDirectory)
            {
                outputFile = new FileInfo(outputFileName);
                if (Directory.Exists(outputFileName))
                {
                    Quit("Output is a directory, but input is not", 2);
                }
            }

            if (useAssociatedStylesheet)
            {
                if (wholeDirectory)
                {
                    ProcessDirectoryAssoc(sources, outputFile!, options);
                }
                else
                {
                    ProcessFileAssoc(sources[0], null, outputFile, options);
                }
                return;
            }

            var startTime = Now();
            var isUri = UseUrls || CommandLineOptions.IsImplicitUri(styleFileName!);
            XsltExecutable? sheet = null;
            Source? styleSource = null;
            if (isUri)
            {
                var cwd = CommandLineOptions.CurrentWorkingDirectoryUri;
                var request = new ResourceRequest
                {
                    RelativeUri = styleFileName,
                    BaseUri = cwd,
                    Uri = Functions.JavaUri.Create(cwd).Resolve(styleFileName!).ToString(),
                    Nature = ResourceRequest.XsltNature,
                    Purpose = ResourceRequest.AnyPurpose,
                };
                styleSource = request.Resolve(config.ResourceResolver, new DirectResourceResolver(config));
                if (styleSource is not null)
                {
                    _resolvedSources.Add(styleSource);
                }
            }
            else if (styleFileName == "-")
            {
                styleSource = new StreamSource(Console.OpenStandardInput(), CommandLineOptions.CurrentWorkingDirectoryUri);
            }
            else
            {
                var library = config.DefaultXsltCompilerInfo.PackageLibrary;
                var details = library.FindDetailsForAlias(styleFileName!);
                if (details is not null)
                {
                    var pack = compiler.ObtainPackageWithAlias(styleFileName!);
                    sheet = pack.Link();
                }
                else
                {
                    if (!File.Exists(styleFileName))
                    {
                        Quit("Stylesheet file " + styleFileName + " does not exist", 2);
                    }
                    styleSource = new StreamSource { SystemId = Resource.JavaFile.ToUri(styleFileName!) };
                }
            }

            if (styleSource is null && sheet is null)
            {
                Quit("URIResolver for stylesheet file must return a Source", 2);
            }

            if (sheet is null)
            {
                if (export)
                {
                    Quit("Exporting a compiled stylesheet (-export) is not available in this port", 2);
                }
                var repeatComp = Math.Min(Repeat, 20);
                if (repeatComp <= 1)
                {
                    sheet = compiler.Compile(styleSource!);
                    if (ShowTime)
                    {
                        var endTime = Now();
                        config.Logger.LogInfo("Stylesheet compilation time: " + Trans.Timer.ShowExecutionTimeNano(endTime - startTime));
                    }
                }
                else
                {
                    startTime = Now();
                    long totalTime = 0;
                    var standardLogger = config.Logger as StandardLogger;
                    var threshold = standardLogger?.Threshold ?? 0;
                    for (var j = -repeatComp; j < repeatComp; j++)
                    {
                        if (j == 0)
                        {
                            startTime = Now();
                            if (standardLogger is not null)
                            {
                                standardLogger.Threshold = threshold;
                            }
                        }
                        else if (j < 0 && standardLogger is not null)
                        {
                            standardLogger.Threshold = Logger.Error;
                        }
                        sheet = compiler.Compile(styleSource!);
                        if (ShowTime && j >= 0)
                        {
                            var endTime = Now();
                            var elapsed = endTime - startTime;
                            config.Logger.LogInfo("Stylesheet compilation time: " + Trans.Timer.ShowExecutionTimeNano(elapsed));
                            startTime = endTime;
                            totalTime += elapsed;
                        }
                    }
                    if (ShowTime)
                    {
                        config.Logger.LogInfo("Average compilation time: " + Trans.Timer.ShowExecutionTimeNano(totalTime / repeatComp));
                    }
                }
            }

            if (explain && sheet is not null)
            {
                var output = explainOutputFileName is null
                    ? _processor.NewSerializer(ErrorOutput)
                    : _processor.NewSerializer(new FileInfo(explainOutputFileName));
                output.SetOutputProperty(Serializer.Property.Method, "xml");
                output.SetOutputProperty(Serializer.Property.Indent, "yes");
                output.SetOutputProperty(Serializer.Property.OmitXmlDeclaration, "yes");
                // The Java sets saxon:indent-spaces to 2 only for Saxon-PE and -EE.
                sheet.Explain(output);
                ErrorOutput.Flush();
            }

            if (Run)
            {
                try
                {
                    if (wholeDirectory)
                    {
                        if (threadCount > 0 && sources.Count > 1)
                        {
                            RunInThreads(threadCount, sources, sheet!, outputFile!, options);
                        }
                        else
                        {
                            ProcessDirectory(this, sources, sheet!, outputFile!, options);
                        }
                    }
                    else
                    {
                        var source = sources.Count == 0 ? null : sources[0];
                        ProcessFile(source, sheet!, outputFile, options);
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
        }
        catch (CommandExitException)
        {
            throw;
        }
        catch (TerminationException err)
        {
            Quit(err.Message, 1);
        }
        catch (SaxonApiException err)
        {
            Quit(err.Message, 2);
        }
        catch (XPathException err)
        {
            Quit("Transformation failed: " + err.Message, 2);
        }
        catch (LicenseException err)
        {
            Quit("Transformation failed with license problem: " + err.Message, 2);
        }
        catch (Exception err2) when (err2 is not CommandExitException)
        {
            ErrorOutput.WriteLine(err2);
            Quit("Fatal error during transformation: " + err2.GetType().FullName + ": " + err2.Message, 2);
        }
        finally
        {
            foreach (var source in _resolvedSources)
            {
                CommandLineOptions.CloseResolvedSource(source);
            }
            _resolvedSources.Clear();
        }
    }

    // TransformThread: each thread transforms a share of the directory's files.
    private void RunInThreads(int threadCount, List<Source> sources, XsltExecutable sheet, FileInfo outputDir,
                              CommandLineOptions options)
    {
        if (threadCount > sources.Count)
        {
            threadCount = sources.Count;
        }
        var sourcesPerThread = sources.Count / threadCount;
        var rem = sources.Count % threadCount;
        var threads = new List<Thread>();
        for (int i = 0, j = 0, z; i < sources.Count; j++, i += sourcesPerThread + z)
        {
            z = j < rem ? 1 : 0; // split remainder of sources amongst rem threads
            var share = sources.GetRange(i, sourcesPerThread + z);
            var thread = new Thread(() =>
            {
                try
                {
                    ProcessDirectory(this, share, sheet, outputDir, options);
                }
                catch (Exception err)
                {
                    ErrorOutput.WriteLine(err);
                }
            });
            threads.Add(thread);
            thread.Start();
        }
        foreach (var thread in threads)
        {
            thread.Join();
        }
    }

    /// <summary>A description of the platform, for <c>-t</c> (Java <c>Platform.getPlatformVersion()</c>).</summary>
    internal static string PlatformVersion =>
        ".NET " + Environment.Version + " on " + System.Runtime.InteropServices.RuntimeInformation.OSDescription;

    /// <summary>Runs the command line (the command name is ignored).</summary>
    /// <param name="args">The command line's arguments.</param>
    /// <param name="command">The command's name.</param>
    public void DoTransform(string[] args, string command) => DoTransform(args);

    /// <summary>Changes the configuration before it is used; does nothing unless overridden.</summary>
    /// <param name="config">The configuration.</param>
    protected virtual void InitializeConfiguration(Configuration config)
    {
    }

    /// <summary>Sets up the configuration for schema-aware processing; does nothing unless overridden.</summary>
    /// <param name="schemaAware">Whether to be schema-aware.</param>
    /// <param name="className">The configuration class's name, or null.</param>
    public virtual void SetFactoryConfiguration(bool schemaAware, string? className)
    {
    }

    /// <summary>Applies options a subclass recognizes; does nothing unless overridden.</summary>
    /// <param name="options">The options.</param>
    /// <param name="config">The configuration.</param>
    internal virtual void ApplyLocalOptions(CommandLineOptions options, Configuration config)
    {
    }

    /// <summary>Changes the sources before they are transformed; returns them unchanged unless overridden.</summary>
    /// <param name="sources">The sources.</param>
    public virtual List<Source> Preprocess(List<Source> sources) => sources;

    /// <summary>The configuration.</summary>
    protected Configuration Configuration =>
        (_processor ?? throw new InvalidOperationException("No processor yet")).Implementation;

    /// <summary>Ends the command: reports the message and throws <see cref="CommandExitException"/>
    /// with the exit code (or, with <c>-quit:off</c>, an <see cref="InvalidOperationException"/>,
    /// where the Java throws a <c>RuntimeException</c>).</summary>
    /// <param name="message">The message.</param>
    /// <param name="code">The exit code.</param>
    protected void Quit(string message, int code)
    {
        if (_processor is not null)
        {
            Configuration.Logger.LogWarning(message);
        }
        else
        {
            ErrorOutput.WriteLine(message);
        }
        if (AllowExit)
        {
            throw new CommandExitException(code, message);
        }
        throw new InvalidOperationException(message);
    }

    private static FileInfo MakeOutputFile(FileInfo directory, string localName, XsltExecutable sheet)
    {
        var mediaType = sheet.UnderlyingCompiledStylesheet.PrimarySerializationProperties.GetProperty("media-type");
        var suffix = mediaType switch
        {
            "text/html" => ".html",
            "text/plain" => ".txt",
            _ => ".xml",
        };
        var prefix = localName;
        if (localName.EndsWith(".xml", StringComparison.Ordinal) || localName.EndsWith(".XML", StringComparison.Ordinal))
        {
            prefix = localName.Substring(0, localName.Length - 4);
        }
        return new FileInfo(Path.Combine(directory.FullName, prefix + suffix));
    }

    /// <summary>Makes a transformer for a stylesheet, with the options for the initial mode, the
    /// current date and time, and assertions.</summary>
    /// <param name="sheet">The compiled stylesheet.</param>
    /// <param name="options">The options.</param>
    internal virtual Xslt30Transformer NewTransformer(XsltExecutable sheet, CommandLineOptions options)
    {
        var config = Configuration;
        var transformer = sheet.Load30();
        transformer.TraceFunctionLogger = _traceDestination;
        var initialMode = options.GetOptionValue("im");
        if (initialMode is not null)
        {
            transformer.InitialMode = QName.FromClarkName(initialMode);
        }
        var now = options.GetOptionValue("now");
        if (now is not null)
        {
            try
            {
                var currentDateTime = (DateTimeValue)DateTimeValue.MakeDateTimeValue(BmpString.Of(now), config.ConversionRules).AsAtomic();
                transformer.UnderlyingController.SetCurrentDateTime(currentDateTime);
            }
            catch (XPathException e)
            {
                throw new SaxonApiException("Failed to set current time: " + e.Message, e);
            }
        }
        if (options.GetOptionValue("ea") is "on" or "off")
        {
            // As the Java: -ea:off enables assertions too
            transformer.UnderlyingController.AssertionsEnabled = true;
        }
        return transformer;
    }

    /// <summary>The time from a high-resolution clock, in nanoseconds.</summary>
    protected static long Now() => Trans.Timer.NanoTime();

    // Transforms each source in a directory with the stylesheet it names in <?xml-stylesheet?>.
    private void ProcessDirectoryAssoc(List<Source> sources, FileInfo outputDir, CommandLineOptions options)
    {
        var failures = 0;
        foreach (var source in sources)
        {
            var localName = GetLocalFileName(source);
            try
            {
                ProcessFileAssoc(source, localName, outputDir, options);
            }
            catch (SaxonApiException err)
            {
                failures++;
                Configuration.Logger.LogWarning("While processing " + localName + ": " + err.Message + '\n');
            }
        }
        if (failures > 0)
        {
            throw new XPathException(failures + " transformation" + (failures == 1 ? "" : "s") + " failed");
        }
    }

    // Transforms one source with the stylesheet it names in <?xml-stylesheet?>. With a local
    // name, the output file is a directory to make the output file in.
    private void ProcessFileAssoc(Source sourceInput, string? localName, FileInfo? outputFile, CommandLineOptions options)
    {
        var processor = _processor!;
        var compiler = _compiler!;
        if (ShowTime)
        {
            Configuration.Logger.LogInfo("Processing " + sourceInput.SystemId + " using associated stylesheet");
        }
        var startTime = Now();

        var sourceDoc = processor.NewDocumentBuilder().Build(sourceInput);

        var style = compiler.GetAssociatedStylesheet(sourceDoc.AsSource(), null, null, null);
        XsltExecutable sheet;
        try
        {
            sheet = compiler.Compile(style);
        }
        finally
        {
            // The resolver opened the file, and the port's parser doesn't close a source's
            // stream (the Java's SAX parser closes it)
            (style as StreamSource)?.Stream?.Dispose();
        }

        if (ShowTime)
        {
            Configuration.Logger.LogInfo("Prepared associated stylesheet " + style.SystemId);
        }

        var transformer = NewTransformer(sheet, options);

        var outFile = outputFile;
        if (outFile is not null && Directory.Exists(outFile.FullName))
        {
            outFile = MakeOutputFile(outFile, localName!, sheet);
        }

        var serializer = outputFile is null ? processor.NewSerializer(Output) : processor.NewSerializer(outFile!);
        try
        {
            options.SetSerializationProperties(serializer);
        }
        catch (ArgumentException e)
        {
            Quit(e.Message, 2);
        }

        transformer.SetGlobalContextItem(sourceDoc);
        transformer.ApplyTemplates(sourceDoc, serializer);

        if (ShowTime)
        {
            var endTime = Now();
            Configuration.Logger.LogInfo("Execution time: " + Trans.Timer.ShowExecutionTimeNano(endTime - startTime));
        }
    }

    private static void ProcessDirectory(Transform t, List<Source> sources, XsltExecutable sheet, FileInfo outputDir,
                                         CommandLineOptions options)
    {
        var failures = 0;
        foreach (var source in sources)
        {
            var localName = GetLocalFileName(source);
            try
            {
                var outputFile = MakeOutputFile(outputDir, localName, sheet);
                t.ProcessFile(source, sheet, outputFile, options);
            }
            catch (SaxonApiException err)
            {
                failures++;
                t.Configuration.Logger.LogInfo("While processing " + localName + ": " + err.Message + '\n');
            }
        }
        if (failures > 0)
        {
            throw new SaxonApiException(failures + " transformation" + (failures == 1 ? "" : "s") + " failed");
        }
    }

    private static string GetLocalFileName(Source source)
    {
        try
        {
            var path = new Functions.JavaUri(source.SystemId!).DecodedPath ?? "";
            var sep = path.LastIndexOf('/');
            return sep < 0 ? path : path.Substring(sep + 1);
        }
        catch (FormatException err)
        {
            throw new ArgumentException(err.Message);
        }
    }

    /// <summary>Transforms one source (or none) with a compiled stylesheet, <c>-repeat</c> times.</summary>
    /// <param name="source">The source, or null.</param>
    /// <param name="sheet">The compiled stylesheet.</param>
    /// <param name="outputFile">The output file, or null for <see cref="Output"/>.</param>
    /// <param name="options">The options.</param>
    internal virtual void ProcessFile(Source? source, XsltExecutable sheet, FileInfo? outputFile, CommandLineOptions options)
    {
        var processor = _processor!;
        long totalTime = 0;
        var runs = 0;
        var halfway = Repeat / 2 - 1;
        var jsonSource = options.GetOptionValue("json");
        for (var r = 0; r < Repeat; r++)
        {
            // repeat is for internal testing/timing
            if (ShowTime)
            {
                var msg = "Processing ";
                if (source is not null)
                {
                    msg += source.SystemId;
                }
                else if (jsonSource is not null)
                {
                    msg += "JSON from " + jsonSource;
                }
                else
                {
                    msg += " (no source document)";
                }
                var initialModeOption = options.GetOptionValue("im");
                if (initialModeOption is not null)
                {
                    msg += " initial mode = " + initialModeOption;
                }
                var initialTemplateOption = options.GetOptionValue("it");
                if (initialTemplateOption is not null)
                {
                    msg += " initial template = " + (initialTemplateOption.Length == 0 ? "xsl:initial-template" : initialTemplateOption);
                }
                Configuration.Logger.LogInfo(msg);
            }
            var startTime = Now();
            if (r == halfway)
            {
                runs = 0;
                totalTime = 0;
            }
            runs++;
            if (r < halfway)
            {
                _traceDestination = null;
            }
            var transformer = NewTransformer(sheet, options);
            Serializer serializer;
            if (outputFile is null)
            {
                transformer.BaseOutputURI = CommandLineOptions.CurrentWorkingDirectoryUri;
                serializer = processor.NewSerializer(Output);
            }
            else
            {
                serializer = processor.NewSerializer(outputFile);
            }
            try
            {
                options.SetSerializationProperties(serializer);
            }
            catch (ArgumentException e)
            {
                Quit(e.Message, 2);
            }

            bool buildResultTree;
            var buildTreeProperty = serializer.GetOutputProperty(Serializer.Property.BuildTree);
            if (buildTreeProperty == "yes")
            {
                buildResultTree = true;
            }
            else if (buildTreeProperty == "no")
            {
                buildResultTree = false;
            }
            else
            {
                var method = serializer.GetOutputProperty(Serializer.Property.Method);
                buildResultTree = !(method is "json" or "adaptive");
            }

            var initialTemplate = options.GetOptionValue("it");
            if (source is not null)
            {
                var pss = sheet.UnderlyingCompiledStylesheet;
                var requirement = pss.GlobalContextRequirement;
                bool buildSourceTree;
                if (requirement is null)
                {
                    buildSourceTree = initialTemplate is not null || !transformer.UnderlyingController.InitialMode.IsDeclaredStreamable;
                }
                else
                {
                    buildSourceTree = requirement.ContextValueOptionality != Optionality.Prohibited;
                }
                if (buildSourceTree)
                {
                    var builder = processor.NewDocumentBuilder();
                    builder.DtdValidation = Configuration.GetBooleanProperty(Feature.DtdValidation);
                    builder.WhitespacePolicy = sheet.getWhitespaceStrippingPolicy();
                    builder.UnderlyingTreeModel = Configuration.DefaultTreeModel;
                    // (The Java adds a filter to strip type annotations, and the stylesheet's
                    // imported schema: Saxon-HE has no schemas.)
                    var node = builder.Build(source);
                    transformer.SetGlobalContextItem(node, true);
                    source = new NodeSource(node.UnderlyingNode);
                }
            }

            XdmItem? jsonContextItem = null;
            if (jsonSource is not null)
            {
                try
                {
                    using var jsonReader = new StreamReader(jsonSource, System.Text.Encoding.UTF8);
                    var jsonTree = processor.NewJsonBuilder().ParseJson(jsonReader);
                    if (!jsonTree.Empty)
                    {
                        transformer.SetGlobalContextItem(jsonContextItem = jsonTree.ItemAt(0));
                    }
                }
                catch (IOException e)
                {
                    throw new SaxonApiException("Cannot read JSON input: " + e.Message);
                }
            }

            options.ApplyFileParams(processor, transformer);

            if (initialTemplate is not null)
            {
                var initialTemplateName = initialTemplate.Length == 0
                    ? new QName("xsl", NamespaceConstant.Xslt, "initial-template")
                    : QName.FromClarkName(initialTemplate);
                if (buildResultTree)
                {
                    transformer.CallTemplate(initialTemplateName, serializer);
                }
                else
                {
                    serializer.SerializeXdmValue(transformer.CallTemplate(initialTemplateName));
                }
            }
            else if (jsonContextItem is not null)
            {
                if (buildResultTree)
                {
                    transformer.ApplyTemplates(jsonContextItem, serializer);
                }
                else
                {
                    serializer.SerializeXdmValue(transformer.ApplyTemplates(jsonContextItem));
                }
            }
            else if (buildResultTree)
            {
                transformer.ApplyTemplates(source, serializer);
            }
            else
            {
                if (source is null)
                {
                    // As ApplyTemplates(Source, IDestination) with no source
                    throw new SaxonApiException(new XPathException("No initial match selection supplied", "XTDE0044"));
                }
                serializer.SerializeXdmValue(transformer.ApplyTemplates(source));
            }

            var endTime2 = Now();
            totalTime += endTime2 - startTime;
            if (ShowTime)
            {
                Configuration.Logger.LogInfo("Execution time: " + Trans.Timer.ShowExecutionTimeNano(endTime2 - startTime));
                Configuration.Logger.LogInfo(Trans.Timer.ShowMemoryUsed());
                if (Repeat > 1)
                {
                    Configuration.Logger.LogInfo("-------------------------------");
                    GC.Collect();
                }
            }
            if (Repeat == 999999 && totalTime > 60000)
            {
                break;
            }
        }
        if (Repeat > 1)
        {
            Configuration.Logger.LogInfo("*** Average execution time over last " + runs + " runs: " +
                                         Trans.Timer.ShowExecutionTimeNano(totalTime / runs));
        }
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
        logger.LogInfo("Usage: see https://www.saxonica.com/documentation/index.html#!using-xsl/commandline");
        logger.LogInfo("Format: " + CommandLineOptions.GetCommandName(this) + " options params");
        var options = new CommandLineOptions();
        SetPermittedOptions(options);
        logger.LogInfo("Options available:" + options.DisplayPermittedOptions());
        logger.LogInfo("Use -XYZ:? for details of option XYZ");
        logger.LogInfo("Params: ");
        logger.LogInfo("  param=value           Set stylesheet string parameter");
        logger.LogInfo("  +param=filename       Set stylesheet document parameter");
        logger.LogInfo("  ?param=expression     Set stylesheet parameter using XPath");
        logger.LogInfo("  !param=value          Set serialization parameter");
        if (AllowExit)
        {
            throw new CommandExitException(string.IsNullOrEmpty(message) ? 0 : 2, message);
        }
        throw new InvalidOperationException(message);
    }

    // Opens a file for a trace listener, to be closed when the run ends.
    private Logger OpenListenerLogger(string fileName)
    {
        var logger = StandardLogger.MakeLogger(fileName);
        _listenerLoggers.Add(logger);
        return logger;
    }
}
