// Ported from net/sf/saxon/z/IntPredicateLambda.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Z;

/// <summary>A predicate on ints given by a delegate.</summary>
public sealed class IntPredicateLambda : IIntPredicateProxy
{
    private readonly Func<int, bool> _lambda;

    private IntPredicateLambda(Func<int, bool> lambda)
    {
        _lambda = lambda;
    }

    /// <summary>A predicate given by a delegate.</summary>
    public static IIntPredicateProxy Of(Func<int, bool> lambda) =>
        new IntPredicateLambda(lambda ?? throw new ArgumentNullException(nameof(lambda)));

    /// <inheritdoc/>
    public bool Test(int value) => _lambda(value);
}
