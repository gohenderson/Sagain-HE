// Ported from net/sf/saxon/expr/sort/GroupIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Om;

namespace Sagain.Expr.Sort;

/// <summary>
/// An iterator over groups (for <c>xsl:for-each-group</c>): each item it returns is the first
/// item of a group, and while it is positioned on a group it gives the group and its key.
/// </summary>
internal interface IGroupIterator : ISequenceIterator
{
    /// <summary>The grouping key of the current group (null for group-starting-with and the like).</summary>
    IAtomicSequence? CurrentGroupingKey { get; }

    /// <summary>The items of the current group.</summary>
    IGroundedValue CurrentGroup();
}
