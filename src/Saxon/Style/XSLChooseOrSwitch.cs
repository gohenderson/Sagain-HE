// Ported from net/sf/saxon/style/XSLChooseOrSwitch.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Trans;

namespace Sagain.Style;

/// <summary>
/// The common part of <c>xsl:choose</c> and (XSLT 4.0) <c>xsl:switch</c>, which isn't ported yet:
/// so <c>xsl:fallback</c> is never allowed among the branches.
/// </summary>
internal abstract class XSLChooseOrSwitch : StyleElement
{
    private StyleElement? _otherwise;
    private int _numberOfWhens;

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

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        foreach (var curr in Children())
        {
            if (curr is XSLWhen)
            {
                _otherwise?.CompileError("xsl:otherwise must come last", "XTSE0010");
                _numberOfWhens++;
            }
            else if (curr is XSLOtherwise other)
            {
                if (_otherwise is not null)
                {
                    other.CompileError("Only one xsl:otherwise is allowed in an " + DisplayName, "XTSE0010");
                }
                else
                {
                    _otherwise = other;
                }
            }
            else if (curr is StyleElement se)
            {
                se.CompileError("Only xsl:when and xsl:otherwise are allowed here", "XTSE0010");
            }
            else
            {
                CompileError("Only xsl:when and xsl:otherwise are allowed within " + DisplayName, "XTSE0010");
            }
        }
        if (_numberOfWhens == 0)
        {
            CompileError(DisplayName + " must contain at least one xsl:when", "XTSE0010");
        }
    }

    /// <inheritdoc/>
    protected internal override bool MarkTailCalls()
    {
        StackGuard.CheckStatic(StackGuard.StylesheetTooDeep, this);
        var found = false;
        foreach (var curr in Children())
        {
            if (curr is StyleElement se)
            {
                found |= se.MarkTailCalls();
            }
        }
        return found;
    }

    /// <inheritdoc/>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl)
    {
        var entries = _numberOfWhens + (_otherwise is null ? 0 : 1);
        var conditions = new Expression[entries];
        var actions = new Expression[entries];
        CompileActions(compilation, decl, actions);
        CompileConditions(compilation, decl, conditions);
        var choose = new Choose(conditions, actions);
        choose.SetInstruction(true);
        choose.SetLocation(SaveLocation());
        return choose;
    }

    /// <summary>Compiles the conditions of the branches.</summary>
    /// <param name="exec">The compilation.</param>
    /// <param name="decl">The containing declaration.</param>
    /// <param name="conditions">Where the conditions go.</param>
    protected abstract void CompileConditions(Compilation exec, ComponentDeclaration decl, Expression[] conditions);

    /// <summary>Compiles the actions of the branches.</summary>
    /// <param name="exec">The compilation.</param>
    /// <param name="decl">The containing declaration.</param>
    /// <param name="actions">Where the actions go.</param>
    /// <exception cref="XPathException">A static error.</exception>
    protected void CompileActions(Compilation exec, ComponentDeclaration decl, Expression[] actions)
    {
        if (actions is null)
        {
            throw new ArgumentNullException(nameof(actions));
        }
        var w = 0;
        foreach (var curr in Children())
        {
            if (curr is XSLWhen or XSLOtherwise)
            {
                var se = (StyleElement)curr;
                var b = se.CompileSequenceConstructor(exec, decl, true);
                try
                {
                    actions[w] = b.Simplify();
                }
                catch (XPathException e)
                {
                    actions[w] = b;
                    CompileError(e);
                }
                SetInstructionLocation(se, actions[w]);
                w++;
            }
        }
    }
}
