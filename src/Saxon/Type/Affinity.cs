// Ported from net/sf/saxon/type/Affinity.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Type;

/// <summary>
/// How two types (or two tests) relate: the same, one containing the other, overlapping, or
/// disjoint. (Java <c>Affinity</c>.)
/// </summary>
public enum Affinity
{
    /// <summary>The two match exactly the same things.</summary>
    SameType,

    /// <summary>The first matches everything the second does, and more.</summary>
    Subsumes,

    /// <summary>The second matches everything the first does, and more.</summary>
    SubsumedBy,

    /// <summary>Nothing matches both.</summary>
    Disjoint,

    /// <summary>Some things match both, and each matches something the other doesn't.</summary>
    Overlaps,
}
