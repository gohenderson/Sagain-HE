// Ported from net/sf/saxon/s9api/XPathCompiler.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Expr.Sort;
using Sagain.Functions;
using Sagain.Om;
using Sagain.Str;
using Sagain.Sxpath;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Api;

/// <summary>
/// Compiles XPath expressions, holding the static context they are compiled with. Make one
/// with <see cref="Processor.NewXPathCompiler"/>. (Java <c>s9api.XPathCompiler</c>.)
/// </summary>
/// <remarks>Saxon-HE has no schemas, so there is no <c>useSchema</c>; XSLT function libraries
/// come with the XSLT API.</remarks>
public class XPathCompiler
{
    private readonly XPathEvaluator _evaluator;
    private readonly IndependentContext _env;
    private XdmItemType? _requiredContextItemType;
    private LFUCache<string, XPathExecutable>? _cache;

    internal XPathCompiler(Processor processor)
    {
        Processor = processor;
        _evaluator = new XPathEvaluator(processor.Implementation);
        _env = _evaluator.StaticContext;
    }

    /// <summary>The processor.</summary>
    public Processor Processor { get; }

    /// <summary>Whether XPath 1.0 backwards compatibility mode is on.</summary>
    public bool BackwardsCompatible
    {
        get => _env.IsInBackwardsCompatibleMode;
        set
        {
            _cache?.Clear();
            _env.IsInBackwardsCompatibleMode = value;
        }
    }

    /// <summary>Whether expressions are schema-aware: never, in Saxon-HE, so setting it true
    /// throws <see cref="NotSupportedException"/>.</summary>
    public bool SchemaAware
    {
        get => _env.PackageData.IsSchemaAware;
        set
        {
            if (value)
            {
                throw new NotSupportedException("Schema processing requires a licensed Saxon-EE configuration");
            }
            _env.IsSchemaAware = false;
        }
    }

    /// <summary>The XPath version: "2.0", "3.0", "3.1" or "4.0". "1.0" means 2.0 in backwards
    /// compatibility mode, and "3.05" means 3.0 (Java <c>getLanguageVersion</c>,
    /// <c>setLanguageVersion</c>).</summary>
    /// <exception cref="ArgumentException">Any other version.</exception>
    public string XPathLanguageVersion
    {
        get => _env.XPathVersion switch
        {
            20 => "2.0",
            30 => "3.0",
            31 => "3.1",
            40 => "4.0",
            _ => throw new InvalidOperationException("Unknown XPath version " + _env.XPathVersion),
        };
        set
        {
            _cache?.Clear();
            int version;
            switch (value)
            {
                case "1.0":
                    version = 20;
                    _env.IsInBackwardsCompatibleMode = true;
                    break;
                case "2.0":
                    version = 20;
                    break;
                case "3.0":
                case "3.05":
                    version = 30;
                    break;
                case "3.1":
                    version = 31;
                    break;
                case "4.0":
                    version = 40;
                    break;
                default:
                    throw new ArgumentException("XPath version", nameof(value));
            }
            _env.SetXPathLanguageLevel(version);
            _env.SetDefaultFunctionLibrary(version);
        }
    }

    /// <summary>The static base URI; must be absolute. Null clears it.</summary>
    /// <exception cref="ArgumentException">The URI is relative.</exception>
    public Uri? BaseUri
    {
        get
        {
            var b = _env.StaticBaseUri;
            if (string.IsNullOrEmpty(b))
            {
                return null;
            }
            try
            {
                return new Uri(b, UriKind.RelativeOrAbsolute);
            }
            catch (UriFormatException)
            {
                throw new InvalidOperationException("Invalid base URI for XPath: " + b);
            }
        }
        set
        {
            _cache?.Clear();
            if (value is null)
            {
                _env.BaseUri = null;
            }
            else
            {
                if (!value.IsAbsoluteUri)
                {
                    throw new ArgumentException("Supplied base URI must be absolute", nameof(value));
                }
                _env.BaseUri = value.ToString();
            }
        }
    }

    /// <summary>How unprefixed names in element tests are matched.</summary>
    public UnprefixedElementMatchingPolicy UnprefixedElementMatchingPolicy
    {
        get => _env.UnprefixedElementMatchingPolicy;
        set => _env.UnprefixedElementMatchingPolicy = value;
    }

    /// <summary>Where compile-time warnings are reported: SaxonCS's shape of <see cref="SetWarningHandler"/>.</summary>
#pragma warning disable CA1044 // Write-only, as in SaxonCS
    public ErrorReporter WarningHandler
#pragma warning restore CA1044
    {
        set => SetWarningHandler(ErrorReporterWrapper.Wrap(value ?? throw new ArgumentNullException(nameof(value)))!);
    }

    /// <summary>Where compile-time warnings are reported.</summary>
    /// <param name="reporter">The reporter.</param>
    internal void SetWarningHandler(Sagain.Lib.IErrorReporter reporter)
    {
        if (reporter is null)
        {
            throw new ArgumentNullException(nameof(reporter));
        }
        _env.WarningHandler = (message, code, location) =>
        {
            // (The Java's constructor needs a code; a warning without one is reported without one.)
            var incident = code is null ? new XmlProcessingIncident(message) : new XmlProcessingIncident(message, code);
            incident.Location = location ?? Loc.None;
            reporter.Report(incident.AsWarning());
        };
    }

    /// <summary>Declares a namespace prefix for use in expressions.</summary>
    /// <param name="prefix">The prefix; "" sets the default element namespace.</param>
    /// <param name="uri">The namespace URI.</param>
    public void DeclareNamespace(string prefix, string uri)
    {
        _cache?.Clear();
        _env.DeclareNamespace(prefix, NamespaceUri.Of(uri));
    }

    /// <summary>Whether expressions may use variables that are not declared.</summary>
    public bool AllowUndeclaredVariables
    {
        get => _env.IsAllowUndeclaredVariables;
        set
        {
            _cache?.Clear();
            _env.IsAllowUndeclaredVariables = value;
        }
    }

    /// <summary>Declares an external variable, of any type.</summary>
    /// <param name="qname">The variable's name.</param>
    public void DeclareVariable(QName qname)
    {
        if (qname is null)
        {
            throw new ArgumentNullException(nameof(qname));
        }
        _cache?.Clear();
        _env.DeclareVariable(qname.NamespaceUri, qname.LocalName);
    }

    /// <summary>Declares an external variable with a required type.</summary>
    /// <param name="qname">The variable's name.</param>
    /// <param name="itemType">The required item type.</param>
    /// <param name="occurrences">The required occurrences.</param>
    public void DeclareVariable(QName qname, XdmItemType itemType, OccurrenceIndicator occurrences)
    {
        if (qname is null)
        {
            throw new ArgumentNullException(nameof(qname));
        }
        if (itemType is null)
        {
            throw new ArgumentNullException(nameof(itemType));
        }
        _cache?.Clear();
        var v = _env.DeclareVariable(qname.NamespaceUri, qname.LocalName);
        v.RequiredType = SequenceType.MakeSequenceType(itemType.UnderlyingItemType,
            Cardinality.StaticPropertyFromOccurrenceIndicator(occurrences));
    }

    /// <summary>The required type of the context item, or null if not set.</summary>
    public XdmItemType? ContextItemType
    {
        get => _requiredContextItemType;
        set
        {
            _requiredContextItemType = value ?? throw new ArgumentNullException(nameof(value));
            _env.SetRequiredContextItemType(value.UnderlyingItemType);
        }
    }

    /// <summary>
    /// Makes the functions a compiled XSLT package exposes (public or final) available to the
    /// expressions this compiler compiles, after all the others.
    /// </summary>
    /// <param name="libraryPackage">The package.</param>
    public void AddXsltFunctionLibrary(XsltPackage libraryPackage)
    {
        if (libraryPackage is null)
        {
            throw new ArgumentNullException(nameof(libraryPackage));
        }
        _cache?.Clear();
        ((FunctionLibraryList)_env.FunctionLibrary).AddFunctionLibrary(libraryPackage.UnderlyingPreparedPackage.PublicFunctions);
    }

    /// <summary>
    /// The namespace URI of a lexical QName's prefix, as declared in this compiler. (New in the
    /// port, as SaxonCS has it.)
    /// </summary>
    /// <param name="lexicalName">The name, such as <c>p:local</c> or <c>local</c>.</param>
    /// <param name="useDefault">Whether a name with no prefix takes the default namespace for
    /// elements and types; if not, it is in no namespace.</param>
    /// <returns>The URI, empty for no namespace, or null if the prefix isn't declared.</returns>
    public string? GetNamespaceURI(string lexicalName, bool useDefault)
    {
        if (lexicalName is null)
        {
            throw new ArgumentNullException(nameof(lexicalName));
        }
        var colon = lexicalName.IndexOf(':');
        var prefix = colon < 0 ? "" : lexicalName.Substring(0, colon);
        return _env.NamespaceResolver.GetUriForPrefix(prefix, useDefault)?.ToString();
    }

    /// <summary>Sets the default collation.</summary>
    /// <param name="uri">The collation URI.</param>
    /// <exception cref="InvalidOperationException">The collation isn't known.</exception>
    public void DeclareDefaultCollation(string uri)
    {
        Sagain.Lib.IStringCollator? c;
        try
        {
            c = Processor.Implementation.GetCollation(uri);
        }
        catch (XPathException)
        {
            c = null;
        }
        if (c is null)
        {
            throw new InvalidOperationException("Unknown collation " + uri);
        }
        _env.DefaultCollationName = uri;
    }

    /// <summary>Whether compiled expressions are cached by their text.</summary>
    public bool Caching
    {
        get => _cache is not null;
        set
        {
            if (value)
            {
                _cache ??= new LFUCache<string, XPathExecutable>(100, true);
            }
            else
            {
                _cache = null;
            }
        }
    }

    /// <summary>Whether to compile fast, without optimizing.</summary>
    public bool FastCompilation
    {
        get => _env.OptimizerOptions.Options == 0;
        set => _env.SetOptimizerOptions(value
            ? new OptimizerOptions(0)
            : Processor.Implementation.OptimizerOptions);
    }

    /// <summary>Compiles an expression.</summary>
    /// <param name="source">The expression's text.</param>
    /// <returns>The compiled expression.</returns>
    /// <exception cref="SaxonApiException">A static error.</exception>
    public XPathExecutable Compile(string source)
    {
        if (source is null)
        {
            throw new ArgumentNullException(nameof(source));
        }
        if (_cache is not null)
        {
            var expr = _cache.Get(source);
            if (expr is null)
            {
                expr = InternalCompile(source);
                _cache.Put(source, expr);
            }
            return expr;
        }
        return InternalCompile(source);
    }

    private XPathExecutable InternalCompile(string source)
    {
        try
        {
            _env.DecimalFormatManager.CheckConsistency();
        }
        catch (XPathException e)
        {
            throw new SaxonApiException(e);
        }
        var eval = _evaluator;
        var ic = _env;
        _env.ContainingLocation = new Loc(BaseUri?.ToString(), 1, 1);
        if (ic.IsAllowUndeclaredVariables || _env.XPathVersion >= 40)
        {
            eval = new XPathEvaluator(Processor.Implementation);
            ic = new IndependentContext(_env);
            eval.StaticContext = ic;
            foreach (var v in _env.ExternalVariables)
            {
                var v2 = ic.DeclareVariable(v.VariableQName);
                v2.RequiredType = v.RequiredType;
            }
        }
        try
        {
            return new XPathExecutable(eval.CreateExpression(source), Processor, ic);
        }
        catch (XPathException e)
        {
            throw new SaxonApiException(e);
        }
    }

    /// <summary>Compiles and evaluates an expression.</summary>
    /// <param name="expression">The expression's text.</param>
    /// <param name="contextItem">The context item, or null.</param>
    /// <returns>The result.</returns>
    /// <exception cref="SaxonApiException">A static or dynamic error.</exception>
    public XdmValue Evaluate(string expression, XdmItem? contextItem) =>
        PrepareSelector(expression, contextItem).Evaluate();

    /// <summary>Compiles and evaluates an expression, returning its first item or null.</summary>
    /// <param name="expression">The expression's text.</param>
    /// <param name="contextItem">The context item, or null.</param>
    /// <returns>The first item of the result, or null.</returns>
    /// <exception cref="SaxonApiException">A static or dynamic error.</exception>
    public XdmItem? EvaluateSingle(string expression, XdmItem? contextItem) =>
        PrepareSelector(expression, contextItem).EvaluateSingle();

    private XPathSelector PrepareSelector(string expression, XdmItem? contextItem)
    {
        if (expression is null)
        {
            throw new ArgumentNullException(nameof(expression));
        }
        var oldFastCompileOption = FastCompilation;
        if (!Caching)
        {
            FastCompilation = true;
        }
        var selector = Compile(expression).Load();
        if (!Caching)
        {
            FastCompilation = oldFastCompileOption;
        }
        if (contextItem is not null)
        {
            selector.ContextItem = contextItem;
        }
        return selector;
    }

    /// <summary>Compiles an XSLT pattern: the result's effective boolean value says whether
    /// the context item matches it.</summary>
    /// <param name="source">The pattern's text.</param>
    /// <returns>The compiled pattern.</returns>
    /// <exception cref="SaxonApiException">A static error.</exception>
    public XPathExecutable CompilePattern(string source)
    {
        if (source is null)
        {
            throw new ArgumentNullException(nameof(source));
        }
        try
        {
            _env.DecimalFormatManager.CheckConsistency();
            _env.ContainingLocation = new Loc(BaseUri?.ToString(), 1, 1);
            return new XPathExecutable(_evaluator.CreatePattern(source), Processor, _env);
        }
        catch (XPathException e)
        {
            throw new SaxonApiException(e);
        }
    }

    /// <summary>Sets a property of the default decimal format.</summary>
    /// <param name="property">The property, such as "decimal-separator".</param>
    /// <param name="value">The value.</param>
    /// <exception cref="SaxonApiException">The property or value isn't valid.</exception>
    public void SetDecimalFormatProperty(string property, string value)
    {
        if (property is null)
        {
            throw new ArgumentNullException(nameof(property));
        }
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }
        try
        {
            _env.DecimalFormatManager.DefaultDecimalFormat.SetProperty(property, StringView.Of(value));
        }
        catch (XPathException e)
        {
            throw new SaxonApiException(e);
        }
    }

    /// <summary>Sets a property of a named decimal format, creating the format if need be.</summary>
    /// <param name="format">The format's name.</param>
    /// <param name="property">The property, such as "decimal-separator".</param>
    /// <param name="value">The value.</param>
    /// <exception cref="SaxonApiException">The property or value isn't valid.</exception>
    public void SetDecimalFormatProperty(QName format, string property, string value)
    {
        if (format is null)
        {
            throw new ArgumentNullException(nameof(format));
        }
        if (property is null)
        {
            throw new ArgumentNullException(nameof(property));
        }
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }
        try
        {
            _env.DecimalFormatManager.ObtainNamedDecimalFormat(format.StructuredQName)
                .SetProperty(property, StringView.Of(value));
        }
        catch (XPathException e)
        {
            throw new SaxonApiException(e);
        }
    }

    /// <summary>The underlying static context.</summary>
    internal IStaticContext UnderlyingStaticContext => _env;
}
