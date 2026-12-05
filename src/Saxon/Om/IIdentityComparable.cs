// Ported from net/sf/saxon/om/IdentityComparable.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Om;

/// <summary>
/// Compares objects for strong equality: for example, two dateTime values are identical only
/// if they are equal and in the same timezone. (Java <c>IdentityComparable</c>.)
/// </summary>
public interface IIdentityComparable
{
    /// <summary>
    /// Whether two values are identical: a stronger test than equality, even schema equality.
    /// </summary>
    bool IsIdentical(IIdentityComparable other);

    /// <summary>A hash code that is the same for any two values that are identical.</summary>
    int IdentityHashCode();
}
