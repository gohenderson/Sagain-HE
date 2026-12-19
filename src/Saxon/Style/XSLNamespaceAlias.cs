// Ported from net/sf/saxon/style/XSLNamespaceAlias.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr;
using Sagain.Om;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>An <c>xsl:namespace-alias</c> declaration.</summary>
internal class XSLNamespaceAlias : StyleElement
{
    /// <inheritdoc/>
    public override bool IsDeclaration => true;

    /// <summary>The namespace named by <c>stylesheet-prefix</c>.</summary>
    public NamespaceUri StylesheetUri { get; private set; } = NamespaceUri.Null;

    /// <summary>The namespace binding named by <c>result-prefix</c>.</summary>
    public NamespaceBinding ResultNamespaceBinding { get; private set; } = NamespaceBinding.DefaultUndeclaration;

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        string? stylesheetPrefix = null;
        string? resultPrefix = null;
        foreach (var att in Attributes())
        {
            var attName = att.NodeName;
            var f = attName.DisplayName;
            if (f == "stylesheet-prefix")
            {
                stylesheetPrefix = Whitespace.Trim(att.Value);
            }
            else if (f == "result-prefix")
            {
                resultPrefix = Whitespace.Trim(att.Value);
            }
            else
            {
                CheckUnknownAttribute(attName);
            }
        }
        if (stylesheetPrefix is null)
        {
            ReportAbsence("stylesheet-prefix");
            stylesheetPrefix = "";
        }
        if (stylesheetPrefix == "#default")
        {
            stylesheetPrefix = "";
        }
        if (resultPrefix is null)
        {
            ReportAbsence("result-prefix");
            resultPrefix = "";
        }
        if (resultPrefix == "#default")
        {
            resultPrefix = "";
        }
        var stylesheetUri = GetUriForPrefix(stylesheetPrefix, true);
        if (stylesheetUri is null)
        {
            CompileError("stylesheet-prefix " + stylesheetPrefix + " has not been declared", "XTSE0812");
            StylesheetUri = NamespaceUri.Null;
            ResultNamespaceBinding = NamespaceBinding.DefaultUndeclaration;
            return;
        }
        StylesheetUri = stylesheetUri;
        var resultUri = GetUriForPrefix(resultPrefix, true);
        if (resultUri is null)
        {
            CompileError("result-prefix " + resultPrefix + " has not been declared", "XTSE0812");
            StylesheetUri = NamespaceUri.Null;
            resultUri = NamespaceUri.Null;
        }
        ResultNamespaceBinding = new NamespaceBinding(resultPrefix, resultUri);
    }

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl) => CheckTopLevel("XTSE0010", false);

    /// <inheritdoc/>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl) => null;

    /// <inheritdoc/>
    public override void Index(ComponentDeclaration decl, PrincipalStylesheetModule top)
    {
        if (top is null)
        {
            throw new ArgumentNullException(nameof(top));
        }
        top.AddNamespaceAlias(decl);
    }
}
