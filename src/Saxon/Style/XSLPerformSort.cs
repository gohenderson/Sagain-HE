// Ported from net/sf/saxon/style/XSLPerformSort.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.



using Sagain.Expr;
using Sagain.Expr.Sort;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>An <c>xsl:perform-sort</c> instruction.</summary>
internal sealed class XSLPerformSort : StyleElement
{
    private Expression? _select;

    /// <inheritdoc/>
    public override bool IsInstruction => true;

    /// <inheritdoc/>
    protected internal override bool MayContainSequenceConstructor() => true;

    /// <inheritdoc/>
    protected internal override bool IsPermittedChild(StyleElement child) => child is XSLSort;

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        foreach (var att in Attributes())
        {
            var attName = att.NodeName;
            if (attName.DisplayName == "select")
            {
                _select = MakeExpression(att.Value, att);
            }
            else
            {
                CheckUnknownAttribute(attName);
            }
        }
    }

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        CheckSortComesFirst(true);
        if (_select is not null)
        {
            foreach (var child in Children())
            {
                if (child is XSLSort or XSLFallback)
                {
                    // permitted
                }
                else if (child.NodeKind == SaxonType.Text)
                {
                    // with xml:space="preserve", whitespace text may still be here; the Java casts
                    // it to StyleElement and fails (SAXON-BUGS.md, 81)
                    if (!Whitespace.IsAllWhite(child.UnicodeStringValue))
                    {
                        CompileError("Within xsl:perform-sort, significant text must not appear if there is a select attribute",
                                     "XTSE1040");
                    }
                }
                else
                {
                    ((StyleElement)child).CompileError(
                        "Within xsl:perform-sort, child instructions are not allowed if there is a select attribute",
                        "XTSE1040");
                }
            }
        }
        _select = TypeCheck("select", _select);
    }

    /// <inheritdoc/>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl)
    {
        var sortKeys = MakeSortKeys(compilation, decl)!;
        if (_select is not null)
        {
            return new SortExpression(_select, sortKeys);
        }
        var body = CompileSequenceConstructor(compilation, decl, true);
        try
        {
            return new SortExpression(body.Simplify(), sortKeys);
        }
        catch (XPathException e)
        {
            CompileError(e);
            return null;
        }
    }
}
