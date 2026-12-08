// Ported from net/sf/saxon/expr/sort/ItemToBeSorted.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Expr.Sort;

/// <summary>An item to be sorted, with its sort key values and original position.</summary>
/// <param name="numberOfSortKeys">How many sort keys there are.</param>
public class ItemToBeSorted(int numberOfSortKeys) : ObjectToBeSorted(numberOfSortKeys);
