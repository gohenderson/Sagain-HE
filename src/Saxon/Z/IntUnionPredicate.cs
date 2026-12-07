// Ported from net/sf/saxon/z/IntUnionPredicate.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Z;

/// <summary>A predicate true where either of two predicates is.</summary>
public sealed class IntUnionPredicate : IIntPredicateProxy
{
    private readonly IIntPredicateProxy _p1;
    private readonly IIntPredicateProxy _p2;

    private IntUnionPredicate(IIntPredicateProxy p1, IIntPredicateProxy p2)
    {
        _p1 = p1;
        _p2 = p2;
    }

    /// <summary>The union of two predicates.</summary>
    public static IIntPredicateProxy MakeUnion(IIntPredicateProxy p1, IIntPredicateProxy p2) =>
        new IntUnionPredicate(p1 ?? throw new ArgumentNullException(nameof(p1)),
                              p2 ?? throw new ArgumentNullException(nameof(p2)));

    /// <inheritdoc/>
    public bool Test(int value) => _p1.Test(value) || _p2.Test(value);

    /// <summary>The two predicates.</summary>
    public IIntPredicateProxy[] GetOperands() => [_p1, _p2];

    /// <inheritdoc/>
    public override string ToString() => _p1 + "||" + _p2;
}
