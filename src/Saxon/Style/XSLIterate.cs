// Ported from net/sf/saxon/style/XSLIterate.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.



using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Om;
using Sagain.Trans;

namespace Sagain.Style;

/// <summary>An <c>xsl:iterate</c> instruction.</summary>
internal sealed class XSLIterate : StyleElement
{
    private Expression? _select;

    /// <inheritdoc/>
    public override bool IsInstruction => true;

    /// <inheritdoc/>
    protected internal override bool IsPermittedChild(StyleElement child) => child is XSLLocalParam or XSLOnCompletion;

    /// <inheritdoc/>
    protected internal override bool MayContainSequenceConstructor() => true;

    /// <inheritdoc/>
    protected internal override bool MayContainParam() => true;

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
        if (_select is null)
        {
            _select = Literal.MakeEmptySequence();
            ReportAbsence("select");
        }
    }

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        _select = TypeCheck("select", _select);
        if (!HasChildNodes)
        {
            IssueWarning("An empty xsl:iterate instruction has no effect", SaxonErrorCode.SXWN9009);
        }
    }

    /// <inheritdoc/>
    /// <remarks>The Java's <c>compilable</c> flag, for bytecode generation, isn't ported.</remarks>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl)
    {
        var nonFinallyChildren = new List<INodeInfo>();
        Expression? finallyExp = null;
        var parameters = new List<XSLLocalParam>();
        foreach (var node in Children())
        {
            switch (node)
            {
                case XSLLocalParam param:
                    parameters.Add(param);
                    break;
                case XSLOnCompletion onCompletion:
                    finallyExp = onCompletion.Compile(compilation, decl);
                    break;
                default:
                    nonFinallyChildren.Add(node);
                    break;
            }
        }
        var compiledParams = new LocalParam[parameters.Count];
        for (var i = 0; i < parameters.Count; i++)
        {
            compiledParams[i] = (LocalParam)parameters[i].Compile(compilation, decl)!;
            if (compiledParams[i].IsImplicitlyRequiredParam)
            {
                CompileError("The parameter must be given an initial value because () is not valid, given the declared type", "XTSE3520");
            }
        }
        var paramBlock = new LocalParamBlock(compiledParams);
        var action = CompileSequenceConstructor(compilation, decl, nonFinallyChildren.GetEnumerator(), false);
        try
        {
            action = action.Simplify();
            var instr = new IterateInstr(_select!, paramBlock, action, finallyExp);
            instr.SetLocation(SaveLocation());
            return instr;
        }
        catch (XPathException err)
        {
            CompileError(err);
            return null;
        }
    }
}
