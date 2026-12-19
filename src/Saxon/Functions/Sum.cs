// Ported from net/sf/saxon/functions/Sum.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Expr;
using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:sum()</c>; a call always has two arguments, the second defaulting to 0.</summary>
internal class Sum : FoldingFunction
{
    /// <inheritdoc/>
    public override Expression MakeFunctionCall(params Expression[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var newArgs = new Expression[2];
        newArgs[0] = arguments[0];
        if (arguments.Length < 2 || arguments[1] is DefaultedArgumentExpression)
        {
            newArgs[1] = Literal.MakeLiteral(Int64Value.Zero);
            SetArity(2);
        }
        else
        {
            newArgs[1] = arguments[1];
        }
        return base.MakeFunctionCall(newArgs);
    }

    /// <inheritdoc/>
    public override IItemType GetResultItemType(Expression[] args)
    {
        if (args is null)
        {
            throw new ArgumentNullException(nameof(args));
        }
        var th = RetainedStaticContext.Configuration.TypeHierarchy;
        var @base = Atomizer.GetAtomizedItemType(args[0], false);
        if (@base.Equals(BuiltInAtomicType.UntypedAtomic))
        {
            @base = BuiltInAtomicType.Double;
        }
        if (Cardinality.AllowsZero(args[0].Cardinality))
        {
            return Arity == 1
                ? SaxonType.GetCommonSuperType(@base, BuiltInAtomicType.Integer, th)
                : SaxonType.GetCommonSuperType(@base, args[1].ItemType, th);
        }
        return @base.PrimitiveItemType;
    }

    /// <inheritdoc/>
    public override int GetCardinality(Expression[] args)
    {
        if (args is null)
        {
            throw new ArgumentNullException(nameof(args));
        }
        return Arity == 1 || args[1].Cardinality == 1 ? StaticProperty.ExactlyOne : StaticProperty.AllowsZeroOrOne;
    }

    /// <inheritdoc/>
    public override IFold GetFold(IXPathContext context, params ISequence[] additionalArguments)
    {
        if (additionalArguments is null)
        {
            throw new ArgumentNullException(nameof(additionalArguments));
        }
        if (additionalArguments.Length > 0)
        {
            var z = (AtomicValue?)additionalArguments[0].Head();
            return new SumFold(context, z);
        }
        return new SumFold(context, Int64Value.Zero);
    }

    /// <summary>The total of a sequence, or null if it is empty.</summary>
    /// <param name="input">The values.</param>
    /// <param name="context">The dynamic context.</param>
    /// <param name="locator">Where the sum is, for errors.</param>
    public static AtomicValue? Total(ISequenceIterator input, IXPathContext context, ILocation? locator)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        try
        {
            var fold = new SumFold(context, null);
            for (IItem? item; (item = input.Next()) is not null;)
            {
                fold.ProcessItem(item);
            }
            return (AtomicValue?)fold.Result().Head();
        }
        catch (XPathException e) when (StackGuard.PassOn(e.MaybeWithLocation(locator).MaybeWithContext(context)))
        {
            throw;
        }
    }

    /// <summary>The fold that adds up the values.</summary>
    public class SumFold : IFold
    {
        private readonly IXPathContext _context;
        private readonly AtomicValue? _zeroValue; // null means empty sequence
        private AtomicValue? _data;
        private bool _atStart = true;
        private readonly StringConverter _toDouble;

        /// <summary>Creates the fold.</summary>
        /// <param name="context">The dynamic context.</param>
        /// <param name="zeroValue">The result for an empty sequence, or null for the empty sequence.</param>
        public SumFold(IXPathContext context, AtomicValue? zeroValue)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _zeroValue = zeroValue;
            _toDouble = BuiltInAtomicType.Double.GetStringConverter(context.Configuration.ConversionRules);
        }

        /// <inheritdoc/>
        public void ProcessItem(IItem item)
        {
            var next = (AtomicValue)item;
            if (_atStart)
            {
                _atStart = false;
                if (next.IsUntypedAtomic)
                {
                    _data = _toDouble.Convert(next).AsAtomic();
                    return;
                }
                else if (next is NumericValue || next is DayTimeDurationValue || next is YearMonthDurationValue)
                {
                    _data = next;
                    return;
                }
                throw new XPathException("Input to sum() contains a value of type " + next.PrimitiveType.DisplayName +
                                         " which is neither numeric, nor a duration")
                    .WithXPathContext(_context).WithErrorCode("FORG0006");
            }
            if (_data is NumericValue)
            {
                if (next.IsUntypedAtomic)
                {
                    next = _toDouble.Convert(next).AsAtomic();
                }
                else if (next is not NumericValue)
                {
                    throw new XPathException("Input to sum() contains a mix of numeric and non-numeric values")
                        .WithXPathContext(_context).WithErrorCode("FORG0006");
                }
                _data = ArithmeticExpression.Compute(_data, Calculator.PlusOp, next, _context);
            }
            else if (_data is DurationValue dv)
            {
                if (!(_data is DayTimeDurationValue || _data is YearMonthDurationValue))
                {
                    throw new XPathException("Input to sum() contains a duration that is neither a dayTimeDuration nor a yearMonthDuration")
                        .WithXPathContext(_context).WithErrorCode("FORG0006");
                }
                if (next is not DurationValue nextDuration)
                {
                    throw new XPathException("Input to sum() contains a mix of duration and non-duration values")
                        .WithXPathContext(_context).WithErrorCode("FORG0006");
                }
                _data = dv.Add(nextDuration);
            }
            else
            {
                throw new XPathException("Input to sum() contains a value of type " + _data!.PrimitiveType.DisplayName +
                                         " which is neither numeric, nor a duration")
                    .WithXPathContext(_context).WithErrorCode("FORG0006");
            }
        }

        /// <inheritdoc/>
        public bool IsFinished => _data is DoubleValue && _data.IsNaN;

        /// <inheritdoc/>
        public ISequence Result() => _atStart ? SequenceTool.ItemOrEmpty(_zeroValue) : _data!;
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new SumFnElaborator();

    /// <summary>Evaluates <c>sum()</c>.</summary>
    public class SumFnElaborator : ItemElaborator
    {
        /// <inheritdoc/>
        public override ItemEvaluator ElaborateForItem()
        {
            var fnc = (SystemFunctionCall)Expression;
            var puller = fnc.GetArg(0).MakeElaborator().ElaborateForPull();
            var defaultSecondArg = fnc.Arity < 2 || fnc.GetArg(1) is DefaultedArgumentExpression;
            ItemEvaluator zero = defaultSecondArg
                ? _ => Int64Value.Zero
                : fnc.GetArg(1).MakeElaborator().ElaborateForItem();
            return context =>
            {
                var fold = new SumFold(context, (AtomicValue?)zero(context));
                var iter = puller(context);
                for (IItem? it; (it = iter.Next()) is not null;)
                {
                    fold.ProcessItem(it);
                }
                return fold.Result().Head();
            };
        }
    }
}
