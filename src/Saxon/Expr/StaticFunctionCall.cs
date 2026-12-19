// Ported from net/sf/saxon/expr/StaticFunctionCall.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Functions;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Type;

namespace Sagain.Expr;

/// <summary>A call on a function known at compile time.</summary>
/// <remarks>
/// Not ported: the Java's calls on union and list constructor functions,
/// which come with union and list types.
/// </remarks>
internal class StaticFunctionCall : FunctionCall, ICallable
{
    private readonly AbstractFunction _target;

    /// <summary>Creates the call.</summary>
    /// <param name="target">The function.</param>
    /// <param name="arguments">The arguments, one for each of the function's parameters.</param>
    /// <exception cref="ArgumentException">The number of arguments isn't the function's arity.</exception>
    public StaticFunctionCall(AbstractFunction target, Expression[] arguments)
    {
        _target = target ?? throw new ArgumentNullException(nameof(target));
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        if (target.Arity != arguments.Length)
        {
            throw new ArgumentException("Function call to " + target.FunctionName + " with wrong number of arguments (" +
                                        arguments.Length + ")", nameof(arguments));
        }
        SetOperanda(arguments, target.GetOperandRoles());
    }

    /// <summary>The function.</summary>
    public virtual AbstractFunction TargetFunction => _target;

    /// <inheritdoc/>
    public override IFunctionItem GetTargetFunction(IXPathContext context) => _target;

    /// <inheritdoc/>
    public override StructuredQName? FunctionName => _target.FunctionName;

    /// <inheritdoc/>
    public override bool IsCallOn<T>() => _target is T;

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        CheckFunctionCall(_target, visitor);
        return base.TypeCheck(visitor, contextInfo);
    }

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var args = new Expression[Arity];
        for (var i = 0; i < args.Length; i++)
        {
            args[i] = GetArg(i).Copy(rebindings);
        }
        return new StaticFunctionCall(_target, args);
    }

    /// <inheritdoc/>
    protected override int ComputeCardinality() => _target.ResultType.Cardinality;

    /// <inheritdoc/>
    public override IItemType ItemType => _target.ResultType.PrimaryType;

    /// <inheritdoc/>
    public override UType GetStaticUType(UType contextItemType)
    {
        var result = ItemType.UType;
        foreach (var o in Operands())
        {
            if (o.Usage == OperandUsage.Transmission)
            {
                result = result.Intersection(o.ChildExpression.GetStaticUType(contextItemType));
            }
        }
        return result;
    }

    /// <inheritdoc/>
    public virtual ISequence Call(IXPathContext context, ISequence[] arguments) => _target.Call(context, arguments);

    /// <inheritdoc/>
    public override string ExpressionName => "staticFunctionCall";

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new StaticFunctionCallElaborator();

    private sealed class StaticFunctionCallElaborator : FunctionCallElaborator
    {
        public override Expression Expression
        {
            get => base.Expression;
            set
            {
                base.Expression = value;
                AllocateArgumentEvaluators((FunctionCall)value, true);
            }
        }

        public override PullEvaluator ElaborateForPull()
        {
            var expr = (StaticFunctionCall)Expression;
            return context => expr.Call(context, EvaluateArguments(context)).Iterate();
        }

        public override ItemEvaluator ElaborateForItem()
        {
            var expr = (StaticFunctionCall)Expression;
            return context => expr.Call(context, EvaluateArguments(context)).Head();
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        switch (_target)
        {
            case OriginalFunction pf:
                output.StartElement("origFC", this);
                output.EmitAttribute("name", pf.FunctionName!);
                output.EmitAttribute("pack", output.Options.PackageMap is { } map && pf.Component.ContainingPackage is { } pack &&
                    map.TryGetValue(pack, out var id) ? id.ToString(System.Globalization.CultureInfo.InvariantCulture) : "null");
                ExportArguments(output);
                output.EndElement();
                break;
            case UnionCastableFunction ucf:
                {
                    // Saxon bugs 2611 and 3822
                    var targetType = ucf.TargetType;
                    output.StartElement("castable", this);
                    if (targetType is LocalUnionType)
                    {
                        output.EmitAttribute("to", AlphaCode.FromItemType(targetType));
                    }
                    else
                    {
                        output.EmitAttribute("as", targetType.ToExportString());
                    }
                    output.EmitAttribute("flags", "u" + (ucf.IsAllowEmpty ? "e" : ""));
                    ExportArguments(output);
                    output.EndElement();
                    break;
                }
            case ListCastableFunction lcf:
                output.StartElement("castable", this);
                output.EmitAttribute("as", lcf.TargetType.StructuredQName);
                output.EmitAttribute("flags", "l" + (lcf.IsAllowEmpty ? "e" : ""));
                ExportArguments(output);
                output.EndElement();
                break;
            case UnionConstructorFunction ucf:
                {
                    // Saxon bug 2611
                    var targetType = ucf.TargetType;
                    output.StartElement("cast", this);
                    if (targetType is LocalUnionType)
                    {
                        output.EmitAttribute("as", AlphaCode.FromItemType(targetType));
                    }
                    else
                    {
                        output.EmitAttribute("to", targetType.TypeName.EQName);
                    }
                    output.EmitAttribute("flags", "u" + (ucf.IsAllowEmpty ? "e" : ""));
                    ExportArguments(output);
                    output.EndElement();
                    break;
                }
            case ListConstructorFunction lcf:
                output.StartElement("cast", this);
                output.EmitAttribute("to", lcf.TargetType.StructuredQName);
                output.EmitAttribute("flags", "l" + (lcf.IsAllowEmpty ? "e" : ""));
                ExportArguments(output);
                output.EndElement();
                break;
            default:
                base.Export(output);
                break;
        }
    }

    private void ExportArguments(ExpressionPresenter output)
    {
        foreach (var o in Operands())
        {
            o.ChildExpression.Export(output);
        }
    }
}
