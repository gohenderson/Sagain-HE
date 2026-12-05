// Ported from net/sf/saxon/om/SequenceTool.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Om;

/// <summary>Utility methods for sequences.</summary>
/// <remarks>
/// Not yet ported: everything but <see cref="IndeterminateOrdering"/>; the methods need
/// <c>tree.iter</c>, <c>expr</c> and <c>event</c>.
/// </remarks>
public static class SequenceTool
{
    /// <summary>
    /// The answer of a comparison when two values have no defined order, such as some pairs of
    /// durations under XML Schema's rules. (Java <c>INDETERMINATE_ORDERING</c>.)
    /// </summary>
    public const int IndeterminateOrdering = int.MinValue;
}
