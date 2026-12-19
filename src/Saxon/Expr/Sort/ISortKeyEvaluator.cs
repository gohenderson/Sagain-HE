// Ported from net/sf/saxon/expr/sort/SortKeyEvaluator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Value;

namespace Sagain.Expr.Sort;

/// <summary>Something that can work out the sort keys of the item being sorted.</summary>
internal interface ISortKeyEvaluator
{
    /// <summary>The value of a sort key for the context item.</summary>
    /// <param name="n">The sort key's number, from 0.</param>
    /// <param name="context">The dynamic context, whose focus is the item being sorted.</param>
    /// <exception cref="Trans.XPathException">Evaluating the key fails.</exception>
    AtomicValue? EvaluateSortKey(int n, IXPathContext context);
}
