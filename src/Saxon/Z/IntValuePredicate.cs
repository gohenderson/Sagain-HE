// Ported from net/sf/saxon/z/IntValuePredicate.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Z;

/// <summary>A predicate true for one int.</summary>
public sealed class IntValuePredicate(int target) : IIntPredicateProxy
{
    /// <inheritdoc/>
    public bool Test(int value) => value == target;

    /// <summary>The int it's true for.</summary>
    public int Target => target;
}
