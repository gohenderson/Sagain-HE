// Ported from net/sf/saxon/style/StylesheetModule.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;
using Sagain.Expr.Parser;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Tree.Linked;
using Sagain.Tree.Tiny;
using Sagain.Tree.Util;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>
/// A stylesheet module: a document read for <c>xsl:stylesheet</c>, <c>xsl:package</c>,
/// <c>xsl:include</c> or <c>xsl:import</c>, with its declarations in order of precedence once
/// its includes and imports are spliced in.
/// </summary>
internal class StylesheetModule
{
    private int _precedence;
    private StylesheetModule? _importer;
    private bool _wasIncluded;
    private int _inputTypeAnnotations;

    /// <summary>The module's top-level declarations, its includes and imports spliced in, in order of precedence.</summary>
    protected internal List<ComponentDeclaration> TopLevel { get; private set; } = [];

    /// <summary>Makes the module.</summary>
    /// <param name="rootElement">Its outermost element.</param>
    /// <param name="precedence">Its import precedence.</param>
    public StylesheetModule(StyleElement rootElement, int precedence)
    {
        RootElement = rootElement;
        _precedence = precedence;
    }

    /// <summary>
    /// Reads a stylesheet module into a tree of stylesheet elements, through the
    /// <c>use-when</c> filter and space stripping, returning its document.
    /// </summary>
    /// <param name="styleSource">The module.</param>
    /// <param name="topLevelModule">Whether this is the package's principal module.</param>
    /// <param name="compilation">The compilation.</param>
    /// <param name="precedence">The module's import precedence.</param>
    /// <returns>The document, or null if the module is to be ignored (XSLT 4.0, already loaded with this precedence).</returns>
    /// <exception cref="XPathException">A static error, or the module includes or imports itself (XTSE0180).</exception>
    public static DocumentImpl? LoadStylesheetModule(Source styleSource, bool topLevelModule, Compilation compilation,
                                                     NestedIntegerValue precedence)
    {
        if (styleSource is null)
        {
            throw new ArgumentNullException(nameof(styleSource));
        }
        if (compilation is null)
        {
            throw new ArgumentNullException(nameof(compilation));
        }
        if (!PushAndCheck(styleSource, compilation, precedence))
        {
            return null;
        }
        var (styleBuilder, pipeline) = MakePipeline(styleSource, topLevelModule, compilation, precedence);
        try
        {
            Sender.Send(styleSource, pipeline);
            var doc = (DocumentImpl)styleBuilder.CurrentRoot!;
            styleBuilder.Reset();
            compilation.PopModule();
            return doc;
        }
        catch (XPathException err)
        {
            if (topLevelModule && !err.HasBeenReported)
            {
                // bug 2244
                compilation.ReportError(err);
            }
            throw;
        }
    }

    // The pipeline: comment stripper, space stripper, use-when filter, tree builder.
    private static (LinkedTreeBuilder Builder, IReceiver Pipeline) MakePipeline(Source styleSource, bool topLevelModule,
                                                                               Compilation compilation, NestedIntegerValue precedence)
    {
        var config = compilation.Configuration;
        var pipe = config.MakePipelineConfiguration();
        var styleBuilder = new LinkedTreeBuilder(pipe, Durability.Lasting)
        {
            SystemId = styleSource.SystemId,
            NodeFactory = compilation.GetStyleNodeFactory(topLevelModule),
            LineNumbering = true,
        };
        var useWhenFilter = new UseWhenFilter(compilation, styleBuilder, precedence) { SystemId = styleSource.SystemId };
        var rule = new StylesheetSpaceStrippingRule(config.NamePool);
        var styleStripper = new Stripper(rule, useWhenFilter);
        var commentStripper = new CommentStripper(styleStripper);
        if (compilation.CompilerInfo.XsltVersion == 40)
        {
            var pool = config.NamePool;
            commentStripper.SkippedElementTest = name => name.ObtainFingerprint(pool) == StandardNames.XslNote;
        }
        return (styleBuilder, commentStripper);
    }

    private static bool PushAndCheck(Source styleSource, Compilation compilation, NestedIntegerValue precedence)
    {
        var systemId = styleSource.SystemId;
        var docUri = systemId is null ? null : new DocumentKey(systemId);
        if (docUri is not null)
        {
            var prevPrecedence = compilation.StackContainsModule(docUri);
            if (prevPrecedence is not null)
            {
                if (compilation.CompilerInfo.XsltVersion >= 40 && prevPrecedence.Equals(precedence))
                {
                    return false;
                }
                throw new XPathException("The stylesheet module includes/imports itself directly or indirectly", "XTSE0180");
            }
        }
        compilation.PushModule(docUri, precedence);
        return true;
    }

    /// <summary>Reads and compiles a stylesheet whose principal module is a source.</summary>
    /// <param name="styleSource">The principal module.</param>
    /// <param name="compilation">The compilation.</param>
    /// <exception cref="XPathException">The stylesheet has static errors (they have been reported).</exception>
    public static PreparedStylesheet LoadStylesheet(Source styleSource, Compilation compilation)
    {
        if (styleSource is null)
        {
            throw new ArgumentNullException(nameof(styleSource));
        }
        if (compilation is null)
        {
            throw new ArgumentNullException(nameof(compilation));
        }
        PushAndCheck(styleSource, compilation, NestedIntegerValue.Two);
        compilation.SetMinimalPackageData();
        var (styleBuilder, pipeline) = MakePipeline(styleSource, true, compilation, NestedIntegerValue.Two);

        // A compiled (exported) package goes, through a checksum filter, to a tree for the
        // package loader instead.
        var config = compilation.Configuration;
        var packageBuilder = new TinyBuilder(config.MakePipelineConfiguration()) { SystemId = styleSource.SystemId };
        var checksummer = new CheckSumFilter(packageBuilder) { CheckExistingChecksum = true };
        var valve = new Valve(NamespaceUri.SaxonXsltExport, pipeline, checksummer);
        try
        {
            Sender.Send(styleSource, valve);
            if (valve.WasDiverted)
            {
                // Implies we have loaded a pre-compiled package
                if (!checksummer.IsChecksumCorrect)
                {
                    throw new XPathException("Compiled package cannot be loaded: incorrect checksum");
                }
                var loader = config.MakePackageLoader();
                var pack = loader.LoadPackageDoc(packageBuilder.CurrentRoot!);
                compilation.SetPackageData(pack);
                var pss = new PreparedStylesheet(compilation);
                pack.CheckForAbstractComponents();
                pack.UpdatePreparedStylesheet(pss);
                return pss;
            }
            var doc = styleBuilder.CurrentRoot!;
            styleBuilder.Reset();
            compilation.PopModule();
            return CompileLoadedStylesheet(doc, compilation);
        }
        catch (XPathException err)
        {
            if (!err.HasBeenReported)
            {
                // bug 2244
                compilation.ReportError(err);
            }
            throw;
        }
    }

    /// <summary>Compiles a stylesheet whose principal module has been read into a tree.</summary>
    internal static PreparedStylesheet CompileLoadedStylesheet(INodeInfo doc, Compilation compilation)
    {
        var pss = new PreparedStylesheet(compilation);
        var psm = compilation.CompilePackage(doc);
        if (compilation.ErrorCount > 0)
        {
            var message = "Errors were reported during stylesheet compilation";
            if (compilation.CompilerInfo.ErrorReporter is StandardErrorReporter { FirstError: { } first })
            {
                message += ". " + first.Message;
            }
            // only intended as an exception message, not something to report to the error reporter
            throw new XPathException(message) { HasBeenReported = true };
        }
        psm.StylesheetPackage.CheckForAbstractComponents();
        psm.StylesheetPackage.UpdatePreparedStylesheet(pss);
        pss.AddPackage(compilation.PackageData!);
        return pss;
    }

    /// <summary>
    /// Gets the stylesheet that a document names in its <c>xml-stylesheet</c> processing
    /// instructions (W3C "Associating Style Sheets with XML Documents") and that match the
    /// criteria. Several matching stylesheets are imported, in order, by one made for them.
    /// </summary>
    /// <param name="config">The configuration.</param>
    /// <param name="resolver">The resolver to try first for the stylesheets' URIs, or null.</param>
    /// <param name="source">The document. It is read only as far as its document element.</param>
    /// <param name="media">The media to match, or null. By default the media is ignored
    /// (<see cref="Configuration.MediaQueryEvaluator"/>).</param>
    /// <param name="title">The title to match, or null for the preferred stylesheets.</param>
    /// <param name="charset">The charset to match, or null (not used, as in the Java).</param>
    /// <returns>The stylesheet, to compile.</returns>
    /// <exception cref="XPathException">No processing instruction matches, or the document
    /// can't be read.</exception>
    public static Source GetAssociatedStylesheet(Configuration config, IResourceResolver? resolver, Source source,
                                                 string? media, string? title, string? charset)
    {
        if (config is null)
        {
            throw new ArgumentNullException(nameof(config));
        }
        if (source is null)
        {
            throw new ArgumentNullException(nameof(source));
        }
        _ = charset;
        var grabber = new PIGrabber(new Sink(config.MakePipelineConfiguration()))
        {
            Factory = config,
            BaseUri = source.SystemId,
            ResourceResolver = resolver,
        };
        grabber.SetCriteria(media, title);
        try
        {
            // the parse stops at the first start tag
            Sender.Send(source, grabber);
        }
        catch (XPathException err)
        {
            if (!grabber.IsTerminated)
            {
                throw new XPathException("Failed while looking for xml-stylesheet PI", err);
            }
        }
        var sources = grabber.GetAssociatedStylesheets()
            ?? throw new XPathException("No matching <?xml-stylesheet?> processing instruction found");
        return CompositeStylesheet(source.SystemId, sources);
    }

    // A stylesheet that imports each of the sources in turn, or the one source.
    private static Source CompositeStylesheet(string? baseUri, IReadOnlyList<Source> sources)
    {
        if (sources.Count == 1)
        {
            return sources[0];
        }
        if (sources.Count == 0)
        {
            throw new XPathException("No stylesheets were supplied");
        }
        foreach (var source in sources)
        {
            // Only the URIs are used: close what the resolver opened
            (source as StreamSource)?.Stream?.Dispose();
        }
        var sb = new System.Text.StringBuilder(250);
        sb.Append("<xsl:stylesheet version='1.0' ");
        sb.Append(" xmlns:xsl='" + NamespaceConstant.Xslt + "'>");
        foreach (var source in sources)
        {
            sb.Append("<xsl:import href='").Append(source.SystemId).Append("'/>");
        }
        sb.Append("</xsl:stylesheet>");
        return new StreamSource(new StringReader(sb.ToString()), baseUri);
    }

    /// <summary>The module that includes or imports this one.</summary>
    public StylesheetModule? Importer
    {
        get => _importer;
        set => _importer = value;
    }

    /// <summary>The principal module of the package (Java <c>getPrincipalStylesheetModule</c>).</summary>
    public virtual PrincipalStylesheetModule PrincipalModule => _importer!.PrincipalModule;

    /// <summary>The module's outermost element.</summary>
    public StyleElement RootElement { get; }

    /// <summary>The module's outermost element, as <c>xsl:stylesheet</c>, <c>xsl:transform</c> or <c>xsl:package</c>.</summary>
    public XSLModuleRoot StylesheetElement => (XSLModuleRoot)RootElement;

    /// <summary>The configuration.</summary>
    public Configuration Configuration => RootElement.Configuration;

    /// <summary>The module's import precedence: its includer's, if it was included.</summary>
    public int Precedence => _wasIncluded ? _importer!.Precedence : _precedence;

    /// <summary>Records that the module was included, not imported.</summary>
    public void SetWasIncluded() => _wasIncluded = true;

    /// <summary>The lowest import precedence of a module this one imports, directly or indirectly.</summary>
    public int MinImportPrecedence { get; set; }

    /// <summary>
    /// Splices the declarations of included and imported modules into this module's list of
    /// declarations, in order of import precedence, and checks what is between them.
    /// </summary>
    /// <exception cref="XPathException">A static error.</exception>
    public void SpliceIncludes()
    {
        if (TopLevel is null || TopLevel.Count == 0)
        {
            TopLevel = new List<ComponentDeclaration>(50);
        }
        MinImportPrecedence = _precedence;
        var previousElement = RootElement!;

        foreach (var child in StylesheetElement.Children())
        {
            if (child.NodeKind == SaxonType.Text)
            {
                // in an embedded stylesheet, white space nodes may still be there
                if (!Whitespace.IsAllWhite(child.UnicodeStringValue))
                {
                    previousElement.CompileError("No character data is allowed between top-level elements", "XTSE0120");
                }
            }
            else if (child is DataElement data)
            {
                if (data.NodeName!.NamespaceUri.IsEmpty)
                {
                    previousElement.CompileError(
                        "Top-level elements must be in a namespace: " + data.NodeName!.LocalPart + " is not", "XTSE0130", new Loc(child));
                }
            }
            else
            {
                previousElement = (StyleElement)child;
                if (child is XSLGeneralIncorporate xslinc)
                {
                    xslinc.ProcessAttributes();
                    xslinc.ValidateInstruction();
                    var errors = xslinc.Compilation.ErrorCount;
                    var inc = xslinc.GetIncludedStylesheet(this, _precedence);
                    if (inc is null)
                    {
                        continue; // error has been reported, or module is to be ignored
                    }
                    errors = xslinc.Compilation.ErrorCount - errors;
                    if (errors > 0)
                    {
                        xslinc.CompileError("Reported " + errors + (errors == 1 ? " error" : " errors") +
                                            " in " + (xslinc.IsImport ? "imported" : "included") +
                                            " stylesheet module", "XTSE0165");
                    }

                    // after processing the imported stylesheet and any others it brought in,
                    // adjust the import precedence of this stylesheet if necessary
                    if (xslinc.IsImport)
                    {
                        _precedence = inc.Precedence + 1;
                    }
                    else
                    {
                        _precedence = inc.Precedence;
                        inc.MinImportPrecedence = MinImportPrecedence;
                        inc.SetWasIncluded();
                    }

                    // Splice the top-level children of the included module into this one, in
                    // order of precedence
                    foreach (var decl in inc.TopLevel)
                    {
                        var last = TopLevel.Count - 1;
                        if (last < 0 || decl.Precedence >= TopLevel[last].Precedence)
                        {
                            TopLevel.Add(decl);
                        }
                        else
                        {
                            while (last >= 0 && decl.Precedence < TopLevel[last].Precedence)
                            {
                                last--;
                            }
                            TopLevel.Insert(last + 1, decl);
                        }
                    }
                }
                else
                {
                    TopLevel.Add(new ComponentDeclaration(this, (StyleElement)child));
                }
            }
        }
    }

    /// <summary>The <c>input-type-annotations</c> of the module and those it includes (<see cref="XSLModuleRoot"/> constants).</summary>
    public int InputTypeAnnotations => _inputTypeAnnotations;

    /// <summary>Adds a module's <c>input-type-annotations</c>.</summary>
    /// <param name="annotations">The value (<see cref="XSLModuleRoot"/> constants).</param>
    /// <exception cref="XPathException">Strip and preserve are both asked for (XTSE0265).</exception>
    public void SetInputTypeAnnotations(int annotations)
    {
        _inputTypeAnnotations |= annotations;
        if (_inputTypeAnnotations == (XSLModuleRoot.AnnotationStrip | XSLModuleRoot.AnnotationPreserve))
        {
            PrincipalModule.CompileError(
                "One stylesheet module specifies input-type-annotations='strip', " +
                "another specifies input-type-annotations='preserve'", "XTSE0265");
        }
        if (annotations == XSLModuleRoot.AnnotationStrip)
        {
            PrincipalModule.StylesheetPackage.StripsTypeAnnotations = true;
        }
    }
}
