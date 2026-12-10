// Ported from net/sf/saxon/expr/instruct/Instruction.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Event;
using Saxon.Expr.Elab;
using Saxon.Expr.Parser;
using Saxon.Om;
using Saxon.Str;
using Saxon.Type;

namespace Saxon.Expr.Instruct;

/// <summary>
/// The base of XSLT and XQuery instructions, which are usually evaluated in push mode (writing
/// their result to an output); XPath's comma operator (<see cref="Block"/>) is one too.
/// </summary>
/// <remarks>
/// Ported in part: push evaluation (<c>process</c>), parameter assembly and
/// <c>getInstructionNameCode</c>-based names aren't ported yet, as push evaluation needs
/// <c>event</c>. <see cref="Iterate"/> uses the elaborator's pull evaluation.
/// </remarks>
public abstract class Instruction : Expression
{
    /// <summary>Creates the instruction.</summary>
    protected Instruction()
    {
    }

    /// <inheritdoc/>
    public override int GetImplementationMethod() => ProcessMethod;

    /// <inheritdoc/>
    public override bool IsInstruction => true;

    /// <summary>The name code of the instruction (-1 if it isn't a named XSLT instruction).</summary>
    public virtual int InstructionNameCode => -1;

    /// <inheritdoc/>
    public override string ExpressionName
    {
        get
        {
            var code = InstructionNameCode;
            return code is >= 0 and < 1024 ? StandardNames.GetDisplayName(code) : base.ExpressionName;
        }
    }

    /// <inheritdoc/>
    public override IItemType ItemType => AnyItemType.Instance;

    /// <inheritdoc/>
    protected override int ComputeCardinality() => StaticProperty.AllowsZeroOrMore;

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties()
    {
        var p = base.ComputeSpecialProperties();
        if (AlwaysCreatesNewNodes)
        {
            p |= StaticProperty.AllNodesNewlyCreated;
        }
        return MayCreateNewNodes ? p : p | StaticProperty.NoNodesNewlyCreated;
    }

    /// <inheritdoc/>
    public override int NetCost => 20;

    /// <summary>Whether the instruction may create new nodes.</summary>
    public virtual bool MayCreateNewNodes => false;

    /// <summary>Whether the instruction always creates new nodes.</summary>
    public virtual bool AlwaysCreatesNewNodes => false;

    /// <summary>Whether any operand may create new nodes.</summary>
    protected bool SomeOperandCreatesNewNodes()
    {
        foreach (var o in Operands())
        {
            var props = o.ChildExpression.SpecialProperties;
            if ((props & StaticProperty.NoNodesNewlyCreated) == 0)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>Whether the instruction is in XSLT (which decides some error codes).</summary>
    public bool IsXslt => PackageData.IsXslt;

    /// <summary>Adds a location and context to an error, where it hasn't got them.</summary>
    /// <param name="loc">The location.</param>
    /// <param name="error">The error.</param>
    /// <param name="context">The dynamic context.</param>
    /// <returns>The error, to throw.</returns>
    protected static Trans.XPathException DynamicError(Api.ILocation? loc, Trans.XPathException error, IXPathContext? context) =>
        (error ?? throw new ArgumentNullException(nameof(error))).MaybeWithLocation(loc).MaybeWithContext(context);

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context) => MakeElaborator().ElaborateForItem()(context);

    /// <inheritdoc/>
    /// <exception cref="InvalidOperationException">The instruction has neither a pull nor a push evaluation.</exception>
    public override ISequenceIterator Iterate(IXPathContext context)
    {
        var elaborator = MakeElaborator();
        if (elaborator is FallbackElaborator)
        {
            if ((GetImplementationMethod() & ProcessMethod) != 0)
            {
                return ExpressionTool.GetIteratorFromProcessMethod(this, context);
            }
            throw new InvalidOperationException("No iterate() method available for expression " + ToShortString());
        }
        return elaborator.ElaborateForPull()(context);
    }

    /// <summary>Evaluates the instruction in push mode, writing its result to the outputter.</summary>
    /// <param name="output">The outputter.</param>
    /// <param name="context">The dynamic context.</param>
    /// <exception cref="Trans.XPathException">A dynamic error.</exception>
    public void Process(IOutputter output, IXPathContext context)
    {
        try
        {
            DispatchTailCall(MakeElaborator().ElaborateForPush()(output, context));
        }
        catch (Trans.XPathException err)
        {
            throw err.MaybeWithFailingExpression(this).MaybeWithContext(context);
        }
    }

    /// <summary>Evaluates the parameters an instruction passes, as a parameter set.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <param name="actualParams">The parameters, or null.</param>
    /// <returns>The parameter set, or null if there are none.</returns>
    public static ParameterSet? AssembleParams(IXPathContext context, IReadOnlyList<WithParam>? actualParams)
    {
        if (actualParams is null || actualParams.Count == 0)
        {
            return null;
        }
        var parameters = new ParameterSet(actualParams.Count);
        foreach (var actualParam in actualParams)
        {
            parameters.Put(actualParam.VariableQName, actualParam.GetSelectValue(context), actualParam.IsTypeChecked);
        }
        return parameters;
    }

    /// <summary>Evaluates the tunnel parameters an instruction passes, added to the tunnel
    /// parameters it was given.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <param name="actualParams">The parameters, or null.</param>
    /// <returns>The parameter set, or null if there are none.</returns>
    public static ParameterSet? AssembleTunnelParams(IXPathContext context, IReadOnlyList<WithParam>? actualParams)
    {
        var existingParams = (context ?? throw new ArgumentNullException(nameof(context))).TunnelParameters;
        if (existingParams is null)
        {
            return AssembleParams(context, actualParams);
        }
        if (actualParams is null || actualParams.Count == 0)
        {
            return existingParams;
        }
        var newParams = new ParameterSet(existingParams, actualParams.Count);
        foreach (var actualParam in actualParams)
        {
            newParams.Put(actualParam.VariableQName, actualParam.GetSelectValue(context), false);
        }
        return newParams;
    }

    /// <inheritdoc/>
    public sealed override UnicodeString EvaluateAsString(IXPathContext context)
    {
        var item = EvaluateItem(context);
        return item is null ? EmptyUnicodeString.Instance : item.UnicodeStringValue;
    }
}
