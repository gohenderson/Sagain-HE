// Ported from net/sf/saxon/sxpath/AbstractStaticContext.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Functions;
using Sagain.Functions.Registry;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Sxpath;

/// <summary>Receives a warning from the parser or the static context.</summary>
/// <param name="message">The message.</param>
/// <param name="errorCode">The warning code, or null.</param>
/// <param name="location">Where, or null.</param>
internal delegate void WarningHandler(string message, string? errorCode, ILocation? location);

/// <summary>
/// The parts of a static context that most implementations share. Keys are found through
/// <see cref="PackageData"/> (<c>PackageData.KeyManager</c>) rather than a <c>getKeyManager</c>
/// here. Not ported: type aliases (<c>setTypeAlias</c>, <c>resolveTypeAlias</c>, XPath 4.0) and
/// the Java's extension binders (<c>addExtensionBinders</c>, which bind Java classes).
/// </summary>
/// <remarks>
/// The default warning handler reports to a new error reporter from the configuration, as the
/// Java's does. A warning without a code or location is reported without them, where the Java's
/// incident would refuse the null.
/// </remarks>
internal abstract class AbstractStaticContext : IStaticContext
{
    private Configuration? _config;
    private PackageData? _packageData;
    private string? _baseUri;
    private NamespaceUri _defaultElementNamespace = NamespaceUri.Null;
    private FunctionLibraryList _libraryList = new();

    /// <summary>The XPath language level, such as 31.</summary>
    protected int XPathLanguageLevel { get; set; } = 31;

    /// <summary>Namespaces declared in a 4.0 prolog; always empty in Saxon-HE.</summary>
    protected NamespaceMap PrologNamespaces { get; set; } = NamespaceMap.Empty;

    /// <summary>Sets the configuration, and the default collation and warning handler that go with it.</summary>
    /// <param name="config">The configuration.</param>
    protected void SetConfiguration(Configuration config)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        DefaultCollationName = config.DefaultCollationName;
        WarningHandler = (message, code, locator) =>
        {
            var incident = code is null ? new XmlProcessingIncident(message)
                : locator is null ? new XmlProcessingIncident(message, code)
                : new XmlProcessingIncident(message, code, locator);
            config.MakeErrorReporter().Report(incident.AsWarning());
        };
    }

    /// <summary>
    /// Sets the function library to the standard one for an XPath version: the <c>fn:</c>
    /// functions, the built-in extension functions (<c>math:</c>) and the constructor functions.
    /// </summary>
    /// <param name="version">The XPath version, such as 31.</param>
    public void SetDefaultFunctionLibrary(int version)
    {
        var lib = new FunctionLibraryList();
        lib.AddFunctionLibrary(Configuration.GetXPathFunctionSet(version));
        lib.AddFunctionLibrary(Configuration.GetBuiltInExtensionLibraryList(version));
        lib.AddFunctionLibrary(new ConstructorFunctionLibrary(Configuration));
        lib.AddFunctionLibrary(Configuration.IntegratedFunctionLibrary);
        SetFunctionLibrary(lib);
    }

    /// <summary>Adds a function library to the end of the list.</summary>
    /// <param name="library">The library.</param>
    protected void AddFunctionLibrary(IFunctionLibrary library) => _libraryList.AddFunctionLibrary(library);

    /// <inheritdoc/>
    public virtual IFunctionLibrary FunctionLibrary => _libraryList;

    /// <summary>Whether the function library is the default one.</summary>
    protected bool UsingDefaultFunctionLibrary { get; set; }

    /// <summary>Sets the function library.</summary>
    /// <param name="lib">The library.</param>
    public void SetFunctionLibrary(FunctionLibraryList lib)
    {
        _libraryList = lib ?? throw new ArgumentNullException(nameof(lib));
        UsingDefaultFunctionLibrary = false;
    }

    /// <inheritdoc/>
    public Configuration Configuration => _config ?? throw new InvalidOperationException("No configuration");

    /// <inheritdoc/>
    public PackageData PackageData
    {
        get => _packageData ?? throw new InvalidOperationException("No package data");
        set => _packageData = value;
    }

    /// <summary>
    /// The decimal formats that <c>format-number()</c> can name: the package's, made (with
    /// XPath's error codes) when first asked for.
    /// </summary>
    public Trans.DecimalFormatManager DecimalFormatManager
    {
        get
        {
            var manager = PackageData.DecimalFormatManagerOrNull;
            if (manager is null)
            {
                manager = new Trans.DecimalFormatManager(Sagain.Api.HostLanguage.XPATH, XPathLanguageLevel);
                PackageData.DecimalFormatManager = manager;
            }
            return manager;
        }
        set => PackageData.DecimalFormatManager = value;
    }

    /// <summary>Whether the context is schema-aware (never, in Saxon-HE).</summary>
    public bool IsSchemaAware
    {
        get => PackageData.IsSchemaAware;
        set => PackageData.IsSchemaAware = value;
    }

    /// <inheritdoc/>
    public virtual RetainedStaticContext MakeRetainedStaticContext() => new(this);

    /// <summary>Declares a namespace in a 4.0 prolog: not allowed on this context.</summary>
    /// <param name="prefix">The prefix.</param>
    /// <param name="uri">The namespace.</param>
    /// <exception cref="NotSupportedException">Always.</exception>
    public virtual void DeclarePrologNamespace(string prefix, NamespaceUri uri) =>
        throw new NotSupportedException("Cannot declare prolog namespaces on an immutable static context");

    /// <inheritdoc/>
    public IXPathContext MakeEarlyEvaluationContext() => new EarlyEvaluationContext(Configuration);

    /// <inheritdoc/>
    public ILocation ContainingLocation { get; set; } = Loc.None;

    /// <summary>The static base URI, or null.</summary>
    public string? BaseUri
    {
        get => _baseUri;
        set => _baseUri = value;
    }

    /// <inheritdoc/>
    public string? StaticBaseUri => _baseUri ?? "";

    /// <inheritdoc/>
    public string DefaultCollationName { get; set; } = Lib.NamespaceConstant.CodepointCollationUri;

    /// <summary>Where warnings go.</summary>
    public WarningHandler WarningHandler { get; set; } = (_, _, _) => { };

    /// <inheritdoc/>
    public void IssueWarning(string message, string? errorCode, ILocation? locator) =>
        WarningHandler(message, errorCode, locator);

    /// <inheritdoc/>
    public virtual string? SystemId => "";

    /// <inheritdoc/>
    public virtual NamespaceUri DefaultElementNamespace
    {
        get => _defaultElementNamespace;
        set => _defaultElementNamespace = value ?? NamespaceUri.Null;
    }

    /// <inheritdoc/>
    public NamespaceUri DefaultFunctionNamespace { get; set; } = NamespaceUri.Fn;

    /// <summary>Sets the XPath language level, such as 31. Level 40 needs Saxon-PE.</summary>
    /// <param name="level">The level.</param>
    /// <exception cref="LicenseException">Level 40.</exception>
    public void SetXPathLanguageLevel(int level)
    {
        if (level == 40)
        {
            Configuration.CheckLicensedFeature(Configuration.LicenseFeature.ProfessionalEdition, "XPath 4.0", -1);
        }
        XPathLanguageLevel = level;
        if (PackageData.HostLanguageVersion != level)
        {
            PackageData.SetHostLanguage(PackageData.HostLanguage, level);
        }
        SetDefaultFunctionLibrary(level);
    }

    /// <inheritdoc/>
    public int XPathVersion => XPathLanguageLevel;

    /// <inheritdoc/>
    public bool IsInBackwardsCompatibleMode { get; set; }

    /// <inheritdoc/>
    public virtual IItemType RequiredContextItemType => AnyItemType.Instance;

    /// <inheritdoc/>
    public virtual SequenceType RequiredContextValueType => SequenceType.MakeSequenceType(RequiredContextItemType, StaticProperty.ExactlyOne);

    /// <inheritdoc/>
    public UnprefixedElementMatchingPolicy UnprefixedElementMatchingPolicy { get; set; } = UnprefixedElementMatchingPolicy.DefaultNamespace;

    /// <inheritdoc/>
    public abstract Expression BindVariable(StructuredQName qName);

    /// <inheritdoc/>
    public abstract INamespaceResolver NamespaceResolver { get; }

    /// <inheritdoc/>
    public abstract OptimizerOptions OptimizerOptions { get; }
}
