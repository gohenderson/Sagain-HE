// Ported from net/sf/saxon/functions/Average.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:avg()</c>.</summary>
internal class Average : FoldingFunction
{
    /// <inheritdoc/>
    public override int GetCardinality(Expression[] args)
    {
        if (args is null)
        {
            throw new ArgumentNullException(nameof(args));
        }
        return !Cardinality.AllowsZero(args[0].Cardinality) ? StaticProperty.ExactlyOne : base.GetCardinality(args);
    }

    /// <inheritdoc/>
    public override IFold GetFold(IXPathContext context, params ISequence[] additionalArguments) => new AverageFold(context);

    private sealed class AverageFold : IFold
    {
        private readonly IXPathContext _context;
        private AtomicValue? _data;
        private bool _atStart = true;
        private readonly StringConverter _toDouble;
        private int _count;

        public AverageFold(IXPathContext context)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _toDouble = BuiltInAtomicType.Double.GetStringConverter(context.Configuration.ConversionRules);
        }

        public void ProcessItem(IItem item)
        {
            var next = (AtomicValue)item;
            if (next.IsUntypedAtomic)
            {
                next = _toDouble.Convert(next).AsAtomic();
            }
            _count++;
            if (_atStart)
            {
                if (next is NumericValue || next is DayTimeDurationValue || next is YearMonthDurationValue)
                {
                    _data = next;
                    _atStart = false;
                }
                else if (next is DurationValue)
                {
                    throw new XPathException("Input to avg() contains a duration (" + Err.Depict(next) +
                                             ") that is neither an xs:dayTimeDuration nor an xs:yearMonthDuration", "FORG0006");
                }
                else
                {
                    throw new XPathException("Input to avg() contains a value (" + Err.Depict(next) +
                                             ") that is neither numeric, nor a duration", "FORG0006");
                }
            }
            else if (_data is NumericValue)
            {
                if (next is not NumericValue)
                {
                    throw new XPathException("Input to avg() contains a mix of numeric and non-numeric values", "FORG0006");
                }
                _data = ArithmeticExpression.Compute(_data, Calculator.PlusOp, next, _context);
            }
            else if (_data is DurationValue dv)
            {
                if (next is not DurationValue nextDuration)
                {
                    throw new XPathException("Input to avg() contains a mix of duration and non-duration values", "FORG0006");
                }
                try
                {
                    _data = dv.Add(nextDuration);
                }
                catch (XPathException e) when (StackGuard.PassOn(e.ReplacingErrorCode("XPTY0004", "FORG0006")))
                {
                    throw;
                }
            }
            else
            {
                throw new XPathException("Input to avg() contains a value (" + Err.Depict(_data) +
                                         ") that is neither numeric, nor a duration", "FORG0006");
            }
        }

        public bool IsFinished => _data is DoubleValue && _data.IsNaN;

        public ISequence Result()
        {
            if (_atStart)
            {
                return EmptySequence.Instance;
            }
            if (_data is NumericValue)
            {
                return ArithmeticExpression.Compute(_data, Calculator.DivOp, new Int64Value(_count), _context);
            }
            return ((DurationValue)_data!).Divide(_count);
        }
    }
}
