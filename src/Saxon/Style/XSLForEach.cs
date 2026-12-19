// Ported from net/sf/saxon/style/XSLForEach.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Expr.Sort;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>An <c>xsl:for-each</c> instruction.</summary>
/// <remarks>
/// The XSLT 4.0 <c>separator</c> attribute isn't ported (the port's <see cref="ForEach"/> has no
/// separator), so it is a static error (<c>SXNP0001</c>). <c>saxon:threads</c> is ignored with a
/// warning, as in Saxon-HE.
/// </remarks>
internal class XSLForEach : StyleElement
{
    private Expression? _select;
    private Expression? _separator;
    private bool _containsTailCall;

    /// <inheritdoc/>
    public override bool IsInstruction => true;

    /// <inheritdoc/>
    protected internal override bool IsPermittedChild(StyleElement child) => child is XSLSort;

    /// <inheritdoc/>
    protected internal override bool MayContainSequenceConstructor() => true;

    /// <inheritdoc/>
    /// <remarks>Only where the <c>select</c> gives at most one item.</remarks>
    protected internal override bool MarkTailCalls()
    {
        StackGuard.CheckStatic(StackGuard.StylesheetTooDeep, this);
        if (Cardinality.AllowsMany(_select!.Cardinality))
        {
            return false;
        }
        var last = GetLastChildInstruction();
        _containsTailCall = last is not null && last.MarkTailCalls();
        return _containsTailCall;
    }

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        foreach (var att in Attributes())
        {
            var attName = att.NodeName;
            var value = att.Value;
            var f = attName.DisplayName;
            if (f == "select")
            {
                _select = MakeExpression(value, att);
            }
            else if (f == "separator")
            {
                if (RequireXslt40Attribute("separator"))
                {
                    _separator = MakeAttributeValueTemplate(value, att);
                }
            }
            else if (attName.LocalPart == "threads" && attName.HasUri(Om.NamespaceUri.Saxon))
            {
                if (Compilation.CompilerInfo.IsCompileWithTracing)
                {
                    IssueWarning("saxon:threads - no multithreading takes place when compiling with trace enabled",
                                 SaxonErrorCode.SXWN9012);
                }
                else
                {
                    // Not Saxon-EE (the Java checks the edition code, which is always "HE" here)
                    IssueWarning("saxon:threads - ignored when not running Saxon-EE", SaxonErrorCode.SXWN9013);
                }
            }
            else
            {
                CheckUnknownAttribute(attName);
            }
        }
        if (_select is null)
        {
            ReportAbsence("select");
            _select = Literal.MakeEmptySequence();
        }
    }

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        CheckSortComesFirst(false);
        _select = TypeCheck("select", _select);
        if (_separator is not null)
        {
            _separator = TypeCheck("separator", _separator);
        }
        if (!HasChildNodes)
        {
            IssueWarning("An empty xsl:for-each instruction has no effect", SaxonErrorCode.SXWN9009);
        }
    }

    /// <inheritdoc/>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl)
    {
        var sortKeys = MakeSortKeys(compilation, decl);
        var sortedSequence = _select!;
        if (sortKeys is not null)
        {
            sortedSequence = new SortExpression(_select!, sortKeys);
        }
        var block = CompileSequenceConstructor(compilation, decl, true);
        try
        {
            var result = new ForEach(sortedSequence, block.Simplify()) { IsXsltInstruction = true, ContainsTailCall = _containsTailCall };
            result.SetLocation(AllocateLocation());
            if (_separator is not null)
            {
                CompileError("The separator attribute of xsl:for-each is not yet supported", StyleNodeFactory.NotPortedErrorCode);
            }
            return result;
        }
        catch (XPathException err)
        {
            CompileError(err);
            return null;
        }
    }
}
