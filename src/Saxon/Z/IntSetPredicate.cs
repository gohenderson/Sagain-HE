// Ported from net/sf/saxon/z/IntSetPredicate.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Z;

/// <summary>A predicate true for the members of an <see cref="IntSet"/>.</summary>
public sealed class IntSetPredicate : IIntPredicateProxy
{
    /// <summary>A predicate for the members of a set.</summary>
    public IntSetPredicate(IntSet set)
    {
        IntSet = set ?? throw new ArgumentNullException(nameof(set));
    }

    /// <inheritdoc/>
    public bool Test(int value) => IntSet.Contains(value);

    /// <summary>The set.</summary>
    public IntSet IntSet { get; }

    /// <inheritdoc/>
    public override string ToString() => "in {" + IntSet + "}";

    /// <summary>A predicate true for every int.</summary>
    public static readonly IIntPredicateProxy AlwaysTrue = IntPredicateLambda.Of(_ => true);

    /// <summary>A predicate false for every int.</summary>
    public static readonly IIntPredicateProxy AlwaysFalse = IntPredicateLambda.Of(_ => false);
}
