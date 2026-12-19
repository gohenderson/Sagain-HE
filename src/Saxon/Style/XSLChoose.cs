// Ported from net/sf/saxon/style/XSLChoose.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>An <c>xsl:choose</c> instruction.</summary>
internal class XSLChoose : XSLChooseOrSwitch
{
    /// <inheritdoc/>
    protected override void CompileConditions(Compilation exec, ComponentDeclaration decl, Expression[] conditions)
    {
        if (conditions is null)
        {
            throw new ArgumentNullException(nameof(conditions));
        }
        var w = 0;
        foreach (var curr in Children())
        {
            if (curr is XSLWhen when)
            {
                conditions[w++] = when.Condition!;
            }
            else if (curr is XSLOtherwise)
            {
                Expression otherwise = Literal.MakeLiteral(BooleanValue.True);
                otherwise.SetRetainedStaticContext(MakeRetainedStaticContext());
                conditions[w++] = otherwise;
            }
        }
    }
}
