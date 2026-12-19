// Ported from net/sf/saxon/tree/iter/HomogeneityCheckerIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Expr.Sort;
using Sagain.Om;
using Sagain.Trans;

namespace Sagain.Tree.Iter;

/// <summary>
/// Checks that the result of a path expression is all nodes or all non-nodes (error
/// <c>XPTY0018</c> otherwise), and puts an all-node result into document order.
/// </summary>
internal sealed class HomogeneityCheckerIterator : ISequenceIterator
{
    private ISequenceIterator _base;
    private readonly ILocation? _loc;

    // 0: initial state, accepts nodes or other items; +1: seen a node, the rest must be nodes;
    // -1: seen an atomic value or function item, the rest must be the same.
    private int _state;

    /// <summary>Creates the iterator.</summary>
    /// <param name="base">The path expression's result.</param>
    /// <param name="loc">The path expression's location, for errors.</param>
    public HomogeneityCheckerIterator(ISequenceIterator @base, ILocation? loc)
    {
        _base = @base ?? throw new ArgumentNullException(nameof(@base));
        _loc = loc;
    }

    /// <inheritdoc/>
    public void Dispose() => _base.Dispose();

    private XPathException ReportMixedItems() =>
        new XPathException("Cannot mix nodes and atomic values in the result of a path expression")
            .WithErrorCode("XPTY0018")
            .WithLocation(_loc);

    /// <inheritdoc/>
    /// <exception cref="XPathException">The result mixes nodes and other items (<c>XPTY0018</c>).</exception>
    public IItem? Next()
    {
        var item = _base.Next();
        if (item is null)
        {
            return null;
        }
        if (_state == 0)
        {
            if (item is INodeInfo)
            {
                var nodes = new List<IItem>(50) { item };
                while ((item = _base.Next()) is not null)
                {
                    if (item is not INodeInfo)
                    {
                        throw ReportMixedItems();
                    }
                    nodes.Add(item);
                }
                _base = new DocumentOrderIterator(new ListIterator<IItem>(nodes), GlobalOrderComparer.Instance);
                _state = 1;
                return _base.Next();
            }
            _state = -1;
        }
        else if (_state == -1 && item is INodeInfo)
        {
            throw ReportMixedItems();
        }
        return item;
    }
}
