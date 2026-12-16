// Ported from net/sf/saxon/style/XSLTry.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr;
using Sagain.Pattern.QName;

namespace Sagain.Style;

/// <summary>An <c>xsl:try</c> instruction.</summary>
internal class XSLTry : StyleElement
{
    private readonly List<IQNameTest> _catchTests = [];
    private readonly List<Expression?> _catchExprs = [];
    private Expression? _select;
    private bool _rollbackOutput = true;

    /// <inheritdoc/>
    public override bool IsInstruction => true;

    /// <inheritdoc/>
    protected internal override bool MayContainSequenceConstructor() => true;

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        string? rollbackOutputAtt = null;
        foreach (var att in Attributes())
        {
            var attName = att.NodeName;
            switch (attName.DisplayName)
            {
                case "select":
                    _select = MakeExpression(att.Value, att);
                    break;
                case "rollback-output":
                    rollbackOutputAtt = att.Value;
                    break;
                default:
                    CheckUnknownAttribute(attName);
                    break;
            }
        }
        if (rollbackOutputAtt is not null)
        {
            _rollbackOutput = ProcessBooleanAttribute("rollback-output", rollbackOutputAtt);
        }
    }

    /// <inheritdoc/>
    protected internal override bool IsPermittedChild(StyleElement child) => child is XSLCatch;

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        _select = TypeCheck("select", _select);
        var foundCatch = false;
        foreach (var kid in Children())
        {
            if (kid is XSLCatch)
            {
                foundCatch = true;
            }
            else if (kid is XSLFallback)
            {
                // Allowed anywhere.
            }
            else
            {
                if (foundCatch)
                {
                    CompileError("xsl:catch elements must come after all other children of xsl:try (excepting xsl:fallback)", "XTSE0010");
                }
                if (_select is not null)
                {
                    CompileError("An " + DisplayName + " element with a select attribute must be empty", "XTSE3140");
                }
            }
        }
        if (!foundCatch)
        {
            CompileError("xsl:try must have at least one xsl:catch child element", "XTSE0010");
        }
    }

    /// <inheritdoc/>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl)
    {
        var content = CompileSequenceConstructor(compilation, decl, true);
        _select ??= content ?? Literal.MakeEmptySequence();
        var expr = new TryCatch(_select);
        for (var i = 0; i < _catchTests.Count; i++)
        {
            expr.AddCatchExpression(_catchTests[i], _catchExprs[i] ?? Literal.MakeEmptySequence());
        }
        expr.RollbackOutput = _rollbackOutput;
        expr.IsXsltTry = true;
        return expr;
    }

    /// <summary>Adds a catch clause: called when an <c>xsl:catch</c> child is compiled.</summary>
    /// <param name="nameTest">The error codes the clause catches.</param>
    /// <param name="catchExpr">What it evaluates.</param>
    public void AddCatchClause(IQNameTest nameTest, Expression? catchExpr)
    {
        _catchTests.Add(nameTest);
        _catchExprs.Add(catchExpr);
    }
}
