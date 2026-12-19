// Ported from net/sf/saxon/z/IntPredicateProxy.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Sagain.Z;

/// <summary>
/// A test on an int (Java <c>IntPredicateProxy</c>, which stands in for
/// <c>java.util.function.IntPredicate</c> in Saxon's C# build too).
/// </summary>
internal interface IIntPredicateProxy
{
    /// <summary>Whether the int satisfies the predicate.</summary>
    bool Test(int value);
}

/// <summary>Java's default methods of <c>IntPredicateProxy</c>.</summary>
internal static class IntPredicateProxyExtensions
{
    /// <summary>A predicate true where this one or the other is.</summary>
    public static IIntPredicateProxy Union(this IIntPredicateProxy predicate, IIntPredicateProxy other)
    {
        if (predicate is null)
        {
            throw new ArgumentNullException(nameof(predicate));
        }
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        return IntPredicateLambda.Of(val => predicate.Test(val) || other.Test(val));
    }
}
