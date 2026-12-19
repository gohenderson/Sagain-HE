// Ported from net/sf/saxon/functions/Compare.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Sort;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:compare()</c>, with the collation bound.</summary>
internal class Compare : CollatingFunctionFixed
{
    private static Int64Value? CompareStrings(StringValue? s1, StringValue? s2, GenericAtomicComparer comparer)
    {
        if (s1 is null || s2 is null)
        {
            return null;
        }
        var result = comparer.CompareAtomicValues(s1, s2);
        if (result < 0)
        {
            return Int64Value.MinusOne;
        }
        return result > 0 ? Int64Value.PlusOne : Int64Value.Zero;
    }

    private static PrimitiveUType GetTypeCategory(PrimitiveUType t) => t switch
    {
        PrimitiveUType.String or PrimitiveUType.AnyUri or PrimitiveUType.UntypedAtomic => PrimitiveUType.String,
        PrimitiveUType.Float or PrimitiveUType.Double or PrimitiveUType.Decimal => PrimitiveUType.Decimal,
        PrimitiveUType.HexBinary or PrimitiveUType.Base64Binary => PrimitiveUType.HexBinary,
        _ => t,
    };

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var specVersion = RetainedStaticContext.PackageData.HostLanguageVersion;
        var arg0 = (AtomicValue?)arguments[0].Head();
        var arg1 = (AtomicValue?)arguments[1].Head();
        if (arg0 is null || arg1 is null)
        {
            return EmptySequence.Instance;
        }
        var p0 = GetTypeCategory(arg0.PrimitiveType.PrimitiveUType);
        var p1 = GetTypeCategory(arg1.PrimitiveType.PrimitiveUType);
        if (specVersion < 40 && (p0 != PrimitiveUType.String || p1 != PrimitiveUType.String))
        {
            throw new XPathException("4.0 is not enabled, so fn:compare() can only be used to compare strings", "XPTY0004")
                .AsTypeError();
        }
        if (p0 != p1)
        {
            throw new XPathException("fn:compare(): cannot compare " + arg0.ItemType + " to " + arg1.ItemType, "XPTY0004")
                .AsTypeError();
        }
        switch (p0)
        {
            case PrimitiveUType.String:
                var comparer = new GenericAtomicComparer(StringCollator, specVersion, context);
                return (ISequence?)CompareStrings((StringValue)arg0, (StringValue)arg1, comparer) ?? EmptySequence.Instance;
            case PrimitiveUType.Decimal:
                if (arg0.IsNaN)
                {
                    return arg1.IsNaN ? Int64Value.Zero : Int64Value.MinusOne;
                }
                else if (arg1.IsNaN)
                {
                    return Int64Value.PlusOne;
                }
                var c = arg0.GetXPathComparable(null!, 0, specVersion)!.CompareTo(arg1.GetXPathComparable(null!, 0, specVersion)!);
                return Int64Value.MakeIntegerValue(c);
            default:
                var c0 = arg0.GetXPathComparable(CodepointCollator.Instance, context.ImplicitTimezone, specVersion)!;
                var c1 = arg1.GetXPathComparable(CodepointCollator.Instance, context.ImplicitTimezone, specVersion)!;
                return Int64Value.MakeIntegerValue(c0.CompareTo(c1));
        }
    }
}
