// Ported from net/sf/saxon/Configuration.java (in part) (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Xml;
using Saxon.Event;
using Saxon.Lib;
using Saxon.Om;
using Saxon.Tree.Tiny;
using Saxon.Tree.Util;
using Saxon.Type;

namespace Saxon;

/// <summary>
/// The settings and shared resources that a group of documents, queries and stylesheets use
/// together. (Java <c>Configuration</c>.)
/// </summary>
/// <remarks>
/// Only the parts the node model and the tiny tree need are ported so far: the name pool, the
/// allocator of document numbers, <see cref="IsStreamedNode"/>, the few tree-building options,
/// and <see cref="BuildDocumentTree(XmlReader, string)"/>, which builds a tiny tree from an
/// <see cref="XmlReader"/> (Java's version takes a JAXP <c>Source</c> and a choice of tree
/// model). The rest of the Java class (options, resolvers, the schema and the factories for
/// parsers, serializers and compilers) comes with the packages that use it.
/// </remarks>
public class Configuration
{
    /// <summary>The name pool this configuration's documents, queries and stylesheets share.</summary>
    public NamePool NamePool { get; } = new();

    private TypeHierarchy? _typeHierarchy;

    /// <summary>
    /// Whether Saxon's syntax extensions, and XPath 4.0, are allowed (Feature.ALLOW_SYNTAX_EXTENSIONS);
    /// false by default.
    /// </summary>
    public bool AllowSyntaxExtensions { get; set; }

    /// <summary>
    /// Whether an expression that can only succeed if a value is empty is allowed in XPath 4.0
    /// (with a warning) rather than a static type error (Java <c>Feature.ALLOW_IMPLAUSIBLE_EXPRESSIONS</c>);
    /// false by default.
    /// </summary>
    public bool AllowImplausibleExpressions { get; set; }

    private Expr.Parser.OptimizerOptions _optimizerOptions = Expr.Parser.OptimizerOptions.FullHeOptimization;

    /// <summary>
    /// The optimizations in use: those set, as far as Saxon-HE allows (Java
    /// <c>getOptimizerOptions</c> and the <c>OPTIMIZATION_LEVEL</c> feature).
    /// </summary>
    public Expr.Parser.OptimizerOptions OptimizerOptions
    {
        get => _optimizerOptions.Intersect(Expr.Parser.OptimizerOptions.FullHeOptimization);
        set => _optimizerOptions = (value ?? throw new ArgumentNullException(nameof(value)))
            .Intersect(Expr.Parser.OptimizerOptions.FullHeOptimization);
    }

    /// <summary>
    /// Whether the optimizer writes what it rewrites to <see cref="Logger"/> (Java
    /// <c>Feature.TRACE_OPTIMIZER_DECISIONS</c>); false by default.
    /// </summary>
    public bool TraceOptimizerDecisions { get; set; }

    /// <summary>
    /// Where diagnostic messages, such as the optimizer's trace, are written (the Java's
    /// <c>Logger</c>); standard error by default.
    /// </summary>
    public TextWriter Logger
    {
        get => _logger;
        set => _logger = value ?? throw new ArgumentNullException(nameof(value));
    }

    private TextWriter _logger = Console.Error;

    private Expr.Parser.Optimizer? _optimizer;

    /// <summary>The optimizer, made when first asked for, with the configuration's optimizer options.</summary>
    public Expr.Parser.Optimizer ObtainOptimizer() =>
        _optimizer ??= new Expr.Parser.Optimizer(this)
        {
            OptimizerOptions = _optimizerOptions.Intersect(Expr.Parser.OptimizerOptions.FullHeOptimization),
        };

    /// <summary>A new optimizer with given options, as far as Saxon-HE allows them.</summary>
    /// <param name="options">The optimizer options.</param>
    public Expr.Parser.Optimizer ObtainOptimizer(Expr.Parser.OptimizerOptions options) =>
        new(this)
        {
            OptimizerOptions = (options ?? throw new ArgumentNullException(nameof(options)))
                .Intersect(Expr.Parser.OptimizerOptions.FullHeOptimization),
        };

    /// <summary>Feature codes for <see cref="CheckLicensedFeature"/> (Java <c>Configuration.LicenseFeature</c>).</summary>
    public static class LicenseFeature
    {
        /// <summary>Schema validation (Saxon-EE).</summary>
        public const int SchemaValidation = 1;

        /// <summary>Enterprise XSLT (Saxon-EE).</summary>
        public const int EnterpriseXslt = 2;

        /// <summary>Enterprise XQuery (Saxon-EE).</summary>
        public const int EnterpriseXQuery = 4;

        /// <summary>A Saxon-PE feature.</summary>
        public const int ProfessionalEdition = 8;
    }

    /// <summary>
    /// Checks that a feature is licensed. In Saxon-HE no PE or EE feature is, so this always throws.
    /// </summary>
    /// <param name="feature">The feature, a <see cref="LicenseFeature"/> constant.</param>
    /// <param name="name">The feature's name, for the message.</param>
    /// <param name="localLicenseId">An embedded licence, or -1.</param>
    /// <exception cref="Trans.LicenseException">Always, in Saxon-HE.</exception>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "An instance method, as in the Java, where Saxon-PE and EE configurations allow more.")]
    public void CheckLicensedFeature(int feature, string name, int localLicenseId)
    {
        _ = localLicenseId;
        var require = feature == LicenseFeature.ProfessionalEdition ? "PE" : "EE";
        throw new Trans.LicenseException("Requested feature (" + name + ") requires Saxon-" + require,
                                         Trans.LicenseException.WrongConfiguration);
    }

    private readonly Expr.Parser.TypeChecker _typeChecker = new();

    /// <summary>The type checker.</summary>
    /// <param name="backwardsCompatible">Whether XPath 1.0 compatibility mode is on.</param>
    /// <exception cref="NotSupportedException">XPath 1.0 compatibility mode, which isn't ported yet.</exception>
    public Expr.Parser.TypeChecker GetTypeChecker(bool backwardsCompatible) =>
        backwardsCompatible
            ? throw new NotSupportedException("XPath 1.0 compatibility mode isn't ported yet")
            : _typeChecker;

    /// <summary>Static information about a context item of a known type, which must be present.</summary>
    /// <param name="itemType">The type.</param>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "An instance method, as in the Java, where a schema-aware configuration gives more.")]
    public Expr.Parser.ContextItemStaticInfo MakeContextItemStaticInfo(IItemType itemType) => new(itemType);

    /// <summary>Static information about a context item of a known type.</summary>
    /// <param name="itemType">The type.</param>
    /// <param name="status">Whether it must be present.</param>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "An instance method, as in the Java, where a schema-aware configuration gives more.")]
    public Expr.Parser.ContextItemStaticInfo MakeContextItemStaticInfo(IItemType itemType, Expr.Parser.Optionality status) =>
        new(itemType, status);

    /// <summary>
    /// In part: the collation with a given URI, or null if it isn't known. Only the Unicode
    /// code point collation is available so far (null also means it): the others come with
    /// collations.
    /// </summary>
    /// <param name="collationName">The collation URI.</param>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "An instance method, as in the Java, which looks in the configuration's collation map.")]
    public IStringCollator? GetCollation(string? collationName) =>
        collationName is null || collationName == NamespaceConstant.CodepointCollationUri
            ? Expr.Sort.CodepointCollator.Instance
            : null;

    private Expr.IXPathContext? _conversionContext;

    /// <summary>
    /// A dynamic context for conversions that need one (such as for the implicit timezone) when
    /// no other is available (Java <c>getConversionContext()</c>).
    /// </summary>
    public Expr.IXPathContext ConversionContext => _conversionContext ??= new Expr.EarlyEvaluationContext(this);

    /// <summary>The type hierarchy, which answers how item types relate (Java <c>getTypeHierarchy()</c>).</summary>
    public TypeHierarchy TypeHierarchy => _typeHierarchy ??= new TypeHierarchy(this);

    /// <summary>The allocator of document numbers, so each tree gets a different one.</summary>
    public DocumentNumberAllocator DocumentNumberAllocator { get; } = new();

    /// <summary>The default collation's URI: the Unicode code point collation unless changed.</summary>
    public string DefaultCollationName { get; set; } = NamespaceConstant.CodepointCollationUri;

    /// <summary>
    /// Whether nodes built with another configuration can be used with this one: they must
    /// share the name pool and the document number allocator.
    /// </summary>
    /// <param name="other">The other configuration.</param>
    public bool IsCompatible(Configuration other) =>
        other is not null && NamePool == other.NamePool && DocumentNumberAllocator == other.DocumentNumberAllocator;

    /// <summary>
    /// Whether a node is a streamed node. Always false: streaming needs Saxon-EE, as the Java
    /// says.
    /// </summary>
    /// <param name="node">The node.</param>
    public virtual bool IsStreamedNode(INodeInfo node) => false;

    /// <summary>
    /// Whether trees built from source documents keep line and column numbers (Java
    /// <c>isLineNumbering()</c>, Feature.LINE_NUMBERING); false by default.
    /// </summary>
    public bool LineNumbering { get; set; }

    /// <summary>The sizes of recent tiny trees, used to size new ones (Java <c>getTreeStatistics()</c>).</summary>
    public TreeStatistics TreeStatistics { get; } = new();

    /// <summary>
    /// Whether attributes that got their values from defaults in a DTD or schema are marked
    /// as such in trees (Feature.MARK_DEFAULTED_ATTRIBUTES); false by default.
    /// </summary>
    public bool MarkDefaultedAttributes { get; set; }

    /// <summary>
    /// Whether attribute defaults from a DTD or schema are expanded when parsing (Java
    /// <c>isExpandAttributeDefaults()</c>); true by default.
    /// </summary>
    public bool ExpandAttributeDefaults { get; set; } = true;

    /// <summary>The rules for converting between atomic types (Java <c>getConversionRules()</c>).</summary>
    public ConversionRules ConversionRules { get; } = ConversionRules.Default;

    /// <summary>Makes a pipeline configuration for this configuration.</summary>
    public PipelineConfiguration MakePipelineConfiguration() => new(this);

    /// <summary>
    /// Builds a tiny tree from a whole document read by <paramref name="reader"/>, and returns
    /// the tree (Java <c>buildDocumentTree(Source)</c> with the default tiny tree model).
    /// </summary>
    /// <param name="reader">The reader, positioned at the start of the document.</param>
    /// <param name="systemId">The document's URI, or null.</param>
    /// <exception cref="Trans.XPathException">The document isn't well-formed (SXXP0003).</exception>
    public ITreeInfo BuildDocumentTree(XmlReader reader, string? systemId)
    {
        var pipe = MakePipelineConfiguration();
        var builder = new TinyBuilder(pipe)
        {
            Statistics = TreeStatistics.SourceDocumentStatistics,
            LineNumbering = LineNumbering,
            SystemId = systemId,
        };
        XmlReaderSender.Send(reader, builder, systemId);
        var newDoc = builder.CurrentRoot!;
        if (newDoc.NodeKind != Type.SaxonType.Document)
        {
            throw new Trans.XPathException("Source object represents a node other than a document node");
        }

        builder.Reset();
        return newDoc.TreeInfo;
    }

    /// <summary>
    /// Parses a document from text and builds a tiny tree. The DTD is read for entities and
    /// attribute defaults, but nothing outside the document is fetched (no external entities
    /// or external DTD).
    /// </summary>
    /// <param name="input">The document's text.</param>
    /// <param name="systemId">The document's URI, or null.</param>
    /// <exception cref="Trans.XPathException">The document isn't well-formed (SXXP0003).</exception>
    public ITreeInfo BuildDocumentTree(TextReader input, string? systemId)
    {
        using var reader = XmlReader.Create(input, XmlReaderSender.MakeReaderSettings(), systemId);
        return BuildDocumentTree(reader, systemId);
    }

    /// <summary>
    /// Parses a document from bytes, detecting the encoding as XML does, and builds a tiny tree.
    /// The DTD is read for entities and attribute defaults, but nothing outside the document is
    /// fetched.
    /// </summary>
    /// <param name="input">The document's bytes.</param>
    /// <param name="systemId">The document's URI, or null.</param>
    /// <exception cref="Trans.XPathException">The document isn't well-formed (SXXP0003).</exception>
    public ITreeInfo BuildDocumentTree(Stream input, string? systemId)
    {
        using var reader = XmlReader.Create(input, XmlReaderSender.MakeReaderSettings(), systemId);
        return BuildDocumentTree(reader, systemId);
    }
}
