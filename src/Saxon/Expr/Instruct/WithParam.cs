// Ported from net/sf/saxon/expr/instruct/WithParam.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Value;

namespace Sagain.Expr.Instruct;

/// <summary>
/// An <c>xsl:with-param</c> in <c>xsl:apply-templates</c>, <c>xsl:call-template</c> and the
/// rest: a parameter name and an expression for its value, an operand of the instruction it's in.
/// </summary>
/// <remarks>The Java's static helpers for arrays of parameters take and
/// return lists here.</remarks>
internal class WithParam
{
    private Operand _selectOp = null!;
    private ISequenceEvaluator? _evaluator;

    /// <summary>An empty list of parameters.</summary>
    public static IReadOnlyList<WithParam> EmptyArray { get; } = [];

    /// <summary>Creates a parameter.</summary>
    public WithParam()
    {
    }

    /// <summary>Sets the expression for the value.</summary>
    /// <param name="parent">The instruction the parameter is in.</param>
    /// <param name="select">The expression.</param>
    public void SetSelectExpression(Expression parent, Expression select) =>
        _selectOp = new Operand(parent, select, OperandRole.Navigate);

    /// <summary>The operand holding the expression for the value.</summary>
    public Operand SelectOperand => _selectOp;

    /// <summary>The expression for the value.</summary>
    public Expression SelectExpression => _selectOp.ChildExpression;

    /// <summary>The declared type (<c>as</c>).</summary>
    public SequenceType RequiredType { get; set; } = SequenceType.AnySequence;

    /// <summary>The slot of the parameter in the called template, or -1 if not known.</summary>
    public int SlotNumber { get; set; } = -1;

    /// <summary>The parameter's name.</summary>
    public StructuredQName VariableQName { get; set; } = null!;

    /// <summary>Whether the value has already been checked against the called template's
    /// declared type for the parameter.</summary>
    public bool IsTypeChecked { get; set; }

    /// <summary>The kind of instruction: <see cref="StandardNames.XslWithParam"/>.</summary>
    public static int InstructionNameCode => StandardNames.XslWithParam;

    /// <summary>Simplifies the expressions of some parameters.</summary>
    /// <param name="parameters">The parameters, or null.</param>
    public static void Simplify(IReadOnlyList<WithParam>? parameters)
    {
        if (parameters is not null)
        {
            foreach (var param in parameters)
            {
                param._selectOp.ChildExpression = param._selectOp.ChildExpression.Simplify();
            }
        }
    }

    /// <summary>Type-checks the expressions of some parameters.</summary>
    /// <param name="parameters">The parameters, or null.</param>
    /// <param name="visitor">The expression visitor.</param>
    /// <param name="contextItemType">The static type of the context item.</param>
    public static void TypeCheck(IReadOnlyList<WithParam>? parameters, ExpressionVisitor visitor, ContextItemStaticInfo contextItemType)
    {
        if (parameters is not null)
        {
            foreach (var param in parameters)
            {
                param._selectOp.TypeCheck(visitor, contextItemType);
            }
        }
    }

    /// <summary>Optimizes the expressions of some parameters.</summary>
    /// <param name="visitor">The expression visitor.</param>
    /// <param name="parameters">The parameters, or null.</param>
    /// <param name="contextItemType">The static type of the context item.</param>
    public static void Optimize(ExpressionVisitor visitor, IReadOnlyList<WithParam>? parameters, ContextItemStaticInfo contextItemType)
    {
        if (parameters is not null)
        {
            foreach (var param in parameters)
            {
                param._selectOp.Optimize(visitor, contextItemType);
            }
        }
    }

    /// <summary>The evaluator of the value: lazy, learning whether to evaluate eagerly.</summary>
    public ISequenceEvaluator Evaluator => _evaluator ??= MakeEvaluator();

    private ISequenceEvaluator MakeEvaluator()
    {
        var select = _selectOp.ChildExpression;
        return LearningEvaluator.MakeLearningEvaluator(select, select.MakeElaborator().Lazily(true, false));
    }

    /// <summary>Copies some parameters, for a copy of the instruction they are in.</summary>
    /// <param name="parent">The copy of the instruction.</param>
    /// <param name="parameters">The parameters, or null.</param>
    /// <param name="rebindings">The variables rebound by the copy.</param>
    /// <returns>The copies, or null.</returns>
    public static IReadOnlyList<WithParam>? Copy(Expression parent, IReadOnlyList<WithParam>? parameters, RebindingMap rebindings)
    {
        if (parameters is null)
        {
            return null;
        }
        var result = new WithParam[parameters.Count];
        for (var i = 0; i < parameters.Count; i++)
        {
            result[i] = new WithParam
            {
                SlotNumber = parameters[i].SlotNumber,
                IsTypeChecked = parameters[i].IsTypeChecked,
                RequiredType = parameters[i].RequiredType,
                VariableQName = parameters[i].VariableQName,
            };
            result[i]._selectOp = new Operand(parent, parameters[i]._selectOp.ChildExpression.Copy(rebindings), OperandRole.Navigate);
        }
        return result;
    }

    /// <summary>Adds the operands of some parameters to a list.</summary>
    /// <param name="parameters">The parameters, or null.</param>
    /// <param name="list">The list.</param>
    public static void GatherOperands(IReadOnlyList<WithParam>? parameters, IList<Operand> list)
    {
        if (parameters is not null && list is not null)
        {
            foreach (var param in parameters)
            {
                list.Add(param._selectOp);
            }
        }
    }

    /// <summary>Evaluates the parameter's value.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <returns>The value, which may be evaluated lazily.</returns>
    public ISequence GetSelectValue(IXPathContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        var savedOutputState = context.TemporaryOutputState;
        context.TemporaryOutputState = StandardNames.XslWithParam;
        var result = Evaluator.Evaluate(context);
        context.TemporaryOutputState = savedOutputState;
        return result;
    }

    /// <summary>Writes parameters of a call to an expression presenter.</summary>
    /// <param name="parameters">The parameters (may be null).</param>
    /// <param name="output">The presenter.</param>
    /// <param name="tunnel">Whether they're tunnel parameters.</param>
    /// <exception cref="Trans.XPathException">The export fails.</exception>
    public static void ExportParameters(IReadOnlyList<WithParam>? parameters, ExpressionPresenter output, bool tunnel)
    {
        if (parameters is null)
        {
            return;
        }
        foreach (var param in parameters)
        {
            output.StartElement("withParam");
            output.EmitAttribute("name", param.VariableQName);
            var flags = "";
            if (tunnel)
            {
                flags += "t";
            }
            if (param.IsTypeChecked)
            {
                flags += "c";
            }
            if (flags.Length != 0)
            {
                output.EmitAttribute("flags", flags);
            }
            if (!ReferenceEquals(param.RequiredType, SequenceType.AnySequence))
            {
                output.EmitAttribute("as", param.RequiredType.ToAlphaCode());
            }
            if (param.SlotNumber != -1)
            {
                output.EmitAttribute("slot", param.SlotNumber);
            }
            param.SelectExpression.Export(output);
            output.EndElement();
        }
    }
}
