// Ported from net/sf/saxon/expr/sort/GroupToBeSorted.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Om;

namespace Sagain.Expr.Sort;

/// <summary>A group, with its sort key values, while groups are being sorted.</summary>
/// <param name="numberOfSortKeys">The number of sort keys.</param>
internal class GroupToBeSorted(int numberOfSortKeys) : ObjectToBeSorted(numberOfSortKeys)
{
    /// <summary>The group's grouping key.</summary>
    public IAtomicSequence? CurrentGroupingKey { get; set; }

    /// <summary>The group's items.</summary>
    public IGroundedValue? CurrentGroup { get; set; }
}
