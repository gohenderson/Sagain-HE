// Ported from net/sf/saxon/style/XSLOnNonEmpty.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.



using Sagain.Expr;
using Sagain.Expr.Instruct;

namespace Sagain.Style;

/// <summary>An <c>xsl:on-non-empty</c> instruction.</summary>
internal sealed class XSLOnNonEmpty : XSLSequence
{
    /// <inheritdoc/>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl) =>
        new OnNonEmptyExpr(base.Compile(compilation, decl)!);
}
