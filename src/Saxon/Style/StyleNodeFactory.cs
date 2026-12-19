// Ported from net/sf/saxon/style/StyleNodeFactory.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Event;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Tree.Linked;
using Sagain.Type;

namespace Sagain.Style;

/// <summary>
/// The node factory for stylesheet trees: it makes each element as the class that compiles
/// it (an <c>xsl:</c> element's own class, a literal result element, an extension
/// instruction, or a data element at the top level), and text nodes as text value templates
/// where <c>expand-text</c> is on.
/// </summary>
/// <remarks>
/// XSLT elements whose compilers aren't ported yet are made as elements that report
/// <see cref="NotPortedErrorCode"/> when the stylesheet is compiled.
/// </remarks>
internal class StyleNodeFactory : INodeFactory
{
    /// <summary>
    /// New in the port: the error code for an XSLT element whose compiler isn't ported yet
    /// (a code of the port's own, so that no test expecting a standard error passes by chance).
    /// </summary>
    public const string NotPortedErrorCode = "SXNP0001";

    private readonly NamePool _namePool;

    /// <summary>Makes the factory.</summary>
    /// <param name="config">The configuration.</param>
    /// <param name="compilation">The compilation.</param>
    public StyleNodeFactory(Configuration config, Compilation compilation)
    {
        Configuration = config ?? throw new ArgumentNullException(nameof(config));
        Compilation = compilation ?? throw new ArgumentNullException(nameof(compilation));
        _namePool = config.NamePool;
    }

    /// <summary>Whether the module is the package's principal module.</summary>
    public bool IsTopLevelModule { get; set; }

    /// <summary>The compilation.</summary>
    public Compilation Compilation { get; }

    /// <summary>The configuration.</summary>
    public Configuration Configuration { get; }

    /// <inheritdoc/>
    public ElementImpl MakeElementNode(INodeInfo parent, INodeName nameCode, ISchemaType elementType, bool isNilled,
        IAttributeMap attlist, NamespaceMap namespaces, PipelineConfiguration pipe, ILocation locationId, int sequenceNumber)
    {
        if (parent is null)
        {
            throw new ArgumentNullException(nameof(parent));
        }
        if (nameCode is null)
        {
            throw new ArgumentNullException(nameof(nameCode));
        }
        if (pipe is null)
        {
            throw new ArgumentNullException(nameof(pipe));
        }
        if (locationId is null)
        {
            throw new ArgumentNullException(nameof(locationId));
        }
        var elemName = nameCode;
        var f = elemName.ObtainFingerprint(pipe.Configuration.NamePool);
        var toplevel = parent is XSLModuleRoot;
        var baseUri = locationId.SystemId;
        var lineNumber = locationId.LineNumber;
        var columnNumber = locationId.ColumnNumber;
        var processorVersion = Compilation.CompilerInfo.XsltVersion;

        if (parent is DataElement)
        {
            return MakeDataElement(elemName, elementType, attlist, namespaces, parent, sequenceNumber, baseUri, lineNumber, columnNumber);
        }

        var e = MakeXSLElement(f, (NodeImpl)parent);
        if (e is XSLStylesheet or XSLPackage && parent.NodeKind != SaxonType.Document)
        {
            e = new AbsentExtensionElement();
            var reason = new XmlProcessingIncident(elemName.DisplayName + " can only appear at the outermost level", "XTSE0010");
            e.SetValidationError(reason, StyleElement.OnFailure.ReportAlways);
        }
        if (e is XSLModuleRoot module)
        {
            module.FixedNamespaces = pipe.GetComponent("FixedNamespaces") as NamespaceMap;
        }

        if (e is not null)
        {
            // recognized as an XSLT element
            var specialNs = f == StandardNames.XslRecord ? NamespaceUri.Xslt : NamespaceUri.Null;
            e.Compilation = Compilation;
            e.SetNamespaceMap(namespaces);
            e.Initialize(elemName, elementType, attlist, parent, sequenceNumber);
            e.SetLocation(baseUri, lineNumber, columnNumber);
            e.ProcessExtensionElementAttribute(specialNs);
            e.ProcessExcludedNamespaces(specialNs);
            e.ProcessVersionAttribute(specialNs);
            e.ProcessDefaultXPathNamespaceAttribute(specialNs);
            e.ProcessExpandTextAttribute(specialNs);
            e.ProcessDefaultValidationAttribute(specialNs);

            // If we have a non-declaration at the top level, then in forwards-compatible mode
            // it's a data element (but xsl:expose, a child of xsl:package, isn't)
            if (toplevel && !e.IsDeclaration && e is not XSLExpose && e.ForwardsCompatibleModeIsEnabled())
            {
                return MakeDataElement(elemName, elementType, attlist, namespaces, parent, sequenceNumber, baseUri, lineNumber, columnNumber);
            }

            // If this is an XSLT instruction (other than xsl:fallback) as a child of an
            // instruction that is ignored in forwards-compatible mode, then it too is ignored
            if (parent is AbsentExtensionElement absent && absent.ForwardsCompatibleModeIsEnabled()
                && absent.IsInXsltNamespace && e is not XSLFallback)
            {
                var temp = new AbsentExtensionElement();
                temp.Initialize(elemName, elementType, attlist, parent, sequenceNumber);
                temp.SetLocation(baseUri, lineNumber, columnNumber);
                temp.Compilation = Compilation;
                temp.SetIgnoreInstruction();
                return temp;
            }
            return e;
        }

        var uri = elemName.NamespaceUri;
        if (toplevel && uri != NamespaceUri.Xslt)
        {
            return MakeDataElement(elemName, elementType, attlist, namespaces, parent, sequenceNumber, baseUri, lineNumber, columnNumber);
        }

        // not recognized as an XSLT element, not top-level
        StyleElement? unknown = null;
        if (uri == NamespaceUri.Xslt)
        {
            if (IsNotPorted(f))
            {
                unknown = new AbsentExtensionElement { IsNotPorted = true };
                unknown.Initialize(elemName, elementType, attlist, parent, sequenceNumber);
                unknown.SetLocation(baseUri, lineNumber, columnNumber);
                unknown.Compilation = Compilation;
                unknown.ProcessStandardAttributes(NamespaceUri.Null);
                unknown.SetValidationError(
                    new XmlProcessingIncident(elemName.DisplayName + " is not supported yet by Sagain-HE", NotPortedErrorCode, locationId.SaveLocation()),
                    StyleElement.OnFailure.ReportAlways);
            }
            else if (parent is XSLStylesheet stylesheet)
            {
                if (stylesheet.EffectiveVersion <= processorVersion)
                {
                    unknown = new AbsentExtensionElement { Compilation = Compilation };
                    unknown.SetValidationError(
                        new XmlProcessingIncident("Unknown top-level XSLT declaration " + elemName.DisplayName, "XTSE0010", locationId.SaveLocation()),
                        StyleElement.OnFailure.ReportUnlessForwardsCompatible);
                }
            }
            else
            {
                unknown = new AbsentExtensionElement();
                unknown.Initialize(elemName, elementType, attlist, parent, sequenceNumber);
                unknown.SetLocation(baseUri, lineNumber, columnNumber);
                unknown.Compilation = Compilation;
                unknown.ProcessStandardAttributes(NamespaceUri.Null);
                unknown.SetValidationError(
                    new XmlProcessingIncident("Unknown XSLT instruction " + elemName.DisplayName, "XTSE0010", locationId.SaveLocation()),
                    unknown.EffectiveVersion > processorVersion
                        ? StyleElement.OnFailure.ReportStaticallyUnlessFallbackAvailable
                        : StyleElement.OnFailure.ReportAlways);
            }
        }

        // Saxon-PE's extension instructions: a warning in Saxon-HE
        if (uri == NamespaceUri.Saxon &&
            elemName.LocalPart is "assign" or "deep-update" or "do" or "doctype" or "entity-ref" or "import-query" or "while")
        {
            var message = elemName.DisplayName + " is not recognized as a Saxon instruction. Saxon extensions require Saxon-PE or higher";
            Compilation.CompilerInfo.ErrorReporter.Report(
                new XmlProcessingIncident(message, SaxonErrorCode.SXWN9008, locationId.SaveLocation()).AsWarning());
        }

        var extensionElement = IsExtensionNamespace(uri, parent, namespaces, attlist);
        unknown ??= extensionElement ? new AbsentExtensionElement() : new LiteralResultElement();
        unknown.SetNamespaceMap(namespaces);
        unknown.Compilation = Compilation;
        unknown.Initialize(elemName, elementType, attlist, parent, sequenceNumber);
        unknown.SetLocation(baseUri, lineNumber, columnNumber);
        unknown.ProcessStandardAttributes(NamespaceUri.Xslt);

        if (uri != NamespaceUri.Xslt && extensionElement)
        {
            if (NamespaceUri.IsReserved(uri))
            {
                unknown.SetValidationError(
                    new XmlProcessingIncident("Cannot use a reserved namespace for extension instructions", "XTSE0800", locationId.SaveLocation()),
                    StyleElement.OnFailure.ReportAlways);
            }
            else
            {
                unknown.SetValidationError(
                    new XmlProcessingIncident("Unknown extension instruction " + Err.Wrap(elemName.DisplayName, Err.Element),
                                              "XTDE1450", locationId.SaveLocation()),
                    StyleElement.OnFailure.ReportDynamicallyUnlessFallbackAvailable);
            }
        }
        return unknown;
    }

    private static DataElement MakeDataElement(INodeName elemName, ISchemaType elementType, IAttributeMap attlist, NamespaceMap namespaces,
                                               INodeInfo parent, int sequenceNumber, string? baseUri, int lineNumber, int columnNumber)
    {
        var d = new DataElement();
        d.SetNamespaceMap(namespaces);
        d.Initialize(elemName, elementType, attlist, parent, sequenceNumber);
        d.SetLocation(baseUri, lineNumber, columnNumber);
        return d;
    }

    // Whether a namespace is declared as an extension namespace on this element or an ancestor.
    private static bool IsExtensionNamespace(NamespaceUri uri, INodeInfo parent, NamespaceMap namespaces, IAttributeMap attlist)
    {
        var attValue = attlist.GetValue(NamespaceUri.Xslt, "extension-element-prefixes");
        if (attValue is not null)
        {
            foreach (var token in attValue.Split([' ', '\t', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries))
            {
                var s = token == "#default" ? "" : token;
                var ns = namespaces.GetUriForPrefix(s, false);
                if (uri == ns)
                {
                    return true;
                }
            }
        }
        return parent is StyleElement se && se.IsExtensionNamespace(uri);
    }

    /// <summary>
    /// New in the port: whether an XSLT element's compiler isn't ported yet (the element is
    /// known to XSLT 3.0 or 4.0, but <see cref="MakeXSLElement"/> doesn't make it).
    /// </summary>
    /// <param name="f">The element name's fingerprint.</param>
    public static bool IsNotPorted(int f) => f is
        StandardNames.XslImportSchema or
        StandardNames.XslItemType;

    /// <summary>Makes the element for a name in the XSLT namespace, or null if it isn't an XSLT element.</summary>
    /// <param name="f">The name's fingerprint.</param>
    /// <param name="parent">The parent node, or null.</param>
    protected virtual StyleElement? MakeXSLElement(int f, NodeImpl? parent)
    {
        if (f == StandardNames.XslResultDocument)
        {
            Compilation.CreatesSecondaryResultDocuments = true;
        }
        return f switch
        {
            StandardNames.XslAccept => new XSLAccept(),
            StandardNames.XslExpose => new XSLExpose(),
            StandardNames.XslOverride => new XSLOverride(),
            StandardNames.XslUsePackage => new XSLUsePackage(),
            StandardNames.XslApplyImports => new XSLApplyImports(),
            StandardNames.XslApplyTemplates => new XSLApplyTemplates(),
            StandardNames.XslAssert => new XSLAssert(),
            StandardNames.XslAttribute => new XSLAttribute(),
            StandardNames.XslCallTemplate => new XSLCallTemplate(),
            StandardNames.XslCatch => new XSLCatch(),
            StandardNames.XslContextItem => new XSLContextItem(),
            StandardNames.XslChoose => new XSLChoose(),
            StandardNames.XslComment => new XSLComment(),
            StandardNames.XslCopy => new XSLCopy(),
            StandardNames.XslCopyOf => new XSLCopyOf(),
            StandardNames.XslDecimalFormat => new XSLDecimalFormat(),
            StandardNames.XslDocument => new XSLDocument(),
            StandardNames.XslElement => new XSLElement(),
            StandardNames.XslFallback => new XSLFallback(),
            StandardNames.XslForEach => new XSLForEach(),
            StandardNames.XslForEachGroup => new XSLForEachGroup(),
            StandardNames.XslFork => new XSLFork(),
            StandardNames.XslAnalyzeString => new XSLAnalyzeString(),
            StandardNames.XslAttributeSet => new XSLAttributeSet(),
            StandardNames.XslBreak => new XSLBreak(),
            StandardNames.XslCharacterMap => new XSLCharacterMap(),
            StandardNames.XslOutputCharacter => new XSLOutputCharacter(),
            StandardNames.XslIterate => new XSLIterate(),
            StandardNames.XslNextIteration => new XSLNextIteration(),
            StandardNames.XslNumber => new XSLNumber(),
            StandardNames.XslOnCompletion => new XSLOnCompletion(),
            StandardNames.XslOnEmpty => new XSLOnEmpty(),
            StandardNames.XslOnNonEmpty => new XSLOnNonEmpty(),
            StandardNames.XslPerformSort => new XSLPerformSort(),
            StandardNames.XslResultDocument => new XSLResultDocument(),
            StandardNames.XslWherePopulated => new XSLWherePopulated(),
            StandardNames.XslMatchingSubstring or StandardNames.XslNonMatchingSubstring => new XSLMatchingSubstring(),
            StandardNames.XslFunction => new XSLFunction(),
            StandardNames.XslGlobalContextItem => new XSLGlobalContextItem(),
            StandardNames.XslIf => new XSLIf(),
            StandardNames.XslImport => new XSLImport(),
            StandardNames.XslInclude => new XSLInclude(),
            StandardNames.XslKey => new XSLKey(),
            StandardNames.XslAccumulator => new XSLAccumulator(),
            StandardNames.XslMerge => new XSLMerge(),
            StandardNames.XslSourceDocument => new XSLSourceDocument(),
            StandardNames.XslEvaluate => new XSLEvaluate(),
            StandardNames.XslMergeAction => new XSLMergeAction(),
            StandardNames.XslMergeKey => new XSLMergeKey(),
            StandardNames.XslMergeSource => new XSLMergeSource(),
            StandardNames.XslAccumulatorRule => new XSLAccumulatorRule(),
            StandardNames.XslMap => new XSLMap(),
            StandardNames.XslMapEntry => new XSLMapEntry(),
            StandardNames.XslMessage => new XSLMessage(),
            StandardNames.XslMode => new XSLMode(),
            StandardNames.XslNextMatch => new XSLNextMatch(),
            StandardNames.XslNamespace => new XSLNamespace(),
            StandardNames.XslNamespaceAlias => new XSLNamespaceAlias(),
            StandardNames.XslOtherwise => new XSLOtherwise(),
            StandardNames.XslOutput => new XSLOutput(),
            StandardNames.XslPackage => new XSLPackage(),
            StandardNames.XslParam => parent is XSLModuleRoot or XSLOverride ? new XSLGlobalParam() : new XSLLocalParam(),
            StandardNames.XslPreserveSpace => new XSLPreserveSpace(),
            StandardNames.XslProcessingInstruction => new XSLProcessingInstruction(),
            StandardNames.XslSequence => new XSLSequence(),
            StandardNames.XslSort => new XSLSort(),
            StandardNames.XslStripSpace => new XSLPreserveSpace(),
            StandardNames.XslStylesheet or StandardNames.XslTransform => IsTopLevelModule ? new XSLPackage() : new XSLStylesheet(),
            StandardNames.XslTemplate => new XSLTemplate(),
            StandardNames.XslText => new XSLText(),
            StandardNames.XslTry => new XSLTry(),
            StandardNames.XslValueOf => new XSLValueOf(),
            StandardNames.XslVariable => parent is XSLModuleRoot or XSLOverride ? new XSLGlobalVariable() : new XSLLocalVariable(),
            StandardNames.XslWithParam => new XSLWithParam(),
            StandardNames.XslWhen => new XSLWhen(),
            _ => null,
        };
    }

    /// <inheritdoc/>
    public TextImpl MakeTextNode(INodeInfo parent, UnicodeString content) =>
        parent is StyleElement { IsExpandingText: true } ? new TextValueTemplateNode(content) : new TextImpl(content);

    /// <summary>Whether an element is available (as an instruction, if <paramref name="instructionsOnly"/>).</summary>
    /// <param name="uri">The element's namespace.</param>
    /// <param name="localName">Its local name.</param>
    /// <param name="instructionsOnly">Whether only instructions count.</param>
    public bool IsElementAvailable(NamespaceUri uri, string localName, bool instructionsOnly)
    {
        var fingerprint = _namePool.GetFingerprint(uri, localName);
        if (uri == NamespaceUri.Xslt)
        {
            if (fingerprint == -1)
            {
                return false; // all names are pre-registered
            }
            var e = MakeXSLElement(fingerprint, null);
            if (e is not null)
            {
                return !instructionsOnly || e.IsInstruction;
            }
        }
        return false;
    }

    /// <summary>Makes the principal module of a package.</summary>
    /// <param name="node">The package element.</param>
    public virtual PrincipalStylesheetModule NewPrincipalModule(XSLPackage node) => new(node);

    /// <summary>Makes the registry of a package's accumulators (a factory method, which Saxon-EE overrides).</summary>
    public virtual Expr.Accum.AccumulatorRegistry MakeAccumulatorManager() => new();
}
