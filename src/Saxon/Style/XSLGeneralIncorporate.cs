// Ported from net/sf/saxon/style/XSLGeneralIncorporate.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Functions;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Tree.Linked;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>An <c>xsl:include</c> or <c>xsl:import</c> declaration.</summary>
internal abstract class XSLGeneralIncorporate : StyleElement
{
    private string? _href;

    /// <inheritdoc/>
    public override bool IsDeclaration => true;

    /// <summary>Whether this is <c>xsl:import</c>.</summary>
    public abstract bool IsImport { get; }

    /// <summary>The module's document, loaded while the stylesheet was read; null if it is to be ignored.</summary>
    public DocumentImpl? TargetDocument { get; set; }

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        foreach (var att in Attributes())
        {
            var attName = att.NodeName;
            if (attName.DisplayName == "href")
            {
                _href = Whitespace.Trim(att.Value);
            }
            else
            {
                CheckUnknownAttribute(attName);
            }
        }
        if (_href is null)
        {
            ReportAbsence("href");
        }
    }

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl) => ValidateInstruction();

    /// <summary>Checks that the element is empty and at the top level.</summary>
    public void ValidateInstruction()
    {
        CheckEmpty();
        CheckTopLevel(IsImport ? "XTSE0190" : "XTSE0170", false);
    }

    /// <summary>
    /// The included or imported module, its own includes and imports spliced in; or null if
    /// there's an error (reported) or the module is to be ignored.
    /// </summary>
    /// <param name="importer">The module containing this declaration.</param>
    /// <param name="precedence">The import precedence for the module.</param>
    public StylesheetModule? GetIncludedStylesheet(StylesheetModule importer, int precedence)
    {
        if (importer is null)
        {
            throw new ArgumentNullException(nameof(importer));
        }
        if (_href is null)
        {
            // error already reported
            return null;
        }
        try
        {
            var psm = importer.PrincipalModule;
            XSLStylesheet includedSheet;
            StylesheetModule incModule;

            if (TargetDocument is null)
            {
                // ignore this module, XSLT 4.0 rules
                return null;
            }

            var key = DocumentFn.ComputeStylesheetDocumentKey(_href, BaseUri, Compilation.PackageData);
            var cached = (XSLStylesheet?)psm.GetStylesheetDocument(key);
            if (cached is not null)
            {
                // we already have the stylesheet module in memory
                includedSheet = cached;
                incModule = new StylesheetModule(includedSheet, precedence) { Importer = importer };
                if (!IsImport && Compilation.CompilerInfo.XsltVersion == 40 && psm.ContainsModuleWithPrecedence(key, precedence))
                {
                    return null;
                }
                if (CheckForRecursion(importer, incModule.RootElement.SystemId))
                {
                    return null;
                }
            }
            else
            {
                var includedDoc = TargetDocument;
                // allow the included document to use "Literal Result Element as Stylesheet" syntax
                var outermost = includedDoc.DocumentElement;
                if (outermost is LiteralResultElement lre)
                {
                    includedDoc = LiteralResultElement.MakeStylesheet(lre, false);
                    outermost = includedDoc.DocumentElement;
                }
                if (outermost is not XSLStylesheet sheet)
                {
                    var verb = this is XSLImport ? "Imported" : "Included";
                    CompileError(verb + " document " + _href + " is not a stylesheet", "XTSE0165");
                    return null;
                }
                includedSheet = sheet;
                psm.PutStylesheetDocument(key, includedSheet);

                incModule = new StylesheetModule(includedSheet, precedence) { Importer = importer };
                var decl = new ComponentDeclaration(incModule, includedSheet);
                includedSheet.Validate(decl);

                if (includedSheet.ValidationError is not null)
                {
                    if (ReportingCircumstances == OnFailure.ReportAlways)
                    {
                        includedSheet.CompileError(includedSheet.ValidationError);
                    }
                    else if (includedSheet.ReportingCircumstances == OnFailure.ReportUnlessForwardsCompatible)
                    {
                        includedSheet.CompileError(includedSheet.ValidationError);
                    }
                }
            }
            psm.RegisterModule(key, precedence);
            incModule.SpliceIncludes(); // resolve any nested imports and includes;

            // Check the consistency of input-type-annotations
            importer.SetInputTypeAnnotations(includedSheet.InputTypeAnnotationsAttribute | incModule.InputTypeAnnotations);
            return incModule;
        }
        catch (XPathException err)
        {
            CompileError(err.WithErrorCode("XTSE0165").AsStaticError());
            return null;
        }
    }

    // Checks that a module doesn't include or import itself.
    private bool CheckForRecursion(StylesheetModule importer, string? systemId)
    {
        var anc = importer;
        if (systemId is not null)
        {
            while (anc is not null)
            {
                if (DocumentKey.NormalizeUri(systemId) == DocumentKey.NormalizeUri(anc.RootElement.SystemId))
                {
                    CompileError("A stylesheet cannot " + LocalPart + " itself", this is XSLInclude ? "XTSE0180" : "XTSE0210");
                    return true;
                }
                anc = anc.Importer;
            }
        }
        return false;
    }

    /// <summary>Does nothing: the module's declarations are compiled in their own right.</summary>
    public override void CompileDeclaration(Compilation compilation, ComponentDeclaration decl)
    {
    }
}
