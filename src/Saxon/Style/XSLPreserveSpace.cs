// Ported from net/sf/saxon/style/XSLPreserveSpace.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Om;
using Sagain.Trans;

namespace Sagain.Style;

/// <summary>An <c>xsl:preserve-space</c> or <c>xsl:strip-space</c> declaration.</summary>
internal class XSLPreserveSpace : StyleElement
{
    private string _elements = "*";

    /// <inheritdoc/>
    public override bool IsDeclaration => true;

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        string? elements = null;
        foreach (var att in Attributes())
        {
            var attName = att.NodeName;
            if (attName.DisplayName == "elements")
            {
                elements = att.Value;
            }
            else
            {
                CheckUnknownAttribute(attName);
            }
        }
        if (elements is null)
        {
            ReportAbsence("elements");
            elements = "*"; // for error recovery
        }
        _elements = elements;
    }

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        CheckEmpty();
        CheckTopLevel("XTSE0010", false);
    }

    /// <inheritdoc/>
    public override void Index(ComponentDeclaration decl, PrincipalStylesheetModule top)
    {
        if (top is null)
        {
            throw new ArgumentNullException(nameof(top));
        }
        if (Fingerprint == StandardNames.XslStripSpace)
        {
            var elements = GetAttributeValue(NamespaceUri.Null, "elements");
            if (elements is not null && elements.Trim().Length != 0)
            {
                top.StylesheetPackage.StripsWhitespace = true;
            }
        }
    }

    /// <inheritdoc/>
    public override void CompileDeclaration(Compilation compilation, ComponentDeclaration decl)
    {
        if (decl is null)
        {
            throw new ArgumentNullException(nameof(decl));
        }
        var preserve = Fingerprint == StandardNames.XslPreserveSpace
            ? SelectedElementsSpaceStrippingRule.StripRuleTarget.Preserve
            : SelectedElementsSpaceStrippingRule.StripRuleTarget.Strip;
        var psm = PrincipalStylesheetModule;
        if (psm.StylesheetPackage.StripperRules is not SelectedElementsSpaceStrippingRule rules)
        {
            rules = new SelectedElementsSpaceStrippingRule(true);
            psm.StylesheetPackage.StripperRules = rules;
        }
        try
        {
            foreach (var s in _elements.Split([' ', '\t', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries))
            {
                var test = MakeQNameTest(s, true, "elements");
                rules.AddRule(test, preserve, decl.Module, decl.SourceElement.LineNumber);
            }
        }
        catch (XPathException e)
        {
            CompileError(e.MaybeWithLocation(AllocateLocation()));
        }
    }
}
