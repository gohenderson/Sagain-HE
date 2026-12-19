// Ported from net/sf/saxon/expr/sort/ItemWithMergeKeys.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr.Parser;
using Sagain.Om;

namespace Sagain.Expr.Sort;

/// <summary>An item from a source of <c>xsl:merge</c>, with the values of its merge keys.</summary>
internal sealed class ItemWithMergeKeys
{
    /// <summary>Evaluates the merge keys of an item.</summary>
    /// <param name="baseItem">The item.</param>
    /// <param name="sortKeys">The merge keys.</param>
    /// <param name="sourceName">The name of the merge source, or null.</param>
    /// <param name="context">The context to evaluate the keys in, with the item as its focus.</param>
    internal ItemWithMergeKeys(IItem baseItem, SortKeyDefinitionList sortKeys, string? sourceName, IXPathContext context)
    {
        BaseItem = baseItem;
        SourceName = sourceName;
        var values = new List<IGroundedValue>(sortKeys.Size);
        foreach (var sKey in sortKeys)
        {
            values.Add(ExpressionTool.EagerEvaluate(sKey.SortKey, context).Materialize());
        }
        SortKeyValues = values;
    }

    /// <summary>The item.</summary>
    public IItem BaseItem { get; }

    /// <summary>The values of its merge keys.</summary>
    public IReadOnlyList<IGroundedValue> SortKeyValues { get; }

    /// <summary>The name of the merge source it came from, or null.</summary>
    public string? SourceName { get; }
}
