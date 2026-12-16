// Ported from net/sf/saxon/style/XSLOnEmpty.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.



using Sagain.Expr;
using Sagain.Expr.Instruct;

namespace Sagain.Style;

/// <summary>An <c>xsl:on-empty</c> instruction.</summary>
internal sealed class XSLOnEmpty : XSLSequence
{
    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        base.Validate(decl);
        var siblings = IterateFollowingSiblingAxis(null);
        while (siblings.Next() is { } next)
        {
            if (next is not (XSLFallback or XSLCatch))
            {
                CompileError("xsl:on-empty must be the last instruction in the sequence constructor");
            }
        }
    }

    /// <inheritdoc/>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl) =>
        new OnEmptyExpr(base.Compile(compilation, decl)!);
}
