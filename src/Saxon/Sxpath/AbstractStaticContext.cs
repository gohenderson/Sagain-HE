// Ported from net/sf/saxon/sxpath/AbstractStaticContext.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Api;
using Saxon.Expr;
using Saxon.Expr.Parser;
using Saxon.Om;
using Saxon.Trans;
using Saxon.Type;
using Saxon.Value;

namespace Saxon.Sxpath;

/// <summary>Receives a warning from the parser or the static context.</summary>
/// <param name="message">The message.</param>
/// <param name="errorCode">The warning code, or null.</param>
/// <param name="location">Where, or null.</param>
public delegate void WarningHandler(string message, string? errorCode, ILocation? location);

/// <summary>
/// The parts of a static context that most implementations share. Function libraries, type
/// aliases (XPath 4.0), decimal formats and keys aren't ported yet.
/// </summary>
/// <remarks>
/// The Java's default warning handler goes to the configuration's error reporter, which isn't
/// ported yet; the port's writes the warning to the standard error stream.
/// </remarks>
public abstract class AbstractStaticContext : IStaticContext
{
    private Configuration? _config;
    private PackageData? _packageData;
    private string? _baseUri;
    private NamespaceUri _defaultElementNamespace = NamespaceUri.Null;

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
            Console.Error.WriteLine("Warning" + (locator is null || locator.LineNumber < 0 ? "" : " on line " + locator.LineNumber) + ": " + message);
    }

    /// <inheritdoc/>
    public Configuration Configuration => _config ?? throw new InvalidOperationException("No configuration");

    /// <inheritdoc/>
    public PackageData PackageData
    {
        get => _packageData ?? throw new InvalidOperationException("No package data");
        set => _packageData = value;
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
