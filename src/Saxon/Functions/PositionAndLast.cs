// Ported from net/sf/saxon/functions/PositionAndLast.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The functions <c>position()</c> and <c>last()</c>.</summary>
/// <remarks>
/// <c>bindContext</c> (function items) and streaming (<c>getStreamerName</c>) aren't ported.
/// </remarks>
internal abstract class PositionAndLast : ContextAccessorFunction
{
    /// <inheritdoc/>
    public override int NetCost => 0;

    /// <inheritdoc/>
    public override void SupplyTypeInformation(ExpressionVisitor visitor, ContextItemStaticInfo contextItemType, Expression[] arguments)
    {
        if (contextItemType is null)
        {
            throw new ArgumentNullException(nameof(contextItemType));
        }
        base.SupplyTypeInformation(visitor, contextItemType, arguments);
        if (ReferenceEquals(contextItemType.ItemType, ErrorType.Instance))
        {
            throw new XPathException("The context item is absent at this point", "XPDY0002");
        }
        IsContextPossiblyUndefined = contextItemType.Optionality != Optionality.Required;
    }

    /// <summary>Whether the context item might be absent when the function is called.</summary>
    public bool IsContextPossiblyUndefined { get; private set; } = true;

    /// <summary>Evaluates the function.</summary>
    /// <param name="c">The dynamic context.</param>
    /// <exception cref="XPathException">XPDY0002 if there's no focus.</exception>
    public abstract Int64Value EvaluateItem(IXPathContext c);

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments) => EvaluateItem(context);

    /// <summary>
    /// The function bound to the context: one that returns the position or size there (or, with
    /// no focus, one that raises the error when called).
    /// </summary>
    /// <param name="context">The dynamic context.</param>
    public override IFunctionItem BindContext(IXPathContext context)
    {
        Int64Value value;
        try
        {
            value = EvaluateItem(context);
        }
        catch (XPathException e)
        {
            // This happens with a dynamic lookup of position() or last() when there is no context item.
            var name = new SymbolicName.F(FunctionName, Arity);
            return new CallableFunction(name, (cxt, args) => throw e, FunctionItemType).WithDescription(Description);
        }
        return new ConstantFunction(FunctionName, value, SequenceType.SingleInteger);
    }

    /// <summary>The function <c>position()</c>.</summary>
    public sealed class Position : PositionAndLast
    {
        /// <inheritdoc/>
        public override Int64Value EvaluateItem(IXPathContext c)
        {
            if (c is null)
            {
                throw new ArgumentNullException(nameof(c));
            }
            var currentIterator = c.CurrentIterator
                ?? throw new XPathException("The context item is absent, so position() is undefined")
                    .WithXPathContext(c).WithErrorCode("XPDY0002");
            return Int64Value.MakeIntegerValue(currentIterator.Position);
        }

        /// <inheritdoc/>
        public override Elaborator GetElaborator() => new PositionFnElaborator();

        /// <summary>Evaluates <c>position()</c>.</summary>
        public class PositionFnElaborator : ItemElaborator
        {
            /// <inheritdoc/>
            public override ItemEvaluator ElaborateForItem()
            {
                var sfc = (SystemFunctionCall)Expression;
                var fn = (Position)sfc.TargetFunction;
                if (fn.IsContextPossiblyUndefined)
                {
                    return context =>
                    {
                        var focus = context.CurrentIterator
                            ?? throw new XPathException("The context item is absent, so position() is undefined")
                                .WithXPathContext(context).WithLocation(sfc.Location).WithErrorCode("XPDY0002");
                        return Int64Value.MakeIntegerValue(focus.Position);
                    };
                }
                return context => Int64Value.MakeIntegerValue(context.CurrentIterator!.Position);
            }
        }
    }

    /// <summary>The function <c>last()</c>.</summary>
    public sealed class Last : PositionAndLast
    {
        /// <inheritdoc/>
        public override Int64Value EvaluateItem(IXPathContext c)
        {
            if (c is null)
            {
                throw new ArgumentNullException(nameof(c));
            }
            return Int64Value.MakeIntegerValue(c.GetLast());
        }

        /// <inheritdoc/>
        public override Elaborator GetElaborator() => new LastFnElaborator();

        /// <summary>Evaluates <c>last()</c>.</summary>
        public class LastFnElaborator : ItemElaborator
        {
            /// <inheritdoc/>
            public override ItemEvaluator ElaborateForItem()
            {
                var sfc = (SystemFunctionCall)Expression;
                var fn = (Last)sfc.TargetFunction;
                if (fn.IsContextPossiblyUndefined)
                {
                    return context =>
                    {
                        if (context.CurrentIterator is null)
                        {
                            throw new XPathException("The context item is absent, so last() is undefined")
                                .WithXPathContext(context)
                                .WithLocation(sfc.Location)
                                .WithErrorCode("XPDY0002");
                        }
                        return Int64Value.MakeIntegerValue(context.GetLast());
                    };
                }
                return context => Int64Value.MakeIntegerValue(context.GetLast());
            }
        }
    }
}
