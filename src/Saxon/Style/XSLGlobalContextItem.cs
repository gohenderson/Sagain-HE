// Ported from net/sf/saxon/style/XSLGlobalContextItem.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>An <c>xsl:global-context-item</c> declaration.</summary>
internal class XSLGlobalContextItem : XSLContextItem
{
    /// <inheritdoc/>
    public override bool IsDeclaration => true;

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        var gci = QName;
        var iter = IteratePrecedingSiblingAxis(null);
        while (iter.Next() is INodeInfo n)
        {
            if (n.NodeKind == Type.SaxonType.Element && n.QName.Equals(gci))
            {
                CompileError("xsl:global-context-item must not appear twice within the same stylesheet module", "XTSE3087");
                break;
            }
        }
    }

    /// <inheritdoc/>
    public override void Index(ComponentDeclaration decl, PrincipalStylesheetModule top)
    {
        if (decl is null)
        {
            throw new ArgumentNullException(nameof(decl));
        }
        if (top is null)
        {
            throw new ArgumentNullException(nameof(top));
        }
        PrepareAttributes();
        var req = new GlobalContextRequirement
        {
            ContextValueOptionality = ContextValueOptionality,
        };
        req.AddRequiredSequenceType(SequenceType.MakeSequenceType(RequiredContextItemType, StaticProperty.ExactlyOne), true);
        try
        {
            top.StylesheetPackage.SetContextItemRequirements(req);
        }
        catch (XPathException e)
        {
            throw e.WithLocation(decl.SourceElement);
        }
    }
}
