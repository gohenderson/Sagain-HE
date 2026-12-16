// Ported from net/sf/saxon/functions/Minimax.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Expr.Sort;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The functions <c>fn:min()</c> and <c>fn:max()</c>, with the collation bound.</summary>
internal abstract class Minimax : CollatingFunctionFixed
{
    private IPlainType _argumentType = BuiltInAtomicType.AnyAtomic;

    /// <summary>Whether this is <c>max()</c> (rather than <c>min()</c>).</summary>
    public abstract bool IsMaxFunction { get; }

    /// <summary>Whether NaN values are ignored (as Saxon's XSLT grouping needs).</summary>
    public bool IgnoreNaN { get; set; }

    /// <summary>The comparer allocated at compile time, if any.</summary>
    public IAtomicComparer? Comparer => PreAllocatedAtomicComparer;

    /// <summary>The atomized type of the argument.</summary>
    public IPlainType ArgumentType => _argumentType;

    /// <inheritdoc/>
    public override void SupplyTypeInformation(ExpressionVisitor visitor, ContextItemStaticInfo contextItemType, Expression[] arguments)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var type = arguments[0].ItemType;
        _argumentType = type.AtomizedItemType;
        if (_argumentType is IAtomicType)
        {
            if (ReferenceEquals(_argumentType, BuiltInAtomicType.UntypedAtomic))
            {
                _argumentType = BuiltInAtomicType.Double;
            }
            PreAllocateComparer(_argumentType, _argumentType, visitor.StaticContext);
        }
    }

    /// <inheritdoc/>
    public override IItemType GetResultItemType(Expression[] args)
    {
        if (args is null)
        {
            throw new ArgumentNullException(nameof(args));
        }
        var @base = Atomizer.GetAtomizedItemType(args[0], false);
        if (@base.Equals(BuiltInAtomicType.UntypedAtomic))
        {
            @base = BuiltInAtomicType.Double;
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
        return !Cardinality.AllowsZero(args[0].Cardinality) ? StaticProperty.ExactlyOne : StaticProperty.AllowsZeroOrOne;
    }

    /// <inheritdoc/>
    public override Expression? MakeOptimizedFunctionCall(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo,
                                                          params Expression[] arguments)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var card = arguments[0].Cardinality;
        if (!Cardinality.AllowsMany(card))
        {
            var it = arguments[0].ItemType.PrimitiveItemType;
            if (it is BuiltInAtomicType bat && bat.IsOrdered(false))
            {
                var th = visitor.Configuration.TypeHierarchy;
                if (th.Relationship(it, BuiltInAtomicType.UntypedAtomic) != Affinity.Disjoint)
                {
                    return UntypedSequenceConverter.MakeUntypedSequenceConverter(
                        visitor.Configuration, arguments[0], BuiltInAtomicType.Double).TypeCheck(visitor, contextInfo);
                }
                return arguments[0];
            }
        }
        if (arguments[0] is RangeExpression range)
        {
            if (IsMaxFunction)
            {
                var start = range.StartExpression;
                var end = range.EndExpression;
                if (start is Literal && end is Literal)
                {
                    return end;
                }
                return new LastItemExpression(arguments[0]);
            }
            return FirstItemExpression.MakeFirstItemExpression(arguments[0]);
        }
        return null;
    }

    /// <inheritdoc/>
    public override IAtomicComparer GetAtomicComparer(IXPathContext context)
    {
        var comparer = PreAllocatedAtomicComparer;
        if (comparer is not null)
        {
            return comparer;
        }
        var type = _argumentType.PrimitiveItemType;
        if (type.Equals(BuiltInAtomicType.UntypedAtomic))
        {
            type = BuiltInAtomicType.Double;
        }
        var prim = (BuiltInAtomicType)type;
        var version = RetainedStaticContext.PackageData.HostLanguageVersion;
        return GenericAtomicComparer.MakeAtomicComparer(prim, prim, StringCollator, version, context);
    }

    /// <summary>The smallest or largest value of a sequence, or null if it is empty.</summary>
    /// <param name="iter">The values.</param>
    /// <param name="isMaxFunction">Whether to find the largest.</param>
    /// <param name="atomicComparer">The comparer.</param>
    /// <param name="ignoreNaN">Whether to ignore NaN values.</param>
    /// <param name="isXPath40">Whether XPath 4.0's rules apply.</param>
    /// <param name="context">The dynamic context.</param>
    public static AtomicValue? DoMinimax(ISequenceIterator iter, bool isMaxFunction, IAtomicComparer atomicComparer,
                                         bool ignoreNaN, bool isXPath40, IXPathContext context)
    {
        if (iter is null)
        {
            throw new ArgumentNullException(nameof(iter));
        }
        if (atomicComparer is null)
        {
            throw new ArgumentNullException(nameof(atomicComparer));
        }
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        var rules = context.Configuration.ConversionRules;
        var converter = rules.StringToDoubleConverter;
        var foundDouble = false;
        var foundFloat = false;
        var foundNaN = false;
        var foundString = false;
        if (isMaxFunction)
        {
            atomicComparer = new DescendingComparer(atomicComparer);
        }
        atomicComparer = atomicComparer.ProvideContext(context);
        AtomicValue? min;
        AtomicValue prim;
        while (true)
        {
            // loop only repeats if first item is NaN
            min = (AtomicValue?)iter.Next();
            if (min is null)
            {
                return null;
            }
            prim = min;
            if (min.IsUntypedAtomic)
            {
                try
                {
                    min = new DoubleValue(converter.StringToNumber(min.UnicodeStringValue));
                    prim = min;
                    foundDouble = true;
                }
                catch (FormatException)
                {
                    throw new XPathException("Failure converting " + Err.Wrap(min.UnicodeStringValue) + " to a number")
                        .WithErrorCode("FORG0001").WithXPathContext(context);
                }
            }
            else
            {
                if (prim is DoubleValue)
                {
                    foundDouble = true;
                }
                else if (prim is FloatValue)
                {
                    foundFloat = true;
                }
                else if (prim is StringValue && prim is not AnyUriValue)
                {
                    foundString = true;
                }
            }
            if (prim.IsNaN)
            {
                if (ignoreNaN)
                {
                    // continue with the next item
                }
                else if (isXPath40)
                {
                    iter.Dispose();
                    return prim;
                }
                else if (prim is DoubleValue)
                {
                    iter.Dispose();
                    return min; // return double NaN
                }
                else
                {
                    foundNaN = true;
                    min = FloatValue.NaN;
                    break;
                }
            }
            else
            {
                if (!isXPath40 && !prim.PrimitiveType.IsOrdered(false))
                {
                    throw new XPathException("Type " + prim.PrimitiveType + " is not an ordered type")
                        .WithErrorCode("FORG0006").AsTypeError().WithXPathContext(context);
                }
                break; // process the rest of the sequence
            }
        }
        while (true)
        {
            var test = (AtomicValue?)iter.Next();
            if (test is null)
            {
                break;
            }
            var test2 = test;
            prim = test2;
            if (test.IsUntypedAtomic)
            {
                try
                {
                    test2 = new DoubleValue(converter.StringToNumber(test.UnicodeStringValue));
                    if (foundNaN)
                    {
                        iter.Dispose();
                        return DoubleValue.NaN;
                    }
                    prim = test2;
                    foundDouble = true;
                }
                catch (FormatException)
                {
                    throw new XPathException("Failure converting " + Err.Wrap(test.StringValue) + " to a number")
                        .WithErrorCode("FORG0001").WithXPathContext(context);
                }
            }
            else
            {
                if (prim is DoubleValue)
                {
                    if (foundNaN)
                    {
                        iter.Dispose();
                        return DoubleValue.NaN;
                    }
                    foundDouble = true;
                }
                else if (prim is FloatValue)
                {
                    foundFloat = true;
                }
                else if (prim is StringValue && prim is not AnyUriValue)
                {
                    foundString = true;
                }
            }
            if (prim.IsNaN)
            {
                if (ignoreNaN)
                {
                    // skip it
                }
                else if (isXPath40)
                {
                    iter.Dispose();
                    return prim;
                }
                else if (foundDouble)
                {
                    iter.Dispose();
                    return DoubleValue.NaN;
                }
                else
                {
                    foundNaN = true;
                }
            }
            else
            {
                try
                {
                    if (atomicComparer.CompareAtomicValues(prim, min) < 0)
                    {
                        min = test2;
                    }
                }
                catch (InvalidCastException)
                {
                    if (ReferenceEquals(min.ItemType, test2.ItemType))
                    {
                        throw;
                    }
                    throw new XPathException("Cannot compare " + min.ItemType + " with " + test2.ItemType)
                        .WithErrorCode("FORG0006").AsTypeError().WithXPathContext(context);
                }
            }
        }
        if (!isXPath40)
        {
            if (foundNaN)
            {
                return FloatValue.NaN;
            }
            if (foundDouble)
            {
                if (min is not DoubleValue)
                {
                    min = Converter.Convert(min, BuiltInAtomicType.Double, rules);
                }
            }
            else if (foundFloat)
            {
                if (min is not FloatValue)
                {
                    min = Converter.Convert(min, BuiltInAtomicType.Float, rules);
                }
            }
            else if (min is AnyUriValue && foundString)
            {
                min = Converter.Convert(min, BuiltInAtomicType.String, rules);
            }
        }
        return min;
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        return SequenceTool.ItemOrEmpty(DoMinimax(
            arguments[0].Iterate(),
            IsMaxFunction,
            GetAtomicComparer(context),
            IgnoreNaN,
            RetainedStaticContext.PackageData.HostLanguageVersion >= 40,
            context));
    }

    /// <summary>The function <c>fn:min()</c>.</summary>
    public class Min : Minimax
    {
        /// <inheritdoc/>
        public override bool IsMaxFunction => false;
    }

    /// <summary>The function <c>fn:max()</c>.</summary>
    public class Max : Minimax
    {
        /// <inheritdoc/>
        public override bool IsMaxFunction => true;
    }

    /// <inheritdoc/>
    public override void ExportAttributes(ExpressionPresenter output)
    {
        base.ExportAttributes(output);
        if (IgnoreNaN)
        {
            output.EmitAttribute("flags", "i");
        }
    }

    /// <inheritdoc/>
    public override void ImportAttributes(IReadOnlyDictionary<string, string> attributes)
    {
        base.ImportAttributes(attributes);
        if (attributes is not null && attributes.TryGetValue("flags", out var flags) && flags.IndexOf('i') >= 0)
        {
            IgnoreNaN = true;
        }
    }
}
