// Ported from net/sf/saxon/style/XSLBreakOrContinue.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.



using Sagain.Om;

namespace Sagain.Style;

/// <summary>The common base of <c>xsl:break</c> and <c>xsl:next-iteration</c>.</summary>
internal abstract class XSLBreakOrContinue : StyleElement
{
    /// <summary>The enclosing <c>xsl:iterate</c>, once <see cref="ValidatePosition"/> has found it.</summary>
    protected XSLIterate? XslIterate { get; private set; }

    /// <inheritdoc/>
    public override bool IsInstruction => true;

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        foreach (var att in Attributes())
        {
            CheckUnknownAttribute(att.NodeName);
        }
    }

    /// <summary>
    /// Checks that the instruction is in tail position in an <c>xsl:iterate</c>, reached through
    /// only <c>xsl:if</c>, <c>xsl:choose</c>, <c>xsl:try</c> and the like, and finds the
    /// <c>xsl:iterate</c>.
    /// </summary>
    protected void ValidatePosition()
    {
        INodeInfo? inst = this;
        var isLast = true;
        while (true)
        {
            if (inst is not XSLWhen)
            {
                var sibs = inst!.IterateFollowingSiblingAxis(null);
                while (sibs.Next() is INodeInfo sib)
                {
                    if (sib is XSLFallback or XSLCatch)
                    {
                        continue;
                    }
                    isLast = false;
                }
            }
            inst = (INodeInfo?)inst!.Parent;
            if (inst is XSLIterate iterate)
            {
                XslIterate = iterate;
                break;
            }
            if (inst is XSLTry or XSLCatch or XSLWhen or XSLOtherwise or XSLIf or XSLChooseOrSwitch)
            {
                continue;
            }
            if (inst is null)
            {
                CompileError(DisplayName + " is not allowed at outermost level", "XTSE3120");
                return;
            }
            CompileError(DisplayName + " is not allowed within " + inst.DisplayName, "XTSE3120");
            return;
        }
        if (!isLast)
        {
            CompileError(DisplayName + " must be the last instruction in the xsl:iterate loop", "XTSE3120");
        }
    }
}
