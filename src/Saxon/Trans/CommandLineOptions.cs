// Ported from net/sf/saxon/trans/CommandLineOptions.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using System.Text;
using Saxon.Api;
using Saxon.Lib;
using Saxon.Om;
using Feature = Saxon.Lib.Feature;
using NamespaceConstant = Saxon.Lib.NamespaceConstant;
using ResourceRequest = Saxon.Lib.ResourceRequest;
using TreeModel = Saxon.Om.TreeModel;

namespace Saxon.Trans;

/// <summary>
/// The options on a command line (for <see cref="Cmd.Transform"/> and <see cref="Cmd.Query"/>): which are
/// recognized, their values, and the parameters (<c>name=value</c>, <c>+name=file</c>,
/// <c>?name=expr</c>, <c>!name=value</c>) and configuration features (<c>--name:value</c>).
/// </summary>
/// <remarks>
/// The Java keeps the options in <c>Properties</c> and <c>HashMap</c>s, so it sets the parameters
/// and features in hash order; the port keeps them in the order they are given. The error output
/// (<see cref="ErrorOutput"/>) is new in the port: the Java writes to <c>System.err</c>.
/// </remarks>
internal sealed class CommandLineOptions
{
    /// <summary>An option whose value is "on" or "off".</summary>
    public const int TypeBoolean = 1;

    /// <summary>An option whose value is a file name.</summary>
    public const int TypeFilename = 2;

    /// <summary>An option whose value is a class name.</summary>
    public const int TypeClassname = 3;

    /// <summary>An option whose value is one of a list.</summary>
    public const int TypeEnumeration = 4;

    /// <summary>An option whose value is an integer.</summary>
    public const int TypeInteger = 5;

    /// <summary>An option whose value is a QName in Clark notation.</summary>
    public const int TypeQName = 6;

    /// <summary>An option whose value is a list of file names.</summary>
    public const int TypeFilenameList = 7;

    /// <summary>An option whose value is a date and time.</summary>
    public const int TypeDateTime = 8;

    /// <summary>An option whose value is a string.</summary>
    public const int TypeString = 9;

    /// <summary>An option whose value is two integers.</summary>
    public const int TypeIntegerPair = 10;

    /// <summary>The option must have a value.</summary>
    public const int ValueRequired = 1 << 8;

    /// <summary>The option must not have a value.</summary>
    public const int ValueProhibited = 2 << 8;

    private readonly Dictionary<string, int> _recognizedOptions = [];
    private readonly Dictionary<string, string> _optionHelp = [];
    private readonly Dictionary<string, string> _namedOptions = [];
    private readonly Dictionary<string, string> _configOptions = [];
    private readonly Dictionary<string, List<string>> _permittedValues = [];
    private readonly Dictionary<string, string> _defaultValues = [];
    private readonly List<string> _positionalOptions = [];
    private readonly Dictionary<string, string> _paramValues = [];
    private readonly Dictionary<string, string> _paramExpressions = [];
    private readonly Dictionary<string, string> _paramFiles = [];
    private readonly Dictionary<string, string> _serializationParams = [];

    /// <summary>Sets a parameter (Java <c>ParamSetter</c>).</summary>
    /// <param name="name">The parameter's name.</param>
    /// <param name="value">Its value.</param>
    public delegate void ParamSetter(QName name, XdmValue value);

    /// <summary>Where help for an option goes: standard error unless set. New in the port.</summary>
    public TextWriter ErrorOutput { get; set; } = Console.Error;

    /// <summary>The URI of the current directory, ending in a slash (Java <c>getCurrentWorkingDirectory()</c>).</summary>
    public static Uri CurrentWorkingDirectory => new(CurrentWorkingDirectoryUri);

    // The URI of the current directory as a string, as java.net.URI shows it.
    internal static string CurrentWorkingDirectoryUri => Resource.JavaFile.ToUri(Environment.CurrentDirectory);

    /// <summary>Recognizes an option.</summary>
    /// <param name="option">The option's name, without the hyphen.</param>
    /// <param name="optionProperties">Its type, combined with <see cref="ValueRequired"/> or <see cref="ValueProhibited"/>.</param>
    /// <param name="helpText">What it means.</param>
    public void AddRecognizedOption(string option, int optionProperties, string helpText)
    {
        _recognizedOptions[option] = optionProperties;
        _optionHelp[option] = helpText;
        if ((optionProperties & 0xff) == TypeBoolean)
        {
            SetPermittedValues(option, ["on", "off"], "on");
        }
    }

    /// <summary>Sets the values an option may have.</summary>
    /// <param name="option">The option's name.</param>
    /// <param name="values">The values.</param>
    /// <param name="defaultValue">The value when the option is given with none, or null.</param>
    public void SetPermittedValues(string option, string[] values, string? defaultValue)
    {
        _permittedValues[option] = JavaHashSetOrder(values);
        if (defaultValue is not null)
        {
            _defaultValues[option] = defaultValue;
        }
    }

    // The distinct values in the order a Java HashSet<String> holding them iterates, as the Java
    // lists permitted values in that order.
    private static List<string> JavaHashSetOrder(string[] values)
    {
        var seen = new HashSet<string>();
        var distinct = new List<string>(values.Length);
        foreach (var v in values)
        {
            if (seen.Add(v))
            {
                distinct.Add(v);
            }
        }
        var capacity = 16;
        while (capacity < (int)(distinct.Count / .75f) + 1)
        {
            capacity <<= 1;
        }
        var table = new List<string>?[capacity];
        foreach (var v in distinct)
        {
            var hash = Str.StringTool.JavaHashCode(v);
            (table[(hash ^ (int)((uint)hash >> 16)) & (capacity - 1)] ??= []).Add(v);
        }
        var ordered = new List<string>(distinct.Count);
        foreach (var bucket in table)
        {
            if (bucket is not null)
            {
                ordered.AddRange(bucket);
            }
        }
        return ordered;
    }

    private static string DisplayPermittedValues(List<string> permittedValues)
    {
        var sb = new StringBuilder();
        foreach (var v in permittedValues)
        {
            if (sb.Length != 0)
            {
                sb.Append('|');
            }
            sb.Append(v.Length == 0 ? "\"\"" : v);
        }
        return sb.ToString();
    }

    /// <summary>Reads the options given on the command line.</summary>
    /// <param name="args">The command line's arguments.</param>
    /// <exception cref="XPathException">An option is wrong.</exception>
    public void SetActualOptions(string[] args)
    {
        if (args is null)
        {
            throw new ArgumentNullException(nameof(args));
        }
        foreach (var arg in args)
        {
            if (arg.Length == 0)
            {
                throw new XPathException("An empty string is not a valid command line option");
            }
            else if (arg == "-")
            {
                _positionalOptions.Add(arg);
            }
            else if (arg[0] == '-')
            {
                string option;
                var value = "";
                if (arg.Length > 2 && arg[1] == '-')
                {
                    var colon = arg.IndexOf(':');
                    if (colon > 0 && colon < arg.Length - 1)
                    {
                        option = arg.Substring(2, colon - 2);
                        value = arg.Substring(colon + 1);
                        _configOptions[option] = value;
                    }
                    else if (colon > 0 && colon == arg.Length - 1)
                    {
                        option = arg.Substring(2, colon - 2);
                        _configOptions[option] = "";
                    }
                    else
                    {
                        option = arg.Substring(2);
                        _configOptions[option] = "true";
                    }
                }
                else
                {
                    var colon = arg.IndexOf(':');
                    if (colon > 0 && colon < arg.Length - 1)
                    {
                        option = arg.Substring(1, colon - 1);
                        value = arg.Substring(colon + 1);
                    }
                    else
                    {
                        option = arg.Substring(1);
                    }
                    if (!_recognizedOptions.TryGetValue(option, out var prop))
                    {
                        throw new XPathException("Command line option -" + option +
                                                 " is not recognized. Options available: " + DisplayPermittedOptions());
                    }
                    if (_namedOptions.ContainsKey(option))
                    {
                        throw new XPathException("Command line option -" + option + " appears more than once");
                    }
                    else if (value == "?")
                    {
                        DisplayOptionHelp(option);
                        throw new XPathException("No processing requested");
                    }
                    else
                    {
                        if (value.Length == 0)
                        {
                            if ((prop & ValueRequired) != 0)
                            {
                                var msg = "Command line option -" + option + " requires a value";
                                if (_permittedValues.TryGetValue(option, out var pv))
                                {
                                    msg += ": permitted values are " + DisplayPermittedValues(pv);
                                }
                                throw new XPathException(msg);
                            }
                            if (_defaultValues.TryGetValue(option, out var defaultValue))
                            {
                                value = defaultValue;
                            }
                        }
                        else if ((prop & ValueProhibited) != 0)
                        {
                            throw new XPathException("Command line option -" + option + " does not expect a value");
                        }
                        if (_permittedValues.TryGetValue(option, out var permitted) && !permitted.Contains(value))
                        {
                            throw new XPathException("Bad option value " + arg +
                                                     ": permitted values are " + DisplayPermittedValues(permitted));
                        }
                        _namedOptions[option] = value;
                    }
                }
            }
            else
            {
                var eq = arg.IndexOf('=');
                if (eq >= 1)
                {
                    var keyword = arg.Substring(0, eq);
                    var value = eq < arg.Length - 1 ? arg.Substring(eq + 1) : "";
                    var ch = arg[0];
                    if (ch == '!' && eq >= 2)
                    {
                        _serializationParams[keyword.Substring(1)] = value;
                    }
                    else if (ch == '?' && eq >= 2)
                    {
                        _paramExpressions[keyword.Substring(1)] = value;
                    }
                    else if (ch == '+' && eq >= 2)
                    {
                        _paramFiles[keyword.Substring(1)] = value;
                    }
                    else
                    {
                        _paramValues[keyword] = value;
                    }
                }
                else
                {
                    _positionalOptions.Add(arg);
                }
            }
        }
    }

    /// <summary>Whether the command line sets any parameters.</summary>
    public bool DefinesParameterValues =>
        _serializationParams.Count > 0 || _paramExpressions.Count > 0 || _paramFiles.Count > 0 || _paramValues.Count > 0;

    /// <summary>Whether an option asks for schema-aware processing (<c>-sa</c>, <c>-outval</c>,
    /// <c>-val</c>, <c>-vlax</c>, <c>-xsd</c> or <c>-xsdversion</c>).</summary>
    public bool TestIfSchemaAware() =>
        GetOptionValue("sa") is not null || GetOptionValue("outval") is not null || GetOptionValue("val") is not null
        || GetOptionValue("vlax") is not null || GetOptionValue("xsd") is not null || GetOptionValue("xsdversion") is not null;

    /// <summary>Applies the options that set up the configuration.</summary>
    /// <param name="processor">The processor whose configuration they set.</param>
    /// <exception cref="SaxonApiException">An option's value is wrong.</exception>
    public void ApplyToConfiguration(Processor processor)
    {
        if (processor is null)
        {
            throw new ArgumentNullException(nameof(processor));
        }
        var config = processor.Implementation;
        if (_configOptions.ContainsKey("?"))
        {
            ErrorOutput.WriteLine(FeatureKeys(processor.Edition));
            return;
        }
        foreach (var entry in _configOptions)
        {
            var name = entry.Key;
            var value = entry.Value;
            var fullName = "http://saxon.sf.net/feature/" + name;
            if (!name.StartsWith("parserFeature?", StringComparison.Ordinal)
                && !name.StartsWith("parserProperty?", StringComparison.Ordinal))
            {
                if (FeatureIndex.Exists(fullName))
                {
                    var f = FeatureIndex.GetData(fullName) ?? throw new SaxonApiException("Unknown configuration feature " + name);
                    if (f.Type == typeof(bool))
                    {
                        Configuration.RequireBoolean(name, value);
                    }
                    else if (f.Type == typeof(int))
                    {
                        JavaIntegerValueOf(value);
                    }
                    else if (f.Type != typeof(string))
                    {
                        throw new SaxonApiException("Property --" + name + " cannot be supplied as a string");
                    }
                }
                else
                {
                    throw new SaxonApiException("Unknown configuration property --" + name);
                }
            }
            try
            {
                config.SetConfigurationProperty(fullName, value);
            }
            catch (ArgumentException err)
            {
                throw new SaxonApiException("Incorrect value for --" + name + ": " + err.Message);
            }
        }

        var optionValue = GetOptionValue("catalog");
        if (optionValue is not null)
        {
            var catalogs = new List<string>();
            if (GetOptionValue("u") is not null || IsImplicitUri(optionValue))
            {
                var request = new ResourceRequest
                {
                    Nature = "urn:oasis:names:tc:entity:xmlns:xml:catalog",
                    Purpose = ResourceRequest.AnyPurpose,
                };
                foreach (var s in optionValue.Split(';'))
                {
                    Source sourceInput;
                    try
                    {
                        request.Uri = s;
                        sourceInput = new DirectResourceResolver(config).Resolve(request)
                                      ?? throw new XPathException("Catalog file not found: " + s);
                    }
                    catch (XPathException e)
                    {
                        throw new SaxonApiException("Catalog file not found: " + s, e);
                    }
                    catalogs.Add(sourceInput.SystemId!);
                }
            }
            else
            {
                foreach (var s in optionValue.Split(';'))
                {
                    if (!File.Exists(s) && !Directory.Exists(s))
                    {
                        throw new SaxonApiException("Catalog file not found: " + s);
                    }
                    catalogs.Add(Resource.JavaFile.ToUri(s));
                }
            }
            SetCatalogFiles(config, catalogs);
        }

        optionValue = GetOptionValue("dtd");
        if (optionValue is not null)
        {
            var mode = Validation.Default;
            switch (optionValue)
            {
                case "on":
                    config.SetConfigurationProperty(Feature.DtdValidation, true);
                    mode = Validation.Strict;
                    break;
                case "off":
                    config.SetConfigurationProperty(Feature.DtdValidation, false);
                    mode = Validation.Skip;
                    break;
                case "recover":
                    config.SetConfigurationProperty(Feature.DtdValidation, true);
                    config.SetConfigurationProperty(Feature.DtdValidationRecoverable, true);
                    mode = Validation.Lax;
                    break;
            }
            config.ParseOptions = config.ParseOptions.WithDtdValidationMode(mode);
        }
        optionValue = GetOptionValue("ea");
        if (optionValue is not null)
        {
            config.DefaultXsltCompilerInfo.IsAssertionsEnabled = Configuration.RequireBoolean("ea", optionValue);
        }
        optionValue = GetOptionValue("expand");
        if (optionValue is not null)
        {
            // The Java sets this in the default parse options; the port keeps it in the configuration
            config.ExpandAttributeDefaults = Configuration.RequireBoolean("expand", optionValue);
        }
        optionValue = GetOptionValue("ext");
        if (optionValue is not null)
        {
            config.SetConfigurationProperty(Feature.AllowExternalFunctions, Configuration.RequireBoolean("ext", optionValue));
        }
        optionValue = GetOptionValue("l");
        if (optionValue is not null)
        {
            config.SetConfigurationProperty(Feature.LineNumbering, Configuration.RequireBoolean("l", optionValue));
        }
        optionValue = GetOptionValue("m");
        if (optionValue is not null)
        {
            config.SetConfigurationProperty(Feature.MessageEmitterClass, optionValue);
        }
        optionValue = GetOptionValue("opt");
        if (optionValue is not null)
        {
            config.SetConfigurationProperty(Feature.OptimizationLevel, optionValue);
        }
        optionValue = GetOptionValue("or");
        if (optionValue is not null)
        {
            // The port has no OutputURIResolver (it has IResultDocumentResolver instead)
            throw new SaxonApiException("Class " + optionValue + " is not an OutputURIResolver");
        }
        optionValue = GetOptionValue("outval");
        if (optionValue is not null)
        {
            var isRecover = optionValue == "recover";
            config.SetConfigurationProperty(Feature.ValidationWarnings, isRecover);
            config.SetConfigurationProperty(Feature.ValidationComments, isRecover);
        }
        optionValue = GetOptionValue("r");
        if (optionValue is not null)
        {
            try
            {
                config.SetConfigurationProperty(Lib.FeatureKeys.ResourceResolverClass, optionValue);
            }
            catch (ArgumentException e)
            {
                throw new SaxonApiException(e.Message, e);
            }
        }
        optionValue = GetOptionValue("strip");
        if (optionValue is not null)
        {
            config.SetConfigurationProperty(Feature.StripWhitespace, optionValue);
        }
        optionValue = GetOptionValue("T");
        if (optionValue is not null)
        {
            config.SetConfigurationProperty(Feature.CompileWithTracing, true);
        }
        optionValue = GetOptionValue("TJ");
        if (optionValue is not null)
        {
            config.SetConfigurationProperty(Feature.TraceExternalFunctions, Configuration.RequireBoolean("TJ", optionValue));
        }
        optionValue = GetOptionValue("tree");
        if (optionValue is not null)
        {
            switch (optionValue)
            {
                case "linked":
                    config.DefaultTreeModel = TreeModel.LinkedTree;
                    break;
                case "tiny":
                    config.DefaultTreeModel = TreeModel.TinyTree;
                    break;
                case "tinyc":
                    config.DefaultTreeModel = TreeModel.TinyTreeCondensed;
                    break;
            }
        }
        optionValue = GetOptionValue("val");
        if (optionValue is not null)
        {
            if (optionValue == "strict")
            {
                processor.SetConfigurationProperty(Feature.SchemaValidation, Validation.Strict);
            }
            else if (optionValue == "lax")
            {
                processor.SetConfigurationProperty(Feature.SchemaValidation, Validation.Lax);
            }
        }
        optionValue = GetOptionValue("x");
        if (optionValue is not null)
        {
            processor.SetConfigurationProperty(Feature.SourceParserClass, optionValue);
        }
        optionValue = GetOptionValue("xi");
        if (optionValue is not null)
        {
            processor.SetConfigurationProperty(Feature.Xinclude, Configuration.RequireBoolean("xi", optionValue));
        }
        optionValue = GetOptionValue("xmlversion");
        if (optionValue is not null)
        {
            processor.SetConfigurationProperty(Feature.XmlVersion, optionValue);
        }
        optionValue = GetOptionValue("xsdversion");
        if (optionValue is not null)
        {
            processor.SetConfigurationProperty(Feature.XsdVersion, optionValue);
        }
        optionValue = GetOptionValue("xsiloc");
        if (optionValue is not null)
        {
            processor.SetConfigurationProperty(Feature.UseXsiSchemaLocation, Configuration.RequireBoolean("xsiloc", optionValue));
        }
        optionValue = GetOptionValue("y");
        if (optionValue is not null)
        {
            processor.SetConfigurationProperty(Feature.StyleParserClass, optionValue);
        }
        optionValue = GetOptionValue("init");
        if (optionValue is not null)
        {
            // The Java instantiates a net.sf.saxon.lib.Initializer, which the port hasn't got
            throw new SaxonApiException("Initializer classes (-init) are not available in the port: " + optionValue);
        }
    }

    // Integer.valueOf: a NumberFormatException (an IllegalArgumentException) for a bad number.
    private static void JavaIntegerValueOf(string value)
    {
        if (!int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _))
        {
            throw new FormatException("For input string: \"" + value + "\"");
        }
    }

    // The Java's Configuration.getResourceResolver() makes a CatalogResourceResolver when there's
    // none; the port's configuration has none by default (ARCHITECTURE.md, "lib: catalogs"), so
    // one is made here. It reports problems with catalogs to the configuration's logger (the
    // command's standard error), where xmlresolver writes to System.err.
    internal static void SetCatalogFiles(Configuration config, List<string> catalogs)
    {
        config.ResourceResolver ??= new CatalogResourceResolver(new Lib.Catalog.CatalogManager { Logger = config.Logger });
        if (config.ResourceResolver is IConfigurableResourceResolver crr)
        {
            SetCatalogFiles(crr, catalogs);
        }
        else
        {
            throw new InvalidOperationException("The resolver in the Configuration is not a ConfigurableResourceResolver");
        }
    }

    /// <summary>Sets the catalog files a resolver uses.</summary>
    /// <param name="crr">The resolver.</param>
    /// <param name="catalogs">The catalog files' URIs.</param>
    public static void SetCatalogFiles(IConfigurableResourceResolver crr, IList<string> catalogs)
    {
        if (crr is null)
        {
            throw new ArgumentNullException(nameof(crr));
        }
        crr.SetFeature(Lib.Catalog.ResolverFeatures.CatalogFiles, [.. catalogs ?? throw new ArgumentNullException(nameof(catalogs))]);
    }

    /// <summary>The recognized options, sorted, as a list for a message.</summary>
    public string DisplayPermittedOptions()
    {
        var options = new string[_recognizedOptions.Count];
        _recognizedOptions.Keys.CopyTo(options, 0);
        Array.Sort(options, CompareAsCollator);
        var sb = new StringBuilder(100);
        foreach (var opt in options)
        {
            sb.Append(" -").Append(opt);
        }
        sb.Append(" --?");
        return sb.ToString();
    }

    // Collator.getInstance() (English) for option names: letters compare alphabetically ignoring
    // case, punctuation before digits before letters, and where only case differs, lower case
    // comes first.
    private static int CompareAsCollator(string a, string b)
    {
        static int Weight(char c) =>
            char.IsLetter(c) ? 0x300 + char.ToLowerInvariant(c) : char.IsDigit(c) ? 0x200 + c : 0x100 + c;
        var n = Math.Min(a.Length, b.Length);
        for (var i = 0; i < n; i++)
        {
            var d = Weight(a[i]) - Weight(b[i]);
            if (d != 0)
            {
                return d;
            }
        }
        if (a.Length != b.Length)
        {
            return a.Length - b.Length;
        }
        for (var i = 0; i < n; i++)
        {
            if (a[i] != b[i])
            {
                return char.IsLower(a[i]) ? -1 : 1;
            }
        }
        return 0;
    }

    private void DisplayOptionHelp(string option)
    {
        ErrorOutput.WriteLine("Help for -" + option + " option");
        var prop = _recognizedOptions[option];
        if ((prop & ValueProhibited) == 0)
        {
            switch (prop & 0xff)
            {
                case TypeBoolean:
                    ErrorOutput.WriteLine("Value: on|off");
                    break;
                case TypeInteger:
                    ErrorOutput.WriteLine("Value: integer");
                    break;
                case TypeFilename:
                    ErrorOutput.WriteLine("Value: file name");
                    break;
                case TypeFilenameList:
                    ErrorOutput.WriteLine("Value: list of file names, semicolon-separated");
                    break;
                case TypeClassname:
                    ErrorOutput.WriteLine("Value: Java fully-qualified class name");
                    break;
                case TypeQName:
                    ErrorOutput.WriteLine("Value: QName in Clark notation ({uri}local)");
                    break;
                case TypeString:
                    ErrorOutput.WriteLine("Value: string");
                    break;
                case TypeIntegerPair:
                    ErrorOutput.WriteLine("Value: int,int");
                    break;
                case TypeEnumeration:
                    ErrorOutput.WriteLine("Value: one of " + DisplayPermittedValues(_permittedValues[option]));
                    break;
            }
        }
        ErrorOutput.WriteLine("Meaning: " + _optionHelp[option]);
    }

    /// <summary>The value of an option: "" if it was given with no value and has no default, or
    /// null if it wasn't given.</summary>
    /// <param name="option">The option's name.</param>
    public string? GetOptionValue(string option) => _namedOptions.TryGetValue(option, out var v) ? v : null;

    /// <summary>The arguments that aren't options or parameters, in order.</summary>
    public List<string> PositionalOptions => _positionalOptions;

    /// <summary>Sets the parameters given on the command line (as untyped atomic values, documents,
    /// or the values of XPath expressions).</summary>
    /// <param name="processor">The processor.</param>
    /// <param name="paramSetter">What sets each parameter.</param>
    /// <exception cref="SaxonApiException">A document can't be read, or an expression fails.</exception>
    public void SetParams(Processor processor, ParamSetter paramSetter)
    {
        if (processor is null)
        {
            throw new ArgumentNullException(nameof(processor));
        }
        if (paramSetter is null)
        {
            throw new ArgumentNullException(nameof(paramSetter));
        }
        foreach (var entry in _paramValues)
        {
            paramSetter(QName.FromClarkName(entry.Key), new XdmAtomicValue(entry.Value, XdmAtomicType.UntypedAtomic));
        }
        ApplyFileParameters(processor, paramSetter);
        foreach (var entry in _paramExpressions)
        {
            paramSetter(QName.FromClarkName(entry.Key), EvaluateParameterExpression(processor, entry.Value));
        }
    }

    private static XdmValue EvaluateParameterExpression(Processor processor, string value)
    {
        try
        {
            var xpc = processor.NewXPathCompiler();
            var xpe = xpc.Compile(value);
            return xpe.Load().Evaluate();
        }
        catch (SaxonApiException e)
        {
            throw new SaxonApiException("Failure evaluating XPath expression {" + value + "} on command line", e.InnerException!);
        }
    }

    private void ApplyFileParameters(Processor processor, ParamSetter paramSetter)
    {
        var useUrls = GetOptionValue("u") == "on";
        foreach (var entry in _paramFiles)
        {
            var sourceList = new List<Source>();
            LoadDocuments(entry.Value, useUrls, processor, true, sourceList);
            if (sourceList.Count > 0)
            {
                var builder = processor.NewDocumentBuilder();
                var nodeList = new List<XdmNode>(sourceList.Count);
                foreach (var source in sourceList)
                {
                    nodeList.Add(builder.Build(source));
                }
                paramSetter(QName.FromClarkName(entry.Key), new XdmValue(nodeList));
            }
            else
            {
                paramSetter(QName.FromClarkName(entry.Key), XdmEmptySequence.Instance);
            }
        }
    }

    /// <summary>Sets the serialization parameters given on the command line (<c>!name=value</c>).</summary>
    /// <param name="serializer">The serializer.</param>
    /// <exception cref="ArgumentException">A parameter's name or value is wrong.</exception>
    public void SetSerializationProperties(Serializer serializer)
    {
        if (serializer is null)
        {
            throw new ArgumentNullException(nameof(serializer));
        }
        foreach (var entry in _serializationParams)
        {
            var key = entry.Key;
            if (key.StartsWith("saxon:", StringComparison.Ordinal))
            {
                key = "{" + NamespaceConstant.Saxon + "}" + key.Substring(6);
            }
            serializer.SetOutputProperty(QName.FromClarkName(key), entry.Value);
        }
    }

    /// <summary>Sets the parameters given on the command line as static parameters of a stylesheet
    /// (all but the documents).</summary>
    /// <param name="compiler">The XSLT compiler.</param>
    /// <exception cref="SaxonApiException">An expression fails.</exception>
    public void ApplyStaticParams(XsltCompiler compiler)
    {
        if (compiler is null)
        {
            throw new ArgumentNullException(nameof(compiler));
        }
        var processor = compiler.Processor;
        foreach (var entry in _paramValues)
        {
            compiler.SetParameter(QName.FromClarkName(entry.Key), new XdmAtomicValue(entry.Value, XdmAtomicType.UntypedAtomic));
        }
        foreach (var entry in _paramExpressions)
        {
            compiler.SetParameter(QName.FromClarkName(entry.Key), EvaluateParameterExpression(processor, entry.Value));
        }
    }

    /// <summary>Sets the document parameters given on the command line (<c>+name=file</c>) as
    /// stylesheet parameters.</summary>
    /// <param name="processor">The processor.</param>
    /// <param name="transformer">The transformer.</param>
    /// <exception cref="SaxonApiException">A document can't be read.</exception>
    public void ApplyFileParams(Processor processor, Xslt30Transformer transformer)
    {
        if (transformer is null)
        {
            throw new ArgumentNullException(nameof(transformer));
        }
        if (_paramFiles.Count > 0)
        {
            var parameters = new Dictionary<QName, XdmValue>();
            ApplyFileParameters(processor, (name, value) => parameters[name] = value);
            transformer.SetStylesheetParameters(parameters);
        }
    }

    /// <summary>
    /// Closes the stream or reader of a source that a resource resolver opened for the command
    /// line. In the Java the parser closes its input when it finishes; the port's builders leave
    /// a caller's stream open, so the commands close the ones they asked for.
    /// </summary>
    /// <param name="source">The source, or null.</param>
    internal static void CloseResolvedSource(Source? source)
    {
        if (source is StreamSource stream)
        {
            stream.Stream?.Dispose();
            stream.Reader?.Dispose();
        }
    }

    /// <summary>
    /// Makes the sources for a source argument: a URI, "-" for standard input, a file, or a
    /// directory (each file in it that isn't hidden).
    /// </summary>
    /// <param name="sourceFileName">The argument.</param>
    /// <param name="useUrls">Whether the argument is a URI.</param>
    /// <param name="processor">The processor.</param>
    /// <param name="useSaxSource">Whether the Java would make SAX sources (ignored: the port
    /// reads streams).</param>
    /// <param name="sources">The list the sources are added to.</param>
    /// <returns>Whether the argument is a directory.</returns>
    /// <exception cref="SaxonApiException">The file doesn't exist, or the URI can't be resolved.</exception>
    public static bool LoadDocuments(string sourceFileName, bool useUrls, Processor processor, bool useSaxSource,
                                     List<Source> sources)
    {
        if (sourceFileName is null)
        {
            throw new ArgumentNullException(nameof(sourceFileName));
        }
        if (processor is null)
        {
            throw new ArgumentNullException(nameof(processor));
        }
        if (sources is null)
        {
            throw new ArgumentNullException(nameof(sources));
        }
        _ = useSaxSource;
        var config = processor.Implementation;
        if (useUrls || IsImplicitUri(sourceFileName))
        {
            Source? sourceInput;
            try
            {
                var request = new ResourceRequest
                {
                    Uri = sourceFileName,
                    Nature = ResourceRequest.XmlNature,
                    Purpose = ResourceRequest.AnyPurpose,
                };
                sourceInput = request.Resolve(config.ResourceResolver, new DirectResourceResolver(config));
            }
            catch (XPathException e)
            {
                throw new SaxonApiException(e);
            }
            sources.Add(sourceInput!);
            return false;
        }
        else if (sourceFileName == "-")
        {
            sources.Add(new StreamSource(Console.OpenStandardInput(), null));
            return false;
        }
        else if (Directory.Exists(sourceFileName))
        {
            // The Java lists the directory in the file system's order; the port sorts the names
            var files = Directory.GetFileSystemEntries(sourceFileName);
            Array.Sort(files, StringComparer.Ordinal);
            foreach (var file in files)
            {
                if (File.Exists(file) && !IsHidden(file))
                {
                    sources.Add(new StreamSource { SystemId = Resource.JavaFile.ToUri(file) });
                }
            }
            return true;
        }
        else if (File.Exists(sourceFileName))
        {
            sources.Add(new StreamSource { SystemId = Resource.JavaFile.ToUri(sourceFileName) });
            return false;
        }
        else
        {
            throw new SaxonApiException("Source file " + sourceFileName + " does not exist");
        }
    }

    // File.isHidden: on Unix, a name starting with a dot; on Windows, the hidden attribute.
    private static bool IsHidden(string path) =>
        Path.DirectorySeparatorChar == '/'
            ? Path.GetFileName(path).StartsWith(".", StringComparison.Ordinal)
            : (File.GetAttributes(path) & FileAttributes.Hidden) != 0;

    /// <summary>Whether a file name is a URI: it starts with <c>http:</c>, <c>https:</c>,
    /// <c>file:</c>, <c>classpath:</c> or <c>jar:</c>.</summary>
    /// <param name="name">The file name.</param>
    public static bool IsImplicitUri(string name) =>
        name.StartsWith("http:", StringComparison.Ordinal) || name.StartsWith("https:", StringComparison.Ordinal)
        || name.StartsWith("file:", StringComparison.Ordinal) || name.StartsWith("classpath:", StringComparison.Ordinal)
        || name.StartsWith("jar:", StringComparison.Ordinal);

    /// <summary>The file name for an output name that may be a <c>file:</c> URI.</summary>
    /// <param name="outputName">The output name, or null.</param>
    public static string? CoerceImplicitOutputUri(string? outputName)
    {
        if (outputName is null)
        {
            return null;
        }
        if (outputName.StartsWith("file:", StringComparison.Ordinal))
        {
            outputName = outputName.Substring(5);
            if (outputName.StartsWith("/", StringComparison.Ordinal))
            {
                outputName = "/" + outputName.TrimStart('/');
            }
            if (Path.DirectorySeparatorChar == '\\' && outputName.Length >= 3 && outputName[0] == '/'
                && char.IsLetter(outputName[1]) && outputName[1] < 128 && outputName[2] == ':')
            {
                outputName = outputName.Substring(1);
            }
        }
        return outputName;
    }

    /// <summary>The names of the configuration features an edition has, one per line, without the
    /// <c>http://saxon.sf.net/feature/</c> prefix (for <c>--?</c>).</summary>
    /// <param name="edition">The edition: "HE", "PE" or "EE".</param>
    public static string FeatureKeys(string edition)
    {
        var index = "http://saxon.sf.net/feature/".Length;
        var sb = new StringBuilder();
        foreach (var name in FeatureIndex.Names)
        {
            if (FeatureIndex.GetData(name)!.Editions.Contains(edition))
            {
                sb.Append("\n  ").Append(name.Substring(index));
            }
        }
        return sb.ToString();
    }

    /// <summary>The name of the command, for its usage message: "sagain transform" or
    /// "sagain query" (the Java gives its class name, and SaxonCS "dotnet saxoncs transform").</summary>
    /// <param name="command">The <see cref="Cmd.Transform"/> or <see cref="Cmd.Query"/>.</param>
    public static string GetCommandName(object command) =>
        "sagain " + (command ?? throw new ArgumentNullException(nameof(command))).GetType().Name.ToLowerInvariant();
}
